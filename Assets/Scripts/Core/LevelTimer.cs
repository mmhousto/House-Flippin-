using System;

namespace HouseFlippin.Core
{
    /// <summary>
    /// Countdown for a level. A time limit of zero or less means the level is untimed.
    /// Feed it scaled delta time so slow motion and pause also slow the clock.
    /// </summary>
    public sealed class LevelTimer
    {
        public float TimeLimit { get; private set; }
        public float Elapsed { get; private set; }
        public bool IsRunning { get; private set; }

        public bool HasLimit => TimeLimit > 0f;
        public bool IsExpired => HasLimit && Elapsed >= TimeLimit;
        public float Remaining => HasLimit ? Math.Max(0f, TimeLimit - Elapsed) : float.PositiveInfinity;

        public void Start(float timeLimitSeconds)
        {
            TimeLimit = timeLimitSeconds;
            Elapsed = 0f;
            IsRunning = true;
        }

        public void Stop()
        {
            IsRunning = false;
        }

        /// <summary>Advances the clock. Returns true only on the tick that runs out of time.</summary>
        public bool Tick(float deltaSeconds)
        {
            if (!IsRunning || deltaSeconds <= 0f || float.IsNaN(deltaSeconds)) return false;

            Elapsed += deltaSeconds;
            if (HasLimit && Elapsed >= TimeLimit)
            {
                Elapsed = TimeLimit;
                IsRunning = false;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Formats seconds as m:ss. Rounds up, so a countdown shows 0:01 until it really hits zero.
        /// </summary>
        public static string Format(float seconds)
        {
            if (float.IsInfinity(seconds) || float.IsNaN(seconds)) return "--:--";
            int whole = (int)Math.Ceiling(Math.Max(0f, seconds) - 0.0001f);
            return (whole / 60) + ":" + (whole % 60).ToString("00");
        }
    }
}
