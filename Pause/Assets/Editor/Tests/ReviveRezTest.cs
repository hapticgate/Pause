using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// REVIVE and the REZ (docs/revive-rez.md):
//   1  rules: the ad revive is loop 1 only and once a run, a Rez is offered when held or buyable, never in the tutorial / practice
//   2  the inventory (RezStore): one entry per purchase, spent counter, held = bought - used, normalise / union
//   3  the purchase (RezPurchase): granted once per token, consume retried, never paid twice, the store sheet guard
//   4  the App Store path (AppleStoreRouter): consumable, finished after the grant, redelivery pays nothing, price + buy wiring
//   5  the cloud save: purchases by union, spent by max, capture / apply / parse, untouched by a season reset
//   6  the boards: the paid-Rez bit routes a run to the Power-Ups board only, an ad revive changes nothing; tag, labels, rules
//   7  the offer (ReviveOffer + ReviveOfferCard): loop gating, the frozen world, a Rez spent, a purchase that revives, the ad,
//      END RUN replays the held hit, hearts / invulnerability / press-to-resume after the revive
//   8  the Shop row
// Layout on every device (the Flip 7 cover 948x1048 included) is ResponsiveLayoutTest.PopupCaps (game-revive-loop1 / loop2) and
// the ScreenFit sweep; the ad flow itself is AdsTest.ReviveAd.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod ReviveRezTest.Run
public static class ReviveRezTest
{
    static int failures;

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[REVIVE] PASS  " : "[REVIVE] FAIL  ") + what);
        if (!ok) failures++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static void Clear()
    {
        foreach (string k in RezStore.AllKeys) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.DeleteKey(AppleStoreLedger.Key);
        RezPurchase.ResetSession();
        AppleStoreRouter.ResetSession();
        RunLoop.Reset();
        ReviveRun.BeginRun();
        ReviveOffer.ResetCountersForTests();
    }

    static PlayPurchase P(string token, PlayPurchaseState state = PlayPurchaseState.Purchased, string product = null)
    {
        return new PlayPurchase { productId = product ?? RezPurchase.ProductId, token = token, state = state };
    }

    public static int Execute()
    {
        failures = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Rules();
            Inventory();
            Purchase();
            Apple();
            Cloud();
            Tags();
            Routing();
            Offer();
            EndRunKills();
            Cards();
            AdOpening();
            Perk();
            AdLoadsUnderCard();
            NothingUsable();
            ShopRow();
        }
        finally
        {
            Clear();
            AppleStoreRouter.ResetSession();
            ReviveOffer.ResetCountersForTests();
            AdManager.Reset();
            RunLoop.Reset();
        }
        Debug.Log("[REVIVE] failures: " + failures);
        return failures;
    }

    // ---- 1 rules ----
    static void Rules()
    {
        Check("ad: loop 1, none used, ads on", ReviveRules.AdOffered(0, 0, true));
        Check("ad: loop 2 and later never", !ReviveRules.AdOffered(1, 0, true) && !ReviveRules.AdOffered(2, 0, true) && !ReviveRules.AdOffered(7, 0, true));
        Check("ad: once a run", !ReviveRules.AdOffered(0, 1, true) && ReviveRules.MaxAdRevivesPerRun == 1);
        Check("ad: ads off -> none", !ReviveRules.AdOffered(0, 0, false));
        Check("loop 1 is RunLoop.Index 0", ReviveRules.InFirstLoop(0) && !ReviveRules.InFirstLoop(1));
        Check("rez: held or buyable", ReviveRules.RezOffered(1, false) && ReviveRules.RezOffered(0, true) && !ReviveRules.RezOffered(0, false));
        Check("eligible: a real scoring run, alive", ReviveRules.RunEligible(true, false, true, false));
        Check("eligible: not the tutorial, not practice, not once dead",
              !ReviveRules.RunEligible(true, true, true, false) && !ReviveRules.RunEligible(false, false, true, false) &&
              !ReviveRules.RunEligible(true, false, false, false) && !ReviveRules.RunEligible(true, false, true, true));
        Check("offer: needs an eligible run and at least one way", ReviveRules.ShouldOffer(true, true, false) && ReviveRules.ShouldOffer(true, false, true) &&
              !ReviveRules.ShouldOffer(true, false, false) && !ReviveRules.ShouldOffer(false, true, true));
        Check("boards: a paid revive adds the Rez bit, an ad revive nothing",
              ReviveRules.PowerBits(0, true) == LeaderboardRunTag.PowerRevive && ReviveRules.PowerBits(0, false) == 0 &&
              ReviveRules.PowerBits(LeaderboardRunTag.PowerDust, true) == (LeaderboardRunTag.PowerDust | LeaderboardRunTag.PowerRevive));
        Check("invulnerability is the post-hit 2 s window", Mathf.Approximately(ReviveRules.InvulnerableSeconds, 2f));
        Check("prompt: loop 1 names the ad, later loops only the Rez, and never a Rez that is not on the card",
              ReviveRules.Prompt(true).Contains("AD") && !ReviveRules.Prompt(false).Contains("AD") && ReviveRules.Prompt(false).Contains("REZ") &&
              !ReviveRules.Prompt(true, false).Contains("REZ") && ReviveRules.Prompt(true, false).Contains("AD"));
        Clear();
        ReviveRun.Record(ReviveKind.Ad);
        Check("run: an ad revive is counted, never paid", ReviveRun.AdRevives == 1 && ReviveRun.Revived && !ReviveRun.PaidRevive);
        ReviveRun.Record(ReviveKind.Rez);
        Check("run: a Rez revive makes the run paid", ReviveRun.RezRevives == 1 && ReviveRun.PaidRevive);
        ReviveRun.BeginRun();
        Check("run: a new run starts clean", !ReviveRun.Revived && !ReviveRun.PaidRevive);
    }

    // ---- 2 the inventory ----
    static void Inventory()
    {
        Clear();
        Check("empty: none held, nothing to spend", RezStore.Held == 0 && RezStore.Bought == 0 && !RezStore.TryConsume());
        Check("a purchase adds one, once", RezStore.Record("tok-a") && RezStore.Held == 1 && !RezStore.Record("tok-a") && RezStore.Held == 1);
        Check("an empty token adds nothing", !RezStore.Record("") && RezStore.Held == 1);
        Check("a granted token is remembered", RezStore.WasGranted("tok-a") && !RezStore.WasGranted("tok-b"));
        RezStore.Record("tok-b");
        int changed = 0;
        System.Action h = () => changed++;
        RezStore.Changed += h;
        Check("two held", RezStore.Held == 2 && RezStore.Bought == 2);
        Check("a spend takes one, saves and raises Changed", RezStore.TryConsume() && RezStore.Held == 1 && RezStore.Used == 1 && changed == 1);
        Check("the last one", RezStore.TryConsume() && RezStore.Held == 0 && RezStore.Used == 2);
        Check("none left: no spend, the counter stays", !RezStore.TryConsume() && RezStore.Used == 2 && RezStore.Held == 0 && changed == 2);
        RezStore.Changed -= h;
        RezStore.Record("tok-c");
        Check("a purchase after the spends adds again", RezStore.Held == 1);

        string a = IapDustLedger.IdOf("a"), b = IapDustLedger.IdOf("b");
        var n = RezStore.Normalize(new[] { b, a, a.ToUpperInvariant(), "junk", null, "abc", "" });
        Check("normalise: ids only, lower case, one each, sorted", n.Length == 2 && string.CompareOrdinal(n[0], n[1]) < 0);
        Check("union: both sides, a shared purchase once", RezStore.Union(new[] { a }, new[] { a, b }).Length == 2 && RezStore.Union(null, new[] { a }).Length == 1);
        Check("held of a set: purchases minus spent, never below 0", RezStore.HeldOf(new[] { a, b }, 1) == 1 && RezStore.HeldOf(new[] { a, b }, 5) == 0 && RezStore.HeldOf(new[] { a, b }, -3) == 2);
        Check("labels", RezStore.HeldLabel(0) == "NONE" && RezStore.HeldLabel(3) == "x3");
        Clear();
        Check("a Rez is not star dust: it never touches the dust ledger", IapDustLedger.Load().Length == 0);
    }

    // ---- 3 the purchase ----
    static void Purchase()
    {
        Clear();
        var consumed = new List<string>();
        System.Action<bool> doneLast = null;
        System.Action<string, System.Action<bool>> consume = (t, d) => { consumed.Add(t); doneLast = d; };
        int grantedHeld = -1;
        System.Action<int> onGranted = x => grantedHeld = x;
        RezPurchase.Granted += onGranted;
        try
        {
            Check("id: me.hapticgate.pause.rez, $2.99", RezPurchase.ProductId == "me.hapticgate.pause.rez" && RezPurchase.DisplayPrice == "$2.99");
            Check("another product is ignored", RezPurchase.Handle(P("t0", PlayPurchaseState.Purchased, "remove_ads"), consume) == RezPurchase.Result.Ignored && RezStore.Held == 0);
            Check("no token is ignored", RezPurchase.Handle(P(""), consume) == RezPurchase.Result.Ignored);
            Check("pending grants nothing", RezPurchase.Handle(P("t1", PlayPurchaseState.Pending), consume) == RezPurchase.Result.Pending && RezStore.Held == 0 && consumed.Count == 0);
            Check("purchased: granted, saved, consumed once, the event carries the count",
                  RezPurchase.Handle(P("t1"), consume) == RezPurchase.Result.Granted && RezStore.Held == 1 && consumed.Count == 1 && grantedHeld == 1);
            Check("the same delivery again (the launch query + the live callback) pays nothing and shares the consume",
                  RezPurchase.Handle(P("t1"), consume) == RezPurchase.Result.AlreadyGranted && RezStore.Held == 1 && consumed.Count == 1);
            doneLast(false);
            Check("a failed consume is retried by the next delivery, and still pays nothing more",
                  RezPurchase.Handle(P("t1"), consume) == RezPurchase.Result.AlreadyGranted && RezStore.Held == 1 && consumed.Count == 2);
            doneLast(true);
            Check("after a good consume a stale owned list neither pays nor consumes again",
                  RezPurchase.Handle(P("t1"), consume) == RezPurchase.Result.AlreadyGranted && RezStore.Held == 1 && consumed.Count == 2);
            Check("a new purchase is a new Rez", RezPurchase.Handle(P("t2"), consume) == RezPurchase.Result.Granted && RezStore.Held == 2 && grantedHeld == 2);
            RezPurchase.ResetSession();
            Check("a relaunch: the inventory remembers every purchase, nothing is paid twice",
                  RezPurchase.Handle(P("t1"), consume) == RezPurchase.Result.AlreadyGranted && RezStore.Held == 2);
        }
        finally { RezPurchase.Granted -= onGranted; }

        RezPurchase.ResetSession();
        int launches = 0, changes = 0;
        System.Action ch = () => changes++;
        RezPurchase.Changed += ch;
        Check("no store: not available, a tap does nothing", !RezPurchase.Available && !RezPurchase.RequestBuy());
        RezPurchase.SetPrice("$2.99");
        Check("a price without a flow is not available", !RezPurchase.Available);
        RezPurchase.LaunchFlow = () => launches++;
        Check("priced and connected: available", RezPurchase.Available && RezPurchase.Price == "$2.99");
        Check("a buy tap opens the sheet once", RezPurchase.RequestBuy() && RezPurchase.Buying && launches == 1 && !RezPurchase.RequestBuy() && launches == 1);
        Check("one purchase flow at a time (the Shop guard sees it)", ShopCatalog.AnyBuying);
        RezPurchase.EndBuy();
        Check("the sheet closing frees the button", !RezPurchase.Buying && !ShopCatalog.AnyBuying && changes >= 3);
        RezPurchase.Changed -= ch;
        RezPurchase.ResetSession();
    }

    // ---- 4 the App Store ----
    static void Apple()
    {
        Clear();
        var finished = new List<string>();
        var toasts = new List<string>();
        AppleStoreRouter.NativeFinish = id => finished.Add(id);
        AppleStoreRouter.Toast = t => toasts.Add(t);
        var tx = new AppleTransaction { transactionId = "rz1", productId = RezPurchase.ProductId, originalId = "rz1", state = AppleTxState.Purchased };
        Check("apple: a Rez transaction is granted, announced and asked to finish",
              AppleStoreRouter.Deliver(tx, true) == AppleStoreRouter.Delivery.Granted && RezStore.Held == 1 && finished.Contains("rz1") && toasts.Contains(RezPurchase.GrantedMessage));
        AppleStoreRouter.OnFinished("rz1");
        Check("apple: finished transactions are remembered", AppleStoreLedger.WasFinished("rz1"));
        Check("apple: a redelivery pays nothing", AppleStoreRouter.Deliver(tx, true) == AppleStoreRouter.Delivery.AlreadyGranted && RezStore.Held == 1);
        PlayerPrefs.DeleteKey(AppleStoreLedger.Key);
        Check("apple: even with the finished list gone the inventory remembers", AppleStoreRouter.Deliver(tx, true) == AppleStoreRouter.Delivery.AlreadyGranted && RezStore.Held == 1);
        var refunded = new AppleTransaction { transactionId = "rz2", productId = RezPurchase.ProductId, originalId = "rz2", state = AppleTxState.Revoked };
        Check("apple: a refunded one grants nothing", AppleStoreRouter.Deliver(refunded, true) == AppleStoreRouter.Delivery.Revoked && RezStore.Held == 1);
        var asked = new AppleTransaction { transactionId = "rz3", productId = RezPurchase.ProductId, originalId = "rz3", state = AppleTxState.Pending };
        Check("apple: Ask to Buy waits", AppleStoreRouter.Deliver(asked, true) == AppleStoreRouter.Delivery.Pending && RezStore.Held == 1);

        string bought = null;
        AppleStoreRouter.NativeBuy = id => bought = id;
        AppleStoreRouter.Attach();
        AppleStoreRouter.OnMessage("products", RezPurchase.ProductId + "\t$2.99");
        Check("apple: the price arrives with the products", RezPurchase.Price == "$2.99" && RezPurchase.Available);
        Check("apple: a buy opens the StoreKit sheet for the Rez", RezPurchase.RequestBuy() && bought == RezPurchase.ProductId && RezPurchase.Buying);
        AppleStoreRouter.OnMessage("cancelled", RezPurchase.ProductId);
        Check("apple: a cancelled sheet frees the button", !RezPurchase.Buying);
        AppleStoreRouter.Detach();
        Check("apple: no store -> unavailable again", !RezPurchase.Available && RezPurchase.Price == null);
        Check("apple: the table lists it as a consumable", AppleProducts.Ids().Contains(RezPurchase.ProductId));
        AppleStoreRouter.ResetSession();
        RezPurchase.ResetSession();
    }

    // ---- 5 the cloud save ----
    static void Cloud()
    {
        Clear();
        string a = IapDustLedger.IdOf("a"), b = IapDustLedger.IdOf("b");
        var local = new ProgressSnapshot { savedAtUtc = 10, rezPurchases = new[] { a }, rezUsed = 0 };
        var cloud = new ProgressSnapshot { savedAtUtc = 20, rezPurchases = new[] { b }, rezUsed = 1 };
        var m = ProgressMerge.Merge(local, cloud);
        Check("merge: a Rez bought on either device stays, a spent one stays spent",
              m.rezPurchases.Length == 2 && m.rezUsed == 1 && RezStore.HeldOf(m.rezPurchases, m.rezUsed) == 1);
        var m2 = ProgressMerge.Merge(cloud, local);
        Check("merge: commutative", m2.rezPurchases.Length == 2 && m2.rezUsed == 1);
        var m3 = ProgressMerge.Merge(m, m);
        Check("merge: idempotent", m3.rezPurchases.Length == 2 && m3.rezUsed == 1);
        var old = new ProgressSnapshot { savedAtUtc = 30, rezPurchases = null };
        var m4 = ProgressMerge.Merge(old, local);
        Check("merge: an older blob without the field loses nothing", m4.rezPurchases.Length == 1);

        RezStore.Record("x"); RezStore.Record("y");
        PlayerPrefs.SetInt(RezStore.UsedKey, 1);
        var snap = ProgressSnapshot.Capture(5);
        Check("capture: the inventory is in the snapshot", snap.rezPurchases.Length == 2 && snap.rezUsed == 1);
        ProgressSnapshot parsed;
        Check("parse: the JSON round-trips", ProgressSnapshot.TryParse(snap.ToJson(), out parsed) == ProgressSnapshot.ParseResult.Ok &&
              parsed.rezPurchases.Length == 2 && parsed.rezUsed == 1);
        Clear();
        Check("apply: a new device starts with none", RezStore.Held == 0);
        parsed.Apply();
        Check("apply: held = bought - spent", RezStore.Held == 1 && RezStore.Bought == 2 && RezStore.Used == 1);
        var reset = Season2Migration.Clone(snap);
        Season2Migration.ResetToStock(reset);
        Check("a season reset never takes a Rez (real money)", reset.rezPurchases.Length == 2 && reset.rezUsed == 1);
        Clear();
    }

    // ---- 6 the boards ----
    static int BitsOfTracker(bool paid, bool ad)
    {
        var go = new GameObject("~rez-tracker");
        try
        {
            buttonClicks.playerDied = false;
            ReviveRun.BeginRun();
            if (ad) ReviveRun.Record(ReviveKind.Ad);
            if (paid) ReviveRun.Record(ReviveKind.Rez);
            var t = go.AddComponent<LeaderboardRunTracker>();
            StarDustLedger.BeginRun(true);
            const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            typeof(LeaderboardRunTracker).GetMethod("Start", f).Invoke(t, null);
            typeof(LeaderboardRunTracker).GetMethod("Sample", f).Invoke(t, null);
            return t.Stats().powerUps;
        }
        finally { Object.DestroyImmediate(go); }
    }

    static void Tags()
    {
        Check("bits: the Rez is 8 and PowerAll covers it", LeaderboardRunTag.PowerRevive == 8 && LeaderboardRunTag.PowerAll == 63);
        string tag = LeaderboardRunTag.Encode(7, 4, 0, 3, 0, 500, 3, LeaderboardRunTag.PowerRevive);
        int ship, hearts, end, pauses, skin, worlds, powerUps; long dust;
        Check("tag: u8 for a paid revive, no r (its score is the board value)", tag == "s7h4e0p3d500w3u8" && !LeaderboardRunTag.HasRunScore(tag));
        Check("tag: round trip", LeaderboardRunTag.TryParse(tag, out ship, out hearts, out end, out pauses, out skin, out dust, out worlds, out powerUps) && powerUps == 8 && dust == 500 && worlds == 3);
        string all = LeaderboardRunTag.Encode(PremiumShips.Paragon, ShipLives.MostLimitBroken, ShipLives.MostLimitBroken, LeaderboardRunTag.MostPauses, 1,
                                              LeaderboardRunTag.MostDust, LeaderboardRunTag.MostWorlds, LeaderboardRunTag.PowerAll);
        Check("tag: every booster and the Rez at the worst-case values stays inside Play Games' limit", all.Length <= LeaderboardRunTag.MaxLength && all.Contains("u15"));
        Check("labels: REZ alone, mixed, and the short forms",
              LeaderboardRunTag.PowerUpLabel(8) == "REZ" && LeaderboardRunTag.PowerUpLabel(9) == "DUST x2 + REZ" &&
              LeaderboardRunTag.PowerUpShort(8) == "REZ" && LeaderboardRunTag.PowerUpShort(9) == "REZ +1" &&
              LeaderboardRunTag.PowerUpShort(7) == "ALL 3" && LeaderboardRunTag.PowerUpShort(15) == "REZ +3" && LeaderboardRunTag.PowerUpShort(3) == "BOTH");
        var icons = LeaderboardRunTag.PowerUpIcons(LeaderboardRunTag.PowerRevive | LeaderboardRunTag.PowerDust);
        Check("icons: HUD order, the Rez last", icons.Length == 2 && icons[0] == "booster_dust_x2" && icons[1] == LeaderboardRunTag.RezIconName);

        var power = new SharedRun { ship = 7, hearts = 4, endHearts = 0, pauses = 2, skin = 0, powerUps = 8 };
        Check("rules (C# mirror): the Power-Ups table takes 8, 16 and 63, not 0 or 64; Main takes only 0",
              SharedBoardLimits.ValidDetails(power, SharedTable.Power) && !SharedBoardLimits.ValidDetails(WithBits(power, 64), SharedTable.Power) &&
              SharedBoardLimits.ValidDetails(WithBits(power, 16), SharedTable.Power) && SharedBoardLimits.ValidDetails(WithBits(power, 63), SharedTable.Power) && !SharedBoardLimits.ValidDetails(WithBits(power, 0), SharedTable.Power) &&
              !SharedBoardLimits.ValidDetails(power, SharedTable.Main) && SharedBoardLimits.ValidDetails(WithBits(power, 0), SharedTable.Main));
        string rules = System.IO.File.ReadAllText("../firebase/firestore.rules");
        Check("firestore.rules takes 1..63 on the power table", rules.Contains("ofInt(r.powerUps, 1, 63)") && !rules.Contains("ofInt(r.powerUps, 1, 15)"));
    }

    static SharedRun WithBits(SharedRun r, int bits) { r.powerUps = bits; return r; }

    static float now;
    static void Routing()
    {
        Clear();
        PlayerPrefs.DeleteKey(LeaderboardService.PendingKey);
        PlayerPrefs.DeleteKey(LeaderboardService.SubmittedKey);
        PlayerPrefs.DeleteKey(LeaderboardService.NormalBestKey);
        PlayerPrefs.DeleteKey(LeaderboardService.BoostedBestKey);
        PlayerPrefs.DeleteKey(LeaderboardService.BoundPlayerKey);
        PlayerPrefs.DeleteKey(RunScore.BestScoreKey);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        foreach (string k in Boosters.AllKeys) PlayerPrefs.DeleteKey(k);
        Boosters.Reload(); Boosters.ResetRun(); HazardClear.BeginRun();

        var table = new List<LeaderboardBoard>(LeaderboardTest.LiveTable());
        table.Add(new LeaderboardBoard(LeaderboardBoards.BoostedRuns, "CgkTestBoosted", AchievementIds.IosPrefix + "boosted_runs", "Boosted", "d", LeaderboardSort.HigherIsBetter,
                                       LeaderboardBoards.FormatScore, r => r.score, 1, true));
        LeaderboardBoards.OverrideForTests(table.ToArray());
        try
        {
            var fake = new FakeLeaderboards();
            now = 0f;
            var service = new LeaderboardService(fake, () => now) { Ios = false, PlayerId = () => null };
            LeaderboardService.Instance = service;
            long v;

            // a run that used a paid Rez: the Power-Ups board only
            var paid = Stats(900, ReviveRules.PowerBits(0, true));
            Check("paid revive: the Power-Ups board takes it, the normal boards get nothing",
                  service.SubmitRun(paid) == 1 && service.HasPending(LeaderboardBoards.BoostedRuns, out v) && v == 900 && !service.HasPending(LeaderboardBoards.TopScore, out v));
            Check("paid revive: its tag carries the Rez bit and no run score", paid.Tag.Contains("u8") && !paid.Tag.Contains("r900"));

            // an ad revive: the normal boards as ever
            PlayerPrefs.DeleteKey(LeaderboardService.PendingKey); PlayerPrefs.DeleteKey(LeaderboardService.SubmittedKey);
            PlayerPrefs.DeleteKey(LeaderboardService.NormalBestKey); PlayerPrefs.DeleteKey(LeaderboardService.BoostedBestKey);
            service = new LeaderboardService(new FakeLeaderboards(), () => now) { Ios = false, PlayerId = () => null };
            LeaderboardService.Instance = service;
            var ad = Stats(700, ReviveRules.PowerBits(0, false));
            Check("ad revive: the normal boards, never the Power-Ups board",
                  service.SubmitRun(ad) >= 1 && service.HasPending(LeaderboardBoards.TopScore, out v) && v == 700 && !service.HasPending(LeaderboardBoards.BoostedRuns, out v));

            // the tracker latches it from the run
            Check("tracker: a run with a paid Rez carries the bit", BitsOfTracker(true, false) == LeaderboardRunTag.PowerRevive);
            Check("tracker: an ad revive adds no bit", BitsOfTracker(false, true) == 0);
            Check("tracker: an ad and a Rez still only the Rez bit", BitsOfTracker(true, true) == LeaderboardRunTag.PowerRevive);
            Check("tracker: no revive, no bit", BitsOfTracker(false, false) == 0);
            ReviveRun.BeginRun();
            ReviveRun.Record(ReviveKind.Rez);
            Check("new-best badges follow the same route", (NewRecordTracker.DefaultLive().powerUps & LeaderboardRunTag.PowerRevive) != 0);
            ReviveRun.BeginRun();
            ReviveRun.Record(ReviveKind.Ad);
            Check("new-best badges: an ad revive is a normal run", NewRecordTracker.DefaultLive().powerUps == 0);
            Check("the Power-Ups board says what it takes", LeaderboardBoards.Get(LeaderboardBoards.BoostedRuns).description.Contains("d") && LeaderboardBoards.All.Length > 0);
        }
        finally
        {
            LeaderboardBoards.OverrideForTests(null);
            ReviveRun.BeginRun();
            Check("the real Power-Ups board's description names the Rez", LeaderboardBoards.Get(LeaderboardBoards.BoostedRuns).description.Contains("Rez"));
        }
    }

    static LeaderboardRunStats Stats(long scoreValue, int powerUps)
    {
        return new LeaderboardRunStats
        {
            score = scoreValue, starDust = 5f, dustEarned = 9.5f, worldsCleared = 3, startShip = 7, startHearts = 4,
            hasEnd = true, endHearts = 2, hasPauses = true, endPauses = 3, powerUps = powerUps,
        };
    }

    // ---- 7 the offer ----
    sealed class RunScene : System.IDisposable
    {
        public GameObject canvas, dead, ship, hitGo;
        public collisionDetection who;
        public Collider2D hit;
        public RunScene()
        {
            canvas = new GameObject("PopUpCanvas", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.SetActive(false);
            dead = new GameObject("~dead", typeof(playerIsDead));
            var textGo = new GameObject("~deadText", typeof(RectTransform), typeof(Text));
            textGo.GetComponent<Text>().font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            textGo.transform.SetParent(dead.transform, false);
            dead.GetComponent<playerIsDead>().deathHighScoreText = textGo.GetComponent<Text>();
            ship = new GameObject("~ship");
            who = ship.AddComponent<collisionDetection>();
            hitGo = new GameObject("~hit", typeof(BoxCollider2D));
            hit = hitGo.GetComponent<Collider2D>();
            score.paysRealDust = true;
            startMenu.youAreInTutorial = false;
            buttonClicks.playerDied = false;
            RunScore.BeginRun(true, true);
            collisionDetection.MAXLIFE = 4;
            collisionDetection.lifeCounter = 3;
        }
        public ReviveOfferCard Card { get { var t = canvas.transform.Find(ReviveOfferCard.RootName); return t != null ? t.GetComponent<ReviveOfferCard>() : null; } }
        public void Dispose()
        {
            ReviveOffer.Reset();
            ReviveOffer.ReplayOverride = null;
            Object.DestroyImmediate(canvas); Object.DestroyImmediate(dead); Object.DestroyImmediate(ship); Object.DestroyImmediate(hitGo);
            collisionDetection.lifeCounter = 0;
            score.paysRealDust = false;
            buttonClicks.playerDied = false;
        }
    }

    static void Offer()
    {
        Clear();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        var ctl = new AdController(new StubAdProvider(), () => now, () => true, new FakeEnv(), new FakeStore());
        AdManager.Install(ctl);
        ctl.Tick();
        using (var s = new RunScene())
        {
            // nothing on offer: no Rez held, no store price, loop 2 (no ad): the hit lands as ever
            RunLoop.Advance();
            Check("loop 2, no Rez held or buyable: nothing is offered", !ReviveOffer.TryBegin(s.who, s.hit) && !ReviveOffer.IsOpen && s.Card == null);
            RunLoop.Reset();

            RezStore.Record("own-1");
            startMenu.youAreInTutorial = true;
            Check("the tutorial: nothing is offered", !ReviveOffer.TryBegin(s.who, s.hit));
            startMenu.youAreInTutorial = false;
            score.paysRealDust = false;
            Check("a practice run: nothing is offered", !ReviveOffer.TryBegin(s.who, s.hit));
            score.paysRealDust = true;
            buttonClicks.playerDied = true;
            Check("already dead: nothing is offered", !ReviveOffer.TryBegin(s.who, s.hit));
            buttonClicks.playerDied = false;

            // loop 1 with a Rez held
            Check("loop 1: the fatal hit is held", ReviveOffer.TryBegin(s.who, s.hit) && ReviveOffer.IsOpen);
            var card = s.Card;
            Check("the card is up on the run's canvas, the world is held, a press belongs to the card",
                  card != null && s.canvas.activeSelf && ReviveOffer.HoldsWorld && ReviveOffer.PressOnOffer && ReviveOffer.FreePress && !ReviveOffer.WaitingForPress);
            Check("loop 1: WATCH AD, a Rez and END RUN", card.AdButton != null && card.RezButton != null && card.EndButton != null && card.AdLabelText.text == ReviveOfferCard.AdLabel);
            Check("the Rez button says what it uses and where the run ranks", card.RezLabelText.text == ReviveOfferCard.UseRezLabel && card.RezNoteText.text.Contains("POWER-UPS"));
            Check("a second contact in the same step is held with the first", ReviveOffer.TryBegin(s.who, s.hit) && s.Card == card);
            Check("the heart is not lost while it asks", collisionDetection.lifeCounter == 3 && !buttonClicks.playerDied);

            // USE A REZ
            card.RezButton.onClick.Invoke();
            Check("a Rez revive: one Rez spent, the run is paid, the card is gone", RezStore.Held == 0 && RezStore.Used == 1 && ReviveRun.RezRevives == 1 && ReviveRun.PaidRevive &&
                  !ReviveOffer.IsOpen && s.Card == null && !s.canvas.activeSelf && ReviveOffer.LastKind == ReviveKind.Rez && ReviveOffer.Completed == 1);
            Check("revived: full hearts, 2 s of invulnerability, still alive", collisionDetection.lifeCounter == 0 && PlayerInvuln.Active && !buttonClicks.playerDied && PlayerInvuln.Remaining > 1.5f);
            Check("revived: the revive sweep is not a Hazard Clear", HazardClear.UsedThisRun == 0);
            Check("revived: the world waits for the pilot's finger and the press is free",
                  !ReviveOffer.HoldsWorld && ReviveOffer.WaitingForPress && ReviveOffer.FreePress && !ReviveOffer.PressOnOffer);
            ReviveOffer.TickFinger(true);
            Check("the press that flies on is free and starts the world", !ReviveOffer.WaitingForPress && ReviveOffer.FreePress);
            ReviveOffer.TickFinger(false);
            Check("...and the next press is an ordinary one", !ReviveOffer.FreePress && !ReviveOffer.WaitingForPress);

            // END RUN replays the held hit
            ReviveOffer.Reset();
            RezStore.Record("own-2");
            collisionDetection.lifeCounter = 3;
            int replays = 0; bool armedDuringReplay = false, offeredAgain = true;
            ReviveOffer.ReplayOverride = (w, h) => { replays++; armedDuringReplay = ReviveOffer.DeclineArmed; offeredAgain = ReviveOffer.TryBegin(w, h); };
            Check("a second fatal hit is held again", ReviveOffer.TryBegin(s.who, s.hit) && ReviveOffer.IsOpen);
            s.Card.EndButton.onClick.Invoke();
            Check("END RUN: the held hit is replayed once and the same hit is not offered twice",
                  replays == 1 && armedDuringReplay && !offeredAgain && !ReviveOffer.IsOpen && !ReviveOffer.DeclineArmed && ReviveOffer.Declined == 1);
            Check("END RUN: nothing was spent", RezStore.Held == 1);
            ReviveOffer.ReplayOverride = null;

            // Android Back is END RUN
            ReviveOffer.Reset();
            replays = 0;
            ReviveOffer.ReplayOverride = (w, h) => replays++;
            ReviveOffer.TryBegin(s.who, s.hit);
            BackNavigator.Back();
            Check("Back is END RUN", replays == 1 && !ReviveOffer.IsOpen && s.Card == null);
            ReviveOffer.ReplayOverride = null;

            // the ad, once a run, loop 1 only
            ReviveRun.BeginRun();
            Clear();
            ctl = new AdController(new StubAdProvider(), () => now, () => true, new FakeEnv(), new FakeStore());
            AdManager.Install(ctl);
            ctl.Tick();
            var provider = (StubAdProvider)ctl.Provider;
            RezStore.Record("own-3");
            collisionDetection.lifeCounter = 3;
            Check("loop 1, ads on: the ad is offered", ReviveOffer.CurrentOptions().ad && ReviveOffer.CurrentOptions().rez);
            ReviveOffer.TryBegin(s.who, s.hit);
            s.Card.AdButton.onClick.Invoke();
            Check("WATCH AD: the rewarded ad starts, nothing is revived before its reward", provider.rewardedShows == 1 && ReviveOffer.IsOpen && ReviveRun.AdRevives == 0);
            provider.lastEvents.opened(); provider.lastEvents.closed();
            Check("the ad closed early: no revive, the card stays and says so", ReviveOffer.IsOpen && s.Card != null && s.Card.MessageText.text == ReviveOfferCard.AdFailedMessage);
            s.Card.AdButton.onClick.Invoke();
            Check("...and the ad can be tried again", provider.rewardedShows == 2);
            provider.lastEvents.opened(); provider.lastEvents.earned(); provider.lastEvents.closed();
            Check("the reward earned: revived by the ad, not paid, no Rez spent",
                  !ReviveOffer.IsOpen && ReviveRun.AdRevives == 1 && !ReviveRun.PaidRevive && RezStore.Held == 1 && ReviveOffer.LastKind == ReviveKind.Ad && collisionDetection.lifeCounter == 0);
            Check("the ad revive keeps the run on the normal boards", ReviveRules.PowerBits(0, ReviveRun.PaidRevive) == 0);
            Check("once a run: the ad is not offered again", !ReviveOffer.CurrentOptions().ad && ReviveOffer.CurrentOptions().rez);
            collisionDetection.lifeCounter = 3;
            ReviveOffer.TickFinger(false);
            ReviveOffer.TryBegin(s.who, s.hit);
            Check("the second crash of the run: only the Rez and END RUN", s.Card != null && s.Card.AdButton == null && s.Card.RezButton != null);
            ReviveOffer.Reset();

            // loop 2: no ad even with a fresh run's allowance
            ReviveRun.BeginRun();
            RunLoop.Advance();
            Check("loop 2: the ad is never offered", !ReviveOffer.CurrentOptions().ad);
            ReviveOffer.TryBegin(s.who, s.hit);
            Check("loop 2 card: a Rez and END RUN, the prompt names only the Rez",
                  s.Card != null && s.Card.AdButton == null && s.Card.RezButton != null && !s.Card.PromptText.text.Contains("AD"));
            ReviveOffer.Reset();
            RunLoop.Reset();

            // no Rez held: the button buys, and revives when the purchase lands
            RezStore.TryConsume();
            Check("none held", RezStore.Held == 0);
            int launches = 0;
            RezPurchase.LaunchFlow = () => launches++;
            RezPurchase.SetPrice("$2.99");
            ReviveRun.BeginRun();
            RunLoop.Advance();
            collisionDetection.lifeCounter = 3;
            ReviveOffer.TryBegin(s.who, s.hit);
            var buyCard = s.Card;
            Check("none held, priced: the button is the $2.99 buy", buyCard != null && buyCard.RezLabelText.text == ReviveOfferCard.BuyRezText("$2.99") && buyCard.RezButton.interactable);
            buyCard.RezButton.onClick.Invoke();
            Check("the buy opens the store sheet, the card waits", launches == 1 && RezPurchase.Buying && ReviveOffer.IsOpen);
            RezPurchase.Handle(P("bought-on-card"), (t, d) => d(true));
            Check("the purchase lands: the new Rez is spent and the run flies on, as a paid revive",
                  !ReviveOffer.IsOpen && ReviveRun.RezRevives == 1 && RezStore.Held == 0 && RezStore.Bought >= 1 && collisionDetection.lifeCounter == 0);
            RezPurchase.EndBuy();
            RunLoop.Reset();
        }
        AdManager.Reset();
        Clear();
    }

    // ---- 7a END RUN really ends the run ----
    // The held hit is replayed through the ship's own handler (no ReplayOverride). PLATING already had its roll when the hit first
    // landed: the replay must not roll it again, or END RUN would leave a pilot who asked to stop alive and flying.
    static void EndRunKills()
    {
        Clear();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        AdManager.Reset();
        bool forced = RunLevel.ForceForTests;
        var rootsBefore = new HashSet<GameObject>(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects());
        var state = Random.state;
        var dressed = new List<GameObject>();
        try
        {
            using (var s = new RunScene())
            {
                RunLevel.ForceForTests = true;
                ShotAtoms.BeginRun(3);
                DroneBuild.BeginRun();
                for (int i = 0; i < 3; i++) DroneSquad.CollectCore(DroneMode.Straight);
                DroneBuild.Sync();
                DroneBuild.AddModule(0, DroneType.Plating, 7);
                float p = RosterModules.PlatingChance;
                Check("END RUN: the squad holds a PLATING chip (" + p + ")", p > 0f);

                // (what the ship's handler touches on a death)
                s.who.explosionAnimation = new GameObject("~TestExplosion"); dressed.Add(s.who.explosionAnimation);
                s.who.boostSound = s.ship.AddComponent<AudioSource>();
                s.who.boostText = new GameObject("~boostText", typeof(RectTransform)).AddComponent<Text>(); dressed.Add(s.who.boostText.gameObject);
                s.who.hypeText = new GameObject("~hypeText", typeof(RectTransform)).AddComponent<Text>(); dressed.Add(s.who.hypeText.gameObject);
                s.who.boost = new GameObject("~boost"); dressed.Add(s.who.boost);
                s.hitGo.tag = "Enimey";
                s.hitGo.name = "alien1(Clone)";
                RezStore.Record("end-run-1");
                collisionDetection.atomCheck = false; collisionDetection.invTimer = 0f; collisionDetection.cloakTimer = 0f;
                PlayerInvuln.Reset();
                collisionDetection.lifeCounter = collisionDetection.MAXLIFE - 1;
                Check("END RUN: the fatal hit is held by the card", ReviveOffer.TryBegin(s.who, s.hit) && ReviveOffer.IsOpen && s.Card != null);

                // every roll the replay could make says "shrugged"
                int seed = 1;
                for (; seed < 200000; seed++)
                {
                    Random.InitState(seed);
                    bool all = true;
                    for (int k = 0; k < 6 && all; k++) all = Random.value < p;
                    if (all) break;
                }
                Random.InitState(seed);
                try { s.Card.EndButton.onClick.Invoke(); }
                catch (System.Exception e) { Debug.Log("[REVIVE] (the bare test ship's crash threw after the death: " + e.GetType().Name + ")"); }
                Check("END RUN with PLATING flying: the held hit kills (no second PLATING roll), no i-frames, nothing left armed",
                      buttonClicks.playerDied && !PlayerInvuln.Active && !ReviveOffer.IsOpen && !ReviveOffer.DeclineArmed && ReviveOffer.Declined == 1);
                Check("END RUN: no Rez was spent", RezStore.Held == 1);
            }
        }
        finally
        {
            Random.state = state;
            RunLevel.ForceForTests = forced;
            ShotAtoms.BeginRun();
            buttonClicks.playerDied = false;
            PlayerInvuln.Reset();
            foreach (var go in dressed) if (go != null) Object.DestroyImmediate(go);
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go != null && !rootsBefore.Contains(go)) Object.DestroyImmediate(go);
            AdManager.Reset();
            Clear();
        }
    }

    // ---- 7b the card itself ----
    static void Cards()
    {
        Clear();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvasGo = new GameObject("~ReviveCardCanvas", typeof(RectTransform), typeof(Canvas));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        try
        {
            int layers = BackNavigator.LayerCount;
            ReviveKind answered = ReviveKind.Rez; int count = 0;
            var both = new ReviveOffer.Options { ad = true, rez = true, held = 2 };
            RezStore.Record("card-1"); RezStore.Record("card-2");
            var card = ReviveOfferCard.Show(canvasGo.transform, font, both, k => { answered = k; count++; });
            Check("the card is a Back layer", BackNavigator.IsRegistered(card) && BackNavigator.LayerCount == layers + 1 && card.Ready);
            Check("the Rez button shows the number held", card.RezNoteText.text == ReviveOfferCard.UseRezNote(2));
            Check("the run line shows score and loop", card.RunText.text.StartsWith("SCORE ") && card.RunText.text.Contains("LOOP"));
            card.EndButton.onClick.Invoke();
            Check("END RUN answers None once and closes the layer", count == 1 && answered == ReviveKind.None && card == null && BackNavigator.LayerCount == layers);

            Clear();   // (none held again)
            var rezOnly = new ReviveOffer.Options { ad = false, rez = true, held = 0, buyable = false };
            card = ReviveOfferCard.Show(canvasGo.transform, font, rezOnly, k => { answered = k; count++; });
            Check("loop 2 layout: no ad button", card.AdButton == null && card.RezButton != null);
            Check("no store and none held: the Rez button is dark and says so", !card.RezButton.interactable && card.RezNoteText.text == "STORE UNAVAILABLE");
            card.RezButton.onClick.Invoke();
            Check("a dark button answers nothing", count == 1);
            card.Dismiss(); Object.DestroyImmediate(card.gameObject);

            AdManager.Reset();
            card = ReviveOfferCard.Show(canvasGo.transform, font, both, k => { answered = k; count++; });
            Check("no ad loaded: the ad button is dark and says so", !card.AdButton.interactable && card.AdNoteText.text == ReviveOfferCard.AdNoteLoading);
            card.Dismiss(); Object.DestroyImmediate(card.gameObject);
        }
        finally { Object.DestroyImmediate(canvasGo); Clear(); }
    }

    // ---- 7b2 while the revive ad is opening, the card answers nothing else ----
    // WATCH AD was tapped and the ad has not covered the screen yet: END RUN, Back and the Rez button must wait for it, or the pilot
    // watches an ad over a run that already ended (or pays a Rez and gets the ad too).
    static void AdOpening()
    {
        Clear();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(AdFree.Key, 0);
        var ctl = new AdController(new StubAdProvider(), () => now, () => true, new FakeEnv(), new FakeStore());
        AdManager.Install(ctl);
        ctl.Tick();
        var provider = (StubAdProvider)ctl.Provider;
        try
        {
            using (var s = new RunScene())
            {
                RezStore.Record("opening-1");
                int replays = 0;
                ReviveOffer.ReplayOverride = (w, h) => replays++;
                ReviveOffer.TryBegin(s.who, s.hit);
                var card = s.Card;
                card.AdButton.onClick.Invoke();
                Check("opening: the ad was asked for and has not opened yet", provider.rewardedShows == 1 && AdManager.ShowInProgress && ReviveOffer.IsOpen);
                card.EndButton.onClick.Invoke();
                Check("opening: END RUN waits for the ad (the run is not ended under it)", replays == 0 && ReviveOffer.IsOpen && s.Card == card);
                BackNavigator.Back();
                Check("opening: Back waits too, and is consumed", replays == 0 && ReviveOffer.IsOpen && s.Card == card);
                card.RezButton.onClick.Invoke();
                Check("opening: the Rez button spends nothing", RezStore.Held == 1 && ReviveRun.RezRevives == 0 && ReviveOffer.IsOpen);
                provider.lastEvents.opened(); provider.lastEvents.earned(); provider.lastEvents.closed();
                Check("opening: the ad's reward revives, once, with the Rez kept",
                      !ReviveOffer.IsOpen && ReviveRun.AdRevives == 1 && RezStore.Held == 1 && replays == 0 && ReviveOffer.LastKind == ReviveKind.Ad);

                // an ad that closes with no reward gives the buttons back
                ReviveRun.BeginRun();
                collisionDetection.lifeCounter = 3;
                ReviveOffer.TryBegin(s.who, s.hit);
                card = s.Card;
                card.AdButton.onClick.Invoke();
                provider.lastEvents.opened(); provider.lastEvents.closed();
                card.EndButton.onClick.Invoke();
                Check("opening: after an ad with no reward END RUN works again", replays == 1 && !ReviveOffer.IsOpen);
            }
        }
        finally { ReviveOffer.ReplayOverride = null; AdManager.Reset(); Clear(); }
    }

    sealed class FakeEnv : IAdEnvironment { public void Suspend() { } public void Resume() { } }
    sealed class FakeStore : IRewardStore
    {
        public long LastPaidToken { get { return 0; } }
        public void Pay(long token, float amount) { }
        public void Grant(float amount) { }
    }

    // ---- 7b3 the revive ad may load while the card is up ----
    // No ad request is made mid-run (a load can hitch the flight). The card freezes the world, so its WATCH AD -- dark while no ad is
    // loaded -- is allowed its retry there; otherwise an ad that had not loaded when the run began could never light for that run.
    static void AdLoadsUnderCard()
    {
        Clear();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(AdFree.Key, 0);
        var provider = new StubAdProvider { loadSucceeds = false };
        var ctl = new AdController(provider, () => now, () => true, new FakeEnv(), new FakeStore());
        AdManager.Install(ctl);
        ctl.Tick();   // (boot)
        ctl.Tick();   // (the launch's loads fail: no fill, or no network)
        try
        {
            using (var s = new RunScene())
            {
                RezStore.Record("load-1");
                ctl.OnRunStart();
                provider.loadSucceeds = true;
                now += 10000f;
                int loads = provider.rewardedLoads, interstitials = provider.interstitialLoads;
                ctl.Tick();
                Check("mid-run, no card: no ad is requested", provider.rewardedLoads == loads && provider.interstitialLoads == interstitials && !AdManager.RewardedReady);
                ReviveOffer.TryBegin(s.who, s.hit);
                Check("the card is up with WATCH AD on it, not loaded yet", s.Card != null && s.Card.AdButton != null && !AdManager.RewardedReady);
                ctl.Tick();
                Check("the card is up: the rewarded ad (and only it) is asked for again, and it lights",
                      provider.rewardedLoads == loads + 1 && provider.interstitialLoads == interstitials && AdManager.RewardedReady);
                s.Card.AdButton.onClick.Invoke();
                Check("...and WATCH AD now shows it", provider.rewardedShows == 1);
                provider.lastEvents.opened(); provider.lastEvents.earned(); provider.lastEvents.closed();
                Check("...and revives", !ReviveOffer.IsOpen && ReviveRun.AdRevives == 1);
                provider.rewardedReady = false; provider.loadSucceeds = false;
                loads = provider.rewardedLoads;
                now += 10000f;
                ctl.Tick();
                provider.loadSucceeds = true;
                now += 10000f;
                loads = provider.rewardedLoads;
                ctl.Tick();
                Check("the card answered: the run is back to no ad requests", provider.rewardedLoads == loads);
            }
        }
        finally { AdManager.Reset(); Clear(); }
    }

    // ---- 7b4 a card with nothing usable on it is not shown ----
    // No free revive, no Rez held or for sale, and an ad that is neither loaded nor able to load: the card would only say END RUN.
    static void NothingUsable()
    {
        Clear();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(AdFree.Key, 0);
        try
        {
            // the ad SDK never started (an offline launch: consent could not be gathered)
            var off = new AdController(StubAdProvider.Off(), () => now, () => true, new FakeEnv(), new FakeStore());
            AdManager.Install(off);
            off.Tick();
            using (var s = new RunScene())
            {
                Check("nothing usable: the ad is on the rules' offer, but the SDK is not up and there is no Rez and no store",
                      ReviveOffer.CurrentOptions().ad && !ReviveOffer.CurrentOptions().rez && !ReviveOffer.CurrentOptions().perk && !off.Initialised && !AdManager.RewardedReady);
                Check("nothing usable: no card, the hit lands as ever", !ReviveOffer.TryBegin(s.who, s.hit) && !ReviveOffer.IsOpen && s.Card == null);
                ReviveOffer.Reset();
                RezStore.Record("usable-1");
                Check("... a Rez held: the card comes up as before", ReviveOffer.TryBegin(s.who, s.hit) && ReviveOffer.IsOpen && s.Card != null);
                ReviveOffer.Reset();
                RezStore.TryConsume();
            }

            // the SDK is up but the ad has not loaded, and there is no network to load it from
            var provider = new StubAdProvider { loadSucceeds = false };
            var ctl = new AdController(provider, () => now, () => true, new FakeEnv(), new FakeStore());
            AdManager.Install(ctl);
            ctl.Tick(); ctl.Tick();
            float clock = 50f;
            ReviveOffer.Clock = () => clock;
            using (var s = new RunScene())
            {
                ctl.OnRunStart();
                AdManager.Online = () => false;
                Check("no network, ad not loaded, no Rez: no card", ctl.Initialised && !AdManager.RewardedReady && !AdManager.RewardedCouldLoad && !ReviveOffer.TryBegin(s.who, s.hit) && s.Card == null);

                // a network: the ad could still load, so the card comes up and waits a little for it
                AdManager.Online = () => true;
                int replays = 0;
                ReviveOffer.ReplayOverride = (w, h) => replays++;
                Check("a network: the card comes up for the ad that may still load", ReviveOffer.TryBegin(s.who, s.hit) && s.Card != null && s.Card.AdButton != null);
                clock += ReviveOffer.AdWaitSeconds - .5f;
                ReviveOffer.TickWait();
                Check("... and waits", ReviveOffer.IsOpen && replays == 0);
                clock += 1f;
                ReviveOffer.TickWait();
                Check("... the ad never loaded: after " + ReviveOffer.AdWaitSeconds + " s the run ends as END RUN would (once)", !ReviveOffer.IsOpen && s.Card == null && replays == 1 && ReviveOffer.Declined == 1);
                ReviveOffer.TickWait();
                Check("... once", replays == 1);

                // the ad loads inside the wait: the card is the pilot's, for as long as they like
                ReviveOffer.Reset();
                ReviveOffer.TryBegin(s.who, s.hit);
                provider.loadSucceeds = true;
                now += 10000f;
                ctl.Tick();
                clock += 60f;
                ReviveOffer.TickWait();
                clock += 60f;
                ReviveOffer.TickWait();
                Check("the ad loaded while the card waited: no timeout, WATCH AD revives", AdManager.RewardedReady && ReviveOffer.IsOpen && replays == 1);
                s.Card.AdButton.onClick.Invoke();
                provider.lastEvents.opened(); provider.lastEvents.earned(); provider.lastEvents.closed();
                Check("... revived by the ad", !ReviveOffer.IsOpen && ReviveRun.AdRevives == 1 && replays == 1);
            }
        }
        finally { AdManager.Online = AdManager.DefaultOnline; ReviveOffer.Clock = ReviveOffer.DefaultClock; ReviveOffer.ReplayOverride = null; AdManager.Reset(); Clear(); }
    }

    // ---- 7c the Remove Ads owner's free revive ----
    static void Perk()
    {
        Check("perk: an owner, once a run, never on top of an ad revive",
              ReviveRules.PerkOffered(true, 0, 0) && !ReviveRules.PerkOffered(true, 1, 0) && !ReviveRules.PerkOffered(true, 0, 1) && !ReviveRules.PerkOffered(false, 0, 0));
        Clear();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(AdFree.Key, 0);
        AdManager.Reset();   // no ad SDK, nothing loaded: the perk needs none of it
        try
        {
            using (var s = new RunScene())
            {
                RezStore.Record("perk-1");
                PlayerPrefs.SetInt(AdFree.Key, 1);
                for (int loop = 0; loop < 2; loop++)
                {
                    ReviveRun.BeginRun();
                    if (loop > 0) RunLoop.Advance();
                    var o = ReviveOffer.CurrentOptions();
                    Check("perk: an owner gets it in loop " + (loop + 1) + " with no ad loaded, never the ad", o.perk && !o.ad && o.rez);
                    collisionDetection.lifeCounter = 3;
                    ReviveOffer.TryBegin(s.who, s.hit);
                    var card = s.Card;
                    Check("perk: REVIVE, FREE, first in the row; no WATCH AD; the Rez below it in the list",
                          card != null && card.AdButton == null && card.PerkButton != null && card.PerkLabelText.text == ReviveOfferCard.PerkLabel &&
                          card.PerkNoteText.text.Contains("FREE") && card.PerkNoteText.text.Contains("REMOVE ADS") &&
                          ((RectTransform)card.PerkButton.transform).anchoredPosition.x < ((RectTransform)card.RezButton.transform).anchoredPosition.x);
                    card.PerkButton.onClick.Invoke();
                    Check("perk: revived at once, the Rez kept, the run stays on the normal boards",
                          !ReviveOffer.IsOpen && ReviveOffer.LastKind == ReviveKind.Perk && ReviveRun.PerkRevives == 1 && ReviveRun.AdRevives == 0 &&
                          RezStore.Held == 1 && !ReviveRun.PaidRevive && collisionDetection.lifeCounter == 0 && PlayerInvuln.Active);
                    var again = ReviveOffer.CurrentOptions();
                    Check("perk: after it, this run offers only the Rez", !again.perk && !again.ad && again.rez);
                    ReviveOffer.Reset();
                }
                ReviveRun.BeginRun();
                Check("perk: a new run has it again", ReviveOffer.CurrentOptions().perk);

                // bought or restored mid-run
                RunLoop.Reset();
                PlayerPrefs.SetInt(AdFree.Key, 0);
                ReviveRun.BeginRun();
                Check("perk: nothing for a pilot without Remove Ads", !ReviveOffer.CurrentOptions().perk);
                PlayerPrefs.SetInt(AdFree.Key, 1);
                Check("perk: ownership arriving mid-run gives it", ReviveOffer.CurrentOptions().perk);
                ReviveRun.BeginRun();
                ReviveRun.Record(ReviveKind.Ad);
                var after = ReviveOffer.CurrentOptions();
                Check("perk: not on top of an ad revive already used this run", !after.perk && !after.ad);
            }
        }
        finally
        {
            PlayerPrefs.SetInt(AdFree.Key, 0);
            RunLoop.Reset();
            Clear();
        }
    }

    // ---- 8 the Shop ----
    static void ShopRow()
    {
        Clear();
        var row = ShopCatalog.RezRow();
        Check("shop: no store -> UNAVAILABLE, not tappable", row.kind == ShopRowKind.Rez && row.state == ShopRowState.Unavailable && !row.Tappable && row.title == ShopCatalog.RezTitle);
        int launches = 0;
        RezPurchase.LaunchFlow = () => launches++;
        RezPurchase.SetPrice("$2.99");
        row = ShopCatalog.RezRow();
        Check("shop: priced -> the button is the store price", row.state == ShopRowState.Buyable && row.button == "$2.99" && row.Tappable);
        Check("shop: a tap opens the sheet", ShopCatalog.Tap(row) && launches == 1 && RezPurchase.Buying);
        Check("shop: while it is open the row waits", ShopCatalog.RezRow().state == ShopRowState.Buying);
        RezPurchase.EndBuy();
        RezStore.Record("shop-1"); RezStore.Record("shop-2");
        row = ShopCatalog.RezRow();
        Check("shop: the title shows how many are held", row.title.Contains("OWNED 2") && row.owned);
        Check("shop: not a booster, not a dust pack", !row.IsBooster && row.pack == null);
        Check("shop: a priced Rez alone means the store is up", !ShopCatalog.StoreDown);
        Check("shop: its icon (a placeholder until the art lands) resolves to a sprite", ShopIconArt.For(row) != null);
        var sections = ShopCatalog.Sections();
        bool found = false;
        foreach (var sec in sections) if (sec.label == "REVIVE" && sec.rows.Count == 1 && sec.rows[0].kind == ShopRowKind.Rez) found = true;
        Check("shop: a REVIVE section holds the row", found);
        RezPurchase.ResetSession();
        Clear();
    }
}
