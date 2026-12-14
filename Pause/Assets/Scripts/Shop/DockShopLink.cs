using System;
using UnityEngine;

// The Space Dock's way out of "not enough star dust": GET STAR DUST.
//
// WHAT THE PLAYER SEES. BUY on anything the player can't afford in the dock (a ship, a colour, a LIMIT BREAK step) shakes
// the card with NEED n MORE, as before, and the paced "short on stardust" card (DustOffer) may still follow. The card's
// action button also turns into GET STAR DUST (DockPopup.ShowShortLink). Tapping it (Tap) goes one of three ways (Choose):
//
//   CARD (the usual case: the store has prices and one pack covers the shortfall). The purchase card (DustOfferCard) opens
//     right over the dock, no Shop: the smallest pack whose dust + the +25% bonus covers the shortfall (DustOffer.TryBuildFor,
//     DustOfferRules.ChoosePack), its store price, the pack's dust and the bonus as separate numbers, and "ENOUGH FOR <what
//     was tapped>". BUY arms the bonus and opens the Google Play / App Store sheet exactly as the paced card does
//     (DustOffer.Buy -> DustOfferBonus, paid once in SupportPurchase.Handle); NOT NOW (or Back) just closes it. When the dust
//     lands (SupportPurchase.Rewarded) the dock re-shows the item's card, now affordable.
//     No pacing: the player asked (nothing is read or recorded, NOT NOW is not a decline). Still never in a run and never in
//     developer mode (those go the SHOP way), and the card keeps its honesty: the store's own price, no countdown, NOT NOW
//     as big as BUY.
//   SHOP (the store has prices but no single priced pack covers the shortfall, or offers are off: a run, developer mode, the
//     DustOffer feature flag). Today's behaviour: the whole Shop over the dock (no scene change), the covering pack (if any)
//     scrolled into view and highlighted with its bonus; buying THAT pack arms the bonus (BuyFocused). Once a pack's dust
//     lands the Shop counts up and closes by itself; Back closes it. Either way the dock's card is re-shown.
//   UNAVAILABLE (no pack has a store price: the store has not answered, no connection, the editor). Nothing to sell, so no
//     card and no Shop full of UNAVAILABLE rows: the dock's card says STORE UNAVAILABLE (SpaceDock.GetDust).
//
// ONE CARD AT A TIME. A tap while any DustOfferCard is up does nothing (NONE), and the paced offer never shows while a card
// is up (DustOffer.ShouldOffer).
public static class DockShopLink
{
    public const string ButtonText = "GET STAR DUST";
    public const string UnavailableText = "STORE UNAVAILABLE";
    // Seconds after a short BUY before GET STAR DUST takes a tap (a double tap on BUY never lands in the Shop).
    public const float TapGuard = .35f;

    public enum Route { None, Card, Shop, Unavailable }

    // What GET STAR DUST is for: the dust price the player came up short on, and how the card names and draws it.
    public struct Target
    {
        public int shipId;
        public int price;
        public string what;       // "JADE PHANTOM  CRIMSON COLOUR", "JADE PHANTOM  +1 HEART", "JADE PHANTOM"
        public string upgrade;    // its short name for "ENOUGH FOR ...": "CRIMSON COLOUR", "+1 HEART", "JADE PHANTOM"
        public int shadowSkin;    // the hull drawn as the card's shadow
        public string badge;      // its badge ("+1 HEART"), or "" for none
    }

    enum State { Idle, CardOpen, AwaitingDust, InShop }

    // The pack the Shop highlights while it is open from the dock (null: nothing covers the shortfall).
    static DustOffer.Offer focus;
    static bool hasFocus;
    static Action onReturn;
    static State state;

    public static bool Linked { get { return state == State.InShop; } }
    public static bool HasFocus { get { return Linked && hasFocus; } }
    public static DustOffer.Offer Focus { get { return focus; } }
    // The GET STAR DUST card is up, or its purchase is on the way (the dock is re-shown when the dust lands).
    public static bool CardOpen { get { return state == State.CardOpen; } }
    public static bool AwaitingDust { get { return state == State.AwaitingDust; } }

    public static bool IsFocus(SupportPurchase.Pack pack) { return HasFocus && pack != null && focus.pack == pack; }

    // The highlighted row's line: "+250 BONUS (+25%)  /  COVERS YOUR 600 SHORT".
    public static string FocusLine(DustOffer.Offer o)
    {
        string covers = "COVERS YOUR " + o.shortfall.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " SHORT";
        return o.bonus > 0 ? DustOfferCard.BonusLine(o) + "  /  " + covers : covers;
    }

    // ---- the decision (pure) ----

    // `cardUp`: a DustOfferCard is already showing. `anyPrice`: at least one pack is buyable (a store price and a flow).
    // `covered`: a priced pack covers the shortfall with the bonus. `offersAllowed`: not in a run, not developer mode.
    public static Route Choose(bool cardUp, bool anyPrice, bool covered, bool offersAllowed)
    {
        if (cardUp) return Route.None;
        if (!anyPrice) return Route.Unavailable;
        return covered && offersAllowed ? Route.Card : Route.Shop;
    }

    public static bool AnyPrice
    {
        get { foreach (var p in SupportPurchase.Packs) if (p.Available) return true; return false; }
    }

    public static bool OffersAllowed
    {
        get { return !(DustOffer.InRun != null && DustOffer.InRun()) && !DeveloperUnlocks.Enabled; }
    }

    // ---- GET STAR DUST ----

    // The tap, for `t` with this `balance`. `returned` runs when the player is back on the dock with new dust (CARD: when the
    // pack's dust lands) or the Shop closed (SHOP, bought or not). The caller shows UnavailableText for UNAVAILABLE.
    public static Route Tap(Target t, float balance, Action returned)
    {
        DustOffer.Offer offer;
        bool covered = DustOffer.TryBuildFor(t.shipId, t.price, balance, out offer);
        var route = Choose(DustOfferCard.Current != null, AnyPrice, covered, OffersAllowed);
        Debug.Log("[DockShopLink] GET STAR DUST: short " + DustOfferRules.Shortfall(t.price, balance) + " -> " + route +
                  (covered ? ", pack " + offer.pack.dust + " + " + offer.bonus : ", no covering pack"));
        switch (route)
        {
            case Route.Card:
                End(false);
                if (!string.IsNullOrEmpty(t.what)) offer.item = t.what;
                offer.upgrade = !string.IsNullOrEmpty(t.upgrade) ? t.upgrade : t.what;
                offer.shadowSkin = t.shadowSkin;
                offer.shadowBadge = t.badge ?? "";
                onReturn = returned;
                state = State.CardOpen;
                SupportPurchase.Rewarded += OnRewarded;
                DustOfferCard.ShowRequested(offer, OnCardBought, OnCardClosed);
                break;
            case Route.Shop:
                Open(t.shipId, t.price, balance, returned);
                break;
        }
        return route;
    }

    // SHOP: the Shop over the dock for a dust `price` on ship `shipId` with this `balance`, the covering pack highlighted.
    // `returned` runs when the Shop closes (bought or not).
    public static bool Open(int shipId, int price, float balance, Action returned)
    {
        End(false);
        hasFocus = DustOffer.TryBuildFor(shipId, price, balance, out focus);
        onReturn = returned;
        state = State.InShop;
        ShopPanel.Closed += OnClosed;
        SupportPurchase.Rewarded += OnRewarded;
        var panel = ShopPanel.Open();
        if (hasFocus) panel.ScrollToPack(focus.pack);
        Debug.Log("[DockShopLink] shop over the dock: short " + DustOfferRules.Shortfall(price, balance) +
                  (hasFocus ? ", pack " + focus.pack.dust + " + " + focus.bonus : ", no covering pack"));
        return true;
    }

    // The highlighted row's buy: the offer's own BUY (arms the bonus, opens the store sheet). False when the store can't.
    public static bool BuyFocused()
    {
        if (!HasFocus) return false;
        return DustOffer.Buy(focus);
    }

    static void OnCardBought()
    {
        if (state == State.CardOpen) state = State.AwaitingDust;   // (a store that paid at once already ended the link)
    }

    static void OnCardClosed()
    {
        if (state == State.CardOpen) End(false);   // NOT NOW / Back: the dock's card stays as it was
    }

    static void OnRewarded(int amount)
    {
        if (state == State.InShop)
        {
            var panel = ShopPanel.Current;
            if (panel != null && ShopPanel.IsOpen) panel.ReturnAfterReward = true;   // count up, then back to the dock
            return;
        }
        if (state == State.CardOpen || state == State.AwaitingDust) End(true);   // the dust landed: back to the dock's card
    }

    static void OnClosed() { End(true); }

    static void End(bool notify)
    {
        ShopPanel.Closed -= OnClosed;
        SupportPurchase.Rewarded -= OnRewarded;
        bool was = state != State.Idle;
        state = State.Idle;
        hasFocus = false;
        focus = default(DustOffer.Offer);
        var done = onReturn;
        onReturn = null;
        if (notify && was && done != null) done();
    }

    // Test seam.
    public static void ResetForTests() { End(false); }
}
