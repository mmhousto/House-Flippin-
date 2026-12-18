using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class TimeAttackTests
    {
        [Test]
        public void ScoresFlipsOnlyWhileTheClockRuns()
        {
            var run = new TimeAttackRun();
            run.AddFlip(50);
            Assert.AreEqual(0, run.Score, "not started");

            run.Start(10f);
            run.AddFlip(50);
            run.AddFlip(-5);
            Assert.AreEqual(50, run.Score);
            Assert.AreEqual(2, run.Flips);

            Assert.IsFalse(run.Tick(9f));
            Assert.IsTrue(run.Tick(2f), "ends on this tick");
            Assert.IsTrue(run.IsOver);
            Assert.IsFalse(run.Tick(1f), "only once");
            run.AddFlip(100);
            Assert.AreEqual(50, run.Score, "no points after the buzzer");
        }

        [Test]
        public void BadLengthsUseTheDefault()
        {
            var run = new TimeAttackRun();
            run.Start(float.NaN);
            Assert.AreEqual(TimeAttackRun.DefaultSeconds, run.Timer.TimeLimit);
            run.Start(-1f);
            Assert.AreEqual(TimeAttackRun.DefaultSeconds, run.Timer.TimeLimit);
        }

        [Test]
        public void BestScoreIsKeptAndSaved()
        {
            var save = new SaveData { BestTimeAttack = 100 };
            var run = new TimeAttackRun();
            run.Start();
            run.AddFlip(80);
            Assert.IsFalse(run.RecordBest(save));
            run.AddFlip(80);
            Assert.IsTrue(run.RecordBest(save));
            Assert.AreEqual(160, save.BestTimeAttack);

            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(save), out var back));
            Assert.AreEqual(160, back.BestTimeAttack);
            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(new SaveData()).Replace("\"bestTimeAttack\":0", "\"bestTimeAttack\":-9"), out var edited));
            Assert.AreEqual(0, edited.BestTimeAttack, "clamped");
        }
    }
}
