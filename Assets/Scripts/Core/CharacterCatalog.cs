using System;

namespace HouseFlippin.Core
{
    /// <summary>An sRGB colour from 0 to 1, kept free of UnityEngine so the catalog can be tested outside Unity.</summary>
    public readonly struct Rgb
    {
        public readonly float R, G, B;
        public Rgb(float r, float g, float b) { R = r; G = g; B = b; }

        /// <summary>From a hex value like 0xFFAA33.</summary>
        public static Rgb Hex(int rgb) => new Rgb(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }

    /// <summary>How a character is unlocked.</summary>
    public enum UnlockKind
    {
        /// <summary>Available from the start.</summary>
        Free,
        /// <summary>Unlocked by earning the achievement named in <see cref="CharacterDef.UnlockId"/>.</summary>
        Achievement,
        /// <summary>
        /// Bought in the store, as the product named in <see cref="CharacterDef.UnlockId"/>. Ownership comes
        /// only from the store (<see cref="IEntitlements"/>), never from the save file.
        /// </summary>
        Purchase,
    }

    /// <summary>Who owns which store products. Implemented by the platform store; nothing is owned without one.</summary>
    public interface IEntitlements
    {
        bool Owns(string productId);
    }

    /// <summary>No store: nothing is owned.</summary>
    public sealed class NoEntitlements : IEntitlements
    {
        public static readonly NoEntitlements Instance = new NoEntitlements();
        public bool Owns(string productId) => false;
    }

    /// <summary>A playable kid. Purely cosmetic: every character flips the same.</summary>
    public sealed class CharacterDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Blurb { get; }
        /// <summary>The name colour on the select screen (and the robot's tint if the model isn't set up).</summary>
        public Rgb Body { get; }
        public Rgb Arms { get; }
        public Rgb Legs { get; }
        /// <summary>
        /// The pack prefab, as a path under Assets/ without ".prefab". House Flippin > Set Up Characters
        /// turns it into Resources/Characters/{Id}.
        /// </summary>
        public string Model { get; }
        public bool HasModel => Model != null;
        /// <summary>Child objects to switch on, and off, in the model (a face, an outfit).</summary>
        public string[] Show { get; }
        public string[] Hide { get; }
        public UnlockKind Unlock { get; }
        /// <summary>The achievement ID (<see cref="UnlockKind.Achievement"/>) or store product ID (<see cref="UnlockKind.Purchase"/>).</summary>
        public string UnlockId { get; }

        public CharacterDef(string id, string name, string blurb, Rgb color, string model,
            UnlockKind unlock = UnlockKind.Free, string unlockId = null, string[] show = null, string[] hide = null)
        {
            Id = id; Name = name; Blurb = blurb; Model = model;
            Body = color; Arms = Rgb.Hex(0xF2F2F2); Legs = Rgb.Hex(0x2E2E2E);
            Unlock = unlock; UnlockId = unlockId;
            Show = show ?? Array.Empty<string>();
            Hide = hide ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// The characters on the character select screen: fed-up kids from the imported character packs.
    /// Some are unlocked by achievements and some are sold in the store. A character can change model
    /// without changing its saved ID.
    /// </summary>
    public static class CharacterCatalog
    {
        public const string DefaultId = "NIKO";
        /// <summary>Where the set-up character prefabs live, under a Resources folder.</summary>
        public const string ResourceFolder = "Characters";

        private const string Niko = "Niko&Capyta/Assets/Prefabs/";
        private const string Teddy = "TeddySuitKid/Assets/Prefabs/";
        private const string Teddy2099 = "TeddySuitKid2099/Assets/Prefabs/";
        private const string KungFu = "Kung Fu Pack/Assets/Prefabs/";
        private static readonly string[] AngryFace = { "HeadAngry" };
        private static readonly string[] CalmFace = { "HeadCalm" };

        public static readonly CharacterDef[] All =
        {
            // Free
            new CharacterDef(DefaultId, "Niko", "Told to tidy her room one time too many. Now the whole neighborhood gets flipped.",
                Rgb.Hex(0xFF6B6B), Niko + "Niko", show: AngryFace, hide: CalmFace),
            new CharacterDef("FOX", "Foxy", "Grounded for a week. Wears the fox suit out of pure spite.",
                Rgb.Hex(0xF4A259), Teddy + "Fox"),
            new CharacterDef("XIAOMAO", "Xiao Mao", "Skipped nap time. Every ounce of that crankiness goes into kung fu flips.",
                Rgb.Hex(0xF2C14E), KungFu + "XiaoMao"),

            // Earned with achievements
            new CharacterDef("BADGER", "Badge", "Lost at board games, then lost his temper. The board was only the beginning.",
                Rgb.Hex(0xB8B8B8), Teddy + "Badger", UnlockKind.Achievement, "COMBO_5"),
            new CharacterDef("PORKY", "Porky", "Was told dessert comes after dinner. Disagreed, loudly.",
                Rgb.Hex(0xF7A1C4), Teddy + "Porky", UnlockKind.Achievement, "FLIPS_100"),
            new CharacterDef("KOALA", "Koko", "Woken up early on a Saturday. Unforgivable.",
                Rgb.Hex(0x9AA5B1), Teddy + "Koala", UnlockKind.Achievement, "LEVEL_5"),
            new CharacterDef("GREENBEAR", "Gummy", "Somebody ate the last gummy bear. The block will pay.",
                Rgb.Hex(0x7BC67B), Teddy + "GreenBear", UnlockKind.Achievement, "WHOLE_BLOCK"),
            new CharacterDef("NIKOCAT", "Kitty Niko", "Wanted a kitten, got a cat costume. Still furious.",
                Rgb.Hex(0xC9C9D6), Niko + "NikoCatDressGrey", UnlockKind.Achievement, "LEVEL_10", AngryFace, CalmFace),
            new CharacterDef("XIONG", "Xiong", "Big bear energy, tiny patience.",
                Rgb.Hex(0xA47148), KungFu + "Xiong", UnlockKind.Achievement, "MANSION"),
            new CharacterDef("JIANTOU", "Jiantou", "Practised one move for a month. It's a flip.",
                Rgb.Hex(0x6FA8DC), KungFu + "Jiantou", UnlockKind.Achievement, "FACTORY"),
            new CharacterDef("CI", "Ci", "Banned from the trampoline. Found something bigger to flip.",
                Rgb.Hex(0xE06666), KungFu + "Ci", UnlockKind.Achievement, "STADIUM"),
            new CharacterDef("DASHI", "Dashi", "The grumpiest kid in town. Has flipped it all, twice.",
                Rgb.Hex(0xD4AF37), KungFu + "Dashi", UnlockKind.Achievement, "FINISHED"),

            // Store only (see IEntitlements)
            new CharacterDef("SPACEKID", "Space Cadet", "Couldn't go to space camp, so space came to the suburbs.",
                Rgb.Hex(0x8E7CC3), Teddy2099 + "TeddySuitKid2099", UnlockKind.Purchase, "character_space_cadet"),
            new CharacterDef("ASTROFOX", "Astro Fox", "Grounded on Earth. Literally.",
                Rgb.Hex(0xFF9F43), Teddy2099 + "FoxKid", UnlockKind.Purchase, "character_astro_fox"),
            new CharacterDef("TBOT", "T-Bot", "A robot teddy with a single setting: flip.",
                Rgb.Hex(0x4FC3F7), Teddy2099 + "TBot", UnlockKind.Purchase, "character_tbot"),
            new CharacterDef("NIKOPOLKA", "Polka Niko", "Dressed up for a party nobody invited her to.",
                Rgb.Hex(0xFF8FB1), Niko + "NikoCatDressPolkaDots", UnlockKind.Purchase, "character_polka_niko", AngryFace, CalmFace),
        };

        /// <summary>The character with this ID, or the default for an unknown, empty or edited ID.</summary>
        public static CharacterDef Get(string id)
        {
            foreach (var c in All)
                if (string.Equals(c.Id, id, StringComparison.Ordinal)) return c;
            return All[0];
        }

        /// <summary>A known ID: this one if it is known, else the default.</summary>
        public static string Normalize(string id) => Get(id).Id;

        /// <summary>Position of the character in <see cref="All"/> (0 for unknown IDs).</summary>
        public static int IndexOf(string id) => Array.IndexOf(All, Get(id));
    }

    /// <summary>Which characters the player may use.</summary>
    public static class CharacterUnlocks
    {
        /// <summary>
        /// True if the character can be played: free, its achievement is earned in <paramref name="save"/>,
        /// or the store says the product is owned. A purchase is never taken from the save file.
        /// </summary>
        public static bool IsUnlocked(CharacterDef character, SaveData save, IEntitlements store)
        {
            if (character == null) return false;
            switch (character.Unlock)
            {
                case UnlockKind.Free:
                    return true;
                case UnlockKind.Achievement:
                    var achievement = Achievements.Find(character.UnlockId);
                    return achievement != null && achievement.IsEarned(save);
                case UnlockKind.Purchase:
                    return store != null && !string.IsNullOrEmpty(character.UnlockId) && store.Owns(character.UnlockId);
                default:
                    return false;
            }
        }

        /// <summary>The chosen character if it is unlocked, else the default (so an edited settings file can't skip a lock).</summary>
        public static CharacterDef Playable(string id, SaveData save, IEntitlements store)
        {
            var character = CharacterCatalog.Get(id);
            return IsUnlocked(character, save, store) ? character : CharacterCatalog.All[0];
        }

        /// <summary>How to unlock a locked character, for the select screen.</summary>
        public static string HowToUnlock(CharacterDef character)
        {
            if (character == null) return string.Empty;
            switch (character.Unlock)
            {
                case UnlockKind.Achievement:
                    var achievement = Achievements.Find(character.UnlockId);
                    return achievement == null ? "Locked"
                        : achievement.Hidden ? "Earn a secret achievement" : $"Earn \"{achievement.Name}\": {achievement.Description}";
                case UnlockKind.Purchase:
                    return "Available in the store";
                default:
                    return string.Empty;
            }
        }

        /// <summary>How many characters are unlocked.</summary>
        public static int CountUnlocked(SaveData save, IEntitlements store)
        {
            int count = 0;
            foreach (var c in CharacterCatalog.All) if (IsUnlocked(c, save, store)) count++;
            return count;
        }
    }
}
