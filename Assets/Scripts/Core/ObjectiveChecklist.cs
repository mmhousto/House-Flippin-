using System;
using System.Collections.Generic;

namespace HouseFlippin.Core
{
    /// <summary>One line of a level's checklist: a building to flip, and whether it's been flipped.</summary>
    public readonly struct ChecklistItem
    {
        public readonly int HouseNumber;
        public readonly string Name;
        public readonly bool Done;

        public ChecklistItem(int houseNumber, string name, bool done)
        {
            HouseNumber = houseNumber;
            Name = name;
            Done = done;
        }
    }

    /// <summary>
    /// The objective as a list: one line per flip the level needs, named after the building, ticked off as
    /// they're flipped. The level's kinds of building are listed in unlock order and repeated until there's
    /// a line per flip ("Studio, Studio" for two studios). A flip ticks a line of its own kind first; any more
    /// of that kind tick (and rename) the next open line, so the list always agrees with the level's count.
    /// </summary>
    public static class ObjectiveChecklist
    {
        public static List<ChecklistItem> Build(LevelDefinition level, Func<int, int> flippedCount)
        {
            var items = new List<ChecklistItem>();
            if (level == null || level.IsFinale || level.GoalHouseNumbers.Length == 0 || flippedCount == null) return items;

            var kinds = new List<int>();
            foreach (int goal in level.GoalHouseNumbers)
                if (!kinds.Contains(goal)) kinds.Add(goal);
            int lines = level.FlipsRequired;
            var house = new int[lines];
            for (int i = 0; i < lines; i++) house[i] = kinds[i % kinds.Count];
            // Group the same kind together, in unlock order: "Studio, Studio, Bar" rather than "Studio, Bar, Studio".
            Array.Sort(house, (a, b) => kinds.IndexOf(a).CompareTo(kinds.IndexOf(b)));

            var done = new bool[lines];
            var spare = new Dictionary<int, int>();
            foreach (int kind in kinds)
            {
                int left = Math.Max(0, flippedCount(kind));
                for (int i = 0; i < lines && left > 0; i++)
                    if (house[i] == kind && !done[i]) { done[i] = true; left--; }
                spare[kind] = left;
            }
            foreach (int kind in kinds)
            {
                for (int i = 0; i < lines && spare[kind] > 0; i++)
                {
                    if (done[i]) continue;
                    done[i] = true;
                    house[i] = kind;
                    spare[kind]--;
                }
            }
            for (int i = 0; i < lines; i++) items.Add(new ChecklistItem(house[i], HouseNames.Of(house[i]), done[i]));
            return items;
        }
    }

    /// <summary>What each house number is called on screen.</summary>
    public static class HouseNames
    {
        private static readonly string[] Neighborhood = { "Dollhouse", "Playhouse", "Shed", "Tree House", "Neighbor's House" };

        public static string Of(int houseNumber)
        {
            if (houseNumber >= 0 && houseNumber < Neighborhood.Length) return Neighborhood[houseNumber];
            foreach (var tier in BuildingCatalog.Tiers)
                if (tier.HouseNumber == houseNumber) return tier.Name;
            return "House " + houseNumber;
        }
    }
}
