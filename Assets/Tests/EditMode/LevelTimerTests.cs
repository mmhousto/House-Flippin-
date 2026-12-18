using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class LevelTimerTests
    {
        [Test]
        public void CountsDown_AndExpiresExactlyOnce()
        {
            var timer = new LevelTimer();
            timer.Start(10f);

            Assert.IsFalse(timer.Tick(4f));
            Assert.AreEqual(6f, timer.Remaining, 0.0001f);
            Assert.IsTrue(timer.Tick(7f), "expires on this tick");
            Assert.IsTrue(timer.IsExpired);
            Assert.AreEqual(0f, timer.Remaining, 0.0001f);
            Assert.AreEqual(10f, timer.Elapsed, 0.0001f, "elapsed is clamped to the limit");
            Assert.IsFalse(timer.Tick(1f), "does not expire twice");
        }

        [Test]
        public void ZeroLimit_IsUntimed()
        {
            var timer = new LevelTimer();
            timer.Start(0f);
            Assert.IsFalse(timer.Tick(1000f));
            Assert.IsFalse(timer.IsExpired);
            Assert.IsTrue(float.IsPositiveInfinity(timer.Remaining));
            Assert.AreEqual(1000f, timer.Elapsed, 0.0001f);
        }

        [Test]
        public void Stopped_DoesNotTick()
        {
            var timer = new LevelTimer();
            timer.Start(5f);
            timer.Stop();
            Assert.IsFalse(timer.Tick(10f));
            Assert.AreEqual(0f, timer.Elapsed);
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void IgnoresBadDeltas(float delta)
        {
            var timer = new LevelTimer();
            timer.Start(5f);
            timer.Tick(delta);
            Assert.AreEqual(0f, timer.Elapsed);
        }

        [TestCase(0f, "0:00")]
        [TestCase(0.2f, "0:01")]
        [TestCase(59.5f, "1:00")]
        [TestCase(65f, "1:05")]
        [TestCase(-3f, "0:00")]
        [TestCase(float.PositiveInfinity, "--:--")]
        public void Format_RoundsUp(float seconds, string expected)
        {
            Assert.AreEqual(expected, LevelTimer.Format(seconds));
        }
    }

    public class StarRatingTests
    {
        [TestCase(10f, 100f, 3)]
        [TestCase(50f, 100f, 3)]
        [TestCase(50.1f, 100f, 2)]
        [TestCase(80f, 100f, 2)]
        [TestCase(99f, 100f, 1)]
        [TestCase(500f, 0f, 3)]
        public void StarsForTime(float elapsed, float limit, int stars)
        {
            Assert.AreEqual(stars, StarRating.Calculate(elapsed, limit));
        }
    }

    public class FlipLogTests
    {
        [Test]
        public void SameObject_CountsOnce()
        {
            var log = new FlipLog();
            Assert.IsTrue(log.Record(4, 100));
            Assert.IsFalse(log.Record(4, 100));
            Assert.AreEqual(1, log.CountFor(4));
            Assert.AreEqual(1, log.TotalFlipped);
        }

        [Test]
        public void SharedHouseNumber_CountsEachObject()
        {
            var log = new FlipLog();
            for (int id = 0; id < 6; id++) log.Record(4, id);
            Assert.AreEqual(6, log.CountFor(4));
        }

        [Test]
        public void CountFor_SeveralHouseNumbers_IgnoresDuplicates()
        {
            var log = new FlipLog();
            log.Record(1, 10);
            log.Record(2, 20);
            log.Record(3, 30);
            Assert.AreEqual(2, log.CountFor(new[] { 1, 2, 2 }));
            Assert.AreEqual(0, log.CountFor((int[])null));
        }
    }
}
