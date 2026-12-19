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

    public static void NotifyChanged() => Changed?.Invoke();
}
