using System;
using System.Collections.Generic;

// In-memory shared board for tests and previews. It applies SharedBoardLimits (the rules' bounds, including the
// minimum write interval against a settable clock), so a client that would be refused by the real rules is
// refused here too. Everything is synchronous unless DeferLoads is set.
public sealed class FakeSharedBoard : ISharedBoardBackend
{
    public bool Available = true;
    public bool SignedIn = true;
    public bool SignInSucceeds = true;
    public string Uid = "uid-local";
    // The platform this fake plays; its sign-in provider follows unless SignInProvider is set to test a mismatch.
    public string PlatformId = SharedBoardLimits.Android;
    public string SignInProvider;
    // When set, uploads and loads fail with this result instead (offline, denied, quota ...).
    public SharedResult? Fail;
    public bool AuthDeleteSucceeds = true;
    public bool DeleteFails;
    public bool DeferLoads;
    // Touch calls are held (like a Firestore write that waits for the network) until CompleteLoads.
    public bool DeferTouch;
    // The seconds the fake server's clock shows; the rules' write interval is measured against it.
    public double Now = 1000000;

    public int TouchCalls;
    // Every accepted login bump: (table, uid) in order.
    public readonly List<SharedTable> Touches = new List<SharedTable>();
    public int SignInCalls, UploadCalls, LoadCalls, DeleteCalls, AfterCalls;
    // The limit of every cursor query the client sent (the rules refuse anything over SharedBoardLimits.MaxListLimit).
    public readonly List<int> AfterLimits = new List<int>();
    public SharedCursor LastCursor;
    public readonly List<SharedDoc> Uploads = new List<SharedDoc>();
    public readonly Dictionary<string, SharedDoc>[] Docs =
    {
        new Dictionary<string, SharedDoc>(), new Dictionary<string, SharedDoc>(),
    };

    // The frozen Season 2 archive (s2_main / s2_power): read-only to the client, seeded by tests (SeedArchive).
    public readonly Dictionary<string, SharedDoc>[] Archive =
    {
        new Dictionary<string, SharedDoc>(), new Dictionary<string, SharedDoc>(),
    };
    // The season of every LoadTop / LoadAfter the client sent.
    public readonly List<int> LoadSeasons = new List<int>();

    readonly List<Action> deferred = new List<Action>();

    public string BackendName { get { return "Fake"; } }
    public string Platform { get { return PlatformId; } }
    public bool IsAvailable { get { return Available; } }
    public bool IsSignedIn { get { return Available && SignedIn; } }
    public string UserId { get { return IsSignedIn ? Uid : null; } }

    public void SignIn(Action<bool> done)
    {
        SignInCalls++;
        if (Available && SignInSucceeds) SignedIn = true;
        if (done != null) done(IsSignedIn);
    }

    public void SignOut() { SignedIn = false; }

    // Another player's document, written directly (skips the rules, as a seed).
    public void Seed(SharedTable table, string uid, SharedDoc doc) { Docs[(int)table][uid] = doc.Clone(); }

    // A row in the Season 2 archive, as the copy script would have written it.
    public void SeedArchive(SharedTable table, string uid, SharedDoc doc) { Archive[(int)table][uid] = doc.Clone(); }

    public SharedDoc GetArchived(SharedTable table, string uid)
    {
        SharedDoc d;
        return Archive[(int)table].TryGetValue(uid, out d) ? d : null;
    }

    public SharedDoc Get(SharedTable table, string uid)
    {
        SharedDoc d;
        return Docs[(int)table].TryGetValue(uid, out d) ? d : null;
    }

    public void Upload(SharedTable table, string name, SharedDoc overlay, Action<SharedResult, SharedDoc> done)
    {
        UploadCalls++;
        if (!IsSignedIn) { done(SharedResult.SignedOut, null); return; }
        if (Fail.HasValue) { done(Fail.Value, null); return; }
        SharedDoc server = Get(table, Uid);
        bool changed;
        var merged = SharedBoardMerge.Apply(server, overlay, name, out changed, PlatformId);
        if (!changed) { done(SharedResult.Ok, merged); return; }
        double since = server == null ? double.MaxValue : Now - server.updatedAtMs / 1000.0;
        string provider = SignInProvider ?? SharedBoardLimits.ProviderFor(PlatformId);
        bool allowed = server == null ? SharedBoardLimits.AllowCreate(merged, table, provider)
                                      : SharedBoardLimits.AllowUpdate(server, merged, table, since, provider);
        if (!allowed) { done(SharedResult.Denied, null); return; }
        merged.updatedAtMs = (long)(Now * 1000.0);
        merged.lastSeenMs = 0;   // a full write replaces the document and sends no lastSeen: the row shows updatedAt (= now) until the next bump
        Docs[(int)table][Uid] = merged;
        Uploads.Add(merged.Clone());
        done(SharedResult.Ok, merged.Clone());
    }

    // The login bump: only lastSeen changes (the rules' lastSeenBump); a missing row is refused (nothing to update).
    public void Touch(SharedTable table, Action<SharedResult> done)
    {
        TouchCalls++;
        if (DeferTouch) { deferred.Add(() => TouchNow(table, done)); return; }
        TouchNow(table, done);
    }

    void TouchNow(SharedTable table, Action<SharedResult> done)
    {
        if (!IsSignedIn) { done(SharedResult.SignedOut); return; }
        if (Fail.HasValue) { done(Fail.Value); return; }
        SharedDoc server = Get(table, Uid);
        if (server == null) { done(SharedResult.Denied); return; }   // the rules: an update of a missing document is refused
        double last = (server.lastSeenMs > 0 ? server.lastSeenMs : server.updatedAtMs) / 1000.0;   // the rules: lastSeen, else updatedAt
        if (!SharedBoardLimits.AllowTouch(server, Now - last)) { done(SharedResult.Denied); return; }
        server.lastSeenMs = (long)(Now * 1000.0);
        Touches.Add(table);
        done(SharedResult.Ok);
    }

    public void LoadTop(SharedTable table, SharedColumn column, int season, int count, Action<LeaderboardPage> done)
    {
        LoadCalls++;
        LoadSeasons.Add(season);
        Action run = () => done(Build(table, column, season, count));
        if (DeferLoads) deferred.Add(run); else run();
    }

    public void LoadAfter(SharedTable table, SharedColumn column, int season, SharedCursor after, int startRank, int count, Action<LeaderboardPage> done)
    {
        AfterCalls++;
        LoadSeasons.Add(season);
        AfterLimits.Add(count);
        LastCursor = after;
        Action run = () =>
        {
            if (!IsSignedIn) { done(LeaderboardPage.Failed(LeaderboardStatus.NotSignedIn)); return; }
            if (Fail.HasValue || !SharedBoardLimits.AllowList(count)) { done(LeaderboardPage.Failed(LeaderboardStatus.Error)); return; }
            var rows = Sorted(table, column, season);
            var page = new LeaderboardPage { status = LeaderboardStatus.Ok };
            int rank = startRank;
            foreach (var p in rows)
            {
                if (page.entries.Count >= count) break;
                if (Compare(p, after, column, season) <= 0) continue;   // only rows strictly after the cursor
                page.entries.Add(SharedBoardRows.ToEntry(rank++, p.Key, p.Value, column, p.Key == Uid));
            }
            done(page);
        };
        if (DeferLoads) deferred.Add(run); else run();
    }

    // The row against a cursor in the sort order: negative = before it.
    static int Compare(KeyValuePair<string, SharedDoc> row, SharedCursor c, SharedColumn column, int season)
    {
        int d = SharedBoardLimits.RankGroup(row.Value.EffectiveSeason, season).CompareTo(SharedBoardLimits.RankGroup(c.season, season));   // a later group is after
        if (d != 0) return d;
        d = c.primary.CompareTo(row.Value.Metric(column));
        if (d == 0 && column != SharedColumn.Score) d = c.score.CompareTo(row.Value.score);
        return d != 0 ? d : string.CompareOrdinal(c.uid, row.Key);
    }

    // One season's view: every row of the live table (an older season's row until its owner plays the live season), or the archive's rows.
    List<KeyValuePair<string, SharedDoc>> Sorted(SharedTable table, SharedColumn column, int season)
    {
        var source = SeasonConfig.IsArchive(season) ? Archive[(int)table] : Docs[(int)table];
        var rows = new List<KeyValuePair<string, SharedDoc>>();
        foreach (var p in source) if (SharedBoardLimits.InView(p.Value, season)) rows.Add(p);
        rows.Sort((a, b) =>
        {
            int c = SharedBoardLimits.RankGroup(a.Value.EffectiveSeason, season).CompareTo(SharedBoardLimits.RankGroup(b.Value.EffectiveSeason, season));
            if (c == 0) c = b.Value.Metric(column).CompareTo(a.Value.Metric(column));
            if (c == 0) c = b.Value.score.CompareTo(a.Value.score);
            return c != 0 ? c : string.CompareOrdinal(b.Key, a.Key);
        });
        return rows;
    }

    public void CompleteLoads()
    {
        var list = new List<Action>(deferred);
        deferred.Clear();
        foreach (var a in list) a();
    }

    LeaderboardPage Build(SharedTable table, SharedColumn column, int season, int count)
    {
        if (!IsSignedIn) return LeaderboardPage.Failed(LeaderboardStatus.NotSignedIn);
        if (Fail.HasValue) return LeaderboardPage.Failed(Fail.Value == SharedResult.SignedOut ? LeaderboardStatus.NotSignedIn : LeaderboardStatus.Error);
        var rows = Sorted(table, column, season);   // one row per player, in every tab; ties by score, then document id (as the indexes do)
        var page = new LeaderboardPage { status = LeaderboardStatus.Ok };
        for (int i = 0; i < rows.Count && i < count; i++)
            page.entries.Add(SharedBoardRows.ToEntry(i + 1, rows[i].Key, rows[i].Value, column, rows[i].Key == Uid));
        SharedDoc mine = SeasonConfig.IsArchive(season) ? GetArchived(table, Uid) : Get(table, Uid);
        if (mine != null && SharedBoardLimits.InView(mine, season))
        {
            bool onPage = false;
            foreach (var e in page.entries) if (e.isLocalPlayer) { page.player = e; onPage = true; }
            if (!onPage) page.player = SharedBoardRows.ToEntry(0, Uid, mine, column, true);
            page.hasPlayer = true;
        }
        return page;
    }

    public bool DeleteNeverAnswers;
    public Action<bool, bool> HeldDelete;
    public void DeleteMine(Action<bool, bool> done)
    {
        DeleteCalls++;
        if (DeleteNeverAnswers) { HeldDelete = done; return; }   // (offline: the server's acknowledgement never comes)
        if (!IsSignedIn || DeleteFails || Fail.HasValue) { done(false, false); return; }
        Docs[0].Remove(Uid);
        Docs[1].Remove(Uid);
        Archive[0].Remove(Uid);   // the rules let the owner delete their archive row (and nothing else there)
        Archive[1].Remove(Uid);
        bool auth = AuthDeleteSucceeds;
        SignedIn = false;
        done(true, auth);
    }
}
