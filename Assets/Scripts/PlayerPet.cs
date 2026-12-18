using HouseFlippin.Core;
using UnityEngine;

/// <summary>
/// The pet chosen on the character screen: an animal from Resources/Pets (made by House Flippin >
/// Set Up Characters and Pets) that trots after the player and grows with them. It's only for
/// looks: no collider, so it never gets in the way of a flip.
/// </summary>
[DisallowMultipleComponent]
public class PlayerPet : MonoBehaviour
{
    private const float NormalPlayerHeight = 1.8f;
    private static readonly int Vert = Animator.StringToHash("Vert");
    private static readonly int State = Animator.StringToHash("State");

    private readonly RaycastHit[] hits = new RaycastHit[16];
    private CharacterController controller;
    private PetDef def;
    private Transform pet;
    private Animator animator;
    private bool hasVert, hasState;
    private float nativeHeight = 1f;
    private float speed;
    private string applied;

    private void Awake() => controller = GetComponent<CharacterController>();

    private void OnEnable()
    {
        SaveStore.SettingsChanged += Apply;
        Apply();
    }

    private void OnDisable()
    {
        SaveStore.SettingsChanged -= Apply;
        RemovePet();
        applied = null;
    }

    /// <summary>Spawns the pet in the settings (only when it changed).</summary>
    public void Apply()
    {
        var chosen = PetCatalog.Get(SaveStore.Settings.Pet);
        if (chosen.Id == applied) return;
        applied = chosen.Id;
        RemovePet();
        def = chosen;
        if (def.IsNone) return;

        // The ID comes from the catalog (never straight from the settings file), so this only loads shipped prefabs.
        var prefab = Resources.Load<GameObject>(PetCatalog.ResourceFolder + "/" + def.Id);
        if (prefab == null) return; // not set up yet

        var go = Instantiate(prefab, Target(Scale()), transform.rotation);
        go.name = "Pet: " + def.Label;
        pet = go.transform;
        StripToModel(go); // in case a prefab still carries the pack's movement scripts
        animator = go.GetComponentInChildren<Animator>();
        hasVert = hasState = false;
        if (animator != null)
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == Vert && p.type == AnimatorControllerParameterType.Float) hasVert = true;
                if (p.nameHash == State && p.type == AnimatorControllerParameterType.Float) hasState = true;
            }

        nativeHeight = 1f;
        bool any = false;
        var b = new Bounds();
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (any && b.size.y > 0.01f) nativeHeight = b.size.y / Mathf.Max(0.0001f, pet.lossyScale.y);
        speed = 0f;
        Follow(1f, true);
    }

    /// <summary>
    /// Removes everything but the model and its Animator: scripts (dependents first, since Unity
    /// won't remove a component another one requires), then character controllers, colliders,
    /// rigidbodies, cameras and audio listeners.
    /// </summary>
    public static void StripToModel(GameObject go)
    {
        for (int pass = 0; pass < 8; pass++)
        {
            var scripts = go.GetComponentsInChildren<MonoBehaviour>(true);
            if (scripts.Length == 0) break;
            bool removed = false;
            foreach (var script in scripts)
            {
                if (script == null || RequiredByOthers(script)) continue;
                DestroyImmediate(script);
                removed = true;
            }
            if (!removed) break;
        }
        foreach (var c in go.GetComponentsInChildren<CharacterController>(true)) if (!RequiredByOthers(c)) DestroyImmediate(c);
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c != null && !RequiredByOthers(c)) DestroyImmediate(c);
        foreach (var r in go.GetComponentsInChildren<Rigidbody>(true)) if (!RequiredByOthers(r)) DestroyImmediate(r);
        foreach (var c in go.GetComponentsInChildren<Camera>(true)) DestroyImmediate(c.gameObject);
        foreach (var l in go.GetComponentsInChildren<AudioListener>(true)) DestroyImmediate(l);
    }

    /// <summary>True if another component on the same object has [RequireComponent] for this one's type.</summary>
    private static bool RequiredByOthers(Component component)
    {
        var type = component.GetType();
        foreach (var other in component.GetComponents<Component>())
        {
            if (other == null || other == component) continue;
            foreach (RequireComponent rc in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                if ((rc.m_Type0 != null && rc.m_Type0.IsAssignableFrom(type)) ||
                    (rc.m_Type1 != null && rc.m_Type1.IsAssignableFrom(type)) ||
                    (rc.m_Type2 != null && rc.m_Type2.IsAssignableFrom(type)))
                    return true;
        }
        return false;
    }

    private void RemovePet()
    {
        if (pet != null) Destroy(pet.gameObject);
        pet = null;
        animator = null;
    }

    /// <summary>How much bigger than normal the player is now.</summary>
    private float Scale()
    {
        float height = controller != null ? controller.height * transform.lossyScale.y : NormalPlayerHeight * transform.lossyScale.y;
        return Mathf.Max(0.01f, height / NormalPlayerHeight);
    }

    /// <summary>Where the pet wants to be: just behind and beside the player.</summary>
    private Vector3 Target(float s) => transform.position - transform.forward * (1.4f * s) + transform.right * (0.9f * s);

    private void LateUpdate()
    {
        if (pet == null) return;
        Follow(Time.deltaTime, false);
    }

    private void Follow(float dt, bool snap)
    {
        float s = Scale();
        pet.localScale = Vector3.one * (def.Height * s / nativeHeight);

        var target = Target(s);
        var position = pet.position;
        var delta = target - position;
        delta.y = 0f;
        float distance = delta.magnitude;
        if (snap || distance > 30f * s)
        {
            position = target;
            distance = 0f;
            delta = Vector3.zero;
        }

        // Walk when a little behind, run when far behind, stop when close.
        float wanted = distance < 0.3f * s ? 0f : Mathf.Min(distance * 2.5f, 8f * s);
        speed = Mathf.MoveTowards(speed, wanted, 20f * s * dt);
        var step = distance > 0.0001f ? delta / distance * Mathf.Min(speed * dt, distance) : Vector3.zero;
        position += step;
        float groundY = GroundY(position, s);
        position.y = snap ? groundY : Mathf.Lerp(position.y, groundY, 1f - Mathf.Exp(-15f * dt));
        pet.position = position;

        var facing = step.sqrMagnitude > 1e-6f ? step : transform.forward;
        facing.y = 0f;
        if (facing.sqrMagnitude > 1e-6f)
            pet.rotation = Quaternion.Slerp(pet.rotation, Quaternion.LookRotation(facing), snap ? 1f : 1f - Mathf.Exp(-8f * dt));

        if (animator != null)
        {
            if (hasVert) animator.SetFloat(Vert, Mathf.Clamp01(speed / (1.5f * s)));
            if (hasState) animator.SetFloat(State, Mathf.Clamp01((speed - 2f * s) / (4f * s)));
        }
    }

    /// <summary>The ground under a point (not the player, not things in flight); the player's feet if there's none.</summary>
    private float GroundY(Vector3 at, float s)
    {
        float up = 3f * s + 2f;
        int count = Physics.RaycastNonAlloc(at + Vector3.up * up, Vector3.down, hits, up + 10f * s + 5f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue, y = transform.position.y;
        for (int i = 0; i < count; i++)
        {
            var h = hits[i];
            if (h.collider.transform.IsChildOf(transform)) continue;
            var body = h.collider.attachedRigidbody;
            if (body != null && !body.isKinematic) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; }
        }
        return y;
    }
}
