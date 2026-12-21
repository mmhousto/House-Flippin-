using System.Collections.Generic;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The finishing passes Build Shore runs over the whole island:
/// <list type="bullet">
/// <item>a loop road round the starting houses (their two streets joined at both ends),</item>
/// <item>a coast road right round the island, and a grid of streets over all the open ground,</item>
/// <item>bonus buildings along every street, then trees and bushes spread evenly over the rest,</item>
/// <item>one grass surface and one ground collider for the whole island, instead of tiles with gaps.</item>
/// </list>
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private const int MaxFillBuildings = 420;
    private const int MaxFlippableTrees = 250;
    private const int MaxSceneryTrees = 1200;
    private const int MaxBushes = 1500;
    private const float FillCell = 1f;
    private const float FillGap = 2f;       // kept clear round everything that's there (and round each new building)
    private const float GridSpacing = 64f;  // between grid streets: a row of buildings facing each one, trees between
    private const float MinGridRun = 30f;   // shorter open stretches don't get a street
    private const float FrontSetback = 2.5f; // lawn between a sidewalk and the front of a building
    private const float FrontStep = 2f;
    private const float FrontWindow = 24f;  // how far along its street each frontage moves on per round

    private static bool IsOwnStreet(string name) =>
        name.StartsWith("Street Cross") || name.StartsWith("Street Loop") || name.StartsWith("Street Coast") || name.StartsWith("Street Grid");

    // ---------- Loop round the starting houses ----------

    /// <summary>
    /// Joins the starting block's two streets at both ends, so they make a loop round the starting houses
    /// (Connect Roads then branches off it to everywhere else). Rebuilds the loop if it's there already.
    /// </summary>
    private static void StartLoop(StringBuilder report)
    {
        var root = GameObject.Find(RootName);
        if (root == null) return;
        foreach (var old in root.transform.Cast<Transform>().Where(t => t.name.StartsWith("Street Loop")).ToList())
            Undo.DestroyObjectImmediate(old.gameObject);

        var segs = new List<(int axis, float center, float from, float to)>();
        foreach (Transform street in root.transform)
        {
            if (!street.name.StartsWith("Street") || IsOwnStreet(street.name)) continue;
            var road = street.Find("Road");
            if (road == null) continue;
            var b = RendererBounds(road.gameObject);
            if (b.size == Vector3.zero) continue;
            int axis = b.size.x >= b.size.z ? 0 : 2;
            int other = axis == 0 ? 2 : 0;
            segs.Add((axis, b.center[other], b.min[axis], b.max[axis]));
        }
        var group = segs.GroupBy(s => s.axis).Where(g => g.Count() >= 2).OrderByDescending(g => g.Count()).FirstOrDefault();
        if (group == null)
        {
            report.AppendLine("• The starting block doesn't have two parallel streets, so no loop was made.");
            return;
        }
        var ordered = group.OrderBy(s => s.center).ToList();
        var first = ordered.First();
        var last = ordered.Last();
        int along = first.axis;                 // the streets run along this axis
        int across = along == 0 ? 2 : 0;        // the loop's ends run across them
        float from = Mathf.Max(first.from, last.from), to = Mathf.Min(first.to, last.to);
        float curb = RoadWidth * 0.5f + SidewalkWidth;
        var centers = ordered.Select(s => s.center).ToArray();

        var groundY = FindGround(root.transform) is Collider g0 ? g0.bounds.max.y : 0f;
        float k = PackScale(root.transform);
        var player = GameObject.FindGameObjectWithTag("Player");
        var pivotTemplate = FindPivotTemplate();
        var rects = new List<Rect2>();
        int n = 1;
        foreach (float at in new[] { from + curb, to - curb })
            rects.AddRange(CrossStreet(Child(root.transform, $"Street Loop {n++}"), at, centers, across, along, groundY, k,
                player != null ? player.transform : null, pivotTemplate));
        int cleared = ClearProps(root.transform, rects);
        report.AppendLine($"• Joined the starting block's streets at both ends into a loop round the starting houses{(cleared > 0 ? $" ({cleared} props moved)" : "")}.");
    }

    // ---------- Coast road ----------

    /// <summary>A ring road just inside the island's edge, with street lights along its inner side.</summary>
    private static void CoastRoad(Transform root, Rect2 island, float groundY, Transform player)
    {
        float inset = RoadWidth * 0.5f + SidewalkWidth + 2.5f;
        float x0 = island.MinX + inset, x1 = island.MaxX - inset, z0 = island.MinZ + inset, z1 = island.MaxZ - inset;
        if (x1 - x0 < 40f || z1 - z0 < 40f) return;
        float k = PackScale(root);
        var pivotTemplate = FindPivotTemplate();
        var sides = new[]
        {
            (at: z0, centers: new[] { x0, x1 }, across: 0, along: 2, inward: 1f),
            (at: z1, centers: new[] { x0, x1 }, across: 0, along: 2, inward: -1f),
            (at: x0, centers: new[] { z0, z1 }, across: 2, along: 0, inward: 1f),
            (at: x1, centers: new[] { z0, z1 }, across: 2, along: 0, inward: -1f),
        };
        var light = Load("Props/Props_Street Light");
        for (int i = 0; i < sides.Length; i++)
        {
            var s = sides[i];
            var parent = Child(root, $"Street Coast {i + 1}");
            CrossStreet(parent, s.at, s.centers, s.across, s.along, groundY, k, player, pivotTemplate);
            if (light == null || player == null) continue;
            var props = Child(parent, "Props");
            float walk = RoadWidth * 0.5f + SidewalkWidth * 0.8f;
            for (float a = s.centers[0] + 24f; a < s.centers[1] - 24f; a += 32f)
            {
                var p = new Vector3(0f, groundY, 0f);
                p[s.across] = a;
                p[s.along] = s.at + s.inward * walk;
                float yaw = (s.along == 0 ? 90f : 0f) + (s.inward > 0f ? 0f : 180f);
                Prop("Street Light", props, light, p, yaw, k, 12f, player, pivotTemplate);
            }
        }
    }

    // ---------- What's on the island already ----------

    private static readonly HashSet<string> NotInTheWay = new HashSet<string>
    {
        "Grass", "==== UI ====", "==== CAMERAS ====", "==== CAMERA ZONES ====", "==== LIGHTS ====", "==== PLAYER ====",
    };

    /// <summary>The island in 1 m cells, each either taken or free.</summary>
    private sealed class FillGrid
    {
        public readonly Rect2 Area;
        private readonly int nx, nz;
        private readonly bool[,] taken;

        public FillGrid(Rect2 area)
        {
            Area = area;
            nx = Mathf.Max(1, Mathf.CeilToInt(area.Width / FillCell));
            nz = Mathf.Max(1, Mathf.CeilToInt(area.Depth / FillCell));
            taken = new bool[nx, nz];
        }

        private void Cells(Rect2 r, out int ax, out int az, out int bx, out int bz)
        {
            ax = Mathf.FloorToInt((r.MinX - Area.MinX) / FillCell);
            az = Mathf.FloorToInt((r.MinZ - Area.MinZ) / FillCell);
            bx = Mathf.CeilToInt((r.MaxX - Area.MinX) / FillCell) - 1;
            bz = Mathf.CeilToInt((r.MaxZ - Area.MinZ) / FillCell) - 1;
        }

        public void Take(Rect2 r)
        {
            Cells(r, out int ax, out int az, out int bx, out int bz);
            ax = Mathf.Max(0, ax); az = Mathf.Max(0, az); bx = Mathf.Min(nx - 1, bx); bz = Mathf.Min(nz - 1, bz);
            for (int x = ax; x <= bx; x++)
                for (int z = az; z <= bz; z++)
                    taken[x, z] = true;
        }

        /// <summary>True if every cell under <paramref name="r"/> is free (and it's all on the island).</summary>
        public bool Free(Rect2 r)
        {
            Cells(r, out int ax, out int az, out int bx, out int bz);
            if (ax < 0 || az < 0 || bx >= nx || bz >= nz) return false;
            for (int x = ax; x <= bx; x++)
                for (int z = az; z <= bz; z++)
                    if (taken[x, z]) return false;
            return true;
        }

        public float FreeArea()
        {
            int n = 0;
            foreach (bool t in taken) if (!t) n++;
            return n * FillCell * FillCell;
        }
    }

    /// <summary>
    /// Everything you can see on the island (roads and props included) with <see cref="FillGap"/> round it,
    /// fenced yards whole, and the outer strip between the coast road and the beach.
    /// </summary>
    private static FillGrid WhatsThere(Rect2 island, float groundY, Transform player)
    {
        var grid = new FillGrid(island);
        var yards = new HashSet<Transform>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            var t = r.transform;
            if (player != null && t.IsChildOf(player)) continue;
            bool skip = false;
            for (var p = t; p != null && !skip; p = p.parent) skip = NotInTheWay.Contains(p.name);
            if (skip) continue;
            var b = r.bounds;
            if (b.min.y > groundY + 10f || b.size.x * b.size.z > 250000f) continue;
            grid.Take(ToRect(b).Inflate(FillGap));
            // A fenced yard stays a yard: keep the whole lot inside the fence clear.
            for (var p = t; p != null; p = p.parent)
                if (p.name.EndsWith(" fence", System.StringComparison.OrdinalIgnoreCase)) { yards.Add(p); break; }
        }
        foreach (var yard in yards) grid.Take(ToRect(RendererBounds(yard.gameObject)));
        var inner = island.Inflate(-2.5f);
        grid.Take(new Rect2(island.MinX, island.MinZ, island.MaxX, inner.MinZ));
        grid.Take(new Rect2(island.MinX, inner.MaxZ, island.MaxX, island.MaxZ));
        grid.Take(new Rect2(island.MinX, island.MinZ, inner.MinX, island.MaxZ));
        grid.Take(new Rect2(inner.MaxX, island.MinZ, island.MaxX, island.MaxZ));
        return grid;
    }

    /// <summary>A straight stretch of street: the axis it runs along, its middle across, its ends, half its width with sidewalks.</summary>
    private struct RoadLine
    {
        public int Along;
        public float Center, From, To, Half;
    }

    /// <summary>Every street on the island (each "Road" group under a Street or Connector), as straight stretches.</summary>
    private static List<RoadLine> RoadLines()
    {
        var lines = new List<RoadLine>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.name != "Road" || t.parent == null) continue;
            if (!t.parent.name.StartsWith("Street") && !t.parent.name.StartsWith("Connector")) continue;
            var b = RendererBounds(t.gameObject);
            if (b.size == Vector3.zero) continue;
            int along = b.size.x >= b.size.z ? 0 : 2;
            int across = along == 0 ? 2 : 0;
            if (b.size[along] < 4f) continue;
            lines.Add(new RoadLine { Along = along, Center = b.center[across], From = b.min[along], To = b.max[along], Half = b.extents[across] });
        }
        return lines;
    }

    private static Rect2 Span(int along, float alongFrom, float alongTo, float acrossFrom, float acrossTo) => along == 0
        ? new Rect2(alongFrom, acrossFrom, alongTo, acrossTo)
        : new Rect2(acrossFrom, alongFrom, acrossTo, alongTo);

    // ---------- A grid of roads over the open ground ----------

    /// <summary>
    /// Lays streets every <see cref="GridSpacing"/> m each way wherever the ground is open, so every part of the
    /// island has a road to build along. Each one runs as far as it can, joins the street it reaches at each
    /// end, and the north-south ones pave the junctions where they cross the east-west ones.
    /// </summary>
    private static int GridRoads(Transform root, Rect2 island, float groundY, Transform player, StringBuilder report)
    {
        var grid = WhatsThere(island, groundY, player);
        var existing = RoadLines();
        float curb = RoadWidth * 0.5f + SidewalkWidth;
        float half = curb + 0.5f;
        float inset = RoadWidth * 0.5f + SidewalkWidth + 2.5f;   // where the coast road runs
        var planned = new List<(int along, float at, float from, float to)>();

        foreach (int along in new[] { 0, 2 })
        {
            int across = along == 0 ? 2 : 0;
            float lo = (across == 0 ? island.MinX : island.MinZ) + inset, hi = (across == 0 ? island.MaxX : island.MaxZ) - inset;
            float aLo = (along == 0 ? island.MinX : island.MinZ) + inset, aHi = (along == 0 ? island.MaxX : island.MaxZ) - inset;
            int count = Mathf.RoundToInt((hi - lo) / GridSpacing);
            if (count < 2) continue;
            float spacing = (hi - lo) / count;
            for (int i = 1; i < count; i++)
            {
                // Nudge each line a little to wherever it gets the most open road.
                List<(float from, float to)> best = null;
                float bestAt = 0f, bestLength = 0f;
                foreach (float nudge in new[] { 0f, 6f, -6f, 12f, -12f, 18f, -18f })
                {
                    float at = lo + spacing * i + nudge;
                    var runs = new List<(float from, float to)>();
                    float start = float.NaN;
                    for (float a = aLo; a <= aHi; a += FillCell)
                    {
                        bool free = a + FillCell <= aHi && grid.Free(Span(along, a, a + FillCell, at - half, at + half));
                        if (free && float.IsNaN(start)) start = a;
                        if (!free && !float.IsNaN(start))
                        {
                            if (a - start >= MinGridRun) runs.Add((start, a));
                            start = float.NaN;
                        }
                    }
                    float length = runs.Sum(r => r.to - r.from);
                    if (length > bestLength + 0.5f) { best = runs; bestAt = at; bestLength = length; }
                }
                if (best == null) continue;
                foreach (var run in best) planned.Add((along, bestAt, run.from, run.to));
            }
        }
        if (planned.Count == 0)
        {
            report.AppendLine("• No open ground left that needs another road.");
            return 0;
        }

        // Every street a new one can end on: the ones there already and the other new ones.
        var meets = existing.Select(l => (l.Along, l.Center, l.From, l.To))
            .Concat(planned.Select(p => (Along: p.along, Center: p.at, From: p.from, To: p.to))).ToList();
        float k = PackScale(root);
        var pivotTemplate = FindPivotTemplate();
        var light = Load("Props/Props_Street Light");
        var made = new List<(int along, float at, float from, float to)>();
        foreach (var p in planned)
        {
            int across = p.along == 0 ? 2 : 0;
            var centers = new List<float>();
            // Each end runs on to the middle of a street across its way, if there's one just beyond.
            float from = p.from, to = p.to;
            var crossing = meets.Where(m => m.Along == across && m.From <= p.at - half && m.To >= p.at + half).ToList();
            var low = crossing.Where(m => m.Center <= p.from + curb && m.Center >= p.from - 14f).OrderByDescending(m => m.Center).ToList();
            var high = crossing.Where(m => m.Center >= p.to - curb && m.Center <= p.to + 14f).OrderBy(m => m.Center).ToList();
            if (low.Count > 0) from = low[0].Center;
            if (high.Count > 0) to = high[0].Center;
            if (to - from < MinGridRun) continue;
            centers.Add(from);
            centers.Add(to);
            // North-south streets pave where they cross the new east-west ones (one junction per crossing).
            if (p.along == 2)
                centers.AddRange(planned.Where(o => o.along == 0 && o.at > from + curb && o.at < to - curb && o.from <= p.at - half && o.to >= p.at + half)
                    .Select(o => o.at));
            var parent = Child(root, $"Street Grid {made.Count + 1}");
            CrossStreet(parent, p.at, centers.Distinct().ToArray(), p.along, across, groundY, k, player, pivotTemplate);
            made.Add((p.along, p.at, from, to));
        }

        // Street lights along the way, and none standing in another road.
        var roadRects = made.Select(m => Span(m.along, m.from, m.to, m.at - curb, m.at + curb))
            .Concat(existing.Select(l => Span(l.Along, l.From, l.To, l.Center - l.Half, l.Center + l.Half))).ToList();
        for (int i = 0; i < made.Count; i++)
        {
            var m = made[i];
            var parent = root.Find($"Street Grid {i + 1}");
            if (parent == null) continue;
            var props = Child(parent, "Props");
            foreach (Transform old in props.Cast<Transform>().ToList())
            {
                var at = old.position;
                if (roadRects.Where((r, j) => j != i).Any(r => r.Inflate(1f).Contains(at.x, at.z))) Undo.DestroyObjectImmediate(old.gameObject);
            }
            if (light == null || player == null) continue;
            int across = m.along == 0 ? 2 : 0;
            float walk = RoadWidth * 0.5f + SidewalkWidth * 0.8f;
            int index = 0;
            for (float a = m.from + 20f; a < m.to - 20f; a += 36f, index++)
            {
                float side = index % 2 == 0 ? -1f : 1f;
                var at = new Vector3(0f, groundY, 0f);
                at[m.along] = a;
                at[across] = m.at + side * walk;
                if (roadRects.Where((r, j) => j != i).Any(r => r.Inflate(1f).Contains(at.x, at.z))) continue;
                float yaw = (m.along == 0 ? 90f : 0f) + (side < 0f ? 0f : 180f);
                Prop("Street Light", props, light, at, yaw, k, 12f, player, pivotTemplate);
            }
        }
        report.AppendLine($"• Laid {made.Count} grid streets ({made.Sum(m => m.to - m.from):0} m) across the open ground, every {GridSpacing:0} m or so.");
        return made.Count;
    }

    // ---------- Filling the empty space ----------

    private sealed class Frontage
    {
        public RoadLine Line;
        public float Side, At;
    }

    /// <summary>
    /// Fills the island: bonus buildings along every street (facing it, lighter ones near the start and heavier
    /// further out), worked along all the streets at once so they spread over the whole map; then trees and
    /// bushes spread evenly over the ground that's left.
    /// </summary>
    private static void FillEmptySpace(Transform root, Rect2 island, float groundY, Transform player, StringBuilder report)
    {
        var grid = WhatsThere(island, groundY, player);
        var lines = RoadLines().Where(l => l.To - l.From >= 12f).ToList();

        // ---- Bonus buildings, lightest first ----
        var kinds = new List<(GameObject prefab, float mass, Vector3 size, Vector3 center)>();
        foreach (var guid in AssetDatabase.FindAssets("Flippable Bonus t:Prefab", new[] { BuildingPrefabFolder }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab == null || prefab.GetComponent<Flippable>() == null) continue;
            var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var local = LocalBounds(probe.transform);
            Object.DestroyImmediate(probe);
            var body = prefab.GetComponent<Rigidbody>();
            kinds.Add((prefab, body != null ? body.mass : 100f, local.size, local.center));
        }
        kinds = kinds.OrderBy(kd => kd.mass).ToList();

        var fill = Child(root, "Filler");
        var buildingsParent = Child(fill, "Buildings");
        var rng = new System.Random(31337);
        Vector3 start = player != null ? player.position : new Vector3(island.CenterX, groundY, island.CenterZ);
        float far = new[] { new Vector2(island.MinX, island.MinZ), new Vector2(island.MaxX, island.MinZ), new Vector2(island.MinX, island.MaxZ), new Vector2(island.MaxX, island.MaxZ) }
            .Max(c => Vector2.Distance(c, new Vector2(start.x, start.z)));
        int buildings = 0;

        if (kinds.Count > 0)
        {
            // Both sides of every street, in a shuffled order; each round every one moves on the same distance,
            // so if the limit is reached the buildings are still spread over the whole map.
            var fronts = lines.SelectMany(l => new[] { -1f, 1f }.Select(s => new Frontage { Line = l, Side = s, At = l.From + 1f }))
                .OrderBy(_ => rng.Next()).ToList();
            for (float window = FrontWindow; fronts.Count > 0 && buildings < MaxFillBuildings; window += FrontWindow)
            {
                foreach (var f in fronts)
                {
                    var l = f.Line;
                    float until = Mathf.Min(l.To - 1f, l.From + window);
                    while (f.At < until && buildings < MaxFillBuildings)
                    {
                        int across = l.Along == 0 ? 2 : 0;
                        float front = l.Center + f.Side * (l.Half + FrontSetback);
                        var here = new Vector3(0f, groundY, 0f);
                        here[l.Along] = f.At;
                        here[across] = front;
                        float t = Mathf.Clamp01(Vector2.Distance(new Vector2(here.x, here.z), new Vector2(start.x, start.z)) / Mathf.Max(1f, far));
                        int pick = Mathf.Clamp(Mathf.RoundToInt(t * (kinds.Count - 1)) + rng.Next(-2, 3), 0, kinds.Count - 1);
                        // The picked one, then anything narrower that fits.
                        var tries = new List<int> { pick };
                        tries.AddRange(Enumerable.Range(0, kinds.Count).Where(i => i != pick && kinds[i].size.x <= kinds[pick].size.x)
                            .OrderByDescending(i => kinds[i].size.x));
                        bool placed = false;
                        foreach (int i in tries.Take(6))
                        {
                            var kind = kinds[i];
                            float w = kind.size.x, d = kind.size.z;
                            if (f.At + w > l.To - 1f) continue;
                            var spot = Span(l.Along, f.At, f.At + w, front, front + f.Side * d);
                            if (!grid.Free(spot)) continue;
                            float yaw = l.Along == 0 ? (f.Side > 0f ? 180f : 0f) : (f.Side > 0f ? 270f : 90f);
                            var rot = Quaternion.Euler(0f, yaw, 0f);
                            var go = (GameObject)PrefabUtility.InstantiatePrefab(kind.prefab, buildingsParent);
                            Undo.RegisterCreatedObjectUndo(go, "Fill building");
                            var offset = rot * new Vector3(kind.center.x, 0f, kind.center.z);
                            go.transform.SetPositionAndRotation(new Vector3(spot.CenterX - offset.x, groundY, spot.CenterZ - offset.z), rot);
                            if (player != null) AimPivotAt(go, player);
                            grid.Take(spot.Inflate(FillGap));
                            f.At += w + FillGap;
                            buildings++;
                            placed = true;
                            break;
                        }
                        if (!placed) f.At += FrontStep;
                    }
                }
                fronts.RemoveAll(f => f.At >= f.Line.To - 1f);
            }
        }

        // ---- Trees, then bushes, spread evenly over what's left ----
        var treesParent = Child(fill, "Trees");
        var bushesParent = Child(fill, "Bushes");
        float k = PackScale(root);
        var pivotTemplate = FindPivotTemplate();
        var bushModels = new[] { "Natures/Natures_Bush_01", "Natures/Natures_Bush_02", "Natures/Natures_Bush_03", "Natures/Natures_Rock_small" }
            .Select(path => Load(path)).Where(m => m != null).ToArray();

        // As close together as the limit allows over the open ground, never closer than a tree needs.
        IEnumerable<Vector3> Spots(float spacing)
        {
            var spots = new List<Vector3>();
            for (float x = island.MinX + spacing * 0.5f; x < island.MaxX; x += spacing)
                for (float z = island.MinZ + spacing * 0.5f; z < island.MaxZ; z += spacing)
                {
                    float jx = (float)(rng.NextDouble() - 0.5) * spacing * 0.5f, jz = (float)(rng.NextDouble() - 0.5) * spacing * 0.5f;
                    spots.Add(new Vector3(x + jx, groundY, z + jz));
                }
            return spots.OrderBy(_ => rng.Next());
        }

        int maxTrees = MaxFlippableTrees + MaxSceneryTrees;
        int flippableTrees = 0, sceneryTrees = 0, bushes = 0;
        float treeSpacing = Mathf.Max(3.5f, Mathf.Sqrt(grid.FreeArea() / maxTrees));
        foreach (var at in Spots(treeSpacing))
        {
            if (flippableTrees + sceneryTrees >= maxTrees) break;
            var spot = new Rect2(at.x - 1.3f, at.z - 1.3f, at.x + 1.3f, at.z + 1.3f);
            if (!grid.Free(spot)) continue;
            var (path, mass) = Trees[rng.Next(Trees.Length)];
            var prefab = Load(path);
            if (prefab == null) continue;
            float scale = k * (0.8f + (float)rng.NextDouble() * 0.5f);
            // Every so often a tree you can flip; the rest are scenery you bump into (there are enough to flip).
            if (flippableTrees < MaxFlippableTrees && player != null && rng.Next(maxTrees) < MaxFlippableTrees)
            {
                var tree = Prop(prefab.name, treesParent, prefab, at, (float)rng.NextDouble() * 360f, scale, mass, player, pivotTemplate);
                tree.AddComponent<TrunkCollider>();
                flippableTrees++;
            }
            else
            {
                var tree = Place(prefab, treesParent, at, (float)rng.NextDouble() * 360f, scale);
                tree.isStatic = true;
                var trunk = tree.AddComponent<BoxCollider>();
                trunk.size = new Vector3(0.8f, 4f, 0.8f) / Mathf.Max(0.01f, tree.transform.lossyScale.x);
                trunk.center = new Vector3(0f, 2f / Mathf.Max(0.01f, tree.transform.lossyScale.y), 0f);
                sceneryTrees++;
            }
            grid.Take(spot.Inflate(0.7f));
        }

        if (bushModels.Length > 0)
        {
            float bushSpacing = Mathf.Max(2.5f, Mathf.Sqrt(grid.FreeArea() / MaxBushes));
            foreach (var at in Spots(bushSpacing))
            {
                if (bushes >= MaxBushes) break;
                var spot = new Rect2(at.x - 0.9f, at.z - 0.9f, at.x + 0.9f, at.z + 0.9f);
                if (!grid.Free(spot)) continue;
                var bush = Place(bushModels[rng.Next(bushModels.Length)], bushesParent, at, (float)rng.NextDouble() * 360f, k);
                bush.isStatic = true;
                foreach (var c in bush.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                grid.Take(spot.Inflate(0.3f));
                bushes++;
            }
        }

        report.AppendLine($"• Filled the island: {buildings} bonus buildings along the streets, {flippableTrees + sceneryTrees} trees ({flippableTrees} flippable) and {bushes} bushes spread over the open ground.");
        if (kinds.Count == 0) report.AppendLine("• No bonus building prefabs yet (Build Districts makes them), so only trees and bushes were used.");
        if (buildings >= MaxFillBuildings)
            report.AppendLine("• Hit the limit on buildings (to keep phones running smoothly); they're spread over every street, with gaps where the rest would go.");
    }

    // ---------- One grass, one ground ----------

    /// <summary>Removes the old grass tiles under every area (they're replaced by one surface). Returns how many.</summary>
    private static int RemoveOldGrass()
    {
        var roots = new List<string> { RootName, ConnectorsRootName };
        roots.AddRange(BuildingCatalog.Districts.Select(DistrictRootName));
        roots.AddRange(Suburbs.Select(SuburbRootName));
        int count = 0;
        foreach (var name in roots)
        {
            var root = GameObject.Find(name);
            if (root == null) continue;
            foreach (var grass in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Grass").ToList())
            {
                if (grass == null) continue;
                count += grass.childCount;
                Undo.DestroyObjectImmediate(grass.gameObject);
            }
        }
        return count;
    }

    /// <summary>One grass surface over the whole island and one solid ground under it.</summary>
    private static void IslandGround(Transform root, Rect2 island, Collider ground, float groundY)
    {
        // The pack's grass: its material, with every corner on the grass colour in its palette texture.
        Material material = null;
        Vector2 uv = new Vector2(0.5f, 0.5f);
        var tile = Load("Natures/Natures_Grass Tile");
        if (tile != null)
        {
            var renderer = tile.GetComponentInChildren<MeshRenderer>();
            var filter = tile.GetComponentInChildren<MeshFilter>();
            if (renderer != null) material = renderer.sharedMaterial;
            try
            {
                var uvs = filter != null && filter.sharedMesh != null ? filter.sharedMesh.uv : null;
                if (uvs != null && uvs.Length > 0) uv = uvs[0];
            }
            catch (System.Exception)
            {
                // Mesh not readable: the middle of the texture will do.
            }
        }
        if (material == null) material = ShoreMaterial("Grass", new Color(0.45f, 0.75f, 0.35f), 0.05f);

        float y = groundY + GrassLift;
        var mesh = new Mesh { name = "Island Grass" };
        mesh.SetVertices(new List<Vector3>
        {
            new Vector3(island.MinX, y, island.MinZ), new Vector3(island.MinX, y, island.MaxZ),
            new Vector3(island.MaxX, y, island.MaxZ), new Vector3(island.MaxX, y, island.MinZ),
        });
        mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
        mesh.SetUVs(0, new List<Vector2> { uv, uv, uv, uv });
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.RecalculateBounds();

        var grass = new GameObject("Island Grass");
        Undo.RegisterCreatedObjectUndo(grass, "Island grass");
        grass.transform.SetParent(root, false);
        grass.isStatic = true;
        grass.layer = ground.gameObject.layer;
        grass.AddComponent<MeshFilter>().sharedMesh = SaveShoreMesh(mesh, "IslandGrass");
        grass.AddComponent<MeshRenderer>().sharedMaterial = material;

        var solid = new GameObject("Island Ground");
        Undo.RegisterCreatedObjectUndo(solid, "Island ground");
        solid.transform.SetParent(root, false);
        solid.transform.position = new Vector3(island.CenterX, groundY - 0.5f, island.CenterZ);
        solid.isStatic = true;
        solid.layer = ground.gameObject.layer;
        var box = solid.AddComponent<BoxCollider>();
        box.size = new Vector3(island.Width, 1f, island.Depth);
        if (ground.sharedMaterial != null) box.sharedMaterial = ground.sharedMaterial;
    }
}
