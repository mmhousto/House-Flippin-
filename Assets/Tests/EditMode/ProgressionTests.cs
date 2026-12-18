using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class PlayerProgressionTests
    {
        private static PlayerProgression Make() => new PlayerProgression(new LevelCurve(100, 2f, 5));

        [Test]
        public void Curve_DoublesEachLevel()
        {
            var curve = new LevelCurve(100, 2f, 10);
            Assert.AreEqual(100, curve.XpToNext(1));
            Assert.AreEqual(200, curve.XpToNext(2));
            Assert.AreEqual(800, curve.XpToNext(4));
            Assert.AreEqual(100, curve.XpToNext(0), "bad levels count as level 1");
        }

        [Test]
        public void Curve_NeverOverflows()
        {
            Assert.Greater(LevelCurve.Default.XpToNext(500), 0);
        }

        [Test]
        public void StartsAtLevelOne_Empty()
        {
            var p = Make();
            Assert.AreEqual(1, p.Level);
            Assert.AreEqual(0, p.Xp);
            Assert.AreEqual(0f, p.Fill);
        }

        [Test]
        public void AddXp_FillsBar_ThenLevelsUp_CarryingTheRest()
        {
            var p = Make();
            Assert.AreEqual(0, p.AddXp(60));
            Assert.AreEqual(0.6f, p.Fill, 0.0001f);
            Assert.AreEqual(1, p.AddXp(50));
            Assert.AreEqual(2, p.Level);
            Assert.AreEqual(10, p.Xp);
            Assert.AreEqual(110, p.TotalXp);
        }

        [Test]
        public void BigXp_CanGiveSeveralLevels()
        {
            var p = Make();
            Assert.AreEqual(2, p.AddXp(100 + 200 + 5));
            Assert.AreEqual(3, p.Level);
            Assert.AreEqual(5, p.Xp);
        }

        [Test]
        public void IgnoresZeroAndNegative()
        {
            var p = Make();
            Assert.AreEqual(0, p.AddXp(0));
            Assert.AreEqual(0, p.AddXp(-50));
            Assert.AreEqual(0, p.TotalXp);
        }

        [Test]
        public void StopsAtMaxLevel_ButKeepsCountingTotal()
        {
            var p = Make();
            p.AddXp(1000000);
            Assert.AreEqual(5, p.Level);
            Assert.IsTrue(p.IsMaxLevel);
            Assert.AreEqual(1f, p.Fill);
            Assert.AreEqual(0, p.AddXp(10));
            Assert.AreEqual(1000010, p.TotalXp);
        }

        [Test]
        public void FillToNextLevel_LevelsUpExactlyOnce()
        {
            var p = Make();
            p.AddXp(30);
            Assert.AreEqual(70, p.FillToNextLevel());
            Assert.AreEqual(2, p.Level);
            Assert.AreEqual(0, p.Xp);
        }
    }

    public class FlipScoringTests
    {
        [Test]
        public void FirstFlip_IsTenXpPerMass()
        {
            Assert.AreEqual(320, FlipScoring.XpForFlip(32f, 0, 1f));
        }

        [Test]
        public void RepeatFlips_AreWorthHalfEachTime()
        {
            Assert.AreEqual(160, FlipScoring.XpForFlip(32f, 1, 1f));
            Assert.AreEqual(80, FlipScoring.XpForFlip(32f, 2, 1f));
        }

        [Test]
        public void AlwaysAtLeastOne()
        {
            Assert.AreEqual(1, FlipScoring.XpForFlip(0.01f, 0, 1f));
            Assert.AreEqual(1, FlipScoring.XpForFlip(32f, 1000, 1f));
            Assert.AreEqual(1, FlipScoring.XpForFlip(float.NaN, 0, float.NaN));
        }

        [Test]
        public void Combo_Multiplies()
        {
            Assert.AreEqual(40, FlipScoring.XpForFlip(2f, 0, 2f));
            Assert.AreEqual(20, FlipScoring.XpForFlip(2f, 0, 0.5f), "multipliers below 1 are ignored");
        }

        [Test]
        public void TimeBonus()
        {
            Assert.AreEqual(150, FlipScoring.TimeBonus(30f));
            Assert.AreEqual(0, FlipScoring.TimeBonus(-1f));
            Assert.AreEqual(0, FlipScoring.TimeBonus(float.PositiveInfinity));
        }

        [TestCase(9f, 1, 4f, 1)]
        [TestCase(9f, 1, 9f, 1)]
        [TestCase(9f, 1, 18f, 2)]
        [TestCase(9f, 1, 19f, 3)]
        [TestCase(9f, 2, 32f, 4)]
        public void LevelNeeded(float playerMass, int level, float objectMass, int expected)
        {
            Assert.AreEqual(expected, FlipScoring.LevelNeeded(playerMass, level, objectMass, 2f));
        }

        [Test]
        public void LevelNeeded_NoGrowthMeansNever()
        {
            Assert.AreEqual(int.MaxValue, FlipScoring.LevelNeeded(1f, 1, 2f, 1f));
        }
    }

    public class ComboTrackerTests
    {
        [Test]
        public void ChainsWithinWindow_AndCaps()
        {
            var combo = new ComboTracker(4f);
            Assert.AreEqual(1f, combo.Register(0f));
            Assert.AreEqual(1.5f, combo.Register(3f));
            Assert.AreEqual(2f, combo.Register(6f));
            combo.Register(7f);
            combo.Register(8f);
            Assert.AreEqual(3f, combo.Register(9f));
            Assert.AreEqual(6, combo.Count);
        }

        [Test]
        public void BreaksAfterWindow()
        {
            var combo = new ComboTracker(4f);
            combo.Register(0f);
            combo.Register(1f);
            Assert.AreEqual(1f, combo.Register(5.5f));
            Assert.AreEqual(1, combo.Count);
        }

        [Test]
        public void Reset_ClearsChain()
        {
            var combo = new ComboTracker(4f);
            combo.Register(0f);
            combo.Register(1f);
            combo.Reset();
            Assert.AreEqual(0, combo.Count);
            Assert.AreEqual(1f, combo.Register(1.5f));
        }
    }

    public class FlipCooldownTests
    {
        [Test]
        public void BlocksUntilCooldownEnds()
        {
            var cooldown = new FlipCooldown(3f);
            Assert.IsTrue(cooldown.IsReady(0f));
            Assert.IsTrue(cooldown.TryUse(10f));
            Assert.IsFalse(cooldown.TryUse(10.1f), "spamming is blocked");
            Assert.IsFalse(cooldown.TryUse(12.9f));
            Assert.AreEqual(1f, cooldown.Remaining(12f), 0.0001f);
            Assert.IsTrue(cooldown.TryUse(13f), "can flip the same object again later");
        }

        [Test]
        public void FailedTry_DoesNotExtendCooldown()
        {
            var cooldown = new FlipCooldown(3f);
            cooldown.TryUse(0f);
            cooldown.TryUse(2f);
            Assert.IsTrue(cooldown.IsReady(3f));
        }

        [Test]
        public void ZeroSeconds_NeverBlocks()
        {
            var cooldown = new FlipCooldown(0f);
            Assert.IsTrue(cooldown.TryUse(1f));
            Assert.IsTrue(cooldown.TryUse(1f));
        }
    }
}
