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
        /// <summary>How big it is once scaled to <see cref="Width"/>: its bounding box, in cubic meters. The chain goes smallest first.</summary>
        public readonly float Size;
        /// <summary>Which of <see cref="BuildingCatalog.Stages"/> this building belongs to.</summary>
        public readonly int Stage;
        /// <summary>District it's built in (see <see cref="BuildingCatalog.Districts"/>).</summary>
        public readonly string District;
        /// <summary>Built on the near side of the district's road (shops, landmarks) rather than the far side.</summary>
        public readonly bool NearSide;
        /// <summary>A landmark gets extra room around it.</summary>
        public readonly bool Landmark;

        public BuildingTier(string name, int houseNumber, float mass, string model, float width, float size, int stage,
            string district = BuildingCatalog.Uptown, bool nearSide = false, bool landmark = false)
        {
            Size = size;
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
        /// <summary>Bounding box once scaled, in cubic meters (see <see cref="BuildingTier.Size"/>). Sets its weight.</summary>
        public readonly float Size;
        public readonly float Mass;
        public readonly string District;
        /// <summary>A shop (in the rows that face the road from the town side) rather than a home.</summary>
        public readonly bool NearSide;
        /// <summary>
        /// The house number of the goal building this is another of (the same model in another colour), so it
        /// counts toward that goal and unlocks with it; <see cref="NoGoal"/> for a plain bonus building.
        /// </summary>
        public readonly int CountsAs;

        public const int NoGoal = -1;

        public BonusBuilding(string name, string model, float width, float size, float mass, string district, bool nearSide, int countsAs = NoGoal)
        {
            Size = size;
            CountsAs = countsAs;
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

        // Smallest first: each building is bigger than the one before it (Size, measured from the models at
        // these widths), and twice as heavy every stage or two.
        public static readonly BuildingTier[] Tiers =
        {
            new BuildingTier("Studio", 5, 96f, Buildings + "Building_House_02_color03", 12f, 658f, 0),
            new BuildingTier("Bar", 6, 144f, Buildings + "Building_Bar", 10f, 1424f, 1, Uptown, nearSide: true),
            new BuildingTier("Coffee Shop", 7, 200f, Buildings + "Building_Coffee Shop", 20f, 1859f, 1, Uptown, nearSide: true),
            new BuildingTier("Single Family", 8, 288f, Buildings + "Building_House_01_color02", 18f, 2079f, 2),
            new BuildingTier("Corner Store", 9, 400f, Buildings + "Building_Super Market", 24f, 2461f, 3, Uptown, nearSide: true),
            new BuildingTier("Diner", 10, 576f, Buildings + "Building_Restaurant", 12f, 2461f, 3, Uptown, nearSide: true),
            new BuildingTier("Duplex", 11, 700f, Buildings + "Building_House_04_color02", 24f, 2717f, 4),
            new BuildingTier("2 Story", 12, 900f, Buildings + "Building_House_03_color02", 22f, 4952f, 4),
            new BuildingTier("Gas Station", 13, 1152f, Buildings + "Building_Gas Station", 16f, 4961f, 4, Uptown, nearSide: true),

            new BuildingTier("Apartment", 14, 2304f, Buildings + "Building_Residential_color02", 18f, 5395f, 5, Downtown),
            new BuildingTier("Bookstore", 15, 3000f, Buildings + "Building_Books Shop", 22f, 7389f, 5, Downtown, nearSide: true),
            new BuildingTier("Big Home", 16, 4608f, Buildings + "Building_House_01_color03", 28f, 7825f, 6, Downtown),
            new BuildingTier("Office Tower", 17, 6500f, Buildings + "Building Sky_small_color02", 22f, 13936f, 7, Downtown),
            new BuildingTier("Mansion", 18, 9216f, Buildings + "Building_House_04_color03", 42f, 14560f, 7, Downtown, nearSide: true, landmark: true),
            new BuildingTier("High Rise", 19, 18432f, Buildings + "Building Sky_big_color03", 22f, 17404f, 8, Downtown),

            new BuildingTier("Department Store", 20, 25000f, Buildings + "Building_Clothing", 28f, 21061f, 9, CityCenter, nearSide: true),
            new BuildingTier("Factory", 21, 36864f, Buildings + "Building_Factory", 26f, 34091f, 9, CityCenter, nearSide: true, landmark: true),
            new BuildingTier("Stadium", 22, 73728f, Buildings + "Building_Stadium", 60f, 90183f, 10, CityCenter, nearSide: true, landmark: true),
            // The last and biggest: built wider than the Bank Tower (the same tower model) so it's bigger than the Stadium too.
            new BuildingTier("SkyScraper", 23, 147456f, Buildings + "Building Sky_big_color01", 40f, 104612f, 11, CityCenter, nearSide: true, landmark: true),
        };

        /// <summary>
        /// Bonus buildings for the extra streets, from the Simple Poly models the stages don't use. Each
        /// district's are about as heavy as its own buildings, so they become flippable along the way.
        /// </summary>
        // Weights follow size: each is as heavy as a goal building its size would be (between the two goals
        // it sits between), in the district where buildings that heavy are.
        public static readonly BonusBuilding[] Bonus =
        {
            // The Studio's model in another colour: it is a studio, and counts toward the studio goal.
            new BonusBuilding("Cottage", Buildings + "Building_House_02_color01", 12f, 658f, 96f, Uptown, false, countsAs: 5),
            new BonusBuilding("Pizza Place", Buildings + "Building_Pizza", 12f, 815f, 110f, Uptown, true),
            new BonusBuilding("Chicken Shack", Buildings + "Building_Chicken Shop", 12f, 1340f, 140f, Uptown, true),
            new BonusBuilding("Bakery", Buildings + "Building_Bakery", 14f, 1421f, 144f, Uptown, true),
            new BonusBuilding("Bungalow", Buildings + "Building_House_01_color01", 16f, 1460f, 148f, Uptown, false),
            new BonusBuilding("Gift Shop", Buildings + "Building_Gift Shop", 14f, 1498f, 153f, Uptown, true),
            new BonusBuilding("Fruit Stand", Buildings + "Building_Fruits  Shop", 12f, 1658f, 175f, Uptown, true),
            new BonusBuilding("Burger Joint", Buildings + "Building_Fast Food", 14f, 2203f, 320f, Uptown, true),
            new BonusBuilding("Auto Shop", Buildings + "Building_Auto Service", 24f, 2395f, 380f, Uptown, true),
            new BonusBuilding("Ranch House", Buildings + "Building_House_04_color01", 24f, 2717f, 700f, Uptown, false),
            new BonusBuilding("Drug Store", Buildings + "Building_Drug Store", 18f, 3184f, 750f, Uptown, true),
            new BonusBuilding("Music Store", Buildings + "Building_Music Store", 16f, 3288f, 760f, Uptown, true),
            new BonusBuilding("Townhouse", Buildings + "Building_House_03_color01", 20f, 3721f, 800f, Uptown, false),
            new BonusBuilding("Shoe Store", Buildings + "Building_Shoes Shop", 18f, 4047f, 830f, Uptown, true),

            new BonusBuilding("Condos", Buildings + "Building_Residential_color01", 18f, 5395f, 2304f, Downtown, false),
            new BonusBuilding("Highrise Flats", Buildings + "Building_Residential_color03", 22f, 9851f, 5300f, Downtown, false),
            new BonusBuilding("Office Block", Buildings + "Building Sky_small_color01", 22f, 13936f, 6500f, Downtown, true),
            new BonusBuilding("Glass Tower", Buildings + "Building Sky_small_color03", 22f, 13936f, 6500f, Downtown, true),

            new BonusBuilding("Bank Tower", Buildings + "Building Sky_big_color02", 24f, 22595f, 26500f, CityCenter, true),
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
        public static int CopiesOf(BuildingTier tier) => tier.Landmark ? 2 : tier.Stage <= 4 ? 3 : 2;

        /// <summary>The stages that use the catalog buildings, in play order.</summary>
        public static LevelDefinition[] Stages()
        {
            return new[]
            {
                Stage(0, "Moving In", "Flip 2 studios!", 120f, flips: 2),
                Stage(1, "Night Out", "Flip a bar and a coffee shop!", 120f),
                Stage(2, "Moving Up", "Flip 2 family homes!", 120f, flips: 2),
                Stage(3, "Corner Shops", "Flip a corner store and a diner!", 150f),
                Stage(4, "Room to Grow", "Flip a duplex, a two-story and a gas station!", 180f),
                Stage(5, "Going Up", "Flip an apartment and a bookstore!", 150f),
                Stage(6, "Living Large", "Flip 2 big homes!", 150f, flips: 2),
                Stage(7, "The Mansion", "Flip an office tower and a mansion!", 180f),
                Stage(8, "Sky High", "Flip 2 high rises!", 150f, flips: 2),
                Stage(9, "Big Business", "Flip a department store and a factory!", 180f),
                Stage(10, "Game Day", "Flip the Stadium!", 180f),
                Stage(11, "Top of the World", "Flip the SkyScraper, the biggest of them all!", 180f),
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
