using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class AchievementTests
    {
        [Test]
        public void IdsAreUniqueSteamSafeNames()
        {
            var ids = Achievements.All.Select(a => a.Id).ToList();
            CollectionAssert.AllItemsAreUnique(ids);
            foreach (var a in Achievements.All)
            {
                StringAssert.IsMatch("^[A-Z0-9_]{1,64}$", a.Id);
                Assert.IsFalse(string.IsNullOrEmpty(a.Name));
                Assert.IsFalse(string.IsNullOrEmpty(a.Description));
            }
        }

        [Test]
        public void NewSaveEarnsNothing()
        {
            Assert.IsEmpty(Achievements.Update(new SaveData()));
            Assert.IsEmpty(Achievements.Update(null));
        }

        [Test]
        public void EarnsOnceAndInOrder()
        {
            var save = new SaveData { TotalFlips = 150, PlayerLevel = 5 };
            var first = Achievements.Update(save).Select(a => a.Id).ToList();
            CollectionAssert.AreEqual(new[] { "FIRST_FLIP", "FLIPS_100", "LEVEL_5" }, first);
            Assert.IsEmpty(Achievements.Update(save), "already earned");

            save.BestCombo = 5;
            save.FastClear = true;
            save.HighestStage = Achievements.WholeBlockStage + 1;
            save.MarkHouseFlipped(Achievements.MansionHouseNumber);
            save.MarkHouseFlipped(Achievements.StadiumHouseNumber);
            save.Finished = true;
            var more = Achievements.Update(save).Select(a => a.Id).ToList();
            CollectionAssert.AreEqual(new[] { "COMBO_5", "SPEEDY", "WHOLE_BLOCK", "MANSION", "STADIUM", "FINISHED" }, more);
        }

        [Test]
        public void TheSkyScraperIsTheLastBuildingAchievement()
        {
            var tiers = BuildingCatalog.Tiers;
            Assert.AreEqual(tiers[tiers.Length - 1].HouseNumber, Achievements.SkyScraperHouseNumber, "the SkyScraper is flipped last");
            Assert.AreEqual("Stadium", tiers[tiers.Length - 2].Name, "the Stadium just before it");
            var ids = Achievements.All.Select(a => a.Id).ToList();
            Assert.Less(ids.IndexOf("STADIUM"), ids.IndexOf("SKYSCRAPER"));
            Assert.AreEqual(ids.IndexOf("FINISHED") - 1, ids.IndexOf("SKYSCRAPER"), "finishing comes right after it");
            Assert.AreEqual(30, AchievementPlatforms.Points("SKYSCRAPER"));
            Assert.Less(AchievementPlatforms.Points("STADIUM"), AchievementPlatforms.Points("SKYSCRAPER"));
            Assert.IsTrue(Achievements.Find("SKYSCRAPER").Hidden);
            Assert.IsFalse(Achievements.Find("STADIUM").Hidden);
        }

        [Test]
        public void HouseAchievementsMatchTheCatalog()
        {
            string NameOf(int house) => BuildingCatalog.Tiers.Single(t => t.HouseNumber == house).Name;
            Assert.AreEqual("Mansion", NameOf(Achievements.MansionHouseNumber));
            Assert.AreEqual("Factory", NameOf(Achievements.FactoryHouseNumber));
            Assert.AreEqual("Stadium", NameOf(Achievements.StadiumHouseNumber));
            Assert.AreEqual("SkyScraper", NameOf(Achievements.SkyScraperHouseNumber));
            Assert.Less(BuildingCatalog.HighestHouseNumber, SaveData.MaxHouseNumber, "every house fits in the save's bitmask");
        }

        [Test]
        public void HouseBitsStayInRange()
        {
            var save = new SaveData();
            save.MarkHouseFlipped(-1);
            save.MarkHouseFlipped(SaveData.MaxHouseNumber + 1);
            Assert.AreEqual(0, save.FlippedHouses);
            save.MarkHouseFlipped(SaveData.MaxHouseNumber);
            Assert.IsTrue(save.HasFlippedHouse(SaveData.MaxHouseNumber));
            Assert.IsFalse(save.HasFlippedHouse(0));
        }

        [Test]
        public void SaveKeepsAchievementsAndStatsAndDropsUnknownIds()
        {
            var save = new SaveData { BestCombo = 7, FastClear = true };
            save.MarkHouseFlipped(14);
            save.MarkHouseFlipped(SaveData.MaxHouseNumber);
            save.AddAchievement("MANSION");
            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(save), out var back));
            Assert.AreEqual(7, back.BestCombo);
            Assert.IsTrue(back.FastClear);
            Assert.IsTrue(back.HasFlippedHouse(14));
            Assert.IsTrue(back.HasFlippedHouse(SaveData.MaxHouseNumber), "highest bit survives JSON");
            CollectionAssert.AreEqual(new[] { "MANSION" }, back.EarnedAchievements);

            string edited = SaveCodec.Write(save).Replace("\"MANSION\"", "\"MANSION\",\"HACKED\",\"MANSION\",5");
            Assert.IsTrue(SaveCodec.TryRead(edited, out var cleaned));
            CollectionAssert.AreEqual(new[] { "MANSION" }, cleaned.EarnedAchievements);
            Assert.IsTrue(SaveCodec.TryRead("{\"version\":1,\"bestCombo\":-4,\"flippedHouses\":-1}", out var clamped));
            Assert.AreEqual(0, clamped.BestCombo);
            Assert.AreEqual(0, clamped.FlippedHouses);
        }

        [Test]
        public void SpeedAndScoreAchievements()
        {
            var save = new SaveData { BestStoryTime = 180f, BestTimeAttack = 999999, BestFrenzy = 999999 };
            for (int i = 0; i < 16; i++) save.RecordStars(i, i == 15 ? 2 : 3);
            Assert.IsFalse(Achievements.Find("QUICK_FLIP").IsEarned(save), "3:00 exactly isn't under 3 minutes");
            Assert.IsFalse(Achievements.Find("SUPERSTAR").IsEarned(save), "47 stars");
            Assert.IsFalse(Achievements.Find("TIME_ATTACK").IsEarned(save));
            Assert.IsFalse(Achievements.Find("FRENZY").IsEarned(save));
            save.BestStoryTime = 179.9f; save.BestTimeAttack = 1000000; save.BestFrenzy = 1000000; save.RecordStars(15, 3);
            foreach (var id in new[] { "QUICK_FLIP", "SUPERSTAR", "TIME_ATTACK", "FRENZY" })
                Assert.IsTrue(Achievements.Find(id).IsEarned(save), id);
            Assert.IsFalse(Achievements.Find("QUICK_FLIP").IsEarned(new SaveData()), "no finish time yet");
            Assert.AreEqual(60, AchievementPlatforms.Points("QUICK_FLIP"));
            Assert.AreEqual(15, AchievementPlatforms.Points("TIME_ATTACK"));
            Assert.AreEqual(15, AchievementPlatforms.Points("FRENZY"));
        }

        [Test]
        public void PointsAreXboxAndGameCenterFriendly()
        {
            Assert.AreEqual(28, Achievements.All.Length);
            Assert.AreEqual(1000, Achievements.All.Sum(a => a.Points), "Game Center's limit and a base game's Gamerscore");
            foreach (var a in Achievements.All)
            {
                Assert.That(a.Points, Is.InRange(5, 100), a.Id);
                Assert.AreEqual(0, a.Points % 5, a.Id + ": Gamerscore comes in fives");
            }
            Assert.AreEqual(0, AchievementPlatforms.Points("NOPE"));
        }

        [Test]
        public void TheOldOnesCostLessThanTheHardNewOnes()
        {
            int Pts(string id) => AchievementPlatforms.Points(id);
            Assert.Less(Pts("FIRST_FLIP"), 10);
            Assert.Less(Pts("FLIPS_1000"), Pts("FLIPS_10000"));
            Assert.Less(Pts("COMBO_5"), Pts("COMBO_15"));
            Assert.Less(Pts("DAILY_STREAK"), Pts("STREAK_30"));
            Assert.Less(Pts("ONLINE_WIN"), Pts("FULL_HOUSE"));
            Assert.AreEqual(100, Pts("TA_SKYSCRAPER"), "the hardest");
            Assert.IsTrue(Achievements.Find("PHOTO_FINISH").Hidden);
        }

        [Test]
        public void HardOnesNeedTheirFullCount()
        {
            var save = new SaveData { TotalFlips = 9999, BestCombo = 14, BestDailyStreak = 29, DailyGoals = 24 };
            foreach (var id in new[] { "FLIPS_10000", "COMBO_15", "STREAK_30", "DAILY_GOALS_25" })
                Assert.IsFalse(Achievements.Find(id).IsEarned(save), id);
            save.TotalFlips = 10000; save.BestCombo = 15; save.BestDailyStreak = 30; save.DailyGoals = 25;
            foreach (var id in new[] { "FLIPS_10000", "COMBO_15", "STREAK_30", "DAILY_GOALS_25" })
                Assert.IsTrue(Achievements.Find(id).IsEarned(save), id);
        }

        [Test]
        public void PhotoFinishMeansUnderASecondLeft()
        {
            Assert.IsTrue(Achievements.IsPhotoFinish(0.5f));
            Assert.IsFalse(Achievements.IsPhotoFinish(1f));
            Assert.IsFalse(Achievements.IsPhotoFinish(0f), "out of time isn't a clear");
            Assert.IsFalse(Achievements.IsPhotoFinish(float.NaN));
        }

        [Test]
        public void PetParadeNeedsEveryRealPet()
        {
            var save = new SaveData();
            save.TakePet(PetCatalog.NoneId);
            save.TakePet("UNICORN");
            Assert.AreEqual(0, save.PetsTaken, "no pet and unknown pets don't count");
            var pets = PetCatalog.All.Where(p => !p.IsNone).ToList();
            for (int i = 0; i < pets.Count - 1; i++) { save.TakePet(pets[i].Id); save.TakePet(pets[i].Id); }
            Assert.AreEqual(pets.Count - 1, save.PetsTakenCount);
            Assert.IsFalse(Achievements.Find("PET_PARADE").IsEarned(save));
            save.TakePet(pets[pets.Count - 1].Id);
            Assert.IsTrue(Achievements.Find("PET_PARADE").IsEarned(save));
        }

        [Test]
        public void TotalChaosNeedsEveryTwist()
        {
            var all = Twist.None;
            foreach (var t in Twists.All) all |= t.Twist;
            Assert.IsTrue(Achievements.HasEveryTwist(all));
            Assert.IsFalse(Achievements.HasEveryTwist(all & ~Twist.Giant));
            Assert.IsFalse(Achievements.HasEveryTwist(Twist.None));
        }

        private static OnlinePlayer Player(ulong key, long score, bool waiting = false)
        {
            return OnlinePlayer.FromRoster(key, "P" + key, CharacterCatalog.DefaultId, score, 0, 1, false, (int)key, key, waiting);
        }

        [Test]
        public void OnlineWinIsTheTopScoreOutright()
        {
            var two = new[] { Player(1, 500), Player(2, 300) };
            Assert.IsTrue(Achievements.IsOnlineWin(two, 1, out int n));
            Assert.AreEqual(2, n);
            Assert.IsFalse(Achievements.IsOnlineWin(two, 2, out _), "second place");
            Assert.IsFalse(Achievements.IsOnlineWin(new[] { Player(1, 300), Player(2, 300) }, 1, out _), "a tie isn't a win");
            Assert.IsFalse(Achievements.IsOnlineWin(new[] { Player(1, 0), Player(2, 0) }, 1, out _), "nobody scored");
            Assert.IsFalse(Achievements.IsOnlineWin(new[] { Player(1, 500) }, 1, out _), "alone");
            Assert.IsFalse(Achievements.IsOnlineWin(new[] { Player(1, 500), Player(2, 900, waiting: true) }, 1, out _), "a reconnecting player doesn't make a match");
            Assert.IsFalse(Achievements.IsOnlineWin(two, 0, out _));
            Assert.IsFalse(Achievements.IsOnlineWin(null, 1, out _));

            var save = new SaveData();
            save.RecordOnlineWin(2);
            Assert.IsTrue(Achievements.Find("ONLINE_WIN").IsEarned(save));
            Assert.IsFalse(Achievements.Find("FULL_HOUSE").IsEarned(save));
            Assert.IsTrue(Achievements.IsOnlineWin(new[] { Player(1, 5), Player(2, 4), Player(3, 3), Player(4, 2) }, 1, out n));
            save.RecordOnlineWin(n);
            Assert.IsTrue(Achievements.Find("FULL_HOUSE").IsEarned(save));
        }

        [Test]
        public void NewStatsSurviveTheSaveAndNewGame()
        {
            var save = new SaveData { OnlineWins = 3, FullHouseWin = true, AllTwistsRun = true, PhotoFinish = true, TimeAttackSkyScraper = true };
            save.TakePet("DOG");
            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(save.NewGame()), out var back));
            Assert.AreEqual(3, back.OnlineWins);
            Assert.IsTrue(back.FullHouseWin && back.AllTwistsRun && back.PhotoFinish && back.TimeAttackSkyScraper);
            Assert.AreEqual(1, back.PetsTakenCount);

            Assert.IsTrue(SaveCodec.TryRead("{\"version\":2,\"onlineWins\":-5,\"petsTaken\":-1}", out var odd));
            Assert.AreEqual(0, odd.OnlineWins);
            Assert.AreEqual(0, odd.PetsTaken);
            Assert.IsTrue(SaveCodec.TryRead("{\"version\":2,\"petsTaken\":2147483647}", out var all));
            Assert.AreEqual(SaveData.AllPetBits, all.PetsTaken, "only real pets' bits are kept");
        }

        [Test]
        public void InAHurryMeansUnderFiveSeconds()
        {
            Assert.IsTrue(Achievements.IsFastClear(4.99f));
            Assert.IsFalse(Achievements.IsFastClear(5f));
            Assert.IsFalse(Achievements.IsFastClear(0f));
            var save = new SaveData();
            save.RecordTime(1, 12f);
            Assert.IsFalse(Achievements.Find("SPEEDY").IsEarned(save));
            save.RecordTime(2, 4.2f); // a best time under 5 earns it, even from before the rule changed
            Assert.IsTrue(Achievements.Find("SPEEDY").IsEarned(save));
        }
    }
}
