using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The title screen logo: "HOUSE FLIPPIN'" stacked in the game font, over a house that keeps getting
/// flipped. The house crouches, hops, flips over backwards and slams down, throwing out dust and
/// confetti, and the logo punches with each landing. The house and particles render through a
/// CharacterPreview slot behind the text. Unscaled time throughout.
/// </summary>
public class TitleLogo : MonoBehaviour
{
    /// <summary>The house it flips, copied into Resources by House Flippin > Set Up Font and Title.</summary>
    public const string HouseResource = "Title/TitleHouse";

    private static readonly Color Top = new Color(1f, 0.89f, 0.35f);   // sunny yellow
    private static readonly Color Bottom = new Color(1f, 0.55f, 0.12f); // orange
    private static readonly Color Ink = new Color(0.08f, 0.09f, 0.2f);
    private static readonly Color[] Confetti =
    {
        new Color(1f, 0.82f, 0.2f), new Color(1f, 0.42f, 0.42f), new Color(0.36f, 0.68f, 0.89f),
        new Color(0.48f, 0.78f, 0.48f), new Color(0.97f, 0.63f, 0.77f), Color.white,
    };

    private const float Cycle = 3.4f;  // seconds per flip, rest included
    private const float Rest = 1.1f;   // sitting still
    private const float Crouch = 0.22f;
    private const float Air = 0.95f;   // in the air
    private const float Hop = 0.45f;   // hop height, in house sizes

    private RectTransform logo;
    private CharacterPreview preview;
    private ParticleSystem dust, confetti;
    private Vector3 restPosition;
    private Quaternion restRotation;
    private float size = 1f;
    private float clock;
    private bool landed;
    private float punch;

    /// <summary>Builds the logo (and the house behind it, if there is one) on the title screen.</summary>
    public static TitleLogo Create(RectTransform parent, Vector2 anchor)
    {
        var go = new GameObject("Logo", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = new Vector2(1400f, 560f);
        var logo = go.AddComponent<TitleLogo>();
        logo.Build(rt);
        return logo;
    }

    private void Build(RectTransform rt)
    {
        // The house, behind the text.
        var source = Resources.Load<GameObject>(HouseResource) ?? SceneHouse();
        if (source != null)
        {
            preview = CharacterPreview.Slot(CharacterPreview.Title);
            preview.ShowObject(source, 32f, Hop, 12f);
            if (preview.HasModel)
            {
                var image = new GameObject("House", typeof(RectTransform)).AddComponent<RawImage>();
                var irt = image.rectTransform;
                irt.SetParent(rt, false);
                irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
                // The house rests in the bottom half of the picture (the top is room for the hop), so the
                // picture sits high: the house behind the words, the hop up above them.
                irt.sizeDelta = new Vector2(720f, 720f);
                irt.anchoredPosition = new Vector2(0f, 150f);
                image.texture = preview.Output;
                image.raycastTarget = false;
                restPosition = preview.Model.localPosition;
                restRotation = preview.Model.localRotation;
                size = HouseSize(preview.Model);
                MakeParticles();
            }
        }

        // The words, stacked, on top.
        logo = new GameObject("Words", typeof(RectTransform)).GetComponent<RectTransform>();
        logo.SetParent(rt, false);
        logo.anchorMin = logo.anchorMax = new Vector2(0.5f, 0.5f);
        logo.sizeDelta = new Vector2(1400f, 520f);
        logo.localRotation = Quaternion.Euler(0f, 0f, 4f);
        Word(logo, "HOUSE", 150f, new Vector2(-40f, 110f));
        Word(logo, "FLIPPIN'", 205f, new Vector2(20f, -85f));
        clock = Rest * 0.5f; // the first flip comes soon
    }

    private static TextMeshProUGUI Word(RectTransform parent, string word, float fontSize, Vector2 position)
    {
        var text = new GameObject(word, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        GameFont.Apply(text);
        var rt = text.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1400f, fontSize * 1.1f);
        rt.anchoredPosition = position;
        text.text = word;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.enableVertexGradient = true;
        text.colorGradient = new VertexGradient(Top, Top, Bottom, Bottom);
        text.characterSpacing = 2f;
        // A thick dark outline and a drop shadow, so it reads over the house and any background.
        text.outlineWidth = 0.28f;
        text.outlineColor = Ink;
        var material = text.fontMaterial; // this text's own copy
        material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0.05f, 0.6f));
        material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.6f);
        material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.8f);
        material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.3f);
        material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.4f);
        return text;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        punch = Mathf.MoveTowards(punch, 0f, dt * 3f);
        float breathe = 1f + 0.015f * Mathf.Sin(Time.unscaledTime * 2.2f);
        float pop = 1f + 0.14f * Ease(punch);
        logo.localScale = Vector3.one * breathe * pop;

        if (preview == null || preview.Model == null) return;
        clock += dt;
        if (clock >= Cycle)
        {
            clock -= Cycle;
            landed = false;
        }
        var house = preview.Model;

        if (clock < Rest)
        {
            house.localPosition = restPosition;
            house.localRotation = restRotation;
            house.localScale = Vector3.one;
        }
        else if (clock < Rest + Crouch)
        {
            // Squash down before the hop.
            float u = (clock - Rest) / Crouch;
            float squash = Mathf.Sin(u * Mathf.PI * 0.5f) * 0.12f;
            house.localScale = new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f);
            house.localPosition = restPosition - Vector3.up * size * squash * 0.5f;
        }
        else if (clock < Rest + Crouch + Air)
        {
            // Up, over backwards (away from the camera) with a little roll, and down.
            float u = (clock - Rest - Crouch) / Air;
            house.localScale = Vector3.one;
            house.localPosition = restPosition + Vector3.up * (size * 2f * Hop * Mathf.Sin(u * Mathf.PI));
            float turn = Mathf.SmoothStep(0f, 1f, u);
            house.localRotation = restRotation * Quaternion.Euler(-360f * turn, 0f, 20f * Mathf.Sin(u * Mathf.PI));
        }
        else
        {
            if (!landed) Land();
            // Settle: a quick squash after the slam.
            float u = Mathf.Clamp01((clock - Rest - Crouch - Air) / 0.3f);
            float squash = Mathf.Sin(u * Mathf.PI) * 0.1f * (1f - u);
            house.localScale = new Vector3(1f + squash, 1f - squash, 1f + squash);
            house.localPosition = restPosition;
            house.localRotation = restRotation;
        }
    }

    private void Land()
    {
        landed = true;
        punch = 1f;
        var ground = preview.Model.position - Vector3.up * size * 0.5f;
        if (dust != null)
        {
            dust.transform.position = ground;
            dust.Emit(40);
        }
        if (confetti != null)
        {
            confetti.transform.position = preview.Model.position;
            for (int i = 0; i < 90; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    startColor = Confetti[Random.Range(0, Confetti.Length)],
                    applyShapeToPosition = true,
                };
                confetti.Emit(emit, 1);
            }
        }
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    /// <summary>Height of the house's renderers, for the hop and the particles.</summary>
    private static float HouseSize(Transform house)
    {
        var renderers = house.GetComponentsInChildren<Renderer>();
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

    // ---------- Particles ----------

    private void MakeParticles()
    {
        var material = ParticleMaterial();
        if (material == null) return;
        var parent = preview.transform;
        dust = System("Title Dust", parent, material);
        var main = dust.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.25f, size * 0.55f);
        main.startColor = new Color(0.95f, 0.9f, 0.82f, 0.85f);
        main.gravityModifier = -0.02f;
        var shape = dust.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.radius = size * 0.6f;
        var limit = dust.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.2f;
        limit.limit = size * 0.3f;
        Fade(dust);

        confetti = System("Title Confetti", parent, material);
        main = confetti.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 2.2f, size * 4.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.05f, size * 0.1f);
        main.gravityModifier = 0.6f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        shape = confetti.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 40f;
        shape.radius = size * 0.4f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // pointing up
        var rotation = confetti.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        Fade(confetti);
    }

    private static ParticleSystem System(string name, Transform parent, Material material)
    {
        var go = new GameObject(name) { layer = CharacterPreview.PreviewLayer };
        go.transform.SetParent(parent, false);
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        var emission = system.emission;
        emission.enabled = false;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        system.Play();
        return system;
    }

    private static void Fade(ParticleSystem system)
    {
        var colorOverLifetime = system.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;
    }

    /// <summary>The flip dust material from the scene (so the shader is in the build), or a URP particle one.</summary>
    private static Material ParticleMaterial()
    {
        var juice = FindAnyObjectByType<FlipJuice>();
        if (juice != null && juice.dustMaterial != null) return juice.dustMaterial;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) return null;
        var material = new Material(shader) { name = "Title Particles (runtime)" };
        material.SetTexture("_BaseMap", ProceduralSprites.SoftCircle);
        FlipJuice.MakeTransparent(material);
        return material;
    }
}
