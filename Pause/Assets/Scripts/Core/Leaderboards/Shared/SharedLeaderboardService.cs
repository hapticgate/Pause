using System;
using System.Collections.Generic;
using UnityEngine;

// The shared (Firebase) leaderboard's front door, next to LeaderboardService (docs/shared-leaderboard.md).
//
//   - DORMANT: nothing happens unless the backend is available (PAUSE_FIREBASE compiled in, the platform config
//     file present, Firebase initialised) and the player's sharing switch is on (default on). Without that no
//     run is queued and nothing is sent; the native boards are untouched either way.
//   - Upload: after each run (SubmitRun, same gates and same routing as the native boards: a boosted run goes to
//     the Power-Ups table only, any other run to Main only). Improve-only, offline-safe
//     queue in PlayerPrefs, per table one candidate run per column, debounced, retried with LeaderboardService's
//     backoff. A queued run leaves only when the server transaction commits.
//   - Rounds: every finished run that passes the same gates (SubmitRun with finished: the FLIGHT COMPLETE end, not a
//     mid-run quit or background) adds 1 to its table's lifetime `rounds`, best or not. The count waits on the device
//     (RoundsKey) and rides on the next write; a rounds-only write is sent when the table's server row of this
//     season is known. The merge adds the unsent runs to the server's count (never lowered, kept across seasons).
//   - Failure never blocks or throws: the run stays queued, the panel falls back to the native boards.
//   - Reading uses the caching rule: a (table, sort, season) page is reused for CacheSeconds, a forced refresh is
//     limited to once per MinRefreshSeconds, and a failed load serves the last page with its age.
//   - Seasons (SeasonConfig.BoardSeason, docs/season-3-board.md): every write says `season: BoardSeason`; the board
//     reads the live season (the default) or the frozen Season 2 archive. MigrateBoardSeason (at Install) forgets the
//     device's queue and submitted record from the season before, once, so nothing from Season 2 reaches Season 3.
//     The backfill (SyncNow, a new uid) offers only runs this device finished in the board's season (SeasonBestKey),
//     never the native marks or the saved best, which hold earlier seasons' runs.
public sealed class SharedLeaderboardService
{
    // Player setting: share scores to the shared board. Default on.
    public const string SharingKey = "shared_leaderboard_on";
    // Device-local JSON: the best not-yet-uploaded runs per table.
    public const string PendingKey = "sharedlb_pending";
    // Device-local JSON: the last server documents this device saw.
    public const string SubmittedKey = "sharedlb_submitted";
    // Device-local JSON: per table, the finished runs counted for `rounds` that the server has not taken yet.
    public const string RoundsKey = "sharedlb_rounds";
    // The Firebase uid the submitted records belong to.
    public const string BoundUidKey = "sharedlb_uid";
    public const string CachePrefix = "sharedlb_cache_";
    // Device-local, retired with the panel's SEASON filter: the stored filter, and the per-season cached
    // pages ("<CacheKey>_s<season>"). Install() forgets them once.
    public const string LegacySeasonFilterKey = "sharedlb_season_filter";
    // Device-local: the board season this device's shared records belong to (MigrateBoardSeason stamps it).
    public const string BoardSeasonKey = "sharedlb_board_season";
    // Device-local: "<unix seconds>|<uid>": when the last login bump (`lastSeen`) went out, and for whom. Cleared by DELETE MY DATA.
    public const string LastSeenKey = "sharedlb_last_seen_at";
    // The player's last login is written at most this often (launch, sign-in, or a long session / resume past it).
    public const long LastSeenIntervalSeconds = 6 * 3600;
    // After a failed bump (offline ...) the next try waits this long.
    public const float LastSeenRetrySeconds = 300f;
    // Device-local JSON: per table, the best runs this device finished in the board's season (any sharing setting).
    // The backfill's only source: the native marks and the saved best mix in earlier seasons' runs.
    public const string SeasonBestKey = "sharedlb_season_best";

    public const float DebounceSeconds = 2f;
    public const float SendTimeoutSeconds = 30f;
    public const float QuotaWaitSeconds = 3600f;
    public const float SignInRetrySeconds = 60f;
    public const int MaxRejectedSends = 8;
    public const int PanelRows = 10;
    public const long CacheSeconds = 300;
    public const long MinRefreshSeconds = 60;

    static SharedLeaderboardService instance;

    public static SharedLeaderboardService Instance
    {
        get
        {
            if (instance == null) instance = new SharedLeaderboardService(SharedBoardBackends.CreateForPlatform());
            return instance;
        }
        set { instance = value; }
    }

    public static bool HasInstance { get { return instance != null; } }

    // Creates the service at launch (so a queue left by the last session is sent) and flushes it on every
    // platform sign-in. Idempotent. Harmless when the backend is not available.
    public static void Install()
    {
        ForgetSeasonFilter();
        MigrateBoardSeason();
        var unused = Instance;
        SocialBridge.SignedIn -= OnSignedInStatic;
        SocialBridge.SignedIn += OnSignedInStatic;
    }

    static void OnSignedInStatic() { Instance.Flush(); }

    // The retired season filter's device-local keys (the filter itself and its cached pages). Idempotent.
    public static void ForgetSeasonFilter()
    {
        PlayerPrefs.DeleteKey(LegacySeasonFilterKey);
        foreach (var t in new[] { SharedTable.Main, SharedTable.Power })
            foreach (var c in SharedDoc.Columns)
                for (int season = 1; season <= SeasonConfig.CurrentSeason; season++)
                    PlayerPrefs.DeleteKey(CacheKey(t, c) + "_s" + season);
    }

    // Once per board season (SeasonConfig.BoardSeason): the device's queue and its record of the server row are from the
    // season before, so they go (a queued Season 2 run must not be sent as a Season 3 score, and the Season 2 row is not
    // this season's). The unsent rounds stay (rounds are lifetime; the server carries its count over the season change),
    // and so does the uid binding (a bound device does not backfill again). The cached pages go too: they hold the old
    // one-order board. True when it ran now.
    public static bool MigrateBoardSeason()
    {
        if (PlayerPrefs.GetInt(BoardSeasonKey, 0) >= SeasonConfig.BoardSeason) return false;
        PlayerPrefs.DeleteKey(PendingKey);
        PlayerPrefs.DeleteKey(SubmittedKey);
        PlayerPrefs.DeleteKey(SeasonBestKey);
        foreach (var t in new[] { SharedTable.Main, SharedTable.Power })
            foreach (var c in SharedDoc.Columns)
                foreach (int season in SeasonConfig.BoardSeasons)
                    PlayerPrefs.DeleteKey(CacheKey(t, c, season));
        PlayerPrefs.SetInt(BoardSeasonKey, SeasonConfig.BoardSeason);
        if (instance != null) instance.ForgetMemory();
        PrefsSaver.SaveNow();
        Debug.Log("[SharedBoard] board season " + SeasonConfig.BoardSeason + ": the device's Season "
                  + (SeasonConfig.BoardSeason - 1) + " queue and record are cleared.");
        return true;
    }

    void ForgetMemory()
    {
        memory.Clear();
        moreMemory.Clear();
    }

    // The player's sharing switch (Leaderboard Settings toggle). Default on.
    public static bool SharingOn
    {
        get { return PlayerPrefs.GetInt(SharingKey, 1) == 1; }
        set { PlayerPrefs.SetInt(SharingKey, value ? 1 : 0); }
    }

    public readonly ISharedBoardBackend Backend;
    readonly Func<float> clock;

    // The platform (Play Games / Game Center) account is signed in and not disconnected in Pause. Tests replace these.
    public Func<bool> PlatformSignedIn = DefaultPlatformSignedIn;
    public Func<bool> Disconnected = () => AccountLink.Disconnected;
    public Func<string> PlayerName = DefaultPlayerName;
    public Func<long> UnixNow = () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    static bool DefaultPlatformSignedIn()
    {
        var account = AccountLink.Account;
        return account != null && account.IsSignedIn;
    }

    static string DefaultPlayerName()
    {
        var profile = AccountLink.Account as IAccountProfile;
        return profile != null ? profile.DisplayName : null;
    }

    // Raised with the table once an upload commits.
    public event Action<SharedTable> Uploaded;

    [Serializable]
    sealed class Store
    {
        public SharedDoc main = new SharedDoc();
        public SharedDoc power = new SharedDoc();
        public SharedDoc Of(SharedTable t) { return t == SharedTable.Power ? power : main; }
    }

    // Per-table runtime state.
    sealed class Lane
    {
        public bool inFlight;
        public float inFlightSince;
        public int failures;
        public int rejected;
        public float nextSendAt;
        public float lastWriteAt = -1e9f;
        // A write that carried unsent rounds came back without taking them (the server row is from a newer season):
        // no rounds-only retry until the next counted run.
        public bool roundsStuck;
    }

    readonly Lane[] lanes = { new Lane(), new Lane() };

    [Serializable]
    sealed class RoundsStore
    {
        public int main;
        public int power;
        public int Of(SharedTable t) { return t == SharedTable.Power ? power : main; }
        public void Set(SharedTable t, int v) { if (t == SharedTable.Power) power = v; else main = v; }
    }
    float flushDueAt = -1f;
    bool touching, touchLoaded;
    float nextTouchAt, touchStartedAt;
    int touchGeneration;
    long lastTouchUnix;
    string touchUid = "";
    public int TouchCount { get; private set; }
    bool signingIn;
    float nextSignInAt;
    bool deleting;
    // Set when the server refused writes repeatedly: no more sends this session.
    bool parked;

    public int UploadCount { get; private set; }

    public SharedLeaderboardService(ISharedBoardBackend backend, Func<float> clock = null)
    {
        Backend = backend ?? new NullSharedBoard();
        this.clock = clock ?? (() => Time.unscaledTime);
    }

    // The shared board is live: a usable backend and the player's switch on.
    public bool Enabled { get { return SharingOn && Backend.IsAvailable; } }

    // The home Leaderboard button shows the shared board only when it can actually be read: live, and the Firebase
    // user exists. Otherwise the native Play Games / Game Center panel opens as it always did.
    public bool BoardUsable { get { return Enabled && Backend.IsSignedIn; } }

    // ---- stored state ----

    static Store LoadStore(string key)
    {
        string json = PlayerPrefs.GetString(key, "");
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var s = JsonUtility.FromJson<Store>(json);
                if (s != null && s.main != null && s.power != null) return s;
            }
            catch (Exception) { }
        }
        return new Store();
    }

    static void SaveStore(string key, Store s)
    {
        if (s.main.IsEmpty && s.power.IsEmpty) PlayerPrefs.DeleteKey(key);
        else PlayerPrefs.SetString(key, JsonUtility.ToJson(s));
    }

    // What this device still owes the server, for tests and diagnostics.
    public SharedDoc Pending(SharedTable table) { return LoadStore(PendingKey).Of(table).Clone(); }
    public SharedDoc Submitted(SharedTable table) { return LoadStore(SubmittedKey).Of(table).Clone(); }

    // The submitted record as far as this season goes: a row from an older season is replaced by the first upload of
    // this one (SharedBoardMerge), so it beats nothing and the season's first run is always offered.
    static SharedDoc ThisSeason(SharedDoc submitted)
    {
        return submitted.IsFull && submitted.EffectiveSeason < SeasonConfig.BoardSeason ? new SharedDoc() : submitted;
    }

    // The best this device knows the player's own row holds in one column: the last server document it saw or
    // the run still queued for it, whichever is higher. 0 = no row / none yet. Local only, never blocks.
    public long KnownBest(SharedTable table, SharedColumn column)
    {
        var store = ThisSeason(LoadStore(SubmittedKey).Of(table));
        var queued = LoadStore(PendingKey).Of(table);
        return Math.Max(store.Metric(column), queued.Metric(column));
    }
    public bool HasPending
    {
        get
        {
            var s = LoadStore(PendingKey);
            return !s.main.IsEmpty || !s.power.IsEmpty || RoundsDue(SharedTable.Main) || RoundsDue(SharedTable.Power);
        }
    }

    // ---- rounds ----

    static RoundsStore LoadRounds()
    {
        string json = PlayerPrefs.GetString(RoundsKey, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { var r = JsonUtility.FromJson<RoundsStore>(json); if (r != null) return r; }
            catch (Exception) { }
        }
        return new RoundsStore();
    }

    static void SaveRounds(RoundsStore r)
    {
        if (r.main <= 0 && r.power <= 0) PlayerPrefs.DeleteKey(RoundsKey);
        else PlayerPrefs.SetString(RoundsKey, JsonUtility.ToJson(r));
    }

    // Finished runs counted on this device that the server has not taken yet.
    public int UnsentRounds(SharedTable table) { return Math.Max(0, LoadRounds().Of(table)); }

    // The lifetime rounds this device knows for the table: the server's count it last saw plus what it still owes.
    public int LocalRounds(SharedTable table)
    {
        long n = (long)Math.Max(0, LoadStore(SubmittedKey).Of(table).rounds) + UnsentRounds(table);
        return (int)Math.Min(SharedBoardLimits.MaxRounds, n);
    }

    // Unsent rounds may go up on their own (a rounds-only write) only onto a known row of this season: a new row
    // needs a best, and an older season's row is replaced by the season's first best, which carries the count.
    bool RoundsDue(SharedTable table)
    {
        if (UnsentRounds(table) <= 0 || lanes[(int)table].roundsStuck) return false;
        var known = LoadStore(SubmittedKey).Of(table);
        return known.IsFull && known.EffectiveSeason >= SeasonConfig.BoardSeason;
    }

    void CountRound(SharedTable table)
    {
        var r = LoadRounds();
        r.Set(table, (int)Math.Min(SharedBoardLimits.MaxRounds, (long)Math.Max(0, r.Of(table)) + 1));
        SaveRounds(r);
        var lane = lanes[(int)table];
        lane.roundsStuck = false;
        lane.failures = 0;
        lane.nextSendAt = 0f;
        PrefsSaver.SaveNow();   // a run end: must survive the app being killed
        if (RoundsDue(table) && flushDueAt < 0f) flushDueAt = clock() + DebounceSeconds;
    }

    // ---- offering runs ----

    // Offers a finished run (LeaderboardService.SubmitRun calls this after its own gates). Returns how many
    // columns the run is now queued for. `finished`: the run ended (FLIGHT COMPLETE), so it adds 1 to its table's
    // lifetime rounds whether or not it improves a best. A mid-run offer (quit or background with a new best) is
    // not finished and counts nothing, so a run is counted once.
    public int OfferRun(LeaderboardRunStats run, bool finished = false)
    {
        if (LeaderboardService.SubmissionBlocked()) return 0;
        var table = run.PoweredUp ? SharedTable.Power : SharedTable.Main;
        RecordSeasonBest(table, SharedRun.From(run));   // kept whatever the sharing switch says (the backfill's source), and while a delete is out: it is the device's own
        if (Deleting || DeleteOwed) return 0;           // nothing is queued for a board the player asked to be taken off
        if (!Enabled) return 0;
        if (finished) CountRound(table);
        return OfferCandidate(table, SharedRun.From(run));
    }

    // The device's own best runs of the board season, per table (SeasonBestKey).
    static Store LoadSeasonBests()
    {
        var s = LoadStore(SeasonBestKey);
        if (s.main.IsFull && s.main.season != SeasonConfig.BoardSeason) s.main = new SharedDoc();
        if (s.power.IsFull && s.power.season != SeasonConfig.BoardSeason) s.power = new SharedDoc();
        return s;
    }

    static void RecordSeasonBest(SharedTable table, SharedRun run)
    {
        if (!SharedBoardLimits.ValidRun(run, table)) return;
        var store = LoadSeasonBests();
        var doc = store.Of(table);
        if (!doc.Offer(run) && doc.season == SeasonConfig.BoardSeason) return;
        doc.season = SeasonConfig.BoardSeason;
        SaveStore(SeasonBestKey, store);
    }

    // What this device finished in the board season, for tests and diagnostics.
    public SharedDoc SeasonBest(SharedTable table) { return LoadSeasonBests().Of(table).Clone(); }

    int OfferCandidate(SharedTable table, SharedRun run)
    {
        if (!SharedBoardLimits.ValidRun(run, table)) return 0;
        var pendingStore = LoadStore(PendingKey);
        var submitted = ThisSeason(LoadStore(SubmittedKey).Of(table));
        var pending = pendingStore.Of(table);
        int taken = 0;
        var filtered = run;
        foreach (var c in SharedDoc.Columns)
        {
            if (Beats(run, submitted, c) && Beats(run, pending, c)) { taken++; continue; }
            // not an improvement in this column: the run must not drag it along
            if (c == SharedColumn.Score) filtered.score = 0; else if (c == SharedColumn.Dust) filtered.dust = 0; else filtered.worlds = 0;
        }
        // The highest level rides on any write, but a run that beats only the level (a long, low-scoring run) must still be sent:
        // it then goes up with the run's own (lower) bests, which the merge never lets lower a stored best.
        bool levelBeats = run.level > 0 && run.level > submitted.level && run.level > pending.level;
        if (levelBeats) filtered.level = run.level; else filtered.level = 0;
        if (taken == 0 && levelBeats) { filtered = run; taken = 1; }
        if (taken > 0) pending.Offer(filtered);
        if (taken == 0) return 0;
        lanes[(int)table].roundsStuck = false;
        SaveStore(PendingKey, pendingStore);
        var lane = lanes[(int)table];
        lane.failures = 0;
        lane.nextSendAt = 0f;
        PrefsSaver.SaveNow();   // a run end: must survive the app being killed
        flushDueAt = clock() + DebounceSeconds;
        return taken;
    }

    // Better in this column, or a tie that adds the ship the stored details lack (as the native marks do).
    static bool Beats(SharedRun run, SharedDoc have, SharedColumn c)
    {
        long mine = run.Metric(c);
        if (mine <= 0) return false;
        long theirs = have.Metric(c);
        if (mine != theirs) return mine > theirs;
        return have.run.ship == 0 && run.ship != 0;
    }

    // ---- sending ----

    // Driven every frame by LeaderboardRunner.
    public void Tick()
    {
        TickDelete();
        if (!Enabled) return;
        if (Backend.IsSignedIn && Disconnected()) Backend.SignOut();   // SIGN OUT in Pause also leaves Firebase
        // Sign in to Firebase as soon as Play Games / Game Center is signed in, even with nothing queued: the home
        // Leaderboard button opens the shared board only for a signed-in Firebase user, so a device with nothing to
        // send must still sign in. EnsureSignedIn waits SignInRetrySeconds after a refusal.
        if (!Backend.IsSignedIn && !Disconnected()) EnsureSignedIn();
        TouchLastSeen();
        if (flushDueAt < 0f || clock() < flushDueAt) return;
        flushDueAt = -1f;
        Flush();
    }

    // The player's last login (`lastSeen`): once the Firebase user exists, and then at most every LastSeenIntervalSeconds
    // (the time and the uid it was written for are kept on the device, so a relaunch within the interval writes nothing, and
    // another account is bumped at once), the player's own row on each table gets a bump of ONLY `lastSeen` (the server
    // time): score, season, rank and `updatedAt` do not move. Nothing is written while sharing is off, the player is signed
    // out or the delete is running. A table with no row is refused by the rules and counts as done.
    // Driven by Tick (every frame): the throttle is two field reads, no prefs access. Launch, sign-in and a resume after the
    // interval all land here. A bump that never answers (offline: Firestore queues the write) is given up on after
    // SendTimeoutSeconds and tried again after LastSeenRetrySeconds.
    public bool TouchLastSeen()
    {
        if (touching)
        {
            if (clock() - touchStartedAt < SendTimeoutSeconds) return false;
            touching = false;   // the call never answered
            touchGeneration++;
            nextTouchAt = clock() + LastSeenRetrySeconds;
            return false;
        }
        if (!Enabled || deleting || parked || Disconnected() || !Backend.IsSignedIn) return false;
        if (clock() < nextTouchAt) return false;
        long now = UnixNow();
        string uid = Backend.UserId ?? "";
        if (!touchLoaded) LoadTouch();
        if (touchUid == uid && lastTouchUnix <= now && now - lastTouchUnix < LastSeenIntervalSeconds) return false;
        touching = true;
        touchStartedAt = clock();
        int generation = ++touchGeneration;
        TouchCount++;
        int pending = 2;
        bool retry = false;
        Action<SharedResult> one = result =>
        {
            if (generation != touchGeneration) return;   // a late answer of a call already given up on
            // Offline, signed out and quota are tried again soon; anything else (Ok, no row, refused) counts as done.
            if (result == SharedResult.Offline || result == SharedResult.SignedOut || result == SharedResult.Quota) retry = true;
            if (--pending > 0) return;
            touching = false;
            if (retry) { nextTouchAt = clock() + LastSeenRetrySeconds; return; }
            lastTouchUnix = UnixNow();
            touchUid = uid;
            PlayerPrefs.SetString(LastSeenKey, lastTouchUnix + "|" + uid);
            PrefsSaver.SaveNow();
        };
        Backend.Touch(SharedTable.Main, one);
        Backend.Touch(SharedTable.Power, one);
        return true;
    }

    // The device's last bump ("<unix seconds>|<uid>"), read once.
    void LoadTouch()
    {
        touchLoaded = true;
        lastTouchUnix = 0;
        touchUid = "";
        string raw = PlayerPrefs.GetString(LastSeenKey, "");
        int bar = raw.IndexOf('|');
        long v;
        if (bar > 0 && long.TryParse(raw.Substring(0, bar), out v)) { lastTouchUnix = v; touchUid = raw.Substring(bar + 1); }
    }

    // Sends what is queued, if sharing is live and the player is signed in. Safe to call any time.
    public void Flush()
    {
        if (!Enabled || parked || Deleting || DeleteOwed || Disconnected() || LeaderboardService.CloudSettling()) return;
        if (!Backend.IsSignedIn)
        {
            // Sign in to Firebase when something is queued, or once per install to put the device's bests up.
            if (HasPending || !PlayerPrefs.HasKey(BoundUidKey)) EnsureSignedIn();
            return;
        }
        BindUid();
        if (!HasPending) return;
        float soonest = -1f;
        foreach (SharedTable table in new[] { SharedTable.Main, SharedTable.Power })
        {
            var store = LoadStore(PendingKey);
            var overlay = store.Of(table);
            if (overlay.IsEmpty && !RoundsDue(table)) continue;
            var lane = lanes[(int)table];
            if (lane.inFlight)
            {
                if (clock() - lane.inFlightSince < SendTimeoutSeconds) continue;
                lane.inFlight = false;   // the call never answered
            }
            float due = Math.Max(lane.nextSendAt, lane.lastWriteAt + SharedBoardLimits.MinWriteIntervalSeconds + 0.5f);
            if (clock() < due)
            {
                if (soonest < 0f || due < soonest) soonest = due;
                continue;
            }
            lane.inFlight = true;
            lane.inFlightSince = clock();
            UploadCount++;
            var sent = overlay.Clone();
            sent.season = SeasonConfig.BoardSeason;   // every write says its board season (the rules' overwrite rule)
            sent.newRounds = UnsentRounds(table);        // added to the server's count by the merge
            sent.rounds = LocalRounds(table);            // the device's own view: a floor (never below max(local, server))
            var t = table;
            string name = SharedBoardLimits.CleanName(PlayerName(), Backend.UserId);
            Backend.Upload(t, name, sent, (result, doc) => OnUploaded(t, sent, result, doc));
        }
        if (soonest >= 0f && (flushDueAt < 0f || soonest < flushDueAt)) flushDueAt = soonest;
    }

    // Like Flush, but a table waiting out a backoff is sent now. The server's write interval still applies.
    public void FlushNow()
    {
        foreach (var lane in lanes) { lane.nextSendAt = 0f; lane.failures = 0; }
        parked = false;
        Flush();
    }

    void EnsureSignedIn()
    {
        if (signingIn || clock() < nextSignInAt || !PlatformSignedIn()) return;
        signingIn = true;
        Backend.SignIn(ok =>
        {
            signingIn = false;
            if (ok) Flush();
            else
            {
                nextSignInAt = clock() + SignInRetrySeconds;
                if (flushDueAt < 0f) flushDueAt = nextSignInAt;
            }
        });
    }

    void OnUploaded(SharedTable table, SharedDoc sent, SharedResult result, SharedDoc doc)
    {
        var lane = lanes[(int)table];
        lane.inFlight = false;
        switch (result)
        {
            case SharedResult.Ok:
            {
                lane.failures = 0;
                lane.rejected = 0;
                lane.nextSendAt = 0f;
                lane.lastWriteAt = clock();
                var submittedStore = LoadStore(SubmittedKey);
                if (doc != null && doc.IsFull) { var cur = submittedStore.Of(table); CopyInto(cur, doc); SaveStore(SubmittedKey, submittedStore); }
                // The runs the write carried leave the device's count; runs counted while it was in flight stay.
                int added = doc != null ? doc.roundsAdded : 0;
                if (added > 0)
                {
                    var rs = LoadRounds();
                    rs.Set(table, Math.Max(0, rs.Of(table) - added));
                    SaveRounds(rs);
                }
                else if (sent.newRounds > 0) lane.roundsStuck = true;
                var pendingStore = LoadStore(PendingKey);
                var pending = pendingStore.Of(table);
                var known = LoadStore(SubmittedKey).Of(table);
                if (known.IsFull && known.EffectiveSeason >= SeasonConfig.BoardSeason) pending.Prune(known);
                else if (pending.level <= sent.level)   // (a level the write did not carry keeps the record whole, see SharedDoc.Prune)
                {
                    pending.level = 0;
                    foreach (var c in SharedDoc.Columns) if (sent.Has(c) && pending.Has(c) && pending.Metric(c) <= sent.Metric(c)) pending.Clear(c);
                }
                SaveStore(PendingKey, pendingStore);
                InvalidateCache(table);
                PrefsSaver.MarkDirty();
                Debug.Log("[SharedBoard] uploaded to " + SharedBoardLimits.Collection(table) + ".");
                if ((!pending.IsEmpty || RoundsDue(table)) && flushDueAt < 0f) flushDueAt = clock() + DebounceSeconds;
                if (Uploaded != null) Uploaded(table);
                return;
            }
            case SharedResult.SignedOut:
                lane.nextSendAt = clock() + SignInRetrySeconds;
                break;
            case SharedResult.Quota:
                Debug.Log("[SharedBoard] free quota is spent; keeping the run queued.");
                lane.nextSendAt = clock() + QuotaWaitSeconds;
                break;
            case SharedResult.Denied:
                lane.rejected++;
                if (lane.rejected >= MaxRejectedSends)
                {
                    Debug.LogWarning("[SharedBoard] the server keeps refusing writes (rules or App Check); not sending again this session.");
                    parked = true;
                }
                lane.nextSendAt = clock() + LeaderboardService.BackoffSeconds(lane.failures++);
                break;
            default:
                lane.nextSendAt = clock() + LeaderboardService.BackoffSeconds(lane.failures++);
                break;
        }
        Debug.Log("[SharedBoard] upload to " + SharedBoardLimits.Collection(table) + " failed: " + result + ".");
        float due = lane.nextSendAt;
        if (!parked && (flushDueAt < 0f || due < flushDueAt)) flushDueAt = due;
    }

    static void CopyInto(SharedDoc target, SharedDoc source)
    {
        target.name = source.name;
        target.updatedAtMs = source.updatedAtMs;
        target.lastSeenMs = source.lastSeenMs;
        target.platform = source.platform;
        target.score = source.score; target.dust = source.dust; target.worlds = source.worlds; target.level = source.level;
        target.run = source.run;
        target.season = source.season;
        target.rounds = source.rounds;
        target.hasRounds = source.hasRounds;
        target.newRounds = 0;
        target.legacy = false;
    }

    // The submitted records belong to one Firebase uid. A different uid forgets them and queues this device's
    // bests again. Waits while the session is blocked (developer mode, tutorial).
    void BindUid()
    {
        string id = Backend.UserId;
        if (string.IsNullOrEmpty(id) || PlayerPrefs.GetString(BoundUidKey, "") == id) return;
        if (LeaderboardService.SubmissionBlocked()) return;
        // Another account signed in on this device: the runs counted for the last one are not this one's.
        string last = PlayerPrefs.GetString(BoundUidKey, "");
        if (!string.IsNullOrEmpty(last))
        {
            PlayerPrefs.DeleteKey(RoundsKey);
            // ... and neither are the device's season bests or what is still queued: the bests are put away under the last uid
            // and this uid's own come back (none on a first visit), so QueueDeviceBests below never uploads one player's runs
            // as another's, and switching back loses nothing.
            PlayerPrefs.SetString(SeasonBestKey + "." + last, PlayerPrefs.GetString(SeasonBestKey, ""));
            string own = PlayerPrefs.GetString(SeasonBestKey + "." + id, "");
            if (own.Length > 0) PlayerPrefs.SetString(SeasonBestKey, own); else PlayerPrefs.DeleteKey(SeasonBestKey);
            PlayerPrefs.DeleteKey(PendingKey);
            // ... nor is the sharing switch: each account on a shared device finds its own setting again.
            PlayerPrefs.SetInt(SharedDeviceKey, 1);
            PlayerPrefs.SetInt(SharingKey + "." + last, SharingOn ? 1 : 0);
            if (PlayerPrefs.HasKey(SharingKey + "." + id)) SharingOn = PlayerPrefs.GetInt(SharingKey + "." + id) == 1;
        }
        foreach (var lane in lanes) lane.roundsStuck = false;
        SaveStore(SubmittedKey, new Store());
        PlayerPrefs.SetString(BoundUidKey, id);
        PrefsSaver.SaveNow();
        if (!DeleteOwedFor(id)) QueueDeviceBests();
    }

    // ---- sync now ----

    // Queues this device's bests of the board season for the shared board and sends them. Returns how many columns were
    // queued. Nothing happens while sharing is off or the session is blocked.
    public int SyncNow()
    {
        if (!Enabled || Deleting || DeleteOwed || LeaderboardService.SubmissionBlocked()) return 0;
        int n = QueueDeviceBests();
        FlushNow();
        return n;
    }

    // The board season's own runs only (SeasonBestKey: every run this device finished in it, shared or not). Until
    // Season 3 this read the native marks and the saved best; those keep their bests across seasons (the native boards
    // are not reset), so they would put a Season 2 score on the Season 3 board.
    int QueueDeviceBests()
    {
        int n = 0;
        var bests = LoadSeasonBests();
        foreach (var table in new[] { SharedTable.Main, SharedTable.Power })
        {
            var doc = bests.Of(table);
            if (doc.IsEmpty) continue;
            var run = doc.run;
            run.score = doc.score; run.dust = doc.dust; run.worlds = doc.worlds; run.level = doc.level;
            n += OfferCandidate(table, run);
        }
        return n;
    }

    // ---- reading ----

    public sealed class Loaded
    {
        public LeaderboardPage page;
        public bool fromCache;     // the page is the cached one (fresh, or served because the load failed)
        public long ageSeconds;    // how old the cached page is
    }

    [Serializable]
    sealed class CachedPage
    {
        public long savedAt;
        public long fetchedAt;
        public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
        public bool hasPlayer;
        public LeaderboardEntry player;
    }

    readonly Dictionary<string, CachedPage> memory = new Dictionary<string, CachedPage>();

    // The live season keeps the key it always had; the archive adds "_a<season>" (not "_s<season>": those are the retired
    // filter's keys, which Install forgets).
    public static string CacheKey(SharedTable t, SharedColumn c)
    {
        return CachePrefix + (int)t + "_" + (int)c;
    }

    public static string CacheKey(SharedTable t, SharedColumn c, int season)
    {
        return CacheKey(t, c) + (SeasonConfig.IsArchive(season) ? "_a" + season : "");
    }

    CachedPage ReadCache(SharedTable t, SharedColumn c, int season)
    {
        string key = CacheKey(t, c, season);
        CachedPage cp;
        if (memory.TryGetValue(key, out cp)) return cp;
        string json = PlayerPrefs.GetString(key, "");
        if (string.IsNullOrEmpty(json)) return null;
        try { cp = JsonUtility.FromJson<CachedPage>(json); }
        catch (Exception) { return null; }
        if (cp != null) memory[key] = cp;
        return cp;
    }

    void WriteCache(SharedTable t, SharedColumn c, int season, LeaderboardPage page)
    {
        var cp = new CachedPage { savedAt = UnixNow(), fetchedAt = UnixNow(), hasPlayer = page.hasPlayer, player = page.player };
        cp.entries.AddRange(page.entries);
        memory[CacheKey(t, c, season)] = cp;
        DropMore(t, c, season);   // a fresh first page: the pages behind it are stale
        PlayerPrefs.SetString(CacheKey(t, c, season), JsonUtility.ToJson(cp));
    }

    // Later pages (cursor queries) are kept in memory only, per first-row-after cursor, for CacheSeconds.
    sealed class MorePage { public long fetchedAt; public List<LeaderboardEntry> entries; }
    readonly Dictionary<string, MorePage> moreMemory = new Dictionary<string, MorePage>();

    static string MoreKey(SharedTable t, SharedColumn c, int season, string uid, int count) { return (int)t + "_" + (int)c + "_" + season + "_" + uid + "_" + count; }

    void DropMore(SharedTable t, SharedColumn c, int season)
    {
        string prefix = (int)t + "_" + (int)c + "_" + season + "_";
        var stale = new List<string>();
        foreach (var k in moreMemory.Keys) if (k.StartsWith(prefix, StringComparison.Ordinal)) stale.Add(k);
        foreach (var k in stale) moreMemory.Remove(k);
    }

    // Every sort and every season of the table (DELETE MY DATA removes the archive row too).
    void InvalidateCache(SharedTable t)
    {
        foreach (int season in SeasonConfig.BoardSeasons)
            foreach (var c in SharedDoc.Columns)
            {
                DropMore(t, c, season);
                memory.Remove(CacheKey(t, c, season));
                PlayerPrefs.DeleteKey(CacheKey(t, c, season));
            }
    }

    static LeaderboardPage ToPage(CachedPage cp)
    {
        var page = new LeaderboardPage { status = LeaderboardStatus.Ok, hasPlayer = cp.hasPlayer, player = cp.player };
        page.entries.AddRange(cp.entries);
        return page;
    }

    // Loads one table's board sorted by one column. Reads cost 0 within CacheSeconds. `force` (a retry button)
    // bypasses the cache but not MinRefreshSeconds. A failed read serves the last cached page, with its age.
    // The live board season (SeasonConfig.BoardSeason): only the rows written in it.
    public void LoadBoard(SharedTable table, SharedColumn column, bool force, Action<Loaded> done)
    {
        LoadBoard(table, column, SeasonConfig.BoardSeason, force, done);
    }

    // One season's board: SeasonConfig.BoardSeason (live) or SeasonConfig.ArchiveSeason (the frozen Season 2 archive).
    // Each season has its own cached page.
    public void LoadBoard(SharedTable table, SharedColumn column, int season, bool force, Action<Loaded> done)
    {
        if (!Enabled) { done(new Loaded { page = LeaderboardPage.Failed(LeaderboardStatus.Unavailable) }); return; }
        if (!Backend.IsSignedIn)
        {
            done(new Loaded { page = LeaderboardPage.Failed(LeaderboardStatus.NotSignedIn) });
            if (PlatformSignedIn() && !Disconnected()) EnsureSignedIn();
            return;
        }
        long now = UnixNow();
        var cached = ReadCache(table, column, season);
        if (cached != null)
        {
            long age = Math.Max(0, now - cached.fetchedAt);
            bool fresh = age < CacheSeconds;
            if ((!force && fresh) || (force && age < MinRefreshSeconds))
            {
                done(new Loaded { page = ToPage(cached), fromCache = true, ageSeconds = age });
                return;
            }
        }
        Backend.LoadTop(table, column, season, PanelRows, page =>
        {
            if (page != null && page.Ok)
            {
                WriteCache(table, column, season, page);
                done(new Loaded { page = page });
                return;
            }
            if (cached != null)
            {
                done(new Loaded { page = ToPage(cached), fromCache = true, ageSeconds = Math.Max(0, UnixNow() - cached.fetchedAt) });
                return;
            }
            done(new Loaded { page = page ?? LeaderboardPage.Failed(LeaderboardStatus.Error) });
        });
    }

    // The board is paged: 10 rows first (LoadBoard), then PageRows per cursor query, up to MaxRows in all.
    public const int PageRows = SharedBoardLimits.MaxListLimit;
    public const int MaxRows = 100;

    // The next page of one board, after the last row the panel holds (`after`), ranked from `startRank`. Reads cost
    // 0 within CacheSeconds of the same page. Never asks for more than PageRows, nor past MaxRows.
    public void LoadMore(SharedTable table, SharedColumn column, SharedCursor after, int startRank, Action<Loaded> done)
    {
        LoadMore(table, column, SeasonConfig.BoardSeason, after, startRank, done);
    }

    public void LoadMore(SharedTable table, SharedColumn column, int season, SharedCursor after, int startRank, Action<Loaded> done)
    {
        if (!Enabled) { done(new Loaded { page = LeaderboardPage.Failed(LeaderboardStatus.Unavailable) }); return; }
        if (!Backend.IsSignedIn) { done(new Loaded { page = LeaderboardPage.Failed(LeaderboardStatus.NotSignedIn) }); return; }
        int count = Math.Min(PageRows, MaxRows - (startRank - 1));
        if (count <= 0) { done(new Loaded { page = new LeaderboardPage { status = LeaderboardStatus.Ok } }); return; }
        string key = MoreKey(table, column, season, after.uid, count);
        MorePage hit;
        long now = UnixNow();
        if (moreMemory.TryGetValue(key, out hit) && now - hit.fetchedAt < CacheSeconds)
        {
            var cached = new LeaderboardPage { status = LeaderboardStatus.Ok };
            cached.entries.AddRange(hit.entries);
            done(new Loaded { page = cached, fromCache = true, ageSeconds = Math.Max(0, now - hit.fetchedAt) });
            return;
        }
        Backend.LoadAfter(table, column, season, after, startRank, count, page =>
        {
            if (page != null && page.Ok)
            {
                moreMemory[key] = new MorePage { fetchedAt = UnixNow(), entries = new List<LeaderboardEntry>(page.entries) };
                done(new Loaded { page = page });
                return;
            }
            done(new Loaded { page = page ?? LeaderboardPage.Failed(LeaderboardStatus.Error) });
        });
    }

    // ---- delete ----

    public sealed class DeleteReport
    {
        public bool docsDeleted;   // false: nothing was removed, nothing changed
        public bool authDeleted;   // false: the Firebase user was signed out instead
        public bool pending;       // not deleted YET (no answer, or refused): it stays owed, nothing is uploaded, and it is tried again
    }

    // DELETE MY DATA is OWED from the moment it is asked until the server has confirmed it (saved: it survives a restart).
    // While it is owed nothing is uploaded or queued. A call that does not answer (offline: Firestore acknowledges a delete only
    // from the server) is given DeleteTimeoutSeconds, then the panel is told and the session goes on recording its own bests;
    // the delete is tried again every DeleteRetrySeconds, and an acknowledgement that arrives late settles it too.
    // It is owed to an ACCOUNT: it runs only while that account is signed in, and another one on the same device is left alone.
    public const string DeleteOwedKey = "sharedlb_delete_uids";          // the uids that asked, ';' between
    public const string LegacyDeleteOwedKey = "sharedlb_delete_owed";    // a flag without an account: nobody can be shown to have asked, so it is dropped
    public const string SharedDeviceKey = "sharedlb_shared_device";      // a second account has been bound on this device
    public const float DeleteTimeoutSeconds = 20f, DeleteRetrySeconds = 60f;
    static List<string> OwedUids() { return new List<string>(PlayerPrefs.GetString(DeleteOwedKey, "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)); }
    public static bool DeleteOwedFor(string uid) { return !string.IsNullOrEmpty(uid) && PlayerPrefs.HasKey(DeleteOwedKey) && OwedUids().Contains(uid); }
    static void SetDeleteOwed(string uid, bool owed)
    {
        var uids = OwedUids();
        uids.Remove(uid);
        if (owed) uids.Add(uid);
        if (uids.Count == 0) PlayerPrefs.DeleteKey(DeleteOwedKey); else PlayerPrefs.SetString(DeleteOwedKey, string.Join(";", uids.ToArray()));
    }
    // The account signed in now, or (signed out) the one this device's records belong to.
    string CurrentUid { get { return Backend.IsSignedIn ? Backend.UserId : PlayerPrefs.GetString(BoundUidKey, ""); } }
    public bool DeleteOwed { get { return DeleteOwedFor(CurrentUid); } }
    bool Deleting { get { return deleting && CurrentUid == deletingUid; } }
    string deletingUid;
    float deleteStartedAt, nextDeleteTryAt;
    int deleteCall;
    Action<DeleteReport> deleteDone;

    void StartDelete(string uid)
    {
        deleting = true;
        deletingUid = uid;
        deleteStartedAt = clock();
        int call = ++deleteCall;
        Backend.DeleteMine((docs, auth) =>
        {
            if (docs) FinishDelete(uid, auth);
            else if (call != deleteCall) return;   // an older call's refusal: the newer one decides
            if (call == deleteCall) { deleting = false; nextDeleteTryAt = clock() + DeleteRetrySeconds; }
            AnswerDelete(new DeleteReport { docsDeleted = docs, authDeleted = docs && auth, pending = !docs });
        });
    }

    void AnswerDelete(DeleteReport report)
    {
        var done = deleteDone;
        deleteDone = null;
        if (done != null) done(report);
    }

    void FinishDelete(string uid, bool auth)
    {
        SetDeleteOwed(uid, false);
        string bound = PlayerPrefs.GetString(BoundUidKey, "");
        // another account has the device by now: its records and its settings are not this delete's
        if (bound.Length > 0 && bound != uid) { PrefsSaver.SaveNow(); return; }
        PlayerPrefs.DeleteKey(PendingKey);
        PlayerPrefs.DeleteKey(SubmittedKey);
        PlayerPrefs.DeleteKey(RoundsKey);
        // (on a shared device the binding stays, so the next account gets its own bests back and not the ones left here)
        if (!PlayerPrefs.HasKey(SharedDeviceKey)) PlayerPrefs.DeleteKey(BoundUidKey);
        PlayerPrefs.DeleteKey(LastSeenKey);
        touchLoaded = true; lastTouchUnix = 0; touchUid = "";
        InvalidateCache(SharedTable.Main);
        InvalidateCache(SharedTable.Power);
        SharingOn = false;
        if (!auth && Backend.UserId == uid) Backend.SignOut();
        PrefsSaver.SaveNow();
    }

    // Every Tick: a delete that never answered is let go of, and an owed one is tried again.
    void TickDelete()
    {
        if (deleting && clock() - deleteStartedAt > DeleteTimeoutSeconds)
        {
            deleting = false;
            nextDeleteTryAt = clock() + DeleteRetrySeconds;
            AnswerDelete(new DeleteReport { pending = true });
        }
        if (PlayerPrefs.HasKey(LegacyDeleteOwedKey)) PlayerPrefs.DeleteKey(LegacyDeleteOwedKey);
        if (deleting || !PlayerPrefs.HasKey(DeleteOwedKey) || clock() < nextDeleteTryAt || !Backend.IsAvailable) return;
        if (!Backend.IsSignedIn)
        {
            nextDeleteTryAt = clock() + DeleteRetrySeconds;
            if (!Disconnected()) EnsureSignedIn();
            return;
        }
        string uid = Backend.UserId;
        if (!DeleteOwedFor(uid)) { nextDeleteTryAt = clock() + 1f; return; }   // (owed to someone else: look again in a moment)
        BindUid();   // the device's records are this account's before any of them are cleared
        string bound = PlayerPrefs.GetString(BoundUidKey, "");
        if (bound.Length > 0 && bound != uid) return;
        StartDelete(uid);
    }

    // Removes the player's documents in both tables (live and the Season 2 archive) and the Firebase user, forgets every local shared record
    // and turns sharing off (uploads stay off until the player turns it on again).
    public void DeleteMyScores(Action<DeleteReport> done)
    {
        if (!Backend.IsAvailable || !Backend.IsSignedIn) { done(new DeleteReport()); return; }
        BindUid();
        string uid = Backend.UserId;
        SetDeleteOwed(uid, true);
        PrefsSaver.SaveNow();
        deleteDone = done;
        StartDelete(uid);
    }
}

// "Sync now": sends the device's bests to the native boards and the shared board.
public static class LeaderboardSync
{
    public struct Report { public int native, shared; }

    public static Report Now()
    {
        var r = new Report();
        r.shared = SharedLeaderboardService.Instance.SyncNow();   // reads the native marks before the native resend moves them
        r.native = LeaderboardService.Instance.SyncNow();
        return r;
    }
}
