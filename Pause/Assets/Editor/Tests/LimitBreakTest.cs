using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

// LIMIT BREAK (ShipLimitBreak, docs/limit-break.md):
//   1 caps: hearts to 10 on every standard ship (the starters included) and 20 on Paragon; drones to 5 bought (dock) + 5 picked
//     up in a run (RunCap 10), an unbroken ship keeps the six-drone cap; only after the final upgrade; dormant when it is lost
//   2 the price curve: 1.6x the last upgrade, x1.35 a step, drones x2, rounded to 50, never over the ceiling; Paragon flat
//   3 ECONOMY: a typical player's time to every step of every ship, from the DustEconomyTest / BoostersTest income model: no step
//     in minutes (MinHours), none effectively unreachable (MaxHours); Paragon on its own flat ladder: 10,000 then 25,000 a step
//   4 buying: pays once, saves, refuses when not eligible / maxed / short; TryNextUpgradePrice (the public price API)
//   5 save + cloud: capture / JSON / apply round trip, merge by MAX per ship, the other side's steps paid from the newer balance,
//     merging again changes nothing
//   6 in run: the OVERCHARGE bonus levels (every 3rd catch, every 2nd once complete, none unbroken), Rapid included, dormant first
//   7 the dock: the LIMIT row, preview, LIMIT BREAK / BUY, badges, the purchase line, the pulse on the berth; the purchase SMASH
//     (LimitBreakSmash): first-break / step / finale tiers, hit-stop, input held only within the budget, reduce motion, sound and
//     vibration settings honoured
//   8 the pulse: attaches only to a broken ship, pulses on its clock and on a kick, stays outside the hull, on whole texels;
//     the STORM (PixelLab swirl ring): spins round the hull outside it, breathes, flashes on every pulse, crackles on an
//     in-run kick, allocates nothing per frame, and is gone with the flag off
//   9 the PixelLab art and sound: the three sheets and the two clips load (44.1 kHz mono, the thunder not clipping)
//  10 the "LIMIT BREAK available" cue (LimitBreakCue): only for an owned ship at its final upgrade that was never broken and has
//     a step left; off with its flag; the one-time callout once; the berth frame + pill and the promoted card row in the dock;
//     its animation allocates nothing
public static class LimitBreakTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[LIMITBREAK] PASS  " : "[LIMITBREAK] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const int Comet = 1, Viper = 2, Lightning = 8, Gold = 7, Paragon = PremiumShips.Paragon;

    // ---- the economy band (hours of a typical player's play per step) ----
    public const float MinHours = .5f;    // no step reachable in minutes
    public const float MaxHours = 20f;    // no standard step effectively unreachable

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Clear();
            Caps();
            Drones();
            Prices();
            Economy();
            Buying();
            Api();
            Cloud();
            Overcharge();
            Pulse();
            Cue();
            Storm();
            FxAssets();
            Dock();
        }
        finally
        {
            Clear();
            ShotAtoms.OverchargeEvery = 0;
            ShotAtoms.BeginRun(1);
        }
        Debug.Log("[LIMITBREAK] failures: " + fails);
        return fails;
    }

    // ---- helpers ----

    static void Clear()
    {
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        for (int id = 1; id < shopingShips.RosterTotal; id++)
        {
            ShipLimitBreak.SetStored(id, 0, 0);
            for (int n = 1; n < ShipSkins.PerShip; n++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(id, n));
            if (id != ShipId.Starter) PlayerPrefs.DeleteKey(ShipId.OwnedKey(id));
        }
        PlayerPrefs.SetInt("spawnShip", ShipId.Starter);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 0f);
    }

    static void OwnFinal(int id, int colours = ShipSkins.PerShip - 1)
    {
        PlayerPrefs.SetString(ShipId.OwnedKey(id), "True");
        for (int n = 1; n < ShipSkins.CountFor(id); n++)
        {
            if (n <= colours) PlayerPrefs.SetInt(ShipSkins.OwnedKey(id, n), 1);
            else PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(id, n));
        }
    }

    static void Rich() { PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1e9f); }

    static int BuyAll(int id, ShipLimitBreak.Kind kind)
    {
        int n = 0;
        while (ShipLimitBreak.TryBuy(id, kind) == ShipLimitBreak.PurchaseResult.Bought && n < 50) n++;
        return n;
    }

    // ---- 1 ----
    static void Caps()
    {
        Check("the caps: 10 standard, 20 Paragon, 5 dock drones", ShipLimitBreak.HeartCap == 10 && ShipLimitBreak.PremiumHeartCap == 20 &&
              ShipLimitBreak.StartingDroneCap == 5 && ShipLimitBreak.MaxDroneSteps == 2 && DroneSquad.LimitStartingSlots == 5 && DroneSquad.Capacity == 6);
        Rich();
        // only after the final upgrade
        OwnFinal(Comet, 3);
        Check("three colours: not eligible, nothing bought", ShipLimitBreak.TryBuy(Comet, ShipLimitBreak.Kind.Heart) == ShipLimitBreak.PurchaseResult.NotEligible &&
              ShipLimitBreak.StoredHearts(Comet) == 0);
        bool all = true;
        var report = new List<string>();
        foreach (int id in PremiumShips.StandardIds)
        {
            OwnFinal(id);
            int pre = ShipLives.Max(id);
            int bought = BuyAll(id, ShipLimitBreak.Kind.Heart);
            bool ok = ShipLives.Max(id) == ShipLimitBreak.HeartCap && bought == ShipLimitBreak.HeartCap - pre &&
                      ShipLimitBreak.TryBuy(id, ShipLimitBreak.Kind.Heart) == ShipLimitBreak.PurchaseResult.Maxed && ShipLives.CapNow(id) == 10;
            all &= ok;
            report.Add(ShipId.KeyOf(id) + " " + pre + "->" + ShipLives.Max(id));
        }
        Check("every standard ship, the starters included, buys hearts up to exactly 10 and no further (" + string.Join(", ", report) + ")", all);
        Check("the starter's dock line reads its break: " + SkinHearts.HeartsLine(Comet), SkinHearts.HeartsLine(Comet) == "HEARTS 10: " + SkinHearts.LimitMaxNote);

        OwnFinal(Paragon);
        int pPre = ShipLives.Max(Paragon);
        int pBought = BuyAll(Paragon, ShipLimitBreak.Kind.Heart);
        Check("Paragon (the premium ship) goes " + pPre + " -> " + ShipLives.Max(Paragon) + ", its cap 20", pPre == 12 && ShipLives.Max(Paragon) == 20 && pBought == 8);
        Check("the heart orbit has room for 20 (MostHearts stays the pre-break 12 for the leaderboard tags)",
              ShipLives.MostLimitBroken == 20 && ShipLives.MostHearts == 12);

        // dormant, never lost: a ship that loses its final upgrade (developer mode off) flies its old hearts, keeps the count
        OwnFinal(Gold, 3);
        Check("a stored break is dormant below the final upgrade, kept for later", ShipLimitBreak.StoredHearts(Gold) > 0 && ShipLimitBreak.Hearts(Gold) == 0 &&
              !ShipLimitBreak.IsBroken(Gold) && ShipLives.Max(Gold) == ShipLives.Capped(Gold, ShipLives.Uncapped(Gold)));
        OwnFinal(Gold);
        Check("...and counts again at the final upgrade", ShipLives.Max(Gold) == 10 && ShipLimitBreak.IsBroken(Gold));
        Clear();
    }

    static void Drones()
    {
        Rich();
        OwnFinal(Viper);
        PlayerPrefs.SetInt("spawnShip", Viper);
        ShotAtoms.BeginRun();
        Check("unbroken at the final upgrade: 3 dock drones, the six-drone run cap", DroneSquad.StartingSlots == 3 && DroneSquad.RunCap == 6);
        int recruits = 0;
        while (DroneSquad.AddBossDrone() >= 0 && recruits < 20) recruits++;
        Check("...3 recruits then the cap (" + recruits + ")", recruits == 3 && DroneSquad.Slots == 6);

        int bought = BuyAll(Viper, ShipLimitBreak.Kind.Drone);
        Check("two drones to buy, 5 dock drones (" + bought + ", " + DroneSquad.StartingFor(Viper) + ")", bought == 2 && DroneSquad.StartingFor(Viper) == 5 &&
              ShipLimitBreak.TryBuy(Viper, ShipLimitBreak.Kind.Drone) == ShipLimitBreak.PurchaseResult.Maxed);
        ShotAtoms.BeginRun();
        Check("a limit-broken run starts with 5 (dormant) slots and never flies more than six", DroneSquad.StartingSlots == 5 && DroneSquad.Slots == 5 &&
              DroneSquad.ActiveCount == 0 && DroneSquad.RunCap == 6 && ShotAtoms.DroneCount == 5);
        recruits = 0;
        while (DroneSquad.AddBossDrone() >= 0 && recruits < 20) recruits++;
        Check("a pickup adds only the one drone that is left (" + recruits + "), then a recruit pays dust instead", recruits == 1 && DroneSquad.Slots == 6 && DroneSquad.ActiveCount == 1);
        DroneSquad.SetSlots(12);
        Check("a forced 12 clamps to the run cap of 6", DroneSquad.Slots == 6);
        Check("every ship's cap is 6 (RunCapFor): 4 and 5 starting drones keep it", DroneSquad.RunCapFor(4) == 6 && DroneSquad.RunCapFor(5) == 6 && DroneSquad.RunCapFor(3) == 6 && DroneSquad.RunCapFor(1) == 6);
        Check("the HUD sizes follow the capacity: the drone strip has a line for each of the six slots (and RAPID's)", ShotAtomTuning.MaxDrones == 6 && FloatieTuning.MaxFloaties == 6 &&
              ShotAtomHud.MaxLines == 6 + 1 && ShotAtomHud.LiveLines == 6 + (ShotAtoms.Level(ShotAtom.Rapid) > 0 ? 1 : 0));
        ShotAtoms.BeginRun(3);
        Check("an explicit 3-slot run (tests, tools) keeps the six cap and three strip lines", DroneSquad.RunCap == 6 && ShotAtomHud.LiveLines == 3);
        Clear();
    }

    // ---- 2 ----
    static void Prices()
    {
        bool curve = true, ceiling = true, drones = true, rounded = true;
        foreach (int id in ShipId.All)
        {
            if (PremiumShips.IsPremium(id)) continue;   // Paragon has its own flat ladder (checked below)
            float last = ShipLimitBreak.LastUpgradePrice(id);
            float cap = ShipLimitBreak.CeilingFor(id);
            int prev = 0;
            for (int k = 0; k < 10; k++)
            {
                int p = ShipLimitBreak.HeartPrice(id, k);
                float raw = last * 1.6f * Mathf.Pow(1.35f, k);
                curve &= p >= prev && (raw >= cap ? p == Mathf.RoundToInt(Mathf.Round(cap / 50f) * 50f) : Mathf.Abs(p - raw) <= 25.01f);
                ceiling &= p <= cap + 25f;
                rounded &= p % 50 == 0;
                prev = p;
            }
            for (int j = 0; j < 2; j++)
            {
                float raw = last * 1.6f * 2f * Mathf.Pow(1.35f, j);
                int p = ShipLimitBreak.DronePrice(id, j);
                drones &= raw >= cap ? p <= cap + 25f : Mathf.Abs(p - raw) <= 25.01f;
            }
        }
        Check("hearts: 1.6x the last upgrade, x1.35 a step, never down", curve);
        Check("drones: 2x the heart ladder", drones);
        Check("every step a round 50 and never over its ceiling", ceiling && rounded);
        Check("the starter's first heart: 1.6 x its 850 Special = 1,350 (" + ShipLimitBreak.HeartPrice(Comet, 0) + ")", ShipLimitBreak.HeartPrice(Comet, 0) == 1350);
        Check("the ceiling is the dearest hull's price, 30,000", ShipLimitBreak.StepCeiling == 30000f && ShipLimitBreak.StepCeiling >= shopingShips.Prices[Gold]);
        Check("Paragon's ladders: the first heart / drone 10,000, every step after 25,000", ShipLimitBreak.HeartPrice(Paragon, 0) == 10000 &&
              ShipLimitBreak.HeartPrice(Paragon, 1) == 25000 && ShipLimitBreak.HeartPrice(Paragon, 7) == 25000 &&
              ShipLimitBreak.DronePrice(Paragon, 0) == 10000 && ShipLimitBreak.DronePrice(Paragon, 1) == 25000);
        Check("a step costs more than the colour before it (first heart > Special)", ShipLimitBreak.HeartPrice(Gold, 0) > ShipSkins.PriceOf(Gold, ShipSkins.Special));
    }

    // ---- 3 ----
    // The DustEconomyTest / BoostersTest model: levels of 120 s at 60 fps, speed .10 -> .33, seeded pickups, kills, elites.
    static float SimulatedDust(int seed, int worlds)
    {
        var rng = new System.Random(seed);
        float total = 0f;
        const float dt = 1f / 60f;
        for (int w = 0; w < worlds; w++)
        {
            for (int f = 0; f < 120 * 60; f++) total += ScoreRules.FlightDust(.10f + .23f * f / (120f * 60f), dt);
            int small = rng.Next(45, 80), large = rng.Next(8, 18), blue = rng.Next(0, 3), kills = rng.Next(25, 55), elites = rng.Next(0, 2);
            total += small * .5f + large * 1f + blue * 2f;
            total += kills * ScoreRules.RewardDust(.12f);
            total += elites * ScoreRules.RewardDust(ScoreRules.EliteDownDust);
        }
        return total;
    }

    static void Economy()
    {
        float sum = 0f;
        const int seeds = 12;
        for (int s = 1; s <= seeds; s++) sum += SimulatedDust(s * 7919 + 5, 5);   // 10 minutes
        float perHour = sum / seeds * 6f;
        float veteran = perHour * 1.35f;   // adaptive difficulty's flawless case (docs/adaptive-difficulty.md)
        Debug.Log(string.Format("[LIMITBREAK] typical income {0:F0} dust/hour ({1:F0} / 10 min); a flawless player {2:F0}/hour", perHour, perHour / 6f, veteran));
        Check("the income model is the documented one (about 275 per 10 minutes)", perHour / 6f > 200f && perHour / 6f < 350f);

        float fastest = float.MaxValue, slowest = 0f, total = 0f, totalHours = 0f;
        string fastestAt = "", slowestAt = "";
        bool premiumOk = true;
        foreach (int id in ShipId.All)
        {
            Clear();
            OwnFinal(id);
            var line = new System.Text.StringBuilder();
            int pre = ShipLimitBreak.PreBreakHearts(id);
            float shipDust = 0f;
            for (int k = 0; k < ShipLimitBreak.MaxHeartSteps(id); k++)
            {
                int p = ShipLimitBreak.HeartPrice(id, k);
                float h = p / perHour;
                shipDust += p;
                line.Append(" h" + (pre + k + 1) + "=" + p + "(" + h.ToString("F1") + "h)");
                if (PremiumShips.IsPremium(id)) { premiumOk &= p == (k == 0 ? 10000 : 25000); continue; }
                if (h < fastest) { fastest = h; fastestAt = ShipId.KeyOf(id) + " heart " + (pre + k + 1); }
                if (h > slowest) { slowest = h; slowestAt = ShipId.KeyOf(id) + " heart " + (pre + k + 1); }
            }
            for (int j = 0; j < ShipLimitBreak.MaxDroneSteps; j++)
            {
                int p = ShipLimitBreak.DronePrice(id, j);
                float h = p / perHour;
                shipDust += p;
                line.Append(" d" + (ShipLimitBreak.ColourDrones + j + 1) + "=" + p + "(" + h.ToString("F1") + "h)");
                if (PremiumShips.IsPremium(id)) { premiumOk &= p == (j == 0 ? 10000 : 25000); continue; }
                if (h < fastest) { fastest = h; fastestAt = ShipId.KeyOf(id) + " drone " + (j + 4); }
                if (h > slowest) { slowest = h; slowestAt = ShipId.KeyOf(id) + " drone " + (j + 4); }
            }
            if (!PremiumShips.IsPremium(id)) { total += shipDust; totalHours += shipDust / perHour; }
            else premiumOk &= Mathf.Approximately(shipDust, 220000f);   // 8 hearts (10,000 + 7 x 25,000) + 2 drones (10,000 + 25,000)
            Debug.Log("[LIMITBREAK] " + ShipId.KeyOf(id) + " (last upgrade " + ShipLimitBreak.LastUpgradePrice(id) + ", hearts " + pre + "->" +
                      ShipLimitBreak.HeartCapFor(id) + ", all " + shipDust.ToString("N0") + " = " + (shipDust / perHour).ToString("F0") + " h):" + line);
        }
        Debug.Log(string.Format("[LIMITBREAK] quickest step {0:F1} h ({1}), slowest {2:F1} h ({3}); every standard ship fully broken: {4:N0} dust = {5:F0} h of typical play",
            fastest, fastestAt, slowest, slowestAt, total, totalHours));
        Check("no step is reachable in minutes: the quickest is " + fastest.ToString("F1") + " h of typical play (>= " + MinHours + " h)", fastest >= MinHours);
        Check("...nor in minutes for a flawless player (>= 20 min): " + (fastest * perHour / veteran * 60f).ToString("F0") + " min", fastest * perHour / veteran >= 1f / 3f);
        Check("no standard step is effectively unreachable: the slowest is " + slowest.ToString("F1") + " h (<= " + MaxHours + " h)", slowest <= MaxHours);
        Check("Paragon: 10,000 for each ladder's first step, 25,000 after; 220,000 fully broken (" + (220000f / perHour).ToString("F0") + " h)", premiumOk);
        Clear();
    }

    // ---- 4 ----
    static void Buying()
    {
        OwnFinal(Comet);
        int price = ShipLimitBreak.HeartPrice(Comet, 0);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, price - 1f);
        Check("short by 1: refused, nothing taken (" + ShipLimitBreak.ShortBy(Comet, ShipLimitBreak.Kind.Heart) + ")",
              ShipLimitBreak.TryBuy(Comet, ShipLimitBreak.Kind.Heart) == ShipLimitBreak.PurchaseResult.CantAfford &&
              Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), price - 1f) && Mathf.Approximately(ShipLimitBreak.ShortBy(Comet, ShipLimitBreak.Kind.Heart), 1f));
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, price + 10f);
        int changed = 0;
        System.Action<int> on = id => changed = id;
        ShipLimitBreak.Changed += on;
        var r = ShipLimitBreak.TryBuy(Comet, ShipLimitBreak.Kind.Heart);
        ShipLimitBreak.Changed -= on;
        Check("bought: the price taken once, the step saved, the event raised", r == ShipLimitBreak.PurchaseResult.Bought &&
              Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), 10f) && PlayerPrefs.GetInt(ShipLimitBreak.HeartsKey(Comet)) == 1 &&
              changed == Comet && ShipLives.Max(Comet) == 4 && ShipLimitBreak.IsBroken(Comet));
        Check("the purchase lines", ShipLimitBreak.PurchaseMessage(ShipLimitBreak.Kind.Heart, true) == "LIMIT BREAK  +1 HEART" &&
              ShipLimitBreak.PurchaseMessage(ShipLimitBreak.Kind.Drone, false) == "+1 DRONE");
        Check("an unowned ship is invalid for the break", ShipLimitBreak.TryBuy(Gold, ShipLimitBreak.Kind.Heart) == ShipLimitBreak.PurchaseResult.NotEligible);
        Clear();
    }

    static void Api()
    {
        int price;
        Check("API: an unowned ship has no next upgrade", !ShipLimitBreak.TryNextUpgradePrice(Gold, out price) && price == 0);
        OwnFinal(Lightning, 2);
        bool got = ShipLimitBreak.TryNextUpgradePrice(Lightning, out price);
        float cheapest = Mathf.Min(ShipSkins.PriceOf(Lightning, 3), ShipSkins.PriceOf(Lightning, 4));
        Check("API: before the final upgrade, the cheapest colour still to buy (" + price + ")", got && price == Mathf.RoundToInt(cheapest));
        OwnFinal(Lightning);
        got = ShipLimitBreak.TryNextUpgradePrice(Lightning, out price);
        Check("API: after it, the next limit-break step (the heart, cheaper than the drone): " + price,
              got && price == ShipLimitBreak.HeartPrice(Lightning, 0) && price < ShipLimitBreak.DronePrice(Lightning, 0));
        Rich();
        BuyAll(Lightning, ShipLimitBreak.Kind.Heart);
        got = ShipLimitBreak.TryNextUpgradePrice(Lightning, out price);
        Check("API: hearts done, the next drone: " + price, got && price == ShipLimitBreak.DronePrice(Lightning, 0));
        BuyAll(Lightning, ShipLimitBreak.Kind.Drone);
        Check("API: everything bought: no next upgrade", !ShipLimitBreak.TryNextUpgradePrice(Lightning, out price) && ShipLimitBreak.Complete(Lightning));
        Check("API: the starter (always owned) at stock: its 50-dust first colour", ClearAndPrice(Comet) == 50);
        Clear();
    }

    static int ClearAndPrice(int id)
    {
        Clear();
        int price;
        ShipLimitBreak.TryNextUpgradePrice(id, out price);
        return price;
    }

    // ---- 5 ----
    static void Cloud()
    {
        Clear();
        OwnFinal(Comet); OwnFinal(Gold);
        ShipLimitBreak.SetStored(Comet, 3, 1);
        ShipLimitBreak.SetStored(Gold, 2, 0);
        var snap = ProgressSnapshot.Capture(1000);
        ProgressSnapshot parsed;
        bool ok = ProgressSnapshot.TryParse(snap.ToJson(), out parsed) == ProgressSnapshot.ParseResult.Ok;
        var h = ProgressSnapshot.LimitCounts(parsed.limitHearts);
        var d = ProgressSnapshot.LimitCounts(parsed.limitDrones);
        Check("capture + JSON keep the steps per ship", ok && h[Comet] == 3 && d[Comet] == 1 && h[Gold] == 2 && !d.ContainsKey(Gold) && snap.HasProgress());
        ShipLimitBreak.SetStored(Comet, 0, 0); ShipLimitBreak.SetStored(Gold, 0, 0);
        parsed.Apply();
        Check("apply writes them back", ShipLimitBreak.StoredHearts(Comet) == 3 && ShipLimitBreak.StoredDrones(Comet) == 1 && ShipLimitBreak.StoredHearts(Gold) == 2 &&
              ShipLives.Max(Comet) == 6 && DroneSquad.StartingFor(Comet) == 4);
        var old = new ProgressSnapshot { savedAtUtc = 1 };
        Check("an old blob without the fields parses to none", ProgressSnapshot.TryParse("{\"schemaVersion\":1,\"savedAtUtc\":5}", out old) == ProgressSnapshot.ParseResult.Ok &&
              old.limitHearts.Length == 0 && old.limitDrones.Length == 0);

        int C = ProgressSnapshot.SkinCode;
        var a = new ProgressSnapshot { savedAtUtc = 2000, currency = 100000f, limitHearts = new[] { Comet * C + 4, Gold * C + 1 }, limitDrones = new[] { Comet * C + 1 } };
        var b = new ProgressSnapshot { savedAtUtc = 1000, currency = 5f, limitHearts = new[] { Comet * C + 2, Gold * C + 3 }, limitDrones = new[] { Comet * C + 2, Viper * C + 1 } };
        var m = ProgressMerge.Merge(a, b);
        var mh = ProgressSnapshot.LimitCounts(m.limitHearts);
        var md = ProgressSnapshot.LimitCounts(m.limitDrones);
        Check("merge: the larger count per ship, hearts and drones apart (never summed)",
              mh[Comet] == 4 && mh[Gold] == 3 && md[Comet] == 2 && md[Viper] == 1 && mh.Count == 2 && md.Count == 2);
        float owed = ShipLimitBreak.CostOf(Gold, 3, 0) - ShipLimitBreak.CostOf(Gold, 1, 0)
                   + ShipLimitBreak.CostOf(Comet, 4, 2) - ShipLimitBreak.CostOf(Comet, 4, 1)
                   + ShipLimitBreak.CostOf(Viper, 0, 1);
        Check("merge: the steps only the other side bought are paid from the newer balance (" + owed + ")",
              Mathf.Approximately(m.currency, 100000f - owed) && Mathf.Approximately(ProgressMerge.UnpaidLimitBreak(a, b), owed));
        var again = ProgressMerge.Merge(m, b);
        Check("merging again changes nothing (no step lost, none paid twice)", Mathf.Approximately(again.currency, m.currency) &&
              ProgressSnapshot.LimitCounts(again.limitHearts)[Gold] == 3 && Mathf.Approximately(ProgressMerge.UnpaidLimitBreak(m, b), 0f));
        Check("merge is symmetric in what it keeps", ProgressSnapshot.LimitCounts(ProgressMerge.Merge(b, a).limitDrones)[Comet] == 2);
        var fresh = new ProgressSnapshot { savedAtUtc = 9000, limitHearts = new[] { Gold * C + 1 } };
        Check("a snapshot holding only a limit-break step counts as progress", fresh.HasProgress());
        Clear();
    }

    // ---- 6 ----
    static int CatchLevels(int every, int catches, ShotAtom atom = ShotAtom.Twin, int slots = 5)
    {
        ShotAtoms.BeginRun(slots);
        ShotAtoms.OverchargeEvery = every;
        DroneSquad.CollectCore(DroneMode.Aimed);
        int levels = 0;
        for (int i = 0; i < catches; i++)
        {
            var c = ShotAtoms.Collect(atom);
            if (!c.maxed) levels++;
            if (c.overcharged) levels++;
        }
        return levels;
    }

    static void Overcharge()
    {
        Clear();
        Rich();
        OwnFinal(Comet);
        Check("unbroken: no overcharge", ShipLimitBreak.OverchargeEveryFor(Comet) == 0);
        ShipLimitBreak.TryBuy(Comet, ShipLimitBreak.Kind.Heart);
        Check("broken: every third catch", ShipLimitBreak.OverchargeEveryFor(Comet) == 3);
        BuyAll(Comet, ShipLimitBreak.Kind.Heart); BuyAll(Comet, ShipLimitBreak.Kind.Drone);
        Check("complete: every second catch", ShipLimitBreak.Complete(Comet) && ShipLimitBreak.OverchargeEveryFor(Comet) == 2);
        PlayerPrefs.SetInt("spawnShip", Comet);
        ShotAtoms.BeginRun();
        Check("a run reads the flown ship's rhythm", ShotAtoms.OverchargeEvery == 2 && ShotAtoms.ModifierCatches == 0);
        startMenu.youAreInTutorial = true;
        ShotAtoms.BeginRun();
        Check("...but never in the tutorial", ShotAtoms.OverchargeEvery == 0);
        startMenu.youAreInTutorial = false;

        ShotAtoms.BeginRun(5);
        ShotAtoms.OverchargeEvery = 3;
        DroneSquad.CollectCore(DroneMode.Aimed);
        var c1 = ShotAtoms.Collect(ShotAtom.Twin);
        var c2 = ShotAtoms.Collect(ShotAtom.Twin);
        int activeBefore = DroneSquad.ActiveCount;
        var c3 = ShotAtoms.Collect(ShotAtom.Twin);
        Check("the third levelling catch is overcharged: a second TWIN level to the next drone in line (a dormant slot lights first)",
              !c1.overcharged && !c2.overcharged && c3.overcharged && c3.bonusDrone >= 0 && c3.bonusDrone != c3.drone && c3.bonusLevel == c3.bonusBefore + 1 &&
              c3.bonusActivated && DroneSquad.ActiveCount == activeBefore + 2 && ShotAtoms.Overcharges == 1 && ShotAtoms.ModifierCatches == 3);
        var r1 = ShotAtoms.Collect(ShotAtom.Rapid); var r2 = ShotAtoms.Collect(ShotAtom.Rapid); var r3 = ShotAtoms.Collect(ShotAtom.Rapid);
        Check("RAPID: the shared level gets the bonus", r3.overcharged && r3.bonusDrone == -1 && ShotAtoms.Level(ShotAtom.Rapid) == 4 && !r1.overcharged && !r2.overcharged);

        int plain = CatchLevels(0, 12), broken = CatchLevels(3, 12), full = CatchLevels(2, 12);
        Debug.Log("[LIMITBREAK] 12 modifier catches: unbroken " + plain + " levels, limit broken " + broken + " (+" + (broken - plain) * 100 / plain +
                  "%), complete " + full + " (+" + (full - plain) * 100 / plain + "%)");
        Check("12 catches: 12 levels unbroken, 16 limit broken (+33%), 18 complete (+50%)", plain == 12 && broken == 16 && full == 18);
        // a maxed catch never overcharges (it pays dust): one drone, Twin to the cap
        ShotAtoms.BeginRun(1);
        ShotAtoms.OverchargeEvery = 2;
        DroneSquad.CollectCore(DroneMode.Aimed);
        for (int i = 0; i < 30; i++) ShotAtoms.Collect(ShotAtom.Pierce);
        var capped = ShotAtoms.Collect(ShotAtom.Pierce);
        Check("never past the level cap: a maxed catch pays dust, no bonus", capped.maxed && !capped.overcharged && ShotAtoms.Level(0, ShotAtom.Pierce) == ShotAtomTuning.MaxLevel);
        ShotAtoms.OverchargeEvery = 0;
        Clear();
    }

    // ---- 8 ----
    static void Pulse()
    {
        Clear();
        var ship = new GameObject("ship1");
        var sr = ship.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(new Texture2D(64, 64), new Rect(0, 0, 64, 64), new Vector2(.5f, .5f), 100f);
        sr.sortingOrder = 11;
        Check("Sync: an unbroken ship gets no pulse", LimitBreakPulse.Sync(ship, Comet, false) == null && ship.GetComponent<LimitBreakPulse>() == null);
        Rich(); OwnFinal(Comet); ShipLimitBreak.TryBuy(Comet, ShipLimitBreak.Kind.Heart);
        var pulse = LimitBreakPulse.Sync(ship, Comet, false);
        Check("Sync: a broken ship gets one, drawn over the hull's sorting order", pulse != null && pulse.OuterLine(0) != null && pulse.OuterLine(0).sortingOrder == 12 &&
              LimitBreakPulse.Sync(ship, Comet, false) == pulse);
        pulse.Step(.1f);
        Check("idle: no arcs between pulses", !pulse.Pulsing && !pulse.OuterLine(0).enabled);
        pulse.Step(LimitBreakPulse.PulseEvery);
        pulse.Step(.01f);
        Check("its clock starts a pulse every " + LimitBreakPulse.PulseEvery + " s", pulse.Pulsing && pulse.Pulses == 1 && pulse.OuterLine(0).enabled);
        bool outside = true, texel = true;
        for (int i = 0; i < LimitBreakPulse.Arcs; i++)
        {
            var lr = pulse.OuterLine(i);
            for (int p = 0; p < lr.positionCount; p++)
            {
                Vector3 v = lr.GetPosition(p);
                outside &= v.magnitude >= .32f * .8f;     // the hull's half-size is .32: the rim stays clear of it
                texel &= Mathf.Abs(v.x * 100f - Mathf.Round(v.x * 100f)) < 1e-3f && Mathf.Abs(v.y * 100f - Mathf.Round(v.y * 100f)) < 1e-3f;
            }
        }
        Check("the arcs ring the hull (outside it) on whole texels", outside && texel);
        int jags = pulse.Jags;
        pulse.Step(LimitBreakPulse.JagEvery * 1.01f);
        Check("they re-jag (the flicker)", pulse.Jags > jags);
        pulse.Step(LimitBreakPulse.PulseSeconds);
        Check("...and end after " + LimitBreakPulse.PulseSeconds + " s", !pulse.Pulsing);
        LimitBreakPulse.Kick(ship);
        Check("a kick (overcharge, purchase) pulses at once", pulse.Pulsing && pulse.Pulses == 2);
        ShipLimitBreak.SetStored(Comet, 0, 0);
        Check("Sync removes it when the ship is no longer broken", LimitBreakPulse.Sync(ship, Comet, false) == null);
        Object.DestroyImmediate(ship);
        Clear();
    }

    // ---- 9 ----
    static void Cue()
    {
        Clear();
        PlayerPrefs.DeleteKey(LimitBreakCue.CalloutSeenKey);
        Check("the cue is launched: no feature flag of its own any more", FeatureFlags.Find("limit_break_cue") == null);
        Check("not owned: no cue", !ShipId.IsOwned(Viper) && !LimitBreakCue.ShowsFor(Viper));
        OwnFinal(Viper, 3);
        Check("owned, three colours (not at the final upgrade): no cue", ShipId.IsOwned(Viper) && !ShipLimitBreak.AtFinalUpgrade(Viper) && !LimitBreakCue.ShowsFor(Viper));
        Check("...and no callout", !LimitBreakCue.CalloutDue() && !LimitBreakCue.TryCallout() && !LimitBreakCue.CalloutSeen);
        PlayerPrefs.DeleteKey(ShipId.OwnedKey(Viper));
        for (int n = 1; n < ShipSkins.CountFor(Viper); n++) PlayerPrefs.SetInt(ShipSkins.OwnedKey(Viper, n), 1);
        Check("every colour owned but not the hull itself: no cue", !ShipId.IsOwned(Viper) && !LimitBreakCue.ShowsFor(Viper));
        OwnFinal(Viper);
        Check("owned + final upgrade, never broken: the cue shows", ShipLimitBreak.Eligible(Viper) && LimitBreakCue.ShowsFor(Viper) && LimitBreakCue.AnyShows());
        Check("only that ship", !LimitBreakCue.ShowsFor(Lightning) && !LimitBreakCue.ShowsFor(ShipId.Starter));
        Rich(); ShipLimitBreak.TryBuy(Viper, ShipLimitBreak.Kind.Heart);
        Check("broken (a step bought): the cue retires (the berth's crackle marks it now)", ShipLimitBreak.IsBroken(Viper) && !LimitBreakCue.ShowsFor(Viper));
        ShipLimitBreak.SetStored(Viper, 0, 0);
        Check("the step undone (a restore): back", LimitBreakCue.ShowsFor(Viper));

        // developer mode (every ship at its final upgrade there): the cue shows, the one-time callout is never spent
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1); FeatureFlags.Apply();
        bool devOn = LimitBreakCue.ShowsFor(Viper);
        Check("developer mode: never spends the one-time callout", devOn && !LimitBreakCue.CalloutDue());
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0); FeatureFlags.Apply();
        Check("...developer mode off: the cue still shows", LimitBreakCue.ShowsFor(Viper));

        // the one-time callout
        Check("the callout is due once a ship shows the cue", LimitBreakCue.CalloutDue() && !LimitBreakCue.CalloutSeen);
        bool first = LimitBreakCue.TryCallout();
        Check("...spent once, remembered, pointing at that ship", first && LimitBreakCue.CalloutSeen &&
              PlayerPrefs.GetInt(LimitBreakCue.CalloutSeenKey, 0) == 1 && LimitBreakCue.FirstShowing() == Viper);
        OwnFinal(Lightning);
        Check("...never again, for another ship either", !LimitBreakCue.TryCallout() && !LimitBreakCue.CalloutDue());
        Check("the callout key is in the test sandbox", TestHarness.SandboxKeys().Contains(LimitBreakCue.CalloutSeenKey));

        // the animation: quantised breath, two dash phases, the sweep window; pure and allocation free
        bool levels = true;
        var seen = new HashSet<float>();
        for (float t = 0f; t < LimitBreakCue.BreathPeriod; t += .01f)
        {
            float b = LimitBreakCue.Breath(t);
            levels &= b >= LimitBreakCue.BreathLow - 1e-4f && b <= LimitBreakCue.BreathHigh + 1e-4f;
            seen.Add(Mathf.Round(b * 1000f));
        }
        Check("the breath: " + seen.Count + " hard levels between " + LimitBreakCue.BreathLow + " and " + LimitBreakCue.BreathHigh + ", under 3 a second",
              levels && seen.Count == LimitBreakCue.BreathSteps && 1f / LimitBreakCue.BreathPeriod < 3f);
        Check("the dashes march: two phases", LimitBreakCue.DashPhase(0f) != LimitBreakCue.DashPhase(LimitBreakCue.DashStep * 1.01f) &&
              LimitBreakCue.Frame(0) != null && LimitBreakCue.Frame(1) != null && LimitBreakCue.Frame(0) != LimitBreakCue.Frame(1) &&
              LimitBreakCue.Frame(0).texture.filterMode == FilterMode.Point);
        Check("the sweep crosses then rests", LimitBreakCue.Sweep(0f) == 0f && LimitBreakCue.Sweep(LimitBreakCue.SweepSeconds * .5f) > .4f &&
              LimitBreakCue.Sweep(LimitBreakCue.SweepSeconds + .01f) < 0f);
        var go = new GameObject("cue");
        var frame = new GameObject("frame").AddComponent<SpriteRenderer>();
        var ring = new GameObject("ring").AddComponent<SpriteRenderer>();
        var blink = go.AddComponent<DockLimitCueBlink>();
        blink.Bind(frame, ring, null);
        blink.Step(0f);
        float clock = 0f;
        long bytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 600; i++) { clock += 1f / 60f; blink.Step(clock); } });
        Check("the berth cue's 600 frames allocate nothing (" + bytes + " B)", bytes == 0);
        Object.DestroyImmediate(go); Object.DestroyImmediate(frame.gameObject); Object.DestroyImmediate(ring.gameObject);
        PlayerPrefs.DeleteKey(LimitBreakCue.CalloutSeenKey);
        Clear();
    }

    // ---- 8b: the storm swirl ----
    static void Storm()
    {
        Clear();
        Rich(); OwnFinal(Comet); ShipLimitBreak.TryBuy(Comet, ShipLimitBreak.Kind.Heart);
        var muted = LimitBreakSmashAudio.MutedSource;
        LimitBreakSmashAudio.MutedSource = () => false;
        LimitBreakSmashAudio.Reset();
        bool died = buttonClicks.playerDied;
        buttonClicks.playerDied = false;
        var ship = new GameObject("ship1");
        try
        {
            var sr = ship.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(new Texture2D(64, 64), new Rect(0, 0, 64, 64), new Vector2(.5f, .5f), 100f);
            sr.sortingOrder = 11;
            Check("the storm is launched: no feature flag of its own any more", FeatureFlags.Find("limit_break_storm") == null);
            var pulse = LimitBreakPulse.Attach(ship, Comet);
            Check("a broken ship gets the PixelLab swirl over the hull's sorting order", pulse.Swirl != null && pulse.Swirl.sortingOrder == 12 &&
                  pulse.Swirl.sprite != null && pulse.Swirl.sprite.texture.filterMode == FilterMode.Point);
            pulse.Step(.02f);
            float rest = 0f;
            for (int i = 0; i < 60; i++) { pulse.Step(1f / 60f); if (!pulse.Flashing) rest = Mathf.Max(rest, pulse.SwirlAlphaNow); }
            Check("nothing swirls round the hull between strikes (user: \"the electricity swirling around the ship is bad\")",
                  !pulse.Flashing && !pulse.SwirlLive && rest == 0f && LimitBreakPulse.CrawlDegPerSec == 0f && LimitBreakPulse.FlashSpin == 0f);
            pulse.StartPulse();
            pulse.Step(.01f);
            float extent = pulse.Swirl.bounds.extents.x;
            Check("a pulse is a faint thunder flash round the hull, clear of it (ring " + pulse.SwirlRadius.ToString("F2") + " > rim " + pulse.RimRadiusX.ToString("F2") + ")",
                  pulse.Flashing && pulse.Flashes >= 1 && pulse.SwirlLive && pulse.SwirlRadius >= pulse.RimRadiusX && pulse.SwirlRadius > .32f && extent > pulse.SwirlRadius * .9f &&
                  pulse.SwirlAlphaNow > .3f && pulse.SwirlAlphaNow <= LimitBreakPulse.FlashAlpha + 1e-3f && LimitBreakPulse.FlashAlpha <= .5f &&
                  pulse.Swirl.color.r > ShipLimitBreak.Electric.r + .1f && pulse.Swirl.color.r < .9f);
            int swaps = pulse.SwirlFrameSwaps;
            pulse.Step(LimitBreakPulse.FlickerEvery);
            Check("...with a flicker dip (the double strike), the frame held still", pulse.SwirlAlphaNow < LimitBreakPulse.FlashAlpha - .05f && pulse.SwirlFrameSwaps == swaps);
            pulse.Step(LimitBreakPulse.FlashSeconds);
            Check("...then it is gone again", !pulse.Flashing && !pulse.SwirlLive);
            LimitBreakPulse.Kick(ship);
            Check("an in-run kick (overcharge) flashes and plays the PixelLab crackle", pulse.Flashing && pulse.Crackles == 1 &&
                  LimitBreakSmashAudio.Played[(int)LimitBreakSmashAudio.Cue.Crackle] == 1);
            LimitBreakSmashAudio.MutedSource = () => true;
            LimitBreakPulse.Kick(ship);
            Check("...and none with OPTIONS > EFFECTS off", pulse.Crackles == 1 && LimitBreakSmashAudio.Muted > 0);

            for (int i = 0; i < 30; i++) pulse.Step(1f / 60f);   // warm
            long a0 = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 600; i++) pulse.Step(1f / 60f);   // 10 s: several pulses, flashes, jags, sparks
            long bytes = System.GC.GetAllocatedBytesForCurrentThread() - a0;
            Check("10 s of pulse + storm allocate nothing (" + bytes + " B)", bytes == 0);

            LimitBreakPulse.Kick(ship); pulse.Step(.01f);
            buttonClicks.playerDied = true;
            pulse.Step(.02f);
            Check("the ship's death hides the swirl", !pulse.SwirlLive);
            buttonClicks.playerDied = false;

            var dockShip = new GameObject("dock1");
            dockShip.AddComponent<SpriteRenderer>().sprite = sr.sprite;
            LimitBreakSmashAudio.MutedSource = () => false;
            var dockPulse = LimitBreakPulse.Attach(dockShip, Comet, true);
            LimitBreakPulse.Kick(dockShip);
            Check("a dock kick flashes the swirl but leaves the sound to the smash's thunder", dockPulse.Flashing && dockPulse.Crackles == 0);
            Object.DestroyImmediate(dockShip);

            LimitBreakPulse.Detach(ship);
        }
        finally
        {
            LimitBreakSmashAudio.MutedSource = muted;
            buttonClicks.playerDied = died;
            Object.DestroyImmediate(ship);
            Clear();
        }
    }

    // ---- 9: the PixelLab assets ----
    static void FxAssets()
    {
        bool sheets = LimitBreakFxArt.Warm();
        Check("the PixelLab sheets load and cut: burst " + LimitBreakFxArt.Burst.Count + ", confetti " + LimitBreakFxArt.Confetti.Count + ", swirl " +
              LimitBreakFxArt.Swirl.Count + " frames, point-filtered", sheets && LimitBreakFxArt.Burst.Frames.Length == 12 && LimitBreakFxArt.Confetti.Frames.Length == 16 &&
              LimitBreakFxArt.Swirl.Frames.Length == 8 && LimitBreakFxArt.Swirl.Frames[0].texture.filterMode == FilterMode.Point &&
              LimitBreakFxArt.Burst.Frames[3].rect.width == 96f);
        Check("the frames are cut once (the same sprites every time)", LimitBreakFxArt.Swirl.Frames == LimitBreakFxArt.Swirl.Frames);
        // A cut frame is a runtime sprite the editor's scene swaps (and an unload sweep) can destroy under the static cache:
        // CI's shard order once handed LimitBreakPulse a dead swirl ("Sprite has been destroyed" in this suite).
        var stale = LimitBreakFxArt.Swirl.Frames;
        foreach (var s in stale) Object.DestroyImmediate(s);
        var recut = LimitBreakFxArt.Swirl.Frames;
        Check("destroyed frames are cut again, not handed out dead", recut != null && recut != stale && recut.Length == 8 && recut[0] != null &&
              recut[0].texture != null && LimitBreakFxArt.Swirl.Frames == recut);
        foreach (var cue in new[] { LimitBreakSmashAudio.Cue.Thunder, LimitBreakSmashAudio.Cue.Crackle })
        {
            var clip = Resources.Load<AudioClip>(LimitBreakSmashAudio.Paths[(int)cue] + "0");
            bool ok = clip != null && clip.channels == 1 && clip.frequency == 44100 && clip.length > .5f && clip.length < 2.5f;
            float peak = 0f;
            if (clip != null && clip.loadType == AudioClipLoadType.DecompressOnLoad)
            {
                var data = new float[clip.samples * clip.channels];
                if (clip.GetData(data, 0)) foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            Check("the PixelLab " + cue + " clip loads: 44.1 kHz mono, " + (clip != null ? clip.length.ToString("F2") : "-") + " s, peak " + peak.ToString("F2") + " (< 1, not clipping)",
                  ok && peak > .5f && peak < .98f);
        }
    }

    // Steps the smash in frame-sized slices (as Update would).
    static void Drive(LimitBreakSmash smash, float seconds)
    {
        for (float left = seconds; left > 1e-6f; left -= 1f / 60f) smash.Step(Mathf.Min(1f / 60f, left));
    }

    // ---- 7 ----
    // The LIMIT row is finger-sized (1.3.0): the card grows by LimitRowExtra for it, each chip's touch is HitUnits (48 dp at
    // PopupScale) tall and clear of the swatch slots above and the action button below, and the START SPEED line sits under it.
    static void LimitRowLayout(DockPopup popup)
    {
        popup.SkipAppear();
        popup.SendMessage("LateUpdate");
        Check("the LIMIT row's card is LimitRowExtra (" + DockPopup.LimitRowExtra + ") taller than an owned card (" + popup.CurrentHeightUnits + ")",
              popup.CurrentHeightUnits == DockPopup.OwnedHeight + DockPopup.LimitRowExtra && DockPopup.TallestHeight == popup.CurrentHeightUnits);
        Check("...and the whole taller card sits inside its view (unit " + popup.Unit + ")",
              popup.WorldRect.yMin >= popup.safeView.yMin - 1e-4f && popup.WorldRect.yMax <= popup.safeView.yMax + 1e-4f);
        float lowestSwatch = float.MaxValue;
        foreach (var w in popup.swatches) if (w.root.gameObject.activeInHierarchy) lowestSwatch = Mathf.Min(lowestSwatch, HitSpanY(w.hit).x);
        float actionTop = HitSpanY(popup.ActionButton.targetGraphic).y;
        foreach (ShipLimitBreak.Kind kind in System.Enum.GetValues(typeof(ShipLimitBreak.Kind)))
        {
            var c = popup.LimitChipFor(kind);
            Vector2 hit = HitSpanY(c.hit);
            Vector4 pad = c.hit.raycastPadding;
            float units = c.hit.rectTransform.rect.height - pad.y - pad.w, chip = c.root.rect.height;   // card units (its own scale)
            Check(kind + " chip: drawn " + chip + " units, touch " + units.ToString("F1") + " units = " + (units * DockPopup.PopupScale).ToString("F1") +
                  " dp at PopupScale (>= 48), icon " + c.icon.rectTransform.rect.height + ", price " + c.price.fontSize,
                  chip == DockPopup.LimitChipH && units >= DockPopup.HitUnits - .01f && units * DockPopup.PopupScale >= 48f - .01f &&
                  c.icon.rectTransform.rect.height == DockPopup.LimitIconSize && c.price.fontSize == DockPopup.LimitTextSize);
            Check("...its touch clears the swatch slots above and the action's touch below",
                  hit.y <= lowestSwatch + 1e-5f && hit.x >= actionTop - 1e-5f);
        }
        Check("the START SPEED line sits under the LIMIT chips", popup.StartSpeedText != "" &&
              HitSpanY(popup.LimitChipFor(ShipLimitBreak.Kind.Heart).plate).x >= StartSpeedTop(popup) - 1e-5f);
    }

    // World y of a graphic's touch rect (its raycastPadding applied): (bottom, top).
    static Vector2 HitSpanY(UnityEngine.UI.Graphic g)
    {
        var rt = g.rectTransform;
        Rect r = rt.rect;
        Vector4 p = g.raycastPadding;
        return new Vector2(rt.TransformPoint(new Vector3(0f, r.yMin + p.y, 0f)).y, rt.TransformPoint(new Vector3(0f, r.yMax - p.w, 0f)).y);
    }

    static float StartSpeedTop(DockPopup popup)
    {
        foreach (var t in popup.GetComponentsInChildren<UnityEngine.UI.Text>())
            if (t.name == "StartSpeed") return HitSpanY(t).y;
        return float.MaxValue;
    }

    static void Dock()
    {
        Clear();
        EditorSceneLoader.Open("shopS6", OpenSceneMode.Single);
        OwnFinal(Comet);
        OwnFinal(Viper, 2);   // owned, not at its final upgrade
        PlayerPrefs.DeleteKey(LimitBreakCue.CalloutSeenKey);
        ShopSceneExtender.Build();
        var dock = SpaceDock.Instance;
        Check("dock built", dock != null);
        if (dock == null) return;
        var callout = dock.LimitCallout;
        Check("the dock opening on a ship that can be limit broken shows the one-time callout beside its berth (" +
              (callout != null ? callout.HeadingText + " / " + callout.LineText : "none") + ")", dock.LimitCalloutShown && LimitBreakCue.CalloutSeen &&
              callout != null && callout.Showing && callout.Ship == Comet && callout.HeadingText == LimitBreakCue.CalloutHeading &&
              callout.LineText == LimitBreakCue.CalloutText);
        if (callout != null)
        {
            callout.Place();
            Rect view = dock.ViewportWorldRect, bayAt = dock.BayWorldRect(Comet), at = callout.WorldRect;
            Check("...inside the lot's view, next to the berth, not over it", view.Contains(at.min) && view.Contains(at.max) && !at.Overlaps(bayAt) &&
                  Mathf.Abs(at.center.x - bayAt.center.x) < bayAt.width * 1.5f);
        }
        Check("...only once", !LimitBreakCue.CalloutDue() && !LimitBreakCue.TryCallout());
        var comet = dock.bays[Comet];
        Check("the berth cue: " + comet.LimitCueText + ", frame on, on that berth only", comet.ShowsLimitCue && comet.LimitCueFrame.gameObject.activeInHierarchy &&
              comet.LimitCueText == LimitBreakCue.PillText && !dock.bays[Viper].ShowsLimitCue &&
              !dock.bays[Lightning].ShowsLimitCue);
        bool pillClear = true;
        Rect bayRect = new Rect(-comet.Extent.x, -comet.Extent.y, comet.Extent.x * 2f, comet.Extent.y * 2f), pill = comet.LimitCuePillRect;
        pillClear &= pill.width > 0f && pill.width < bayRect.width && !pill.Overlaps(comet.NumberRect) && pill.center.y != 0f;
        Check("the pill sits on the bay's lane edge, narrower than the bay, clear of its number (" + pill + ")", pillClear);
        var cam = Camera.main;
        cam.aspect = 1080f / 1920f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, 2.85f, 1080, 1920);
        dock.Relayout();
        var popup = dock.popup;
        int heart = ShipLimitBreak.HeartPrice(Comet, 0), drone = ShipLimitBreak.DronePrice(Comet, 0);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, heart + drone);
        dock.Select(Comet);
        Check("tapping a ship retires the callout", callout == null || !callout.Showing);
        Check("the card promotes the LIMIT row: the frame breathes, both chips invite a tap, the sweep is on",
              popup.LimitCueOn && popup.LimitCueEdge(0).gameObject.activeInHierarchy && popup.LimitChipFor(ShipLimitBreak.Kind.Heart).ring.enabled &&
              popup.LimitChipFor(ShipLimitBreak.Kind.Drone).ring.enabled && popup.LimitSweepBar.gameObject.activeInHierarchy && !popup.LimitButtonSweepOn);
        dock.Select(Viper);
        Check("a ship short of its final upgrade: no LIMIT row, no cue", !popup.LimitRowVisible && !popup.LimitCueOn);
        Check("...and its card keeps the owned height (" + popup.CurrentHeightUnits + ")", popup.CurrentHeightUnits == DockPopup.OwnedHeight);
        dock.Select(Comet);
        LimitRowLayout(popup);
        Check("the final-upgrade card shows the LIMIT row with both prices (" + popup.LimitChipText(ShipLimitBreak.Kind.Heart) + " / " +
              popup.LimitChipText(ShipLimitBreak.Kind.Drone) + ")", popup.LimitRowVisible && popup.LimitChipText(ShipLimitBreak.Kind.Heart) == heart.ToString("N0") &&
              popup.LimitChipText(ShipLimitBreak.Kind.Drone) == drone.ToString("N0") && popup.CurrentMode == DockPopup.Mode.LockedIn);
        popup.TapLimit(ShipLimitBreak.Kind.Heart);
        Check("tapping +HEART previews it: LIMIT BREAK, its price, the badge 3+1", popup.CurrentMode == DockPopup.Mode.BuyLimit &&
              popup.ButtonLabel.text == DockPopup.LimitButtonText && popup.StatusText == heart.ToString("N0") && popup.LivesGainShown == 1 && popup.LimitPreview == 0);
        Check("...the previewed first break sweeps the LIMIT BREAK button; the other chip stops inviting", popup.LimitButtonSweepOn &&
              !popup.LimitChipFor(ShipLimitBreak.Kind.Drone).ring.enabled);
        long cueBytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 300; i++) popup.TickLimitCue(i / 60f); });
        Check("the card's cue: 300 frames allocate nothing (" + cueBytes + " B)", cueBytes == 0);

        // ---- the smash (LimitBreakSmash): settings forced on, haptics and sound counted ----
        var smash = dock.smash;
        bool hadVibration = DeathHaptics.Enabled, hadFx = HitFeedback.Enabled;
        var supported = Haptics.SupportedSource; var muted = LimitBreakSmashAudio.MutedSource;
        var haptics = new List<Haptics.Pulse>();
        System.Action<Haptics.Pulse> onHaptic = haptics.Add;
        Haptics.Played += onHaptic;
        Haptics.SupportedSource = () => true;
        DeathHaptics.Enabled = true; HitFeedback.Enabled = true;
        LimitBreakSmashAudio.MutedSource = () => false;
        LimitBreakSmashAudio.Reset();
        try
        {
            Vector3 camAt = cam.transform.position;
            popup.Press();
            var bay = Object.FindObjectsByType<DockBay>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            LimitBreakPulse pulse = null;
            System.Func<LimitBreakPulse> berthPulse = () => { foreach (var b in bay) if (b.index == Comet) return b.ship.GetComponent<LimitBreakPulse>(); return null; };
            Check("the first break plays the FIRST smash (row cracks) and holds input; the card still reads the old count", smash != null && smash.Active &&
                  smash.Current == LimitBreakSmash.Tier.First && smash.Shatter && smash.BlocksInput && dock.SmashBlocking && popup.LivesShown == 3 &&
                  ShipLimitBreak.StoredHearts(Comet) == 1);
            popup.Press();
            Check("a second press during the wind-up buys nothing", ShipLimitBreak.StoredHearts(Comet) == 1);
            Check("anticipation: the crackle and a light tick at the tap", LimitBreakSmashAudio.Played[(int)LimitBreakSmashAudio.Cue.Arc] == 1 &&
                  haptics.Count == 1 && haptics[0] == Haptics.Pulse.Light);
            float w = LimitBreakSmash.Windup[1], block = LimitBreakSmash.BlockSeconds(LimitBreakSmash.Tier.First, false);
            Drive(smash, w + .01f);
            Check("IMPACT: hit-stop (frozen, full flash, camera still), the smash + crack sounds, a firm haptic", smash.Frozen &&
                  smash.FlashNow > .8f && smash.ShakeOffset == Vector3.zero && LimitBreakSmashAudio.Played[(int)LimitBreakSmashAudio.Cue.Smash] == 1 &&
                  LimitBreakSmashAudio.Played[(int)LimitBreakSmashAudio.Cue.Crack] == 1 && haptics.Contains(Haptics.Pulse.Firm) && !smash.Impacted);
            Drive(smash, block - w + .02f);
            Check("the freeze ends inside the input budget (" + block.ToString("F2") + " s <= " + LimitBreakSmash.InputBudget + "): input back, " + dock.LastLimitMessage +
                  ", 4 hearts landed, the dust taken", block <= LimitBreakSmash.InputBudget && !smash.BlocksInput && !dock.SmashBlocking && smash.Impacted &&
                  dock.LastLimitMessage == "LIMIT BREAK  +1 HEART" && ShipLives.Max(Comet) == 4 && popup.LivesShown == 4 &&
                  Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), drone));
            Check("payoff: the camera rattles, the badge slams in big (" + smash.BadgeScale.ToString("F2") + "), rings + sparks blow out, the row shatters",
                  smash.ShakeOffset != Vector3.zero && smash.BadgeScale > 1.3f && smash.RingsShown >= 1 && smash.SparksFlying == LimitBreakSmash.Sparks[1]);
            Check("the impact played the PixelLab thunder, and the electric burst + confetti are over the ship", LimitBreakSmashAudio.Played[(int)LimitBreakSmashAudio.Cue.Thunder] == 1 &&
                  smash.FxArtLoaded && smash.BurstLive && smash.ConfettiLive && smash.BurstFrames >= 1 && smash.ConfettiFrames >= 1);
            Drive(smash, .12f);
            Check("...shards fly off the LIMIT row, a second thump", smash.ShardsFlying == LimitBreakSmash.Shards && haptics.Count >= 3);
            Drive(smash, LimitBreakSmash.SlamSeconds[1]);
            pulse = berthPulse();
            Check("once the badge settles the berth's pulse kicks in", smash.Settled && pulse != null && pulse.Pulsing);
            Check("...and the cue retires: berth and card (the crackle marks the ship now)", !dock.bays[Comet].ShowsLimitCue && !popup.LimitCueOn &&
                  !popup.LimitButtonSweepOn);
            Drive(smash, 1f);
            Check("the smash ends in " + LimitBreakSmash.TotalSeconds(LimitBreakSmash.Tier.First, false, true).ToString("F2") +
                  " s: camera back where it was, badge at 1", !smash.Active && (cam.transform.position - camAt).sqrMagnitude < 1e-10f && smash.BadgeScale == 1f);
            Check("...the burst played all " + LimitBreakFxArt.Burst.Count + " frames (" + smash.BurstFrames + "), the confetti all " + LimitBreakFxArt.Confetti.Count +
                  " (" + smash.ConfettiFrames + "), and both are cleaned up", smash.BurstFrames == LimitBreakFxArt.Burst.Count &&
                  smash.ConfettiFrames == LimitBreakFxArt.Confetti.Count && !smash.BurstLive && !smash.ConfettiLive);

            popup.TapLimit(ShipLimitBreak.Kind.Drone);
            Check("a broken ship's next step reads BUY; the drone badge 3+1", popup.ButtonLabel.text == "BUY" && popup.CurrentMode == DockPopup.Mode.BuyLimit);
            popup.Press();
            Check("a later step plays the smaller STEP smash (no crack)", smash.Active && smash.Current == LimitBreakSmash.Tier.Step && !smash.Shatter &&
                  LimitBreakSmash.Windup[0] < LimitBreakSmash.Windup[1] && LimitBreakSmash.ShakeAmp[0] < LimitBreakSmash.ShakeAmp[1] &&
                  LimitBreakSmash.FlashAlpha[0] < LimitBreakSmash.FlashAlpha[1]);
            Drive(smash, 2f);
            Check("buying a drone: " + dock.LastLimitMessage + ", 4 dock drones", dock.LastLimitMessage == "+1 DRONE" && DroneSquad.StartingFor(Comet) == 4 &&
                  popup.StartingDronesShown == 4 && PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey) < 1f);

            // the last drone, with reduce motion, vibration off and effects off: the FINALE, calm and silent
            PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, ShipLimitBreak.DronePrice(Comet, 1));
            HitFeedback.Enabled = false; DeathHaptics.Enabled = false; LimitBreakSmashAudio.MutedSource = () => true;
            haptics.Clear(); LimitBreakSmashAudio.Reset();
            if (popup.LimitPreview != (int)ShipLimitBreak.Kind.Drone) popup.TapLimit(ShipLimitBreak.Kind.Drone);   // still previewed after the last buy
            popup.Press();
            Check("maxing a ladder (the last drone) plays the FINALE", smash.Active && smash.Current == LimitBreakSmash.Tier.Finale && !smash.Shatter &&
                  LimitBreakSmash.Rings[2] > LimitBreakSmash.Rings[0]);
            Drive(smash, LimitBreakSmash.Windup[2] + .005f);
            Check("reduce motion: no hit-stop, no shake, a softer flash; input back at once after the wind-up", smash.Calm && !smash.Frozen && !smash.BlocksInput &&
                  smash.Impacted && smash.ShakeOffset == Vector3.zero && smash.FlashNow <= LimitBreakSmash.FlashAlpha[2] * LimitBreakSmash.CalmFlash + 1e-3f);
            Drive(smash, .2f);
            Check("...no debris, the badge still punches; effects off: no sound; vibration off: no haptic", smash.SparksFlying == 0 && smash.ShardsFlying == 0 &&
                  smash.ShakeOffset == Vector3.zero && LimitBreakSmashAudio.Muted > 0 && LimitBreakSmashAudio.Played[(int)LimitBreakSmashAudio.Cue.Smash] == 0 &&
                  haptics.Count == 0 && smash.HapticsFired > 0);
            Check("...reduce motion keeps the electric burst (dimmed) but drops the confetti", smash.BurstFrames >= 1 && smash.ConfettiFrames == 0);
            Drive(smash, 2f);
            Check("the drone ladder is done: 5 dock drones, the chip reads MAX", DroneSquad.StartingFor(Comet) == 5 && popup.LimitChipText(ShipLimitBreak.Kind.Drone) == "MAX");
        }
        finally
        {
            Haptics.Played -= onHaptic;
            Haptics.SupportedSource = supported; LimitBreakSmashAudio.MutedSource = muted;
            DeathHaptics.Enabled = hadVibration; HitFeedback.Enabled = hadFx;
            if (smash != null) smash.Finish();
        }

        bool budget = true, order = true;
        foreach (LimitBreakSmash.Tier tier in new[] { LimitBreakSmash.Tier.Step, LimitBreakSmash.Tier.First, LimitBreakSmash.Tier.Finale })
            foreach (bool calm in new[] { false, true })
                budget &= LimitBreakSmash.BlockSeconds(tier, calm) <= LimitBreakSmash.InputBudget && LimitBreakSmash.TotalSeconds(tier, calm, true) < 1.2f;
        order &= LimitBreakSmash.Choose(true, false) == LimitBreakSmash.Tier.First && LimitBreakSmash.Choose(false, false) == LimitBreakSmash.Tier.Step &&
                 LimitBreakSmash.Choose(false, true) == LimitBreakSmash.Tier.Finale && LimitBreakSmash.Choose(true, true) == LimitBreakSmash.Tier.Finale;
        Check("the tiers: first break FIRST, a ladder's last step FINALE (over FIRST), else STEP", order);
        Check("every tier holds input <= " + LimitBreakSmash.InputBudget + " s (calm or not) and is over within 1.2 s", budget);
        bool slam = LimitBreakSmash.SlamScale(LimitBreakSmash.Tier.Step, 0f) > 1.5f && LimitBreakSmash.SlamScale(LimitBreakSmash.Tier.Step, .3f) < 1f &&
                    LimitBreakSmash.SlamScale(LimitBreakSmash.Tier.Step, .6f) > 1.1f && LimitBreakSmash.SlamScale(LimitBreakSmash.Tier.Step, 1f) == 1f;
        Check("the slam lands big, crashes under 1, overshoots, settles at 1", slam);

        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 0f);
        popup.TapLimit(ShipLimitBreak.Kind.Heart);
        int shortHeart;
        ShipLimitBreak.TryNextPrice(Comet, ShipLimitBreak.Kind.Heart, out shortHeart);
        Check("short of dust: the step opens on GET STAR DUST, no greyed button, nothing bought (the dock knows the price)",
              popup.CurrentMode == DockPopup.Mode.BuyLimit && popup.ShortLinkShown && popup.ButtonLabel.text == DockShopLink.ButtonText &&
              dock.ShortPrice == shortHeart && ShipLimitBreak.StoredHearts(Comet) == 1);
        popup.TapSwatch(2);
        Check("a swatch tap drops the previewed step, and its GET STAR DUST with it", popup.LimitPreview == -1 && popup.CurrentMode != DockPopup.Mode.BuyLimit &&
              !popup.ShortLinkShown);
        Clear();
    }
}
