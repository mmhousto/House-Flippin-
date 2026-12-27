using System;

namespace HouseFlippin.Core
{
    /// <summary>What a street prop or piece of furniture is, for the "flip a ..." achievements.</summary>
    [Flags]
    public enum FlipKind
    {
        None = 0,
        Car = 1,
        Tree = 2,
        Table = 4,
    }

    /// <summary>
    /// Works out a prop's kind from its object name, which the scene builders take from the model
    /// (Vehicle_Taxi, Natures_Fir Tree, tableRound...). Goal buildings (house number 0 and up) have no kind,
    /// so the tree house and the playhouse are never trees or tables.
    /// </summary>
    public static class FlipKinds
    {
        public static FlipKind Of(string objectName, int houseNumber)
        {
            if (houseNumber >= 0 || string.IsNullOrEmpty(objectName)) return FlipKind.None;
            string n = objectName.ToLowerInvariant();
            if (n.StartsWith("vehicle_", StringComparison.Ordinal)) return FlipKind.Car;
            if (n.Contains("tree") && !n.Contains("house")) return FlipKind.Tree;
            // Kenney tables (table, tableRound, tableCoffee, sideTable...), not table lamps or nightstands.
            if (n.Contains("table") && !n.Contains("lamp") && !n.Contains("cabinet")) return FlipKind.Table;
            return FlipKind.None;
        }
    }
}
