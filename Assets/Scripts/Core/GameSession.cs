using System;
using System.Collections.Generic;

namespace HouseFlippin.Core
{
    public enum SessionState
    {
        NotStarted,
        Playing,
        LevelComplete,
        TimeUp,
        Finished,
    }

    public readonly struct LevelResult
    {
        public readonly int LevelIndex;
        public readonly float Seconds;
        public readonly int Stars;

        public LevelResult(int levelIndex, float seconds, int stars)
        {
            LevelIndex = levelIndex;
            Seconds = seconds;
            Stars = stars;
        }
    }

    /// <summary>
    /// The level flow, with no Unity code: which level is running, its timer,
    /// whether it is complete or timed out, and the running score.
    /// </summary>
    public sealed class GameSession
    {
        private readonly IReadOnlyList<LevelDefinition> _levels;

        public FlipLog Flips { get; } = new FlipLog();
        public LevelTimer Timer { get; } = new LevelTimer();
        public SessionState State { get; private set; } = SessionState.NotStarted;
        public int LevelIndex { get; private set; } = -1;
        public LevelResult LastResult { get; private set; }
        public float TotalSeconds { get; private set; }
        public int TotalStars { get; private set; }

        public int LevelCount => _levels.Count;
        public LevelDefinition CurrentLevel =>
            LevelIndex >= 0 && LevelIndex < _levels.Count ? _levels[LevelIndex] : null;

        /// <summary>Stars available across all levels that have a goal.</summary>
        public int MaxStars
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _levels.Count; i++)
                    if (!_levels[i].IsFinale) count += StarRating.MaxStars;
                return count;
            }
        }

        /// <summary>Goal flips done for the current level, capped at what it needs.</summary>
        public int Progress
        {
            get
            {
                var level = CurrentLevel;
                if (level == null) return 0;
                return Math.Min(Flips.CountFor(level.GoalHouseNumbers), Math.Max(0, level.FlipsRequired));
            }
        }

        public GameSession(IReadOnlyList<LevelDefinition> levels)
        {
            if (levels == null || levels.Count == 0)
                throw new ArgumentException("A game needs at least one level.", nameof(levels));
            for (int i = 0; i < levels.Count; i++)
                if (levels[i] == null) throw new ArgumentException("Level " + i + " is null.", nameof(levels));
            _levels = levels;
        }

        public void Begin()
        {
            if (State != SessionState.NotStarted) return;
            StartLevel(0);
        }

        /// <summary>Records a flip. Returns true the first time this object is flipped.</summary>
        public bool RegisterFlip(int houseNumber, int objectId)
        {
            bool isNew = Flips.Record(houseNumber, objectId);
            if (State == SessionState.Playing) CheckComplete();
            return isNew;
        }

        public void Tick(float deltaSeconds)
        {
            if (State != SessionState.Playing) return;
            if (Timer.Tick(deltaSeconds)) State = SessionState.TimeUp;
        }

        /// <summary>Moves on after a completed level. Returns false if the current level is not complete.</summary>
        public bool AdvanceLevel()
        {
            if (State != SessionState.LevelComplete) return false;
            if (LevelIndex + 1 >= _levels.Count)
            {
                State = SessionState.Finished;
                return true;
            }
            StartLevel(LevelIndex + 1);
            return true;
        }

        /// <summary>After running out of time: restart the clock. Flips already made still count.</summary>
        public bool RetryLevel()
        {
            if (State != SessionState.TimeUp) return false;
            Timer.Start(CurrentLevel.TimeLimitSeconds);
            State = SessionState.Playing;
            CheckComplete();
            return true;
        }

        private void StartLevel(int index)
        {
            LevelIndex = index;
            var level = _levels[index];
            if (level.IsFinale)
            {
                Timer.Stop();
                State = SessionState.Finished;
                return;
            }
            Timer.Start(level.TimeLimitSeconds);
            State = SessionState.Playing;
            CheckComplete();
        }

        private void CheckComplete()
        {
            var level = CurrentLevel;
            if (level == null || Progress < level.FlipsRequired) return;

            Timer.Stop();
            int stars = StarRating.Calculate(Timer.Elapsed, level.TimeLimitSeconds);
            LastResult = new LevelResult(LevelIndex, Timer.Elapsed, stars);
            TotalSeconds += Timer.Elapsed;
            TotalStars += stars;
            State = SessionState.LevelComplete;
        }
    }
}
