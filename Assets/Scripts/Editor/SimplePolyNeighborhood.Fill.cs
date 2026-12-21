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
/// <item>a coast road right round the island,</item>
/// <item>filling every empty spot with bonus buildings, then trees, then bushes,</item>
/// <item>one grass surface and one ground collider for the whole island, instead of tiles with gaps.</item>
/// </list>
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private const int MaxFillBuildings = 350;
    private const int MaxFlippableTrees = 250;
    private const int MaxSceneryTrees = 1200;
    private const int MaxBushes = 1500;
    private const float FillCell = 2f;
    private const float FillGap = 2f;       // kept clear round everything that's there (and round each new building)

    private static bool IsOwnStreet(string name) =>
        name.StartsWith("Street Cross") || name.StartsWith("Street Loop") || name.StartsWith("Street Coast");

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

    // ---------- Filling the empty space ----------

    private static readonly HashSet<string> NotInTheWay = new HashSet<string>
    {
        "Grass", "==== UI ====", "==== CAMERAS ====", "==== CAMERA ZONES ====", "==== LIGHTS ====", "==== PLAYER ====",
    };

    /// <summary>
    /// Every spot on the island with nothing on it gets something: the bonus buildings first (lighter ones
    /// near the start, heavier further out, each facing the nearest road), then trees, then bushes, until
    /// there's no room left.
    /// </summary>
    private static void FillEmptySpace(Transform root, Rect2 island, float groundY, Transform player, StringBuilder report)
    {
        int nx = Mathf.CeilToInt(island.Width / FillCell), nz = Mathf.CeilToInt(island.Depth / FillCell);
        if (nx <= 0 || nz <= 0) return;
        var blocked = new bool[nx, nz];
        void Block(Rect2 r)
        {
            int ax = Mathf.Max(0, Mathf.FloorToInt((r.MinX - island.MinX) / FillCell));
            int bx = Mathf.Min(nx - 1, Mathf.FloorToInt((r.MaxX - island.MinX) / FillCell));
            int az = Mathf.Max(0, Mathf.FloorToInt((r.MinZ - island.MinZ) / FillCell));
            int bz = Mathf.Min(nz - 1, Mathf.FloorToInt((r.MaxZ - island.MinZ) / FillCell));
            for (int x = ax; x <= bx; x++)
                for (int z = az; z <= bz; z++)
                    blocked[x, z] = true;
        }
        bool Free(int x0, int z0, int w, int d)
        {
            if (x0 < 0 || z0 < 0 || x0 + w > nx || z0 + d > nz) return false;
            for (int x = x0; x < x0 + w; x++)
                for (int z = z0; z < z0 + d; z++)
                    if (blocked[x, z]) return false;
            return true;
        }
        Vector3 CellCorner(int x, int z) => new Vector3(island.MinX + x * FillCell, groundY, island.MinZ + z * FillCell);

        // ---- What's there already (everything you can see, roads and props included) ----
        var roads = new List<Rect2>();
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
            Block(ToRect(b).Inflate(FillGap));
            if (t.parent != null && t.parent.name == "Road") roads.Add(ToRect(b));
            // A fenced yard stays a yard: keep the whole lot inside the fence clear.
            for (var p = t; p != null; p = p.parent)
                if (p.name.EndsWith(" fence", System.StringComparison.OrdinalIgnoreCase)) { yards.Add(p); break; }
        }
        foreach (var yard in yards) Block(ToRect(RendererBounds(yard.gameObject)));
        // Keep the outer strip (between the coast road and the beach) clear.
        var inner = island.Inflate(-2.5f);
        for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                var c = CellCorner(x, z) + new Vector3(FillCell * 0.5f, 0f, FillCell * 0.5f);
                if (!inner.Contains(c.x, c.z)) blocked[x, z] = true;
            }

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

        (float yaw, bool sideways) Facing(Vector3 at)
        {
            float best = float.MaxValue, dx = 0f, dz = 1f;
            foreach (var r in roads)
            {
                float px = Mathf.Clamp(at.x, r.MinX, r.MaxX), pz = Mathf.Clamp(at.z, r.MinZ, r.MaxZ);
                float d = (px - at.x) * (px - at.x) + (pz - at.z) * (pz - at.z);
                if (d < best) { best = d; dx = px - at.x; dz = pz - at.z; }
            }
            if (Mathf.Abs(dx) > Mathf.Abs(dz)) return (dx > 0f ? 90f : 270f, true);
            return (dz >= 0f ? 0f : 180f, false);
        }

        if (kinds.Count > 0)
        {
            for (int z = 0; z < nz && buildings < MaxFillBuildings; z++)
            {
                for (int x = 0; x < nx && buildings < MaxFillBuildings; x++)
                {
                    if (blocked[x, z]) continue;
                    var here = CellCorner(x, z);
                    float t = Mathf.Clamp01(Vector2.Distance(new Vector2(here.x, here.z), new Vector2(start.x, start.z)) / Mathf.Max(1f, far));
                    int pick = Mathf.Clamp(Mathf.RoundToInt(t * (kinds.Count - 1)) + rng.Next(-2, 3), 0, kinds.Count - 1);
                    // The picked one, then anything smaller that fits.
                    var tries = new List<int> { pick };
                    tries.AddRange(Enumerable.Range(0, kinds.Count).Where(i => i != pick)
                        .OrderByDescending(i => kinds[i].size.x * kinds[i].size.z).Where(i => kinds[i].size.x * kinds[i].size.z <= kinds[pick].size.x * kinds[pick].size.z));
                    foreach (int i in tries.Take(6))
                    {
                        var kind = kinds[i];
                        var (yaw, sideways) = Facing(here);
                        float sx = sideways ? kind.size.z : kind.size.x, sz = sideways ? kind.size.x : kind.size.z;
                        int w = Mathf.CeilToInt((sx + FillGap * 2f) / FillCell), d = Mathf.CeilToInt((sz + FillGap * 2f) / FillCell);
                        if (!Free(x, z, w, d)) continue;
                        var center = CellCorner(x, z) + new Vector3(w * FillCell * 0.5f, 0f, d * FillCell * 0.5f);
                        var rot = Quaternion.Euler(0f, yaw, 0f);
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(kind.prefab, buildingsParent);
                        Undo.RegisterCreatedObjectUndo(go, "Fill building");
                        var offset = rot * new Vector3(kind.center.x, 0f, kind.center.z);
                        go.transform.SetPositionAndRotation(new Vector3(center.x - offset.x, groundY, center.z - offset.z), rot);
                        if (player != null) AimPivotAt(go, player);
                        for (int a = x; a < x + w; a++)
                            for (int b = z; b < z + d; b++)
                                blocked[a, b] = true;
                        buildings++;
                        break;
                    }
                }
            }
        }

        // ---- Trees in what's left, then bushes in the smallest gaps ----
        var treesParent = Child(fill, "Trees");
        var bushesParent = Child(fill, "Bushes");
        float k = PackScale(root);
        var pivotTemplate = FindPivotTemplate();
        var bushModels = new[] { "Natures/Natures_Bush_01", "Natures/Natures_Bush_02", "Natures/Natures_Bush_03", "Natures/Natures_Rock_small" }
            .Select(path => Load(path)).Where(m => m != null).ToArray();
        int flippableTrees = 0, sceneryTrees = 0, bushes = 0;
        for (int z = 0; z < nz; z++)
        {
            for (int x = 0; x < nx; x++)
            {
                if (blocked[x, z]) continue;
                if (Free(x, z, 3, 3) && flippableTrees + sceneryTrees < MaxFlippableTrees + MaxSceneryTrees)
                {
                    var at = CellCorner(x, z) + new Vector3(FillCell * 1.5f + (float)(rng.NextDouble() - 0.5), 0f, FillCell * 1.5f + (float)(rng.NextDouble() - 0.5));
                    var (path, mass) = Trees[rng.Next(Trees.Length)];
                    var prefab = Load(path);
                    if (prefab != null)
                    {
                        if (flippableTrees < MaxFlippableTrees && player != null)
                        {
                            var tree = Prop(prefab.name, treesParent, prefab, at, (float)rng.NextDouble() * 360f, k * (0.8f + (float)rng.NextDouble() * 0.5f), mass, player, pivotTemplate);
                            tree.AddComponent<TrunkCollider>();
                            flippableTrees++;
                        }
                        else
                        {
                            // Scenery: a tree you can bump into but not flip (there are enough of those).
                            var tree = Place(prefab, treesParent, at, (float)rng.NextDouble() * 360f, k * (0.8f + (float)rng.NextDouble() * 0.5f));
                            tree.isStatic = true;
                            var trunk = tree.AddComponent<BoxCollider>();
                            trunk.size = new Vector3(0.8f, 4f, 0.8f) / Mathf.Max(0.01f, tree.transform.lossyScale.x);
                            trunk.center = new Vector3(0f, 2f / Mathf.Max(0.01f, tree.transform.lossyScale.y), 0f);
                            sceneryTrees++;
                        }
                    }
                    for (int a = x; a < x + 3; a++)
                        for (int b = z; b < z + 3; b++)
                            blocked[a, b] = true;
                    continue;
                }
                if (bushes < MaxBushes && bushModels.Length > 0 && Free(x, z, 2, 2))
                {
                    var at = CellCorner(x, z) + new Vector3(FillCell, 0f, FillCell);
                    var bush = Place(bushModels[rng.Next(bushModels.Length)], bushesParent, at, (float)rng.NextDouble() * 360f, k);
                    bush.isStatic = true;
                    foreach (var c in bush.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    blocked[x, z] = blocked[x + 1, z] = blocked[x, z + 1] = blocked[x + 1, z + 1] = true;
                    bushes++;
                }
            }
        }

        report.AppendLine($"• Filled the empty ground: {buildings} bonus buildings, {flippableTrees + sceneryTrees} trees ({flippableTrees} flippable) and {bushes} bushes.");
        if (kinds.Count == 0) report.AppendLine("• No bonus building prefabs yet (Build Districts makes them), so only trees and bushes were used.");
        if (buildings >= MaxFillBuildings || bushes >= MaxBushes)
            report.AppendLine("• Hit the limit on how many to place (to keep phones running smoothly); some small gaps are left as lawn.");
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
