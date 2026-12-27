using System;

namespace HouseFlippin.Core
{
    public enum RunMode
    {
        /// <summary>From the starting house at Lv 1, 3 minutes.</summary>
        TimeAttack,
        /// <summary>From Level 4 (The Whole Block) at Lv 4, 2 minutes, and flipped buildings come back.</summary>
        Frenzy,
        /// <summary>One set of rules a day, the same for everyone.</summary>
        Daily,
    }

    /// <summary>The rules of one timed run: Time Attack, Frenzy or the Daily Challenge.</summary>
    public sealed class RunRules
    {
        public const float FrenzySeconds = 120f;
        /// <summary>Level 4, The Whole Block (stage index 3).</summary>
        public const int FrenzyStartStage = 3;
        public const int FrenzyStartLevel = 4;
        /// <summary>Seconds before a flipped building goes back where it was, in Frenzy and the Daily Challenge.</summary>
        public const float RespawnSeconds = 15f;

        public RunMode Mode { get; }
        public float Seconds { get; }
        /// <summary>The story stage the run starts in (0 = the starting house).</summary>
        public int StartStage { get; }
        /// <summary>The player's level at the start, before the Giant twist.</summary>
        public int StartLevel { get; }
        public Twist Twists { get; }
        /// <summary>Seconds before flipped buildings come back; 0 = they stay flipped.</summary>
        public float RespawnAfter { get; }
        /// <summary>Daily Challenge: flips to beat the day's goal (0 = no goal).</summary>
        public int FlipGoal { get; }
        /// <summary>Daily Challenge: days since 1 January 2000 (UTC).</summary>
        public int Day { get; }
        /// <summary>Online Frenzy: other players share the town, and the host keeps the clock and the scores.</summary>
        public bool Online { get; }

        public RunRules(RunMode mode, float seconds, int startStage, int startLevel, Twist twists, float respawnAfter, int flipGoal = 0, int day = 0, bool online = false)
        {
            Online = online;
            Mode = mode;
            Seconds = seconds > 0f && !float.IsInfinity(seconds) ? seconds : TimeAttackRun.DefaultSeconds;
            StartStage = Math.Max(0, startStage);
            StartLevel = Math.Max(1, startLevel);
            Twists = HouseFlippin.Core.Twists.Normalize(twists);
            RespawnAfter = Math.Max(0f, respawnAfter);
            FlipGoal = Math.Max(0, flipGoal);
            Day = Math.Max(0, day);
        }

        public static RunRules TimeAttack(float seconds, Twist twists) =>
            new RunRules(RunMode.TimeAttack, seconds, 0, 1, twists, 0f);

        public static RunRules Frenzy(Twist twists) =>
            new RunRules(RunMode.Frenzy, FrenzySeconds, FrenzyStartStage, FrenzyStartLevel, twists, RespawnSeconds);

        /// <summary>Online Frenzy: the same rules as Frenzy, no twists, against up to three other players.</summary>
        public static RunRules OnlineFrenzy() =>
            new RunRules(RunMode.Frenzy, FrenzySeconds, FrenzyStartStage, FrenzyStartLevel, Twist.None, RespawnSeconds, online: true);

        public bool Has(Twist twist) => (Twists & twist) != 0;

        /// <summary>Player levels to add at the start: up to the start level, plus the Giant twist.</summary>
        public int ExtraLevels => StartLevel - 1 + (Has(Twist.Giant) ? HouseFlippin.Core.Twists.GiantLevels : 0);

        /// <summary>
        /// Whether the score counts for the best score and the leaderboards. Twists you pick make it easier, so
        /// those runs are just for fun; the Daily Challenge's twists are the same for everyone.
        /// </summary>
        public bool Ranked => !Online && (Mode == RunMode.Daily || Twists == Twist.None);

        public string Title => Online ? "Online Frenzy" : Mode == RunMode.Frenzy ? "Frenzy" : Mode == RunMode.Daily ? "Daily Challenge" : "Time Attack";

        /// <summary>The leaderboard the score goes to (Daily: the daily board, reset by Game Center each day).</summary>
        public string LeaderboardId => Mode == RunMode.Frenzy ? Leaderboards.Frenzy : Mode == RunMode.Daily ? Leaderboards.Daily : Leaderboards.TimeAttack;
    }
}
