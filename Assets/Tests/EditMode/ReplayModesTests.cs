using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class ReplayModesTests
    {
        private static readonly LevelDefinition Timed = new LevelDefinition("Timed", "", new[] { 0 }, 1, 120f);
        private static readonly LevelDefinition Finale = new LevelDefinition("End", "", new int[0], 0, 0f);

        // ---------- Stars ----------

        [Test]
        public void StarsComeFromTheTimeLeft()
        {
            Assert.AreEqual(0, StageStars.For(Timed, 0f));
            Assert.AreEqual(1, StageStars.For(Timed, 119f));
            Assert.AreEqual(2, StageStars.For(Timed, 90f));  // a quarter left
            Assert.AreEqual(2, StageStars.For(Timed, 61f));
            Assert.AreEqual(3, StageStars.For(Timed, 60f));  // half left
            Assert.AreEqual(3, StageStars.For(Timed, 5f));
            Assert.AreEqual(0, StageStars.For(Finale, 10f));
            Assert.AreEqual(60f, StageStars.TimeFor(Timed, 3), 0.001f);
            Assert.AreEqual(90f, StageStars.TimeFor(Timed, 2), 0.001f);
        }

        [Test]
        public void NamedStagesUseTheirOwnHardTargets()
        {
            var block = new LevelDefinition("The Whole Block", "", new[] { 0 }, 6, 180f);
            Assert.AreEqual(3, StageStars.For(block, 18f));
            Assert.AreEqual(2, StageStars.For(block, 18.5f));
            Assert.AreEqual(2, StageStars.For(block, 30f));
            Assert.AreEqual(1, StageStars.For(block, 31f));
            Assert.AreEqual(1, StageStars.For(block, 90f), "half the time left is no longer enough");
            Assert.AreEqual(18f, StageStars.TimeFor(block, 3));
            foreach (var t in StageStars.Targets.Values)
                Assert.Less(t.three, t.two, "three stars is the harder one");
        }

        [Test]
        public void EveryStageInTheSceneHasStarTargets()
        {
            var dir = new System.IO.DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !System.IO.Directory.Exists(System.IO.Path.Combine(dir.FullName, "Assets"))) dir = dir.Parent;
            if (dir == null) Assert.Inconclusive("Can't find the project folder.");
            var scene = System.IO.Path.Combine(dir.FullName, "Assets", "Scenes", "GameScene.unity");
            var names = System.IO.File.ReadLines(scene)
                .Where(l => l.StartsWith("  displayName: "))
                .Select(l => l.Substring("  displayName: ".Length).Trim())
                .Where(n => n != "City Flipped!") // the finale has no stars
                .ToList();
            Assert.AreEqual(16, names.Count);
            foreach (var n in names) Assert.IsTrue(StageStars.Targets.ContainsKey(n), n + " has no star targets");

            // Every stage has at most a minute on the clock (the finale has none).
            var limits = System.IO.File.ReadLines(scene)
                .Where(l => l.StartsWith("  timeLimitSeconds: "))
                .Select(l => float.Parse(l.Substring("  timeLimitSeconds: ".Length), System.Globalization.CultureInfo.InvariantCulture))
                .ToList();
            Assert.AreEqual(17, limits.Count);
            Assert.IsTrue(limits.All(t => t <= LevelDefinition.MaxStageSeconds), "a scene stage has more than a minute");
        }

        [Test]
        public void EveryStageHasAtMostAMinute()
        {
            foreach (var stage in DefaultLevels.Create().Concat(BuildingCatalog.Stages()))
                Assert.LessOrEqual(stage.TimeLimitSeconds, LevelDefinition.MaxStageSeconds, stage.Name);
            foreach (var t in StageStars.Targets.Values)
                Assert.Less(t.two, LevelDefinition.MaxStageSeconds, "two stars must beat the clock");
        }

        [Test]
        public void ChangedTargetsReRateStarsFromBestTimes()
        {
            var save = new SaveData();
            save.RecordTime(0, 60f);
            save.RecordStars(0, 3); // rated under the old, easy rule
            StageStars.Refresh(save, new[] { new LevelDefinition("The Whole Block", "", new[] { 0 }, 6, 180f) });
            Assert.AreEqual(1, save.StarsFor(0));
        }

        [Test]
        public void StarsOnlyGoUpAndOldSavesGetThemFromBestTimes()
        {
            var save = new SaveData();
            save.RecordTime(0, 100f);
            save.RecordTime(1, 30f);
            StageStars.Refresh(save, new[] { Timed, Timed, Finale });
            Assert.AreEqual(1, save.StarsFor(0));
            Assert.AreEqual(3, save.StarsFor(1));
            Assert.AreEqual(0, save.StarsFor(2));
            Assert.AreEqual(4, save.TotalStars);
            Assert.IsFalse(save.RecordStars(1, 2));
            Assert.AreEqual(3, save.StarsFor(1));
            Assert.AreEqual(6, StageStars.Possible(new[] { Timed, Timed, Finale }));
        }

        [Test]
        public void StarsSurviveASaveAndLoad()
        {
            var save = new SaveData();
            save.RecordStars(2, 3);
            save.RecordStars(0, 1);
            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(save), out var loaded));
            CollectionAssert.AreEqual(new[] { 1, 0, 3 }, loaded.Stars);
            Assert.IsTrue(SaveCodec.TryRead("{\"version\":2,\"stars\":[9,-4,2]}", out var edited));
            CollectionAssert.AreEqual(new[] { 3, 0, 2 }, edited.Stars);
        }

        [Test]
        public void StagesReachedInAnEarlierStoryCanStillBeReplayed()
        {
            var save = new SaveData();
            save.ReachStage(5, 6, 10, 1f, 2f, 3f);
            save.RecordTime(5, 40f);
            save.RecordStars(5, 3);
            save.BestFrenzy = 900;
            save.RecordDaily(300, 50, true);

            var fresh = save.NewGame();
            Assert.IsFalse(fresh.HasProgress);
            Assert.IsFalse(fresh.IsUnlocked(5), "the new story starts over");
            Assert.IsTrue(fresh.CanReplay(5), "but the stage can be replayed");
            Assert.IsTrue(fresh.TryGetReplayStart(5, out var start));
            Assert.AreEqual(6, start.PlayerLevel);
            Assert.AreEqual(3f, start.Z);
            Assert.AreEqual(3, fresh.StarsFor(5));
            Assert.AreEqual(900, fresh.BestFrenzy);
            Assert.AreEqual(1, fresh.DailyStreak);
            Assert.AreEqual(1, fresh.DailyGoals);
            Assert.IsFalse(fresh.CanReplay(6));

            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(fresh), out var loaded));
            Assert.IsTrue(loaded.CanReplay(5));
            Assert.IsTrue(loaded.TryGetReplayStart(5, out var again));
            Assert.AreEqual(6, again.PlayerLevel);
        }

        [Test]
        public void OlderSavesCanReplayWhatTheyReachedOrCleared()
        {
            // No "stageStarts" yet: this story's checkpoints count, and a best time alone does too.
            Assert.IsTrue(SaveCodec.TryRead("{\"version\":2,\"bestTimes\":[10,0,0,55],\"checkpoints\":[{\"reached\":true},{\"reached\":true,\"level\":3}]}", out var old));
            Assert.IsTrue(old.TryGetReplayStart(1, out var start));
            Assert.AreEqual(3, start.PlayerLevel);
            Assert.IsTrue(old.CanReplay(3));
            Assert.IsFalse(old.TryGetReplayStart(3, out _));
            Assert.IsFalse(old.CanReplay(2));
        }

        [Test]
        public void KidsUnlockedByAnAchievementStayUnlockedAfterNewGame()
        {
            var save = new SaveData { Finished = true, PlayerLevel = 12, HighestStage = 8 };
            Achievements.Update(save);
            var fresh = save.NewGame();
            Assert.IsFalse(fresh.Finished, "the new story isn't finished");
            foreach (var id in new[] { "SPACEBADGE", "NIKOCAT", "GREENBEAR" })
            {
                var kid = CharacterCatalog.Get(id);
                if (kid.Id != id) continue; // not in this catalog
                Assert.IsTrue(CharacterUnlocks.IsUnlocked(kid, fresh, null), id + " stays unlocked");
            }
            Assert.IsFalse(CharacterUnlocks.IsUnlocked(CharacterCatalog.Get("SPACEBADGE"), new SaveData(), null));
        }

        // ---------- Twists ----------

        [Test]
        public void TwistsUnlockWithStars()
        {
            Assert.IsFalse(Twists.IsUnlocked(Twist.LowGravity, 0));
            Assert.IsTrue(Twists.IsUnlocked(Twist.LowGravity, 3));
            var all = Twist.LowGravity | Twist.Speedy | Twist.Bouncy | Twist.MegaFlips | Twist.Giant;
            Assert.AreEqual(Twist.LowGravity | Twist.Speedy, Twists.Unlocked(all, 10));
            Assert.AreEqual(all, Twists.Unlocked(all, 999));
            Assert.AreEqual("No twists", Twists.Label(Twist.None));
            Assert.AreEqual("Low Gravity + Bouncy", Twists.Label(Twist.Bouncy | Twist.LowGravity));
            Assert.AreEqual(Twist.Speedy, Twists.Normalize(Twist.Speedy | (Twist)1024));
        }

        [Test]
        public void EveryTwistCanBeUnlockedInStoryMode()
        {
            // 16 timed stages in the game, 3 stars each.
            Assert.IsTrue(Twists.All.All(t => t.StarsToUnlock <= 16 * StageStars.Max));
            Assert.AreEqual(Twists.All.Length, Twists.All.Select(t => t.StarsToUnlock).Distinct().Count());
        }

        [Test]
        public void RunsWithChosenTwistsDontCount()
        {
            Assert.IsTrue(RunRules.TimeAttack(180f, Twist.None).Ranked);
            Assert.IsFalse(RunRules.TimeAttack(180f, Twist.Giant).Ranked);
            Assert.IsFalse(RunRules.Frenzy(Twist.Bouncy).Ranked);
            Assert.IsTrue(DailyChallenge.For(9000).Ranked);
            Assert.AreEqual(3 + Twists.GiantLevels, RunRules.Frenzy(Twist.Giant).ExtraLevels);

            var save = new SaveData();
            var run = new TimeAttackRun();
            run.Start(60f);
            run.AddFlip(500);
            Assert.IsFalse(run.Record(save, RunRules.Frenzy(Twist.Speedy)));
            Assert.AreEqual(0, save.BestFrenzy);
            Assert.IsTrue(run.Record(save, RunRules.Frenzy(Twist.None)));
            Assert.AreEqual(500, save.BestFrenzy);
            Assert.AreEqual(0, save.BestTimeAttack);
        }

        // ---------- Frenzy ----------

        [Test]
        public void FrenzyStartsAtLevelFourAndBuildingsComeBack()
        {
            var rules = RunRules.Frenzy(Twist.None);
            Assert.AreEqual(RunMode.Frenzy, rules.Mode);
            Assert.AreEqual(3, rules.StartStage);
            Assert.AreEqual(4, rules.StartLevel);
            Assert.AreEqual(120f, rules.Seconds);
            Assert.Greater(rules.RespawnAfter, 0f);
            Assert.AreEqual(Leaderboards.Frenzy, rules.LeaderboardId);
            Assert.AreEqual(0f, RunRules.TimeAttack(180f, Twist.None).RespawnAfter);

            var run = new TimeAttackRun();
            run.Start(rules.Seconds, rules.StartStage);
            Assert.AreEqual(3, run.Stage);
        }

        // ---------- Daily ----------

        [Test]
        public void TheDailyChallengeIsTheSameForEveryoneAndChangesDaily()
        {
            var a = DailyChallenge.For(9500);
            var b = DailyChallenge.For(9500);
            Assert.AreEqual(a.StartStage, b.StartStage);
            Assert.AreEqual(a.Seconds, b.Seconds);
            Assert.AreEqual(a.Twists, b.Twists);
            Assert.AreEqual(a.FlipGoal, b.FlipGoal);

            var days = Enumerable.Range(9000, 60).Select(DailyChallenge.For).ToList();
            Assert.Greater(days.Select(d => (d.StartStage, d.Seconds, d.Twists)).Distinct().Count(), 20);
            foreach (var d in days)
            {
                Assert.AreEqual(RunMode.Daily, d.Mode);
                Assert.That(Twists.Count(d.Twists), Is.InRange(1, 2));
                CollectionAssert.Contains(DailyChallenge.StartStages, d.StartStage);
                Assert.Greater(d.FlipGoal, 0);
                Assert.Greater(d.RespawnAfter, 0f);
            }
        }

        [Test]
        public void DayNumbersFollowTheUtcDate()
        {
            Assert.AreEqual(0, DailyChallenge.DayNumber(DailyChallenge.Epoch));
            var d = new System.DateTime(2026, 12, 23, 23, 59, 0, System.DateTimeKind.Utc);
            Assert.AreEqual(DailyChallenge.DayNumber(d) + 1, DailyChallenge.DayNumber(d.AddMinutes(2)));
            Assert.AreEqual(d.Date, DailyChallenge.DateOf(DailyChallenge.DayNumber(d)));
        }

        [Test]
        public void TheStreakGrowsDayByDayAndBreaksAfterAGap()
        {
            var save = new SaveData();
            Assert.IsTrue(save.RecordDaily(100, 300, false));
            Assert.AreEqual(1, save.DailyStreak);
            Assert.IsFalse(save.RecordDaily(100, 200, true)); // a lower score the same day
            Assert.AreEqual(300, save.DailyBest);
            Assert.IsTrue(save.DailyGoalMet);
            Assert.AreEqual(1, save.DailyGoals);
            save.RecordDaily(100, 400, true);
            Assert.AreEqual(1, save.DailyGoals, "a goal counts once a day");

            save.RecordDaily(101, 50, false);
            Assert.AreEqual(2, save.DailyStreak);
            Assert.AreEqual(50, save.DailyBest);
            Assert.AreEqual(2, save.CurrentDailyStreak(102));
            Assert.AreEqual(0, save.CurrentDailyStreak(103));

            save.RecordDaily(105, 10, false);
            Assert.AreEqual(1, save.DailyStreak);
            Assert.AreEqual(2, save.BestDailyStreak);

            Assert.IsFalse(save.RecordDaily(104, 9999, true), "an earlier day (clock turned back) is ignored");
            Assert.AreEqual(105, save.DailyDay);
        }

        [Test]
        public void DailyProgressSurvivesASaveAndLoad()
        {
            var save = new SaveData { BestFrenzy = 1234 };
            save.RecordDaily(200, 777, true);
            save.RecordDaily(201, 5, false);
            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(save), out var loaded));
            Assert.AreEqual(1234, loaded.BestFrenzy);
            Assert.AreEqual(201, loaded.DailyDay);
            Assert.AreEqual(5, loaded.DailyBest);
            Assert.AreEqual(2, loaded.DailyStreak);
            Assert.AreEqual(2, loaded.BestDailyStreak);
            Assert.AreEqual(1, loaded.DailyGoals);
            Assert.IsFalse(loaded.DailyGoalMet);
        }

        [Test]
        public void NewAchievementsAndBoards()
        {
            var save = new SaveData { BestDailyStreak = Achievements.StreakDays };
            for (int i = 0; i < 16; i++) save.RecordStars(i, 3);
            var added = Achievements.Update(save).Select(a => a.Id).ToList();
            CollectionAssert.Contains(added, "SUPERSTAR");
            CollectionAssert.Contains(added, "DAILY_STREAK");
            Assert.AreEqual(1000, Achievements.All.Sum(a => AchievementPlatforms.Points(a.Id)), "exactly Game Center's limit");
            Assert.IsTrue(Achievements.All.All(a => AchievementPlatforms.Points(a.Id) > 0));
            Assert.IsNotNull(Leaderboards.Find(Leaderboards.Frenzy));
            Assert.IsNull(Leaderboards.BestFromSave(Leaderboards.Find(Leaderboards.Daily), save));
        }
    }
}
