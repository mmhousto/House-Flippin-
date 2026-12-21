using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;

/// <summary>
/// House Flippin ▸ Build Simple Poly Neighborhood.
/// Swaps the neighbor houses and their fences for Simple Poly City models, and
/// lays out streets with sidewalks, street lights, parked cars, bins, benches,
/// trees and other props. Every prop can be flipped for XP once the player is
/// heavy enough (Hole.io style).
///
/// It also covers the ground plane with Simple Poly grass, gives the starting house
/// the same fence as the neighbors, and recolors the tree house and shed in the pack's
/// palette. The starting house itself is kept for its rooms and room cameras.
/// Run it again to rebuild; replaced objects are kept, switched off, so it can be undone.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private const string PackRoot = "Assets/SimplePoly City - Low Poly Assets/Prefab/";
    private const string RootName = "==== SIMPLE POLY CITY ====";
    private const string ReplacedSuffix = " (replaced)";
    private const string ExplosionPivotPath = "Assets/Prefabs/ExplosionPivot.prefab";
    private const string RestylePartPrefix = "Restyle Part: ";
    private const string TreeHouseModels = "Assets/Models/TreeHouse/";
    private const string TreeHouseMaterials = "Assets/Materials/TreeHouse/";

    // Heights above the ground, so flat tiles don't flicker against each other.
    private const float GrassLift = 0.005f;

    /// <summary>Old single-material models and the colored parts that replace them (part file, material).</summary>
    private static readonly (string model, (string part, string material)[] parts)[] Restyles =
    {
        ("Assets/Models/Trees.obj", new[] { ("Tree_Trunk", "TH_Bark"), ("Tree_Leaves", "TH_Leaves") }),
        ("Assets/Models/Sheds.obj", new[] { ("Hut_Walls", "TH_HutWalls"), ("Hut_Roof", "TH_HutRoof"), ("Hut_Knob", "TH_Knob") }),
        ("Assets/Models/Ladders.obj", new[] { ("", "TH_Ladder") }),
    };

    private static readonly List<Vector3> placedFence = new List<Vector3>();

    // Real-world sizes in meters. The pack is scaled so a car is this long.
    private const float CarLength = 4.6f;
    private const float RoadWidth = 10.5f;      // the road pieces' road and sidewalks, scaled to a 15 m street
    private const float SidewalkWidth = 2.25f;
    private const float Setback = 2f;
    private const float StreetOverhang = 18f;
    private const float FenceGateWidth = 4f;

    private static readonly string[] HousePrefabs =
    {
        "Buildings/Building_House_01_color01", "Buildings/Building_House_02_color02", "Buildings/Building_House_03_color03",
        "Buildings/Building_House_04_color01", "Buildings/Building_House_01_color03", "Buildings/Building_House_02_color01",
        "Buildings/Building_House_03_color02", "Buildings/Building_House_04_color03",
    };

    private static readonly (string path, float mass)[] ParkedVehicles =
    {
        ("Vehicles/Vehicle with Static Wheels/Vehicle_Car_color01", 24f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_SUV_color02", 32f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_Car_color03", 24f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_Pick up Truck_color01", 32f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_Taxi", 24f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_Car_color02", 24f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_Police Car", 28f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_SUV_color01", 32f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_Ambulance", 48f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_Pick up Truck_color03", 32f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_Truck_color01", 64f),
        ("Vehicles/Vehicle with Static Wheels/Vehicle_Bus_color01", 96f),
    };

    private static readonly (string path, float mass)[] CurbProps =
    {
        ("Props/Props_Dustbin", 4f), ("Props/Props_Hydrant", 4f), ("Natures/Natures_Pot Bush_small", 3f),
        ("Props/Props_Traffic cone", 2f), ("Props/Props_Bench_1", 6f), ("Natures/Natures_Bush_01", 3f),
        ("Props/Props_Coffee shop chair", 2f), ("Natures/Natures_Bush_02", 3f), ("Props/Props_Bench_2", 6f),
        ("Natures/Natures_Rock_small", 4f), ("Natures/Natures_Pot Bush_big", 6f), ("Props/Props_Traffic Sign_speed limit", 8f),
    };

    private static readonly (string path, float mass)[] Trees =
    {
        ("Natures/Natures_Cube Tree", 16f), ("Natures/Natures_Fir Tree", 20f), ("Natures/Natures_Big Tree", 32f),
    };

    private sealed class Street
    {
        public int AcrossAxis;   // 0 = x, 2 = z: the axis the road's width runs along
        public float Center;     // road center on AcrossAxis
        public float Toward;     // +1 / -1: from the houses toward the road
        public float From, To;   // extent along the other axis
        public float GroundY;
    }

    [MenuItem("House Flippin/Build Simple Poly Neighborhood")]
    public static void Build()
    {
        if (!Load("Buildings/Building_House_01_color01"))
        {
            EditorUtility.DisplayDialog("Simple Poly City not found",
                "Could not find the Simple Poly City pack at\n" + PackRoot, "OK");
            return;
        }

        var existing = GameObject.Find(RootName);
        if (existing != null)
        {
            if (!EditorUtility.DisplayDialog("Rebuild neighborhood?",
                    "The Simple Poly neighborhood is already built. Delete it and build it again?\n\n" +
                    "Any hand edits under '" + RootName + "' will be lost.", "Rebuild", "Cancel"))
                return;
        }

        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("No player", "Open GameScene first: no object tagged Player was found.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build Simple Poly Neighborhood");

        RemoveShore(); // rebuilt round the new town at the end
        if (existing != null) Teardown(existing);
        RemoveRoadConnectors();

        var report = new StringBuilder();
        try
        {
            BuildInto(player.transform, report);
            RefenceStartingLots(report);
            StartLoop(report);
            report.AppendLine().AppendLine("Roads");
            ConnectRoads(player.transform, report);
            report.AppendLine().AppendLine("Shore");
            BuildShore(player.transform, report);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            report.AppendLine().AppendLine("Stopped with an error (see the Console): " + e.Message);
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(player.scene);
        report.AppendLine().AppendLine("Save the scene to keep it. Edit > Undo takes it all back.");
        Debug.Log("Simple Poly neighborhood:\n" + report);
        EditorUtility.DisplayDialog("Simple Poly neighborhood built", report.ToString(), "OK");
    }

    private static void BuildInto(Transform player, StringBuilder report)
    {
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create neighborhood root");

        var pivotTemplate = FindPivotTemplate();
        float k = PackScale(root.transform);
        report.AppendLine($"• Pack scale: x{k:0.##} (a car is {CarLength} m long)");

        // ---- Houses ----
        var allHouses = UnityEngine.Object.FindObjectsByType<Flippable>(FindObjectsInactive.Exclude)
            .Where(f => f.houseNumber >= 4 && !f.transform.IsChildOf(root.transform) && !IsDistrict(f.transform))
            .OrderBy(f => f.transform.position.z).ThenBy(f => f.transform.position.x) // same result every run
            .ToList();
        if (allHouses.Count == 0)
        {
            report.AppendLine("• No neighbor houses (house number 4 and up) found. Nothing to replace.");
            return;
        }

        var start = allHouses.Where(h => RendererBounds(h.gameObject).Contains(player.position))
            .OrderBy(h => RendererBounds(h.gameObject).size.sqrMagnitude).FirstOrDefault();
        var lots = allHouses.Select(h => new Lot(h)).ToList();

        // Ground level is the top of the ground plane, not the bottom of the houses
        // (their foundations go below the grass).
        var ground = FindGround(root.transform);
        float groundY = ground != null ? RendererBounds(ground.gameObject).max.y : lots.Min(l => l.HouseBounds.min.y);
        if (ground != null)
        {
            int tiles = LayGrass(ground, Child(root.transform, "Grass"), groundY);
            report.AppendLine($"• Covered the ground ({ground.name}) with {tiles} Simple Poly grass tiles. It still handles collisions.");
        }
        else report.AppendLine("• No ground plane found, so no grass was laid.");

        var streets = PlanStreets(lots, groundY);

        var housesParent = Child(root.transform, "Houses");
        var fencesParent = Child(root.transform, "Fences");
        int index = 0;
        placedFence.Clear();
        foreach (var lot in lots)
        {
            if (lot.House == start)
            {
                // Keep the house (rooms), but give it the same fence as the neighbors.
                if (lot.Fence != null)
                {
                    ReplaceFence(lot, fencesParent, NearestStreet(streets, lot), k, groundY);
                    Retire(lot.Fence);
                }
                continue;
            }
            var street = NearestStreet(streets, lot);
            ReplaceHouse(lot, housesParent, HousePrefabs[index % HousePrefabs.Length], street, player, pivotTemplate, groundY);
            if (lot.Fence != null) ReplaceFence(lot, fencesParent, street, k, groundY);
            Retire(lot.Wrapper);
            index++;
        }
        report.AppendLine($"• Replaced {index} neighbor houses{(index > 0 ? " and their fences" : "")} with Simple Poly houses.");
        if (start != null) report.AppendLine($"• Kept the starting house ({start.name}) for its rooms and room cameras, with the new fence.");
        report.AppendLine($"• Fences: {placedFence.Count} pieces, shared sides built once.");

        int restyled = RestyleTreeHouse();
        report.AppendLine(restyled > 0
            ? $"• Recolored {restyled} tree house / shed parts in the Simple Poly palette (green leaves, brown trunk, cream walls, red roof)."
            : "• Tree house: no Trees/Sheds/Ladders models found to recolor.");

        // ---- Streets ----
        var rng = new System.Random(12345);
        int props = 0;
        for (int i = 0; i < streets.Count; i++)
            props += BuildStreet(streets[i], Child(root.transform, "Street " + (i + 1)), k, rng, player, pivotTemplate);
        report.AppendLine($"• Laid {streets.Count} street(s) with sidewalks.");
        report.AppendLine($"• Placed {props} flippable street props (cars, lights, bins, benches, trees...).");
        report.AppendLine("• Small props can be flipped right away; cars need about Lv 3, trucks and buses more.");
        report.AppendLine("• Kept the dollhouse, playhouse, shed and tree house as level goals (recolored, same shapes).");
        report.AppendLine().AppendLine("If a house faces the wrong way, rotate it 180° (they are under 'Houses').");
    }

    // ---------- Houses and fences ----------

    private sealed class Lot
    {
        public readonly Flippable House;
        public readonly Transform Wrapper;
        public readonly Transform Fence;
        public readonly Bounds HouseBounds;
        public readonly Bounds LotBounds;

        public Lot(Flippable house)
        {
            House = house;
            // The house's own group (e.g. "Fenced House"), but never a "==== ... ====" scene folder.
            Wrapper = house.transform;
            while (Wrapper.parent != null && !Wrapper.parent.name.StartsWith("====")) Wrapper = Wrapper.parent;
            Fence = Wrapper != house.transform ? Wrapper.Find("Fence") : null;
            HouseBounds = RendererBounds(house.gameObject);
            LotBounds = HouseBounds;
            if (Fence != null) LotBounds.Encapsulate(RendererBounds(Fence.gameObject));
        }
    }

    private static Street NearestStreet(List<Street> streets, Lot lot)
    {
        // The street in front of this house: on its front side, and the nearest one.
        return streets
            .Where(s => s.Toward * (lot.HouseBounds.center[s.AcrossAxis] - s.Center) < 0f)
            .OrderBy(s => Mathf.Abs(lot.HouseBounds.center[s.AcrossAxis] - s.Center))
            .FirstOrDefault();
    }

    private static void ReplaceHouse(Lot lot, Transform parent, string prefabPath, Street street, Transform player, Transform pivotTemplate, float groundY)
    {
        var old = lot.House;
        var oldBody = old.GetComponent<Rigidbody>();
        var target = lot.HouseBounds;

        // Face the street when we know where it is.
        float yaw = old.transform.eulerAngles.y;
        if (street != null) yaw = street.AcrossAxis == 2 ? (street.Toward > 0f ? 0f : 180f) : (street.Toward > 0f ? 90f : 270f);

        var go = NewFlippable($"House {old.houseNumber} ({Load(prefabPath).name})", parent, Load(prefabPath),
            new Vector3(target.center.x, groundY, target.center.z), yaw, 1f,
            oldBody != null ? oldBody.mass : 32f, old.houseNumber, player, pivotTemplate);

        // Scale to fill the old house's footprint.
        var visual = go.transform.GetChild(0);
        var b = RendererBounds(visual.gameObject);
        float fit = Mathf.Min(target.size.x / Mathf.Max(0.01f, b.size.x), target.size.z / Mathf.Max(0.01f, b.size.z)) * 0.95f;
        visual.localScale *= fit;
        Settle(go.transform, visual, new Vector3(target.center.x, groundY, target.center.z));
        FitShapeColliders(go);
        PlacePivot(go.transform);

        var flippable = go.GetComponent<Flippable>();
        flippable.flipCooldownSeconds = old.flipCooldownSeconds;
        go.layer = old.gameObject.layer;
    }

    private static void ReplaceFence(Lot lot, Transform parent, Street street, float k, float groundY)
    {
        var prefab = Load("Props/Props_Fence");
        var bounds = RendererBounds(lot.Fence.gameObject);
        var holder = Child(parent, lot.Wrapper.name + " fence");
        var probe = Place(prefab, holder, Vector3.zero, 0f, k);
        var size = RendererBounds(probe).size;
        bool alongX = size.x >= size.z;
        float length = Mathf.Max(0.5f, alongX ? size.x : size.z);
        Undo.DestroyObjectImmediate(probe);

        // Same height as the old fence (it decides what the player can step over), within reason.
        float oldHeight = Mathf.Max(0.01f, bounds.max.y - Mathf.Max(groundY, bounds.min.y));
        float heightScale = size.y > 0.01f ? Mathf.Clamp(oldHeight, 0.6f, 2.5f) / size.y : 1f;

        float y = groundY;
        // Gate in the side facing the street, so the player can walk in.
        int gateSide = street == null ? -1 : street.AcrossAxis == 2 ? (street.Toward > 0f ? 0 : 1) : (street.Toward > 0f ? 2 : 3);
        var sides = new[]
        {
            (from: new Vector3(bounds.min.x, y, bounds.max.z), to: new Vector3(bounds.max.x, y, bounds.max.z)), // +z
            (from: new Vector3(bounds.min.x, y, bounds.min.z), to: new Vector3(bounds.max.x, y, bounds.min.z)), // -z
            (from: new Vector3(bounds.max.x, y, bounds.min.z), to: new Vector3(bounds.max.x, y, bounds.max.z)), // +x
            (from: new Vector3(bounds.min.x, y, bounds.min.z), to: new Vector3(bounds.min.x, y, bounds.max.z)), // -x
        };
        for (int s = 0; s < sides.Length; s++)
        {
            var (from, to) = sides[s];
            float span = Vector3.Distance(from, to);
            int count = Mathf.Max(1, Mathf.RoundToInt(span / length));
            float step = span / count;
            Vector3 dir = (to - from).normalized;
            bool sideAlongX = Mathf.Abs(dir.x) > 0.5f;
            float yaw = sideAlongX == alongX ? 0f : 90f;
            for (int i = 0; i < count; i++)
            {
                float mid = (i + 0.5f) * step;
                if (s == gateSide && Mathf.Abs(mid - span * 0.5f) < FenceGateWidth * 0.5f + step * 0.5f) continue;
                Vector3 at = from + dir * mid;
                // Neighboring lots share a side: build it once.
                if (placedFence.Any(p => (p - at).sqrMagnitude < length * length * 0.36f)) continue;
                placedFence.Add(at);
                var piece = Place(prefab, holder, at, yaw, k);
                // Stretch slightly so neighbouring pieces meet, and match the old height.
                var t = piece.transform;
                var axisScale = step / length;
                t.localScale = alongX ? new Vector3(t.localScale.x * axisScale, t.localScale.y * heightScale, t.localScale.z)
                                      : new Vector3(t.localScale.x, t.localScale.y * heightScale, t.localScale.z * axisScale);
                CenterOn(t, at);
                Ground(t, y);
                AddBox(piece);
            }
        }
    }

    /// <summary>
    /// The starting block's fences, redone round each backyard only: along the back, down both sides to the
    /// back of the house, and in from each side to the house's back corners, so the house closes the yard
    /// and no fence runs into it. A gate goes in the wider gap beside the house.
    /// </summary>
    private static void RefenceStartingLots(StringBuilder report)
    {
        var root = GameObject.Find(RootName);
        var fences = root != null ? root.transform.Find("Fences") : null;
        var prefab = Load("Props/Props_Fence");
        if (fences == null || prefab == null) return;
        var groundCollider = FindGround(root.transform);
        float groundY = groundCollider != null ? groundCollider.bounds.max.y : 0f;
        float k = PackScale(root.transform);

        var streets = new List<RoadLine>();
        foreach (Transform t in root.transform)
            if (t.name.StartsWith("Street") && !IsOwnStreet(t.name) && TryRoadLine(t.Find("Road"), out var line)) streets.Add(line);
        var houses = UnityEngine.Object.FindObjectsByType<Flippable>(FindObjectsInactive.Exclude)
            .Where(f => f.houseNumber >= 4 && !IsDistrict(f.transform))
            .Select(f => ToRect(RendererBounds(f.gameObject))).Where(r => r.Width > 1f && r.Depth > 1f).ToList();
        if (streets.Count == 0 || houses.Count == 0) return;

        var probe = Place(prefab, fences, Vector3.zero, 0f, k);
        var size = RendererBounds(probe).size;
        Undo.DestroyObjectImmediate(probe);
        bool alongX = size.x >= size.z;
        float length = Mathf.Max(0.5f, alongX ? size.x : size.z);

        float Lo(Rect2 r, int axis) => axis == 0 ? r.MinX : r.MinZ;
        float Hi(Rect2 r, int axis) => axis == 0 ? r.MaxX : r.MaxZ;
        float Overlap(Rect2 a, Rect2 b) =>
            Mathf.Max(0f, Mathf.Min(a.MaxX, b.MaxX) - Mathf.Max(a.MinX, b.MinX)) * Mathf.Max(0f, Mathf.Min(a.MaxZ, b.MaxZ) - Mathf.Max(a.MinZ, b.MinZ));

        placedFence.Clear();
        int redone = 0;
        foreach (Transform holder in fences)
        {
            var old = holder.Cast<Transform>().ToList();
            if (old.Count == 0) continue;
            var yard = ToRect(RendererBounds(holder.gameObject));
            var near = yard.Inflate(2f);
            var house = houses.OrderByDescending(h => Overlap(h, near)).First();
            if (Overlap(house, near) <= 0f) continue;
            // The street in front of the house: the nearest one running past it.
            var front = streets.Where(l => { int a = l.Along; float c = (Lo(house, a) + Hi(house, a)) * 0.5f; return c >= l.From && c <= l.To; })
                .OrderBy(l => Mathf.Abs(l.Center - (Lo(house, l.Along == 0 ? 2 : 0) + Hi(house, l.Along == 0 ? 2 : 0)) * 0.5f))
                .Cast<RoadLine?>().FirstOrDefault();
            if (front == null) continue;
            int along = front.Value.Along, across = along == 0 ? 2 : 0;
            float toward = Mathf.Sign(front.Value.Center - (Lo(house, across) + Hi(house, across)) * 0.5f);
            float houseBack = toward > 0f ? Lo(house, across) : Hi(house, across);
            float yardBack = toward > 0f ? Lo(yard, across) : Hi(yard, across);
            if ((houseBack - yardBack) * toward < 3f) continue; // no backyard behind this house
            float sideLo = Mathf.Min(Lo(yard, along), Lo(house, along)), sideHi = Mathf.Max(Hi(yard, along), Hi(house, along));

            float heightY = old[0].localScale.y;
            foreach (var piece in old) Undo.DestroyObjectImmediate(piece.gameObject);

            Vector3 P(float alongValue, float acrossValue)
            {
                var p = new Vector3(0f, groundY, 0f);
                p[along] = alongValue;
                p[across] = acrossValue;
                return p;
            }
            void Line(Vector3 from, Vector3 to, bool gate)
            {
                float span = Vector3.Distance(from, to);
                if (span < 0.5f) return;
                int count = Mathf.Max(1, Mathf.RoundToInt(span / length));
                float step = span / count;
                var dir = (to - from).normalized;
                bool sideAlongX = Mathf.Abs(dir.x) > 0.5f;
                float yaw = sideAlongX == alongX ? 0f : 90f;
                for (int i = 0; i < count; i++)
                {
                    float mid = (i + 0.5f) * step;
                    if (gate && Mathf.Abs(mid - span * 0.5f) < FenceGateWidth * 0.5f + step * 0.5f) continue;
                    var at = from + dir * mid;
                    if (houses.Any(h => h.Inflate(-0.2f).Contains(at.x, at.z))) continue; // never into a house
                    if (placedFence.Any(p => (p - at).sqrMagnitude < length * length * 0.36f)) continue;
                    placedFence.Add(at);
                    var piece = Place(prefab, holder, at, yaw, k);
                    var t = piece.transform;
                    float axisScale = step / length;
                    t.localScale = alongX ? new Vector3(t.localScale.x * axisScale, heightY, t.localScale.z)
                                          : new Vector3(t.localScale.x, heightY, t.localScale.z * axisScale);
                    CenterOn(t, at);
                    Ground(t, groundY);
                    AddBox(piece);
                }
            }

            float gapLo = Lo(house, along) - sideLo, gapHi = sideHi - Hi(house, along);
            bool gateLo = gapLo >= gapHi;
            bool gateInGap = Mathf.Max(gapLo, gapHi) >= FenceGateWidth + 1f;
            Line(P(sideLo, yardBack), P(sideHi, yardBack), false);                          // the back
            Line(P(sideLo, yardBack), P(sideLo, houseBack), !gateInGap && gateLo);           // the sides, up to the house
            Line(P(sideHi, yardBack), P(sideHi, houseBack), !gateInGap && !gateLo);
            Line(P(sideLo, houseBack), P(Lo(house, along), houseBack), gateInGap && gateLo); // in to the house's back corners
            Line(P(Hi(house, along), houseBack), P(sideHi, houseBack), gateInGap && !gateLo);
            redone++;
        }
        if (redone > 0) report.AppendLine($"• Fenced the {redone} starting backyards: round the back and sides, closed off by each house, with a gate beside it.");
    }

    // ---------- Streets ----------

    /// <summary>One street in front of each row of houses (the side away from the backyards).</summary>
    private static List<Street> PlanStreets(List<Lot> lots, float groundY)
    {
        var streets = new List<Street>();
        // Which axis do the rows spread along? The one with the bigger gap between house centers.
        int across = BiggestGap(lots, 2, out float splitZ) >= BiggestGap(lots, 0, out float splitX) ? 2 : 0;
        float split = across == 2 ? splitZ : splitX;
        int along = across == 2 ? 0 : 2;
        float from = lots.Min(l => l.LotBounds.min[along]) - StreetOverhang;
        float to = lots.Max(l => l.LotBounds.max[along]) + StreetOverhang;

        foreach (var row in lots.GroupBy(l => l.HouseBounds.center[across] < split))
        {
            // The house sits at the front of its lot; the backyard is behind it.
            float facing = row.Sum(l => l.HouseBounds.center[across] - l.LotBounds.center[across]);
            float toward = facing >= 0f ? 1f : -1f;
            float edge = toward > 0f ? row.Max(l => l.LotBounds.max[across]) : row.Min(l => l.LotBounds.min[across]);
            streets.Add(new Street
            {
                AcrossAxis = across,
                Toward = toward,
                Center = edge + toward * (Setback + SidewalkWidth + RoadWidth * 0.5f),
                From = from,
                To = to,
                GroundY = groundY,
            });
        }
        return streets;
    }

    private static float BiggestGap(List<Lot> lots, int axis, out float split)
    {
        var values = lots.Select(l => l.HouseBounds.center[axis]).OrderBy(v => v).ToList();
        float best = 0f;
        split = values[0];
        for (int i = 1; i < values.Count; i++)
        {
            float gap = values[i] - values[i - 1];
            if (gap > best) { best = gap; split = (values[i] + values[i - 1]) * 0.5f; }
        }
        // A single row has no gap: put every house on one side.
        if (lots.Count == 1) split = values[0] + 1f;
        return best;
    }

    private static int BuildStreet(Street street, Transform parent, float k, System.Random rng, Transform player, Transform pivotTemplate)
    {
        int along = street.AcrossAxis == 2 ? 0 : 2;
        Vector3 Point(float alongValue, float acrossOffset)
        {
            var p = new Vector3(0f, street.GroundY, 0f);
            p[along] = alongValue;
            p[street.AcrossAxis] = street.Center + acrossOffset;
            return p;
        }

        // Where the road runs: paving lays the road pieces (no colliders, the ground handles walking).
        LayRoad(parent, along, street.Center, street.From, street.To);
        float walkOffset = RoadWidth * 0.5f + SidewalkWidth * 0.5f;

        int count = 0;
        var props = Child(parent, "Props");
        float roadYaw = along == 0 ? 90f : 0f;
        // The near sidewalk is the one by the houses.
        float near = -street.Toward * walkOffset;
        float far = street.Toward * walkOffset;

        // (Street lights go in with the paving, once the junctions are known.)

        // Parked cars along both curbs.
        int vehicle = 0;
        for (float a = street.From + 10f; a < street.To - 8f; a += 11f)
        {
            if (rng.NextDouble() < 0.35) continue;
            bool nearSide = rng.NextDouble() < 0.5;
            float lane = (nearSide ? -street.Toward : street.Toward) * (RoadWidth * 0.5f - 1.4f);
            var (path, mass) = ParkedVehicles[vehicle++ % ParkedVehicles.Length];
            float yaw = LongAxisYaw(Load(path), along, k) + (nearSide ? 0f : 180f);
            Prop(Load(path).name, props, Load(path), Point(a, lane), yaw, k, mass, player, pivotTemplate);
            count++;
        }

        // Small things on the sidewalks: bins, hydrants, benches, bushes, cones.
        for (float a = street.From + 3f; a < street.To - 3f; a += 4.5f + (float)rng.NextDouble() * 4f)
        {
            if (rng.NextDouble() < 0.3) continue;
            var (path, mass) = CurbProps[rng.Next(CurbProps.Length)];
            float side = rng.NextDouble() < 0.6 ? near : far;
            float offset = side + (float)(rng.NextDouble() - 0.5) * SidewalkWidth * 0.6f;
            Prop(Load(path).name, props, Load(path), Point(a, offset), (float)rng.NextDouble() * 360f, k, mass, player, pivotTemplate);
            count++;
        }

        // Trees beyond the far sidewalk.
        for (float a = street.From + 10f; a < street.To - 6f; a += 9f + (float)rng.NextDouble() * 6f)
        {
            var (path, mass) = Trees[rng.Next(Trees.Length)];
            float offset = far + street.Toward * (SidewalkWidth + 2f + (float)rng.NextDouble() * 4f);
            var tree = Prop(Load(path).name, props, Load(path), Point(a, offset), (float)rng.NextDouble() * 360f, k, mass, player, pivotTemplate);
            tree.AddComponent<TrunkCollider>(); // a canopy-sized box made trees hard to walk round or reach
            count++;
        }

        // A bus stop in the middle of the far side.
        Prop("Bus Stop", props, Load("Props/Props_Bus Stop"), Point((street.From + street.To) * 0.5f + 5f, far + street.Toward * 0.4f),
            roadYaw + (street.Toward > 0f ? 180f : 0f), k, 16f, player, pivotTemplate);
        count++;
        return count;
    }

    // ---------- Flippable props ----------

    private static GameObject Prop(string name, Transform parent, GameObject prefab, Vector3 groundPoint, float yaw, float k, float mass,
        Transform player, Transform pivotTemplate)
    {
        var go = NewFlippable(name, parent, prefab, groundPoint, yaw, k, mass, Flippable.PropNumber, player, pivotTemplate);
        go.GetComponent<Flippable>().flipCooldownSeconds = 3f;
        return go;
    }

    /// <summary>A flippable object: a Simple Poly model with a box collider, a reach trigger, a kinematic body and an explosion pivot.</summary>
    private static GameObject NewFlippable(string name, Transform parent, GameObject prefab, Vector3 groundPoint, float yaw, float scale,
        float mass, int houseNumber, Transform player, Transform pivotTemplate)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create flippable");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(groundPoint, Quaternion.Euler(0f, yaw, 0f));
        go.tag = "Flippable";

        var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, go.transform);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one * scale;
        Settle(go.transform, visual.transform, groundPoint);

        go.AddComponent<BoxCollider>();
        var reach = go.AddComponent<SphereCollider>();
        reach.isTrigger = true;
        FitColliders(go);

        var body = go.AddComponent<Rigidbody>();
        body.mass = mass;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        var flippable = go.AddComponent<Flippable>();
        flippable.houseNumber = houseNumber;
        flippable.explosionPoint = MakePivot(go.transform, player, pivotTemplate);
        return go;
    }

    private static Transform MakePivot(Transform owner, Transform player, Transform template)
    {
        GameObject pivot = template != null
            ? UnityEngine.Object.Instantiate(template.gameObject, owner)
            : (GameObject)PrefabUtility.InstantiatePrefab(Load(ExplosionPivotPath, true), owner);
        if (pivot == null) return owner;
        pivot.name = PivotName;
        PlacePivot(owner);

        var constraint = pivot.GetComponent<LookAtConstraint>();
        if (constraint != null && player != null)
        {
            constraint.SetSources(new List<ConstraintSource> { new ConstraintSource { sourceTransform = player, weight = 1f } });
            constraint.constraintActive = true;
            constraint.enabled = false;
        }
        var point = pivot.transform.Find("ExplosionPoint");
        return point != null ? point : pivot.transform;
    }

    private const string PivotName = "ExplosionPivot";

    /// <summary>Puts the pivot a quarter of the way up from the bottom of the collider, under the middle.</summary>
    private static void PlacePivot(Transform owner)
    {
        var pivot = owner.Find(PivotName);
        if (pivot == null) return;
        var box = LocalBounds(owner); // the whole model (its colliders may be several boxes)
        pivot.localPosition = new Vector3(box.center.x, box.center.y - box.size.y * 0.25f, box.center.z);
        pivot.localRotation = Quaternion.identity;
        pivot.localScale = Vector3.one;
    }

    /// <summary>An existing explosion pivot to copy, so new ones match the tuned prefab overrides.</summary>
    private static Transform FindPivotTemplate()
    {
        foreach (var f in UnityEngine.Object.FindObjectsByType<Flippable>(FindObjectsInactive.Exclude))
        {
            if (f.explosionPoint == null) continue;
            var pivot = f.explosionPoint.GetComponentInParent<LookAtConstraint>();
            if (pivot != null && pivot.transform.IsChildOf(f.transform)) return pivot.transform;
        }
        return null;
    }

    // ---------- Ground ----------

    /// <summary>The ground: the biggest flat object with a collider (the scene's Plane).</summary>
    private static Collider FindGround(Transform exclude)
    {
        Collider best = null;
        float bestArea = 0f;
        foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
        {
            if (c.isTrigger || c.attachedRigidbody != null || (exclude != null && c.transform.IsChildOf(exclude))) continue;
            if (c.GetComponent<Renderer>() == null) continue;
            var b = c.bounds;
            if (b.size.y > 1f) continue;
            float area = b.size.x * b.size.z;
            if (area > bestArea) { bestArea = area; best = c; }
        }
        return bestArea >= 400f ? best : null;
    }

    /// <summary>Covers the ground with grass tiles and hides its own mesh. Its collider keeps working.</summary>
    private static int LayGrass(Collider ground, Transform parent, float groundY)
    {
        int tiles = LayGrassArea(RendererBounds(ground.gameObject), parent, groundY);
        var renderer = ground.GetComponent<Renderer>();
        Undo.RecordObject(renderer, "Hide ground mesh");
        renderer.enabled = false;
        return tiles;
    }

    /// <summary>
    /// Grass used to be laid in tiles under each area, which left gaps where areas didn't meet. Now
    /// Build Shore lays one grass surface over the whole island (<see cref="IslandGround"/>), so this
    /// lays nothing; it's kept so the builders still mark where ground was wanted.
    /// </summary>
    private static int LayGrassArea(Bounds area, Transform parent, float groundY) => 0;

    // ---------- Tree house ----------

    /// <summary>
    /// The tree house, its hut and the backyard shed are single brown meshes. Hide those and
    /// add colored parts split from the same models (Assets/Models/TreeHouse), so the leaves
    /// can be green and the hut can have a red roof. Colliders and physics are untouched.
    /// </summary>
    private static int RestyleTreeHouse()
    {
        int count = 0;
        foreach (var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
        {
            if (filter.sharedMesh == null || filter.name.StartsWith(RestylePartPrefix)) continue;
            string path = AssetDatabase.GetAssetPath(filter.sharedMesh);
            var restyle = Restyles.FirstOrDefault(r => r.model == path);
            if (restyle.model == null) continue;
            var renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null) continue;

            foreach (var (part, material) in restyle.parts)
            {
                Mesh mesh = part.Length == 0
                    ? filter.sharedMesh
                    : AssetDatabase.LoadAllAssetsAtPath(TreeHouseModels + part + ".obj").OfType<Mesh>().FirstOrDefault();
                var mat = AssetDatabase.LoadAssetAtPath<Material>(TreeHouseMaterials + material + ".mat");
                if (mesh == null || mat == null)
                {
                    Debug.LogWarning($"Tree house restyle: missing {(mesh == null ? "mesh " + part : "material " + material)}.");
                    continue;
                }
                var go = new GameObject(RestylePartPrefix + (part.Length == 0 ? material : part));
                Undo.RegisterCreatedObjectUndo(go, "Restyle part");
                go.transform.SetParent(filter.transform, false);
                go.layer = filter.gameObject.layer;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var partRenderer = go.AddComponent<MeshRenderer>();
                partRenderer.sharedMaterial = mat;
                partRenderer.shadowCastingMode = renderer.shadowCastingMode;
                count++;
            }
            Undo.RecordObject(renderer, "Hide old mesh");
            renderer.enabled = false;
        }
        return count;
    }

    // ---------- Geometry helpers ----------

    /// <summary>Moves a model sideways so its renderers are centered on the point (pivots are not always centered).</summary>
    private static void CenterOn(Transform t, Vector3 point)
    {
        var b = RendererBounds(t.gameObject);
        if (b.size == Vector3.zero) return;
        t.position += new Vector3(point.x - b.center.x, 0f, point.z - b.center.z);
    }

    /// <summary>Uniform scale that makes a Simple Poly car <see cref="CarLength"/> long.</summary>
    private static float PackScale(Transform parent)
    {
        var car = Load("Vehicles/Vehicle with Static Wheels/Vehicle_Car_color01");
        var probe = Place(car, parent, Vector3.zero, 0f, 1f);
        var size = RendererBounds(probe).size;
        Undo.DestroyObjectImmediate(probe);
        float longest = Mathf.Max(size.x, size.z);
        return longest > 0.01f ? Mathf.Clamp(CarLength / longest, 0.01f, 100f) : 1f;
    }

    /// <summary>Yaw that lines a model's longest side up with the given world axis.</summary>
    private static float LongAxisYaw(GameObject prefab, int axis, float k)
    {
        var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        probe.transform.localScale = Vector3.one * k;
        var size = RendererBounds(probe).size;
        UnityEngine.Object.DestroyImmediate(probe);
        bool longAlongX = size.x >= size.z;
        return longAlongX == (axis == 0) ? 0f : 90f;
    }

    private static GameObject Place(GameObject prefab, Transform parent, Vector3 position, float yaw, float scale)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(go, "Place");
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        go.transform.localScale = Vector3.one * scale;
        Ground(go.transform, position.y);
        return go;
    }

    /// <summary>Moves a model so its renderers sit on <paramref name="groundY"/>.</summary>
    private static void Ground(Transform t, float groundY)
    {
        var b = RendererBounds(t.gameObject);
        if (b.size == Vector3.zero) return;
        t.position += new Vector3(0f, groundY - b.min.y, 0f);
    }

    /// <summary>Moves the visual so its footprint is centered on the point and it stands on the ground.</summary>
    private static void Settle(Transform owner, Transform visual, Vector3 groundPoint)
    {
        var b = RendererBounds(visual.gameObject);
        if (b.size == Vector3.zero) return;
        visual.position += new Vector3(groundPoint.x - b.center.x, groundPoint.y - b.min.y, groundPoint.z - b.center.z);
    }

    /// <summary>Sizes the box collider to the model and the reach trigger a little wider.</summary>
    private static void FitColliders(GameObject go)
    {
        var local = LocalBounds(go.transform);
        var box = go.GetComponent<BoxCollider>();
        if (box != null)
        {
            box.center = local.center;
            box.size = local.size;
        }
        var reach = go.GetComponent<SphereCollider>();
        if (reach != null)
        {
            reach.center = local.center;
            reach.radius = Mathf.Max(local.extents.x, local.extents.z) + 0.6f;
        }
    }

    private static void AddBox(GameObject go)
    {
        var box = go.AddComponent<BoxCollider>();
        var local = LocalBounds(go.transform);
        box.center = local.center;
        box.size = local.size;
    }

    /// <summary>Renderer bounds in the owner's local space (exact for the 90° turns used here).</summary>
    private static Bounds LocalBounds(Transform owner)
    {
        bool any = false;
        var result = new Bounds();
        foreach (var r in owner.GetComponentsInChildren<Renderer>())
        {
            var b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                var p = owner.InverseTransformPoint(corner);
                if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                else result.Encapsulate(p);
            }
        }
        if (!any) result = new Bounds(Vector3.zero, Vector3.one);
        return result;
    }

    private static Bounds RendererBounds(GameObject go)
    {
        bool any = false;
        var result = new Bounds();
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!any) { result = r.bounds; any = true; }
            else result.Encapsulate(r.bounds);
        }
        return any ? result : new Bounds(go.transform.position, Vector3.zero);
    }

    private static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create group");
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static GameObject Load(string path, bool full = false)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(full ? path : PackRoot + path + ".prefab");
    }

    // ---------- Replace and restore ----------

    private static void Retire(Transform t)
    {
        Undo.RecordObject(t.gameObject, "Retire");
        t.gameObject.SetActive(false);
        if (!t.name.EndsWith(ReplacedSuffix)) t.name += ReplacedSuffix;
    }

    private static Renderer FindGroundIncludingHidden()
    {
        Renderer best = null;
        float bestArea = 0f;
        foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
        {
            if (c.isTrigger || c.attachedRigidbody != null) continue;
            var r = c.GetComponent<Renderer>();
            if (r == null || r.enabled) continue;
            var b = c.bounds;
            if (b.size.y > 1f) continue;
            float area = b.size.x * b.size.z;
            if (area > bestArea) { bestArea = area; best = r; }
        }
        return bestArea >= 400f ? best : null;
    }

    private static void Teardown(GameObject root)
    {
        var scene = root.scene;
        var grass = root.transform.Find("Grass");
        Undo.DestroyObjectImmediate(root);

        // The ground mesh was hidden under the grass.
        var ground = FindGroundIncludingHidden();
        if (ground != null && grass != null)
        {
            Undo.RecordObject(ground, "Show ground");
            ground.enabled = true;
        }

        foreach (var top in scene.GetRootGameObjects())
        {
            foreach (var t in top.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                if (t.name.StartsWith(RestylePartPrefix))
                {
                    var hidden = t.parent != null ? t.parent.GetComponent<MeshRenderer>() : null;
                    if (hidden != null)
                    {
                        Undo.RecordObject(hidden, "Show old mesh");
                        hidden.enabled = true;
                    }
                    Undo.DestroyObjectImmediate(t.gameObject);
                    continue;
                }
                if (!t.name.EndsWith(ReplacedSuffix)) continue;
                Undo.RecordObject(t.gameObject, "Restore");
                t.name = t.name.Substring(0, t.name.Length - ReplacedSuffix.Length);
                t.gameObject.SetActive(true);
            }
        }
    }
}
