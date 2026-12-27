using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class LeaderboardTests
    {
        [Test]
        public void BoardsHaveUniqueIdsOnEveryPlatform()
        {
            CollectionAssert.AllItemsAreUnique(Leaderboards.All.Select(b => b.Id));
            CollectionAssert.AllItemsAreUnique(Leaderboards.All.Select(b => b.GameCenterId));
            CollectionAssert.AllItemsAreUnique(Leaderboards.All.Select(b => b.SteamName));
            foreach (var b in Leaderboards.All)
            {
                // App Store Connect IDs: letters, numbers, periods and underscores, at most 100 characters.
                StringAssert.IsMatch("^[a-z0-9_.]{1,100}$", b.GameCenterId);
                StringAssert.IsMatch("^[A-Za-z0-9]{1,64}$", b.SteamName);
            }
        }

        [Test]
        public void DailyIsTodaysScoreOnGameCenterAndGoalsOnSteam()
        {
            var gc = Leaderboards.For(LeaderboardPlatforms.GameCenter).Select(b => b.Id).ToList();
            var steam = Leaderboards.For(LeaderboardPlatforms.Steam).Select(b => b.Id).ToList();
            CollectionAssert.Contains(gc, Leaderboards.Daily);
            CollectionAssert.DoesNotContain(gc, Leaderboards.DailyGoals);
            CollectionAssert.Contains(steam, Leaderboards.DailyGoals);
            CollectionAssert.DoesNotContain(steam, Leaderboards.Daily);
            Assert.AreEqual(6, gc.Count);
            Assert.AreEqual(6, steam.Count);

            var save = new SaveData();
            var goals = Leaderboards.Find(Leaderboards.DailyGoals);
            Assert.IsNull(Leaderboards.BestFromSave(goals, save), "no goals beaten yet");
            save.RecordDaily(100, 500, true);
            save.RecordDaily(101, 400, true);
            save.RecordDaily(101, 900, true); // the same day again: still one goal for that day
            Assert.AreEqual(2, Leaderboards.BestFromSave(goals, save));
        }

        [Test]
        public void ScoresComeFromTheSave()
        {
            var save = new SaveData();
            Assert.IsNull(Leaderboards.BestFromSave(Leaderboards.Find(Leaderboards.TimeAttack), save), "nothing to post yet");
            Assert.IsNull(Leaderboards.BestFromSave(Leaderboards.Find(Leaderboards.StoryTime), save));
            save.BestTimeAttack = 1234;
            save.BestStoryTime = 754.256f;
            save.PlayerLevel = 12;
            Assert.AreEqual(1234, Leaderboards.BestFromSave(Leaderboards.Find(Leaderboards.TimeAttack), save));
            Assert.AreEqual(75426, Leaderboards.BestFromSave(Leaderboards.Find(Leaderboards.StoryTime), save));
            Assert.AreEqual(12, Leaderboards.BestFromSave(Leaderboards.Find(Leaderboards.HighestLevel), save));
            Assert.AreEqual("12:34.26", Leaderboards.Find(Leaderboards.StoryTime).FormatScore(75426));
            Assert.AreEqual("1,234", Leaderboards.Find(Leaderboards.TimeAttack).FormatScore(1234));
        }

        [Test]
        public void BestStoryTimeRoundTripsAndSurvivesNewGame()
        {
            var save = new SaveData { BestStoryTime = 600.5f };
            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(save), out var back));
            Assert.AreEqual(600.5f, back.BestStoryTime, 0.01f);
            Assert.IsTrue(SaveCodec.TryRead("{\"version\":1,\"bestStoryTime\":-5}", out var bad));
            Assert.AreEqual(0f, bad.BestStoryTime);
        }

        [Test]
        public void GameCenterAchievementsHavePointsWithinApplesLimits()
        {
            int total = 0;
            foreach (var a in Achievements.All)
            {
                int points = AchievementPlatforms.Points(a.Id);
                Assert.That(points, Is.InRange(1, 100), a.Id);
                total += points;
                StringAssert.IsMatch("^[a-z0-9_.]{1,100}$", AchievementPlatforms.GameCenterId(a.Id));
            }
            Assert.LessOrEqual(total, 1000);
        }

        [Test]
        public void TheStoreDocListsEveryIdToSetUp()
        {
            string doc = System.IO.File.ReadAllText(System.IO.Path.Combine(RepoRoot(), "docs", "STORES.md"));
            foreach (var a in Achievements.All) StringAssert.Contains(AchievementPlatforms.GameCenterId(a.Id), doc);
            foreach (var b in Leaderboards.All)
            {
                if (b.IsOn(LeaderboardPlatforms.GameCenter)) StringAssert.Contains(b.GameCenterId, doc);
                if (b.IsOn(LeaderboardPlatforms.Steam)) StringAssert.Contains("`" + b.SteamName + "`", doc);
            }
            foreach (var p in StoreCatalog.All) StringAssert.Contains(p.Id, doc);
        }

        private static string RepoRoot()
        {
            var dir = new System.IO.DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !System.IO.Directory.Exists(System.IO.Path.Combine(dir.FullName, "Assets"))) dir = dir.Parent;
            if (dir == null) Assert.Inconclusive("Can't find the project folder.");
            return dir.FullName;
        }
    }
}
