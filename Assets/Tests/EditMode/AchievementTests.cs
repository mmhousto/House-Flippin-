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
            Assert.AreEqual(75, AchievementPlatforms.Points("QUICK_FLIP"));
            Assert.AreEqual(25, AchievementPlatforms.Points("TIME_ATTACK"));
            Assert.AreEqual(25, AchievementPlatforms.Points("FRENZY"));
        }

        [Test]
        public void PointsAreXboxAndGameCenterFriendly()
        {
            Assert.AreEqual(30, Achievements.All.Length);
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
            Assert.Less(Pts("COMBO_5"), Pts("COMBO_15"));
            Assert.Less(Pts("STREAK_3"), Pts("DAILY_STREAK"), "3 days in a row is worth less than 7");
            Assert.AreEqual(50, Pts("FINISHED"));
            Assert.AreEqual(75, Pts("QUICK_FLIP"));
            Assert.AreEqual(100, Pts("SUPERSTAR"));
            Assert.AreEqual(50, Pts("COMBO_15"));
            foreach (var id in new[] { "CAR", "TREES", "TABLE" }) Assert.LessOrEqual(Pts(id), 15, id + " is a quick one");
            Assert.That(FurnitureCatalog.Pieces.Count(p => FlipKinds.Of(p.Model, Flippable_Prop).HasFlag(FlipKind.Table)), Is.GreaterThan(0), "the house has a table");
            Assert.GreaterOrEqual(FurnitureCatalog.Pieces.Length, Achievements.FurnitureToFlip, "enough furniture for Tidy Your Room");
            Assert.That(FurnitureCatalog.Pieces.All(p => p.Mass <= 0.8f), "all flippable at level 1, like a dollhouse");
            foreach (FurnitureRoom room in System.Enum.GetValues(typeof(FurnitureRoom)))
                Assert.That(FurnitureCatalog.Pieces.Any(p => p.Room == room), room + " gets furniture");
            Assert.That(FurnitureCatalog.Pieces.Where(p => p.Spot == FurnitureSpot.AtTable).All(p => p.Room == FurnitureRoom.Dining), "chairs go round the dining table");
            Assert.That(FurnitureCatalog.Pieces.All(p => FlipKinds.Of(p.Model, Flippable_Prop).HasFlag(FlipKind.Furniture)));
            Assert.AreEqual(100, Pts("TA_SKYSCRAPER"), "the hardest");
            Assert.IsTrue(Achievements.Find("PHOTO_FINISH").Hidden);
        }

        [Test]
        public void HardOnesNeedTheirFullCount()
        {
            var save = new SaveData { BestCombo = 14, BestDailyStreak = 2 };
            foreach (var id in new[] { "COMBO_15", "STREAK_3" })
                Assert.IsFalse(Achievements.Find(id).IsEarned(save), id);
            save.BestCombo = 15; save.BestDailyStreak = 3;
            foreach (var id in new[] { "COMBO_15", "STREAK_3" })
                Assert.IsTrue(Achievements.Find(id).IsEarned(save), id);
            Assert.IsNull(Achievements.Find("FLIPS_10000"), "no 10,000-flip grind");
            Assert.IsNull(Achievements.Find("DAILY_GOALS_5"), "replaced by Tidy Your Room");
            Assert.IsNull(Achievements.Find("FULL_HOUSE"), "replaced by Big Wheels");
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
            save.RecordOnlineWin(1);
            Assert.IsFalse(Achievements.Find("ONLINE_WIN").IsEarned(save), "a match needs two players");
            save.RecordOnlineWin(2);
            Assert.IsTrue(Achievements.Find("ONLINE_WIN").IsEarned(save));
            Assert.IsFalse(Achievements.IsOnlineWin(new[] { Player(1, 1), Player(2, 4), Player(3, 3), Player(4, 2) }, 1, out n));
            Assert.AreEqual(4, n);
            Assert.IsFalse(Achievements.IsOnlineWin(new[] { Player(2, 4), Player(3, 3), Player(4, 2), Player(5, 1) }, 1, out n));
            Assert.AreEqual(0, n, "a match this player isn't in doesn't count");
        }

        [Test]
        public void NewStatsSurviveTheSaveAndNewGame()
        {
            var save = new SaveData { OnlineWins = 3, AllTwistsRun = true, PhotoFinish = true, TimeAttackSkyScraper = true };
            save.TakePet("DOG");
            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(save.NewGame()), out var back));
            Assert.AreEqual(3, back.OnlineWins);
            Assert.IsTrue(back.AllTwistsRun && back.PhotoFinish && back.TimeAttackSkyScraper);
            Assert.AreEqual(1, back.PetsTakenCount);

            Assert.IsTrue(SaveCodec.TryRead("{\"version\":2,\"onlineWins\":-5,\"petsTaken\":-1}", out var odd));
            Assert.AreEqual(0, odd.OnlineWins);
            Assert.AreEqual(0, odd.PetsTaken);
            Assert.IsTrue(SaveCodec.TryRead("{\"version\":2,\"petsTaken\":2147483647}", out var all));
            Assert.AreEqual(SaveData.AllPetBits, all.PetsTaken, "only real pets' bits are kept");
        }

        [Test]
        public void PropKindsComeFromTheirNames()
        {
            Assert.AreEqual(FlipKind.Car, FlipKinds.Of("Vehicle_Taxi", Flippable_Prop));
            Assert.AreEqual(FlipKind.Tree, FlipKinds.Of("Natures_Fir Tree", Flippable_Prop));
            Assert.AreEqual(FlipKind.Table | FlipKind.Furniture, FlipKinds.Of("table", Flippable_Prop));
            Assert.AreEqual(FlipKind.Table | FlipKind.Furniture, FlipKinds.Of("tableCoffee", Flippable_Prop));
            Assert.AreEqual(FlipKind.Table | FlipKind.Furniture, FlipKinds.Of("sideTable", Flippable_Prop));
            Assert.AreEqual(FlipKind.Furniture, FlipKinds.Of("bedSingle", Flippable_Prop));
            Assert.AreEqual(FlipKind.Table | FlipKind.Furniture, FlipKinds.Of("chair (2)", Flippable_Prop) | FlipKinds.Of("table (1)", Flippable_Prop), "copies made in the editor count");
            Assert.AreEqual(FlipKind.Furniture, FlipKinds.Of("chair (2)", Flippable_Prop));
            Assert.AreEqual("chair", FlipKinds.WithoutCopyNumber("chair (12)"));
            Assert.AreEqual("chair (big)", FlipKinds.WithoutCopyNumber("chair (big)"));
            Assert.AreEqual("chair ()", FlipKinds.WithoutCopyNumber("chair ()"));
            Assert.AreEqual(FlipKind.Car | FlipKind.Bus, FlipKinds.Of("Vehicle_Bus_color02", Flippable_Prop));
            Assert.AreEqual(FlipKind.None, FlipKinds.Of("Props_Bus Stop", Flippable_Prop), "a bus stop isn't a bus");
            Assert.AreEqual(FlipKind.None, FlipKinds.Of("lampRoundTable", Flippable_Prop), "a lamp");
            Assert.AreEqual(FlipKind.Furniture, FlipKinds.Of("cabinetBedDrawerTable", Flippable_Prop), "a nightstand is furniture, not a table");
            Assert.AreEqual(FlipKind.None, FlipKinds.Of("Props_Dustbin", Flippable_Prop));
            Assert.AreEqual(FlipKind.None, FlipKinds.Of("Tree House", 3), "goal buildings have no kind");
            Assert.AreEqual(FlipKind.None, FlipKinds.Of("Natures_Big Tree", 4));
            Assert.AreEqual(FlipKind.None, FlipKinds.Of(null, Flippable_Prop));
        }

        private const int Flippable_Prop = -1;

        [Test]
        public void QuickOnesForCarsTreesAndTables()
        {
            var save = new SaveData();
            save.NoteFlipped(FlipKind.Car);
            Assert.IsTrue(Achievements.Find("CAR").IsEarned(save));
            Assert.IsFalse(Achievements.Find("TABLE").IsEarned(save));
            for (int i = 0; i < Achievements.TreesToFlip - 1; i++) save.NoteFlipped(FlipKind.Tree);
            Assert.IsFalse(Achievements.Find("TREES").IsEarned(save));
            save.NoteFlipped(FlipKind.Tree);
            Assert.IsTrue(Achievements.Find("TREES").IsEarned(save));
            save.NoteFlipped(FlipKind.Table | FlipKind.Furniture);
            Assert.IsTrue(Achievements.Find("TABLE").IsEarned(save));
            Assert.IsFalse(Achievements.Find("BUS").IsEarned(save), "a car isn't a bus");
            save.NoteFlipped(FlipKinds.Of("Vehicle_Bus_color01", Flippable_Prop));
            Assert.IsTrue(Achievements.Find("BUS").IsEarned(save));
            for (int i = 1; i < Achievements.FurnitureToFlip - 1; i++) save.NoteFlipped(FlipKind.Furniture);
            Assert.IsFalse(Achievements.Find("TIDY_ROOM").IsEarned(save));
            save.NoteFlipped(FlipKinds.Of("bear", Flippable_Prop));
            Assert.IsTrue(Achievements.Find("TIDY_ROOM").IsEarned(save));
            save.NoteFlipped(FlipKind.None);

            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(save.NewGame()), out var back));
            Assert.IsTrue(back.HasFlipped(FlipKind.Car) && back.HasFlipped(FlipKind.Table));
            Assert.AreEqual(Achievements.TreesToFlip, back.TreesFlipped);
            Assert.AreEqual(Achievements.FurnitureToFlip, back.FurnitureFlipped);
            Assert.IsTrue(SaveCodec.TryRead("{\"version\":2,\"flippedKinds\":2147483647,\"treesFlipped\":-3}", out var odd));
            Assert.AreEqual(SaveData.AllKindBits, odd.FlippedKinds, "only known kinds are kept");
            Assert.AreEqual(0, odd.TreesFlipped);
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

        [Test]
        public void FurnitureWaitsForLevelTwoAndIsFlippedCloseUp()
        {
            Assert.IsFalse(FurnitureCatalog.IsUnlocked(0, false), "Level 1: the dollhouses first");
            Assert.IsTrue(FurnitureCatalog.IsUnlocked(1, false), "Level 2 on");
            Assert.IsTrue(FurnitureCatalog.IsUnlocked(4, false));
            Assert.IsTrue(FurnitureCatalog.IsUnlocked(0, true), "Time Attack and Frenzy: from the start");
            Assert.LessOrEqual(FurnitureCatalog.Reach, 0.6f, "close up, not from across the room");
            Assert.Greater(FurnitureCatalog.Reach, 0.2f, "but reachable round a table");
        }
    }
}
