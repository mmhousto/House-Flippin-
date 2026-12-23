using System;
using System.Collections.Generic;

namespace HouseFlippin.Core
{
    /// <summary>
    /// Up to three stars per Story Mode stage, from its best clear time: one for clearing it, two with a
    /// quarter of the time left, three with half the time left. The finale has no stars.
    /// </summary>
    public static class StageStars
    {
        public const int Max = 3;
        public const float TwoStarTimeLeft = 0.25f;
        public const float ThreeStarTimeLeft = 0.5f;

        public static bool HasStars(LevelDefinition stage) => stage != null && !stage.IsFinale && stage.TimeLimitSeconds > 0f;

        /// <summary>Stars for clearing the stage in this many seconds (0 = not cleared).</summary>
        public static int For(LevelDefinition stage, float seconds)
        {
            if (!HasStars(stage) || !(seconds > 0f) || float.IsInfinity(seconds)) return 0;
            float left = (stage.TimeLimitSeconds - seconds) / stage.TimeLimitSeconds;
            if (left >= ThreeStarTimeLeft) return 3;
            if (left >= TwoStarTimeLeft) return 2;
            return 1;
        }

        /// <summary>The longest clear that still earns this many stars, in seconds (0 if it can't).</summary>
        public static float TimeFor(LevelDefinition stage, int stars)
        {
            if (!HasStars(stage) || stars < 1 || stars > Max) return 0f;
            float limit = stage.TimeLimitSeconds;
            return stars == 3 ? limit * (1f - ThreeStarTimeLeft) : stars == 2 ? limit * (1f - TwoStarTimeLeft) : limit;
        }

        /// <summary>Stars possible across the stages.</summary>
        public static int Possible(IReadOnlyList<LevelDefinition> stages)
        {
            int n = 0;
            if (stages != null) foreach (var s in stages) if (HasStars(s)) n += Max;
            return n;
        }

        /// <summary>Brings the save's stars up to date with its best times (older saves, or a changed time limit).</summary>
        public static void Refresh(SaveData save, IReadOnlyList<LevelDefinition> stages)
        {
            if (save == null || stages == null) return;
            for (int i = 0; i < stages.Count; i++)
                save.RecordStars(i, For(stages[i], save.BestTime(i)));
        }

        /// <summary>"★★☆" style, as text for screen readers and logs: "2/3 stars".</summary>
        public static string Describe(int stars) => $"{Math.Max(0, Math.Min(Max, stars))}/{Max} stars";
    }
}
