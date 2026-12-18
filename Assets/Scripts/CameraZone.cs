using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A box-shaped area, such as a room, with its own still-shot camera.
/// While the player stands inside, the CameraDirector shows this zone's camera.
/// Overlapping zones: the highest priority wins (rooms 10, whole house 5, yard 0).
/// Keep the transform's scale at 1 and edit Size and Center instead.
/// </summary>
public class CameraZone : MonoBehaviour
{
    private static readonly List<CameraZone> active = new List<CameraZone>();
    public static IReadOnlyList<CameraZone> Active => active;

    [Tooltip("The Cinemachine camera to use while the player is inside. Leave it disabled in the scene; the CameraDirector turns it on.")]
    public GameObject zoneCamera;

    [Tooltip("Box center, in this object's local space.")]
    public Vector3 center = Vector3.zero;

    [Tooltip("Box size, in this object's local space.")]
    public Vector3 size = new Vector3(4f, 3f, 4f);

    [Tooltip("Higher wins when zones overlap. Rooms 10, whole house 5, yard 0.")]
    public int priority = 10;

    [Tooltip("This zone only applies up to this level number. 0 = every level.")]
    public int maxLevel = 0;

    [Tooltip("Cut straight to this camera instead of blending. Cuts look best for rooms.")]
    public bool cut = true;

    private void OnEnable()
    {
        if (!active.Contains(this)) active.Add(this);
    }

    private void OnDisable()
    {
        active.Remove(this);
    }

    public bool IsActiveForLevel(int level)
    {
        return maxLevel <= 0 || level <= maxLevel;
    }

    /// <summary>True if the world-space point is inside the box, grown by <paramref name="margin"/> on every side.</summary>
    public bool Contains(Vector3 worldPoint, float margin = 0f)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint) - center;
        Vector3 half = size * 0.5f;
        return Mathf.Abs(local.x) <= half.x + margin
            && Mathf.Abs(local.y) <= half.y + margin
            && Mathf.Abs(local.z) <= half.z + margin;
    }

    private void OnDrawGizmos()
    {
        DrawBox(0.15f);
    }

    private void OnDrawGizmosSelected()
    {
        DrawBox(0.35f);
        if (zoneCamera != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(zoneCamera.transform.position, transform.TransformPoint(center));
        }
    }

    private void DrawBox(float alpha)
    {
        Color color = priority >= 10 ? new Color(0.2f, 0.8f, 1f) : priority >= 5 ? new Color(1f, 0.75f, 0.2f) : new Color(0.4f, 1f, 0.4f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(color.r, color.g, color.b, alpha * 0.3f);
        Gizmos.DrawCube(center, size);
        Gizmos.color = new Color(color.r, color.g, color.b, Mathf.Min(1f, alpha * 2.5f));
        Gizmos.DrawWireCube(center, size);
        Gizmos.matrix = Matrix4x4.identity;
    }
}
