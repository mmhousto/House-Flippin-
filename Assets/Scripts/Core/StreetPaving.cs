using System;
using System.Collections.Generic;
using System.Linq;

namespace HouseFlippin.Core
{
    /// <summary>
    /// A straight street, by its middle line: it runs along <see cref="Axis"/> (0 = x, 2 = z) at
    /// <see cref="Center"/> on the other axis, from <see cref="From"/> to <see cref="To"/>.
    /// <see cref="Rank"/> says how much it matters: when two streets get in each other's way, the
    /// lower one gives way (moves or is shortened); streets of <see cref="StreetPaving.Fixed"/> or more never do.
    /// </summary>
    public sealed class StreetLine
    {
        public int Axis;
        public float Center, From, To;
        public int Rank;
        public string Name;
        /// <summary>The stretch that always stays (a fixed street's own length; nothing for others).</summary>
        public float KeepFrom = float.MaxValue, KeepTo = float.MinValue;

        public StreetLine(int axis, float center, float from, float to, int rank = 0, string name = null)
        {
            if (axis != 0 && axis != 2) throw new ArgumentOutOfRangeException(nameof(axis));
            Axis = axis;
            Center = center;
            From = Math.Min(from, to);
            To = Math.Max(from, to);
            Rank = rank;
            Name = name;
            if (rank >= StreetPaving.Fixed) { KeepFrom = From; KeepTo = To; }
        }

        public float Length => To - From;

        public bool HasKeep => KeepFrom <= KeepTo;

        public StreetLine Copy() => new StreetLine(Axis, Center, From, To, Rank, Name) { KeepFrom = KeepFrom, KeepTo = KeepTo };

        public override string ToString() => $"{Name ?? "street"} ({(Axis == 0 ? "x" : "z")} {From:0.#}..{To:0.#} at {Center:0.#})";
    }

    public enum StreetPiece { Lane, Corner, T, Cross }

    /// <summary>One road piece: where its middle goes, which sides have road, and for a lane how long it is.</summary>
    public readonly struct StreetTile
    {
        public readonly StreetPiece Piece;
        public readonly float X, Z;
        /// <summary>The sides the road leaves by: <see cref="StreetPaving.PlusZ"/>, <see cref="StreetPaving.PlusX"/>...</summary>
        public readonly int Open;
        /// <summary>A lane's length along its street (a junction is as long as the street is wide).</summary>
        public readonly float Length;
        /// <summary>The street a lane belongs to (an index into the paved streets), or -1 for a junction.</summary>
        public readonly int Street;

        public StreetTile(StreetPiece piece, float x, float z, int open, float length, int street)
        {
            Piece = piece; X = x; Z = z; Open = open; Length = length; Street = street;
        }
    }

    /// <summary>A stretch of a street between two junctions (or a junction and an end): the plain road and sidewalks.</summary>
    public readonly struct StreetStretch
    {
        public readonly int Street, Axis;
        public readonly float Center, From, To;

        public StreetStretch(int street, int axis, float center, float from, float to)
        {
            Street = street; Axis = axis; Center = center; From = from; To = to;
        }

        public float Length => To - From;
    }

    /// <summary>
    /// Turns the town's streets into road pieces: a crossroads where two streets cross, a T where one
    /// ends on another, a corner where two end together, and straight lanes in between.
    /// <see cref="Tidy"/> first makes the streets meet properly: it joins pieces of the same street,
    /// moves or shortens a street that runs right beside another, and runs each end on to the street
    /// it stops just short of (or cuts back one that pokes out past it).
    /// </summary>
    public static class StreetPaving
    {
        public const int PlusZ = 1, PlusX = 2, MinusZ = 4, MinusX = 8;

        /// <summary>Streets of this rank or more are never moved or shortened.</summary>
        public const int Fixed = 3;

        private const float Eps = 0.05f;

        /// <summary>The side masks turned by <paramref name="quarterTurns"/> quarter turns clockwise (seen from above).</summary>
        public static int Turn(int open, int quarterTurns)
        {
            int n = ((quarterTurns % 4) + 4) % 4;
            return ((open << n) | (open >> (4 - n))) & 15;
        }

        public static int Count(int open)
        {
            int c = 0;
            for (int m = open; m != 0; m &= m - 1) c++;
            return c;
        }

        /// <summary>
        /// Makes the streets meet: <paramref name="width"/> is a street's full width (sidewalks too),
        /// <paramref name="reach"/> how far an end may run on (or be cut back) to meet a street across it.
        /// </summary>
        public static List<StreetLine> Tidy(IEnumerable<StreetLine> streets, float width, float reach)
        {
            var lines = streets.Where(l => l != null && l.Length > Eps).Select(l => l.Copy()).ToList();
            for (int pass = 0; pass < 3; pass++)
            {
                Merge(lines, width);
                GiveWay(lines, width);
                Merge(lines, width);
                JoinEnds(lines, reach);
                // Scraps go, unless they're what joins two streets.
                lines.RemoveAll(l => l.Length < width && l.Rank < Fixed && lines.Count(o => Meet(l, o)) < 2);
            }
            Prune(lines, width * 4f);
            return lines;
        }

        /// <summary>How many separate road networks the streets make (1 when you can drive from any street to any other).</summary>
        public static int Networks(IList<StreetLine> lines)
        {
            var seen = new bool[lines.Count];
            int networks = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                if (seen[i]) continue;
                networks++;
                var queue = new Queue<int>();
                queue.Enqueue(i);
                seen[i] = true;
                while (queue.Count > 0)
                {
                    int a = queue.Dequeue();
                    for (int b = 0; b < lines.Count; b++)
                    {
                        if (seen[b] || !(Meet(lines[a], lines[b]) || Touch(lines[a], lines[b]))) continue;
                        seen[b] = true;
                        queue.Enqueue(b);
                    }
                }
            }
            return networks;
        }

        private static bool Touch(StreetLine a, StreetLine b) =>
            a.Axis == b.Axis && Math.Abs(a.Center - b.Center) < Eps && a.From <= b.To + Eps && b.From <= a.To + Eps;

        /// <summary>True if the two streets cross or meet (a junction).</summary>
        public static bool Meet(StreetLine a, StreetLine b) =>
            a.Axis != b.Axis &&
            b.Center >= a.From - Eps && b.Center <= a.To + Eps &&
            a.Center >= b.From - Eps && a.Center <= b.To + Eps;

        /// <summary>
        /// Loose ends (past a street's last junction, shorter than <paramref name="dangling"/>) are cut back to
        /// it, so there are no stubs; streets that meet nothing go. A fixed street's own length always stays.
        /// </summary>
        private static void Prune(List<StreetLine> lines, float dangling)
        {
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var a in lines.ToList())
                {
                    var at = lines.Where(b => Meet(a, b)).Select(b => b.Center).ToList();
                    if (at.Count == 0 && !a.HasKeep)
                    {
                        lines.Remove(a);
                        changed = true;
                        continue;
                    }
                    if (at.Count == 0) continue;
                    float first = Math.Min(at.Min(), a.KeepFrom), last = Math.Max(at.Max(), a.KeepTo);
                    if (first - a.From > Eps && first - a.From < dangling) { a.From = first; changed = true; }
                    if (a.To - last > Eps && a.To - last < dangling) { a.To = last; changed = true; }
                    if (a.Length < Eps && at.Count < 2 && !a.HasKeep)
                    {
                        lines.Remove(a);
                        changed = true;
                    }
                }
            }
            lines.RemoveAll(l => l.Length < Eps);
        }

        /// <summary>Pieces of the same street (end to end, or overlapping) become one.</summary>
        private static void Merge(List<StreetLine> lines, float width)
        {
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < lines.Count && !merged; i++)
                {
                    for (int j = i + 1; j < lines.Count && !merged; j++)
                    {
                        var a = lines[i];
                        var b = lines[j];
                        if (a.Axis != b.Axis || Math.Abs(a.Center - b.Center) > width * 0.25f) continue;
                        if (b.From > a.To + width || a.From > b.To + width) continue;
                        var keep = Outranks(a, b) ? a : b;
                        var gone = keep == a ? b : a;
                        keep.From = Math.Min(a.From, b.From);
                        keep.To = Math.Max(a.To, b.To);
                        keep.Rank = Math.Max(a.Rank, b.Rank);
                        keep.KeepFrom = Math.Min(a.KeepFrom, b.KeepFrom);
                        keep.KeepTo = Math.Max(a.KeepTo, b.KeepTo);
                        lines.Remove(gone);
                        merged = true;
                    }
                }
            }
        }

        private static bool Outranks(StreetLine a, StreetLine b) =>
            a.Rank != b.Rank ? a.Rank > b.Rank : a.Length >= b.Length;

        /// <summary>
        /// A street running right beside another (closer than two streets' widths) either moves
        /// onto it, if they don't overlap (two Ts from opposite sides, just off each other), or loses the
        /// stretch where they do. The lower-ranked one gives way; fixed streets never do.
        /// </summary>
        private static void GiveWay(List<StreetLine> lines, float width)
        {
            float tooClose = width * 2f + 4f;   // closer than this and the junctions would all but touch
            for (int i = 0; i < lines.Count; i++)
            {
                for (int j = 0; j < lines.Count; j++)
                {
                    if (i == j) continue;
                    var a = lines[i];   // the one that might give way
                    var b = lines[j];
                    if (a.Axis != b.Axis || a.Rank >= Fixed || Outranks(a, b)) continue;
                    float apart = Math.Abs(a.Center - b.Center);
                    if (apart <= width * 0.25f || apart >= tooClose) continue;
                    float overlap = Math.Min(a.To, b.To) - Math.Max(a.From, b.From);
                    if (overlap > 0f && apart <= width + 2f)
                    {
                        // On top of each other: it becomes part of the other street (and stays joined to whatever it met).
                        a.Center = b.Center;
                        continue;
                    }
                    if (overlap <= 0f)
                    {
                        // End to end but off each other (two Ts from opposite sides, just apart): line them up.
                        if (-overlap < width * 0.5f) a.Center = b.Center;
                        continue;
                    }
                    // Alongside: cut out the shared stretch (and room for a junction each end).
                    float cutFrom = b.From - width, cutTo = b.To + width;
                    var before = a.From < cutFrom ? (a.From, Math.Min(a.To, cutFrom)) : ((float, float)?)null;
                    var after = a.To > cutTo ? (Math.Max(a.From, cutTo), a.To) : ((float, float)?)null;
                    if (before == null && after == null)
                    {
                        a.To = a.From; // gone (removed below)
                        continue;
                    }
                    if (before != null)
                    {
                        a.From = before.Value.Item1;
                        a.To = before.Value.Item2;
                        if (after != null)
                        {
                            var rest = a.Copy();
                            rest.From = after.Value.Item1;
                            rest.To = after.Value.Item2;
                            lines.Add(rest);
                        }
                    }
                    else
                    {
                        a.From = after.Value.Item1;
                        a.To = after.Value.Item2;
                    }
                }
            }
            lines.RemoveAll(l => l.Length <= Eps);
        }

        /// <summary>
        /// Each end that stops short of a street across it (or pokes out past one) by no more than
        /// <paramref name="reach"/> ends in the middle of that street instead; the street across
        /// is lengthened to meet it if it has to be.
        /// </summary>
        private static void JoinEnds(List<StreetLine> lines, float reach)
        {
            foreach (var a in lines)
            {
                for (int end = 0; end < 2; end++)
                {
                    float at = end == 0 ? a.From : a.To;
                    StreetLine best = null;
                    float bestDistance = float.MaxValue;
                    foreach (var b in lines)
                    {
                        if (b == a || b.Axis == a.Axis) continue;
                        if (a.Center < b.From - reach || a.Center > b.To + reach) continue;
                        float d = Math.Abs(b.Center - at);
                        if (d > reach || d >= bestDistance) continue;
                        // Don't cut a street back past its middle.
                        float newFrom = end == 0 ? b.Center : a.From, newTo = end == 1 ? b.Center : a.To;
                        if (newTo - newFrom < Math.Min(a.Length, reach)) continue;
                        best = b;
                        bestDistance = d;
                    }
                    if (best == null) continue;
                    // (Fixed streets' ends move too: only a little, onto the junction, never sideways.)
                    if (end == 0) a.From = best.Center; else a.To = best.Center;
                    if (a.Center < best.From) best.From = a.Center;
                    if (a.Center > best.To) best.To = a.Center;
                }
            }
        }

        /// <summary>
        /// The road pieces for <paramref name="lines"/> (already tidied): a junction piece wherever
        /// streets meet, and lanes (each about <paramref name="width"/> long) along the rest.
        /// </summary>
        public static List<StreetTile> Pave(IList<StreetLine> lines, float width, out List<StreetStretch> stretches)
        {
            var tiles = new List<StreetTile>();
            stretches = new List<StreetStretch>();
            var nodes = new Dictionary<(long, long), (float x, float z, int open)>();
            var cuts = lines.Select(_ => new List<float>()).ToList();

            for (int i = 0; i < lines.Count; i++)
            {
                var a = lines[i];
                if (a.Axis != 0) continue;
                for (int j = 0; j < lines.Count; j++)
                {
                    var b = lines[j];
                    if (b.Axis != 2) continue;
                    float x = b.Center, z = a.Center;
                    if (x < a.From - Eps || x > a.To + Eps || z < b.From - Eps || z > b.To + Eps) continue;
                    int open = 0;
                    if (a.To > x + Eps) open |= PlusX;
                    if (a.From < x - Eps) open |= MinusX;
                    if (b.To > z + Eps) open |= PlusZ;
                    if (b.From < z - Eps) open |= MinusZ;
                    var key = ((long)Math.Round(x * 10f), (long)Math.Round(z * 10f));
                    nodes[key] = nodes.TryGetValue(key, out var n) ? (x, z, n.open | open) : (x, z, open);
                }
            }

            foreach (var n in nodes.Values)
            {
                if (!IsJunction(n.open)) continue;
                int count = Count(n.open);
                var piece = count == 4 ? StreetPiece.Cross : count == 3 ? StreetPiece.T : StreetPiece.Corner;
                tiles.Add(new StreetTile(piece, n.x, n.z, n.open, width, -1));
                for (int i = 0; i < lines.Count; i++)
                {
                    var l = lines[i];
                    float across = l.Axis == 0 ? n.z : n.x, along = l.Axis == 0 ? n.x : n.z;
                    if (Math.Abs(l.Center - across) < Eps && along >= l.From - Eps && along <= l.To + Eps) cuts[i].Add(along);
                }
            }

            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                var marks = cuts[i].Distinct().OrderBy(c => c).ToList();
                var points = new List<(float at, bool junction)> { (l.From, false) };
                points.AddRange(marks.Select(m => (m, true)));
                points.Add((l.To, false));
                for (int p = 0; p + 1 < points.Count; p++)
                {
                    float from = points[p].at + (points[p].junction ? width * 0.5f : 0f);
                    float to = points[p + 1].at - (points[p + 1].junction ? width * 0.5f : 0f);
                    if (to - from < 0.25f) continue;
                    stretches.Add(new StreetStretch(i, l.Axis, l.Center, from, to));
                    int count = Math.Max(1, (int)Math.Round((to - from) / width));
                    float length = (to - from) / count;
                    int open = l.Axis == 0 ? PlusX | MinusX : PlusZ | MinusZ;
                    for (int t = 0; t < count; t++)
                    {
                        float mid = from + length * (t + 0.5f);
                        tiles.Add(l.Axis == 0
                            ? new StreetTile(StreetPiece.Lane, mid, l.Center, open, length, i)
                            : new StreetTile(StreetPiece.Lane, l.Center, mid, open, length, i));
                    }
                }
            }
            return tiles;
        }

        /// <summary>True where a junction piece goes: three or four ways, or a corner (not straight on).</summary>
        public static bool IsJunction(int open)
        {
            int count = Count(open);
            if (count >= 3) return true;
            return count == 2 && open != (PlusX | MinusX) && open != (PlusZ | MinusZ);
        }
    }
}
