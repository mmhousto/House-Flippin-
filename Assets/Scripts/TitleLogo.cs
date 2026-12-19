using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The title screen's picture: an opaque sky with a slowly turning sunburst, the HOUSE FLIPPIN' logo over
/// a house, and Niko and Koko either side. They take turns: one does the flip animation while the other
/// idles, and each flip sends the house up and over backwards. Confetti pops the moment the house leaves
/// the ground, dust puffs where it lands, and the logo punches. The house, kids and particles render
/// through CharacterPreview slots. Unscaled time throughout.
/// </summary>
public class TitleLogo : MonoBehaviour
{
    /// <summary>The house it flips, copied into Resources by House Flippin > Set Up Font and Title.</summary>
    public const string HouseResource = "Title/TitleHouse";

    private const float Cycle = 3.4f;  // seconds per flip, rest included
    private const float Rest = 1.1f;   // sitting still
    private const float Crouch = 0.22f;
    private const float Air = 0.95f;   // in the air
    private const float Hop = 0.45f;   // hop height, in house sizes
    private const float KidLead = 0.3f; // the kid starts the flip move this long before the house goes

    private RectTransform words, sunburst, backdrop;
    private CharacterPreview house;
    private readonly CharacterPreview[] kids = new CharacterPreview[2];
    private ParticleSystem dust, confetti;
    private Vector3 restPosition;
    private Quaternion restRotation;
    private float size = 1f;
    private float clock;
    private int cycle;
    private bool kidFlipped, launched, landed;
    private float punch;

    /// <summary>Builds the title picture on <paramref name="panel"/>, with the logo centred on <paramref name="anchor"/>.</summary>
    public static TitleLogo Create(RectTransform panel, Vector2 anchor)
    {
        var go = new GameObject("Logo", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(panel, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = TitleArt.WordsSize;
        var logo = go.AddComponent<TitleLogo>();
        logo.Build(panel, rt, anchor);
        return logo;
    }

    private void Build(RectTransform panel, RectTransform rt, Vector2 anchor)
    {
        // The sky fills the whole screen, notch included, so it goes on the canvas behind the screen
        // (which keeps to the safe area). It goes when the title does.
        if (panel.parent is RectTransform canvas)
        {
            backdrop = new GameObject("Title Sky", typeof(RectTransform)).GetComponent<RectTransform>();
            backdrop.SetParent(canvas, false);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            backdrop.SetSiblingIndex(panel.GetSiblingIndex());
            sunburst = TitleArt.Backdrop(backdrop, anchor, 2600f);
        }

        // Niko and Koko, either side, turned toward the logo.
        kids[0] = Kid(panel, CharacterPreview.TitleLeft, MainCharacters.Niko, new Vector2(0.15f, 0.42f), 25f);
        kids[1] = Kid(panel, CharacterPreview.TitleRight, MainCharacters.Koko, new Vector2(0.85f, 0.42f), -25f);

        // The house, behind the words and the kids. It renders full screen (in the sky, behind the
        // screen) so confetti can fly anywhere; the house itself sits just above the logo's middle and
        // hops up above it.
        var source = Resources.Load<GameObject>(HouseResource) ?? SceneHouse();
        if (source != null && backdrop != null)
        {
            house = CharacterPreview.Slot(CharacterPreview.Title);
            int width = 1920, height = Mathf.RoundToInt(1920f * Screen.height / Mathf.Max(1, Screen.width));
            house.Resize(width, height);
            float logoY = anchor.y + 150f / 1080f;
            house.ShowObject(source, 32f, Hop, 12f, 720f / 1080f, logoY);
            if (house.HasModel)
            {
                var image = new GameObject("House", typeof(RectTransform)).AddComponent<RawImage>();
                var irt = image.rectTransform;
                irt.SetParent(backdrop, false);
                irt.anchorMin = Vector2.zero;
                irt.anchorMax = Vector2.one;
                irt.offsetMin = irt.offsetMax = Vector2.zero;
                image.texture = house.Output;
                image.raycastTarget = false;
                restPosition = house.Model.localPosition;
                restRotation = house.Model.localRotation;
                size = HouseSize(house.Model);
                var material = TitleArt.DustMaterial();
                dust = TitleArt.Dust(house.transform, CharacterPreview.PreviewLayer, size, material);
                confetti = TitleArt.Confetti(house.transform, CharacterPreview.PreviewLayer, size, TitleArt.ConfettiMaterial(material));
            }
        }

        words = TitleArt.Words(rt);
        clock = Rest * 0.4f; // the first flip comes soon
    }

    private static CharacterPreview Kid(RectTransform panel, int slot, string id, Vector2 anchor, float yaw)
    {
        var preview = CharacterPreview.Slot(slot);
        preview.Pose(yaw, 6f);
        preview.Show(CharacterCatalog.Get(id));
        if (!preview.HasModel) return null; // not set up yet: the title works without them

        var image = new GameObject(id, typeof(RectTransform)).AddComponent<RawImage>();
        var rt = image.rectTransform;
        rt.SetParent(panel, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = new Vector2(560f, 560f);
        image.texture = preview.Output;
        image.raycastTarget = false;
        return preview;
    }

    private void OnDestroy()
    {
        if (backdrop != null) Destroy(backdrop.gameObject);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        punch = Mathf.MoveTowards(punch, 0f, dt * 3f);
        float breathe = 1f + 0.015f * Mathf.Sin(Time.unscaledTime * 2.2f);
        float pop = 1f + 0.14f * Ease(punch);
        words.localScale = Vector3.one * breathe * pop;
        if (sunburst != null) sunburst.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 6f);

        clock += dt;
        if (clock >= Cycle)
        {
            clock -= Cycle;
            cycle++;
            kidFlipped = launched = landed = false;
        }
        float takeOff = Rest + Crouch;

        // This round's kid does the flip move just before the house goes; the other one idles.
        if (!kidFlipped && clock >= takeOff - KidLead)
        {
            kidFlipped = true;
            var kid = kids[cycle % 2] ?? kids[(cycle + 1) % 2];
            if (kid != null) kid.TriggerFlip();
        }

        if (house == null || house.Model == null) return;
        var model = house.Model;

        if (clock < Rest)
        {
            model.localPosition = restPosition;
            model.localRotation = restRotation;
            model.localScale = Vector3.one;
        }
        else if (clock < takeOff)
        {
            // Squash down before the hop.
            float u = (clock - Rest) / Crouch;
            float squash = Mathf.Sin(u * Mathf.PI * 0.5f) * 0.12f;
            model.localScale = new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f);
            model.localPosition = restPosition - Vector3.up * size * squash * 0.5f;
        }
        else if (clock < takeOff + Air)
        {
            // Confetti the moment it's flipped.
            if (!launched)
            {
                launched = true;
                punch = 0.6f;
                TitleArt.Pop(confetti, model.position, 110);
            }
            // Up, over backwards (away from the camera) with a little roll, and down.
            float u = (clock - takeOff) / Air;
            model.localScale = Vector3.one;
            model.localPosition = restPosition + Vector3.up * (size * 2f * Hop * Mathf.Sin(u * Mathf.PI));
            float turn = Mathf.SmoothStep(0f, 1f, u);
            model.localRotation = restRotation * Quaternion.Euler(-360f * turn, 0f, 20f * Mathf.Sin(u * Mathf.PI));
        }
        else
        {
            if (!landed)
            {
                landed = true;
                punch = 1f;
                if (dust != null)
                {
                    dust.transform.position = model.position - Vector3.up * size * 0.5f;
                    dust.Emit(40);
                }
            }
            // Settle: a quick squash after the slam.
            float u = Mathf.Clamp01((clock - takeOff - Air) / 0.3f);
            float squash = Mathf.Sin(u * Mathf.PI) * 0.1f * (1f - u);
            model.localScale = new Vector3(1f + squash, 1f - squash, 1f + squash);
            model.localPosition = restPosition;
            model.localRotation = restRotation;
        }
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    /// <summary>Height of the house's renderers, for the hop and the particles.</summary>
    private static float HouseSize(Transform model)
    {
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 1f;
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return Mathf.Max(0.5f, b.size.y);
    }

    /// <summary>With no house set up, borrow the first house in the scene.</summary>
    private static GameObject SceneHouse()
    {
        foreach (var f in FindObjectsByType<Flippable>(FindObjectsInactive.Exclude))
            if (f.name.Contains("House") || f.name.Contains("Single Family")) return f.gameObject;
        return null;
    }
}
