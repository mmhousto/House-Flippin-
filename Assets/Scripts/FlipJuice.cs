using System.Collections;
using System.Collections.Generic;
using HouseFlippin.Core;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Everything that makes a flip feel good: slow motion, camera shake, dust,
/// props flying out of the house, sounds and the "DO A FLIP!" shout.
/// Lives on the player. CanFlip adds it at runtime if it is missing.
/// Every sound slot is optional: empty slots use placeholder sounds made in code.
/// </summary>
public class FlipJuice : MonoBehaviour
{
    [Header("Sounds (optional: empty uses placeholder sounds)")]
    public AudioClip doAFlipVoice;
    [Tooltip("Takes of the \"Do a flip!\" line. One is picked at random each time, never the same twice in a row. Empty uses Do A Flip Voice.")]
    public AudioClip[] doAFlipVoices;
    public AudioClip whoosh;
    public AudioClip crash;
    public AudioClip grow;
    public AudioClip success;
    public AudioClip fail;
    public AudioClip tick;
    public AudioClip bonk;
    [Range(0f, 1f)] public float volume = 0.8f;

    [Header("Slow motion")]
    [Range(0.05f, 1f)] public float slowMotionScale = 0.3f;
    public float slowMotionSeconds = 0.35f;

    [Header("Camera shake")]
    public float launchShake = 0.6f;
    public float landingShake = 1.2f;

    [Header("Dust")]
    [Tooltip("Particle material. The scene setup tool makes one; without it, a URP particle shader is looked up at runtime.")]
    public Material dustMaterial;
    public Color dustColor = new Color(0.93f, 0.88f, 0.8f, 0.85f);

    [Header("Flying props")]
    [Range(0, 60)] public int propsPerFlip = 18;
    public float propLifetime = 4f;
    public Color[] propColors =
    {
        new Color(1f, 0.42f, 0.42f), new Color(1f, 0.82f, 0.3f), new Color(0.35f, 0.78f, 1f),
        new Color(0.55f, 0.9f, 0.45f), new Color(0.82f, 0.55f, 1f), new Color(1f, 0.6f, 0.25f),
    };

    private static readonly Dictionary<string, AudioClip> generatedClips = new Dictionary<string, AudioClip>();
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private AudioSource[] voices;
    private int nextVoice;
    private CinemachineImpulseSource impulse;
    private ParticleSystem dust;
    private MaterialPropertyBlock propBlock;
    private Collider[] playerColliders;

    private void Awake()
    {
        voices = new AudioSource[4];
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = gameObject.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
            voices[i].spatialBlend = 0f;
        }

        impulse = GetComponent<CinemachineImpulseSource>();
        if (impulse == null) impulse = gameObject.AddComponent<CinemachineImpulseSource>();
        impulse.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
        impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
        impulse.ImpulseDefinition.ImpulseDuration = 0.3f;
        impulse.DefaultVelocity = new Vector3(0.2f, -1f, 0f);

        propBlock = new MaterialPropertyBlock();
        playerColliders = GetComponentsInChildren<Collider>();
    }

    // ---------- Flip moments ----------

    /// <summary>The player starts the flip animation. Small props skip the shout so quick chains don't get noisy.</summary>
    public void OnFlipStarted(bool big = true)
    {
        if (!big) return;
        Play(PickFlipVoice(), null, 1f);
        Hud?.Shout("DO A FLIP!");
    }

    /// <summary>
    /// The house leaves the ground. Houses get the full show (slow motion, flash,
    /// flying furniture); street props get a lighter version.
    /// </summary>
    public void OnHouseLaunched(GameObject house, bool big = true)
    {
        Bounds bounds = BoundsOf(house);
        Play(whoosh, "whoosh", Random.Range(0.9f, 1.1f) * (big ? 1f : 1.25f), big ? 1f : 0.6f);
        EmitDust(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z), bounds.extents.magnitude);
        if (big)
        {
            TimeController.Instance.SlowMotion(slowMotionScale, slowMotionSeconds);
            Shake(launchShake);
            Hud?.Flash(0.35f);
            StartCoroutine(LaunchProps(bounds));
        }
        else
        {
            Shake(launchShake * 0.35f);
        }

        var probe = house.GetComponent<FlipImpactProbe>();
        if (probe == null) probe = house.AddComponent<FlipImpactProbe>();
        probe.Arm(this);
    }

    /// <summary>The flipped house hits something hard.</summary>
    public void OnHouseLanded(Vector3 point, float size, float strength)
    {
        TimeController.Instance.HitStop(Mathf.Lerp(0.03f, 0.08f, strength));
        Shake(landingShake * Mathf.Lerp(0.4f, 1f, strength));
        Play(crash, "crash", Random.Range(0.85f, 1.1f), Mathf.Lerp(0.5f, 1f, strength));
        EmitDust(point, size * Mathf.Lerp(0.5f, 1f, strength));
    }

    /// <summary>The player has grown after a flip.</summary>
    public void OnGrow()
    {
        Play(grow, "grow", Random.Range(0.95f, 1.05f));
    }

    /// <summary>The player tried to flip something too heavy.</summary>
    public void OnTooHeavy()
    {
        Play(bonk, "bonk", Random.Range(0.9f, 1.1f));
        Shake(0.2f);
        Hud?.ShowHint("Too heavy! Flip smaller things to grow bigger.");
    }

    public void PlaySuccess() => Play(success, "success", 1f);
    public void PlayFail() => Play(fail, "fail", 1f);
    public void PlayTick() => Play(tick, "tick", 1f, 0.6f);

    // ---------- Helpers ----------

    private static GameHud Hud => GameManager.Instance != null ? GameManager.Instance.Hud : null;

    private void Shake(float force)
    {
        if (force > 0f && impulse != null && SaveStore.Settings.ScreenShake) impulse.GenerateImpulseWithForce(force);
    }

    private int lastFlipVoice = -1;

    /// <summary>A random take from <see cref="doAFlipVoices"/> (not the last one played), else the single clip.</summary>
    private AudioClip PickFlipVoice()
    {
        int count = doAFlipVoices != null ? doAFlipVoices.Length : 0;
        if (count == 0) return doAFlipVoice;
        int pick = Random.Range(0, count);
        if (count > 1 && pick == lastFlipVoice) pick = (pick + 1 + Random.Range(0, count - 1)) % count;
        lastFlipVoice = pick;
        return doAFlipVoices[pick] != null ? doAFlipVoices[pick] : doAFlipVoice;
    }

        private void Play(AudioClip clip, string generatedName, float pitch, float volumeScale = 1f)
    {
        if (clip == null && generatedName != null) clip = Generated(generatedName);
        if (clip == null) return;
        var source = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        source.pitch = pitch;
        source.PlayOneShot(clip, volume * volumeScale * SaveStore.Settings.SfxVolume);
    }

    private static AudioClip Generated(string name)
    {
        if (generatedClips.TryGetValue(name, out var cached) && cached != null) return cached;
        float[] samples;
        switch (name)
        {
            case "whoosh": samples = ProceduralAudio.Whoosh(); break;
            case "crash": samples = ProceduralAudio.Crash(); break;
            case "grow": samples = ProceduralAudio.Pop(); break;
            case "success": samples = ProceduralAudio.Success(); break;
            case "fail": samples = ProceduralAudio.Fail(); break;
            case "tick": samples = ProceduralAudio.Tick(); break;
            case "bonk": samples = ProceduralAudio.Bonk(); break;
            default: return null;
        }
        var clip = AudioClip.Create("Generated " + name, samples.Length, 1, ProceduralAudio.DefaultSampleRate, false);
        clip.SetData(samples, 0);
        generatedClips[name] = clip;
        return clip;
    }

    private static Bounds BoundsOf(GameObject target)
    {
        var renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(target.transform.position, Vector3.one);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    // ---------- Dust ----------

    private void EmitDust(Vector3 position, float size)
    {
        if (dust == null) dust = CreateDust();
        if (dust == null) return;
        size = Mathf.Max(0.2f, size);
        dust.transform.position = position;
        var shape = dust.shape;
        shape.radius = size * 0.6f;
        var emit = new ParticleSystem.EmitParams
        {
            startSize = size * 0.5f,
            applyShapeToPosition = true,
        };
        var main = dust.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.8f, size * 2.2f);
        dust.Emit(emit, 40);
    }

    private ParticleSystem CreateDust()
    {
        Material material = dustMaterial;
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;
            material = new Material(shader) { name = "Flip Dust (runtime)" };
            material.SetTexture("_BaseMap", ProceduralSprites.SoftCircle);
            MakeTransparent(material);
        }

        var go = new GameObject("Flip Dust");
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startColor = dustColor;
        main.gravityModifier = -0.05f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = system.emission;
        emission.enabled = false;

        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var limit = system.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.15f;
        limit.limit = 0.5f;

        var sizeOverLifetime = system.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));

        var colorOverLifetime = system.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        return system;
    }

    /// <summary>Sets up a URP particle material for soft alpha blending.</summary>
    public static void MakeTransparent(Material material)
    {
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
    }

    // ---------- Flying props ----------

    private static readonly PrimitiveType[] propShapes = { PrimitiveType.Cube, PrimitiveType.Cube, PrimitiveType.Cylinder, PrimitiveType.Sphere };

    private IEnumerator LaunchProps(Bounds house)
    {
        if (propsPerFlip <= 0) yield break;
        var props = new List<Transform>(propsPerFlip);
        float scale = Mathf.Clamp(house.extents.magnitude * 0.08f, 0.05f, 3f);

        for (int i = 0; i < propsPerFlip; i++)
        {
            var go = GameObject.CreatePrimitive(propShapes[Random.Range(0, propShapes.Length)]);
            go.name = "Flying Prop";
            var t = go.transform;
            t.position = new Vector3(
                Random.Range(house.min.x, house.max.x) * 0.8f + house.center.x * 0.2f,
                Mathf.Lerp(house.min.y, house.max.y, Random.Range(0.2f, 0.7f)),
                Random.Range(house.min.z, house.max.z) * 0.8f + house.center.z * 0.2f);
            t.rotation = Random.rotation;
            t.localScale = new Vector3(Random.Range(0.6f, 1.6f), Random.Range(0.5f, 1.3f), Random.Range(0.6f, 1.6f)) * scale;

            var renderer = go.GetComponent<Renderer>();
            var color = propColors.Length > 0 ? propColors[Random.Range(0, propColors.Length)] : Color.white;
            propBlock.SetColor(BaseColorId, color);
            propBlock.SetColor(ColorId, color);
            renderer.SetPropertyBlock(propBlock);

            var collider = go.GetComponent<Collider>();
            for (int c = 0; c < playerColliders.Length; c++)
            {
                if (playerColliders[c] != null) Physics.IgnoreCollision(collider, playerColliders[c]);
            }

            var body = go.AddComponent<Rigidbody>();
            body.mass = 0.2f;
            Vector3 outward = (t.position - house.center);
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Random.insideUnitSphere;
            float speed = Mathf.Lerp(4f, 9f, Random.value) * Mathf.Sqrt(scale / 0.1f);
            body.linearVelocity = (outward + Vector3.up * Random.Range(1f, 1.8f)).normalized * speed;
            body.angularVelocity = Random.insideUnitSphere * 12f;
            props.Add(t);
        }

        yield return new WaitForSeconds(propLifetime);

        // Shrink away, then clean up.
        var startScales = new Vector3[props.Count];
        for (int i = 0; i < props.Count; i++)
            if (props[i] != null) startScales[i] = props[i].localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
        {
            for (int i = 0; i < props.Count; i++)
                if (props[i] != null) props[i].localScale = startScales[i] * (1f - t);
            yield return null;
        }
        for (int i = 0; i < props.Count; i++)
            if (props[i] != null) Destroy(props[i].gameObject);
    }
}
