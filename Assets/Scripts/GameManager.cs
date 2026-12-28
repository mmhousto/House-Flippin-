using System.Collections;
using HouseFlippin.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Runs the game: level order, timer, win and lose, XP and player levels, the HUD and which camera is live.
/// The rules live in HouseFlippin.Core (<see cref="GameSession"/>, <see cref="PlayerProgression"/>,
/// <see cref="FlipScoring"/>), which has unit tests.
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

    [Header("Front end")]
    [Tooltip("Looping background music while playing. Optional.")]
    public AudioClip music;
    [Tooltip("Looping music for the title and main menus. Falls back to the gameplay music.")]
    public AudioClip menuMusic;
    [Tooltip("Played for every menu button. Optional.")]
    public AudioClip uiClick;
    [Tooltip("In the editor, skip the title screen and menus and start playing straight away.")]
    public bool skipMenusInEditor;

    [Header("Safety net")]
    [Tooltip("From this stage on (0 = the first), the camera follows the player, can be turned with the mouse or right stick, and pulls back as they grow. Earlier stages keep their own cameras.")]
    public int followCameraFromStage = 3;

    [Tooltip("From this stage on (0 = the first), a ring under the player has an arrow pointing at the nearest goal not yet flipped. 4 = level 5.")]
    public int objectiveMarkerFromStage = ObjectivePointer.DefaultFromStage;

    [Tooltip("Length of a Time Attack run, in seconds.")]
    public float timeAttackSeconds = TimeAttackRun.DefaultSeconds;

    [Tooltip("In Time Attack, flip XP counts this many times over towards growing (the score is unchanged), since there are no stage-clear level-ups between goals.")]
    [Min(1f)] public float timeAttackGrowthXp = 2f;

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
    private readonly PlayerProgression progression = new PlayerProgression();
    private readonly ComboTracker combo = new ComboTracker();
    private CanFlip flipper;
    private FrontEnd frontEnd;
    private StarterAssets.StarterAssetsInputs playerInputs;
    private PlayerInput playerInput;
    private GameObject followCamera;
    private TimeAttackRun timeAttack;
    private RunRules runRules;
    private Vector3 timeAttackSpawn;

    /// <summary>Flipped buildings waiting to go back where they stood (Frenzy and the Daily Challenge).</summary>
    private readonly System.Collections.Generic.List<(Flippable flippable, float at)> respawns = new System.Collections.Generic.List<(Flippable, float)>();

    /// <summary>Playing one stage from Story Mode > Stages: no checkpoints are saved, and clearing it ends the replay.</summary>
    private bool replaying;

    /// <summary>True during a timed run (Time Attack, Frenzy or the Daily Challenge) rather than story mode.</summary>
    public bool IsTimeAttack => timeAttack != null;

    /// <summary>The starting house's furniture can be flipped: from Level 2 on, and in Time Attack and Frenzy.</summary>
    public bool FurnitureUnlocked { get; private set; }

    private void UpdateFurnitureLock(int stageIndex)
    {
        bool unlocked = FurnitureCatalog.IsUnlocked(stageIndex, IsTimeAttack);
        if (unlocked == FurnitureUnlocked) return;
        FurnitureUnlocked = unlocked;
        Flippable.RefreshLocks();
    }

    /// <summary>The rules of the timed run being played, or null in Story Mode.</summary>
    public RunRules Run => runRules;

    /// <summary>The story stages in order.</summary>
    public LevelDefinition[] Stages
    {
        get
        {
            var stages = new LevelDefinition[session.LevelCount];
            for (int i = 0; i < stages.Length; i++) stages[i] = session.LevelAt(i);
            return stages;
        }
    }

    public GameSession Session => session;

    /// <summary>The stage being played right now (Story or Time Attack), or -1 between stages and in the menus.</summary>
    public int ActiveStage => IsTimeAttack
        ? (timeAttack.IsRunning ? timeAttack.Stage : -1)
        : (session != null && session.State == SessionState.Playing ? session.LevelIndex : -1);

    /// <summary>True once the player has flipped this object in this run (so it no longer needs pointing at).</summary>
    public bool HasFlipped(Flippable flippable) => flippable != null && flipIds.ContainsKey(flippable);
    public PlayerProgression Progression => progression;
    /// <summary>The player's level (1 and up), raised by earning XP.</summary>
    public int PlayerLevel => progression.Level;
    public Transform PlayerTransform => player;

    /// <summary>True in an online Frenzy match.</summary>
    public bool IsOnline => runRules != null && runRules.Online;
    private OnlineRun online;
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
        TouchControls.Create();
        HideStarterAssetsJoysticks();
        cameraDirector = GetComponent<CameraDirector>();
        if (cameraDirector == null) cameraDirector = gameObject.AddComponent<CameraDirector>();
        foreach (var cam in levelCameras) cameraDirector.Manage(cam);
        _ = TimeController.Instance;
        // Trees get a trunk-sized collider so the player can get under the canopy (scenes built before it existed).
        TrunkCollider.ApplyToTrees();
    }

    private void OnDestroy()
    {
        if (instance == this) RunTwists.ResetAll();
        AchievementService.Unlocked -= OnAchievement;
        if (instance == this) instance = null;
    }

    private void Start()
    {
        RunTwists.ResetAll();
        FindPlayer();
        // Saves from before stars existed get them from their best times.
        StageStars.Refresh(SaveStore.Save, Stages);
        ControlBindings.Load();
        SaveStore.ApplySettings();
        ObjectiveMarker.Create(this);
        FrontEnd.ClickSound = uiClick;
        frontEnd = FrontEnd.Create(session.LevelAt, session.LevelCount);
        frontEnd.Resumed += OnResumed;
        // Every screen numbers the town's things the same way (online Frenzy says "thing 42").
        OnlineTown.Build();
        AchievementService.Unlocked += OnAchievement;
        AchievementService.SyncAll();

        var entry = GameFlow.NextEntry;
        // The scene reloads between the menus and play, so the track is picked once here.
        bool menus = entry != GameFlow.Entry.Play && entry != GameFlow.Entry.TimeAttack && !(Application.isEditor && skipMenusInEditor);
        var track = menus && menuMusic != null ? menuMusic : music;
        if (track != null) MusicPlayer.Create(transform, track);
        if (Application.isEditor && skipMenusInEditor && entry != GameFlow.Entry.Play)
        {
            BeginStage(0, false);
            return;
        }

        switch (entry)
        {
            case GameFlow.Entry.Play:
                replaying = GameFlow.NextIsReplay;
                BeginStage(GameFlow.NextStage, GameFlow.NextFromCheckpoint);
                break;
            case GameFlow.Entry.TimeAttack:
                BeginTimeAttack();
                break;
            case GameFlow.Entry.MainMenu:
                OpenMenu();
                if (GameFlow.NextOnline) frontEnd.ShowOnline(this);
                else if (GameFlow.NextMenuStage >= 0) frontEnd.ShowStagesFromReplay(this, GameFlow.NextMenuStage);
                else frontEnd.ShowMain(this);
                break;
            default:
                OpenMenu();
                frontEnd.ShowTitle(() => frontEnd.ShowMain(this));
                break;
        }
    }

    /// <summary>Starts play at a stage, optionally restoring the player's size and position from the save.</summary>
    private void BeginStage(int stage, bool fromCheckpoint)
    {
        stage = Mathf.Clamp(stage, 0, Mathf.Max(0, session.LevelCount - 1));
        var save = SaveStore.Save;
        StageCheckpoint checkpoint = default;
        bool restore = fromCheckpoint && stage > 0 &&
                       (replaying ? save.TryGetReplayStart(stage, out checkpoint)
                                  : stage < save.Checkpoints.Length && (checkpoint = save.Checkpoints[stage]).Reached);

        if (restore)
        {
            progression.Restore(checkpoint.PlayerLevel, checkpoint.Xp, save.TotalXp);
            if (Flipper != null) Flipper.ApplyLevelsInstant(progression.Level - 1);
            MovePlayer(new Vector3(checkpoint.X, checkpoint.Y, checkpoint.Z));
        }
        else if (replaying && stage > 0)
        {
            // Cleared in an old save that kept no start: a size to match the stage, at its spawn point.
            progression.Restore(1 + stage, 0, save.TotalXp);
            if (Flipper != null) Flipper.ApplyLevelsInstant(stage);
            if (stage < spawnPoints.Length && spawnPoints[stage] != null) MovePlayer(spawnPoints[stage].position + Vector3.up * 0.5f);
        }

        // Earlier stages count as done, so the houses they unlock stay unlocked.
        for (int i = 0; i < stage; i++)
        {
            var earlier = session.LevelAt(i);
            if (earlier == null) continue;
            foreach (int number in earlier.GoalHouseNumbers)
                HouseProgress.MarkFlipped(number, housesFlipped);
        }
        Flippable.RefreshLocks();

        CloseMenu();
        Hud.SetXp(progression.Level, progression.Xp, progression.XpToNext, true);
        session.Begin(stage);
        OnLevelStarted(true);
    }

    // ---------- Time Attack ----------

    /// <summary>
    /// A fresh town, Lv 1 and every house unlocked: flip as much as you can before the clock runs out.
    /// Story checkpoints and best times aren't touched; lifetime stats and achievements still count.
    /// </summary>
    private void BeginTimeAttack()
    {
        runRules = GameFlow.NextRun ?? RunRules.TimeAttack(timeAttackSeconds, Twist.None);
        timeAttack = new TimeAttackRun();
        if (housesFlipped != null)
            for (int i = 0; i < housesFlipped.Length; i++) housesFlipped[i] = true;
        FurnitureUnlocked = true;
        Flippable.RefreshLocks();

        // Time Attack starts in the house like Story Mode; Frenzy and some dailies start further on, bigger.
        int startStage = Mathf.Clamp(runRules.StartStage, 0, Mathf.Max(0, session.LevelCount - 2));
        int extraLevels = runRules.ExtraLevels;
        if (extraLevels > 0)
        {
            progression.Restore(1 + extraLevels, 0, 0);
            if (Flipper != null) Flipper.ApplyLevelsInstant(extraLevels);
        }
        if (startStage > 0 && startStage < spawnPoints.Length && spawnPoints[startStage] != null)
            MovePlayer(spawnPoints[startStage].position + Vector3.up * 0.5f);
        timeAttackSpawn = player != null ? player.position : Vector3.zero;
        levelStartPosition = timeAttackSpawn;
        RunTwists.Apply(runRules.Twists, player);

        CloseMenu();
        Hud.SetXp(progression.Level, progression.Xp, progression.XpToNext, true);
        if (runRules.Online)
        {
            // Online: everyone starts together on the host's clock. Until then, wait at the start.
            onlineStartStage = startStage;
            SetPlayerControl(false);
            Hud.SetObjective(string.Empty, 0, 0);
            Hud.ShowLevelBanner(runRules.Title, "Waiting for everyone...");
            online = gameObject.AddComponent<OnlineRun>();
            online.Begin(this);
            return;
        }
        timeAttack.Start(runRules.Seconds, startStage);
        SetTimeAttackStage(true);
        Hud.SetObjective(TimeAttackObjective(), 0, 0);
        string twists = runRules.Twists != Twist.None ? $"\n<size=80%><color=#FFD133>{Twists.Label(runRules.Twists)}</color></size>" : string.Empty;
        string goal = runRules.FlipGoal > 0 ? $"Flip {runRules.FlipGoal} things in {LevelTimer.Format(runRules.Seconds)}!" : $"Flip as much as you can in {LevelTimer.Format(runRules.Seconds)}!";
        Hud.ShowLevelBanner(runRules.Title, goal + twists);
    }

    private int onlineStartStage;

    /// <summary>Online: the host's countdown is over. The clock runs to the host's end time.</summary>
    public void StartOnlineClock(float seconds)
    {
        if (timeAttack == null || timeAttack.IsRunning || timeAttack.IsOver) return;
        timeAttack.Start(Mathf.Clamp(seconds, 0.1f, runRules.Seconds + OnlineRules.CountdownSeconds), onlineStartStage);
        SetTimeAttackStage(true);
        if (frontEnd == null || !frontEnd.IsOpen) SetPlayerControl(true);
        Hud.SetObjective(TimeAttackObjective(), 0, 0);
    }

    /// <summary>Online: the host scored one of this player's flips.</summary>
    public void OnlineFlipScored(Flippable flippable, int xp, float multiplier)
    {
        if (timeAttack == null || !timeAttack.IsRunning) return;
        string label = "+" + xp + " XP";
        if (multiplier > 1.01f) label += $"  <size=70%>COMBO x{multiplier:0.#}</size>";
        if (flippable != null) Hud.PopText(BoundsCenter(flippable), label, flippable.TimesFlipped <= 1);
        GainXp(Mathf.Max(xp, Mathf.RoundToInt(xp * timeAttackGrowthXp)));
        timeAttack.AddFlip(xp);
        Hud.SetObjective(TimeAttackObjective(), 0, 0);
        if (flippable == null) return;
        if (!flipIds.TryGetValue(flippable, out int id))
        {
            id = flipIds.Count;
            flipIds[flippable] = id;
        }
        TimeAttackHouseFlipped(flippable, id);
    }

    /// <summary>Online: the host has called time. No solo best or leaderboard: the standings are the result.</summary>
    public void EndOnlineRun()
    {
        if (timeAttack != null && timeAttack.IsRunning) timeAttack.Tick(timeAttack.Timer.Remaining + 1f);
        NoteLevel();
        SaveStore.WriteSave();
        LeaderboardService.Submit(HouseFlippin.Core.Leaderboards.TotalFlips, SaveStore.Save.TotalFlips);
        AchievementService.Check();
        Juice?.PlaySuccess();
        SetPlayerControl(false);
    }

    /// <summary>The online results card's buttons (labels set by who may do what).</summary>
    public void ShowOnlineCardButtons(System.Action again, string againLabel, System.Action menu, string menuLabel)
    {
        Hud.SetCardButtons(again, menu, againLabel, menuLabel);
        SetPlayerControl(false);
    }

    /// <summary>Frenzy and the Daily Challenge: flipped things go back where they stood after a while.</summary>
    private void UpdateRespawns()
    {
        if (respawns.Count == 0 || !timeAttack.IsRunning) return;
        float now = Time.time;
        float radius = 1f;
        if (player != null)
        {
            var controller = player.GetComponent<CharacterController>();
            if (controller != null) radius = controller.radius * Mathf.Abs(player.lossyScale.x);
        }
        for (int i = respawns.Count - 1; i >= 0; i--)
        {
            var (flippable, at) = respawns[i];
            if (flippable == null) { respawns.RemoveAt(i); continue; }
            if (now < at) continue;
            // Not on top of the player: try again in a moment.
            if (player != null && flippable.HomeBlocked(player.position, radius)) { respawns[i] = (flippable, now + 2f); continue; }
            respawns.RemoveAt(i);
            flippable.ReturnHome();
        }
    }

    /// <summary>Points the camera, room cameras and fall-reset spot at the stage the run has reached.</summary>
    private void SetTimeAttackStage(bool first)
    {
        int stage = timeAttack.Stage;
        level = stage + 1; // room cameras behave as in that stage
        SetStageCamera(stage, first);
        if (stage > 0 && stage < spawnPoints.Length && spawnPoints[stage] != null)
            timeAttackSpawn = spawnPoints[stage].position;
    }

    /// <summary>Called for every Time Attack flip: clearing a stage's goal moves on and levels up, as in Story Mode.</summary>
    private void TimeAttackHouseFlipped(Flippable flippable, int id)
    {
        int cleared = timeAttack.RegisterHouse(flippable.houseNumber, id, Stages);
        if (cleared <= 0) return;

        int fromLevel = progression.Level;
        for (int i = 0; i < cleared; i++) progression.FillToNextLevel();
        Hud.SetXp(progression.Level, progression.Xp, progression.XpToNext, false);
        if (progression.Level > fromLevel) OnLevelUp(progression.Level - fromLevel);
        SetTimeAttackStage(false);
        var reached = session.LevelAt(timeAttack.Stage);
        if (reached != null) Hud.ShowHint($"On to <color=#FFD133>{reached.Name}</color>!", 2f);
    }

    private string TimeAttackObjective()
    {
        long best = runRules.Ranked ? TimeAttackRun.BestFor(SaveStore.Save, runRules) : 0;
        string text = $"Score <color=#FFD133>{timeAttack.Score:N0}</color>" + (best > 0 ? $"   <size=75%>Best {best:N0}</size>" : string.Empty);
        if (runRules.FlipGoal > 0)
        {
            bool met = timeAttack.Flips >= runRules.FlipGoal;
            text += met
                ? $"\n<color=#7CFC00>[X]  Goal: {runRules.FlipGoal} flips</color>"
                : $"\n[  ]  Goal: {timeAttack.Flips} / {runRules.FlipGoal} flips";
        }
        return text;
    }

    private void EndTimeAttack()
    {
        if (IsOnline)
        {
            online?.LocalTimeUp();
            return;
        }
        var save = SaveStore.Save;
        long previousBest = runRules.Ranked ? TimeAttackRun.BestFor(save, runRules) : 0;
        bool goalWasMet = runRules.Mode == RunMode.Daily && save.DailyDay == runRules.Day && save.DailyGoalMet;
        bool newBest = timeAttack.Record(save, runRules);
        if ((runRules.Mode == RunMode.TimeAttack || runRules.Mode == RunMode.Frenzy) && Achievements.HasEveryTwist(runRules.Twists))
            save.AllTwistsRun = true;
        NoteLevel();
        SaveStore.WriteSave();
        int today = DailyChallenge.DayNumber(System.DateTime.UtcNow);
        // A daily played past midnight is the old day's: it would land on the new day's board.
        if (runRules.Ranked && (runRules.Mode != RunMode.Daily || runRules.Day == today))
            LeaderboardService.Submit(runRules.LeaderboardId, timeAttack.Score);
        LeaderboardService.Submit(HouseFlippin.Core.Leaderboards.TotalFlips, save.TotalFlips);
        // Steam's daily board is goals beaten, all time (Steam boards can't reset each day).
        if (runRules.Mode == RunMode.Daily) LeaderboardService.Submit(HouseFlippin.Core.Leaderboards.DailyGoals, save.DailyGoals);
        AchievementService.Check();
        TimeController.Instance.Paused = true;
        Juice?.PlaySuccess();

        string extra;
        if (runRules.Mode == RunMode.Daily)
        {
            bool met = timeAttack.Flips >= runRules.FlipGoal;
            extra = (met ? $"<color=#7CFC00>Goal beaten!</color>" : $"Goal: {runRules.FlipGoal} flips") +
                    $"   Streak: {save.CurrentDailyStreak(today)} day{(save.CurrentDailyStreak(today) == 1 ? "" : "s")}";
            if (met && !goalWasMet) Hud.ShowHint("<color=#FFD133>Daily goal beaten!</color> Come back tomorrow for a new one.", 3f);
        }
        else
        {
            extra = runRules.Ranked ? null : $"<color=#FFFFFFAA>{Twists.Label(runRules.Twists)}: just for fun, no best or leaderboard</color>";
        }
        var device = InputGlyphs.Current;
        Hud.ShowTimeAttackResult(timeAttack.Score, timeAttack.Flips, progression.Level, previousBest, newBest,
            $"{ButtonGlyphs.Retry(device)}: play again          {ButtonGlyphs.Pause(device)}: main menu", extra);
        ShowCardButtons(GameFlow.RunAgain);
    }

    /// <summary>Play Again and Main Menu on the game-over card, with the cursor free to click them.</summary>
    private void ShowCardButtons(System.Action again)
    {
        Hud.SetCardButtons(again, GameFlow.ToMainMenu);
        SetPlayerControl(false);
    }

    // ---------- Cameras ----------

    /// <summary>
    /// The camera used from <see cref="followCameraFromStage"/> on and in Time Attack: follows the player,
    /// and pulls back as they grow. Made once, always with the same settings (looking along +Z).
    /// </summary>
    private const float FollowYaw = 0f;
    private const float FollowPitch = 35f;
    private const float FollowMinDistance = 6f;
    private const float FollowLookHeight = 0.35f;
    private const float FollowSeconds = 0f;

    private GameObject FollowCamera()
    {
        if (followCamera != null) return followCamera;
        followCamera = new GameObject("CM Player Follow");
        followCamera.SetActive(false); // set up before it goes live
        followCamera.transform.SetParent(transform, false);
        followCamera.AddComponent<CinemachineCamera>();
        var follow = followCamera.AddComponent<ScaledFollowCamera>();
        follow.target = player;
        follow.orbit = false; // a fixed angle: the camera only follows and zooms out as the player grows
        // Always the same view, whether the run started fresh, was reset or continued from a save.
        follow.yaw = FollowYaw;
        follow.pitch = FollowPitch;
        follow.minDistance = FollowMinDistance;
        follow.distancePerHeight = 2.4f;
        follow.lookHeight = FollowLookHeight;
        follow.followSeconds = FollowSeconds;
        followCamera.AddComponent<CameraOccluderHider>().target = player;
        cameraDirector.Manage(followCamera);
        return followCamera;
    }

    private void MovePlayer(Vector3 position)
    {
        if (player == null) return;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.position = position;
        if (controller != null) controller.enabled = true;
    }

    // ---------- Menus and pause ----------

    private void OpenMenu()
    {
        Hud.SetVisible(false);
        TimeController.Instance.Paused = true;
        SetPlayerControl(false);
    }

    private void CloseMenu()
    {
        frontEnd.Close();
        Hud.SetVisible(true);
        TimeController.Instance.Paused = false;
        SetPlayerControl(true);
    }

    private void OpenPause()
    {
        if (IsOnline)
        {
            // The match goes on for everyone else: no pausing time online.
            SetPlayerControl(false);
            frontEnd.ShowOnlinePause(GameFlow.ToMainMenu);
            return;
        }
        TimeController.Instance.Paused = true;
        SetPlayerControl(false);
        frontEnd.ShowPause(
            IsTimeAttack ? (System.Action)GameFlow.RunAgain
            : replaying ? () => GameFlow.Replay(session.LevelIndex)
            : () => GameFlow.Play(session.LevelIndex, true),
            GameFlow.ToMainMenu);
    }

    private int resumedFrame = -1;

    private void OnResumed()
    {
        // The same Esc/Start press that closed the menu must not open it again this frame.
        resumedFrame = Time.frameCount;
        if (IsOnline)
        {
            TimeController.Instance.Paused = false;
            bool waiting = online == null || !online.Started || timeAttack.IsOver;
            SetPlayerControl(!waiting && !Hud.CardButtonsShown);
            if (Hud.CardButtonsShown) online?.ShowResultButtons();
            return;
        }
        // Time-up keeps the game paused under its own card.
        TimeController.Instance.Paused = session.State == SessionState.TimeUp || (IsTimeAttack && timeAttack.IsOver);
        // Back on the game-over card: keep the cursor free for its buttons.
        SetPlayerControl(!Hud.CardButtonsShown);
        if (Hud.CardButtonsShown) Hud.SetCardButtons(IsTimeAttack ? GameFlow.RunAgain : session.State == SessionState.TimeUp ? RetryStage : null, GameFlow.ToMainMenu);
    }

    /// <summary>Hands the mouse to the menus and stops the character reacting while they are open.</summary>
    private void SetPlayerControl(bool enabled)
    {
        if (player != null)
        {
            if (playerInputs == null) playerInputs = player.GetComponent<StarterAssets.StarterAssetsInputs>();
            if (playerInput == null) playerInput = player.GetComponent<PlayerInput>();
        }
        if (playerInputs != null)
        {
            playerInputs.cursorLocked = enabled;
            playerInputs.cursorInputForLook = enabled;
            playerInputs.move = Vector2.zero;
            playerInputs.look = Vector2.zero;
            playerInputs.jump = false;
            playerInputs.sprint = false;
            playerInputs.flip = false;
        }
        if (playerInput != null)
        {
            if (enabled) playerInput.ActivateInput();
            else playerInput.DeactivateInput();
        }
        Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !enabled;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) SaveStore.WriteSave();
    }

    private void OnApplicationQuit()
    {
        SaveStore.WriteSave();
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

        if (IsTimeAttack)
        {
            if (timeAttack.Tick(IsOnline ? (online != null ? online.ClockStep(timeAttack) : 0f) : Time.deltaTime)) EndTimeAttack();
            UpdateRespawns();
            if (Hud.SetTimer(timeAttack.IsRunning || timeAttack.IsOver ? timeAttack.Timer.Remaining : float.PositiveInfinity))
                Juice?.PlayTick();
        }
        else
        {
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
        }

        TouchControls.CardButtons = IsTimeAttack ? timeAttack.IsOver
            : session.State == SessionState.TimeUp || session.State == SessionState.Finished;
        if (frontEnd != null && frontEnd.IsOpen)
        {
            // A tap that landed as a menu opened isn't meant for the game.
            TouchControls.ConsumePause();
            TouchControls.ConsumeRetry();
            return;
        }
        bool playing = IsOnline ? !timeAttack.IsOver : IsTimeAttack ? timeAttack.IsRunning : session.State == SessionState.Playing;
        if (Time.frameCount != resumedFrame && playing && PausePressed())
        {
            OpenPause();
            return;
        }
        HandleMenuInput();
        CheckFall();
    }

    /// <summary>
    /// Called by CanFlip each time the player launches something.
    /// Awards XP (less for repeat flips, more in a combo) and counts it towards the stage goal.
    /// </summary>
    public void RegisterFlip(Flippable flippable, int timesFlippedBefore)
    {
        if (flippable == null || session == null) return;
        var save = SaveStore.Save;
        save.TotalFlips++;
        save.MarkHouseFlipped(flippable.houseNumber);
        save.NoteFlipped(flippable.Kind);
        if (!flipIds.TryGetValue(flippable, out int id))
        {
            id = flipIds.Count;
            flipIds[flippable] = id;
        }

        RunTwists.OnLaunched(flippable);
        if (IsOnline)
        {
            // The host scores it, and says when it comes back.
            if (timeAttack.IsRunning && online != null && Flipper != null) online.SendFlip(flippable, Flipper.LastLaunch);
            AchievementService.Check();
            return;
        }
        if (IsTimeAttack && timeAttack.IsRunning && runRules.RespawnAfter > 0f)
        {
            respawns.RemoveAll(r => r.flippable == flippable);
            respawns.Add((flippable, Time.time + runRules.RespawnAfter));
        }

        bool scoring = IsTimeAttack ? timeAttack.IsRunning : session.State == SessionState.Playing || session.State == SessionState.LevelComplete;
        if (scoring)
        {
            float multiplier = combo.Register(Time.time);
            if (combo.Count > save.BestCombo) save.BestCombo = combo.Count;
            var body = flippable.Body;
            int xp = FlipScoring.XpForFlip(body != null ? body.mass : 1f, timesFlippedBefore, multiplier);
            string label = "+" + xp + " XP";
            if (combo.Count > 1) label += $"  <size=70%>COMBO x{multiplier:0.#}</size>";
            Hud.PopText(BoundsCenter(flippable), label, timesFlippedBefore == 0);
            GainXp(IsTimeAttack ? Mathf.Max(xp, Mathf.RoundToInt(xp * timeAttackGrowthXp)) : xp);
            if (IsTimeAttack)
            {
                timeAttack.AddFlip(xp);
                Hud.SetObjective(TimeAttackObjective(), 0, 0);
            }
        }

        if (IsTimeAttack)
        {
            // Skyline Sprint: all the way up to the SkyScraper in one plain 3-minute run.
            if (timeAttack.IsRunning && runRules.Mode == RunMode.TimeAttack && runRules.Twists == Twist.None &&
                flippable.houseNumber == Achievements.SkyScraperHouseNumber)
                save.TimeAttackSkyScraper = true;
            if (timeAttack.IsRunning) TimeAttackHouseFlipped(flippable, id);
            AchievementService.Check();
            return;
        }
        session.RegisterFlip(flippable.houseNumber, id);
        AchievementService.Check();
        RefreshObjective();
        if (session.State == SessionState.LevelComplete && !showingResult) StartCoroutine(ShowResultsAndAdvance());
    }

    private void GainXp(int xp)
    {
        int levels = progression.AddXp(xp);
        Hud.SetXp(progression.Level, progression.Xp, progression.XpToNext, false);
        if (levels <= 0) return;
        OnLevelUp(levels);
    }

    private void OnLevelUp(int levels)
    {
        NoteLevel();
        Hud.LevelUp(progression.Level);
        if (Flipper != null) Flipper.LevelUp(levels);
    }

    private static Vector3 BoundsCenter(Flippable flippable)
    {
        var renderers = flippable.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return flippable.transform.position;
        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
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
            // Clearing a stage always levels the player up, plus bonus XP for time left.
            var result = session.LastResult;
            int fromLevel = progression.Level;
            int stageXp = progression.FillToNextLevel();
            int timeBonus = FlipScoring.TimeBonus(result.SecondsLeft);
            progression.AddXp(timeBonus);
            var saveNow = SaveStore.Save;
            int stars = StageStars.For(session.CurrentLevel, result.Seconds);
            int starsBefore = saveNow.TotalStars;
            string starNote = StarNote(session.CurrentLevel, result.LevelIndex, stars, saveNow);
            saveNow.RecordStars(result.LevelIndex, stars);
            Hud.ShowStageClear(session.CurrentLevel.Name, result.Seconds, fromLevel, progression.Level, stageXp, timeBonus, stars, starNote);
            AnnounceTwistUnlocks(starsBefore, saveNow.TotalStars);
            Hud.SetXp(progression.Level, progression.Xp, progression.XpToNext, false);
            Juice?.PlaySuccess();
            if (progression.Level > fromLevel && Flipper != null) Flipper.LevelUp(progression.Level - fromLevel);
            NoteLevel();
            if (Achievements.IsFastClear(result.Seconds)) SaveStore.Save.FastClear = true;
            if (Achievements.IsPhotoFinish(result.SecondsLeft)) SaveStore.Save.PhotoFinish = true;
            SaveStore.Save.TakePet(SaveStore.Settings.Pet);
            AchievementService.Check();
            yield return new WaitForSecondsRealtime(resultSeconds);
            Hud.HideCard();
            var save = SaveStore.Save;
            save.RecordTime(result.LevelIndex, result.Seconds);
            save.TotalXp = System.Math.Max(save.TotalXp, progression.TotalXp);
            if (replaying)
            {
                // A replay is one stage: back to Stages with the new time and stars.
                SaveStore.WriteSave();
                GameFlow.ToStages(result.LevelIndex);
                yield break;
            }
            session.AdvanceLevel();
            OnLevelStarted(false);
        }
        showingResult = false;
    }

    /// <summary>A line for the stage-clear card: more stars than before, or how fast the next star needs.</summary>
    private static string StarNote(LevelDefinition stage, int index, int stars, SaveData save)
    {
        if (stars <= 0) return null;
        int before = save.StarsFor(index);
        if (stars > before && before > 0) return "New star record!";
        if (stars >= StageStars.Max) return null;
        float next = StageStars.TimeFor(stage, Mathf.Max(stars, before) + 1);
        return next > 0f ? $"Clear it in {LevelTimer.Format(next)} for {Mathf.Max(stars, before) + 1} stars" : null;
    }

    /// <summary>Says which twists the new stars unlocked.</summary>
    private void AnnounceTwistUnlocks(int starsBefore, int starsNow)
    {
        foreach (var twist in Twists.All)
            if (starsBefore < twist.StarsToUnlock && starsNow >= twist.StarsToUnlock)
                Hud.ShowHint($"<color=#FFD133>Twist unlocked:</color> {twist.Name}\n<size=75%>Try it in Time Attack or Frenzy.</size>", 3.5f);
    }

    private void OnLevelStarted(bool first)
    {
        int index = session.LevelIndex;
        UpdateFurnitureLock(index);
        level = index + 1;
        var definition = session.CurrentLevel;

        SetStageCamera(index, first);

        if (player != null) levelStartPosition = player.position;
        if (!replaying) SaveCheckpoint(index);

        if (session.State == SessionState.Finished)
        {
            SaveStore.Save.Finished = true;
            var finishedSave = SaveStore.Save;
            if (finishedSave.BestStoryTime <= 0f || session.TotalSeconds < finishedSave.BestStoryTime)
                finishedSave.BestStoryTime = session.TotalSeconds;
            LeaderboardService.Submit(HouseFlippin.Core.Leaderboards.StoryTime, HouseFlippin.Core.Leaderboards.ToCentiseconds(session.TotalSeconds));
            LeaderboardService.Submit(HouseFlippin.Core.Leaderboards.TotalFlips, finishedSave.TotalFlips);
            AchievementService.Check();
            SaveStore.WriteSave();
            var device = InputGlyphs.Current;
            Hud.SetObjective(definition != null ? definition.Objective : string.Empty, 0, 0);
            Hud.ShowFinale(session.TotalSeconds, progression.Level, progression.TotalXp,
                $"{ButtonGlyphs.Retry(device)}: main menu");
            ShowCardButtons(null);
            return;
        }

        Hud.ShowLevelBanner($"Level {level}: {definition.Name}", definition.Objective);
        RefreshObjective();
    }

    /// <summary>The stage's fixed camera, or the follow camera from <see cref="followCameraFromStage"/> on.</summary>
    private void SetStageCamera(int index, bool first)
    {
        if (index >= followCameraFromStage)
            cameraDirector.SetLevelCamera(FollowCamera(), first);
        else if (index < levelCameras.Length && levelCameras[index] != null)
            cameraDirector.SetLevelCamera(levelCameras[index], first);
    }

    private void NoteLevel()
    {
        var save = SaveStore.Save;
        if (progression.Level > save.PlayerLevel)
        {
            save.PlayerLevel = progression.Level;
            LeaderboardService.Submit(HouseFlippin.Core.Leaderboards.HighestLevel, save.PlayerLevel);
        }
        AchievementService.Check();
    }

    private void OnAchievement(AchievementDef achievement)
    {
        Hud.ShowHint($"<color=#FFD133>Achievement unlocked:</color> {achievement.Name}\n<size=75%>{achievement.Description}</size>", 3.5f);
        Juice?.PlaySuccess();
    }

    /// <summary>Saves where a stage starts (size, XP and position) so Story Mode's Continue can resume there.</summary>
    private void SaveCheckpoint(int stage)
    {
        var save = SaveStore.Save;
        Vector3 at = player != null ? player.position : Vector3.zero;
        if (spawnPoints != null && stage >= 0 && stage < spawnPoints.Length && spawnPoints[stage] != null)
            at = spawnPoints[stage].position;
        save.ReachStage(stage, progression.Level, progression.Xp, at.x, at.y + 0.5f, at.z);
        save.PlayerLevel = Mathf.Max(save.PlayerLevel, progression.Level);
        save.TotalXp = System.Math.Max(save.TotalXp, progression.TotalXp);
        AchievementService.Check();
        SaveStore.WriteSave();
    }

    private void RefreshObjective()
    {
        var definition = session.CurrentLevel;
        if (definition == null || session.State == SessionState.Finished) return;
        var flips = session.Flips;
        Hud.SetChecklist(ObjectiveChecklist.Build(definition, flips.CountFor));
    }

    private void OnTimeUp()
    {
        TimeController.Instance.Paused = true;
        Juice?.PlayFail();
        var device = InputGlyphs.Current;
        Hud.ShowTimeUp($"{ButtonGlyphs.Retry(device)}: try again          {ButtonGlyphs.Pause(device)}: menu");
        ShowCardButtons(RetryStage);
    }

    /// <summary>Time's up in Story Mode: the same stage again, from where it started.</summary>
    private void RetryStage()
    {
        if (session.State != SessionState.TimeUp) return;
        TimeController.Instance.Paused = false;
        Hud.HideCard();
        SetPlayerControl(true);
        session.RetryLevel();
        RefreshObjective();
        if (session.State == SessionState.LevelComplete && !showingResult) StartCoroutine(ShowResultsAndAdvance());
    }

    private void HandleMenuInput()
    {
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        bool retry = (keyboard != null && keyboard.rKey.wasPressedThisFrame) || (gamepad != null && gamepad.buttonNorth.wasPressedThisFrame) ||
                     TouchControls.ConsumeRetry();
        bool menu = PausePressed();

        if (IsOnline) return; // the results card's buttons decide what's next
        if (IsTimeAttack)
        {
            if (!timeAttack.IsOver) return;
            if (retry) GameFlow.RunAgain();
            else if (menu) GameFlow.ToMainMenu();
            return;
        }

        if (session.State == SessionState.TimeUp)
        {
            if (retry)
            {
                RetryStage();
            }
            else if (menu && Time.frameCount != resumedFrame)
            {
                OpenPause();
            }
        }
        else if (session.State == SessionState.Finished && (retry || menu))
        {
            GameFlow.ToMainMenu();
        }
    }

    private static bool PausePressed()
    {
        return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
               (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame) ||
               TouchControls.ConsumePause();
    }

    /// <summary>The Starter Assets sample joysticks are replaced by TouchControls.</summary>
    private static void HideStarterAssetsJoysticks()
    {
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
        {
            if (canvas.name.StartsWith("UI_Canvas_StarterAssetsInputs")) canvas.gameObject.SetActive(false);
        }
    }

    private void CheckFall()
    {
        if (player == null && !FindPlayer()) return;
        if (player.position.y > fallResetHeight) return;

        int index = Mathf.Clamp(session.LevelIndex, 0, spawnPoints.Length - 1);
        Vector3 target = IsTimeAttack ? timeAttackSpawn
            : spawnPoints.Length > 0 && spawnPoints[index] != null ? spawnPoints[index].position : levelStartPosition;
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
        if (player.GetComponent<PlayerLook>() == null) player.gameObject.AddComponent<PlayerLook>();
        if (player.GetComponent<PlayerPet>() == null) player.gameObject.AddComponent<PlayerPet>();
        return true;
    }

    public CanFlip Flipper
    {
        get
        {
            if (flipper == null && player != null) flipper = player.GetComponent<CanFlip>();
            return flipper;
        }
    }

    public FlipJuice Juice
    {
        get
        {
            if (juice == null && player != null) juice = player.GetComponent<FlipJuice>();
            return juice;
        }
    }
}
