using System;

namespace HouseFlippin.Core
{
    /// <summary>
    /// One challenge a day, worked out from the date (UTC), so everyone gets the same one with no server:
    /// a start level, a length, one or two twists and a flip goal. Buildings come back, as in Frenzy.
    /// </summary>
    public static class DailyChallenge
    {
        public static readonly DateTime Epoch = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>Stages a daily can start in: the neighborhood up to the first districts.</summary>
        public static readonly int[] StartStages = { 0, 1, 2, 3, 4, 5, 6 };
        public static readonly float[] Lengths = { 90f, 120f, 150f, 180f };
        /// <summary>The goal is one flip per this many seconds.</summary>
        public const float SecondsPerGoalFlip = 6f;

        public static int DayNumber(DateTime utc) => (int)Math.Floor((utc.ToUniversalTime().Date - Epoch).TotalDays);

        public static DateTime DateOf(int day) => Epoch.AddDays(day);

        /// <summary>Today's challenge.</summary>
        public static RunRules Today(DateTime utcNow) => For(DayNumber(utcNow));

        public static RunRules For(int day)
        {
            day = Math.Max(0, day);
            var rng = new Rng((uint)day * 2654435761u ^ 0x5EEDu);
            int stage = StartStages[rng.Next(StartStages.Length)];
            float seconds = Lengths[rng.Next(Lengths.Length)];
            // A start level that fits the stage, as if the story had been played up to it.
            int level = 1 + stage;

            var twists = Twist.None;
            int count = rng.Next(4) == 0 ? 2 : 1; // a double twist one day in four
            while (Twists.Count(twists) < count)
                twists |= Twists.All[rng.Next(Twists.All.Length)].Twist;

            int goal = (int)Math.Round(seconds / SecondsPerGoalFlip);
            return new RunRules(RunMode.Daily, seconds, stage, level, twists, RunRules.RespawnSeconds, goal, day);
        }

        /// <summary>A small, fixed random generator (xorshift), the same on every platform and runtime.</summary>
        private struct Rng
        {
            private uint state;

            public Rng(uint seed)
            {
                state = seed == 0 ? 0x9E3779B9u : seed;
                for (int i = 0; i < 4; i++) NextUInt();
            }

            public uint NextUInt()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return state;
            }

            public int Next(int max) => max <= 1 ? 0 : (int)(NextUInt() % (uint)max);
        }
    }
}
