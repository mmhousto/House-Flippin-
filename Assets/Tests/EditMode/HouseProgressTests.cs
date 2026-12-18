using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class HouseProgressTests
    {
        [Test]
        public void FirstHouse_IsAlwaysUnlocked()
        {
            Assert.IsTrue(HouseProgress.IsUnlocked(0, new bool[6]));
            Assert.IsTrue(HouseProgress.IsUnlocked(0, null));
        }

        [Test]
        public void House_IsLocked_UntilPreviousHouseIsFlipped()
        {
            var flipped = new bool[6];
            Assert.IsFalse(HouseProgress.IsUnlocked(1, flipped));

            flipped[0] = true;
            Assert.IsTrue(HouseProgress.IsUnlocked(1, flipped));
            Assert.IsFalse(HouseProgress.IsUnlocked(2, flipped));
        }

        [TestCase(-1)]
        [TestCase(7)]
        [TestCase(100)]
        public void OutOfRangeHouse_IsLocked(int houseNumber)
        {
            var flipped = new[] { true, true, true, true, true, true };
            Assert.IsFalse(HouseProgress.IsUnlocked(houseNumber, flipped));
        }

        [Test]
        public void HouseAfterLast_IsUnlocked_WhenLastIsFlipped()
        {
            // Lets a designer add one more house number without crashing.
            var flipped = new[] { true, true };
            Assert.IsTrue(HouseProgress.IsUnlocked(2, flipped));
        }

        [Test]
        public void NullProgress_LocksEverythingButFirstHouse()
        {
            Assert.IsFalse(HouseProgress.IsUnlocked(1, null));
        }

        [Test]
        public void MarkFlipped_ReturnsTrueOnlyOnFirstFlip()
        {
            var flipped = new bool[3];
            Assert.IsTrue(HouseProgress.MarkFlipped(1, flipped));
            Assert.IsFalse(HouseProgress.MarkFlipped(1, flipped));
            Assert.IsTrue(flipped[1]);
        }

        [TestCase(-1)]
        [TestCase(3)]
        public void MarkFlipped_IgnoresOutOfRange(int houseNumber)
        {
            var flipped = new bool[3];
            Assert.IsFalse(HouseProgress.MarkFlipped(houseNumber, flipped));
            Assert.AreEqual(0, HouseProgress.FlippedCount(flipped));
        }

        [Test]
        public void MarkFlipped_HandlesNull()
        {
            Assert.IsFalse(HouseProgress.MarkFlipped(0, null));
        }

        [Test]
        public void AllFlipped_IsTrueOnlyWhenEveryHouseIsFlipped()
        {
            var flipped = new bool[3];
            Assert.IsFalse(HouseProgress.AllFlipped(flipped));
            flipped[0] = flipped[1] = true;
            Assert.IsFalse(HouseProgress.AllFlipped(flipped));
            flipped[2] = true;
            Assert.IsTrue(HouseProgress.AllFlipped(flipped));
        }

        [Test]
        public void AllFlipped_IsFalseForEmptyOrNull()
        {
            Assert.IsFalse(HouseProgress.AllFlipped(new bool[0]));
            Assert.IsFalse(HouseProgress.AllFlipped(null));
        }

        [Test]
        public void PlayingThroughInOrder_UnlocksEachHouse()
        {
            var flipped = new bool[6];
            for (int house = 0; house < flipped.Length; house++)
            {
                Assert.IsTrue(HouseProgress.IsUnlocked(house, flipped), "house " + house);
                if (house + 1 < flipped.Length)
                    Assert.IsFalse(HouseProgress.IsUnlocked(house + 1, flipped), "house " + (house + 1));
                HouseProgress.MarkFlipped(house, flipped);
            }
            Assert.IsTrue(HouseProgress.AllFlipped(flipped));
        }
    }
}
