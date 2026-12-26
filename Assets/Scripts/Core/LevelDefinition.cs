using System;

namespace HouseFlippin.Core
{
    /// <summary>
    /// What a level asks of the player. A level is complete once
    /// <see cref="FlipsRequired"/> distinct objects whose house number is in
    /// <see cref="GoalHouseNumbers"/> have been flipped (at any point in the game).
    /// A level that needs no flips is the finale.
    /// </summary>
    public sealed class LevelDefinition
    {
        public string Name { get; }
        public string Objective { get; }
        public int[] GoalHouseNumbers { get; }
        public int FlipsRequired { get; }
        /// <summary>Zero or less means no time limit.</summary>
        public float TimeLimitSeconds { get; }

        /// <summary>The longest any stage's clock runs (a design rule, checked by the tests).</summary>
        public const float MaxStageSeconds = 60f;

        public bool IsFinale => FlipsRequired <= 0;

        public LevelDefinition(string name, string objective, int[] goalHouseNumbers, int flipsRequired, float timeLimitSeconds)
        {
            Name = name ?? string.Empty;
            Objective = objective ?? string.Empty;
            GoalHouseNumbers = goalHouseNumbers ?? Array.Empty<int>();
            FlipsRequired = flipsRequired;
            TimeLimitSeconds = timeLimitSeconds;
        }
    }

    /// <summary>
    /// The level flow the prototype shipped with, written down as data.
    /// Used when the scene has no LevelStage components, and by the scene
    /// setup tool as the starting values.
    /// </summary>
    public static class DefaultLevels
    {
        public static LevelDefinition[] Create()
        {
            return new[]
            {
                new LevelDefinition("Home Sweet Home", "Flip both dollhouses!", new[] { 0 }, 2, 60f),
                new LevelDefinition("The Backyard", "Flip the playhouse and the shed!", new[] { 1, 2 }, 2, 60f),
                new LevelDefinition("Over the Fence", "Flip the tree house, then a neighbor's house!", new[] { 3, 4 }, 2, 60f),
                new LevelDefinition("The Whole Block", "Flip every house on the block!", new[] { 4 }, 6, 60f),
                new LevelDefinition("City Flipped!", "You flipped them all!", new int[0], 0, 0f),
            };
        }
    }
}
