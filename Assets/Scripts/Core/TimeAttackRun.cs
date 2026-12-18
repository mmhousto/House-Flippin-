using System;

namespace HouseFlippin.Core
{
    /// <summary>
    /// One Time Attack run: flip as much as you can before the clock runs out. Every flip scores
    /// the XP it earns (combos included), and the player still grows as they level up.
    /// </summary>
    public sealed class TimeAttackRun
    {
        public const float DefaultSeconds = 180f;

        public LevelTimer Timer { get; } = new LevelTimer();
        public long Score { get; private set; }
        public int Flips { get; private set; }
        public bool IsRunning => Timer.IsRunning;
        public bool IsOver { get; private set; }

        public void Start(float seconds = DefaultSeconds)
        {
            if (seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds)) seconds = DefaultSeconds;
            Score = 0;
            Flips = 0;
            IsOver = false;
            Timer.Start(seconds);
        }

        /// <summary>Runs the clock. Returns true on the tick the run ends.</summary>
        public bool Tick(float deltaSeconds)
        {
            if (!Timer.Tick(deltaSeconds)) return false;
            IsOver = true;
            return true;
        }

        /// <summary>Adds a flip's points. Ignored before the start and after the end.</summary>
        public void AddFlip(int points)
        {
            if (!IsRunning) return;
            Flips++;
            Score += Math.Max(0, points);
        }

        /// <summary>Records the score as the best if it beats it. Returns true for a new best.</summary>
        public bool RecordBest(SaveData save)
        {
            if (save == null || Score <= save.BestTimeAttack) return false;
            save.BestTimeAttack = Score;
            return true;
        }
    }
}
