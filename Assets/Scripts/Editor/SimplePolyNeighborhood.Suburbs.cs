using System.Collections.Generic;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Two more neighborhoods of suburban houses (Maple Grove and Willow Creek), built by Build Districts
/// before the districts so they sit next to the starting block.
///
/// Each has two roads with a row of houses either side, every house on its own fenced lot with a gate
/// to the street, a front yard and a backyard with a tree and a bush. Cross streets join the roads at
/// both ends and through the middle. The houses are suburban houses (house number 4, as heavy as the
/// starting block's), so they count toward The Whole Block: flip any of them to clear it.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    /// <summary>The extra neighborhoods, in build order.</summary>
    private static readonly string[] Suburbs = { "Maple Grove", "Willow Creek" };

    private const int SuburbHouseNumber = 4;
    private const float SuburbHouseMass = BuildingCatalog.ReferenceMass;
    private const float SuburbHouseWidth = 13f;
    /// <summary>Largest a neighborhood house may be, in cubic meters: a bit under the Studio (BuildingTier.Size).</summary>
    private static readonly float SuburbHouseMaxSize = BuildingCatalog.Tiers[0].Size * 0.9f;
    private const float SideYard = 4f;          // each side of a house, inside its lot
    private const float FrontYard = 8f;         // sidewalk to the house front
    private const float BackYard = 14f;
    private const int LotsPerRow = 6;

    private static string SuburbRootName(string suburb) => "==== " + suburb.ToUpperInvariant() + " ====";

    private static bool IsSuburb(Transform t)
    {
        for (; t != null; t = t.parent)
            foreach (var suburb in Suburbs)
                if (t.name == SuburbRootName(suburb)) return true;
        return false;
    }

    private static void BuildSuburbInto(string suburb, int index, Transform player, StringBuilder report)
    {
        var root = new GameObject(SuburbRootName(suburb));
        Undo.RegisterCreatedObjectUndo(root, "Create neighborhood root");
        var ground = FindGround(root.transform);
        if (ground == null)
        {
            report.AppendLine("• No ground plane found. Nothing was built.");
            Undo.DestroyObjectImmediate(root);
            return;
        }
        var plane = ground.bounds;
        float groundY = plane.max.y;
        var pivotTemplate = FindPivotTemplate();
        float k = PackScale(root.transform);
        int layer = HouseLayer();

        // ---- Where: the side of the town with the most free ground ----
        var occupied = OccupiedBounds(player, root.transform);
        int across = 2;
        float sign = 1f, bestFree = float.MinValue;
        foreach (var (axis, s) in new[] { (2, 1f), (2, -1f), (0, 1f), (0, -1f) })
        {
            float free = s > 0f ? plane.max[axis] - occupied.max[axis] : occupied.min[axis] - plane.min[axis];
            if (free > bestFree) { bestFree = free; across = axis; sign = s; }
        }
        int along = across == 2 ? 0 : 2;
        float edge = sign > 0f ? occupied.max[across] : occupied.min[across];

        // ---- Houses first (to measure them), then lots around them ----
        var houses = new List<GameObject>();
        var housesParent = Child(root.transform, "Houses");
        int rows = 4;
        for (int i = 0; i < rows * LotsPerRow; i++)
        {
            string model = HousePrefabs[(i * 3 + index * 5) % HousePrefabs.Length];
            var prefab = Load(model);
            if (prefab == null) continue;
            var go = NewFlippable($"House {SuburbHouseNumber} ({prefab.name})", housesParent, prefab, Vector3.zero, 0f, 1f,
                SuburbHouseMass, SuburbHouseNumber, player, pivotTemplate);
            var visual = go.transform.GetChild(0);
            var b = RendererBounds(visual.gameObject);
            // At most the lot's house width, and never bigger than a Studio (the next building up), so the
            // buildings always grow in size along the chain.
            if (b.size.x > 0.01f)
            {
                float fit = SuburbHouseWidth / b.size.x;
                float volume = b.size.x * b.size.y * b.size.z;
                if (volume > 0.01f) fit = Mathf.Min(fit, Mathf.Pow(SuburbHouseMaxSize / volume, 1f / 3f));
                visual.localScale *= fit;
            }
            Settle(go.transform, visual, Vector3.zero);
            FitShapeColliders(go);
            PlacePivot(go.transform);
            go.layer = layer;
            go.GetComponent<Flippable>().flipCooldownSeconds = 4f;
            houses.Add(go);
        }
        if (houses.Count == 0)
        {
            report.AppendLine("• No Simple Poly houses found. Nothing was built.");
            Undo.DestroyObjectImmediate(root);
            return;
        }
        float houseDepth = houses.Max(h => LocalBounds(h.transform).size.z);
        float lotWidth = SuburbHouseWidth + SideYard * 2f;
        float lotDepth = FrontYard + houseDepth + BackYard;
        float curb = RoadWidth * 0.5f + SidewalkWidth;

        // Rows outward: A faces road 1 from the town side, B across it backs onto C, which faces road 2, then D.
        float aBack = edge + sign * UptownGap;
        float aFront = aBack + sign * lotDepth;
        float road1 = aFront + sign * curb;
        float bFront = road1 + sign * curb;
        float bBack = bFront + sign * lotDepth;
        float cFront = bBack + sign * lotDepth;   // B and C share their back fence
        float road2 = cFront + sign * curb;
        float dFront = road2 + sign * curb;
        float dBack = dFront + sign * lotDepth;
        float end = dBack + sign * BackMargin;
        var rowFronts = new[] { aFront, bFront, cFront, dFront };
        var rowFacing = new[] { sign, -sign, sign, -sign }; // from the house toward its road

        float half = LotsPerRow / 2 * lotWidth;
        float minAlong = plane.min[along] + EdgeMargin, maxAlong = plane.max[along] - EdgeMargin;
        float length = half * 2f + CrossGap;
        float middle = Mathf.Clamp(occupied.center[along], minAlong + length * 0.5f, maxAlong - length * 0.5f);
        if (length > maxAlong - minAlong) middle = plane.center[along];
        float lowAlong = middle - CrossGap * 0.5f - half, highAlong = middle + CrossGap * 0.5f + half;

        Vector3 Point(float alongValue, float acrossValue)
        {
            var p = new Vector3(0f, groundY, 0f);
            p[along] = alongValue;
            p[across] = acrossValue;
            return p;
        }
        Rect2 Area(float alongFrom, float alongTo, float acrossFrom, float acrossTo) => across == 0
            ? new Rect2(acrossFrom, alongFrom, acrossTo, alongTo)
            : new Rect2(alongFrom, acrossFrom, alongTo, acrossTo);

        // ---- Ground ----
        float streetFrom = lowAlong - StreetOverhang, streetTo = highAlong + StreetOverhang;
        float added = CoverGround(Area(streetFrom, streetTo, Mathf.Min(edge, end), Mathf.Max(edge, end)), root.transform, ground, groundY);

        // ---- Lots: house, fence with a gate, yard trees and bushes ----
        var fencesParent = Child(root.transform, "Fences");
        var yardProps = Child(root.transform, "Yards");
        placedFence.Clear();
        var rng = new System.Random(9000 + index);
        int h = 0;
        for (int row = 0; row < rows; row++)
        {
            float facing = rowFacing[row];
            float yaw = across == 2 ? (facing > 0f ? 0f : 180f) : (facing > 0f ? 90f : 270f);
            for (int lot = 0; lot < LotsPerRow && h < houses.Count; lot++, h++)
            {
                float lotStart = lot < LotsPerRow / 2
                    ? middle - CrossGap * 0.5f - (LotsPerRow / 2 - lot) * lotWidth
                    : middle + CrossGap * 0.5f + (lot - LotsPerRow / 2) * lotWidth;
                float mid = lotStart + lotWidth * 0.5f;
                float front = rowFronts[row];
                float back = front - facing * lotDepth;

                var house = houses[h];
                house.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                var hb = RendererBounds(house.gameObject);
                var want = Point(mid, front - facing * (FrontYard + houseDepth * 0.5f));
                // Down onto the ground too: the houses are made at height 0, and the ground isn't always there.
                house.transform.position += new Vector3(want.x - hb.center.x, groundY - hb.min.y, want.z - hb.center.z);
                AimPivotAt(house, player);

                var lotRect = Area(lotStart, lotStart + lotWidth, Mathf.Min(front, back), Mathf.Max(front, back));
                FenceLot(lotRect, front, across, Child(fencesParent, $"Lot {row + 1}-{lot + 1} fence"), k, groundY);

                // A tree and a bush in the backyard, a bush or two out front.
                var (treePath, treeMass) = Trees[rng.Next(Trees.Length)];
                var tree = Prop(Load(treePath).name, yardProps, Load(treePath),
                    Point(mid + (float)(rng.NextDouble() - 0.5) * lotWidth * 0.5f, back + facing * BackYard * 0.5f),
                    (float)rng.NextDouble() * 360f, k, treeMass, player, pivotTemplate);
                tree.AddComponent<TrunkCollider>();
                var bush = Load(rng.Next(2) == 0 ? "Natures/Natures_Bush_01" : "Natures/Natures_Pot Bush_big");
                if (bush != null)
                {
                    Prop(bush.name, yardProps, bush, Point(lotStart + 1.5f + (float)rng.NextDouble() * 2f, back + facing * 2f),
                        (float)rng.NextDouble() * 360f, k, 4f, player, pivotTemplate);
                    Prop(bush.name, yardProps, bush, Point(mid + (rng.Next(2) == 0 ? -1f : 1f) * (SuburbHouseWidth * 0.5f + 1f), front - facing * 2.5f),
                        (float)rng.NextDouble() * 360f, k, 3f, player, pivotTemplate);
                }
            }
        }

        // ---- Streets ----
        int props = 0;
        var roadCenters = new[] { road1, road2 };
        for (int i = 0; i < roadCenters.Length; i++)
        {
            // Toward: from the row on the town side (A or C) toward the road.
            var street = new Street { AcrossAxis = across, Center = roadCenters[i], Toward = sign, From = streetFrom, To = streetTo, GroundY = groundY };
            props += BuildStreet(street, Child(root.transform, $"Street {i + 1}"), k, new System.Random(5150 + index * 10 + i), player, pivotTemplate);
        }
        var crossRects = new List<Rect2>();
        var crossings = new[] { lowAlong - StreetOverhang * 0.55f, middle, highAlong + StreetOverhang * 0.55f };
        for (int i = 0; i < crossings.Length; i++)
            crossRects.AddRange(CrossStreet(Child(root.transform, $"Street Cross {i + 1}"), crossings[i], roadCenters, across, along, groundY, k, player, pivotTemplate));
        // Street trees on the far side land in the front yards: keep them, but clear anything in a cross street.
        ClearProps(root.transform, crossRects);
        // Fences across the middle gap and the ends would block the cross streets.
        ClearFences(fencesParent, crossRects);

        string sideName = (sign > 0f ? "+" : "-") + (across == 2 ? "Z" : "X");
        report.AppendLine($"• {suburb}: {houses.Count} fenced houses on two roads with {props} street props, joined by 3 cross streets, " +
                          $"on the {sideName} side of the town{(added > 0f ? $" ({added:0} m² of ground added)" : "")}.");
    }

    /// <summary>A fence round a lot, with a gate in the middle of the side on <paramref name="front"/> (the street side).</summary>
    private static void FenceLot(Rect2 lot, float front, int across, Transform holder, float k, float groundY)
    {
        var prefab = Load("Props/Props_Fence");
        if (prefab == null) return;
        var probe = Place(prefab, holder, Vector3.zero, 0f, k);
        var size = RendererBounds(probe).size;
        Undo.DestroyObjectImmediate(probe);
        bool alongX = size.x >= size.z;
        float length = Mathf.Max(0.5f, alongX ? size.x : size.z);
        float heightScale = size.y > 0.01f ? 1.1f / size.y : 1f;

        var corners = new[]
        {
            new Vector3(lot.MinX, groundY, lot.MinZ), new Vector3(lot.MaxX, groundY, lot.MinZ),
            new Vector3(lot.MaxX, groundY, lot.MaxZ), new Vector3(lot.MinX, groundY, lot.MaxZ),
        };
        for (int s = 0; s < 4; s++)
        {
            var from = corners[s];
            var to = corners[(s + 1) % 4];
            var dir = (to - from).normalized;
            float span = Vector3.Distance(from, to);
            bool sideAlongX = Mathf.Abs(dir.x) > 0.5f;
            // The street side: the side running along the road, on the front line.
            float sideAcross = across == 0 ? from.x : from.z;
            bool isFront = (across == 0 ? !sideAlongX : sideAlongX) && Mathf.Abs(sideAcross - front) < 0.5f;
            int count = Mathf.Max(1, Mathf.RoundToInt(span / length));
            float step = span / count;
            float yaw = sideAlongX == alongX ? 0f : 90f;
            for (int i = 0; i < count; i++)
            {
                float mid = (i + 0.5f) * step;
                if (isFront && Mathf.Abs(mid - span * 0.5f) < FenceGateWidth * 0.5f + step * 0.5f) continue; // the gate
                var at = from + dir * mid;
                if (placedFence.Any(p => (p - at).sqrMagnitude < length * length * 0.36f)) continue; // shared sides once
                placedFence.Add(at);
                var piece = Place(prefab, holder, at, yaw, k);
                var t = piece.transform;
                float axisScale = step / length;
                t.localScale = alongX ? new Vector3(t.localScale.x * axisScale, t.localScale.y * heightScale, t.localScale.z)
                                      : new Vector3(t.localScale.x, t.localScale.y * heightScale, t.localScale.z * axisScale);
                CenterOn(t, at);
                Ground(t, groundY);
                AddBox(piece);
            }
        }
    }

    private static void ClearFences(Transform fences, List<Rect2> areas)
    {
        var inTheWay = new List<GameObject>();
        foreach (Transform lot in fences)
            foreach (Transform piece in lot)
                if (areas.Any(a => a.Overlaps(ToRect(RendererBounds(piece.gameObject))))) inTheWay.Add(piece.gameObject);
        foreach (var go in inTheWay) Undo.DestroyObjectImmediate(go);
    }
}
