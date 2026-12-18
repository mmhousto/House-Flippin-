using System;

namespace HouseFlippin.Core
{
    /// <summary>
    /// How much XP each player level needs. Level 1 needs <see cref="BaseXp"/>,
    /// and each level after that needs <see cref="Growth"/> times the one before.
    /// </summary>
    public readonly struct LevelCurve
    {
        public readonly int BaseXp;
        public readonly float Growth;
        public readonly int MaxLevel;

        public LevelCurve(int baseXp, float growth, int maxLevel)
        {
            BaseXp = baseXp < 1 ? 1 : baseXp;
            Growth = growth < 1f ? 1f : growth;
            MaxLevel = maxLevel < 1 ? 1 : maxLevel;
        }

        /// <summary>
        /// Doubles each level, in step with the player's mass doubling, so it always
        /// takes about three flips of things your own size to level up
        /// (a flip is worth 10 XP per unit of mass; the player starts at mass 9).
        /// </summary>
        public static LevelCurve Default => new LevelCurve(baseXp: 250, growth: 2f, maxLevel: 30);

        /// <summary>XP needed to go from <paramref name="level"/> to the next level.</summary>
        public int XpToNext(int level)
        {
            if (level < 1) level = 1;
            double xp = BaseXp * Math.Pow(Growth, level - 1);
            return xp >= int.MaxValue / 4 ? int.MaxValue / 4 : Math.Max(1, (int)Math.Round(xp));
        }
    }

    /// <summary>The player's level and XP, Hole.io style: flips fill the bar, a full bar levels you up.</summary>
    public sealed class PlayerProgression
    {
        private readonly LevelCurve _curve;

        public int Level { get; private set; } = 1;
        /// <summary>XP earned towards the next level.</summary>
        public int Xp { get; private set; }
        public long TotalXp { get; private set; }

        public PlayerProgression() : this(LevelCurve.Default) { }

        public PlayerProgression(LevelCurve curve)
        {
            _curve = curve;
        }

        public bool IsMaxLevel => Level >= _curve.MaxLevel;
        public int XpToNext => _curve.XpToNext(Level);
        public int XpMissing => IsMaxLevel ? 0 : XpToNext - Xp;

        /// <summary>How full the XP bar is, from 0 to 1.</summary>
        public float Fill => IsMaxLevel ? 1f : (float)Xp / XpToNext;

        /// <summary>Adds XP. Returns how many levels were gained (often 0, sometimes several).</summary>
        public int AddXp(int amount)
        {
            if (amount <= 0) return 0;
            TotalXp += amount;
            if (IsMaxLevel) return 0;

            long xp = (long)Xp + amount;
            int gained = 0;
            while (!IsMaxLevel && xp >= _curve.XpToNext(Level))
            {
                xp -= _curve.XpToNext(Level);
                Level++;
                gained++;
            }
            Xp = IsMaxLevel ? 0 : (int)xp;
            return gained;
        }

        /// <summary>Puts the player back at a saved level and XP (clamped to what the curve allows).</summary>
        public void Restore(int level, int xp, long totalXp)
        {
            Level = Math.Max(1, Math.Min(level, _curve.MaxLevel));
            Xp = IsMaxLevel ? 0 : Math.Max(0, Math.Min(xp, XpToNext - 1));
            TotalXp = Math.Max(0, totalXp);
        }

        /// <summary>Adds exactly the XP needed to reach the next level. Returns the XP added.</summary>
        public int FillToNextLevel()
        {
            int missing = XpMissing;
            AddXp(missing);
            return missing;
        }
    }
}
