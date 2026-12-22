using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class ObjectivePointerTests
    {
        private static LevelDefinition Goal(params int[] houses) => new LevelDefinition("L", "Flip", houses, 1, 60f);

        [Test]
        public void ShowsFromLevelFiveOn()
        {
            var goal = Goal(5, 6);
            Assert.IsFalse(ObjectivePointer.ShowsAt(0, ObjectivePointer.DefaultFromStage, goal), "level 1");
            Assert.IsFalse(ObjectivePointer.ShowsAt(3, ObjectivePointer.DefaultFromStage, goal), "level 4");
            Assert.IsTrue(ObjectivePointer.ShowsAt(4, ObjectivePointer.DefaultFromStage, goal), "level 5");
            Assert.IsTrue(ObjectivePointer.ShowsAt(10, ObjectivePointer.DefaultFromStage, goal));
        }

        [Test]
        public void HiddenWhenNothingToFlip()
        {
            Assert.IsFalse(ObjectivePointer.ShowsAt(6, 4, null), "no level");
            Assert.IsFalse(ObjectivePointer.ShowsAt(6, 4, new LevelDefinition("End", "", new int[0], 0, 0f)), "finale");
            Assert.IsFalse(ObjectivePointer.ShowsAt(-1, 4, Goal(5)), "not playing");
        }

        [Test]
        public void GoalsAreTheLevelsHouseNumbers()
        {
            var goal = Goal(5, 6);
            Assert.IsTrue(ObjectivePointer.IsGoal(goal, 6));
            Assert.IsFalse(ObjectivePointer.IsGoal(goal, 4));
            Assert.IsFalse(ObjectivePointer.IsGoal(null, 5));
        }

        [Test]
        public void PicksTheNearest()
        {
            var xs = new[] { 100f, 10f, -30f };
            var zs = new[] { 0f, 5f, 0f };
            Assert.AreEqual(1, ObjectivePointer.Nearest(0f, 0f, xs, zs));
            Assert.AreEqual(2, ObjectivePointer.Nearest(-40f, 0f, xs, zs));
            Assert.AreEqual(-1, ObjectivePointer.Nearest(0f, 0f, new float[0], new float[0]));
        }

        [Test]
        public void HeadingIsCompassStyle()
        {
            Assert.AreEqual(0f, ObjectivePointer.Heading(0f, 0f, 0f, 10f), 0.01f);
            Assert.AreEqual(90f, ObjectivePointer.Heading(0f, 0f, 10f, 0f), 0.01f);
            Assert.AreEqual(180f, System.Math.Abs(ObjectivePointer.Heading(0f, 0f, 0f, -10f)), 0.01f);
        }
    }
}
