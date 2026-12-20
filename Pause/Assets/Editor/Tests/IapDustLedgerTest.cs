using System;
using System.Linq;
using UnityEngine;

// The real-money dust ledger (IapDustLedger) and the future-reset refund helper (SeasonRefund):
//   a dust pack grant is recorded once, in the grant's save (a replayed token, a retried consume, a relaunch, an
//     App Store redelivery never count it twice); the pre-registration gift and simulated purchases are not counted
//   restore (Capture / Apply / TryParse) never double counts
//   the cloud merge is a set union by purchase id (commutative, idempotent, nothing lost)
//   Season 2 keeps its 65% refund, keeps the lifetime total and zeroes only the since-reset total
//   the cloud merge adds the pack dust of purchases only the losing side has (either side newer), once: a second
//     merge or a replay pays nothing, a newer blob without the ledger field gets no top-up, simulated purchases none;
//     also through Season2Migration.Merge's Season 1 / Season 2 paths (refunds untouched)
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
            MergeRestoresPackDust();
            Season2MergeRestoresPackDust();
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
        int L = SupportPurchase.Large.dust, S = SupportPurchase.Small.dust, H = SupportPurchase.Huge.dust;
        Action<string, Action<bool>> ok = (t, done) => done(true);
        Action<string, Action<bool>> fail = (t, done) => done(false);

        SupportPurchase.Handle(Buy("tok-a"), ok);
        Check("grant: the large pack recorded once, lifetime and since-reset",
              IapDustLedger.LifetimeDust == L && IapDustLedger.SinceResetDust == L && IapDustLedger.Load().Length == 1);
        Check("grant: recorded in the same save as the dust", Mathf.Approximately(Dust, L));

        SupportPurchase.Handle(Buy("tok-a"), ok);   // stale owned-list after the consume
        Check("replayed token (same session): not counted again", IapDustLedger.LifetimeDust == L && Mathf.Approximately(Dust, L));

        SupportPurchase.ResetSession();   // relaunch: the session's consumed set and the pending token are both gone
        var r = SupportPurchase.Handle(Buy("tok-a"), ok);
        Check("replayed token after a relaunch: the ledger stops a second payout and a second count",
              r == SupportPurchase.Result.AlreadyGranted && IapDustLedger.LifetimeDust == L && Mathf.Approximately(Dust, L));

        SupportPurchase.Handle(Buy("tok-b", "support_developer_850"), fail);
        Check("failed consume: counted once", IapDustLedger.LifetimeDust == L + S);
        SupportPurchase.ResetSession();
        r = SupportPurchase.Handle(Buy("tok-b", "support_developer_850"), ok);
        Check("retried consume: not counted again",
              r == SupportPurchase.Result.AlreadyGranted && IapDustLedger.LifetimeDust == L + S && Mathf.Approximately(Dust, L + S) &&
              SupportPurchase.GrantedTokens().Count == 0);

        SupportPurchase.Handle(Buy("tok-c", "stardust_6000"), ok);
        Check("a new purchase adds its own entry", IapDustLedger.LifetimeDust == L + S + H && IapDustLedger.Load().Length == 3);
        Check("entries are tagged with the current season",
              IapDustLedger.Load().All(e => e.EndsWith(":" + SeasonConfig.CurrentSeason)));
        Check("the raw token is never stored", PlayerPrefs.GetString(IapDustLedger.PurchasesKey, "").IndexOf("tok-", StringComparison.Ordinal) < 0);

        r = SupportPurchase.Handle(new PlayPurchase { productId = "support_developer_850", token = "tok-p", state = PlayPurchaseState.Pending }, ok);
        Check("pending: nothing recorded", r == SupportPurchase.Result.Pending && IapDustLedger.LifetimeDust == L + S + H);

        int M = SupportPurchase.Mega.dust;
        SupportPurchase.Handle(Buy("tok-m", "stardust_60000"), ok);
        Check("the $99.99 60,000 pack is real-money dust like the others: recorded in full, since reset too (100% back on a reset)",
              M == 60000 && IapDustLedger.LifetimeDust == L + S + H + M && IapDustLedger.SinceResetDust == L + S + H + M &&
              IapDustLedger.Load().Length == 4);
    }

    static void AppleCountsOnce()
    {
        Clear();
        int S = SupportPurchase.Small.dust;
        var finished = new System.Collections.Generic.List<string>();
        AppleStoreRouter.NativeFinish = id => finished.Add(id);
        AppleStoreRouter.Toast = t => { };
        string small = SupportPurchase.Small.productId;
        AppleStoreRouter.OnMessage("tx", "5001\t" + small + "\t5001\tpurchased");
        AppleStoreRouter.OnMessage("tx", "5001\t" + small + "\t5001\tpurchased");   // updates + unfinished both deliver it
        Check("iOS: a consumable pack is recorded once", IapDustLedger.LifetimeDust == S && Mathf.Approximately(Dust, S));
        AppleStoreRouter.OnMessage("finished", "5001");
        SupportPurchase.ResetSession();
        AppleStoreRouter.ResetSession();
        AppleStoreRouter.NativeFinish = id => finished.Add(id);
        AppleStoreRouter.Toast = t => { };
        AppleStoreRouter.OnMessage("tx", "5001\t" + small + "\t5001\tpurchased");
        Check("iOS: a redelivery after a relaunch is not counted", IapDustLedger.LifetimeDust == S && Mathf.Approximately(Dust, S));
        AppleStoreRouter.OnMessage("tx", "5002\t" + small + "\t5002\trevoked");
        Check("iOS: a refunded (revoked) transaction that was never granted is not counted", IapDustLedger.LifetimeDust == S);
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
        int both = SupportPurchase.Large.dust + SupportPurchase.Small.dust;
        SupportPurchase.Handle(Buy("tok-r1"), (t, done) => done(true));
        SupportPurchase.Handle(Buy("tok-r2", "support_developer_850"), (t, done) => done(true));
        var snap = ProgressSnapshot.Capture(1);
        Check("capture: the snapshot carries the set and both totals",
              snap.iapDustPurchases.Length == 2 && snap.IapDustLifetime == both && snap.IapDustSinceReset == both);

        ProgressSnapshot parsed;
        Check("json round trip", ProgressSnapshot.TryParse(snap.ToJson(), out parsed) == ProgressSnapshot.ParseResult.Ok &&
                                 parsed.IapDustLifetime == both && parsed.iapDustPurchases.SequenceEqual(snap.iapDustPurchases));

        parsed.Apply();
        parsed.Apply();
        Check("applying the same save twice (restore) does not double count", IapDustLedger.LifetimeDust == both && IapDustLedger.Load().Length == 2);

        // A blob with the same purchase listed twice (or with junk) still counts it once.
        var dup = ProgressSnapshot.Capture(1);
        dup.iapDustPurchases = dup.iapDustPurchases.Concat(dup.iapDustPurchases).Concat(new[] { "junk", "a:-5:2" }).ToArray();
        ProgressSnapshot cleaned;
        ProgressSnapshot.TryParse(dup.ToJson(), out cleaned);
        Check("a duplicated / corrupt list parses to one entry per purchase", cleaned.iapDustPurchases.Length == 2 && cleaned.IapDustLifetime == both);

        // A fresh device restores the cloud save, then Play redelivers one of those purchases: not paid, not counted.
        Clear();
        parsed.Apply();
        float restored = Dust;
        var r = SupportPurchase.Handle(Buy("tok-r1"), (t, done) => done(true));
        Check("restored device: a redelivered purchase is neither paid nor counted again",
              r == SupportPurchase.Result.AlreadyGranted && IapDustLedger.LifetimeDust == both && Mathf.Approximately(Dust, restored));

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

        SeasonConfig.OverrideRunningVersionCodeForTests(SeasonConfig.Season3VersionCode);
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
        SeasonConfig.OverrideRunningVersionCodeForTests(SeasonConfig.Season3VersionCode);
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
            // Season 3 refund policy: the pack dust that was spent comes back at 100%, the rest at 65% (a save with no
            // ledger entries, every Season 1 save, is exactly Season 2's floor(spent x 65 / 100)).
            long spentFake = Season2Migration.SpentOf(Season2Migration.FakeOldSave()).Total;
            Check("no ledger: the refund is 65% of spent, rounded down (Season 2's formula)", plainRefund == spentFake * 65 / 100);
            Check("ledger: 3,350 of pack dust at 100%, the rest of the spend at 65%",
                  spentFake > 3350 && refund == 3350 + (spentFake - 3350) * 65 / 100 && refund > plainRefund
                  && Mathf.Approximately(withIap.currency, plain.currency + (refund - plainRefund)));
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

    static string P(string token, int dust) { return IapDustLedger.Entry(IapDustLedger.IdOf(token), dust, SeasonConfig.CurrentSeason); }

    static ProgressSnapshot Save(long at, float dust, params string[] packs)
    {
        return new ProgressSnapshot { savedAtUtc = at, currency = dust, iapDustPurchases = packs };
    }

    static void MergeRestoresPackDust()
    {
        string a = P("m-A", 850), b = P("m-B", 2500), c = P("m-C", 6000);

        // Both sides bought packs; the older phone bought A after the newer tablet's last save.
        var phone = Save(10, 1000f, a, b);
        var tablet = Save(20, 4000f, b, c);
        var m = ProgressMerge.Merge(phone, tablet);
        Check("top-up: the newer side's balance plus the older side's unseen pack (A), not the shared one (B)",
              Mathf.Approximately(m.currency, 4000f + 850f) && m.IapDustLifetime == 9350);
        var m2 = ProgressMerge.Merge(tablet, phone);
        Check("top-up: the same whichever argument is local", Mathf.Approximately(m2.currency, 4850f));

        // The other way round: the phone is newer, the tablet's C is the unseen pack.
        var phoneNewer = Save(30, 1000f, a, b);
        var mr = ProgressMerge.Merge(phoneNewer, tablet);
        Check("top-up: either device newer (phone newer gets C)", Mathf.Approximately(mr.currency, 1000f + 6000f));

        // Twice, and replays: the union already holds every id, so nothing pays again.
        Check("double merge: merged with the cloud again pays nothing",
              Mathf.Approximately(ProgressMerge.Merge(m, tablet).currency, m.currency) &&
              Mathf.Approximately(ProgressMerge.Merge(tablet, m).currency, m.currency) &&
              Mathf.Approximately(ProgressMerge.Merge(m, phone).currency, m.currency) &&
              Mathf.Approximately(ProgressMerge.Merge(phone, m).currency, m.currency));
        Check("double merge: merged with itself pays nothing", Mathf.Approximately(ProgressMerge.Merge(m, m).currency, m.currency));
        var applied = Save(40, m.currency, m.iapDustPurchases);   // the device applied the merge and saved again
        Check("replay: the applied result merged with the stale cloud pays nothing",
              Mathf.Approximately(ProgressMerge.Merge(applied, tablet).currency, m.currency));

        // Pack dust only: spending and the earned-dust rule are unchanged.
        var noPacks = ProgressMerge.Merge(Save(10, 1000f), Save(20, 4000f));
        Check("no packs: the balance rule is exactly the old one", Mathf.Approximately(noPacks.currency, 4000f));
        Check("the top-up never reads its own side", ProgressMerge.PackDustMissing(Save(1, 0f, a), Save(1, 0f, a)) == 0);

        // A newer blob with no ledger field (an older build wrote it): its balance may already hold A, so no top-up.
        ProgressSnapshot olderBuild;
        ProgressSnapshot.TryParse("{\"schemaVersion\":1,\"savedAtUtc\":50,\"currency\":4000}", out olderBuild);
        Check("missing field: the parsed blob is marked unknown", olderBuild.iapLedgerUnknown);
        var mo = ProgressMerge.Merge(phone, olderBuild);
        Check("missing field (newer): no top-up, nothing double paid, the set kept",
              Mathf.Approximately(mo.currency, 4000f) && mo.IapDustLifetime == 3350 && !mo.iapLedgerUnknown);
        ProgressSnapshot olderLoser;
        ProgressSnapshot.TryParse("{\"schemaVersion\":1,\"savedAtUtc\":5,\"currency\":700}", out olderLoser);
        var ml = ProgressMerge.Merge(phone, olderLoser);
        Check("missing field (older): nothing to top up", Mathf.Approximately(ml.currency, 1000f));
        ProgressSnapshot known;
        ProgressSnapshot.TryParse(Save(60, 10f).ToJson(), out known);
        Check("a blob written by this build is known even when empty", !known.iapLedgerUnknown);

        // Simulated purchases never enter the set, so they never top up.
        Clear();
        SupportPurchase.Handle(Buy("simulated-77"), (t, done) => done(true));
        SupportPurchase.Handle(Buy("tok-real-1", "support_developer_850"), (t, done) => done(true));
        var device = Save(5, Dust, IapDustLedger.Load());   // this device's balance and its recorded set
        var ms = ProgressMerge.Merge(device, Save(99, 100f));
        Check("simulated purchase excluded: only the real pack is topped up", Mathf.Approximately(ms.currency, 100f + SupportPurchase.Small.dust));
    }

    static void Season2MergeRestoresPackDust()
    {
        SeasonConfig.OverrideRunningVersionCodeForTests(SeasonConfig.Season3VersionCode);
        try
        {
            string x = IapDustLedger.Entry(IapDustLedger.IdOf("s1-x"), 850, 1);
            Season2Migration.MergeOutcome o;

            // Season 2 wins (refund already granted): the Season 1 side's unseen pack is added, once.
            var current = Season2Migration.FakeOldSave();
            Season2Migration.Migrate(current);
            current.savedAtUtc = 100;
            var old = Season2Migration.FakeOldSave();
            old.savedAtUtc = 200;
            old.iapDustPurchases = new[] { x };
            var m = Season2Migration.Merge(current, old, null, out o);
            Check("S2 wins: rule as expected", o.rule.StartsWith("season 2 wins"));
            Check("S2 wins: Season 2 balance plus the unseen pack", Mathf.Approximately(m.currency, current.currency + 850f) && o.refund == 0);
            var mb = Season2Migration.Merge(old, current, null, out o);
            Check("S2 wins: both ways round", Mathf.Approximately(mb.currency, current.currency + 850f));
            var again = Season2Migration.Merge(m, old, null, out o);
            Check("S2 wins: merging again pays nothing", Mathf.Approximately(again.currency, m.currency));

            // Both Season 1: merged as Season 1 (top-up), then the refund, unchanged.
            var l1 = Season2Migration.FakeOldSave(); l1.savedAtUtc = 10; l1.iapDustPurchases = new[] { x };
            var c1 = Season2Migration.FakeOldSave(); c1.savedAtUtc = 20;
            var both = Season2Migration.Merge(l1, c1, null, out o);
            long bothRefund = o.refund;
            long spentBoth = Season2Migration.SpentOf(Season2Migration.FakeOldSave()).Total;
            long packExtra = SeasonRefund.Lines(spentBoth, 850, 65).Total - spentBoth * 65 / 100;   // 850 at 100% instead of 65%
            var l1b = Season2Migration.FakeOldSave(); l1b.savedAtUtc = 10;
            var c1b = Season2Migration.FakeOldSave(); c1b.savedAtUtc = 20;
            var bothBase = Season2Migration.Merge(l1b, c1b, null, out o);
            Check("both Season 1: the pack is added once and refunded at 100% (the rest unchanged)",
                  bothRefund == o.refund + packExtra && Mathf.Approximately(both.currency, bothBase.currency + 850f + packExtra));

            // Separate histories: both balances are summed, so the old side's pack is already in it (no top-up).
            var fresh = new ProgressSnapshot { savedAtUtc = 300, currency = 500f, hasDoneTut = true };
            var sep = Season2Migration.Merge(fresh, old, null, out o);
            var oldBase = Season2Migration.FakeOldSave(); oldBase.savedAtUtc = 200;
            var freshBase = new ProgressSnapshot { savedAtUtc = 300, currency = 500f, hasDoneTut = true };
            var sepBase = Season2Migration.Merge(freshBase, oldBase, null, out o);
            Check("separate histories: rule, and no second payment of the old side's pack",
                  o.rule == "separate histories" && Mathf.Approximately(sep.currency, sepBase.currency + packExtra));

            // This device's own Season 1 replay: the cloud's pack is added only when its balance did not win.
            var localS1 = Season2Migration.FakeOldSave(); localS1.savedAtUtc = 150;
            var migrated = Season2Migration.Clone(localS1); Season2Migration.Migrate(migrated); migrated.savedAtUtc = 160;
            var cloudOlder = Season2Migration.FakeOldSave(); cloudOlder.savedAtUtc = 50; cloudOlder.iapDustPurchases = new[] { x };
            var cloudOlderBase = Season2Migration.FakeOldSave(); cloudOlderBase.savedAtUtc = 50;
            var r1 = Season2Migration.Merge(migrated, cloudOlder, localS1, out o);
            var r1Base = Season2Migration.Merge(migrated, cloudOlderBase, localS1, out o);
            Check("replay, cloud older: its pack is added once (and refunded at 100%)", o.usedS1Backup && Mathf.Approximately(r1.currency, r1Base.currency + 850f + packExtra));
            var cloudNewer = Season2Migration.FakeOldSave(); cloudNewer.savedAtUtc = 900; cloudNewer.iapDustPurchases = new[] { x };
            var cloudNewerBase = Season2Migration.FakeOldSave(); cloudNewerBase.savedAtUtc = 900;
            var r2 = Season2Migration.Merge(migrated, cloudNewer, localS1, out o);
            var r2Base = Season2Migration.Merge(migrated, cloudNewerBase, localS1, out o);
            Check("replay, cloud newer: its balance already holds the pack, nothing added twice (only the refund difference)",
                  Mathf.Approximately(r2.currency, r2Base.currency + packExtra));

            // Reverse direction: the newer cloud balance does NOT hold a pack only this device was granted. Its dust must not
            // be subtracted from the migrated balance while the ledger keeps the purchase (it would never come back).
            var packLocal = Season2Migration.FakeOldSave(); packLocal.savedAtUtc = 150; packLocal.currency = 950f; packLocal.iapDustPurchases = new[] { x };
            var packMigrated = Season2Migration.Clone(packLocal); Season2Migration.Migrate(packMigrated); packMigrated.savedAtUtc = 160;
            var cloudNoPack = Season2Migration.FakeOldSave(); cloudNoPack.savedAtUtc = 900; cloudNoPack.currency = 100f;
            var r3 = Season2Migration.Merge(packMigrated, cloudNoPack, packLocal, out o);
            Check("replay, cloud newer without the pack: the pack's 850 is kept (balance not reduced), ledger holds it",
                  o.usedS1Backup && r3.currency + 0.5f >= packMigrated.currency && r3.iapDustPurchases.Contains(x));
            var r3b = Season2Migration.Merge(r3, cloudNoPack, null, out o);
            Check("replay: a second sync with that cloud save changes nothing", Mathf.Approximately(r3b.currency, r3.currency));
        }
        finally { SeasonConfig.OverrideRunningVersionCodeForTests(null); }
    }
}
