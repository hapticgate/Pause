using System;
using System.Collections.Generic;
using UnityEngine;

// The "short on stardust" offer (DustOfferRules, DustOffer, DustOfferBonus, DustOfferCard) and the line-by-line reset
// refund (SeasonRefund.Lines / For, Season2Popup.ShowBreakdown):
//   pack choice: the smallest AVAILABLE existing pack whose dust + 25% bonus covers the shortfall; none when nothing
//     covers it or the store has no prices; the shortfall is in whole dust
//   bonus: 25% rounded up; paid exactly once per purchase token -- replayed token, relaunch, retried consume, a
//     restored ledger on a new device, App Store redelivery, SupportPurchase.Simulate (twice), a simulated token
//     re-granted -- never a second bonus; never without the offer, for another pack, after a cancel, or past the window
//   deferred: a Play PENDING purchase keeps its promise; an App Store Ask to Buy keeps the arm
//   the bonus is NOT real-money dust: the IAP ledger holds the pack's dust only, so a reset refunds the bonus at 60%
//   pacing: once per 24 h, 7 days after 3 "not now"s, buying resets, never in a run / developer mode / offers off
//   the next-upgrade seam (DustOffer.NextUpgradePrice) drives the offer; the card shows honest numbers
//   refund: purchased 100% (capped at spent), earned 60% rounded down, premium ships not in the spend, Season 2 keeps 65%
//
//   the dock's GET STAR DUST (DockShopLink.Tap): the card for the covering pack (not the Shop), the Shop when no single
//     pack covers it or offers are off, STORE UNAVAILABLE without prices; no pacing; never two cards at once
//   the $99.99 60,000 pack: offered like any pack once priced (bonus 15,000), hidden and never offered without a price
//
//   make test-fast SUITES=DustOfferTest
public static class DustOfferTest
{
    static int fails;

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DUSTOFFER] PASS " : "[DUSTOFFER] FAIL ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static float Dust { get { return PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey); } }

    static readonly Action<string, Action<bool>> Ok = (t, done) => done(true);

    static PlayPurchase Buy(string token, SupportPurchase.Pack pack, PlayPurchaseState state = PlayPurchaseState.Purchased)
    {
        return new PlayPurchase { productId = pack.productId, token = token, state = state };
    }

    static void Clear()
    {
        PlayerPrefs.DeleteKey(IapDustLedger.PurchasesKey);
        PlayerPrefs.DeleteKey(IapDustLedger.ResetSeasonKey);
        PlayerPrefs.DeleteKey(SupportPurchase.GrantedKey);
        PlayerPrefs.DeleteKey(AppleStoreLedger.Key);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 0f);
        SupportPurchase.ResetSession();
        AppleStoreRouter.ResetSession();
        DustOfferBonus.ResetAll();
        DustOffer.ResetForTests();
        DeveloperUnlocks.TestAvailableOverride = null;
        if (DustOfferCard.Current != null) DustOfferCard.Current.Close();
        if (Season2Popup.Current != null) Season2Popup.Current.Close(false);
    }

    static void Price(SupportPurchase.Pack pack, string price, Action launch = null)
    {
        pack.SetPrice(price);
        pack.LaunchFlow = launch ?? (() => { });
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            PackChoice();
            Pacing();
            BonusOnce();
            BonusOnlyThroughOffer();
            Deferred();
            AppleOnce();
            SimulateOnce();
            BonusNotPurchasedDust();
            OfferFromSeam();
            DockTap();
            RefundLines();
            RefundPopup();
        }
        finally
        {
            Clear();
            DeveloperUnlocks.TestAvailableOverride = null;
        }
        return fails;
    }

    // ---------------------------------------------------------------- pack choice vs shortfall

    static void PackChoice()
    {
        var dust = new List<int> { SupportPurchase.Small.dust, SupportPurchase.Large.dust, SupportPurchase.Huge.dust, SupportPurchase.Mega.dust };
        var all = new List<bool> { true, true, true, true };
        Check("bonus: 25% rounded up (1,000 -> 250, 3,000 -> 750, 10,000 -> 2,500, 60,000 -> 15,000, 850 -> 213), none for nothing",
              DustOfferRules.BonusFor(1000) == 250 && DustOfferRules.BonusFor(3000) == 750 && DustOfferRules.BonusFor(10000) == 2500
              && DustOfferRules.BonusFor(60000) == 15000 && DustOfferRules.TotalFor(60000) == 75000
              && DustOfferRules.BonusFor(850) == 213 && DustOfferRules.BonusFor(0) == 0 && DustOfferRules.TotalFor(1000) == 1250);
        Check("the shipped packs are 1,000 / 3,000 / 10,000 / 60,000 (stardust_60000, the one new product)",
              SupportPurchase.Packs.Length == 4 && SupportPurchase.Small.dust == 1000 && SupportPurchase.Large.dust == 3000
              && SupportPurchase.Huge.dust == 10000 && SupportPurchase.Mega.dust == 60000 && SupportPurchase.Small.productId == "support_developer_850"
              && SupportPurchase.Large.productId == "support_developer_2500" && SupportPurchase.Huge.productId == "stardust_6000"
              && SupportPurchase.Mega.productId == "stardust_60000" && SupportPurchase.Packs[3] == SupportPurchase.Mega);
        Check("shortfall: whole dust, a fraction never hides a missing unit, affordable = 0",
              DustOfferRules.Shortfall(3200f, 2600f) == 600 && DustOfferRules.Shortfall(3200f, 2600.9f) == 600
              && DustOfferRules.Shortfall(3200f, 3200f) == 0 && DustOfferRules.Shortfall(3200f, 9000f) == 0
              && DustOfferRules.Shortfall(100.5f, 0f) == 101);

        var cases = new[]
        {
            new[] { 0, -1 }, new[] { -5, -1 }, new[] { 1, 0 }, new[] { 600, 0 }, new[] { 1000, 0 }, new[] { 1250, 0 },
            new[] { 1251, 1 }, new[] { 3000, 1 }, new[] { 3750, 1 }, new[] { 3751, 2 }, new[] { 12500, 2 }, new[] { 12501, 3 },
            new[] { 40000, 3 }, new[] { 75000, 3 }, new[] { 75001, -1 },
        };
        foreach (var c in cases)
            Check("shortfall " + c[0] + " -> " + (c[1] < 0 ? "no offer" : dust[c[1]] + " pack"),
                  DustOfferRules.ChoosePack(c[0], dust, all) == c[1]);

        Check("the small pack unpriced: the next one that covers",
              DustOfferRules.ChoosePack(600, dust, new List<bool> { false, true, true, true }) == 1);
        Check("only an uncovering pack priced: no offer",
              DustOfferRules.ChoosePack(3000, dust, new List<bool> { true, false, false, false }) == -1);
        Check("no store prices (iOS without products, editor): no offer",
              DustOfferRules.ChoosePack(600, dust, new List<bool> { false, false, false, false }) == -1);
        Check("the 60,000 pack not created yet (no price): 12,501 short has no pack, 12,500 still the 10,000 one",
              DustOfferRules.ChoosePack(12501, dust, new List<bool> { true, true, true, false }) == -1
              && DustOfferRules.ChoosePack(12500, dust, new List<bool> { true, true, true, false }) == 2);
        Check("pack order does not matter: smallest covering wins",
              DustOfferRules.ChoosePack(900, new List<int> { 10000, 3000, 1000 }, all) == 2
              && DustOfferRules.ChoosePack(1300, new List<int> { 10000, 3000, 1000 }, all) == 1);
    }

    // ---------------------------------------------------------------- pacing

    static void Pacing()
    {
        long t0 = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc).Ticks;
        long h = TimeSpan.TicksPerHour;
        var s = new DustOfferRules.State();
        Check("pacing: first offer allowed", DustOfferRules.MayShow(true, false, false, s, t0));
        Check("pacing: never in a run", !DustOfferRules.MayShow(true, true, false, s, t0));
        Check("pacing: never in developer mode", !DustOfferRules.MayShow(true, false, true, s, t0));
        Check("pacing: never with the offers switch off", !DustOfferRules.MayShow(false, false, false, s, t0));
        s = DustOfferRules.OnShown(s, t0);
        Check("pacing: not again within 24 h", !DustOfferRules.MayShow(true, false, false, s, t0 + 23 * h));
        Check("pacing: again after 24 h", DustOfferRules.MayShow(true, false, false, s, t0 + 24 * h));
        s = DustOfferRules.OnDeclined(DustOfferRules.OnDeclined(s));
        Check("pacing: 2 declines still 24 h", DustOfferRules.MayShow(true, false, false, s, t0 + 24 * h));
        s = DustOfferRules.OnDeclined(s);
        Check("pacing: 3 declines -> a week", !DustOfferRules.MayShow(true, false, false, s, t0 + 6 * 24 * h)
              && DustOfferRules.MayShow(true, false, false, s, t0 + 7 * 24 * h));
        s = DustOfferRules.OnBought(s);
        Check("pacing: a purchase resets the declines", s.declines == 0 && DustOfferRules.MayShow(true, false, false, s, t0 + 24 * h));
        Check("pacing: a clock set backwards never locks it", DustOfferRules.MayShow(true, false, false, s, t0 - h));
    }

    // ---------------------------------------------------------------- bonus exactly once

    // A pack's dust, and its dust + the offer's bonus.
    static float D(SupportPurchase.Pack p) { return p.dust; }
    static float T(SupportPurchase.Pack p) { return DustOfferRules.TotalFor(p.dust); }

    static void BonusOnce()
    {
        Clear();
        var pack = SupportPurchase.Large;
        DustOfferBonus.Arm(pack);
        var r = SupportPurchase.Handle(Buy("GPA.offer-1", pack), Ok);
        pack.EndBuy();
        Check("offer purchase: pack dust + 750 bonus in one grant",
              r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, 3750f) && DustOfferBonus.WasPaid("GPA.offer-1"));
        Check("offer purchase: the toast names the bonus", SupportPurchase.LastGrantedMessage == "+3,000 star dust +750 bonus");
        Check("offer purchase: the arm is spent", !DustOfferBonus.ArmedFor(pack));

        SupportPurchase.Handle(Buy("GPA.offer-1", pack), Ok);
        Check("replayed token (same session): no second bonus", Mathf.Approximately(Dust, T(pack)));

        DustOfferBonus.Arm(pack);   // even with a fresh arm
        SupportPurchase.ResetSession();
        r = SupportPurchase.Handle(Buy("GPA.offer-1", pack), Ok);
        Check("replayed token after a relaunch, re-armed: no dust, no bonus, the arm untouched",
              r == SupportPurchase.Result.AlreadyGranted && Mathf.Approximately(Dust, T(pack)) && DustOfferBonus.ArmedFor(pack));
        DustOfferBonus.Disarm();

        // A failed consume retried next launch.
        DustOfferBonus.Arm(SupportPurchase.Small);
        SupportPurchase.Handle(Buy("GPA.offer-2", SupportPurchase.Small), (t, done) => done(false));
        SupportPurchase.ResetSession();
        DustOfferBonus.Arm(SupportPurchase.Small);
        SupportPurchase.Handle(Buy("GPA.offer-2", SupportPurchase.Small), Ok);
        Check("retried consume: 1,000 + 250 once", Mathf.Approximately(Dust, T(pack) + 1250f));
        DustOfferBonus.Disarm();

        // Restore on a new device: the synced IAP ledger came down, the device-local marks did not.
        string ledger = PlayerPrefs.GetString(IapDustLedger.PurchasesKey);
        float before = Dust;
        DustOfferBonus.ResetAll();
        PlayerPrefs.DeleteKey(SupportPurchase.GrantedKey);
        SupportPurchase.ResetSession();
        PlayerPrefs.SetString(IapDustLedger.PurchasesKey, ledger);
        DustOfferBonus.Arm(pack);
        r = SupportPurchase.Handle(Buy("GPA.offer-1", pack), Ok);
        Check("restored purchase on a new device (armed): no dust, no bonus",
              r == SupportPurchase.Result.AlreadyGranted && Mathf.Approximately(Dust, before));
    }

    static void BonusOnlyThroughOffer()
    {
        Clear();
        SupportPurchase.Handle(Buy("GPA.plain", SupportPurchase.Large), Ok);
        Check("a Shop purchase (no offer): no bonus", Mathf.Approximately(Dust, D(SupportPurchase.Large)) && SupportPurchase.LastGrantedMessage == "+3,000 star dust");

        DustOfferBonus.Arm(SupportPurchase.Small);
        SupportPurchase.Handle(Buy("GPA.other-pack", SupportPurchase.Large), Ok);
        Check("armed for another pack: no bonus, the arm stays for its own pack",
              Mathf.Approximately(Dust, 2 * D(SupportPurchase.Large)) && DustOfferBonus.ArmedFor(SupportPurchase.Small));

        SupportPurchase.Small.EndBuy();   // the sheet was cancelled
        SupportPurchase.Handle(Buy("GPA.after-cancel", SupportPurchase.Small), Ok);
        Check("cancelled sheet: the arm ends, a later purchase gets no bonus",
              !DustOfferBonus.ArmedFor(SupportPurchase.Small) && Mathf.Approximately(Dust, 2 * D(SupportPurchase.Large) + D(SupportPurchase.Small)));

        var now = DateTime.UtcNow;
        DustOfferBonus.Now = () => now;
        DustOfferBonus.Arm(SupportPurchase.Small);
        DustOfferBonus.Now = () => now.AddHours(DustOfferBonus.ArmWindowHours + 1);
        SupportPurchase.Handle(Buy("GPA.stale", SupportPurchase.Small), Ok);
        Check("an arm past the window pays nothing", Mathf.Approximately(Dust, 2 * D(SupportPurchase.Large) + 2 * D(SupportPurchase.Small)));
        DustOfferBonus.ResetAll();
    }

    static void Deferred()
    {
        Clear();
        var pack = SupportPurchase.Large;
        DustOfferBonus.Arm(pack);
        var r = SupportPurchase.Handle(Buy("GPA.slow", pack, PlayPurchaseState.Pending), Ok);
        pack.EndBuy();
        Check("Play pending: nothing paid yet, the arm ends with the sheet",
              r == SupportPurchase.Result.Pending && Mathf.Approximately(Dust, 0f) && !DustOfferBonus.ArmedFor(pack));
        SupportPurchase.Handle(Buy("GPA.unrelated", pack), Ok);
        Check("another purchase meanwhile: no bonus", Mathf.Approximately(Dust, D(pack)));
        SupportPurchase.Handle(Buy("GPA.slow", pack), Ok);
        Check("Play pending completes: its promised bonus is paid", Mathf.Approximately(Dust, D(pack) + T(pack)));
        SupportPurchase.ResetSession();
        SupportPurchase.Handle(Buy("GPA.slow", pack), Ok);
        Check("...once", Mathf.Approximately(Dust, D(pack) + T(pack)));

        // App Store Ask to Buy: "pending" carries no transaction.
        DustOfferBonus.Arm(SupportPurchase.Small);
        DustOfferBonus.HoldPending(SupportPurchase.Small.productId);
        SupportPurchase.Small.EndBuy();
        Check("App Store pending: the arm is held past the sheet", DustOfferBonus.ArmedFor(SupportPurchase.Small));
        SupportPurchase.Handle(Buy("2000000999", SupportPurchase.Small), Ok);
        Check("App Store approved later: 1,000 + 250", Mathf.Approximately(Dust, D(pack) + T(pack) + T(SupportPurchase.Small)) && !DustOfferBonus.ArmedFor(SupportPurchase.Small));
    }

    static void AppleOnce()
    {
        Clear();
        AppleStoreRouter.NativeFinish = id => { };
        AppleStoreRouter.Toast = t => { };
        string small = SupportPurchase.Small.productId;
        DustOfferBonus.Arm(SupportPurchase.Small);
        AppleStoreRouter.OnMessage("tx", "7001\t" + small + "\t7001\tpurchased");
        AppleStoreRouter.OnMessage("tx", "7001\t" + small + "\t7001\tpurchased");   // updates + unfinished both deliver it
        Check("iOS: offer purchase pays 1,000 + 250 once", Mathf.Approximately(Dust, 1250f));
        AppleStoreRouter.OnMessage("finished", "7001");
        SupportPurchase.ResetSession();
        AppleStoreRouter.ResetSession();
        AppleStoreRouter.NativeFinish = id => { };
        AppleStoreRouter.Toast = t => { };
        DustOfferBonus.Arm(SupportPurchase.Small);
        AppleStoreRouter.OnMessage("tx", "7001\t" + small + "\t7001\tpurchased");
        Check("iOS: a redelivery after a relaunch (re-armed): no dust, no bonus", Mathf.Approximately(Dust, T(SupportPurchase.Small)));
        DustOfferBonus.Disarm();
    }

    static void SimulateOnce()
    {
        Clear();
        DeveloperUnlocks.TestAvailableOverride = true;
        var pack = SupportPurchase.Large;
        Price(pack, "$9.99", () => { SupportPurchase.Simulate(pack); pack.EndBuy(); });
        var offer = new DustOffer.Offer { shipId = 3, price = 3000, balance = 0, shortfall = 3000, pack = pack, bonus = DustOfferRules.BonusFor(pack.dust) };
        Check("Simulate through the offer: BUY opens the (simulated) sheet", DustOffer.Buy(offer));
        Check("Simulate through the offer: 3,000 + 750", Mathf.Approximately(Dust, 3750f));
        SupportPurchase.Simulate(pack);
        Check("Simulate again without the offer: 3,000, no bonus", Mathf.Approximately(Dust, T(pack) + D(pack)));
        Check("simulated purchases never reach the IAP ledger", IapDustLedger.LifetimeDust == 0);

        // A simulated token is not in the IAP ledger, so a relaunch can re-grant its pack (developer only) -- the
        // bonus's own paid marks still stop a second bonus.
        DustOfferBonus.Arm(pack);
        SupportPurchase.Handle(Buy("simulated-42", pack), Ok);
        Check("simulated token via offer: bonus", Mathf.Approximately(Dust, 2 * T(pack) + D(pack)));
        SupportPurchase.ResetSession();
        PlayerPrefs.DeleteKey(SupportPurchase.GrantedKey);
        DustOfferBonus.Arm(pack);
        SupportPurchase.Handle(Buy("simulated-42", pack), Ok);
        Check("simulated token re-granted after a relaunch: pack only, bonus never twice", Mathf.Approximately(Dust, 2 * T(pack) + 2 * D(pack)));
        DustOfferBonus.Disarm();

        // BUY that the store refuses (a sheet already open): no arm left behind.
        pack.SetPrice(null);
        Check("store unavailable: BUY fails and leaves no arm", !DustOffer.Buy(offer) && !DustOfferBonus.ArmedFor(pack));
        DeveloperUnlocks.TestAvailableOverride = null;
    }

    static void BonusNotPurchasedDust()
    {
        Clear();
        DustOfferBonus.Arm(SupportPurchase.Large);
        SupportPurchase.Handle(Buy("GPA.ledger", SupportPurchase.Large), Ok);
        Check("ledger: the pack's 3,000 only, not the 750 bonus",
              IapDustLedger.LifetimeDust == 3000 && IapDustLedger.SinceResetDust == 3000 && Mathf.Approximately(Dust, 3750f));
        // All 3,750 spent, then a reset: 3,000 back at 100%, the 750 bonus at the earned 60% (450).
        var b = SeasonRefund.Lines(3750, IapDustLedger.SinceResetDust, 60);
        Check("reset: the bonus is refunded as earned dust (3,000 + 450)",
              b.purchasedRefund == 3000 && b.earnedSpent == 750 && b.earnedRefund == 450 && b.Total == 3450);
    }

    // ---------------------------------------------------------------- the seam and the card

    static void OfferFromSeam()
    {
        Clear();
        foreach (var p in SupportPurchase.Packs) p.SetPrice(null);
        DustOffer.NextUpgradePrice = id => id == 5 ? 3200 : (int?)null;
        DustOffer.InRun = () => false;
        PlayerPrefs.DeleteKey(UpgradeOfferStore.EnabledKey);
        DustOffer.Offer o;
        Check("no store prices: no offer", !DustOffer.TryBuild(5, 2600f, out o));
        Price(SupportPurchase.Small, "$3.99");
        Price(SupportPurchase.Large, "$9.99");
        Price(SupportPurchase.Huge, "$19.99");

        Check("seam: no next upgrade -> no offer", !DustOffer.TryBuild(6, 0f, out o));
        Check("seam: affordable -> no offer", !DustOffer.TryBuild(5, 3200f, out o));
        Check("seam: 600 short -> the 1,000 pack", DustOffer.TryBuild(5, 2600f, out o) && o.pack == SupportPurchase.Small
              && o.shortfall == 600 && o.price == 3200 && o.bonus == 250 && o.Total == 1250 && o.Left == 650);
        Check("seam: 1,200 short -> still the 1,000 pack (1,000 + 250 covers it)",
              DustOffer.TryBuild(5, 2000f, out o) && o.pack == SupportPurchase.Small && o.Left == 50);
        Check("seam: 1,300 short -> the 3,000 pack (1,000 + 250 does not cover it)",
              DustOffer.TryBuild(5, 1900f, out o) && o.pack == SupportPurchase.Large);
        DustOffer.NextUpgradePrice = id => 12000;   // what a limit-break step could cost
        Check("seam: 12,000 short -> the 10,000 pack (10,000 + 2,500 covers it)",
              DustOffer.TryBuild(5, 0f, out o) && o.pack == SupportPurchase.Huge && o.Left == 500);
        DustOffer.NextUpgradePrice = id => 13000;
        Check("seam: 13,000 short, the 60,000 pack unpriced -> no pack covers it -> no offer", !DustOffer.TryBuild(5, 0f, out o));
        Check("the 60,000 pack is hidden and never recommended without a price", SupportPurchase.Mega.Hidden && ShopCatalog.PackRow(SupportPurchase.Mega).hidden);
        Price(SupportPurchase.Mega, "$99.99");
        Check("seam: 13,000 short, the 60,000 pack priced -> only it covers (60,000 + 15,000)",
              DustOffer.TryBuild(5, 0f, out o) && o.pack == SupportPurchase.Mega && o.bonus == 15000 && o.Total == 75000 && o.Left == 62000);
        Check("any price: 70,000 short -> the 60,000 pack; 75,001 short -> nothing covers it",
              DustOffer.TryBuildFor(6, 70000, 0f, out o) && o.pack == SupportPurchase.Mega && !DustOffer.TryBuildFor(6, 75001, 0f, out o));
        Check("any price: 12,000 short still the 10,000 pack (smallest that covers), not the 60,000 one",
              DustOffer.TryBuildFor(6, 12000, 0f, out o) && o.pack == SupportPurchase.Huge);
        Check("priced, the 60,000 pack is shown", !SupportPurchase.Mega.Hidden && !ShopCatalog.PackRow(SupportPurchase.Mega).hidden);
        SupportPurchase.Mega.SetPrice(null);
        DustOffer.NextUpgradePrice = id => id == 5 ? 3200 : (int?)null;

        // The dock's GET STAR DUST (DockShopLink): the same pack choice for ANY price the player was short on.
        Check("any price: 600 short on a colour further down -> the 1,000 pack, +250",
              DustOffer.TryBuildFor(6, 3200, 2600f, out o) && o.pack == SupportPurchase.Small && o.shortfall == 600 && o.bonus == 250);
        Check("any price: affordable or nothing covers it -> no pack",
              !DustOffer.TryBuildFor(6, 3200, 3200f, out o) && !DustOffer.TryBuildFor(6, 20000, 0f, out o));
        DustOffer.TryBuildFor(6, 3200, 2600f, out o);
        Check("the highlighted Shop row's line: bonus and what it covers",
              DockShopLink.FocusLine(o) == "+250 BONUS (+25%)  /  COVERS YOUR 600 SHORT");
        Check("no Shop opened from the dock: no row is highlighted", !DockShopLink.HasFocus && !ShopCatalog.PackRow(SupportPurchase.Small).focus);

        Check("the default seam reads the next unbought colour (UpgradeOfferStore.NextSkin)",
              DustOffer.DefaultNextUpgradePrice(PremiumShips.Paragon) == null);

        DustOffer.InRun = () => true;
        Check("in a run: never", DustOffer.TryOffer(5) == null);
        DustOffer.InRun = () => false;
        UpgradeOfferStore.Enabled = false;
        Check("offers switched off in Options: never", DustOffer.TryOffer(5) == null);
        UpgradeOfferStore.Enabled = true;

        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 2600f);
        var card = DustOffer.TryOffer(5);
        Check("short on the next upgrade: the card shows", card != null && DustOfferCard.Current == card);
        if (card != null)
        {
            Check("card: honest numbers", card.NeedText.text == "COSTS 3,200  /  YOU HAVE 2,600  /  600 SHORT"
                  && card.PackText.text == "1,000 STAR DUST" && card.BonusText.text == "+250 BONUS (+25%)"
                  && card.ResultText.text == "YOU GET 1,250  /  650 LEFT AFTER THE UPGRADE");
            var buyLabel = card.BuyButton.GetComponentInChildren<UnityEngine.UI.Text>();
            var noLabel = card.DeclineButton.GetComponentInChildren<UnityEngine.UI.Text>();
            Check("card: the store's own price on BUY, NOT NOW the same size",
                  buyLabel.text == "BUY  $3.99" && noLabel.text == "NOT NOW"
                  && ((RectTransform)card.BuyButton.transform).sizeDelta == ((RectTransform)card.DeclineButton.transform).sizeDelta);
            Check("card: the upgrade's shadow in a berth (inked)", card.Shadow != null && card.Shadow.ShipIndex == 5
                  && card.Shadow.IsShadow && card.Shadow.Berth != null);
            card.Decline();
        }
        Check("declined: counted, the card is gone", DustOffer.Load().declines == 1 && DustOfferCard.Current == null);
        Check("paced: not again right away", DustOffer.TryOffer(5) == null);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 0f);
    }

    // ---------------------------------------------------------------- the dock's GET STAR DUST

    static void DockTap()
    {
        Clear();
        DockShopLink.ResetForTests();
        DustOffer.InRun = () => false;
        PlayerPrefs.DeleteKey(UpgradeOfferStore.EnabledKey);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);

        // the decision, every branch
        var R = DockShopLink.Route.Card;
        Check("route: prices + a covering pack -> the card",
              DockShopLink.Choose(false, true, true, true) == R);
        Check("route: prices, no single pack covers -> the Shop (today's fallback)",
              DockShopLink.Choose(false, true, false, true) == DockShopLink.Route.Shop);
        Check("route: offers off (a run, developer mode) -> the Shop, even when a pack covers",
              DockShopLink.Choose(false, true, true, false) == DockShopLink.Route.Shop);
        Check("route: no store prices -> STORE UNAVAILABLE (whatever else)",
              DockShopLink.Choose(false, false, false, true) == DockShopLink.Route.Unavailable &&
              DockShopLink.Choose(false, false, false, false) == DockShopLink.Route.Unavailable);
        Check("route: a card already up -> nothing (never two cards)",
              DockShopLink.Choose(true, true, true, true) == DockShopLink.Route.None &&
              DockShopLink.Choose(true, false, false, true) == DockShopLink.Route.None);

        var t = new DockShopLink.Target { shipId = 5, price = 3200, what = "JADE PHANTOM  +1 HEART", upgrade = "+1 HEART", shadowSkin = 1, badge = "+1 HEART" };
        int returns = 0;
        // no prices: nothing opens, the caller says STORE UNAVAILABLE
        Check("tap, no prices: STORE UNAVAILABLE, no card, nothing armed",
              DockShopLink.Tap(t, 2600f, () => returns++) == DockShopLink.Route.Unavailable && DustOfferCard.Current == null &&
              !DockShopLink.CardOpen && !ShopPanel.IsOpen && DockShopLink.UnavailableText == "STORE UNAVAILABLE");

        int sheets = 0; bool armedAtSheet = false;
        foreach (var p in SupportPurchase.Packs) Price(p, "$1.00");
        Price(SupportPurchase.Small, "$3.99", () => { sheets++; armedAtSheet = DustOfferBonus.ArmedFor(SupportPurchase.Small); });
        PlayerPrefs.SetString(DustOffer.LastShownKey, "0");
        var route = DockShopLink.Tap(t, 2600f, () => returns++);
        var card = DustOfferCard.Current;
        Check("tap: the card opens (not the Shop) for the smallest covering pack", route == DockShopLink.Route.Card && card != null &&
              !ShopPanel.IsOpen && DockShopLink.CardOpen && card.Offer.requested && card.Offer.pack == SupportPurchase.Small);
        if (card == null) return;
        Check("tap card copy: what was tapped, pack + bonus apart, ENOUGH FOR it, the store's price on BUY, NOT NOW as big",
              card.NeedText.text == "COSTS 3,200  /  YOU HAVE 2,600  /  600 SHORT" && card.PackText.text == "1,000 STAR DUST" &&
              card.BonusText.text == "+250 BONUS (+25%)" &&
              card.ResultText.text == "YOU GET 1,250  /  ENOUGH FOR +1 HEART" &&
              card.BuyButton.GetComponentInChildren<UnityEngine.UI.Text>().text == "BUY  $3.99" &&
              card.DeclineButton.GetComponentInChildren<UnityEngine.UI.Text>().text == "NOT NOW" &&
              ((RectTransform)card.BuyButton.transform).sizeDelta == ((RectTransform)card.DeclineButton.transform).sizeDelta &&
              card.Shadow != null && card.Shadow.ShipIndex == 5);
        Check("tap card: no pacing written", PlayerPrefs.GetString(DustOffer.LastShownKey) == "0" && DustOffer.Load().declines == 0);
        DustOffer.NextUpgradePrice = id => id == 5 ? 3200 : (int?)null;
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 2600f);
        Check("the paced offer (due now) does not stack on the tap card", DustOffer.TryOffer(5) == null && DustOfferCard.Current == card);
        Check("a second tap while it is up opens nothing", DockShopLink.Tap(t, 2600f, () => returns++) == DockShopLink.Route.None && DustOfferCard.Current == card);
        card.Buy();
        Check("tap card BUY: the bonus armed before the sheet, the sheet opened once, the card closed, waiting for the dust",
              sheets == 1 && armedAtSheet && DustOfferBonus.ArmedFor(SupportPurchase.Small) && DustOfferCard.Current == null &&
              DockShopLink.AwaitingDust && DustOffer.Load().declines == 0 && PlayerPrefs.GetString(DustOffer.LastShownKey) == "0");
        SupportPurchase.Handle(Buy("GPA.tap-1", SupportPurchase.Small), Ok);
        SupportPurchase.Small.EndBuy();
        Check("the dust lands: 1,000 + 250 once, back to the dock (returned once), the link done",
              Mathf.Approximately(Dust, 2600f + 1250f) && DustOfferBonus.WasPaid("GPA.tap-1") && returns == 1 && !DockShopLink.AwaitingDust);
        SupportPurchase.Handle(Buy("GPA.tap-2", SupportPurchase.Small), Ok);
        Check("a later pack bought elsewhere: no bonus, no second return", returns == 1 && !DustOfferBonus.WasPaid("GPA.tap-2"));

        // the paced card up: a tap does nothing
        PlayerPrefs.SetString(DustOffer.LastShownKey, "0");
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 2600f);
        var paced = DustOffer.TryOffer(5);
        Check("the paced card up: GET STAR DUST opens nothing on top of it",
              paced != null && DockShopLink.Tap(t, 2600f, () => returns++) == DockShopLink.Route.None && DustOfferCard.Current == paced && !paced.Offer.requested);
        if (paced != null) paced.Decline();

        // NOT NOW on the tap card: not a decline, nothing armed, no return
        int declines = DustOffer.Load().declines;
        DockShopLink.Tap(t, 2600f, () => returns++);
        card = DustOfferCard.Current;
        bool shown = card != null;   // (the card is destroyed on close: test it before)
        if (shown) card.Decline();
        Check("tap card NOT NOW: closed (shown " + shown + ", current " + (DustOfferCard.Current != null) + ", open " + DockShopLink.CardOpen + ")",
              shown && DustOfferCard.Current == null && !DockShopLink.CardOpen);
        Check("tap card NOT NOW: not counted as a decline (" + declines + " -> " + DustOffer.Load().declines + ")", DustOffer.Load().declines == declines);
        Check("tap card NOT NOW: nothing armed, no return (armed " + DustOfferBonus.ArmedFor(SupportPurchase.Small) + ", returns " + returns + ")",
              !DustOfferBonus.ArmedFor(SupportPurchase.Small) && returns == 1);

        // only the 60,000 pack covers it
        var big = new DockShopLink.Target { shipId = 5, price = 70000, what = "JADE PHANTOM", shadowSkin = 0, badge = "" };
        Check("tap: 70,000 short -> the 60,000 pack's card (60,000 + 15,000)",
              DockShopLink.Tap(big, 0f, () => returns++) == DockShopLink.Route.Card && DustOfferCard.Current != null &&
              DustOfferCard.Current.Offer.pack == SupportPurchase.Mega && DustOfferCard.Current.Offer.bonus == 15000 &&
              DustOfferCard.Current.PackText.text == "60,000 STAR DUST" && DustOfferCard.Current.BonusText.text == "+15,000 BONUS (+25%)" &&
              DustOfferCard.Current.ResultText.text == "YOU GET 75,000  /  ENOUGH FOR JADE PHANTOM");
        if (DustOfferCard.Current != null) DustOfferCard.Current.Decline();

        // in a run / developer mode: never the card (the Shop path, checked with the dock in ShopScreenTest)
        DustOffer.InRun = () => true;
        Check("offers off in a run", !DockShopLink.OffersAllowed);
        DustOffer.InRun = () => false;
        DeveloperUnlocks.TestAvailableOverride = true;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        Check("offers off in developer mode", !DockShopLink.OffersAllowed);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        DeveloperUnlocks.TestAvailableOverride = null;
        Check("offers on otherwise", DockShopLink.OffersAllowed);

        DockShopLink.ResetForTests();
        foreach (var p in SupportPurchase.Packs) p.SetPrice(null);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 0f);
    }

    // ---------------------------------------------------------------- refund policy

    static void RefundLines()
    {
        Check("policy constants: later resets (Season 3) 65% earned / 100% purchased; Season 2's flat 65% unchanged",
              SeasonConfig.EarnedRefundPercent == 65 && SeasonRefund.PurchasedPercent == 100 && SeasonConfig.RefundPercent == 65);
        var b = SeasonRefund.Lines(10000, 2500, 60);
        Check("10,000 spent, 2,500 bought: 2,500 x 100% + 7,500 x 60% = 7,000",
              b.purchasedSpent == 2500 && b.purchasedRefund == 2500 && b.earnedSpent == 7500 && b.earnedRefund == 4500 && b.Total == 7000);
        b = SeasonRefund.Lines(1000, 2500, 60);
        Check("bought more than spent: purchased capped at the spend, nothing earned",
              b.purchasedRefund == 1000 && b.earnedSpent == 0 && b.Total == 1000);
        b = SeasonRefund.Lines(333, 0, 60);
        Check("earned rounded down (333 x 60% = 199)", b.earnedRefund == 199 && b.Total == 199);
        b = SeasonRefund.Lines(0, 2500, 60);
        Check("nothing spent: nothing refunded", b.Total == 0 && b.purchasedSpent == 0);
        Check("Compute == the breakdown's total", SeasonRefund.Compute(10000, 2500, 60) == 7000 && SeasonRefund.Compute(1000, -1, 60) == 600);
        Check("lines add up for every split", AllAddUp());

        // A real save: premium ships are kept and not in the spend.
        var s = new ProgressSnapshot { boughtShips = new[] { ShipId.Starter, PremiumShips.Paragon }, ownedSkins = new int[0] };
        Check("premium ship bought with money: not refunded (no spend)", Season2Migration.SpentOf(s).Total == 0 && SeasonRefund.For(s).Total == 0);
        s = new ProgressSnapshot
        {
            boughtShips = new[] { ShipId.Starter, 3 }, ownedSkins = new int[0],
            iapDustPurchases = new[] { IapDustLedger.Entry(IapDustLedger.IdOf("GPA.r"), 850, SeasonConfig.CurrentSeason) },
            iapResetSeason = SeasonConfig.CurrentSeason,
        };
        long spent = Season2Migration.SpentOf(s).Total;
        b = SeasonRefund.For(s);
        Check("For(save): spend from the save, purchased from its since-reset ledger, the earned rate on the rest",
              spent > 850 && b.spent == spent && b.purchasedRefund == 850 && b.earnedRefund == (spent - 850) * SeasonConfig.EarnedRefundPercent / 100);
        var stocked = new ProgressSnapshot { boughtShips = new[] { ShipId.Starter, PremiumShips.Paragon, 3 }, spawnShip = PremiumShips.Paragon };
        Season2Migration.ResetToStock(stocked);
        Check("reset keeps the premium ship (and keeps it flown)",
              Array.IndexOf(stocked.boughtShips, PremiumShips.Paragon) >= 0 && Array.IndexOf(stocked.boughtShips, 3) < 0
              && stocked.spawnShip == PremiumShips.Paragon);
    }

    static bool AllAddUp()
    {
        var rng = new System.Random(7);
        for (int i = 0; i < 500; i++)
        {
            long spent = rng.Next(0, 2000000), iap = rng.Next(-10, 2000000);
            var b = SeasonRefund.Lines(spent, iap, 60);
            if (b.purchasedSpent + b.earnedSpent != Math.Max(0, spent)) return false;
            if (b.purchasedRefund != b.purchasedSpent || b.earnedRefund != b.earnedSpent * 60 / 100) return false;
            if (b.Total > Math.Max(0, spent) || b.purchasedSpent > Math.Max(0, iap)) return false;
        }
        return true;
    }

    static void RefundPopup()
    {
        Clear();
        var b = SeasonRefund.Lines(10000, 2500, 60);
        Check("lines read: purchased / earned / total",
              SeasonConfig.PurchasedLine(b) == "PURCHASED STAR DUST  2,500 x 100%  +2,500"
              && SeasonConfig.EarnedLine(b) == "EARNED STAR DUST SPENT  7,500 x 60%  +4,500"
              && SeasonConfig.TotalLine(b) == "TOTAL  +7,000 STAR DUST");
        bool pendingBefore = Season2Migration.PopupPending;
        var popup = Season2Popup.ShowBreakdown(b);
        Check("reset popup: line by line", popup != null && popup.IsBreakdown && popup.Showing
              && popup.PurchasedText.text == SeasonConfig.PurchasedLine(b) && popup.EarnedText.text == SeasonConfig.EarnedLine(b)
              && popup.TotalText.text == SeasonConfig.TotalLine(b) && popup.Amount == 7000
              && popup.MessageText.text == SeasonConfig.BreakdownMessage && popup.transform.Find("Panel/Heading").GetComponent<UnityEngine.UI.Text>().text == SeasonConfig.BreakdownTitle && popup.NoteText.text.Contains("KEPT"));
        popup.Tick();
        Check("reset popup: the total is not overwritten by the Season 2 amount", popup.TotalText.text == SeasonConfig.TotalLine(b));
        popup.Close(false);
        Check("reset popup (preview): saves nothing", Season2Migration.PopupPending == pendingBefore);
        var s2 = Season2Popup.Show(12345);
        Check("Season 2 popup unchanged: one line", !s2.IsBreakdown && s2.PurchasedText == null
              && s2.RefundText.text == "+12,345 STAR DUST REFUNDED");
        s2.Close(false);
    }
}
