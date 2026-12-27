using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class PlayerStatsTests
    {
        [Test]
        public void StatsComeFromTheSave()
        {
            var save = new SaveData { TotalFlips = 250, PlayerLevel = 9, BestCombo = 7, BestTimeAttack = 1234, BestFrenzy = 99, DailyGoals = 3, BestDailyStreak = 4 };
            save.RecordTime(0, 8f);
            save.RecordTime(2, 12f);
            save.RecordStars(0, 3);
            save.RecordStars(2, 2);
            save.MarkHouseFlipped(0);
            save.MarkHouseFlipped(18);
            save.MarkHouseFlipped(18);
            int V(string name) => PlayerStats.Find(name).ValueFor(save);
            Assert.AreEqual(250, V("TOTAL_FLIPS"));
            Assert.AreEqual(9, V("HIGHEST_LEVEL"));
            Assert.AreEqual(7, V("BEST_COMBO"));
            Assert.AreEqual(2, V("STAGES_CLEARED"));
            Assert.AreEqual(5, V("TOTAL_STARS"));
            Assert.AreEqual(2, V("BUILDING_KINDS"));
            Assert.AreEqual(1234, V("BEST_TIME_ATTACK"));
            Assert.AreEqual(99, V("BEST_FRENZY"));
            Assert.AreEqual(3, V("DAILY_GOALS"));
            Assert.AreEqual(4, V("BEST_DAILY_STREAK"));
        }

        [Test]
        public void ValuesFitASteamIntStat()
        {
            var save = new SaveData { TotalFlips = long.MaxValue, BestTimeAttack = -5 };
            Assert.AreEqual(int.MaxValue, PlayerStats.Find("TOTAL_FLIPS").ValueFor(save));
            Assert.AreEqual(0, PlayerStats.Find("BEST_TIME_ATTACK").ValueFor(save));
            Assert.AreEqual(0, PlayerStats.Find("TOTAL_FLIPS").ValueFor(null));
        }

        [Test]
        public void ApiNamesAreUniqueAndSteamFriendly()
        {
            var names = PlayerStats.All.Select(s => s.ApiName).ToList();
            CollectionAssert.AllItemsAreUnique(names);
            foreach (var n in names) StringAssert.IsMatch("^[A-Z][A-Z0-9_]*$", n);
            foreach (var a in Achievements.All) CollectionAssert.DoesNotContain(names, a.Id, "a stat and an achievement share a name");
        }

        [Test]
        public void ProgressBarsMatchWhenTheAchievementIsEarned()
        {
            foreach (var p in PlayerStats.Progress)
            {
                var stat = PlayerStats.Find(p.StatApiName);
                var achievement = Achievements.Find(p.AchievementId);
                Assert.IsNotNull(stat, p.StatApiName);
                Assert.IsNotNull(achievement, p.AchievementId);
                // Find a save just under and just at the max: the achievement is earned exactly at the max.
                Assert.IsFalse(achievement.IsEarned(SaveAt(p.StatApiName, p.Max - 1)), p.AchievementId + " below max");
                Assert.IsTrue(achievement.IsEarned(SaveAt(p.StatApiName, p.Max)), p.AchievementId + " at max");
                Assert.AreEqual(p.Max, stat.ValueFor(SaveAt(p.StatApiName, p.Max)));
            }
        }

        private static SaveData SaveAt(string stat, int value)
        {
            var s = new SaveData();
            switch (stat)
            {
                case "TOTAL_FLIPS": s.TotalFlips = value; break;
                case "HIGHEST_LEVEL": s.PlayerLevel = value; break;
                case "BEST_COMBO": s.BestCombo = value; break;
                case "BEST_DAILY_STREAK": s.BestDailyStreak = value; break;
                case "BEST_TIME_ATTACK": s.BestTimeAttack = value; break;
                case "BEST_FRENZY": s.BestFrenzy = value; break;
                case "DAILY_GOALS": s.DailyGoals = value; break;
                case "TREES_FLIPPED": s.TreesFlipped = value; break;
                case "FURNITURE_FLIPPED": s.FurnitureFlipped = value; break;
                case "PETS_TAKEN":
                    foreach (var pet in PetCatalog.All)
                        if (!pet.IsNone && s.PetsTakenCount < value) s.TakePet(pet.Id);
                    break;
                case "TOTAL_STARS":
                    for (int i = 0; value > 0; i++, value -= 3) s.RecordStars(i, System.Math.Min(3, value));
                    break;
                default: Assert.Fail("no test save for " + stat); break;
            }
            return s;
        }

        [Test]
        public void TheStoreDocListsEveryStat()
        {
            var dir = new System.IO.DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !System.IO.Directory.Exists(System.IO.Path.Combine(dir.FullName, "Assets"))) dir = dir.Parent;
            if (dir == null) Assert.Inconclusive("Can't find the project folder.");
            string doc = System.IO.File.ReadAllText(System.IO.Path.Combine(dir.FullName, "docs", "STORES.md"));
            foreach (var s in PlayerStats.All) StringAssert.Contains("`" + s.ApiName + "`", doc);
        }
    }
}
