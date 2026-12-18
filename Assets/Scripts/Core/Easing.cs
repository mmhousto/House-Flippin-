using System;

namespace HouseFlippin.Core
{
    /// <summary>Easing curves. Input t is clamped to 0..1; outputs start at 0 and end at 1.</summary>
    public static class Easing
    {
        public static float Clamp01(float t)
        {
            return t < 0f ? 0f : (t > 1f ? 1f : t);
        }

        public static float OutCubic(float t)
        {
            t = Clamp01(t) - 1f;
            return t * t * t + 1f;
        }

        public static float InOutSine(float t)
        {
            t = Clamp01(t);
            return (float)(-(Math.Cos(Math.PI * t) - 1.0) / 2.0);
        }

        /// <summary>Overshoots past 1 and settles back: a springy "pop".</summary>
        public static float OutBack(float t, float overshoot = 1.70158f)
        {
            t = Clamp01(t) - 1f;
            return t * t * ((overshoot + 1f) * t + overshoot) + 1f;
        }
    }
}
