using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hides buildings, trees and other big objects that come between the camera and the player,
/// so a fixed-angle follow camera never ends up looking at the inside of a wall.
/// Hidden objects still cast their shadows, and come back as soon as they are out of the way.
/// Put it on the camera (or virtual camera) that follows the player.
/// </summary>
public class CameraOccluderHider : MonoBehaviour
{
    [Tooltip("The player. Found by the Player tag if empty.")]
    public Transform target;

    [Tooltip("Width of the sight line, as a fraction of the player's height.")]
    [Range(0.05f, 1f)] public float radiusPerHeight = 0.3f;

    [Tooltip("Objects smaller than this fraction of the player's height are left alone.")]
    [Min(0f)] public float minSizePerHeight = 0.6f;

    [Tooltip("Layers that can hide the player.")]
    public LayerMask layers = Physics.DefaultRaycastLayers;

    private readonly RaycastHit[] hits = new RaycastHit[32];
    private readonly Dictionary<GameObject, Renderer[]> hidden = new Dictionary<GameObject, Renderer[]>();
    private readonly Dictionary<Renderer, ShadowCastingMode> originalShadows = new Dictionary<Renderer, ShadowCastingMode>();
    private readonly HashSet<GameObject> blocking = new HashSet<GameObject>();
    private readonly List<GameObject> toShow = new List<GameObject>();
    private CharacterController controller;

    private void LateUpdate()
    {
        if (target == null)
        {
            var found = GameObject.FindGameObjectWithTag("Player");
            if (found == null) return;
            target = found.transform;
        }
        if (controller == null) controller = target.GetComponent<CharacterController>();

        float height = Mathf.Max(0.1f, (controller != null ? controller.height : 1.8f) * Mathf.Abs(target.lossyScale.y));
        Vector3 from = target.position + Vector3.up * height * 0.5f;
        Vector3 toCamera = transform.position - from;
        float distance = toCamera.magnitude;

        blocking.Clear();
        if (distance > 0.01f)
        {
            float radius = Mathf.Min(height * radiusPerHeight, height * 0.45f);
            int count = Physics.SphereCastNonAlloc(from, radius, toCamera / distance, hits, distance, layers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var col = hits[i].collider;
                // Distance 0 means the sphere started inside it: the ground, or something the player is standing in.
                if (col == null || hits[i].distance <= 0f || col is TerrainCollider) continue;
                if (col.transform == target || col.transform.IsChildOf(target)) continue;
                var owner = Owner(col);
                if (owner == null || blocking.Contains(owner)) continue;
                if (!hidden.ContainsKey(owner) && !BigEnough(owner, height)) continue;
                blocking.Add(owner);
                if (!hidden.ContainsKey(owner)) Hide(owner);
            }
        }

        toShow.Clear();
        foreach (var owner in hidden.Keys)
            if (!blocking.Contains(owner)) toShow.Add(owner);
        foreach (var owner in toShow) Show(owner);
    }

    private void OnDisable()
    {
        toShow.Clear();
        toShow.AddRange(hidden.Keys);
        foreach (var owner in toShow) Show(owner);
    }

    /// <summary>The object a collider belongs to: its Flippable, else its rigidbody, else the collider itself.</summary>
    private static GameObject Owner(Collider col)
    {
        var flippable = col.GetComponentInParent<Flippable>();
        if (flippable != null) return flippable.gameObject;
        if (col.attachedRigidbody != null) return col.attachedRigidbody.gameObject;
        // A collider with no renderer of its own (a building's separate collision mesh) hides its parent's.
        if (col.GetComponentInChildren<Renderer>() == null && col.transform.parent != null) return col.transform.parent.gameObject;
        return col.gameObject;
    }

    private bool BigEnough(GameObject owner, float playerHeight)
    {
        bool any = false;
        var bounds = new Bounds();
        foreach (var r in owner.GetComponentsInChildren<Renderer>())
        {
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (!any) return false;
        Vector3 size = bounds.size;
        return Mathf.Max(size.x, size.y, size.z) >= playerHeight * minSizePerHeight;
    }

    private void Hide(GameObject owner)
    {
        var renderers = owner.GetComponentsInChildren<Renderer>();
        foreach (var r in renderers)
        {
            if (r is ParticleSystemRenderer || originalShadows.ContainsKey(r)) continue;
            originalShadows[r] = r.shadowCastingMode;
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
        hidden[owner] = renderers;
    }

    private void Show(GameObject owner)
    {
        if (hidden.TryGetValue(owner, out var renderers))
        {
            foreach (var r in renderers)
            {
                if (r == null || !originalShadows.TryGetValue(r, out var mode)) continue;
                r.shadowCastingMode = mode;
                originalShadows.Remove(r);
            }
        }
        hidden.Remove(owner);
    }
}
