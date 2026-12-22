using System;

namespace HouseFlippin.Core
{
    /// <summary>One kind of building in the house chain after the suburban block.</summary>
    public readonly struct BuildingTier
    {
        /// <summary>Shown in level goals, e.g. "Studio".</summary>
        public readonly string Name;
        /// <summary>Position in the unlock chain (see <see cref="HouseProgress"/>).</summary>
        public readonly int HouseNumber;
        /// <summary>Rigidbody mass. The player must be at least this heavy to flip it.</summary>
        public readonly float Mass;
        /// <summary>Simple Poly City prefab, relative to the pack's Prefab folder, without ".prefab".</summary>
        public readonly string Model;
        /// <summary>Width across the front, in meters. The model is scaled evenly to fit.</summary>
        public readonly float Width;
        /// <summary>Which of <see cref="BuildingCatalog.Stages"/> this building belongs to.</summary>
        public readonly int Stage;
        /// <summary>District it's built in (see <see cref="BuildingCatalog.Districts"/>).</summary>
        public readonly string District;
        /// <summary>Built on the near side of the district's road (shops, landmarks) rather than the far side.</summary>
        public readonly bool NearSide;
        /// <summary>A landmark gets extra room around it.</summary>
        public readonly bool Landmark;

        public BuildingTier(string name, int houseNumber, float mass, string model, float width, int stage,
            string district = BuildingCatalog.Uptown, bool nearSide = false, bool landmark = false)
        {
            District = district;
            NearSide = nearSide;
            Landmark = landmark;
            Name = name;
            HouseNumber = houseNumber;
            Mass = mass;
            Model = model;
            Width = width;
            Stage = stage;
        }
    }

    /// <summary>
    /// A bonus building: not a stage goal, just something else to flip on the way, for XP. It can be
    /// flipped as soon as the player is heavy enough (like the street props), so the extra streets are
    /// worth exploring.
    /// </summary>
    public readonly struct BonusBuilding
    {
        public readonly string Name;
        /// <summary>Simple Poly City prefab, relative to the pack's Prefab folder, without ".prefab".</summary>
        public readonly string Model;
        public readonly float Width;
        public readonly float Mass;
        public readonly string District;
        /// <summary>A shop (in the rows that face the road from the town side) rather than a home.</summary>
        public readonly bool NearSide;

        public BonusBuilding(string name, string model, float width, float mass, string district, bool nearSide)
        {
            Name = name;
            Model = model;
            Width = width;
            Mass = mass;
            District = district;
            NearSide = nearSide;
        }
    }

    /// <summary>
    /// The buildings from the Studio up to the SkyScraper, in three districts (Uptown, Downtown,
    /// City Center), and the stages that use them.
    /// They come after the four prototype stages (see <see cref="DefaultLevels"/>),
    /// before the finale.
    ///
    /// Balance rule: clearing a stage always gives at least one player level, so the player
    /// starts game stage i (0-based) at level i + 1 or higher. Every building is light enough
    /// to flip at the level its stage guarantees, so nobody can get stuck; extra XP from
    /// props just makes it quicker and the flips bigger.
    /// </summary>
    public static class BuildingCatalog
    {
        /// <summary>The player's Rigidbody mass at level 1 (set on the Player in GameScene).</summary>
        public const float PlayerBaseMass = 9f;

        /// <summary>Game stage index of the first catalog stage (after the four prototype stages).</summary>
        public const int FirstStageIndex = 4;

        /// <summary>A suburban house: the flip that playtests felt good with.</summary>
        public const float ReferenceMass = 32f;
        /// <summary>The level at which a suburban house first becomes flippable.</summary>
        public const int ReferenceLevel = 3;

        private const string Buildings = "Buildings/";

        public const string Uptown = "Uptown";
        public const string Downtown = "Downtown";
        public const string CityCenter = "City Center";

        /// <summary>Districts in play order. Each is built as its own block with a road.</summary>
        public static readonly string[] Districts = { Uptown, Downtown, CityCenter };

        public static readonly BuildingTier[] Tiers =
        {
            new BuildingTier("Studio", 5, 96f, Buildings + "Building_House_02_color03", 12f, 0),
            new BuildingTier("Single Family", 6, 144f, Buildings + "Building_House_01_color02", 18f, 1),
            new BuildingTier("Duplex", 7, 200f, Buildings + "Building_House_04_color02", 24f, 2),
            new BuildingTier("2 Story", 8, 288f, Buildings + "Building_House_03_color02", 22f, 2),
            new BuildingTier("Apartment", 9, 400f, Buildings + "Building_Residential_color02", 18f, 3),
            new BuildingTier("Big Home", 10, 576f, Buildings + "Building_House_01_color03", 28f, 3),
            new BuildingTier("Corner Store", 11, 700f, Buildings + "Building_Super Market", 24f, 4, Uptown, nearSide: true),
            new BuildingTier("Coffee Shop", 12, 900f, Buildings + "Building_Coffee Shop", 20f, 4, Uptown, nearSide: true),
            new BuildingTier("Bar", 13, 1152f, Buildings + "Building_Bar", 10f, 4, Uptown, nearSide: true),
            new BuildingTier("Mansion", 14, 2304f, Buildings + "Building_House_04_color03", 42f, 5, Uptown, nearSide: true, landmark: true),

            new BuildingTier("Gas Station", 15, 3000f, Buildings + "Building_Gas Station", 16f, 6, Downtown),
            new BuildingTier("Diner", 16, 4608f, Buildings + "Building_Restaurant", 12f, 6, Downtown),
            new BuildingTier("Bookstore", 17, 6500f, Buildings + "Building_Books Shop", 22f, 7, Downtown),
            new BuildingTier("Department Store", 18, 9216f, Buildings + "Building_Clothing", 28f, 7, Downtown, nearSide: true),
            new BuildingTier("Factory", 19, 18432f, Buildings + "Building_Factory", 26f, 8, Downtown, nearSide: true, landmark: true),

            new BuildingTier("Office Tower", 20, 25000f, Buildings + "Building Sky_small_color02", 22f, 9, CityCenter),
            new BuildingTier("High Rise", 21, 36864f, Buildings + "Building Sky_big_color03", 22f, 9, CityCenter),
            new BuildingTier("Stadium", 22, 73728f, Buildings + "Building_Stadium", 60f, 10, CityCenter, nearSide: true, landmark: true),
            new BuildingTier("SkyScraper", 23, 147456f, Buildings + "Building Sky_big_color01", 34f, 11, CityCenter, nearSide: true, landmark: true),
        };

        /// <summary>
        /// Bonus buildings for the extra streets, from the Simple Poly models the stages don't use. Each
        /// district's are about as heavy as its own buildings, so they become flippable along the way.
        /// </summary>
        public static readonly BonusBuilding[] Bonus =
        {
            new BonusBuilding("Cottage", Buildings + "Building_House_02_color01", 12f, 72f, Uptown, false),
            new BonusBuilding("Bungalow", Buildings + "Building_House_01_color01", 16f, 120f, Uptown, false),
            new BonusBuilding("Townhouse", Buildings + "Building_House_03_color01", 20f, 240f, Uptown, false),
            new BonusBuilding("Ranch House", Buildings + "Building_House_04_color01", 24f, 360f, Uptown, false),
            new BonusBuilding("Condos", Buildings + "Building_Residential_color01", 18f, 480f, Uptown, false),
            new BonusBuilding("Bakery", Buildings + "Building_Bakery", 14f, 300f, Uptown, true),
            new BonusBuilding("Gift Shop", Buildings + "Building_Gift Shop", 14f, 450f, Uptown, true),
            new BonusBuilding("Drug Store", Buildings + "Building_Drug Store", 18f, 640f, Uptown, true),
            new BonusBuilding("Fruit Stand", Buildings + "Building_Fruits  Shop", 12f, 800f, Uptown, true),

            new BonusBuilding("Pizza Place", Buildings + "Building_Pizza", 12f, 2400f, Downtown, false),
            new BonusBuilding("Chicken Shack", Buildings + "Building_Chicken Shop", 12f, 3200f, Downtown, false),
            new BonusBuilding("Burger Joint", Buildings + "Building_Fast Food", 14f, 4000f, Downtown, false),
            new BonusBuilding("Music Store", Buildings + "Building_Music Store", 16f, 5000f, Downtown, true),
            new BonusBuilding("Shoe Store", Buildings + "Building_Shoes Shop", 18f, 7000f, Downtown, true),
            new BonusBuilding("Auto Shop", Buildings + "Building_Auto Service", 24f, 12000f, Downtown, true),

            new BonusBuilding("Office Block", Buildings + "Building Sky_small_color01", 22f, 20000f, CityCenter, false),
            new BonusBuilding("Glass Tower", Buildings + "Building Sky_small_color03", 22f, 30000f, CityCenter, false),
            new BonusBuilding("Bank Tower", Buildings + "Building Sky_big_color02", 24f, 48000f, CityCenter, true),
            new BonusBuilding("Highrise Flats", Buildings + "Building_Residential_color03", 22f, 24000f, CityCenter, true),
        };

        /// <summary>Highest house number used by the catalog (size of GameManager.housesFlipped minus one).</summary>
        public static int HighestHouseNumber
        {
            get
            {
                int highest = 0;
                foreach (var tier in Tiers) highest = Math.Max(highest, tier.HouseNumber);
                return highest;
            }
        }

        /// <summary>
        /// How many of a building its district has. Every building is there more than once, on different
        /// streets, so there's more than one way through a stage: a stage asks for a number of flips among
        /// its buildings (any copies count), and the houses still unlock in order.
        /// </summary>
        public static int CopiesOf(BuildingTier tier) => tier.Landmark ? 2 : tier.Stage <= 3 ? 3 : 2;

        /// <summary>The stages that use the catalog buildings, in play order.</summary>
        public static LevelDefinition[] Stages()
        {
            return new[]
            {
                Stage(0, "Moving In", "Flip 2 studios!", 120f, flips: 2),
                Stage(1, "Moving Up", "Flip 2 family homes!", 120f, flips: 2),
                Stage(2, "Room to Grow", "Flip any 2: duplexes or two-stories!", 120f),
                Stage(3, "Going Up", "Flip any 2: apartments or big homes!", 150f),
                Stage(4, "Main Street", "Flip any 3: corner stores, coffee shops or bars!", 180f),
                Stage(5, "The Mansion", "Flip a mansion!", 150f),
                Stage(6, "Gas & Grub", "Flip any 2: gas stations or diners!", 150f),
                Stage(7, "Shopping Spree", "Flip any 2: bookstores or department stores!", 150f),
                Stage(8, "Factory Floor", "Flip a factory!", 150f),
                Stage(9, "Office Hours", "Flip any 2: office towers or high rises!", 180f),
                Stage(10, "Game Day", "Flip a stadium!", 150f),
                Stage(11, "Top of the World", "Flip a SkyScraper!", 180f),
            };
        }

        /// <param name="flips">Flips needed; by default one per kind of building in the stage.</param>
        private static LevelDefinition Stage(int stage, string name, string objective, float seconds, int flips = 0)
        {
            int count = 0;
            foreach (var tier in Tiers) if (tier.Stage == stage) count++;
            var goals = new int[count];
            int i = 0;
            foreach (var tier in Tiers) if (tier.Stage == stage) goals[i++] = tier.HouseNumber;
            return new LevelDefinition(name, objective, goals, flips > 0 ? flips : count, seconds);
        }

        /// <summary>The player's mass at a level, growing by <paramref name="massMultiplier"/> per level.</summary>
        public static float PlayerMassAtLevel(int level, float massMultiplier = 2f, float baseMass = PlayerBaseMass)
        {
            if (level < 1) level = 1;
            return baseMass * (float)Math.Pow(massMultiplier, level - 1);
        }

        /// <summary>The lowest player level heavy enough to flip <paramref name="mass"/>, or int.MaxValue if none up to 60.</summary>
        public static int LowestLevelFor(float mass, float massMultiplier = 2f, float baseMass = PlayerBaseMass)
        {
            for (int level = 1; level <= 60; level++)
                if (PlayerMassAtLevel(level, massMultiplier, baseMass) >= mass) return level;
            return int.MaxValue;
        }

        /// <summary>
        /// Multiplier on the player's flip force for a building, so that on the first level it can be
        /// flipped it gets the same push per kilogram as a suburban house at level 3. Flip force grows
        /// by a fixed step per level but mass doubles, so without this big buildings barely move.
        /// Never below 1, so light things are never weaker than before.
        /// </summary>
        public static float LaunchScale(float mass)
        {
            if (float.IsNaN(mass) || mass <= 0f) return 1f;
            int level = LowestLevelFor(mass);
            if (level == int.MaxValue) return 1f;
            float perKilogram = FlipRules.StartingFlipForce(ReferenceLevel) / ReferenceMass;
            float scale = perKilogram * mass / FlipRules.StartingFlipForce(level);
            return scale < 1f ? 1f : scale;
        }
    }
}
