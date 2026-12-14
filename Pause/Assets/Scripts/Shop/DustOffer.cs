using System;
using System.Collections.Generic;
using UnityEngine;

// Joins DustOfferRules to the game: the next-upgrade price seam, the saved pacing, the store's packs and the card.
//
// The Space Dock calls TryOffer when BUY on a ship's next upgrade finds the player short (SpaceDock.BuySkin). The card
// (DustOfferCard) recommends one pack; its BUY arms the +25% bonus (DustOfferBonus) and opens the store's own sheet
// for that existing pack (SupportPurchase.Pack.RequestBuy, Play Billing / App Store). The grant itself, dust and
// bonus, happens where every pack is granted: SupportPurchase.Handle.
//
// Saved (PlayerPrefs, device-local pacing like UpgradeOfferStore): dustOfferLastShown (UTC ticks, as a string),
// dustOfferDeclines (int).
public static class DustOffer
{
    public const string LastShownKey = "dustOfferLastShown";
    public const string DeclinesKey = "dustOfferDeclines";

    // ---- THE NEXT-UPGRADE PRICE SEAM ----
    // The star dust price of ship `id`'s next upgrade, or null when it has none (or is not upgradable with dust).
    // Today: its next unbought colour (UpgradeOfferStore.NextSkin: the colour is also the next weapon step and heart).
    // Ship LIMIT BREAK (more hearts / drone steps after the final colour) replaces the initializer below with its API,
    // ShipLimitBreak.TryNextUpgradePrice(int shipId, out int price) (false: unowned or nothing left to buy):
    //     public static Func<int, int?> NextUpgradePrice = id => ShipLimitBreak.TryNextUpgradePrice(id, out int p) ? p : (int?)null;
    // Wired (1.3.0): the next colour while one is left, then the cheaper next LIMIT BREAK step (ShipLimitBreak).
    public static Func<int, int?> NextUpgradePrice = id =>
    {
        int? colour = DefaultNextUpgradePrice(id);
        if (colour != null) return colour;
        return ShipLimitBreak.TryNextUpgradePrice(id, out int p) ? p : (int?)null;
    };
    static readonly Func<int, int?> WiredNextUpgradePrice = NextUpgradePrice;   // what tests restore (declared after it)

    // What a next upgrade that is NOT a colour gives, for the shadow's badge on the offer cards ("+1 HEART", "+1 DRONE");
    // null = the generic "NEXT STEP". Colours never ask (their card says the colour and its hearts). Limit break wires
    // its own text here at integration (second, optional line), e.g.  NextUpgradeBadge = ShipLimitBreak.NextStepBadge;
    public static Func<int, string> NextUpgradeBadge = LimitStepBadge;
    static readonly Func<int, string> WiredNextUpgradeBadge = NextUpgradeBadge;

    // The badge of the step NextUpgradePrice names past the last colour: "+1 HEART" or "+1 DRONE" (the cheaper ladder,
    // hearts on a tie, as ShipLimitBreak.TryNextUpgradePrice picks); null when the next upgrade is still a colour.
    public static string LimitStepBadge(int id)
    {
        if (DefaultNextUpgradePrice(id) != null) return null;
        bool heart = ShipLimitBreak.TryNextPrice(id, ShipLimitBreak.Kind.Heart, out int hp);
        bool drone = ShipLimitBreak.TryNextPrice(id, ShipLimitBreak.Kind.Drone, out int dp);
        if (heart && (!drone || hp <= dp)) return "+1 HEART";
        if (drone) return "+1 DRONE";
        return null;
    }

    public static int? DefaultNextUpgradePrice(int id)
    {
        var next = UpgradeOfferStore.NextSkin(id);
        return next.price > 0f ? (int?)Mathf.RoundToInt(next.price) : null;
    }

    // ---- what the card shows ----

    public struct Offer
    {
        public int shipId;
        public string item;        // "JADE PHANTOM  NEXT UPGRADE"
        public int price;          // the upgrade, star dust
        public int balance;        // the player's star dust (whole)
        public int shortfall;      // price - balance
        public SupportPurchase.Pack pack;
        public int bonus;          // DustOfferRules.BonusFor(pack.dust)
        // The dock's GET STAR DUST (DockShopLink.Tap): the player asked for this card. No pacing is read or written, and it
        // names what was tapped (item: "JADE PHANTOM  CRIMSON COLOUR", "JADE PHANTOM  +1 HEART", "JADE PHANTOM") with its
        // own shadow (shadowSkin, shadowBadge) instead of the ship's next upgrade.
        public bool requested;
        public string upgrade;     // the short name on the result line ("CRIMSON COLOUR", "+1 HEART", "JADE PHANTOM")
        public int shadowSkin;
        public string shadowBadge;
        public int Total { get { return pack != null ? pack.dust + bonus : 0; } }
        public int Left { get { return balance + Total - price; } }   // what remains after the upgrade
    }

    public static DustOfferRules.State Load()
    {
        long ticks;
        long.TryParse(PlayerPrefs.GetString(LastShownKey, "0"), out ticks);
        return new DustOfferRules.State { lastShownTicks = ticks, declines = PlayerPrefs.GetInt(DeclinesKey, 0) };
    }

    public static void Save(DustOfferRules.State s)
    {
        PlayerPrefs.SetString(LastShownKey, s.lastShownTicks.ToString());
        PlayerPrefs.SetInt(DeclinesKey, s.declines);
        PrefsSaver.MarkDirty();
    }

    // Test seams.
    public static Func<bool> InRun = DefaultInRun;
    static bool DefaultInRun() { return StarDustLedger.IsActive || ForceUpdate.InRun(); }

    // The offer for ship `id`'s next upgrade with this balance, ignoring pacing: false when it is affordable, has no
    // next upgrade, or no available pack covers the shortfall.
    public static bool TryBuild(int id, float balance, out Offer offer)
    {
        offer = default(Offer);
        if (!FeatureFlags.On(FeatureFlags.DustOffer)) return false;   // (developer FEATURE FLAGS)
        int? price = NextUpgradePrice != null ? NextUpgradePrice(id) : null;
        if (!price.HasValue || price.Value <= 0) return false;
        return TryBuildFor(id, price.Value, balance, out offer);
    }

    // The same offer for ANY dust price the player came up short on (the dock's GET STAR DUST: a colour further down the
    // row, the dearer limit ladder, a ship), ignoring pacing: false when it is affordable or no available pack covers it.
    public static bool TryBuildFor(int id, int price, float balance, out Offer offer)
    {
        offer = default(Offer);
        if (!FeatureFlags.On(FeatureFlags.DustOffer) || price <= 0) return false;
        int shortfall = DustOfferRules.Shortfall(price, balance);
        var dust = new List<int>();
        var available = new List<bool>();
        foreach (var p in SupportPurchase.Packs) { dust.Add(p.dust); available.Add(p.Available); }
        int index = DustOfferRules.ChoosePack(shortfall, dust, available);
        if (index < 0) return false;
        var pack = SupportPurchase.Packs[index];
        offer = new Offer
        {
            shipId = id,
            item = (ShipId.NameOf(id) ?? "SHIP").ToUpperInvariant() + "  NEXT UPGRADE",
            price = price,
            balance = Mathf.FloorToInt(Mathf.Max(0f, balance)),
            shortfall = shortfall,
            pack = pack,
            bonus = DustOfferRules.BonusFor(pack.dust),
        };
        return true;
    }

    // Pacing + the offer: what the dock asks. Records nothing.
    public static bool ShouldOffer(int id, float balance, out Offer offer)
    {
        offer = default(Offer);
        bool inRun = InRun != null && InRun();
        if (!DustOfferRules.MayShow(UpgradeOfferStore.Enabled, inRun, DeveloperUnlocks.Enabled, Load(), DateTime.UtcNow.Ticks))
            return false;
        if (DustOfferCard.Current != null) return false;   // one card at a time (the dock's GET STAR DUST card may be up)
        if (SupportPurchase.Buying != null || ShopCatalog.AnyBuying) return false;   // a store sheet is already open
        return TryBuild(id, balance, out offer);
    }

    // The dock: BUY on ship `id`'s next upgrade came up short. Shows the card when due; returns it, or null.
    public static DustOfferCard TryOffer(int id, Action onClosed = null)
    {
        Offer offer;
        if (!ShouldOffer(id, StarDustLedger.Saved, out offer)) return null;
        Save(DustOfferRules.OnShown(Load(), DateTime.UtcNow.Ticks));
        Debug.Log("[DustOffer] shown: " + offer.item + " short " + offer.shortfall + ", pack " + offer.pack.dust + " + " + offer.bonus);
        return DustOfferCard.Show(offer, onClosed);
    }

    // The card's BUY: arm the bonus, open the store's sheet for the pack. False (and disarmed) when the store can't.
    // `paced`: the paced card's buy also resets its decline count; the dock's GET STAR DUST card leaves pacing alone.
    public static bool Buy(Offer offer) { return Buy(offer, true); }

    public static bool Buy(Offer offer, bool paced)
    {
        if (offer.pack == null) return false;
        DustOfferBonus.Arm(offer.pack);
        if (!offer.pack.RequestBuy()) { DustOfferBonus.Disarm(); return false; }
        if (paced) Save(DustOfferRules.OnBought(Load()));
        return true;
    }

    public static void Declined() { Save(DustOfferRules.OnDeclined(Load())); }

    public static void ResetForTests()
    {
        PlayerPrefs.DeleteKey(LastShownKey);
        PlayerPrefs.DeleteKey(DeclinesKey);
        NextUpgradePrice = WiredNextUpgradePrice;
        NextUpgradeBadge = WiredNextUpgradeBadge;
        InRun = DefaultInRun;
    }
}
