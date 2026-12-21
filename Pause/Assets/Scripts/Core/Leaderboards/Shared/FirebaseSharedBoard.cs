#if PAUSE_FIREBASE
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Firestore;
using UnityEngine;
#if UNITY_ANDROID
using GooglePlayGames;
#endif

// The Firebase half of the shared leaderboard: Auth (Play Games on Android, Game Center on iOS), Firestore and
// App Check, behind ISharedBoardBackend. docs/shared-leaderboard.md has the decisions.
//
// Compiled only when PAUSE_FIREBASE is defined, which the SDK-import PR does together with the Firebase Unity
// SDK 13.17.x (Auth, Firestore, AppCheck), its config files and the EDM bump. THIS FILE HAS NOT BEEN COMPILED
// YET (CI has no SDK): it is written against the documented Unity API and the import PR is its first build.
// Android compiled and built in the import PR; iOS (AppAttestProviderFactory, GameCenterAuthProvider.GetCredentialAsync)
// is checked against the SDK's iOS assembly only and still needs an Xcode build.
public sealed class FirebaseSharedBoard : ISharedBoardBackend
{
    FirebaseAuth auth;
    FirebaseFirestore db;
    bool ready, failed;

    public FirebaseSharedBoard() { Init(); }

    // FirebaseCore starts Firebase once (App Check's provider first) for this board and the forced-update check.
    void Init()
    {
        try
        {
            FirebaseCore.WhenReady(ok =>
            {
                if (!ok) { failed = true; return; }
                try
                {
                    var app = FirebaseApp.DefaultInstance;   // throws without the config file
                    auth = FirebaseAuth.GetAuth(app);
                    db = FirebaseFirestore.GetInstance(app);
                    ready = true;
                }
                catch (Exception e) { failed = true; Debug.Log("[SharedBoard] Firebase unavailable: " + e.Message); }
            });
        }
        catch (Exception e) { failed = true; Debug.Log("[SharedBoard] Firebase unavailable: " + e.Message); }
    }

    public string BackendName { get { return "Firebase"; } }
    public string Platform { get { return Application.platform == RuntimePlatform.IPhonePlayer ? SharedBoardLimits.Ios : SharedBoardLimits.Android; } }
    public bool IsAvailable { get { return ready && !failed; } }
    public bool IsSignedIn { get { return IsAvailable && auth.CurrentUser != null; } }
    public string UserId { get { return IsSignedIn ? auth.CurrentUser.UserId : null; } }

    public void SignIn(Action<bool> done)
    {
        if (!IsAvailable) { done(false); return; }
        if (auth.CurrentUser != null) { done(true); return; }
        try
        {
#if UNITY_ANDROID
            // v2 plugin: needs the OAuth web client id in PlayGamesSettings (mWebClientId). The code is single-use.
            PlayGamesPlatform.Instance.RequestServerSideAccess(false, code =>
            {
                if (string.IsNullOrEmpty(code)) { Debug.Log("[SharedBoard] Play Games gave no server auth code; not signed in to Firebase."); done(false); return; }
                Finish(auth.SignInWithCredentialAsync(PlayGamesAuthProvider.GetCredential(code)), done);
            });
#elif UNITY_IOS
            GameCenterAuthProvider.GetCredentialAsync().ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted || t.IsCanceled) { done(false); return; }
                Finish(auth.SignInWithCredentialAsync(t.Result), done);
            });
#else
            done(false);
#endif
        }
        catch (Exception e) { Debug.Log("[SharedBoard] sign-in failed: " + e.Message); done(false); }
    }

    static void Finish(Task<FirebaseUser> task, Action<bool> done)
    {
        task.ContinueWithOnMainThread(t =>
        {
            if (t.IsFaulted || t.IsCanceled) Debug.Log("[SharedBoard] Firebase sign-in refused: " + (t.Exception != null ? t.Exception.Message : "canceled"));
            else Debug.Log("[SharedBoard] Firebase signed in.");
            done(!t.IsFaulted && !t.IsCanceled);
        });
    }

    public void SignOut()
    {
        try { if (IsAvailable) auth.SignOut(); } catch (Exception) { }
    }

    // ---- mapping ----

    static Dictionary<string, object> RunToDict(SharedRun r)
    {
        return new Dictionary<string, object>
        {
            { "ship", (long)r.ship }, { "hearts", (long)r.hearts }, { "endHearts", (long)r.endHearts },
            { "pauses", (long)r.pauses }, { "skin", (long)r.skin }, { "powerUps", (long)r.powerUps },
        };
    }

    static Dictionary<string, object> DocToDict(SharedDoc d)
    {
        var dict = new Dictionary<string, object>
        {
            { "name", d.name },
            { "platform", d.platform },
            { "updatedAt", FieldValue.ServerTimestamp },
            { "score", d.score }, { "dust", d.dust }, { "worlds", (long)d.worlds },
            { "run", RunToDict(d.run) },
        };
        // The season that writes the row (the rules let a higher season replace a lower one, never the reverse).
        if (d.season > 0) dict["season"] = (long)d.season;
        // Lifetime rounds played on this table: always sent, so the rules' never-lower check sees it (an older build
        // that omits it can not update a row that holds a count).
        dict["rounds"] = (long)Math.Max(0, d.rounds);
        // The highest run LEVEL (HUD LV): sent only when known, so a row that never had one stays without the field (the rules read
        // absent as 0, and never let the level go down inside a season).
        if (d.level > 0) dict["level"] = (long)d.level;
        return dict;
    }

    static long L(Dictionary<string, object> d, string key)
    {
        object v;
        return d.TryGetValue(key, out v) && v != null ? Convert.ToInt64(v) : 0;
    }

    static bool Has(Dictionary<string, object> d, string key) { object v; return d.TryGetValue(key, out v) && v != null; }

    // Details from a `run` map; a missing field stays unknown.
    static SharedRun DetailsFromDict(Dictionary<string, object> d)
    {
        var run = SharedRun.Blank();
        if (d == null) return run;
        run.ship = (int)L(d, "ship"); run.hearts = (int)L(d, "hearts"); run.skin = (int)L(d, "skin"); run.powerUps = (int)L(d, "powerUps");
        if (Has(d, "endHearts")) run.endHearts = (int)L(d, "endHearts");
        if (Has(d, "pauses")) run.pauses = (int)L(d, "pauses");
        return run;
    }

    static SharedDoc DocFromSnapshot(DocumentSnapshot snap)
    {
        if (snap == null || !snap.Exists) return null;
        var d = snap.ToDictionary();
        var doc = new SharedDoc();
        object name, ts;
        object plat;
        doc.platform = d.TryGetValue("platform", out plat) && plat != null ? plat.ToString() : "";
        doc.name = d.TryGetValue("name", out name) && name != null ? name.ToString() : "";
        doc.season = Has(d, "season") ? (int)L(d, "season") : 0;   // absent: a row from before Season 2 (Season 1)
        doc.hasRounds = Has(d, "rounds");                              // absent: a row from before the field (0)
        doc.rounds = doc.hasRounds ? (int)Math.Max(0, Math.Min(SharedBoardLimits.MaxRounds, L(d, "rounds"))) : 0;
        doc.level = (int)Math.Max(0, Math.Min(SharedBoardLimits.MaxLevel, L(d, "level")));   // absent: a row from before the field (unknown)
        if (d.TryGetValue("updatedAt", out ts) && ts is Timestamp) doc.updatedAtMs = new DateTimeOffset(((Timestamp)ts).ToDateTime()).ToUnixTimeMilliseconds();
        if (d.TryGetValue("lastSeen", out ts) && ts is Timestamp) doc.lastSeenMs = new DateTimeOffset(((Timestamp)ts).ToDateTime()).ToUnixTimeMilliseconds();
        object o;
        if (d.ContainsKey("byScore") || d.ContainsKey("byDust") || d.ContainsKey("byWorlds"))
        {
            // Old shape: a best run per column. Read best-effort; the next upload rewrites it in the new shape.
            doc.legacy = true;
            Dictionary<string, object> rs = d.TryGetValue("byScore", out o) ? o as Dictionary<string, object> : null;
            Dictionary<string, object> rd = d.TryGetValue("byDust", out o) ? o as Dictionary<string, object> : null;
            Dictionary<string, object> rw = d.TryGetValue("byWorlds", out o) ? o as Dictionary<string, object> : null;
            if (rs != null) doc.score = L(rs, "score");
            if (rd != null) doc.dust = L(rd, "dust");
            if (rw != null) doc.worlds = (int)L(rw, "worlds");
            // Details: the first old run that knows its ship (score run, then dust run, then worlds run).
            var src = rs != null && L(rs, "ship") != 0 ? rs : rd != null && L(rd, "ship") != 0 ? rd : rw != null && L(rw, "ship") != 0 ? rw : rs;
            doc.run = DetailsFromDict(src);
        }
        else
        {
            doc.score = L(d, "score"); doc.dust = L(d, "dust"); doc.worlds = (int)L(d, "worlds");
            doc.run = DetailsFromDict(d.TryGetValue("run", out o) ? o as Dictionary<string, object> : null);
        }
        return doc.IsFull ? doc : null;
    }

    // ---- upload ----

    public void Upload(SharedTable table, string name, SharedDoc overlay, Action<SharedResult, SharedDoc> done)
    {
        if (!IsAvailable) { done(SharedResult.Error, null); return; }
        if (!IsSignedIn) { done(SharedResult.SignedOut, null); return; }
        try
        {
            var reference = db.Collection(SharedBoardLimits.Collection(table)).Document(UserId);
            db.RunTransactionAsync<SharedDoc>(tx => tx.GetSnapshotAsync(reference).ContinueWith(t =>
            {
                SharedDoc server = DocFromSnapshot(t.Result);
                bool changed;
                var merged = SharedBoardMerge.Apply(server, overlay, name, out changed, Platform);
                if (changed) tx.Set(reference, DocToDict(merged));
                return merged;
            })).ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted || t.IsCanceled) done(Classify(t.Exception), null);
                else done(SharedResult.Ok, t.Result);
            });
        }
        catch (Exception e) { done(Classify(e), null); }
    }

    // The login bump: an update of ONLY `lastSeen` (the server time). A player with no document on the table is refused by the
    // rules (an update needs an existing row: Denied, which the service counts as done); the rules refuse anything else
    // too, so score, season and rank can not move through this path.
    public void Touch(SharedTable table, Action<SharedResult> done)
    {
        if (!IsAvailable) { done(SharedResult.Error); return; }
        if (!IsSignedIn) { done(SharedResult.SignedOut); return; }
        try
        {
            var reference = db.Collection(SharedBoardLimits.Collection(table)).Document(UserId);
            reference.UpdateAsync(new Dictionary<string, object> { { "lastSeen", FieldValue.ServerTimestamp } }).ContinueWithOnMainThread(t =>
            {
                if (!t.IsFaulted && !t.IsCanceled) { done(SharedResult.Ok); return; }
                Exception inner = t.Exception;
                while (inner is AggregateException && ((AggregateException)inner).InnerException != null) inner = ((AggregateException)inner).InnerException;
                var fe = inner as FirestoreException;
                done(fe != null && fe.ErrorCode == FirestoreError.NotFound ? SharedResult.Ok : Classify(t.Exception));
            });
        }
        catch (Exception e) { done(Classify(e)); }
    }

    static SharedResult Classify(Exception e)
    {
        while (e is AggregateException && ((AggregateException)e).InnerException != null) e = ((AggregateException)e).InnerException;
        var fe = e as FirestoreException;
        if (fe == null) return SharedResult.Error;
        switch (fe.ErrorCode)
        {
            case FirestoreError.PermissionDenied:
            case FirestoreError.Unauthenticated: return SharedResult.Denied;
            case FirestoreError.ResourceExhausted: return SharedResult.Quota;
            case FirestoreError.Unavailable:
            case FirestoreError.DeadlineExceeded: return SharedResult.Offline;
            default: return SharedResult.Error;
        }
    }

    // ---- read ----

    // One season's view (SeasonConfig.BoardSeason / ArchiveSeason). The live view is `main` / `power`: every player's latest
    // row, THIS season's rows first and then every older row (a player who has not played the live season yet keeps their
    // older row, badged by the panel, below all of them); ranks run on across the two groups. The archive season is its own
    // frozen collection (`s2_main` / `s2_power`), one group. Season 1 rows carry no `season` field, so no query can
    // order by season; the two groups are two queries instead, with no new index:
    //   group 0  where season == BoardSeason, ordered by the tab        (the existing season + number indexes)
    //   group 1  everything, ordered by the tab, skipping group 0 rows (a few extra reads: one per live-season row, once)
    Query Ordered(SharedTable table, SharedColumn column, int season, bool withId, bool thisSeasonOnly)
    {
        string field = SharedBoardLimits.Field(column);
        Query q = db.Collection(SharedBoardLimits.Collection(table, season));
        if (thisSeasonOnly) q = q.WhereEqualTo("season", (long)SeasonConfig.BoardSeason);
        // Every player is in every tab: no other filter, only the order. Ties on dust / worlds fall back to the score,
        // which needs the composite indexes in firebase/firestore.indexes.json.
        q = q.OrderByDescending(field);
        if (column != SharedColumn.Score) q = q.OrderByDescending("score");
        if (withId) q = q.OrderByDescending(FieldPath.DocumentId);
        return q;
    }

    // Reads `count` rows in sort order after `after` (none: from the top). `page.entries` is ranked from `rank`.
    // The live view starts in the group the cursor's row is in and carries on into the next one.
    void Collect(SharedTable table, SharedColumn column, int season, SharedCursor? after, int count, int rank,
                 LeaderboardPage page, string uid, Action<LeaderboardPage> done)
    {
        bool live = !SeasonConfig.IsArchive(season);
        bool thisSeason = live && (!after.HasValue || SharedBoardLimits.RankGroup(after.Value.season, season) == 0);
        CollectGroup(table, column, season, thisSeason, live, after, count, rank, page, uid, done);
    }

    void CollectGroup(SharedTable table, SharedColumn column, int season, bool thisSeason, bool live, SharedCursor? after,
                      int count, int rank, LeaderboardPage page, string uid, Action<LeaderboardPage> done)
    {
        int batch = Math.Min(SharedBoardLimits.MaxListLimit, Math.Max(1, count - page.entries.Count));
        Query q = Ordered(table, column, season, after.HasValue, thisSeason);
        if (after.HasValue)
        {
            var c = after.Value;
            q = column == SharedColumn.Score ? q.StartAfter(c.primary, c.uid) : q.StartAfter(c.primary, c.score, c.uid);
        }
        q = q.Limit(batch);
        q.GetSnapshotAsync().ContinueWithOnMainThread(t =>
        {
            if (t.IsFaulted || t.IsCanceled) { done(LeaderboardPage.Failed(Status(Classify(t.Exception)))); return; }
            SharedCursor? last = null;
            int read = 0;
            foreach (var snap in t.Result.Documents)
            {
                read++;
                var doc = DocFromSnapshot(snap);
                var raw = snap.ToDictionary();
                last = new SharedCursor { uid = snap.Id, primary = L(raw, SharedBoardLimits.Field(column)), score = L(raw, "score"), season = doc != null ? doc.EffectiveSeason : 0 };
                if (doc == null || page.entries.Count >= count) continue;
                // The second group skips the live season's rows (the first group already listed them).
                if (live && !thisSeason && SharedBoardLimits.RankGroup(doc.EffectiveSeason, season) == 0) continue;
                page.entries.Add(SharedBoardRows.ToEntry(rank++, snap.Id, doc, column, snap.Id == uid));
            }
            if (page.entries.Count >= count) { done(page); return; }
            bool exhausted = read < batch;
            if (!exhausted && last.HasValue)
            {
                var next = last.Value;
                next.season = thisSeason ? SeasonConfig.BoardSeason : 0;   // the group the query is reading
                CollectGroup(table, column, season, thisSeason, live, next, count, rank, page, uid, done);
            }
            else if (live && thisSeason) CollectGroup(table, column, season, false, live, null, count, rank, page, uid, done);
            else done(page);
        });
    }

    public void LoadTop(SharedTable table, SharedColumn column, int season, int count, Action<LeaderboardPage> done)
    {
        if (!IsAvailable) { done(LeaderboardPage.Failed(LeaderboardStatus.Unavailable)); return; }
        if (!IsSignedIn) { done(LeaderboardPage.Failed(LeaderboardStatus.NotSignedIn)); return; }
        try
        {
            string uid = UserId;
            string collection = SharedBoardLimits.Collection(table, season);
            Collect(table, column, season, null, count, 1, new LeaderboardPage { status = LeaderboardStatus.Ok }, uid, page =>
            {
                if (!page.Ok) { done(page); return; }
                foreach (var e in page.entries) if (e.isLocalPlayer) { page.player = e; page.hasPlayer = true; }
                if (page.hasPlayer) { done(page); return; }
                // The own row outside the page: one read of the own document; no rank (no count query yet). The live
                // view shows an older season's row too (badged by the panel).
                db.Collection(collection).Document(uid).GetSnapshotAsync().ContinueWithOnMainThread(own =>
                {
                    var mine = own.IsFaulted || own.IsCanceled ? null : DocFromSnapshot(own.Result);
                    if (mine != null && SharedBoardLimits.InView(mine, season)) { page.player = SharedBoardRows.ToEntry(0, uid, mine, column, true); page.hasPlayer = true; }
                    done(page);
                });
            });
        }
        catch (Exception) { done(LeaderboardPage.Failed(LeaderboardStatus.Error)); }
    }

    // The next page: cursor queries (orderBy the tab's number, score, document id; startAfter the last row's values).
    // Each limit <= MaxListLimit so the rules accept it. No own-row read.
    public void LoadAfter(SharedTable table, SharedColumn column, int season, SharedCursor after, int startRank, int count, Action<LeaderboardPage> done)
    {
        if (!IsAvailable) { done(LeaderboardPage.Failed(LeaderboardStatus.Unavailable)); return; }
        if (!IsSignedIn) { done(LeaderboardPage.Failed(LeaderboardStatus.NotSignedIn)); return; }
        try
        {
            Collect(table, column, season, after, Math.Min(count, SharedBoardLimits.MaxListLimit), startRank,
                    new LeaderboardPage { status = LeaderboardStatus.Ok }, UserId, done);
        }
        catch (Exception) { done(LeaderboardPage.Failed(LeaderboardStatus.Error)); }
    }

    static LeaderboardStatus Status(SharedResult r)
    {
        return r == SharedResult.SignedOut ? LeaderboardStatus.NotSignedIn : LeaderboardStatus.Error;
    }

    // ---- delete ----

    public void DeleteMine(Action<bool, bool> done)
    {
        if (!IsSignedIn) { done(false, false); return; }
        try
        {
            string uid = UserId;
            var user = auth.CurrentUser;
            // Every season's rows (the live collections and the Season 2 archive): delete means all of it. The rules let the
            // owner delete their archive row too (firebase/firestore.rules, match /s2_main and /s2_power).
            var tasks = new List<Task>();
            foreach (string collection in SeasonConfig.AllSharedCollections)
                tasks.Add(db.Collection(collection).Document(uid).DeleteAsync());
            Task.WhenAll(tasks).ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted || t.IsCanceled) { done(false, false); return; }
                user.DeleteAsync().ContinueWithOnMainThread(d =>
                {
                    bool deleted = !d.IsFaulted && !d.IsCanceled;
                    if (!deleted) SignOut();   // a recent-login requirement can refuse it
                    done(true, deleted);
                });
            });
        }
        catch (Exception) { done(false, false); }
    }
}
#endif
