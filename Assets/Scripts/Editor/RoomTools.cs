using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Editor helpers for camera rooms: finds a room's walls, floor and ceiling with
/// raycasts, and places a still-shot camera in it.
/// </summary>
public static class RoomTools
{
    /// <summary>How far room boxes reach past the walls, so neighbouring rooms overlap in doorways.</summary>
    public const float WallMargin = 0.2f;
    public const string ZonesRootName = "==== CAMERA ZONES ====";

    public struct RoomBox
    {
        public Vector3 center;
        public Quaternion rotation;
        public Vector3 size;
        public float floorY;
    }

    /// <summary>
    /// Measures the room around <paramref name="point"/>. Walls are found along the axes of
    /// <paramref name="frame"/>. If <paramref name="within"/> is set, only its colliders count.
    /// </summary>
    public static bool TryDetectRoom(Vector3 point, Quaternion frame, Transform within, out RoomBox room, out string problem)
    {
        room = default;
        Physics.SyncTransforms();

        if (!Cast(point + Vector3.up * 0.05f, Vector3.down, 30f, within, n => n.y > 0.5f, out var floorHit))
        {
            problem = "no floor below";
            return false;
        }
        float floorY = floorHit.point.y;

        float ceilingY;
        if (Cast(new Vector3(point.x, floorY + 0.3f, point.z), Vector3.up, 15f, within, n => n.y < -0.5f, out var ceilingHit))
            ceilingY = ceilingHit.point.y;
        else
        {
            problem = "no ceiling above (outdoors?)";
            return false;
        }

        float height = ceilingY - floorY;
        if (height < 0.5f)
        {
            problem = "ceiling too low";
            return false;
        }

        // Probe high up, above door frames, so rays hit the wall over a doorway instead of passing through.
        float probeY = floorY + Mathf.Max(0.3f, height * 0.88f);
        Vector3 origin = new Vector3(point.x, probeY, point.z);
        Vector3 right = frame * Vector3.right;
        Vector3 forward = frame * Vector3.forward;
        Vector3[] directions = { right, -right, forward, -forward };
        float[] distances = new float[4];
        int misses = 0;

        for (int d = 0; d < 4; d++)
        {
            Vector3 perpendicular = d < 2 ? forward : right;
            var hits = new List<float>();
            for (int k = -2; k <= 2; k++)
            {
                Vector3 from = origin + perpendicular * (k * height * 0.12f);
                if (Cast(from, directions[d], 25f, within, n => Mathf.Abs(n.y) < 0.5f, out var wallHit))
                    hits.Add(wallHit.distance);
            }
            if (hits.Count >= 3)
            {
                hits.Sort();
                distances[d] = hits[hits.Count / 2];
            }
            else
            {
                distances[d] = -1f;
                misses++;
            }
        }

        if (misses >= 2)
        {
            problem = "open on two or more sides (outdoors?)";
            return false;
        }
        for (int d = 0; d < 4; d++)
        {
            if (distances[d] < 0f) distances[d] = distances[d ^ 1]; // mirror the opposite wall
        }

        Vector3 center = origin + right * ((distances[0] - distances[1]) * 0.5f) + forward * ((distances[2] - distances[3]) * 0.5f);
        center.y = (floorY + ceilingY) * 0.5f;

        room = new RoomBox
        {
            center = center,
            rotation = frame,
            size = new Vector3(distances[0] + distances[1] + WallMargin * 2f, height, distances[2] + distances[3] + WallMargin * 2f),
            floorY = floorY,
        };
        problem = null;
        return true;
    }

    /// <summary>
    /// Puts the camera high against one wall, looking across the room. The wall is chosen so the
    /// camera faces as close to <paramref name="referenceForward"/> as possible; giving every room
    /// the same reference keeps the controls feeling the same from room to room.
    /// </summary>
    public static void PlaceCamera(CameraZone zone, Vector3 referenceForward)
    {
        if (zone == null || zone.zoneCamera == null) return;

        referenceForward.y = 0f;
        if (referenceForward.sqrMagnitude < 0.0001f) referenceForward = zone.transform.forward;
        referenceForward.Normalize();

        Vector3 half = zone.size * 0.5f;
        Vector3 fwd = Flat(zone.transform.forward);
        Vector3 right = Flat(zone.transform.right);
        Vector3[] axes = { fwd, -fwd, right, -right };
        int best = 0;
        for (int i = 1; i < 4; i++)
            if (Vector3.Dot(axes[i], referenceForward) > Vector3.Dot(axes[best], referenceForward)) best = i;

        Vector3 axis = axes[best];
        float along = best < 2 ? half.z : half.x;
        float across = best < 2 ? half.x : half.z;
        Vector3 center = zone.transform.TransformPoint(zone.center);
        float floorY = center.y - half.y;

        Vector3 position = center - axis * Mathf.Max(0.1f, along - WallMargin - 0.15f);
        position.y = floorY + zone.size.y * 0.82f;
        Vector3 lookAt = center + axis * (along * 0.15f);
        lookAt.y = floorY + zone.size.y * 0.2f;

        var t = zone.zoneCamera.transform;
        t.position = position;
        t.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);

        var cinemachine = zone.zoneCamera.GetComponent<CinemachineCamera>();
        if (cinemachine != null)
        {
            // Fit the room's width, assuming a 16:9 screen.
            float horizontal = 2f * Mathf.Atan(across / Mathf.Max(0.1f, along * 1.6f));
            float vertical = 2f * Mathf.Atan(Mathf.Tan(horizontal * 0.5f) / (16f / 9f)) * Mathf.Rad2Deg;
            var lens = cinemachine.Lens;
            lens.FieldOfView = Mathf.Clamp(vertical, 50f, 85f);
            lens.NearClipPlane = 0.05f;
            cinemachine.Lens = lens;
        }
    }

    public static GameObject CreateCamera(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var cinemachine = go.AddComponent<CinemachineCamera>();
        var lens = cinemachine.Lens;
        lens.FieldOfView = 70f;
        lens.NearClipPlane = 0.05f;
        cinemachine.Lens = lens;
        go.AddComponent<CinemachineImpulseListener>();
        go.SetActive(false); // the CameraDirector turns it on
        return go;
    }

    public static CameraZone CreateZone(string name, Transform parent, RoomBox box, int priority, int maxLevel, bool cut, GameObject camera)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(box.center, box.rotation);
        var zone = go.AddComponent<CameraZone>();
        zone.center = Vector3.zero;
        zone.size = box.size;
        zone.priority = priority;
        zone.maxLevel = maxLevel;
        zone.cut = cut;
        zone.zoneCamera = camera;
        return zone;
    }

    public static Transform ZonesRoot(bool create)
    {
        var existing = GameObject.Find(ZonesRootName);
        if (existing != null || !create) return existing != null ? existing.transform : null;
        return new GameObject(ZonesRootName).transform;
    }

    /// <summary>Box around renderers, measured in <paramref name="frame"/>'s axes.</summary>
    public static bool TryFrameBounds(IEnumerable<Renderer> renderers, Quaternion frame, out RoomBox box)
    {
        box = default;
        Quaternion inverse = Quaternion.Inverse(frame);
        bool any = false;
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        foreach (var renderer in renderers)
        {
            if (renderer == null || renderer is ParticleSystemRenderer) continue;
            Bounds b = renderer.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 local = inverse * corner;
                min = Vector3.Min(min, local);
                max = Vector3.Max(max, local);
                any = true;
            }
        }
        if (!any) return false;
        box = new RoomBox
        {
            center = frame * ((min + max) * 0.5f),
            rotation = frame,
            size = max - min,
            floorY = min.y,
        };
        return true;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
    }

    private static bool Cast(Vector3 origin, Vector3 direction, float distance, Transform within, System.Func<Vector3, bool> normalOk, out RaycastHit result)
    {
        var hits = Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (hit.distance < 0.02f) continue;
            if (within != null && !hit.collider.transform.IsChildOf(within)) continue;
            if (hit.collider.GetComponentInParent<CharacterController>() != null) continue; // the player
            if (!normalOk(hit.normal)) continue;
            result = hit;
            return true;
        }
        result = default;
        return false;
    }
}
