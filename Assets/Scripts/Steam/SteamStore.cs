#if HOUSEFLIPPIN_STEAM
using System.Collections.Generic;
using Steamworks;
using UnityEngine;

/// <summary>
/// Sells characters as Steam DLC. Compiled only with the HOUSEFLIPPIN_STEAM scripting define, once
/// Steamworks.NET and its SteamManager are in the project (see docs/MILESTONE3.md).
/// Ownership is checked with the Steam client (BIsDlcInstalled) every time, so it can't be faked by
/// editing local files. Create one DLC per paid character in Steamworks and put its App ID below.
/// </summary>
public sealed class SteamStore : IStoreBackend
{
    /// <summary>Store product ID (CharacterDef.UnlockId) to Steam DLC App ID. Fill in from Steamworks.</summary>
    private static readonly Dictionary<string, uint> DlcAppIds = new Dictionary<string, uint>
    {
        // { "character_space_cadet", 0 },
        // { "character_astro_fox", 0 },
        // { "character_tbot", 0 },
        // { "character_polka_niko", 0 },
    };

    private Callback<DlcInstalled_t> dlcInstalled; // kept alive so Steam keeps calling it

    public bool IsAvailable => SteamManager.Initialized && DlcAppIds.Count > 0;

    public bool Owns(string productId)
    {
        if (!SteamManager.Initialized || productId == null || !DlcAppIds.TryGetValue(productId, out uint appId) || appId == 0)
            return false;
        return SteamApps.BIsDlcInstalled(new AppId_t(appId));
    }

    public void Purchase(string productId)
    {
        if (!SteamManager.Initialized || !DlcAppIds.TryGetValue(productId, out uint appId) || appId == 0) return;
        // Steam handles payment in its overlay; DlcInstalled_t arrives when the DLC is owned.
        SteamFriends.ActivateGameOverlayToStore(new AppId_t(appId), EOverlayToStoreFlag.k_EOverlayToStoreFlag_None);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!SteamManager.Initialized) return;
        var store = new SteamStore();
        store.dlcInstalled = Callback<DlcInstalled_t>.Create(_ => Store.NotifyChanged());
        Store.Backend = store;
    }
}
#endif
