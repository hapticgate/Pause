using System;
using System.Linq;
using UnityEngine;

// The real-money dust ledger (IapDustLedger) and the future-reset refund helper (SeasonRefund):
//   a dust pack grant is recorded once, in the grant's save (a replayed token, a retried consume, a relaunch, an
//     App Store redelivery never count it twice); the pre-registration gift and simulated purchases are not counted
//   restore (Capture / Apply / TryParse) never double counts
//   the cloud merge is a set union by purchase id (commutative, idempotent, nothing lost)
//   Season 2 keeps its 65% refund, keeps the lifetime total and zeroes only the since-reset total
//   SeasonRefund.Compute: min(spent, iapSinceReset) at 100%, the rest at the rate, rounded down
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod IapDustLedgerTest.Run
public static class IapDustLedgerTest
{
    static int fails;

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[IAP] PASS " : "[IAP] FAIL ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static float Dust { get { return PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey); } }

    static PlayPurchase Buy(string token, string product = "support_developer_2500")
    {
        return new PlayPurchase { productId = product, token = token, state = PlayPurchaseState.Purchased };
    }

    static void Clear()
    {
        PlayerPrefs.DeleteKey(IapDustLedger.PurchasesKey);
        PlayerPrefs.DeleteKey(IapDustLedger.ResetSeasonKey);
        PlayerPrefs.DeleteKey(SupportPurchase.GrantedKey);
        PlayerPrefs.DeleteKey(PreRegistrationReward.GrantedKey);
        PlayerPrefs.DeleteKey(AppleStoreLedger.Key);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 0f);
        SupportPurchase.ResetSession();
        PreRegistrationReward.ResetSession();
        AppleStoreRouter.ResetSession();
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Ids();
            GrantCountsOnce();
            AppleCountsOnce();
            NotRealMoney();
            RestoreDoesNotDoubleCount();
            MergeIsUnion();
            Season2KeepsLifetime();
            RefundHelper();
        }
        finally
        {
            Clear();
        }
        return fails;
    }

    static void Ids()
    {
        string id = IapDustLedger.IdOf("GPA.1234-5678-tok");
        Check("ids: 16 hex digits, stable, not the token itself",
              id.Length == 16 && id.All(c => "0123456789abcdef".IndexOf(c) >= 0) &&
              id == IapDustLedger.IdOf("GPA.1234-5678-tok") && id != IapDustLedger.IdOf("GPA.1234-5678-tol") && !id.Contains("GPA"));
        Check("ids: empty token has no id", IapDustLedger.IdOf("") == "" && IapDustLedger.IdOf(null) == "");
        string ignored; int d, s;
        Check("entries: round trip and garbage rejected",
              IapDustLedger.TryParseEntry(IapDustLedger.Entry("ab", 850, 2), out ignored, out d, out s) && ignored == "ab" && d == 850 && s == 2 &&
              !IapDustLedger.TryParseEntry("ab:x:2", out ignored, out d, out s) && !IapDustLedger.TryParseEntry("ab:0:2", out ignored, out d, out s) &&
              !IapDustLedger.TryParseEntry(":5:2", out ignored, out d, out s) && !IapDustLedger.TryParseEntry("", out ignored, out d, out s));
    }

    static void GrantCountsOnce()
    {
        Clear();
        Action<string, Action<bool>> ok = (t, done) => done(true);
        Action<string, Action<bool>> fail = (t, done) => done(false);

        SupportPurchase.Handle(Buy("tok-a"), ok);
        Check("grant: 2,500 recorded once, lifetime and since-reset",
              IapDustLedger.LifetimeDust == 2500 && IapDustLedger.SinceResetDust == 2500 && IapDustLedger.Load().Length == 1);
        Check("grant: recorded in the same save as the dust", Mathf.Approximately(Dust, 2500f));

        SupportPurchase.Handle(Buy("tok-a"), ok);   // stale owned-list after the consume
        Check("replayed token (same session): not counted again", IapDustLedger.LifetimeDust == 2500 && Mathf.Approximately(Dust, 2500f));

        SupportPurchase.ResetSession();   // relaunch: the session's consumed set and the pending token are both gone
        var r = SupportPurchase.Handle(Buy("tok-a"), ok);
        Check("replayed token after a relaunch: the ledger stops a second payout and a second count",
              r == SupportPurchase.Result.AlreadyGranted && IapDustLedger.LifetimeDust == 2500 && Mathf.Approximately(Dust, 2500f));

        SupportPurchase.Handle(Buy("tok-b", "support_developer_850"), fail);
        Check("failed consume: counted once", IapDustLedger.LifetimeDust == 3350);
        SupportPurchase.ResetSession();
        r = SupportPurchase.Handle(Buy("tok-b", "support_developer_850"), ok);
        Check("retried consume: not counted again",
              r == SupportPurchase.Result.AlreadyGranted && IapDustLedger.LifetimeDust == 3350 && Mathf.Approximately(Dust, 3350f) &&
              SupportPurchase.GrantedTokens().Count == 0);

        SupportPurchase.Handle(Buy("tok-c", "stardust_6000"), ok);
        Check("a new purchase adds its own entry", IapDustLedger.LifetimeDust == 9350 && IapDustLedger.Load().Length == 3);
        Check("entries are tagged with the current season",
              IapDustLedger.Load().All(e => e.EndsWith(":" + SeasonConfig.CurrentSeason)));
        Check("the raw token is never stored", PlayerPrefs.GetString(IapDustLedger.PurchasesKey, "").IndexOf("tok-", StringComparison.Ordinal) < 0);

        r = SupportPurchase.Handle(new PlayPurchase { productId = "support_developer_850", token = "tok-p", state = PlayPurchaseState.Pending }, ok);
        Check("pending: nothing recorded", r == SupportPurchase.Result.Pending && IapDustLedger.LifetimeDust == 9350);
    }

    static void AppleCountsOnce()
    {
        Clear();
        var finished = new System.Collections.Generic.List<string>();
        AppleStoreRouter.NativeFinish = id => finished.Add(id);
        AppleStoreRouter.Toast = t => { };
        string small = SupportPurchase.Small.productId;
        AppleStoreRouter.OnMessage("tx", "5001\t" + small + "\t5001\tpurchased");
        AppleStoreRouter.OnMessage("tx", "5001\t" + small + "\t5001\tpurchased");   // updates + unfinished both deliver it
        Check("iOS: a consumable pack is recorded once", IapDustLedger.LifetimeDust == 850 && Mathf.Approximately(Dust, 850f));
        AppleStoreRouter.OnMessage("finished", "5001");
        SupportPurchase.ResetSession();
        AppleStoreRouter.ResetSession();
        AppleStoreRouter.NativeFinish = id => finished.Add(id);
        AppleStoreRouter.Toast = t => { };
        AppleStoreRouter.OnMessage("tx", "5001\t" + small + "\t5001\tpurchased");
        Check("iOS: a redelivery after a relaunch is not counted", IapDustLedger.LifetimeDust == 850 && Mathf.Approximately(Dust, 850f));
        AppleStoreRouter.OnMessage("tx", "5002\t" + small + "\t5002\trevoked");
        Check("iOS: a refunded (revoked) transaction that was never granted is not counted", IapDustLedger.LifetimeDust == 850);
        AppleStoreRouter.ResetSession();
    }

    static void NotRealMoney()
    {
        Clear();
        PreRegistrationReward.Handle(new PlayPurchase { productId = PreRegistrationReward.ProductId, token = "prereg-1", state = PlayPurchaseState.Purchased },
                                     (t, done) => done(true));
        Check("pre-registration gift: dust paid but not counted as real money",
              Mathf.Approximately(Dust, PreRegistrationReward.DustAmount) && IapDustLedger.LifetimeDust == 0);
        SupportPurchase.Handle(Buy("simulated-123"), (t, done) => done(true));
        Check("developer simulated purchase: not counted", IapDustLedger.LifetimeDust == 0);
    }

    static void RestoreDoesNotDoubleCount()
    {
        Clear();
        SupportPurchase.Handle(Buy("tok-r1"), (t, done) => done(true));
        SupportPurchase.Handle(Buy("tok-r2", "support_developer_850"), (t, done) => done(true));
        var snap = ProgressSnapshot.Capture(1);
        Check("capture: the snapshot carries the set and both totals",
              snap.iapDustPurchases.Length == 2 && snap.IapDustLifetime == 3350 && snap.IapDustSinceReset == 3350);

        ProgressSnapshot parsed;
        Check("json round trip", ProgressSnapshot.TryParse(snap.ToJson(), out parsed) == ProgressSnapshot.ParseResult.Ok &&
                                 parsed.IapDustLifetime == 3350 && parsed.iapDustPurchases.SequenceEqual(snap.iapDustPurchases));

        parsed.Apply();
        parsed.Apply();
        Check("applying the same save twice (restore) does not double count", IapDustLedger.LifetimeDust == 3350 && IapDustLedger.Load().Length == 2);

        // A blob with the same purchase listed twice (or with junk) still counts it once.
        var dup = ProgressSnapshot.Capture(1);
        dup.iapDustPurchases = dup.iapDustPurchases.Concat(dup.iapDustPurchases).Concat(new[] { "junk", "a:-5:2" }).ToArray();
        ProgressSnapshot cleaned;
        ProgressSnapshot.TryParse(dup.ToJson(), out cleaned);
        Check("a duplicated / corrupt list parses to one entry per purchase", cleaned.iapDustPurchases.Length == 2 && cleaned.IapDustLifetime == 3350);

        // A fresh device restores the cloud save, then Play redelivers one of those purchases: not paid, not counted.
        Clear();
        parsed.Apply();
        float restored = Dust;
        var r = SupportPurchase.Handle(Buy("tok-r1"), (t, done) => done(true));
        Check("restored device: a redelivered purchase is neither paid nor counted again",
              r == SupportPurchase.Result.AlreadyGranted && IapDustLedger.LifetimeDust == 3350 && Mathf.Approximately(Dust, restored));

        // An older blob without the fields parses as nothing recorded.
        ProgressSnapshot old;
        ProgressSnapshot.TryParse("{\"schemaVersion\":1,\"currency\":5}", out old);
        Check("an older blob has an empty ledger", old.iapDustPurchases.Length == 0 && old.IapDustLifetime == 0 && old.iapResetSeason == 0);
    }

    static void MergeIsUnion()
    {
        string a = IapDustLedger.Entry(IapDustLedger.IdOf("A"), 850, 2);
        string b = IapDustLedger.Entry(IapDustLedger.IdOf("B"), 2500, 2);
        string c = IapDustLedger.Entry(IapDustLedger.IdOf("C"), 6000, 2);
        var local = new ProgressSnapshot { savedAtUtc = 10, currency = 100f, iapDustPurchases = new[] { a, b } };
        var cloud = new ProgressSnapshot { savedAtUtc = 20, currency = 200f, iapDustPurchases = new[] { b, c }, iapResetSeason = 2 };
        var m = ProgressMerge.Merge(local, cloud);
        Check("merge: union, a purchase on both devices counted once", m.iapDustPurchases.Length == 3 && m.IapDustLifetime == 9350);
        Check("merge: reset season is the max", m.iapResetSeason == 2);
        var m2 = ProgressMerge.Merge(cloud, local);
        Check("merge: commutative", m2.iapDustPurchases.SequenceEqual(m.iapDustPurchases));
        Check("merge: idempotent (merging again adds nothing)", ProgressMerge.Merge(m, m2).IapDustLifetime == 9350);
        var older = new ProgressSnapshot { savedAtUtc = 30, currency = 300f, iapDustPurchases = null };
        Check("merge: a side without the field (older build) loses nothing", ProgressMerge.Merge(m, older).IapDustLifetime == 9350);
        string bOdd = IapDustLedger.Entry(IapDustLedger.IdOf("B"), 2500, 3);
        Check("merge: a conflicting duplicate id still counts once, the same whichever side",
              IapDustLedger.Union(new[] { b }, new[] { bOdd }).SequenceEqual(IapDustLedger.Union(new[] { bOdd }, new[] { b })) &&
              IapDustLedger.Lifetime(IapDustLedger.Union(new[] { b }, new[] { bOdd })) == 2500);

        SeasonConfig.OverrideRunningVersionCodeForTests(SeasonConfig.Season2VersionCode);
        try
        {
            Season2Migration.MergeOutcome outcome;
            local.season = cloud.season = SeasonConfig.CurrentSeason;
            var sm = Season2Migration.Merge(local, cloud, null, out outcome);
            Check("Season2Migration.Merge (same season): union", sm.IapDustLifetime == 9350);
        }
        finally { SeasonConfig.OverrideRunningVersionCodeForTests(null); }
    }

    static void Season2KeepsLifetime()
    {
        SeasonConfig.OverrideRunningVersionCodeForTests(SeasonConfig.Season2VersionCode);
        try
        {
            // Purchases recorded before the reset (season-1 tags; a real Season 1 save has none, the ledger is new).
            string p1 = IapDustLedger.Entry(IapDustLedger.IdOf("s1-a"), 2500, 1);
            string p2 = IapDustLedger.Entry(IapDustLedger.IdOf("s1-b"), 850, 1);
            var plain = Season2Migration.FakeOldSave();
            var withIap = Season2Migration.FakeOldSave();
            withIap.iapDustPurchases = new[] { p1, p2 };
            Check("before: lifetime and since-reset both 3,350", withIap.IapDustLifetime == 3350 && withIap.IapDustSinceReset == 3350);

            long plainRefund = Season2Migration.Migrate(plain);
            long refund = Season2Migration.Migrate(withIap);
            Check("Season 2 refund is unchanged by the ledger (65% of spent)",
                  refund == plainRefund && refund == Season2Migration.SpentOf(Season2Migration.FakeOldSave()).Total * 65 / 100 &&
                  Mathf.Approximately(withIap.currency, plain.currency));
            Check("Season 2: lifetime kept, every entry kept", withIap.IapDustLifetime == 3350 && withIap.iapDustPurchases.Length == 2);
            Check("Season 2: since-reset zeroed", withIap.IapDustSinceReset == 0 && withIap.iapResetSeason == SeasonConfig.CurrentSeason);

            // A pack bought in Season 2 counts as since-reset.
            withIap.iapDustPurchases = IapDustLedger.Union(withIap.iapDustPurchases,
                new[] { IapDustLedger.Entry(IapDustLedger.IdOf("s2-a"), 6000, SeasonConfig.CurrentSeason) });
            Check("after the reset, a new pack counts in both", withIap.IapDustLifetime == 9350 && withIap.IapDustSinceReset == 6000);

            // A Season 1 cloud save meeting this Season 2 save: the union survives, the reset marker stays.
            var s1 = Season2Migration.FakeOldSave();
            s1.iapDustPurchases = new[] { p1, IapDustLedger.Entry(IapDustLedger.IdOf("s1-c"), 850, 1) };
            withIap.season2Refunded = true;
            Season2Migration.MergeOutcome outcome;
            var m = Season2Migration.Merge(withIap, s1, null, out outcome);
            Check("cross-season merge: union of purchases, since-reset only the Season 2 pack",
                  m.IapDustLifetime == 10200 && m.IapDustSinceReset == 6000 && m.iapResetSeason == SeasonConfig.CurrentSeason);

            // The device path: RunAtBoot's Migrate + Apply writes the reset marker.
            Clear();
            PlayerPrefs.SetString(IapDustLedger.PurchasesKey, string.Join(",", new[] { p1, p2 }));
            var snap = ProgressSnapshot.Capture(1);
            Season2Migration.Migrate(snap);
            snap.Apply();
            Check("device: after the migration is applied, lifetime 3,350, since-reset 0",
                  IapDustLedger.LifetimeDust == 3350 && IapDustLedger.SinceResetDust == 0 && IapDustLedger.ResetSeason == SeasonConfig.CurrentSeason);
        }
        finally { SeasonConfig.OverrideRunningVersionCodeForTests(null); }
    }

    static void RefundHelper()
    {
        Check("helper: no IAP = the normal rate", SeasonRefund.Compute(1000, 0, 65) == 650);
        Check("helper: IAP below spent: that much at 100%, the rest at the rate", SeasonRefund.Compute(1000, 400, 65) == 400 + 390);
        Check("helper: IAP above spent: capped at spent", SeasonRefund.Compute(1000, 5000, 65) == 1000);
        Check("helper: nothing spent refunds nothing", SeasonRefund.Compute(0, 500, 65) == 0 && SeasonRefund.Compute(-5, 500, 65) == 0);
        Check("helper: rounded down", SeasonRefund.Compute(3, 0, 65) == 1 && SeasonRefund.Compute(1001, 1, 65) == 651);
        Check("helper: negative IAP is none, rate clamped",
              SeasonRefund.Compute(1000, -50, 65) == 650 && SeasonRefund.Compute(1000, 0, 150) == 1000 && SeasonRefund.Compute(1000, 0, -1) == 0);
        Check("helper: large balances do not overflow", SeasonRefund.Compute(4000000000L, 1000000000L, 65) == 1000000000L + 3000000000L * 65 / 100);
    }
}
