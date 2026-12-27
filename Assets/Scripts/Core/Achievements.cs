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
        /// <summary>Points on Game Center, and Gamerscore on Xbox (a multiple of 5; all of them add up to 1,000).</summary>
        public readonly int Points;
        private readonly System.Func<SaveData, bool> earned;

        public AchievementDef(string id, string name, string description, bool hidden, int points, System.Func<SaveData, bool> earned)
        {
            Points = points;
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
        /// <summary>Flip Habit: the Daily Challenge this many days in a row.</summary>
        public const int ShortStreakDays = 3;
        /// <summary>Goal Digger: the Daily Challenge goal beaten on this many days.</summary>
        public const int DailyGoalDays = 5;
        /// <summary>Down with Trees.</summary>
        public const int TreesToFlip = 10;
        /// <summary>Domino Effect: this many flips in one combo.</summary>
        public const int BigCombo = 15;
        /// <summary>Photo Finish: clear a story stage with less than this many seconds left.</summary>
        public const float PhotoFinishSeconds = 1f;

        public static bool IsPhotoFinish(float secondsLeft) => secondsLeft > 0f && secondsLeft < PhotoFinishSeconds;

        /// <summary>Every twist at once (Total Chaos).</summary>
        public static bool HasEveryTwist(Twist twists)
        {
            if (Twists.All.Length == 0) return false;
            foreach (var t in Twists.All) if ((twists & t.Twist) == 0) return false;
            return true;
        }

        /// <summary>
        /// True if this player won the final standings outright: the most points (more than 0), no tie,
        /// against at least one other player. <paramref name="players"/> is how many were in the match.
        /// </summary>
        public static bool IsOnlineWin(IReadOnlyList<OnlinePlayer> standings, ulong myKey, out int players)
        {
            players = 0;
            if (standings == null || myKey == 0) return false;
            OnlinePlayer me = null;
            long bestOther = long.MinValue;
            foreach (var p in standings)
            {
                if (p == null || p.Waiting) continue;
                players++;
                if (p.Key == myKey) me = p;
                else if (p.Score > bestOther) bestOther = p.Score;
            }
            if (me == null) { players = 0; return false; } // not in the match: it isn't this player's
            return players >= 2 && me.Score > 0 && me.Score > bestOther;
        }

        public static readonly AchievementDef[] All =
        {
            new AchievementDef("FIRST_FLIP", "Do a Flip!", "Flip anything.", false, 5, s => s.TotalFlips >= 1),
            new AchievementDef("FLIPS_100", "Serial Flipper", "Flip 100 things.", false, 10, s => s.TotalFlips >= 100),
            new AchievementDef("FLIPS_1000", "Flip Tycoon", "Flip 1,000 things.", false, 25, s => s.TotalFlips >= 1000),
            new AchievementDef("LEVEL_5", "Growth Spurt", "Reach level 5.", false, 10, s => s.PlayerLevel >= 5),
            new AchievementDef("LEVEL_10", "Big Deal", "Reach level 10.", false, 15, s => s.PlayerLevel >= 10),
            new AchievementDef("COMBO_5", "Chain Reaction", "Flip 5 things in one combo.", false, 10, s => s.BestCombo >= 5),
            new AchievementDef("SPEEDY", "In a Hurry", "Clear a stage in under 5 seconds.", false, 20, HasFastClear),
            new AchievementDef("WHOLE_BLOCK", "Block Party", "Flip every house on the block.", false, 15, s => s.HighestStage > WholeBlockStage),
            new AchievementDef("MANSION", "Lifestyles of the Flipped", "Flip the Mansion.", true, 20, s => s.HasFlippedHouse(MansionHouseNumber)),
            new AchievementDef("FACTORY", "Industrial Revolution", "Flip the Factory.", false, 20, s => s.HasFlippedHouse(FactoryHouseNumber)),
            new AchievementDef("STADIUM", "Home Field Disadvantage", "Flip the Stadium.", false, 25, s => s.HasFlippedHouse(StadiumHouseNumber)),
            // The SkyScraper is the last and biggest building: hidden, so the finale isn't spoiled.
            new AchievementDef("SKYSCRAPER", "Top of the World", "Flip the SkyScraper, the biggest building in town.", true, 30, s => s.HasFlippedHouse(SkyScraperHouseNumber)),
            new AchievementDef("FINISHED", "City Flipped", "Finish Story Mode.", false, 50, s => s.Finished),
            new AchievementDef("QUICK_FLIP", "Quick Flip", "Finish Story Mode in under 3 minutes.", false, 75, s => s.BestStoryTime > 0f && s.BestStoryTime < QuickFlipSeconds),
            new AchievementDef("SUPERSTAR", "Superstar", $"Earn all {SuperstarStars} stars in Story Mode.", false, 100, s => s.TotalStars >= SuperstarStars),
            new AchievementDef("TIME_ATTACK", "Beat the Clock", "Score 1,000,000 in one Time Attack run, without twists.", false, 25, s => s.BestTimeAttack >= TimeAttackScore),
            new AchievementDef("FRENZY", "Flip Out", "Score 1,000,000 in one Frenzy run, without twists.", false, 25, s => s.BestFrenzy >= FrenzyScore),
            new AchievementDef("DAILY_STREAK", "Every Day I'm Flippin'", $"Play the Daily Challenge {StreakDays} days in a row.", false, 40, s => s.BestDailyStreak >= StreakDays),

            // The hard ones: niche, long or skilful.
            new AchievementDef("COMBO_15", "Domino Effect", $"Flip {BigCombo} things in one combo.", false, 50, s => s.BestCombo >= BigCombo),
            new AchievementDef("PHOTO_FINISH", "Photo Finish", "Clear a stage with less than 1 second left.", true, 50, s => s.PhotoFinish),
            new AchievementDef("PET_PARADE", "Pet Parade", "Clear a stage with each of the five pets.", false, 50, s => s.PetsTakenCount >= PetCatalog.All.Length - 1),
            new AchievementDef("ALL_TWISTS", "Total Chaos", "Finish a Time Attack or Frenzy run with all five twists on.", false, 50, s => s.AllTwistsRun),
            new AchievementDef("TA_SKYSCRAPER", "Skyline Sprint", "Flip the SkyScraper in one Time Attack run, without twists.", false, 100, s => s.TimeAttackSkyScraper),
            new AchievementDef("STREAK_3", "Flip Habit", $"Play the Daily Challenge {ShortStreakDays} days in a row.", false, 15, s => s.BestDailyStreak >= ShortStreakDays),
            new AchievementDef("DAILY_GOALS_5", "Goal Digger", $"Beat the Daily Challenge goal on {DailyGoalDays} days.", false, 30, s => s.DailyGoals >= DailyGoalDays),
            new AchievementDef("ONLINE_WIN", "King of the Block", "Win an Online Frenzy match.", false, 50, s => s.OnlineWins >= 1),
            new AchievementDef("FULL_HOUSE", "Full House", "Play an Online Frenzy match to the end with 4 players.", false, 50, s => s.FullHouseMatch || s.FullHouseWin),

            // Quick ones on the way: flip a few everyday things.
            new AchievementDef("CAR", "Car Flippin'", "Flip a car.", false, 10, s => s.HasFlipped(FlipKind.Car)),
            new AchievementDef("TREES", "Down with Trees", $"Flip {TreesToFlip} trees.", false, 15, s => s.TreesFlipped >= TreesToFlip),
            new AchievementDef("TABLE", "Table Flippin'", "Flip a table.", false, 10, s => s.HasFlipped(FlipKind.Table)),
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
