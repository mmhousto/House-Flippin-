using System;
using System.Collections.Generic;
using HouseFlippin.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Title screen, main menu, level select, options, stats and the pause menu.
/// Built in code at runtime like the HUD, so the scene needs no setup.
/// Works with mouse, keyboard and gamepad (uGUI navigation). Uses unscaled time.
/// </summary>
public class FrontEnd : MonoBehaviour
{
    private static readonly Color Panel = new Color(0.07f, 0.08f, 0.15f, 0.9f);
    private static readonly Color ButtonNormal = new Color(0.14f, 0.16f, 0.28f, 0.95f);
    private static readonly Color ButtonSelected = new Color(0.25f, 0.55f, 1f, 1f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.2f);

    private RectTransform root;
    private Image dim;
    private RectTransform current;
    private RectTransform liveScreen;
    private Action reopenLive;

    // A purchase finishing (or an achievement) can unlock a character while its screen (or the Store) is open.
    private void OnEnable()
    {
        Store.Changed += RefreshLive;
        AchievementService.Unlocked += OnAchievementUnlocked;
    }

    private void OnDisable()
    {
        Store.Changed -= RefreshLive;
        AchievementService.Unlocked -= OnAchievementUnlocked;
    }

    private void OnAchievementUnlocked(AchievementDef _) => RefreshLive();

    private void RefreshLive()
    {
        if (current != null && current == liveScreen) reopenLive?.Invoke();
    }
    private Action onBack;
    /// <summary>LB / RB on a one-at-a-time screen (kids, pets, leaderboards).</summary>
    private Action<int> pageStep;
    private int openedFrame;
    private TextMeshProUGUI footer;
    private DeviceFamily footerFamily = (DeviceFamily)(-1);
    private Func<int, LevelDefinition> stageAt;
    private int stageCount;

    /// <summary>True while any menu is showing.</summary>
    public bool IsOpen => current != null;

    /// <summary>Raised when the pause menu is closed with Resume or Back.</summary>
    public event Action Resumed;

    /// <summary>Played for every menu button, step and back (the Effects volume). Set by the GameManager.</summary>
    public static AudioClip ClickSound;

    private static AudioSource clickSource;

    /// <summary>The menu click. Menus are open while the game is paused, so it ignores the listener pause.</summary>
    private static void Click()
    {
        if (ClickSound == null || clickSource == null) return;
        clickSource.PlayOneShot(ClickSound, SaveStore.Settings.SfxVolume);
    }

    public static FrontEnd Create(Func<int, LevelDefinition> stageAt, int stageCount)
    {
        var go = new GameObject("Front End", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var frontEnd = go.AddComponent<FrontEnd>();
        clickSource = go.AddComponent<AudioSource>();
        clickSource.playOnAwake = false;
        clickSource.spatialBlend = 0f;
        clickSource.ignoreListenerPause = true;
        frontEnd.stageAt = stageAt;
        frontEnd.stageCount = stageCount;
        frontEnd.Build();
        EnsureEventSystem();
        return frontEnd;
    }

    private void Build()
    {
        root = (RectTransform)transform;
        dim = NewImage("Dim", root, new Color(0f, 0f, 0f, 0.55f));
        Stretch(dim.rectTransform);
        footer = NewText("Footer", root, 28, TextAlignmentOptions.Bottom);
        Anchor(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1600f, 44f), new Vector2(0.5f, 0f));
        footer.color = new Color(1f, 1f, 1f, 0.7f);
        SetVisible(false);
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        DontDestroyOnLoad(go);
    }

    // ---------- Screens ----------

    public void ShowTitle(Action onContinue)
    {
        var panel = NewScreen("Title", false);
        // The logo: HOUSE FLIPPIN' stacked over a house that keeps getting flipped.
        TitleLogo.Create(panel, new Vector2(0.5f, 0.6f));
        var tagline = NewText("Tagline", panel, 40, TextAlignmentOptions.Center);
        tagline.text = "One fed-up kid. One very upside-down neighborhood.";
        tagline.color = new Color(1f, 1f, 1f, 0.85f);
        Anchor(tagline.rectTransform, new Vector2(0.5f, 0.35f), Vector2.zero, new Vector2(1400f, 70f));
        var press = NewText("Press", panel, 44, TextAlignmentOptions.Center);
        press.text = TouchControls.LastInputWasTouch ? "Tap to start" : "Press any button";
        Anchor(press.rectTransform, new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(1200f, 80f));
        press.gameObject.AddComponent<Blink>();
        Open(panel, null);
        titleContinue = onContinue;
    }

    private Action titleContinue;

    public void ShowMain(GameManager game)
    {
        var panel = NewScreen("Main Menu", true);
        var column = Column(panel, "HOUSE FLIPPIN'");
        Action main = () => ShowMain(game);
        var play = AddButton(column, "Play", () => ShowPlay(main));
        AddButton(column, "Player", () => ShowPlayer(main));
        if (Store.HasBackend) AddButton(column, "Store", () => ShowStore(main));
        AddButton(column, "Options", () => ShowOptions(main));
        AddButton(column, "Credits", () => ShowCredits(main));
        // Apple's guidelines: iOS apps don't quit themselves (and phones have no use for it).
        if (!Application.isMobilePlatform) AddButton(column, "Quit", GameFlow.Quit);
        Open(panel, null, play);
    }

    /// <summary>Play: the two modes.</summary>
    private void ShowPlay(Action back)
    {
        var panel = NewScreen("Play", true);
        var column = Column(panel, "PLAY");
        Action again = () => ShowPlay(back);
        var story = AddButton(column, "Story Mode", () => ShowStory(again));
        AddButton(column, "Daily Challenge", () => ShowDaily(again));
        AddButton(column, "Time Attack", () => ShowTimeAttack(again));
        AddButton(column, "Frenzy", () => ShowFrenzy(again));
        AddButton(column, "Online Frenzy", () => ShowOnlineMenu(again));
        AddButton(column, "Back", back);
        Open(panel, back, story);
    }

    /// <summary>Player: your kid, your numbers and how you rank.</summary>
    private void ShowPlayer(Action back)
    {
        var panel = NewScreen("Player", true);
        var column = Column(panel, "PLAYER");
        Action again = () => ShowPlayer(back);
        var character = AddButton(column, "Character", () => ShowCharacters(again, null));
        AddButton(column, "Stats", () => ShowStats(again));
        AddButton(column, "Achievements", () => ShowAchievements(again));
        AddButton(column, "Leaderboards", () => ShowLeaderboards(again));
        AddButton(column, "Back", back);
        Open(panel, back, character);
    }

    /// <summary>Credits: the developer, the publisher and every asset the game uses, a page at a time.</summary>
    private void ShowCredits(Action back, int page = 0)
    {
        var sections = Credits.Sections;
        int count = sections.Length;
        page = (page % count + count) % count;
        var section = sections[page];
        var panel = NewScreen("Credits", true);
        var column = CompactColumn(panel, "CREDITS");
        Action<int> step = d => ShowCredits(back, page + d);
        var stepper = Stepper(column, $"<color=#FFD133>{section.Title}</color>", $"{page + 1} / {count}", step);
        var text = NewText("Lines", column, 32, TextAlignmentOptions.Center);
        // Plain text: the credits are data, never markup.
        text.richText = false;
        text.text = string.Join("\n", section.Lines);
        text.textWrappingMode = TextWrappingModes.Normal;
        Size(text, 780f, 520f);
        AddButton(column, "Back", back);
        pageStep = step;
        Open(panel, back, stepper);
    }

    /// <summary>Story Mode: play the stages in order. Each stage cleared is saved, so Continue picks up there.</summary>
    private void ShowStory(Action back)
    {
        var save = SaveStore.Save;
        var panel = NewScreen("Story Mode", true);
        var column = Column(panel, "STORY MODE");
        var about = NewText("About", column, 28, TextAlignmentOptions.Center);
        about.text = "Flip your way from your first home to the SkyScraper.\nYour progress is saved at the start of every stage.";
        about.color = new Color(1f, 1f, 1f, 0.75f);
        Size(about, 760f, 90f);

        Button first = null;
        if (save.HasProgress)
        {
            int stage = ContinueStage(save);
            var level = stageAt(stage);
            first = AddButton(column, $"Continue  <size=70%>({(level != null ? level.Name : "Stage " + (stage + 1))}, Lv {save.Checkpoints[stage].PlayerLevel})</size>",
                () => GameFlow.Play(stage, true));
        }
        var newGame = AddButton(column, "New Game", () =>
        {
            Action pick = () => ShowCharacters(() => ShowStory(back), StartNewGame);
            if (!save.HasProgress) pick();
            else Confirm("Start a new story?\n<size=70%>Your story progress will be replaced. Best times, stats and achievements are kept.</size>",
                pick, () => ShowStory(back));
        });
        first ??= newGame;
        if (HasReplays(save)) AddButton(column, $"Stages  <size=70%>({save.TotalStars} / {StageStars.Possible(Stages())} stars)</size>", () => ShowStages(() => ShowStory(back), ContinueStage(save)));
        AddButton(column, "Back", back);
        Open(panel, back, first);
    }

    private bool HasReplays(SaveData save)
    {
        for (int i = 0; i < stageCount; i++)
            if (StageStars.HasStars(stageAt(i)) && save.CanReplay(i)) return true;
        return false;
    }

    /// <summary>After a replay: Stages, with Back going to Story Mode and on to the main menu.</summary>
    public void ShowStagesFromReplay(GameManager game, int stage)
    {
        Action main = () => ShowMain(game);
        Action play = () => ShowPlay(main);
        ShowStages(() => ShowStory(play), stage);
    }

    private LevelDefinition[] Stages()
    {
        var stages = new LevelDefinition[stageCount];
        for (int i = 0; i < stageCount; i++) stages[i] = stageAt(i);
        return stages;
    }

    /// <summary>
    /// Replay any stage you've reached, from its checkpoint, for a better time and more stars. One star for a
    /// clear, two and three for beating the stage's target times (StageStars.Targets).
    /// </summary>
    private void ShowStages(Action back, int index)
    {
        var save = SaveStore.Save;
        var playable = new List<int>();
        for (int i = 0; i < stageCount; i++)
            if (StageStars.HasStars(stageAt(i)) && save.CanReplay(i)) playable.Add(i);
        if (playable.Count == 0) { back(); return; }
        int at = playable.IndexOf(index);
        if (at < 0) at = 0;
        int count = playable.Count;
        int stage = playable[at];
        var level = stageAt(stage);

        var panel = NewScreen("Stages", true);
        var column = Column(panel, "STAGES");
        Action<int> step = d => ShowStages(back, playable[((at + d) % count + count) % count]);
        var stepper = Stepper(column, $"Level {stage + 1}: {SafeName(level.Name)}", $"{at + 1} / {count}", step);

        int stars = save.StarsFor(stage);
        StarRow.Create(column, 84f).Set(stars);
        float best = save.BestTime(stage);
        var info = NewText("Info", column, 30, TextAlignmentOptions.Center);
        string next = stars < StageStars.Max
            ? $"\n<size=85%><color=#FFFFFFAA>{StageStars.Describe(stars)}. {stars + 1} stars: clear it in {LevelTimer.Format(StageStars.TimeFor(level, stars + 1))}</color></size>"
            : $"\n<size=85%><color=#FFD133>{StageStars.Describe(stars)}. Perfect!</color></size>";
        info.text = $"{SafeName(level.Objective)}\nBest time  <color=#FFD133>{(best > 0f ? LevelTimer.Format(best) : "--:--")}</color>  of {LevelTimer.Format(level.TimeLimitSeconds)}{next}";
        info.textWrappingMode = TextWrappingModes.Normal;
        Size(info, 780f, 200f);

        var total = NewText("Total", column, 28, TextAlignmentOptions.Center);
        total.text = $"Stars  <color=#FFD133>{save.TotalStars} / {StageStars.Possible(Stages())}</color>{NextTwistHint(save.TotalStars)}";
        total.textWrappingMode = TextWrappingModes.Normal;
        Size(total, 780f, 90f);

        AddButton(column, "Play", () => GameFlow.Replay(stage));
        AddButton(column, "Back", back);
        pageStep = step;
        Open(panel, back, stepper);
    }

    private static string NextTwistHint(int stars)
    {
        foreach (var twist in Twists.All)
            if (stars < twist.StarsToUnlock)
                return $"\n<size=85%><color=#FFFFFFAA>{twist.StarsToUnlock} stars unlocks the {twist.Name} twist</color></size>";
        return "\n<size=85%><color=#FFFFFFAA>Every twist unlocked!</color></size>";
    }

    /// <summary>Time Attack: the whole town, a few minutes, as many points as you can.</summary>
    private void ShowTimeAttack(Action back)
    {
        var save = SaveStore.Save;
        float seconds = GameManager.Instance != null ? GameManager.Instance.timeAttackSeconds : TimeAttackRun.DefaultSeconds;
        ShowRunScreen("TIME ATTACK", back, () => ShowTimeAttack(back),
            $"Start at Lv 1 with every house unlocked.\nFlip as much as you can in {LevelTimer.Format(seconds)}. Combos score more!",
            save.BestTimeAttack, twists => RunRules.TimeAttack(seconds, twists));
    }

    /// <summary>Frenzy: start bigger at Level 4, two minutes, and flipped buildings come back.</summary>
    private void ShowFrenzy(Action back)
    {
        ShowRunScreen("FRENZY", back, () => ShowFrenzy(back),
            $"Start at Level {RunRules.FrenzyStartStage + 1}, Lv {RunRules.FrenzyStartLevel}. {LevelTimer.Format(RunRules.FrenzySeconds)} on the clock.\nFlipped buildings come back after {RunRules.RespawnSeconds:0} seconds, so keep flipping!",
            SaveStore.Save.BestFrenzy, RunRules.Frenzy);
    }

    /// <summary>The Time Attack and Frenzy screen: what it is, the best score, the twists and Start.</summary>
    private void ShowRunScreen(string heading, Action back, Action again, string about, long best, Func<Twist, RunRules> rules)
    {
        var settings = SaveStore.Settings;
        var save = SaveStore.Save;
        var twists = Twists.Unlocked(settings.Twists, save.TotalStars);
        var panel = NewScreen(heading, true);
        var column = Column(panel, heading);
        var aboutText = NewText("About", column, 28, TextAlignmentOptions.Center);
        aboutText.text = about;
        aboutText.color = new Color(1f, 1f, 1f, 0.75f);
        aboutText.textWrappingMode = TextWrappingModes.Normal;
        Size(aboutText, 780f, 110f);
        var bestText = NewText("Best", column, 36, TextAlignmentOptions.Center);
        bestText.text = best > 0 ? $"Best score  <color=#FFD133>{best:N0}</color>" : "No score yet";
        Size(bestText, 760f, 60f);
        var start = AddButton(column, "Start", () => GameFlow.Run(rules(twists)));
        bool anyUnlocked = Twists.Unlocked((Twist)~0, save.TotalStars) != Twist.None;
        var twistButton = AddButton(column, $"Twists: <color=#FFD133>{Twists.Label(twists)}</color>", () => ShowTwists(again));
        if (!anyUnlocked)
        {
            twistButton.interactable = false;
            twistButton.GetComponentInChildren<TextMeshProUGUI>().text = $"<color=#FFFFFF88>Twists: earn {Twists.All[0].StarsToUnlock} stars in Story Mode</color>";
        }
        if (twists != Twist.None)
        {
            var note = NewText("Note", column, 24, TextAlignmentOptions.Center);
            note.text = "<color=#FFFFFFAA>Runs with twists are just for fun: no best score or leaderboard.</color>";
            Size(note, 780f, 40f);
        }
        AddButton(column, "Back", back);
        Open(panel, back, start);
    }

    // ---------- Online Frenzy ----------

    /// <summary>The Online Frenzy screen: the lobby while in a match, otherwise Quick Match / Host / Join.</summary>
    public void ShowOnline(GameManager game)
    {
        Action main = () => ShowMain(game);
        if (OnlineFrenzy.IsOnline) ShowLobby(main);
        else ShowOnlineMenu(main);
    }

    private void ShowOnlineMenu(Action back)
    {
        var online = OnlineFrenzy.GetOrCreate();
        if (online.Status == OnlineFrenzy.State.Connected) { ShowLobby(back); return; }
        if (online.Status == OnlineFrenzy.State.Connecting) { ShowConnecting(back); return; }
        var panel = NewScreen("Online Frenzy", true);
        var column = Column(panel, "ONLINE FRENZY");
        var about = NewText("About", column, 28, TextAlignmentOptions.Center);
        about.text = $"Up to {OnlineRules.MaxPlayers} players, one town, {LevelTimer.Format(RunRules.FrenzySeconds)}.\nMost points wins!";
        about.color = new Color(1f, 1f, 1f, 0.75f);
        Size(about, 780f, 90f);
        if (!string.IsNullOrEmpty(online.LastError))
        {
            var error = NewText("Error", column, 28, TextAlignmentOptions.Center);
            error.richText = false;
            error.text = online.LastError;
            error.color = new Color(1f, 0.45f, 0.4f);
            Size(error, 780f, 80f);
        }
        Action again = () => ShowOnlineMenu(back);
        var quick = AddButton(column, "Quick Match", () => Connect(online.QuickMatch, back));
        AddButton(column, "Host Game", () => Connect(online.Host, back));
        AddButton(column, "Join with Code", () => ShowJoinCode(again, back));
        AddButton(column, "Back", back);
        Open(panel, back, quick);
    }

    private void Connect(Func<System.Threading.Tasks.Task> start, Action back)
    {
        _ = start();
        ShowConnecting(back);
    }

    /// <summary>Connecting: moves on by itself to the lobby, or back with what went wrong.</summary>
    private void ShowConnecting(Action back)
    {
        var online = OnlineFrenzy.GetOrCreate();
        if (online.Status == OnlineFrenzy.State.Connected) { ShowLobby(back); return; }
        if (online.Status == OnlineFrenzy.State.Offline) { ShowOnlineMenu(back); return; }
        var panel = NewScreen("Connecting", true);
        var column = Column(panel, "ONLINE FRENZY");
        var text = NewText("Connecting", column, 40, TextAlignmentOptions.Center);
        text.text = "Connecting...";
        Size(text, 760f, 120f);
        Action cancel = () => { _ = online.Leave(); ShowOnlineMenu(back); };
        var cancelButton = AddButton(column, "Cancel", cancel);
        Watch(panel, () => ShowConnecting(back));
        Open(panel, cancel, cancelButton);
    }

    /// <summary>
    /// Join with Code: type on a keyboard or phone keyboard, or pick letters on the on-screen keys with a
    /// controller (or mouse or touch). With a controller, the left face button rubs out and the top one joins.
    /// </summary>
    private void ShowJoinCode(Action back, Action menuBack)
    {
        var panel = NewScreen("Join with Code", true);
        var column = CompactColumn(panel, "JOIN WITH CODE");
        var device = InputGlyphs.Current;
        bool pad = device != DeviceFamily.Keyboard && device != DeviceFamily.Touch;
        var hint = NewText("Hint", column, 26, TextAlignmentOptions.Center);
        hint.text = pad
            ? $"Pick the code your friend sees in their lobby.\n{ButtonGlyphs.Erase(device)}: delete      {ButtonGlyphs.Retry(device)}: join"
            : "Type the code your friend sees in their lobby.";
        hint.color = new Color(1f, 1f, 1f, 0.75f);
        Size(hint, 780f, pad ? 76f : 44f);
        var field = AddInputField(column, "ABC123");
        Action join = () =>
        {
            if (OnlineFrenzy.CleanCode(field.text) == null) { Shake(field.transform); return; }
            Connect(() => OnlineFrenzy.GetOrCreate().Join(field.text), menuBack);
        };
        Action erase = () => { if (field.text.Length > 0) field.text = field.text.Substring(0, field.text.Length - 1); };
        var firstKey = CodeKeys(column, c => { if (field.text.Length < field.characterLimit) field.text += c; }, erase);
        AddButton(column, "Join", join);
        field.onSubmit.AddListener(_ => join());
        AddButton(column, "Back", back);
        var shortcuts = panel.gameObject.AddComponent<PadShortcuts>();
        shortcuts.Erase = erase;
        shortcuts.Submit = join;
        shortcuts.Typing = () => field.isFocused; // a keyboard typing in the box uses its own keys
        Open(panel, back, pad ? firstKey : field);
    }

    /// <summary>On-screen keys for a join code: digits, then letters in keyboard order, and delete. Returns the first key.</summary>
    private static Selectable CodeKeys(RectTransform column, Action<char> type, Action erase)
    {
        string[] rows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
        var grid = NewChild("Keys", column);
        var element = grid.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 760f;
        element.preferredHeight = rows.Length * 70f;
        Selectable first = null;
        for (int r = 0; r < rows.Length; r++)
        {
            string row = rows[r];
            int count = row.Length + (r == rows.Length - 1 ? 2 : 0); // the last row ends with a wide delete key
            float x0 = -(count * 72f) / 2f + 36f;
            for (int i = 0; i < row.Length; i++)
            {
                char c = row[i];
                var key = KeyButton(grid, c.ToString(), new Vector2(x0 + i * 72f, (rows.Length / 2f - r - 0.5f) * 70f), 64f, () => type(c));
                if (first == null) first = key;
            }
            if (r == rows.Length - 1)
                KeyButton(grid, "DEL", new Vector2(x0 + (row.Length + 0.5f) * 72f, (rows.Length / 2f - r - 0.5f) * 70f), 136f, erase);
        }
        return first;
    }

    private static Button KeyButton(RectTransform parent, string label, Vector2 position, float width, Action onClick)
    {
        var image = NewImage(label, parent, Color.white);
        image.sprite = ProceduralSprites.RoundedRect;
        image.type = Image.Type.Sliced;
        image.raycastTarget = true;
        Anchor(image.rectTransform, new Vector2(0.5f, 0.5f), position, new Vector2(width, 62f));
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = Colors();
        button.onClick.AddListener(() => { Click(); onClick(); });
        var text = NewText("Label", image.rectTransform, 32, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.text = label;
        return button;
    }

    private void Shake(Transform target) => StartCoroutine(ShakeRoutine(target));

    private static System.Collections.IEnumerator ShakeRoutine(Transform target)
    {
        var rt = (RectTransform)target;
        Vector2 start = rt.anchoredPosition;
        for (float t = 0f; t < 0.3f && rt != null; t += Time.unscaledDeltaTime)
        {
            rt.anchoredPosition = start + new Vector2(Mathf.Sin(t * 60f) * 12f * (1f - t / 0.3f), 0f);
            yield return null;
        }
        if (rt != null) rt.anchoredPosition = start;
    }

    /// <summary>Controller shortcuts on the code screen: the left face button rubs out, the top one joins.</summary>
    private sealed class PadShortcuts : MonoBehaviour
    {
        public Action Erase, Submit;
        public Func<bool> Typing;

        private void Update()
        {
            var pad = Gamepad.current;
            if (pad == null || (Typing != null && Typing())) return;
            if (pad.buttonWest.wasPressedThisFrame) { Click(); Erase?.Invoke(); }
            else if (pad.buttonNorth.wasPressedThisFrame) { Click(); Submit?.Invoke(); }
        }
    }

    /// <summary>The lobby: the code to share (Host Game), who's in, and Start for the host.</summary>
    private void ShowLobby(Action back)
    {
        var online = OnlineFrenzy.Instance;
        if (online == null || online.Status != OnlineFrenzy.State.Connected) { ShowOnlineMenu(back); return; }
        var panel = NewScreen("Lobby", true);
        var column = Column(panel, "LOBBY");
        var code = NewText("Code", column, 40, TextAlignmentOptions.Center);
        code.text = !string.IsNullOrEmpty(online.JoinCode)
            ? $"Code  <color=#FFD133>{online.JoinCode}</color>" // letters and digits only (checked when joining)
            : online.IsHost ? "Waiting for players to join..." : "Quick Match";
        Size(code, 760f, 70f);

        var list = NewText("Players", column, 36, TextAlignmentOptions.Center);
        var names = new System.Text.StringBuilder();
        foreach (var p in online.Players)
        {
            if (names.Length > 0) names.Append('\n');
            string name = PlayerNames.Sanitize(p.Name); // someone else's text: plain letters only, no tags
            names.Append(online.IsMe(p) ? $"<color=#FFD133>{name}</color>" : p.Waiting ? $"<color=#FFFFFF77>{name} (reconnecting)</color>" : name);
        }
        if (names.Length == 0) names.Append("<color=#FFFFFF88>Joining...</color>");
        list.text = names.ToString();
        Size(list, 760f, 60f * OnlineRules.MaxPlayers);

        Action leave = () => { _ = online.Leave(); ShowOnlineMenu(back); };
        Selectable first;
        if (online.Migrating)
        {
            var wait = NewText("Wait", column, 28, TextAlignmentOptions.Center);
            wait.text = "<color=#FFD133>The host left. Switching to a new host...</color>";
            Size(wait, 760f, 50f);
            first = null;
        }
        else if (online.IsHost)
        {
            bool enough = online.Players.Count >= 2;
            var start = AddButton(column, enough ? "Start" : "Start (needs 2 players)", online.StartMatch);
            start.interactable = enough;
            first = start;
        }
        else
        {
            var wait = NewText("Wait", column, 28, TextAlignmentOptions.Center);
            wait.text = "<color=#FFFFFFAA>The host starts the match.</color>";
            Size(wait, 760f, 50f);
            first = null;
        }
        var leaveButton = AddButton(column, "Leave", leave);
        if (first == null || !first.interactable) first = leaveButton;
        Watch(panel, () => ShowLobby(back));
        Open(panel, leave, first);
    }

    /// <summary>Pause in an online match: the match goes on, so there's no Restart.</summary>
    public void ShowOnlinePause(Action leave)
    {
        var panel = NewScreen("Pause", true);
        var column = Column(panel, "MENU");
        var note = NewText("Note", column, 28, TextAlignmentOptions.Center);
        note.text = "<color=#FFFFFFAA>The match keeps going while this is open.</color>";
        Size(note, 760f, 50f);
        var resume = AddButton(column, "Resume", Resume);
        AddButton(column, "Options", () => ShowOptions(() => ShowOnlinePause(leave)));
        AddButton(column, "Leave Match", () => Confirm("Leave the match?", leave, () => ShowOnlinePause(leave)));
        Open(panel, Resume, resume);
    }

    /// <summary>Rebuilds a screen when the online match changes (players come and go, connected, refused).</summary>
    private void Watch(RectTransform screen, Action rebuild)
    {
        var watcher = screen.gameObject.AddComponent<OnlineWatcher>();
        watcher.Rebuild = () => { if (current == screen) rebuild(); };
    }

    private sealed class OnlineWatcher : MonoBehaviour
    {
        public Action Rebuild;
        private OnlineFrenzy online;

        private void OnEnable()
        {
            online = OnlineFrenzy.Instance;
            if (online != null) online.Changed += Fire;
        }

        private void OnDisable()
        {
            if (online != null) online.Changed -= Fire;
        }

        private void Fire()
        {
            if (this != null && isActiveAndEnabled) Rebuild?.Invoke();
        }
    }

    /// <summary>A text box for a join code: letters and digits, upper case, up to 12.</summary>
    private static TMP_InputField AddInputField(RectTransform column, string placeholder)
    {
        var image = NewImage("Input", column, Color.white);
        image.sprite = ProceduralSprites.RoundedRect;
        image.type = Image.Type.Sliced;
        image.raycastTarget = true;
        var element = image.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 640f;
        element.preferredHeight = 96f;
        var area = NewChild("Text Area", image.rectTransform);
        Stretch(area);
        area.offsetMin = new Vector2(24f, 8f);
        area.offsetMax = new Vector2(-24f, -8f);
        area.gameObject.AddComponent<RectMask2D>();
        var hint = NewText("Placeholder", area, 48, TextAlignmentOptions.Center);
        Stretch(hint.rectTransform);
        hint.text = placeholder;
        hint.color = new Color(1f, 1f, 1f, 0.3f);
        hint.textWrappingMode = TextWrappingModes.NoWrap;
        var text = NewText("Text", area, 48, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.richText = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        var field = image.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = image;
        field.colors = Colors();
        field.textViewport = area;
        field.textComponent = text;
        field.placeholder = hint;
        field.richText = false;
        field.characterLimit = 12;
        field.contentType = TMP_InputField.ContentType.Alphanumeric;
        field.onValidateInput = (s, i, c) => char.IsLetterOrDigit(c) && c < 128 ? char.ToUpperInvariant(c) : '\0';
        field.fontAsset = text.font;
        field.pointSize = 48f;
        return field;
    }

    /// <summary>Turn twists on and off. Locked ones say how many stars they need.</summary>
    private void ShowTwists(Action back)
    {
        var settings = SaveStore.Settings;
        int stars = SaveStore.Save.TotalStars;
        var panel = NewScreen("Twists", true);
        var column = CompactColumn(panel, "TWISTS");
        Selectable first = null;
        foreach (var def in Twists.All)
        {
            var twist = def.Twist;
            if (!Twists.IsUnlocked(twist, stars))
            {
                var locked = AddButton(column, $"<color=#FFFFFF88>{def.Name}  <size=70%>({def.StarsToUnlock} stars, you have {stars})</size></color>", null);
                locked.interactable = false;
                continue;
            }
            var toggle = AddToggle(column, def.Name, (settings.Twists & twist) != 0, on =>
            {
                settings.Twists = on ? settings.Twists | twist : settings.Twists & ~twist;
                SaveStore.WriteSettings();
            });
            first ??= toggle;
        }
        var about = NewText("About", column, 24, TextAlignmentOptions.Center);
        about.text = "<color=#FFFFFFAA>" + string.Join("\n", Array.ConvertAll(Twists.All, t => $"{t.Name}: {t.Description}")) + "</color>";
        about.textWrappingMode = TextWrappingModes.Normal;
        Size(about, 780f, 170f);
        var backButton = AddButton(column, "Back", back);
        Open(panel, back, first ?? backButton);
    }

    /// <summary>The Daily Challenge: today's rules, the goal, your streak and today's best.</summary>
    private void ShowDaily(Action back)
    {
        var save = SaveStore.Save;
        var now = DateTime.UtcNow;
        int today = DailyChallenge.DayNumber(now);
        var rules = DailyChallenge.For(today);
        var start = stageAt(Mathf.Clamp(rules.StartStage, 0, Mathf.Max(0, stageCount - 1)));

        var panel = NewScreen("Daily Challenge", true);
        var column = Column(panel, "DAILY CHALLENGE");
        var about = NewText("About", column, 30, TextAlignmentOptions.Center);
        about.text =
            $"<color=#FFFFFFAA>{DailyChallenge.DateOf(today):d MMMM yyyy}</color>\n" +
            $"Start at Level {rules.StartStage + 1}{(start != null ? ": " + SafeName(start.Name) : "")}, Lv {rules.StartLevel}\n" +
            $"Twist: <color=#FFD133>{Twists.Label(rules.Twists)}</color>\n" +
            $"Goal: flip <color=#FFD133>{rules.FlipGoal}</color> things in {LevelTimer.Format(rules.Seconds)}";
        about.textWrappingMode = TextWrappingModes.Normal;
        Size(about, 780f, 200f);

        bool playedToday = save.DailyDay == today;
        int streak = save.CurrentDailyStreak(today);
        var status = NewText("Status", column, 28, TextAlignmentOptions.Center);
        string todayLine = playedToday
            ? $"Today's best  <color=#FFD133>{save.DailyBest:N0}</color>{(save.DailyGoalMet ? "   <color=#7CFC00>Goal beaten!</color>" : "")}"
            : "Not played yet today";
        var left = DailyChallenge.DateOf(today + 1) - now;
        status.text = $"{todayLine}\nStreak  <color=#FFD133>{streak} day{(streak == 1 ? "" : "s")}</color>   <size=80%><color=#FFFFFFAA>(best {save.BestDailyStreak})</color></size>\n" +
                      $"<size=80%><color=#FFFFFFAA>New challenge in {(int)left.TotalHours}h {left.Minutes:00}m</color></size>";
        status.textWrappingMode = TextWrappingModes.Normal;
        Size(status, 780f, 150f);

        var play = AddButton(column, playedToday ? "Play Again" : "Play", () => GameFlow.Run(rules));
        AddButton(column, "Back", back);
        Open(panel, back, play);
    }

    public void ShowPause(Action restartStage, Action mainMenu)
    {
        var panel = NewScreen("Pause", true);
        var column = Column(panel, "PAUSED");
        var resume = AddButton(column, "Resume", Resume);
        AddButton(column, "Restart Stage", restartStage);
        AddButton(column, "Options", () => ShowOptions(() => ShowPause(restartStage, mainMenu)));
        AddButton(column, "Main Menu", mainMenu);
        if (!Application.isMobilePlatform) AddButton(column, "Quit", GameFlow.Quit);
        Open(panel, Resume, resume);
    }

    public void Close()
    {
        if (rebinding != null) rebinding.Cancel();
        StopAllCoroutines();
        rebindPending = false;
        SetUiInput(true);
        if (current != null) Destroy(current.gameObject);
        current = null;
        onBack = null;
        pageStep = null;
        CharacterPreview.HideAll();
        SetVisible(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private void Resume()
    {
        Close();
        Resumed?.Invoke();
    }

    private static void StartNewGame()
    {
        SaveStore.NewGame();
        GameFlow.Play(0, false);
    }

    private static int ContinueStage(SaveData save)
    {
        int stage = Mathf.Max(0, save.HighestStage);
        // If the furthest stage is the finale, continue from the last real stage.
        var gm = GameManager.Instance;
        if (gm != null && gm.Session != null)
        {
            var level = gm.Session.LevelAt(stage);
            while (stage > 0 && (level == null || level.IsFinale || !save.IsUnlocked(stage)))
                level = gm.Session.LevelAt(--stage);
        }
        return stage;
    }

    private void ShowOptions(Action back)
    {
        var s = SaveStore.Settings;
        var panel = NewScreen("Options", true);
        var column = Column(panel, "OPTIONS");
        Selectable first = AddSlider(column, "Master volume", s.MasterVolume, v => { s.MasterVolume = v; SaveStore.ApplySettings(); });
        AddSlider(column, "Music volume", s.MusicVolume, v => { s.MusicVolume = v; SaveStore.ApplySettings(); });
        AddSlider(column, "Effects volume", s.SfxVolume, v => { s.SfxVolume = v; SaveStore.ApplySettings(); });
        AddSlider(column, "Brightness", (s.Brightness + 1f) * 0.5f, v => { s.Brightness = v * 2f - 1f; SaveStore.ApplySettings(); });
        if (SaveStore.SupportsFullscreenToggle || Application.isEditor)
            AddToggle(column, "Fullscreen", s.Fullscreen, v => { s.Fullscreen = v; SaveStore.ApplySettings(); });
        Action leave = () =>
        {
            SaveStore.WriteSettings();
            back();
        };
        AddButton(column, "Accessibility", () =>
        {
            SaveStore.WriteSettings();
            ShowAccessibility(() => ShowOptions(back));
        });
        AddButton(column, "Controls", () =>
        {
            SaveStore.WriteSettings();
            ShowControls(() => ShowOptions(back), 0, null);
        });
        AddButton(column, "Back", leave);
        Open(panel, leave, first);
    }

    private void ShowAccessibility(Action back)
    {
        var s = SaveStore.Settings;
        var panel = NewScreen("Accessibility", true);
        var column = Column(panel, "ACCESSIBILITY");
        Selectable first = AddToggle(column, "Screen shake", s.ScreenShake, v => { s.ScreenShake = v; SaveStore.ApplySettings(); });
        AddToggle(column, "Screen flashes", s.ScreenFlashes, v => { s.ScreenFlashes = v; SaveStore.ApplySettings(); });
        AddToggle(column, "Hold to flip", s.HoldToFlip, v => { s.HoldToFlip = v; SaveStore.ApplySettings(); });
        var note = NewText("Note", column, 26, TextAlignmentOptions.Center);
        note.text = "Hold to flip: keep the flip button down for a moment,\nso a stray press doesn't launch anything.";
        note.color = new Color(1f, 1f, 1f, 0.7f);
        note.gameObject.AddComponent<LayoutElement>().preferredHeight = 90f;
        Action leave = () =>
        {
            SaveStore.WriteSettings();
            back();
        };
        AddButton(column, "Back", leave);
        Open(panel, leave, first);
    }

    // ---------- Controls (rebinding) ----------

    private InputActionRebindingExtensions.RebindingOperation rebinding;
    private bool rebindPending;
    private int rebindEndedFrame = -10;

    private bool Rebinding => rebindPending || rebinding != null;

    private void ShowControls(Action back, int selectSlot, string message)
    {
        var panel = NewScreen("Controls", true);
        var column = Column(panel, "CONTROLS");
        var family = InputGlyphs.Current;
        var pad = family == DeviceFamily.Keyboard || family == DeviceFamily.Touch ? DeviceFamily.Xbox : family;

        var status = NewText("Status", column, 30, TextAlignmentOptions.Center);
        status.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;
        status.text = message ?? "Pick a control, then press the new key or button.";
        status.color = message != null ? Gold : new Color(1f, 1f, 1f, 0.75f);

        var header = Row(column, string.Empty);
        header.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        header.GetComponent<LayoutElement>().preferredHeight = 40f;
        SlotLabel(header, "Keyboard", -250f);
        SlotLabel(header, "Controller", -20f);

        Selectable select = null;
        var slots = ControlBindings.Slots;
        for (int i = 0; i < slots.Length; i += 2)
        {
            var row = Row(column, slots[i].Label);
            // Nothing tints this row (its buttons are separate), so it stays white: use black text on it.
            var rowLabel = row.Find("Label").GetComponent<TextMeshProUGUI>();
            rowLabel.color = Color.black;
            rowLabel.outlineWidth = 0f;
            for (int j = i; j < i + 2 && j < slots.Length; j++)
            {
                var slot = slots[j];
                int index = j;
                string name = ControlBindings.CurrentName(slot, slot.Gamepad ? pad : DeviceFamily.Keyboard);
                var button = SlotButton(row, name, slot.Gamepad ? -20f : -250f, () =>
                {
                    status.text = slot.Gamepad
                        ? $"Press a controller button for {slot.Label}...   (Esc or Start to cancel)"
                        : $"Press a key for {slot.Label}...   (Esc to cancel)";
                    status.color = Gold;
                    StartCoroutine(RebindWhenReleased(slot, result => ShowControls(back, index, result ?? $"{slot.Label} changed.")));
                });
                if (index == selectSlot) select = button;
            }
        }

        AddButton(column, "Reset to defaults", () =>
        {
            ControlBindings.ResetAll();
            ShowControls(back, 0, "Controls reset.");
        });
        AddButton(column, "Back", back);
        Open(panel, back, select);
    }

    private System.Collections.IEnumerator RebindWhenReleased(ControlBindings.Slot slot, Action<string> done)
    {
        rebindPending = true;
        SetUiInput(false);
        // Let go of the button that picked this control first, so it isn't taken as the answer.
        float until = Time.unscaledTime + 0.15f;
        while (Time.unscaledTime < until || AnyButtonHeld()) yield return null;
        rebindPending = false;
        rebinding = ControlBindings.Rebind(slot, message =>
        {
            rebinding = null;
            rebindEndedFrame = Time.frameCount;
            SetUiInput(true);
            done(message);
        });
        if (rebinding == null)
        {
            SetUiInput(true);
            rebindEndedFrame = Time.frameCount;
        }
    }

    /// <summary>Stops menus reacting to input while a new binding is being read.</summary>
    private void SetUiInput(bool on)
    {
        var raycaster = GetComponent<GraphicRaycaster>();
        if (raycaster != null) raycaster.enabled = on;
        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = on;
    }

    private static bool AnyButtonHeld()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.isPressed) return true;
        if (Mouse.current != null && (Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed)) return true;
        foreach (var pad in Gamepad.all)
            foreach (var control in pad.allControls)
                if (control is ButtonControl button && !button.synthetic && button.isPressed) return true;
        return false;
    }

    private static void SlotLabel(RectTransform row, string text, float right)
    {
        var label = NewText(text, row, 26, TextAlignmentOptions.Center);
        Anchor(label.rectTransform, new Vector2(1f, 0.5f), new Vector2(right, 0f), new Vector2(210f, 40f), new Vector2(1f, 0.5f));
        label.text = text;
        label.color = new Color(1f, 1f, 1f, 0.6f);
    }

    private static Button SlotButton(RectTransform row, string label, float right, Action onClick)
    {
        var image = NewImage(label, row, Color.white);
        image.sprite = ProceduralSprites.RoundedRect;
        image.type = Image.Type.Sliced;
        image.raycastTarget = true;
        Anchor(image.rectTransform, new Vector2(1f, 0.5f), new Vector2(right, 0f), new Vector2(210f, 64f), new Vector2(1f, 0.5f));
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = Colors();
        button.onClick.AddListener(() => { Click(); onClick(); });
        var text = NewText("Label", image.rectTransform, 32, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.text = label;
        return button;
    }

    /// <summary>
    /// Character select: one kid at a time, name on top and the turning 3D model below it.
    /// Step with the arrows, left / right on the name, LB / RB, or a swipe across the model.
    /// An unlocked kid can be chosen; a locked one says how to unlock it, or offers the store.
    /// With <paramref name="next"/> (New Game) the bottom row is Start and Back; without it, just Back.
    /// </summary>
    private void ShowCharacters(Action back, Action next, string viewId = null, bool focusPet = false)
    {
        var s = SaveStore.Settings;
        var save = SaveStore.Save;
        var store = Store.Entitlements;
        // The settings can name a locked character (an edited file); the default is used instead.
        var chosen = CharacterUnlocks.Playable(s.Character, save, store);
        var view = viewId != null ? CharacterCatalog.Get(viewId) : chosen;
        int index = CharacterCatalog.IndexOf(view.Id);
        int count = CharacterCatalog.All.Length;
        bool unlocked = CharacterUnlocks.IsUnlocked(view, save, store);
        bool isChosen = view == chosen;

        var panel = NewScreen("Character", true);
        var column = CompactColumn(panel, next != null ? "PICK YOUR KID" : "CHARACTER");
        Action<int> step = d => ShowCharacters(back, next, CharacterCatalog.All[(index + d + count) % count].Id);

        string color = ColorUtility.ToHtmlStringRGB(new Color(view.Body.R, view.Body.G, view.Body.B));
        string name = unlocked ? $"<color=#{color}>{view.Name}</color>" : $"<color=#9A9A9A>{view.Name}</color>";
        var stepper = Stepper(column, name, $"{index + 1} / {count}", step);

        Preview(column, step, unlocked ? null : "LOCKED");
        CharacterPreview.ShowCharacter(view);

        // State in words as well as colour, so it doesn't rely on colour alone.
        string status;
        if (isChosen) status = "<color=#FFD133><b>SELECTED</b></color>";
        else if (unlocked) status = "<b>UNLOCKED</b>";
        else status = $"<color=#FFD133>{CharacterUnlocks.HowToUnlock(view)}</color>"
            + (view.Unlock == UnlockKind.Purchase && !Store.IsAvailable ? $"  <size=80%>({Store.Status})</size>" : string.Empty);
        var info = NewText("Info", column, 26, TextAlignmentOptions.Center);
        info.text = $"{status}\n<size=90%>{view.Blurb}</size>";
        info.color = new Color(1f, 1f, 1f, 0.85f);
        Size(info, 800f, 96f);
        info.textWrappingMode = TextWrappingModes.Normal;

        // The action row: Choose, or Buy (alone, or the pack it comes in), and Restore on iOS.
        var actions = ButtonRow(column);
        if (unlocked)
        {
            var choose = AddButton(actions, isChosen ? "Chosen" : $"Choose {view.Name}", () =>
            {
                if (!CharacterUnlocks.IsUnlocked(view, SaveStore.Save, Store.Entitlements)) return;
                s.Character = view.Id;
                SaveStore.ApplySettings();
                SaveStore.WriteSettings();
                ShowCharacters(back, next, view.Id);
            });
            choose.interactable = !isChosen;
        }
        else if (view.Unlock == UnlockKind.Purchase && Store.IsAvailable)
        {
            string single = view.UnlockId;
            var bundle = StoreCatalog.BundleFor(view);
            AddButton(actions, PriceLabel("Buy", single), () => Store.Purchase(single));
            if (bundle != null) AddButton(actions, PriceLabel("Pack", bundle.Id), () => Store.Purchase(bundle.Id));
            if (Store.CanRestore) AddButton(actions, "<size=80%>Restore</size>", Store.Restore);
        }
        else
        {
            var none = AddButton(actions, "Locked", null);
            none.interactable = false;
        }
        FitRow(actions);

        var pet = PetCatalog.Get(s.Pet);
        var petButton = AddButton(column, $"<size=85%>Pet: {pet.Label}</size>",
            () => ShowPets(() => ShowCharacters(back, next, view.Id, true)));

        BackRow(column, back, next);
        liveScreen = panel;
        reopenLive = () => ShowCharacters(back, next, view.Id);
        pageStep = step;
        Open(panel, back, focusPet ? petButton : stepper);
    }

    /// <summary>
    /// The Store: every kid and pack for sale, one at a time like the kids (packs first), with the
    /// store's own price. Buying goes to the platform's checkout; nothing is unlocked until the store
    /// confirms it. Restore Purchases is here too, which Apple requires for non-consumables.
    /// </summary>
    private void ShowStore(Action back, int index = 0)
    {
        var products = StoreProducts();
        int count = products.Length;
        index = (index % count + count) % count;
        var product = products[index];
        var save = SaveStore.Save;
        var entitlements = Store.Entitlements;
        var kids = new List<CharacterDef>();
        foreach (var id in product.CharacterIds)
        {
            var kid = CharacterCatalog.Get(id);
            if (kid != null && kid.Id == id) kids.Add(kid);
        }
        int have = 0;
        foreach (var kid in kids)
            if (CharacterUnlocks.IsUnlocked(kid, save, entitlements)) have++;
        // Owned outright, or (for a pack) every kid in it is already owned some other way.
        bool owned = entitlements.Owns(product.Id) || (kids.Count > 0 && have == kids.Count);

        var panel = NewScreen("Store", true);
        var column = CompactColumn(panel, "STORE");
        Action<int> step = d => ShowStore(back, index + d);
        string title = owned ? $"<color=#FFD133>{product.Name}</color>" : product.Name;
        var stepper = Stepper(column, title, $"{index + 1} / {count}", step);

        Preview(column, step, owned ? "OWNED" : null);
        if (kids.Count > 0) CharacterPreview.ShowCharacter(kids[0]);
        if (kids.Count > 1) panel.gameObject.AddComponent<CycleKids>().Kids = kids.ToArray();

        string status;
        if (owned) status = "<color=#FFD133><b>OWNED</b></color>";
        else if (!Store.IsAvailable) status = $"<color=#FFFFFFAA>{Store.Status}</color>";
        else status = $"<color=#FFD133><b>{SafeName(Store.PriceOf(product.Id) ?? "For sale")}</b></color>";
        if (!owned && product.IsBundle && have > 0) status += $"  <size=80%>(you have {have} of {kids.Count})</size>";
        var info = NewText("Info", column, 26, TextAlignmentOptions.Center);
        info.text = $"{status}\n<size=90%>{product.Description}</size>";
        info.color = new Color(1f, 1f, 1f, 0.85f);
        Size(info, 800f, 96f);
        info.textWrappingMode = TextWrappingModes.Normal;

        var actions = ButtonRow(column);
        Button buy;
        if (owned)
        {
            buy = AddButton(actions, "Owned", null);
            buy.interactable = false;
            if (kids.Count == 1)
                AddButton(actions, "<size=85%>See in Character</size>", () => ShowCharacters(() => ShowStore(back, index), null, kids[0].Id));
        }
        else if (Store.IsAvailable)
        {
            string id = product.Id;
            buy = AddButton(actions, PriceLabel("Buy", id), () => Store.Purchase(id));
        }
        else
        {
            buy = AddButton(actions, "Try again", () =>
            {
                Store.Reconnect();
                ShowStore(back, index);
            });
        }
        FitRow(actions);

        if (Store.CanRestore) AddButton(column, "<size=85%>Restore Purchases</size>", Store.Restore);
        AddButton(column, "Back", back);

        liveScreen = panel;
        reopenLive = () => ShowStore(back, index);
        pageStep = step;
        Open(panel, back, stepper);
    }

    /// <summary>Everything for sale, packs first (the better deal), then each kid in catalog order.</summary>
    private static StoreProduct[] StoreProducts()
    {
        var list = new List<StoreProduct>();
        foreach (var p in StoreCatalog.All) if (p.IsBundle) list.Add(p);
        foreach (var p in StoreCatalog.All) if (!p.IsBundle) list.Add(p);
        return list.ToArray();
    }

    /// <summary>Shows a pack's kids in the preview in turn. Lives on the Store screen, so it goes with it.</summary>
    private sealed class CycleKids : MonoBehaviour
    {
        public CharacterDef[] Kids;
        private int shown;
        private float next;

        private void Start() => next = Time.unscaledTime + Seconds;

        private const float Seconds = 1.8f;

        private void Update()
        {
            if (Kids == null || Kids.Length < 2 || Time.unscaledTime < next) return;
            next = Time.unscaledTime + Seconds;
            shown = (shown + 1) % Kids.Length;
            CharacterPreview.ShowCharacter(Kids[shown]);
        }
    }

    /// <summary>The pet screen, in the same style as the kids. Every pet is free.</summary>
    private void ShowPets(Action back, string viewId = null)
    {
        var s = SaveStore.Settings;
        var chosen = PetCatalog.Get(s.Pet);
        var view = viewId != null ? PetCatalog.Get(viewId) : chosen;
        int count = PetCatalog.All.Length;
        int index = Array.IndexOf(PetCatalog.All, view);
        bool isChosen = view == chosen;

        var panel = NewScreen("Pet", true);
        var column = CompactColumn(panel, "PET");
        Action<int> step = d => ShowPets(back, PetCatalog.All[(index + d + count) % count].Id);
        var stepper = Stepper(column, view.IsNone ? "No pet" : $"<color=#FFD133>{view.Name}</color>", $"{index + 1} / {count}", step);

        Preview(column, step, view.IsNone ? "Just you" : null);
        CharacterPreview.ShowPet(view);

        var info = NewText("Info", column, 26, TextAlignmentOptions.Center);
        info.text = (isChosen ? "<color=#FFD133><b>SELECTED</b></color>\n" : "\n")
            + (view.IsNone ? "<size=90%>No one tags along.</size>" : $"<size=90%>{view.Name} the {view.Kind} follows you everywhere. Just for fun.</size>");
        info.color = new Color(1f, 1f, 1f, 0.85f);
        Size(info, 800f, 96f);

        var choose = AddButton(column, isChosen ? "Chosen" : $"Choose {(view.IsNone ? "no pet" : view.Name)}", () =>
        {
            s.Pet = view.Id;
            SaveStore.ApplySettings();
            SaveStore.WriteSettings();
            ShowPets(back, view.Id);
        });
        choose.interactable = !isChosen;
        AddButton(column, "Back", back);
        pageStep = step;
        Open(panel, back, stepper);
    }

    /// <summary>
    /// Leaderboards from Steam or Game Center. Pick the board (LB / RB, or left / right on its name)
    /// and who to compare with. Offline, or with no platform, it shows the player's own bests.
    /// </summary>
    private void ShowLeaderboards(Action back, int boardIndex = 0, LeaderboardScope scope = LeaderboardScope.Global)
    {
        var boards = LeaderboardService.Boards;
        int count = boards.Length;
        boardIndex = (boardIndex % count + count) % count;
        var board = boards[boardIndex];
        var panel = NewScreen("Leaderboards", true);
        var column = CompactColumn(panel, "LEADERBOARDS");
        Action<int> step = d => ShowLeaderboards(back, boardIndex + d, scope);
        var stepper = Stepper(column, $"<color=#FFD133>{board.Name}</color>", board.Description, step);

        bool online = LeaderboardService.IsAvailable;
        Button scopeButton = null;
        if (online)
        {
            var nextScope = (LeaderboardScope)(((int)scope + 1) % 3);
            scopeButton = AddButton(column, $"<size=85%>Showing: {ScopeName(scope)}</size>  <size=60%>(change)</size>",
                () => ShowLeaderboards(back, boardIndex, nextScope));
        }

        var rows = NewText("Rows", column, 30, TextAlignmentOptions.TopLeft);
        Size(rows, 760f, 470f);
        rows.textWrappingMode = TextWrappingModes.NoWrap;
        long? best = Leaderboards.BestFromSave(board, SaveStore.Save);
        string mine = $"Your best<pos=62%><color=#FFD133>{(best.HasValue && best.Value > 0 ? board.FormatScore(best.Value) : "-")}</color>";
        if (!online)
        {
            rows.text = $"{mine}\n\n<size=80%><color=#FFFFFFAA>{OfflineHint()}</color></size>";
        }
        else
        {
            rows.text = $"{mine}\n\n<color=#FFFFFFAA>Loading...</color>";
            var screen = panel;
            LeaderboardService.Load(board, scope, 10, entries =>
            {
                // The answer can arrive after the player left this screen.
                if (rows == null || current != screen) return;
                var text = new System.Text.StringBuilder(mine).Append("\n\n");
                if (entries == null || entries.Count == 0) text.Append("<color=#FFFFFFAA>No scores yet. Be the first!</color>");
                else
                    foreach (var e in entries)
                    {
                        string line = $"#{e.Rank}<pos=14%>{SafeName(e.Name)}<pos=62%>{board.FormatScore(e.Score)}";
                        text.AppendLine(e.IsPlayer ? $"<color=#FFD133>{line}</color>" : line);
                    }
                rows.text = text.ToString().TrimEnd();
            });
        }

        var backend = LeaderboardService.Backend;
        if (backend != null && backend.HasNativeUI && online)
            AddButton(column, $"Open {backend.PlatformName}", backend.ShowNativeLeaderboards);
        AddButton(column, "Back", back);
        pageStep = step;
        Open(panel, back, stepper);

        static string ScopeName(LeaderboardScope s) => s == LeaderboardScope.Friends ? "Friends" : s == LeaderboardScope.AroundPlayer ? "Near you" : "Top 10";
    }

    /// <summary>Why only your own bests show: not signed in to Game Center, or Steam isn't running.</summary>
    private static string OfflineHint() => Application.platform == RuntimePlatform.IPhonePlayer
        ? "Sign in to Game Center to see how you rank."
        : "Open Steam to see how you rank.";

    /// <summary>
    /// Player names come from other people: shown as plain text (no rich-text tags), one line, kept short.
    /// </summary>
    private static string SafeName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "Player";
        var b = new System.Text.StringBuilder(Math.Min(name.Length, 20));
        foreach (char c in name)
        {
            if (b.Length >= 20) { b.Append('\u2026'); break; }
            if (char.IsControl(c)) continue;
            b.Append(c == '<' ? '\u2039' : c == '>' ? '\u203A' : c);
        }
        return b.Length == 0 ? "Player" : b.ToString();
    }

    private static string PriceLabel(string action, string productId)
    {
        string price = Store.PriceOf(productId);
        return string.IsNullOrEmpty(price) ? action : $"{action} <size=75%>{SafeName(price)}</size>";
    }

    /// <summary>A column with a smaller heading and tighter spacing, for the busier screens.</summary>
    private static RectTransform CompactColumn(RectTransform panel, string heading)
    {
        var column = Column(panel, heading);
        column.GetComponent<VerticalLayoutGroup>().spacing = 10f;
        var title = column.Find("Heading");
        if (title != null)
        {
            title.GetComponent<TextMeshProUGUI>().fontSize = 60f;
            title.GetComponent<LayoutElement>().preferredHeight = 84f;
        }
        return column;
    }

    /// <summary>
    /// The name with arrows either side. The name is the selectable: left / right on it steps,
    /// and the arrows are for touch and mouse (skipped by gamepad navigation).
    /// </summary>
    private static Selectable Stepper(RectTransform column, string label, string sub, Action<int> step)
    {
        var row = NewChild("Stepper", column);
        var element = row.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 800f;
        element.preferredHeight = 100f;

        var image = NewImage("Name", row, Color.white);
        image.sprite = ProceduralSprites.RoundedRect;
        image.type = Image.Type.Sliced;
        image.raycastTarget = true;
        Anchor(image.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 100f));
        var stepper = image.gameObject.AddComponent<StepperButton>();
        stepper.targetGraphic = image;
        stepper.colors = Colors();
        stepper.Step = d => { Click(); step(d); };
        var text = NewText("Label", image.rectTransform, 42, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.text = $"{label}\n<size=50%><color=#FFFFFFAA>{sub}</color></size>";
        text.lineSpacing = -18f;

        Arrow(row, "\u2039", -330f, () => step(-1));
        Arrow(row, "\u203A", 330f, () => step(1));
        return stepper;
    }

    private static void Arrow(RectTransform row, string glyph, float x, Action onClick)
    {
        var image = NewImage(glyph, row, Color.white);
        image.sprite = ProceduralSprites.RoundedRect;
        image.type = Image.Type.Sliced;
        image.raycastTarget = true;
        Anchor(image.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(96f, 96f));
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = Colors();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => { Click(); onClick(); });
        var text = NewText("Glyph", image.rectTransform, 40, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.text = glyph;
    }

    /// <summary>The model preview; a swipe across it steps too. Shows <paramref name="caption"/> over it.</summary>
    private static void Preview(RectTransform column, Action<int> step, string caption)
    {
        var holder = NewChild("Preview", column);
        var element = holder.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 360f;
        element.preferredHeight = 360f;
        var raw = holder.gameObject.AddComponent<RawImage>();
        raw.texture = CharacterPreview.Texture;
        raw.raycastTarget = true;
        holder.gameObject.AddComponent<SwipeArea>().Step = step;
        if (!string.IsNullOrEmpty(caption))
        {
            var text = NewText("Caption", holder, 34, TextAlignmentOptions.Bottom);
            Stretch(text.rectTransform);
            text.text = $"<b>{caption}</b>";
            text.color = new Color(1f, 1f, 1f, 0.8f);
        }
    }

    private static RectTransform ButtonRow(RectTransform column)
    {
        var row = NewChild("Actions", column);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var rowElement = row.gameObject.AddComponent<LayoutElement>();
        rowElement.preferredWidth = 640f;
        rowElement.preferredHeight = 84f;
        return row;
    }

    /// <summary>Shares the row's 640 width between its buttons.</summary>
    private static void FitRow(RectTransform row)
    {
        int n = row.childCount;
        if (n == 0) return;
        float width = (640f - 16f * (n - 1)) / n;
        foreach (Transform child in row)
        {
            var e = child.GetComponent<LayoutElement>();
            if (e != null) e.preferredWidth = width;
            var t = child.GetComponentInChildren<TextMeshProUGUI>();
            if (t != null && n > 1) t.fontSize = 34f;
        }
    }

    /// <summary>Start and Back side by side (New Game), or just Back.</summary>
    private static void BackRow(RectTransform column, Action back, Action next)
    {
        if (next == null)
        {
            AddButton(column, "Back", back);
            return;
        }
        var row = ButtonRow(column);
        AddButton(row, "Start", next);
        AddButton(row, "Back", back);
        FitRow(row);
    }

    private void ShowStats(Action back)
    {
        var save = SaveStore.Save;
        var panel = NewScreen("Stats", true);
        var column = Column(panel, "STATS");

        // Two aligned columns (label, value) so nothing runs into the heading or the Back button.
        var summary = NewText("Summary", column, 28, TextAlignmentOptions.Left);
        var lines = new System.Text.StringBuilder();
        void Line(string label, string value) => lines.AppendLine($"{label}<pos=58%>{value}");
        Line("Highest level", $"<color=#FFD133>Lv {save.PlayerLevel}</color>");
        Line("Total XP", $"{save.TotalXp:N0}");
        Line("Things flipped", $"{save.TotalFlips:N0}");
        Line("Best combo", save.BestCombo > 0 ? $"x{save.BestCombo}" : "-");
        Line("Time Attack best", save.BestTimeAttack > 0 ? $"{save.BestTimeAttack:N0}" : "-");
        Line("Frenzy best", save.BestFrenzy > 0 ? $"{save.BestFrenzy:N0}" : "-");
        Line("Stars", $"<color=#FFD133>{save.TotalStars}</color> / {StageStars.Possible(Stages())}");
        Line("Daily streak", $"{save.CurrentDailyStreak(DailyChallenge.DayNumber(DateTime.UtcNow))}  <size=80%>(best {save.BestDailyStreak}, {save.DailyGoals} goals)</size>");
        Line("Story finished", save.Finished ? "Yes!" : "Not yet");
        summary.text = lines.ToString().TrimEnd();
        Size(summary, 760f, 330f);

        var heading = NewText("Best times", column, 30, TextAlignmentOptions.Left);
        heading.text = "<b>Best times</b>";
        heading.color = Gold;
        Size(heading, 760f, 46f);

        // Story stages in two columns of name and time.
        var stages = new System.Collections.Generic.List<string>();
        for (int i = 0; i < stageCount; i++)
        {
            var level = stageAt(i);
            if (level == null || level.IsFinale) continue;
            float best = save.BestTime(i);
            stages.Add($"{level.Name}|{(best > 0f ? LevelTimer.Format(best) : "--:--")}");
        }
        var times = NewText("Times", column, 24, TextAlignmentOptions.Left);
        var table = new System.Text.StringBuilder();
        int rows = (stages.Count + 1) / 2;
        for (int r = 0; r < rows; r++)
        {
            var left = stages[r].Split('|');
            table.Append($"{left[0]}<pos=36%>{left[1]}");
            if (r + rows < stages.Count)
            {
                var right = stages[r + rows].Split('|');
                table.Append($"<pos=52%>{right[0]}<pos=88%>{right[1]}");
            }
            table.AppendLine();
        }
        times.text = table.ToString().TrimEnd();
        times.color = new Color(1f, 1f, 1f, 0.85f);
        Size(times, 760f, Mathf.Max(60f, rows * 32f + 10f));

        var backButton = AddButton(column, "Back", back);
        Open(panel, back, backButton);
    }

    private static void Size(TextMeshProUGUI text, float width, float height)
    {
        var element = text.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = width;
        element.preferredHeight = height;
        text.rectTransform.sizeDelta = new Vector2(width, height);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }

    private const int AchievementsPerPage = 10;

    /// <summary>The achievements, ten to a page (LB / RB or the arrows to turn).</summary>
    private void ShowAchievements(Action back, int page = 0)
    {
        var save = SaveStore.Save;
        var all = Achievements.All;
        int pages = Math.Max(1, (all.Length + AchievementsPerPage - 1) / AchievementsPerPage);
        page = (page % pages + pages) % pages;
        int earned = 0;
        foreach (var a in all) if (save.HasAchievement(a.Id)) earned++;

        var panel = NewScreen("Achievements", true);
        var column = CompactColumn(panel, "ACHIEVEMENTS");
        Action<int> step = d => ShowAchievements(back, page + d);
        var stepper = Stepper(column, $"<color=#FFD133>{earned} of {all.Length} earned</color>", $"{page + 1} / {pages}", step);
        var text = NewText("List", column, 26, TextAlignmentOptions.Left);
        var lines = new System.Text.StringBuilder();
        for (int i = page * AchievementsPerPage; i < all.Length && i < (page + 1) * AchievementsPerPage; i++)
        {
            var a = all[i];
            bool has = save.HasAchievement(a.Id);
            if (has) lines.AppendLine($"<color=#FFD133>\u2022 {a.Name}</color>  <size=70%><b>EARNED</b></size>  <size=75%>{a.Description}</size>");
            else if (a.Hidden) lines.AppendLine("<color=#FFFFFF66>\u2022 ???</color>  <size=75%><color=#FFFFFF66>Keep flipping to find out.</color></size>");
            else lines.AppendLine($"<color=#FFFFFFAA>\u2022 {a.Name}</color>  <size=75%><color=#FFFFFF88>{a.Description}</color></size>");
        }
        text.text = lines.ToString();
        text.textWrappingMode = TextWrappingModes.Normal;
        Size(text, 780f, 520f);
        var backend = LeaderboardService.Backend;
        if (backend != null && backend.HasNativeUI && backend.IsAvailable)
            AddButton(column, $"Open {backend.PlatformName}", backend.ShowNativeAchievements);
        AddButton(column, "Back", back);
        pageStep = step;
        Open(panel, back, stepper);
    }

    private void Confirm(string question, Action yes, Action no)
    {
        var panel = NewScreen("Confirm", true);
        var column = Column(panel, null);
        var text = NewText("Question", column, 40, TextAlignmentOptions.Center);
        text.text = question;
        text.gameObject.AddComponent<LayoutElement>().preferredHeight = 180f;
        AddButton(column, "Yes", yes);
        var noButton = AddButton(column, "No", no);
        Open(panel, no, noButton);
    }

    // ---------- Input ----------

    private void Update()
    {
        if (current == null) return;
        UpdateFooter();

        if (Rebinding)
        {
            // Esc cancels through the Input System; Start has to be checked here.
            if (rebinding != null && Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame) rebinding.Cancel();
            return;
        }
        if (Time.frameCount - rebindEndedFrame <= 1) return;

        if (titleContinue != null)
        {
            if (Time.frameCount != openedFrame && AnyButtonPressed())
            {
                var next = titleContinue;
                titleContinue = null;
                next();
            }
            return;
        }

        if (onBack != null && Time.frameCount != openedFrame && BackPressed())
        {
            Click();
            onBack();
            return;
        }

        if (pageStep != null && Time.frameCount != openedFrame && Gamepad.current != null)
        {
            if (Gamepad.current.leftShoulder.wasPressedThisFrame) { Click(); pageStep(-1); return; }
            if (Gamepad.current.rightShoulder.wasPressedThisFrame) { Click(); pageStep(1); return; }
        }

        // Keep something selected so a gamepad always works, even after a mouse click on empty space.
        var system = EventSystem.current;
        if (system != null && (system.currentSelectedGameObject == null || !system.currentSelectedGameObject.activeInHierarchy) && Gamepad.current != null)
        {
            var any = current.GetComponentInChildren<Selectable>();
            if (any != null) system.SetSelectedGameObject(any.gameObject);
        }
    }

    private void UpdateFooter()
    {
        var family = InputGlyphs.Current;
        if (family == footerFamily) return;
        footerFamily = family;
        footer.text = titleContinue != null || onBack == null || family == DeviceFamily.Touch
            ? string.Empty
            : $"{ButtonGlyphs.Confirm(family)}: select      {ButtonGlyphs.Back(family)}: back";
    }

    private static bool BackPressed()
    {
        return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
               (Gamepad.current != null && (Gamepad.current.buttonEast.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame));
    }

    private static bool AnyButtonPressed()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
        foreach (var pad in Gamepad.all)
            foreach (var control in pad.allControls)
                if (control is ButtonControl button && !button.synthetic && button.wasPressedThisFrame) return true;
        return false;
    }

    // ---------- Building blocks ----------

    private RectTransform NewScreen(string name, bool panelBackground)
    {
        if (current != null) Destroy(current.gameObject);
        pageStep = null;
        CharacterPreview.HideAll();
        var screen = NewChild(name, root);
        Stretch(screen);
        screen.gameObject.AddComponent<SafeArea>();
        screen.gameObject.AddComponent<FitAboveFooter>();
        if (panelBackground)
        {
            var card = NewImage("Panel", screen, Panel);
            card.sprite = ProceduralSprites.RoundedRect;
            card.type = Image.Type.Sliced;
            Anchor(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 1010f));
        }
        footer.transform.SetAsLastSibling();
        return screen;
    }

    private void Open(RectTransform screen, Action back, Selectable select = null)
    {
        current = screen;
        onBack = back;
        openedFrame = Time.frameCount;
        footerFamily = (DeviceFamily)(-1);
        SetVisible(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(select != null ? select.gameObject : null);
    }

    private void SetVisible(bool visible)
    {
        dim.enabled = visible;
        footer.enabled = visible;
    }

    private static RectTransform Column(RectTransform screen, string heading)
    {
        var column = NewChild("Column", screen);
        Anchor(column, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 980f));
        var layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 16f;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = false;
        if (!string.IsNullOrEmpty(heading))
        {
            var title = NewText("Heading", column, 72, TextAlignmentOptions.Center);
            title.text = heading;
            title.color = Gold;
            title.fontStyle = FontStyles.Bold;
            var element = title.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 120f;
            element.preferredWidth = 800f;
        }
        return column;
    }

    private static Button AddButton(RectTransform column, string label, Action onClick)
    {
        var image = NewImage(label, column, Color.white);
        image.sprite = ProceduralSprites.RoundedRect;
        image.type = Image.Type.Sliced;
        image.raycastTarget = true;
        var element = image.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 640f;
        element.preferredHeight = 84f;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = Colors();
        if (onClick != null) button.onClick.AddListener(() => { Click(); onClick(); });
        var text = NewText("Label", image.rectTransform, 40, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.text = label;
        return button;
    }

    private static Slider AddSlider(RectTransform column, string label, float value, Action<float> onChange)
    {
        var row = Row(column, label);

        var sliderRect = NewChild("Slider", row);
        Anchor(sliderRect, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(300f, 30f), new Vector2(1f, 0.5f));
        var background = NewImage("Background", sliderRect, new Color(0f, 0f, 0f, 0.5f));
        background.sprite = ProceduralSprites.RoundedRect;
        background.type = Image.Type.Sliced;
        Stretch(background.rectTransform);

        var fillArea = NewChild("Fill Area", sliderRect);
        Stretch(fillArea);
        var fill = NewImage("Fill", fillArea, Gold);
        fill.sprite = ProceduralSprites.RoundedRect;
        fill.type = Image.Type.Sliced;
        fill.rectTransform.sizeDelta = Vector2.zero;

        var handleArea = NewChild("Handle Area", sliderRect);
        Stretch(handleArea);
        var handle = NewImage("Handle", handleArea, Color.white);
        handle.sprite = ProceduralSprites.Circle;
        handle.rectTransform.sizeDelta = new Vector2(44f, 44f);
        handle.raycastTarget = true;

        var slider = sliderRect.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = row.GetComponent<Image>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = value;
        slider.colors = Colors();
        slider.onValueChanged.AddListener(v => onChange(v));
        background.raycastTarget = true;
        return slider;
    }

    private static Button AddToggle(RectTransform column, string label, bool value, Action<bool> onChange)
    {
        bool state = value;
        Button button = null;
        button = AddButton(column, Label(label, state), () =>
        {
            state = !state;
            button.GetComponentInChildren<TextMeshProUGUI>().text = Label(label, state);
            onChange(state);
        });
        return button;

        static string Label(string name, bool on) => $"{name}: <color=#FFD133>{(on ? "On" : "Off")}</color>";
    }

    private static RectTransform Row(RectTransform column, string label)
    {
        // White, so the slider's color tint (normal / selected) shows exactly.
        var image = NewImage(label, column, Color.white);
        image.sprite = ProceduralSprites.RoundedRect;
        image.type = Image.Type.Sliced;
        var element = image.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 640f;
        element.preferredHeight = 84f;
        var text = NewText("Label", image.rectTransform, 36, TextAlignmentOptions.Left);
        Anchor(text.rectTransform, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(300f, 70f), new Vector2(0f, 0.5f));
        text.text = label;
        return image.rectTransform;
    }

    private static ColorBlock Colors()
    {
        var colors = ColorBlock.defaultColorBlock;
        colors.normalColor = ButtonNormal;
        colors.highlightedColor = ButtonSelected;
        colors.selectedColor = ButtonSelected;
        colors.pressedColor = Gold;
        colors.disabledColor = new Color(0.1f, 0.1f, 0.15f, 0.6f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        return colors;
    }

    private static RectTransform NewChild(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, float size, TextAlignmentOptions alignment)
    {
        var text = NewChild(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        GameFont.Apply(text);
        text.fontSize = size;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.outlineWidth = 0.15f;
        text.outlineColor = new Color32(20, 20, 35, 255);
        return text;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var image = NewChild(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// <summary>A button that steps on left / right instead of moving the selection away.</summary>
    private sealed class StepperButton : Button
    {
        public Action<int> Step;

        public override void OnMove(AxisEventData eventData)
        {
            if (Step != null && eventData.moveDir == MoveDirection.Left) { Step(-1); eventData.Use(); return; }
            if (Step != null && eventData.moveDir == MoveDirection.Right) { Step(1); eventData.Use(); return; }
            base.OnMove(eventData);
        }
    }

    /// <summary>A swipe left or right across it steps (touch, or a mouse drag).</summary>
    private sealed class SwipeArea : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action<int> Step;
        private Vector2 start;

        public void OnBeginDrag(PointerEventData e) => start = e.position;
        public void OnDrag(PointerEventData e) { }

        public void OnEndDrag(PointerEventData e)
        {
            var delta = e.position - start;
            // At least a tenth of the screen, and more sideways than up or down.
            if (Mathf.Abs(delta.x) < Screen.width * 0.1f || Mathf.Abs(delta.x) < Mathf.Abs(delta.y)) return;
            Step?.Invoke(delta.x < 0f ? 1 : -1);
        }
    }

    /// <summary>Gently pulses a text's alpha (unscaled time).</summary>
    private sealed class Blink : MonoBehaviour
    {
        private TextMeshProUGUI text;
        private void Awake() => text = GetComponent<TextMeshProUGUI>();
        private void Update() => text.alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3f);
    }

    /// <summary>
    /// Keeps a menu clear of the "Enter: select  Esc: back" hints: the screen always stops
    /// <see cref="Band"/> units above the bottom (even where no hints show, such as the main menu or on
    /// touch, so every panel is the same size in the same place), and the whole screen shrinks to fit
    /// the height that's left. Menus are laid out for a 1080-high canvas; on a short, wide phone the panel used to run off
    /// the top and bottom and the hints sat on top of its last button.
    /// </summary>
    private sealed class FitAboveFooter : MonoBehaviour
    {
        public const float Band = 64f;
        private const float DesignHeight = 1040f; // the 1010-high panel and a little room

        private void LateUpdate()
        {
            var rt = (RectTransform)transform;
            // After SafeArea (Update), which sets the anchors and zeroes the offsets when the safe area changes.
            const float band = Band;
            if (!Mathf.Approximately(rt.offsetMin.y, band)) rt.offsetMin = new Vector2(rt.offsetMin.x, band);
            float height = rt.rect.height;
            float scale = height > 1f ? Mathf.Min(1f, height / DesignHeight) : 1f;
            if (!Mathf.Approximately(rt.localScale.x, scale)) rt.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
