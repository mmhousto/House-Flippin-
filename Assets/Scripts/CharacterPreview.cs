using System.Collections.Generic;
using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// A 3D model shown in a menu: the turning kid or pet on the character screens, and the house the
/// title logo flips. Each slot is a small camera far below the town that renders only the preview layer
/// into its own texture with a clear background; the menu shows that texture.
/// Uses unscaled time, so it keeps moving while the game is paused behind the menu.
/// </summary>
public class CharacterPreview : MonoBehaviour
{
    /// <summary>The character and pet screens.</summary>
    public const int Main = 0;
    /// <summary>The house behind the title logo.</summary>
    public const int Title = 1;
    /// <summary>Niko and Koko either side of the title logo.</summary>
    public const int TitleLeft = 2, TitleRight = 3;

    /// <summary>An unnamed layer, used only by the previews (the town never uses it).</summary>
    public const int PreviewLayer = 31;
    private static readonly Vector3 Stage = new Vector3(0f, -4000f, 0f);
    private static readonly int Grounded = Animator.StringToHash("Grounded");
    private static readonly int Speed = Animator.StringToHash("Speed");
    private static readonly int MotionSpeed = Animator.StringToHash("MotionSpeed");
    private static readonly int Flip = Animator.StringToHash("Flip");

    private static readonly Dictionary<int, CharacterPreview> slots = new Dictionary<int, CharacterPreview>();
    private static Light sharedLight;

    private Camera cam;
    private RenderTexture texture;
    private GameObject model;
    private Animator animator;
    private string shown;
    private float spin;
    private float yaw, sway = 40f;
    private float flipEvery, flipTimer;
    private bool manual; // something else (the title logo) moves the model

    /// <summary>The camera, for whoever moves the model by hand.</summary>
    public Camera View => cam;
    /// <summary>The model's pivot (its middle), or null.</summary>
    public Transform Model => model != null ? model.transform : null;

    /// <summary>The preview in this slot (created on first use).</summary>
    public static CharacterPreview Slot(int slot)
    {
        if (slots.TryGetValue(slot, out var p) && p != null) return p;
        var go = new GameObject("Character Preview " + slot);
        // Slots stand 100 m apart, beyond each other's cameras.
        go.transform.position = Stage + new Vector3(slot * 100f, 0f, 0f);
        p = go.AddComponent<CharacterPreview>();
        slots[slot] = p;
        return p;
    }

    /// <summary>The character and pet screens' texture.</summary>
    public static RenderTexture Texture => Slot(Main).texture;

    /// <summary>This slot's texture, for a RawImage.</summary>
    public RenderTexture Output => texture;

    private void Awake()
    {
        texture = new RenderTexture(768, 768, 24, RenderTextureFormat.ARGB32) { name = name, antiAliasing = 2 };

        var camGo = new GameObject("Preview Camera");
        camGo.transform.SetParent(transform, false);
        cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.cullingMask = 1 << PreviewLayer;
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 50f;
        cam.allowHDR = false; // keeps the clear alpha
        cam.allowMSAA = true;
        cam.targetTexture = texture;
        cam.enabled = false;
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;

        // One light for every slot, so the models are lit the same in every scene (the town's lighting
        // is baked). Directional lights reach every slot, so a second one would double the brightness.
        if (sharedLight == null)
        {
            sharedLight = new GameObject("Preview Light").AddComponent<Light>();
            sharedLight.transform.SetParent(transform, false);
            sharedLight.transform.rotation = Quaternion.Euler(30f, 210f, 0f); // from the front, above and to the viewer's left
            sharedLight.type = LightType.Directional;
            sharedLight.intensity = 1.3f;
            sharedLight.cullingMask = 1 << PreviewLayer;
            sharedLight.shadows = LightShadows.None;
        }
    }

    private void OnDestroy()
    {
        foreach (var kv in slots)
            if (kv.Value == this) { slots.Remove(kv.Key); break; }
        if (texture != null) texture.Release();
    }

    /// <summary>
    /// How the model stands: <paramref name="yawDegrees"/> turns it (positive to its left), it sways by
    /// <paramref name="swayDegrees"/> either side, and every <paramref name="flipSeconds"/> it does the flip
    /// animation (0 for never).
    /// </summary>
    public void Pose(float yawDegrees, float swayDegrees, float flipSeconds = 0f, float firstFlipAfter = 0f)
    {
        yaw = yawDegrees;
        sway = swayDegrees;
        flipEvery = flipSeconds;
        flipTimer = firstFlipAfter > 0f ? firstFlipAfter : flipSeconds;
    }

    /// <summary>Plays the flip animation once (a kid on the player's animations).</summary>
    public void TriggerFlip()
    {
        if (animator != null) SetIfPresent(animator, Flip, null);
    }

    /// <summary>Shows a kid on the character screen (on the player's animations), or hides it with null.</summary>
    public static void ShowCharacter(CharacterDef character)
    {
        var p = Slot(Main);
        p.Pose(0f, 40f);
        p.Show(character);
    }

    /// <summary>Shows a pet on the pet screen, or hides it for "No pet".</summary>
    public static void ShowPet(PetDef pet)
    {
        var p = Slot(Main);
        p.Pose(0f, 40f);
        p.Show(pet);
    }

    /// <summary>Shows a kid in this slot (on the player's animations), or hides it with null.</summary>
    public void Show(CharacterDef character)
    {
        string key = character == null ? null : "kid:" + character.Id;
        if (key == shown && cam.enabled) return;
        Clear();
        shown = key;
        if (character == null || !character.HasModel) { cam.enabled = false; return; }
        // The ID comes from the catalog, never straight from a file, so only shipped prefabs load.
        var prefab = Resources.Load<GameObject>(CharacterCatalog.ResourceFolder + "/" + character.Id);
        if (prefab == null) { cam.enabled = false; return; }
        Spawn(prefab, PlayerController());
    }

    /// <summary>Shows a pet in this slot, or hides it for "No pet".</summary>
    public void Show(PetDef pet)
    {
        string key = pet == null ? null : "pet:" + pet.Id;
        if (key == shown && cam.enabled) return;
        Clear();
        shown = key;
        if (pet == null || pet.IsNone) { cam.enabled = false; return; }
        var prefab = Resources.Load<GameObject>(PetCatalog.ResourceFolder + "/" + pet.Id);
        if (prefab == null) { cam.enabled = false; return; }
        Spawn(prefab, null);
    }

    /// <summary>Stops the character screen's preview (the screen closed).</summary>
    public static void Hide() => HideSlot(Main);

    /// <summary>Stops every preview (the title screen closed, or a menu closed).</summary>
    public static void HideAll()
    {
        foreach (var p in slots.Values) if (p != null) p.Stop();
    }

    public static void HideSlot(int slot)
    {
        if (slots.TryGetValue(slot, out var p) && p != null) p.Stop();
    }

    public void Stop()
    {
        Clear();
        shown = null;
        cam.enabled = false;
    }

    /// <summary>
    /// Shows any object (a copy, with its scripts, colliders and bodies removed) turned by <paramref name="yawDegrees"/>,
    /// pivoting on its middle, and leaves the moving to the caller. The camera leaves room above it for a
    /// hop of <paramref name="hop"/> times its size and a full turn. That space fills
    /// <paramref name="screenHeight"/> of the picture's height, centred <paramref name="screenY"/> up it
    /// (0 to 1), so a full-screen picture can put the object anywhere and leave room around it.
    /// </summary>
    public void ShowObject(GameObject source, float yawDegrees, float hop, float pitchDegrees, float screenHeight = 1f, float screenY = 0.5f)
    {
        string key = source == null ? null : "obj:" + source.name;
        if (key == shown && cam.enabled) return;
        Clear();
        shown = key;
        if (source == null) { cam.enabled = false; return; }

        // Copied under an inactive holder, so none of its scripts (a Flippable registering itself) wake
        // up before they're removed.
        var holder = new GameObject("Holder");
        holder.SetActive(false);
        holder.transform.SetParent(transform, false);
        var copy = Instantiate(source, holder.transform);
        PlayerPet.StripToModel(copy);
        copy.transform.SetParent(transform, false);
        Destroy(holder);
        copy.SetActive(true);
        foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PreviewLayer;
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        copy.transform.localPosition = Vector3.zero;
        copy.transform.localRotation = Quaternion.identity;
        copy.transform.localScale = Vector3.one;

        var bounds = RendererBounds(copy);
        // A pivot at the middle, so it flips about its centre.
        model = new GameObject("Pivot");
        model.layer = PreviewLayer;
        model.transform.SetParent(transform, false);
        model.transform.position = bounds.center;
        copy.transform.SetParent(model.transform, true);
        model.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);
        manual = true;
        animator = null;

        float radius = Mathf.Max(0.5f, bounds.extents.magnitude);
        // Frame from the bottom of the object to the top of the hop, plus its turning radius.
        float low = bounds.center.y - bounds.extents.y;
        float high = bounds.center.y + hop * radius * 2f + radius;
        var target = new Vector3(bounds.center.x, (low + high) * 0.5f, bounds.center.z);
        float half = (high - low) * 0.5f * 1.08f / Mathf.Clamp(screenHeight, 0.05f, 1f);
        float distance = half / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + radius;
        cam.transform.position = target + Quaternion.Euler(pitchDegrees, 0f, 0f) * new Vector3(0f, 0f, distance);
        cam.transform.LookAt(target);
        // Aim below the object to raise it in the picture (and above to lower it).
        cam.transform.LookAt(target - cam.transform.up * ((screenY - 0.5f) * 2f * half));
        cam.farClipPlane = distance + radius * 4f;
        cam.enabled = true;
    }

    private static Bounds RendererBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    /// <summary>Renders at this size from now on (for a picture that isn't square, such as full screen).</summary>
    public void Resize(int width, int height)
    {
        width = Mathf.Clamp(width, 16, 4096);
        height = Mathf.Clamp(height, 16, 4096);
        if (texture != null && texture.width == width && texture.height == height) return;
        cam.targetTexture = null;
        if (texture != null) texture.Release();
        texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = name, antiAliasing = 2 };
        cam.targetTexture = texture;
    }

    /// <summary>True when this slot shows a model (false when its prefab isn't set up yet).</summary>
    public bool HasModel => model != null;

    private void Spawn(GameObject prefab, RuntimeAnimatorController controller)
    {
        manual = false;
        cam.farClipPlane = 50f;
        model = Instantiate(prefab, transform);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); // the kids face +Z, toward the camera
        PlayerPet.StripToModel(model);
        foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PreviewLayer;

        animator = model.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (controller != null) animator.runtimeAnimatorController = controller;
            animator.enabled = true;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            SetIfPresent(animator, Grounded, true);
            SetIfPresent(animator, Speed, 0f);
            SetIfPresent(animator, MotionSpeed, 1f);
        }

        // Frame it: the camera looks at the middle of the model from far enough to fit it all.
        var bounds = new Bounds(model.transform.position, Vector3.zero);
        bool any = false;
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
        }
        float height = Mathf.Max(0.3f, bounds.size.y, bounds.size.x * 0.9f);
        float distance = height * 0.62f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        var target = bounds.center;
        cam.transform.position = target + new Vector3(0f, height * 0.08f, distance);
        cam.transform.LookAt(target);
        spin = 0f;
        cam.enabled = true;
    }

    private void Update()
    {
        if (model == null || manual) return;
        spin += Time.unscaledDeltaTime * 35f;
        model.transform.localRotation = Quaternion.Euler(0f, yaw + Mathf.Sin(spin * Mathf.Deg2Rad) * sway, 0f);

        if (flipEvery > 0f && animator != null)
        {
            flipTimer -= Time.unscaledDeltaTime;
            if (flipTimer <= 0f)
            {
                flipTimer = flipEvery;
                SetIfPresent(animator, Flip, null);
            }
        }
    }

    private void Clear()
    {
        if (model != null) Destroy(model);
        model = null;
        animator = null;
    }

    private static RuntimeAnimatorController PlayerController()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        var playerAnimator = player != null ? player.GetComponent<Animator>() : null;
        return playerAnimator != null ? playerAnimator.runtimeAnimatorController : null;
    }

    /// <summary>Sets a parameter only if the controller has it (null fires a trigger).</summary>
    private static void SetIfPresent(Animator animator, int hash, object value)
    {
        if (animator.runtimeAnimatorController == null) return;
        foreach (var p in animator.parameters)
        {
            if (p.nameHash != hash) continue;
            if (value is bool b && p.type == AnimatorControllerParameterType.Bool) animator.SetBool(hash, b);
            else if (value is float f && p.type == AnimatorControllerParameterType.Float) animator.SetFloat(hash, f);
            else if (value == null && p.type == AnimatorControllerParameterType.Trigger) animator.SetTrigger(hash);
            return;
        }
    }
}
