#if HOUSEFLIPPIN_IAP && (UNITY_IOS || UNITY_EDITOR)
using System;
using System.Collections.Generic;
using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;
#if !UNITY_EDITOR
using UnityEngine.Purchasing.Security;
#endif

/// <summary>
/// Sells kids on the App Store with Unity IAP. Compiled only with the HOUSEFLIPPIN_IAP scripting define,
/// once the In-App Purchasing package is installed and its receipt obfuscator has been run
/// (see docs/STORES.md). Every product in StoreCatalog is a non-consumable.
///
/// Ownership comes only from receipts that pass validation against Apple's certificate (AppleTangle)
/// for this app's bundle ID. It is kept in memory, never saved, so editing a save can't unlock anything.
/// Apple requires a Restore Purchases button for non-consumables; the character screen shows one.
/// Not compiled here: check it against the installed Unity IAP version.
/// </summary>
public sealed class AppStoreStore : IStoreBackend, IDetailedStoreListener
{
    private IStoreController controller;
    private IExtensionProvider extensions;
    private readonly HashSet<string> owned = new HashSet<string>();

    public bool IsAvailable => controller != null;
    public bool CanRestore => controller != null;

    public bool Owns(string productId) => productId != null && owned.Contains(productId);

    public string PriceOf(string productId) => controller?.products.WithID(productId)?.metadata.localizedPriceString;

    public void Purchase(string productId)
    {
        var product = controller?.products.WithID(productId);
        if (product != null && product.availableToPurchase) controller.InitiatePurchase(product);
    }

    public void Restore()
    {
        extensions?.GetExtension<IAppleExtensions>().RestoreTransactions((ok, _) => { if (ok) Store.NotifyChanged(); });
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        var store = new AppStoreStore();
        var builder = ConfigurationBuilder.Instance(StandardPurchasingModule.Instance());
        foreach (var p in StoreCatalog.All) builder.AddProduct(p.Id, ProductType.NonConsumable);
        UnityPurchasing.Initialize(store, builder);
    }

    public void OnInitialized(IStoreController storeController, IExtensionProvider extensionProvider)
    {
        controller = storeController;
        extensions = extensionProvider;
        foreach (var product in controller.products.all)
            if (product.hasReceipt && IsValid(product)) owned.Add(product.definition.id);
        Store.Backend = this;
    }

    public PurchaseProcessingResult ProcessPurchase(PurchaseEventArgs e)
    {
        if (IsValid(e.purchasedProduct))
        {
            owned.Add(e.purchasedProduct.definition.id);
            Store.NotifyChanged();
        }
        return PurchaseProcessingResult.Complete;
    }

    /// <summary>True if the product's receipt is signed by Apple for this app and contains this product.</summary>
    private static bool IsValid(Product product)
    {
#if UNITY_EDITOR
        return true; // the editor's fake store has no signed receipts
#else
        try
        {
            if (!MiniJson.TryParse(product.receipt, out var parsed) || !(parsed is IReadOnlyDictionary<string, object> wrapper)
                || !wrapper.TryGetValue("Payload", out var payload) || !(payload is string base64))
                return false;
            var receipt = new AppleValidator(AppleTangle.Data()).Validate(Convert.FromBase64String(base64));
            if (receipt == null || receipt.bundleID != Application.identifier) return false;
            foreach (var item in receipt.inAppPurchaseReceipts)
                if (item.productID == product.definition.id) return true;
            return false;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Store: a receipt didn't validate (" + ex.GetType().Name + ").");
            return false;
        }
#endif
    }

    public void OnInitializeFailed(InitializationFailureReason error) => OnInitializeFailed(error, null);

    public void OnInitializeFailed(InitializationFailureReason error, string message) =>
        Debug.LogWarning($"Store: the App Store isn't available ({error}).");

    public void OnPurchaseFailed(Product product, PurchaseFailureDescription failure) =>
        Debug.Log($"Store: purchase of {product?.definition.id} didn't complete ({failure?.reason}).");

    public void OnPurchaseFailed(Product product, PurchaseFailureReason reason) =>
        Debug.Log($"Store: purchase of {product?.definition.id} didn't complete ({reason}).");
}
#endif
