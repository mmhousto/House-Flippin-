using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class CharacterCatalogTests
    {
        [Test]
        public void IdsAreUniqueShortAndUppercase()
        {
            var ids = CharacterCatalog.All.Select(c => c.Id).ToList();
            CollectionAssert.AllItemsAreUnique(ids);
            foreach (var id in ids) StringAssert.IsMatch("^[A-Z][A-Z0-9_]{1,15}$", id);
            Assert.AreEqual(CharacterCatalog.DefaultId, CharacterCatalog.All[0].Id, "the default comes first");
        }

        [Test]
        public void EveryCharacterHasANameBlurbAndValidColours()
        {
            Assert.GreaterOrEqual(CharacterCatalog.All.Length, 3);
            foreach (var c in CharacterCatalog.All)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(c.Name), c.Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(c.Blurb), c.Id);
                foreach (var rgb in new[] { c.Body, c.Arms, c.Legs })
                    foreach (var v in new[] { rgb.R, rgb.G, rgb.B })
                        Assert.That(v, Is.InRange(0f, 1f), c.Id);
            }
        }

        [Test]
        public void UnknownIdsFallBackToTheDefault()
        {
            Assert.AreEqual(CharacterCatalog.DefaultId, CharacterCatalog.Normalize(null));
            Assert.AreEqual(CharacterCatalog.DefaultId, CharacterCatalog.Normalize(""));
            Assert.AreEqual(CharacterCatalog.DefaultId, CharacterCatalog.Normalize("fox"), "IDs are case-sensitive");
            Assert.AreEqual(CharacterCatalog.DefaultId, CharacterCatalog.Normalize("../../evil"));
            Assert.AreEqual("FOX", CharacterCatalog.Normalize("FOX"));
            Assert.AreEqual(0, CharacterCatalog.IndexOf("nope"));
        }

        [Test]
        public void ModelsArePackPrefabsThatExist()
        {
            foreach (var c in CharacterCatalog.All)
            {
                Assert.IsTrue(c.HasModel, c.Id);
                StringAssert.IsMatch("^[A-Za-z0-9_& /]{1,96}$", c.Model, c.Id);
                StringAssert.DoesNotContain("..", c.Model, c.Id);
                FileAssert.Exists(System.IO.Path.Combine(RepoRoot(), "Assets", c.Model + ".prefab"), c.Id);
            }
        }

        [Test]
        public void SomeAreFreeSomeEarnedSomeSold()
        {
            Assert.AreEqual(UnlockKind.Free, CharacterCatalog.All[0].Unlock, "the default is always playable");
            Assert.IsTrue(CharacterCatalog.All.Any(c => c.Unlock == UnlockKind.Achievement));
            Assert.IsTrue(CharacterCatalog.All.Any(c => c.Unlock == UnlockKind.Purchase));
            foreach (var c in CharacterCatalog.All.Where(c => c.Unlock == UnlockKind.Achievement))
                Assert.IsTrue(Achievements.IsKnown(c.UnlockId), c.Id + " needs a real achievement");
            var products = CharacterCatalog.All.Where(c => c.Unlock == UnlockKind.Purchase).Select(c => c.UnlockId).ToList();
            CollectionAssert.AllItemsAreUnique(products);
            foreach (var id in products) StringAssert.IsMatch("^[a-z0-9_.]{3,64}$", id);
            foreach (var id in products) Assert.IsNotNull(StoreCatalog.Get(id), id + " must be in the store catalog");
        }

        [Test]
        public void AchievementCharactersUnlockWhenEarned()
        {
            var badger = CharacterCatalog.Get("BADGER");
            var save = new SaveData();
            Assert.IsFalse(CharacterUnlocks.IsUnlocked(badger, save, NoEntitlements.Instance));
            save.BestCombo = 5;
            Assert.IsTrue(CharacterUnlocks.IsUnlocked(badger, save, NoEntitlements.Instance));
        }

        private sealed class FakeStore : IEntitlements
        {
            public readonly System.Collections.Generic.HashSet<string> Owned = new System.Collections.Generic.HashSet<string>();
            public bool Owns(string productId) => Owned.Contains(productId);
        }

        [Test]
        public void StoreCharactersNeedTheStoreToSayTheyAreOwned()
        {
            var tbot = CharacterCatalog.Get("TBOT");
            // A save with every stat maxed out still can't unlock a paid character.
            var save = new SaveData { TotalFlips = 1000000, BestCombo = 999, PlayerLevel = 30, Finished = true };
            Assert.IsFalse(CharacterUnlocks.IsUnlocked(tbot, save, NoEntitlements.Instance));
            Assert.IsFalse(CharacterUnlocks.IsUnlocked(tbot, save, null));
            var store = new FakeStore();
            store.Owned.Add(StoreCatalog.AstroFox);
            Assert.IsFalse(CharacterUnlocks.IsUnlocked(tbot, save, store), "owning one product doesn't unlock another");
            store.Owned.Add(tbot.UnlockId);
            Assert.IsTrue(CharacterUnlocks.IsUnlocked(tbot, save, store));
        }

        [Test]
        public void KungFuKidsAreSoldAloneOrAsABundle()
        {
            var kungFu = new[] { "XIAOMAO", "XIONG", "JIANTOU", "CI", "DASHI" };
            var bundle = StoreCatalog.Get(StoreCatalog.KungFuPack);
            Assert.IsTrue(bundle.IsBundle);
            CollectionAssert.AreEquivalent(kungFu, bundle.CharacterIds);
            CollectionAssert.AllItemsAreUnique(StoreCatalog.All.Select(p => p.Id));
            foreach (var p in StoreCatalog.All)
                foreach (var id in p.CharacterIds)
                    Assert.AreEqual(id, CharacterCatalog.Get(id).Id, p.Id + " names an unknown kid " + id);

            var save = new SaveData();
            var store = new FakeStore();
            store.Owned.Add(StoreCatalog.Ci);
            Assert.IsTrue(CharacterUnlocks.IsUnlocked(CharacterCatalog.Get("CI"), save, store), "bought alone");
            Assert.IsFalse(CharacterUnlocks.IsUnlocked(CharacterCatalog.Get("DASHI"), save, store));

            store.Owned.Add(StoreCatalog.KungFuPack);
            foreach (var id in kungFu)
                Assert.IsTrue(CharacterUnlocks.IsUnlocked(CharacterCatalog.Get(id), save, store), id + " comes with the bundle");
            Assert.IsFalse(CharacterUnlocks.IsUnlocked(CharacterCatalog.Get("TBOT"), save, store), "the bundle is only the Kung Fu kids");
            StringAssert.Contains("Kung Fu Pack", CharacterUnlocks.HowToUnlock(CharacterCatalog.Get("XIONG")));
        }

        [Test]
        public void YouStartWithNikoKokoAndPinkNiko()
        {
            // Niko and Koko are the game's two main characters; everyone else is earned or bought.
            var free = CharacterCatalog.All.Where(c => CharacterUnlocks.IsUnlocked(c, new SaveData(), NoEntitlements.Instance))
                .Select(c => c.Id).ToArray();
            CollectionAssert.AreEquivalent(new[] { "NIKO", "KOALA", "NIKOPINK" }, free);
            Assert.AreEqual("NIKO", CharacterCatalog.DefaultId);
            Assert.AreEqual("Koko", CharacterCatalog.Get("KOALA").Name);
            // The main characters (title screen, key art) are both free and set up from a model.
            CollectionAssert.AreEqual(new[] { "NIKO", "KOALA" }, MainCharacters.All);
            foreach (var id in MainCharacters.All)
            {
                Assert.AreEqual(UnlockKind.Free, CharacterCatalog.Get(id).Unlock, id);
                Assert.IsTrue(CharacterCatalog.Get(id).HasModel, id);
            }
        }

        [Test]
        public void EachAchievementUnlocksAtMostOneKid()
        {
            var ids = CharacterCatalog.All.Where(c => c.Unlock == UnlockKind.Achievement).Select(c => c.UnlockId).ToArray();
            CollectionAssert.AllItemsAreUnique(ids);
            foreach (var id in ids) Assert.IsNotNull(Achievements.All.FirstOrDefault(a => a.Id == id), id);
        }

        [Test]
        public void ALockedChoiceFallsBackToTheDefault()
        {
            // An edited settings file can name a locked character; it isn't used.
            Assert.AreEqual(CharacterCatalog.DefaultId, CharacterUnlocks.Playable("TBOT", new SaveData(), NoEntitlements.Instance).Id);
            Assert.AreEqual(CharacterCatalog.DefaultId, CharacterUnlocks.Playable("SPACEBADGE", new SaveData(), NoEntitlements.Instance).Id);
            Assert.AreEqual(CharacterCatalog.DefaultId, CharacterUnlocks.Playable("FOX", new SaveData(), NoEntitlements.Instance).Id);
            Assert.AreEqual("KOALA", CharacterUnlocks.Playable("KOALA", new SaveData(), NoEntitlements.Instance).Id);
            Assert.AreEqual("Available in the store", CharacterUnlocks.HowToUnlock(CharacterCatalog.Get("NIKOPOLKA")));
            StringAssert.StartsWith("Earn a secret", CharacterUnlocks.HowToUnlock(CharacterCatalog.Get("NIKOSUN")), "hidden achievements stay secret");
        }

        [Test]
        public void PetsHaveSafeIdsAndSourcesThatExist()
        {
            CollectionAssert.AllItemsAreUnique(PetCatalog.All.Select(p => p.Id));
            Assert.IsTrue(PetCatalog.All[0].IsNone, "no pet comes first and is the default");
            foreach (var p in PetCatalog.All.Where(p => !p.IsNone))
            {
                StringAssert.IsMatch("^[A-Z][A-Z0-9_]{1,15}$", p.Id);
                StringAssert.IsMatch("^[A-Za-z0-9_]{1,32}$", p.Source);
                Assert.That(p.Height, Is.InRange(0.1f, 2f), p.Id);
                FileAssert.Exists(System.IO.Path.Combine(RepoRoot(), PetCatalog.SourceFolder, p.Source + ".prefab"), p.Id);
            }
            Assert.AreEqual("Biscuit the dog", PetCatalog.Get("DOG").Label);
        }

        [Test]
        public void PetsCycleAndRejectUnknownIds()
        {
            Assert.AreEqual(PetCatalog.NoneId, PetCatalog.Normalize("../../Resources/evil"));
            Assert.AreEqual(PetCatalog.All[1].Id, PetCatalog.Next(PetCatalog.NoneId).Id);
            Assert.AreEqual(PetCatalog.NoneId, PetCatalog.Next(PetCatalog.All[PetCatalog.All.Length - 1].Id).Id, "wraps round");
            Assert.AreEqual(PetCatalog.NoneId, SaveCodec.ReadSettings("{}").Pet);
            Assert.AreEqual("DOG", SaveCodec.ReadSettings(SaveCodec.WriteSettings(new SettingsData { Pet = "DOG" })).Pet);
            Assert.AreEqual(PetCatalog.NoneId, SaveCodec.ReadSettings("{\"pet\":\"Dog_001\"}").Pet);
        }

        private static string RepoRoot()
        {
            var dir = new System.IO.DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !System.IO.Directory.Exists(System.IO.Path.Combine(dir.FullName, "Assets"))) dir = dir.Parent;
            if (dir == null) Assert.Inconclusive("Can't find the project folder.");
            return dir.FullName;
        }

        [Test]
        public void HexColoursDecode()
        {
            var c = Rgb.Hex(0xFF8000);
            Assert.AreEqual(1f, c.R, 1e-6);
            Assert.AreEqual(128f / 255f, c.G, 1e-6);
            Assert.AreEqual(0f, c.B, 1e-6);
        }

        [Test]
        public void CharacterSettingRoundTripsAndRejectsUnknownIds()
        {
            Assert.AreEqual(CharacterCatalog.DefaultId, SaveCodec.ReadSettings("{}").Character);
            var back = SaveCodec.ReadSettings(SaveCodec.WriteSettings(new SettingsData { Character = "FOX" }));
            Assert.AreEqual("FOX", back.Character);
            Assert.AreEqual(CharacterCatalog.DefaultId, SaveCodec.ReadSettings("{\"character\":\"HACKER\"}").Character);
            Assert.AreEqual(CharacterCatalog.DefaultId, SaveCodec.ReadSettings("{\"character\":42}").Character);
            StringAssert.Contains("\"character\":\"NIKO\"",
                SaveCodec.WriteSettings(new SettingsData { Character = "<script>" }), "unknown IDs are never written");
        }
    
        [Test]
        public void SpaceKidsAreSoldAloneOrAsABundle()
        {
            var space = new[] { "SPACEKID", "ASTROFOX", "SPACEFISH", "TBOT" };
            var bundle = StoreCatalog.Get(StoreCatalog.SpacePack);
            Assert.IsTrue(bundle.IsBundle);
            CollectionAssert.AreEquivalent(space, bundle.CharacterIds);

            var save = new SaveData();
            var store = new FakeStore();
            store.Owned.Add(StoreCatalog.SpacePack);
            foreach (var id in space)
                Assert.IsTrue(CharacterUnlocks.IsUnlocked(CharacterCatalog.Get(id), save, store), id + " comes with the Space Pack");
            Assert.IsFalse(CharacterUnlocks.IsUnlocked(CharacterCatalog.Get("NIKOPOLKA"), save, store), "Polka Niko isn't a space kid");
            Assert.IsFalse(CharacterUnlocks.IsUnlocked(CharacterCatalog.Get("CI"), save, store));
            StringAssert.Contains("Space Pack", CharacterUnlocks.HowToUnlock(CharacterCatalog.Get("TBOT")));
            CollectionAssert.Contains(StoreCatalog.ProductsFor(CharacterCatalog.Get("SPACEFISH")).Select(p => p.Id).ToList(), StoreCatalog.SpacePack);
        }

        [Test]
        public void SpaceFishIsSoldOnItsOwn()
        {
            var fish = CharacterCatalog.Get("SPACEFISH");
            Assert.AreEqual("Space Fish", fish.Name);
            Assert.AreEqual(UnlockKind.Purchase, fish.Unlock);
            Assert.AreEqual(StoreCatalog.SpaceFish, fish.UnlockId);
            var product = StoreCatalog.Get(StoreCatalog.SpaceFish);
            Assert.IsNotNull(product);
            CollectionAssert.AreEqual(new[] { "SPACEFISH" }, product.CharacterIds);
            Assert.IsFalse(CharacterUnlocks.IsUnlocked(fish, new SaveData(), NoEntitlements.Instance));
        }
}
}
