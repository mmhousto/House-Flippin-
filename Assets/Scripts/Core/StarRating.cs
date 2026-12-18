namespace HouseFlippin.Core
{
    /// <summary>1 to 3 stars for how quickly a level was finished.</summary>
    public static class StarRating
    {
        public const int MaxStars = 3;
        /// <summary>Finish within this fraction of the time limit for 3 stars.</summary>
        public const float ThreeStarFraction = 0.5f;
        /// <summary>Finish within this fraction of the time limit for 2 stars.</summary>
        public const float TwoStarFraction = 0.8f;

        public static int Calculate(float elapsedSeconds, float timeLimitSeconds)
        {
            if (timeLimitSeconds <= 0f) return MaxStars;
            float fraction = elapsedSeconds / timeLimitSeconds;
            if (fraction <= ThreeStarFraction) return 3;
            if (fraction <= TwoStarFraction) return 2;
            return 1;
        }
    }
}
