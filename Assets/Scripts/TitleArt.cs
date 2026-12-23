using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The pieces of the title look, shared by the title screen (TitleLogo) and the store-art renders
/// (House Flippin > Capture Store Art): the stacked HOUSE FLIPPIN' words, the sky backdrop with its
/// sunburst, and the confetti and dust bursts.
/// </summary>
public static class TitleArt
{
    public static readonly Color LogoTop = new Color(1f, 0.89f, 0.35f);   // sunny yellow
    public static readonly Color LogoBottom = new Color(1f, 0.55f, 0.12f); // orange
    public static readonly Color Ink = new Color(0.08f, 0.09f, 0.2f);
    public static readonly Color Shadow = new Color(0f, 0f, 0.05f, 0.55f); // the logo's drop shadow
    public static readonly Color[] ConfettiColors =
    {
        new Color(1f, 0.82f, 0.2f), new Color(1f, 0.38f, 0.38f), new Color(0.3f, 0.62f, 0.95f),
        new Color(0.42f, 0.8f, 0.42f), new Color(0.98f, 0.55f, 0.8f), new Color(0.65f, 0.45f, 0.95f), Color.white,
    };

    /// <summary>Size of the words box at scale 1, in canvas units (the title canvas is 1080 high).</summary>
    public static readonly Vector2 WordsSize = new Vector2(1400f, 520f);

    // ---------- Words ----------

    /// <summary>HOUSE over FLIPPIN', tilted, in the game font: yellow-to-orange, thick navy outline, drop shadow.</summary>
    public static RectTransform Words(Transform parent, float scale = 1f)
    {
        var words = new GameObject("Words", typeof(RectTransform)).GetComponent<RectTransform>();
        words.SetParent(parent, false);
        words.anchorMin = words.anchorMax = new Vector2(0.5f, 0.5f);
        words.sizeDelta = WordsSize;
        words.localScale = Vector3.one * scale;
        words.localRotation = Quaternion.Euler(0f, 0f, 4f);
        Word(words, "HOUSE", 150f, new Vector2(-40f, 110f));
        Word(words, "FLIPPIN'", 205f, new Vector2(20f, -85f));
        return words;
    }

    /// <summary>
    /// One line in the logo's style (yellow-to-orange, thick navy outline, drop shadow), shrunk to fit
    /// <paramref name="maxWidth"/> if it's long. For the store pictures' names.
    /// </summary>
    public static void Label(RectTransform parent, string word, float fontSize, Vector2 position, float maxWidth)
    {
        foreach (var text in Word(parent, word, fontSize, position))
        {
            text.rectTransform.sizeDelta = new Vector2(maxWidth, fontSize * 1.1f);
            text.enableAutoSizing = true;
            text.fontSizeMax = fontSize;
            text.fontSizeMin = fontSize * 0.4f;
        }
    }

    private static TextMeshProUGUI[] Word(RectTransform parent, string word, float fontSize, Vector2 position)
    {
        // The drop shadow is a dark copy of the word, drawn first and offset down-right. (A TMP underlay
        // can't reach this far past the thick outline: it runs off the edge of the font's distance field
        // and gets cut off along the bottom.)
        var shadow = WordText(parent, word + " Shadow", word, fontSize, position + new Vector2(0.04f, -0.06f) * fontSize);
        shadow.color = Shadow;
        shadow.outlineColor = Shadow;

        var text = WordText(parent, word, word, fontSize, position);
        text.enableVertexGradient = true;
        text.colorGradient = new VertexGradient(LogoTop, LogoTop, LogoBottom, LogoBottom);
        text.outlineColor = Ink;
        return new[] { shadow, text };
    }

    private static TextMeshProUGUI WordText(RectTransform parent, string name, string word, float fontSize, Vector2 position)
    {
        var text = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        GameFont.Apply(text);
        var rt = text.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(WordsSize.x, fontSize * 1.1f);
        rt.anchoredPosition = position;
        text.text = word;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.characterSpacing = 2f;
        text.outlineWidth = 0.28f; // thick, so it reads over the house and any background
        return text;
    }

    // ---------- Backdrop ----------

    /// <summary>
    /// Fills <paramref name="target"/> with the opaque sky, and puts a big sunburst centred on
    /// <paramref name="sunAnchor"/> (returned, to turn slowly).
    /// </summary>
    public static RectTransform Backdrop(RectTransform target, Vector2 sunAnchor, float sunSize)
    {
        var sky = new GameObject("Sky", typeof(RectTransform)).AddComponent<RawImage>();
        sky.rectTransform.SetParent(target, false);
        Stretch(sky.rectTransform);
        sky.texture = ProceduralSprites.SkyGradient;
        sky.color = Color.white;
        sky.raycastTarget = false;

        var sun = new GameObject("Sunburst", typeof(RectTransform)).AddComponent<RawImage>();
        var rt = sun.rectTransform;
        rt.SetParent(target, false);
        rt.anchorMin = rt.anchorMax = sunAnchor;
        rt.sizeDelta = new Vector2(sunSize, sunSize);
        sun.texture = ProceduralSprites.Sunburst;
        sun.color = new Color(1f, 1f, 1f, 0.22f);
        sun.raycastTarget = false;
        return rt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // ---------- Particles ----------

    /// <summary>
    /// The flip dust material from the scene, or one made from the URP particle shader (which the dust
    /// material keeps in the build).
    /// </summary>
    public static Material DustMaterial(Material template = null)
    {
        if (template == null)
        {
            var juice = Object.FindAnyObjectByType<FlipJuice>();
            if (juice != null) template = juice.dustMaterial;
        }
        if (template != null) return template;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) return null;
        var material = new Material(shader) { name = "Title Dust (runtime)" };
        material.SetTexture("_BaseMap", ProceduralSprites.SoftCircle);
        FlipJuice.MakeTransparent(material);
        return material;
    }

    /// <summary>A copy of the dust material with a confetti-piece texture, white so each piece takes its own colour.</summary>
    public static Material ConfettiMaterial(Material dust)
    {
        if (dust == null) return null;
        var material = new Material(dust) { name = "Title Confetti", hideFlags = HideFlags.DontSave };
        material.SetTexture("_BaseMap", ProceduralSprites.ConfettiPiece);
        material.SetColor("_BaseColor", Color.white);
        return material;
    }

    /// <summary>Confetti that bursts up and out from where it's emitted and tumbles down. Sizes scale with <paramref name="size"/>.</summary>
    public static ParticleSystem Confetti(Transform parent, int layer, float size, Material material)
    {
        var system = System("Confetti", parent, layer, material);
        var main = system.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 2.4f, size * 4.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.07f, size * 0.12f);
        main.gravityModifier = 0.55f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = size * 0.35f;
        var drag = system.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.dampen = 0.08f;
        drag.limit = size * 1.2f;
        var spin = system.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
        Fade(system, 0.75f);
        return system;
    }

    /// <summary>A puff of dust along the ground.</summary>
    public static ParticleSystem Dust(Transform parent, int layer, float size, Material material)
    {
        var system = System("Dust", parent, layer, material);
        var main = system.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.25f, size * 0.55f);
        main.startColor = new Color(0.95f, 0.9f, 0.82f, 0.85f);
        main.gravityModifier = -0.02f;
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.radius = size * 0.6f;
        var limit = system.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.2f;
        limit.limit = size * 0.3f;
        Fade(system, 0.6f);
        return system;
    }

    /// <summary>Pops <paramref name="count"/> pieces of confetti, each a random colour, at <paramref name="at"/>.</summary>
    public static void Pop(ParticleSystem confetti, Vector3 at, int count)
    {
        if (confetti == null) return;
        confetti.transform.position = at;
        for (int i = 0; i < count; i++)
        {
            var emit = new ParticleSystem.EmitParams
            {
                startColor = ConfettiColors[Random.Range(0, ConfettiColors.Length)],
                applyShapeToPosition = true,
            };
            confetti.Emit(emit, 1);
        }
    }

    private static ParticleSystem System(string name, Transform parent, int layer, Material material)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(parent, false);
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 500;
        var emission = system.emission;
        emission.enabled = false;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        system.Play();
        return system;
    }

    private static void Fade(ParticleSystem system, float holdUntil)
    {
        var colorOverLifetime = system.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;
    }
}
