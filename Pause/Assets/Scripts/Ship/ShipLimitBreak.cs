using UnityEngine;

// LIMIT BREAK (1.3.0): after a ship's FINAL upgrade (every colour owned, ShipWeaponUpgrades.MaxLevel) the player can keep
// investing star dust in it, on any ship, the starters included. Docs: docs/limit-break.md.
//
//   HEARTS   bought one at a time up to HeartCap (10) on a standard ship, PremiumHeartCap (20) on Paragon, the premium cheat
//            ship (its own pre-break cap is ShipLives.PremiumCap, 12, the same 10 -> 12 relationship as before, doubled).
//            A bought heart adds to what the ship already flies with (ShipLives.Max before the break), never past that cap.
//   DRONES   every run starts with 3 drones (DroneSquad.BaseStartingSlots: the ship's signature drone + two picked from the PAUSED! cards
//            at the run's start, StartPicks). The FIRST drone step starts the run with 4 and the full ladder (two buys) with 5
//            (StartingDroneCap); the extra drones are picked from PAUSED! cards at the run's start too.
//            In a run the squad may then recruit as many drones as it started with (DroneSquad.RunCap: 5 started + 5 recruited,
//            10 at most; an unbroken ship keeps the six-drone cap: 3 + 3 boss recruits).
//   OVERCHARGE  a limit-broken ship's drones get MORE in-run upgrades: every OverchargeEvery-th modifier coin caught gives a
//            second, free level of the same atom to the next drone in line (ShotAtoms.Collect); every FullOverchargeEvery-th once
//            nothing is left to buy. Drones still need those upgrades: a bought drone starts dormant like every other slot.
//
// PRICES escalate per step on two ladders, one for hearts and one for drones, so a ship's total cost never depends on the order
// the player bought them in (which is what makes the cloud merge exact, ProgressMerge.UnpaidPurchases):
//   first heart   FirstStepFactor (1.6) x the ship's last upgrade price (its dearest colour, ShipSkins.PriceOf)
//   heart k       first x StepGrowth^k (1.35)
//   drone j       DroneFactor (2) x first x StepGrowth^j
//   every step    rounded to 50 dust, never over StepCeiling (30,000, about the dearest hull, Gold Warden 29,250).
//   Paragon       its own ladder, the same for hearts and drones: the first step of each PremiumFirstStep (10,000), every step
//                 after it PremiumStep (25,000) flat. (The curve would start at 1.6 x a 50,000 skin and never leave the ceiling.)
// LimitBreakTest simulates the time each step takes a typical player (the DustEconomyTest income model) and pins the band.
//
// Saved (PlayerPrefs, synced by ProgressSnapshot.limitHearts / limitDrones, merged by MAX per ship):
//   limitHearts<id>   hearts bought for ship id      limitDrones<id>   drones bought for ship id
// The bought counts only count while the ship is at its final upgrade (Effective*), so developer mode (which shows every
// colour owned) switched off leaves them dormant, never lost.
public static class ShipLimitBreak
{
    // ---- caps ----
    public const int HeartCap = 10;           // a standard ship, limit broken (StandardCap is already 10: the starters reach it now)
    public const int PremiumHeartCap = 20;    // Paragon, the cheat ship
    public const int StartingDroneCap = 5;    // starting drones after the break: the base 3 + two bought (4 after the first, 5 after the second)

    // ---- prices ----
    public const float FirstStepFactor = 1.6f;
    public const float StepGrowth = 1.35f;
    public const float DroneFactor = 2f;
    public const float StepCeiling = 30000f;
    public const float PriceRound = 50f;
    public const int PremiumFirstStep = 10000;   // Paragon: the first heart / the first drone
    public const int PremiumStep = 25000;        // Paragon: every step after the first, flat

    // ---- in-run bonus (ShotAtoms.Collect) ----
    public const int OverchargeEvery = 3;       // limit broken: every third modifier coin also levels the next drone
    public const int FullOverchargeEvery = 2;   // nothing left to buy on this ship: every second one

    public const string HeartsKeyPrefix = "limitHearts";
    public const string DronesKeyPrefix = "limitDrones";
    public static string HeartsKey(int id) { return HeartsKeyPrefix + id; }
    public static string DronesKey(int id) { return DronesKeyPrefix + id; }

    public enum Kind { Heart = 0, Drone = 1 }
    public enum PurchaseResult { Bought, Maxed, NotEligible, CantAfford, Invalid }

    // Raised with the ship id after a purchase (the dock refreshes, the pulse appears).
    public static event System.Action<int> Changed;

    // ---------------------------------------------------------- state

    // The ship has had its final upgrade: every colour owned (developer mode: every ship).
    public static bool AtFinalUpgrade(int id)
    {
        return ShipId.IsValid(id) && ShipWeaponUpgrades.Level(id) >= ShipWeaponUpgrades.MaxLevel;
    }

    // Limit break can be bought for this ship (owned and at its final upgrade).
    public static bool Eligible(int id) { return AtFinalUpgrade(id) && ShipId.IsOwned(id); }

    // What is saved, whatever the ship's state (the cloud snapshot reads these).
    public static int StoredHearts(int id) { return ShipId.IsValid(id) ? Mathf.Max(0, PlayerPrefs.GetInt(HeartsKey(id), 0)) : 0; }
    public static int StoredDrones(int id) { return ShipId.IsValid(id) ? Mathf.Max(0, PlayerPrefs.GetInt(DronesKey(id), 0)) : 0; }

    // What the ship flies with: the bought counts, while it is at its final upgrade.
    public static int Hearts(int id) { return AtFinalUpgrade(id) ? Mathf.Min(StoredHearts(id), MaxHeartSteps(id)) : 0; }
    public static int Drones(int id) { return AtFinalUpgrade(id) ? Mathf.Min(StoredDrones(id), MaxDroneSteps) : 0; }

    // Limit broken: at least one step bought (and counting). The dock and the run draw the electric pulse round it.
    public static bool IsBroken(int id) { return Hearts(id) + Drones(id) > 0; }

    public static int HeartCapFor(int id) { return PremiumShips.IsPremium(id) ? PremiumHeartCap : HeartCap; }

    // Hearts before the break: the hull plus its colours (and the set), under the ship's own cap (ShipLives.Cap).
    public static int PreBreakHearts(int id) { return ShipLives.Capped(id, ShipLives.Uncapped(id)); }

    // How many hearts the break can add to this ship in all (0 when it already flies the limit-break cap).
    public static int MaxHeartSteps(int id) { return Mathf.Max(0, HeartCapFor(id) - PreBreakHearts(id)); }

    public static int ColourDrones { get { return DroneSquad.UnlockedAtLevel(ShipWeaponUpgrades.MaxLevel); } }
    public static int MaxDroneSteps { get { return Mathf.Max(0, StartingDroneCap - ColourDrones); } }

    public static int HeartsLeft(int id) { return Mathf.Max(0, MaxHeartSteps(id) - StoredHearts(id)); }
    public static int DronesLeft(int id) { return Mathf.Max(0, MaxDroneSteps - StoredDrones(id)); }

    // Nothing left to buy on this ship (every heart and drone of the break).
    public static bool Complete(int id) { return AtFinalUpgrade(id) && HeartsLeft(id) == 0 && DronesLeft(id) == 0; }

    // The hearts ship `id` flies with after the break (ShipLives.Max reads it): its pre-break hearts plus the bought ones,
    // never past HeartCapFor.
    public static int MaxHearts(int id, int preBreak)
    {
        int bought = Hearts(id);
        return bought > 0 ? Mathf.Min(HeartCapFor(id), preBreak + bought) : preBreak;
    }

    // ---------------------------------------------------------- prices

    // The ship's last upgrade price: its dearest colour (the Special on a standard ship; a Paragon skin).
    public static float LastUpgradePrice(int id)
    {
        float most = 0f;
        for (int skin = 1; skin < ShipSkins.CountFor(id); skin++) most = Mathf.Max(most, ShipSkins.PriceOf(id, skin));
        return most;
    }

    public static float CeilingFor(int id) { return PremiumShips.IsPremium(id) ? PremiumStep : StepCeiling; }

    static int Round(float price) { return Mathf.RoundToInt(Mathf.Round(price / PriceRound) * PriceRound); }

    public static int FirstHeartPrice(int id) { return HeartPrice(id, 0); }

    static int StepPrice(int id, float raw) { return Round(Mathf.Min(CeilingFor(id), raw)); }

    // The price of heart step `k` (0 = the first bought) and drone step `j`.
    public static int HeartPrice(int id, int k)
    {
        if (PremiumShips.IsPremium(id)) return PremiumPrice(k);
        return StepPrice(id, LastUpgradePrice(id) * FirstStepFactor * Mathf.Pow(StepGrowth, Mathf.Max(0, k)));
    }

    public static int DronePrice(int id, int j)
    {
        if (PremiumShips.IsPremium(id)) return PremiumPrice(j);
        return StepPrice(id, LastUpgradePrice(id) * FirstStepFactor * DroneFactor * Mathf.Pow(StepGrowth, Mathf.Max(0, j)));
    }

    // Paragon's flat ladder (hearts and drones alike): 10,000 for the first step, 25,000 for each after it.
    public static int PremiumPrice(int step) { return step <= 0 ? PremiumFirstStep : PremiumStep; }

    public static int PriceOf(int id, Kind kind, int step) { return kind == Kind.Heart ? HeartPrice(id, step) : DronePrice(id, step); }

    // The next step of `kind` for this ship: false when it is not eligible or that ladder is complete.
    public static bool TryNextPrice(int id, Kind kind, out int price)
    {
        price = 0;
        if (!Eligible(id)) return false;
        if (kind == Kind.Heart ? HeartsLeft(id) <= 0 : DronesLeft(id) <= 0) return false;
        price = kind == Kind.Heart ? HeartPrice(id, StoredHearts(id)) : DronePrice(id, StoredDrones(id));
        return true;
    }

    // Everything `hearts` and `drones` bought steps cost on ship `id` (the cloud merge charges the difference).
    public static float CostOf(int id, int hearts, int drones)
    {
        float total = 0f;
        for (int k = 0; k < hearts; k++) total += HeartPrice(id, k);
        for (int j = 0; j < drones; j++) total += DronePrice(id, j);
        return total;
    }

    // THE PRICE API (other features call it): what the NEXT upgrade of owned ship `shipId` costs, limit-break steps included.
    //   * before the final upgrade: the cheapest colour still to buy (ShipSkins.PriceOf);
    //   * after it: the cheaper of the next limit-break heart and drone;
    //   * false: the ship is not owned / not valid, or there is nothing left to buy on it.
    public static bool TryNextUpgradePrice(int shipId, out int price)
    {
        price = 0;
        if (!ShipId.IsValid(shipId) || !ShipId.IsOwned(shipId)) return false;
        if (!AtFinalUpgrade(shipId))
        {
            float best = float.MaxValue;
            for (int skin = 1; skin < ShipSkins.CountFor(shipId); skin++)
                if (!ShipSkins.IsOwned(shipId, skin)) best = Mathf.Min(best, ShipSkins.PriceOf(shipId, skin));
            if (best == float.MaxValue) return false;
            price = Mathf.RoundToInt(best);
            return true;
        }
        int heart, drone;
        bool h = TryNextPrice(shipId, Kind.Heart, out heart), d = TryNextPrice(shipId, Kind.Drone, out drone);
        if (!h && !d) return false;
        price = h && d ? Mathf.Min(heart, drone) : h ? heart : drone;
        return true;
    }

    // ---------------------------------------------------------- buying

    // Spends the dust once, adds the step and saves at once (a restart never leaves "paid, nothing received").
    public static PurchaseResult TryBuy(int id, Kind kind)
    {
        if (!ShipId.IsValid(id)) return PurchaseResult.Invalid;
        if (!Eligible(id)) return PurchaseResult.NotEligible;
        int price;
        if (!TryNextPrice(id, kind, out price)) return PurchaseResult.Maxed;
        float dust = PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey);
        if (dust < price) return PurchaseResult.CantAfford;
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, dust - price);
        if (kind == Kind.Heart) PlayerPrefs.SetInt(HeartsKey(id), StoredHearts(id) + 1);
        else PlayerPrefs.SetInt(DronesKey(id), StoredDrones(id) + 1);
        PrefsSaver.SaveNow();
        if (Changed != null) Changed(id);
        return PurchaseResult.Bought;
    }

    public static float ShortBy(int id, Kind kind)
    {
        int price;
        return TryNextPrice(id, kind, out price) ? Mathf.Max(0f, price - PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey)) : 0f;
    }

    // Writes the saved counts (cloud restore, tests). Never negative; 0 deletes the key.
    public static void SetStored(int id, int hearts, int drones)
    {
        if (!ShipId.IsValid(id)) return;
        if (hearts > 0) PlayerPrefs.SetInt(HeartsKey(id), hearts); else PlayerPrefs.DeleteKey(HeartsKey(id));
        if (drones > 0) PlayerPrefs.SetInt(DronesKey(id), drones); else PlayerPrefs.DeleteKey(DronesKey(id));
    }

    // ---------------------------------------------------------- in run

    // Every how many modifier catches a limit-broken ship gets a bonus level (0: none). Read at the start of a run.
    public static int OverchargeEveryFor(int id)
    {
        if (!IsBroken(id)) return 0;
        return Complete(id) ? FullOverchargeEvery : OverchargeEvery;
    }

    // ---------------------------------------------------------- text

    public const string Title = "LIMIT BREAK";
    public const string RowTitle = "LIMIT";
    public const string OverchargeTag = "OVERCHARGE";
    // A popup title with this prefix is the bonus level (ScoreHud.ConfigureAtomCard draws it in the electric style).
    public const string OverchargePrefix = OverchargeTag + " ";

    // The dock's purchase line: "LIMIT BREAK  +1 HEART" (the first step), then "+1 HEART" / "+1 DRONE".
    public static string PurchaseMessage(Kind kind, bool first)
    {
        string what = kind == Kind.Heart ? "+1 HEART" : "+1 DRONE";
        return first ? Title + "  " + what : what;
    }

    // The electric blue-white the break is drawn in (the pulse, the dock row, the overcharge card).
    public static readonly Color Electric = new Color(.62f, .93f, 1f, 1f);
    public static readonly Color ElectricCore = new Color(.95f, 1f, 1f, 1f);
}
