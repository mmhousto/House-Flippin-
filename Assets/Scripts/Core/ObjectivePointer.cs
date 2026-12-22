using System;
using System.Collections.Generic;

namespace HouseFlippin.Core
{
    /// <summary>
    /// Decides where the arrow under the player points: from a set stage on, at the nearest goal
    /// object that hasn't been flipped yet. Pure maths, so it can be tested without Unity.
    /// </summary>
    public static class ObjectivePointer
    {
        /// <summary>The first stage (0 = level 1) with the arrow: level 5, once the town opens up.</summary>
        public const int DefaultFromStage = 4;

        /// <summary>True when the arrow should show while playing <paramref name="stage"/>.</summary>
        public static bool ShowsAt(int stage, int fromStage, LevelDefinition goal) =>
            stage >= 0 && stage >= fromStage && goal != null && !goal.IsFinale && goal.GoalHouseNumbers.Length > 0;

        /// <summary>True if an object with this house number counts toward the goal.</summary>
        public static bool IsGoal(LevelDefinition goal, int houseNumber) =>
            goal != null && Array.IndexOf(goal.GoalHouseNumbers, houseNumber) >= 0;

        /// <summary>
        /// Index of the point nearest to (x, z) on the ground, or -1 if there are none.
        /// </summary>
        public static int Nearest(float x, float z, IReadOnlyList<float> xs, IReadOnlyList<float> zs)
        {
            if (xs == null || zs == null) return -1;
            int best = -1;
            float bestDistance = float.MaxValue;
            int count = Math.Min(xs.Count, zs.Count);
            for (int i = 0; i < count; i++)
            {
                float dx = xs[i] - x, dz = zs[i] - z;
                float d = dx * dx + dz * dz;
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        /// <summary>Compass heading in degrees (0 = +z, 90 = +x) from (x, z) toward (tx, tz).</summary>
        public static float Heading(float x, float z, float tx, float tz) =>
            (float)(Math.Atan2(tx - x, tz - z) * 180.0 / Math.PI);
    }
}
