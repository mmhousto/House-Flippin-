using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The in-game HUD. Builds its own canvas at runtime, so it needs no prefab or scene setup.
/// Every animation uses unscaled time, so it keeps working during slow motion and pause.
/// </summary>
public class GameHud : MonoBehaviour
{
    private static readonly Color Gold = new Color(1f, 0.82f, 0.2f);
    private static readonly Color BarBack = new Color(0.08f, 0.09f, 0.16f, 0.75f);
    private static readonly Color XpFill = new Color(0.35f, 0.85f, 1f);
    private static readonly Color Warning = new Color(1f, 0.32f, 0.25f);

    private TextMeshProUGUI timerText;
    private TextMeshProUGUI objectiveText;
    private TextMeshProUGUI bannerTitle;
    private TextMeshProUGUI bannerSubtitle;
    private TextMeshProUGUI hintText;
    private TextMeshProUGUI shoutText;
    private CanvasGroup bannerGroup;
    private CanvasGroup hintGroup;
    private RectTransform card;
    private CanvasGroup cardGroup;
    private TextMeshProUGUI cardTitle;
    private TextMeshProUGUI cardBody;
    private TextMeshProUGUI cardFooter;
    private RectTransform xpBadge;
    private TextMeshProUGUI xpLevelText;
    private TextMeshProUGUI xpAmountText;
    private RectTransform xpFill;
    private float xpShownFill;
    private float xpTargetFill;
    private int xpShownLevel = -1;
    private Coroutine badgeRoutine;
    private Image flash;
    private Coroutine bannerRoutine;
    private Coroutine hintRoutine;
    private Coroutine shoutRoutine;
    private Coroutine flashRoutine;
    private Coroutine cardRoutine;
    private int lastTimerSecond = -1;

    private RectTransform leaderboard;
    private TextMeshProUGUI leaderboardText;
    private static readonly Vector2 CardBodySize = new Vector2(820f, 120f);

    private StarRow cardStars;
    private Button cardAgain, cardMenu;
    private System.Action onCardAgain, onCardMenu;
    private const float CardHeight = 520f, CardHeightWithButtons = 640f;

    /// <summary>True while the card shows Play Again / Main Menu buttons.</summary>
    public bool CardButtonsShown => cardMenu != null && cardMenu.gameObject.activeSelf && card.gameObject.activeSelf;

    public static GameHud Create()
    {
        var root = new GameObject("Game HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root.GetComponent<GraphicRaycaster>().enabled = false;
        var hud = root.AddComponent<GameHud>();
        hud.Build();
        return hud;
    }

    private void Build()
    {
        var rect = (RectTransform)transform;

        flash = NewImage("Flash", rect, new Color(1f, 1f, 1f, 0f));
        Stretch(flash.rectTransform);
        flash.raycastTarget = false;

        // Everything else stays clear of notches, rounded corners and the home bar.
        rect = NewChild("Safe Area", rect);
        Stretch(rect);
        rect.gameObject.AddComponent<SafeArea>();

        timerText = NewText("Timer", rect, 64, TextAlignmentOptions.Top);
        Anchor(timerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(400f, 90f));
        timerText.text = string.Empty;

        objectiveText = NewText("Objective", rect, 34, TextAlignmentOptions.TopLeft);
        Anchor(objectiveText.rectTransform, new Vector2(0f, 1f), new Vector2(36f, -30f), new Vector2(760f, 460f), new Vector2(0f, 1f));

        BuildXpBar(rect);
        BuildLeaderboard(rect);

        var banner = NewChild("Banner", rect);
        Anchor(banner, new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(1400f, 220f));
        bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerTitle = NewText("Title", banner, 92, TextAlignmentOptions.Center);
        Anchor(bannerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(1400f, 120f), new Vector2(0.5f, 1f));
        bannerSubtitle = NewText("Subtitle", banner, 40, TextAlignmentOptions.Center);
        Anchor(bannerSubtitle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(1400f, 80f), new Vector2(0.5f, 0f));

        hintText = NewText("Hint", rect, 38, TextAlignmentOptions.Center);
        Anchor(hintText.rectTransform, new Vector2(0.5f, 0.25f), Vector2.zero, new Vector2(1400f, 80f));
        hintGroup = hintText.gameObject.AddComponent<CanvasGroup>();
        hintGroup.alpha = 0f;

        shoutText = NewText("Shout", rect, 140, TextAlignmentOptions.Center);
        Anchor(shoutText.rectTransform, new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(1600f, 200f));
        shoutText.color = Gold;
        shoutText.fontStyle = FontStyles.Bold | FontStyles.Italic;
        shoutText.gameObject.SetActive(false);

        card = NewChild("Card", rect);
        Anchor(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 520f));
        var cardBackground = card.gameObject.AddComponent<Image>();
        cardBackground.color = new Color(0.08f, 0.09f, 0.16f, 0.88f);
        cardBackground.sprite = ProceduralSprites.RoundedRect;
        cardBackground.type = Image.Type.Sliced;
        cardGroup = card.gameObject.AddComponent<CanvasGroup>();
        cardTitle = NewText("Title", card, 76, TextAlignmentOptions.Center);
        Anchor(cardTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(860f, 100f), new Vector2(0.5f, 1f));
        cardBody = NewText("Body", card, 40, TextAlignmentOptions.Center);
        Anchor(cardBody.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(820f, 120f));
        cardFooter = NewText("Footer", card, 30, TextAlignmentOptions.Center);
        Anchor(cardFooter.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(860f, 60f), new Vector2(0.5f, 0f));
        cardFooter.color = new Color(1f, 1f, 1f, 0.75f);
        cardStars = StarRow.Create(card, 64f);
        Anchor((RectTransform)cardStars.transform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), ((RectTransform)cardStars.transform).sizeDelta, new Vector2(0.5f, 1f));
        cardStars.gameObject.SetActive(false);
        cardAgain = CardButton("Play Again", new Vector2(-200f, 140f), () => onCardAgain?.Invoke());
        cardMenu = CardButton("Main Menu", new Vector2(200f, 140f), () => onCardMenu?.Invoke());
        card.gameObject.SetActive(false);
    }

    private Button CardButton(string label, Vector2 position, System.Action onClick)
    {
        var image = NewImage(label, card, Color.white);
        image.sprite = ProceduralSprites.RoundedRect;
        image.type = Image.Type.Sliced;
        image.raycastTarget = true;
        Anchor(image.rectTransform, new Vector2(0.5f, 0f), position, new Vector2(360f, 84f));
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        // The menus' colours: dark when idle, gold when selected (controller) or hovered.
        var colors = button.colors;
        colors.normalColor = new Color(0.18f, 0.2f, 0.32f, 0.95f);
        colors.highlightedColor = new Color(1f, 0.82f, 0.2f, 1f);
        colors.selectedColor = new Color(1f, 0.82f, 0.2f, 1f);
        colors.pressedColor = new Color(1f, 0.7f, 0.1f, 1f);
        colors.colorMultiplier = 1f;
        button.colors = colors;
        button.onClick.AddListener(() => onClick());
        var text = NewText("Label", image.rectTransform, 36, TextAlignmentOptions.Center);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        text.text = label;
        text.raycastTarget = false;
        button.gameObject.SetActive(false);
        return button;
    }

    /// <summary>
    /// Shows Play Again (if <paramref name="again"/> is set) and Main Menu on the card that's up, selects the first
    /// for controllers and keyboards, and lets the mouse and touch click them.
    /// </summary>
    public void SetCardButtons(System.Action again, System.Action menu, string againLabel = null, string menuLabel = null)
    {
        cardAgain.GetComponentInChildren<TextMeshProUGUI>().text = againLabel ?? "Play Again";
        cardMenu.GetComponentInChildren<TextMeshProUGUI>().text = menuLabel ?? "Main Menu";
        onCardAgain = again;
        onCardMenu = menu;
        cardAgain.gameObject.SetActive(again != null);
        cardMenu.gameObject.SetActive(menu != null);
        ((RectTransform)cardMenu.transform).anchoredPosition = new Vector2(again != null ? 200f : 0f, 140f);
        card.sizeDelta = new Vector2(card.sizeDelta.x, CardHeightWithButtons);
        GetComponent<GraphicRaycaster>().enabled = true;
        var system = UnityEngine.EventSystems.EventSystem.current;
        if (system != null) system.SetSelectedGameObject(again != null ? cardAgain.gameObject : cardMenu.gameObject);
    }

    private void HideCardButtons()
    {
        if (cardAgain == null) return;
        onCardAgain = onCardMenu = null;
        cardAgain.gameObject.SetActive(false);
        cardMenu.gameObject.SetActive(false);
        card.sizeDelta = new Vector2(card.sizeDelta.x, CardHeight);
        GetComponent<GraphicRaycaster>().enabled = false;
    }

    private void BuildXpBar(RectTransform rect)
    {
        // Top right: a level badge and an XP bar, like Hole.io's size meter.
        var root = NewChild("XP", rect);
        Anchor(root, new Vector2(1f, 1f), new Vector2(-36f, -30f), new Vector2(600f, 84f), new Vector2(1f, 1f));

        var badgeImage = NewImage("Level Badge", root, new Color(1f, 0.82f, 0.2f));
        badgeImage.sprite = ProceduralSprites.RoundedRect;
        badgeImage.type = Image.Type.Sliced;
        xpBadge = badgeImage.rectTransform;
        Anchor(xpBadge, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(130f, 84f), new Vector2(0f, 0.5f));
        xpLevelText = NewText("Level", xpBadge, 44, TextAlignmentOptions.Center);
        Stretch(xpLevelText.rectTransform);
        xpLevelText.color = new Color(0.12f, 0.1f, 0.2f);
        xpLevelText.outlineWidth = 0f;
        xpLevelText.fontStyle = FontStyles.Bold;

        var back = NewImage("Bar", root, BarBack);
        back.sprite = ProceduralSprites.RoundedRect;
        back.type = Image.Type.Sliced;
        Anchor(back.rectTransform, new Vector2(0f, 0.5f), new Vector2(146f, 0f), new Vector2(454f, 44f), new Vector2(0f, 0.5f));

        var fill = NewImage("Fill", back.rectTransform, XpFill);
        fill.sprite = ProceduralSprites.RoundedRect;
        fill.type = Image.Type.Sliced;
        xpFill = fill.rectTransform;
        xpFill.anchorMin = Vector2.zero;
        xpFill.anchorMax = new Vector2(0f, 1f);
        xpFill.pivot = new Vector2(0f, 0.5f);
        xpFill.offsetMin = new Vector2(4f, 4f);
        xpFill.offsetMax = new Vector2(-4f, -4f);

        xpAmountText = NewText("Amount", back.rectTransform, 26, TextAlignmentOptions.Center);
        Stretch(xpAmountText.rectTransform);
    }

    /// <summary>Online Frenzy: everyone's score, live, under the XP bar.</summary>
    private void BuildLeaderboard(RectTransform rect)
    {
        var back = NewImage("Leaderboard", rect, BarBack);
        back.sprite = ProceduralSprites.RoundedRect;
        back.type = Image.Type.Sliced;
        leaderboard = back.rectTransform;
        Anchor(leaderboard, new Vector2(1f, 1f), new Vector2(-36f, -130f), new Vector2(520f, 230f), new Vector2(1f, 1f));
        leaderboardText = NewText("Rows", leaderboard, 32, TextAlignmentOptions.TopLeft);
        Stretch(leaderboardText.rectTransform);
        leaderboardText.rectTransform.offsetMin = new Vector2(22f, 12f);
        leaderboardText.rectTransform.offsetMax = new Vector2(-22f, -12f);
        leaderboardText.textWrappingMode = TextWrappingModes.NoWrap;
        leaderboardText.overflowMode = TextOverflowModes.Ellipsis;
        leaderboard.gameObject.SetActive(false);
    }

    /// <summary>
    /// Shows the online leaderboard, best first, this player's row (by key) in gold; null hides it. Names are
    /// other players' text: they arrive sanitized, and the rows are built so a name can't add tags.
    /// </summary>
    public void SetLeaderboard(System.Collections.Generic.IReadOnlyList<HouseFlippin.Core.OnlinePlayer> players, ulong me)
    {
        if (leaderboard == null) return;
        bool show = players != null && players.Count > 0;
        leaderboard.gameObject.SetActive(show);
        if (!show) return;
        leaderboardText.text = StandingRows(players, me, 32);
        leaderboard.sizeDelta = new Vector2(leaderboard.sizeDelta.x, 30f + 46f * players.Count);
    }

    private static string StandingRows(System.Collections.Generic.IReadOnlyList<HouseFlippin.Core.OnlinePlayer> players, ulong me, int size)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            string name = HouseFlippin.Core.PlayerNames.Sanitize(p.Name); // plain letters and digits: no tags can sneak in
            string row = $"{i + 1}.  {name}<pos=62%><b>{p.Score:N0}</b>";
            if (p.Waiting) row = $"<color=#FFFFFF77>{row}  <size=70%>reconnecting</size></color>";
            else if (me != 0 && p.Key == me) row = $"<color=#FFD133>{row}</color>";
            if (i > 0) sb.Append('\n');
            sb.Append(row);
        }
        return sb.ToString();
    }

    /// <summary>Online Frenzy's end card: the final standings, and the winner up top.</summary>
    public void ShowOnlineResult(System.Collections.Generic.IReadOnlyList<HouseFlippin.Core.OnlinePlayer> standings, ulong me, string footer)
    {
        int place = 0;
        for (int i = 0; i < standings.Count; i++) if (me != 0 && standings[i].Key == me) place = i + 1;
        string title = place == 1 ? "YOU WIN!" : place > 0 ? $"{Ordinal(place)} PLACE" : "TIME!";
        ShowCard(title, StandingRows(standings, me, 40), footer);
        cardBody.alignment = TextAlignmentOptions.Top;
        cardBody.rectTransform.sizeDelta = new Vector2(640f, 60f * Mathf.Max(1, standings.Count));
        cardBody.rectTransform.anchoredPosition = new Vector2(0f, 20f);
        cardTitle.color = place == 1 ? Gold : Color.white;
    }

    private static string Ordinal(int n) => n == 2 ? "2ND" : n == 3 ? "3RD" : n + "TH";

    private void Update()
    {
        if (xpFill == null) return;
        xpShownFill = Mathf.MoveTowards(xpShownFill, xpTargetFill, Time.unscaledDeltaTime * 1.5f);
        xpFill.anchorMax = new Vector2(Mathf.Max(0.04f, xpShownFill), 1f);
    }

    // ---------- XP and levels ----------

    /// <summary>Updates the level badge and XP bar. With <paramref name="instant"/> the bar jumps instead of filling.</summary>
    /// <summary>Shows or hides the whole HUD (hidden behind the title screen and main menu).</summary>
    public void SetVisible(bool visible)
    {
        var canvas = GetComponent<Canvas>();
        if (canvas != null) canvas.enabled = visible;
    }

    public void SetXp(int level, int xp, int xpToNext, bool instant)
    {
        float fill = xpToNext > 0 ? Mathf.Clamp01((float)xp / xpToNext) : 1f;
        if (level != xpShownLevel && xpShownLevel >= 0) xpShownFill = 0f;
        xpShownLevel = level;
        xpTargetFill = fill;
        if (instant) xpShownFill = fill;
        xpLevelText.text = "Lv " + level;
        xpAmountText.text = $"{xp} / {xpToNext} XP";
    }

    /// <summary>"LEVEL UP!" shout and a bounce on the level badge.</summary>
    public void LevelUp(int newLevel)
    {
        Shout("LEVEL UP!");
        ShowHint($"Level {newLevel}! You can flip bigger things now.", 2f);
        Restart(ref badgeRoutine, PunchRoutine(xpBadge, 1.6f, 0.45f));
    }

    /// <summary>Text that floats up from a point in the world, such as "+120 XP".</summary>
    public void PopText(Vector3 worldPosition, string message, bool big)
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 screen = cam.WorldToScreenPoint(worldPosition);
        if (screen.z <= 0f) return;
        var rect = (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, null, out var local)) return;

        var text = NewText("Pop", rect, big ? 64 : 46, TextAlignmentOptions.Center);
        Anchor(text.rectTransform, new Vector2(0.5f, 0.5f), local, new Vector2(900f, 120f));
        text.text = message;
        text.color = big ? new Color(1f, 0.82f, 0.2f) : XpFill;
        text.fontStyle = FontStyles.Bold;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        StartCoroutine(PopRoutine(text));
    }

    // ---------- Timer and objective ----------

    /// <summary>Shows the countdown. Pass infinity to hide it. Returns true when a new second ticks in the final ten.</summary>
    public bool SetTimer(float remainingSeconds)
    {
        if (float.IsInfinity(remainingSeconds))
        {
            timerText.text = string.Empty;
            lastTimerSecond = -1;
            return false;
        }

        timerText.text = HouseFlippin.Core.LevelTimer.Format(remainingSeconds);
        bool urgent = remainingSeconds <= 10f;
        timerText.color = urgent ? Warning : Color.white;
        float pulse = urgent ? 1f + 0.12f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f)) : 1f;
        timerText.rectTransform.localScale = Vector3.one * pulse;

        int second = Mathf.CeilToInt(remainingSeconds);
        bool tick = urgent && second != lastTimerSecond && second > 0;
        lastTimerSecond = second;
        return tick;
    }

    public void SetObjective(string objective, int done, int required)
    {
        objectiveText.text = required > 1 ? $"{objective}  <color=#FFD133>{done}/{required}</color>" : objective;
    }

    /// <summary>"Flip" with a line for each building the level needs, ticked and struck through once flipped.</summary>
    public void SetChecklist(System.Collections.Generic.IReadOnlyList<HouseFlippin.Core.ChecklistItem> items)
    {
        var text = new System.Text.StringBuilder("Flip");
        foreach (var item in items)
        {
            text.Append("\n<size=80%>");
            text.Append(item.Done
                ? $"<color=#7CFC00>[X]  <s>{item.Name}</s></color>"
                : $"<color=#FFFFFFB0>[  ]</color>  {item.Name}");
            text.Append("</size>");
        }
        objectiveText.text = text.ToString();
    }

    // ---------- Transient messages ----------

    public void ShowLevelBanner(string title, string subtitle)
    {
        bannerTitle.text = title;
        bannerSubtitle.text = subtitle;
        Restart(ref bannerRoutine, FadeInHoldOut(bannerGroup, 0.25f, 2.2f, 0.5f));
    }

    public void ShowHint(string message, float seconds = 2f)
    {
        hintText.text = message;
        Restart(ref hintRoutine, FadeInHoldOut(hintGroup, 0.1f, seconds, 0.3f));
    }

    public void Shout(string message)
    {
        shoutText.text = message;
        Restart(ref shoutRoutine, ShoutRoutine());
    }

    public void Flash(float strength = 0.6f)
    {
        if (!SaveStore.Settings.ScreenFlashes) return;
        Restart(ref flashRoutine, FlashRoutine(strength));
    }

    // ---------- Cards ----------

    /// <param name="stars">Stars for this clear (0 = the stage has none).</param>
    /// <param name="starNote">A line about the stars: a new best, or what the next star needs.</param>
    public void ShowStageClear(string stageName, float seconds, int fromLevel, int toLevel, int stageXp, int timeBonusXp, int stars = 0, string starNote = null)
    {
        string levels = toLevel > fromLevel ? $"Lv {fromLevel}  >  <color=#FFD133>Lv {toLevel}</color>" : $"Lv {toLevel}";
        string bonus = timeBonusXp > 0 ? $"   Time bonus +{timeBonusXp} XP" : string.Empty;
        string note = string.IsNullOrEmpty(starNote) ? string.Empty : $"\n<size=30><color=#FFD133>{starNote}</color></size>";
        ShowCard("LEVEL UP!",
            $"{levels}\n<size=34>{stageName} cleared in {HouseFlippin.Core.LevelTimer.Format(seconds)}\nStage bonus +{stageXp} XP{bonus}</size>{note}",
            stars > 0 ? HouseFlippin.Core.StageStars.Describe(stars) : string.Empty);
        cardTitle.color = new Color(1f, 0.82f, 0.2f);
        if (stars > 0)
        {
            cardStars.Set(stars);
            cardStars.gameObject.SetActive(true);
            cardBody.rectTransform.anchoredPosition = new Vector2(0f, -50f);
        }
    }

    public void ShowTimeUp(string retryPrompt)
    {
        ShowCard("TIME'S UP!", "So close. The houses are still standing.", retryPrompt);
        cardTitle.color = Warning;
    }

    public void ShowFinale(float totalSeconds, int playerLevel, long totalXp, string footer)
    {
        ShowCard("YOU FLIPPED THEM ALL!",
            $"Reached Lv {playerLevel}  ({totalXp:N0} XP)\n<size=34>Total time {HouseFlippin.Core.LevelTimer.Format(totalSeconds)}</size>",
            footer);
    }

    /// <param name="extra">Extra lines under the score (Daily goal and streak, or why the run doesn't count).</param>
    public void ShowTimeAttackResult(long score, int flips, int playerLevel, long previousBest, bool newBest, string footer, string extra = null)
    {
        string best = newBest
            ? (previousBest > 0 ? $"<color=#FFD133>New best!</color>  (was {previousBest:N0})" : "<color=#FFD133>New best!</color>")
            : previousBest > 0 ? $"Best {previousBest:N0}" : string.Empty;
        string lines = string.IsNullOrEmpty(extra) ? string.Empty : "\n" + extra;
        ShowCard("TIME!",
            $"Score {score:N0}\n<size=34>{flips} flips, reached Lv {playerLevel}\n{best}{lines}</size>",
            footer);
        cardTitle.color = new Color(1f, 0.82f, 0.2f);
    }

    public void HideCard()
    {
        HideCardButtons();
        if (cardRoutine != null) StopCoroutine(cardRoutine);
        cardRoutine = null;
        card.gameObject.SetActive(false);
    }

    private void ShowCard(string title, string body, string footer)
    {
        HideCardButtons();
        cardStars.gameObject.SetActive(false);
        cardBody.rectTransform.anchoredPosition = new Vector2(0f, -10f);
        cardBody.rectTransform.sizeDelta = CardBodySize;
        cardBody.alignment = TextAlignmentOptions.Center;
        cardTitle.text = title;
        cardTitle.color = Color.white;
        cardBody.text = body;
        cardFooter.text = footer;
        card.gameObject.SetActive(true);
        Restart(ref cardRoutine, CardRoutine());
    }

    // ---------- Animation ----------

    private IEnumerator CardRoutine()
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.3f;
            float k = HouseFlippin.Core.Easing.OutBack(t);
            card.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, k);
            cardGroup.alpha = Mathf.Clamp01(t * 2f);
            yield return null;
        }
        card.localScale = Vector3.one;
        cardRoutine = null;
    }

    private IEnumerator PunchRoutine(RectTransform target, float scale, float seconds)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / seconds)
        {
            target.localScale = Vector3.one * Mathf.LerpUnclamped(scale, 1f, HouseFlippin.Core.Easing.OutBack(t));
            yield return null;
        }
        target.localScale = Vector3.one;
        badgeRoutine = null;
    }

    private IEnumerator PopRoutine(TextMeshProUGUI text)
    {
        var rt = text.rectTransform;
        Vector2 start = rt.anchoredPosition;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.1f)
        {
            rt.anchoredPosition = start + new Vector2(0f, 160f * HouseFlippin.Core.Easing.OutCubic(t));
            rt.localScale = Vector3.one * Mathf.LerpUnclamped(1.6f, 1f, HouseFlippin.Core.Easing.OutBack(Mathf.Min(1f, t * 4f)));
            text.alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            yield return null;
        }
        Destroy(text.gameObject);
    }

    private IEnumerator FadeInHoldOut(CanvasGroup group, float fadeIn, float hold, float fadeOut)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / fadeIn)
        {
            group.alpha = t;
            yield return null;
        }
        group.alpha = 1f;
        yield return new WaitForSecondsRealtime(hold);
        for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / fadeOut)
        {
            group.alpha = t;
            yield return null;
        }
        group.alpha = 0f;
    }

    private IEnumerator ShoutRoutine()
    {
        shoutText.gameObject.SetActive(true);
        var rt = shoutText.rectTransform;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.25f)
        {
            rt.localScale = Vector3.one * Mathf.LerpUnclamped(2.2f, 1f, HouseFlippin.Core.Easing.OutBack(t));
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-12f, -4f, t));
            shoutText.alpha = 1f;
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.5f);
        for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.25f)
        {
            shoutText.alpha = t;
            yield return null;
        }
        shoutText.gameObject.SetActive(false);
    }

    private IEnumerator FlashRoutine(float strength)
    {
        for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.25f)
        {
            flash.color = new Color(1f, 1f, 1f, strength * t * t);
            yield return null;
        }
        flash.color = new Color(1f, 1f, 1f, 0f);
    }

    private void Restart(ref Coroutine routine, IEnumerator next)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(next);
    }

    // ---------- Builders ----------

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
        text.outlineWidth = 0.18f;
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
}
