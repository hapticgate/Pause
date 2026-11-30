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

    // SONGS ARE PAID ONCE A SEASON, AND A SONG PAID IN 1.2.0 NEVER PAYS AGAIN.
    //
    // 1.2.0 marked a collected song with its bare track id, in Season 2 as in Season 1. This build tags the mark with
    // the season, and must decide what a bare mark means. The first cut said "Season 1 unless this device's Season 1
    // backup proves otherwise, checked once per device": a player who installed fresh in 1.2.0 and collected songs was
    // paid for them again, and so was anyone whose paid list came back from the account after the one check. The
    // decision now lives in the save (CodexPayout: LEGACY MARKS): a bare mark is Season 2's unless the save carries
    // the song's Season 1 proof. Each case below is one way a 1.2.0 save reaches this build.
    static void SongSeasons(string track, string bossTrack)
    {
        string tagged = CodexPayout.SongPayId(track), proof = CodexPayout.SongPayId(track, 1);
        Check("a song's paid mark carries the season (" + tagged + ")", tagged == track + CodexPayout.SongSeasonTag + SeasonConfig.CurrentSeason);
        var marks = new HashSet<string> { track };
        Check("the rule: a bare mark is Season 2's; with the song's Season 1 proof it is Season 1's; the tagged mark settles it either way",
              CodexPayout.SongPaid(marks, track, 2) && !CodexPayout.SongPaid(new HashSet<string> { track, proof }, track, 2)
              && CodexPayout.SongPaid(new HashSet<string> { track, proof, tagged }, track, 2) && !CodexPayout.SongPaid(marks, bossTrack, 2)
              && !CodexPayout.SongPaid(marks, track, 3) && CodexPayout.SongPaid(new HashSet<string> { CodexPayout.SongPayId(track, 3) }, track, 3));

        // ---- 1. a fresh 1.2.0 install (Season 2 from the start), songs collected there, upgrading ----
        Device(track, true, false, null);
        Check("fresh 1.2.0 install: the song collected in 1.2.0 is not offered again, and pays nothing",
              !Codex.IsSongPending(track) && Codex.IsRewardCollected(track) && Codex.PendingMusicCount == 0 && Codex.CollectOne(track) == 0
              && Codex.CollectMusic() == 0 && Dust() == 100f);
        Codex.HearTrack(track);
        Check("... hearing it again changes nothing, on this load or the next", !Codex.HearTrack(track) && !Codex.IsSongPending(track) && ReloadPays() == 0 && Dust() == 100f);
        Check("... its Season 2 mark is written into the save (so the account's copy carries it)", PaidNow().Contains(tagged) && !PaidNow().Contains(proof));
        Check("... a song it never collected still pays once", Codex.HearTrack(bossTrack) && Codex.IsSongPending(bossTrack) && Codex.CollectMusic() == CodexPayout.BossTrack
              && Codex.CollectMusic() == 0 && ReloadPays() == 0 && Dust() == 100f + CodexPayout.BossTrack);

        // ---- 2. a reinstall: the paid list comes back from the account AFTER the device was first looked at ----
        // (the old once-per-device flag is long set by then)
        Device("", true, false, null);
        PlayerPrefs.SetInt(Codex.SongMarksKey, 1);
        Check("reinstall: nothing to collect before the restore", Codex.PendingMusicCount == 0);
        var account = new ProgressSnapshot { season = 2, season2Refunded = true, hasDoneTut = true, codexPaid = new[] { track, bossTrack }, codexSeen = new[] { track } };
        var fresh = new ProgressSnapshot { season = 2, codexPaid = new string[0], codexSeen = new string[0] };
        Restore(ProgressMerge.Merge(fresh, account));
        Check("reinstall + cloud restore: the songs the account already paid are not offered again (heard here " + Codex.HearTrack(bossTrack) + ")",
              !Codex.IsSongPending(track) && !Codex.IsSongPending(bossTrack) && Codex.PendingMusicCount == 0 && Codex.CollectMusic() == 0 && ReloadPays() == 0 && Dust() == 100f);
        Restore(ProgressMerge.Merge(ProgressSnapshot0(), account));
        Check("... nor after a second merge", Codex.PendingMusicCount == 0 && Codex.CollectMusic() == 0 && Dust() == 100f);

        // ---- 3. a device that still holds its Season 1 backup ----
        // the backup lists `track` (paid in Season 1); `bossTrack` was collected in Season 2 by 1.2.0
        Device(track + "," + bossTrack, true, true, new[] { track });
        Check("Season 1 backup: the Season 1 song is collectable once in Season 2, the song collected in 1.2.0 is not",
              Codex.HearTrack(track) && Codex.HearTrack(bossTrack) && Codex.IsSongPending(track) && !Codex.IsSongPending(bossTrack)
              && Codex.PendingMusicCount == 1 && Codex.CollectMusic() == CodexPayout.Track && Codex.CollectMusic() == 0 && Dust() == 100f + CodexPayout.Track);
        Check("... the proof and the Season 2 mark are in the save; the 1.2.0 song has no Season 1 proof",
              PaidNow().Contains(proof) && PaidNow().Contains(tagged) && !PaidNow().Contains(CodexPayout.SongPayId(bossTrack, 1)));
        PlayerPrefs.DeleteKey(Season2Migration.S1BackupKey);
        Check("... and with the backup gone later, nothing comes back", ReloadPays() == 0 && Codex.PendingMusicCount == 0 && Dust() == 100f + CodexPayout.Track);

        // ---- 4. the backup is used up by a cloud reconcile ----
        // this build lets go of it only after writing what it proves into the save
        Device(track + "," + bossTrack, true, true, new[] { track });
        PlayerPrefs.SetString(Codex.PaidKey, track + "," + bossTrack);   // (as the device had it: nothing settled yet)
        Season2Migration.ClearS1Backup();
        Check("backup used by reconcile: its proof was written to the save first",
              !PlayerPrefs.HasKey(Season2Migration.S1BackupKey) && PaidNow().Contains(proof) && !PaidNow().Contains(CodexPayout.SongPayId(bossTrack, 1)));
        Codex.Reload();
        Check("... so the Season 1 song still pays once, and the 1.2.0 song never", Codex.HearTrack(track) && Codex.HearTrack(bossTrack) && Codex.IsSongPending(track)
              && !Codex.IsSongPending(bossTrack) && Codex.CollectMusic() == CodexPayout.Track && ReloadPays() == 0 && Dust() == 100f + CodexPayout.Track);
        // 1.2.0 used the backup up before this build could read it: nothing proves which bare mark is Season 1's
        Device(track + "," + bossTrack, true, true, null);
        Check("backup already gone (used by 1.2.0): no bare mark can be proven Season 1's, so none pays again",
              Codex.HearTrack(track) && Codex.HearTrack(bossTrack) && !Codex.IsSongPending(track) && !Codex.IsSongPending(bossTrack)
              && Codex.CollectMusic() == 0 && ReloadPays() == 0 && Dust() == 100f);

        // ---- 5. two devices on one account ----
        // A kept its backup (it has the proof for `track`); B has the same bare marks and nothing else
        var devA = new ProgressSnapshot { season = 2, season2Refunded = true, hasDoneTut = true, codexPaid = new[] { track, proof, bossTrack }, codexSeen = new string[0] };
        var devB = new ProgressSnapshot { season = 2, season2Refunded = true, hasDoneTut = true, codexPaid = new[] { track, bossTrack }, codexSeen = new[] { track, bossTrack } };
        var ab = ProgressMerge.Merge(devB, devA);
        var ba = ProgressMerge.Merge(devA, devB);
        Check("two devices: the merge is the same either way round and keeps every mark", ab.codexPaid.SequenceEqual(ba.codexPaid) && ab.codexPaid.Contains(proof) && ab.codexPaid.Contains(track));
        Device(track + "," + bossTrack, true, true, null);
        Restore(ab);
        Check("two devices: B, after the merge, collects the Season 1 song once and the 1.2.0 song never",
              Codex.IsSongPending(track) && !Codex.IsSongPending(bossTrack) && Codex.CollectMusic() == CodexPayout.Track && Dust() == 100f + CodexPayout.Track);
        // ... and A, merging B's collection back, does not pay it a second time
        var afterB = new ProgressSnapshot { season = 2, season2Refunded = true, hasDoneTut = true, codexPaid = ProgressSnapshot.IdList(PlayerPrefs.GetString(Codex.PaidKey, "")), codexSeen = new[] { track } };
        Device(track + "," + proof + "," + bossTrack, true, true, null);
        Codex.HearTrack(track);
        Check("two devices: A sees the song waiting until the merge ...", Codex.IsSongPending(track));
        Restore(ProgressMerge.Merge(devA, afterB));
        Check("... and after it the song is paid on A too: once for the account", !Codex.IsSongPending(track) && Codex.CollectMusic() == 0 && ReloadPays() == 0 && Dust() == 100f);
        // a device that never had Season 1 progress collected the song in 1.2.0 before it ever met the account, whose
        // own Season 1 history had paid the same song: the proof from that history must not reopen this collection
        var never = new ProgressSnapshot { season = 2, season2Refunded = false, hasDoneTut = true, codexPaid = new[] { track }, codexSeen = new[] { track } };
        var history = new ProgressSnapshot { season = 2, season2Refunded = true, hasDoneTut = true, codexPaid = new[] { track, proof }, codexSeen = new string[0] };
        var met = ProgressMerge.Merge(never, history);
        Check("two histories: a Season 2 collection is not reopened by the other history's Season 1 proof",
              CodexPayout.SongPaid(new HashSet<string>(met.codexPaid), track, 2) && met.codexPaid.Contains(tagged)
              && CodexPayout.SongPaid(new HashSet<string>(ProgressMerge.Merge(history, never).codexPaid), track, 2));
        // the same, with the account's save still in Season 1 (the cross-season merge)
        var s1Cloud = new ProgressSnapshot { season = 0, savedAtUtc = 1, hasDoneTut = true, currency = 10f, codexPaid = new[] { track }, codexSeen = new[] { track } };
        Season2Migration.MergeOutcome outcome;
        var crossed = Season2Migration.Merge(never, s1Cloud, null, out outcome);
        Check("two histories across seasons (" + outcome.rule + "): still paid", crossed != null && CodexPayout.SongPaid(new HashSet<string>(crossed.codexPaid), track, 2));

        // ---- 6. a true Season 1-only song: a Season 1 save migrated by THIS build ----
        var s1 = new ProgressSnapshot { season = 0, savedAtUtc = 1, hasDoneTut = true, codexPaid = new[] { track, "enemy_x" }, codexSeen = new[] { track } };
        var migrated = Season2Migration.Clone(s1);
        Season2Migration.Migrate(migrated);
        Check("Season 1 save migrated here: the migration writes the song's Season 1 proof into the save (and touches no other mark)",
              migrated.codexPaid.Contains(track) && migrated.codexPaid.Contains(proof) && migrated.codexPaid.Contains("enemy_x")
              && !migrated.codexPaid.Contains("enemy_x" + CodexPayout.SongSeasonTag + "1") && migrated.codexPaid.Length == 3 && migrated.codexSeen.Length == 0);
        Device("", true, true, null);
        Restore(migrated);
        Check("... the song is not waiting until it is heard again in Season 2", !Codex.IsSongPending(track) && Codex.PendingMusicCount == 0);
        Check("... then it pays ONCE", Codex.HearTrack(track) && Codex.IsSongPending(track) && Codex.CollectOne(track) == CodexPayout.Track && Codex.CollectOne(track) == 0
              && Codex.CollectMusic() == 0 && ReloadPays() == 0 && Dust() == 100f + CodexPayout.Track && PaidNow().Contains(tagged));
        // ... on any other device of the account too: restoring the account's save there finds it paid
        var accountNow = new ProgressSnapshot { season = 2, season2Refunded = true, hasDoneTut = true, codexPaid = ProgressSnapshot.IdList(PlayerPrefs.GetString(Codex.PaidKey, "")), codexSeen = new[] { track } };
        Device("", true, false, null);
        Restore(ProgressMerge.Merge(ProgressSnapshot0(), accountNow));
        Check("... and a second device restoring the account finds it paid", !Codex.IsSongPending(track) && Codex.CollectMusic() == 0 && Dust() == 100f);
        // both sides still Season 1 (a fresh device restoring a Season 1 account): merged as Season 1, migrated once
        var both = Season2Migration.Merge(Season2Migration.Clone(s1), Season2Migration.Clone(s1), null, out outcome);
        Check("both sides Season 1 (" + outcome.rule + "): migrated once, the proof is there", both.codexPaid.Contains(proof) && !CodexPayout.SongPaid(new HashSet<string>(both.codexPaid), track, 2));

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
        return new ProgressSnapshot { season = 2, season2Refunded = PlayerPrefs.GetInt(Season2Migration.RefundedKey, 0) != 0,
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
