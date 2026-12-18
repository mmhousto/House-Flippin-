using System.Collections.Generic;
using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class RoadNetworkTests
    {
        private const float Half = 7.5f;     // 9 m road + two 3 m sidewalks
        private const float RoadHalf = 4.5f;

        private static void AssertClear(RoadPlan plan, IEnumerable<Rect2> obstacles)
        {
            foreach (var p in plan.Pieces)
                foreach (var o in obstacles)
                    Assert.IsFalse(p.Rect.Overlaps(o), $"{p} runs through {o}");
        }

        /// <summary>Every street, old and new, reaches every other one.</summary>
        private static void AssertConnected(IList<RoadSeg> streets, RoadPlan plan)
        {
            var all = streets.Concat(plan.Pieces).ToList();
            var reached = new HashSet<RoadSeg> { all[0] };
            var queue = new Queue<RoadSeg>(reached);
            while (queue.Count > 0)
            {
                var s = queue.Dequeue();
                foreach (var t in all)
                    if (!reached.Contains(t) && s.Rect.Inflate(0.25f).Overlaps(t.Rect)) { reached.Add(t); queue.Enqueue(t); }
            }
            Assert.AreEqual(all.Count, reached.Count, "every street is reachable");
            Assert.IsEmpty(plan.Unconnected);
        }

        [Test]
        public void ConnectedStreetsNeedNothing()
        {
            var streets = new List<RoadSeg> { new RoadSeg(0, 0, -50, 50, Half), new RoadSeg(2, 0, -50, 50, Half) };
            var plan = RoadNetwork.Plan(streets, new Rect2[0], RoadHalf);
            Assert.IsEmpty(plan.Pieces);
            Assert.IsEmpty(plan.Junctions, "only new roads get junction patches");
        }

        [Test]
        public void ParallelStreetsGetACrossStreetAroundTheHouses()
        {
            var streets = new List<RoadSeg> { new RoadSeg(0, 0, 0, 100, Half), new RoadSeg(0, 60, 0, 100, Half) };
            // Houses fill the block between them, except a gap at x 70..90.
            var houses = new[] { new Rect2(-5, 10, 70, 50), new Rect2(90, 10, 105, 50) };
            var plan = RoadNetwork.Plan(streets, houses, RoadHalf);
            AssertConnected(streets, plan);
            AssertClear(plan, houses);
            var cross = plan.Pieces.Single(p => p.Axis == 2);
            Assert.That(cross.Center, Is.InRange(70f + Half, 90f - Half));
            Assert.AreEqual(2, plan.Junctions.Count, "a T at each end");
        }

        [Test]
        public void CrossingStreetsMeetAtACorner()
        {
            var streets = new List<RoadSeg> { new RoadSeg(0, 100, 0, 100, Half), new RoadSeg(2, -50, -100, 50, Half) };
            var plan = RoadNetwork.Plan(streets, new Rect2[0], RoadHalf);
            AssertConnected(streets, plan);
            Assert.AreEqual(2, plan.Pieces.Count);
            var stretchX = plan.Pieces.Single(p => p.Axis == 0);
            Assert.AreEqual(-50 - Half, stretchX.From, 1e-4, "reaches the far side of the other street");
            var corner = plan.Junctions.Single();
            // An L: asphalt to the inside of the corner, curbs kept on the outside.
            Assert.AreEqual(-50 - RoadHalf, corner.MinX, 1e-4);
            Assert.AreEqual(100 + RoadHalf, corner.MaxZ, 1e-4);
            Assert.AreEqual(-50 + Half, corner.MaxX, 1e-4);
            Assert.AreEqual(100 - Half, corner.MinZ, 1e-4);
        }

        [Test]
        public void BlockedStreetsAreReported()
        {
            var streets = new List<RoadSeg> { new RoadSeg(0, 0, 0, 50, Half), new RoadSeg(0, 100, 0, 50, Half) };
            var wall = new[] { new Rect2(-1000, 20, 1000, 80) };
            var plan = RoadNetwork.Plan(streets, wall, RoadHalf);
            Assert.IsEmpty(plan.Pieces);
            Assert.AreEqual(1, plan.Unconnected.Count);
        }

        [Test]
        public void NewRoadsStayInBounds()
        {
            var streets = new List<RoadSeg> { new RoadSeg(0, 0, 0, 100, Half), new RoadSeg(0, 60, 0, 100, Half) };
            var block = new[] { new Rect2(0, 10, 100, 50) };
            var ground = new Rect2(-10, -10, 110, 70); // no room around the ends
            var plan = RoadNetwork.Plan(streets, block, RoadHalf, bounds: ground);
            Assert.IsEmpty(plan.Pieces);
            Assert.AreEqual(1, plan.Unconnected.Count);
        }

        /// <summary>The town as built in GameScene (street ends and building footprints measured from the scene).</summary>
        [Test]
        public void TheTownAsBuiltConnects()
        {
            var streets = new List<RoadSeg>
            {
                new RoadSeg(0, -57.8f, -41f, 72f, Half),     // neighborhood street 1
                new RoadSeg(0, 12.5f, -41f, 72f, Half),      // neighborhood street 2
                new RoadSeg(0, 68.2f, -80f, 104f, Half),     // Uptown
                new RoadSeg(0, -131.8f, -46f, 70f, Half),    // Downtown
                new RoadSeg(2, -168.8f, -102f, 55f, Half),   // City Center
            };
            Rect2 Box(float x, float z, float w, float d) => new Rect2(x - w / 2, z - d / 2, x + w / 2, z + d / 2);
            var obstacles = new[]
            {
                Box(15, -22, 70, 44),                                                       // neighborhood houses and yards
                Box(-37.5f, 51, 14, 12), Box(-9.5f, 51, 14, 12), Box(11.5f, 52.7f, 12, 12), Box(51.5f, 44.8f, 44, 14), // Uptown shops, Mansion
                Box(-54.5f, 92, 12, 12), Box(-33.5f, 94, 14, 14), Box(-6.5f, 95, 16, 16), Box(22.5f, 97, 16, 16),
                Box(48.5f, 95, 18, 18), Box(77.5f, 97.6f, 22, 22),                          // Uptown homes
                Box(-12.1f, -107.3f, 28, 14), Box(28.9f, -99.5f, 28, 28),                   // Downtown near row
                Box(-11.1f, -167.1f, 26, 14), Box(8.9f, -157.4f, 10, 10), Box(31.9f, -162.3f, 14, 14),
                Box(-143, 10.2f, 14, 34), Box(-120.4f, -58.8f, 46, 60),                     // City Center near row
                Box(-199.3f, -44.8f, 14, 22), Box(-198.2f, -16.8f, 14, 22),
            };
            var plan = RoadNetwork.Plan(streets, obstacles, RoadHalf);
            AssertConnected(streets, plan);
            AssertClear(plan, obstacles);
            Assert.Less(plan.Pieces.Sum(p => p.Length), 400f, "no huge detours");
            TestContext.WriteLine(string.Join("\n", plan.Pieces));
        }
    }
}
