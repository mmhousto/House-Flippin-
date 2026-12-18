using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class GrowthStatsTests
    {
        private static GrowthStats Start()
        {
            return new GrowthStats(scale: 1f, mass: 1f, flipForce: 500f, flipRadius: 5f,
                moveSpeed: 2f, sprintSpeed: 5.335f, jumpHeight: 1.2f);
        }

        [Test]
        public void Grow_MatchesPrototypeValues()
        {
            var grown = Start().Grow(GrowthTuning.Default);

            Assert.AreEqual(1.5f, grown.Scale, 0.0001f);
            Assert.AreEqual(2f, grown.Mass, 0.0001f);
            Assert.AreEqual(1000f, grown.FlipForce, 0.0001f);
            Assert.AreEqual(10f, grown.FlipRadius, 0.0001f);
            Assert.AreEqual(3f, grown.MoveSpeed, 0.0001f);
            Assert.AreEqual(7.835f, grown.SprintSpeed, 0.0001f);
            Assert.AreEqual(1.7f, grown.JumpHeight, 0.0001f);
        }

        [Test]
        public void Grow_IsCumulative()
        {
            var stats = Start();
            for (int i = 0; i < 3; i++) stats = stats.Grow(GrowthTuning.Default);

            Assert.AreEqual(3.375f, stats.Scale, 0.0001f);
            Assert.AreEqual(8f, stats.Mass, 0.0001f);
            Assert.AreEqual(2000f, stats.FlipForce, 0.0001f);
        }

        [Test]
        public void Grow_DoesNotChangeOriginal()
        {
            var start = Start();
            start.Grow(GrowthTuning.Default);
            Assert.AreEqual(1f, start.Scale);
        }

        [Test]
        public void MassDoubling_LetsPlayerFlipTheNextTier()
        {
            // A house twice the player's starting mass becomes flippable after one growth.
            var stats = Start();
            Assert.IsFalse(FlipRules.CanFlip(stats.Mass, 2f, unlocked: true));
            stats = stats.Grow(GrowthTuning.Default);
            Assert.IsTrue(FlipRules.CanFlip(stats.Mass, 2f, unlocked: true));
        }
    }
}
