using System.Collections.Generic;
using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class ObjectiveChecklistTests
    {
        private static List<ChecklistItem> Build(LevelDefinition level, Dictionary<int, int> flipped) =>
            ObjectiveChecklist.Build(level, h => flipped.TryGetValue(h, out int n) ? n : 0);

        private static string Show(List<ChecklistItem> items) =>
            string.Join(", ", items.Select(i => (i.Done ? "x " : "_ ") + i.Name));

        [Test]
        public void OneLinePerKindInUnlockOrder()
        {
            var level = BuildingCatalog.Stages().First(s => s.Name == "Room to Grow");
            var items = Build(level, new Dictionary<int, int>());
            Assert.AreEqual("_ Duplex, _ 2 Story, _ Gas Station", Show(items));
        }

        [Test]
        public void TicksOffWhatWasFlipped()
        {
            var level = BuildingCatalog.Stages().First(s => s.Name == "Room to Grow");
            var items = Build(level, new Dictionary<int, int> { [11] = 1 });
            Assert.AreEqual("x Duplex, _ 2 Story, _ Gas Station", Show(items));
            items = Build(level, new Dictionary<int, int> { [11] = 1, [12] = 1 });
            Assert.AreEqual("x Duplex, x 2 Story, _ Gas Station", Show(items));
        }

        [Test]
        public void RepeatsAKindForEachFlip()
        {
            var studios = BuildingCatalog.Stages()[0];
            Assert.AreEqual("_ Studio, _ Studio", Show(Build(studios, new Dictionary<int, int>())));
            Assert.AreEqual("x Studio, _ Studio", Show(Build(studios, new Dictionary<int, int> { [5] = 1 })));
            var block = new LevelDefinition("Block", "", new[] { 4 }, 6, 0f);
            Assert.AreEqual(6, Build(block, new Dictionary<int, int> { [4] = 2 }).Count);
            Assert.AreEqual(2, Build(block, new Dictionary<int, int> { [4] = 2 }).Count(i => i.Done));
        }

        [Test]
        public void ExtraFlipsOfOneKindStillCount()
        {
            // Two bars clear "Night Out": the list agrees, the coffee shop line becomes a second bar.
            var level = BuildingCatalog.Stages().First(s => s.Name == "Night Out");
            var items = Build(level, new Dictionary<int, int> { [6] = 2 });
            Assert.AreEqual("x Bar, x Bar", Show(items));
        }

        [Test]
        public void NeverTicksMoreThanTheLevelNeeds()
        {
            var level = BuildingCatalog.Stages().First(s => s.Name == "Room to Grow");
            var items = Build(level, new Dictionary<int, int> { [11] = 5, [12] = 5, [13] = 5 });
            Assert.AreEqual(3, items.Count);
            Assert.IsTrue(items.All(i => i.Done));
        }

        [Test]
        public void FinaleHasNoList()
        {
            Assert.AreEqual(0, Build(new LevelDefinition("End", "", new int[0], 0, 0f), new Dictionary<int, int>()).Count);
            Assert.AreEqual(0, ObjectiveChecklist.Build(null, h => 0).Count);
        }

        [Test]
        public void NamesForEveryHouse()
        {
            Assert.AreEqual("Dollhouse", HouseNames.Of(0));
            Assert.AreEqual("Neighbor's House", HouseNames.Of(4));
            Assert.AreEqual("Studio", HouseNames.Of(5));
            Assert.AreEqual("SkyScraper", HouseNames.Of(23));
        }
    }
}
