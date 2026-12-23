using System;
using HouseFlippin.Core;

/// <summary>What a platform store (Steam, a console store...) must provide to sell characters.</summary>
public interface IStoreBackend : IEntitlements
{
    /// <summary>True when the store can be reached and can sell things.</summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Opens the store's own checkout for this product. The backend calls <see cref="Store.NotifyChanged"/>
    /// once the store confirms the purchase; the game never decides ownership itself.
    /// </summary>
    void Purchase(string productId);

    /// <summary>The store's localized price for a product ("$1.99"), or null if it isn't known yet.</summary>
    string PriceOf(string productId);

    /// <summary>True where purchases must be restorable from a button (the App Store requires it).</summary>
    bool CanRestore { get; }

    /// <summary>Asks the store to re-send past purchases (a new device, a reinstall).</summary>
    void Restore();

    /// <summary>Why the store isn't available, in words for the player ("Connecting..."), or null when it is.</summary>
    string Status { get; }

    /// <summary>Tries to reach the store again after it couldn't be reached. Does nothing if it's connected.</summary>
    void Reconnect();
}

/// <summary>
/// The game's door to in-app purchases. Ownership is asked of the platform store every time and is
/// never written to or read from the save file, so editing a save can't unlock a paid character.
/// With no backend installed (the default) nothing is for sale and nothing is owned.
/// </summary>
public static class Store
{
    private static IStoreBackend backend;

    /// <summary>The platform store. Set by a platform integration at start-up (see SteamStore).</summary>
    public static IStoreBackend Backend
    {
        get => backend;
        set
        {
            backend = value;
            NotifyChanged();
        }
    }

    /// <summary>Raised when ownership may have changed (a purchase, a refund, the store connecting).</summary>
    public static event Action Changed;

    public static IEntitlements Entitlements => (IEntitlements)backend ?? NoEntitlements.Instance;

    public static bool IsAvailable => backend != null && backend.IsAvailable;

    public static void Purchase(string productId)
    {
        if (!IsAvailable || string.IsNullOrEmpty(productId)) return;
        backend.Purchase(productId);
    }

    public static bool CanRestore => IsAvailable && backend.CanRestore;

    public static void Restore()
    {
        if (CanRestore) backend.Restore();
    }

    /// <summary>Localized price, or null when there's no store or it hasn't loaded prices.</summary>
    public static string PriceOf(string productId) => IsAvailable ? backend.PriceOf(productId) : null;

    /// <summary>True when a platform store is installed, available or not (it may still be connecting).</summary>
    public static bool HasBackend => backend != null;

    /// <summary>Why nothing can be bought right now, for the player, or null when the store is open.</summary>
    public static string Status => backend == null ? "There's no store on this platform." : backend.IsAvailable ? null : backend.Status ?? "The store isn't open yet.";

    public static void Reconnect() => backend?.Reconnect();

    public static void NotifyChanged() => Changed?.Invoke();
}
