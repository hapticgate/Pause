using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// The pilot's atlas log: which entries of AtlasLogCatalogue have been discovered.
//
// Gameplay reports interactions with one-line calls (AtlasLog.Discover(hit.gameObject), AtlasLog.Discover(AtlasLog.WorldId(index)))
// and the atlas log works out the entry from the object's prefab name.
//
// Discoveries persist in PlayerPrefs under PrefsKey as a comma-separated id list, written through the batched PrefsSaver;
// the cloud save syncs it with NewKey and AckKey (ProgressSnapshot / ProgressMerge).
//
// Some entries need no discovery event: the Pilot's Log is unlocked from the start, a ship is discovered while the player
// owns it ("boughtship" keys), and worlds up to the furthest reached (and the portal, once used) count for players who got
// there before the atlas log existed. These are derived from the live progress keys, never copied into PrefsKey.
//
// Star dust: AtlasLogPayout.For(entry) is paid on the first discovery and, for older saves, once in a lump (PayBackOnce).
// Developer mode (DeveloperUnlocks.Enabled) shows every entry as discovered but never writes PrefsKey.
public static class AtlasLog
{
    public const string PrefsKey = "codexSeen";
    // NEW markers: ids discovered but whose detail view has not been opened yet, and the ids whose TAB dot the player has
    // dismissed by opening the tab. Both are comma-separated id lists; an install that already had discoveries starts with
    // neither key, so nothing old lights up.
    public const string NewKey = "codexNew", AckKey = "codexNewAck";
    public const string AchievementAckPrefix = "ach:";

    // UNLOCK REWARDS. Discovering an atlas log entry (not the Pilot's Log, which is free from the start) earns AtlasLogPayout star
    // dust, paid on the first discovery (see below); the leftovers are COLLECTed in the Atlas Log. The saved state is one id
    // list, PaidKey: the entries whose reward was collected. An entry is "pending" while it is in the real discovered set
    // (PrefsKey) and not in PaidKey, so the pending state derives from the save and survives restarts. Saves that predate
    // the rewards have no PaidKey: everything they already discovered is pending once (each entry is claimable one time;
    // nothing is paid automatically). Developer mode shows no rewards and cannot collect (its discoveries are not real).
    public const string PaidKey = "codexPaid";
    // The Credits song's flat reward (a track is not an entry). Entries pay AtlasLogPayout.For(entry).
    public const int UnlockReward = 5;
    // First-discovery payout: a new entry pays its AtlasLogPayout straight away (Discover), and is marked in PaidKey in the
    // same write, so PaidKey stays the one guard against paying an entry twice (a re-contact, a cloud merge, a restore:
    // paid ids are only ever unioned). What is still pending (discovered, unpaid) is only what no payment has reached:
    // entries arriving through a cloud restore from an older build, or saves that predate payouts and are not back-paid
    // yet; those stay claimable with COLLECT.
    // BackPaidKey: set (1) once the one-time back-pay below ran, synced with the cloud save (ProgressSnapshot
    // codexBackPaid, merged by OR), never cleared by a restore.
    public const string BackPaidKey = "codexBackPaid";
    // Retired: nothing reads this flag (the song marks are settled on every load, SettleSongMarks); the name is kept so the
    // tests' sandbox still saves and restores a device that has it.
    public const string SongMarksKey = "codexSongMarks";

    // Raised whenever a NEW marker appears or is cleared (the home bubble listens).
    public static event Action NewChanged;

    // Raised once per entry, the first time it is discovered.
    public static event Action<AtlasLogEntry> Discovered;

    // Loaded lazily; Reload() re-reads PlayerPrefs (e.g. after a cloud restore).
    static List<string> seenOrder;
    static HashSet<string> seen;
    static Dictionary<string, AtlasLogEntry> byId;
    static AtlasLogEntry[] byIdSource;
    // Raw GameObject name -> entry id (null when the object isn't in the atlas log),
    // so a busy run doesn't re-normalise "smStar_1(Clone)" on every pickup.
    static Dictionary<string, string> idByName;

    // The entries the player can find in play right now: the whole catalogue minus the RETIRED ones (AtlasLogCatalogue.IsRetired: the shot
    // atoms, drone cores and boss drone recruits, which no longer drop while dust level-ups are on). Everything that counts or shows
    // progress (Total, DiscoveredCount, the tab totals, Completionist's target) reads this list, so a pickup that cannot be earned
    // never blocks a total. Cached per catalogue and per rule set.
    public static AtlasLogEntry[] Entries
    {
        get
        {
            var all = AtlasLogCatalogue.All;
            bool on = RunLevel.On;
            if (liveEntries == null || !ReferenceEquals(liveSource, all) || liveOn != on)
            {
                var list = new List<AtlasLogEntry>(all.Length);
                foreach (var e in all) if (!AtlasLogCatalogue.IsRetired(e)) list.Add(e);
                liveEntries = list.ToArray(); liveSource = all; liveOn = on;
            }
            return liveEntries;
        }
    }
    static AtlasLogEntry[] liveEntries, liveSource;
    static bool liveOn;

    // Secret entries (the bosses) only count once they are listed.
    public static int Total
    {
        get
        {
            int n = 0;
            foreach (var e in Entries) if (IsListed(e)) n++;
            return n;
        }
    }

    // Every entry the player can discover in play (Completionist's target): the live catalogue, retired entries left out.
    public static int ReachableCount { get { return Entries.Length; } }

    public static int DiscoveredCount
    {
        get
        {
            int n = 0;
            foreach (var e in Entries) if (IsListed(e) && IsDiscovered(e)) n++;
            return n;
        }
    }

    public static int DiscoveredIn(AtlasLogCategory category, out int total)
    {
        int n = 0;
        total = 0;
        foreach (var e in Entries)
        {
            if (e.category != category || !IsListed(e)) continue;
            total++;
            if (IsDiscovered(e)) n++;
        }
        return n;
    }

    // Every entry of a category, listed or not (card capacity).
    public static int CapacityIn(AtlasLogCategory category)
    {
        int n = 0;
        foreach (var e in Entries) if (e.category == category) n++;
        return n;
    }

    // Whether the atlas log shows the entry at all: a secret entry stays off the
    // list -- not even a "???" card -- until it is discovered (developer mode
    // discovers, so lists, everything).
    public static bool IsListed(AtlasLogEntry entry)
    {
        if (entry == null) return false;
        return !entry.secret || IsDiscovered(entry);
    }

    public static AtlasLogEntry Find(string id)
    {
        if (id == null) return null;
        var catalogue = AtlasLogCatalogue.All;
        if (byId == null || !ReferenceEquals(byIdSource, catalogue))   // (rebuilt with the catalogue when the Spire switch flips)
        {
            byId = new Dictionary<string, AtlasLogEntry>();
            byIdSource = catalogue;
            idByName = null;   // (a name cached as 'not in the atlas log' may be a Spire entry that has just been listed)
            foreach (var e in catalogue) byId[e.id] = e;   // (the whole catalogue, retired entries too: an id lookup never follows the rules)
        }
        AtlasLogEntry entry;
        return byId.TryGetValue(id, out entry) ? entry : null;
    }

    public static string WorldId(int worldIndex)
    {
        var ids = AtlasLogCatalogue.WorldIds;
        return worldIndex >= 0 && worldIndex < ids.Length ? ids[worldIndex] : null;
    }

    // ---------------------------------------------------------------------
    // Discovery
    // ---------------------------------------------------------------------

    // One-line gameplay hook. Unknown objects (the ship's own shield, an
    // explosion, ...) are ignored. Returns true only on a first discovery.
    public static bool Discover(GameObject go)
    {
        return Discover(IdFor(go));
    }

    public static bool Discover(string id)
    {
        if (id == null || Find(id) == null) return false;
        // Already known -- nearly every contact in a run: nothing else to
        // check (the scene-name lookup below allocates).
        EnsureLoaded();
        if (seen.Contains(id)) return false;
        // Developer mode shows everything already, and its runs are not the
        // player's real progress: nothing is recorded and no toast fires.
        if (DeveloperUnlocks.Enabled) return false;

        EnsureLoaded();
        if (!seen.Add(id)) return false;
        seenOrder.Add(id);
        PlayerPrefs.SetString(PrefsKey, string.Join(",", seenOrder));
        var found = Find(id);
        // Star dust for the first discovery, marked paid in the same write (see PaidKey). Atoms are the exception:
        // they stay pending, so the player collects them in the Atlas Log (COLLECT) like the combos and the songs.
        if (!PaysOnCollect(found)) PayDiscovery(found);
        if (found.category != AtlasLogCategory.Log)
        {
            LoadNew();
            if (unseen.Add(id)) { acked.Remove(id); SaveNew(); }
        }
        PrefsSaver.MarkDirty();
        RaiseNewChanged();

        var handler = Discovered;
        if (handler != null) handler(Find(id));
        return true;
    }

    // ---------------------------------------------------------------------
    // Music tracks (the atlas log MUSIC tab, see AtlasLogMusic)
    // ---------------------------------------------------------------------
    //
    // A track is "heard" once played in a real run. It is stored as one more id ("music_ember") in the PrefsKey set, so it
    // persists, batches and cloud-syncs like an entry, but it is not a AtlasLogEntry: it never touches Total, DiscoveredCount, the
    // NEW markers or the completionist target. The tutorial counts nothing; developer mode shows every track without writing.

    public static bool IsTrackHeard(string trackId)
    {
        if (string.IsNullOrEmpty(trackId)) return false;
        if (DeveloperUnlocks.Enabled) return true;
        EnsureLoaded();
        return seen.Contains(trackId);
    }

    // Returns true only the first time. Cheap when already heard (called on every world / boss music start).
    public static bool HearTrack(string trackId)
    {
        if (string.IsNullOrEmpty(trackId)) return false;
        EnsureLoaded();
        if (seen.Contains(trackId)) return false;
        if (DeveloperUnlocks.Enabled) return false;
        seen.Add(trackId);
        seenOrder.Add(trackId);
        PlayerPrefs.SetString(PrefsKey, string.Join(",", seenOrder));
        // A song waits for COLLECT (its dust is pending); a backdrop still pays on the spot (AtlasLogPayout.ForExtra).
        bool song = IsSongId(trackId);
        int dust = song ? 0 : PayExtra(trackId);
        PrefsSaver.MarkDirty();
        RaiseNewChanged();
        if (Application.isPlaying && SceneManager.GetActiveScene().name == "gameS1")
        {
            if (song && IsSongPending(trackId)) AtlasLogToast.Announce(AtlasLogToast.EntryHeading, "NEW MUSIC - COLLECT IN ATLAS LOG", null);
            else if (dust > 0) AtlasLogToast.Announce("NEW ATLAS LOG   +" + dust + " STAR DUST", "NEW BACKDROP", null);
        }
        return true;
    }

    // ---------------------------------------------------------------------
    // Backdrops (the atlas log BACKDROPS tab, see AtlasLogBackdrops)
    // ---------------------------------------------------------------------
    //
    // A backdrop is "seen" once WorldBackdrop showed it in a real run. Same storage and rules as the music tracks: one more id
    // ("bd_frost_2") in the PrefsKey set, never a AtlasLogEntry. Tutorial and developer mode record nothing.

    public static bool IsBackdropSeen(string backdropId)
    {
        return IsTrackHeard(backdropId);
    }

    // Returns true only the first time.
    public static bool SeeBackdrop(string backdropId)
    {
        return HearTrack(backdropId);
    }

    public static bool IsDiscovered(string id)
    {
        var entry = Find(id);
        return entry != null && IsDiscovered(entry);
    }

    public static bool IsDiscovered(AtlasLogEntry entry)
    {
        if (entry == null) return false;
        if (entry.category == AtlasLogCategory.Log) return true;
        // Developer mode reveals every entry without touching PrefsKey, so
        // switching it off returns the atlas log to the real discoveries (the same
        // way DeveloperUnlocks restores real ships and worlds).
        if (DeveloperUnlocks.Enabled) return true;

        EnsureLoaded();
        if (seen.Contains(entry.id)) return true;

        if (entry.category == AtlasLogCategory.Ships)
        {
            int index = AtlasLogCatalogue.ShipIndex(entry.id);
            return index > 0 && ShipId.IsOwned(index);
        }
        if (entry.category == AtlasLogCategory.Worlds)
        {
            int highest = PlayerPrefs.GetInt(WorldManager.PrefsHighestWorld, 0);
            if (entry.id == AtlasLogCatalogue.PortalId) return highest > 0;
            // Space itself is discovered by flying in it (WorldManager's
            // hook); a planet reached is proof the space before it was flown.
            int index = AtlasLogCatalogue.WorldIndex(entry.id);
            return index >= 0 && index <= highest && highest > 0 && !PlanetSkip.IsSkipped(index);   // (a world slung past is not known)
        }
        return false;
    }

    // What the player is allowed to see: locked entries keep their secrets.
    public const string LockedName = "???";

    public static string DisplayName(AtlasLogEntry entry)
    {
        return IsDiscovered(entry) ? entry.name : LockedName;
    }

    public static string DisplayLore(AtlasLogEntry entry)
    {
        return IsDiscovered(entry) ? entry.lore : string.Empty;
    }

    public static void Reload()
    {
        byId = null;   // (the catalogue may have been rebuilt: AtlasLogCatalogue.ResetForTests)
        idByName = null;
        seen = null;
        seenOrder = null;
        unseen = null;
        acked = null;
        paid = null;
        DamageLog.Reload();
    }

    // The saved sets were rewritten by a cloud restore: re-read them and let
    // the home bubble / tab dots redraw.
    public static void OnExternalChange()
    {
        Reload();
        RaiseNewChanged();
    }

    // ---------------------------------------------------------------------
    // NEW markers
    // ---------------------------------------------------------------------

    static HashSet<string> unseen, acked, paid;

    static void LoadNew()
    {
        if (unseen != null) return;
        unseen = ReadSet(NewKey);
        acked = ReadSet(AckKey);
    }

    static HashSet<string> ReadSet(string key)
    {
        var set = new HashSet<string>();
        string raw = PlayerPrefs.GetString(key, string.Empty);
        if (string.IsNullOrEmpty(raw)) return set;
        foreach (string part in raw.Split(','))
        {
            string id = part.Trim();
            if (id.Length > 0) set.Add(id);
        }
        return set;
    }

    static void SaveNew()
    {
        PlayerPrefs.SetString(NewKey, string.Join(",", unseen));
        PlayerPrefs.SetString(AckKey, string.Join(",", acked));
        PrefsSaver.MarkDirty();
    }

    static void RaiseNewChanged()
    {
        var handler = NewChanged;
        if (handler != null) handler();
    }

    // Developer mode shows every entry already: no markers while it is on.
    static bool NewActive { get { return !DeveloperUnlocks.Enabled; } }

    // The entry is discovered and its detail view has not been opened since.
    public static bool IsNew(string id)
    {
        if (id == null || !NewActive) return false;
        LoadNew();
        var e = Find(id);
        return e != null && e.category != AtlasLogCategory.Log && unseen.Contains(id);
    }

    // Entries of a category still marked NEW (cards show their dot).
    public static int NewIn(AtlasLogCategory category)
    {
        if (!NewActive) return 0;
        LoadNew();
        int n = 0;
        foreach (string id in unseen) { var e = Find(id); if (e != null && e.category == category) n++; }
        return n;
    }

    // The category's tab shows a dot: something NEW in it, and the tab not opened since.
    public static bool TabHasNew(AtlasLogCategory category)
    {
        if (!NewActive) return false;
        LoadNew();
        foreach (string id in unseen) { var e = Find(id); if (e != null && e.category == category && !acked.Contains(id)) return true; }
        return false;
    }

    // NEW entries whose tab has not been opened: what the home bubble adds to the claimable count.
    public static int UnackedNewCount
    {
        get
        {
            if (!NewActive) return 0;
            LoadNew();
            int n = 0;
            foreach (string id in unseen) { var e = Find(id); if (e != null && !acked.Contains(id)) n++; }
            return n;
        }
    }

    // The player opened the entry's detail view.
    public static void MarkSeen(string id)
    {
        if (id == null) return;
        LoadNew();
        if (!unseen.Remove(id)) return;
        acked.Remove(id);
        SaveNew();
        RaiseNewChanged();
    }

    // The player opened the category's tab: its tab dot (and its share of the home count) goes.
    public static void AckTab(AtlasLogCategory category)
    {
        LoadNew();
        bool changed = false;
        foreach (string id in unseen) { var e = Find(id); if (e != null && e.category == category && acked.Add(id)) changed = true; }
        if (!changed) return;
        SaveNew();
        RaiseNewChanged();
    }

    // The ACHIEVEMENTS tab shows a dot while something claimable has not been seen by opening it.
    public static bool AchievementsTabHasNew()
    {
        if (!NewActive) return false;
        LoadNew();
        foreach (var d in AchievementCatalog.All)
            if (AchievementStore.IsClaimable(d) && !acked.Contains(AchievementAckPrefix + d.id)) return true;
        return false;
    }

    // Opening ACHIEVEMENTS clears its tab dot; the claimable count (home bubble) stays until claimed.
    public static void AckAchievements()
    {
        LoadNew();
        bool changed = false;
        foreach (var d in AchievementCatalog.All)
            if (AchievementStore.IsClaimable(d) && acked.Add(AchievementAckPrefix + d.id)) changed = true;
        if (!changed) return;
        SaveNew();
        RaiseNewChanged();
    }

    // ---------------------------------------------------------------------
    // Unlock rewards (5 star dust per discovered entry, collected by the player)
    // ---------------------------------------------------------------------

    static HashSet<string> Paid()
    {
        if (paid == null)
        {
            paid = ReadSet(PaidKey);
            if (SettleSongMarks(paid)) { WritePaid(paid); PrefsSaver.MarkDirty(); }
        }
        return paid;
    }

    // The season an untagged song mark counts for (see AtlasLogPayout: LEGACY MARKS).
    public const int LegacySongSeason = AtlasLogPayout.LegacySongSeason;

    // Settles what THIS device can prove about its legacy (untagged) song marks, on every load of the paid list (so after every
    // cloud merge too: ProgressSnapshot.Apply -> OnExternalChange -> Reload). Idempotent: it only ever adds the same marks.
    //   * the device still holds its Season 1 backup: the songs that save had paid get their Season 1 proof;
    //   * the device is stamped Season 2 and never had Season 1 progress: its bare marks were all written in Season 2, and
    //     are tagged so.
    // Everything else is decided by AtlasLogPayout.SongPaid from the marks alone; there is no once-per-device flag.
    static bool SettleSongMarks(HashSet<string> done)
    {
        bool changed = false;
        string json = PlayerPrefs.GetString(Season2Migration.S1BackupKey, "");
        bool backup = !string.IsNullOrEmpty(json);
        if (backup)
        {
            ProgressSnapshot s1;
            if (ProgressSnapshot.TryParse(json, out s1) == ProgressSnapshot.ParseResult.Ok && s1 != null)
                changed |= AtlasLogPayout.AddSeason1Proof(done, s1.codexPaid);
        }
        else if (PlayerPrefs.GetInt(Season2Migration.SeasonKey, 0) >= SeasonConfig.CurrentSeason
                 && PlayerPrefs.GetInt(Season2Migration.RefundedKey, 0) == 0)
            changed |= AtlasLogPayout.SettleNeverSeason1(done);
        return changed;
    }

    // Season2Migration, before it lets go of the device's Season 1 backup: what the backup proves is written into the
    // paid list first (and so into the next cloud save), because after this nothing on the device can prove it.
    public static void KeepSeason1SongProof()
    {
        paid = null;
        Paid();
    }

    // The mark that says `id` was paid: a song's carries this season (AtlasLogPayout.SongPayId), anything else is its id.
    static string PayMark(string id) { return IsSongId(id) ? AtlasLogPayout.SongPayId(id) : id; }

    // Is `id` paid, by the marks in `done`? A song: this season (AtlasLogPayout.SongPaid reads its legacy marks too).
    static bool HasPaid(HashSet<string> done, string id)
    {
        return IsSongId(id) ? AtlasLogPayout.SongPaid(done, id, SeasonConfig.CurrentSeason) : done.Contains(id);
    }

    static bool RewardsActive { get { return !DeveloperUnlocks.Enabled; } }

    // The entry earns a reward the player has not collected yet.
    public static bool IsRewardPending(AtlasLogEntry entry)
    {
        if (entry == null || !RewardsActive) return false;
        EnsureLoaded();
        return Pending(entry, Paid());
    }

    // THE pending rule for an entry, shared by every count, list, label and collect below, so whatever the bar says is
    // waiting is exactly what one COLLECT ALL pays: discovered for real (in PrefsKey), not paid, not the Log (free),
    // and worth something (an entry paying 0 would read "1 TO COLLECT" and could never be cleared).
    static bool Pending(AtlasLogEntry e, HashSet<string> done)
    {
        return e.category != AtlasLogCategory.Log && seen.Contains(e.id) && !done.Contains(e.id) && AtlasLogPayout.For(e) > 0;
    }

    public static bool IsRewardPending(string id) { return IsRewardPending(Find(id)); }

    public static bool IsRewardCollected(string id)
    {
        EnsureLoaded();
        return HasPaid(Paid(), id);
    }

    // Uncollected rewards in one tab.
    public static int PendingIn(AtlasLogCategory category)
    {
        if (!RewardsActive) return 0;
        EnsureLoaded();
        var done = Paid();
        int n = 0;
        foreach (var e in Entries)
            if (e.category == category && Pending(e, done)) n++;
        return n;
    }

    // Uncollected rewards across every tab (the home bubble counts these).
    public static int PendingTotal
    {
        get
        {
            int n = 0;
            foreach (AtlasLogCategory c in Enum.GetValues(typeof(AtlasLogCategory))) n += PendingIn(c);
            return n + PendingComboCount + PendingMusicCount;
        }
    }

    // Collects one entry's reward. Returns the star dust paid (0: nothing pending).
    public static int CollectReward(string id)
    {
        var entry = Find(id);
        if (!IsRewardPending(entry)) return 0;
        return CollectWhere(e => e == entry);
    }

    // Collects every pending reward of a tab.
    public static int CollectRewards(AtlasLogCategory category)
    {
        return CollectWhere(e => e.category == category);
    }

    // Collects every pending reward.
    public static int CollectAllRewards()
    {
        return CollectWhere(e => true) + CollectCombos() + CollectMusic();
    }

    // Marks the entries paid and grants the dust in the same write batch, then saves once: a kill in between
    // can neither give dust without the mark nor the mark without the dust (both are in PlayerPrefs before the
    // one save), and a second call finds nothing pending.
    static int CollectWhere(Func<AtlasLogEntry, bool> pick)
    {
        if (!RewardsActive) return 0;
        EnsureLoaded();
        var done = Paid();
        int dust = 0;
        foreach (var e in Entries)
        {
            if (!Pending(e, done) || !pick(e)) continue;
            done.Add(e.id);
            dust += AtlasLogPayout.For(e);
        }
        if (dust == 0) return 0;
        WritePaid(done);
        StarDustLedger.Grant(dust);
        PrefsSaver.SaveNow();
        RaiseNewChanged();
        return dust;
    }

    // Credits one newly discovered entry: the mark and the dust go into PlayerPrefs together (the caller saves).
    static void PayDiscovery(AtlasLogEntry entry)
    {
        int dust = AtlasLogPayout.For(entry);
        if (dust <= 0) return;
        var done = Paid();
        if (!done.Add(entry.id)) return;
        WritePaid(done);
        StarDustLedger.Grant(dust);
    }

    // Pays a non-entry find (a combo, a song, a backdrop) once: the id goes into PaidKey in the same write as the
    // dust (the caller saves). 0 when already paid, not worth anything, in the tutorial or in developer mode.
    static int PayExtra(string payId)
    {
        int dust = AtlasLogPayout.ForExtra(payId);
        if (dust <= 0 || !RewardsActive) return 0;
        var done = Paid();
        if (!done.Add(payId)) return 0;
        WritePaid(done);
        StarDustLedger.Grant(dust);
        return dust;
    }

    // A combo (atomic fusion) fired for the first time: it is NOT paid here, its dust waits for COLLECT in the Atlas Log
    // (pending: discovered and not in PaidKey). Raises the popup. Returns the dust now waiting (0: already paid,
    // not worth anything, tutorial or developer mode).
    public static int NoteFusion(FusionDef f)
    {
        if (f == null || !RewardsActive) return 0;
        string id = AtlasLogPayout.FusionPayId(f);
        int dust = AtlasLogPayout.ForExtra(id);
        if (dust <= 0 || Paid().Contains(id)) return 0;
        PrefsSaver.MarkDirty();
        RaiseNewChanged();
        if (Application.isPlaying) AtlasLogToast.Announce(AtlasLogToast.EntryHeading, f.name + " COMBO - COLLECT IN ATLAS LOG", null);
        return dust;
    }

    // Atoms, enemies (roster enemies, elites, bosses), combos and songs are collected by the player in the Atlas Log
    // (COLLECT / COLLECT ALL); every other kind pays on discovery.
    static bool PaysOnCollect(AtlasLogEntry e) { return e != null && (e.category == AtlasLogCategory.Atoms || e.category == AtlasLogCategory.Enemies); }

    static bool IsSongId(string id) { return id != null && id.StartsWith("music_", StringComparison.Ordinal); }

    // A heard song whose dust is still waiting for COLLECT this season.
    public static bool IsSongPending(string trackId)
    {
        if (!IsSongId(trackId) || !RewardsActive || AtlasLogPayout.ForExtra(trackId) <= 0) return false;
        EnsureLoaded();
        return seen.Contains(trackId) && !HasPaid(Paid(), trackId);
    }

    // ---- pending combos and songs (not AtlasLogEntry rows, so derived here from the saves) ----

    // Ids ("fusion_bloom", "music_world_ember") found, worth something and not yet collected (combos and songs alike:
    // the counts, the labels and CollectExtras all read this list, so they can never disagree).
    static List<string> PendingExtras(string prefix)
    {
        var list = new List<string>();
        if (!RewardsActive) return list;
        EnsureLoaded();
        var done = Paid();
        if (prefix == AtlasLogPayout.FusionPrefix)
        {
            foreach (var f in AtomFusionTable.All)
                if (IsComboPending(f, done)) list.Add(AtlasLogPayout.FusionPayId(f));
        }
        else
        {
            foreach (string id in seenOrder)
                if (id.StartsWith(prefix, StringComparison.Ordinal) && AtlasLogPayout.ForExtra(id) > 0 && !HasPaid(done, id)) list.Add(id);
        }
        return list;
    }

    // A found combo whose dust is still waiting for COLLECT (its row shows the yellow dot).
    public static bool IsComboPending(FusionDef f)
    {
        if (f == null || !RewardsActive) return false;
        EnsureLoaded();
        return IsComboPending(f, Paid());
    }

    // THE pending rule for a combo, shared by the counts, COLLECT ALL and the row dots.
    static bool IsComboPending(FusionDef f, HashSet<string> done)
    {
        string id = AtlasLogPayout.FusionPayId(f);
        return FusionDiscoveryStore.IsDiscovered(f.id) && AtlasLogPayout.ForExtra(id) > 0 && !done.Contains(id);
    }

    public static int PendingMusicCount { get { return PendingExtras("music_").Count; } }
    public static int PendingComboCount { get { return PendingExtras(AtlasLogPayout.FusionPrefix).Count; } }

    public static int PendingMusicDust { get { return SumExtras(PendingExtras("music_")); } }
    public static int PendingComboDust { get { return SumExtras(PendingExtras(AtlasLogPayout.FusionPrefix)); } }

    static int SumExtras(List<string> ids)
    {
        int n = 0;
        foreach (string id in ids) n += AtlasLogPayout.ForExtra(id);
        return n;
    }

    // Every id waiting to be collected: the pending entries (catalogue order), then the combos, then the songs.
    public static List<string> PendingIds()
    {
        var list = new List<string>();
        if (!RewardsActive) return list;
        EnsureLoaded();
        var done = Paid();
        foreach (var e in Entries)
            if (Pending(e, done)) list.Add(e.id);
        list.AddRange(PendingExtras(AtlasLogPayout.FusionPrefix));
        list.AddRange(PendingExtras("music_"));
        return list;
    }

    // Ids waiting in one tab, in catalogue order (the panel's COLLECT ALL walks them in its own list order: the sectioned
    // tabs sort by world, see AtlasLogPanel.PendingTabIds).
    public static List<string> PendingIdsIn(AtlasLogCategory category)
    {
        var list = new List<string>();
        if (!RewardsActive || category == AtlasLogCategory.Log) return list;
        EnsureLoaded();
        var done = Paid();
        foreach (var e in Entries)
            if (e.category == category && Pending(e, done)) list.Add(e.id);
        return list;
    }

    // The dust one pending id pays (0: not pending / unknown). Entry, combo or song.
    public static int PendingDustOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0;
        var entry = Find(id);
        if (entry != null) return PendingDust(entry);
        if (!PendingExtras(IsSongId(id) ? "music_" : AtlasLogPayout.FusionPrefix).Contains(id)) return 0;
        return AtlasLogPayout.ForExtra(id);
    }

    // Collects ONE pending id (entry, combo or song), saved at once. Returns the dust paid (0: nothing pending).
    public static int CollectOne(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0;
        var entry = Find(id);
        if (entry != null) return CollectReward(id);
        bool song = IsSongId(id);
        if (!song && !id.StartsWith(AtlasLogPayout.FusionPrefix, StringComparison.Ordinal)) return 0;
        if (!PendingExtras(song ? "music_" : AtlasLogPayout.FusionPrefix).Contains(id)) return 0;
        return CollectExtras(new List<string> { id });
    }

    public static int CollectCombos() { return CollectExtras(PendingExtras(AtlasLogPayout.FusionPrefix)); }
    public static int CollectMusic() { return CollectExtras(PendingExtras("music_")); }

    // Marks the ids paid and grants the dust in one write batch (like CollectWhere), then saves once.
    static int CollectExtras(List<string> ids)
    {
        if (ids.Count == 0) return 0;
        var done = Paid();
        int dust = 0;
        foreach (string id in ids)
            if (!HasPaid(done, id) && done.Add(PayMark(id))) dust += AtlasLogPayout.ForExtra(id);
        if (dust == 0) return 0;
        WritePaid(done);
        StarDustLedger.Grant(dust);
        PrefsSaver.SaveNow();
        RaiseNewChanged();
        return dust;
    }

    // Everything found that has not been paid yet and has no other payment route, once each (the paid list is
    // the guard, so running it again pays nothing): the Log entries, the ships owned and the worlds reached
    // (derived from progress, so a ship bought after the one-time back-pay lands here), the combos found, the
    // backdrops seen (older saves). Combos, songs and atoms found stay pending for COLLECT. Entries discovered by contact are NOT touched: they pay
    // in Discover, or wait for COLLECT. Runs on the home screen. Returns the dust paid.
    public static int PaySweep()
    {
        if (!RewardsActive) return 0;
        EnsureLoaded();
        var done = Paid();
        int dust = 0;
        foreach (var e in Entries)
        {
            bool log = e.category == AtlasLogCategory.Log;
            if (done.Contains(e.id) || seen.Contains(e.id) || !IsDiscovered(e)) continue;
            if (IsStarterShip(e)) continue;   // the free starter is never a find: a fresh save pays 0
            if (log && e.id == KillCamArchive.AtlasLogId && !KillCamArchive.HasRecord) continue;   // Last Stand: once a replay is kept
            done.Add(e.id);
            dust += AtlasLogPayout.For(e);
        }
        // Combos and songs are NOT swept: found ones wait for COLLECT (PendingExtras). Backdrops are.
        foreach (string id in new List<string>(seen))
        {
            int v = AtlasLogPayout.ForExtra(id);
            if (v <= 0 || done.Contains(id) || IsSongId(id)) continue;
            done.Add(id);
            dust += v;
        }
        if (dust == 0) return 0;
        WritePaid(done);
        StarDustLedger.Grant(dust);
        PrefsSaver.SaveNow();
        RaiseNewChanged();
        return dust;
    }

    static bool IsStarterShip(AtlasLogEntry e)
    {
        return e.category == AtlasLogCategory.Ships && AtlasLogCatalogue.ShipIndex(e.id) == ShipId.Starter;
    }

    static void WritePaid(HashSet<string> done)
    {
        var sorted = new List<string>(done);
        sorted.Sort(StringComparer.Ordinal);
        PlayerPrefs.SetString(PaidKey, string.Join(",", sorted));
    }

    // Star dust waiting in one entry / one tab / everywhere (derived from the save).
    public static int PendingDust(AtlasLogEntry entry) { return IsRewardPending(entry) ? AtlasLogPayout.For(entry) : 0; }

    public static int PendingDustIn(AtlasLogCategory category)
    {
        if (!RewardsActive) return 0;
        EnsureLoaded();
        var done = Paid();
        int n = 0;
        foreach (var e in Entries)
            if (e.category == category && Pending(e, done)) n += AtlasLogPayout.For(e);
        return n;
    }

    // ---------------------------------------------------------------------
    // One-time back-pay
    // ---------------------------------------------------------------------

    public static bool BackPayDone { get { return PlayerPrefs.GetInt(BackPaidKey, 0) != 0; } }

    // First launch after payouts exist: pays, in one lump, every entry the save already discovered (including the
    // ones derived from progress: owned ships, worlds reached) that has not been paid, then sets BackPaidKey so it
    // never runs again. A fresh save pays 0 (and still sets the flag). Developer mode and the tutorial neither pay
    // nor set the flag (their discoveries are not real). Returns the dust paid (0: nothing, or already done).
    public static int PayBackOnce()
    {
        if (BackPayDone || DeveloperUnlocks.Enabled) return 0;
        EnsureLoaded();
        var done = Paid();
        int dust = 0;
        foreach (var e in Entries)
        {
            if (e.category == AtlasLogCategory.Log || done.Contains(e.id) || !IsDiscovered(e)) continue;
            if (IsStarterShip(e) || PaysOnCollect(e)) continue;   // the free starter is never a find; atoms wait for COLLECT
            done.Add(e.id);
            dust += AtlasLogPayout.For(e);
        }
        if (dust > 0)
        {
            WritePaid(done);
            StarDustLedger.Grant(dust);
        }
        PlayerPrefs.SetInt(BackPaidKey, 1);
        PrefsSaver.SaveNow();
        RaiseNewChanged();
        return dust;
    }

    public const string BackPayHeading = "ATLAS LOG REWARD";

    static string BackPayText(int dust) { return "+" + dust + " STAR DUST FOR YOUR ATLAS LOG"; }

    static void EnsureLoaded()
    {
        if (seen != null) return;
        seen = new HashSet<string>();
        seenOrder = new List<string>();
        string raw = PlayerPrefs.GetString(PrefsKey, string.Empty);
        if (string.IsNullOrEmpty(raw)) return;
        foreach (string part in raw.Split(','))
        {
            string id = part.Trim();
            // Unknown ids (an entry renamed or removed since) are kept, so a
            // cloud save from a newer build never loses anything here.
            if (id.Length > 0 && seen.Add(id)) seenOrder.Add(id);
        }
    }

    // Picks up PlayerPrefs changed by anything else (cloud restore, reset)
    // at the next scene change.
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Reload();
        Prewarm();
        // The one-time back-pay, on the home screen, with a single popup for the lump sum.
        if (Application.isPlaying && scene.name == BackNavigator.HomeScene)
        {
            int dust = PayBackOnce() + PaySweep();
            if (dust > 0) AtlasLogToast.Announce(BackPayHeading, BackPayText(dust), null);
        }
    }

    // Builds the catalogue lookup and parses the saved discoveries now (scene
    // load) instead of on the run's first collision or pickup.
    public static void Prewarm()
    {
        Find(string.Empty);
        EnsureLoaded();
    }

    // ---------------------------------------------------------------------
    // Object -> entry
    // ---------------------------------------------------------------------

    public static string IdFor(GameObject go)
    {
        if (go == null) return null;

        // Roster enemies know exactly which entry they are (aliens and mines share their object names across worlds).
        var roster = EnemyIdentity.Of(go);
        if (roster != null) return roster.codexId;
        // A chaser built from any other hull is still the Space chaser.
        ChaserEnemy chaser;
        if (go.TryGetComponent(out chaser)) return "enemy_chaser";

        string raw = PrefabName.NameOf(go);   // shared with the collision checks this frame
        if (idByName == null) idByName = new Dictionary<string, string>();
        string id;
        if (idByName.TryGetValue(raw, out id)) return id;

        id = IdForName(raw);
        idByName[raw] = id;
        return id;
    }

    public static string IdForName(string rawName)
    {
        string key = Normalise(rawName);
        if (key.Length == 0) return null;
        // Exact names first (aestroid_brown vs aestroid_brown_1 are different
        // art), then prefixes for numbered families like kn_enemyBlack1-5.
        foreach (var e in Entries)
            foreach (string m in e.matches)
                if (key == m) return e.id;
        foreach (var e in Entries)
            foreach (string m in e.matches)
                if (key.StartsWith(m, StringComparison.Ordinal)) return e.id;
        return null;
    }

    // Same rules as PrefabName: ignore "(Clone)", case, spaces, underscores
    // and hyphens, so "kn_enemyBlack3(Clone)" -> "knenemyblack3".
    public static string Normalise(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        int clone = raw.IndexOf("(Clone)", StringComparison.Ordinal);
        if (clone >= 0) raw = raw.Substring(0, clone);
        var sb = new StringBuilder(raw.Length);
        foreach (char ch in raw)
        {
            if (ch == ' ' || ch == '_' || ch == '-') continue;
            sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }
}
