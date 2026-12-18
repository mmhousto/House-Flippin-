using System.Collections;
using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Runs the game: level order, timer, win and lose, the HUD and which camera is live.
/// Level rules live in <see cref="GameSession"/> (HouseFlippin.Core), which has unit tests.
/// </summary>
public class GameManager : MonoBehaviour
{
    private static GameManager instance;
    public static GameManager Instance { get { return instance; } }

    [Header("Levels")]
    [Tooltip("Levels in play order. If empty, the built-in prototype levels are used with the Cams list.")]
    public LevelStage[] levels;

    [Tooltip("Used only when Levels is empty: one camera per built-in level.")]
    public GameObject[] cams;

    [Tooltip("Current level number, starting at 1. Set by the game.")]
    public int level = 1;

    [Tooltip("One entry per Flippable house number; true once that number has been flipped. Unlocks the next number.")]
    public bool[] housesFlipped;

    [Header("Pacing")]
    [Tooltip("Real seconds between the winning flip and the result card.")]
    public float resultDelay = 1.2f;
    [Tooltip("Real seconds the result card stays up.")]
    public float resultSeconds = 2.5f;

    [Header("Safety net")]
    [Tooltip("If the player falls below this height they go back to the level's spawn point.")]
    public float fallResetHeight = -25f;

    private GameSession session;
    private GameObject[] levelCameras;
    private Transform[] spawnPoints;
    private Vector3 levelStartPosition;
    private CameraDirector cameraDirector;
    private Transform player;
    private FlipJuice juice;
    private bool showingResult;
    private readonly System.Collections.Generic.Dictionary<Flippable, int> flipIds = new System.Collections.Generic.Dictionary<Flippable, int>();

    public GameSession Session => session;
    public GameHud Hud { get; private set; }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this.gameObject);
            return;
        }
        instance = this;

        BuildLevels(out var definitions);
        session = new GameSession(definitions);

        Hud = GameHud.Create();
        cameraDirector = GetComponent<CameraDirector>();
        if (cameraDirector == null) cameraDirector = gameObject.AddComponent<CameraDirector>();
        foreach (var cam in levelCameras) cameraDirector.Manage(cam);
        _ = TimeController.Instance;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Start()
    {
        FindPlayer();
        session.Begin();
        OnLevelStarted(true);
    }

    private void BuildLevels(out LevelDefinition[] definitions)
    {
        int count = 0;
        if (levels != null)
            foreach (var stage in levels) if (stage != null) count++;

        if (count > 0)
        {
            definitions = new LevelDefinition[count];
            levelCameras = new GameObject[count];
            spawnPoints = new Transform[count];
            int i = 0;
            foreach (var stage in levels)
            {
                if (stage == null) continue;
                definitions[i] = stage.ToDefinition();
                levelCameras[i] = stage.levelCamera;
                spawnPoints[i] = stage.spawnPoint;
                i++;
            }
            return;
        }

        // No LevelStage components yet: use the built-in levels with the legacy camera list.
        definitions = DefaultLevels.Create();
        levelCameras = new GameObject[definitions.Length];
        spawnPoints = new Transform[definitions.Length];
        for (int i = 0; i < definitions.Length; i++)
            levelCameras[i] = cams != null && i < cams.Length ? cams[i] : null;
        Debug.Log("GameManager: no LevelStage components, using the built-in levels. Run House Flippin > Set Up Milestone 1 Scene to create editable levels and rooms.");
    }

    private void Update()
    {
        if (session == null) return;

        if (session.State == SessionState.Playing)
        {
            session.Tick(Time.deltaTime);
            if (session.State == SessionState.TimeUp) OnTimeUp();
        }

        if (Hud.SetTimer(session.State == SessionState.Playing || session.State == SessionState.TimeUp
                ? session.Timer.Remaining
                : float.PositiveInfinity))
        {
            Juice?.PlayTick();
        }

        HandleMenuInput();
        CheckFall();
    }

    /// <summary>Called by CanFlip when the player flips something for the first time.</summary>
    public void RegisterFlip(Flippable flippable)
    {
        if (flippable == null || session == null) return;
        if (!flipIds.TryGetValue(flippable, out int id))
        {
            id = flipIds.Count;
            flipIds[flippable] = id;
        }
        session.RegisterFlip(flippable.houseNumber, id);
        RefreshObjective();
        if (session.State == SessionState.LevelComplete && !showingResult) StartCoroutine(ShowResultsAndAdvance());
    }

    /// <summary>
    /// Kept so old scene triggers (NextLevelTrigger) still compile.
    /// Levels now advance when their goal is flipped, so this does nothing.
    /// </summary>
    public void NextLevel()
    {
    }

    private IEnumerator ShowResultsAndAdvance()
    {
        showingResult = true;
        while (session.State == SessionState.LevelComplete)
        {
            yield return new WaitForSecondsRealtime(resultDelay);
            var result = session.LastResult;
            Hud.ShowLevelComplete(session.CurrentLevel.Name, result.Seconds, result.Stars);
            Juice?.PlaySuccess();
            yield return new WaitForSecondsRealtime(resultSeconds);
            Hud.HideCard();
            session.AdvanceLevel();
            OnLevelStarted(false);
        }
        showingResult = false;
    }

    private void OnLevelStarted(bool first)
    {
        int index = session.LevelIndex;
        level = index + 1;
        var definition = session.CurrentLevel;

        if (index < levelCameras.Length && levelCameras[index] != null)
            cameraDirector.SetLevelCamera(levelCameras[index], first);

        if (player != null) levelStartPosition = player.position;

        if (session.State == SessionState.Finished)
        {
            Hud.SetObjective(definition != null ? definition.Objective : string.Empty, 0, 0);
            Hud.ShowFinale(session.TotalSeconds, session.TotalStars, session.MaxStars, "Press R or Select to play again");
            return;
        }

        Hud.ShowLevelBanner($"Level {level}: {definition.Name}", definition.Objective);
        RefreshObjective();
    }

    private void RefreshObjective()
    {
        var definition = session.CurrentLevel;
        if (definition == null || session.State == SessionState.Finished) return;
        Hud.SetObjective(definition.Objective, session.Progress, definition.FlipsRequired);
    }

    private void OnTimeUp()
    {
        TimeController.Instance.Paused = true;
        Juice?.PlayFail();
        Hud.ShowTimeUp("R / Y: try again          Backspace / Select: start over");
    }

    private void HandleMenuInput()
    {
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        bool retry = (keyboard != null && keyboard.rKey.wasPressedThisFrame) || (gamepad != null && gamepad.buttonNorth.wasPressedThisFrame);
        bool restart = (keyboard != null && keyboard.backspaceKey.wasPressedThisFrame) || (gamepad != null && gamepad.selectButton.wasPressedThisFrame);

        if (session.State == SessionState.TimeUp)
        {
            if (retry)
            {
                TimeController.Instance.Paused = false;
                Hud.HideCard();
                session.RetryLevel();
                RefreshObjective();
                if (session.State == SessionState.LevelComplete && !showingResult) StartCoroutine(ShowResultsAndAdvance());
            }
            else if (restart)
            {
                RestartGame();
            }
        }
        else if (session.State == SessionState.Finished && (retry || restart))
        {
            RestartGame();
        }
    }

    private void RestartGame()
    {
        TimeController.Instance.Paused = false;
        var scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
        else SceneManager.LoadScene(scene.name);
    }

    private void CheckFall()
    {
        if (player == null && !FindPlayer()) return;
        if (player.position.y > fallResetHeight) return;

        int index = Mathf.Clamp(session.LevelIndex, 0, spawnPoints.Length - 1);
        Vector3 target = spawnPoints.Length > 0 && spawnPoints[index] != null ? spawnPoints[index].position : levelStartPosition;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.position = target + Vector3.up * 0.5f;
        if (controller != null) controller.enabled = true;
        Hud.ShowHint("Whoops! Back you go.");
    }

    private bool FindPlayer()
    {
        var found = GameObject.FindGameObjectWithTag("Player");
        if (found == null) return false;
        player = found.transform;
        cameraDirector.player = player;
        return true;
    }

    private FlipJuice Juice
    {
        get
        {
            if (juice == null && player != null) juice = player.GetComponent<FlipJuice>();
            return juice;
        }
    }
}
