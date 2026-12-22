using System.Collections.Generic;

namespace HouseFlippin.Core
{
    /// <summary>One achievement. <see cref="Id"/> is also its API name on Steam.</summary>
    public sealed class AchievementDef
    {
        public readonly string Id;
        public readonly string Name;
        public readonly string Description;
        /// <summary>Hidden achievements show as "???" until earned.</summary>
        public readonly bool Hidden;
        private readonly System.Func<SaveData, bool> earned;

        public AchievementDef(string id, string name, string description, bool hidden, System.Func<SaveData, bool> earned)
        {
            Id = id;
            Name = name;
            Description = description;
            Hidden = hidden;
            this.earned = earned;
        }

        public bool IsEarned(SaveData save) => save != null && earned(save);
    }

    /// <summary>
    /// The game's achievements, worked out from the save's lifetime stats so they can't be missed
    /// (earning one again after a reload is harmless). A Steam backend only has to mirror the IDs.
    /// </summary>
    public static class Achievements
    {
        public const int MansionHouseNumber = 18;
        public const int WholeBlockStage = 3;
        public const int FactoryHouseNumber = 21;
        public const int SkyScraperHouseNumber = 22;
        /// <summary>The last building in Story Mode.</summary>
        public const int StadiumHouseNumber = 23;

        public static readonly AchievementDef[] All =
        {
            new AchievementDef("FIRST_FLIP", "Do a Flip!", "Flip anything.", false, s => s.TotalFlips >= 1),
            new AchievementDef("FLIPS_100", "Serial Flipper", "Flip 100 things.", false, s => s.TotalFlips >= 100),
            new AchievementDef("FLIPS_1000", "Flip Tycoon", "Flip 1,000 things.", false, s => s.TotalFlips >= 1000),
            new AchievementDef("LEVEL_5", "Growth Spurt", "Reach level 5.", false, s => s.PlayerLevel >= 5),
            new AchievementDef("LEVEL_10", "Big Deal", "Reach level 10.", false, s => s.PlayerLevel >= 10),
            new AchievementDef("COMBO_5", "Chain Reaction", "Flip 5 things in one combo.", false, s => s.BestCombo >= 5),
            new AchievementDef("SPEEDY", "In a Hurry", "Clear a stage with half its time left.", false, s => s.FastClear),
            new AchievementDef("WHOLE_BLOCK", "Block Party", "Flip every house on the block.", false, s => s.HighestStage > WholeBlockStage),
            new AchievementDef("MANSION", "Lifestyles of the Flipped", "Flip the Mansion.", true, s => s.HasFlippedHouse(MansionHouseNumber)),
            new AchievementDef("FACTORY", "Industrial Revolution", "Flip the Factory.", false, s => s.HasFlippedHouse(FactoryHouseNumber)),
            new AchievementDef("SKYSCRAPER", "Top of the World", "Flip the SkyScraper.", false, s => s.HasFlippedHouse(SkyScraperHouseNumber)),
            // The Stadium is the last and biggest building: hidden, so the finale isn't spoiled.
            new AchievementDef("STADIUM", "Home Field Disadvantage", "Flip the Stadium, the biggest building in town.", true, s => s.HasFlippedHouse(StadiumHouseNumber)),
            new AchievementDef("FINISHED", "Neighborhood Flipped", "Finish Story Mode.", false, s => s.Finished),
        };

        public static AchievementDef Find(string id)
        {
            foreach (var a in All) if (a.Id == id) return a;
            return null;
        }

        public static bool IsKnown(string id) => Find(id) != null;

        /// <summary>
        /// Adds every achievement the save now qualifies for to <see cref="SaveData.Achievements"/>
        /// and returns just the new ones, in definition order.
        /// </summary>
        public static List<AchievementDef> Update(SaveData save)
        {
            var added = new List<AchievementDef>();
            if (save == null) return added;
            foreach (var a in All)
            {
                if (save.HasAchievement(a.Id) || !a.IsEarned(save)) continue;
                save.AddAchievement(a.Id);
                added.Add(a);
            }
            return added;
        }
    }
}
