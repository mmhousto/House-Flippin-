using System;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// On-screen controls for phones and tablets, built in code like the HUD: a floating joystick on the
/// left half of the screen (push it all the way to run), FLIP and Jump buttons on the right, a Pause
/// button, and Retry / Menu buttons when a result card is waiting for an answer.
/// Shown on mobile, and on any device while the touch screen is the last thing used; hidden in menus.
/// They feed the player's StarterAssetsInputs, the same as a controller.
/// </summary>
public class TouchControls : MonoBehaviour
{
    public static TouchControls Instance { get; private set; }

    /// <summary>True while the on-screen FLIP button is held (for the Hold to flip option).</summary>
    public static bool FlipHeld { get; private set; }

    /// <summary>
    /// True when the touch screen is the input used most recently, or on a phone or tablet before
    /// anything has been touched. A controller or keyboard used later takes over the prompts.
    /// </summary>
    public static bool LastInputWasTouch
    {
        get
        {
            var touch = Touchscreen.current;
            if (touch == null) return false;
            double other = Math.Max(Gamepad.current != null ? Gamepad.current.lastUpdateTime : -1,
                Math.Max(Keyboard.current != null ? Keyboard.current.lastUpdateTime : -1, Mouse.current != null ? Mouse.current.lastUpdateTime : -1));
            if (touch.lastUpdateTime <= 0 && other <= 0) return Application.isMobilePlatform;
            return touch.lastUpdateTime >= other;
        }
    }

    /// <summary>Set by the GameManager while a card (time up, results) waits for Retry or Menu.</summary>
    public static bool CardButtons { get; set; }

    private static bool pauseTapped, retryTapped;

    /// <summary>True once after Pause (or Menu on a card) was tapped.</summary>
    public static bool ConsumePause()
    {
        bool tapped = pauseTapped;
        pauseTapped = false;
        return tapped;
    }

    /// <summary>True once after Retry was tapped on a card.</summary>
    public static bool ConsumeRetry()
    {
        bool tapped = retryTapped;
        retryTapped = false;
        return tapped;
    }

    private Canvas canvas;
    private RectTransform play, card;
    private StarterAssetsInputs inputs;

    public static TouchControls Create()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("Touch Controls");
        Instance = go.AddComponent<TouchControls>();
        return Instance;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        FlipHeld = false;
        CardButtons = false;
    }

    private void Awake()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150; // above the HUD, below the menus
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        var safe = NewRect("Safe Area", transform);
        Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();

        play = NewRect("Play", safe);
        Stretch(play);
        BuildStick(play);
        var flip = Button(play, "FLIP", new Vector2(1f, 0f), new Vector2(-300f, 230f), 230f, new Color(1f, 0.82f, 0.2f, 0.85f));
        flip.Down += () => { FlipHeld = true; Inputs()?.FlipInput(true); };
        flip.Up += () => { FlipHeld = false; Inputs()?.FlipInput(false); };
        var jump = Button(play, "JUMP", new Vector2(1f, 0f), new Vector2(-110f, 110f), 160f, new Color(1f, 1f, 1f, 0.6f));
        jump.Down += () => Inputs()?.JumpInput(true);
        jump.Up += () => Inputs()?.JumpInput(false);
        var pause = Button(play, "II", new Vector2(1f, 1f), new Vector2(-90f, -170f), 110f, new Color(1f, 1f, 1f, 0.5f));
        pause.Down += () => pauseTapped = true;

        card = NewRect("Card Buttons", safe);
        Stretch(card);
        var retry = Button(card, "RETRY", new Vector2(0.5f, 0f), new Vector2(-170f, 110f), 150f, new Color(1f, 0.82f, 0.2f, 0.9f));
        retry.Down += () => retryTapped = true;
        var menu = Button(card, "MENU", new Vector2(0.5f, 0f), new Vector2(170f, 110f), 150f, new Color(1f, 1f, 1f, 0.75f));
        menu.Down += () => pauseTapped = true;
    }

    private void Update()
    {
        bool touch = LastInputWasTouch;
        bool paused = TimeController.Instance != null && TimeController.Instance.Paused;
        bool showPlay = touch && !paused && !CardButtons;
        // The game-over card has its own Play Again / Main Menu buttons now.
        bool showCard = false;
        if (play.gameObject.activeSelf != showPlay)
        {
            play.gameObject.SetActive(showPlay);
            if (!showPlay) Release();
        }
        if (card.gameObject.activeSelf != showCard) card.gameObject.SetActive(showCard);
    }

    /// <summary>Lets go of everything (controls hidden mid-press), so the player doesn't keep running.</summary>
    private void Release()
    {
        FlipHeld = false;
        var i = Inputs();
        if (i == null) return;
        i.MoveInput(Vector2.zero);
        i.SprintInput(false);
        i.JumpInput(false);
        i.FlipInput(false);
    }

    private StarterAssetsInputs Inputs()
    {
        if (inputs == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) inputs = player.GetComponent<StarterAssetsInputs>();
        }
        return inputs;
    }

    // ---------- Building ----------

    private void BuildStick(RectTransform parent)
    {
        // The left 45% of the screen: touch anywhere there and the stick appears under the thumb.
        var zone = NewRect("Stick Zone", parent);
        zone.anchorMin = new Vector2(0f, 0f);
        zone.anchorMax = new Vector2(0.45f, 0.75f);
        zone.offsetMin = zone.offsetMax = Vector2.zero;
        var zoneImage = zone.gameObject.AddComponent<Image>();
        zoneImage.color = new Color(0f, 0f, 0f, 0f); // invisible, but catches touches

        var ring = NewRect("Stick", zone);
        ring.anchorMin = ring.anchorMax = new Vector2(0f, 0f);
        ring.sizeDelta = new Vector2(260f, 260f);
        ring.anchoredPosition = new Vector2(260f, 240f);
        var ringImage = ring.gameObject.AddComponent<Image>();
        ringImage.sprite = ProceduralSprites.RoundedRect;
        ringImage.type = Image.Type.Sliced;
        ringImage.color = new Color(1f, 1f, 1f, 0.18f);
        ringImage.raycastTarget = false;

        var knob = NewRect("Knob", ring);
        knob.sizeDelta = new Vector2(120f, 120f);
        var knobImage = knob.gameObject.AddComponent<Image>();
        knobImage.sprite = ProceduralSprites.RoundedRect;
        knobImage.type = Image.Type.Sliced;
        knobImage.color = new Color(1f, 1f, 1f, 0.55f);
        knobImage.raycastTarget = false;

        var stick = zone.gameObject.AddComponent<TouchStick>();
        stick.ring = ring;
        stick.knob = knob;
        stick.Moved += v =>
        {
            var i = Inputs();
            if (i == null) return;
            i.analogMovement = true;
            i.MoveInput(v);
            i.SprintInput(v.magnitude > 0.9f); // push all the way to run
        };
    }

    private static TouchButton Button(RectTransform parent, string label, Vector2 anchor, Vector2 position, float size, Color color)
    {
        var rt = NewRect(label, parent);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = position;
        var image = rt.gameObject.AddComponent<Image>();
        image.sprite = ProceduralSprites.RoundedRect;
        image.type = Image.Type.Sliced;
        image.color = color;
        var text = NewRect("Label", rt).gameObject.AddComponent<TextMeshProUGUI>();
        GameFont.Apply(text);
        Stretch(text.rectTransform);
        text.text = label;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = size * 0.26f;
        text.fontStyle = FontStyles.Bold;
        text.color = new Color(0.1f, 0.1f, 0.1f, 1f);
        text.raycastTarget = false;
        return rt.gameObject.AddComponent<TouchButton>();
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}

/// <summary>A button that reports press and release (FLIP and Jump need held states, not clicks).</summary>
public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public event Action Down;
    public event Action Up;
    private bool held;

    public void OnPointerDown(PointerEventData e)
    {
        held = true;
        transform.localScale = Vector3.one * 0.92f;
        Down?.Invoke();
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (!held) return;
        held = false;
        transform.localScale = Vector3.one;
        Up?.Invoke();
    }

    private void OnDisable()
    {
        if (held) OnPointerUp(null);
    }
}

/// <summary>A floating joystick: appears where the thumb lands in its zone, reports -1..1 on each axis.</summary>
public class TouchStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public RectTransform ring, knob;
    public event Action<Vector2> Moved;
    private Vector2 home;
    private int pointer = int.MinValue;

    private void Start() => home = ring.anchoredPosition;

    public void OnPointerDown(PointerEventData e)
    {
        if (pointer != int.MinValue) return; // one thumb at a time
        pointer = e.pointerId;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var local))
        {
            var zone = (RectTransform)transform;
            ring.anchoredPosition = local - zone.rect.min;
        }
        OnDrag(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != pointer) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(ring, e.position, e.pressEventCamera, out var local)) return;
        float radius = ring.rect.width * 0.5f;
        var v = Vector2.ClampMagnitude(local / Mathf.Max(1f, radius), 1f);
        knob.anchoredPosition = v * radius;
        Moved?.Invoke(v);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e != null && e.pointerId != pointer) return;
        pointer = int.MinValue;
        knob.anchoredPosition = Vector2.zero;
        ring.anchoredPosition = home;
        Moved?.Invoke(Vector2.zero);
    }

    private void OnDisable()
    {
        if (pointer != int.MinValue) OnPointerUp(null);
    }
}

/// <summary>Keeps its RectTransform inside the screen's safe area (notches, rounded corners, the home bar).</summary>
public class SafeArea : MonoBehaviour
{
    private Rect applied;
    private Vector2Int screen;

    private void Update()
    {
        var area = Screen.safeArea;
        if (area == applied && screen.x == Screen.width && screen.y == Screen.height) return;
        applied = area;
        screen = new Vector2Int(Screen.width, Screen.height);
        if (Screen.width <= 0 || Screen.height <= 0) return;
        var rt = (RectTransform)transform;
        rt.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        rt.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
