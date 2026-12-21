using System.Collections.Generic;
using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class StreetPavingTests
    {
        private const float Width = 15f;
        private const float Reach = 22f;

        private static List<StreetTile> Pave(params StreetLine[] lines) =>
            StreetPaving.Pave(StreetPaving.Tidy(lines, Width, Reach), Width, out _);

        private static StreetTile[] Junctions(List<StreetTile> tiles) => tiles.Where(t => t.Piece != StreetPiece.Lane).ToArray();

        [Test]
        public void TwoStreetsCrossingMakeACrossroads()
        {
            var tiles = Pave(new StreetLine(0, 0f, -100f, 100f, 3), new StreetLine(2, 0f, -100f, 100f, 3));
            var j = Junctions(tiles);
            Assert.AreEqual(1, j.Length);
            Assert.AreEqual(StreetPiece.Cross, j[0].Piece);
            Assert.AreEqual(15, j[0].Open);
            // Lanes stop at the crossroads' edge and fill the rest exactly.
            float laneLength = tiles.Where(t => t.Piece == StreetPiece.Lane).Sum(t => t.Length);
            Assert.AreEqual(400f - 2f * Width, laneLength, 0.01f);
            Assert.IsFalse(tiles.Any(t => t.Piece == StreetPiece.Lane && System.Math.Abs(t.X) < Width * 0.5f && System.Math.Abs(t.Z) < Width * 0.5f));
        }

        [Test]
        public void AStreetEndingOnAnotherMakesAT()
        {
            var tiles = Pave(new StreetLine(0, 0f, -100f, 100f, 3), new StreetLine(2, 20f, 0f, 100f, 3));
            var j = Junctions(tiles).Single();
            Assert.AreEqual(StreetPiece.T, j.Piece);
            Assert.AreEqual(StreetPaving.PlusX | StreetPaving.MinusX | StreetPaving.PlusZ, j.Open);
        }

        [Test]
        public void TwoStreetsEndingTogetherMakeACorner()
        {
            var tiles = Pave(new StreetLine(0, 0f, 0f, 100f, 3), new StreetLine(2, 0f, 0f, 100f, 3));
            var j = Junctions(tiles).Single();
            Assert.AreEqual(StreetPiece.Corner, j.Piece);
            Assert.AreEqual(StreetPaving.PlusX | StreetPaving.PlusZ, j.Open);
        }

        [Test]
        public void AnEndJustShortOfAStreetRunsOnToMeetIt()
        {
            // Stops 17 m short of the street across it: it should end in that street's middle, as a T.
            var lines = StreetPaving.Tidy(new[] { new StreetLine(0, 0f, -100f, 100f, 3), new StreetLine(2, 30f, 17f, 120f, 0) }, Width, Reach);
            var side = lines.Single(l => l.Axis == 2);
            Assert.AreEqual(0f, side.From, 0.01f);
            Assert.AreEqual(StreetPiece.T, Junctions(StreetPaving.Pave(lines, Width, out _)).Single().Piece);
        }

        [Test]
        public void AnEndPokingPastAStreetIsCutBack()
        {
            var lines = StreetPaving.Tidy(new[] { new StreetLine(0, 0f, -100f, 100f, 3), new StreetLine(2, 30f, -8f, 120f, 0) }, Width, Reach);
            Assert.AreEqual(0f, lines.Single(l => l.Axis == 2).From, 0.01f);
        }

        [Test]
        public void AnEndPastTheEndOfAStreetMakesACornerAndLengthensIt()
        {
            // The side street is 10 m beyond the main street's end: the main street runs on to meet it.
            var lines = StreetPaving.Tidy(new[] { new StreetLine(0, 0f, 0f, 100f, 3), new StreetLine(2, 110f, 5f, 120f, 0) }, Width, Reach);
            var main = lines.Single(l => l.Axis == 0);
            Assert.AreEqual(110f, main.To, 0.01f);
            Assert.AreEqual(StreetPiece.Corner, Junctions(StreetPaving.Pave(lines, Width, out _)).Single().Piece);
        }

        [Test]
        public void PiecesOfTheSameStreetJoinUp()
        {
            var lines = StreetPaving.Tidy(new[] { new StreetLine(0, 0f, 0f, 100f, 3), new StreetLine(0, 1f, 108f, 200f, 0) }, Width, Reach);
            Assert.AreEqual(1, lines.Count);
            Assert.AreEqual(0f, lines[0].Center);
            Assert.AreEqual(200f, lines[0].To);
        }

        [Test]
        public void AStreetRightBesideAnotherGivesWay()
        {
            // 22 m apart, alongside for 100 m: the lower-ranked one loses that stretch (and room for junctions).
            var lines = StreetPaving.Tidy(new[] { new StreetLine(0, 0f, 0f, 100f, 3), new StreetLine(0, 22f, -200f, 300f, 0) }, Width, Reach);
            var fixedOne = lines.Single(l => l.Center == 0f && l.Axis == 0);
            Assert.AreEqual(100f, fixedOne.Length, 0.01f);
            foreach (var l in lines.Where(l => l != fixedOne))
                Assert.IsTrue(l.To <= -Width + 0.01f || l.From >= 100f + Width - 0.01f, $"{l} still runs beside the street");
        }

        [Test]
        public void AStreetOnTopOfAnotherBecomesPartOfIt()
        {
            // 7 m off a fixed street and overlapping it: it's moved onto it, so the two are one street (still joined up).
            var lines = StreetPaving.Tidy(new[] { new StreetLine(0, 0f, 0f, 100f, 3), new StreetLine(0, 7f, -80f, 40f, 0), new StreetLine(2, -80f, -50f, 50f, 3) }, Width, Reach);
            Assert.AreEqual(2, lines.Count);
            var main = lines.Single(l => l.Axis == 0);
            Assert.AreEqual(0f, main.Center);
            Assert.AreEqual(-80f, main.From, 0.01f);
            Assert.AreEqual(1, StreetPaving.Networks(lines));
        }

        [Test]
        public void AShortStreetJoiningTwoOthersStays()
        {
            // Two parallel streets 12 m apart edge to edge joined by a short street: it stays.
            var lines = StreetPaving.Tidy(new[] { new StreetLine(0, 0f, 0f, 100f, 3), new StreetLine(0, 40f, 0f, 100f, 3), new StreetLine(2, 50f, 0f, 40f, 0) }, Width, Reach);
            Assert.AreEqual(3, lines.Count);
            Assert.AreEqual(1, StreetPaving.Networks(lines));
        }

        [Test]
        public void TwoFixedStreetsAreNeverMoved()
        {
            var lines = StreetPaving.Tidy(new[] { new StreetLine(0, 0f, 0f, 100f, 3), new StreetLine(0, 12f, 0f, 100f, 3) }, Width, Reach);
            Assert.AreEqual(2, lines.Count);
        }

        [Test]
        public void OffsetTsFromOppositeSidesLineUp()
        {
            // Two side streets meet the main street from either side, 10 m apart: the lower one moves to make a crossroads.
            var tiles = Pave(new StreetLine(0, 0f, -100f, 100f, 3), new StreetLine(2, 0f, 0f, 80f, 3), new StreetLine(2, 10f, -80f, 0f, 0));
            var j = Junctions(tiles);
            Assert.AreEqual(1, j.Length);
            Assert.AreEqual(StreetPiece.Cross, j[0].Piece);
        }

        [Test]
        public void JunctionPiecesNeverOverlapLanes()
        {
            var tiles = Pave(
                new StreetLine(0, 0f, -100f, 100f, 3), new StreetLine(0, 60f, -100f, 100f, 3),
                new StreetLine(2, -100f, 0f, 60f, 2), new StreetLine(2, 0f, -40f, 100f, 2), new StreetLine(2, 100f, 0f, 60f, 2));
            foreach (var j in Junctions(tiles))
                foreach (var l in tiles.Where(t => t.Piece == StreetPiece.Lane))
                {
                    bool alongX = (l.Open & StreetPaving.PlusX) != 0;
                    float hx = alongX ? l.Length * 0.5f : Width * 0.5f, hz = alongX ? Width * 0.5f : l.Length * 0.5f;
                    bool overlap = System.Math.Abs(l.X - j.X) < hx + Width * 0.5f - 0.01f && System.Math.Abs(l.Z - j.Z) < hz + Width * 0.5f - 0.01f;
                    Assert.IsFalse(overlap, $"lane at {l.X},{l.Z} overlaps the junction at {j.X},{j.Z}");
                }
            Assert.AreEqual(6, Junctions(tiles).Length);
        }

        [Test]
        public void LooseEndsAreCutBackAndLoneStreetsGo()
        {
            var lines = StreetPaving.Tidy(new[]
            {
                new StreetLine(0, 0f, -100f, 100f, 3),
                new StreetLine(0, 60f, -100f, 100f, 3),
                new StreetLine(2, 50f, -40f, 90f, 0),    // crosses both, with 40 m and 30 m loose ends
                new StreetLine(2, -60f, 200f, 300f, 0),  // meets nothing
            }, Width, Reach);
            Assert.AreEqual(3, lines.Count);
            var side = lines.Single(l => l.Axis == 2);
            Assert.AreEqual(0f, side.From, 0.01f);
            Assert.AreEqual(60f, side.To, 0.01f);
        }

        [Test]
        public void TurningTheSidesGoesClockwise()
        {
            Assert.AreEqual(StreetPaving.PlusX, StreetPaving.Turn(StreetPaving.PlusZ, 1));
            Assert.AreEqual(StreetPaving.PlusZ, StreetPaving.Turn(StreetPaving.MinusX, 1));
            Assert.AreEqual(StreetPaving.MinusZ | StreetPaving.MinusX, StreetPaving.Turn(StreetPaving.PlusZ | StreetPaving.PlusX, 2));
        }
    }
}
