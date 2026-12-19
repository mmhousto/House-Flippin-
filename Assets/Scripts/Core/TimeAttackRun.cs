using System;
using System.Collections.Generic;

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

        /// <summary>
        /// The story stage the run has reached (0 = the starting house). It moves on as each stage's goal
        /// is flipped, the same as in Story Mode, so the cameras and spawn points follow along.
        /// </summary>
        public int Stage { get; private set; }

        // Distinct objects flipped this run, by house number.
        private readonly Dictionary<int, HashSet<int>> _flipped = new Dictionary<int, HashSet<int>>();

        public void Start(float seconds = DefaultSeconds)
        {
            if (seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds)) seconds = DefaultSeconds;
            Score = 0;
            Flips = 0;
            Stage = 0;
            _flipped.Clear();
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

        /// <summary>
        /// Notes a flip of object <paramref name="objectId"/> with house number <paramref name="houseNumber"/>
        /// (props are negative and never count) and moves through every stage whose goal is now met.
        /// Returns how many stages were cleared. A finale stage (no flips required) is never cleared.
        /// </summary>
        public int RegisterHouse(int houseNumber, int objectId, IReadOnlyList<LevelDefinition> stages)
        {
            if (houseNumber >= 0)
            {
                if (!_flipped.TryGetValue(houseNumber, out var ids)) _flipped[houseNumber] = ids = new HashSet<int>();
                ids.Add(objectId);
            }
            if (stages == null) return 0;
            int cleared = 0;
            while (Stage < stages.Count - 1 && IsCleared(stages[Stage]))
            {
                Stage++;
                cleared++;
            }
            return cleared;
        }

        private bool IsCleared(LevelDefinition stage)
        {
            if (stage == null) return true;
            if (stage.IsFinale) return false;
            int count = 0;
            var seen = new HashSet<int>();
            foreach (int number in stage.GoalHouseNumbers)
                if (seen.Add(number) && _flipped.TryGetValue(number, out var ids)) count += ids.Count;
            return count >= stage.FlipsRequired;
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
