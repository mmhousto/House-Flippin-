using System;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class GameSessionTests
    {
        private static LevelDefinition[] TwoLevelsAndFinale()
        {
            return new[]
            {
                new LevelDefinition("One", "Flip house 0", new[] { 0 }, 1, 60f),
                new LevelDefinition("Two", "Flip three of house 1", new[] { 1 }, 3, 100f),
                new LevelDefinition("End", "", new int[0], 0, 0f),
            };
        }

        [Test]
        public void Begin_StartsFirstLevelAndTimer()
        {
            var session = new GameSession(TwoLevelsAndFinale());
            Assert.AreEqual(SessionState.NotStarted, session.State);
            session.Begin();
            Assert.AreEqual(SessionState.Playing, session.State);
            Assert.AreEqual(0, session.LevelIndex);
            Assert.IsTrue(session.Timer.IsRunning);
            Assert.AreEqual(60f, session.Timer.TimeLimit);
        }

        [Test]
        public void FlippingGoal_CompletesLevel_WithTimeLeft()
        {
            var session = new GameSession(TwoLevelsAndFinale());
            session.Begin();
            session.Tick(20f);
            session.RegisterFlip(0, 1);

            Assert.AreEqual(SessionState.LevelComplete, session.State);
            Assert.AreEqual(20f, session.LastResult.Seconds, 0.0001f);
            Assert.AreEqual(40f, session.LastResult.SecondsLeft, 0.0001f);
            Assert.IsFalse(session.Timer.IsRunning);
        }

        [Test]
        public void NonGoalFlips_DoNotComplete()
        {
            var session = new GameSession(TwoLevelsAndFinale());
            session.Begin();
            session.RegisterFlip(5, 1);
            Assert.AreEqual(SessionState.Playing, session.State);
            Assert.AreEqual(0, session.Progress);
        }

        [Test]
        public void Progress_CountsDistinctObjects()
        {
            var session = new GameSession(TwoLevelsAndFinale());
            session.Begin();
            session.RegisterFlip(0, 1);
            session.AdvanceLevel();

            session.RegisterFlip(1, 10);
            session.RegisterFlip(1, 10);
            Assert.AreEqual(1, session.Progress);
            session.RegisterFlip(1, 11);
            Assert.AreEqual(2, session.Progress);
            Assert.AreEqual(SessionState.Playing, session.State);
            session.RegisterFlip(1, 12);
            Assert.AreEqual(SessionState.LevelComplete, session.State);
        }

        [Test]
        public void FlipsMadeEarly_CountTowardsLaterLevel()
        {
            var session = new GameSession(TwoLevelsAndFinale());
            session.Begin();
            session.RegisterFlip(1, 10);
            session.RegisterFlip(1, 11);
            session.RegisterFlip(1, 12);
            session.RegisterFlip(0, 1);
            Assert.AreEqual(SessionState.LevelComplete, session.State);

            session.AdvanceLevel();
            Assert.AreEqual(1, session.LevelIndex);
            Assert.AreEqual(SessionState.LevelComplete, session.State, "already done on arrival");
            Assert.AreEqual(100f, session.LastResult.SecondsLeft, 0.0001f);
        }

        [Test]
        public void RunningOutOfTime_ThenRetry_KeepsFlips()
        {
            var session = new GameSession(TwoLevelsAndFinale());
            session.Begin();
            session.AdvanceLevel(); // not complete: ignored
            Assert.AreEqual(0, session.LevelIndex);

            session.Tick(61f);
            Assert.AreEqual(SessionState.TimeUp, session.State);
            session.RegisterFlip(0, 1);
            Assert.AreEqual(SessionState.TimeUp, session.State, "no completing after time is up");

            Assert.IsTrue(session.RetryLevel());
            Assert.AreEqual(SessionState.LevelComplete, session.State, "the flip made while timed out still counts");
            Assert.AreEqual(0f, session.LastResult.Seconds, 0.0001f);
        }

        [Test]
        public void Retry_OnlyWhenTimeIsUp()
        {
            var session = new GameSession(TwoLevelsAndFinale());
            session.Begin();
            Assert.IsFalse(session.RetryLevel());
        }

        [Test]
        public void ReachingFinale_FinishesGame_WithTotals()
        {
            var session = new GameSession(TwoLevelsAndFinale());
            session.Begin();
            session.Tick(10f);
            session.RegisterFlip(0, 1);
            session.AdvanceLevel();
            session.Tick(90f);
            session.RegisterFlip(1, 10);
            session.RegisterFlip(1, 11);
            session.RegisterFlip(1, 12);
            Assert.AreEqual(10f, session.LastResult.SecondsLeft, 0.0001f);
            session.AdvanceLevel();

            Assert.AreEqual(SessionState.Finished, session.State);
            Assert.AreEqual(2, session.LevelIndex);
            Assert.AreEqual(100f, session.TotalSeconds, 0.0001f);
        }

        [Test]
        public void LastLevelWithGoal_FinishesWithoutFinale()
        {
            var session = new GameSession(new[] { new LevelDefinition("Only", "", new[] { 0 }, 1, 0f) });
            session.Begin();
            session.RegisterFlip(0, 1);
            session.AdvanceLevel();
            Assert.AreEqual(SessionState.Finished, session.State);
        }

        [Test]
        public void TimerStopsAdvancingWhenNotPlaying()
        {
            var session = new GameSession(TwoLevelsAndFinale());
            session.Begin();
            session.RegisterFlip(0, 1);
            session.Tick(30f);
            Assert.AreEqual(0f, session.Timer.Elapsed, 0.0001f);
        }

        [Test]
        public void RejectsEmptyOrNullLevels()
        {
            Assert.Throws<ArgumentException>(() => new GameSession(new LevelDefinition[0]));
            Assert.Throws<ArgumentException>(() => new GameSession(null));
            Assert.Throws<ArgumentException>(() => new GameSession(new LevelDefinition[] { null }));
        }

        [Test]
        public void DefaultLevels_MatchPrototypeFlow()
        {
            var levels = DefaultLevels.Create();
            Assert.AreEqual(5, levels.Length);
            Assert.IsTrue(levels[4].IsFinale);

            var session = new GameSession(levels);
            session.Begin();
            session.RegisterFlip(0, 1);                    // first dollhouse
            Assert.AreEqual(SessionState.Playing, session.State, "level 1 needs both dollhouses");
            session.RegisterFlip(0, 1);                    // the same one again doesn't count
            Assert.AreEqual(SessionState.Playing, session.State);
            session.RegisterFlip(0, 5);                    // second dollhouse
            Assert.AreEqual(SessionState.LevelComplete, session.State);
            session.AdvanceLevel();
            session.RegisterFlip(1, 2);                    // playhouse
            Assert.AreEqual(SessionState.Playing, session.State);
            session.RegisterFlip(2, 3);                    // shed
            session.AdvanceLevel();
            session.RegisterFlip(3, 4);                    // tree house
            session.RegisterFlip(4, 100);                  // first neighbor
            Assert.AreEqual(SessionState.LevelComplete, session.State);
            session.AdvanceLevel();
            for (int id = 101; id < 106; id++) session.RegisterFlip(4, id);
            Assert.AreEqual(SessionState.LevelComplete, session.State, "all six suburban houses");
            session.AdvanceLevel();
            Assert.AreEqual(SessionState.Finished, session.State);
        }
    }
}
