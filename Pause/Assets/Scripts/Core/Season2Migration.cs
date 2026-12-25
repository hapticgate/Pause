using System;
using System.Collections.Generic;
using UnityEngine;

// The one-time season reset (SeasonConfig, docs/season-2-boards.md, docs/season-3-board.md). It ran for Season 2 and runs
// again for Season 3 (1.5.0): the class keeps its Season 2 name, everything below reads "Season 1" as "the season
// before the current one" (a Season 2 save in 1.5.0) and "Season 2" as the current season (Season 3).
//
// SEASON 3. Same rules, one difference in the refund (SeasonRefund): real-money star dust spent (IapDustLedger, the packs
// bought since the last reset) comes back at 100%, the rest of the spend at 65% rounded down. The reset is journaled
// (RunAtBoot: the pre-reset save and a pending mark go to disk first) so a crash mid-reset replays it and never pays
// twice. "Refund granted" is refundedSeason >= CurrentSeason (season2Refunded is Season 2's and stays set). Everything
// real money bought is kept, exactly as in Season 2.
//
// WHO. Only progress that is still in Season 1: a save whose last-run version code is below
// SeasonConfig.Season3VersionCode (Season 2: Season2VersionCode), or that has no version marker at all (every existing player: the marker is new)
// but does have save data (HasData: real progress, or at least the finished tutorial). A save at or above the
// threshold, or already stamped Season 2, is untouched. A fresh install (no save data) is only stamped Season 2:
// no refund, no popup.
//
// WHAT RESETS (ResetToStock) -- everything bought with star dust goes back to stock, and the scoreboard records go:
//   ships           every dust ship; the starter stays (it is free)
//   hull skins      every bought colour and Special, Paragon's included (they cost 50,000 dust each); the weapon
//                   level, skin hearts and drone slots follow the skins, so they go back to stock with them
//   equipped        the flown ship goes back to the starter (Paragon stays flown if it was), every skin to Stock
//   boosters        Dust x2, Hazard Clear, Homing Atoms, Atom Rush: bought / used counters to 0 (nothing held)
//   scores          best score (and the legacy speed field), the leaderboard bests / queues / submitted marks, the shared-board
//                   queue and cache (NewBestReset.Keys); the store boards are NEW ids (board generation 3)
//   atlas log           (ResetAtlasLog / WipeLocalAtlasLog) every discovery (enemies, elites, bosses, hazards, pickups, atoms,
//                   songs heard, backdrops seen), its NEW marks and tab dots, the killed-by / hurt-by tallies, the
//                   combo (fusion) log and the last-stand replay (it is the kill cam of a best score, which resets)
//   worlds          (ResetWorlds) the journey starts again from Space, as on a fresh install: worlds reached, the
//                   world a run resumes in and the START WORLD pick (with its one-time hint). What reads worlds
//                   reached re-locks with it: the START WORLD setting (unlocked once Frost is reached), the atlas log's
//                   Worlds entries and the portal, the title screen's backdrop worlds, and each planetfall plays as
//                   a first arrival again. No world or world unlock is sold for real money, so nothing here is kept.
//   tutorial        (ResetTutorial) the tutorial flag and, on the device, every first-time hint bit: a returning
//                   pilot's next TAP TO START plays the cold open (ColdOpen) and the first runs name everything again
//                   (FirstTimeHints), as on a fresh install. The First Flight achievement stays unlocked.
// WHAT IS KEPT -- real-money purchases, and what is not progress:
//   star dust balance (+ the refund), Paragon (IAP), Remove Ads (IAP), dust-pack purchase tokens (IAP),
//   achievements (unlocks, claims, counters, and their tab's "seen" marks; a "world reached" achievement stays
//   unlocked), play time, settings, sign-in and account links, the shared-board sharing switch and name.
//   Atlas Log entries that are not discovery records but read live progress follow that progress: the Ships entries
//   (ships owned: the starter and Paragon after the reset), the Worlds entries (worlds reached, reset with them),
//   the Pilot's Log (always open). The atlas log reward marks (codexPaid,
//   codexBackPaid) are kept too: they are what stops an entry paying its star dust twice, so rediscovering an
//   entry in Season 2 pays nothing again (an entry discovered but never collected can be collected once found again).
//   The real-money dust ledger (IapDustLedger: one entry per dust-pack purchase, Android and iOS) is kept whole, so
//   iapDustLifetime is unchanged; the reset only moves iapResetSeason to this season, which zeroes iapDustSinceReset.
//
// REFUND. The game keeps no reliable lifetime "dust spent" total (the achievement counter misses boosters, purchases
// made outside the menus and everything bought before it existed), so it is computed from what the save owns:
//   spent  = sum over owned dust ships of shopingShips.Prices[id]          (starter and Paragon cost 0)
//          + sum over owned skins of ShipSkins.PriceOf(id, skin)          (first colour 50, Paragon 50,000)
//          + Boosters bought x price: (Dust x2 legacy + 5 min) x 600 + Hazard Clear x 200
//                                     + (Homing legacy + 5 min) x 1,000 + Atom Rush x 500
//   refund = floor(spent x 65 / 100), added to the current balance.
// Today's price tables are used.
//
// REAL-MONEY DUST. The refund is min(spent, iapDustSinceReset) at 100% and the rest of the spend (earned dust, the
// dust offer's bonus included) at SeasonConfig.EarnedRefundPercent: SeasonRefund.For(s) (= Lines(SpentOf(s).Total,
// s.IapDustSinceReset, SeasonConfig.EarnedRefundPercent)), shown line by line (Season2Popup.ShowBreakdown); then
// iapResetSeason moves to the new season (ResetToStock does) so the next season counts its own packs from zero.
//
// ONCE. The device keeps season / lastVersionCode / s2Refunded keys, and the cloud save carries them
// (ProgressSnapshot). The cloud merge (Merge, from CloudSync.Reconcile) handles a Season 1 save meeting Season 2:
//   both Season 1 (or a fresh device restoring a Season 1 cloud save)  merge as Season 1, then migrate once
//   Season 2 + Season 1, refund already granted   Season 2 wins the economy and the scores; the Season 1 side only
//                                                 adds what is kept (atlas log, achievements, worlds, IAP); no refund
//   this device migrated its own Season 1 save at launch, and the account's cloud save is still Season 1
//                                                 the Season 1 merge it would have had is replayed on top (dust the
//                                                 cloud side earned or spent, and 65% of what only it owned)
//   Season 2 that never had Season 1 data + a Season 1 account save   separate histories: both balances, one refund
// season2Refunded is merged by OR and never cleared, so the refund is granted once per account.
public static class Season2Migration
{
    const string Tag = "[Season2] ";

    // Synced (ProgressSnapshot: season, lastVersionCode, season2Refunded).
    public const string SeasonKey = "season_current";
    public const string LastVersionKey = "season_lastVersionCode";
    public const string RefundedKey = "season_s2Refunded";
    // The season of the last refund this account was paid (max-merged): RefundedKey is Season 2's mark and stays set.
    public const string RefundedSeasonKey = "season_refundedSeason";
    // Device-local.
    public const string PopupPendingKey = "season_s2PopupPending";
    public const string PopupAmountKey = "season_s2PopupAmount";
    public const string S1BackupKey = "season_s1Backup";
    public const string S1BackupAccountKey = "season_s1BackupAccount";
    // 1 from the moment the reset's journal is on disk until the reset has finished (RunAtBoot).
    public const string PendingKey = "season_migrationPending";
    // Device-local, NEVER written from a cloud save: the season THIS device itself booted into (StampDevice: after its own reset, or
    // as a fresh install). SeasonKey alone cannot say that: every build since Season 2 raises it from the account's cloud save
    // (ProgressSnapshot.Apply), so an older build on a second phone that read the account's Season 3 save was stamped Season 3
    // without ever being reset, and this build then skipped its reset for good (its old purchases, scores and atlas log stayed).
    public const string DeviceSeasonKey = "season_deviceSeason";
    // Device-local: 1 from the moment RunAtBoot finds such a cloud-made stamp until the reset it owes has finished. Written before
    // anything else, so a launch that dies part-way (before or after the journal) still owes the reset on the next one, and a key
    // another system writes later in that launch (the shared board's stamp below) cannot pass for proof.
    public const string CloudStampedKey = "season_cloudStamped";

    public static readonly string[] AllKeys =
    {
        SeasonKey, LastVersionKey, RefundedKey, RefundedSeasonKey, PopupPendingKey, PopupAmountKey, S1BackupKey, S1BackupAccountKey, PendingKey,
        DeviceSeasonKey, CloudStampedKey,
    };

    // This device went through the current season's boot itself (reset or fresh install).
    // SEASON 3 ONLY, FOR THE 1.5 DEVELOPMENT BUILDS (they have no DeviceSeasonKey): such a build is known by the shared board's
    // device-local season stamp (SharedLeaderboardService.MigrateBoardSeason, at Install, after RunAtBoot), which no released
    // build before 2.0.0 writes and no cloud save carries. It is a tester's allowance, not proof of a reset (the 1.5 builds of
    // 2026-12-14..20 wrote it while still on Season 2 rules): it errs toward NOT resetting a test phone twice. Remove it with the
    // next season (a season that keeps BoardSeason would make it true on every device).
    public static bool DeviceBootedThisSeason
    {
        get
        {
            if (PlayerPrefs.GetInt(CloudStampedKey, 0) != 0) return false;   // (its reset is owed: nothing written since counts)
            if (PlayerPrefs.GetInt(DeviceSeasonKey, 0) >= SeasonConfig.CurrentSeason) return true;
            return SeasonConfig.CurrentSeason == 3 && PlayerPrefs.GetInt(SharedLeaderboardService.BoardSeasonKey, 0) >= SeasonConfig.BoardSeason;
        }
    }

    // ---------------------------------------------------------------- what the save spent

    public struct Spent
    {
        public long ships, skins, boosters, limitBreak;
        public long Total { get { return ships + skins + boosters + limitBreak; } }
        public long Refund { get { return Total * SeasonConfig.RefundPercent / 100; } }   // whole dust, rounded down
    }

    static long Whole(float price) { return price > 0f ? (long)Math.Round(price) : 0L; }

    public static Spent SpentOf(ProgressSnapshot s)
    {
        var spent = new Spent();
        if (s == null) return spent;
        foreach (int id in new HashSet<int>(s.boughtShips ?? new int[0]))
            spent.ships += Whole(ProgressMerge.ShipDustPrice(id));
        foreach (int code in new HashSet<int>(s.ownedSkins ?? new int[0]))
            spent.skins += Whole(ShipSkins.PriceOf(code / ProgressSnapshot.SkinCode, code % ProgressSnapshot.SkinCode));
        spent.boosters = (long)(Math.Max(0, s.boostDustBought) + Math.Max(0, s.boostDustBought5m)) * Whole(Boosters.DustBoosterPrice)
                       + (long)Math.Max(0, s.boostClearBought) * Whole(Boosters.HazardClearPrice)
                       + (long)(Math.Max(0, s.boostHomingBought) + Math.Max(0, s.boostHomingBought5m)) * Whole(Boosters.HomingPrice)
                       + (long)Math.Max(0, s.boostRushBought) * Whole(Boosters.AtomRushPrice)
                       + (long)Math.Max(0, s.boostHaulBought) * Whole(Boosters.ChestHaulPrice)
                       + (long)Math.Max(0, s.boostFindsBought) * Whole(Boosters.RareFindsPrice);
        // Limit-break steps (1.3.0; a Season 1 save has none, so Season 2's refund is unchanged): the next reset takes
        // them back with the colours (ResetToStock), so their ladder cost is part of what it refunds.
        var hearts = ProgressSnapshot.LimitCounts(s.limitHearts);
        var drones = ProgressSnapshot.LimitCounts(s.limitDrones);
        var broken = new HashSet<int>(hearts.Keys);
        broken.UnionWith(drones.Keys);
        foreach (int id in broken)
        {
            int h, d;
            hearts.TryGetValue(id, out h); drones.TryGetValue(id, out d);
            spent.limitBreak += Whole(ShipLimitBreak.CostOf(id, h, d));
        }
        return spent;
    }

    // The refund of a reset: real-money dust spent at 100%, the rest of the spend at SeasonConfig.EarnedRefundPercent (65),
    // rounded down (SeasonRefund.For). A save with no IAP ledger entries (every Season 1 save) is exactly Season 2's
    // floor(spent x 65 / 100).
    public static long RefundFor(ProgressSnapshot s) { return SeasonRefund.For(s).Total; }

    // ---------------------------------------------------------------- which season a save is in

    // Save data worth migrating (a fresh install has none).
    public static bool HasData(ProgressSnapshot s) { return s != null && (s.HasProgress() || s.hasDoneTut); }

    // The season the save is in. An older build that rewrites a Season 2 blob drops the new fields but keeps
    // leaderboardSeason (max-merged since 2026-11-26), so the board generation still marks it Season 2.
    public static int EffectiveSeason(ProgressSnapshot s)
    {
        if (s == null) return SeasonConfig.CurrentSeason;
        // iapResetSeason is the season of the last reset and is max-merged by every build that has the IAP ledger, so it
        // still marks a save as reset after an older build rewrote the blob and dropped `season`.
        if (s.season >= SeasonConfig.CurrentSeason || s.iapResetSeason >= SeasonConfig.CurrentSeason) return SeasonConfig.CurrentSeason;
        // An explicit older season stamp beats the version heuristic: a tester's pre-reset 1.5.0 build (season 2, version
        // code 10042) has not been reset. Only a blob with no season field at all falls back to the version code.
        if (s.season > 0) return SeasonConfig.CurrentSeason - 1;
        if (s.lastVersionCode >= SeasonConfig.Season3VersionCode) return SeasonConfig.CurrentSeason;
        return SeasonConfig.CurrentSeason - 1;
    }

    public static bool IsBehind(ProgressSnapshot s) { return HasData(s) && EffectiveSeason(s) < SeasonConfig.CurrentSeason; }

    // The account's refund is known to be granted. A Season 2 marker that survived only through an older build's
    // rewrite (season field gone, board generation kept) counts as granted: only a Season 2 build stamps it.
    public static bool RefundSettled(ProgressSnapshot s)
    {
        if (s == null) return false;
        // season2Refunded is Season 2's mark and stays true forever: only refundedSeason says THIS season's refund was paid.
        // iapResetSeason is evidence too: an older build that rewrote the blob keeps it but drops refundedSeason.
        return s.refundedSeason >= SeasonConfig.CurrentSeason || s.iapResetSeason >= SeasonConfig.CurrentSeason
               || (s.season < SeasonConfig.CurrentSeason && EffectiveSeason(s) >= SeasonConfig.CurrentSeason);
    }

    // ---------------------------------------------------------------- the migration (pure, on a snapshot)

    // Everything bought with star dust back to stock, scores cleared, stamped Season 2. No refund, balance untouched.
    public static void ResetToStock(ProgressSnapshot s)
    {
        var ships = new SortedSet<int> { ShipId.Starter };
        foreach (int id in s.boughtShips ?? new int[0])
            if (PremiumShips.IsPremium(id)) ships.Add(id);   // real money: kept
        s.boughtShips = new List<int>(ships).ToArray();
        s.spawnShip = PremiumShips.IsPremium(s.spawnShip) && ships.Contains(s.spawnShip) ? s.spawnShip : ShipId.Starter;
        s.ownedSkins = new int[0];
        s.equippedSkins = new int[0];
        // ... and the limit-break steps bought on top of them (else they would sit dormant, unrefunded, and come back
        // free with the colours)
        s.limitHearts = new int[0];
        s.limitDrones = new int[0];
        s.boostDustBought = s.boostDustBought5m = s.boostDustUsedMs = 0;
        s.boostClearBought = s.boostClearUsed = 0;
        s.boostHomingBought = s.boostHomingBought5m = s.boostHomingUsedMs = 0;
        s.boostRushBought = s.boostRushUsed = 0;
        s.boostHaulBought = s.boostHaulUsed = s.boostFindsBought = s.boostFindsUsed = 0;
        s.ClearRecords();
        ResetAtlasLog(s);
        ResetWorlds(s);
        ResetTutorial(s);
        s.scoreSystemVersion = Math.Max(s.scoreSystemVersion, NewBestReset.CurrentScoreSystem);
        s.leaderboardSeason = Math.Max(s.leaderboardSeason, SeasonConfig.LeaderboardGeneration);
        s.iapResetSeason = Math.Max(s.iapResetSeason, SeasonConfig.CurrentSeason);   // iapDustSinceReset to 0, lifetime kept
        Stamp(s);
    }

    // The atlas log's discovery records back to a fresh install's. The reward marks and the achievement tab's acks stay
    // (see the header). In a cross-season merge the Season 1 side goes through this first, so it adds nothing back.
    // The one thing it ADDS is the Season 1 proof of the songs this save had paid (AtlasLogPayout: LEGACY MARKS): `s` is a
    // Season 1 save at this moment, so every bare song mark in it is a Season 1 payment, and saying so here -- in the
    // save, which the cloud carries -- is what lets those songs be collected once in Season 2 on any device, while a
    // bare mark without the proof (a song collected in Season 2 by 1.2.0) never pays again.
    public static void ResetAtlasLog(ProgressSnapshot s)
    {
        var paid = new HashSet<string>(s.codexPaid ?? new string[0]);
        if (AtlasLogPayout.AddSeason1Proof(paid, s.codexPaid)) s.codexPaid = ProgressSnapshot.IdList(paid);
        s.codexSeen = new string[0];
        s.codexNew = new string[0];
        s.codexNewAck = Array.FindAll(s.codexNewAck ?? new string[0],
                                      id => id != null && id.StartsWith(AtlasLog.AchievementAckPrefix, StringComparison.Ordinal));
        s.codexKilled = "";
        s.codexHurt = "";
        s.fusionLog = "";
        s.droneLog = "";   // the Atlas Log DRONES page: levels reached per drone type are discovery records like the combo log
    }

    // Back to Space, the fresh-install world state. In a cross-season merge the Season 1 side goes through this first,
    // so its worlds (merged by max) never come back.
    public static void ResetWorlds(ProgressSnapshot s)
    {
        s.highestWorld = 0;
        s.currentWorld = 0;
        s.startWorld = 0;
        // the planet-skip masks too (reached / skipped worlds), else a world reached last season can be skipped as new; the
        // lifetime skip count and the one-time skip reward stay
        s.reachedWorlds = 0;
        s.skippedWorlds = 0;
    }

    // The tutorial is not done: the next TAP TO START plays the cold open again (ColdOpen.Due). In a cross-season merge
    // the Season 1 side goes through this first, so its flag (merged by OR) never comes back. The first-time hint bits
    // ride the save since 2026-12-14 (merged by max): they go too, and RunAtBoot and AfterReconcile clear the device's.
    public static void ResetTutorial(ProgressSnapshot s)
    {
        s.hasDoneTut = false;
        if (s.counters == null) return;
        var hints = new HashSet<string>(FirstTimeHints.AllKeys());
        hints.UnionWith(PullBackHint.AllKeys);
        s.counters = Array.FindAll(s.counters, c => c.key == null || !hints.Contains(c.key));
    }

    // Reset to stock and add the refund (65% of everything spent, rounded down). Returns the refund.
    public static long Migrate(ProgressSnapshot s)
    {
        long refund = RefundFor(s);
        ResetToStock(s);
        s.currency = Mathf.Max(0f, s.currency) + refund;
        MarkRefunded(s);
        return refund;
    }

    // This season's refund was granted: never cleared, merged by max / OR, so no device and no merge pays it twice.
    static void MarkRefunded(ProgressSnapshot s)
    {
        s.season2Refunded = true;
        s.refundedSeason = Math.Max(s.refundedSeason, SeasonConfig.CurrentSeason);
    }

    static void Stamp(ProgressSnapshot s)
    {
        s.season = Math.Max(s.season, SeasonConfig.CurrentSeason);
        s.lastVersionCode = Math.Max(s.lastVersionCode, SeasonConfig.RunningVersionCode);
        s.leaderboardSeason = Math.Max(s.leaderboardSeason, SeasonConfig.LeaderboardGeneration);
    }

    public static ProgressSnapshot Clone(ProgressSnapshot s)
    {
        return s == null ? null : JsonUtility.FromJson<ProgressSnapshot>(s.ToJson());
    }

    // ---------------------------------------------------------------- cloud merge across seasons

    public struct MergeOutcome
    {
        public bool migrated;       // Season 1 progress was migrated with a refund in this merge (show the message)
        public long refund;         // dust granted by this merge
        public bool usedS1Backup;   // the device's pre-migration save was replayed
        public string rule;
    }

    // CloudSync.Reconcile's merge. `localS1` is this device's own Season 1 save as it was before the launch-time
    // migration (LoadS1Backup), or null. Same-season saves merge exactly as before (ProgressMerge.Merge).
    public static ProgressSnapshot Merge(ProgressSnapshot local, ProgressSnapshot cloud, ProgressSnapshot localS1, out MergeOutcome outcome)
    {
        outcome = new MergeOutcome { rule = "same season" };
        if (local == null && cloud == null) return null;
        // This device's Season 1 backup proves which songs its Season 1 save had paid: the proof goes into the local side
        // (and so into the merged save the account gets) before anything is compared (AtlasLogPayout: LEGACY MARKS).
        if (localS1 != null && local != null)
        {
            var paid = new HashSet<string>(local.codexPaid ?? new string[0]);
            if (AtlasLogPayout.AddSeason1Proof(paid, localS1.codexPaid)) local.codexPaid = ProgressSnapshot.IdList(paid);
        }
        if (local == null || cloud == null)
        {
            var only = local ?? cloud;
            if (!IsBehind(only)) return only;
            var restored = Clone(only);
            outcome.refund = Migrate(restored);
            outcome.migrated = true;
            outcome.rule = "season 1 restore";
            return restored;
        }

        bool behindLocal = IsBehind(local), behindCloud = IsBehind(cloud);
        if (!behindLocal && !behindCloud) return ProgressMerge.Merge(local, cloud);

        var current = behindLocal ? cloud : local;
        var old = behindLocal ? local : cloud;
        // A settled save with nothing left to show (zero dust, no tutorial) is still a reset save, not a fresh device.
        if ((behindLocal && behindCloud) || (!HasData(current) && !RefundSettled(current)))
        {
            // One Season 1 account (or a fresh device restoring it): merge it as Season 1, then migrate it once.
            var m1 = ProgressMerge.Merge(local, cloud);
            outcome.refund = Migrate(m1);
            outcome.migrated = true;
            outcome.rule = behindLocal && behindCloud ? "both season 1" : "season 1 restore";
            return m1;
        }

        // Season 2 progress meets Season 1 progress: Season 2 owns the economy, the selections and the scores.
        var stripped = Clone(old);
        ResetToStock(stripped);
        var m = behindLocal ? ProgressMerge.Merge(stripped, current) : ProgressMerge.Merge(current, stripped);
        // Real-money packs only the Season 1 side was granted (ProgressMerge.PackDustMissing) are not lost.
        float packs = ProgressMerge.PackDustMissing(current, old);
        m.currency = current.currency + packs;
        m.spawnShip = current.spawnShip;
        m.startWorld = current.startWorld;
        m.currentWorld = Math.Min(current.currentWorld, m.highestWorld);
        m.equippedSkins = (int[])(current.equippedSkins ?? new int[0]).Clone();
        m.CopyRecordsFrom(current);

        if (localS1 != null && !behindLocal)
        {
            // This device migrated its own Season 1 save at launch, before the account's (still Season 1) cloud save
            // was read. Replay the Season 1 merge that save would have had: the cloud side's dust (earned or spent)
            // and 65% of what only the cloud side owned. Both are deltas, so the launch refund is not paid twice.
            // Packs: the delta already holds the cloud side's when its balance won the replay, else they are added.
            var s1 = ProgressMerge.Merge(localS1, old, false);
            long topUp = Math.Max(0L, RefundFor(s1) - RefundFor(localS1));
            float dust = s1.currency - localS1.currency;
            bool cloudWon = ProgressMerge.CloudWins(localS1, old);
            // The cloud balance won: it does not hold the packs only this device was granted, but the merged ledger will, so
            // their dust is added back here (else it is subtracted from the delta and never restored by a later sync).
            if (cloudWon) dust += ProgressMerge.PackDustMissing(old, localS1);
            float replayPacks = cloudWon ? 0f : packs;
            m.currency = Mathf.Max(0f, current.currency + replayPacks + dust + topUp);
            outcome.refund = topUp;
            outcome.migrated = topUp > 0;
            outcome.usedS1Backup = true;
            outcome.rule = "season 1 cloud replayed onto this device's migration";
        }
        else if (RefundSettled(current))
        {
            outcome.rule = "season 2 wins (refund already granted)";
        }
        else
        {
            // Season 2 progress that never had Season 1 data (a new device played before signing in) and an
            // account whose save is still Season 1: separate histories, so both balances, and the one refund.
            long pay = RefundFor(old);
            m.currency = Mathf.Max(0f, current.currency) + Mathf.Max(0f, old.currency) + pay;
            MarkRefunded(m);
            outcome.refund = pay;
            outcome.migrated = true;
            outcome.rule = "separate histories";
        }
        Stamp(m);
        return m;
    }

    // ---------------------------------------------------------------- launch

    public enum BootResult { AlreadyCurrent, FreshInstall, Migrated }

    // Runs once per launch before anything reads progress for the leaderboards or the cloud
    // (LeaderboardRunTracker.Init, BeforeSceneLoad). Migrates this device's Season 1 save at most once.
    public static BootResult RunAtBoot()
    {
        int season = PlayerPrefs.GetInt(SeasonKey, 0);
        int last = PlayerPrefs.GetInt(LastVersionKey, 0);
        bool resumed = PlayerPrefs.GetInt(PendingKey, 0) != 0;
        // the explicit season stamp decides; the version code only stands in when there is none (Season 1 devices)
        bool already = season > 0 ? season >= SeasonConfig.CurrentSeason : last >= SeasonConfig.Season3VersionCode;
        // ... and only when this device made that stamp itself: one that arrived with the account's cloud save (an older build on this
        // phone read a Season 3 save) is not a reset (DeviceSeasonKey)
        bool owed = PlayerPrefs.GetInt(CloudStampedKey, 0) != 0;
        bool stampedByCloud = owed || (already && !DeviceBootedThisSeason);
        if (stampedByCloud && !owed)
        {
            Debug.Log(Tag + "season " + season + " stamp came with the cloud save, this device was never reset: resetting it now");
            PlayerPrefs.SetInt(CloudStampedKey, 1);   // (on disk before anything can throw: the reset stays owed across a failed launch)
            PrefsSaver.SaveNow();
        }
        already &= !stampedByCloud;
        if (!resumed && already)
        {
            StampDevice();
            return BootResult.AlreadyCurrent;
        }

        // CRASH SAFETY. The reset is journaled: the pre-reset save (the same copy the cloud merge replays later) and a
        // pending mark are written to disk FIRST. Everything after is computed from that copy and applied as absolute
        // values, so a launch that dies at any point after the journal runs the same reset again and ends in the same
        // state (the refund is computed from the journal, never from a half-reset save, so it is neither lost nor paid
        // twice). The pending mark goes in the same save as the final stamp.
        ProgressSnapshot before = null;
        if (resumed && ProgressSnapshot.TryParse(PlayerPrefs.GetString(S1BackupKey, ""), out before) != ProgressSnapshot.ParseResult.Ok)
            before = null;
        if (before == null)
        {
            var local = ProgressSnapshot.Capture(CloudSync.LocalSavedAt());
            local.season = 0;   // no marker on the device: not in this season (Capture defaults a missing key to the current season)
            if (!HasData(local))
            {
                PlayerPrefs.DeleteKey(PendingKey);
                PlayerPrefs.DeleteKey(CloudStampedKey);   // (nothing to reset: nothing is owed)
                StampDevice();
                PrefsSaver.SaveNow();
                Debug.Log(Tag + "fresh install: stamped season " + SeasonConfig.CurrentSeason + ", nothing to migrate.");
                return BootResult.FreshInstall;
            }
            before = Clone(local);
            PlayerPrefs.SetString(S1BackupKey, before.ToJson());
            PlayerPrefs.SetString(S1BackupAccountKey, PlayerPrefs.GetString(CloudSync.LastAccountKey, ""));
            PlayerPrefs.SetInt(PendingKey, 1);
            PrefsSaver.SaveNow();
            if (TestCrashAfterJournal != null) TestCrashAfterJournal();
        }
        else Debug.Log(Tag + "resuming a reset that was interrupted: replaying it from its journal");

        var after = Clone(before);
        // The refund is the account's, once. A cloud-stamped phone (above) is only reset to stock, never refunded: its stamp can only
        // have come from the account's save after another phone's reset, which settled the refund (or had nothing to refund), and
        // that account save is merged in at the next sync. (The decision rides CloudStampedKey, so a resumed reset makes the same one.)
        long refund = 0;
        if (stampedByCloud) ResetToStock(after); else refund = Migrate(after);
        after.Apply();
        WipeLocalScores();
        WipeLocalAtlasLog();
        PlayerPrefs.DeleteKey(PlayerStartWorld.HintKey);   // the START WORLD hint shows again when it unlocks again
        WipeLocalTutorial();
        PlayerPrefs.SetInt(RefundedKey, 1);
        PlayerPrefs.SetInt(RefundedSeasonKey, SeasonConfig.CurrentSeason);
        StampDevice();
        FlagPopup(refund, false);
        PlayerPrefs.DeleteKey(PendingKey);
        PlayerPrefs.DeleteKey(CloudStampedKey);
        // The reset is not a player change: a device that was already dated keeps its old stamp, so the first cloud merge
        // does not see a "newer" balance (the freshly reset one) and overwrite what another phone earned since.
        CloudSync.KeepLocalStamp();
        PrefsSaver.SaveNow();
        Log("migrated this device (last version " + (last > 0 ? last.ToString() : "unknown") + ")", before, after, refund);
        return BootResult.Migrated;
    }

    // Tests: runs right after the journal is on disk, to simulate the process dying there (throw from it).
    public static Action TestCrashAfterJournal;

    static void StampDevice()
    {
        if (PlayerPrefs.GetInt(SeasonKey, 0) < SeasonConfig.CurrentSeason) PlayerPrefs.SetInt(SeasonKey, SeasonConfig.CurrentSeason);
        if (PlayerPrefs.GetInt(DeviceSeasonKey, 0) < SeasonConfig.CurrentSeason) PlayerPrefs.SetInt(DeviceSeasonKey, SeasonConfig.CurrentSeason);
        int running = SeasonConfig.RunningVersionCode;
        if (PlayerPrefs.GetInt(LastVersionKey, 0) < running) PlayerPrefs.SetInt(LastVersionKey, running);
        PrefsSaver.MarkDirty();
    }

    // The device's own score records (not in the cloud save): local bests, the native and shared queues, submitted
    // marks and caches. Pinned at 0 and stamped with the new board generation, so LeaderboardService.MigrateSeason
    // has nothing left to do and nothing from Season 1 is offered to a Season 2 board. The shared board's Season 1 row
    // stays on the server (tagged S1) until this device's first Season 2 upload replaces it.
    public static void WipeLocalScores()
    {
        foreach (string k in NewBestReset.Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt(LeaderboardService.NormalBestKey, 0);
        PlayerPrefs.SetInt(LeaderboardService.BoostedBestKey, 0);
        PlayerPrefs.SetInt(LeaderboardService.SeasonKey, SeasonConfig.LeaderboardGeneration);
        PlayerPrefs.SetInt(NewBestReset.FlagKey, NewBestReset.CurrentScoreSystem);
        PrefsSaver.MarkDirty();
    }

    // The atlas log records Apply cannot lower (the tallies merge by max with the device's) and the device-only ones:
    // the killed-by / hurt-by tallies, the combos' unseen dot and the last-stand replay. Discoveries and NEW marks
    // were already overwritten by Apply. In-memory copies are dropped so nothing writes the old sets back.
    public static void WipeLocalAtlasLog()
    {
        PlayerPrefs.DeleteKey(DamageLog.KilledKey);
        PlayerPrefs.DeleteKey(DamageLog.HurtKey);
        PlayerPrefs.DeleteKey(FusionDiscoveryStore.UnseenKey);
        DroneDiscoveryStore.Clear();
        KillCamArchive.Clear();
        DamageLog.Reload();
        FusionDiscoveryStore.Reload();
        AtlasLog.OnExternalChange();
        PrefsSaver.MarkDirty();
    }

    // The tutorial on this device: the flag (Apply already removed it; a developer-mode override keeps its own copy)
    // and every first-time hint bit, which no snapshot carries. The cold open and the hints play again.
    public static void WipeLocalTutorial()
    {
        if (!DeveloperUnlocks.Enabled) PlayerPrefs.DeleteKey(ProgressSnapshot.TutorialKey);
        FirstTimeHints.ResetAll();
        PrefsSaver.MarkDirty();
    }

    // ---------------------------------------------------------------- the device's Season 1 backup

    // This device's pre-migration Season 1 save, if it belongs to `accountId` (or to no account yet).
    public static ProgressSnapshot LoadS1Backup(string accountId)
    {
        string json = PlayerPrefs.GetString(S1BackupKey, "");
        if (string.IsNullOrEmpty(json)) return null;
        string owner = PlayerPrefs.GetString(S1BackupAccountKey, "");
        if (owner.Length > 0 && owner != (accountId ?? "")) return null;
        ProgressSnapshot s;
        if (ProgressSnapshot.TryParse(json, out s) != ProgressSnapshot.ParseResult.Ok) return null;
        s.season = 0;
        return s;
    }

    public static void ClearS1Backup()
    {
        // what the backup proves about the songs paid in Season 1 goes into the paid list (and the next cloud save) first
        try { AtlasLog.KeepSeason1SongProof(); }
        catch (Exception e) { Debug.LogException(e); }
        PlayerPrefs.DeleteKey(S1BackupKey);
        PlayerPrefs.DeleteKey(S1BackupAccountKey);
    }

    // CloudSync, after a reconcile was applied.
    public static void AfterReconcile(MergeOutcome outcome, bool usedBackupSlot, bool switchedAccount = false)
    {
        // The pending message belongs to the account it was flagged for: after a switch it is replaced by the incoming
        // account's own (or dropped), never summed with it.
        if (switchedAccount)
        {
            PlayerPrefs.DeleteKey(PopupPendingKey);
            PlayerPrefs.DeleteKey(PopupAmountKey);
        }
        // The account's save has now been read once: the backup has done its job (or can no longer apply).
        if (usedBackupSlot) ClearS1Backup();
        if (outcome.migrated) FlagPopup(outcome.refund, true);
        // A Season 1 save migrated by the merge starts the tutorial again too (the merged flag was just applied): the
        // hints, which are device-only, go with it.
        if (outcome.migrated && !ColdOpen.Done) FirstTimeHints.ResetAll();
        if (outcome.migrated || outcome.usedS1Backup || outcome.rule != "same season")
            Debug.Log(Tag + "cloud merge: " + outcome.rule + ", refund +" + outcome.refund + ", balance now "
                      + Mathf.FloorToInt(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey, 0f)));
    }

    // ---------------------------------------------------------------- the message

    public static bool PopupPending { get { return PlayerPrefs.GetInt(PopupPendingKey, 0) != 0; } }

    public static long PopupAmount
    {
        get
        {
            long v;
            return long.TryParse(PlayerPrefs.GetString(PopupAmountKey, "0"), out v) ? Math.Max(0L, v) : 0L;
        }
    }

    // `add`: a second migration source in the same launch (the cloud merge after the launch migration) adds to the
    // amount the message will show; it is still one message.
    public static void FlagPopup(long amount, bool add)
    {
        long total = Math.Max(0L, amount) + (add && PopupPending ? PopupAmount : 0L);
        PlayerPrefs.SetInt(PopupPendingKey, 1);
        PlayerPrefs.SetString(PopupAmountKey, total.ToString());
        PrefsSaver.MarkDirty();
    }

    public static void PopupShown()
    {
        PlayerPrefs.DeleteKey(PopupPendingKey);
        PlayerPrefs.DeleteKey(PopupAmountKey);
        PrefsSaver.SaveNow();
    }

    // ---------------------------------------------------------------- developer tools

    // A made-up Season 1 save: three dust ships, Paragon (IAP), colours on two hulls and one on Paragon, boosters,
    // a best score, Remove Ads.
    public static ProgressSnapshot FakeOldSave()
    {
        return new ProgressSnapshot
        {
            season = 0,
            savedAtUtc = 1,
            currency = 1234f,
            boughtShips = new[] { ShipId.Starter, 2, 3, 5, PremiumShips.Paragon },
            spawnShip = 5,
            ownedSkins = new[] { 2 * ProgressSnapshot.SkinCode + 1, 2 * ProgressSnapshot.SkinCode + 2,
                                 3 * ProgressSnapshot.SkinCode + 1, PremiumShips.Paragon * ProgressSnapshot.SkinCode + 1 },
            equippedSkins = new[] { 2 * ProgressSnapshot.SkinCode + 2 },
            boostDustBought5m = 2, boostClearBought = 3, boostClearUsed = 1, boostRushBought = 1,
            bestScore = 45678, highestWorld = 3, currentWorld = 2, hasDoneTut = true, adFree = true,
            codexSeen = new[] { "music_ember" }, codexKilled = "unknown_source:2",
        };
    }

    // ---------------------------------------------------------------- logging

    static string Ids(int[] ids) { return "[" + string.Join(",", Array.ConvertAll(ids ?? new int[0], i => i.ToString())) + "]"; }

    public static string Describe(ProgressSnapshot before, ProgressSnapshot after, long refund)
    {
        var spent = SpentOf(before);
        return "dust " + Mathf.FloorToInt(before.currency) + " -> " + Mathf.FloorToInt(after.currency)
             + " (+" + refund + " = 100% of the real-money dust + " + SeasonConfig.EarnedRefundPercent + "% of the rest of " + spent.Total + " spent: ships " + spent.ships
             + ", skins " + spent.skins + ", boosters " + spent.boosters + ", limit break " + spent.limitBreak + ")"
             + "; ships " + Ids(before.boughtShips) + " -> " + Ids(after.boughtShips)
             + "; flown " + before.spawnShip + " -> " + after.spawnShip
             + "; skins " + (before.ownedSkins ?? new int[0]).Length + " -> " + (after.ownedSkins ?? new int[0]).Length
             + "; best score " + before.bestScore + " -> " + after.bestScore
             + "; worlds reached " + before.highestWorld + " -> " + after.highestWorld
             + "; atlas log " + (before.codexSeen ?? new string[0]).Length + " -> " + (after.codexSeen ?? new string[0]).Length
             + "; tutorial " + (before.hasDoneTut ? "done" : "new") + " -> " + (after.hasDoneTut ? "done" : "new")
             + "; boosters held " + (before.boostClearBought - before.boostClearUsed) + " clear / "
             + (before.boostRushBought - before.boostRushUsed) + " rush -> 0";
    }

    static void Log(string what, ProgressSnapshot before, ProgressSnapshot after, long refund)
    {
        Debug.Log(Tag + what + ": " + Describe(before, after, refund));
    }
}
