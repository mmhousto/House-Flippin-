#if HOUSEFLIPPIN_STEAM
using HouseFlippin.Core;
using Steamworks;
using UnityEngine;

/// <summary>
/// Sends the stats in HouseFlippin.Core.PlayerStats to Steam. Compiled only with HOUSEFLIPPIN_STEAM.
/// Values are set locally whenever the save's stats change (cheap), and uploaded at most every
/// <see cref="UploadSeconds"/> and when the game closes, as Valve asks. A stat is only ever raised.
/// </summary>
public sealed class SteamStats : IStatsBackend
{
    private const float UploadSeconds = 30f;
    private bool dirty;
    private float lastUpload = -UploadSeconds;

    public void Report(SaveData save)
    {
        if (!SteamManager.Initialized || save == null) return;
        foreach (var stat in PlayerStats.All)
        {
            // False when the stat isn't set up in Steamworks yet: skip it.
            if (!SteamUserStats.GetStat(stat.ApiName, out int current)) continue;
            int value = stat.ValueFor(save);
            if (value > current && SteamUserStats.SetStat(stat.ApiName, value)) dirty = true;
        }
        if (dirty && Time.realtimeSinceStartup - lastUpload >= UploadSeconds) Upload();
    }

    private void Upload()
    {
        if (!dirty || !SteamManager.Initialized) return;
        if (SteamUserStats.StoreStats())
        {
            dirty = false;
            lastUpload = Time.realtimeSinceStartup;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!SteamManager.Initialized) return;
        var stats = new SteamStats();
        AchievementService.Stats = stats;
        Application.quitting += stats.Upload;
        stats.Report(SaveStore.Save);
    }
}
#endif
