#if HOUSEFLIPPIN_IAP && (UNITY_IOS || UNITY_EDITOR)
using System;
using System.Collections.Generic;
using System.Linq;
using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.Purchasing;

/// <summary>
/// Sells kids on the App Store with Unity IAP 5 (PurchasingController). Compiled with the
/// HOUSEFLIPPIN_IAP scripting define on iOS, and in the editor, where Unity IAP's fake store answers.
/// Every product in StoreCatalog is a non-consumable.
///
/// Security: Unity IAP 5 uses StoreKit 2, which checks Apple's signature on every transaction on the
/// device; a transaction that fails that check is reported as a failed purchase and never reaches
/// here (new purchases, Transaction.updates and current entitlements alike). Only IDs in StoreCatalog
/// are honoured. Ownership is kept in memory and rebuilt from the store at every launch, never saved,
/// so editing a save can't unlock anything, and refunds or revoked Family Sharing take kids away.
/// Apple requires a Restore Purchases button for non-consumables: the Store and Character screens show one.
/// </summary>
public sealed class AppStoreStore : IStoreBackend
{
    private PurchasingController controller;
    private string storeName;
    private bool connected;
    private bool productsReady;
    private bool connecting;
    private readonly HashSet<string> owned = new HashSet<string>();

    public bool IsAvailable => controller != null && connected && productsReady;
    public bool CanRestore => IsAvailable;
    public string Status => IsAvailable ? null : connecting ? "Connecting to the App Store..." : "The App Store can't be reached right now.";

    public bool Owns(string productId) => productId != null && owned.Contains(productId);

    public string PriceOf(string productId) => Find(productId)?.metadata?.localizedPriceString;

    public void Purchase(string productId)
    {
        var product = Find(productId);
        if (product != null && product.availableToPurchase) controller.PurchaseProduct(product);
        else Debug.Log($"Store: {productId} can't be bought right now.");
    }

    public void Restore()
    {
        // Each restored purchase comes back through OnPurchasePending.
        controller?.RestoreTransactions((_, ok, error) =>
        {
            if (!ok) Debug.Log($"Store: restore didn't complete ({error}).");
            Store.NotifyChanged();
        }, storeName);
    }

    public void Reconnect()
    {
        if (controller != null && !connected && !connecting) Connect();
    }

    private Product Find(string productId) =>
        controller == null || StoreCatalog.Get(productId) == null ? null : controller.GetProductById(productId, storeName);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (Store.Backend != null) return;
        var store = new AppStoreStore();
        store.Start();
        Store.Backend = store;
    }

    private void Start()
    {
        storeName = UnityIAPServices.GetDefaultStore();
        controller = new PurchasingController(storeName);
        controller.OnStoreConnected += OnStoreConnected;
        controller.OnStoreDisconnected += OnStoreDisconnected;
        controller.OnAuthAccountChanged += OnAuthAccountChanged;
        controller.OnProductsFetched += OnProductsFetched;
        controller.OnProductsFetchFailed += OnProductsFetchFailed;
        controller.OnPurchasesFetched += OnPurchasesFetched;
        controller.OnPurchasesFetchFailed += OnPurchasesFetchFailed;
        controller.OnPurchasePending += OnPurchasePending;
        controller.OnPurchaseConfirmed += OnPurchaseConfirmed;
        controller.OnPurchaseFailed += OnPurchaseFailed;
        controller.OnPurchaseDeferred += OnPurchaseDeferred;
        var apple = controller.AppleStoreExtendedPurchaseService;
        if (apple != null) apple.OnEntitlementRevoked += OnEntitlementRevoked;
        Connect();
    }

    private async void Connect()
    {
        connecting = true;
        Store.NotifyChanged();
        try
        {
            await controller.Connect(storeName);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Store: couldn't connect to the App Store ({ex.GetType().Name}).");
        }
        finally
        {
            connecting = false;
            Store.NotifyChanged();
        }
    }

    private void OnStoreConnected(string store)
    {
        connected = true;
        FetchProducts();
    }

    private void FetchProducts()
    {
        var definitions = StoreCatalog.All.Select(p => new ProductDefinition(p.Id, ProductType.NonConsumable)).ToList();
        controller.FetchProducts(definitions, storeName);
    }

    private void OnStoreDisconnected(string store, StoreConnectionFailureDescription failure)
    {
        connected = false;
        Debug.LogWarning($"Store: the App Store disconnected ({failure?.Message}).");
        Store.NotifyChanged();
    }

    private void OnAuthAccountChanged(string store)
    {
        // A different Apple account: its purchases, not the last one's. The cache is already cleared.
        owned.Clear();
        productsReady = false;
        Store.NotifyChanged();
        FetchProducts();
    }

    private void OnProductsFetched(string store, List<Product> products)
    {
        productsReady = true;
        // After the products: StoreKit 1 (iOS before 15) needs them cached first.
        controller.FetchPurchases(storeName);
        Store.NotifyChanged();
    }

    private void OnProductsFetchFailed(string store, ProductFetchFailed failure)
    {
        // Products that did load still arrive in OnProductsFetched; this lists the ones that didn't.
        Debug.LogWarning($"Store: some products didn't load ({failure?.FailureReason}). Check their IDs and status in App Store Connect.");
    }

    private void OnPurchasesFetched(string store, Orders orders)
    {
        // Pending orders among them are delivered again through OnPurchasePending.
        foreach (var order in orders.ConfirmedOrders) Grant(order);
        Store.NotifyChanged();
    }

    private void OnPurchasesFetchFailed(string store, PurchasesFetchFailureDescription failure) =>
        Debug.LogWarning($"Store: past purchases didn't load ({failure?.Message}).");

    private void OnPurchasePending(string store, PendingOrder order)
    {
        // StoreKit has already verified it. Unlock, then let the store finish the transaction.
        Grant(order);
        Store.NotifyChanged();
        controller.ConfirmPurchase(order);
    }

    private void OnPurchaseConfirmed(string store, Order order)
    {
        if (order is ConfirmedOrder) Grant(order);
        else if (order is FailedOrder failed) Debug.Log($"Store: a purchase couldn't be finished ({failed.FailureReason}); it will be retried at the next launch.");
        Store.NotifyChanged();
    }

    private void OnPurchaseFailed(string store, FailedOrder order)
    {
        if (order.FailureReason != PurchaseFailureReason.UserCancelled)
            Debug.Log($"Store: purchase of {FirstId(order)} didn't complete ({order.FailureReason}).");
        Store.NotifyChanged();
    }

    private void OnPurchaseDeferred(string store, DeferredOrder order)
    {
        // Ask to Buy: a parent has to approve it. If they do, it arrives later through OnPurchasePending.
        Debug.Log($"Store: {FirstId(order)} is waiting for approval.");
    }

    private void OnEntitlementRevoked(string productId)
    {
        if (owned.Remove(productId)) Store.NotifyChanged();
    }

    private void Grant(Order order)
    {
        var items = order?.CartOrdered?.Items();
        if (items == null) return;
        foreach (var item in items)
        {
            string id = item?.Product?.definition?.id;
            if (id != null && StoreCatalog.Get(id) != null) owned.Add(id);
        }
    }

    private static string FirstId(Order order) => order?.CartOrdered?.Items()?.FirstOrDefault()?.Product?.definition?.id ?? "a product";
}
#endif
