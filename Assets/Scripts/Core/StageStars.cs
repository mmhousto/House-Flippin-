using System;
using System.Collections.Generic;

namespace HouseFlippin.Core
{
    /// <summary>
    /// Up to three stars per Story Mode stage, from its best clear time: one for clearing it, and two and three
    /// for beating the stage's target times (<see cref="Targets"/>). The finale has no stars.
    /// </summary>
    public static class StageStars
    {
        public const int Max = 3;
        /// <summary>For a stage with no targets: two stars with a quarter of the time left, three with half.</summary>
        public const float TwoStarTimeLeft = 0.25f;
        public const float ThreeStarTimeLeft = 0.5f;

        /// <summary>
        /// Seconds to beat for two and three stars, by stage name. Three stars is about a quarter slower than the
        /// developer's best clear (they're hard on purpose); two stars is about twice it. Tune freely: stars are
        /// worked out from best times each time the game starts, so changing these re-rates every save.
        /// </summary>
        public static readonly Dictionary<string, (float two, float three)> Targets = new Dictionary<string, (float, float)>
        {
            { "Home Sweet Home", (16f, 9f) },   // best 0:06
            { "The Backyard", (10f, 5f) },      // best 0:03
            { "Over the Fence", (10f, 5f) },    // best 0:03
            { "The Whole Block", (30f, 18f) },  // best 0:13
            { "Moving In", (16f, 9f) },         // best 0:06
            { "Night Out", (26f, 15f) },        // best 0:11
            { "Moving Up", (34f, 20f) },        // best 0:15
            { "Corner Shops", (20f, 12f) },     // best 0:08
            { "Room to Grow", (22f, 13f) },     // best 0:09
            { "Going Up", (46f, 28f) },         // best 0:21
            { "Living Large", (34f, 20f) },     // best 0:15
            { "The Mansion", (18f, 10f) },      // best 0:07
            { "Sky High", (36f, 22f) },         // best 0:16
            { "Big Business", (42f, 25f) },     // best 0:19
            { "Game Day", (16f, 9f) },          // best 0:06
            { "Top of the World", (14f, 8f) },  // best 0:05
        };

        /// <summary>The seconds to beat for two and three stars on this stage.</summary>
        public static (float two, float three) TargetsFor(LevelDefinition stage)
        {
            if (stage != null && Targets.TryGetValue(stage.Name, out var t))
                return (Math.Min(t.two, stage.TimeLimitSeconds), Math.Min(t.three, Math.Min(t.two, stage.TimeLimitSeconds)));
            float limit = stage != null ? stage.TimeLimitSeconds : 0f;
            return (limit * (1f - TwoStarTimeLeft), limit * (1f - ThreeStarTimeLeft));
        }

        public static bool HasStars(LevelDefinition stage) => stage != null && !stage.IsFinale && stage.TimeLimitSeconds > 0f;

        /// <summary>Stars for clearing the stage in this many seconds (0 = not cleared).</summary>
        public static int For(LevelDefinition stage, float seconds)
        {
            if (!HasStars(stage) || !(seconds > 0f) || float.IsInfinity(seconds)) return 0;
            var (two, three) = TargetsFor(stage);
            if (seconds <= three) return 3;
            if (seconds <= two) return 2;
            return 1;
        }

        /// <summary>The longest clear that still earns this many stars, in seconds (0 if it can't).</summary>
        public static float TimeFor(LevelDefinition stage, int stars)
        {
            if (!HasStars(stage) || stars < 1 || stars > Max) return 0f;
            var (two, three) = TargetsFor(stage);
            return stars == 3 ? three : stars == 2 ? two : stage.TimeLimitSeconds;
        }

        /// <summary>Stars possible across the stages.</summary>
        public static int Possible(IReadOnlyList<LevelDefinition> stages)
        {
            int n = 0;
            if (stages != null) foreach (var s in stages) if (HasStars(s)) n += Max;
            return n;
        }

        /// <summary>
        /// Re-rates the save's stars from its best times, so older saves get them and changed targets apply
        /// (up or down). Stages past the list are left alone.
        /// </summary>
        public static void Refresh(SaveData save, IReadOnlyList<LevelDefinition> stages)
        {
            if (save == null || stages == null) return;
            for (int i = 0; i < stages.Count; i++)
                save.SetStars(i, For(stages[i], save.BestTime(i)));
        }

        /// <summary>"★★☆" style, as text for screen readers and logs: "2/3 stars".</summary>
        public static string Describe(int stars) => $"{Math.Max(0, Math.Min(Max, stars))}/{Max} stars";
    }
}
