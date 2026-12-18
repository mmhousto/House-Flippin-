using System.Collections.Generic;
using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class BuildingCatalogTests
    {
        [Test]
        public void TiersFormAnUnbrokenChainAfterTheSuburbanHouses()
        {
            var tiers = BuildingCatalog.Tiers;
            Assert.AreEqual(10, tiers.Length, "Studio up to Mansion");
            Assert.AreEqual("Studio", tiers[0].Name);
            Assert.AreEqual("Mansion", tiers[tiers.Length - 1].Name);
            for (int i = 0; i < tiers.Length; i++)
            {
                Assert.AreEqual(5 + i, tiers[i].HouseNumber, tiers[i].Name);
                if (i > 0) Assert.Greater(tiers[i].Mass, tiers[i - 1].Mass, "each building is heavier than the last");
                Assert.Greater(tiers[i].Width, 0f);
                StringAssert.StartsWith("Buildings/", tiers[i].Model);
            }
            Assert.AreEqual(14, BuildingCatalog.HighestHouseNumber);
        }

        [Test]
        public void StagesUseEveryBuildingOnceInOrder()
        {
            var stages = BuildingCatalog.Stages();
            Assert.AreEqual(5, stages.Length);
            var used = stages.SelectMany(s => s.GoalHouseNumbers).ToList();
            CollectionAssert.AreEqual(BuildingCatalog.Tiers.Select(t => t.HouseNumber).ToList(), used);
            foreach (var stage in stages)
            {
                Assert.AreEqual(stage.GoalHouseNumbers.Length, stage.FlipsRequired, stage.Name);
                Assert.IsFalse(stage.IsFinale);
                Assert.Greater(stage.TimeLimitSeconds, 0f);
            }
        }

        [Test]
        public void EveryBuildingCanBeFlippedAtTheLevelItsStageGuarantees()
        {
            // Each cleared stage gives at least one level, so game stage i starts at level i + 1 or more.
            foreach (var tier in BuildingCatalog.Tiers)
            {
                int gameStage = BuildingCatalog.FirstStageIndex + tier.Stage;
                int guaranteed = gameStage + 1;
                float mass = BuildingCatalog.PlayerMassAtLevel(guaranteed, GrowthTuning.Default.MassMultiplier);
                Assert.IsTrue(FlipRules.CanFlip(mass, tier.Mass, true), $"{tier.Name} at Lv {guaranteed}");
            }
        }

        [Test]
        public void CatalogStagesPlayThroughAfterThePrototypeStages()
        {
            var levels = new List<LevelDefinition>(DefaultLevels.Create());
            levels.InsertRange(BuildingCatalog.FirstStageIndex, BuildingCatalog.Stages());
            var session = new GameSession(levels);
            session.Begin(BuildingCatalog.FirstStageIndex);
            int id = 1000;
            foreach (var tier in BuildingCatalog.Tiers)
            {
                Assert.AreEqual(SessionState.Playing, session.State, tier.Name);
                session.RegisterFlip(tier.HouseNumber, id++);
                if (session.State == SessionState.LevelComplete) session.AdvanceLevel();
            }
            Assert.AreEqual(SessionState.Finished, session.State);
        }

        [TestCase(1, 9f)]
        [TestCase(3, 36f)]
        [TestCase(9, 2304f)]
        [TestCase(0, 9f)]
        public void PlayerMassDoublesEachLevel(int level, float expected)
        {
            Assert.AreEqual(expected, BuildingCatalog.PlayerMassAtLevel(level), 0.001f);
        }

        [TestCase(9f, 1)]
        [TestCase(32f, 3)]
        [TestCase(96f, 5)]
        [TestCase(2304f, 9)]
        public void LowestLevelFor(float mass, int expected)
        {
            Assert.AreEqual(expected, BuildingCatalog.LowestLevelFor(mass));
        }

        [Test]
        public void LaunchScaleKeepsTheSuburbanFeelAndNeverWeakens()
        {
            Assert.AreEqual(1f, BuildingCatalog.LaunchScale(BuildingCatalog.ReferenceMass), 0.001f);
            Assert.AreEqual(1f, BuildingCatalog.LaunchScale(3f), "light props are not weakened");
            Assert.AreEqual(1f, BuildingCatalog.LaunchScale(float.NaN));
            Assert.AreEqual(1f, BuildingCatalog.LaunchScale(-5f));

            // Force per kilogram on the first flippable level matches the suburban house at level 3.
            float reference = FlipRules.StartingFlipForce(BuildingCatalog.ReferenceLevel) / BuildingCatalog.ReferenceMass;
            foreach (var tier in BuildingCatalog.Tiers)
            {
                int level = BuildingCatalog.LowestLevelFor(tier.Mass);
                float perKilogram = FlipRules.StartingFlipForce(level) * BuildingCatalog.LaunchScale(tier.Mass) / tier.Mass;
                Assert.AreEqual(reference, perKilogram, reference * 0.001f, tier.Name);
            }
        }
    }
}
