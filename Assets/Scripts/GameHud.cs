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
    private static readonly Color Empty = new Color(1f, 1f, 1f, 0.18f);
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
    private Image[] stars;
    private Image flash;
    private Coroutine bannerRoutine;
    private Coroutine hintRoutine;
    private Coroutine shoutRoutine;
    private Coroutine flashRoutine;
    private Coroutine cardRoutine;
    private int lastTimerSecond = -1;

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

        timerText = NewText("Timer", rect, 64, TextAlignmentOptions.Top);
        Anchor(timerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(400f, 90f));
        timerText.text = string.Empty;

        objectiveText = NewText("Objective", rect, 34, TextAlignmentOptions.TopLeft);
        Anchor(objectiveText.rectTransform, new Vector2(0f, 1f), new Vector2(36f, -30f), new Vector2(760f, 120f), new Vector2(0f, 1f));

        var banner = NewChild("Banner", rect);
        Anchor(banner, new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(1400f, 220f));
        bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerTitle = NewText("Title", banner, 92, TextAlignmentOptions.Center);
        Anchor(bannerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(1400f, 120f), new Vector2(0.5f, 1f));
        bannerSubtitle = NewText("Subtitle", banner, 40, TextAlignmentOptions.Center);
        Anchor(bannerSubtitle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(1400f, 80f), new Vector2(0.5f, 0f));

        hintText = NewText("Hint", rect, 38, TextAlignmentOptions.Center);
        Anchor(hintText.rectTransform, new Vector2(0.5f, 0.2f), Vector2.zero, new Vector2(1400f, 80f));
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
        stars = new Image[3];
        for (int i = 0; i < stars.Length; i++)
        {
            stars[i] = NewImage("Star " + (i + 1), card, Empty);
            stars[i].sprite = ProceduralSprites.Star;
            stars[i].preserveAspect = true;
            Anchor(stars[i].rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 1) * 130f, -205f), new Vector2(110f, 110f));
        }
        card.gameObject.SetActive(false);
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
        Restart(ref flashRoutine, FlashRoutine(strength));
    }

    // ---------- Cards ----------

    public void ShowLevelComplete(string levelName, float seconds, int starCount)
    {
        ShowCard("FLIPPED!", $"{levelName}\n<size=34>Time {HouseFlippin.Core.LevelTimer.Format(seconds)}</size>", string.Empty, starCount);
    }

    public void ShowTimeUp(string retryPrompt)
    {
        ShowCard("TIME'S UP!", "So close. The houses are still standing.", retryPrompt, -1);
        cardTitle.color = Warning;
    }

    public void ShowFinale(float totalSeconds, int totalStars, int maxStars, string footer)
    {
        ShowCard("YOU FLIPPED THEM ALL!",
            $"Total time {HouseFlippin.Core.LevelTimer.Format(totalSeconds)}\nStars {totalStars}/{maxStars}",
            footer, -1);
    }

    public void HideCard()
    {
        if (cardRoutine != null) StopCoroutine(cardRoutine);
        cardRoutine = null;
        card.gameObject.SetActive(false);
    }

    private void ShowCard(string title, string body, string footer, int starCount)
    {
        cardTitle.text = title;
        cardTitle.color = Color.white;
        cardBody.text = body;
        cardFooter.text = footer;
        bool showStars = starCount >= 0;
        for (int i = 0; i < stars.Length; i++)
        {
            stars[i].gameObject.SetActive(showStars);
            stars[i].color = Empty;
        }
        cardBody.rectTransform.anchoredPosition = new Vector2(0f, showStars ? -90f : -10f);
        card.gameObject.SetActive(true);
        Restart(ref cardRoutine, CardRoutine(starCount));
    }

    // ---------- Animation ----------

    private IEnumerator CardRoutine(int starCount)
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

        for (int i = 0; i < starCount && i < stars.Length; i++)
        {
            yield return new WaitForSecondsRealtime(0.18f);
            stars[i].color = Gold;
            float s = 0f;
            while (s < 1f)
            {
                s += Time.unscaledDeltaTime / 0.25f;
                stars[i].rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(1.8f, 1f, HouseFlippin.Core.Easing.OutBack(s));
                yield return null;
            }
        }
        cardRoutine = null;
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
