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
        public Rgb Body { get; }
        public Rgb Arms { get; }
        public Rgb Legs { get; }

        public CharacterDef(string id, string name, string blurb, Rgb body, Rgb arms, Rgb legs)
        {
            Id = id; Name = name; Blurb = blurb; Body = body; Arms = arms; Legs = legs;
        }
    }

    /// <summary>
    /// The characters on the character select screen. For now they are colour schemes on the
    /// Starter Assets robot; a real model can replace one later without changing the saved ID.
    /// </summary>
    public static class CharacterCatalog
    {
        public const string DefaultId = "FLIP";

        public static readonly CharacterDef[] All =
        {
            new CharacterDef(DefaultId, "Flip", "The original flipper. Hard hat, harder work ethic.",
                Rgb.Hex(0xF2B630), Rgb.Hex(0xF2F2F2), Rgb.Hex(0x3D5A80)),
            new CharacterDef("DOTTIE", "Dottie Deed", "Top realtor in Uptown. Never met a house she couldn't sell upside down.",
                Rgb.Hex(0xE76F8A), Rgb.Hex(0xFFF1E6), Rgb.Hex(0x5B3758)),
            new CharacterDef("BRICK", "Big Brick", "Retired demolition champ. Lifts with the legs.",
                Rgb.Hex(0xC8553D), Rgb.Hex(0x8A8A8A), Rgb.Hex(0x2E2E2E)),
            new CharacterDef("MINTY", "Minty Fresh", "Interior designer with an eye for curb appeal, from any angle.",
                Rgb.Hex(0x5FD3B4), Rgb.Hex(0xFFFFFF), Rgb.Hex(0x2A6F6B)),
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
