using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class CreditsTests
    {
        [Test]
        public void TheDeveloperAndPublisherComeFirst()
        {
            var first = Credits.Sections[0].Lines;
            CollectionAssert.Contains(first, "Game Developer: Morgan Houston");
            CollectionAssert.Contains(first, "Publisher: MM's Gaming Community LLC");
        }

        [Test]
        public void TheAudioIsCreditedToItsMakers()
        {
            string all = string.Join("\n", Credits.Sections.SelectMany(s => s.Lines));
            StringAssert.Contains("Cyberwave-Orchestra", all);
            StringAssert.Contains("Universfield", all);
            StringAssert.Contains("Pixabay", all);
            StringAssert.Contains("SKULLVERTEX", all);
            StringAssert.Contains("VenCreations", all);
            StringAssert.Contains("Ferocious Industries", all);
        }

        [Test]
        public void EveryPageFitsTheScreen()
        {
            foreach (var s in Credits.Sections)
            {
                Assert.IsFalse(string.IsNullOrEmpty(s.Title));
                Assert.LessOrEqual(s.Lines.Length, 8, s.Title + " has too many lines for one page");
                Assert.IsFalse(s.Lines.Any(l => l.Contains("<")), s.Title + ": plain text only");
            }
        }
    }
}
