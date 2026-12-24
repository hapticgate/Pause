using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The one-time Season 2 migration (Season2Migration, SeasonConfig, docs/season-2-boards.md):
//   an old-version save with purchases: everything bought with dust back to stock, 65% of the spend refunded on top
//     of the balance, the IAP Paragon and Remove Ads kept, local bests and records cleared, the atlas log fresh (reward
//     marks and achievements kept), the worlds back to Space, the message flagged
//   a save at the threshold version or above, or already in Season 2: untouched
//   a fresh install: stamped Season 2, no refund, no message
//   it runs once (a second launch, a second merge)
//   cloud merges: a Season 1 save into a Season 2 one never re-grants; a Season 1 restore on a new device migrates once
//   score submissions go to the Season 2 board ids (native), and the shared board's first Season 2 upload replaces the
//   player's Season 1 row (an old client can never write back over it)
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod Season2MigrationTest.Run
public static class Season2MigrationTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[S2M] PASS  " : "[S2M] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const int Paragon = PremiumShips.Paragon;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        var savedSync = CloudSync.Instance;
        var savedAccount = PlayerAccounts.Current;
        var savedService = LeaderboardService.Instance;
        var settling = LeaderboardService.CloudSettling;
        try
        {
            SeasonConfig.OverrideRunningVersionCodeForTests(SeasonConfig.Season3VersionCode);
            RefundMath();
            OldSaveMigrates();
            ParagonStaysFlown();
            TutorialRestarts();
            ThresholdAndAboveUntouched();
            FreshInstall();
            ParseMarkers();
            CloudMerges();
            CloudSyncEndToEnd();
            Popup();
            SubmitsToSeason2Boards();
            DeveloperSimulation();
            ReleaseGate();
            Season3Reset();
            Season3DroneLog();
            Season3Review();
            Season3FreshInstall();
            Season3CrashMidReset();
            Season3CloudMerges();
            Season3Refund();
            Season3CloudStampedDevice();
        }
        finally
        {
            Season2Migration.TestCrashAfterJournal = null;
            SeasonConfig.OverrideRunningVersionCodeForTests(null);
            if (Season2Popup.Current != null) Season2Popup.Current.Close(false);
            CloudSync.SetInstance(savedSync);
            PlayerAccounts.Current = savedAccount;
            LeaderboardService.Instance = savedService;
            LeaderboardService.CloudSettling = settling;
            DeveloperUnlocks.SetEnabled(false);
        }
        Debug.Log("[S2M] failures: " + fails);
        return fails;
    }

    // ---------------------------------------------------------------- fixtures

    static readonly int[] DustShips = { 2, 3, 5 };
    // skin codes: ship * 100 + skin
    static readonly int[] Skins = { 201, 202, 301, Paragon * 100 + 1 };

    static void ClearAll()
    {
        var keys = new List<string>
        {
            StarDustLedger.CurrencyKey, ShipId.SelectedKey, ProgressSnapshot.TutorialKey, RunScore.BestScoreKey,
            ProgressSnapshot.HighestSpeedKey, PlayerStartWorld.HintKey, ProgressSnapshot.HighestWorldKey, ProgressSnapshot.CurrentWorldKey, ProgressSnapshot.StartWorldKey,
            AtlasLog.PrefsKey, AtlasLog.NewKey, AtlasLog.AckKey, AtlasLog.PaidKey, AdFree.Key,
            LeaderboardService.PendingKey, LeaderboardService.SubmittedKey, LeaderboardService.NormalBestKey, LeaderboardService.BoostedBestKey,
            LeaderboardService.SeasonKey, LeaderboardService.BoundPlayerKey, NewBestReset.FlagKey, AccountLink.DisconnectedKey,
            CloudSync.LastAccountKey, CloudSync.LocalSavedAtKey, CloudSync.LocalHashKey, CloudSync.BackupsKey,
            AtlasLog.BackPaidKey, DamageLog.KilledKey, DamageLog.HurtKey, FusionDiscoveryStore.PrefsKey, FusionDiscoveryStore.UnseenKey,
            KillCamArchive.PrefsKey, IapDustLedger.PurchasesKey, IapDustLedger.ResetSeasonKey,
        };
        keys.AddRange(Season2Migration.AllKeys);
        keys.Add(SharedLeaderboardService.BoardSeasonKey);   // (a device-local proof of a Season 3 boot: Season2Migration.DeviceBootedThisSeason)
        keys.AddRange(NewBestReset.Keys());
        keys.AddRange(Boosters.AllKeys);
        for (int i = 0; i <= shopingShips.RosterTotal; i++)
        {
            keys.Add(ShipId.OwnedKey(i));
            keys.Add(ShipSkins.EquippedKey(i));
            for (int n = 0; n < ShipSkins.PerShip; n++) keys.Add(ShipSkins.OwnedKey(i, n));
        }
        foreach (string k in keys) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        Boosters.Reload();
        DamageLog.Reload();
        FusionDiscoveryStore.Reload();
        AtlasLog.OnExternalChange();
    }

    // Real atlas log entries that only a discovery lights (no live progress behind them): A was paid, B was never
    // collected, C was never met.
    static AtlasLogEntry[] Found()
    {
        return AtlasLog.Entries.Where(e => e.category == AtlasLogCategory.Enemies && AtlasLogPayout.For(e) > 0).Take(3).ToArray();
    }
    const string AchAck = AtlasLog.AchievementAckPrefix + "s2test";
    const string FusionLog = "s2test_fusion:3:2:20260101";

    // An existing player on an older build: dust ships, colours (and one on Paragon, which costs dust), boosters,
    // the IAP Paragon and Remove Ads, records, atlas log and world progress. No Season 2 marker.
    static void SeedOldSave(int flown = 5)
    {
        ClearAll();
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1000f);
        PlayerPrefs.SetString(ShipId.OwnedKey(ShipId.Starter), "True");
        foreach (int id in DustShips) PlayerPrefs.SetString(ShipId.OwnedKey(id), "True");
        PlayerPrefs.SetString(ShipId.OwnedKey(Paragon), "True");
        PlayerPrefs.SetInt(ShipId.SelectedKey, flown);
        foreach (int code in Skins) PlayerPrefs.SetInt(ShipSkins.OwnedKey(code / 100, code % 100), 1);
        PlayerPrefs.SetInt(ShipSkins.EquippedKey(2), 2);
        PlayerPrefs.SetInt(ShipSkins.EquippedKey(Paragon), 1);
        PlayerPrefs.SetInt(Boosters.DustBoughtKey, 2);
        PlayerPrefs.SetInt(Boosters.ClearBoughtKey, 3);
        PlayerPrefs.SetInt(Boosters.ClearUsedKey, 1);
        PlayerPrefs.SetInt(Boosters.RushBoughtKey, 1);
        PlayerPrefs.SetInt(RunScore.BestScoreKey, 5000);
        PlayerPrefs.SetFloat(ProgressSnapshot.HighestSpeedKey, 30f);
        PlayerPrefs.SetInt(LeaderboardService.NormalBestKey, 5000);
        PlayerPrefs.SetInt(LeaderboardService.BoostedBestKey, 700);
        PlayerPrefs.SetInt(LeaderboardService.SeasonKey, 2);
        PlayerPrefs.SetInt(NewBestReset.FlagKey, 1);
        var queued = new LeaderboardService.ScoreTable();
        queued.Set(LeaderboardBoards.TopScore, 5000, "s5h4r5000");
        queued.Save(LeaderboardService.PendingKey);
        queued.Save(LeaderboardService.SubmittedKey);
        PlayerPrefs.SetString(SharedLeaderboardService.CachePrefix + "0_0", "{}");
        PlayerPrefs.SetString(ProgressSnapshot.TutorialKey, "true");
        PlayerPrefs.SetInt(ProgressSnapshot.HighestWorldKey, 3);
        PlayerPrefs.SetInt(ProgressSnapshot.CurrentWorldKey, 2);
        PlayerPrefs.SetInt(ProgressSnapshot.StartWorldKey, 2);
        PlayerPrefs.SetInt(PlayerStartWorld.HintKey, 1);
        var found = Found();
        PlayerPrefs.SetString(AtlasLog.PrefsKey, found[0].id + "," + found[1].id + ",music_ember");
        PlayerPrefs.SetString(AtlasLog.NewKey, found[1].id);
        PlayerPrefs.SetString(AtlasLog.AckKey, found[0].id + "," + AchAck);
        PlayerPrefs.SetString(AtlasLog.PaidKey, found[0].id);
        PlayerPrefs.SetInt(AtlasLog.BackPaidKey, 1);
        PlayerPrefs.SetString(DamageLog.KilledKey, found[0].id + ":4");
        PlayerPrefs.SetString(DamageLog.HurtKey, found[1].id + ":9");
        PlayerPrefs.SetString(FusionDiscoveryStore.PrefsKey, FusionLog);
        PlayerPrefs.SetInt(FusionDiscoveryStore.UnseenKey, 1);
        PlayerPrefs.SetString(KillCamArchive.PrefsKey, "s2test");
        PlayerPrefs.SetInt(AdFree.Key, 1);
        Boosters.Reload();
        DamageLog.Reload();
        FusionDiscoveryStore.Reload();
        AtlasLog.OnExternalChange();
    }

    // After the migration: no discovery, NEW mark, tab dot, tally, combo or replay left from SeedOldSave; achievements
    // and their tab's acks untouched.
    static void AtlasLogIsFresh(string when)
    {
        var found = Found();
        Check("atlas log (" + when + "): no discovery left (entries, songs), nothing NEW",
              !PlayerPrefs.HasKey(AtlasLog.PrefsKey) && !PlayerPrefs.HasKey(AtlasLog.NewKey)
              && !AtlasLog.IsDiscovered(found[0]) && !AtlasLog.IsDiscovered(found[1]) && !AtlasLog.IsTrackHeard("music_ember")
              && !AtlasLog.IsNew(found[1].id));
        Check("atlas log (" + when + "): the entry tab dots go, the achievement tab's ack stays",
              PlayerPrefs.GetString(AtlasLog.AckKey, "") == AchAck);
        Check("atlas log (" + when + "): killed-by / hurt-by tallies, the combo log and its dot, the last-stand replay are gone",
              !PlayerPrefs.HasKey(DamageLog.KilledKey) && !PlayerPrefs.HasKey(DamageLog.HurtKey)
              && PlayerPrefs.GetString(FusionDiscoveryStore.PrefsKey, "") == "" && PlayerPrefs.GetInt(FusionDiscoveryStore.UnseenKey, 0) == 0
              && !PlayerPrefs.HasKey(KillCamArchive.PrefsKey));
    }

    // The note at Season2Popup.NoteMinSize: every character the box would show with overflow is shown with truncation.
    static bool NoteFits(UnityEngine.UI.Text t)
    {
        var size = t.rectTransform.rect.size;
        var gs = t.GetGenerationSettings(size);
        gs.resizeTextForBestFit = false;
        gs.fontSize = Season2Popup.NoteMinSize;
        var whole = new TextGenerator();
        gs.verticalOverflow = VerticalWrapMode.Overflow;
        whole.Populate(t.text, gs);
        var boxed = new TextGenerator();
        gs.verticalOverflow = VerticalWrapMode.Truncate;
        boxed.Populate(t.text, gs);
        return size.y > 0f && whole.characterCountVisible > 0 && boxed.characterCountVisible == whole.characterCountVisible;
    }

    // The spend of SeedOldSave, from the price tables (the documented formula).
    static long ExpectedSpent()
    {
        long total = 0;
        foreach (int id in DustShips) total += (long)Math.Round(shopingShips.Prices[id]);
        foreach (int code in Skins) total += (long)Math.Round(ShipSkins.PriceOf(code / 100, code % 100));
        total += 2 * (long)Boosters.DustBoosterPrice + 3 * (long)Boosters.HazardClearPrice + (long)Boosters.AtomRushPrice;
        return total;
    }

    static long ExpectedRefund() { return ExpectedSpent() * 65 / 100; }

    static float Dust() { return PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey, 0f); }

    static bool Owns(int id) { return PlayerPrefs.GetString(ShipId.OwnedKey(id), "") == "True"; }

    static int OwnedSkinCount()
    {
        int n = 0;
        for (int id = 1; id <= shopingShips.RosterTotal; id++)
            for (int s = 1; s < ShipSkins.PerShip; s++) if (PlayerPrefs.GetInt(ShipSkins.OwnedKey(id, s), 0) == 1) n++;
        return n;
    }

    static ProgressSnapshot Snap(long at, float dust, int[] ships, int[] skins = null, int season = SeasonConfig.CurrentSeason,
                                 bool refunded = true, int best = 0)
    {
        return new ProgressSnapshot
        {
            savedAtUtc = at, currency = dust, boughtShips = ships, spawnShip = ships.Length > 0 ? ships[ships.Length - 1] : 1,
            ownedSkins = skins ?? new int[0], season = season, season2Refunded = refunded, bestScore = best,
            highestWorld = 1, hasDoneTut = true,
            leaderboardSeason = season >= SeasonConfig.CurrentSeason ? SeasonConfig.LeaderboardGeneration : 2,
            refundedSeason = refunded ? SeasonConfig.CurrentSeason : 0,
            iapResetSeason = season >= SeasonConfig.CurrentSeason && refunded ? SeasonConfig.CurrentSeason : 0,
            lastVersionCode = season >= SeasonConfig.CurrentSeason ? SeasonConfig.Season3VersionCode : 0,
        };
    }

    // A blob exactly as an older build writes it: no season fields at all.
    static string OldJson(ProgressSnapshot s)
    {
        string json = s.ToJson();
        json = System.Text.RegularExpressions.Regex.Replace(json, ",\"season\":-?\\d+", "");
        json = System.Text.RegularExpressions.Regex.Replace(json, ",\"lastVersionCode\":-?\\d+", "");
        json = System.Text.RegularExpressions.Regex.Replace(json, ",\"season2Refunded\":(true|false)", "");
        json = System.Text.RegularExpressions.Regex.Replace(json, ",\"refundedSeason\":-?\\d+", "");
        return json;
    }

    static ProgressSnapshot Parse(string json)
    {
        ProgressSnapshot s;
        ProgressSnapshot.TryParse(json, out s);
        return s;
    }

    // ---------------------------------------------------------------- refund math

    static void RefundMath()
    {
        var s = new ProgressSnapshot { boughtShips = new[] { 1 }, boostClearBought = 1 };
        Check("refund: 65% of a 200-dust Hazard Clear is 130", Season2Migration.RefundFor(s) == 130);
        int discounted = ShipId.All.FirstOrDefault(id => ShipSkins.FirstColourDiscounted(id) && ShipSkins.Has(id, 1));
        s = new ProgressSnapshot { boughtShips = new[] { 1 }, ownedSkins = new[] { discounted * 100 + 1 }, boostClearBought = 1 };
        long spent = (long)Math.Round(ShipSkins.PriceOf(discounted, 1)) + 200;
        Check("refund: rounded DOWN (" + spent + " spent -> " + Season2Migration.RefundFor(s) + ")",
              Season2Migration.RefundFor(s) == spent * 65 / 100 && Season2Migration.RefundFor(s) == (long)Math.Floor(spent * .65));
        s = new ProgressSnapshot { boughtShips = new[] { 1, Paragon } };
        Check("refund: the starter and the IAP Paragon hull cost no dust, so they refund nothing", Season2Migration.RefundFor(s) == 0);
        s = new ProgressSnapshot { boughtShips = new[] { 1, Paragon }, ownedSkins = new[] { Paragon * 100 + 1 } };
        Check("refund: a Paragon colour was bought with dust, so it refunds (65% of " + PremiumShips.SkinPrice + ")",
              Season2Migration.RefundFor(s) == (long)PremiumShips.SkinPrice * 65 / 100);
        var spentParts = Season2Migration.SpentOf(new ProgressSnapshot
        {
            boughtShips = new[] { 1, 2 }, boostDustBought = 1, boostDustBought5m = 1, boostHomingBought = 1, boostHomingBought5m = 1, boostRushBought = 2,
        });
        Check("refund: every booster purchase counts, legacy 10-minute ones too",
              spentParts.boosters == 2 * 600 + 2 * 1000 + 2 * 500 && spentParts.ships == (long)shopingShips.Prices[2]);
        Check("refund: percent is 65", SeasonConfig.RefundPercent == 65);
    }

    // ---------------------------------------------------------------- an old save at launch

    static void OldSaveMigrates()
    {
        SeedOldSave();
        long refund = ExpectedRefund();
        var result = Season2Migration.RunAtBoot();
        Check("old save (no version marker, has data): migrated", result == Season2Migration.BootResult.Migrated);
        Check("refund: balance 1000 + floor(65% of " + ExpectedSpent() + ") = " + (1000 + refund) + " (got " + Dust() + ")",
              Mathf.Approximately(Dust(), 1000f + refund));
        Check("ships: dust ships back to stock, starter kept", !DustShips.Any(Owns) && Owns(ShipId.Starter));
        Check("ships: the IAP Paragon is still owned", Owns(Paragon) && ShipId.IsOwned(Paragon));
        Check("equipped: the flown dust ship falls back to the starter", PlayerPrefs.GetInt(ShipId.SelectedKey, 0) == ShipId.Starter);
        Check("skins: every bought colour gone (Paragon's too), every hull in stock colours",
              OwnedSkinCount() == 0 && !PlayerPrefs.HasKey(ShipSkins.EquippedKey(2)) && !PlayerPrefs.HasKey(ShipSkins.EquippedKey(Paragon))
              && ShipWeaponUpgrades.Level(2) == 0);
        Check("boosters: nothing held, counters at 0", Boosters.AllKeys.Where(k => k.Contains("Bought") || k.Contains("Used"))
              .All(k => PlayerPrefs.GetInt(k, 0) == 0));
        Check("records: best score, best speed, route bests cleared", RunScore.SavedBest == 0 && PlayerPrefs.GetFloat(ProgressSnapshot.HighestSpeedKey, 0f) == 0f
              && LeaderboardService.LocalBest(false) == 0 && LeaderboardService.LocalBest(true) == 0);
        Check("records: the leaderboard queue, submitted marks and the shared cache are gone",
              !PlayerPrefs.HasKey(LeaderboardService.PendingKey) && !PlayerPrefs.HasKey(LeaderboardService.SubmittedKey)
              && !PlayerPrefs.HasKey(SharedLeaderboardService.CachePrefix + "0_0"));
        Check("kept: Remove Ads", AdFree.IsActive);
        Check("tutorial: the flag is gone, so the next TAP TO START plays the cold open again",
              !PlayerPrefs.HasKey(ProgressSnapshot.TutorialKey) && !ColdOpen.Done && ColdOpen.Due);
        Check("worlds: back to Space like a fresh install (worlds reached, resume world, START WORLD pick and its hint)",
              !PlayerPrefs.HasKey(ProgressSnapshot.HighestWorldKey) && !PlayerPrefs.HasKey(ProgressSnapshot.CurrentWorldKey)
              && !PlayerPrefs.HasKey(ProgressSnapshot.StartWorldKey) && !PlayerPrefs.HasKey(PlayerStartWorld.HintKey)
              && PlayerStartWorld.Highest == 0);
        Check("worlds: what world progress unlocks re-locks (START WORLD setting, title backdrop worlds)",
              !PlayerStartWorld.Unlocked && PlayerStartWorld.Chosen() == -1 && MenuBackdropSelection.HighestWorld() == 0);
        AtlasLogIsFresh("launch");
        Check("atlas log: no world or portal entry lit any more; the IAP Paragon's entry stays (owned), the Pilot's Log is open",
              !AtlasLog.IsDiscovered(AtlasLog.WorldId(1)) && !AtlasLog.IsDiscovered(AtlasLog.WorldId(3)) && !AtlasLog.IsDiscovered(AtlasLogCatalogue.PortalId)
              && AtlasLog.IsDiscovered(AtlasLogCatalogue.All.First(e => e.category == AtlasLogCategory.Ships && AtlasLogCatalogue.ShipIndex(e.id) == Paragon))
              && AtlasLog.IsDiscovered(AtlasLogCatalogue.All.First(e => e.category == AtlasLogCategory.Log)));
        Check("atlas log: the reward marks stay, so the reset cannot be farmed for star dust",
              PlayerPrefs.GetString(AtlasLog.PaidKey, "") == Found()[0].id && AtlasLog.BackPayDone);
        var found = Found();
        float dust = Dust();
        bool again = AtlasLog.Discover(found[0].id);
        Check("atlas log: an entry paid in Season 1 is found again in Season 2 but has nothing to collect",
              again && !AtlasLog.IsRewardPending(found[0]) && AtlasLog.CollectReward(found[0].id) == 0 && Mathf.Approximately(Dust(), dust));
        AtlasLog.Discover(found[2].id);
        int collected = AtlasLog.CollectReward(found[2].id);
        Check("atlas log: a never-paid entry, found, has its reward to COLLECT as usual",
              collected == AtlasLogPayout.For(found[2]) && Mathf.Approximately(Dust(), dust + collected));
        Check("markers: season 2, version code, refund granted, board generation 4",
              PlayerPrefs.GetInt(Season2Migration.SeasonKey, 0) == SeasonConfig.CurrentSeason && PlayerPrefs.GetInt(Season2Migration.LastVersionKey, 0) == SeasonConfig.Season3VersionCode
              && PlayerPrefs.GetInt(Season2Migration.RefundedKey, 0) == 1 && PlayerPrefs.GetInt(LeaderboardService.SeasonKey, 0) == SeasonConfig.LeaderboardGeneration);
        Check("message: flagged with the refund", Season2Migration.PopupPending && Season2Migration.PopupAmount == refund);
        Check("message text: \"+N STAR DUST REFUNDED\"", SeasonConfig.RefundLine(12345) == "+12,345 STAR DUST REFUNDED");
        var snap = ProgressSnapshot.Capture(1);
        Check("cloud save: the snapshot carries season 2, the version code and the refund mark",
              snap.season == SeasonConfig.CurrentSeason && snap.lastVersionCode == SeasonConfig.Season3VersionCode && snap.season2Refunded
              && snap.refundedSeason == SeasonConfig.CurrentSeason
              && snap.ToJson().Contains("\"season\":" + SeasonConfig.CurrentSeason) && snap.ToJson().Contains("\"season2Refunded\":true"));
        Check("backup: the pre-migration Season 1 save is kept for the first cloud merge",
              Season2Migration.LoadS1Backup("") != null && Season2Migration.LoadS1Backup("").boughtShips.Contains(5));
        LeaderboardService.MigrateSeason();
        Check("the leaderboard season migration finds nothing left to do", PlayerPrefs.GetInt(LeaderboardService.SeasonKey, 0) == SeasonConfig.LeaderboardGeneration);

        // Once: the next launch changes nothing, even after new Season 2 purchases and a new best.
        PlayerPrefs.SetString(ShipId.OwnedKey(2), "True");
        PlayerPrefs.SetInt(RunScore.BestScoreKey, 77);
        float dustNow = Dust();
        Season2Migration.PopupShown();
        var boot = Season2Migration.RunAtBoot();
        Check("once: a second launch is already current and changes nothing",
              boot == Season2Migration.BootResult.AlreadyCurrent && Owns(2) && RunScore.SavedBest == 77 && Dust() == dustNow && !Season2Migration.PopupPending);
        // An old version code on the device (an earlier build stamped one) still migrates.
        SeedOldSave();
        PlayerPrefs.SetInt(Season2Migration.LastVersionKey, SeasonConfig.Season3VersionCode - 1);
        Check("a save whose last version is below the threshold migrates", Season2Migration.RunAtBoot() == Season2Migration.BootResult.Migrated
              && Mathf.Approximately(Dust(), 1000f + refund));
    }

    static void ParagonStaysFlown()
    {
        SeedOldSave(Paragon);
        Season2Migration.RunAtBoot();
        Check("equipped: a flown IAP Paragon stays flown (it is not a dust purchase), in its stock colour",
              PlayerPrefs.GetInt(ShipId.SelectedKey, 0) == Paragon && Owns(Paragon) && ShipSkins.EquippedReal(Paragon) == ShipSkins.Stock);
    }

    // The Season 2 restart sends a returning pilot through the tutorial again: the flag (cold open) and every
    // first-time hint bit, at launch and through the cloud merge. A tutorial passed IN Season 2 stays passed.
    static void TutorialRestarts()
    {
        IntroLaunch.Reset();
        SeedOldSave();
        string[] hintKeys = FirstTimeHints.AllKeys();
        foreach (string hintKey in hintKeys) PlayerPrefs.SetInt(hintKey, 1);
        Check("tutorial, before: done, every hint seen, no cold open due",
              ColdOpen.Done && !ColdOpen.Due && FirstTimeHints.AllSeen && hintKeys.Length == FirstTimeHints.Count && hintKeys.Length >= 11);
        var tutBoot = Season2Migration.RunAtBoot();
        Check("tutorial, launch migration: the flag is cleared and the cold open is due",
              tutBoot == Season2Migration.BootResult.Migrated && !PlayerPrefs.HasKey(ProgressSnapshot.TutorialKey) && !ColdOpen.Done && ColdOpen.Due);
        Check("tutorial, launch migration: every first-time hint bit is cleared (" + hintKeys.Count(PlayerPrefs.HasKey) + " left)",
              !hintKeys.Any(PlayerPrefs.HasKey) && !FirstTimeHints.AllSeen && !FirstTimeHints.Seen(HintId.Elite) && !FirstTimeHints.Seen(HintId.AtlasLog));
        Check("tutorial, launch migration: PLAY and the dock lead to the home screen's cold open, not straight to a run",
              SpaceDock.Destination == IntroLaunch.HomeScene);

        // Passed again in Season 2: a later launch leaves it (and the hints seen since) alone.
        PlayerPrefs.SetString(ProgressSnapshot.TutorialKey, "true");
        FirstTimeHints.MarkSeen(HintId.Blink);
        var tutRelaunch = Season2Migration.RunAtBoot();
        Check("tutorial, Season 2 relaunch: a tutorial passed in Season 2 stays passed, its hints stay seen",
              tutRelaunch == Season2Migration.BootResult.AlreadyCurrent && ColdOpen.Done && !ColdOpen.Due && FirstTimeHints.Seen(HintId.Blink)
              && SpaceDock.Destination == "gameS1");

        // A fresh install has nothing to clear and is not migrated.
        ClearAll();
        foreach (string hintKey in hintKeys) PlayerPrefs.DeleteKey(hintKey);
        FirstTimeHints.MarkSeen(HintId.StarDust);
        var tutFresh = Season2Migration.RunAtBoot();
        Check("tutorial, fresh install: stamped only (a hint seen before the stamp is kept)",
              tutFresh == Season2Migration.BootResult.FreshInstall && FirstTimeHints.Seen(HintId.StarDust) && ColdOpen.Due);

        // The snapshot itself (the cloud save): migrated, the flag is off.
        var tutFake = Season2Migration.FakeOldSave();
        bool tutFakeWasDone = tutFake.hasDoneTut;
        Season2Migration.Migrate(tutFake);
        Check("tutorial, snapshot: a migrated save says the tutorial is not done", tutFakeWasDone && !tutFake.hasDoneTut);

        // Cloud merges. A Season 1 account restored onto a new device: migrated, not done.
        Season2Migration.MergeOutcome tutOutcome;
        var tutS1Cloud = Parse(OldJson(Snap(100, 500f, new[] { 1, 3 }, null, 1, false)));
        var tutRestored = Season2Migration.Merge(new ProgressSnapshot(), tutS1Cloud, null, out tutOutcome);
        Check("tutorial, cloud: a Season 1 save restored on a new device is migrated with the tutorial not done",
              tutOutcome.migrated && tutS1Cloud.hasDoneTut && !tutRestored.hasDoneTut);
        // Season 2 progress that passed the cold open again, meeting the Season 1 save: still passed, either way round.
        var tutS2Done = Snap(1000, 800f, new[] { 1, 2 }, null, SeasonConfig.CurrentSeason, true);
        var tutS2Local = Season2Migration.Merge(tutS2Done, tutS1Cloud, null, out tutOutcome);
        var tutS2Cloud = Season2Migration.Merge(tutS1Cloud, tutS2Done, null, out tutOutcome);
        Check("tutorial, cloud: a tutorial passed in Season 2 survives the merge with a Season 1 save",
              tutS2Local.hasDoneTut && tutS2Cloud.hasDoneTut);
        // Season 2 progress that has NOT passed it yet (this device migrated at launch): the Season 1 flag never comes back.
        var tutS2New = Snap(1000, 800f, new[] { 1, 2 }, null, SeasonConfig.CurrentSeason, true);
        tutS2New.hasDoneTut = false;
        var tutNewLocal = Season2Migration.Merge(tutS2New, tutS1Cloud, null, out tutOutcome);
        var tutNewCloud = Season2Migration.Merge(tutS1Cloud, tutS2New, null, out tutOutcome);
        Check("tutorial, cloud: a Season 1 save's tutorial flag never comes back into Season 2 progress",
              !tutNewLocal.hasDoneTut && !tutNewCloud.hasDoneTut);

        // After a merge that migrated, with the tutorial not done on the device: the device's hint bits go too.
        ClearAll();
        foreach (string hintKey in hintKeys) PlayerPrefs.SetInt(hintKey, 1);
        Season2Migration.AfterReconcile(new Season2Migration.MergeOutcome { migrated = true, refund = 0, rule = "season 1 restore" }, false);
        Check("tutorial, cloud: a migrating merge clears the device's hint bits", !hintKeys.Any(PlayerPrefs.HasKey));
        foreach (string hintKey in hintKeys) PlayerPrefs.SetInt(hintKey, 1);
        Season2Migration.AfterReconcile(new Season2Migration.MergeOutcome { migrated = false, rule = "same season" }, false);
        Check("tutorial, cloud: an ordinary merge leaves them", hintKeys.All(PlayerPrefs.HasKey));
        foreach (string hintKey in hintKeys) PlayerPrefs.DeleteKey(hintKey);
        Season2Migration.PopupShown();
    }

    static void ThresholdAndAboveUntouched()
    {
        foreach (int code in new[] { SeasonConfig.Season3VersionCode, SeasonConfig.Season3VersionCode + 7 })
        {
            SeedOldSave();
            PlayerPrefs.SetInt(Season2Migration.LastVersionKey, code);
            PlayerPrefs.SetInt(Season2Migration.DeviceSeasonKey, SeasonConfig.CurrentSeason);   // (this device ran that build itself)
            var r = Season2Migration.RunAtBoot();
            Check("version " + code + " (threshold or above): untouched", r == Season2Migration.BootResult.AlreadyCurrent
                  && DustShips.All(Owns) && OwnedSkinCount() == Skins.Length && Dust() == 1000f && RunScore.SavedBest == 5000
                  && !Season2Migration.PopupPending && PlayerPrefs.GetInt(Season2Migration.SeasonKey, 0) == SeasonConfig.CurrentSeason);
        }
        SeedOldSave();
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, SeasonConfig.CurrentSeason);
        PlayerPrefs.SetInt(Season2Migration.DeviceSeasonKey, SeasonConfig.CurrentSeason);
        Check("a save already stamped with the current season: untouched", Season2Migration.RunAtBoot() == Season2Migration.BootResult.AlreadyCurrent
              && DustShips.All(Owns) && Dust() == 1000f && !Season2Migration.PopupPending);
    }

    static void FreshInstall()
    {
        ClearAll();
        var r = Season2Migration.RunAtBoot();
        Check("fresh install: no migration, no refund, no message, stamped Season 2",
              r == Season2Migration.BootResult.FreshInstall && Dust() == 0f && !Season2Migration.PopupPending
              && PlayerPrefs.GetInt(Season2Migration.SeasonKey, 0) == SeasonConfig.CurrentSeason && PlayerPrefs.GetInt(Season2Migration.RefundedKey, 0) == 0);
        Check("fresh install: no message is queued on the home screen", Season2Popup.TryQueue(BackNavigator.HomeScene) == null);
        Check("fresh install: the next launch is already current", Season2Migration.RunAtBoot() == Season2Migration.BootResult.AlreadyCurrent);
    }

    static void ParseMarkers()
    {
        var current = Snap(5, 10f, new[] { 1 });
        var parsed = Parse(current.ToJson());
        Check("parse: a Season 2 blob keeps its markers", parsed.season == SeasonConfig.CurrentSeason && parsed.season2Refunded && parsed.lastVersionCode == SeasonConfig.Season3VersionCode);
        var old = Parse("{\"schemaVersion\":1,\"savedAtUtc\":5,\"currency\":12,\"boughtShips\":[1,3],\"hasDoneTut\":true}");
        Check("parse: a blob from before Season 2 (no season field) is Season 1, behind, not refunded",
              old.season == 0 && Season2Migration.EffectiveSeason(old) < SeasonConfig.CurrentSeason && Season2Migration.IsBehind(old) && !Season2Migration.RefundSettled(old));
        var rewritten = Parse(OldJson(Snap(5, 10f, new[] { 1 })));
        Check("parse: a Season 2 blob rewritten by an older build (fields dropped, board generation 3 kept) is still Season 2 and settled",
              rewritten.season == 0 && Season2Migration.EffectiveSeason(rewritten) == SeasonConfig.CurrentSeason && Season2Migration.RefundSettled(rewritten));
        Check("a snapshot made in code is in the current season", new ProgressSnapshot().season == SeasonConfig.CurrentSeason);
    }

    // ---------------------------------------------------------------- cloud merges (pure)

    static void CloudMerges()
    {
        Season2Migration.MergeOutcome o;
        long shipRefund = (long)shopingShips.Prices[3] * 65 / 100;

        // A Season 1 save restored on a new device: migrated once, refund on top of its balance.
        var s1 = Parse(OldJson(Snap(100, 500f, new[] { 1, 3, Paragon }, new[] { 301 }, 1, false, 9000)));
        var fresh = new ProgressSnapshot();
        var restored = Season2Migration.Merge(fresh, s1, null, out o);
        long r1 = Season2Migration.RefundFor(s1);
        Check("restore: a Season 1 cloud save on a fresh device is migrated once (balance + refund, stock, Paragon kept, best cleared)",
              o.migrated && o.refund == r1 && Mathf.Approximately(restored.currency, 500f + r1)
              && restored.boughtShips.SequenceEqual(new[] { 1, Paragon }) && restored.ownedSkins.Length == 0 && restored.bestScore == 0
              && restored.season == SeasonConfig.CurrentSeason && restored.season2Refunded);
        var none = Season2Migration.Merge(null, s1, null, out o);
        Check("restore: no local snapshot at all migrates the same way", o.migrated && Mathf.Approximately(none.currency, 500f + r1));

        // The same S2 result merged with the same S1 save again (an old device uploads it again): never re-granted.
        var again = Season2Migration.Merge(restored, s1, null, out o);
        Check("S1 into S2: no second refund, the S2 balance and stock purchases win",
              !o.migrated && o.refund == 0 && Mathf.Approximately(again.currency, restored.currency)
              && again.boughtShips.SequenceEqual(new[] { 1, Paragon }) && again.bestScore == 0);

        // An old device's newer S1 save (more dust, more ships, a better score) cannot overwrite S2 progress.
        var s2 = Snap(1000, 800f, new[] { 1, 2 }, new[] { 201 }, SeasonConfig.CurrentSeason, true, 300);
        var newerOld = Parse(OldJson(Snap(999999, 99999f, new[] { 1, 3, 4, 5 }, new[] { 301, 401 }, 1, false, 99999)));
        foreach (bool cloudIsOld in new[] { true, false })
        {
            var m = cloudIsOld ? Season2Migration.Merge(s2, newerOld, null, out o) : Season2Migration.Merge(newerOld, s2, null, out o);
            Check("S1 into S2 (" + (cloudIsOld ? "cloud" : "local") + " is the old one, and newer): the S2 marker wins",
                  !o.migrated && o.refund == 0 && Mathf.Approximately(m.currency, 800f)
                  && m.boughtShips.SequenceEqual(new[] { 1, 2 }) && m.ownedSkins.SequenceEqual(new[] { 201 })
                  && m.bestScore == 300 && m.season == SeasonConfig.CurrentSeason && m.season2Refunded);
        }

        // Atlas Log across seasons: the Season 2 side wins, a Season 1 save adds nothing back (only its reward marks and
        // achievement acks, which are kept).
        var f = Found();
        var s2AtlasLog = Snap(2000, 10f, new[] { 1 }, null, SeasonConfig.CurrentSeason, true);
        s2AtlasLog.codexSeen = new[] { f[2].id };
        var s1AtlasLog = Snap(1999, 10f, new[] { 1 }, null, 1, false);
        s1AtlasLog.codexSeen = new[] { f[0].id, f[1].id, "music_ember" };
        s1AtlasLog.codexNew = new[] { f[1].id };
        s1AtlasLog.codexNewAck = new[] { f[0].id, AchAck };
        s1AtlasLog.codexPaid = new[] { f[0].id };
        s1AtlasLog.codexKilled = f[0].id + ":4";
        s1AtlasLog.codexHurt = f[1].id + ":9";
        s1AtlasLog.fusionLog = FusionLog;
        s1AtlasLog = Parse(OldJson(s1AtlasLog));
        foreach (bool cloudIsOld in new[] { true, false })
        {
            var m = cloudIsOld ? Season2Migration.Merge(s2AtlasLog, s1AtlasLog, null, out o) : Season2Migration.Merge(s1AtlasLog, s2AtlasLog, null, out o);
            Check("atlas log: S1 into S2 (" + (cloudIsOld ? "cloud" : "local") + " is the old one): only the S2 discoveries, no S1 tally or combo",
                  m.codexSeen.SequenceEqual(new[] { f[2].id }) && m.codexNew.Length == 0 && m.codexNewAck.SequenceEqual(new[] { AchAck })
                  && m.codexKilled == "" && m.codexHurt == "" && m.fusionLog == "" && m.codexPaid.SequenceEqual(new[] { f[0].id }));
        }
        // Worlds across seasons: the Season 2 side wins, Season 1's worlds (merged by max) never come back.
        var s2Worlds = Snap(3000, 10f, new[] { 1 }, null, SeasonConfig.CurrentSeason, true);
        s2Worlds.highestWorld = 1; s2Worlds.currentWorld = 1; s2Worlds.startWorld = 1;
        var s1Worlds = Snap(2999, 10f, new[] { 1 }, null, 1, false);
        s1Worlds.highestWorld = 5; s1Worlds.currentWorld = 4; s1Worlds.startWorld = 4;
        s1Worlds = Parse(OldJson(s1Worlds));
        foreach (bool cloudIsOld in new[] { true, false })
        {
            var m = cloudIsOld ? Season2Migration.Merge(s2Worlds, s1Worlds, null, out o) : Season2Migration.Merge(s1Worlds, s2Worlds, null, out o);
            Check("worlds: S1 into S2 (" + (cloudIsOld ? "cloud" : "local") + " is the old one, further): the S2 worlds stand",
                  m.highestWorld == 1 && m.currentWorld == 1 && m.startWorld == 1);
        }
        var s1WorldsRestored = Season2Migration.Merge(new ProgressSnapshot(), s1Worlds, null, out o);
        Check("worlds: a S1 cloud save restored on a fresh device starts from Space",
              o.migrated && s1WorldsRestored.highestWorld == 0 && s1WorldsRestored.currentWorld == 0 && s1WorldsRestored.startWorld == 0);

        var s1Restored = Season2Migration.Merge(new ProgressSnapshot(), s1AtlasLog, null, out o);
        Check("atlas log: a S1 cloud save restored on a fresh device arrives with a fresh atlas log (reward marks kept)",
              o.migrated && s1Restored.codexSeen.Length == 0 && s1Restored.codexKilled == "" && s1Restored.fusionLog == ""
              && s1Restored.codexPaid.SequenceEqual(new[] { f[0].id }) && s1Restored.codexNewAck.SequenceEqual(new[] { AchAck }));
        var s2Pair = Snap(2001, 10f, new[] { 1 }, null, SeasonConfig.CurrentSeason, true);
        s2Pair.codexSeen = new[] { f[0].id };
        Check("atlas log: two S2 saves still union their discoveries (ordinary merge)",
              Season2Migration.Merge(s2AtlasLog, s2Pair, null, out o).codexSeen.Length == 2);

        // Two Season 2 saves merge exactly as before (ProgressMerge), refund mark ORed.
        var a = Snap(10, 100f, new[] { 1, 2 }, null, SeasonConfig.CurrentSeason, true);
        var b = Snap(20, 200f, new[] { 1, 3 }, null, SeasonConfig.CurrentSeason, false);
        var same = Season2Migration.Merge(a, b, null, out o);
        var plain = ProgressMerge.Merge(a, b);
        Check("S2 + S2: the ordinary merge rules, the refund mark kept", !o.migrated && same.ContentKey() == plain.ContentKey() && same.season2Refunded);

        // This device migrated its own S1 save at launch; the account's cloud save is still S1 with one more ship.
        var backup = Parse(OldJson(Snap(50, 1000f, new[] { 1, 2 }, null, 1, false)));
        var deviceAfterBoot = Clone(backup);
        long bootRefund = Season2Migration.Migrate(deviceAfterBoot);
        deviceAfterBoot.savedAtUtc = 60;
        var cloudS1 = Parse(OldJson(Snap(55, 1200f, new[] { 1, 2, 3 }, null, 1, false)));
        var replay = Season2Migration.Merge(deviceAfterBoot, cloudS1, backup, out o);
        var s1Merged = ProgressMerge.Merge(backup, cloudS1);
        long topUp = Season2Migration.RefundFor(s1Merged) - Season2Migration.RefundFor(backup);
        float expected = deviceAfterBoot.currency + (s1Merged.currency - backup.currency) + topUp;
        Check("replay: the cloud's S1 dust and 65% of its extra ship are added once (" + expected + ", got " + replay.currency + ")",
              o.usedS1Backup && o.refund == topUp && Math.Abs(topUp - shipRefund) <= 1 && Mathf.Approximately(replay.currency, expected)
              && replay.boughtShips.SequenceEqual(new[] { 1 }) && bootRefund == (long)shopingShips.Prices[2] * 65 / 100);
        var replayAgain = Season2Migration.Merge(replay, cloudS1, null, out o);
        Check("replay: done once (the next merge with that S1 save adds nothing)", o.refund == 0 && Mathf.Approximately(replayAgain.currency, replay.currency));

        // A new player's S2 progress (no S1 data, never refunded) signs in to an account whose save is S1.
        var newPlayer = Snap(70, 40f, new[] { 1 }, null, SeasonConfig.CurrentSeason, false);
        newPlayer.highestWorld = 1;
        var account = Parse(OldJson(Snap(65, 300f, new[] { 1, 3 }, null, 1, false)));
        var joined = Season2Migration.Merge(newPlayer, account, null, out o);
        Check("separate histories: both balances and one refund", o.migrated && o.refund == shipRefund
              && Mathf.Approximately(joined.currency, 340f + shipRefund) && joined.season2Refunded);
        var joinedAgain = Season2Migration.Merge(joined, account, null, out o);
        Check("separate histories: the refund is granted once per account", !o.migrated && Mathf.Approximately(joinedAgain.currency, joined.currency));

        // Reconcile (CloudSync) uses the season merge on both the same-account and the switched path.
        bool switched;
        var backups = new AccountBackups();
        var viaReconcile = CloudSync.Reconcile(fresh, s1, "acc", "acc", backups, 1, out switched);
        Check("CloudSync.Reconcile migrates a Season 1 cloud save", !switched && Mathf.Approximately(viaReconcile.currency, 500f + r1));
        var switchedTo = CloudSync.Reconcile(s2, s1, "acc-B", "acc-A", backups, 1, out switched);
        Check("CloudSync.Reconcile on an account switch migrates the new account's Season 1 save", switched
              && Mathf.Approximately(switchedTo.currency, 500f + r1) && switchedTo.season2Refunded);
    }

    static ProgressSnapshot Clone(ProgressSnapshot s) { return Season2Migration.Clone(s); }

    // ---------------------------------------------------------------- CloudSync end to end

    sealed class Account : IPlayerAccount
    {
        public string cloudJson;
        public string id = "s2-player";
        public bool hangSignIn;
        public readonly List<string> writes = new List<string>();
        bool signedIn;
        public string PlatformName { get { return "fake"; } }
        public bool IsSignedIn { get { return signedIn; } }
        public string PlayerId { get { return signedIn ? id : null; } }
        public void SignIn(bool interactive, Action<bool> done) { if (hangSignIn) return; signedIn = true; done(true); }
        public void LoadCloudSave(Action<bool, string> done) { done(true, cloudJson); }
        public void WriteCloudSave(string json, Action<bool> done) { writes.Add(json); cloudJson = json; done(true); }
    }

    static CloudSync Launch(Account a, long now)
    {
        PlayerAccounts.Current = a;
        var sync = new CloudSync(a, () => now) { CanApplyNow = () => true };
        CloudSync.SetInstance(sync);
        sync.Start();
        sync.Poll(urgent: true, force: true);
        return sync;
    }

    static void CloudSyncEndToEnd()
    {
        // Device A: a Season 1 player updates. Launch migrates, then the cloud (the same Season 1 progress) is merged.
        SeedOldSave();
        var oldCloud = OldJson(ProgressSnapshot.Capture(10));
        Season2Migration.RunAtBoot();
        float afterBoot = Dust();
        var a = new Account { cloudJson = oldCloud };
        Launch(a, 100000);
        Check("device A: the account's matching Season 1 cloud save adds nothing (no double refund)",
              Mathf.Approximately(Dust(), afterBoot) && !DustShips.Any(Owns));
        Check("device A: the uploaded cloud save is Season 2 and refunded", a.writes.Count > 0
              && Parse(a.cloudJson).season == SeasonConfig.CurrentSeason && Parse(a.cloudJson).season2Refunded);
        Check("device A: the backup is cleared after the first merge", Season2Migration.LoadS1Backup(a.id) == null);
        string s2Cloud = a.cloudJson;

        // Device B: a fresh install restores the Season 2 cloud save: never migrated again, no message.
        ClearAll();
        Season2Migration.RunAtBoot();
        var b = new Account { cloudJson = s2Cloud };
        Launch(b, 200000);
        Check("device B: a Season 2 cloud save restores as is (same balance, no refund, no message)",
              Mathf.Approximately(Dust(), afterBoot) && !Season2Migration.PopupPending && Owns(Paragon));

        // Device C: a fresh install restores a Season 1 cloud save (the player's old phone is gone): migrated once.
        ClearAll();
        Season2Migration.RunAtBoot();
        var c = new Account { cloudJson = oldCloud };
        Launch(c, 300000);
        Check("device C: a Season 1 cloud save restored on a new device is migrated once, with the message",
              Mathf.Approximately(Dust(), 1000f + ExpectedRefund()) && !DustShips.Any(Owns) && Owns(Paragon)
              && Season2Migration.PopupPending && Season2Migration.PopupAmount == ExpectedRefund()
              && RunScore.SavedBest == 0 && Parse(c.cloudJson).season2Refunded);
        // ...and an older build on another device then uploads Season 1 progress again: no re-grant.
        float settled = Dust();
        c.cloudJson = oldCloud;
        Launch(c, 400000);
        Check("device C: an S1 save uploaded again by an old device never re-grants", Mathf.Approximately(Dust(), settled) && !DustShips.Any(Owns));
        Season2Migration.PopupShown();
    }

    // ---------------------------------------------------------------- the message

    static void Popup()
    {
        ClearAll();
        Season2Migration.FlagPopup(12345, false);
        var hung = new Account { hangSignIn = true };
        var sync = new CloudSync(hung, () => 1);
        CloudSync.SetInstance(sync);
        sync.Start();
        var popup = Season2Popup.TryQueue(BackNavigator.HomeScene);
        popup.Tick();
        Check("message: waits while the sign-in is still running", popup != null && !popup.Showing);
        Check("message: only queued on the home screen", Season2Popup.TryQueue("leaderboardS3") == null);
        CloudSync.SetInstance(null);
        Season2Migration.FlagPopup(100, true);
        popup.Tick();
        Check("message: shows once the cloud has settled, with the full amount", popup.Showing && popup.Amount == 12445
              && popup.RefundText.text == "+12,445 STAR DUST REFUNDED" && popup.MessageText.text == SeasonConfig.PopupMessage);
        Check("message: the note says the journey restarts from Space, the atlas log started fresh and achievements are kept",
              popup.NoteText.text == SeasonConfig.PopupNote && SeasonConfig.PopupNote.Contains("STARTS AGAIN FROM SPACE")
              && SeasonConfig.PopupNote.Contains("ATLAS LOG") && SeasonConfig.PopupNote.Contains("ACHIEVEMENTS ARE KEPT"));
        Check("message: the note fits its box whole at its smallest size (nothing truncated)", NoteFits(popup.NoteText));
        Check("message: AkiraPalette styling (amber refund line, bone message)",
              popup.RefundText.color == AkiraPalette.Amber && popup.MessageText.color == AkiraPalette.Bone);
        popup.OkButton.onClick.Invoke();
        Check("message: dismissed once, never again", !Season2Migration.PopupPending && Season2Popup.Current == null
              && Season2Popup.TryQueue(BackNavigator.HomeScene) == null);
        Check("message text is exact", SeasonConfig.PopupMessage ==
              "Welcome to Season 3! Your stardust has been refunded and the scoreboard has been reset for the new season.");
    }

    // ---------------------------------------------------------------- boards

    static void SubmitsToSeason2Boards()
    {
        ClearAll();
        PlayerPrefs.SetString(ProgressSnapshot.TutorialKey, "true");
        PlayerPrefs.SetInt(ShipId.SelectedKey, ShipId.Starter);
        PlayerPrefs.SetString(ShipId.OwnedKey(ShipId.Starter), "True");
        startMenu.youAreInTutorial = false;
        LeaderboardService.CloudSettling = () => false;
        foreach (bool ios in new[] { false, true })
        {
            PlayerPrefs.DeleteKey(LeaderboardService.PendingKey);
            PlayerPrefs.DeleteKey(LeaderboardService.SubmittedKey);
            PlayerPrefs.DeleteKey(LeaderboardService.BoundPlayerKey);
            PlayerPrefs.SetInt(LeaderboardService.NormalBestKey, 0);
            PlayerPrefs.SetInt(LeaderboardService.BoostedBestKey, 0);
            var fake = new FakeLeaderboards();
            var service = new LeaderboardService(fake, () => 0f) { Ios = ios, PlayerId = () => "gp-S2" };
            LeaderboardService.Instance = service;
            service.SubmitRun(new LeaderboardRunStats { score = 4321, starDust = 3f, worldsCleared = 1, startShip = 1, startHearts = 3 });
            service.SubmitRun(new LeaderboardRunStats { score = 999, starDust = 1f, worldsCleared = 1, startShip = 1, startHearts = 3, powerUps = 1, dustEarned = 2f });
            service.Flush();
            string top = ios ? SeasonConfig.GameCenterBoardIds.TopScore : SeasonConfig.PlayGamesBoardIds.TopScore;
            string boosted = ios ? SeasonConfig.GameCenterBoardIds.BoostedRuns : SeasonConfig.PlayGamesBoardIds.BoostedRuns;
            string s1Top = ios ? SeasonConfig.Season1BoardIds.GameCenterTopScore : SeasonConfig.Season1BoardIds.PlayTopScore;
            string s1Boosted = ios ? SeasonConfig.Season1BoardIds.GameCenterBoostedRuns : SeasonConfig.Season1BoardIds.PlayBoostedRuns;
            string s2Top = ios ? SeasonConfig.Season2BoardIds.GameCenterTopScore : SeasonConfig.Season2BoardIds.PlayTopScore;
            string s2Boosted = ios ? SeasonConfig.Season2BoardIds.GameCenterBoostedRuns : SeasonConfig.Season2BoardIds.PlayBoostedRuns;
            if (ios)
                Check("Game Center: Season 3 has NEW boards (the _s3 ids), not the ones Season 1 and 2 used",
                      top != s1Top && boosted != s1Boosted && top != s2Top && boosted != s2Boosted
                      && top == "me.hapticgate.pause.top_score_s3" && boosted == "me.hapticgate.pause.boosted_runs_s3"
                      && s2Top == "me.hapticgate.pause.top_score" && s2Boosted == "me.hapticgate.pause.boosted_runs");
            else
                Check("Play Games: Season 3 has NEW boards (Top Score / Power-Ups (Season 3)), not Season 1's or 2's",
                      top != s1Top && boosted != s1Boosted && top != s2Top && boosted != s2Boosted && top != boosted
                      && s2Top == "CgkIopqxqbAPEAIQRQ" && s2Boosted == "CgkIopqxqbAPEAIQRg"
                      && s1Top == "CgkIopqxqbAPEAIQRA" && s1Boosted == "CgkIopqxqbAPEAIQQg");
            Check((ios ? "Game Center" : "Play Games") + ": the run goes to the Top Score board",
                  fake.Submissions.Any(x => x.board == top && x.score == 4321));
            Check((ios ? "Game Center" : "Play Games") + ": the boosted run goes to the Power-Ups board",
                  fake.Submissions.Any(x => x.board == boosted && x.score == 999));
            Check((ios ? "Game Center" : "Play Games") + ": each run is sent once, only to those two boards",
                  fake.Submissions.Count(x => x.board == top) == 1 && fake.Submissions.Count(x => x.board == boosted) == 1
                  && fake.Submissions.All(x => x.board == top || x.board == boosted));
            Check((ios ? "Game Center" : "Play Games") + ": nothing is sent to a Season 1 or Season 2 board",
                  !fake.Submissions.Any(x => x.board == s1Top || x.board == s1Boosted || x.board == s2Top || x.board == s2Boosted));
        }
        Check("shared board: every season writes the Season 1 collections (one row per player, tagged by season); since Season 3 "
              + "the s2_ collections are the read-only Season 2 archive, deleted with the rest",
              SharedBoardLimits.Collection(SharedTable.Main) == "main" && SharedBoardLimits.Collection(SharedTable.Power) == "power"
              && SeasonConfig.AllSharedCollections.Length == 4 && SeasonConfig.AllSharedCollections.Contains("main")
              && SeasonConfig.AllSharedCollections.Contains("power") && SeasonConfig.AllSharedCollections.Contains(SeasonConfig.SharedArchiveMain)
              && SeasonConfig.AllSharedCollections.Contains(SeasonConfig.SharedArchivePower));
        Check("Season 3 (1.5.0): the game season (economy) and the board season are both 3, and the native boards are new (generation 4)",
              SeasonConfig.CurrentSeason == 3 && SeasonConfig.BoardSeason == 3 && SeasonConfig.LeaderboardGeneration == 4);
        SharedSeasonRows();
        Check("board generation: LeaderboardBoards follows SeasonConfig", LeaderboardBoards.CurrentSeason == SeasonConfig.LeaderboardGeneration);
    }

    // The shared board across the season change: a Season 1 row (no `season`), the Season 2 client's first upload, and an
    // old 1.1.x client still writing (FakeSharedBoard applies SharedBoardLimits, the mirror of firebase/firestore.rules).
    static void SharedSeasonRows()
    {
        var saved = SharedLeaderboardService.HasInstance ? SharedLeaderboardService.Instance : null;
        try
        {
            ClearAll();
            PlayerPrefs.SetString(ProgressSnapshot.TutorialKey, "true");
            startMenu.youAreInTutorial = false;
            float clock = 100f;
            var board = new FakeSharedBoard { Now = 1000000 };
            var s1Row = new SharedDoc { name = "KANEDA", platform = SharedBoardLimits.Android, score = 50000, dust = 9000, worlds = 12, updatedAtMs = 900000L * 1000 };
            s1Row.run = SharedRun.Blank(); s1Row.run.ship = 5; s1Row.run.hearts = 4;
            board.Seed(SharedTable.Main, board.Uid, s1Row);
            var other = new SharedDoc { name = "TETSUO", platform = SharedBoardLimits.Ios, score = 7000, dust = 100, worlds = 2 };
            board.Seed(SharedTable.Main, "uid-s1-only", other);
            var svc = new SharedLeaderboardService(board, () => clock)
            {
                PlatformSignedIn = () => true, Disconnected = () => false, PlayerName = () => "KANEDA", UnixNow = () => 1700000000,
            };
            SharedLeaderboardService.Instance = svc;
            PlayerPrefs.SetString(SharedLeaderboardService.BoundUidKey, board.Uid);   // the device is already bound (no backfill)
            PlayerPrefs.SetInt(SharedLeaderboardService.SharingKey, 1);
            Check("shared S2: the first Season 2 run is offered even far below the Season 1 row",
                  svc.OfferRun(new LeaderboardRunStats { score = 1200, starDust = 2f, worldsCleared = 1, startShip = 1, startHearts = 3 }) == 3);
            svc.FlushNow();
            var row = board.Get(SharedTable.Main, board.Uid);
            Check("shared S2: the first Season 2 upload replaces the Season 1 row (lower score), tagged season 2",
                  row != null && row.score == 1200 && row.dust == 200 && row.worlds == 1 && row.season == SeasonConfig.BoardSeason && row.run.ship == 1);
            clock += 30f; board.Now += 30;
            svc.OfferRun(new LeaderboardRunStats { score = 900, starDust = 1f, worldsCleared = 1, startShip = 2, startHearts = 3 });
            svc.FlushNow();
            Check("shared S2: later Season 2 runs are best-of within the season (a lower one changes nothing)",
                  board.Get(SharedTable.Main, board.Uid).score == 1200 && board.Get(SharedTable.Main, board.Uid).run.ship == 1);
            Check("shared S2: the untouched player keeps their Season 1 row and score",
                  board.Get(SharedTable.Main, "uid-s1-only").score == 7000 && board.Get(SharedTable.Main, "uid-s1-only").EffectiveSeason == 1);

            // An old 1.1.x client: its writes carry no season, so it is a Season 1 writer.
            board.Now += 30;
            var oldOverlay = new SharedDoc();
            var oldRun = SharedRun.Blank(); oldRun.score = 60000; oldRun.ship = 5; oldRun.hearts = 4;
            oldOverlay.Offer(oldRun);
            bool changed;
            var merged = SharedBoardMerge.Apply(board.Get(SharedTable.Main, board.Uid), oldOverlay, "KANEDA", out changed);
            Check("shared S2: client guard: a Season 1 write onto a Season 2 row writes nothing", !changed && merged.score == 1200);
            var oldDoc = board.Get(SharedTable.Main, board.Uid).Clone();
            oldDoc.season = 0; oldDoc.score = 60000;
            Check("shared S2: rules mirror: an update without `season` onto a Season 2 row is refused, even a higher score",
                  !SharedBoardLimits.AllowUpdate(board.Get(SharedTable.Main, board.Uid), oldDoc, SharedTable.Main, 100, SharedBoardLimits.ProviderAndroid));
            oldDoc.season = 1;
            Check("shared S2: rules mirror: a lower season is refused too",
                  !SharedBoardLimits.AllowUpdate(board.Get(SharedTable.Main, board.Uid), oldDoc, SharedTable.Main, 100, SharedBoardLimits.ProviderAndroid));
        }
        finally
        {
            SharedLeaderboardService.Instance = saved;
            foreach (string k in new[] { SharedLeaderboardService.PendingKey, SharedLeaderboardService.SubmittedKey, SharedLeaderboardService.BoundUidKey })
                PlayerPrefs.DeleteKey(k);
        }
    }

    // ---------------------------------------------------------------- the fake Season 1 save (tests)

    static void DeveloperSimulation()
    {
        var fake = Season2Migration.FakeOldSave();
        Check("dev simulation: the fake save is a Season 1 save with data", Season2Migration.IsBehind(fake));
        long refund = Season2Migration.Migrate(fake);
        Check("dev simulation: the fake save migrates (refund, stock, Paragon kept, atlas log fresh)", refund > 0
              && fake.boughtShips.SequenceEqual(new[] { 1, Paragon }) && fake.adFree && fake.codexSeen.Length == 0 && fake.codexKilled == ""
              && fake.highestWorld == 0 && fake.currentWorld == 0);
    }

// ---------------------------------------------------------------- Season 3 (1.5.0): the economy resets again

    const int S2LastVersion = 10041;   // 1.4.0, the last Season 2 release

    // A Season 2 player updating to 1.5.0: SeedOldSave's purchases, stamped Season 2 with the Season 2 refund granted, and
    // two dust packs in the IAP ledger (2,500 + 850 = 3,350 bought with money, all in Season 2).
    static void SeedSeason2Save(bool withPacks = true)
    {
        SeedOldSave();
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, 2);
        PlayerPrefs.SetInt(Season2Migration.LastVersionKey, S2LastVersion);
        PlayerPrefs.SetInt(Season2Migration.RefundedKey, 1);
        if (!withPacks) return;
        PlayerPrefs.SetInt(IapDustLedger.ResetSeasonKey, 2);
        IapDustLedger.Store(new[] { IapDustLedger.Entry(IapDustLedger.IdOf("s3-pack-a"), 2500, 2), IapDustLedger.Entry(IapDustLedger.IdOf("s3-pack-b"), 850, 2) });
    }

    // The documented formula, written out (not SeasonRefund): money dust spent at 100%, the rest at 65%, rounded down.
    static long Formula(long spent, long packs)
    {
        long money = Math.Min(spent, Math.Max(0L, packs));
        return money + (spent - money) * 65 / 100;
    }

    // A SECOND PHONE ON AN OLDER BUILD READ THE ACCOUNT'S SEASON 3 CLOUD SAVE: every build since Season 2 raises the device's season
    // stamp from the cloud save, so the phone says "season 3" without ever having been reset. This build must still reset it (once,
    // with no second refund: the account was paid on the other phone), and must leave a real Season 3 device alone.
    static void Season3CloudStampedDevice()
    {
        SeedSeason2Save();
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, 3);                                   // ProgressSnapshot.Apply (1.4.x): markers only move forward
        PlayerPrefs.SetInt(Season2Migration.LastVersionKey, SeasonConfig.Season3VersionCode);
        PlayerPrefs.SetInt(LeaderboardService.SeasonKey, SeasonConfig.LeaderboardGeneration);
        PlayerPrefs.SetInt(IapDustLedger.ResetSeasonKey, 3);                                 // the other phone's reset (1.4.x keeps this field)
        PlayerPrefs.SetInt(LeaderboardService.NormalBestKey, 4321);                          // a Season 2 best, still on the device
        float dustBefore = Dust();
        bool notBooted = !Season2Migration.DeviceBootedThisSeason;
        var r = Season2Migration.RunAtBoot();
        Check("S3 cloud stamp: a phone stamped Season 3 by the cloud save alone is still reset (ships, colours, records back to stock)",
              notBooted && r == Season2Migration.BootResult.Migrated && !DustShips.Any(Owns) && OwnedSkinCount() == 0 && RunScore.SavedBest == 0
              && LeaderboardService.LocalBest(false) == 0 && Owns(Paragon) && AdFree.IsActive);
        Check("S3 cloud stamp: no second refund (the account was refunded on its other phone): the balance is unchanged (" + Dust() + ")",
              Mathf.Approximately(Dust(), dustBefore));
        Check("S3 cloud stamp: the device is now marked as booted into Season 3 and the next launch changes nothing",
              PlayerPrefs.GetInt(Season2Migration.DeviceSeasonKey, 0) == 3 && Season2Migration.DeviceBootedThisSeason
              && Season2Migration.RunAtBoot() == Season2Migration.BootResult.AlreadyCurrent && Mathf.Approximately(Dust(), dustBefore));
        Season2Migration.PopupShown();

        // the same phone, with no settlement field on its save (a build older than the IAP ledger rewrote it): still no refund -- the
        // stamp itself can only have come from the account's save after another phone's reset
        SeedSeason2Save(false);
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, 3);
        PlayerPrefs.SetInt(Season2Migration.LastVersionKey, SeasonConfig.Season3VersionCode);
        Check("S3 cloud stamp: no refund either when the save carries no settlement field (" + Dust() + ")",
              Season2Migration.RunAtBoot() == Season2Migration.BootResult.Migrated && !DustShips.Any(Owns) && Mathf.Approximately(Dust(), 1000f));
        Season2Migration.PopupShown();

        // THE RESET DIES AFTER ITS JOURNAL, and the rest of that launch writes the shared board's stamp (Install runs on): the next
        // launch still resets, still without a refund
        SeedSeason2Save();
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, 3);
        PlayerPrefs.SetInt(Season2Migration.LastVersionKey, SeasonConfig.Season3VersionCode);
        PlayerPrefs.SetInt(IapDustLedger.ResetSeasonKey, 3);
        float crashDust = Dust();
        Season2Migration.TestCrashAfterJournal = () => { throw new InvalidOperationException("simulated crash after the journal"); };
        bool threw = false;
        try { Season2Migration.RunAtBoot(); } catch (InvalidOperationException) { threw = true; }
        Season2Migration.TestCrashAfterJournal = null;
        PlayerPrefs.SetInt(SharedLeaderboardService.BoardSeasonKey, SeasonConfig.BoardSeason);   // (SharedLeaderboardService.Install, later in the failed launch)
        bool stillOwed = PlayerPrefs.GetInt(Season2Migration.CloudStampedKey, 0) == 1 && !Season2Migration.DeviceBootedThisSeason;
        var resumedCloud = Season2Migration.RunAtBoot();
        Check("S3 cloud stamp: a reset that died after its journal is finished on the next launch, no refund, though the shared board's stamp was written in between [threw " + threw + ", owed " + stillOwed + "]",
              threw && stillOwed && resumedCloud == Season2Migration.BootResult.Migrated && !DustShips.Any(Owns) && Mathf.Approximately(Dust(), crashDust)
              && PlayerPrefs.GetInt(Season2Migration.CloudStampedKey, 0) == 0 && PlayerPrefs.GetInt(Season2Migration.PendingKey, 0) == 0
              && Season2Migration.RunAtBoot() == Season2Migration.BootResult.AlreadyCurrent);
        Season2Migration.PopupShown();
        PlayerPrefs.DeleteKey(SharedLeaderboardService.BoardSeasonKey);

        // ... and one that died BEFORE its journal (only the owed mark is on disk)
        SeedSeason2Save();
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, 3);
        PlayerPrefs.SetInt(Season2Migration.LastVersionKey, SeasonConfig.Season3VersionCode);
        PlayerPrefs.SetInt(Season2Migration.CloudStampedKey, 1);
        PlayerPrefs.SetInt(SharedLeaderboardService.BoardSeasonKey, SeasonConfig.BoardSeason);
        Check("S3 cloud stamp: a launch that died before the journal still owes the reset (the shared board's later stamp is no proof)",
              Season2Migration.RunAtBoot() == Season2Migration.BootResult.Migrated && !DustShips.Any(Owns) && Mathf.Approximately(Dust(), 1000f));
        Season2Migration.PopupShown();
        PlayerPrefs.DeleteKey(SharedLeaderboardService.BoardSeasonKey);

        // a 1.5 development build (before DeviceSeasonKey) that already reset: known by the shared board's device-local season stamp
        SeedSeason2Save();
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, 3);
        PlayerPrefs.SetInt(Season2Migration.LastVersionKey, SeasonConfig.Season3VersionCode);
        PlayerPrefs.SetInt(SharedLeaderboardService.BoardSeasonKey, SeasonConfig.BoardSeason);
        Check("S3 cloud stamp: a device a Season 3 build already ran on (the shared board's own stamp) is untouched",
              Season2Migration.RunAtBoot() == Season2Migration.BootResult.AlreadyCurrent && DustShips.All(Owns) && Dust() == 1000f && !Season2Migration.PopupPending
              && PlayerPrefs.GetInt(Season2Migration.DeviceSeasonKey, 0) == 3);
        PlayerPrefs.DeleteKey(SharedLeaderboardService.BoardSeasonKey);

        // a fresh install stamps the device itself
        ClearAll();
        Check("S3 cloud stamp: a fresh install is marked as booted into the season by its own first launch",
              Season2Migration.RunAtBoot() == Season2Migration.BootResult.FreshInstall && PlayerPrefs.GetInt(Season2Migration.DeviceSeasonKey, 0) == 3);
    }

    static void Season3Reset()
    {
        // ---- a Season 2 save with real-money packs ----
        SeedSeason2Save();
        long spent = ExpectedSpent();
        long refund = Formula(spent, 3350);
        Check("S3 refund: a Season 2 save is behind the current season (so it is reset once)",
              SeasonConfig.CurrentSeason == 3 && Season2Migration.IsBehind(ProgressSnapshot.Capture(1)));
        var result = Season2Migration.RunAtBoot();
        Check("S3: a Season 2 save is reset once", result == Season2Migration.BootResult.Migrated);
        Check("S3 refund: balance 1000 + 3,350 of pack dust at 100% + 65% of the rest of the " + spent + " spent = " + (1000 + refund) + " (got " + Dust() + ")",
              spent > 3350 && Mathf.Approximately(Dust(), 1000f + refund));
        Check("S3: dust ships, colours, boosters back to stock, starter kept, the flown ship is the starter",
              !DustShips.Any(Owns) && Owns(ShipId.Starter) && OwnedSkinCount() == 0 && PlayerPrefs.GetInt(ShipId.SelectedKey, 0) == ShipId.Starter
              && Boosters.AllKeys.Where(k => k.Contains("Bought") || k.Contains("Used")).All(k => PlayerPrefs.GetInt(k, 0) == 0));
        Check("S3: records go like Season 2 (best score, bests, queues, shared cache), the atlas log is fresh, the worlds are back to Space",
              RunScore.SavedBest == 0 && LeaderboardService.LocalBest(false) == 0 && LeaderboardService.LocalBest(true) == 0
              && !PlayerPrefs.HasKey(LeaderboardService.PendingKey) && !PlayerPrefs.HasKey(SharedLeaderboardService.CachePrefix + "0_0")
              && !PlayerPrefs.HasKey(AtlasLog.PrefsKey) && !PlayerPrefs.HasKey(ProgressSnapshot.HighestWorldKey) && PlayerStartWorld.Highest == 0);
        Check("S3 kept: the IAP Paragon (owned), Remove Ads, the atlas log reward marks",
              Owns(Paragon) && ShipId.IsOwned(Paragon) && AdFree.IsActive && PlayerPrefs.GetString(AtlasLog.PaidKey, "") == Found()[0].id);
        Check("S3 kept: every dust pack in the IAP ledger (lifetime 3,350), since-reset back to 0, reset season 3",
              IapDustLedger.LifetimeDust == 3350 && IapDustLedger.SinceResetDust == 0 && IapDustLedger.ResetSeason == 3);
        Check("S3 markers: season 3, the 1.5.0 version code, refunded for season 3, board generation 4, journal cleared",
              PlayerPrefs.GetInt(Season2Migration.SeasonKey, 0) == 3 && PlayerPrefs.GetInt(Season2Migration.LastVersionKey, 0) == SeasonConfig.Season3VersionCode
              && PlayerPrefs.GetInt(Season2Migration.RefundedSeasonKey, 0) == 3 && PlayerPrefs.GetInt(LeaderboardService.SeasonKey, 0) == SeasonConfig.LeaderboardGeneration
              && PlayerPrefs.GetInt(Season2Migration.PendingKey, 0) == 0);
        var snap = ProgressSnapshot.Capture(1);
        Check("S3 cloud save: the snapshot carries season 3, refundedSeason 3 and the ledger", snap.season == 3 && snap.refundedSeason == 3
              && snap.iapResetSeason == 3 && snap.IapDustLifetime == 3350 && snap.ToJson().Contains("\"refundedSeason\":3"));
        Check("S3 message: flagged with the refund, and it says SEASON 3",
              Season2Migration.PopupPending && Season2Migration.PopupAmount == refund && SeasonConfig.PopupTitle == "SEASON 3"
              && SeasonConfig.PopupMessage.StartsWith("Welcome to Season 3!"));

        // Once: the next launch changes nothing, even after new purchases, a new pack and a new best.
        PlayerPrefs.SetString(ShipId.OwnedKey(2), "True");
        PlayerPrefs.SetInt(RunScore.BestScoreKey, 77);
        IapDustLedger.Record("s3-pack-new", 1000);
        float dustNow = Dust();
        Season2Migration.PopupShown();
        for (int launch = 0; launch < 3; launch++)
        {
            var again = Season2Migration.RunAtBoot();
            Check("S3 once: launch " + (launch + 1) + " after the reset changes nothing",
                  again == Season2Migration.BootResult.AlreadyCurrent && Owns(2) && RunScore.SavedBest == 77 && Dust() == dustNow && !Season2Migration.PopupPending);
        }

        // ---- no packs: exactly Season 2's formula ----
        SeedSeason2Save(false);
        Season2Migration.RunAtBoot();
        Check("S3 refund (no real-money dust): exactly floor(spent x 65 / 100), like Season 2",
              Mathf.Approximately(Dust(), 1000f + ExpectedRefund()) && ExpectedRefund() == ExpectedSpent() * 65 / 100);
        Season2Migration.PopupShown();

        // ---- a Season 1 save that skipped Season 2 goes straight to Season 3, one refund ----
        SeedOldSave();
        Season2Migration.RunAtBoot();
        Check("S3: a Season 1 save (no marker) is reset once, straight to Season 3, one refund",
              Mathf.Approximately(Dust(), 1000f + ExpectedRefund()) && PlayerPrefs.GetInt(Season2Migration.SeasonKey, 0) == 3
              && Season2Migration.RunAtBoot() == Season2Migration.BootResult.AlreadyCurrent && Mathf.Approximately(Dust(), 1000f + ExpectedRefund()));
        Season2Migration.PopupShown();

        // ---- a Season 3 device (1.5.0 already ran) is untouched ----
        SeedSeason2Save();
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, 3);
        PlayerPrefs.SetInt(Season2Migration.LastVersionKey, SeasonConfig.Season3VersionCode);
        PlayerPrefs.SetInt(Season2Migration.DeviceSeasonKey, 3);
        Check("S3: a save already stamped Season 3 is untouched", Season2Migration.RunAtBoot() == Season2Migration.BootResult.AlreadyCurrent
              && DustShips.All(Owns) && Dust() == 1000f && !Season2Migration.PopupPending);

        // ---- the atlas log songs re-open and the ledger tags purchases with season 3 ----
        ClearAll();
        Check("S3: a song's pay id is tagged @s3 and a new dust-pack purchase is recorded in season 3",
              AtlasLogPayout.SongPayId("music_x") == "music_x@s3" && IapDustLedger.Record("s3-tag", 100) && IapDustLedger.Load()[0].EndsWith(":3"));
    }

    static void Season3DroneLog()
    {
        SeedSeason2Save();
        PlayerPrefs.SetString(DroneDiscoveryStore.PrefsKey, "orbit_blade:5,ricochet:6");
        PlayerPrefs.SetInt(DroneDiscoveryStore.UnseenKey, 1);
        DroneDiscoveryStore.Reload();
        Season2Migration.RunAtBoot();
        Check("S3: the Atlas Log DRONES log is a discovery record: reset with the atlas log (levels, NEW dot)",
              !PlayerPrefs.HasKey(DroneDiscoveryStore.PrefsKey) && !PlayerPrefs.HasKey(DroneDiscoveryStore.UnseenKey)
              && DroneDiscoveryStore.Level("orbit_blade") == 0);
        var cloud = Snap(100, 800f, new[] { 1, 2 }, null, 2, false);
        cloud.droneLog = "orbit_blade:5";
        Season2Migration.MergeOutcome o;
        var restored = Season2Migration.Merge(new ProgressSnapshot(), cloud, null, out o);
        Check("S3 cloud: a Season 2 account's drone log arrives reset", o.migrated && string.IsNullOrEmpty(restored.droneLog));
        var settled = Snap(900, 50f, new[] { 1 }, null, SeasonConfig.CurrentSeason, true);
        var merged = Season2Migration.Merge(settled, cloud, null, out o);
        Check("S3 cloud: a stale Season 2 drone log never comes back into a Season 3 save", string.IsNullOrEmpty(merged.droneLog));
        Season2Migration.PopupShown();
    }

    // The astra review of PR 664.
    static void Season3Review()
    {
        // 6: an explicit Season 2 stamp beats the version heuristic (a tester's pre-reset 1.5.0 build is season 2, at a current code)
        SeedSeason2Save();
        PlayerPrefs.SetInt(Season2Migration.LastVersionKey, SeasonConfig.Season3VersionCode);
        long refund = Formula(ExpectedSpent(), 3350);
        Check("S3 review: season 2 stamped with the 1.5.0 version code is still reset, once",
              Season2Migration.RunAtBoot() == Season2Migration.BootResult.Migrated && Mathf.Approximately(Dust(), 1000f + refund));
        Season2Migration.PopupShown();
        var tester = Snap(100, 5f, new[] { 1, 2 }, null, 2, false);
        tester.lastVersionCode = SeasonConfig.Season3VersionCode;
        Check("S3 review: the same combination in a cloud blob is behind", Season2Migration.IsBehind(tester) && !Season2Migration.RefundSettled(tester));

        // 1: iapResetSeason 3 is settlement evidence even when an older build dropped refundedSeason (and kept season 2)
        var rewritten = Snap(100, 5f, new[] { 1 }, null, 2, false);
        rewritten.iapResetSeason = 3;
        Check("S3 review: iapResetSeason 3 settles the refund and marks the save current",
              Season2Migration.RefundSettled(rewritten) && Season2Migration.EffectiveSeason(rewritten) == 3);

        // 7: the planet-skip masks reset with the worlds
        SeedSeason2Save();
        PlayerPrefs.SetInt(PlanetSkip.ReachedKey, 7);
        PlayerPrefs.SetInt(PlanetSkip.SkippedKey, 2);
        Season2Migration.RunAtBoot();
        Check("S3 review: reached / skipped world masks are cleared with the worlds",
              PlayerPrefs.GetInt(PlanetSkip.ReachedKey, 0) == 0 && PlayerPrefs.GetInt(PlanetSkip.SkippedKey, 0) == 0);
        var masks = Snap(100, 5f, new[] { 1 }, null, 2, false);
        masks.reachedWorlds = 7; masks.skippedWorlds = 2;
        Season2Migration.ResetWorlds(masks);
        Check("S3 review: ResetWorlds clears both masks on the snapshot", masks.reachedWorlds == 0 && masks.skippedWorlds == 0);
        Season2Migration.PopupShown();

        // 5: a reset save with nothing left (zero dust, no tutorial) is still settled: it never repeats
        var zero = new ProgressSnapshot { season = SeasonConfig.CurrentSeason, refundedSeason = SeasonConfig.CurrentSeason, season2Refunded = true };
        var s2Cloud = Snap(100, 800f, new[] { 1, 2 }, new[] { 201 }, 2, false);
        s2Cloud.season2Refunded = true;
        Season2Migration.MergeOutcome o;
        var merged = Season2Migration.Merge(zero, s2Cloud, null, out o);
        Check("S3 review: an empty but reset save meeting the old cloud save is not reset or refunded again",
              !Season2Migration.HasData(zero) && Season2Migration.RefundSettled(zero) && !o.migrated && o.refund == 0
              && merged.boughtShips.SequenceEqual(new[] { 1 }) && merged.refundedSeason == 3);

        // 2: the reset does not date the save as a new player change
        SeedSeason2Save();
        PlayerPrefs.SetString(CloudSync.LocalSavedAtKey, "1000");
        PlayerPrefs.SetString(CloudSync.LocalHashKey, "before-reset");
        Season2Migration.RunAtBoot();
        Check("S3 review: a dated device keeps its stamp and its hash follows the reset (no 'newer' balance from the reset itself)",
              CloudSync.LocalSavedAt() == 1000 && PlayerPrefs.GetString(CloudSync.LocalHashKey, "") != "before-reset");
        SeedSeason2Save();
        PlayerPrefs.SetString(CloudSync.LocalHashKey, "before-reset");
        Season2Migration.RunAtBoot();
        Check("S3 review: a device that was never dated is left alone", PlayerPrefs.GetString(CloudSync.LocalHashKey, "") == "before-reset");
        Season2Migration.PopupShown();

        // 8: a message flagged for the previous account is replaced, not summed
        Season2Migration.FlagPopup(1000, false);
        Season2Migration.AfterReconcile(new Season2Migration.MergeOutcome { migrated = true, refund = 40, rule = "x" }, false, true);
        Check("S3 review: after an account switch the incoming account's refund replaces the pending one", Season2Migration.PopupAmount == 40);
        Season2Migration.FlagPopup(1000, false);
        Season2Migration.AfterReconcile(new Season2Migration.MergeOutcome { migrated = false, rule = "same season" }, false, true);
        Check("S3 review: an already-current incoming account drops the previous account's message", !Season2Migration.PopupPending);
        Season2Migration.FlagPopup(1000, false);
        Season2Migration.AfterReconcile(new Season2Migration.MergeOutcome { migrated = true, refund = 40, rule = "x" }, false, false);
        Check("S3 review: the same account still adds (a cloud restore after the launch reset)", Season2Migration.PopupAmount == 1040);
        Season2Migration.PopupShown();
    }

    static void Season3FreshInstall()
    {
        ClearAll();
        var r = Season2Migration.RunAtBoot();
        Check("S3 fresh install: stamped Season 3, no refund, no popup, nothing journaled",
              r == Season2Migration.BootResult.FreshInstall && Dust() == 0f && !Season2Migration.PopupPending
              && PlayerPrefs.GetInt(Season2Migration.SeasonKey, 0) == 3 && PlayerPrefs.GetInt(Season2Migration.RefundedSeasonKey, 0) == 0
              && PlayerPrefs.GetInt(Season2Migration.PendingKey, 0) == 0);
        Check("S3 fresh install: no message on the home screen, and the next launch is current",
              Season2Popup.TryQueue(BackNavigator.HomeScene) == null && Season2Migration.RunAtBoot() == Season2Migration.BootResult.AlreadyCurrent);
    }

    // The process dies after the journal is on disk (and, in the second case, after the reset was applied but before
    // the stamp): the next launch replays the reset from the journal and ends in the same state, one refund.
    static void Season3CrashMidReset()
    {
        foreach (bool applied in new[] { false, true })
        {
            SeedSeason2Save();
            long refund = Formula(ExpectedSpent(), 3350);
            Season2Migration.TestCrashAfterJournal = () => { throw new InvalidOperationException("simulated crash"); };
            bool crashed = false;
            try { Season2Migration.RunAtBoot(); }
            catch (InvalidOperationException) { crashed = true; }
            Season2Migration.TestCrashAfterJournal = null;
            Check("S3 crash (" + (applied ? "reset applied, stamp lost" : "journal only") + "): the journal is on disk, nothing else changed",
                  crashed && PlayerPrefs.GetInt(Season2Migration.PendingKey, 0) == 1 && PlayerPrefs.HasKey(Season2Migration.S1BackupKey)
                  && Dust() == 1000f && DustShips.All(Owns) && PlayerPrefs.GetInt(Season2Migration.SeasonKey, 0) == 2);
            if (applied)
            {
                // what a launch that died after Apply left behind: the reset and the refund applied, no stamp
                var half = Season2Migration.LoadS1Backup("");
                Season2Migration.Migrate(half);
                half.Apply();
                PlayerPrefs.SetInt(Season2Migration.SeasonKey, 2);
                PlayerPrefs.SetInt(Season2Migration.LastVersionKey, S2LastVersion);
                Check("S3 crash: the half-applied state is the reset one", Mathf.Approximately(Dust(), 1000f + refund) && !DustShips.Any(Owns));
            }
            var resumed = Season2Migration.RunAtBoot();
            Check("S3 crash (" + (applied ? "applied" : "journal only") + "): the next launch finishes the reset",
                  resumed == Season2Migration.BootResult.Migrated && PlayerPrefs.GetInt(Season2Migration.SeasonKey, 0) == 3
                  && PlayerPrefs.GetInt(Season2Migration.PendingKey, 0) == 0 && PlayerPrefs.GetInt(Season2Migration.RefundedSeasonKey, 0) == 3);
            Check("S3 crash (" + (applied ? "applied" : "journal only") + "): exactly ONE refund (balance " + (1000 + refund) + ", got " + Dust() + "), the message shows it once",
                  Mathf.Approximately(Dust(), 1000f + refund) && !DustShips.Any(Owns) && Owns(Paragon) && AdFree.IsActive
                  && Season2Migration.PopupPending && Season2Migration.PopupAmount == refund);
            Check("S3 crash: a third launch changes nothing", Season2Migration.RunAtBoot() == Season2Migration.BootResult.AlreadyCurrent && Mathf.Approximately(Dust(), 1000f + refund));
            Season2Migration.PopupShown();
        }
    }

    static void Season3CloudMerges()
    {
        Season2Migration.MergeOutcome o;
        string pack = IapDustLedger.Entry(IapDustLedger.IdOf("s3-cloud-pack"), 3000, 2);
        var s2Cloud = Snap(100, 800f, new[] { 1, 2, 3, Paragon }, new[] { 201, 301 }, 2, false, 5000);
        s2Cloud.season2Refunded = true;   // Season 2's refund; not this season's
        s2Cloud.adFree = true;
        s2Cloud.iapDustPurchases = new[] { pack };
        s2Cloud.iapResetSeason = 2;
        long spent = Season2Migration.SpentOf(s2Cloud).Total;
        long refund = Formula(spent, 3000);
        Check("S3 cloud: the Season 2 account save is behind, its Season 2 refund mark does not settle Season 3",
              Season2Migration.IsBehind(s2Cloud) && !Season2Migration.RefundSettled(s2Cloud) && spent > 3000);

        // A reinstall (a fresh device, stamped Season 3 at launch) restores the Season 2 cloud save: reset once.
        var restored = Season2Migration.Merge(new ProgressSnapshot(), s2Cloud, null, out o);
        Check("S3 cloud: restoring a Season 2 account on a fresh device resets it once, with the refund",
              o.migrated && o.refund == refund && Mathf.Approximately(restored.currency, 800f + refund)
              && restored.boughtShips.SequenceEqual(new[] { 1, Paragon }) && restored.ownedSkins.Length == 0 && restored.bestScore == 0
              && restored.season == 3 && restored.refundedSeason == 3);
        Check("S3 cloud: Remove Ads, Paragon and every pack are kept (lifetime 3,000), since-reset is 0",
              restored.adFree && restored.IapDustLifetime == 3000 && restored.IapDustSinceReset == 0 && restored.iapResetSeason == 3);
        var none = Season2Migration.Merge(null, s2Cloud, null, out o);
        Check("S3 cloud: no local save at all resets the same way", o.migrated && Mathf.Approximately(none.currency, 800f + refund));

        // The same account merged again (any device uploading its Season 2 save): never a second refund.
        var again = Season2Migration.Merge(restored, s2Cloud, null, out o);
        Check("S3 cloud: the Season 2 save arriving again pays nothing and strips nothing back in",
              !o.migrated && o.refund == 0 && Mathf.Approximately(again.currency, restored.currency)
              && again.boughtShips.SequenceEqual(new[] { 1, Paragon }) && again.bestScore == 0);
        var newerOld = Snap(999999, 99999f, new[] { 1, 3, 4, 5 }, new[] { 301, 401 }, 2, false, 99999);
        newerOld.season2Refunded = true;
        foreach (bool cloudIsOld in new[] { true, false })
        {
            var m = cloudIsOld ? Season2Migration.Merge(restored, newerOld, null, out o) : Season2Migration.Merge(newerOld, restored, null, out o);
            Check("S3 cloud: a newer Season 2 save on another device (" + (cloudIsOld ? "cloud" : "local") + " is the old one) cannot overwrite the reset",
                  !o.migrated && o.refund == 0 && Mathf.Approximately(m.currency, restored.currency) && m.boughtShips.SequenceEqual(new[] { 1, Paragon })
                  && m.bestScore == 0 && m.season == 3 && m.refundedSeason == 3);
        }

        // A Season 3 save restored on a fresh device: nothing to reset.
        var s3Restore = Season2Migration.Merge(new ProgressSnapshot(), restored, null, out o);
        Check("S3 cloud: a Season 3 account restored on a fresh device is not reset again", !o.migrated && o.refund == 0
              && Mathf.Approximately(s3Restore.currency, restored.currency));
        var s3Json = Parse(restored.ToJson());
        Check("S3 cloud: the markers survive the JSON round trip", s3Json.season == 3 && s3Json.refundedSeason == 3 && s3Json.iapResetSeason == 3);
        var rewritten = Parse(OldJson(restored));
        Check("S3 cloud: a Season 3 blob rewritten by an older build (season fields dropped, the ledger's reset season kept) is still Season 3 and settled",
              rewritten.season == 0 && Season2Migration.EffectiveSeason(rewritten) == 3 && Season2Migration.RefundSettled(rewritten));

        // Reconcile (CloudSync) goes through the same merge, same account and a switch.
        bool switched;
        var viaReconcile = CloudSync.Reconcile(new ProgressSnapshot(), s2Cloud, "acc", "acc", new AccountBackups(), 1, out switched);
        Check("S3 CloudSync.Reconcile resets a Season 2 cloud save once", !switched && Mathf.Approximately(viaReconcile.currency, 800f + refund));

        // End to end through CloudSync: a Season 2 device updates (reset at launch), then meets its own Season 2 cloud save.
        SeedSeason2Save();
        var cloudJson = ProgressSnapshot.Capture(10).ToJson();
        Season2Migration.RunAtBoot();
        float afterBoot = Dust();
        var acct = new Account { cloudJson = cloudJson };
        Launch(acct, 500000);
        Check("S3 device A: the account's matching Season 2 cloud save adds nothing (no double refund) and nothing comes back",
              Mathf.Approximately(Dust(), afterBoot) && !DustShips.Any(Owns) && Owns(Paragon));
        Check("S3 device A: the uploaded cloud save is Season 3 and refunded", acct.writes.Count > 0 && Parse(acct.cloudJson).season == 3 && Parse(acct.cloudJson).refundedSeason == 3);
        string s3Cloud = acct.cloudJson;
        ClearAll();
        Season2Migration.RunAtBoot();
        Launch(new Account { cloudJson = s3Cloud }, 600000);
        Check("S3 device B: a fresh install restores the Season 3 cloud save as is (same balance, no refund, no message)",
              Mathf.Approximately(Dust(), afterBoot) && !Season2Migration.PopupPending && Owns(Paragon) && AdFree.IsActive);
        ClearAll();
        Season2Migration.RunAtBoot();
        Launch(new Account { cloudJson = cloudJson }, 700000);
        Check("S3 device C: a fresh install restoring the old Season 2 cloud save is reset once, with the message",
              Mathf.Approximately(Dust(), 1000f + Formula(ExpectedSpent(), 3350)) && !DustShips.Any(Owns) && Owns(Paragon)
              && Season2Migration.PopupPending && Season2Migration.PopupAmount == Formula(ExpectedSpent(), 3350));
        Season2Migration.PopupShown();
    }

    static void Season3Refund()
    {
        var s = new ProgressSnapshot { boughtShips = new[] { 1 }, boostClearBought = 1 };
        Check("S3 refund: no packs, 200 spent -> 65% = 130 (Season 2's rounding)", Season2Migration.RefundFor(s) == 130);
        s.iapDustPurchases = new[] { IapDustLedger.Entry(IapDustLedger.IdOf("cap"), 5000, 3) };
        s.iapResetSeason = 3;
        Check("S3 refund: pack dust at 100%, never more than was spent (200 spent, 5,000 bought -> 200)", Season2Migration.RefundFor(s) == 200);
        s = new ProgressSnapshot { boughtShips = new[] { 1, 2, 3 }, boostClearBought = 1, boostRushBought = 2 };
        long spent = Season2Migration.SpentOf(s).Total;
        s.iapDustPurchases = new[] { IapDustLedger.Entry(IapDustLedger.IdOf("part"), 1000, 2) };
        s.iapResetSeason = 2;
        Check("S3 refund: 1,000 of pack dust at 100% + 65% of the other " + (spent - 1000) + ", rounded down",
              spent > 1000 && Season2Migration.RefundFor(s) == 1000 + (spent - 1000) * 65 / 100);
        s.iapResetSeason = 3;   // the pack was bought before the last reset: it was already refunded then
        Check("S3 refund: packs from before the last reset are not counted again", Season2Migration.RefundFor(s) == spent * 65 / 100);
        s = new ProgressSnapshot { boughtShips = new[] { 1, Paragon } };
        Check("S3 refund: the IAP Paragon hull is kept and not refunded", Season2Migration.RefundFor(s) == 0);
        Check("S3 policy constants: 100% of money dust, 65% of the rest, Season 2's 65% kept as history",
              SeasonRefund.PurchasedPercent == 100 && SeasonConfig.EarnedRefundPercent == 65 && SeasonConfig.RefundPercent == 65);
    }

    // ---------------------------------------------------------------- release gate

    static void ReleaseGate()
    {
        var android = SeasonConfig.ReleaseProblems(false, SeasonConfig.Season3VersionCode);
        Check("release gate (Android): flags exactly the Play Games ids still holding placeholders",
              android.Count == (SeasonConfig.IsPlaceholder(SeasonConfig.PlayGamesBoardIds.TopScore) ? 1 : 0)
                             + (SeasonConfig.IsPlaceholder(SeasonConfig.PlayGamesBoardIds.BoostedRuns) ? 1 : 0));
        Check("release gate: a version code below the threshold is refused",
              SeasonConfig.ReleaseProblems(false, SeasonConfig.Season3VersionCode - 1).Count == android.Count + 1);
        var ios = SeasonConfig.ReleaseProblems(true, SeasonConfig.Season3VersionCode);
        Check("release gate (iOS): blocked until the Game Center boards are confirmed created",
              ios.Count == (SeasonConfig.GameCenterBoardsCreated ? 0 : 1));
        Check("release gate: passes on both platforms (the Season 3 Play ids are real CgkI... ids, the Game Center boards exist)",
              android.Count == 0 && ios.Count == 0 && SeasonConfig.GameCenterBoardsCreated
              && SeasonConfig.PlayGamesBoardIds.TopScore.StartsWith("CgkI") && SeasonConfig.PlayGamesBoardIds.BoostedRuns.StartsWith("CgkI")
              && SeasonConfig.PlayGamesBoardIds.TopScore != SeasonConfig.PlayGamesBoardIds.BoostedRuns);
        Check("release gate: a placeholder Play id or an unconfirmed Game Center board is reported",
              SeasonConfig.IsPlaceholder(SeasonConfig.PlaceholderPrefix + "X") && !SeasonConfig.IsPlaceholder("CgkIopqxqbAPEAIQRw"));
        Check("release gate: the Game Center ids are the Season 3 ones the console steps name",
              SeasonConfig.GameCenterBoardIds.TopScore == "me.hapticgate.pause.top_score_s3"
              && SeasonConfig.GameCenterBoardIds.BoostedRuns == "me.hapticgate.pause.boosted_runs_s3");
        Check("Season 3 is 2.0.0, version code 10043 (the release step confirms it); Season 2's code is history", SeasonConfig.Season3VersionCode == 10043 && SeasonConfig.Season2VersionCode == 10035);
    }
}
