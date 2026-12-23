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
            Assert.AreEqual(19, tiers.Length, "Studio up to the SkyScraper");
            Assert.AreEqual("Studio", tiers[0].Name);
            Assert.AreEqual("SkyScraper", tiers[tiers.Length - 1].Name);
            for (int i = 0; i < tiers.Length; i++)
            {
                Assert.AreEqual(5 + i, tiers[i].HouseNumber, tiers[i].Name);
                if (i > 0) Assert.Greater(tiers[i].Mass, tiers[i - 1].Mass, "each building is heavier than the last");
                Assert.Greater(tiers[i].Width, 0f);
                StringAssert.StartsWith("Buildings/", tiers[i].Model);
            }
            Assert.AreEqual(23, BuildingCatalog.HighestHouseNumber);
            Assert.AreEqual(24, BuildingCatalog.HighestHouseNumber + 1, "24 houses in all, counting the five prototype tiers");
        }

        [Test]
        public void StagesUseEveryBuildingOnceInOrder()
        {
            var stages = BuildingCatalog.Stages();
            Assert.AreEqual(12, stages.Length);
            var used = stages.SelectMany(s => s.GoalHouseNumbers).ToList();
            CollectionAssert.AreEqual(BuildingCatalog.Tiers.Select(t => t.HouseNumber).ToList(), used);
            foreach (var stage in stages)
            {
                Assert.GreaterOrEqual(stage.FlipsRequired, stage.GoalHouseNumbers.Length, stage.Name);
                Assert.IsFalse(stage.IsFinale);
                Assert.Greater(stage.TimeLimitSeconds, 0f);
            }
        }

        [Test]
        public void DistrictsAreKnownAndInOrder()
        {
            int lastDistrict = 0;
            int lastStage = 0;
            foreach (var tier in BuildingCatalog.Tiers)
            {
                int district = System.Array.IndexOf(BuildingCatalog.Districts, tier.District);
                Assert.GreaterOrEqual(district, lastDistrict, tier.Name + " is in a known district, in order");
                Assert.GreaterOrEqual(tier.Stage, lastStage);
                lastDistrict = district;
                lastStage = tier.Stage;
            }
            // A stage never spans two districts.
            foreach (var group in BuildingCatalog.Tiers.GroupBy(t => t.Stage))
                Assert.AreEqual(1, group.Select(t => t.District).Distinct().Count(), "stage " + group.Key);
            Assert.AreEqual(BuildingCatalog.Districts.Length, BuildingCatalog.Tiers.Select(t => t.District).Distinct().Count());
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
                // Flip copies of each building until it isn't wanted any more (a stage may ask for more than one).
                for (int copy = 0; copy < BuildingCatalog.CopiesOf(tier); copy++)
                {
                    if (session.State != SessionState.Playing || System.Array.IndexOf(session.CurrentLevel.GoalHouseNumbers, tier.HouseNumber) < 0) break;
                    session.RegisterFlip(tier.HouseNumber, id++);
                    if (session.State == SessionState.LevelComplete) session.AdvanceLevel();
                }
            }
            Assert.AreEqual(SessionState.Finished, session.State);
        }

        [Test]
        public void StudiosAreTheirOwnLevelBeforeFamilyHomes()
        {
            var stages = BuildingCatalog.Stages();
            Assert.AreEqual("Moving In", stages[0].Name);
            CollectionAssert.AreEqual(new[] { 5 }, stages[0].GoalHouseNumbers, "studios only");
            Assert.AreEqual(2, stages[0].FlipsRequired, "two studios");
            var family = stages.First(s => s.Name == "Moving Up");
            CollectionAssert.AreEqual(new[] { 8 }, family.GoalHouseNumbers, "family homes only");
            Assert.AreEqual(2, family.FlipsRequired);
        }

        [Test]
        public void EverythingGoesSmallestFirst()
        {
            var tiers = BuildingCatalog.Tiers;
            for (int i = 1; i < tiers.Length; i++)
                Assert.GreaterOrEqual(tiers[i].Size, tiers[i - 1].Size, $"{tiers[i].Name} is at least as big as {tiers[i - 1].Name}");

            // Goal and bonus buildings together: a bigger building is never lighter than a smaller one.
            var all = tiers.Select(t => (t.Name, t.Size, t.Mass))
                .Concat(BuildingCatalog.Bonus.Select(b => (b.Name, b.Size, b.Mass)))
                .OrderBy(b => b.Size).ThenBy(b => b.Mass).ToList();
            for (int i = 1; i < all.Count; i++)
                Assert.GreaterOrEqual(all[i].Mass, all[i - 1].Mass, $"{all[i].Name} ({all[i].Size:0} m³) vs {all[i - 1].Name} ({all[i - 1].Size:0} m³)");
        }

        [Test]
        public void TheCottageIsAStudio()
        {
            var cottage = BuildingCatalog.Bonus.First(b => b.Name == "Cottage");
            var studio = BuildingCatalog.Tiers.First(t => t.Name == "Studio");
            Assert.AreEqual(studio.HouseNumber, cottage.CountsAs, "counts toward the studio goal");
            Assert.AreEqual(studio.Mass, cottage.Mass);
            Assert.AreEqual(studio.Size, cottage.Size);
            foreach (var bonus in BuildingCatalog.Bonus.Where(b => b.CountsAs != BonusBuilding.NoGoal))
            {
                var tier = BuildingCatalog.Tiers.First(t => t.HouseNumber == bonus.CountsAs);
                Assert.AreEqual(tier.Mass, bonus.Mass, bonus.Name + " weighs the same as the goal it counts for");
                Assert.AreEqual(tier.District, bonus.District, bonus.Name);
            }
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
    
        [Test]
        public void BonusBuildingsBelongToADistrictAndUseUnusedModels()
        {
            var used = new System.Collections.Generic.HashSet<string>();
            foreach (var tier in BuildingCatalog.Tiers) used.Add(tier.Model);
            foreach (var bonus in BuildingCatalog.Bonus)
            {
                CollectionAssert.Contains(BuildingCatalog.Districts, bonus.District, bonus.Name);
                Assert.IsFalse(used.Contains(bonus.Model), bonus.Name + " uses a stage building's model");
                Assert.Greater(bonus.Mass, 0f, bonus.Name);
                Assert.Greater(bonus.Width, 0f, bonus.Name);
                // Never heavier than the district's heaviest goal, so it's flippable by the end of the district.
                float heaviest = 0f;
                foreach (var tier in BuildingCatalog.Tiers) if (tier.District == bonus.District) heaviest = System.Math.Max(heaviest, tier.Mass);
                Assert.LessOrEqual(bonus.Mass, heaviest, bonus.Name);
            }
            foreach (var district in BuildingCatalog.Districts)
                Assert.IsTrue(System.Array.Exists(BuildingCatalog.Bonus, b => b.District == district), district + " has no bonus buildings");
        }

        [Test]
        public void EveryBuildingIsInTheTownMoreThanOnce()
        {
            foreach (var tier in BuildingCatalog.Tiers)
                Assert.GreaterOrEqual(BuildingCatalog.CopiesOf(tier), 2, tier.Name);
            // A stage never asks for more flips than its buildings have copies.
            foreach (var stage in BuildingCatalog.Stages())
            {
                int copies = 0;
                foreach (var tier in BuildingCatalog.Tiers)
                    if (System.Array.IndexOf(stage.GoalHouseNumbers, tier.HouseNumber) >= 0) copies += BuildingCatalog.CopiesOf(tier);
                Assert.GreaterOrEqual(copies, stage.FlipsRequired, stage.Name);
            }
        }

        [Test]
        public void GrowthSlowsLateSoTheCityStaysBigger()
        {
            var growth = GrowthTuning.Default;
            Assert.AreEqual(1.5f, growth.ScaleMultiplierInto(2), 0.0001f);
            Assert.AreEqual(1.5f, growth.ScaleMultiplierInto(GrowthTuning.LateGrowthLevel - 1), 0.0001f);
            Assert.AreEqual(1.2f, growth.ScaleMultiplierInto(GrowthTuning.LateGrowthLevel), 0.0001f);
            Assert.AreEqual(0.5f, growth.ScaleAtLevel(1, 0.5f), 0.0001f);
            // Player height (1.8 m at scale 1) at the last building's level stays below the SkyScraper's ~62 m.
            float height = 1.8f * growth.ScaleAtLevel(BuildingCatalog.LowestLevelFor(BuildingCatalog.Tiers[BuildingCatalog.Tiers.Length - 1].Mass), 0.5f);
            Assert.Less(height, 50f);
            Assert.Greater(height, 20f);
        }
    }
}
