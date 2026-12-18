using System.Collections.Generic;

namespace HouseFlippin.Core
{
    /// <summary>
    /// Rules for which houses can be flipped, based on which house numbers
    /// have already been flipped. House numbers form a chain: house N unlocks
    /// once house N-1 has been flipped. Several houses may share a number
    /// (e.g. the six suburban houses), in which case they unlock together.
    /// </summary>
    public static class HouseProgress
    {
        /// <summary>True if <paramref name="houseNumber"/> indexes into <paramref name="flipped"/>.</summary>
        public static bool IsValidHouse(int houseNumber, IReadOnlyList<bool> flipped)
        {
            return flipped != null && houseNumber >= 0 && houseNumber < flipped.Count;
        }

        /// <summary>
        /// House 0 is always unlocked. Any other house is unlocked once the
        /// previous house number has been flipped. Out-of-range numbers are locked.
        /// </summary>
        public static bool IsUnlocked(int houseNumber, IReadOnlyList<bool> flipped)
        {
            if (houseNumber == 0) return true;
            if (houseNumber < 0 || flipped == null) return false;
            int previous = houseNumber - 1;
            return previous < flipped.Count && flipped[previous];
        }

        /// <summary>
        /// Marks <paramref name="houseNumber"/> as flipped.
        /// Returns true only the first time that house number is flipped.
        /// </summary>
        public static bool MarkFlipped(int houseNumber, bool[] flipped)
        {
            if (!IsValidHouse(houseNumber, flipped)) return false;
            if (flipped[houseNumber]) return false;
            flipped[houseNumber] = true;
            return true;
        }

        /// <summary>Number of house numbers that have been flipped.</summary>
        public static int FlippedCount(IReadOnlyList<bool> flipped)
        {
            if (flipped == null) return 0;
            int count = 0;
            for (int i = 0; i < flipped.Count; i++)
            {
                if (flipped[i]) count++;
            }
            return count;
        }

        /// <summary>True when every house number has been flipped (the GDD's "End" condition).</summary>
        public static bool AllFlipped(IReadOnlyList<bool> flipped)
        {
            return flipped != null && flipped.Count > 0 && FlippedCount(flipped) == flipped.Count;
        }
    }
}
