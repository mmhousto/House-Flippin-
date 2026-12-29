using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// The switch for whether Windows builds are Steam builds.
///
/// Turn it on or off with <b>House Flippin ▸ Build ▸ Windows Build Is for Steam</b> (ticked = Steam), or set
/// <c>windowsForSteam</c> in <c>ProjectSettings/HouseFlippinBuild.asset</c>. It's saved there, so it's in git and
/// CI builds use it too.
///
/// On (the default): Windows builds have Steam achievements, stats, leaderboards, DLC and Steam names in
/// Online Frenzy, and ship steam_api64.dll. Off: a plain Windows build for a store other than Steam. The Steam
/// code is compiled out (<c>HOUSEFLIPPIN_STEAM</c> removed, <c>DISABLESTEAMWORKS</c> added), the game never
/// starts Steam, and the Steam DLLs and steam_appid.txt are left out of the build. Mac and Linux builds are
/// always Steam builds.
///
/// Windows, Mac and Linux share one list of scripting defines (Standalone), so the defines follow the
/// platform you're on: they're set when the switch changes, when the platform is switched, and when the
/// editor loads. A build whose defines don't match the switch stops with a message instead of shipping the
/// wrong thing.
/// </summary>
[FilePath("ProjectSettings/HouseFlippinBuild.asset", FilePathAttribute.Location.ProjectFolder)]
public class SteamBuildSwitch : ScriptableSingleton<SteamBuildSwitch>
{
    [Tooltip("Windows builds are Steam builds (Steamworks on, steam_api64.dll included). Off for a Windows build sold anywhere else.")]
    public bool windowsForSteam = true;

    private const string MenuPath = "House Flippin/Build/Windows Build Is for Steam";
    private const string SteamDefine = "HOUSEFLIPPIN_STEAM";
    private const string NoSteamworksDefine = "DISABLESTEAMWORKS";

    public static bool WindowsForSteam
    {
        get => instance.windowsForSteam;
        set
        {
            if (instance.windowsForSteam == value) return;
            instance.windowsForSteam = value;
            instance.Save(true);
            ApplyDefines(EditorUserBuildSettings.activeBuildTarget);
        }
    }

    [MenuItem(MenuPath, priority = 0)]
    private static void Toggle()
    {
        WindowsForSteam = !WindowsForSteam;
        Debug.Log(WindowsForSteam
            ? "Windows builds are now Steam builds."
            : "Windows builds are now non-Steam builds: no Steamworks, no steam_api64.dll.");
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleCheck()
    {
        Menu.SetChecked(MenuPath, WindowsForSteam);
        return true;
    }

    private static bool IsWindows(BuildTarget target) =>
        target == BuildTarget.StandaloneWindows || target == BuildTarget.StandaloneWindows64;

    private static bool IsDesktop(BuildTarget target) =>
        IsWindows(target) || target == BuildTarget.StandaloneOSX || target == BuildTarget.StandaloneLinux64;

    /// <summary>Whether a build for this platform should have Steam.</summary>
    public static bool WantsSteam(BuildTarget target) => !IsWindows(target) || WindowsForSteam;

    private static HashSet<string> CurrentDefines() =>
        new HashSet<string>(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone)
            .Split(';').Select(d => d.Trim()).Where(d => d.Length > 0));

    private static bool DefinesMatch(BuildTarget target)
    {
        var defines = CurrentDefines();
        bool steam = WantsSteam(target);
        return defines.Contains(SteamDefine) == steam && defines.Contains(NoSteamworksDefine) == !steam;
    }

    /// <summary>Sets the Standalone defines for a build on this platform. Returns true if they changed (Unity recompiles).</summary>
    public static bool ApplyDefines(BuildTarget target)
    {
        if (!IsDesktop(target) || DefinesMatch(target)) return false;
        var defines = CurrentDefines();
        if (WantsSteam(target))
        {
            defines.Add(SteamDefine);
            defines.Remove(NoSteamworksDefine);
        }
        else
        {
            defines.Remove(SteamDefine);
            defines.Add(NoSteamworksDefine);
        }
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Standalone, string.Join(";", defines.OrderBy(d => d)));
        Debug.Log($"Steam is {(WantsSteam(target) ? "on" : "off")} for {target} builds: scripting defines updated.");
        return true;
    }

    [InitializeOnLoadMethod]
    private static void OnEditorLoad()
    {
        // After Steamworks.NET's own setup, which also runs on a delayed call.
        EditorApplication.delayCall += () => ApplyDefines(EditorUserBuildSettings.activeBuildTarget);
    }

    private class PlatformChange : IActiveBuildTargetChanged
    {
        public int callbackOrder => 0;
        public void OnActiveBuildTargetChanged(BuildTarget previousTarget, BuildTarget newTarget) => ApplyDefines(newTarget);
    }

    private class BuildCheck : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (!IsDesktop(target) || DefinesMatch(target)) return;
            // Changing defines now doesn't change the scripts already compiled for this build.
            ApplyDefines(target);
            throw new BuildFailedException(
                $"The scripting defines didn't match \"{MenuPath}\" ({(WantsSteam(target) ? "Steam" : "no Steam")} for {target}). " +
                "They've been fixed and Unity is recompiling: build again once it's done.");
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (!IsWindows(target) || WantsSteam(target)) return;
            // Not a Steam build: leave Steam's files out.
            string exe = report.summary.outputPath;
            string folder = Path.GetDirectoryName(exe);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            var removed = new List<string>();
            foreach (var name in new[] { "steam_api64.dll", "steam_api.dll", "steam_appid.txt" })
                foreach (var file in Directory.GetFiles(folder, name, SearchOption.AllDirectories))
                {
                    File.Delete(file);
                    removed.Add(Path.GetFileName(file));
                }
            Debug.Log(removed.Count > 0
                ? "Non-Steam Windows build: left out " + string.Join(", ", removed.Distinct()) + "."
                : "Non-Steam Windows build: no Steam files to leave out.");
        }
    }
}
