using UnityEngine;

// Joins UpgradeOfferRules to the game: the saved backoff state and Options
// toggle, the candidate read from the ship/skin systems, and the purchase.
//
// Saved (PlayerPrefs):
// All of it is per-device pacing state and is NOT in the cloud save (a max
// merge could never let a buy's reset win):
//   offerStreak, offerDeclined   ints
//   offerLastDied                int (was the last run a death)
//   offerEnabled                 int; absent = ON, 0 = OFF
public static class UpgradeOfferStore
{
    public const string StreakKey = "offerStreak";
    public const string DeclinedKey = "offerDeclined";
    public const string LastDiedKey = "offerLastDied";
    public const string EnabledKey = "offerEnabled";

    public static bool Enabled
    {
        get { return PlayerPrefs.GetInt(EnabledKey, 1) != 0; }
        set
        {
            if (value) PlayerPrefs.DeleteKey(EnabledKey);
            else PlayerPrefs.SetInt(EnabledKey, 0);
            PrefsSaver.MarkDirty();
        }
    }

    public static UpgradeOfferRules.State Load()
    {
        return new UpgradeOfferRules.State
        {
            streak = PlayerPrefs.GetInt(StreakKey, 0),
            declined = PlayerPrefs.GetInt(DeclinedKey, 0),
            lastRunDied = PlayerPrefs.GetInt(LastDiedKey, 0) != 0,
        };
    }

    public static void Save(UpgradeOfferRules.State s)
    {
        PlayerPrefs.SetInt(StreakKey, s.streak);
        PlayerPrefs.SetInt(DeclinedKey, s.declined);
        PlayerPrefs.SetInt(LastDiedKey, s.lastRunDied ? 1 : 0);
        PrefsSaver.MarkDirty();
    }

    // A dust-paying run begins (score.Awake).
    public static void RunStarted() { Save(UpgradeOfferRules.OnRunStart(Load())); }

    // A dust-paying run ended in a death (playerIsDead).
    public static void RunDied() { Save(UpgradeOfferRules.OnDeath(Load())); }

    public static void Declined() { Save(UpgradeOfferRules.OnDeclined(Load())); }

    // Returns the affordable candidate to offer now, or false. Reads the saved dust.
    public static bool TryGetOffer(out UpgradeOfferRules.Candidate offer)
    {
        bool affordable;
        return TryGetOffer(out offer, out affordable) && affordable;
    }

    // The death screen: the flown ship's next upgrade when due, affordable (BUY card) or not (SHORT card: price,
    // balance, shortfall, "buy it in the Space Dock"; nothing sold).
    public static bool TryGetOffer(out UpgradeOfferRules.Candidate offer, out bool affordable)
    {
        offer = default(UpgradeOfferRules.Candidate);
        affordable = false;
        if (DeveloperUnlocks.Enabled) return false;   // developer mode owns everything
        var selected = NextUpgrade(ShipId.Equipped());
        float balance = PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey);
        return UpgradeOfferRules.ShouldOfferAny(Enabled, Load(), balance, selected, out offer, out affordable);
    }

    // The first death of a streak (UpgradeOfferRules.ShouldOfferFirstDeathHeart): the flown ship's next colour,
    // when it adds a heart, is affordable, and the run that just ended (`runDustEarned`, the death panel's "+"
    // figure) earned more than 50 dust. Only the BUY kind; nothing in developer mode (the marketing autopilot's
    // runs too) or a run that pays no real dust (the tutorial, practice).
    public static bool TryGetFirstDeathHeart(bool paysRealDust, float runDustEarned, out UpgradeOfferRules.Candidate offer)
    {
        offer = default(UpgradeOfferRules.Candidate);
        if (!paysRealDust || DeveloperUnlocks.Enabled) return false;
        var selected = NextSkin(ShipId.Equipped());
        int gain = selected.price > 0f && selected.skin > 0 ? SkinHearts.GainIfBought(selected.shipId, selected.skin) : 0;
        float balance = PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey);
        return UpgradeOfferRules.ShouldOfferFirstDeathHeart(Enabled, Load(), runDustEarned, balance, selected, gain, out offer);
    }

    // The flown ship's next upgrade: its next colour, else (past the last colour) the step DustOffer.NextUpgradePrice
    // names (a limit-break step once that is wired; skin 0: the card never buys it). price 0 = none.
    public static UpgradeOfferRules.Candidate NextUpgrade(int id)
    {
        var skin = NextSkin(id);
        if (skin.price > 0f) return skin;
        if (!ShipId.IsValid(id) || !ShipId.IsOwned(id) || DustOffer.NextUpgradePrice == null) return default(UpgradeOfferRules.Candidate);
        int? price = DustOffer.NextUpgradePrice(id);
        if (!price.HasValue || price.Value <= 0) return default(UpgradeOfferRules.Candidate);
        return new UpgradeOfferRules.Candidate
        {
            shipId = id, skin = 0, price = price.Value,
            title = (ShipId.NameOf(id) ?? "SHIP").ToUpperInvariant(), detail = "NEXT UPGRADE",
        };
    }

    // The next unbought colour of an owned dust ship (the flown one); price 0 = none left.
    public static UpgradeOfferRules.Candidate NextSkin(int id)
    {
        var none = default(UpgradeOfferRules.Candidate);
        if (!ShipId.IsValid(id) || PremiumShips.IsPremium(id) || !ShipId.IsOwned(id)) return none;
        for (int skin = 1; skin < ShipSkins.CountFor(id); skin++)
        {
            if (ShipSkins.IsOwnedReal(id, skin)) continue;
            float price = ShipSkins.PriceOf(id, skin);
            if (price <= 0f) return none;
            int level = ShipWeaponUpgrades.Level(id);
            string detail = ShipSkins.Get(id, skin).DisplayName + " COLOUR";
            if (ShipWeaponUpgrades.Has(id) && level < ShipWeaponUpgrades.MaxLevel)
                detail += "   " + ShipWeaponUpgrades.StepText(id, level + 1);
            return new UpgradeOfferRules.Candidate
            {
                shipId = id, skin = skin, price = price,
                title = (ShipId.NameOf(id) ?? "SHIP").ToUpperInvariant(), detail = detail,
            };
        }
        return none;
    }

    // Spends the dust and grants the item. A buy restarts the backoff cycle.
    public static bool Buy(UpgradeOfferRules.Candidate c)
    {
        if (c.skin <= 0) return false;   // a step without a colour is bought in the dock only
        if (ShipSkins.TryPurchase(c.shipId, c.skin) != ShipSkins.PurchaseResult.Bought) return false;
        // The run's ledger and score still hold the pre-purchase balance and
        // would write it back over the spend (StarDustLedger.Spend).
        StarDustLedger.Spend(c.price);
        score.totalCurrency = Mathf.Max(0f, score.totalCurrency - c.price);
        Save(UpgradeOfferRules.OnBought(Load()));
        PrefsSaver.SaveNow();
        return true;
    }
}
