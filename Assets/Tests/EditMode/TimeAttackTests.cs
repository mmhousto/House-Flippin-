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

        [Test]
        public void StagesMoveOnAsTheirGoalsAreFlipped()
        {
            var stages = new[]
            {
                new LevelDefinition("Home", "", new[] { 0 }, 1, 60f),
                new LevelDefinition("Backyard", "", new[] { 1, 2 }, 2, 60f),
                new LevelDefinition("Block", "", new[] { 4 }, 2, 60f),
                new LevelDefinition("Finale", "", new int[0], 0, 0f),
            };
            var run = new TimeAttackRun();
            run.Start(60f);
            Assert.AreEqual(0, run.RegisterHouse(-1, 10, stages), "props never count");
            Assert.AreEqual(0, run.RegisterHouse(1, 11, stages), "a later goal doesn't skip the house");
            Assert.AreEqual(0, run.Stage);

            Assert.AreEqual(1, run.RegisterHouse(0, 12, stages), "the house is cleared; the backyard needs two");
            Assert.AreEqual(1, run.Stage);
            Assert.AreEqual(1, run.RegisterHouse(2, 13, stages));
            Assert.AreEqual(2, run.Stage);

            Assert.AreEqual(0, run.RegisterHouse(4, 20, stages));
            Assert.AreEqual(0, run.RegisterHouse(4, 20, stages), "the same object twice counts once");
            Assert.AreEqual(1, run.RegisterHouse(4, 21, stages));
            Assert.AreEqual(3, run.Stage);
            Assert.AreEqual(0, run.RegisterHouse(4, 22, stages), "the finale is never cleared");

            run.Start(60f);
            Assert.AreEqual(0, run.Stage, "a new run starts in the house");
        }
    }
}