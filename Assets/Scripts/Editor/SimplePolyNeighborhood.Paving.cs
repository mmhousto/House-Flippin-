using System.Collections.Generic;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Paving: every street in the town is recorded as a <see cref="RoadPath"/> (where it runs) by whatever
/// builds it; this pass joins them all up (<see cref="StreetPaving.Tidy"/>) and lays the pack's own
/// road pieces: Road Intersection_01 where streets cross, Road T_Intersection_01 where one ends on
/// another, Road Corner_01 where two end together (all with crosswalks), and Road Lane_01 between.
/// Street lights go along the sidewalks, facing the road, evenly spaced.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private const string RoadsRootName = "==== ROADS ====";
    private const float JoinReach = 22f;     // how far a street's end may run on (or be cut back) to meet the street across it
    private const float PaveLift = 0.02f;    // road pieces sit just above the grass
    private const float LightSpacing = 26f;
    private const float LightMinGap = 14f;

    /// <summary>A street's full width: road and both sidewalks (the road pieces are scaled to it).</summary>
    private static float StreetWidth => RoadWidth + SidewalkWidth * 2f;

    /// <summary>A straight stretch of street: the axis it runs along, its middle across, its ends, half its width.</summary>
    private struct RoadLine
    {
        public int Along;
        public float Center, From, To, Half;
        public int Rank;
        public string Name;
    }

    /// <summary>
    /// A street's "Road" group: where it runs (a <see cref="RoadPath"/>). Its pieces are laid by the paving
    /// pass, once every street is known, so they meet properly.
    /// </summary>
    private static Transform LayRoad(Transform parent, int along, float center, float from, float to)
    {
        var road = Child(parent, "Road");
        var path = road.GetComponent<RoadPath>();
        if (path == null) path = Undo.AddComponent<RoadPath>(road.gameObject);
        path.along = along;
        path.center = center;
        path.from = Mathf.Min(from, to);
        path.to = Mathf.Max(from, to);
        return road;
    }

    /// <summary>How much a street matters when two get in each other's way (see <see cref="StreetLine.Rank"/>).</summary>
    private static int RankOf(string streetName)
    {
        if (streetName.StartsWith("Street Grid") || streetName.StartsWith("Connector")) return 0;
        if (streetName.StartsWith("Street Coast")) return 1;
        if (streetName.StartsWith("Street Loop") || streetName.StartsWith("Street Cross") || streetName.StartsWith("Street Link")) return 2;
        return StreetPaving.Fixed; // a street with houses or buildings along it
    }

    /// <summary>Where the street under this "Road" group runs (from its <see cref="RoadPath"/>, or its old tiles).</summary>
    private static bool TryRoadLine(Transform road, out RoadLine line)
    {
        line = default;
        if (road == null || road.parent == null) return false;
        var path = road.GetComponent<RoadPath>();
        if (path != null)
        {
            line = new RoadLine { Along = path.along, Center = path.center, From = path.from, To = path.to, Half = StreetWidth * 0.5f };
        }
        else
        {
            var b = RendererBounds(road.gameObject);
            if (b.size == Vector3.zero) return false;
            int along = b.size.x >= b.size.z ? 0 : 2;
            int across = along == 0 ? 2 : 0;
            line = new RoadLine { Along = along, Center = b.center[across], From = b.min[along], To = b.max[along], Half = b.extents[across] };
        }
        line.Name = road.parent.name;
        line.Rank = RankOf(road.parent.name);
        return line.To - line.From >= 1f;
    }

    /// <summary>
    /// Every street in the scene: each "Road" group under a "Street..." object (and, unless
    /// <paramref name="streetsOnly"/>, under a road connector). Not the paving itself.
    /// </summary>
    private static List<RoadLine> AllRoads(bool streetsOnly = false)
    {
        var paving = GameObject.Find(RoadsRootName);
        var lines = new List<RoadLine>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.name != "Road" || t.parent == null) continue;
            bool street = t.parent.name.StartsWith("Street"), connector = t.parent.name.StartsWith("Connector");
            if (!street && !(connector && !streetsOnly)) continue;
            if (paving != null && t.IsChildOf(paving.transform)) continue;
            if (TryRoadLine(t, out var line)) lines.Add(line);
        }
        return lines;
    }

    private static Rect2 RectOf(RoadLine l) => Span(l.Along, l.From, l.To, l.Center - l.Half, l.Center + l.Half);

    private static void RemovePaving()
    {
        var old = GameObject.Find(RoadsRootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
    }

    /// <summary>
    /// Turns streets laid with the old flat tiles into <see cref="RoadPath"/>s (and takes the tiles and
    /// their junction patches away), so everything is paved the same way.
    /// </summary>
    private static int ConvertOldRoads()
    {
        int converted = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t == null || t.parent == null) continue;
            if (t.name == "Junctions" && (t.parent.name.StartsWith("Street") || t.parent.name == ConnectorsRootName))
            {
                Undo.DestroyObjectImmediate(t.gameObject);
                continue;
            }
            if (t.name != "Road" || t.GetComponent<RoadPath>() != null) continue;
            if (!t.parent.name.StartsWith("Street") && !t.parent.name.StartsWith("Connector")) continue;
            if (!TryRoadLine(t, out var line)) continue;
            foreach (var tile in t.Cast<Transform>().ToList()) Undo.DestroyObjectImmediate(tile.gameObject);
            var path = Undo.AddComponent<RoadPath>(t.gameObject);
            path.along = line.Along;
            path.center = line.Center;
            path.from = line.From;
            path.to = line.To;
            converted++;
        }
        return converted;
    }

    // ---------- Road pieces ----------

    private sealed class RoadPiece
    {
        public GameObject Prefab;
        public float Size;      // its width (and length) before scaling
        public int Open;        // the sides it has road on, as it comes
        public int RunsAlong;   // for a lane: the local axis its road runs along (0 = x, 2 = z)
    }

    /// <summary>
    /// Looks at a road piece's model: how big it is, and which sides are open road (no raised
    /// sidewalk across them). Works it out from the mesh, so it doesn't matter how the model was turned.
    /// </summary>
    private static RoadPiece ReadRoadPiece(string path)
    {
        var prefab = Load(path);
        if (prefab == null) return null;
        var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        probe.transform.localScale = Vector3.one;
        try
        {
            var tris = new List<(Vector3 a, Vector3 b, Vector3 c)>();
            foreach (var mf in probe.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var v = mesh.vertices;
                var m = mf.transform.localToWorldMatrix;
                var t = mesh.triangles;
                for (int i = 0; i + 2 < t.Length; i += 3)
                    tris.Add((m.MultiplyPoint3x4(v[t[i]]), m.MultiplyPoint3x4(v[t[i + 1]]), m.MultiplyPoint3x4(v[t[i + 2]])));
            }
            var b = RendererBounds(probe);
            if (tris.Count == 0 || b.size.x < 0.01f) return null;
            float raised = b.min.y + b.size.y * 0.5f;
            bool Raised(float x, float z) => tris.Any(tr =>
                tr.a.y > raised && tr.b.y > raised && tr.c.y > raised && Inside(x, z, tr.a, tr.b, tr.c));
            float hx = b.extents.x * 0.85f, hz = b.extents.z * 0.85f;
            int open = 0;
            if (!Raised(b.center.x, b.center.z + hz)) open |= StreetPaving.PlusZ;
            if (!Raised(b.center.x + hx, b.center.z)) open |= StreetPaving.PlusX;
            if (!Raised(b.center.x, b.center.z - hz)) open |= StreetPaving.MinusZ;
            if (!Raised(b.center.x - hx, b.center.z)) open |= StreetPaving.MinusX;
            return new RoadPiece
            {
                Prefab = prefab,
                Size = Mathf.Max(b.size.x, b.size.z),
                Open = open,
                RunsAlong = (open & StreetPaving.PlusZ) != 0 ? 2 : 0,
            };
        }
        finally
        {
            Object.DestroyImmediate(probe);
        }
    }

    private static bool Inside(float x, float z, Vector3 a, Vector3 b, Vector3 c)
    {
        float Side(Vector3 p, Vector3 q) => (q.x - p.x) * (z - p.z) - (q.z - p.z) * (x - p.x);
        float d1 = Side(a, b), d2 = Side(b, c), d3 = Side(c, a);
        bool neg = d1 < 0f || d2 < 0f || d3 < 0f, pos = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(neg && pos);
    }

    /// <summary>The turn (in degrees) that gives <paramref name="piece"/> road on exactly the sides in <paramref name="want"/>.</summary>
    private static bool YawFor(RoadPiece piece, int want, out float yaw)
    {
        for (int n = 0; n < 4; n++)
        {
            if (StreetPaving.Turn(piece.Open, n) != want) continue;
            yaw = n * 90f;
            return true;
        }
        yaw = 0f;
        return false;
    }

    /// <summary>
    /// Joins up every street and lays the road pieces and street lights. Returns the streets as paved
    /// (for building along). Run after every street has been laid.
    /// </summary>
    private static List<RoadLine> PaveRoads(float groundY, Transform player, StringBuilder report)
    {
        RemovePaving();
        int converted = ConvertOldRoads();
        List<StreetLine> Tidied() => StreetPaving.Tidy(AllRoads().Select(r => new StreetLine(r.Along, r.Center, r.From, r.To, r.Rank, r.Name)), StreetWidth, JoinReach);
        var lines = Tidied();
        int links = 0;
        if (StreetPaving.Networks(lines) > 1)
        {
            // Some streets ended up on their own: join them to the rest with the shortest roads that miss everything.
            var holder = GameObject.Find(ConnectorsRootName);
            if (holder == null)
            {
                holder = new GameObject(ConnectorsRootName);
                Undo.RegisterCreatedObjectUndo(holder, "Road links");
            }
            var obstacles = CollectObstacles(groundY, holder.transform, player);
            var plan = RoadNetwork.Plan(lines.Select(l => new RoadSeg(l.Axis, l.Center, l.From, l.To, StreetWidth * 0.5f)).ToList(),
                obstacles, RoadWidth * 0.5f, ObstacleMargin);
            foreach (var piece in plan.Pieces)
                LayRoad(Child(holder.transform, $"Street Link {++links}"), piece.Axis, piece.Center, piece.From, piece.To);
            if (links > 0) lines = Tidied();
        }
        int networks = StreetPaving.Networks(lines);
        var paved = lines.Select(l => new RoadLine { Along = l.Axis, Center = l.Center, From = l.From, To = l.To, Half = StreetWidth * 0.5f, Rank = l.Rank, Name = l.Name }).ToList();

        var lane = ReadRoadPiece("Roads/Road Lane_01");
        var pieces = new Dictionary<StreetPiece, RoadPiece>
        {
            [StreetPiece.Lane] = lane,
            [StreetPiece.Corner] = ReadRoadPiece("Roads/Road Corner_01"),
            [StreetPiece.T] = ReadRoadPiece("Roads/Road T_Intersection_01"),
            [StreetPiece.Cross] = ReadRoadPiece("Roads/Road Intersection_01"),
        };
        if (pieces.Values.Any(p => p == null))
        {
            report.AppendLine("• Couldn't read the road pieces (Road Lane_01, Corner_01, T_Intersection_01, Intersection_01), so the streets weren't paved.");
            return paved;
        }

        var tiles = StreetPaving.Pave(lines, StreetWidth, out var stretches);
        var root = new GameObject(RoadsRootName);
        Undo.RegisterCreatedObjectUndo(root, "Pave roads");
        root.isStatic = true;
        var lanes = Child(root.transform, "Lanes");
        var junctions = Child(root.transform, "Junctions");
        int wrong = 0;
        foreach (var tile in tiles)
        {
            var piece = pieces[tile.Piece];
            if (!YawFor(piece, tile.Open, out float yaw)) wrong++;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(piece.Prefab, tile.Piece == StreetPiece.Lane ? lanes : junctions);
            Undo.RegisterCreatedObjectUndo(go, "Road piece");
            go.isStatic = true;
            float s = StreetWidth / piece.Size;
            var scale = Vector3.one * s;
            if (tile.Piece == StreetPiece.Lane) scale[piece.RunsAlong] *= tile.Length / StreetWidth;
            go.transform.localScale = scale;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            CenterOn(go.transform, new Vector3(tile.X, groundY, tile.Z));
            Ground(go.transform, groundY + PaveLift);
        }

        // Street props standing in a junction (or out in the road) have to go; parked cars stay.
        var junctionRects = tiles.Where(t => t.Piece != StreetPiece.Lane)
            .Select(t => new Rect2(t.X - StreetWidth * 0.5f, t.Z - StreetWidth * 0.5f, t.X + StreetWidth * 0.5f, t.Z + StreetWidth * 0.5f)).ToList();
        var roadRects = stretches.Select(s => Span(s.Axis, s.From, s.To, s.Center - RoadWidth * 0.5f, s.Center + RoadWidth * 0.5f)).ToList();
        var inTheWay = new List<GameObject>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.parent == null || t.parent.name != "Props" || t.IsChildOf(root.transform)) continue;
            var p = t.position;
            bool oldLight = t.name == "Street Light";
            bool inJunction = junctionRects.Any(r => r.Contains(p.x, p.z));
            bool inRoad = !t.name.StartsWith("Vehicle") && roadRects.Any(r => r.Contains(p.x, p.z));
            if (oldLight || inJunction || inRoad) inTheWay.Add(t.gameObject);
        }
        foreach (var go in inTheWay) Undo.DestroyObjectImmediate(go);

        int lights = StreetLights(root.transform, stretches, junctionRects, groundY, player);
        report.AppendLine($"• Paved {lines.Count} streets with the road pieces: {tiles.Count(t => t.Piece == StreetPiece.Cross)} crossroads, " +
                          $"{tiles.Count(t => t.Piece == StreetPiece.T)} T junctions, {tiles.Count(t => t.Piece == StreetPiece.Corner)} corners " +
                          $"and {tiles.Count(t => t.Piece == StreetPiece.Lane)} lanes, with {lights} street lights.");
        if (links > 0) report.AppendLine($"• Added {links} short roads to join streets that were on their own to the rest.");
        if (networks > 1) report.AppendLine($"• The streets still make {networks} separate networks: something is in the way. Move it and run House Flippin > Connect Roads.");
        if (converted > 0) report.AppendLine($"• Swapped the old flat road tiles on {converted} streets for the road pieces.");
        if (inTheWay.Count > 0) report.AppendLine($"• Cleared {inTheWay.Count} old street lights and props out of the roads and junctions.");
        if (wrong > 0) report.AppendLine($"• {wrong} road pieces couldn't be turned to fit; check the junctions under '{RoadsRootName}'.");
        return paved;
    }

    /// <summary>
    /// Street lights along both sidewalks, alternating sides every <see cref="LightSpacing"/> m, each with
    /// its arm out over the road, and never in a junction or closer than <see cref="LightMinGap"/> m to another.
    /// </summary>
    private static int StreetLights(Transform root, List<StreetStretch> stretches, List<Rect2> junctionRects, float groundY, Transform player)
    {
        var prefab = Load("Props/Props_Street Light");
        if (prefab == null || player == null) return 0;
        float k = PackScale(root);
        var pivotTemplate = FindPivotTemplate();

        // Which way the arm points, and how far the model's middle is from its pole.
        var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        probe.transform.localScale = Vector3.one * k;
        var b = RendererBounds(probe);
        Object.DestroyImmediate(probe);
        var arm = new Vector2(b.center.x, b.center.z);
        float armAngle = arm.magnitude > 0.05f ? Mathf.Atan2(arm.x, arm.y) * Mathf.Rad2Deg : 0f;

        var parent = Child(root, "Street Lights");
        var placed = new List<Vector2>();
        float walk = RoadWidth * 0.5f + SidewalkWidth * 0.55f;   // the pole, just past the middle of the sidewalk
        var roads = stretches.Select(s => Span(s.Axis, s.From, s.To, s.Center - RoadWidth * 0.5f - 0.5f, s.Center + RoadWidth * 0.5f + 0.5f)).ToList();
        int index = 0;
        foreach (var s in stretches.OrderBy(s => s.Street).ThenBy(s => s.From))
        {
            if (s.Length < 10f) continue;
            int across = s.Axis == 0 ? 2 : 0;
            int count = Mathf.Max(1, Mathf.FloorToInt((s.Length - 8f) / LightSpacing) + 1);
            float step = count > 1 ? (s.Length - 8f) / (count - 1) : 0f;
            for (int i = 0; i < count; i++, index++)
            {
                float a = count > 1 ? s.From + 4f + step * i : (s.From + s.To) * 0.5f;
                float side = index % 2 == 0 ? -1f : 1f;
                var pole = new Vector3(0f, groundY, 0f);
                pole[s.Axis] = a;
                pole[across] = s.Center + side * walk;
                var at2 = new Vector2(pole.x, pole.z);
                if (placed.Any(p => (p - at2).sqrMagnitude < LightMinGap * LightMinGap)) continue;
                if (junctionRects.Any(r => r.Inflate(1f).Contains(pole.x, pole.z))) continue;
                if (roads.Any(r => r.Contains(pole.x, pole.z))) continue; // in another street's road
                // Arm toward the road's middle.
                var toward = new Vector3(0f, 0f, 0f);
                toward[across] = -side;
                float yaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg - armAngle;
                // The model is placed by its middle: put that where it goes for the pole to land here.
                var offset = Quaternion.Euler(0f, yaw, 0f) * new Vector3(arm.x, 0f, arm.y);
                Prop("Street Light", parent, prefab, pole + offset, yaw, k, 12f, player, pivotTemplate);
                placed.Add(at2);
            }
        }
        return placed.Count;
    }
}
