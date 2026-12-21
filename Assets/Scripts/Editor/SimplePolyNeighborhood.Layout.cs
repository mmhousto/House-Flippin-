using System.Collections.Generic;
using System.Linq;
using HouseFlippin.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Pieces of the district layout: row lengths, shuffling the copies, the cross streets between a
/// district's two roads, and covering the ground under anything new.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    /// <summary>The gap in the middle of every row for the middle cross street (road, sidewalks and a little room).</summary>
    private const float CrossGap = RoadWidth + SidewalkWidth * 2f + 4f;

    /// <summary>Parallel roads in each district.</summary>
    private const int DistrictRoads = 3;

    private static float RowLength(List<Placement> row) =>
        row.Sum(p => p.Width) + BuildingGap * Mathf.Max(0, row.Count - 1) +
        row.Count(p => p.Landmark) * (LandmarkGap - BuildingGap) * 2f;

    /// <summary>Shuffles a row so the same building isn't next to itself where that can be helped.</summary>
    private static void Shuffle(List<Placement> row, System.Random rng)
    {
        for (int i = row.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (row[i], row[j]) = (row[j], row[i]);
        }
        for (int i = 1; i < row.Count; i++)
        {
            if (row[i].Name != row[i - 1].Name) continue;
            int swap = row.FindIndex(i + 1, p => p.Name != row[i - 1].Name);
            if (swap > 0) (row[i], row[swap]) = (row[swap], row[i]);
        }
    }

    /// <summary>
    /// A street across a district's roads at <paramref name="at"/> (on the roads' length), from the first
    /// road's middle to the last's. Paving lays its pieces (and the junctions where it meets each road).
    /// Returns the ground it takes, to clear props from.
    /// </summary>
    private static List<Rect2> CrossStreet(Transform parent, float at, float[] roadCenters, int across, int along,
        float groundY, float k, Transform player, Transform pivotTemplate)
    {
        var used = new List<Rect2>();
        if (roadCenters.Length < 2) return used;
        float low = roadCenters.Min(), high = roadCenters.Max();
        float half = StreetWidth * 0.5f;
        LayRoad(parent, across, at, low, high);
        used.Add(Span(across, low - half, high + half, at - half, at + half));
        return used;
    }

    /// <summary>Removes street props under <paramref name="root"/> standing in any of <paramref name="areas"/> (not the cross streets' own).</summary>
    private static int ClearProps(Transform root, List<Rect2> areas)
    {
        var inTheWay = new List<GameObject>();
        foreach (var t in root.GetComponentsInChildren<Transform>())
        {
            if (t.parent == null || t.parent.name != "Props" || t.parent.parent == null) continue;
            if (IsOwnStreet(t.parent.parent.name)) continue;
            var r = ToRect(RendererBounds(t.gameObject));
            if (areas.Any(a => a.Inflate(0.5f).Overlaps(r))) inTheWay.Add(t.gameObject);
        }
        foreach (var go in inTheWay) Undo.DestroyObjectImmediate(go);
        return inTheWay.Count;
    }

    /// <summary>
    /// Puts ground (a slab the player stands on, covered in grass) on every part of <paramref name="want"/>
    /// that has none yet, without doubling up on ground that's already there. Returns the area added, m².
    /// </summary>
    private static float CoverGround(Rect2 want, Transform root, Collider ground, float groundY)
    {
        var pieces = new List<Rect2> { want };
        foreach (var have in GroundRects(root)) pieces = Subtract(pieces, have);
        float area = 0f;
        foreach (var piece in pieces)
        {
            if (piece.Width < 0.5f || piece.Depth < 0.5f) continue;
            var bounds = new Bounds(new Vector3(piece.CenterX, groundY - 0.5f, piece.CenterZ), new Vector3(piece.Width, 1f, piece.Depth));
            var slab = new GameObject("Ground Extension");
            Undo.RegisterCreatedObjectUndo(slab, "Ground extension");
            slab.transform.SetParent(root, false);
            slab.transform.position = bounds.center;
            slab.layer = ground.gameObject.layer;
            slab.isStatic = true;
            var collider = slab.AddComponent<BoxCollider>();
            collider.size = bounds.size;
            if (ground.sharedMaterial != null) collider.sharedMaterial = ground.sharedMaterial;
            LayGrassArea(bounds, Child(root, "Grass"), groundY);
            area += piece.Width * piece.Depth;
        }
        return area;
    }

    /// <summary>What's left of <paramref name="pieces"/> after cutting <paramref name="cut"/> out (as rectangles).</summary>
    private static List<Rect2> Subtract(List<Rect2> pieces, Rect2 cut)
    {
        var result = new List<Rect2>();
        foreach (var p in pieces)
        {
            if (!p.Overlaps(cut)) { result.Add(p); continue; }
            if (cut.MinX > p.MinX) result.Add(new Rect2(p.MinX, p.MinZ, cut.MinX, p.MaxZ));
            if (cut.MaxX < p.MaxX) result.Add(new Rect2(cut.MaxX, p.MinZ, p.MaxX, p.MaxZ));
            float x0 = Mathf.Max(p.MinX, cut.MinX), x1 = Mathf.Min(p.MaxX, cut.MaxX);
            if (cut.MinZ > p.MinZ) result.Add(new Rect2(x0, p.MinZ, x1, cut.MinZ));
            if (cut.MaxZ < p.MaxZ) result.Add(new Rect2(x0, cut.MaxZ, x1, p.MaxZ));
        }
        return result.Where(r => r.Width > 0.05f && r.Depth > 0.05f).ToList();
    }
}
