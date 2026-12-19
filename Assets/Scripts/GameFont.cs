using TMPro;
using UnityEngine;

/// <summary>
/// The game's one font: Lilita One (SIL Open Font License, Assets/Fonts/LilitaOne/OFL.txt).
/// Its TextMesh Pro asset is made by House Flippin > Set Up Font and Title (it also runs by itself the
/// first time the editor opens the project without it) and lives in Resources so code-built UI can use it.
/// It is also TMP's default font, so anything else made with TextMesh Pro gets it too.
/// </summary>
public static class GameFont
{
    public const string ResourcePath = "Fonts/LilitaOne SDF";

    private static TMP_FontAsset font;
    private static bool looked;

    /// <summary>The font asset, or null before it has been generated (TMP's default is used then).</summary>
    public static TMP_FontAsset Font
    {
        get
        {
            if (!looked || font == null)
            {
                looked = true;
                font = Resources.Load<TMP_FontAsset>(ResourcePath);
            }
            return font;
        }
    }

    /// <summary>Gives a text the game font (no change if it hasn't been generated yet).</summary>
    public static void Apply(TMP_Text text)
    {
        var f = Font;
        if (text != null && f != null && text.font != f) text.font = f;
    }
}
