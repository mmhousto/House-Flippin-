using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Colliders that follow a building's shape instead of one box around everything.
///
/// One box around a model also covers its yard: the Mansion's box took in the whole backyard, so the
/// player couldn't walk there. This looks down on the model from above on a grid, and wherever
/// something tall stands (the house, a garage, a tower) it puts a box as high as it is; neighbouring
/// cells of about the same height share one box. Low things (lawns, paths, low fences, steps) get no
/// box of their own, so they can be walked on and through; a thin slab under the whole footprint keeps
/// the building whole when it lands after a flip. Still only boxes, so flips stay cheap.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private const int MaxShapeBoxes = 12;
    private const float BaseSlabHeight = 0.15f; // lower than the player's step, so yards stay walkable

    /// <summary>
    /// Fits the trigger sphere to the whole model and replaces the box colliders on <paramref name="go"/>
    /// with boxes that follow its shape. Falls back to one box around everything if the model can't be read.
    /// </summary>
    private static void FitShapeColliders(GameObject go)
    {
        FitColliders(go); // the trigger sphere, and one box as a fallback
        var local = LocalBounds(go.transform);
        var heights = SampleHeights(go, local, out int nx, out int nz, out float cellX, out float cellZ);
        if (heights == null) return;

        float solidFrom = Mathf.Max(1.2f, local.size.y * 0.15f);
        List<RectInt> rects = null;
        foreach (float tolerance in new[] { 0.3f, 0.6f, float.MaxValue })
        {
            rects = MergeCells(heights, nx, nz, solidFrom, tolerance);
            if (rects.Count <= MaxShapeBoxes) break;
        }
        if (rects == null || rects.Count == 0 || rects.Count > MaxShapeBoxes) return; // keep the single box

        var boxes = new List<(Vector3 center, Vector3 size)>();
        bool anyLow = false;
        for (int x = 0; x < nx && !anyLow; x++)
            for (int z = 0; z < nz; z++)
                if (heights[x, z] < solidFrom) { anyLow = true; break; }
        if (anyLow)
        {
            // A thin slab under everything: walkable, and the yard doesn't sink into the ground after a flip.
            boxes.Add((new Vector3(local.center.x, local.min.y + BaseSlabHeight * 0.5f, local.center.z),
                       new Vector3(local.size.x, BaseSlabHeight, local.size.z)));
        }
        foreach (var r in rects)
        {
            float top = 0f;
            for (int x = r.xMin; x < r.xMax; x++)
                for (int z = r.yMin; z < r.yMax; z++)
                    top = Mathf.Max(top, heights[x, z]);
            float minX = local.min.x + r.xMin * cellX, maxX = local.min.x + r.xMax * cellX;
            float minZ = local.min.z + r.yMin * cellZ, maxZ = local.min.z + r.yMax * cellZ;
            boxes.Add((new Vector3((minX + maxX) * 0.5f, local.min.y + top * 0.5f, (minZ + maxZ) * 0.5f),
                       new Vector3(maxX - minX, top, maxZ - minZ)));
        }

        var existing = go.GetComponents<BoxCollider>();
        for (int i = 1; i < existing.Length; i++) Object.DestroyImmediate(existing[i]);
        var first = existing.Length > 0 ? existing[0] : go.AddComponent<BoxCollider>();
        for (int i = 0; i < boxes.Count; i++)
        {
            var box = i == 0 ? first : go.AddComponent<BoxCollider>();
            box.center = boxes[i].center;
            box.size = boxes[i].size;
        }
    }

    /// <summary>
    /// The height of the model above its base at each cell of a grid over its footprint (in
    /// <paramref name="go"/>'s local space), from rays cast straight down on its meshes. Null if it has none.
    /// </summary>
    private static float[,] SampleHeights(GameObject go, Bounds local, out int nx, out int nz, out float cellX, out float cellZ)
    {
        float cell = Mathf.Clamp(Mathf.Max(local.size.x, local.size.z) / 24f, 0.3f, 3f);
        nx = Mathf.Max(1, Mathf.CeilToInt(local.size.x / cell));
        nz = Mathf.Max(1, Mathf.CeilToInt(local.size.z / cell));
        cellX = local.size.x / nx;
        cellZ = local.size.z / nz;

        var probes = new List<MeshCollider>();
        try
        {
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<Renderer>();
                if (filter.sharedMesh == null || renderer == null || !renderer.enabled) continue;
                var probe = filter.gameObject.AddComponent<MeshCollider>();
                probe.sharedMesh = filter.sharedMesh;
                probes.Add(probe);
            }
            if (probes.Count == 0) return null;
            Physics.SyncTransforms();

            var t = go.transform;
            Vector3 down = -t.up;
            float above = 1f;
            float reach = t.TransformVector(new Vector3(0f, local.size.y + above * 2f, 0f)).magnitude;
            var heights = new float[nx, nz];
            for (int x = 0; x < nx; x++)
            {
                for (int z = 0; z < nz; z++)
                {
                    // Five rays a cell (middle and near each corner), so thin roofs and ridges aren't missed.
                    float best = 0f;
                    for (int s = 0; s < 5; s++)
                    {
                        float fx = s == 0 ? 0.5f : (s & 1) == 1 ? 0.2f : 0.8f;
                        float fz = s == 0 ? 0.5f : s <= 2 ? 0.2f : 0.8f;
                        var start = t.TransformPoint(new Vector3(local.min.x + (x + fx) * cellX, local.max.y + above, local.min.z + (z + fz) * cellZ));
                        var ray = new Ray(start, down);
                        foreach (var probe in probes)
                        {
                            if (!probe.Raycast(ray, out var hit, reach)) continue;
                            float h = t.InverseTransformPoint(hit.point).y - local.min.y;
                            if (h > best) best = h;
                        }
                    }
                    heights[x, z] = best;
                }
            }
            return heights;
        }
        finally
        {
            foreach (var probe in probes) if (probe != null) Object.DestroyImmediate(probe);
        }
    }

    /// <summary>
    /// Groups the tall cells into rectangles: each grows along x, then along z, while every cell in it is
    /// tall and within <paramref name="tolerance"/> (a fraction) of the height of the cell it started from.
    /// </summary>
    private static List<RectInt> MergeCells(float[,] heights, int nx, int nz, float solidFrom, float tolerance)
    {
        var used = new bool[nx, nz];
        var rects = new List<RectInt>();
        bool Fits(int x, int z, float seed) =>
            !used[x, z] && heights[x, z] >= solidFrom && Mathf.Abs(heights[x, z] - seed) <= seed * tolerance;

        for (int z = 0; z < nz; z++)
        {
            for (int x = 0; x < nx; x++)
            {
                if (used[x, z] || heights[x, z] < solidFrom) continue;
                float seed = heights[x, z];
                int x1 = x + 1;
                while (x1 < nx && Fits(x1, z, seed)) x1++;
                int z1 = z + 1;
                while (z1 < nz)
                {
                    bool row = true;
                    for (int i = x; i < x1 && row; i++) row = Fits(i, z1, seed);
                    if (!row) break;
                    z1++;
                }
                for (int i = x; i < x1; i++)
                    for (int j = z; j < z1; j++)
                        used[i, j] = true;
                rects.Add(new RectInt(x, z, x1 - x, z1 - z));
            }
        }
        return rects;
    }
}
