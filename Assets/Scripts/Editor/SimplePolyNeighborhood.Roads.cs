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
        "==== SHORE ====", "==== UI ====", "==== CAMERAS ====", "==== CAMERA ZONES ====", "==== LIGHTS ====", "==== PLAYER ====",
    };

    [MenuItem("House Flippin/Connect Roads")]
    public static void ConnectRoadsMenu()
    {
        if (!Load("Roads/Road Tile"))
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
        var streets = new List<RoadSeg>();
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.name != "Road" || t.parent == null || !t.parent.name.StartsWith("Street", StringComparison.Ordinal)) continue;
            var b = RendererBounds(t.gameObject);
            if (b.size == Vector3.zero) continue;
            int axis = b.size.x >= b.size.z ? 0 : 2;
            int across = axis == 0 ? 2 : 0;
            streets.Add(new RoadSeg(axis, b.center[across], b.min[axis], b.max[axis], b.extents[across]));
        }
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

        // ---- Lay the new roads ----
        var roadTile = Load("Roads/Road Tile");
        var walkTile = Load("Roads/Road Concrete Tile");
        var light = Load("Props/Props_Street Light");
        var pivotTemplate = FindPivotTemplate();
        float k = PackScale(root.transform);
        float walkOffset = RoadWidth * 0.5f + SidewalkWidth * 0.5f;
        var groundRects = GroundRects(root.transform);
        int lights = 0, slabs = 0;
        for (int i = 0; i < plan.Pieces.Count; i++)
        {
            var piece = plan.Pieces[i];
            var parent = Child(root.transform, $"Connector {i + 1}");
            var street = new Street
            {
                AcrossAxis = piece.Axis == 0 ? 2 : 0,
                Center = piece.Center,
                Toward = 1f,
                From = piece.From,
                To = piece.To,
                GroundY = groundY,
            };
            int along = piece.Axis;
            var road = Child(parent, "Road");
            TileStrip(roadTile, road, street, along, 0f, RoadWidth, piece.Length, RoadLift);
            TileStrip(walkTile, road, street, along, -walkOffset, SidewalkWidth, piece.Length, SidewalkLift);
            TileStrip(walkTile, road, street, along, walkOffset, SidewalkWidth, piece.Length, SidewalkLift);

            if (ExtendGround(piece, groundRects, ground, root.transform, groundY)) slabs++;

            // Street lights, alternating sides, kept out of junctions and other roads.
            if (light != null && player != null)
            {
                var props = Child(parent, "Props");
                float roadYaw = along == 0 ? 90f : 0f;
                int index = 0;
                for (float a = piece.From + 6f; a < piece.To - 4f; a += 16f, index++)
                {
                    float side = index % 2 == 0 ? -walkOffset : walkOffset;
                    var at = new Vector3(0f, groundY, 0f);
                    at[along] = a;
                    at[street.AcrossAxis] = piece.Center + side + Mathf.Sign(side) * SidewalkWidth * 0.3f;
                    if (streets.Concat(plan.Pieces).Where(s => s != piece).Any(s => s.Rect.Inflate(1f).Contains(at.x, at.z)) ||
                        plan.Junctions.Any(j => j.Inflate(2f).Contains(at.x, at.z)))
                        continue;
                    float yaw = roadYaw + (side < 0f ? 0f : 180f);
                    Prop("Street Light", props, light, at, yaw, k, 12f, player, pivotTemplate);
                    lights++;
                }
            }
        }

        // ---- Junctions: asphalt over the curbs where roads meet ----
        var junctions = Child(root.transform, "Junctions");
        foreach (var j in plan.Junctions)
        {
            var center = new Vector3(j.CenterX, groundY, j.CenterZ);
            var tile = Place(roadTile, junctions, center, 0f, 1f).transform;
            var size = RendererBounds(tile.gameObject).size;
            if (size.x < 0.01f || size.z < 0.01f) continue;
            var s = tile.localScale;
            tile.localScale = new Vector3(s.x * j.Width / size.x, s.y, s.z * j.Depth / size.z);
            CenterOn(tile, center);
            Ground(tile, groundY + SidewalkLift + 0.01f - RendererBounds(tile.gameObject).size.y);
        }

        float total = plan.Pieces.Sum(p => p.Length);
        report.AppendLine($"• Laid {plan.Pieces.Count} new road pieces ({total:0} m) and paved {plan.Junctions.Count} junctions.");
        if (lights > 0) report.AppendLine($"• Added {lights} street lights along them.");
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
