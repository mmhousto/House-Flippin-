using System;

namespace HouseFlippin.Core
{
    /// <summary>A pet that follows the player around. Purely cosmetic.</summary>
    public sealed class PetDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Kind { get; }
        /// <summary>The animal's prefab name in <see cref="PetCatalog.SourceFolder"/>, or null for no pet.</summary>
        public string Source { get; }
        /// <summary>Standing height in metres next to a normal-sized (Lv 1) player, who is about 1.8 m.</summary>
        public float Height { get; }

        public PetDef(string id, string name, string kind, string source, float height)
        {
            Id = id; Name = name; Kind = kind; Source = source; Height = height;
        }

        public bool IsNone => Source == null;
        public string Label => IsNone ? "No pet" : $"{Name} the {Kind}";
    }

    /// <summary>The pets on the character screen, from the Animals FREE pack.</summary>
    public static class PetCatalog
    {
        public const string NoneId = "NONE";
        public const string SourceFolder = "Assets/ithappy/Animals_FREE/Prefabs";
        /// <summary>Where the set-up pet prefabs live, under a Resources folder.</summary>
        public const string ResourceFolder = "Pets";

        public static readonly PetDef[] All =
        {
            new PetDef(NoneId, "No pet", "", null, 0f),
            new PetDef("DOG", "Biscuit", "dog", "Dog_001", 0.65f),
            new PetDef("KITTY", "Mittens", "cat", "Kitty_001", 0.4f),
            new PetDef("CHICKEN", "Nugget", "chicken", "Chicken_001", 0.45f),
            new PetDef("PENGUIN", "Waddles", "penguin", "Pinguin_001", 0.6f),
            new PetDef("TIGER", "Stripes", "tiger", "Tiger_001", 1.0f),
        };

        /// <summary>The pet with this ID, or no pet for an unknown, empty or edited ID.</summary>
        public static PetDef Get(string id)
        {
            foreach (var p in All)
                if (string.Equals(p.Id, id, StringComparison.Ordinal)) return p;
            return All[0];
        }

        public static string Normalize(string id) => Get(id).Id;

        /// <summary>The next pet in the list (wrapping), for a button that cycles through them.</summary>
        public static PetDef Next(string id) => All[(Array.IndexOf(All, Get(id)) + 1) % All.Length];
    }
}
