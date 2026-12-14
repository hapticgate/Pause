using System;
using System.Collections.Generic;
using UnityEngine;

// Star dust packs: repeatable real-money one-time Google Play products (the
// Packs table below: $3.99 pays 1,000 star dust, $9.99 pays 3,000, $19.99 pays 10,000; 1.3.0 -- the ids keep the old amounts;
// $99.99 pays 60,000, the best value, on stardust_60000 -- hidden until its store product exists, see Pack.HideWithoutPrice)
// that each pay their dust every time they are bought. (The class and the
// support_developer_* product ids keep their old names; the player-visible
// text no longer says "support the developer".) Adding a pack is one row in Packs.
//
// It is a consumable: PlayBilling queries its details (Play's own localized
// price), launches the billing flow from the Shop screen's button, and feeds every
// owned or updated purchase to Handle below, which pays and consumes it so the
// player can buy it again.
//
// Granting is idempotent without trusting the consume, exactly like the
// pre-registration reward: the purchase token is written to PlayerPrefs in the
// same save as the dust and forgotten only once the consume succeeded. A crash
// between grant and consume (or a failed consume) just retries the consume on
// the next launch -- no second payout. A new purchase has a new token, so it
// pays again. Every real-money grant is also recorded in IapDustLedger (the
// lifetime / since-reset pack dust, synced) in that same save.
//
// Without a store price (the editor, a store that has not answered) Available stays false
// and the Shop shows the pack as unavailable (never buyable); a HideWithoutPrice pack is not shown at all.
public static class SupportPurchase
{
    // One purchasable pack. Its price and buy state are per pack.
    public sealed class Pack
    {
        public readonly string id;          // stable short id
        public readonly string productId;   // the Play Console product id
        public readonly int dust;
        public readonly string label;       // "+1,000 STAR DUST"
        public readonly string grantedMessage;
        // A tag on the Shop row ("BEST VALUE"), or null.
        public readonly string tag;
        // A pack whose store product may not exist yet: with no store price its Shop row is not shown at all (instead of
        // reading UNAVAILABLE), so the code can ship before the product is created in the Play Console / App Store Connect.
        public readonly bool hideWithoutPrice;

        // The store's formatted price ("$3.99"), null while unknown or unavailable.
        public string Price { get; private set; }
        // True from a buy tap until the store answers.
        public bool Buying { get; private set; }
        // Set by PlayBilling while connected: opens Play's purchase sheet.
        public Action LaunchFlow;

        public Pack(string id, string productId, int dust, string tag = null, bool hideWithoutPrice = false)
        {
            this.id = id;
            this.productId = productId;
            this.dust = dust;
            this.tag = tag;
            this.hideWithoutPrice = hideWithoutPrice;
            label = "+" + dust.ToString("N0") + " STAR DUST";
            grantedMessage = "+" + dust.ToString("N0") + " star dust";
        }

        public bool Available { get { return !string.IsNullOrEmpty(Price) && LaunchFlow != null; } }

        // Not shown in the Shop: a HideWithoutPrice pack the store has no price for (its product not created yet, the
        // editor, a store that has not answered). Never while its sheet is open.
        public bool Hidden { get { return hideWithoutPrice && string.IsNullOrEmpty(Price) && !Buying; } }

        public void SetPrice(string formatted)
        {
            string clean = string.IsNullOrEmpty(formatted) ? null : formatted;
            if (clean == Price) return;
            Price = clean;
            var handler = Changed;
            if (handler != null) handler();
        }

        // The player tapped the pack. Never without a store or while one is open.
        public bool RequestBuy()
        {
            if (!Available || Buying || ShopCatalog.AnyBuying) return false;
            Buying = true;
            LaunchFlow();
            return true;
        }

        // The sheet closed, whatever the outcome. Also ends a "short on stardust" offer's bonus arm for this pack
        // (DustOfferBonus.OnBuyEnded), unless it is held for a deferred purchase.
        public void EndBuy() { Buying = false; DustOfferBonus.OnBuyEnded(this); }

        internal void Reset() { Price = null; Buying = false; LaunchFlow = null; }
    }

    // The pack table, in Shop order (smallest first). Add a pack by adding a row (and the same
    // product id in the Play Console).
    public static readonly Pack Small = new Pack("support850", "support_developer_850", 1000);
    public static readonly Pack Large = new Pack("support2500", "support_developer_2500", 3000);
    public static readonly Pack Huge = new Pack("stardust6000", "stardust_6000", 10000);
    // $99.99 -> 60,000 (600 per dollar, the best value). Its store product is created by hand (docs/store-products-and-rewards.md
    // section 7): until it exists the store returns no price for it and the pack is hidden (Hidden) and never offered.
    public static readonly Pack Mega = new Pack("stardust60000", "stardust_60000", 60000, BestValueTag, true);
    public static readonly Pack[] Packs = { Small, Large, Huge, Mega };
    public const string BestValueTag = "BEST VALUE";

    // Purchase tokens already paid whose consume has not been confirmed yet,
    // newline separated. Empty in the normal case.
    public const string GrantedKey = "supportGrantedTokens";

    public const string PendingMessage = "Purchase pending. The star dust arrives when the payment completes.";
    public const string ErrorMessage = "Purchase failed. Please try again later.";

    public enum Result { Ignored, Pending, Granted, AlreadyGranted }

    // The pack sold under a Play product id, or null.
    public static Pack ForProduct(string productId)
    {
        foreach (var p in Packs) if (p.productId == productId) return p;
        return null;
    }

    // The pack whose purchase is open right now, or null.
    public static Pack Buying
    {
        get { foreach (var p in Packs) if (p.Buying) return p; return null; }
    }

    // Raised when any price arrives or goes away, so the Shop redraws.
    public static event Action Changed;

    // Raised after dust is paid, with the amount (the pack's dust plus any offer bonus).
    public static event Action<int> Rewarded;

    // The toast for the last grant: "+3,000 star dust" or "+3,000 star dust +750 bonus".
    public static string LastGrantedMessage { get; private set; }

    public static string GrantedMessage(Pack pack, int bonus)
    {
        if (pack == null) return "";
        return bonus > 0 ? pack.grantedMessage + " +" + bonus.ToString("N0") + " bonus" : pack.grantedMessage;
    }

    static readonly HashSet<string> consuming = new HashSet<string>();
    // Tokens whose consume succeeded this session. The store's owned list is
    // queried on every focus return, which is also when a live purchase lands:
    // a query snapshot taken before the consume can still be delivered after
    // it, and by then the token is gone from GrantedTokens -- it must not read
    // as a fresh purchase and pay a second time.
    static readonly HashSet<string> consumed = new HashSet<string>();

    // Handles one owned or updated purchase. `consume(token, done)` asks the
    // store to consume it and reports success through `done`.
    public static Result Handle(PlayPurchase purchase, Action<string, Action<bool>> consume)
    {
        var pack = ForProduct(purchase.productId);
        if (pack == null) return Result.Ignored;
        // Not paid yet: wait for it to become Purchased. Bought through the dust offer, its bonus is promised to this
        // purchase now (the arm ends with the sheet).
        if (purchase.state == PlayPurchaseState.Pending) { DustOfferBonus.Promise(purchase.token, pack); return Result.Pending; }
        if (purchase.state != PlayPurchaseState.Purchased || string.IsNullOrEmpty(purchase.token)) return Result.Ignored;

        string token = purchase.token;
        if (consumed.Contains(token)) return Result.AlreadyGranted;   // a stale owned-list after the consume
        var granted = GrantedTokens();
        // The IAP ledger (synced) also remembers it after the consume, so a late redelivery can't pay twice.
        bool fresh = !granted.Contains(token) && !IapDustLedger.WasGranted(token);
        if (fresh)
        {
            // The token, the dust, the IAP ledger entry and the offer bonus's paid mark land in one save, so a kill
            // can't pay (or count) without remembering it. The IAP ledger records the PACK's dust only: the offer's
            // bonus is a gift, not real-money dust (DustOfferBonus), so a reset refunds it like earned dust.
            granted.Add(token);
            PlayerPrefs.SetString(GrantedKey, string.Join("\n", granted));
            IapDustLedger.Record(token, pack.dust);
            int bonus = DustOfferBonus.Claim(token, pack);
            StarDustLedger.Grant(pack.dust + bonus);
            PrefsSaver.SaveNow();
            LastGrantedMessage = GrantedMessage(pack, bonus);
            Debug.Log("[Support] granted " + pack.dust + " star dust" + (bonus > 0 ? " + " + bonus + " offer bonus" : ""));
            var handler = Rewarded;
            if (handler != null) handler(pack.dust + bonus);
        }

        // Duplicate deliveries (launch query + live callback) share one consume.
        if (consume != null && consuming.Add(token))
            consume(token, ok => OnConsumed(token, ok));
        return fresh ? Result.Granted : Result.AlreadyGranted;
    }

    static void OnConsumed(string token, bool ok)
    {
        consuming.Remove(token);
        if (!ok)
        {
            Debug.Log("[Support] consume failed, will retry next launch");
            return;
        }
        consumed.Add(token);
        var granted = GrantedTokens();
        if (!granted.Remove(token)) return;
        PlayerPrefs.SetString(GrantedKey, string.Join("\n", granted));
        PrefsSaver.SaveNow();
    }

    // Tokens paid but not yet confirmed consumed.
    public static List<string> GrantedTokens()
    {
        var list = new List<string>();
        foreach (string t in PlayerPrefs.GetString(GrantedKey, "").Split('\n'))
            if (t.Length > 0) list.Add(t);
        return list;
    }

    // Developer mode / editor: pays a fake purchase as if Play had delivered it.
    public static Result Simulate(Pack pack = null)
    {
        if (!DeveloperUnlocks.Available) return Result.Ignored;
        var fake = new PlayPurchase
        {
            productId = (pack ?? Large).productId,
            token = "simulated-" + DateTime.UtcNow.Ticks,
            state = PlayPurchaseState.Purchased,
        };
        return Handle(fake, (token, done) => done(true));
    }

    // Test seam: forgets the session state.
    public static void ResetSession()
    {
        consuming.Clear();
        consumed.Clear();
        foreach (var p in Packs) p.Reset();
    }
}
