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
    /// <summary>
    /// The game's two main characters: the faces on the title screen, the app icon, store art and posters.
    /// Both are free from the start.
    /// </summary>
    public static class MainCharacters
    {
        public const string Niko = CharacterCatalog.DefaultId;
        public const string Koko = "KOALA";
        public static readonly string[] All = { Niko, Koko };
    }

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
            // Free: the two main characters (Niko and Koko, the faces of the game) and Pink Niko
            new CharacterDef(DefaultId, "Niko", "Told to tidy her room one time too many. Now the whole neighborhood gets flipped.",
                Rgb.Hex(0xFF6B6B), Niko + "Niko", show: AngryFace, hide: CalmFace),
            new CharacterDef("KOALA", "Koko", "Niko's best friend and partner in flipping. Woken up early on a Saturday. Unforgivable.",
                Rgb.Hex(0x9AA5B1), Teddy + "Koala"),
            new CharacterDef("NIKOPINK", "Pink Niko", "Her brother said pink was for babies. He was wrong.",
                Rgb.Hex(0xF1948A), Niko + "NikoPinkDress", show: AngryFace, hide: CalmFace),

            // Earned with achievements
            new CharacterDef("FOX", "Foxy", "Grounded for a week. Wears the fox suit out of pure spite.",
                Rgb.Hex(0xF4A259), Teddy + "Fox", UnlockKind.Achievement, "LEVEL_5"),
            new CharacterDef("BALLOONFISH", "Bubbles", "Not allowed in the pool. Puffed up about it ever since.",
                Rgb.Hex(0x5DADE2), Teddy + "BalloonFish", UnlockKind.Achievement, "SPEEDY"),
            new CharacterDef("BADGER", "Badge", "Lost at board games, then lost his temper. The board was only the beginning.",
                Rgb.Hex(0xB8B8B8), Teddy + "Badger", UnlockKind.Achievement, "COMBO_5"),
            new CharacterDef("PORKY", "Porky", "Was told dessert comes after dinner. Disagreed, loudly.",
                Rgb.Hex(0xF7A1C4), Teddy + "Porky", UnlockKind.Achievement, "FLIPS_100"),
            new CharacterDef("GREENBEAR", "Gummy", "Somebody ate the last gummy bear. The block will pay.",
                Rgb.Hex(0x7BC67B), Teddy + "GreenBear", UnlockKind.Achievement, "WHOLE_BLOCK"),
            new CharacterDef("NIKOCAT", "Kitty Niko", "Wanted a kitten, got a cat costume. Still furious.",
                Rgb.Hex(0xC9C9D6), Niko + "NikoCatDressGrey", UnlockKind.Achievement, "LEVEL_10", AngryFace, CalmFace),
            new CharacterDef("NIKOSUN", "Sunny Niko", "Dressed for a picnic. It rained.",
                Rgb.Hex(0xF7DC6F), Niko + "NikoYellowDress", UnlockKind.Achievement, "MANSION", AngryFace, CalmFace),
            new CharacterDef("NIKOGLOW", "Glow Niko", "Supposed to be asleep an hour ago.",
                Rgb.Hex(0x58D68D), Niko + "NikoCatDressFlashGreen", UnlockKind.Achievement, "SKYSCRAPER", AngryFace, CalmFace),
            new CharacterDef("NIKOROSE", "Rosy Niko", "A thousand flips and still not tired.",
                Rgb.Hex(0xEC7FA9), Niko + "NikoCatDressPink", UnlockKind.Achievement, "FLIPS_1000", AngryFace, CalmFace),
            new CharacterDef("SPACEBADGE", "Space Badge", "Flipped the whole town. Now eyeing the moon.",
                Rgb.Hex(0xAAB7B8), Teddy2099 + "BadgerKid", UnlockKind.Achievement, "FINISHED"),

            // Store only (see IEntitlements and StoreCatalog)
            new CharacterDef("SPACEKID", "Space Cadet", "Couldn't go to space camp, so space came to the suburbs.",
                Rgb.Hex(0x8E7CC3), Teddy2099 + "TeddySuitKid2099", UnlockKind.Purchase, StoreCatalog.SpaceCadet),
            new CharacterDef("ASTROFOX", "Astro Fox", "Grounded on Earth. Literally.",
                Rgb.Hex(0xFF9F43), Teddy2099 + "FoxKid", UnlockKind.Purchase, StoreCatalog.AstroFox),
            new CharacterDef("TBOT", "T-Bot", "A robot teddy with a single setting: flip.",
                Rgb.Hex(0x4FC3F7), Teddy2099 + "TBot", UnlockKind.Purchase, StoreCatalog.TBot),
            new CharacterDef("SPACEFISH", "Space Fish", "Too puffy for the pool, so she tried orbit instead. Splashdown was rough.",
                Rgb.Hex(0x48C9B0), Teddy2099 + "BalloonFishKid", UnlockKind.Purchase, StoreCatalog.SpaceFish),
            new CharacterDef("NIKOPOLKA", "Polka Niko", "Dressed up for a party nobody invited her to.",
                Rgb.Hex(0xFF8FB1), Niko + "NikoCatDressPolkaDots", UnlockKind.Purchase, StoreCatalog.PolkaNiko, AngryFace, CalmFace),

            // The Kung Fu Pack: each kid on their own, or all five in the bundle
            new CharacterDef("XIAOMAO", "Xiao Mao", "Skipped nap time. Every ounce of that crankiness goes into kung fu flips.",
                Rgb.Hex(0xF2C14E), KungFu + "XiaoMao", UnlockKind.Purchase, StoreCatalog.XiaoMao),
            new CharacterDef("XIONG", "Xiong", "Big bear energy, tiny patience.",
                Rgb.Hex(0xA47148), KungFu + "Xiong", UnlockKind.Purchase, StoreCatalog.Xiong),
            new CharacterDef("JIANTOU", "Jiantou", "Practised one move for a month. It's a flip.",
                Rgb.Hex(0x6FA8DC), KungFu + "Jiantou", UnlockKind.Purchase, StoreCatalog.Jiantou),
            new CharacterDef("CI", "Ci", "Banned from the trampoline. Found something bigger to flip.",
                Rgb.Hex(0xE06666), KungFu + "Ci", UnlockKind.Purchase, StoreCatalog.Ci),
            new CharacterDef("DASHI", "Dashi", "The grumpiest kid in town. Has flipped it all, twice.",
                Rgb.Hex(0xD4AF37), KungFu + "Dashi", UnlockKind.Purchase, StoreCatalog.Dashi),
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
                    // Earned once is enough: New Game resets the stats some achievements are worked out from
                    // (story finished, highest stage, level), but earned achievements are kept.
                    var achievement = Achievements.Find(character.UnlockId);
                    return achievement != null && save != null && (save.HasAchievement(achievement.Id) || achievement.IsEarned(save));
                case UnlockKind.Purchase:
                    if (store == null || string.IsNullOrEmpty(character.UnlockId)) return false;
                    foreach (var product in StoreCatalog.ProductsFor(character))
                        if (store.Owns(product.Id)) return true;
                    return false;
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
                    var bundle = StoreCatalog.BundleFor(character);
                    return bundle != null ? $"Buy on its own, or in the {bundle.Name}" : "Available in the store";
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

    /// <summary>Something sold in the store: one kid, or a bundle of kids.</summary>
    public sealed class StoreProduct
    {
        /// <summary>The product ID, the same in App Store Connect and in the Steam DLC table.</summary>
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        /// <summary>The kids it unlocks.</summary>
        public string[] CharacterIds { get; }
        public bool IsBundle => CharacterIds.Length > 1;

        public StoreProduct(string id, string name, string description, params string[] characterIds)
        {
            Id = id; Name = name; Description = description; CharacterIds = characterIds ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// Every product in the store. All are non-consumable (bought once, owned for good). The store backend
    /// is the only judge of ownership; see <see cref="IEntitlements"/>.
    /// </summary>
    public static class StoreCatalog
    {
        public const string SpaceCadet = "houseflippin.kid.space_cadet";
        public const string AstroFox = "houseflippin.kid.astro_fox";
        public const string TBot = "houseflippin.kid.tbot";
        public const string SpaceFish = "houseflippin.kid.space_fish";
        public const string PolkaNiko = "houseflippin.kid.polka_niko";
        public const string XiaoMao = "houseflippin.kid.xiao_mao";
        public const string Xiong = "houseflippin.kid.xiong";
        public const string Jiantou = "houseflippin.kid.jiantou";
        public const string Ci = "houseflippin.kid.ci";
        public const string Dashi = "houseflippin.kid.dashi";
        public const string KungFuPack = "houseflippin.pack.kung_fu";
        public const string SpacePack = "houseflippin.pack.space";

        public static readonly StoreProduct[] All =
        {
            new StoreProduct(SpaceCadet, "Space Cadet", "Play as Space Cadet, the kid who brought space camp to the suburbs.", "SPACEKID"),
            new StoreProduct(AstroFox, "Astro Fox", "Play as Astro Fox, grounded on Earth. Literally.", "ASTROFOX"),
            new StoreProduct(TBot, "T-Bot", "Play as T-Bot, a robot teddy with a single setting: flip.", "TBOT"),
            new StoreProduct(SpaceFish, "Space Fish", "Play as Space Fish, back from orbit and puffed up about it.", "SPACEFISH"),
            new StoreProduct(PolkaNiko, "Polka Niko", "Play as Niko in her polka-dot party outfit.", "NIKOPOLKA"),
            new StoreProduct(XiaoMao, "Xiao Mao", "Play as Xiao Mao from the Kung Fu Pack.", "XIAOMAO"),
            new StoreProduct(Xiong, "Xiong", "Play as Xiong from the Kung Fu Pack.", "XIONG"),
            new StoreProduct(Jiantou, "Jiantou", "Play as Jiantou from the Kung Fu Pack.", "JIANTOU"),
            new StoreProduct(Ci, "Ci", "Play as Ci from the Kung Fu Pack.", "CI"),
            new StoreProduct(Dashi, "Dashi", "Play as Dashi from the Kung Fu Pack.", "DASHI"),
            new StoreProduct(SpacePack, "Space Pack", "All four space kids: Space Cadet, Astro Fox, Space Fish and T-Bot.",
                "SPACEKID", "ASTROFOX", "SPACEFISH", "TBOT"),
            new StoreProduct(KungFuPack, "Kung Fu Pack", "All five Kung Fu kids: Xiao Mao, Xiong, Jiantou, Ci and Dashi.",
                "XIAOMAO", "XIONG", "JIANTOU", "CI", "DASHI"),
        };

        public static StoreProduct Get(string id)
        {
            foreach (var p in All) if (p.Id == id) return p;
            return null;
        }

        /// <summary>Every product that unlocks this kid: their own, then any bundle they're in.</summary>
        public static System.Collections.Generic.IEnumerable<StoreProduct> ProductsFor(CharacterDef character)
        {
            if (character == null) yield break;
            foreach (var p in All)
                if (!p.IsBundle && p.Id == character.UnlockId) yield return p;
            foreach (var p in All)
                if (p.IsBundle && Array.IndexOf(p.CharacterIds, character.Id) >= 0) yield return p;
        }

        /// <summary>The bundle this kid is in, if any.</summary>
        public static StoreProduct BundleFor(CharacterDef character)
        {
            foreach (var p in ProductsFor(character)) if (p.IsBundle) return p;
            return null;
        }
    }
}
