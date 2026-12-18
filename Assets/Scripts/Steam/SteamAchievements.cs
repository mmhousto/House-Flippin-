#if HOUSEFLIPPIN_STEAM
using Steamworks;
using UnityEngine;

/// <summary>
/// Sends achievements to Steam. Compiled only with the HOUSEFLIPPIN_STEAM scripting define, once
/// Steamworks.NET and its SteamManager are in the project (see docs/MILESTONE3.md). The achievement
/// API names on Steam must match the IDs in HouseFlippin.Core.Achievements.
/// </summary>
public sealed class SteamAchievements : IAchievementBackend
{
    public void Unlock(string id)
    {
        if (!SteamManager.Initialized) return;
        SteamUserStats.SetAchievement(id);
        SteamUserStats.StoreStats();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        AchievementService.Backend = new SteamAchievements();
        AchievementService.SyncAll();
    }
}
#endif
