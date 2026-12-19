using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// House Flippin > Set Up Font and Title:
/// 1. Generates the TextMesh Pro font asset for Lilita One (Assets/Fonts/LilitaOne) into
///    Assets/Resources/Fonts, with every character the game uses baked in. It stays dynamic, so a
///    character that isn't baked (a player name) is added when needed, and Liberation Sans is the
///    fallback for characters Lilita One doesn't have.
/// 2. Makes it TextMesh Pro's default font.
/// 3. Switches every TextMesh Pro text in the project's prefabs and open scenes to it.
/// 4. Copies a house to Resources for the title screen's logo, which flips it.
/// Runs by itself once when the editor opens the project and the font asset doesn't exist yet.
/// </summary>
[InitializeOnLoad]
public static class FontSetup
{
    private const string FontPath = "Assets/Fonts/LilitaOne/LilitaOne-Regular.ttf";
    private const string AssetPath = "Assets/Resources/" + GameFont.ResourcePath + ".asset";
    private const string FallbackPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
    private const string HouseSource = "Assets/Prefabs/Buildings/Flippable 06 Single Family.prefab";
    private const string HousePath = "Assets/Resources/" + TitleLogo.HouseResource + ".prefab";
    private static readonly string[] PrefabFolders = { "Assets/Prefabs", "Assets/Resources" };

    /// <summary>Baked into the atlas: printable ASCII and the extra punctuation the UI uses.</summary>
    private static string Characters
    {
        get
        {
            var sb = new StringBuilder();
            for (char c = ' '; c <= '~'; c++) sb.Append(c);
            sb.Append("\u2022\u2026\u2039\u203A\u2018\u2019\u201C\u201D\u2013\u2014\u00D7\u00A9\u2122\u00B7\u00E9\u00E8\u00E0\u00F1\u00FC\u00F6");
            return sb.ToString();
        }
    }

    static FontSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(AssetPath) || !File.Exists(FontPath)) return;
            Debug.Log("House Flippin: generating the Lilita One font asset for TextMesh Pro.\n" + Run());
        };
    }

    [MenuItem("House Flippin/Set Up Font and Title")]
    private static void SetUp()
    {
        string report = Run();
        Debug.Log("Font and title:\n" + report);
        EditorUtility.DisplayDialog("Font and title", report, "OK");
    }

    private static string Run()
    {
        var report = new StringBuilder();
        var asset = Generate(report);
        if (asset == null) return report.ToString();
        MakeDefault(asset, report);
        ApplyToPrefabs(asset, report);
        ApplyToOpenScenes(asset, report);
        CopyTitleHouse(report);
        AssetDatabase.SaveAssets();
        report.AppendLine().AppendLine("Commit Assets/Resources/Fonts, Assets/Resources/Title and the changed prefabs, and save the scene.");
        return report.ToString();
    }

    private static TMP_FontAsset Generate(StringBuilder report)
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null)
        {
            report.AppendLine($"• {FontPath} is missing. Nothing was changed.");
            return null;
        }

        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
        if (existing != null)
        {
            existing.TryAddCharacters(Characters, out string stillMissing);
            EditorUtility.SetDirty(existing);
            report.AppendLine($"• {AssetPath} already exists; checked its characters{Missing(stillMissing)}.");
            return existing;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
        // 90 pt sampling with 9 px padding in a 1024 atlas: crisp at every size the game uses, and a wide
        // enough distance field for the thick outlines and drop shadows on the logo and HUD.
        var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (asset == null)
        {
            report.AppendLine("• TextMesh Pro couldn't read the font. Nothing was changed.");
            return null;
        }
        asset.name = Path.GetFileNameWithoutExtension(AssetPath);
        asset.TryAddCharacters(Characters, out string missing);

        AssetDatabase.CreateAsset(asset, AssetPath);
        foreach (var texture in asset.atlasTextures)
        {
            if (texture == null) continue;
            texture.name = asset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(texture, asset);
        }
        asset.material.name = asset.name + " Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);

        // Keep what's baked when building (the dynamic data would otherwise be cleared).
        var so = new SerializedObject(asset);
        var clear = so.FindProperty("m_ClearDynamicDataOnBuild");
        if (clear != null)
        {
            clear.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackPath);
        if (fallback != null) asset.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(AssetPath);
        report.AppendLine($"• Generated {AssetPath} from Lilita One{Missing(missing)}. Liberation Sans fills in anything Lilita One lacks.");
        return asset;
    }

    private static string Missing(string missing) =>
        string.IsNullOrEmpty(missing) ? string.Empty : $" (not in the font, from the fallback: {missing})";

    private static void MakeDefault(TMP_FontAsset asset, StringBuilder report)
    {
        var settings = TMP_Settings.instance;
        if (settings == null)
        {
            report.AppendLine("• TMP Settings not found, so the default font wasn't changed (code-built UI uses Lilita One anyway).");
            return;
        }
        var so = new SerializedObject(settings);
        var property = so.FindProperty("m_defaultFontAsset");
        if (property == null) return;
        property.objectReferenceValue = asset;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
        report.AppendLine("• Made it TextMesh Pro's default font.");
    }

    private static void ApplyToPrefabs(TMP_FontAsset asset, StringBuilder report)
    {
        int changed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", PrefabFolders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || prefab.GetComponentInChildren<TMP_Text>(true) == null) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (Switch(root.GetComponentsInChildren<TMP_Text>(true), asset) > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    changed++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        report.AppendLine($"• Switched {changed} prefab(s) to Lilita One.");
    }

    private static void ApplyToOpenScenes(TMP_FontAsset asset, StringBuilder report)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
                count += Switch(root.GetComponentsInChildren<TMP_Text>(true), asset);
            if (count > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                report.AppendLine($"• Switched {count} text(s) in {scene.name}. Save the scene.");
            }
        }
    }

    private static int Switch(IEnumerable<TMP_Text> texts, TMP_FontAsset asset)
    {
        int count = 0;
        foreach (var text in texts)
        {
            if (text.font == asset) continue;
            text.font = asset;
            text.fontSharedMaterial = asset.material;
            EditorUtility.SetDirty(text);
            count++;
        }
        return count;
    }

    private static void CopyTitleHouse(StringBuilder report)
    {
        if (File.Exists(HousePath)) return;
        if (!File.Exists(HouseSource))
        {
            report.AppendLine($"• {HouseSource} not found, so the title logo has no house (it uses one from the scene if it can).");
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(HousePath));
        AssetDatabase.Refresh();
        if (AssetDatabase.CopyAsset(HouseSource, HousePath))
            report.AppendLine($"• Copied the Single Family house to {HousePath} for the title logo.");
    }
}
