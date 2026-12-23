#if HOUSEFLIPPIN_STEAM
using System.Collections.Generic;
using HouseFlippin.Core;
using Steamworks;
using UnityEngine;

/// <summary>
/// Sells characters as Steam DLC. Compiled only with the HOUSEFLIPPIN_STEAM scripting define, once
/// Steamworks.NET and its SteamManager are in the project (see docs/MILESTONE3.md).
/// Ownership is checked with the Steam client (BIsDlcInstalled) every time, so it can't be faked by
/// editing local files. Create one DLC per paid kid in Steamworks and put its App ID below.
/// Bundles (the Kung Fu Pack, the Space Pack) are Steam store bundles of those DLCs: buying one grants each DLC, so
/// a bundle is never checked itself; put its bundle ID in BundleIds so the overlay can open its page.
/// </summary>
public sealed class SteamStore : IStoreBackend
{
    /// <summary>Store product ID (HouseFlippin.Core.StoreCatalog) to Steam DLC App ID. Fill in from Steamworks.</summary>
    private static readonly Dictionary<string, uint> DlcAppIds = new Dictionary<string, uint>
    {
        // { StoreCatalog.SpaceCadet, 0 },
        // { StoreCatalog.AstroFox, 0 },
        // { StoreCatalog.TBot, 0 },
        // { StoreCatalog.SpaceFish, 0 },
        // { StoreCatalog.PolkaNiko, 0 },
        // { StoreCatalog.XiaoMao, 0 },
        // { StoreCatalog.Xiong, 0 },
        // { StoreCatalog.Jiantou, 0 },
        // { StoreCatalog.Ci, 0 },
        // { StoreCatalog.Dashi, 0 },
    };

    /// <summary>Bundle product ID to Steam store bundle ID (from the bundle's store page URL).</summary>
    private static readonly Dictionary<string, uint> BundleIds = new Dictionary<string, uint>
    {
        // { StoreCatalog.KungFuPack, 0 },
        // { StoreCatalog.SpacePack, 0 },
    };

    private Callback<DlcInstalled_t> dlcInstalled; // kept alive so Steam keeps calling it

    public bool IsAvailable => SteamManager.Initialized && DlcAppIds.Count > 0;

    public bool Owns(string productId)
    {
        if (!SteamManager.Initialized || productId == null || !DlcAppIds.TryGetValue(productId, out uint appId) || appId == 0)
            return false;
        return SteamApps.BIsDlcInstalled(new AppId_t(appId));
    }


    public string PriceOf(string productId) => null; // Steam shows the price in its own overlay

    public bool CanRestore => false; // Steam owns the DLC; nothing to restore

    public void Restore() { }

    public string Status => IsAvailable ? null : "The Steam store isn't set up yet.";

    public void Reconnect() { } // Steam keeps its own connection

    public void Purchase(string productId)
    {
        if (!SteamManager.Initialized || productId == null) return;
        if (BundleIds.TryGetValue(productId, out uint bundleId) && bundleId != 0)
        {
            SteamFriends.ActivateGameOverlayToWebPage("https://store.steampowered.com/bundle/" + bundleId + "/");
            return;
        }
        if (!DlcAppIds.TryGetValue(productId, out uint appId) || appId == 0) return;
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
