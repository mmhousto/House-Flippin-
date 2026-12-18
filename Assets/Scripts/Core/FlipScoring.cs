using System;

namespace HouseFlippin.Core
{
    /// <summary>How much XP a flip is worth, and how big the player must be to flip something.</summary>
    public static class FlipScoring
    {
        /// <summary>XP per unit of Rigidbody mass for a first flip.</summary>
        public const float XpPerMass = 10f;
        /// <summary>Each time an object is flipped again it is worth this fraction of the time before.</summary>
        public const float RepeatFactor = 0.5f;
        /// <summary>XP per second left on the clock when a stage is cleared.</summary>
        public const float TimeBonusPerSecond = 5f;

        /// <summary>XP for a flip of an object of <paramref name="mass"/>.</summary>
        /// <param name="timesFlippedBefore">0 for the first flip of this object.</param>
        /// <param name="comboMultiplier">From <see cref="ComboTracker"/>; 1 for no combo.</param>
        public static int XpForFlip(float mass, int timesFlippedBefore, float comboMultiplier)
        {
            if (float.IsNaN(mass) || mass < 0f) mass = 0f;
            if (timesFlippedBefore < 0) timesFlippedBefore = 0;
            if (float.IsNaN(comboMultiplier) || comboMultiplier < 1f) comboMultiplier = 1f;
            double xp = mass * XpPerMass * Math.Pow(RepeatFactor, Math.Min(timesFlippedBefore, 30)) * comboMultiplier;
            return (int)Math.Max(1, Math.Min(int.MaxValue / 4, Math.Round(xp)));
        }

        /// <summary>Bonus XP for clearing a stage with time to spare.</summary>
        public static int TimeBonus(float secondsLeft)
        {
            if (float.IsNaN(secondsLeft) || float.IsInfinity(secondsLeft) || secondsLeft <= 0f) return 0;
            return (int)Math.Round(secondsLeft * TimeBonusPerSecond);
        }

        /// <summary>
        /// The player level needed to flip an object of <paramref name="objectMass"/>,
        /// given the player's current mass and level and how much their mass grows per level.
        /// Returns the current level if they can already flip it.
        /// </summary>
        public static int LevelNeeded(float playerMass, int playerLevel, float objectMass, float massMultiplierPerLevel)
        {
            if (playerLevel < 1) playerLevel = 1;
            if (objectMass <= playerMass) return playerLevel;
            if (playerMass <= 0f || massMultiplierPerLevel <= 1f) return int.MaxValue;
            int levels = (int)Math.Ceiling(Math.Log(objectMass / playerMass) / Math.Log(massMultiplierPerLevel) - 1e-6);
            return playerLevel + Math.Max(1, levels);
        }
    }

    /// <summary>Flips in quick succession build a combo that multiplies their XP.</summary>
    public sealed class ComboTracker
    {
        public const float DefaultWindowSeconds = 4f;
        public const float StepPerFlip = 0.5f;
        public const float MaxMultiplier = 3f;

        private readonly float _window;
        private float _lastFlipTime = float.NegativeInfinity;

        public ComboTracker(float windowSeconds = DefaultWindowSeconds)
        {
            _window = windowSeconds > 0f ? windowSeconds : DefaultWindowSeconds;
        }

        /// <summary>Flips in the current chain, including the latest one. 0 before any flip.</summary>
        public int Count { get; private set; }

        /// <summary>1 for a single flip, then +0.5 per chained flip, up to 3.</summary>
        public float Multiplier => Count <= 1 ? 1f : Math.Min(MaxMultiplier, 1f + StepPerFlip * (Count - 1));

        /// <summary>Records a flip at <paramref name="now"/> seconds. Returns the multiplier for it.</summary>
        public float Register(float now)
        {
            Count = now - _lastFlipTime <= _window ? Count + 1 : 1;
            _lastFlipTime = now;
            return Multiplier;
        }

        public void Reset()
        {
            Count = 0;
            _lastFlipTime = float.NegativeInfinity;
        }
    }

    /// <summary>Stops one object being flipped again until its cooldown is over.</summary>
    public sealed class FlipCooldown
    {
        private float _readyAt = float.NegativeInfinity;

        public float Seconds { get; set; }

        public FlipCooldown(float seconds)
        {
            Seconds = seconds;
        }

        public bool IsReady(float now) => now >= _readyAt;

        /// <summary>Seconds until it can be flipped again; 0 when ready.</summary>
        public float Remaining(float now) => IsReady(now) ? 0f : _readyAt - now;

        /// <summary>Starts the cooldown if ready. Returns false (and changes nothing) while cooling down.</summary>
        public bool TryUse(float now)
        {
            if (!IsReady(now)) return false;
            _readyAt = now + Math.Max(0f, Seconds);
            return true;
        }
    }
}
