using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class FlipRulesTests
    {
        [Test]
        public void CanFlip_WhenUnlockedAndNotHeavierThanPlayer()
        {
            Assert.IsTrue(FlipRules.CanFlip(playerMass: 10f, objectMass: 10f, unlocked: true));
            Assert.IsTrue(FlipRules.CanFlip(playerMass: 10f, objectMass: 1f, unlocked: true));
        }

        [Test]
        public void CannotFlip_WhenObjectIsHeavier()
        {
            Assert.IsFalse(FlipRules.CanFlip(playerMass: 10f, objectMass: 10.01f, unlocked: true));
        }

        [Test]
        public void CannotFlip_WhenLocked()
        {
            Assert.IsFalse(FlipRules.CanFlip(playerMass: 100f, objectMass: 1f, unlocked: false));
        }

        [TestCase(1, 500f, 5f)]
        [TestCase(3, 1500f, 15f)]
        public void StartingForceAndRadius_ScaleWithLevel(int level, float force, float radius)
        {
            Assert.AreEqual(force, FlipRules.StartingFlipForce(level), 0.0001f);
            Assert.AreEqual(radius, FlipRules.StartingFlipRadius(level), 0.0001f);
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void StartingForceAndRadius_TreatBadLevelsAsLevelOne(int level)
        {
            Assert.AreEqual(500f, FlipRules.StartingFlipForce(level), 0.0001f);
            Assert.AreEqual(5f, FlipRules.StartingFlipRadius(level), 0.0001f);
        }
    }
}
