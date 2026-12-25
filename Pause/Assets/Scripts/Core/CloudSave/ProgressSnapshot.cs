using System;
using System.Collections.Generic;
using UnityEngine;

// The player's progress as one small, versioned, JSON-serialisable record:
// everything that belongs to the player's account and nothing that belongs to
// the device (settings, developer switches, cloud bookkeeping).
//
// Capture() reads it from PlayerPrefs and Apply() writes it back, using the
// game's own key strings byte for byte ("PlayerCurrecny" is misspelt on
// purpose -- every existing install keeps its star dust under it).
//
// Developer mode (DeveloperUnlocks) overwrites HasDoneTut, highestWorld,
// currentWorld and boughtship* with an unlocked-everything state and parks the
// real values in developerBackup_* keys. Capture reads those backups instead, and Apply
// writes into them, so the cloud only ever sees the real progress and leaving
// developer mode restores the merged real progress.
[Serializable]
public class ProgressSnapshot
{
    public const int CurrentSchemaVersion = 1;

    // ---- PlayerPrefs keys (exact strings) ----
    public const string CurrencyKey = "PlayerCurrecny";
    public const string BoughtShipPrefix = "boughtship";
    public const string SpawnShipKey = "spawnShip";
    public const string HighestSpeedKey = "HighestSpeed";
    public const string BestScoreKey = RunScore.BestScoreKey;
    public const string CurrentWorldKey = "currentWorld";
    public const string HighestWorldKey = "highestWorld";
    public const string TutorialKey = "HasDoneTut";
    public const string StartWorldKey = PlayerStartWorld.Key;

    [Serializable]
    public struct Counter
    {
        public string key;
        public int value;
        public Counter(string key, int value) { this.key = key; this.value = value; }
    }

    public int schemaVersion = CurrentSchemaVersion;
    public long savedAtUtc;          // unix milliseconds of the last local change
    public float currency;
    public int[] boughtShips = new int[0];
    public int spawnShip;
    public float highestSpeed;
    // Best run score (RunScore). Older saves lack it (= 0); merged as max.
    public int bestScore;

    // Season resets (Season2Migration): the records go together, the legacy highestSpeed field with the best score,
    // so the retired field is only named here.
    public void ClearRecords() { bestScore = 0; highestSpeed = 0f; }
    public void CopyRecordsFrom(ProgressSnapshot other) { bestScore = other.bestScore; highestSpeed = other.highestSpeed; }
    // Additive format markers: preserve modern score saves across reinstalls/cloud restores.
    // Absent in legacy snapshots; independent of the app version and general save schema.
    public int scoreSystemVersion;
    public int leaderboardSeason;
    public int currentWorld;
    public int highestWorld;
    // The player's START WORLD choice (PlayerStartWorld), stored as world + 1
    // so 0 is "never chosen" (older saves lack it). Clamped to highestWorld
    // when read, so a merge can't strand a run on an unreached world.
    public int startWorld;
    // How the ultimate is fired (UltimateSettings.ModeKey: 1 AUTO, 2 PULL BACK). Additive, no schema bump: a blob
    // from before 1.3.0 lacks it (= 0, "never decided"), and 0 never replaces a value (ProgressMerge, Apply).
    public int ultimateMode;
    public bool hasDoneTut;
    public Counter[] counters = new Counter[0];
    // Hull skins (ShipSkins). Owned: id * SkinCode + skin, for each bought
    // non-stock skin. Equipped: one entry per ship that has a non-stock skin
    // on, same encoding. Older saves simply lack both (= all stock).
    public int[] ownedSkins = new int[0];
    public int[] equippedSkins = new int[0];

    public const int SkinCode = 100;
    // LIMIT BREAK (ShipLimitBreak): steps bought per ship, id * SkinCode + count, one entry per ship that has any (hearts and
    // drones apart). Merged per ship by the LARGER count (ProgressMerge), so a step bought on either device is never lost and
    // never doubled; no schema bump (additive, like skins).
    public int[] limitHearts = new int[0];
    public int[] limitDrones = new int[0];

    // Atlas Log (AtlasLog.PrefsKey / NewKey / AckKey), each a sorted, de-duplicated id
    // list. Discovered entries; entries marked NEW (opened-detail not yet seen);
    // and the NEW entries whose tab dot was dismissed, plus "ach:" claimable
    // acknowledgements. Older saves lack all three (= nothing known). Merged
    // by ProgressMerge.MergeAtlasLog; no schema bump (additive, like skins).
    public string[] codexSeen = new string[0];
    public string[] codexNew = new string[0];
    public string[] codexNewAck = new string[0];
    // Atlas Log entries whose 5 star dust unlock reward was collected (AtlasLog.PaidKey). Additive, no schema
    // bump: an older blob lacks it (= nothing collected there). Merged by union; a restore never shrinks the local set.
    public string[] codexPaid = new string[0];
    // The one-time Atlas Log back-pay already ran (AtlasLog.BackPaidKey). Additive: an older blob lacks it (false). Merged
    // by OR and never cleared by a restore, so a second device or an account switch cannot pay it again.
    public bool codexBackPaid;
    // How often each atlas log entry killed / hurt the pilot (DamageLog: "id:n,id:n"). Additive, no schema bump: an
    // older blob lacks both (= no counts). Merged per id by the larger count; a restore never lowers a tally.
    public string codexKilled = "";
    public string codexHurt = "";
    // Atomic fusion discoveries (FusionDiscoveryStore.PrefsKey: "key:count:bestChain:yyyymmdd,..."). Additive, no
    // schema bump: an older blob lacks it (= none) and an older build ignores it. Merged per key (larger count and
    // chain, earlier first day) by FusionDiscoveryStore.Merge.
    public string fusionLog = "";
    // Drone discoveries (DroneDiscoveryStore.PrefsKey: "key:bestLevel,..."), so they follow the account and never leak to another one on the
    // same device. Additive, no schema bump. Merged per key by the larger level.
    public string droneLog = "";
    // The Remove Ads entitlement (AdFree). Additive, no schema bump: an older blob lacks it (false = "not known to be
    // owned", never "revoked"). Merged by OR and never cleared by Apply, so ownership can't be lost.
    public bool adFree;
    // Whole seconds of real play (PlayTime). Additive, no schema bump: an older blob lacks it (= 0). Merged by max.
    public int playTimeSeconds;
    // The old RANDOM UPGRADES setting (1.4.0 and early 2.0.0 test builds). It decides nothing any more (Random Mode is
    // picked in the dock): the fields are read and carried so those saves load and keep their values on older devices.
    public int randomUpgradesChoice, randomUpgradesStage;
    public int upgradeQueueChoice;   // UPGRADE QUEUE switch: 0 never touched, 1 off, 2 on
    // Boosters (Boosters): four monotonic counters -- dust-multiplier purchases and milliseconds of boosted play spent, hazard-clear
    // charges bought and fired. Additive, no schema bump (an older blob lacks them = 0). Merged per counter by MAX: never summed (no
    // duplicated paid item), never lowered (a used charge or spent minute stays used); see ProgressMerge.
    public int boostDustBought, boostDustUsedMs, boostClearBought, boostClearUsed;
    // Homing atoms (Boosters.Kind.HomingAtoms): purchases and milliseconds of homing play spent. Same rules as the multiplier's pair.
    public int boostHomingBought, boostHomingUsedMs;
    // Atom Rush charges (Boosters.Kind.AtomRush) bought and spent. Additive, merged by MAX like the hazard-clear pair.
    public int boostRushBought, boostRushUsed;
    // CHEST HAUL and RARE FINDS charges bought and spent. Same rules as Atom Rush's pair.
    public int boostHaulBought, boostHaulUsed, boostFindsBought, boostFindsUsed;
    // boostDustBought / boostHomingBought above are the LEGACY 10-minute purchases (Boosters.*BoughtLegacyKey: the legacy keys, so
    // an older build still reads them); 5-minute purchases go here instead. Additive, no schema bump (an older blob lacks
    // them = 0), merged by MAX like the rest.
    public int boostDustBought5m, boostHomingBought5m;
    // Season markers (Season2Migration, SeasonConfig). Additive, no schema bump. `season` is the game season this
    // progress is in: a blob WITHOUT the field (every save written before Season 2) parses as 0 (TryParse), i.e.
    // Season 1; a snapshot built in code starts in the current season. `lastVersionCode` is the newest app version
    // code that wrote it. `season2Refunded`: the account's one Season 2 refund was granted (never cleared, merged by
    // OR), so no device and no merge can grant it again. Older builds drop all three when they rewrite a blob;
    // leaderboardSeason (max-merged by every build since 2026-11-26) still carries the Season 2 board generation.
    public int season = SeasonConfig.CurrentSeason;
    public int lastVersionCode;
    public bool season2Refunded;
    // The season of the last refund the account was paid (Season2Migration.MarkRefunded; max-merged, never lowered).
    // season2Refunded is Season 2's mark and stays set, so only this one says the CURRENT season's refund was granted.
    public int refundedSeason;
    // Real-money star dust (IapDustLedger): one "<id>:<dust>:<season>" entry per granted dust-pack purchase, and the
    // season of the last season reset. Additive, no schema bump: an older blob lacks both (= nothing recorded).
    // Merged by set union and max (ProgressMerge), so a purchase is never counted twice nor lost.
    public string[] iapDustPurchases = new string[0];
    public int iapResetSeason;
    // The Rez inventory (RezStore, docs/revive-rez.md): one entry per granted Rez purchase (the same purchase-id hash as the dust ledger)
    // and the Rezes spent. Additive, no schema bump: an older blob lacks both (= none). Merged by set union and max (ProgressMerge),
    // so a paid Rez is never duplicated nor lost, and a spent one never comes back. NEVER touched by a season reset (real money).
    public string[] rezPurchases = new string[0];
    public int rezUsed;
    // Planet skips (PlanetSkip, the orbit slingshot). Additive, no schema bump: an older blob lacks them (= none).
    // skippedWorlds / reachedWorlds: bit masks of the worlds slung past while never reached, and of the worlds reached
    // (Capture also sets every world at or below highestWorld that is not skipped: reached the normal way); merged by
    // OR, a world counts as skipped (locked) while skipped and not reached. skipRewarded: the first-skip reward was
    // paid (merged by OR, never cleared by Apply: once only). planetSkips: lifetime skips, merged by max.
    public int skippedWorlds, reachedWorlds;
    public bool skipRewarded;
    public int planetSkips;
    // Not serialized: the parsed blob had no iapDustPurchases field (written by a build before the ledger), so its
    // set says nothing about which packs its balance already holds (ProgressMerge.PackDustMissing).
    [NonSerialized] public bool iapLedgerUnknown;
    // Not serialized: the parsed blob had no limit-break / planet-skip fields (rewritten by a build before 1.3.0, which
    // drops them). Its balance may already be net of steps another device bought, and may already hold the first-skip
    // reward, so the merge neither charges for those steps again nor pays the reward again (ProgressMerge).
    [NonSerialized] public bool limitBreakUnknown, planetSkipUnknown;

    // All pack dust ever bought, and the pack dust bought since the last season reset (derived from the set).
    public long IapDustLifetime { get { return IapDustLedger.Lifetime(iapDustPurchases); } }
    public long IapDustSinceReset { get { return IapDustLedger.SinceReset(iapDustPurchases, iapResetSeason); } }

    // Hard cap per list: the Atlas Log has ~95 entries (+ achievement acks), so this
    // only guards the cloud blob against a corrupt pref.
    public const int MaxAtlasLogIds = 512;

    // Highest ship index whose ownership is synced (inclusive).
    public static int MaxShipIndex { get { return shopingShips.shipTotal; } }

    // Every integer pref that is synced as a counter (merged by max): the
    // achievements' unlocked / claimed flags, counters and sets
    // (AchievementStore.SyncKeys), plus the legacy per-category counts the
    // migration seeds from, kept for one release so an install updating later
    // still carries them (AchievementMigration.LegacyKeys).
    public static List<string> CounterKeys()
    {
        var keys = AchievementStore.SyncKeys();
        keys.AddRange(AchievementMigration.LegacyKeys());
        keys.Add(TriggerLesson.DoneKey);   // the update's pull-back lesson was taught (OR, like the tutorial flag)
        keys.AddRange(FirstTimeHints.AllKeys());   // the first-time hints seen: once per save, on every device (OR)
        keys.AddRange(PullBackHint.AllKeys);       // ... and the pull-back chip's counters (max)
        return keys;
    }

    // True once the snapshot holds value the player would miss: star dust, a reached world, a best score, a bought ship (not
    // the starter) or skin. A snapshot without any (fresh install, cleared data, tutorial only) must never win a "newer"
    // comparison against a cloud save nor be uploaded over one. Selections, the tutorial flag, the atlas log and derived achievement
    // counters deliberately do not count: they appear on a new install within seconds (and merge by union / max anyway).
    public bool HasProgress()
    {
        if (adFree || boostDustBought > 0 || boostClearBought > 0 || boostHomingBought > 0 || boostDustBought5m > 0 || boostHomingBought5m > 0) return true;
        if (boostRushBought > 0 || boostHaulBought > 0 || boostFindsBought > 0) return true;
        if (currency > 0f || highestWorld > 0 || currentWorld > 0 || bestScore > 0 || highestSpeed > 0f) return true;
        if (ownedSkins != null && ownedSkins.Length > 0) return true;
        if ((limitHearts != null && limitHearts.Length > 0) || (limitDrones != null && limitDrones.Length > 0)) return true;
        foreach (int id in boughtShips ?? new int[0])
            if (id != 0 && id != shopingShips.StarterShip) return true;
        return false;
    }

    public static ProgressSnapshot Fresh(long savedAtUtc)
    {
        return new ProgressSnapshot { savedAtUtc = savedAtUtc };
    }

    // ---- PlayerPrefs <-> snapshot ----

    public static ProgressSnapshot Capture(long savedAtUtc)
    {
        var s = new ProgressSnapshot { savedAtUtc = savedAtUtc };
        s.currency = PlayerPrefs.GetFloat(CurrencyKey, 0f);
        s.highestSpeed = PlayerPrefs.GetFloat(HighestSpeedKey, 0f);
        // Never written by a developer run, so it is always the real best.
        s.bestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
        s.scoreSystemVersion = NewBestReset.UsesCurrentScoreSystem ? NewBestReset.CurrentScoreSystem : 0;
        s.leaderboardSeason = PlayerPrefs.GetInt(LeaderboardService.SeasonKey, 0);
        s.spawnShip = PlayerPrefs.GetInt(SpawnShipKey, 0);
        s.currentWorld = RealInt(CurrentWorldKey);
        s.highestWorld = RealInt(HighestWorldKey);
        s.startWorld = PlayerPrefs.HasKey(StartWorldKey) ? PlayerPrefs.GetInt(StartWorldKey, 0) + 1 : 0;
        s.hasDoneTut = RealString(TutorialKey) == "true";
        s.ultimateMode = UltimateSettings.SyncValue;
        s.upgradeQueueChoice = UpgradeQueue.SyncChoice;

        var ships = new List<int>();
        for (int i = 0; i <= MaxShipIndex; i++)
            if (RealString(BoughtShipPrefix + i) == "True") ships.Add(i);
        s.boughtShips = ships.ToArray();

        if (DeveloperUnlocks.Enabled)
        {
            // A developer run can move to a world, and pick a ship, that the
            // real progress hasn't unlocked.
            s.currentWorld = Mathf.Min(s.currentWorld, s.highestWorld);
            if (s.spawnShip != 0 && !ships.Contains(s.spawnShip))
                s.spawnShip = shopingShips.StarterShip;
        }

        // Skins: the real keys only (developer mode never writes them).
        var ownedSkins = new List<int>();
        var equippedSkins = new List<int>();
        for (int id = 1; id < MaxShipIndex; id++)
        {
            for (int n = 1; n < ShipSkins.CountFor(id); n++)
                if (ShipSkins.IsOwnedReal(id, n)) ownedSkins.Add(id * SkinCode + n);
            int on = ShipSkins.EquippedReal(id);
            if (on != ShipSkins.Stock) equippedSkins.Add(id * SkinCode + on);
        }
        s.ownedSkins = ownedSkins.ToArray();
        s.equippedSkins = equippedSkins.ToArray();

        var lbHearts = new List<int>();
        var lbDrones = new List<int>();
        for (int id = 1; id < MaxShipIndex; id++)
        {
            int h = Mathf.Min(ShipLimitBreak.StoredHearts(id), SkinCode - 1), d = Mathf.Min(ShipLimitBreak.StoredDrones(id), SkinCode - 1);
            if (h > 0) lbHearts.Add(id * SkinCode + h);
            if (d > 0) lbDrones.Add(id * SkinCode + d);
        }
        s.limitHearts = lbHearts.ToArray();
        s.limitDrones = lbDrones.ToArray();

        s.codexSeen = IdList(PlayerPrefs.GetString(AtlasLog.PrefsKey, ""));
        s.codexNew = IdList(PlayerPrefs.GetString(AtlasLog.NewKey, ""));
        s.codexNewAck = IdList(PlayerPrefs.GetString(AtlasLog.AckKey, ""));
        s.codexPaid = IdList(PlayerPrefs.GetString(AtlasLog.PaidKey, ""));
        s.codexBackPaid = AtlasLog.BackPayDone;
        s.codexKilled = DamageLog.MergeMax(PlayerPrefs.GetString(DamageLog.KilledKey, ""), "");
        s.codexHurt = DamageLog.MergeMax(PlayerPrefs.GetString(DamageLog.HurtKey, ""), "");
        s.fusionLog = FusionDiscoveryStore.Normalize(PlayerPrefs.GetString(FusionDiscoveryStore.PrefsKey, ""));
        s.droneLog = DroneDiscoveryStore.Normalize(PlayerPrefs.GetString(DroneDiscoveryStore.PrefsKey, ""));
        s.adFree = AdFree.IsActive;
        s.playTimeSeconds = PlayTime.WholeSeconds;
        Boosters.Flush();   // the in-memory boosted-play clock, so the snapshot has the latest second
        s.boostDustBought = PlayerPrefs.GetInt(Boosters.DustBoughtLegacyKey, 0);
        s.boostDustBought5m = PlayerPrefs.GetInt(Boosters.DustBoughtKey, 0);
        s.boostDustUsedMs = PlayerPrefs.GetInt(Boosters.DustUsedMsKey, 0);
        s.boostClearBought = PlayerPrefs.GetInt(Boosters.ClearBoughtKey, 0);
        s.boostClearUsed = PlayerPrefs.GetInt(Boosters.ClearUsedKey, 0);
        s.boostHomingBought = PlayerPrefs.GetInt(Boosters.HomingBoughtLegacyKey, 0);
        s.boostHomingBought5m = PlayerPrefs.GetInt(Boosters.HomingBoughtKey, 0);
        s.boostHomingUsedMs = PlayerPrefs.GetInt(Boosters.HomingUsedMsKey, 0);
        s.boostRushBought = PlayerPrefs.GetInt(Boosters.RushBoughtKey, 0);
        s.boostRushUsed = PlayerPrefs.GetInt(Boosters.RushUsedKey, 0);
        s.boostHaulBought = PlayerPrefs.GetInt(Boosters.HaulBoughtKey, 0);
        s.boostHaulUsed = PlayerPrefs.GetInt(Boosters.HaulUsedKey, 0);
        s.boostFindsBought = PlayerPrefs.GetInt(Boosters.FindsBoughtKey, 0);
        s.boostFindsUsed = PlayerPrefs.GetInt(Boosters.FindsUsedKey, 0);
        // Stamped at launch (Season2Migration.RunAtBoot) before anything is captured for the cloud.
        s.season = PlayerPrefs.GetInt(Season2Migration.SeasonKey, SeasonConfig.CurrentSeason);
        s.lastVersionCode = PlayerPrefs.GetInt(Season2Migration.LastVersionKey, 0);
        s.season2Refunded = PlayerPrefs.GetInt(Season2Migration.RefundedKey, 0) != 0;
        s.refundedSeason = PlayerPrefs.GetInt(Season2Migration.RefundedSeasonKey, 0);
        s.iapDustPurchases = IapDustLedger.Load();
        s.rezPurchases = RezStore.Load();
        s.rezUsed = PlayerPrefs.GetInt(RezStore.UsedKey, 0);
        s.iapResetSeason = IapDustLedger.ResetSeason;
        s.skippedWorlds = PlayerPrefs.GetInt(PlanetSkip.SkippedKey, 0);
        s.reachedWorlds = PlanetSkip.ReachedForSync(PlayerPrefs.GetInt(PlanetSkip.ReachedKey, 0), s.skippedWorlds, s.highestWorld);
        s.skipRewarded = PlanetSkip.Rewarded;
        s.planetSkips = PlanetSkip.Count;

        var counters = new List<Counter>();
        foreach (string key in CounterKeys())
            if (PlayerPrefs.HasKey(key)) counters.Add(new Counter(key, PlayerPrefs.GetInt(key)));
        s.counters = counters.ToArray();
        return s;
    }

    // Overwrites every synced key with this snapshot. Keys the snapshot
    // doesn't have are removed, so applying a different account's (or a
    // fresh) snapshot leaves nothing of the previous one behind.
    public void Apply()
    {
        PlayerPrefs.SetFloat(CurrencyKey, currency);
        PlayerPrefs.SetFloat(HighestSpeedKey, highestSpeed);
        SetOrDelete(BestScoreKey, bestScore);
        if (scoreSystemVersion >= NewBestReset.CurrentScoreSystem)
            PlayerPrefs.SetInt(NewBestReset.FlagKey, scoreSystemVersion);
        if (leaderboardSeason > PlayerPrefs.GetInt(LeaderboardService.SeasonKey, 0))
            PlayerPrefs.SetInt(LeaderboardService.SeasonKey, leaderboardSeason);
        SetOrDelete(SpawnShipKey, spawnShip);
        WriteRealInt(CurrentWorldKey, currentWorld, currentWorld != 0);
        WriteRealInt(HighestWorldKey, highestWorld, highestWorld != 0);
        if (startWorld > 0) PlayerPrefs.SetInt(StartWorldKey, startWorld - 1);
        else PlayerPrefs.DeleteKey(StartWorldKey);
        WriteRealString(TutorialKey, "true", hasDoneTut);
        UltimateSettings.ApplySync(ultimateMode);

        var owned = new HashSet<int>(boughtShips ?? new int[0]);
        for (int i = 0; i <= MaxShipIndex; i++)
            WriteRealString(BoughtShipPrefix + i, "True", owned.Contains(i));

        var skinsOwned = new HashSet<int>(ownedSkins ?? new int[0]);
        var skinsOn = new Dictionary<int, int>();
        foreach (int code in equippedSkins ?? new int[0]) skinsOn[code / SkinCode] = code % SkinCode;
        for (int id = 1; id < MaxShipIndex; id++)
        {
            for (int n = 1; n < ShipSkins.CountFor(id); n++)
            {
                if (skinsOwned.Contains(id * SkinCode + n)) PlayerPrefs.SetInt(ShipSkins.OwnedKey(id, n), 1);
                else PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(id, n));
            }
            int on;
            if (skinsOn.TryGetValue(id, out on) && on != ShipSkins.Stock) PlayerPrefs.SetInt(ShipSkins.EquippedKey(id), on);
            else PlayerPrefs.DeleteKey(ShipSkins.EquippedKey(id));
        }

        var lbH = LimitCounts(limitHearts);
        var lbD = LimitCounts(limitDrones);
        for (int id = 1; id < MaxShipIndex; id++)
        {
            int h, d;
            lbH.TryGetValue(id, out h); lbD.TryGetValue(id, out d);
            ShipLimitBreak.SetStored(id, h, d);
        }

        var values = new Dictionary<string, int>();
        foreach (var c in counters ?? new Counter[0])
            if (!string.IsNullOrEmpty(c.key)) values[c.key] = c.value;
        foreach (string key in CounterKeys())
            if (!values.ContainsKey(key)) PlayerPrefs.DeleteKey(key);
        foreach (var pair in values) PlayerPrefs.SetInt(pair.Key, pair.Value);

        WriteIds(AtlasLog.PrefsKey, codexSeen);
        WriteIds(AtlasLog.NewKey, codexNew);
        WriteIds(AtlasLog.AckKey, codexNewAck);
        // Never lose a collected reward (that would let it be collected, and paid, twice).
        var paidNow = new HashSet<string>(IdList(PlayerPrefs.GetString(AtlasLog.PaidKey, "")));
        paidNow.UnionWith(codexPaid ?? new string[0]);
        WriteIds(AtlasLog.PaidKey, IdList(paidNow));
        if (codexBackPaid) PlayerPrefs.SetInt(AtlasLog.BackPaidKey, 1);   // never cleared: the back-pay stays once-only
        WriteTally(DamageLog.KilledKey, DamageLog.MergeMax(PlayerPrefs.GetString(DamageLog.KilledKey, ""), codexKilled));
        WriteTally(DamageLog.HurtKey, DamageLog.MergeMax(PlayerPrefs.GetString(DamageLog.HurtKey, ""), codexHurt));
        WriteTally(FusionDiscoveryStore.PrefsKey, FusionDiscoveryStore.Normalize(fusionLog));
        FusionDiscoveryStore.Reload();
        WriteTally(DroneDiscoveryStore.PrefsKey, DroneDiscoveryStore.Normalize(droneLog));
        PlayerPrefs.DeleteKey(DroneDiscoveryStore.UnseenKey);
        DroneDiscoveryStore.Reload();
        if (adFree) PlayerPrefs.SetInt(AdFree.Key, 1);   // never cleared: a snapshot without it (older save, other account) can't take the purchase away
        PlayTime.RestoreAtLeast(playTimeSeconds);   // never lowered: the larger value wins
        UpgradeQueue.ApplySync(upgradeQueueChoice);
        SetOrDelete(Boosters.DustBoughtLegacyKey, boostDustBought);
        SetOrDelete(Boosters.DustBoughtKey, boostDustBought5m);
        SetOrDelete(Boosters.DustUsedMsKey, boostDustUsedMs);
        SetOrDelete(Boosters.ClearBoughtKey, boostClearBought);
        SetOrDelete(Boosters.ClearUsedKey, boostClearUsed);
        SetOrDelete(Boosters.HomingBoughtLegacyKey, boostHomingBought);
        SetOrDelete(Boosters.HomingBoughtKey, boostHomingBought5m);
        SetOrDelete(Boosters.HomingUsedMsKey, boostHomingUsedMs);
        SetOrDelete(Boosters.RushBoughtKey, boostRushBought);
        SetOrDelete(Boosters.RushUsedKey, boostRushUsed);
        SetOrDelete(Boosters.HaulBoughtKey, boostHaulBought);
        SetOrDelete(Boosters.HaulUsedKey, boostHaulUsed);
        SetOrDelete(Boosters.FindsBoughtKey, boostFindsBought);
        SetOrDelete(Boosters.FindsUsedKey, boostFindsUsed);
        Boosters.Reload();
        // Season markers only ever move forward on a device.
        if (season > PlayerPrefs.GetInt(Season2Migration.SeasonKey, 0)) PlayerPrefs.SetInt(Season2Migration.SeasonKey, season);
        if (lastVersionCode > PlayerPrefs.GetInt(Season2Migration.LastVersionKey, 0)) PlayerPrefs.SetInt(Season2Migration.LastVersionKey, lastVersionCode);
        if (season2Refunded) PlayerPrefs.SetInt(Season2Migration.RefundedKey, 1);
        if (refundedSeason > PlayerPrefs.GetInt(Season2Migration.RefundedSeasonKey, 0)) PlayerPrefs.SetInt(Season2Migration.RefundedSeasonKey, refundedSeason);
        // The account's real-money ledger (already the union on a same-account reconcile; a different account's
        // own ledger on a switch, the previous one is parked with its backup).
        IapDustLedger.Store(iapDustPurchases);
        SetOrDelete(IapDustLedger.ResetSeasonKey, iapResetSeason);
        RezStore.Store(rezPurchases);
        SetOrDelete(RezStore.UsedKey, rezUsed);
        RezStore.RaiseChanged();
        SetOrDelete(PlanetSkip.SkippedKey, skippedWorlds);
        SetOrDelete(PlanetSkip.ReachedKey, reachedWorlds);
        SetOrDelete(PlanetSkip.CountKey, planetSkips);
        if (skipRewarded) PlayerPrefs.SetInt(PlanetSkip.RewardKey, 1);   // never cleared: the first-skip reward stays once-only
        AtlasLog.OnExternalChange();   // drop the cached sets so the next write can't undo this
    }

    // id -> count from limitHearts / limitDrones codes (the larger when an id is listed twice).
    public static Dictionary<int, int> LimitCounts(int[] codes)
    {
        var map = new Dictionary<int, int>();
        foreach (int code in codes ?? new int[0])
        {
            int id = code / SkinCode, n = code % SkinCode, have;
            if (id <= 0 || n <= 0) continue;
            map[id] = map.TryGetValue(id, out have) ? Math.Max(have, n) : n;
        }
        return map;
    }

    // Sorted ordinal, trimmed, de-duplicated, capped: a compact, stable list
    // (equal content gives equal JSON, so change detection stays quiet).
    public static string[] IdList(IEnumerable<string> ids)
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        if (ids != null)
            foreach (string raw in ids)
            {
                string id = raw == null ? "" : raw.Trim();
                if (id.Length > 0 && id.IndexOf(',') < 0) set.Add(id);
            }
        var list = new List<string>(set);
        if (list.Count > MaxAtlasLogIds) list.RemoveRange(MaxAtlasLogIds, list.Count - MaxAtlasLogIds);
        return list.ToArray();
    }

    public static string[] IdList(string csv)
    {
        return string.IsNullOrEmpty(csv) ? new string[0] : IdList(csv.Split(','));
    }

    static void WriteIds(string key, string[] ids)
    {
        var clean = IdList(ids);
        if (clean.Length > 0) PlayerPrefs.SetString(key, string.Join(",", clean));
        else PlayerPrefs.DeleteKey(key);
    }

    static void WriteTally(string key, string value)
    {
        if (!string.IsNullOrEmpty(value)) PlayerPrefs.SetString(key, value);
        else PlayerPrefs.DeleteKey(key);
    }

    static void SetOrDelete(string key, int value)
    {
        if (value != 0) PlayerPrefs.SetInt(key, value);
        else PlayerPrefs.DeleteKey(key);
    }

    // ---- Developer-mode aware access to the keys DeveloperUnlocks overrides ----

    static string BackupKey(string key) { return "developerBackup_" + key; }
    static string ExistsKey(string key) { return BackupKey(key) + "_exists"; }

    // While developer mode is on, every key it snapshotted has its real value
    // in the backup (DeveloperUnlocks leaves keys it has no snapshot of alone).
    static bool Overridden(string key)
    {
        return DeveloperUnlocks.Enabled && PlayerPrefs.HasKey(ExistsKey(key));
    }

    // The tutorial flag as the player's own progress has it (developer mode shows it set, and parks the real one).
    public static bool RealTutorialDone { get { return RealString(TutorialKey) == "true"; } }

    static string RealString(string key)
    {
        if (!Overridden(key)) return PlayerPrefs.GetString(key, "");
        return PlayerPrefs.GetInt(ExistsKey(key), 0) == 1 ? PlayerPrefs.GetString(BackupKey(key), "") : "";
    }

    static int RealInt(string key)
    {
        if (!Overridden(key)) return PlayerPrefs.GetInt(key, 0);
        return PlayerPrefs.GetInt(ExistsKey(key), 0) == 1 ? PlayerPrefs.GetInt(BackupKey(key), 0) : 0;
    }

    static void WriteRealString(string key, string value, bool present)
    {
        if (Overridden(key))
        {
            PlayerPrefs.SetInt(ExistsKey(key), present ? 1 : 0);
            if (present) PlayerPrefs.SetString(BackupKey(key), value);
            else PlayerPrefs.DeleteKey(BackupKey(key));
            return;
        }
        if (present) PlayerPrefs.SetString(key, value);
        else PlayerPrefs.DeleteKey(key);
    }

    static void WriteRealInt(string key, int value, bool present)
    {
        if (Overridden(key))
        {
            PlayerPrefs.SetInt(ExistsKey(key), present ? 1 : 0);
            if (present) PlayerPrefs.SetInt(BackupKey(key), value);
            else PlayerPrefs.DeleteKey(BackupKey(key));
            return;
        }
        if (present) PlayerPrefs.SetInt(key, value);
        else PlayerPrefs.DeleteKey(key);
    }

    // ---- JSON ----

    public string ToJson()
    {
        return JsonUtility.ToJson(this);
    }

    public enum ParseResult { Ok, Empty, Invalid, NewerSchema }

    // Empty input is "no cloud save yet". A blob written by a newer version of
    // the game is reported separately: it must not be overwritten.
    public static ParseResult TryParse(string json, out ProgressSnapshot snapshot)
    {
        snapshot = null;
        if (string.IsNullOrEmpty(json) || json.Trim().Length == 0) return ParseResult.Empty;
        try
        {
            snapshot = JsonUtility.FromJson<ProgressSnapshot>(json);
        }
        catch (Exception)
        {
            return ParseResult.Invalid;
        }
        if (snapshot == null || snapshot.schemaVersion <= 0) { snapshot = null; return ParseResult.Invalid; }
        if (snapshot.schemaVersion > CurrentSchemaVersion) { snapshot = null; return ParseResult.NewerSchema; }
        // A blob from before Season 2 has no season field: it is Season 1, whatever the field's initializer says.
        if (json.IndexOf("\"season\"", StringComparison.Ordinal) < 0) snapshot.season = 0;
        if (snapshot.boughtShips == null) snapshot.boughtShips = new int[0];
        if (snapshot.counters == null) snapshot.counters = new Counter[0];
        if (snapshot.ownedSkins == null) snapshot.ownedSkins = new int[0];
        if (snapshot.equippedSkins == null) snapshot.equippedSkins = new int[0];
        if (snapshot.limitHearts == null) snapshot.limitHearts = new int[0];
        if (snapshot.limitDrones == null) snapshot.limitDrones = new int[0];
        snapshot.codexSeen = IdList(snapshot.codexSeen);
        snapshot.codexNew = IdList(snapshot.codexNew);
        snapshot.codexNewAck = IdList(snapshot.codexNewAck);
        snapshot.codexPaid = IdList(snapshot.codexPaid);
        snapshot.codexKilled = DamageLog.MergeMax(snapshot.codexKilled, "");
        snapshot.codexHurt = DamageLog.MergeMax(snapshot.codexHurt, "");
        snapshot.fusionLog = FusionDiscoveryStore.Normalize(snapshot.fusionLog);
        snapshot.droneLog = DroneDiscoveryStore.Normalize(snapshot.droneLog);
        snapshot.iapDustPurchases = IapDustLedger.Normalize(snapshot.iapDustPurchases);
        snapshot.rezPurchases = RezStore.Normalize(snapshot.rezPurchases);
        snapshot.iapLedgerUnknown = json.IndexOf("\"iapDustPurchases\"", StringComparison.Ordinal) < 0;
        snapshot.limitBreakUnknown = json.IndexOf("\"limitHearts\"", StringComparison.Ordinal) < 0;
        snapshot.planetSkipUnknown = json.IndexOf("\"skipRewarded\"", StringComparison.Ordinal) < 0;
        return ParseResult.Ok;
    }

    // The progress content without the timestamp, for change detection.
    public string ContentKey()
    {
        long at = savedAtUtc;
        savedAtUtc = 0;
        string json = ToJson();
        savedAtUtc = at;
        return json;
    }

    public int CounterValue(string key)
    {
        foreach (var c in counters ?? new Counter[0]) if (c.key == key) return c.value;
        return 0;
    }
}
