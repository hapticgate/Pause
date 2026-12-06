using System;
using UnityEngine;

// The Space Dock's way out of "not enough star dust": GET STAR DUST.
//
// WHAT THE PLAYER SEES. BUY on anything the player can't afford in the dock (a ship, a colour, a LIMIT BREAK step) shakes
// the card with NEED n MORE, as before, and the paced "short on stardust" card (DustOffer) may still follow. Now the card's
// action button also turns into GET STAR DUST (DockPopup.ShowShortLink). Tapping it opens the Shop OVER the dock (no scene
// change): the star dust pack that covers the shortfall is scrolled into view and highlighted, with the offer's +25% bonus
// (DustOfferRules.BonusFor) on its line; buying THAT pack arms the bonus exactly as the offer card's BUY does
// (DustOffer.Buy -> DustOfferBonus, paid once in SupportPurchase.Handle). Once a pack's dust lands the Shop plays its
// count-up and closes by itself, back on the dock, where the card is re-shown and the upgrade is now affordable. Back /
// BACK closes the Shop the same way without a purchase.
//
// RULES. The pack is DustOffer.TryBuildFor's (the smallest available pack whose dust + bonus covers the shortfall); when
// none covers it, or the store has no prices, nothing is highlighted and no bonus is armed: the Shop still opens. The Shop
// itself is unchanged (Remove Ads, Paragon, boosters, ads all as before; one purchase flow at a time). Pacing does not
// apply: the player asked. Flag: dock_shop_link (off: only NEED n MORE).
public static class DockShopLink
{
    public const string ButtonText = "GET STAR DUST";
    // Seconds after a short BUY before GET STAR DUST takes a tap (a double tap on BUY never lands in the Shop).
    public const float TapGuard = .35f;

    public static bool Enabled { get { return FeatureFlags.On(FeatureFlags.DockShopLink); } }

    // The pack the Shop highlights while it is open from the dock (null: nothing covers the shortfall).
    static DustOffer.Offer focus;
    static bool hasFocus;
    static Action onReturn;
    static bool linked;

    public static bool Linked { get { return linked; } }
    public static bool HasFocus { get { return linked && hasFocus; } }
    public static DustOffer.Offer Focus { get { return focus; } }

    public static bool IsFocus(SupportPurchase.Pack pack) { return HasFocus && pack != null && focus.pack == pack; }

    // The highlighted row's line: "+250 BONUS (+25%)  /  COVERS YOUR 600 SHORT".
    public static string FocusLine(DustOffer.Offer o)
    {
        string covers = "COVERS YOUR " + o.shortfall.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " SHORT";
        return o.bonus > 0 ? DustOfferCard.BonusLine(o) + "  /  " + covers : covers;
    }

    // GET STAR DUST: the Shop over the dock for a dust `price` on ship `shipId` with this `balance`. `returned` runs when the
    // Shop closes (bought or not). False (nothing opened) with the flag off.
    public static bool Open(int shipId, int price, float balance, Action returned)
    {
        if (!Enabled) return false;
        End(false);
        hasFocus = DustOffer.TryBuildFor(shipId, price, balance, out focus);
        onReturn = returned;
        linked = true;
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

    static void OnRewarded(int amount)
    {
        var panel = ShopPanel.Current;
        if (panel != null && ShopPanel.IsOpen) panel.ReturnAfterReward = true;   // count up, then back to the dock
    }

    static void OnClosed() { End(true); }

    static void End(bool notify)
    {
        ShopPanel.Closed -= OnClosed;
        SupportPurchase.Rewarded -= OnRewarded;
        bool was = linked;
        linked = false;
        hasFocus = false;
        focus = default(DustOffer.Offer);
        var done = onReturn;
        onReturn = null;
        if (notify && was && done != null) done();
    }

    // Test seam.
    public static void ResetForTests() { End(false); }
}
