using System;

namespace HouseFlippin.Core
{
    /// <summary>How a leaderboard's score reads.</summary>
    public enum ScoreFormat
    {
        /// <summary>A whole number (points, levels, flips).</summary>
        Integer,
        /// <summary>A time, stored in hundredths of a second (Game Center's "elapsed time, hundredths").</summary>
        Centiseconds,
    }

    /// <summary>Where a leaderboard exists.</summary>
    [Flags]
    public enum LeaderboardPlatforms
    {
        GameCenter = 1,
        Steam = 2,
        Both = GameCenter | Steam,
    }

    /// <summary>One leaderboard, with its IDs on each platform.</summary>
    public sealed class LeaderboardDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        /// <summary>True when a bigger score is better; false for times.</summary>
        public bool HigherIsBetter { get; }
        public ScoreFormat Format { get; }
        /// <summary>Leaderboard ID in App Store Connect (Game Center).</summary>
        public string GameCenterId => "houseflippin.leaderboard." + Id.ToLowerInvariant();
        /// <summary>Leaderboard name in Steamworks.</summary>
        public string SteamName { get; }
        public LeaderboardPlatforms Platforms { get; }

        public LeaderboardDef(string id, string name, string description, bool higherIsBetter, ScoreFormat format, string steamName,
            LeaderboardPlatforms platforms = LeaderboardPlatforms.Both)
        {
            Id = id; Name = name; Description = description; HigherIsBetter = higherIsBetter; Format = format; SteamName = steamName;
            Platforms = platforms;
        }

        public bool IsOn(LeaderboardPlatforms platform) => (Platforms & platform) != 0;

        /// <summary>A score as the player reads it.</summary>
        public string FormatScore(long score)
        {
            if (Format == ScoreFormat.Centiseconds)
            {
                if (score < 0) score = 0;
                long totalSeconds = score / 100;
                return $"{totalSeconds / 60}:{totalSeconds % 60:00}.{score % 100:00}";
            }
            return score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>The game's leaderboards, and the scores the save holds for each.</summary>
    public static class Leaderboards
    {
        public const string TimeAttack = "TIME_ATTACK";
        public const string StoryTime = "STORY_TIME";
        public const string HighestLevel = "HIGHEST_LEVEL";
        public const string TotalFlips = "TOTAL_FLIPS";
        public const string Frenzy = "FRENZY";
        /// <summary>Game Center only: a recurring board in App Store Connect that resets every day.</summary>
        public const string Daily = "DAILY";
        /// <summary>Steam only: Steam boards can't reset daily, so Steam ranks Daily Challenge goals beaten, all time.</summary>
        public const string DailyGoals = "DAILY_GOALS";

        public static readonly LeaderboardDef[] All =
        {
            new LeaderboardDef(TimeAttack, "Time Attack", "Most points in one 3-minute Time Attack run.", true, ScoreFormat.Integer, "TimeAttack"),
            new LeaderboardDef(StoryTime, "Fastest Story", "Quickest time to finish Story Mode.", false, ScoreFormat.Centiseconds, "FastestStory"),
            new LeaderboardDef(HighestLevel, "Biggest Kid", "Highest level reached.", true, ScoreFormat.Integer, "HighestLevel"),
            new LeaderboardDef(TotalFlips, "Most Flips", "Things flipped, all time.", true, ScoreFormat.Integer, "TotalFlips"),
            new LeaderboardDef(Frenzy, "Frenzy", "Most points in one 2-minute Frenzy run.", true, ScoreFormat.Integer, "Frenzy"),
            new LeaderboardDef(Daily, "Daily Challenge", "Today's best Daily Challenge scores. Resets every day.", true, ScoreFormat.Integer, "Daily", LeaderboardPlatforms.GameCenter),
            new LeaderboardDef(DailyGoals, "Daily Goals", "Daily Challenge goals beaten, all time.", true, ScoreFormat.Integer, "DailyGoals", LeaderboardPlatforms.Steam),
        };

        /// <summary>The boards on one platform, in screen order.</summary>
        public static LeaderboardDef[] For(LeaderboardPlatforms platform) => Array.FindAll(All, b => b.IsOn(platform));

        public static LeaderboardDef Find(string id)
        {
            foreach (var b in All) if (b.Id == id) return b;
            return null;
        }

        /// <summary>The save's best score for a board, or null if there's nothing to post yet.</summary>
        public static long? BestFromSave(LeaderboardDef board, SaveData save)
        {
            if (board == null || save == null) return null;
            switch (board.Id)
            {
                case TimeAttack: return save.BestTimeAttack > 0 ? save.BestTimeAttack : (long?)null;
                case StoryTime: return save.BestStoryTime > 0f ? ToCentiseconds(save.BestStoryTime) : (long?)null;
                case HighestLevel: return save.PlayerLevel;
                case TotalFlips: return save.TotalFlips > 0 ? save.TotalFlips : (long?)null;
                case Frenzy: return save.BestFrenzy > 0 ? save.BestFrenzy : (long?)null;
                // Only today's: an old day's score would land on today's board.
                case Daily: return null;
                case DailyGoals: return save.DailyGoals > 0 ? save.DailyGoals : (long?)null;
                default: return null;
            }
        }

        public static long ToCentiseconds(float seconds) =>
            float.IsNaN(seconds) || seconds <= 0f ? 0 : (long)Math.Round(Math.Min(seconds, 1e7f) * 100.0);
    }

    /// <summary>Achievement details for the platform stores (Game Center needs points; Steam uses the IDs as API names).</summary>
    public static class AchievementPlatforms
    {
        /// <summary>Achievement ID in App Store Connect (Game Center).</summary>
        public static string GameCenterId(string id) => "houseflippin.achievement." + (id ?? string.Empty).ToLowerInvariant();

        /// <summary>Game Center points (each at most 100, at most 1,000 for the game).</summary>
        public static int Points(string id)
        {
            switch (id)
            {
                case "FIRST_FLIP": return 10;
                case "FLIPS_100": case "LEVEL_5": case "COMBO_5": return 25;
                case "LEVEL_10": case "SPEEDY": case "WHOLE_BLOCK": case "MANSION": return 50;
                case "FLIPS_1000": case "FACTORY": case "STADIUM": return 75;
                case "SKYSCRAPER": case "FINISHED": case "SUPERSTAR": case "QUICK_FLIP": return 100;
                case "TIME_ATTACK": case "FRENZY": return 20;
                case "DAILY_STREAK": return 50;
                default: return 0;
            }
        }
    }
}
