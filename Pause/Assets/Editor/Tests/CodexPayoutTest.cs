using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Codex discovery star dust: the payout table (every entry covered, 5..25, only the super rare pay 25),
// the first discovery paying exactly once (also across a cloud restore), and the one-time back-pay (sums the
// already discovered entries once, a second launch / sync pays nothing, a fresh save pays 0).
public static class CodexPayoutTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CPO] PASS  " : "[CPO] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static float Dust() { return PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey); }

    static void Reset(string seen, float dust)
    {
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString(Codex.PrefsKey, seen);
        PlayerPrefs.DeleteKey(Codex.PaidKey);
        PlayerPrefs.DeleteKey(Codex.BackPaidKey);
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);
        for (int i = 1; i <= shopingShips.RosterTotal; i++) PlayerPrefs.DeleteKey("boughtship" + i);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, dust);
        Codex.Reload();
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        // Exact reward totals describe a fresh fixture, independent of a local playtest save.
        PlayerPrefs.DeleteKey(FusionDiscoveryStore.PrefsKey);
        PlayerPrefs.DeleteKey(FusionDiscoveryStore.UnseenKey);
        FusionDiscoveryStore.Reload();
        KillCamArchive.DirectoryOverride = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pause-codex-rewards-" + System.Guid.NewGuid().ToString("N"));
        PlayerPrefs.SetString("HasDoneTut", "true");

        // ---- the table ----
        var superRare = CodexPayout.SuperRareIds.ToArray();
        Check("two super rare entries, both real catalogue entries", superRare.Length == 2 && superRare.All(id => Codex.Find(id) != null));
        string badTable = null;
        foreach (var e in Codex.Entries)
        {
            int v = CodexPayout.For(e);
            if (e.category == CodexCategory.Log) { if (v != CodexPayout.LogEntry) badTable = e.id + ": a Log entry pays 5, got " + v; }
            else if (v < CodexPayout.Min || v > CodexPayout.Max) badTable = e.id + ": pays " + v + " (outside 5..25)";
            else if ((v == CodexPayout.Max) != superRare.Contains(e.id)) badTable = e.id + ": pays " + v + " but super rare is " + superRare.Contains(e.id);
            if (badTable != null) break;
        }
        Check("every entry has a payout: 5..25, only the super rare ones pay 25 (" + (badTable ?? "ok") + ")", badTable == null);
        Check("a bigger prize for rarer kinds: boss > elite > common enemy",
              CodexPayout.Boss > CodexPayout.Elite && CodexPayout.Elite > CodexPayout.EnemyBase);
        int full = Codex.Entries.Sum(e => CodexPayout.For(e));
        Check("a full Codex is a bonus, not a shortcut (" + full + " dust)", full > 0 && full < 1600);

        var first = Codex.Entries.First(e => e.category == CodexCategory.Enemies && !e.secret && BossCatalog.Find(e.id) == null && EliteCatalog.FindByCodexId(e.id) == null);
        var boss = Codex.Entries.First(e => BossCatalog.Find(e.id) != null);

        // ---- enemies wait for COLLECT (like atoms): pending on discovery, paid once by the collect ----
        Reset("", 100f);
        Check("discover: true on the first contact", Codex.Discover(first.id));
        Check("enemy: first discovery pays 0 now, it is pending with the table value waiting",
              Dust() == 100f && Codex.IsRewardPending(first) && Codex.PendingDust(first) == CodexPayout.For(first) && Codex.PendingIdsIn(CodexCategory.Enemies).Contains(first.id));
        Check("discover again: false, still nothing paid", !Codex.Discover(first.id) && Dust() == 100f && Codex.PendingIn(CodexCategory.Enemies) == 1);
        Check("enemy: the sweep and back-pay leave it pending", Codex.PayBackOnce() == 0 && Codex.IsRewardPending(first));
        Check("enemy: COLLECT pays the table value once", Codex.CollectReward(first.id) == CodexPayout.For(first) && Dust() == 100f + CodexPayout.For(first)
              && Codex.IsRewardCollected(first.id) && !Codex.IsRewardPending(first) && Codex.CollectReward(first.id) == 0);
        Codex.Reload();
        Check("after a reload: still paid once", !Codex.Discover(first.id) && Dust() == 100f + CodexPayout.For(first) && Codex.PendingIn(CodexCategory.Enemies) == 0);
        Codex.Discover(boss.id);
        Check("a boss waits, then pays its own (larger) value", Dust() == 100f + CodexPayout.For(first) && Codex.CollectRewards(CodexCategory.Enemies) == CodexPayout.For(boss)
              && Dust() == 100f + CodexPayout.For(first) + CodexPayout.For(boss));

        // cloud restore handing back the discovered flags (and an older save without the paid list) never pays again
        float afterTwo = Dust();
        var snap = ProgressSnapshot.Capture(1);
        var stale = ProgressSnapshot.Capture(2);
        stale.codexPaid = new string[0];
        stale.currency = afterTwo;
        stale.Apply();
        Codex.Reload();
        Check("restore of an older save: the paid ids are kept, re-discovery pays nothing",
              !Codex.Discover(first.id) && !Codex.Discover(boss.id) && Dust() == afterTwo && Codex.PendingTotal == 0);
        snap.Apply();
        Codex.Reload();

        // ---- atoms wait for COLLECT: pending on discovery, paid once by the collect ----
        var atom = Codex.Entries.First(e => e.id == CodexCatalogue.MagnetAtomId);
        var plainAtom = Codex.Entries.First(e => e.category == CodexCategory.Atoms && e.id != atom.id);
        Reset("", 100f);
        Check("atom: first discovery pays 0 now", Codex.Discover(atom.id) && Dust() == 100f);
        Check("atom: it is pending with its dust waiting", Codex.IsRewardPending(atom) && Codex.PendingDust(atom) == CodexPayout.MagnetAtom
              && Codex.PendingIds().Contains(atom.id) && Codex.PendingTotal == 1);
        Check("atom: discovering again adds nothing", !Codex.Discover(atom.id) && Dust() == 100f && Codex.PendingTotal == 1);
        Check("atom: the sweep and back-pay leave it pending", Codex.PaySweep() == 2 * CodexPayout.LogEntry && Codex.PayBackOnce() == 0 && Codex.IsRewardPending(atom));
        Check("atom: COLLECT pays it once", Codex.CollectReward(atom.id) == CodexPayout.MagnetAtom && Dust() == 100f + 2 * CodexPayout.LogEntry + CodexPayout.MagnetAtom
              && !Codex.IsRewardPending(atom) && Codex.CollectReward(atom.id) == 0);
        Codex.Reload();
        Check("atom: after a reload it stays paid", Codex.CollectAllRewards() == 0 && !Codex.IsRewardPending(atom));
        Reset("", 100f);
        Codex.Discover(plainAtom.id);
        Check("atom: COLLECT ALL of the tab pays the table value", Codex.CollectRewards(CodexCategory.Atoms) == CodexPayout.For(plainAtom));

        // developer mode: nothing recorded, nothing paid
        Reset("", 100f);
        DeveloperUnlocks.SetEnabled(true);
        Check("developer mode: no discovery, no dust", !Codex.Discover(first.id) && Dust() == 100f && Codex.PayBackOnce() == 0 && !Codex.BackPayDone);
        DeveloperUnlocks.SetEnabled(false);

        // ---- back-pay ----
        var older = Codex.Entries.Where(e => e.category != CodexCategory.Log && !e.secret && e.category != CodexCategory.Ships && e.category != CodexCategory.Worlds && e.category != CodexCategory.Atoms && e.category != CodexCategory.Enemies).Take(4).ToArray();
        Reset(string.Join(",", older.Select(e => e.id)) + ",music_world_ember,bd_frost_2", 100f);
        PlayerPrefs.SetString(Codex.PaidKey, older[0].id);   // one was already collected under the old claim system
        PlayerPrefs.SetString("boughtship2", "True");        // a ship owned counts as discovered too
        Codex.Reload();
        var ship = Codex.Entries.First(e => e.id == CodexCatalogue.ShipPrefix + ShipId.KeyOf(2));
        int expect = older.Skip(1).Sum(e => CodexPayout.For(e)) + CodexPayout.For(ship);
        Check("back-pay: nothing flagged yet", !Codex.BackPayDone);
        int paid = Codex.PayBackOnce();
        Check("back-pay: the lump is the table sum of the unpaid discovered entries (" + paid + " = " + expect + ")", paid == expect && Dust() == 100f + expect);
        Check("back-pay: flag set and every entry is marked paid", Codex.BackPayDone && Codex.PendingTotal == Codex.PendingMusicCount && Codex.IsRewardCollected(ship.id));
        Codex.Reload();
        Check("second launch: pays nothing", Codex.PayBackOnce() == 0 && Dust() == 100f + expect);

        // the flag rides the cloud save: a restore / merge never clears it, so it can't pay twice
        var withFlag = ProgressSnapshot.Capture(3);
        Check("snapshot carries the flag", withFlag.codexBackPaid);
        var noFlag = ProgressSnapshot.Capture(4);
        noFlag.codexBackPaid = false;
        Check("merge: the flag is OR-ed", ProgressMerge.Merge(withFlag, noFlag).codexBackPaid && ProgressMerge.Merge(noFlag, withFlag).codexBackPaid);
        noFlag.Apply();
        Codex.Reload();
        Check("restoring a snapshot without the flag keeps it: sync / account switch pays nothing", Codex.BackPayDone && Codex.PayBackOnce() == 0);
        // another device whose flag arrives through the merge never pays either
        Reset(older[0].id, 100f);
        var flagged = ProgressSnapshot.Capture(5);
        flagged.codexBackPaid = true;
        flagged.Apply();
        Codex.Reload();
        Check("a flag restored from the cloud: no back-pay on this device", Codex.PayBackOnce() == 0 && Dust() == 100f);

        // fresh save: 0 dust, flag set, nothing to announce
        Reset("", 100f);
        Check("fresh save: back-pay is 0 (so no popup), dust unchanged, flag set", Codex.PayBackOnce() == 0 && Dust() == 100f && Codex.BackPayDone);

        // ---- every kind pays: combos, logs, songs, backdrops, ships bought later ----
        string badExtra = null;
        foreach (var f in AtomFusionTable.All)
        {
            int v = CodexPayout.ForExtra(CodexPayout.FusionPayId(f));
            if (v < 8 || v > 15) badExtra = f.key + " pays " + v;
        }
        foreach (var t in CodexMusic.All)
        {
            if (t.id == CodexMusic.ThemeId) continue;   // the codex theme is always open: nothing to find
            int v = CodexPayout.ForExtra(t.id);
            if (v < CodexPayout.Min || v > 15) badExtra = t.id + " pays " + v;
        }
        foreach (var b in CodexBackdrops.All)
        {
            int v = CodexPayout.ForExtra(b.id);
            if (v < CodexPayout.Min || v > 15) badExtra = b.id + " pays " + v;
        }
        Check("every combo pays 8..15 and every song and backdrop 5..15 (" + (badExtra ?? "ok") + ")", badExtra == null);
        Check("the triple combo pays the top of the combo range", CodexPayout.ForExtra(CodexPayout.FusionPrefix + "singularity") == CodexPayout.FusionTriple);
        Check("unknown ids pay nothing", CodexPayout.ForExtra("music_nope") == 0 && CodexPayout.ForExtra("bd_nope") == 0 && CodexPayout.ForExtra("fusion_nope") == 0);

        // a combo: first firing pays once, then never (again, reload, sweep)
        var bloom = AtomFusionTable.All[(int)FusionId.Bloom];
        int logs = 2 * CodexPayout.LogEntry;   // the sweep always owes the two free Log entries
        Reset("", 100f);
        PlayerPrefs.DeleteKey(FusionDiscoveryStore.PrefsKey);
        FusionDiscoveryStore.Reload();
        FusionDiscoveryStore.RecordFiring(FusionId.Bloom, 1, 20261026);
        Check("combo: first discovery pays 0 now and leaves its dust pending", Codex.NoteFusion(bloom) == CodexPayout.FusionPair && Dust() == 100f
              && Codex.PendingComboCount == 1 && Codex.PendingComboDust == CodexPayout.FusionPair && Codex.PendingIds().Contains("fusion_" + bloom.key));
        Check("combo: the sweep leaves it pending", Codex.PaySweep() == logs && Dust() == 100f + logs && Codex.PendingComboCount == 1);
        float beforeCollect = Dust();
        Check("combo: COLLECT pays it exactly once", Codex.CollectCombos() == CodexPayout.FusionPair && Dust() == beforeCollect + CodexPayout.FusionPair
              && Codex.CollectCombos() == 0 && Codex.NoteFusion(bloom) == 0 && Codex.PendingComboCount == 0);
        Codex.Reload();
        Check("combo: after a reload nothing more is paid or pending", Codex.PaySweep() == 0 && Codex.CollectAllRewards() == 0 && Dust() == beforeCollect + CodexPayout.FusionPair);

        Reset("", 100f);
        DeveloperUnlocks.SetEnabled(true);
        Check("developer mode: a combo and the sweep pay nothing", Codex.NoteFusion(AtomFusionTable.All[(int)FusionId.Nova]) == 0 && Codex.PaySweep() == 0 && Dust() == 100f);
        DeveloperUnlocks.SetEnabled(false);

        // the sweep back-pays combos found, songs heard, backdrops seen and the logs, once; ships bought later pay once
        Reset("music_world_ember,music_boss_ember,bd_frost_2", 100f);
        PlayerPrefs.DeleteKey(FusionDiscoveryStore.PrefsKey);
        FusionDiscoveryStore.Reload();
        FusionDiscoveryStore.RecordFiring(FusionId.Singularity, 1, 20261026);
        int expectSweep = logs + CodexPayout.Backdrop;
        int swept = Codex.PaySweep();
        Check("sweep: logs and seen backdrops are paid; found combos and heard songs stay pending (" + swept + " = " + expectSweep + ")",
              swept == expectSweep && Dust() == 100f + expectSweep && Codex.PendingComboCount == 1 && Codex.PendingMusicCount == 2);
        Check("sweep: a second run pays nothing", Codex.PaySweep() == 0 && Dust() == 100f + expectSweep);
        Check("collect all pays the older combo and songs once", Codex.CollectAllRewards() == CodexPayout.FusionTriple + CodexPayout.Track + CodexPayout.BossTrack
              && Codex.CollectAllRewards() == 0 && Codex.PendingTotal == 0);
        PlayerPrefs.SetString("boughtship2", "True");
        Codex.Reload();
        Check("sweep: a ship bought later pays once", Codex.PaySweep() == CodexPayout.Ship && Codex.PaySweep() == 0);

        // a first song waits for COLLECT, a first backdrop pays on the spot, once
        Reset("", 100f);
        PlayerPrefs.DeleteKey(FusionDiscoveryStore.PrefsKey);   // the combo found above is not part of this check
        FusionDiscoveryStore.Reload();
        string track = CodexMusic.All.First(t => t.id.StartsWith("music_world_")).id, bossTrack = CodexMusic.All.First(t => t.id.StartsWith("music_boss_")).id;
        string bd = CodexBackdrops.All[0].id;
        Check("hear a song: pays 0 now, its dust is pending, and hearing it again changes nothing",
              Codex.HearTrack(track) && Dust() == 100f && !Codex.HearTrack(track) && Dust() == 100f && Codex.PendingMusicDust == CodexPayout.Track);
        Check("boss song is pending at its own value", Codex.HearTrack(bossTrack) && Dust() == 100f && Codex.PendingMusicDust == CodexPayout.Track + CodexPayout.BossTrack
              && Codex.PendingIds().Contains(bossTrack));
        Check("see a backdrop: pays once, on the spot", Codex.SeeBackdrop(bd) && !Codex.SeeBackdrop(bd) && Dust() == 100f + CodexPayout.Backdrop);
        Check("COLLECT pays both songs exactly once", Codex.CollectMusic() == CodexPayout.Track + CodexPayout.BossTrack
              && Dust() == 100f + CodexPayout.Backdrop + CodexPayout.Track + CodexPayout.BossTrack && Codex.CollectMusic() == 0);
        Codex.Reload();
        Check("after a reload: the sweep does not pay those again (only the logs)", Codex.PaySweep() == logs && Codex.PendingMusicCount == 0);

        SongSeasons(track, bossTrack);

        Reset("", 0f);
        return fails;
    }

    // SONGS ARE PAID ONCE A SEASON (Season 3 re-opens every song).
    //
    // A song's paid mark is its track id tagged with the season it was collected in ("music_x@s3"). The season resets
    // clear the heard set (Season2Migration.ResetCodex), so a song heard again in a new season waits for COLLECT once
    // more in that season, and its tagged mark (unioned like every paid id in cloud merges) stops it paying twice within
    // the season. Season 3 (1.5.0) is the first season after the tags: a bare mark (1.2.0 / Season 1) or an "@s2" mark
    // (collected in Season 2) never blocks Season 3. The Season 2 legacy rule (a bare mark is Season 2's unless it has
    // an "@s1" proof) stays in CodexPayout.SongPaid for season 2 only, as history.
    static void SongSeasons(string track, string bossTrack)
    {
        int cur = SeasonConfig.CurrentSeason;
        string tagged = CodexPayout.SongPayId(track), s2mark = CodexPayout.SongPayId(track, 2), proof = CodexPayout.SongPayId(track, 1);
        Check("a song's paid mark carries the season (" + tagged + ")", tagged == track + CodexPayout.SongSeasonTag + cur && cur == 3);
        var bare = new HashSet<string> { track };
        Check("the rule (Season 3): a bare, @s1 or @s2 mark never pays Season 3's collection; only the @s3 mark does",
              !CodexPayout.SongPaid(bare, track, cur) && !CodexPayout.SongPaid(new HashSet<string> { track, proof, s2mark }, track, cur)
              && CodexPayout.SongPaid(new HashSet<string> { tagged }, track, cur) && !CodexPayout.SongPaid(new HashSet<string> { tagged }, bossTrack, cur));
        Check("the rule (Season 2, history): a bare mark is Season 2's unless it has the Season 1 proof",
              CodexPayout.SongPaid(bare, track, 2) && !CodexPayout.SongPaid(new HashSet<string> { track, proof }, track, 2)
              && CodexPayout.SongPaid(new HashSet<string> { s2mark }, track, 2));

        // ---- 1. a Season 2 player's songs, upgrading: every song they heard re-opens once in Season 3 ----
        Device(track + "," + s2mark + "," + bossTrack, true, true, null);
        Check("Season 2 marks: nothing is pending until the song is heard again in Season 3", Codex.PendingMusicCount == 0);
        Check("... hearing the songs again makes both collectable (their Season 2 payment does not block Season 3)",
              Codex.HearTrack(track) && Codex.HearTrack(bossTrack) && Codex.IsSongPending(track) && Codex.IsSongPending(bossTrack)
              && Codex.PendingMusicCount == 2);
        Check("... COLLECT pays each once (5 + 8)", Codex.CollectMusic() == CodexPayout.Track + CodexPayout.BossTrack
              && Codex.CollectMusic() == 0 && ReloadPays() == 0 && Dust() == 100f + CodexPayout.Track + CodexPayout.BossTrack);
        Check("... the Season 3 marks are in the save (so the account's copy carries them), the old marks stay",
              PaidNow().Contains(tagged) && PaidNow().Contains(CodexPayout.SongPayId(bossTrack)) && PaidNow().Contains(s2mark) && PaidNow().Contains(track));
        Check("... hearing them again changes nothing, on this load or the next",
              !Codex.HearTrack(track) && !Codex.IsSongPending(track) && ReloadPays() == 0);

        // ---- 2. a reinstall: the account's paid list (with the Season 3 marks) comes back after the device was first looked at ----
        Device("", true, false, null);
        PlayerPrefs.SetInt(Codex.SongMarksKey, 1);
        Check("reinstall: nothing to collect before the restore", Codex.PendingMusicCount == 0);
        var account = new ProgressSnapshot { season = cur, season2Refunded = true, refundedSeason = cur, hasDoneTut = true,
                                             codexPaid = new[] { track, tagged, CodexPayout.SongPayId(bossTrack) }, codexSeen = new[] { track } };
        var fresh = new ProgressSnapshot { season = cur, codexPaid = new string[0], codexSeen = new string[0] };
        Restore(ProgressMerge.Merge(fresh, account));
        Check("reinstall + cloud restore: the songs the account already paid in Season 3 are not offered again (heard here " + Codex.HearTrack(bossTrack) + ")",
              !Codex.IsSongPending(track) && !Codex.IsSongPending(bossTrack) && Codex.PendingMusicCount == 0 && Codex.CollectMusic() == 0 && ReloadPays() == 0 && Dust() == 100f);
        Restore(ProgressMerge.Merge(ProgressSnapshot0(), account));
        Check("... nor after a second merge", Codex.PendingMusicCount == 0 && Codex.CollectMusic() == 0 && Dust() == 100f);

        // ---- 3. two devices on one account: one collection per account ----
        var devA = new ProgressSnapshot { season = cur, season2Refunded = true, refundedSeason = cur, hasDoneTut = true, codexPaid = new[] { track, tagged }, codexSeen = new string[0] };
        var devB = new ProgressSnapshot { season = cur, season2Refunded = true, refundedSeason = cur, hasDoneTut = true, codexPaid = new[] { track }, codexSeen = new[] { track } };
        var ab = ProgressMerge.Merge(devB, devA);
        var ba = ProgressMerge.Merge(devA, devB);
        Check("two devices: the merge is the same either way round and keeps every mark", ab.codexPaid.SequenceEqual(ba.codexPaid) && ab.codexPaid.Contains(tagged));
        Device(track, true, true, null);
        Codex.HearTrack(track);
        Check("two devices: B sees the song waiting until the merge ...", Codex.IsSongPending(track));
        Restore(ab);
        Check("... and after it the song is paid on B too: once for the account", !Codex.IsSongPending(track) && Codex.CollectMusic() == 0 && ReloadPays() == 0 && Dust() == 100f);

        // ---- 4. the reset itself: the migration keeps the paid marks and clears the heard set ----
        var s2Save = new ProgressSnapshot { season = 2, savedAtUtc = 1, hasDoneTut = true, codexPaid = new[] { track, s2mark, "enemy_x" }, codexSeen = new[] { track } };
        var migrated = Season2Migration.Clone(s2Save);
        Season2Migration.Migrate(migrated);
        Check("a Season 2 save migrated here keeps every paid mark (so nothing but songs can be paid twice) and forgets what was heard",
              migrated.codexPaid.Contains(track) && migrated.codexPaid.Contains(s2mark) && migrated.codexPaid.Contains("enemy_x") && migrated.codexSeen.Length == 0);
        Device("", true, true, null);
        Restore(migrated);
        Check("... the song is not waiting until it is heard again in Season 3", !Codex.IsSongPending(track) && Codex.PendingMusicCount == 0);
        Check("... then it pays ONCE", Codex.HearTrack(track) && Codex.IsSongPending(track) && Codex.CollectOne(track) == CodexPayout.Track && Codex.CollectOne(track) == 0
              && Codex.CollectMusic() == 0 && ReloadPays() == 0 && Dust() == 100f + CodexPayout.Track && PaidNow().Contains(tagged));
        // ... on any other device of the account too: restoring the account's save there finds it paid
        var accountNow = new ProgressSnapshot { season = cur, season2Refunded = true, refundedSeason = cur, hasDoneTut = true, codexPaid = ProgressSnapshot.IdList(PlayerPrefs.GetString(Codex.PaidKey, "")), codexSeen = new[] { track } };
        Device("", true, false, null);
        Restore(ProgressMerge.Merge(ProgressSnapshot0(), accountNow));
        Check("... and a second device restoring the account finds it paid", !Codex.IsSongPending(track) && Codex.CollectMusic() == 0 && Dust() == 100f);
        Season2Migration.MergeOutcome outcome;
        var s2Cloud = new ProgressSnapshot { season = 2, season2Refunded = true, savedAtUtc = 1, hasDoneTut = true, currency = 10f, codexPaid = new[] { track, s2mark }, codexSeen = new[] { track } };
        var both = Season2Migration.Merge(Season2Migration.Clone(s2Cloud), Season2Migration.Clone(s2Cloud), null, out outcome);
        Check("both sides Season 2 (" + outcome.rule + "): migrated once, the Season 2 marks kept, no Season 3 mark invented",
              outcome.migrated && both.codexPaid.Contains(s2mark) && !both.codexPaid.Contains(tagged)
              && !CodexPayout.SongPaid(new HashSet<string>(both.codexPaid), track, cur));

        // developer mode: nothing pending, nothing paid
        Reset(track, 100f);
        DeveloperUnlocks.SetEnabled(true);
        Check("developer mode: a heard song is not pending and COLLECT pays nothing", !Codex.IsSongPending(track) && Codex.CollectMusic() == 0 && Dust() == 100f);
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.DeleteKey(Codex.SongMarksKey);
        PlayerPrefs.DeleteKey(Season2Migration.S1BackupKey);
        PlayerPrefs.DeleteKey(Season2Migration.SeasonKey);
        PlayerPrefs.DeleteKey(Season2Migration.RefundedKey);
    }

    // A device: its paid list as saved, whether it is stamped Season 2, whether the account's Season 2 refund was ever
    // granted (it had Season 1 progress), and the paid list of its Season 1 backup (null: no backup). 100 dust, nothing heard.
    static void Device(string paidCsv, bool season2, bool refunded, string[] s1BackupPaid)
    {
        Reset("", 100f);
        PlayerPrefs.DeleteKey(Codex.SongMarksKey);
        if (season2) PlayerPrefs.SetInt(Season2Migration.SeasonKey, SeasonConfig.CurrentSeason); else PlayerPrefs.DeleteKey(Season2Migration.SeasonKey);
        PlayerPrefs.SetInt(Season2Migration.RefundedKey, refunded ? 1 : 0);
        if (s1BackupPaid != null) PlayerPrefs.SetString(Season2Migration.S1BackupKey, new ProgressSnapshot { codexPaid = s1BackupPaid }.ToJson());
        else PlayerPrefs.DeleteKey(Season2Migration.S1BackupKey);
        PlayerPrefs.SetString(Codex.PaidKey, paidCsv);
        Codex.Reload();
    }

    static ProgressSnapshot ProgressSnapshot0()
    {
        return new ProgressSnapshot { season = SeasonConfig.CurrentSeason, season2Refunded = PlayerPrefs.GetInt(Season2Migration.RefundedKey, 0) != 0,
                                      codexPaid = ProgressSnapshot.IdList(PlayerPrefs.GetString(Codex.PaidKey, "")),
                                      codexSeen = ProgressSnapshot.IdList(PlayerPrefs.GetString(Codex.PrefsKey, "")) };
    }

    // What a reconcile applies of the codex (ProgressSnapshot.Apply: the paid list is only ever unioned; CloudSync then
    // writes the refund flag) and the reload that follows it.
    static void Restore(ProgressSnapshot merged)
    {
        var paidNow = new HashSet<string>(ProgressSnapshot.IdList(PlayerPrefs.GetString(Codex.PaidKey, "")));
        paidNow.UnionWith(merged.codexPaid ?? new string[0]);
        PlayerPrefs.SetString(Codex.PaidKey, string.Join(",", ProgressSnapshot.IdList(paidNow)));
        PlayerPrefs.SetString(Codex.PrefsKey, string.Join(",", merged.codexSeen ?? new string[0]));
        PlayerPrefs.SetInt(Season2Migration.RefundedKey, merged.season2Refunded ? 1 : 0);
        Codex.OnExternalChange();
    }

    static HashSet<string> PaidNow() { return new HashSet<string>(PlayerPrefs.GetString(Codex.PaidKey, "").Split(',')); }

    // Everything COLLECT would pay after a reload (the settle runs on every load: it must never add a payment).
    static int ReloadPays()
    {
        Codex.Reload();
        return Codex.CollectMusic();
    }
}
