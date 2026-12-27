using System;

namespace HouseFlippin.Core
{
    /// <summary>One number kept for the player on the platform (Steam Stats). Worked out from the save, never stored apart from it.</summary>
    public sealed class StatDef
    {
        /// <summary>The Steam API name, set up in Steamworks > Stats & Achievements > Stats.</summary>
        public string ApiName { get; }
        public string DisplayName { get; }
        private readonly Func<SaveData, long> read;

        public StatDef(string apiName, string displayName, Func<SaveData, long> read)
        {
            ApiName = apiName;
            DisplayName = displayName;
            this.read = read;
        }

        /// <summary>The stat's value for this save, clamped to what a Steam INT stat holds.</summary>
        public int ValueFor(SaveData save)
        {
            if (save == null) return 0;
            long v = read(save);
            return v <= 0 ? 0 : v >= int.MaxValue ? int.MaxValue : (int)v;
        }
    }

    /// <summary>An achievement whose Steam progress bar follows a stat, from 0 up to <see cref="Max"/>.</summary>
    public sealed class AchievementProgress
    {
        public string AchievementId { get; }
        public string StatApiName { get; }
        public int Max { get; }

        public AchievementProgress(string achievementId, string statApiName, int max)
        {
            AchievementId = achievementId;
            StatApiName = statApiName;
            Max = max;
        }
    }

    /// <summary>
    /// The stats sent to Steam. Every value only ever goes up (set each one to "Increment only" in Steamworks):
    /// a lower number, such as the level after New Game, is never sent.
    /// </summary>
    public static class PlayerStats
    {
        public static readonly StatDef[] All =
        {
            new StatDef("TOTAL_FLIPS", "Things flipped", s => s.TotalFlips),
            new StatDef("HIGHEST_LEVEL", "Highest level", s => s.PlayerLevel),
            new StatDef("BEST_COMBO", "Best combo", s => s.BestCombo),
            new StatDef("STAGES_CLEARED", "Story stages cleared", StagesCleared),
            new StatDef("TOTAL_STARS", "Stars earned", s => s.TotalStars),
            new StatDef("BUILDING_KINDS", "Kinds of building flipped", s => BitCount(s.FlippedHouses)),
            new StatDef("BEST_TIME_ATTACK", "Best Time Attack score", s => s.BestTimeAttack),
            new StatDef("BEST_FRENZY", "Best Frenzy score", s => s.BestFrenzy),
            new StatDef("DAILY_GOALS", "Daily Challenge goals beaten", s => s.DailyGoals),
            new StatDef("BEST_DAILY_STREAK", "Longest Daily Challenge streak", s => s.BestDailyStreak),
            new StatDef("ONLINE_WINS", "Online Frenzy wins", s => s.OnlineWins),
            new StatDef("PETS_TAKEN", "Pets taken through a stage", s => s.PetsTakenCount),
            new StatDef("TREES_FLIPPED", "Trees flipped", s => s.TreesFlipped),
            new StatDef("FURNITURE_FLIPPED", "Furniture flipped", s => s.FurnitureFlipped),
        };

        /// <summary>Achievements to link to a stat in Steamworks, so Steam shows how close the player is.</summary>
        public static readonly AchievementProgress[] Progress =
        {
            new AchievementProgress("FLIPS_100", "TOTAL_FLIPS", 100),
            new AchievementProgress("FLIPS_1000", "TOTAL_FLIPS", 1000),
            new AchievementProgress("LEVEL_5", "HIGHEST_LEVEL", 5),
            new AchievementProgress("LEVEL_10", "HIGHEST_LEVEL", 10),
            new AchievementProgress("COMBO_5", "BEST_COMBO", 5),
            new AchievementProgress("SUPERSTAR", "TOTAL_STARS", Achievements.SuperstarStars),
            new AchievementProgress("DAILY_STREAK", "BEST_DAILY_STREAK", Achievements.StreakDays),
            new AchievementProgress("TIME_ATTACK", "BEST_TIME_ATTACK", (int)Achievements.TimeAttackScore),
            new AchievementProgress("FRENZY", "BEST_FRENZY", (int)Achievements.FrenzyScore),
            new AchievementProgress("COMBO_15", "BEST_COMBO", Achievements.BigCombo),
            new AchievementProgress("PET_PARADE", "PETS_TAKEN", PetCatalog.All.Length - 1),
            new AchievementProgress("STREAK_3", "BEST_DAILY_STREAK", Achievements.ShortStreakDays),
            new AchievementProgress("TIDY_ROOM", "FURNITURE_FLIPPED", Achievements.FurnitureToFlip),
            new AchievementProgress("TREES", "TREES_FLIPPED", Achievements.TreesToFlip),
        };

        public static StatDef Find(string apiName)
        {
            foreach (var s in All) if (s.ApiName == apiName) return s;
            return null;
        }

        private static long StagesCleared(SaveData s)
        {
            int n = 0;
            foreach (float t in s.BestTimes) if (t > 0f) n++;
            return n;
        }

        private static long BitCount(long bits)
        {
            int n = 0;
            for (ulong b = (ulong)bits; b != 0; b &= b - 1) n++;
            return n;
        }
    }
}
