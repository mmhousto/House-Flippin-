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
            Assert.AreEqual(100, AchievementPlatforms.Points("SKYSCRAPER"));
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
            Assert.AreEqual(100, AchievementPlatforms.Points("QUICK_FLIP"));
            Assert.AreEqual(20, AchievementPlatforms.Points("TIME_ATTACK"));
            Assert.AreEqual(20, AchievementPlatforms.Points("FRENZY"));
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
