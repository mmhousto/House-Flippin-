using System.Collections.Generic;

namespace HouseFlippin.Core
{
    /// <summary>
    /// Remembers every distinct object the player has flipped, by house number.
    /// Several objects can share a house number (the six suburban houses), and
    /// flipping the same object twice only counts once.
    /// </summary>
    public sealed class FlipLog
    {
        private readonly HashSet<int> _objects = new HashSet<int>();
        private readonly Dictionary<int, int> _countByHouse = new Dictionary<int, int>();

        public int TotalFlipped => _objects.Count;

        /// <summary>Records a flip. Returns true the first time this object is flipped.</summary>
        public bool Record(int houseNumber, int objectId)
        {
            if (!_objects.Add(objectId)) return false;
            _countByHouse.TryGetValue(houseNumber, out int count);
            _countByHouse[houseNumber] = count + 1;
            return true;
        }

        /// <summary>How many distinct objects with this house number have been flipped.</summary>
        public int CountFor(int houseNumber)
        {
            return _countByHouse.TryGetValue(houseNumber, out int count) ? count : 0;
        }

        /// <summary>Total distinct flipped objects across all of the given house numbers.</summary>
        public int CountFor(IReadOnlyList<int> houseNumbers)
        {
            if (houseNumbers == null) return 0;
            int total = 0;
            var seen = new HashSet<int>();
            for (int i = 0; i < houseNumbers.Count; i++)
            {
                if (seen.Add(houseNumbers[i])) total += CountFor(houseNumbers[i]);
            }
            return total;
        }
    }
}
