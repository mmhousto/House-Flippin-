using System;
using System.IO;
using HouseFlippin.Core;
using UnityEngine;

/// <summary>
/// Loads and saves progress (save.json) and options (settings.json) in
/// Application.persistentDataPath. Files are written to a temporary file first and
/// then swapped in, so a crash mid-write can't corrupt the save. A save that can't be
/// read is copied to save.json.corrupt (not deleted) and the game starts fresh.
/// </summary>
public static class SaveStore
{
    private const string SaveFile = "save.json";
    private const string SettingsFile = "settings.json";
    private const string BindingsFile = "bindings.json";

    private static SaveData save;
    private static SettingsData settings;

    /// <summary>Raised after options change (volume, screen shake...).</summary>
    public static event Action SettingsChanged;

    public static SaveData Save => save ??= LoadSave();
    public static SettingsData Settings => settings ??= LoadSettings();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        save = null;
        settings = null;
        SettingsChanged = null;
    }

    private static string PathOf(string file) => Path.Combine(Application.persistentDataPath, file);

    public static void WriteSave() => WriteAtomic(PathOf(SaveFile), SaveCodec.Write(Save));

    /// <summary>Starts a new game: progress is reset; records (best times, lifetime stats, achievements) are kept.</summary>
    public static void NewGame()
    {
        var old = Save;
        save = new SaveData
        {
            TotalFlips = old.TotalFlips,
            BestTimes = (float[])old.BestTimes.Clone(),
            BestCombo = old.BestCombo,
            BestTimeAttack = old.BestTimeAttack,
            BestStoryTime = old.BestStoryTime,
            FastClear = old.FastClear,
            FlippedHouses = old.FlippedHouses,
            EarnedAchievements = new System.Collections.Generic.List<string>(old.EarnedAchievements),
        };
        WriteSave();
    }

    public static void WriteSettings()
    {
        WriteAtomic(PathOf(SettingsFile), SaveCodec.WriteSettings(Settings));
    }

    /// <summary>Saved control rebinds, or null if there are none or the file isn't one this game wrote.</summary>
    public static string ReadBindings()
    {
        string path = PathOf(BindingsFile);
        string text = ReadText(path);
        if (text == null) return null;
        if (BindingOverrides.IsSafe(text)) return text;
        Quarantine(path);
        return null;
    }

    public static void WriteBindings(string json)
    {
        if (BindingOverrides.IsSafe(json)) WriteAtomic(PathOf(BindingsFile), json);
        else Debug.LogWarning("Control changes were not saved: unexpected binding data.");
    }

    /// <summary>Applies the options to the engine and tells listeners (music, effects).</summary>
    public static void ApplySettings()
    {
        var s = Settings;
        AudioListener.volume = s.MasterVolume;
        if (SupportsFullscreenToggle && Screen.fullScreen != s.Fullscreen) Screen.fullScreen = s.Fullscreen;
        ScreenBrightness.Apply(s.Brightness);
        SettingsChanged?.Invoke();
    }

    public static bool SupportsFullscreenToggle =>
        Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.OSXPlayer ||
        Application.platform == RuntimePlatform.LinuxPlayer;

    private static SaveData LoadSave()
    {
        string text = ReadText(PathOf(SaveFile));
        if (text == null) return new SaveData();
        if (SaveCodec.TryRead(text, out var loaded)) return loaded;
        Quarantine(PathOf(SaveFile));
        return new SaveData();
    }

    private static SettingsData LoadSettings()
    {
        string text = ReadText(PathOf(SettingsFile));
        return text == null ? new SettingsData() : SaveCodec.ReadSettings(text);
    }

    private static string ReadText(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            if (info.Length > MiniJson.MaxLength)
            {
                Quarantine(path);
                return null;
            }
            return File.ReadAllText(path);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Could not read {Path.GetFileName(path)}: {e.Message}");
            return null;
        }
    }

    private static void Quarantine(string path)
    {
        try
        {
            File.Copy(path, path + ".corrupt", true);
            Debug.LogWarning($"{Path.GetFileName(path)} could not be read. A copy was kept as {Path.GetFileName(path)}.corrupt and a fresh one will be used.");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"{Path.GetFileName(path)} could not be read or copied aside: {e.Message}");
        }
    }

    private static void WriteAtomic(string path, string text)
    {
        string temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp, text);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        catch (Exception replaceError)
        {
            // Some platforms don't support File.Replace; fall back to a plain write.
            try
            {
                File.WriteAllText(path, text);
                if (File.Exists(temp)) File.Delete(temp);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not save {Path.GetFileName(path)}: {e.Message} ({replaceError.Message})");
            }
        }
    }
}
