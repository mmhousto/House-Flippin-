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
        public const int StadiumHouseNumber = 22;
        /// <summary>The last building in Story Mode.</summary>
        public const int SkyScraperHouseNumber = 23;
        /// <summary>Superstar: every star in Story Mode (16 stages x 3).</summary>
        public const int SuperstarStars = 48;
        /// <summary>Quick Flip: finish Story Mode in under this many seconds.</summary>
        public const float QuickFlipSeconds = 180f;
        /// <summary>Beat the Clock and Flip Out: score this in one run without twists.</summary>
        public const long TimeAttackScore = 1000000;
        public const long FrenzyScore = 1000000;
        /// <summary>In a Hurry: clear a story stage in under this many seconds.</summary>
        public const float FastClearSeconds = 5f;

        public static bool IsFastClear(float seconds) => seconds > 0f && seconds < FastClearSeconds;

        private static bool HasFastClear(SaveData s)
        {
            if (s.FastClear) return true;
            foreach (float t in s.BestTimes) if (IsFastClear(t)) return true;
            return false;
        }
        public const int StreakDays = 7;

        public static readonly AchievementDef[] All =
        {
            new AchievementDef("FIRST_FLIP", "Do a Flip!", "Flip anything.", false, s => s.TotalFlips >= 1),
            new AchievementDef("FLIPS_100", "Serial Flipper", "Flip 100 things.", false, s => s.TotalFlips >= 100),
            new AchievementDef("FLIPS_1000", "Flip Tycoon", "Flip 1,000 things.", false, s => s.TotalFlips >= 1000),
            new AchievementDef("LEVEL_5", "Growth Spurt", "Reach level 5.", false, s => s.PlayerLevel >= 5),
            new AchievementDef("LEVEL_10", "Big Deal", "Reach level 10.", false, s => s.PlayerLevel >= 10),
            new AchievementDef("COMBO_5", "Chain Reaction", "Flip 5 things in one combo.", false, s => s.BestCombo >= 5),
            new AchievementDef("SPEEDY", "In a Hurry", "Clear a stage in under 5 seconds.", false, HasFastClear),
            new AchievementDef("WHOLE_BLOCK", "Block Party", "Flip every house on the block.", false, s => s.HighestStage > WholeBlockStage),
            new AchievementDef("MANSION", "Lifestyles of the Flipped", "Flip the Mansion.", true, s => s.HasFlippedHouse(MansionHouseNumber)),
            new AchievementDef("FACTORY", "Industrial Revolution", "Flip the Factory.", false, s => s.HasFlippedHouse(FactoryHouseNumber)),
            new AchievementDef("STADIUM", "Home Field Disadvantage", "Flip the Stadium.", false, s => s.HasFlippedHouse(StadiumHouseNumber)),
            // The SkyScraper is the last and biggest building: hidden, so the finale isn't spoiled.
            new AchievementDef("SKYSCRAPER", "Top of the World", "Flip the SkyScraper, the biggest building in town.", true, s => s.HasFlippedHouse(SkyScraperHouseNumber)),
            new AchievementDef("FINISHED", "City Flipped", "Finish Story Mode.", false, s => s.Finished),
            new AchievementDef("QUICK_FLIP", "Quick Flip", "Finish Story Mode in under 3 minutes.", false, s => s.BestStoryTime > 0f && s.BestStoryTime < QuickFlipSeconds),
            new AchievementDef("SUPERSTAR", "Superstar", $"Earn all {SuperstarStars} stars in Story Mode.", false, s => s.TotalStars >= SuperstarStars),
            new AchievementDef("TIME_ATTACK", "Beat the Clock", "Score 1,000,000 in one Time Attack run, without twists.", false, s => s.BestTimeAttack >= TimeAttackScore),
            new AchievementDef("FRENZY", "Flip Out", "Score 1,000,000 in one Frenzy run, without twists.", false, s => s.BestFrenzy >= FrenzyScore),
            new AchievementDef("DAILY_STREAK", "Every Day I'm Flippin'", $"Play the Daily Challenge {StreakDays} days in a row.", false, s => s.BestDailyStreak >= StreakDays),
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
