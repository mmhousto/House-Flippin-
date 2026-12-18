namespace HouseFlippin.Core
{
    /// <summary>Rules for whether the player is able to flip an object.</summary>
    public static class FlipRules
    {
        public const float BaseFlipForcePerLevel = 500f;
        public const float BaseFlipRadiusPerLevel = 5f;

        /// <summary>
        /// The player can flip an object when it is unlocked and is no heavier
        /// than the player.
        /// </summary>
        public static bool CanFlip(float playerMass, float objectMass, bool unlocked)
        {
            return unlocked && objectMass <= playerMass;
        }

        /// <summary>Starting explosion force for a level (levels start at 1).</summary>
        public static float StartingFlipForce(int level)
        {
            return BaseFlipForcePerLevel * ClampLevel(level);
        }

        /// <summary>Starting explosion radius for a level (levels start at 1).</summary>
        public static float StartingFlipRadius(int level)
        {
            return BaseFlipRadiusPerLevel * ClampLevel(level);
        }

        private static int ClampLevel(int level)
        {
            return level < 1 ? 1 : level;
        }
    }
}
