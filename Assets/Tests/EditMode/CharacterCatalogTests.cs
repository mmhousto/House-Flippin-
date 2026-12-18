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
            Assert.AreEqual(CharacterCatalog.DefaultId, CharacterCatalog.Normalize("nova"), "IDs are case-sensitive");
            Assert.AreEqual(CharacterCatalog.DefaultId, CharacterCatalog.Normalize("../../evil"));
            Assert.AreEqual("NOVA", CharacterCatalog.Normalize("NOVA"));
            Assert.AreEqual(0, CharacterCatalog.IndexOf("nope"));
        }

        [Test]
        public void ModelsAreSafeFileNamesThatExist()
        {
            Assert.IsFalse(CharacterCatalog.Get(CharacterCatalog.DefaultId).HasModel, "the default is the robot, which is always there");
            Assert.IsTrue(CharacterCatalog.All.Any(c => c.HasModel));
            foreach (var c in CharacterCatalog.All.Where(c => c.HasModel))
            {
                StringAssert.IsMatch("^[A-Za-z0-9_]{1,32}$", c.Model, c.Id);
                FileAssert.Exists(System.IO.Path.Combine(RepoRoot(), CharacterCatalog.ModelFolder, c.Model + ".fbx"), c.Id);
            }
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
            var back = SaveCodec.ReadSettings(SaveCodec.WriteSettings(new SettingsData { Character = "BRICK" }));
            Assert.AreEqual("BRICK", back.Character);
            Assert.AreEqual(CharacterCatalog.DefaultId, SaveCodec.ReadSettings("{\"character\":\"HACKER\"}").Character);
            Assert.AreEqual(CharacterCatalog.DefaultId, SaveCodec.ReadSettings("{\"character\":42}").Character);
            StringAssert.Contains("\"character\":\"FLIP\"",
                SaveCodec.WriteSettings(new SettingsData { Character = "<script>" }), "unknown IDs are never written");
        }
    }
}
