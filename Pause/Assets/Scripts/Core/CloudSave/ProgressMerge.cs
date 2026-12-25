using System;
using System.Collections.Generic;

// How a device's progress and its account's cloud save combine. This is the
// one place to change the rule.
//
//   bought ships                     union
//   HighestSpeed, BestScore,         max
//   highestWorld,
//   achievement/kill counters
//   HasDoneTut                       true if either side has it
//   owned hull skins                 union
//   limit break steps (per ship,     max per ship (ShipLimitBreak: hearts and drones apart);
//   limitHearts / limitDrones)       a step only the OTHER side has is paid for from the newer
//                                    balance (UnpaidPurchases), like a ship or a skin
//   atlas log discoveries               union
//   atlas log NEW markers                union of both sides' NEW, minus any entry
//                                    the other side already cleared (known there
//                                    and not NEW); acknowledged on either side
//                                    stays acknowledged
//   Remove Ads (adFree)              true if either side has it (never lost)
//   play time (playTimeSeconds)      max
//   randomUpgradesChoice             (old setting, carried only) the newer side's, unless never touched there
//   randomUpgradesStage              (old setting, carried only) max
//   upgradeQueueChoice               the newer side's, unless the player never touched it there
//   boosters (14 counters)           per counter the LARGER (never summed, never lowered):
//                                    dust-multiplier purchases, milliseconds of
//                                    boosted play spent, hazard-clear charges
//                                    bought, charges fired. Held = bought - used,
//                                    so a merge cannot duplicate a paid booster
//                                    (max, not sum) nor bring back a used one. A
//                                    purchase only the OTHER side knows is paid
//                                    for from the newer balance (UnpaidBoosters).
//   season markers                   season / lastVersionCode max, season2Refunded OR
//                                    (a Season 1 save meeting a Season 2 one: Season2Migration.Merge)
//   real-money dust ledger           purchases: set union by purchase id (IapDustLedger);
//                                    iapResetSeason: max
//   planet skips (PlanetSkip)       skipped / reached world masks: OR (a world is locked while
//                                    skipped and not reached); planetSkips: max; skipRewarded: OR
//   currency, first skip             plus PlanetSkip.FirstSkipDust when only the OTHER side was paid
//                                    the first-skip reward (SkipRewardMissing): the merged flag is set,
//                                    so it is paid exactly once and never lost to the newer balance
//   fusion log (COMBOS)              per fusion: larger count, larger best chain,
//                                    earlier first day (FusionDiscoveryStore.Merge)
//   ultimateMode (UltimateSettings)  the newer side's, unless it has none (0: a save from before 1.3.0),
//                                    then the other side's: a choice is never erased by an old save
//   currency, spawnShip,             from whichever side has the newer savedAtUtc (local wins a tie). A side with no
//   currentWorld, startWorld,        progress at all (HasProgress false: a fresh install) counts as savedAtUtc 0.
//   equipped skins
//   currency, economy                the newer side's balance, MINUS the price of every ship / skin owned only on the OTHER
//                                    side (purchases are unioned, so a ship bought on phone B would otherwise come back
//                                    with its dust refunded by newer phone A's old balance)
//   currency, real-money packs       plus the dust of every pack purchase in the OTHER side's IapDustLedger set and not in
//                                    the newer side's (PackDustMissing); the merged set is the union, so merging again
//                                    pays nothing. A newer side whose blob has no ledger field (an older build) gets no
//                                    top-up. Earned dust is unchanged.
//
// The result is stamped with the newer of the two timestamps.
public static class ProgressMerge
{
    public static ProgressSnapshot Merge(ProgressSnapshot local, ProgressSnapshot cloud)
    {
        return Merge(local, cloud, true);
    }

    // True when the cloud side's balance and selections win (it is newer; local wins a tie).
    public static bool CloudWins(ProgressSnapshot local, ProgressSnapshot cloud)
    {
        long localAt = local.HasProgress() ? local.savedAtUtc : 0;
        long cloudAt = cloud.HasProgress() ? cloud.savedAtUtc : 0;
        return cloudAt > localAt;
    }

    // `packTopUp` false: the balance without the real-money pack top-up (Season2Migration's replay, which takes a
    // balance delta and adds the packs itself).
    public static ProgressSnapshot Merge(ProgressSnapshot local, ProgressSnapshot cloud, bool packTopUp)
    {
        if (local == null) return cloud;
        if (cloud == null) return local;

        bool cloudNewer = CloudWins(local, cloud);
        var newer = cloudNewer ? cloud : local;

        var ships = new SortedSet<int>(local.boughtShips ?? new int[0]);
        ships.UnionWith(cloud.boughtShips ?? new int[0]);

        var skins = new SortedSet<int>(local.ownedSkins ?? new int[0]);
        skins.UnionWith(cloud.ownedSkins ?? new int[0]);

        var counters = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var side in new[] { local, cloud })
            foreach (var c in side.counters ?? new ProgressSnapshot.Counter[0])
            {
                if (string.IsNullOrEmpty(c.key)) continue;
                int existing;
                counters[c.key] = counters.TryGetValue(c.key, out existing) ? Math.Max(existing, c.value) : c.value;
            }
        var mergedCounters = new List<ProgressSnapshot.Counter>();
        foreach (var pair in counters) mergedCounters.Add(new ProgressSnapshot.Counter(pair.Key, pair.Value));

        string[] seen, fresh, acked;
        MergeAtlasLog(local, cloud, out seen, out fresh, out acked);

        var other = cloudNewer ? local : cloud;
        float currency = newer.currency - UnpaidPurchases(newer, other) + (packTopUp ? PackDustMissing(newer, other) : 0f) +
                         SkipRewardMissing(newer, other);
        if (currency < 0f) currency = 0f;

        int highestWorld = Math.Max(local.highestWorld, cloud.highestWorld);
        var result = new ProgressSnapshot
        {
            schemaVersion = ProgressSnapshot.CurrentSchemaVersion,
            savedAtUtc = Math.Max(local.savedAtUtc, cloud.savedAtUtc),
            currency = currency,
            spawnShip = newer.spawnShip,
            currentWorld = Math.Min(newer.currentWorld, highestWorld),
            startWorld = newer.startWorld,
            ultimateMode = UltimateSettings.MergeSync(newer.ultimateMode, other.ultimateMode),
            boughtShips = new List<int>(ships).ToArray(),
            highestSpeed = Math.Max(local.highestSpeed, cloud.highestSpeed),
            // A legacy score cannot resurrect a record reset for the new scoring system.
            bestScore = local.scoreSystemVersion == cloud.scoreSystemVersion ? Math.Max(local.bestScore, cloud.bestScore)
                : local.scoreSystemVersion > cloud.scoreSystemVersion ? local.bestScore : cloud.bestScore,
            scoreSystemVersion = Math.Max(local.scoreSystemVersion, cloud.scoreSystemVersion),
            leaderboardSeason = Math.Max(local.leaderboardSeason, cloud.leaderboardSeason),
            highestWorld = highestWorld,
            hasDoneTut = local.hasDoneTut || cloud.hasDoneTut,
            counters = mergedCounters.ToArray(),
            ownedSkins = new List<int>(skins).ToArray(),
            limitHearts = MergeLimit(local.limitHearts, cloud.limitHearts),
            limitDrones = MergeLimit(local.limitDrones, cloud.limitDrones),
            equippedSkins = (int[])(newer.equippedSkins ?? new int[0]).Clone(),
            codexSeen = seen,
            codexNew = fresh,
            codexNewAck = acked,
            codexPaid = MergePaid(local, cloud),
            codexBackPaid = local.codexBackPaid || cloud.codexBackPaid,
            codexKilled = DamageLog.MergeMax(local.codexKilled, cloud.codexKilled),
            codexHurt = DamageLog.MergeMax(local.codexHurt, cloud.codexHurt),
            fusionLog = FusionDiscoveryStore.Merge(local.fusionLog, cloud.fusionLog),
            droneLog = DroneDiscoveryStore.Merge(local.droneLog, cloud.droneLog),
            adFree = local.adFree || cloud.adFree,
            playTimeSeconds = PlayTime.Merge(local.playTimeSeconds, cloud.playTimeSeconds),
            randomUpgradesChoice = UpgradeQueue.MergeChoice(newer.randomUpgradesChoice, other.randomUpgradesChoice),
            upgradeQueueChoice = UpgradeQueue.MergeChoice(newer.upgradeQueueChoice, other.upgradeQueueChoice),
            randomUpgradesStage = Math.Max(local.randomUpgradesStage, cloud.randomUpgradesStage),
            boostDustBought = Math.Max(local.boostDustBought, cloud.boostDustBought),
            boostDustUsedMs = Math.Max(local.boostDustUsedMs, cloud.boostDustUsedMs),
            boostClearBought = Math.Max(local.boostClearBought, cloud.boostClearBought),
            boostClearUsed = Math.Max(local.boostClearUsed, cloud.boostClearUsed),
            boostHomingBought = Math.Max(local.boostHomingBought, cloud.boostHomingBought),
            boostHomingUsedMs = Math.Max(local.boostHomingUsedMs, cloud.boostHomingUsedMs),
            boostDustBought5m = Math.Max(local.boostDustBought5m, cloud.boostDustBought5m),
            boostHomingBought5m = Math.Max(local.boostHomingBought5m, cloud.boostHomingBought5m),
            boostRushBought = Math.Max(local.boostRushBought, cloud.boostRushBought),
            boostRushUsed = Math.Max(local.boostRushUsed, cloud.boostRushUsed),
            boostHaulBought = Math.Max(local.boostHaulBought, cloud.boostHaulBought),
            boostHaulUsed = Math.Max(local.boostHaulUsed, cloud.boostHaulUsed),
            boostFindsBought = Math.Max(local.boostFindsBought, cloud.boostFindsBought),
            boostFindsUsed = Math.Max(local.boostFindsUsed, cloud.boostFindsUsed),
            // Season markers: the later season, the newer writer, a refund granted on either side stays granted.
            // Merging across seasons (a Season 1 save into a Season 2 one) is Season2Migration.Merge's job; this
            // rule is for two saves of the same season.
            season = Math.Max(local.season, cloud.season),
            lastVersionCode = Math.Max(local.lastVersionCode, cloud.lastVersionCode),
            season2Refunded = local.season2Refunded || cloud.season2Refunded,
            refundedSeason = Math.Max(local.refundedSeason, cloud.refundedSeason),
            // Real-money dust: one entry per purchase id, so the union never counts a purchase twice nor drops one.
            iapDustPurchases = IapDustLedger.Union(local.iapDustPurchases, cloud.iapDustPurchases),
            iapResetSeason = Math.Max(local.iapResetSeason, cloud.iapResetSeason),
            // The Rez inventory: purchases by set union (a Rez bought on either device stays), spent count by max (a spent one stays spent).
            rezPurchases = RezStore.Union(local.rezPurchases, cloud.rezPurchases),
            rezUsed = Math.Max(local.rezUsed, cloud.rezUsed),
            skippedWorlds = local.skippedWorlds | cloud.skippedWorlds,
            reachedWorlds = local.reachedWorlds | cloud.reachedWorlds,
            skipRewarded = local.skipRewarded || cloud.skipRewarded,
            planetSkips = Math.Max(local.planetSkips, cloud.planetSkips),
        };
        return result;
    }

    // Star dust price of what `other` owns (ships and skins) that `newer` does
    // not: those purchases are kept by the union, so they must be paid for out
    // of newer's balance. Premium (real-money) ships have no dust price.
    public static float UnpaidPurchases(ProgressSnapshot newer, ProgressSnapshot other)
    {
        float total = 0f;
        var haveShips = new HashSet<int>(newer.boughtShips ?? new int[0]);
        foreach (int id in other.boughtShips ?? new int[0])
            if (!haveShips.Contains(id)) total += ShipDustPrice(id);
        var haveSkins = new HashSet<int>(newer.ownedSkins ?? new int[0]);
        foreach (int code in other.ownedSkins ?? new int[0])
            if (!haveSkins.Contains(code))
            {
                int id = code / ProgressSnapshot.SkinCode, skin = code % ProgressSnapshot.SkinCode;
                total += ShipSkins.PriceOf(id, skin);
            }
        return total + UnpaidBoosters(newer, other) + UnpaidLimitBreak(newer, other);
    }

    // Limit-break steps per ship: the larger count of the two sides (codes id * SkinCode + count, sorted by id).
    public static int[] MergeLimit(int[] a, int[] b)
    {
        var merged = ProgressSnapshot.LimitCounts(a);
        foreach (var pair in ProgressSnapshot.LimitCounts(b))
        {
            int have;
            merged[pair.Key] = merged.TryGetValue(pair.Key, out have) ? Math.Max(have, pair.Value) : pair.Value;
        }
        var ids = new List<int>(merged.Keys);
        ids.Sort();
        var codes = new List<int>();
        foreach (int id in ids) codes.Add(id * ProgressSnapshot.SkinCode + merged[id]);
        return codes.ToArray();
    }

    // The dust of the limit-break steps `other` bought that `newer` has not: the price ladders are per kind, so the cost of the
    // merged count less newer's own is exactly what those steps cost (ShipLimitBreak.CostOf).
    // Zero when newer's blob has no limit-break fields at all (a build before 1.3.0 rewrote it and dropped them): that
    // device merged the other side's balance, already net of the steps, so charging here would charge them again on
    // every such rewrite. The steps themselves are kept either way (MergeLimit).
    public static float UnpaidLimitBreak(ProgressSnapshot newer, ProgressSnapshot other)
    {
        float total = 0f;
        if (newer == null || other == null || newer.limitBreakUnknown) return 0f;
        var nh = ProgressSnapshot.LimitCounts(newer.limitHearts); var nd = ProgressSnapshot.LimitCounts(newer.limitDrones);
        var oh = ProgressSnapshot.LimitCounts(other.limitHearts); var od = ProgressSnapshot.LimitCounts(other.limitDrones);
        var ids = new HashSet<int>(oh.Keys);
        ids.UnionWith(od.Keys);
        foreach (int id in ids)
        {
            int h0, d0, h1, d1;
            nh.TryGetValue(id, out h0); nd.TryGetValue(id, out d0);
            oh.TryGetValue(id, out h1); od.TryGetValue(id, out d1);
            int h = Math.Max(h0, h1), d = Math.Max(d0, d1);
            if (h > h0 || d > d0) total += ShipLimitBreak.CostOf(id, h, d) - ShipLimitBreak.CostOf(id, h0, d0);
        }
        return total;
    }

    // Real-money pack dust `other` was granted that `newer` never saw: the dust of each purchase id in other's
    // ledger set and not in newer's. Zero when newer's ledger is unknown (a blob from a build before the ledger).
    public static long PackDustMissing(ProgressSnapshot newer, ProgressSnapshot other)
    {
        if (newer == null || other == null || newer.iapLedgerUnknown) return 0;
        long total = 0;
        foreach (string e in IapDustLedger.Normalize(other.iapDustPurchases))
        {
            string id; int dust, season;
            if (IapDustLedger.TryParseEntry(e, out id, out dust, out season) && !IapDustLedger.ContainsId(newer.iapDustPurchases, id))
                total += dust;
        }
        return total;
    }

    // The first-skip reward (PlanetSkip) paid only on `other`: newer's balance never held it, so it is added once.
    public static float SkipRewardMissing(ProgressSnapshot newer, ProgressSnapshot other)
    {
        // (a blob from a build before 1.3.0 has no flag to say: its balance came from a merge that may hold the reward)
        if (newer == null || other == null || newer.planetSkipUnknown) return 0f;
        return other.skipRewarded && !newer.skipRewarded ? PlanetSkip.FirstSkipDust : 0f;
    }

    // Boosters bought only on `other` (more purchases than newer knows of): the max keeps them, so newer's balance pays for them.
    public static float UnpaidBoosters(ProgressSnapshot newer, ProgressSnapshot other)
    {
        return Math.Max(0, other.boostDustBought - newer.boostDustBought) * Boosters.DustBoosterPrice +
               Math.Max(0, other.boostClearBought - newer.boostClearBought) * Boosters.HazardClearPrice +
               Math.Max(0, other.boostHomingBought - newer.boostHomingBought) * Boosters.HomingPrice +
               Math.Max(0, other.boostRushBought - newer.boostRushBought) * Boosters.AtomRushPrice +
               Math.Max(0, other.boostHaulBought - newer.boostHaulBought) * Boosters.ChestHaulPrice +
               Math.Max(0, other.boostFindsBought - newer.boostFindsBought) * Boosters.RareFindsPrice +
               Math.Max(0, other.boostDustBought5m - newer.boostDustBought5m) * Boosters.DustBoosterPrice +
               Math.Max(0, other.boostHomingBought5m - newer.boostHomingBought5m) * Boosters.HomingPrice;
    }

    public static float ShipDustPrice(int id)
    {
        if (id <= shopingShips.StarterShip || id >= shopingShips.Prices.Length) return 0f;
        if (PremiumShips.IsPremium(id)) return 0f;
        return shopingShips.Prices[id];
    }

    // A collected unlock reward stays collected on every device: union.
    // Songs (AtlasLogPayout: LEGACY MARKS): a side that is in Season 2 and never had Season 1 progress settles its own
    // bare song marks as Season 2's BEFORE the union, so the other side's Season 1 proof of the same song (another
    // history of the account) cannot reopen what this side collected in Season 2.
    public static string[] MergePaid(ProgressSnapshot a, ProgressSnapshot b)
    {
        var all = SettledPaid(a);
        all.UnionWith(SettledPaid(b));
        return ProgressSnapshot.IdList(all);
    }

    static HashSet<string> SettledPaid(ProgressSnapshot s)
    {
        var paid = new HashSet<string>(s.codexPaid ?? new string[0]);
        if (s.season >= SeasonConfig.CurrentSeason && !Season2Migration.RefundSettled(s)) AtlasLogPayout.SettleNeverSeason1(paid);
        return paid;
    }

    // Atlas Log rules. An entry is CLEARED on a side when that side knows it
    // (discovered) and does not list it as NEW: the player opened it there (or
    // it predates the NEW markers), so it never comes back as NEW. Restored
    // discoveries are therefore not NEW: only entries a side itself lists as NEW
    // (and the other side has not cleared) stay NEW.
    public static void MergeAtlasLog(ProgressSnapshot a, ProgressSnapshot b,
        out string[] seen, out string[] fresh, out string[] acked)
    {
        var seenA = new HashSet<string>(a.codexSeen ?? new string[0]);
        var seenB = new HashSet<string>(b.codexSeen ?? new string[0]);
        var newA = new HashSet<string>(a.codexNew ?? new string[0]);
        var newB = new HashSet<string>(b.codexNew ?? new string[0]);

        var allSeen = new HashSet<string>(seenA);
        allSeen.UnionWith(seenB);

        var allNew = new HashSet<string>(newA);
        allNew.UnionWith(newB);
        allNew.RemoveWhere(id =>
            (seenA.Contains(id) && !newA.Contains(id)) || (seenB.Contains(id) && !newB.Contains(id)));

        var allAck = new HashSet<string>(a.codexNewAck ?? new string[0]);
        allAck.UnionWith(b.codexNewAck ?? new string[0]);
        // Entry acks only mean something while the entry is NEW; "ach:" acks stand alone.
        allAck.RemoveWhere(id => !id.StartsWith(AtlasLog.AchievementAckPrefix, StringComparison.Ordinal) && !allNew.Contains(id));

        seen = ProgressSnapshot.IdList(allSeen);
        fresh = ProgressSnapshot.IdList(allNew);
        acked = ProgressSnapshot.IdList(allAck);
    }
}
