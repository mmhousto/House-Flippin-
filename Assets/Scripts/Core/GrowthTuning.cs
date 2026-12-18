namespace HouseFlippin.Core
{
    /// <summary>
    /// How much the player grows each time they flip a new house.
    /// Multipliers apply to scale and mass; steps are added to the rest.
    /// </summary>
    public readonly struct GrowthTuning
    {
        public readonly float ScaleMultiplier;
        public readonly float MassMultiplier;
        public readonly float FlipForceStep;
        public readonly float FlipRadiusStep;
        public readonly float MoveSpeedStep;
        public readonly float SprintSpeedStep;
        public readonly float JumpHeightStep;

        public GrowthTuning(
            float scaleMultiplier,
            float massMultiplier,
            float flipForceStep,
            float flipRadiusStep,
            float moveSpeedStep,
            float sprintSpeedStep,
            float jumpHeightStep)
        {
            ScaleMultiplier = scaleMultiplier;
            MassMultiplier = massMultiplier;
            FlipForceStep = flipForceStep;
            FlipRadiusStep = flipRadiusStep;
            MoveSpeedStep = moveSpeedStep;
            SprintSpeedStep = sprintSpeedStep;
            JumpHeightStep = jumpHeightStep;
        }

        /// <summary>From this level on, the player grows by <see cref="LateScaleMultiplier"/> instead.</summary>
        public const int LateGrowthLevel = 7;
        /// <summary>Slower visual growth late in the game, so the player never dwarfs the city.</summary>
        public const float LateScaleMultiplier = 1.2f;

        /// <summary>How much the player's scale grows when reaching <paramref name="newLevel"/>.</summary>
        public float ScaleMultiplierInto(int newLevel) => newLevel >= LateGrowthLevel ? System.Math.Min(ScaleMultiplier, LateScaleMultiplier) : ScaleMultiplier;

        /// <summary>The player's scale at a level, from <paramref name="baseScale"/> at level 1.</summary>
        public float ScaleAtLevel(int level, float baseScale)
        {
            float scale = baseScale;
            for (int l = 2; l <= level; l++) scale *= ScaleMultiplierInto(l);
            return scale;
        }

        /// <summary>The values the prototype shipped with.</summary>
        public static GrowthTuning Default => new GrowthTuning(
            scaleMultiplier: 1.5f,
            massMultiplier: 2f,
            flipForceStep: 500f,
            flipRadiusStep: 5f,
            moveSpeedStep: 1f,
            sprintSpeedStep: 2.5f,
            jumpHeightStep: 0.5f);
    }

    /// <summary>A snapshot of the player's size-dependent stats.</summary>
    public readonly struct GrowthStats
    {
        public readonly float Scale;
        public readonly float Mass;
        public readonly float FlipForce;
        public readonly float FlipRadius;
        public readonly float MoveSpeed;
        public readonly float SprintSpeed;
        public readonly float JumpHeight;

        public GrowthStats(
            float scale,
            float mass,
            float flipForce,
            float flipRadius,
            float moveSpeed,
            float sprintSpeed,
            float jumpHeight)
        {
            Scale = scale;
            Mass = mass;
            FlipForce = flipForce;
            FlipRadius = flipRadius;
            MoveSpeed = moveSpeed;
            SprintSpeed = sprintSpeed;
            JumpHeight = jumpHeight;
        }

        /// <summary>Returns the stats after one growth step.</summary>
        public GrowthStats Grow(GrowthTuning tuning)
        {
            return new GrowthStats(
                Scale * tuning.ScaleMultiplier,
                Mass * tuning.MassMultiplier,
                FlipForce + tuning.FlipForceStep,
                FlipRadius + tuning.FlipRadiusStep,
                MoveSpeed + tuning.MoveSpeedStep,
                SprintSpeed + tuning.SprintSpeedStep,
                JumpHeight + tuning.JumpHeightStep);
        }
    }
}
