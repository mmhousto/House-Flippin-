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

    /// <summary>A playable character. Purely cosmetic: every character flips the same.</summary>
    public sealed class CharacterDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Blurb { get; }
        /// <summary>Robot colours (and the swatch on the select screen).</summary>
        public Rgb Body { get; }
        public Rgb Arms { get; }
        public Rgb Legs { get; }
        /// <summary>
        /// The character model's file name in <see cref="CharacterCatalog.ModelFolder"/>, or null for the
        /// tinted robot. House Flippin > Set Up Characters turns it into Resources/Characters/{Id}.
        /// </summary>
        public string Model { get; }
        public bool HasModel => Model != null;

        public CharacterDef(string id, string name, string blurb, Rgb body, Rgb arms, Rgb legs, string model = null)
        {
            Id = id; Name = name; Blurb = blurb; Body = body; Arms = arms; Legs = legs; Model = model;
        }
    }

    /// <summary>
    /// The characters on the character select screen: colour schemes on the Starter Assets robot,
    /// and people from the imported low-poly character pack. A character can change model
    /// without changing its saved ID.
    /// </summary>
    public static class CharacterCatalog
    {
        public const string DefaultId = "FLIP";
        public const string ModelFolder = "Assets/Floreswa/Models";
        /// <summary>Where the set-up character prefabs live, under a Resources folder.</summary>
        public const string ResourceFolder = "Characters";

        public static readonly CharacterDef[] All =
        {
            new CharacterDef(DefaultId, "Flip", "The original flipper. Hard hat, harder work ethic.",
                Rgb.Hex(0xF2B630), Rgb.Hex(0xF2F2F2), Rgb.Hex(0x3D5A80)),
            new CharacterDef("DOTTIE", "Dottie Deed", "Top realtor in Uptown. Never met a house she couldn't sell upside down.",
                Rgb.Hex(0xE76F8A), Rgb.Hex(0xFFF1E6), Rgb.Hex(0x5B3758)),
            new CharacterDef("BRICK", "Big Brick", "Retired demolition champ. Lifts with the legs.",
                Rgb.Hex(0xC8553D), Rgb.Hex(0x8A8A8A), Rgb.Hex(0x2E2E2E), "male03_3"),
            new CharacterDef("MINTY", "Minty Fresh", "Interior designer with an eye for curb appeal, from any angle.",
                Rgb.Hex(0x5FD3B4), Rgb.Hex(0xFFFFFF), Rgb.Hex(0x2A6F6B), "male02_2"),
            new CharacterDef("HANK", "Handy Hank", "Weekend DIY hero. Has never read the instructions.",
                Rgb.Hex(0x6289BB), Rgb.Hex(0xC8955B), Rgb.Hex(0x4D4540), "male01_1"),
            new CharacterDef("NOVA", "Nova Lot", "Night-shift contractor. Flips best after dark.",
                Rgb.Hex(0x6C63FF), Rgb.Hex(0x1F1D36), Rgb.Hex(0xF5C542)),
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
}
