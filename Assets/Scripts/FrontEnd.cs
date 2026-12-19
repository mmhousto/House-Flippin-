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
    private RectTransform characterScreen;
    private Action reopenCharacters;

    // A purchase finishing (or an achievement) can unlock a character while its screen is open.
    private void OnEnable()
    {
        Store.Changed += RefreshCharacters;
        AchievementService.Unlocked += OnAchievementUnlocked;
    }

    private void OnDisable()
    {
        Store.Changed -= RefreshCharacters;
        AchievementService.Unlocked -= OnAchievementUnlocked;
    }

    private void OnAchievementUnlocked(AchievementDef _) => RefreshCharacters();

    private void RefreshCharacters()
    {
        if (current != null && current == characterScreen) reopenCharacters?.Invoke();
    }
    private Action onBack;
    private int openedFrame;
    private TextMeshProUGUI footer;
    private DeviceFamily footerFamily = (DeviceFamily)(-1);
    private Func<int, LevelDefinition> stageAt;
    private int stageCount;

    /// <summary>True while any menu is showing.</summary>
    public bool IsOpen => current != null;

    /// <summary>Raised when the pause menu is closed with Resume or Back.</summary>
    public event Action Resumed;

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
        Anchor(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1600f, 50f), new Vector2(0.5f, 0f));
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
        var title = NewText("Logo", panel, 150, TextAlignmentOptions.Center);
        title.text = "HOUSE\nFLIPPIN'";
        title.color = Gold;
        title.fontStyle = FontStyles.Bold | FontStyles.Italic;
        title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -4f);
        Anchor(title.rectTransform, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1400f, 420f));
        var tagline = NewText("Tagline", panel, 40, TextAlignmentOptions.Center);
        tagline.text = "One fed-up kid. One very upside-down neighborhood.";
        tagline.color = new Color(1f, 1f, 1f, 0.85f);
        Anchor(tagline.rectTransform, new Vector2(0.5f, 0.4f), Vector2.zero, new Vector2(1400f, 70f));
        var press = NewText("Press", panel, 44, TextAlignmentOptions.Center);
        press.text = "Press any button";
        Anchor(press.rectTransform, new Vector2(0.5f, 0.25f), Vector2.zero, new Vector2(1200f, 80f));
        press.gameObject.AddComponent<Blink>();
        Open(panel, null);
        titleContinue = onContinue;
    }

    private Action titleContinue;

    public void ShowMain(GameManager game)
    {
        var save = SaveStore.Save;
        var panel = NewScreen("Main Menu", true);
        var column = Column(panel, "HOUSE FLIPPIN'");
        var story = AddButton(column, "Story Mode", () => ShowStory(() => ShowMain(game)));
        AddButton(column, "Time Attack", () => ShowTimeAttack(() => ShowMain(game)));
        AddButton(column, "Character", () => ShowCharacters(() => ShowMain(game), null));
        AddButton(column, "Options", () => ShowOptions(() => ShowMain(game)));
        AddButton(column, "Stats", () => ShowStats(() => ShowMain(game)));
        AddButton(column, "Achievements", () => ShowAchievements(() => ShowMain(game)));
        AddButton(column, "Quit", GameFlow.Quit);
        Open(panel, null, story);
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
        AddButton(column, "Back", back);
        Open(panel, back, first);
    }

    /// <summary>Time Attack: the whole town, a few minutes, as many points as you can.</summary>
    private void ShowTimeAttack(Action back)
    {
        var save = SaveStore.Save;
        var panel = NewScreen("Time Attack", true);
        var column = Column(panel, "TIME ATTACK");
        float seconds = GameManager.Instance != null ? GameManager.Instance.timeAttackSeconds : TimeAttackRun.DefaultSeconds;
        var about = NewText("About", column, 28, TextAlignmentOptions.Center);
        about.text = $"Start at Lv 1 with every house unlocked.\nFlip as much as you can in {LevelTimer.Format(seconds)}. Combos score more!";
        about.color = new Color(1f, 1f, 1f, 0.75f);
        Size(about, 760f, 90f);
        var best = NewText("Best", column, 36, TextAlignmentOptions.Center);
        best.text = save.BestTimeAttack > 0 ? $"Best score  <color=#FFD133>{save.BestTimeAttack:N0}</color>" : "No score yet";
        Size(best, 760f, 60f);
        var start = AddButton(column, "Start", GameFlow.TimeAttack);
        AddButton(column, "Back", back);
        Open(panel, back, start);
    }

    public void ShowPause(Action restartStage, Action mainMenu)
    {
        var panel = NewScreen("Pause", true);
        var column = Column(panel, "PAUSED");
        var resume = AddButton(column, "Resume", Resume);
        AddButton(column, "Restart Stage", restartStage);
        AddButton(column, "Options", () => ShowOptions(() => ShowPause(restartStage, mainMenu)));
        AddButton(column, "Main Menu", mainMenu);
        AddButton(column, "Quit", GameFlow.Quit);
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
        var pad = family == DeviceFamily.Keyboard ? DeviceFamily.Xbox : family;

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
        button.onClick.AddListener(() => onClick());
        var text = NewText("Label", image.rectTransform, 32, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.text = label;
        return button;
    }

    /// <summary>
    /// Character select, with the pet below. Picking an unlocked kid saves it and dresses the player
    /// straight away; picking a locked one shows how to unlock it (or the store, for paid ones).
    /// With <paramref name="next"/> (New Game) the bottom row is Start and Back; without it, just Back.
    /// </summary>
    private void ShowCharacters(Action back, Action next, bool focusPet = false, string previewId = null)
    {
        var s = SaveStore.Settings;
        var save = SaveStore.Save;
        var store = Store.Entitlements;
        var panel = NewScreen("Character", true);
        var column = Column(panel, next != null ? "PICK YOUR KID" : "CHARACTER");
        // The settings can name a locked character (an edited file); the default is used instead.
        var current = CharacterUnlocks.Playable(s.Character, save, store);
        var preview = previewId != null ? CharacterCatalog.Get(previewId) : current;

        var counter = NewText("Unlocked", column, 26, TextAlignmentOptions.Center);
        counter.text = $"{CharacterUnlocks.CountUnlocked(save, store)} of {CharacterCatalog.All.Length} unlocked";
        counter.color = new Color(1f, 1f, 1f, 0.7f);
        Size(counter, 760f, 34f);

        var grid = NewChild("Characters", column);
        var gridLayout = grid.gameObject.AddComponent<GridLayoutGroup>();
        gridLayout.cellSize = new Vector2(300f, 64f);
        gridLayout.spacing = new Vector2(12f, 12f);
        gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gridLayout.constraintCount = 4;
        gridLayout.childAlignment = TextAnchor.MiddleCenter;
        int rows = (CharacterCatalog.All.Length + 3) / 4;
        var gridElement = grid.gameObject.AddComponent<LayoutElement>();
        gridElement.preferredWidth = 4 * 300f + 3 * 12f;
        gridElement.preferredHeight = rows * 64f + (rows - 1) * 12f;

        Button focus = null;
        foreach (var c in CharacterCatalog.All)
        {
            var character = c;
            bool unlocked = CharacterUnlocks.IsUnlocked(character, save, store);
            bool selected = character == current;
            string color = ColorUtility.ToHtmlStringRGB(new Color(c.Body.R, c.Body.G, c.Body.B));
            // State in words as well as colour, so it doesn't rely on colour alone.
            string state = selected ? "SELECTED" : !unlocked ? (character.Unlock == UnlockKind.Purchase ? "STORE" : "LOCKED") : null;
            string name = unlocked ? $"<color=#{color}>{c.Name}</color>" : $"<color=#8A8A8A>{c.Name}</color>";
            string label = state == null ? name : $"{name}\n<size=60%><b>{state}</b></size>";
            var button = AddButton(grid, label, () =>
            {
                if (CharacterUnlocks.IsUnlocked(character, SaveStore.Save, Store.Entitlements))
                {
                    s.Character = character.Id;
                    SaveStore.ApplySettings();
                    SaveStore.WriteSettings();
                    ShowCharacters(back, next);
                }
                else ShowCharacters(back, next, false, character.Id);
            });
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.fontSize = 28f;
            text.lineSpacing = -20f;
            if (character == preview) focus = button;
        }

        var blurb = NewText("Blurb", column, 26, TextAlignmentOptions.Center);
        bool previewUnlocked = CharacterUnlocks.IsUnlocked(preview, save, store);
        blurb.text = previewUnlocked
            ? $"<b>{preview.Name}</b>: {preview.Blurb}"
            : $"<b>{preview.Name}</b>: {preview.Blurb}\n<color=#FFD133>{CharacterUnlocks.HowToUnlock(preview)}</color>"
              + (preview.Unlock == UnlockKind.Purchase && !Store.IsAvailable ? "  <size=80%>(the store isn't open yet)</size>" : string.Empty);
        blurb.color = new Color(1f, 1f, 1f, 0.85f);
        var blurbLayout = blurb.gameObject.AddComponent<LayoutElement>();
        blurbLayout.preferredHeight = 90f;
        blurbLayout.preferredWidth = 1100f;

        if (!previewUnlocked && preview.Unlock == UnlockKind.Purchase && Store.IsAvailable)
        {
            var product = preview.UnlockId;
            focus = AddButton(column, "Get it in the store", () => Store.Purchase(product));
        }

        var pet = PetCatalog.Get(s.Pet);
        var petButton = AddButton(column, $"<size=85%>Pet: {pet.Label}</size>  <size=55%>(change)</size>", () =>
        {
            s.Pet = PetCatalog.Next(s.Pet).Id;
            SaveStore.ApplySettings();
            SaveStore.WriteSettings();
            ShowCharacters(back, next, true);
        });

        Button last;
        if (next != null)
        {
            var row = NewChild("Start and Back", column);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var rowElement = row.gameObject.AddComponent<LayoutElement>();
            rowElement.preferredWidth = 640f;
            rowElement.preferredHeight = 84f;
            last = AddButton(row, "Start", next);
            var backButton = AddButton(row, "Back", back);
            last.GetComponent<LayoutElement>().preferredWidth = 312f;
            backButton.GetComponent<LayoutElement>().preferredWidth = 312f;
        }
        else last = AddButton(column, "Back", back);
        characterScreen = panel;
        reopenCharacters = () => ShowCharacters(back, next, false, previewId);
        Open(panel, back, focusPet ? petButton : focus ?? last);
    }

    private void ShowStats(Action back)
    {
        var save = SaveStore.Save;
        var panel = NewScreen("Stats", true);
        var column = Column(panel, "STATS");

        // Two aligned columns (label, value) so nothing runs into the heading or the Back button.
        var summary = NewText("Summary", column, 32, TextAlignmentOptions.Left);
        var lines = new System.Text.StringBuilder();
        void Line(string label, string value) => lines.AppendLine($"{label}<pos=58%>{value}");
        Line("Highest level", $"<color=#FFD133>Lv {save.PlayerLevel}</color>");
        Line("Total XP", $"{save.TotalXp:N0}");
        Line("Things flipped", $"{save.TotalFlips:N0}");
        Line("Best combo", save.BestCombo > 0 ? $"x{save.BestCombo}" : "-");
        Line("Time Attack best", save.BestTimeAttack > 0 ? $"{save.BestTimeAttack:N0}" : "-");
        Line("Story finished", save.Finished ? "Yes!" : "Not yet");
        summary.text = lines.ToString().TrimEnd();
        Size(summary, 760f, 270f);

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

    private void ShowAchievements(Action back)
    {
        var save = SaveStore.Save;
        var panel = NewScreen("Achievements", true);
        var column = Column(panel, "ACHIEVEMENTS");
        var text = NewText("List", column, 26, TextAlignmentOptions.Left);
        var lines = new System.Text.StringBuilder();
        int earned = 0;
        foreach (var a in Achievements.All)
        {
            bool has = save.HasAchievement(a.Id);
            if (has) earned++;
            if (has) lines.AppendLine($"<color=#FFD133>\u2022 {a.Name}</color>  <size=70%><b>EARNED</b></size>  <size=75%>{a.Description}</size>");
            else if (a.Hidden) lines.AppendLine("<color=#FFFFFF66>\u2022 ???</color>  <size=75%><color=#FFFFFF66>Keep flipping to find out.</color></size>");
            else lines.AppendLine($"<color=#FFFFFFAA>\u2022 {a.Name}</color>  <size=75%><color=#FFFFFF88>{a.Description}</color></size>");
        }
        lines.Insert(0, $"<b>{earned} of {Achievements.All.Length} earned</b>\n\n");
        text.text = lines.ToString();
        text.gameObject.AddComponent<LayoutElement>().preferredHeight = 620f;
        text.rectTransform.sizeDelta = new Vector2(780f, 620f);
        var backButton = AddButton(column, "Back", back);
        Open(panel, back, backButton);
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
            onBack();
            return;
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
        footer.text = titleContinue != null || onBack == null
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
        foreach (var pad in Gamepad.all)
            foreach (var control in pad.allControls)
                if (control is ButtonControl button && !button.synthetic && button.wasPressedThisFrame) return true;
        return false;
    }

    // ---------- Building blocks ----------

    private RectTransform NewScreen(string name, bool panelBackground)
    {
        if (current != null) Destroy(current.gameObject);
        var screen = NewChild(name, root);
        Stretch(screen);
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
        if (onClick != null) button.onClick.AddListener(() => onClick());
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

    /// <summary>Gently pulses a text's alpha (unscaled time).</summary>
    private sealed class Blink : MonoBehaviour
    {
        private TextMeshProUGUI text;
        private void Awake() => text = GetComponent<TextMeshProUGUI>();
        private void Update() => text.alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3f);
    }
}
