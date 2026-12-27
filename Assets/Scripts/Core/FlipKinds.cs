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
        /// <summary>Any piece from <see cref="FurnitureCatalog"/> (tables included).</summary>
        Furniture = 8,
        Bus = 16,
    }

    /// <summary>The Kenney furniture put in the starting house (by House Flippin > Furnish Starting House).</summary>
    public static class FurnitureCatalog
    {
        /// <summary>Model name, height in metres for a 1.4 m kid, and mass (a dollhouse is 0.8, so all flip at level 1).</summary>
        public static readonly (string model, float height, float mass)[] Pieces =
        {
            ("table", 0.75f, 0.6f), ("tableRound", 0.75f, 0.5f), ("tableCoffee", 0.45f, 0.4f), ("sideTable", 0.55f, 0.3f),
            ("chair", 0.9f, 0.3f), ("chairCushion", 0.9f, 0.3f), ("desk", 0.75f, 0.6f), ("chairDesk", 0.95f, 0.3f),
            ("bedSingle", 0.6f, 0.8f), ("loungeSofa", 0.8f, 0.8f), ("bookcaseOpenLow", 0.8f, 0.6f),
            ("televisionVintage", 0.5f, 0.3f), ("lampRoundFloor", 1.5f, 0.2f), ("pottedPlant", 0.8f, 0.2f),
            ("cardboardBoxClosed", 0.4f, 0.1f), ("bear", 0.4f, 0.05f),
        };

        public static bool IsPiece(string objectName)
        {
            foreach (var p in Pieces) if (string.Equals(p.model, objectName, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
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
            if (n.StartsWith("vehicle_bus", StringComparison.Ordinal)) return FlipKind.Car | FlipKind.Bus;
            if (n.StartsWith("vehicle_", StringComparison.Ordinal)) return FlipKind.Car;
            if (n.Contains("tree") && !n.Contains("house")) return FlipKind.Tree;
            var kind = FurnitureCatalog.IsPiece(objectName) ? FlipKind.Furniture : FlipKind.None;
            // Kenney tables (table, tableRound, tableCoffee, sideTable...), not table lamps or nightstands.
            if (n.Contains("table") && !n.Contains("lamp") && !n.Contains("cabinet")) kind |= FlipKind.Table;
            return kind;
        }
    }
}
