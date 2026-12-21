using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// House Flippin ▸ Connect Roads.
///
/// Joins every street in the scene (the neighborhood's and each district's) into one network.
/// <see cref="RoadNetwork"/> plans the shortest new roads that miss every building, yard and fence;
/// this lays them with the same road and sidewalk tiles, adds street lights, paves the junctions,
/// clears street props that would sit in the new roads and extends the ground under them where needed.
/// Build Districts runs it at the end. Run it again any time: it rebuilds the connectors.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private const string ConnectorsRootName = "==== ROAD CONNECTORS ====";
    private const float ObstacleMargin = 1f;

    private static readonly HashSet<string> NotObstacles = new HashSet<string>
    {
        "Grass", "Road", "Props", "Ground Extension", "Stages", "Junctions",
        "==== SHORE ====", RoadsRootName, "==== UI ====", "==== CAMERAS ====", "==== CAMERA ZONES ====", "==== LIGHTS ====", "==== PLAYER ====",
    };

    [MenuItem("House Flippin/Connect Roads")]
    public static void ConnectRoadsMenu()
    {
        if (!Load("Roads/Road Lane_01"))
        {
            EditorUtility.DisplayDialog("Simple Poly City not found", "Could not find the Simple Poly City pack at\n" + PackRoot, "OK");
            return;
        }
        var player = GameObject.FindGameObjectWithTag("Player");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Connect Roads");
        var report = new StringBuilder();
        try
        {
            ConnectRoads(player != null ? player.transform : null, report);
            var ground = FindGround(null);
            if (ground != null) PaveRoads(ground.bounds.max.y, player != null ? player.transform : null, report);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            report.AppendLine().AppendLine("Stopped with an error (see the Console): " + e.Message);
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        report.AppendLine().AppendLine("Save the scene to keep it. Edit > Undo takes it back.");
        Debug.Log("Connect Roads:\n" + report);
        EditorUtility.DisplayDialog("Roads connected", report.ToString(), "OK");
    }

    /// <summary>Deletes the old connectors (before anything is rebuilt around them).</summary>
    private static void RemoveRoadConnectors()
    {
        var old = GameObject.Find(ConnectorsRootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
    }

    private static void ConnectRoads(Transform player, StringBuilder report)
    {
        RemoveRoadConnectors();
        var root = new GameObject(ConnectorsRootName);
        Undo.RegisterCreatedObjectUndo(root, "Create road connectors");

        var ground = FindGround(root.transform);
        if (ground == null)
        {
            report.AppendLine("• No ground plane found, so no roads were connected.");
            Undo.DestroyObjectImmediate(root);
            return;
        }
        float groundY = ground.bounds.max.y;

        // ---- The streets that exist: each "Road" group under a "Street..." object ----
        var streets = AllRoads(streetsOnly: true).Select(l => new RoadSeg(l.Along, l.Center, l.From, l.To, l.Half)).ToList();
        if (streets.Count < 2)
        {
            report.AppendLine($"• Found {streets.Count} street(s); nothing to connect.");
            Undo.DestroyObjectImmediate(root);
            return;
        }

        // ---- Plan ----
        var obstacles = CollectObstacles(groundY, root.transform, player);
        var plan = RoadNetwork.Plan(streets, obstacles, RoadWidth * 0.5f, ObstacleMargin);
        report.AppendLine($"• Found {streets.Count} streets and {obstacles.Count} buildings, yards and other things to keep clear of.");
        if (plan.Pieces.Count == 0 && plan.Unconnected.Count == 0)
        {
            report.AppendLine("• The streets already connect.");
            Undo.DestroyObjectImmediate(root);
            return;
        }

        // ---- Clear street props that would sit in the new roads or junctions ----
        var paved = plan.Pieces.Select(p => p.Rect).Concat(plan.Junctions).ToList();
        var inTheWay = new List<GameObject>();
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.parent == null || t.parent.name != "Props" || t.IsChildOf(root.transform)) continue;
            var r = ToRect(RendererBounds(t.gameObject));
            if (paved.Any(p => p.Inflate(0.5f).Overlaps(r))) inTheWay.Add(t.gameObject);
        }
        foreach (var go in inTheWay) Undo.DestroyObjectImmediate(go);

        // ---- Lay the new roads (paving lays their pieces, junctions and street lights) ----
        var groundRects = GroundRects(root.transform);
        int slabs = 0;
        for (int i = 0; i < plan.Pieces.Count; i++)
        {
            var piece = plan.Pieces[i];
            LayRoad(Child(root.transform, $"Connector {i + 1}"), piece.Axis, piece.Center, piece.From, piece.To);
            if (ExtendGround(piece, groundRects, ground, root.transform, groundY)) slabs++;
        }

        float total = plan.Pieces.Sum(p => p.Length);
        report.AppendLine($"• Laid {plan.Pieces.Count} new road pieces ({total:0} m) to join every street up.");
        if (inTheWay.Count > 0) report.AppendLine($"• Removed {inTheWay.Count} street props that were in the way.");
        if (slabs > 0) report.AppendLine($"• Extended the ground under {slabs} of them.");
        foreach (var s in plan.Unconnected)
            report.AppendLine($"• Couldn't reach the street {s} without going through a building. Move something and run House Flippin > Connect Roads again.");
    }

    private static Rect2 ToRect(Bounds b) => new Rect2(b.min.x, b.min.z, b.max.x, b.max.z);

    /// <summary>
    /// Footprints a new road must miss: everything standing on the ground except streets, their
    /// props, grass, the player and the UI. Each flippable thing counts as one footprint.
    /// </summary>
    private static List<Rect2> CollectObstacles(float groundY, Transform exclude, Transform player)
    {
        var result = new List<Rect2>();
        var seen = new HashSet<Transform>();
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            var t = r.transform;
            if (t.IsChildOf(exclude) || (player != null && t.IsChildOf(player)) || Excluded(t)) continue;

            var owner = r.GetComponentInParent<Flippable>();
            Bounds b;
            if (owner != null)
            {
                if (!seen.Add(owner.transform)) continue;
                b = RendererBounds(owner.gameObject);
            }
            else b = r.bounds;

            if (b.size.y < 0.3f || b.min.y > groundY + 3f) continue;  // flat decals, things in the air
            if (b.size.x * b.size.z > 40000f) continue;               // the ground itself
            result.Add(ToRect(b));
        }
        return result;
    }

    private static bool Excluded(Transform t)
    {
        for (; t != null; t = t.parent)
            if (NotObstacles.Contains(t.name)) return true;
        return false;
    }

    /// <summary>Flat, solid colliders the player can walk on (the ground plane and the extension slabs).</summary>
    private static List<Rect2> GroundRects(Transform exclude)
    {
        var result = new List<Rect2>();
        foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
        {
            if (c.isTrigger || c.attachedRigidbody != null || c.transform.IsChildOf(exclude)) continue;
            var b = c.bounds;
            if (b.size.y > 1.5f || b.size.x * b.size.z < 100f) continue;
            result.Add(ToRect(b));
        }
        return result;
    }

    /// <summary>Adds a grass-covered slab under the part of the piece that has no ground. True if it added one.</summary>
    private static bool ExtendGround(RoadSeg piece, List<Rect2> groundRects, Collider ground, Transform root, float groundY)
    {
        var rect = piece.Rect;
        float lo = float.MaxValue, hi = float.MinValue;
        for (float x = rect.MinX + 0.5f; x <= rect.MaxX; x += 2f)
        {
            for (float z = rect.MinZ + 0.5f; z <= rect.MaxZ; z += 2f)
            {
                if (groundRects.Any(g => g.Contains(x, z))) continue;
                float a = piece.Axis == 0 ? x : z;
                lo = Mathf.Min(lo, a);
                hi = Mathf.Max(hi, a);
            }
        }
        if (lo > hi) return false;

        const float pad = 3f;
        var slabRect = piece.Axis == 0
            ? new Rect2(lo - pad, rect.MinZ - pad, hi + pad, rect.MaxZ + pad)
            : new Rect2(rect.MinX - pad, lo - pad, rect.MaxX + pad, hi + pad);
        var area = new Bounds(new Vector3(slabRect.CenterX, groundY - 0.5f, slabRect.CenterZ),
            new Vector3(slabRect.Width, 1f, slabRect.Depth));

        var slab = new GameObject("Ground Extension");
        Undo.RegisterCreatedObjectUndo(slab, "Ground extension");
        slab.transform.SetParent(root, false);
        slab.transform.position = area.center;
        slab.layer = ground.gameObject.layer;
        slab.isStatic = true;
        var collider = slab.AddComponent<BoxCollider>();
        collider.size = area.size;
        if (ground.sharedMaterial != null) collider.sharedMaterial = ground.sharedMaterial;
        LayGrassArea(area, Child(root, "Grass"), groundY);
        groundRects.Add(slabRect);
        return true;
    }
}
