using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The turning 3D model on the character and pet screens. A small camera far below the town renders
/// only the preview layer into a texture with a clear background, and the menu shows that texture.
/// Uses unscaled time, so it keeps moving while the game is paused behind the menu.
/// </summary>
public class CharacterPreview : MonoBehaviour
{
    /// <summary>An unnamed layer, used only by the preview (the town never uses it).</summary>
    private const int PreviewLayer = 31;
    private static readonly Vector3 Stage = new Vector3(0f, -4000f, 0f);
    private static readonly int Grounded = Animator.StringToHash("Grounded");
    private static readonly int Speed = Animator.StringToHash("Speed");
    private static readonly int MotionSpeed = Animator.StringToHash("MotionSpeed");

    private static CharacterPreview instance;

    private Camera cam;
    private RenderTexture texture;
    private GameObject model;
    private string shown;
    private float spin;

    /// <summary>The texture the menu draws (created on first use).</summary>
    public static RenderTexture Texture => Get().texture;

    private static CharacterPreview Get()
    {
        if (instance != null) return instance;
        var go = new GameObject("Character Preview");
        go.transform.position = Stage;
        instance = go.AddComponent<CharacterPreview>();
        return instance;
    }

    private void Awake()
    {
        texture = new RenderTexture(768, 768, 24, RenderTextureFormat.ARGB32) { name = "Character Preview", antiAliasing = 2 };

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

        // Its own light, so the model is lit the same in every scene (the town's lighting is baked).
        var key = new GameObject("Preview Light").AddComponent<Light>();
        key.transform.SetParent(transform, false);
        key.transform.localRotation = Quaternion.Euler(30f, -30f, 0f);
        key.type = LightType.Directional;
        key.intensity = 1.3f;
        key.cullingMask = 1 << PreviewLayer;
        key.shadows = LightShadows.None;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (texture != null) texture.Release();
    }

    /// <summary>Shows a kid (on the player's animations), or hides the preview with null.</summary>
    public static void ShowCharacter(CharacterDef character)
    {
        var p = Get();
        string key = character == null ? null : "kid:" + character.Id;
        if (key == p.shown && p.cam.enabled) return;
        p.Clear();
        p.shown = key;
        if (character == null || !character.HasModel) { p.cam.enabled = false; return; }
        // The ID comes from the catalog, never straight from a file, so only shipped prefabs load.
        var prefab = Resources.Load<GameObject>(CharacterCatalog.ResourceFolder + "/" + character.Id);
        if (prefab == null) { p.cam.enabled = false; return; }
        p.Spawn(prefab, PlayerController());
    }

    /// <summary>Shows a pet, or hides the preview for "No pet".</summary>
    public static void ShowPet(PetDef pet)
    {
        var p = Get();
        string key = pet == null ? null : "pet:" + pet.Id;
        if (key == p.shown && p.cam.enabled) return;
        p.Clear();
        p.shown = key;
        if (pet == null || pet.IsNone) { p.cam.enabled = false; return; }
        var prefab = Resources.Load<GameObject>(PetCatalog.ResourceFolder + "/" + pet.Id);
        if (prefab == null) { p.cam.enabled = false; return; }
        p.Spawn(prefab, null);
    }

    /// <summary>Stops rendering (the menu screen closed).</summary>
    public static void Hide()
    {
        if (instance == null) return;
        instance.Clear();
        instance.shown = null;
        instance.cam.enabled = false;
    }

    /// <summary>True when a model is showing (false when its prefab isn't set up yet).</summary>
    public static bool HasModel => instance != null && instance.model != null;

    private void Spawn(GameObject prefab, RuntimeAnimatorController controller)
    {
        model = Instantiate(prefab, transform);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity; // the kids face +Z, toward the camera
        PlayerPet.StripToModel(model);
        foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PreviewLayer;

        var animator = model.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (controller != null) animator.runtimeAnimatorController = controller;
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
        if (model == null) return;
        spin += Time.unscaledDeltaTime * 35f;
        model.transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(spin * Mathf.Deg2Rad) * 40f, 0f);
    }

    private void Clear()
    {
        if (model != null) Destroy(model);
        model = null;
    }

    private static RuntimeAnimatorController PlayerController()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        var animator = player != null ? player.GetComponent<Animator>() : null;
        return animator != null ? animator.runtimeAnimatorController : null;
    }

    private static void SetIfPresent(Animator animator, int hash, object value)
    {
        foreach (var p in animator.parameters)
        {
            if (p.nameHash != hash) continue;
            if (value is bool b && p.type == AnimatorControllerParameterType.Bool) animator.SetBool(hash, b);
            else if (value is float f && p.type == AnimatorControllerParameterType.Float) animator.SetFloat(hash, f);
            return;
        }
    }
}
