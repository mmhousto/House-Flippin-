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

    /// <summary>Which room of the starting house a piece goes in (each is a camera room in GameScene).</summary>
    public enum FurnitureRoom
    {
        /// <summary>The starting room, where the player begins (Room 4).</summary>
        Dining,
        /// <summary>The room to the right of the entry hall (Room 1).</summary>
        Living,
        /// <summary>Upstairs (Room 5).</summary>
        Bedroom,
    }

    /// <summary>Where in its room a piece goes.</summary>
    public enum FurnitureSpot
    {
        /// <summary>Back to a wall, facing into the room.</summary>
        Wall,
        /// <summary>Out in the middle of the room.</summary>
        Middle,
        /// <summary>Round the room's table, facing it.</summary>
        AtTable,
        /// <summary>In front of the room's sofa.</summary>
        BeforeSofa,
    }

    public sealed class FurniturePiece
    {
        public string Model { get; }
        public FurnitureRoom Room { get; }
        public FurnitureSpot Spot { get; }
        /// <summary>Real size in metres, for a room 2.5 m high: its height, or its length if <see cref="ByLength"/>.</summary>
        public float Size { get; }
        /// <summary>Size is the longest side on the floor (beds, sofas, tables) rather than the height.</summary>
        public bool ByLength { get; }
        /// <summary>A dollhouse is 0.8, so every piece can be flipped at level 1.</summary>
        public float Mass { get; }

        public FurniturePiece(string model, FurnitureRoom room, FurnitureSpot spot, float size, bool byLength, float mass)
        {
            Model = model; Room = room; Spot = spot; Size = size; ByLength = byLength; Mass = mass;
        }
    }

    /// <summary>The Kenney furniture put in the starting house (by House Flippin > Furnish Starting House).</summary>
    public static class FurnitureCatalog
    {
        /// <summary>The ceiling height the sizes are for; pieces are scaled to each room's real height.</summary>
        public const float RoomHeight = 2.5f;

        /// <summary>
        /// How close the player must be, in metres round a piece's outline, to flip it (the level 1
        /// dollhouses too). Props get at least 1.5 m (<c>Flippable.MinReach</c>), which in a 3 m room
        /// meant flipping from across the room.
        /// </summary>
        public const float Reach = 0.5f;

        /// <summary>Furniture can be flipped from Level 2 ("The Backyard") on, once both dollhouses are flipped.</summary>
        public const int UnlockStage = 1;

        /// <summary>True when furniture can be flipped: Level 2 or later in Story Mode, or any time in Time Attack and Frenzy.</summary>
        public static bool IsUnlocked(int stageIndex, bool timeAttack) => timeAttack || stageIndex >= UnlockStage;

        private static FurniturePiece P(string model, FurnitureRoom room, FurnitureSpot spot, float size, bool byLength, float mass) =>
            new FurniturePiece(model, room, spot, size, byLength, mass);

        /// <summary>In placing order: each room's big pieces first, then what goes with them.</summary>
        public static readonly FurniturePiece[] Pieces =
        {
            // Dining room: a table with four chairs, and a plant.
            P("table", FurnitureRoom.Dining, FurnitureSpot.Middle, 1.4f, true, 0.6f),
            P("chair", FurnitureRoom.Dining, FurnitureSpot.AtTable, 0.9f, false, 0.3f),
            P("chair", FurnitureRoom.Dining, FurnitureSpot.AtTable, 0.9f, false, 0.3f),
            P("chair", FurnitureRoom.Dining, FurnitureSpot.AtTable, 0.9f, false, 0.3f),
            P("chair", FurnitureRoom.Dining, FurnitureSpot.AtTable, 0.9f, false, 0.3f),
            P("pottedPlant", FurnitureRoom.Dining, FurnitureSpot.Wall, 0.8f, false, 0.2f),

            // Living room: sofa and coffee table, TV, bookcase, lamp, side table.
            P("loungeSofa", FurnitureRoom.Living, FurnitureSpot.Wall, 1.9f, true, 0.8f),
            P("tableCoffee", FurnitureRoom.Living, FurnitureSpot.BeforeSofa, 1.0f, true, 0.4f),
            P("cabinetTelevision", FurnitureRoom.Living, FurnitureSpot.Wall, 1.2f, true, 0.6f),
            P("televisionVintage", FurnitureRoom.Living, FurnitureSpot.Wall, 0.5f, false, 0.3f),
            P("bookcaseOpenLow", FurnitureRoom.Living, FurnitureSpot.Wall, 0.8f, false, 0.6f),
            P("lampRoundFloor", FurnitureRoom.Living, FurnitureSpot.Wall, 1.5f, false, 0.2f),
            P("sideTable", FurnitureRoom.Living, FurnitureSpot.Wall, 0.55f, false, 0.3f),

            // Bedroom upstairs: bed and nightstand, desk and chair, a box of toys and a teddy.
            P("bedSingle", FurnitureRoom.Bedroom, FurnitureSpot.Wall, 2.0f, true, 0.8f),
            P("cabinetBedDrawerTable", FurnitureRoom.Bedroom, FurnitureSpot.Wall, 0.55f, false, 0.3f),
            P("desk", FurnitureRoom.Bedroom, FurnitureSpot.Wall, 1.2f, true, 0.6f),
            P("chairDesk", FurnitureRoom.Bedroom, FurnitureSpot.Middle, 0.95f, false, 0.3f),
            P("cardboardBoxClosed", FurnitureRoom.Bedroom, FurnitureSpot.Wall, 0.4f, false, 0.1f),
            P("bear", FurnitureRoom.Bedroom, FurnitureSpot.Middle, 0.35f, false, 0.05f),
        };

        /// <summary>The camera room each room's furniture goes in (by its name in GameScene).</summary>
        public static string ZoneName(FurnitureRoom room)
        {
            switch (room)
            {
                case FurnitureRoom.Dining: return "Room 4";
                case FurnitureRoom.Living: return "Room 1";
                default: return "Room 5 (upstairs)";
            }
        }

        /// <summary>True for a catalog model, also as a copy made in the editor ("chair (1)").</summary>
        public static bool IsPiece(string objectName)
        {
            string name = FlipKinds.WithoutCopyNumber(objectName);
            foreach (var p in Pieces) if (string.Equals(p.Model, name, StringComparison.OrdinalIgnoreCase)) return true;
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
        /// <summary>"chair (1)" → "chair": the name Unity gives a duplicated object.</summary>
        public static string WithoutCopyNumber(string name)
        {
            if (string.IsNullOrEmpty(name) || name[name.Length - 1] != ')') return name;
            int open = name.LastIndexOf(" (", StringComparison.Ordinal);
            if (open <= 0) return name;
            for (int k = open + 2; k < name.Length - 1; k++) if (name[k] < '0' || name[k] > '9') return name;
            return open + 2 < name.Length - 1 ? name.Substring(0, open) : name;
        }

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
