using System;
using System.Collections.Generic;

namespace HouseFlippin.Core
{
    /// <summary>Optional rule changes for Time Attack and Frenzy (and picked by the Daily Challenge). Can be combined.</summary>
    [Flags]
    public enum Twist
    {
        None = 0,
        LowGravity = 1,
        Speedy = 2,
        Bouncy = 4,
        MegaFlips = 8,
        Giant = 16,
    }

    public sealed class TwistDef
    {
        public Twist Twist { get; }
        public string Name { get; }
        public string Description { get; }
        /// <summary>Story Mode stars needed to use it in Time Attack and Frenzy.</summary>
        public int StarsToUnlock { get; }

        public TwistDef(Twist twist, string name, string description, int starsToUnlock)
        {
            Twist = twist; Name = name; Description = description; StarsToUnlock = starsToUnlock;
        }
    }

    /// <summary>The twists, what they change, and how many stars unlock each.</summary>
    public static class Twists
    {
        /// <summary>Gravity for everything (the player and flipped buildings) is multiplied by this.</summary>
        public const float LowGravityScale = 0.4f;
        /// <summary>Walking and running speed.</summary>
        public const float SpeedyScale = 1.5f;
        /// <summary>Bounciness of flipped things (0-1).</summary>
        public const float Bounciness = 0.85f;
        /// <summary>Flip force.</summary>
        public const float MegaFlipScale = 1.8f;
        /// <summary>Extra player levels at the start.</summary>
        public const int GiantLevels = 3;

        public static readonly TwistDef[] All =
        {
            new TwistDef(Twist.LowGravity, "Low Gravity", "Everything floats. Jump high, flip far.", 3),
            new TwistDef(Twist.Speedy, "Speedy", "Run half as fast again.", 8),
            new TwistDef(Twist.Bouncy, "Bouncy", "Flipped things bounce like rubber.", 15),
            new TwistDef(Twist.MegaFlips, "Mega Flips", "Flips launch nearly twice as hard.", 24),
            new TwistDef(Twist.Giant, "Giant", $"Start {GiantLevels} levels bigger.", 34),
        };

        public static TwistDef Find(Twist twist)
        {
            foreach (var t in All) if (t.Twist == twist) return t;
            return null;
        }

        /// <summary>Only the bits that are real twists.</summary>
        public static Twist Normalize(Twist twists)
        {
            var known = Twist.None;
            foreach (var t in All) known |= t.Twist;
            return twists & known;
        }

        public static bool IsUnlocked(Twist twist, int stars)
        {
            var def = Find(twist);
            return def != null && stars >= def.StarsToUnlock;
        }

        /// <summary>The twists in the set that the player has unlocked with this many stars.</summary>
        public static Twist Unlocked(Twist twists, int stars)
        {
            var result = Twist.None;
            foreach (var t in All)
                if ((twists & t.Twist) != 0 && stars >= t.StarsToUnlock) result |= t.Twist;
            return result;
        }

        /// <summary>"Low Gravity + Bouncy", or "No twists".</summary>
        public static string Label(Twist twists)
        {
            var names = new List<string>();
            foreach (var t in All) if ((twists & t.Twist) != 0) names.Add(t.Name);
            return names.Count == 0 ? "No twists" : string.Join(" + ", names);
        }

        public static int Count(Twist twists)
        {
            int n = 0;
            foreach (var t in All) if ((twists & t.Twist) != 0) n++;
            return n;
        }
    }
}
