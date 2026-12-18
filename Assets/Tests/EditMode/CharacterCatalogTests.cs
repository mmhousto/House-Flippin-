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
