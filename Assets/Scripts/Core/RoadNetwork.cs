using System;
using System.Collections.Generic;

namespace HouseFlippin.Core
{
    /// <summary>An axis-aligned rectangle on the ground (x and z).</summary>
    public readonly struct Rect2
    {
        public readonly float MinX, MinZ, MaxX, MaxZ;

        public Rect2(float minX, float minZ, float maxX, float maxZ)
        {
            MinX = Math.Min(minX, maxX); MaxX = Math.Max(minX, maxX);
            MinZ = Math.Min(minZ, maxZ); MaxZ = Math.Max(minZ, maxZ);
        }

        public float Width => MaxX - MinX;
        public float Depth => MaxZ - MinZ;
        public float CenterX => (MinX + MaxX) * 0.5f;
        public float CenterZ => (MinZ + MaxZ) * 0.5f;

        public Rect2 Inflate(float by) => new Rect2(MinX - by, MinZ - by, MaxX + by, MaxZ + by);

        /// <summary>True if the insides overlap (touching edges don't count).</summary>
        public bool Overlaps(Rect2 o) => MinX < o.MaxX && o.MinX < MaxX && MinZ < o.MaxZ && o.MinZ < MaxZ;

        public bool Contains(float x, float z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

        public override string ToString() => $"x {MinX:0.#}..{MaxX:0.#}, z {MinZ:0.#}..{MaxZ:0.#}";
    }

    /// <summary>
    /// A straight piece of street: the road and both sidewalks. <see cref="Axis"/> is the world axis it
    /// runs along (0 = x, 2 = z), <see cref="Center"/> its middle on the other axis, and
    /// <see cref="Half"/> half its full width, sidewalks included.
    /// </summary>
    public sealed class RoadSeg
    {
        public int Axis;
        public float Center, From, To, Half;
        public bool IsNew;

        public RoadSeg(int axis, float center, float from, float to, float half, bool isNew = false)
        {
            if (axis != 0 && axis != 2) throw new ArgumentOutOfRangeException(nameof(axis));
            Axis = axis; Center = center; From = Math.Min(from, to); To = Math.Max(from, to); Half = half; IsNew = isNew;
        }

        public float Length => To - From;

        public Rect2 Rect => Axis == 0
            ? new Rect2(From, Center - Half, To, Center + Half)
            : new Rect2(Center - Half, From, Center + Half, To);

        public override string ToString() => $"{(Axis == 0 ? "x" : "z")}-road at {Center:0.#}, {From:0.#}..{To:0.#}{(IsNew ? " (new)" : "")}";
    }

    /// <summary>What <see cref="RoadNetwork.Plan"/> adds: new street pieces and asphalt patches for the junctions.</summary>
    public sealed class RoadPlan
    {
        public readonly List<RoadSeg> Pieces = new List<RoadSeg>();
        public readonly List<Rect2> Junctions = new List<Rect2>();
        /// <summary>Existing streets that couldn't be joined to the rest (blocked on every route tried).</summary>
        public readonly List<RoadSeg> Unconnected = new List<RoadSeg>();
    }

    /// <summary>
    /// Joins separate streets into one network with as little new road as possible, without running
    /// a road through a building. Pure geometry, so it can be tested outside Unity.
    ///
    /// Greedy: while the streets form more than one group, try every way to join two groups (stretch
    /// one street to meet a crossing one, or add a cross street between two parallel ones, stretching
    /// them if needed) and keep the shortest that misses every obstacle.
    /// </summary>
    public static class RoadNetwork
    {
        /// <param name="streets">The streets that exist.</param>
        /// <param name="obstacles">Footprints a new road must not touch (buildings, yards, fences...).</param>
        /// <param name="roadHalf">Half the width of the driving part (no sidewalks), for the junction patches.</param>
        /// <param name="margin">Clear space between a new road and an obstacle.</param>
        /// <param name="step">Spacing of the positions tried for a cross street.</param>
        /// <param name="reach">How far past the streets' ends a cross street may go.</param>
        /// <param name="bounds">If given, new roads must stay inside it.</param>
        public static RoadPlan Plan(IList<RoadSeg> streets, IList<Rect2> obstacles, float roadHalf,
            float margin = 1f, float step = 2.5f, float reach = 40f, Rect2? bounds = null)
        {
            var plan = new RoadPlan();
            var all = new List<RoadSeg>(streets);
            var group = new List<int>();
            for (int i = 0; i < all.Count; i++) group.Add(i);

            int Find(int i) { while (group[i] != i) i = group[i] = group[group[i]]; return i; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) group[Math.Max(a, b)] = Math.Min(a, b); }
            void LinkTouching()
            {
                for (int i = 0; i < all.Count; i++)
                    for (int j = i + 1; j < all.Count; j++)
                        if (all[i].Rect.Inflate(0.25f).Overlaps(all[j].Rect)) Union(i, j);
            }
            int Groups()
            {
                var roots = new HashSet<int>();
                for (int i = 0; i < all.Count; i++) roots.Add(Find(i));
                return roots.Count;
            }

            bool Clear(RoadSeg piece)
            {
                var r = piece.Rect;
                if (bounds.HasValue)
                {
                    var b = bounds.Value;
                    if (r.MinX < b.MinX || r.MaxX > b.MaxX || r.MinZ < b.MinZ || r.MaxZ > b.MaxZ) return false;
                }
                r = r.Inflate(margin);
                foreach (var o in obstacles)
                    if (r.Overlaps(o)) return false;
                return true;
            }

            LinkTouching();
            while (Groups() > 1)
            {
                List<RoadSeg> best = null;
                float bestCost = float.MaxValue;
                for (int i = 0; i < all.Count; i++)
                {
                    for (int j = i + 1; j < all.Count; j++)
                    {
                        if (Find(i) == Find(j)) continue;
                        foreach (var option in Options(all[i], all[j], step, reach))
                        {
                            float cost = 0f;
                            foreach (var p in option) cost += p.Length;
                            if (cost >= bestCost || !option.TrueForAll(Clear)) continue;
                            best = option;
                            bestCost = cost;
                        }
                    }
                }
                if (best == null) break;
                foreach (var p in best)
                {
                    all.Add(p);
                    group.Add(group.Count);
                    plan.Pieces.Add(p);
                }
                LinkTouching();
            }

            // Whatever isn't in the biggest group couldn't be reached.
            if (Groups() > 1)
            {
                var sizes = new Dictionary<int, int>();
                for (int i = 0; i < all.Count; i++) { int r = Find(i); sizes[r] = sizes.TryGetValue(r, out int n) ? n + 1 : 1; }
                int main = -1, mainSize = -1;
                foreach (var kv in sizes) if (kv.Value > mainSize) { main = kv.Key; mainSize = kv.Value; }
                for (int i = 0; i < streets.Count; i++)
                    if (Find(i) != main) plan.Unconnected.Add(streets[i]);
            }

            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if ((all[i].IsNew || all[j].IsNew) && all[i].Axis != all[j].Axis &&
                        TryJunction(all[i], all[j], all, roadHalf, out var patch))
                        plan.Junctions.Add(patch);
            return plan;
        }

        /// <summary>The ways to join street a to street b, each a list of new pieces.</summary>
        private static IEnumerable<List<RoadSeg>> Options(RoadSeg a, RoadSeg b, float step, float reach)
        {
            if (a.Axis != b.Axis)
            {
                // Stretch each to the far side of the other, so the corner is filled.
                var option = new List<RoadSeg>();
                Stretch(a, b.Center - b.Half, b.Center + b.Half, option);
                Stretch(b, a.Center - a.Half, a.Center + a.Half, option);
                if (option.Count > 0) yield return option;
                yield break;
            }

            // Parallel: a cross street at c, from a's far edge to b's far edge.
            int crossAxis = a.Axis == 0 ? 2 : 0;
            float half = Math.Max(a.Half, b.Half);
            float lo = Math.Min(a.From, b.From) - reach, hi = Math.Max(a.To, b.To) + reach;
            float from = Math.Min(a.Center - a.Half, b.Center - b.Half);
            float to = Math.Max(a.Center + a.Half, b.Center + b.Half);
            for (float c = lo; c <= hi; c += step)
            {
                var option = new List<RoadSeg> { new RoadSeg(crossAxis, c, from, to, half, true) };
                Stretch(a, c - half, c + half, option);
                Stretch(b, c - half, c + half, option);
                yield return option;
            }
        }

        /// <summary>Adds a piece that makes <paramref name="s"/> reach the span [lo, hi] along its own axis.</summary>
        private static void Stretch(RoadSeg s, float lo, float hi, List<RoadSeg> into)
        {
            if (lo < s.From) into.Add(new RoadSeg(s.Axis, s.Center, lo, s.From, s.Half, true));
            if (hi > s.To) into.Add(new RoadSeg(s.Axis, s.Center, s.To, hi, s.Half, true));
        }

        /// <summary>
        /// The asphalt that covers where two crossing streets meet. A street that stops at the
        /// junction keeps the other street's far sidewalk, so a T or an L still has a curb.
        /// </summary>
        public static bool TryJunction(RoadSeg p, RoadSeg q, IList<RoadSeg> all, float roadHalf, out Rect2 patch)
        {
            patch = default;
            var x = p.Axis == 0 ? p : q; // runs along x
            var z = p.Axis == 0 ? q : p; // runs along z
            if (!x.Rect.Overlaps(z.Rect)) return false;

            float minX = z.Center - z.Half, maxX = z.Center + z.Half;
            float minZ = x.Center - x.Half, maxZ = x.Center + x.Half;
            const float slack = 0.5f;
            if (!Continues(all, 0, x.Center, minX - slack, true)) minX = Math.Max(minX, z.Center - roadHalf);
            if (!Continues(all, 0, x.Center, maxX + slack, false)) maxX = Math.Min(maxX, z.Center + roadHalf);
            if (!Continues(all, 2, z.Center, minZ - slack, true)) minZ = Math.Max(minZ, x.Center - roadHalf);
            if (!Continues(all, 2, z.Center, maxZ + slack, false)) maxZ = Math.Min(maxZ, x.Center + roadHalf);
            patch = new Rect2(minX, minZ, maxX, maxZ);
            return patch.Width > 0.01f && patch.Depth > 0.01f;
        }

        /// <summary>Does any street on this line (axis, center) reach past <paramref name="at"/> on that side?</summary>
        private static bool Continues(IList<RoadSeg> all, int axis, float center, float at, bool below)
        {
            foreach (var s in all)
            {
                if (s.Axis != axis || Math.Abs(s.Center - center) > 0.5f) continue;
                if (below ? s.From < at : s.To > at) return true;
            }
            return false;
        }
    }
}
