using System;
using System.Collections.Generic;
using UnityEngine;

// The REZ: a repeatable real-money consumable, $2.99 (docs/revive-rez.md). One Rez revives one crashed run (ReviveOffer). Product id
// me.hapticgate.pause.rez, identical on Google Play and the App Store (AppleProducts lists it as a consumable).
//
// The same pattern as a star dust pack (SupportPurchase), with the inventory in RezStore:
//   * PlayBilling / AppleStoreRouter query its price, launch the store sheet from RequestBuy, and feed every owned or updated
//     purchase to Handle below.
//   * Purchased -> RezStore.Record (the purchase's id, one save), then the store is asked to consume it so the player can buy again.
//     The id is remembered for good (and synced): a redelivered token, a retried consume, a restore or a second device can never
//     pay a second Rez; a failed consume is simply retried by the next owned-purchases query.
//   * Pending -> wait; nothing is granted until the store says Purchased.
// Without a store price Available stays false: the Shop row reads UNAVAILABLE and the revive card hides its buy line.
public static class RezPurchase
{
    public enum Result { Ignored, Pending, Granted, AlreadyGranted }

    public const string ProductId = "me.hapticgate.pause.rez";
    // The price the store sheets are set up with (docs/revive-rez.md): US$2.99, store price tier "2.99".
    public const string DisplayPrice = "$2.99";

    public const string GrantedMessage = "Rez added. It revives you after a crash.";
    public const string PendingMessage = "Purchase pending. Your Rez arrives when the payment completes.";
    public const string ErrorMessage = "Purchase failed. Please try again later.";

    // The store's formatted price ("$2.99"), null while unknown or unavailable.
    public static string Price { get; private set; }

    // True from a buy tap until the store answers.
    public static bool Buying { get; private set; }

    // Set by PlayBilling / AppleStoreRouter while connected: opens the store's purchase sheet.
    public static Action LaunchFlow;

    // Raised when the price arrives or goes, and when a buy ends.
    public static event Action Changed;

    // Raised after a Rez was added to the inventory (the new number held): the revive card revives on it, the Shop counts it.
    public static event Action<int> Granted;

    public static bool Available { get { return !string.IsNullOrEmpty(Price) && LaunchFlow != null; } }

    public static void SetPrice(string formatted)
    {
        string clean = string.IsNullOrEmpty(formatted) ? null : formatted;
        if (clean == Price) return;
        Price = clean;
        Raise();
    }

    // The player tapped buy (the Shop row, or the revive card when none is held). One store sheet at a time.
    public static bool RequestBuy()
    {
        if (!Available || Buying || ShopCatalog.AnyBuying) return false;
        Buying = true;
        Raise();
        LaunchFlow();
        return true;
    }

    // The sheet closed, whatever the outcome.
    public static void EndBuy()
    {
        if (!Buying) return;
        Buying = false;
        Raise();
    }

    static readonly HashSet<string> consuming = new HashSet<string>();
    // Tokens whose consume succeeded this session: the owned list is queried on every focus return, so a snapshot taken before
    // the consume can still arrive after it and must not read as new.
    static readonly HashSet<string> consumed = new HashSet<string>();

    // Handles one owned or updated purchase. `consume(token, done)` asks the store to consume it and reports success through
    // `done`. Idempotent per token (RezStore remembers every granted purchase).
    public static Result Handle(PlayPurchase purchase, Action<string, Action<bool>> consume)
    {
        if (purchase.productId != ProductId) return Result.Ignored;
        if (purchase.state == PlayPurchaseState.Pending) return Result.Pending;
        if (purchase.state != PlayPurchaseState.Purchased || string.IsNullOrEmpty(purchase.token)) return Result.Ignored;

        string token = purchase.token;
        if (consumed.Contains(token)) return Result.AlreadyGranted;   // a stale owned-list after the consume
        // The inventory entry is written (and saved) BEFORE the consume is asked for: a kill in between retries the consume.
        bool fresh = RezStore.Record(token);
        if (fresh)
        {
            PrefsSaver.SaveNow();
            Debug.Log("[Rez] granted, now holding " + RezStore.Held);
            RezStore.RaiseChanged();
            var handler = Granted;
            if (handler != null) { try { handler(RezStore.Held); } catch (Exception e) { Debug.LogException(e); } }
        }
        // Duplicate deliveries (launch query + live callback) share one consume.
        if (consume != null && consuming.Add(token))
            consume(token, ok => OnConsumed(token, ok));
        return fresh ? Result.Granted : Result.AlreadyGranted;
    }

    static void OnConsumed(string token, bool ok)
    {
        consuming.Remove(token);
        if (ok) consumed.Add(token);
        else Debug.Log("[Rez] consume failed, will retry next launch");
    }

    // Developer mode / editor: pays a fake purchase as if the store had delivered it.
    public static Result Simulate()
    {
        if (!DeveloperUnlocks.Available) return Result.Ignored;
        var fake = new PlayPurchase { productId = ProductId, token = "simulated-rez-" + DateTime.UtcNow.Ticks, state = PlayPurchaseState.Purchased };
        return Handle(fake, (token, done) => done(true));
    }

    // Test seam: forgets the session state.
    public static void ResetSession()
    {
        consuming.Clear();
        consumed.Clear();
        Price = null;
        Buying = false;
        LaunchFlow = null;
    }

    static void Raise()
    {
        var handler = Changed;
        if (handler != null) handler();
    }
}
