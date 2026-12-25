using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// The shared (Firebase) leaderboard, SDK-free half (docs/shared-leaderboard.md), against FakeSharedBoard:
//   1  the model: runs, the one-row merge (three bests + one run's details), marks from the native boards
//   2  the rules mirror: SharedBoardLimits against firebase/test-vectors.json (the same file the emulator test reads)
//   3  the service: dormant, routing, improve-only queue, offline/denied/quota, sign-in, uid binding, sign-out
//   4  reading: one row per player in every tab, true #1 per column, the caching rule, failures serve the cache
//   5  sync now and delete my shared scores
//   6  the hook in LeaderboardService.SubmitRun and the native SyncNow
//   7  seasons: one row per player across seasons, tagged; Season 3 (SeasonConfig.BoardSeason) is scoreboard-only:
//      the first Season 3 write replaces a Season 2 row; a 1.4.x client (season 2) never writes over a Season 3 row;
//      the device's Season 2 queue is dropped once; the S3 view holds every player's latest row (Season 2 rows badged until their
//      owner plays Season 3); Season 2 is the frozen archive
//   8  lifetime rounds: one per finished run per table, best or not; throttle / offline accumulation; never lowered
//      (a second device or a reinstall adds, never overwrites); carried over a season change; the rules mirror
//   9  highest level (`level`, the HUD's LV): recorded per run, the best across runs, queued even when it is the only thing a run
//      beats, uploaded with the row, never lowered inside a season, restarted by a new season; rows without it read as unknown
public static class SharedLeaderboardTest
{
    static int failures;

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SLB] PASS  " : "[SLB] FAIL  ") + what);
        if (!ok) failures++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static float now;
    static long unix;
    static FakeSharedBoard fake;

    static readonly string[] Keys =
    {
        SharedLeaderboardService.SharingKey, SharedLeaderboardService.PendingKey, SharedLeaderboardService.SubmittedKey,
        SharedLeaderboardService.BoundUidKey, SharedLeaderboardService.RoundsKey,
        SharedLeaderboardService.SeasonBestKey, SharedLeaderboardService.SeasonBestKey + ".uid-local", SharedLeaderboardService.SeasonBestKey + ".uid-second",
        SharedLeaderboardService.SeasonBestKey + ".uid-someone-else", SharedLeaderboardService.BoardSeasonKey,
        SharedLeaderboardService.LastSeenKey, SharedLeaderboardService.DeleteOwedKey, SharedLeaderboardService.LegacyDeleteOwedKey,
        SharedLeaderboardService.SharedDeviceKey, LeaderboardService.PendingKey, LeaderboardService.SubmittedKey, LeaderboardService.NormalBestKey, LeaderboardService.BoostedBestKey,
        LeaderboardService.BoundPlayerKey, LeaderboardService.SeasonKey, RunScore.BestScoreKey, AccountLink.DisconnectedKey,
    };

    public static int Execute()
    {
        failures = 0;
        using var sandbox = new TestHarness.Sandbox();
        var settling = LeaderboardService.CloudSettling;
        var shared = SharedLeaderboardService.HasInstance ? SharedLeaderboardService.Instance : null;
        var native = LeaderboardService.HasInstance ? LeaderboardService.Instance : null;
        LeaderboardService.CloudSettling = () => false;
        try
        {
            Model();
            Vectors();
            ServiceTests();
            Reading();
            Paging();
            SyncAndDelete();
            DeleteOffline();
            DeleteOwedPerAccount();
            Hook();
            Seasons();
            RankGroups();
            LastSeen();
            Rounds();
            Level();
            AdapterGuards();
        }
        finally
        {
            LeaderboardService.CloudSettling = settling;
            SharedLeaderboardService.Instance = shared;
            LeaderboardService.Instance = native;
            Context();
        }
        Debug.Log("[SLB] failures: " + failures);
        return failures;
    }

    // Source guards for the Firebase start-up (it compiles only with PAUSE_FIREBASE, so CI reads the text): App Check
    // is registered in FirebaseCore (shared by this adapter and the forced-update check); the debug provider may only
    // sit under a conditional that names the editor or a dev build, and the release providers must be there.
    static void AdapterGuards()
    {
        string board = Path.Combine(Application.dataPath, "Scripts", "Core", "Leaderboards", "Shared", "FirebaseSharedBoard.cs");
        Check("adapter: FirebaseSharedBoard.cs exists and starts Firebase through FirebaseCore",
              File.Exists(board) && File.ReadAllText(board).Contains("FirebaseCore.WhenReady") && !File.ReadAllText(board).Contains("SetAppCheckProviderFactory"));
        string path = Path.Combine(Application.dataPath, "Scripts", "Core", "FirebaseCore.cs");
        if (!File.Exists(path)) { Check("adapter: FirebaseCore.cs exists", false); return; }
        string[] lines = File.ReadAllLines(path);
        string cond = "";
        bool debugOk = true, sawDebug = false;
        foreach (string raw in lines)
        {
            string l = raw.Trim();
            if (l.StartsWith("#if ") || l.StartsWith("#elif ")) cond = l;
            else if (l.StartsWith("#else") || l.StartsWith("#endif")) cond = "";
            if (l.StartsWith("//") || !l.Contains("DebugAppCheckProviderFactory")) continue;
            sawDebug = true;
            if (!(cond.Contains("DEVELOPMENT_BUILD") && cond.Contains("PAUSE_DEV") && cond.Contains("UNITY_EDITOR") && !cond.Contains("&&"))) debugOk = false;
        }
        string text = string.Join("\n", lines);
        Check("adapter: debug App Check provider only under UNITY_EDITOR || DEVELOPMENT_BUILD || PAUSE_DEV", sawDebug && debugOk);
        Check("adapter: Play Integrity (Android) and App Attest (iOS) providers registered", text.Contains("PlayIntegrityProviderFactory.Instance") && text.Contains("AppAttestProviderFactory.Instance"));
#if PAUSE_FIREBASE
        // Fail soft: on a machine without the Firebase natives (the Mac editor) the adapter must not throw, just be unavailable.
        try { var b = new FirebaseSharedBoard(); Check("adapter: constructs without throwing", true); Check("adapter: no crash reading state", !b.IsSignedIn || b.IsAvailable); }
        catch (Exception e) { Check("adapter: constructs without throwing (" + e.GetType().Name + ")", false); }
#endif
    }

    static void Context()
    {
        foreach (string k in Keys) PlayerPrefs.DeleteKey(k);
        for (int t = 0; t < 2; t++) for (int c = 0; c < 3; c++)
            foreach (int season in SeasonConfig.BoardSeasons) PlayerPrefs.DeleteKey(SharedLeaderboardService.CacheKey((SharedTable)t, (SharedColumn)c, season));
        SharedLeaderboardService.ForgetSeasonFilter();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
    }

    // A service wired to a fresh fake. Platform signed in, one fake clock for the queue and one for the server.
    static SharedLeaderboardService Service(bool signedIn = true)
    {
        Context();
        now = 100f;
        unix = 1700000000;
        fake = new FakeSharedBoard { SignedIn = signedIn };
        fake.Now = 1000000 + now;
        var s = new SharedLeaderboardService(fake, () => now)
        {
            PlatformSignedIn = () => true,
            Disconnected = () => false,
            PlayerName = () => "KANEDA",
            UnixNow = () => unix,
        };
        SharedLeaderboardService.Instance = s;
        return s;
    }

    static void Advance(SharedLeaderboardService s, float seconds)
    {
        now += seconds;
        unix += (long)seconds;
        fake.Now = 1000000 + now;
        s.Tick();
    }

    static LeaderboardRunStats Stats(long score, float dust, int worlds, int ship = 7, int powerUps = 0, float earned = -1f)
    {
        return new LeaderboardRunStats
        {
            score = score, starDust = dust, dustEarned = earned < 0f ? dust : earned, worldsCleared = worlds, startShip = ship, startHearts = 4,
            hasEnd = true, endHearts = 2, hasPauses = true, endPauses = 3, powerUps = powerUps,
        };
    }

    // ---- 1 model ----

    static void Model()
    {
        var run = SharedRun.From(Stats(5000, 12.34f, 4));
        Check("model: a normal run keeps score, dust in hundredths, worlds and the start data",
              run.score == 5000 && run.dust == 1234 && run.worlds == 4 && run.ship == 7 && run.hearts == 4 && run.endHearts == 2
              && run.pauses == 3 && run.powerUps == 0);
        var boosted = SharedRun.From(Stats(5000, 12.34f, 4, 7, LeaderboardRunTag.PowerAll, 20.5f));
        Check("model: a boosted run keeps all the dust it earned and its power-up bits", boosted.dust == 2050 && boosted.powerUps == LeaderboardRunTag.PowerAll);
        var unknownEnd = SharedRun.From(new LeaderboardRunStats { score = 10, startShip = 3, startHearts = 3 });
        Check("model: no end hearts and no pauses are unknown (-1)", unknownEnd.endHearts == -1 && unknownEnd.pauses == -1);

        // One row per player: three personal bests (from any run) plus the details of one run.
        var a = SharedRun.From(Stats(9000, 1f, 2, 5));   // best score
        var b = SharedRun.From(Stats(4000, 30f, 3, 6));  // best dust
        var c = SharedRun.From(Stats(3000, 2f, 9, 8));   // best worlds
        var doc = new SharedDoc();
        bool changed = doc.Offer(a);
        Check("model: the first run sets all three bests and the details", changed && doc.IsFull && doc.score == 9000 && doc.dust == 100 && doc.worlds == 2 && doc.run.ship == 5);
        doc.Offer(b); doc.Offer(c);
        Check("model: each best is the personal best of its column, across runs",
              doc.score == 9000 && doc.dust == 3000 && doc.worlds == 9);
        Check("model: the details stay with the best-SCORE run", doc.run.ship == 5 && doc.run.hearts == 4);
        Check("model: a worse run changes nothing", !doc.Offer(SharedRun.From(Stats(10, 0.1f, 1))));
        var tieWithShip = SharedRun.From(Stats(9000, 1f, 2, 11));
        var blank = new SharedDoc(); var tagless = SharedRun.Blank(); tagless.score = 9000; tagless.dust = 100; tagless.worlds = 2;
        blank.Offer(tagless);
        Check("model: a tie that adds the ship fills a ship-less run", blank.run.ship == 0 && blank.Offer(tieWithShip) && blank.run.ship == 11);

        // Unknown stays unknown.
        var worldsOnly = new SharedDoc();
        var wr = SharedRun.Blank(); wr.worlds = 6;
        worldsOnly.Offer(wr);
        Check("unknown: a worlds-only run leaves score and dust at 0 (unknown), not 1", worldsOnly.IsFull && worldsOnly.score == 0 && worldsOnly.dust == 0 && worldsOnly.worlds == 6 && worldsOnly.run.ship == 0 && worldsOnly.run.endHearts == -1 && worldsOnly.run.pauses == -1);
        var dustFirst = new SharedDoc();
        var dr = SharedRun.Blank(); dr.dust = 5000; dr.ship = 6; dr.hearts = 4; dr.endHearts = 1; dr.pauses = 2;
        dustFirst.Offer(dr);
        var sr = SharedRun.Blank(); sr.score = 700;
        dustFirst.Offer(sr);
        Check("fallback: a score run that does not know its ship takes the dust run's ship, hearts and pauses",
              dustFirst.score == 700 && dustFirst.dust == 5000 && dustFirst.run.ship == 6 && dustFirst.run.hearts == 4 && dustFirst.run.pauses == 2);
        var sr2 = SharedRun.Blank(); sr2.score = 900; sr2.ship = 3; sr2.hearts = 5;
        dustFirst.Offer(sr2);
        Check("fallback: a later score run that knows its ship wins the details", dustFirst.run.ship == 3 && dustFirst.run.hearts == 5 && dustFirst.run.pauses == 2);
        var legacyDoc = new SharedDoc { legacy = true, score = 5, name = "N" };
        Check("legacy: an old-shape document is rewritten even when nothing improves", legacyDoc.Offer(SharedRun.Blank()));

        bool ch;
        var merged = SharedBoardMerge.Apply(null, doc, "NAME", out ch);
        Check("model: merge into no document creates it with the name", ch && merged.name == "NAME" && merged.IsFull && merged.score == 9000 && merged.dust == 3000 && merged.worlds == 9);
        merged = SharedBoardMerge.Apply(merged, doc, "OTHER", out ch);
        Check("model: merging the same runs again changes nothing and keeps the name", !ch && merged.name == "NAME");

        // Marks from the native boards.
        string tag = LeaderboardRunTag.Encode(7, 4, 2, 3, 0, 1234, 4, 0, 5000);
        SharedRun m;
        Check("marks: a Top Score mark with its tag becomes the whole run",
              SharedRun.TryFromMark(LeaderboardBoards.TopScore, 5000, tag, out m) && m.score == 5000 && m.dust == 1234 && m.worlds == 4 && m.ship == 7);
        Check("marks: the retired Worlds and Star Dust boards no longer make a run (their marks are dropped at Install)",
              !SharedRun.TryFromMark(LeaderboardBoards.FurthestWorld, 6, "", out m) && !SharedRun.TryFromMark(LeaderboardBoards.RunStarDust, 5868, "", out m));
        Check("marks: a Top Score mark with a bare tag has no dust (unknown, not 0.00 as a fact)",
              SharedRun.TryFromMark(LeaderboardBoards.TopScore, 2032, "", out m) && m.score == 2032 && m.dust == 0 && m.ship == 0);
        Check("marks: a Power-Ups mark without power-up bits is refused", !SharedRun.TryFromMark(LeaderboardBoards.BoostedRuns, 100, "s7h4", out m));
        Check("marks: a Power-Ups mark with bits is kept",
              SharedRun.TryFromMark(LeaderboardBoards.BoostedRuns, 100, LeaderboardRunTag.Encode(7, 4, 2, 3, 0, 500, 2, 3), out m) && m.powerUps == 3 && m.score == 100);
        Check("marks: a Paragon tag becomes a run with ship 16", SharedRun.TryFromMark(LeaderboardBoards.TopScore, 100, "s16h14", out m)
              && m.ship == PremiumShips.Paragon && m.hearts == 14 && SharedBoardLimits.ValidRun(m, SharedTable.Main));
        Check("marks: an unknown board is refused", !SharedRun.TryFromMark("top_speed", 100, "", out m));

        Check("name: control characters are dropped and 24 characters kept",
              SharedBoardLimits.CleanName("Ab\ncd" + new string('x', 40), "u") .Length == 24
              && SharedBoardLimits.CleanName("A\tB", "u") == "AB");
        Check("name: empty becomes PILOT plus the last four of the uid", SharedBoardLimits.CleanName("  ", "abcdef1234") == "PILOT1234");
    }

    // ---- 2 the rules mirror ----

    [Serializable]
    sealed class Vector
    {
        public string name, table, op, expect;
        public bool owner, rulesOnly, hasExisting;
        public SharedDoc doc, existing;
        public int sinceLastSeconds;
        public string provider;
    }

    [Serializable]
    sealed class VectorFile { public List<Vector> cases; }

    static void Vectors()
    {
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "firebase", "test-vectors.json"));
        if (!File.Exists(path)) { Check("vectors: firebase/test-vectors.json exists", false); return; }
        var file = JsonUtility.FromJson<VectorFile>(File.ReadAllText(path));
        Check("vectors: the file lists cases", file != null && file.cases != null && file.cases.Count >= 30);
        int ran = 0, wrong = 0;
        foreach (var v in file.cases)
        {
            if (v.rulesOnly) continue;
            var table = v.table == "power" ? SharedTable.Power : SharedTable.Main;
            bool allow;
            string provider = string.IsNullOrEmpty(v.provider) ? SharedBoardLimits.ProviderFor(v.doc.platform) : v.provider;
            if (!v.owner) allow = false;
            else if (v.hasExisting)
            {
                allow = SharedBoardLimits.AllowUpdate(v.existing, v.doc, table, v.sinceLastSeconds, provider);
            }
            else allow = SharedBoardLimits.AllowCreate(v.doc, table, provider);
            ran++;
            if (allow != (v.expect == "allow")) { wrong++; Check("vectors: " + v.name, false); }
        }
        Check("rules mirror: lists of 25 or fewer are open to anyone, 26 or none are refused",
              SharedBoardLimits.AllowList(10) && SharedBoardLimits.AllowList(25) && !SharedBoardLimits.AllowList(26) && !SharedBoardLimits.AllowList(0));
        Check("rules mirror: the provider ids", SharedBoardLimits.ProviderFor("android") == "playgames.google.com" && SharedBoardLimits.ProviderFor("ios") == "gc.apple.com");
        {
            var board = new FakeSharedBoard { PlatformId = SharedBoardLimits.Ios };
            var ov = new SharedDoc();
            var run = SharedRun.Blank(); run.score = 100; run.ship = 3; run.hearts = 3;
            ov.Offer(run);
            SharedResult res = SharedResult.Error;
            board.Upload(SharedTable.Main, "IOSPILOT", ov, (r, d) => res = r);
            var stored = board.Get(SharedTable.Main, board.Uid);
            Check("platform: an ios upload stores platform ios and the row carries it",
                  res == SharedResult.Ok && stored != null && stored.platform == "ios"
                  && SharedBoardRows.ToEntry(1, "u", stored, SharedColumn.Score, false).platform == "ios");
            var bad = new FakeSharedBoard { PlatformId = SharedBoardLimits.Ios, SignInProvider = SharedBoardLimits.ProviderAndroid };
            res = SharedResult.Ok;
            bad.Upload(SharedTable.Main, "X", ov, (r, d) => res = r);
            Check("platform: ios with the Play Games provider is denied", res == SharedResult.Denied);
        }
        {
            // An old-shape document (read best-effort with legacy set) is migrated by the next upload, even one that improves nothing.
            var board = new FakeSharedBoard { Now = 1000 };
            board.Seed(SharedTable.Main, board.Uid, new SharedDoc { name = "OLD", platform = "android", score = 2032, legacy = true });
            var ov = new SharedDoc();
            var low = SharedRun.Blank(); low.score = 100;
            ov.Offer(low);
            SharedResult res = SharedResult.Error;
            board.Upload(SharedTable.Main, "OLD", ov, (r, d) => res = r);
            var stored = board.Get(SharedTable.Main, board.Uid);
            Check("legacy: the next upload rewrites an old-shape document in the new shape and keeps its bests",
                  res == SharedResult.Ok && stored != null && !stored.legacy && stored.score == 2032);
        }
        Check("vectors: the C# mirror agrees with every non-rules-only case (" + ran + " run)", ran >= 25 && wrong == 0);
    }

    // ---- 3 the service ----

    static void ServiceTests()
    {
        // Dormant: no backend, nothing queued.
        Context();
        var dormant = new SharedLeaderboardService(new NullSharedBoard(), () => 0f);
        SharedLeaderboardService.Instance = dormant;
        Check("dormant: the Null backend is not enabled and queues nothing",
              !dormant.Enabled && dormant.OfferRun(Stats(5000, 1f, 1)) == 0 && !dormant.HasPending
              && !PlayerPrefs.HasKey(SharedLeaderboardService.PendingKey));

        var s = Service();
        Check("service: enabled with an available backend and sharing on by default", s.Enabled);
        SharedLeaderboardService.SharingOn = false;
        Check("sharing off: nothing is queued", !s.Enabled && s.OfferRun(Stats(5000, 1f, 1)) == 0 && !s.HasPending);
        SharedLeaderboardService.SharingOn = true;

        // Routing.
        Check("routing: a normal run is queued for Main only",
              s.OfferRun(Stats(5000, 1f, 1)) == 3 && !s.Pending(SharedTable.Main).IsEmpty && s.Pending(SharedTable.Power).IsEmpty);
        Context();
        Check("routing: a boosted run is queued for Power-Ups only",
              s.OfferRun(Stats(5000, 1f, 1, 7, 1)) == 3 && s.Pending(SharedTable.Main).IsEmpty && !s.Pending(SharedTable.Power).IsEmpty);
        Context();
        Check("routing: a Paragon run is queued for Main like any ship",
              s.OfferRun(Stats(5000, 1f, 1, PremiumShips.Paragon)) == 3 && !s.Pending(SharedTable.Main).IsEmpty && s.Pending(SharedTable.Power).IsEmpty);
        Context();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        Check("routing: developer mode is queued nowhere", s.OfferRun(Stats(5000, 1f, 1)) == 0 && !s.HasPending);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        startMenu.youAreInTutorial = true;
        bool tutorialBlocked = LeaderboardService.SubmissionBlocked();
        Check("routing: the tutorial is queued nowhere", !tutorialBlocked || s.OfferRun(Stats(5000, 1f, 1)) == 0);
        startMenu.youAreInTutorial = false;
        Check("routing: a run that says nothing is refused", s.OfferRun(Stats(0, 0f, 0)) == 0 && !s.HasPending);

        // Improve-only queue, debounce, one upload per table.
        s = Service();
        s.OfferRun(Stats(9000, 1f, 2, 5));
        s.OfferRun(Stats(4000, 30f, 3, 6));
        s.OfferRun(Stats(3000, 2f, 9, 8));
        Check("queue: three runs queue each column's best, the details follow the best score",
              s.Pending(SharedTable.Main).score == 9000 && s.Pending(SharedTable.Main).dust == 3000 && s.Pending(SharedTable.Main).worlds == 9 && s.Pending(SharedTable.Main).run.ship == 5);
        Check("queue: nothing is sent before the debounce", fake.UploadCalls == 0);
        Advance(s, 1f);
        Check("queue: still nothing at 1 s", fake.UploadCalls == 0);
        Advance(s, 1.5f);
        Check("queue: one upload after the debounce", fake.UploadCalls == 1 && fake.Uploads.Count == 1);
        var server = fake.Get(SharedTable.Main, fake.Uid);
        Check("queue: the server doc holds the three bests and the best-score run's details, named",
              server != null && server.name == "KANEDA" && server.score == 9000 && server.dust == 3000 && server.worlds == 9 && server.run.ship == 5);
        Check("queue: a confirmed upload empties the queue and is remembered",
              !s.HasPending && s.Submitted(SharedTable.Main).IsFull && s.UploadCount == 1);
        Check("queue: a worse run is dropped (improve-only)", s.OfferRun(Stats(100, 0.5f, 1)) == 0 && !s.HasPending);
        Check("queue: a run that improves one column is queued for that column only",
              s.OfferRun(Stats(9500, 1f, 2, 9)) == 1 && s.Pending(SharedTable.Main).Has(SharedColumn.Score) && !s.Pending(SharedTable.Main).Has(SharedColumn.Dust));

        // The server's 15 s write interval is respected by the client (the fake enforces it like the rules).
        Advance(s, 2.5f);
        Check("interval: the second upload waits for the write interval", fake.UploadCalls == 1);
        Advance(s, 13f);
        Check("interval: and then goes out without a denial", fake.UploadCalls == 2 && !s.HasPending && fake.Get(SharedTable.Main, fake.Uid).score == 9500);

        // Offline: stays queued, retried with backoff.
        s = Service();
        fake.Fail = SharedResult.Offline;
        s.OfferRun(Stats(7000, 1f, 1));
        Advance(s, 3f);
        Check("offline: the first attempt fails and the run stays queued", fake.UploadCalls == 1 && s.HasPending);
        Advance(s, 2f);
        Check("offline: no retry inside the 3 s backoff", fake.UploadCalls == 1);
        fake.Fail = null;
        Advance(s, 2f);
        Check("offline: back online the run goes out", fake.UploadCalls == 2 && !s.HasPending && fake.Get(SharedTable.Main, fake.Uid) != null);

        // Denied (rules or App Check): parked after 8 refusals.
        s = Service();
        fake.Fail = SharedResult.Denied;
        s.OfferRun(Stats(7000, 1f, 1));
        for (int i = 0; i < 40 && fake.UploadCalls < SharedLeaderboardService.MaxRejectedSends; i++) Advance(s, 301f);
        Check("denied: refused writes stop after " + SharedLeaderboardService.MaxRejectedSends + " tries", fake.UploadCalls == SharedLeaderboardService.MaxRejectedSends && s.HasPending);
        int calls = fake.UploadCalls;
        fake.Fail = null;
        for (int i = 0; i < 5; i++) Advance(s, 301f);
        Check("denied: and stays parked for the session (nothing else is blocked)", fake.UploadCalls == calls && s.HasPending);
        s.FlushNow();
        Check("denied: FlushNow tries once more", fake.UploadCalls == calls + 1 && !s.HasPending);

        // Quota.
        s = Service();
        fake.Fail = SharedResult.Quota;
        s.OfferRun(Stats(7000, 1f, 1));
        Advance(s, 3f);
        fake.Fail = null;
        Advance(s, 600f);
        Check("quota: the run waits an hour, not a tight loop", fake.UploadCalls == 1 && s.HasPending);
        Advance(s, 3100f);
        Check("quota: and goes out after the wait", fake.UploadCalls == 2 && !s.HasPending);

        // Sign-in.
        s = Service(signedIn: false);
        fake.SignInSucceeds = false;
        s.OfferRun(Stats(7000, 1f, 1));
        Advance(s, 3f);
        Check("sign-in: a refused Firebase sign-in keeps the run queued and uploads nothing",
              fake.SignInCalls == 1 && fake.UploadCalls == 0 && s.HasPending);
        Advance(s, 5f);
        Check("sign-in: it is not retried inside a minute", fake.SignInCalls == 1);
        fake.SignInSucceeds = true;
        Advance(s, 60f);
        Check("sign-in: then it signs in and uploads", fake.SignInCalls == 2 && fake.UploadCalls == 1 && !s.HasPending);

        s = Service(signedIn: false);
        s.PlatformSignedIn = () => false;
        s.OfferRun(Stats(7000, 1f, 1));
        Advance(s, 3f);
        Check("sign-in: without the Play Games / Game Center account nothing is attempted", fake.SignInCalls == 0 && fake.UploadCalls == 0 && s.HasPending);

        // Nothing queued and the uid already bound (bests up, or the Season 2 reset): it still signs in, so the home
        // Leaderboard button can open the shared board.
        s = Service(signedIn: false);
        PlayerPrefs.SetString(SharedLeaderboardService.BoundUidKey, fake.Uid);
        Check("sign-in: idle start: not usable before the first tick", !s.HasPending && !s.BoardUsable);
        Advance(s, 1f);
        Check("sign-in: idle start: signs in with nothing queued and the board is usable",
              fake.SignInCalls == 1 && fake.UploadCalls == 0 && s.BoardUsable);

        s = Service(signedIn: false);
        PlayerPrefs.SetString(SharedLeaderboardService.BoundUidKey, fake.Uid);
        s.Disconnected = () => true;
        Advance(s, 5f);
        Check("sign-in: idle start: signed out in Pause, nothing is attempted", fake.SignInCalls == 0 && !s.BoardUsable);

        // Disconnected in Pause.
        s = Service();
        bool disconnected = true;
        s.Disconnected = () => disconnected;
        s.OfferRun(Stats(7000, 1f, 1));
        Advance(s, 3f);
        Check("disconnected: SIGN OUT in Pause stops uploads and signs out of Firebase", fake.UploadCalls == 0 && s.HasPending && !fake.IsSignedIn);
        disconnected = false;
        Advance(s, 60f);
        s.Flush();
        Check("disconnected: signing back in sends the queue", fake.UploadCalls == 1 && !s.HasPending);

        // A different Firebase uid forgets the submitted records and queues the device's bests again.
        s = Service();
        s.OfferRun(Stats(7000, 1f, 1));
        Advance(s, 3f);
        Check("uid: the submitted record is bound to the uid", PlayerPrefs.GetString(SharedLeaderboardService.BoundUidKey, "") == fake.Uid);
        var tags = LeaderboardService.ScoreTable.Load(LeaderboardService.SubmittedKey);
        tags.Set(LeaderboardBoards.TopScore, 7000, LeaderboardRunTag.Encode(7, 4, 2, 3, 0, 100, 1, 0, 7000));
        tags.Save(LeaderboardService.SubmittedKey);
        fake.Uid = "uid-second";
        s.Flush();
        Check("uid: a new uid drops the old record",
              !s.Submitted(SharedTable.Main).IsFull && PlayerPrefs.GetString(SharedLeaderboardService.BoundUidKey, "") == "uid-second");
        Advance(s, 3f);
        Advance(s, 13f);
        Check("uid: the last account's runs are not uploaded under the new uid, and the new one starts with no season best",
              fake.Get(SharedTable.Main, "uid-second") == null && !s.HasPending && s.SeasonBest(SharedTable.Main).IsEmpty);
        s.OfferRun(Stats(1200, 1f, 1));
        Advance(s, 3f);
        Advance(s, 13f);
        Check("uid: the new account's own run goes up under its uid", fake.Get(SharedTable.Main, "uid-second") != null && fake.Get(SharedTable.Main, "uid-second").score == 1200);
        fake.Uid = "uid-local";
        s.Flush();
        Check("uid: back on the first account its season best is still the device's (" + s.SeasonBest(SharedTable.Main).score + ")", s.SeasonBest(SharedTable.Main).score == 7000);
        fake.Uid = "uid-second";
        s.Flush();
        Check("uid: ... and the second account's came back too", s.SeasonBest(SharedTable.Main).score == 1200);
    }

    // ---- 4 reading ----

    static SharedDoc Player(string name, long score, long dust, int worlds, int ship, int powerUps = 0)
    {
        return new SharedDoc
        {
            name = name, score = score, dust = dust, worlds = worlds, season = SeasonConfig.BoardSeason,
            run = new SharedRun { ship = ship, hearts = 4, endHearts = -1, pauses = -1, powerUps = powerUps },
        };
    }

    static void Reading()
    {
        var s = Service();
        // ada has the best score, bob the best dust, cyd the best worlds, and every player is mid-table elsewhere.
        fake.Seed(SharedTable.Main, "ada", Player("ADA", 9000, 100, 2, 3));
        fake.Seed(SharedTable.Main, "bob", Player("BOB", 3000, 9000, 3, 4));
        fake.Seed(SharedTable.Main, "cyd", Player("CYD", 2400, 500, 9, 5));
        fake.Seed(SharedTable.Main, "zed", Player("ZED", 100, 0, 0, 6));
        fake.Seed(SharedTable.Main, "yan", Player("YAN", 500, 0, 0, 0));
        Loaded(s, SharedTable.Main, SharedColumn.Score, false, out var byScore);
        Loaded(s, SharedTable.Main, SharedColumn.Dust, false, out var byDust);
        Loaded(s, SharedTable.Main, SharedColumn.Worlds, false, out var byWorlds);
        Check("read: sorting by Score puts the best score first", byScore.page.Ok && byScore.page.entries[0].playerName == "ADA");
        Check("read: sorting by Dust puts the best dust first, the full run on the row",
              byDust.page.entries[0].playerName == "BOB" && byDust.page.entries[0].value == 9000 && byDust.page.entries[0].startShip == 4
              && byDust.page.entries[0].hasRunStats && byDust.page.entries[0].starDustHundredths == 9000);
        Check("read: sorting by Worlds puts the most worlds first", byWorlds.page.entries[0].playerName == "CYD" && byWorlds.page.entries[0].worlds == 9);
        Check("read: one leaderboard, every player is in every tab (also 0 worlds, no dust)",
              byScore.page.entries.Count == 5 && byDust.page.entries.Count == 5 && byWorlds.page.entries.Count == 5);
        Check("read: ties on the tab's own column fall back to the score (YAN 500 before ZED 100)",
              byDust.page.entries[3].playerName == "YAN" && byDust.page.entries[4].playerName == "ZED"
              && byWorlds.page.entries[3].playerName == "YAN" && byWorlds.page.entries[4].playerName == "ZED");
        var adaScore = byScore.page.entries[0]; var adaDust = byDust.page.entries.Find(e => e.playerName == "ADA");
        Check("read: a player's row is the same in every tab (score, dust, worlds, ship), only the order differs",
              adaDust.runScore == adaScore.runScore && adaDust.starDustHundredths == adaScore.starDustHundredths && adaDust.worlds == adaScore.worlds
              && adaDust.startShip == adaScore.startShip && adaDust.hasScore && adaScore.runScore == 9000 && adaScore.starDustHundredths == 100);
        var zedRow = byDust.page.entries[4];
        Check("read: unknown values are not facts (ZED: no dust -> dash value, YAN: no ship)",
              zedRow.starDustHundredths < 0 && byDust.page.entries[3].startShip == 0 && zedRow.worlds == 0);
        Check("read: ranks count from 1", byScore.page.entries[0].rank == 1 && byScore.page.entries[1].rank == 2);
        Check("read: no own document yet, so no own row", !byScore.page.hasPlayer);

        // Own row, on the page and off it.
        s.OfferRun(Stats(5000, 3f, 4, 7));
        Advance(s, 3f);
        Loaded(s, SharedTable.Main, SharedColumn.Score, true, out var again);   // cache was dropped by the upload
        Check("read: an own upload drops that table's cached pages", !again.fromCache);
        Check("read: the own row is on the page with its rank", again.page.hasPlayer && again.page.player.isLocalPlayer && again.page.player.rank == 2);
        for (int i = 0; i < 10; i++) fake.Seed(SharedTable.Main, "w" + i, Player("W" + i, 100, 0, 20 + i, 2));
        unix += 400;
        Loaded(s, SharedTable.Main, SharedColumn.Worlds, false, out var worlds2);
        Check("read: the own row off the page has its run but no rank number",
              worlds2.page.entries.Count == 10 && worlds2.page.hasPlayer && worlds2.page.player.rank == 0 && worlds2.page.player.worlds == 4);

        // The caching rule.
        s = Service();
        fake.Seed(SharedTable.Main, "ada", Player("ADA", 9000, 100, 2, 3));
        Loaded(s, SharedTable.Main, SharedColumn.Score, false, out var l1);
        Check("cache: the first open reads the server", fake.LoadCalls == 1 && !l1.fromCache);
        Loaded(s, SharedTable.Main, SharedColumn.Score, false, out var l2);
        Check("cache: reopening within 5 minutes costs no reads", fake.LoadCalls == 1 && l2.fromCache && l2.page.entries.Count == 1);
        unix += 120;
        Loaded(s, SharedTable.Main, SharedColumn.Score, true, out var l3);
        Check("cache: after 120 s a forced refresh reads again", fake.LoadCalls == 2 && !l3.fromCache);
        Loaded(s, SharedTable.Main, SharedColumn.Score, true, out var l4);
        Check("cache: a second forced refresh right away is limited to once a minute", fake.LoadCalls == 2 && l4.fromCache);
        unix += 301;
        Loaded(s, SharedTable.Main, SharedColumn.Score, false, out var l5);
        Check("cache: after 5 minutes an ordinary open reads again", fake.LoadCalls == 3 && !l5.fromCache);
        Loaded(s, SharedTable.Main, SharedColumn.Dust, false, out var l6);
        Check("cache: each (table, sort) has its own page", fake.LoadCalls == 4 && !l6.fromCache);
        Loaded(s, SharedTable.Power, SharedColumn.Score, false, out var l7);
        Check("cache: and so does each table", fake.LoadCalls == 5 && !l7.fromCache);

        // The cache survives a relaunch (PlayerPrefs) and serves when the load fails.
        var s2 = new SharedLeaderboardService(fake, () => now) { PlatformSignedIn = () => true, Disconnected = () => false, UnixNow = () => unix };
        fake.Fail = SharedResult.Offline;
        unix += 400;
        Loaded(s2, SharedTable.Main, SharedColumn.Score, false, out var l8);
        Check("cache: a failed load serves the last page with its age", l8.fromCache && l8.ageSeconds >= 400 && l8.page.entries.Count == 1);
        Loaded(s2, SharedTable.Power, SharedColumn.Dust, false, out var l9);
        Check("cache: a failed load with nothing cached is an error page, not an exception", !l9.page.Ok && l9.page.status == LeaderboardStatus.Error);
        fake.Fail = null;

        // Other states.
        var dormant = new SharedLeaderboardService(new NullSharedBoard(), () => 0f);
        Loaded(dormant, SharedTable.Main, SharedColumn.Score, false, out var l10);
        Check("read: no backend is the Unavailable state", l10.page.status == LeaderboardStatus.Unavailable);
        fake.SignedIn = false;
        Loaded(s, SharedTable.Main, SharedColumn.Score, false, out var l11);
        Check("read: signed out is the NotSignedIn state", l11.page.status == LeaderboardStatus.NotSignedIn);
        fake.SignedIn = true;
        fake.DeferLoads = true;
        unix += 1000;
        SharedLeaderboardService.Loaded pending = null;
        s.LoadBoard(SharedTable.Main, SharedColumn.Score, false, l => pending = l);
        Check("read: a deferred load stays loading", pending == null);
        fake.CompleteLoads();
        Check("read: and completes later", pending != null && pending.page.Ok);
        fake.DeferLoads = false;
    }

    // Paging past the top 10: cursor queries of at most 25 rows, ranks that continue, no skipped or repeated player at a
    // page boundary (ties included), a cap of 100 rows, and the 5-minute cache per page.
    static void Paging()
    {
        var s = Service();
        for (int i = 0; i < 130; i++)   // many ties on score (every 4 players share one) and on dust
            fake.Seed(SharedTable.Main, "u" + i.ToString("D3"), Player("P" + i, 10000 - (i / 4) * 10, 50 + (i / 7) * 10, i % 5, 1 + i % 9));
        foreach (var column in new[] { SharedColumn.Score, SharedColumn.Dust, SharedColumn.Worlds })
        {
            fake.AfterCalls = 0; fake.AfterLimits.Clear();
            Loaded(s, SharedTable.Main, column, true, out var first);
            var all = new List<LeaderboardEntry>(first.page.entries);
            Check("paging " + column + ": the first page is the top 10", all.Count == 10 && all[0].rank == 1 && fake.AfterCalls == 0);
            while (all.Count < SharedLeaderboardService.MaxRows + 20)
            {
                SharedLeaderboardService.Loaded more = null;
                s.LoadMore(SharedTable.Main, column, SharedCursor.From(all[all.Count - 1]), all.Count + 1, l => more = l);
                if (more == null || !more.page.Ok || more.page.entries.Count == 0) break;
                all.AddRange(more.page.entries);
            }
            var ids = new HashSet<string>();
            bool dup = false, ranks = true, order = true;
            for (int i = 0; i < all.Count; i++)
            {
                if (!ids.Add(all[i].playerId)) dup = true;
                if (all[i].rank != i + 1) ranks = false;
                if (i > 0 && all[i].value > all[i - 1].value) order = false;
            }
            Check("paging " + column + ": stops at the 100-row cap", all.Count == SharedLeaderboardService.MaxRows);
            Check("paging " + column + ": no player skipped or repeated across page boundaries (ties included)", !dup && ids.Count == 100);
            Check("paging " + column + ": ranks continue 1..100 in sort order", ranks && order);
            bool limits = fake.AfterLimits.Count > 0;
            foreach (int l in fake.AfterLimits) if (l > SharedBoardLimits.MaxListLimit || !SharedBoardLimits.AllowList(l)) limits = false;
            Check("paging " + column + ": every cursor query asks for 25 rows or fewer (the rules cap), 25 + 25 + 25 + 15", limits
                  && fake.AfterLimits.Count == 4 && fake.AfterLimits[3] == 15);
            Check("paging " + column + ": the cursor is the last row held (tab number, score, uid)",
                  fake.LastCursor.uid == all[84].playerId && fake.LastCursor.primary == all[84].value);
        }
        // Reads cost nothing again within the cache window; a new first page drops the pages behind it.
        unix += 301;   // every cached page has expired; the next first page is read fresh and drops the pages behind it
        fake.AfterCalls = 0;
        Loaded(s, SharedTable.Main, SharedColumn.Score, false, out var again);
        var cur = SharedCursor.From(again.page.entries[9]);
        s.LoadMore(SharedTable.Main, SharedColumn.Score, cur, 11, l => { });
        s.LoadMore(SharedTable.Main, SharedColumn.Score, cur, 11, l => { });
        Check("paging: the same page twice is one read within 5 minutes", fake.AfterCalls == 1);
        unix += 301;
        s.LoadMore(SharedTable.Main, SharedColumn.Score, cur, 11, l => { });
        Check("paging: and a fresh read after 5 minutes", fake.AfterCalls == 2);
        SharedLeaderboardService.Loaded beyond = null;
        s.LoadMore(SharedTable.Main, SharedColumn.Score, cur, 101, l => beyond = l);
        Check("paging: nothing is asked past row 100", beyond != null && beyond.page.Ok && beyond.page.entries.Count == 0 && fake.AfterCalls == 2);
        fake.Fail = SharedResult.Offline;
        SharedLeaderboardService.Loaded failed = null;
        s.LoadMore(SharedTable.Main, SharedColumn.Dust, cur, 11, l => failed = l);
        Check("paging: a failed page is an error page, never an exception", failed != null && !failed.page.Ok);
        fake.Fail = null;
        fake.SignedIn = false;
        SharedLeaderboardService.Loaded signedOut = null;
        s.LoadMore(SharedTable.Main, SharedColumn.Score, cur, 11, l => signedOut = l);
        Check("paging: signed out is the NotSignedIn state", signedOut != null && signedOut.page.status == LeaderboardStatus.NotSignedIn);
        fake.SignedIn = true;
    }

    static void Loaded(SharedLeaderboardService s, SharedTable t, SharedColumn c, bool force, out SharedLeaderboardService.Loaded result)
    {
        SharedLeaderboardService.Loaded got = null;
        s.LoadBoard(t, c, force, l => got = l);
        result = got ?? new SharedLeaderboardService.Loaded { page = LeaderboardPage.Failed(LeaderboardStatus.Error) };
    }

    // ---- 5 sync now, delete ----

    static void SyncAndDelete()
    {
        var s = Service();
        // Season 3: the backfill offers only this device's runs of the board season (SeasonBestKey), never the native
        // marks or the saved best (the native boards keep their bests across seasons: a Season 2 score must not reach the
        // Season 3 board).
        var marks = LeaderboardService.ScoreTable.Load(LeaderboardService.SubmittedKey);
        marks.Set(LeaderboardBoards.TopScore, 9000, LeaderboardRunTag.Encode(5, 4, 2, 3, 0, 150, 2, 0, 9000));
        marks.Set(LeaderboardBoards.BoostedRuns, 8000, LeaderboardRunTag.Encode(5, 4, 2, 3, 0, 900, 2, 1));
        marks.Save(LeaderboardService.SubmittedKey);
        PlayerPrefs.SetInt(LeaderboardService.NormalBestKey, 9500);
        Check("sync: the native marks and the saved best (earlier seasons) are not offered", s.SyncNow() == 0 && fake.UploadCalls == 0);
        // Runs finished while sharing was off are kept for the season, and the backfill sends them.
        SharedLeaderboardService.SharingOn = false;
        Check("sync: sharing off queues nothing", s.OfferRun(Stats(4000, 1.5f, 2, 5), finished: true) == 0 && !s.HasPending);
        s.OfferRun(Stats(3000, 9f, 2, 5, 1), finished: true);
        SharedLeaderboardService.SharingOn = true;
        Check("sync: the season's runs are recorded whatever the switch says",
              s.SeasonBest(SharedTable.Main).score == 4000 && s.SeasonBest(SharedTable.Power).score == 3000
              && s.SeasonBest(SharedTable.Main).season == SeasonConfig.BoardSeason);
        int queued = s.SyncNow();
        Check("sync: the season's runs are queued for both tables", queued >= 3);
        var main = fake.Get(SharedTable.Main, fake.Uid);
        var power = fake.Get(SharedTable.Power, fake.Uid);
        Check("sync: Main takes the season's best run with its details",
              main != null && main.score == 4000 && main.dust == 150 && main.worlds == 2 && main.run.ship == 5 && main.season == SeasonConfig.BoardSeason);
        Check("sync: Power-Ups takes its run", power != null && power.score == 3000 && power.run.powerUps == 1);
        Check("sync: nothing is written twice", fake.UploadCalls == 2);

        s = Service();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        s.OfferRun(Stats(1234, 1f, 1));
        Check("sync: developer mode records and sends nothing", s.SyncNow() == 0 && fake.UploadCalls == 0 && s.SeasonBest(SharedTable.Main).IsEmpty);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        s = Service();
        SharedLeaderboardService.SharingOn = false;
        s.OfferRun(Stats(1234, 1f, 1));
        Check("sync: sharing off sends nothing", s.SyncNow() == 0 && fake.UploadCalls == 0);
        SharedLeaderboardService.SharingOn = true;

        // Delete my shared scores.
        s = Service();
        s.OfferRun(Stats(9000, 1f, 2));
        s.OfferRun(Stats(8000, 1f, 2, 7, 1));
        Advance(s, 3f);
        s.OfferRun(Stats(9500, 1f, 2));   // queued, not yet sent
        SharedLeaderboardService.DeleteReport report = null;
        s.DeleteMyScores(r => report = r);
        Check("delete: both tables' documents and the Auth user are removed",
              report != null && report.docsDeleted && report.authDeleted
              && fake.Get(SharedTable.Main, "uid-local") == null && fake.Get(SharedTable.Power, "uid-local") == null);
        Check("delete: the queue, the records and the cache are forgotten, sharing is off",
              !s.HasPending && !PlayerPrefs.HasKey(SharedLeaderboardService.SubmittedKey) && !SharedLeaderboardService.SharingOn);
        Check("delete: nothing is queued afterwards", s.OfferRun(Stats(9999, 1f, 2)) == 0);
        SharedLeaderboardService.SharingOn = true;

        s = Service();
        fake.AuthDeleteSucceeds = false;
        s.OfferRun(Stats(9000, 1f, 2));
        Advance(s, 3f);
        s.DeleteMyScores(r => report = r);
        Check("delete: when the Auth user cannot be deleted the player is signed out instead",
              report.docsDeleted && !report.authDeleted && !fake.IsSignedIn);
        SharedLeaderboardService.SharingOn = true;

        s = Service();
        s.OfferRun(Stats(9000, 1f, 2));
        Advance(s, 3f);
        fake.DeleteFails = true;
        s.DeleteMyScores(r => report = r);
        Check("delete: offline changes nothing", !report.docsDeleted && fake.Get(SharedTable.Main, "uid-local") != null && SharedLeaderboardService.SharingOn);
    }

    // ---- 6b DELETE MY DATA with no connection ----
    // The delete's acknowledgement never comes while offline. It must not hold the session (season bests are still recorded, the
    // panel gets its answer), nothing may be uploaded before the delete has gone through, and it is tried again later.
    static void DeleteOffline()
    {
        var s = Service();
        s.OfferRun(Stats(9000, 1f, 2));
        Advance(s, 3f);
        Check("offline delete: the row is on the board", fake.Get(SharedTable.Main, "uid-local") != null);
        fake.DeleteNeverAnswers = true;
        int answers = 0; SharedLeaderboardService.DeleteReport report = null;
        s.DeleteMyScores(r => { report = r; answers++; });
        Check("offline delete: asked, no answer yet", fake.DeleteCalls == 1 && answers == 0);
        Advance(s, 30f);
        Check("offline delete: the panel is answered after a wait (not deleted), once", answers == 1 && report != null && !report.docsDeleted);
        s.OfferRun(Stats(9500, 1f, 2));
        Check("offline delete: a run flown meanwhile is still recorded as the device's season best (" + s.SeasonBest(SharedTable.Main).score + ")",
              s.SeasonBest(SharedTable.Main).score == 9500);
        int uploads = fake.UploadCalls;
        Advance(s, 5f); s.Flush(); s.SyncNow();
        Check("offline delete: nothing is uploaded before the delete has gone through", fake.UploadCalls == uploads && fake.Get(SharedTable.Main, "uid-local").score == 9000);
        // back online: it is tried again by itself and goes through
        fake.DeleteNeverAnswers = false;
        for (int i = 0; i < 6 && fake.Get(SharedTable.Main, "uid-local") != null; i++) Advance(s, 30f);
        Check("offline delete: tried again later, the row is gone, sharing is off, the panel is not answered twice",
              fake.DeleteCalls >= 2 && fake.Get(SharedTable.Main, "uid-local") == null && !SharedLeaderboardService.SharingOn && answers == 1 && !s.HasPending);
        SharedLeaderboardService.SharingOn = true;

        // the acknowledgement that arrives late (the first call's) finishes it too
        s = Service();
        s.OfferRun(Stats(9000, 1f, 2));
        Advance(s, 3f);
        fake.DeleteNeverAnswers = true;
        s.DeleteMyScores(r => { });
        Advance(s, 30f);
        var held = fake.HeldDelete;
        fake.DeleteNeverAnswers = false;
        if (held != null) held(true, true);
        s.OfferRun(Stats(9900, 1f, 2));
        Advance(s, 3f); Advance(s, 13f);
        Check("offline delete: a late acknowledgement settles it: sharing off, nothing queued or sent after",
              held != null && !SharedLeaderboardService.SharingOn && !s.HasPending);
        SharedLeaderboardService.SharingOn = true;

        // owed across a restart: the next launch finishes it before anything can be sent
        s = Service();
        s.OfferRun(Stats(9000, 1f, 2));
        Advance(s, 3f);
        fake.DeleteNeverAnswers = true;
        s.DeleteMyScores(r => { });
        var keptFake = fake;
        var relaunched = new SharedLeaderboardService(keptFake, () => now) { PlatformSignedIn = () => true, Disconnected = () => false };
        keptFake.DeleteNeverAnswers = false;
        relaunched.OfferRun(Stats(9700, 1f, 2));
        for (int i = 0; i < 6 && keptFake.Get(SharedTable.Main, "uid-local") != null; i++) { now += 30f; keptFake.Now = 1000000 + now; relaunched.Tick(); }
        Check("offline delete: after a restart the delete still goes through, and the 9700 run was never uploaded",
              keptFake.Get(SharedTable.Main, "uid-local") == null && !SharedLeaderboardService.SharingOn);
        SharedLeaderboardService.SharingOn = true;
        Context();
    }

    // An owed delete belongs to the account that asked: A asks offline, signs out, B signs in on the same device, then A returns.
    static void DeleteOwedPerAccount()
    {
        var s = Service();
        s.OfferRun(Stats(9000, 1f, 2));
        Advance(s, 3f);
        fake.DeleteNeverAnswers = true;
        s.DeleteMyScores(r => { });
        Advance(s, 30f);
        int asked = fake.DeleteCalls;
        fake.DeleteNeverAnswers = false;
        // (accounts change as in the game: signed out, and the service signs the next one in itself)
        fake.Seed(SharedTable.Main, "uid-second", Row(700, 100, 1, SeasonConfig.BoardSeason));
        fake.SignedIn = false; fake.Uid = "uid-second";
        for (int i = 0; i < 8; i++) Advance(s, 70f);
        Check("owed delete: another account signs in: nothing of its is deleted", fake.IsSignedIn && fake.DeleteCalls == asked && fake.Get(SharedTable.Main, "uid-second") != null);
        Check("owed delete: ... its sharing stays on and nothing of the first account's is owed to it", SharedLeaderboardService.SharingOn && !s.DeleteOwed);
        s.OfferRun(Stats(1200, 1f, 1));
        Advance(s, 3f); Advance(s, 13f);
        Check("owed delete: ... it uploads its own runs, not the first account's best (" + fake.Get(SharedTable.Main, "uid-second").score + ")",
              fake.Get(SharedTable.Main, "uid-second").score == 1200);
        Check("owed delete: ... and it is still owed to the first", SharedLeaderboardService.DeleteOwedFor("uid-local") && fake.Get(SharedTable.Main, "uid-local") != null);
        fake.SignedIn = false; fake.Uid = "uid-local";
        for (int i = 0; i < 4; i++) Advance(s, 70f);
        Check("owed delete: the first account is back: its row goes, its sharing is off, nothing is owed",
              fake.Get(SharedTable.Main, "uid-local") == null && !SharedLeaderboardService.SharingOn && !SharedLeaderboardService.DeleteOwedFor("uid-local"));
        Check("owed delete: ... and the other account's row is still there", fake.Get(SharedTable.Main, "uid-second").score == 1200);
        // the other one again: the switch is the device's, and it is turned back on as after any delete
        fake.SignedIn = false; fake.Uid = "uid-second";
        SharedLeaderboardService.SharingOn = true;
        Advance(s, 70f); s.Flush(); Advance(s, 16f);
        Check("owed delete: the other account has its own best back, not the deleted account's (" + s.SeasonBest(SharedTable.Main).score + ")",
              fake.IsSignedIn && s.SeasonBest(SharedTable.Main).score == 1200 && fake.Get(SharedTable.Main, "uid-second").score == 1200);

        // a flag from before it named an account: dropped, nobody's rows are touched
        s = Service();
        s.OfferRun(Stats(9000, 1f, 2));
        Advance(s, 3f);
        PlayerPrefs.SetInt(SharedLeaderboardService.LegacyDeleteOwedKey, 1);
        for (int i = 0; i < 4; i++) Advance(s, 30f);
        Check("owed delete: a flag with no account deletes nothing and is forgotten",
              fake.DeleteCalls == 0 && fake.Get(SharedTable.Main, "uid-local") != null && !PlayerPrefs.HasKey(SharedLeaderboardService.LegacyDeleteOwedKey));
        SharedLeaderboardService.SharingOn = true;
        Context();
    }

    // ---- 7 seasons ----

    static SharedDoc Row(long score, long dust, int worlds, int season, int ship = 3)
    {
        var d = new SharedDoc { name = "P", platform = SharedBoardLimits.Android, season = season };
        var r = SharedRun.Blank(); r.score = score; r.dust = dust; r.worlds = worlds; r.ship = ship; r.hearts = 4;
        d.Offer(r);
        return d;
    }

    static void Seasons()
    {
        int cur = SeasonConfig.BoardSeason;
        int arch = SeasonConfig.ArchiveSeason;
        Check("seasons: BoardSeason 3 and the game season (economy) 3 since the Season 3 reset, the archive is Season 2",
              cur == 3 && SeasonConfig.CurrentSeason == 3 && arch == 2 && SeasonConfig.BoardSeasons.Length == 2
              && SeasonConfig.BoardSeasons[0] == cur && SeasonConfig.BoardSeasons[1] == arch);
        Check("seasons: the badge tags read S1 / S2 / S3 (no season: S1); the caption reads SEASON 3",
              SeasonConfig.SeasonTag(0) == "S1" && SeasonConfig.SeasonTag(1) == "S1" && SeasonConfig.SeasonTag(2) == "S2"
              && SeasonConfig.SeasonTag(3) == "S3" && SeasonConfig.SeasonLabel(cur) == "SEASON 3");
        Check("seasons: the live season reads main / power, the archive s2_main / s2_power; delete covers all four",
              SharedBoardLimits.Collection(SharedTable.Main, cur) == "main" && SharedBoardLimits.Collection(SharedTable.Power, cur) == "power"
              && SharedBoardLimits.Collection(SharedTable.Main, arch) == "s2_main" && SharedBoardLimits.Collection(SharedTable.Power, arch) == "s2_power"
              && SeasonConfig.AllSharedCollections.Length == 4 && System.Array.IndexOf(SeasonConfig.AllSharedCollections, "s2_main") >= 0
              && System.Array.IndexOf(SeasonConfig.AllSharedCollections, "s2_power") >= 0);
        Check("seasons: a row without a season (an older build) is Season 1", new SharedDoc().EffectiveSeason == 1 && Row(1, 0, 0, 0).EffectiveSeason == 1);

        // The merge (what the transaction writes).
        bool ch;
        var s2Row = Row(50000, 9000, 12, arch, 5);
        var s3Overlay = Row(1200, 200, 1, cur, 1);
        var first = SharedBoardMerge.Apply(s2Row, s3Overlay, "KANEDA", out ch);
        Check("seasons: the first Season 3 write replaces a Season 2 row outright, even lower, tagged season 3",
              ch && first.score == 1200 && first.dust == 200 && first.worlds == 1 && first.run.ship == 1 && first.season == cur && first.name == "KANEDA");
        var fromS1 = SharedBoardMerge.Apply(Row(50000, 9000, 12, 0, 5), s3Overlay, "KANEDA", out ch);
        Check("seasons: it replaces a Season 1 row the same way", ch && fromS1.score == 1200 && fromS1.season == cur);
        var lower = SharedBoardMerge.Apply(first, Row(900, 100, 1, cur, 2), "KANEDA", out ch);
        Check("seasons: later Season 3 writes are best-of within the season", !ch && lower.score == 1200 && lower.run.ship == 1);
        var higher = SharedBoardMerge.Apply(first, Row(3000, 100, 1, cur, 2), "KANEDA", out ch);
        Check("seasons: a better Season 3 run improves the Season 3 row", ch && higher.score == 3000 && higher.dust == 200 && higher.season == cur);
        var oldClient = SharedBoardMerge.Apply(first, Row(99999, 99999, 99, arch), "OLD", out ch);
        Check("seasons: client guard: a 1.4.x write (season 2) never writes over a Season 3 row",
              !ch && oldClient.score == 1200 && oldClient.season == cur && oldClient.name == "KANEDA");
        var created = SharedBoardMerge.Apply(null, s3Overlay, "NEW", out ch);
        Check("seasons: a new player's first row is created in Season 3", ch && created.season == cur && created.score == 1200);
        var sameS2 = SharedBoardMerge.Apply(s2Row, Row(60000, 0, 0, arch), "KANEDA", out ch);
        Check("seasons: a 1.4.x build still improves its own Season 2 row (and leaves it Season 2)", ch && sameS2.score == 60000 && sameS2.EffectiveSeason == arch);

        // The rules mirror (firebase/firestore.rules seasonOk; the vectors check both against each other).
        string prov = SharedBoardLimits.ProviderAndroid;
        Check("seasons: rules: a lower best is allowed only when the season goes up",
              SharedBoardLimits.AllowUpdate(s2Row, first, SharedTable.Main, 100, prov)
              && !SharedBoardLimits.AllowUpdate(higher, first, SharedTable.Main, 100, prov));
        var clobber = Row(99999, 99999, 99, arch);
        Check("seasons: rules: a 1.4.x write (season 2) onto a Season 3 row is refused, even every best higher",
              !SharedBoardLimits.AllowUpdate(first, clobber, SharedTable.Main, 100, prov));
        Check("seasons: rules: a season above the cap is refused", !SharedBoardLimits.AllowCreate(Row(1, 0, 0, SharedBoardLimits.MaxSeason + 1), SharedTable.Main, prov));

        // A FRESH 1.5.0 PLAYER: the device and the server are as 1.4.x left them (a Season 2 row with 40 rounds, a queued
        // Season 2 run, the Season 2 record, 2 rounds not yet sent); the archive copy holds the Season 2 row.
        var svc = Service();
        var s2Mine = WithRounds(Row(50000, 9000, 12, arch, 5), 40);
        fake.Seed(SharedTable.Main, fake.Uid, s2Mine);
        fake.SeedArchive(SharedTable.Main, fake.Uid, s2Mine);
        fake.Seed(SharedTable.Main, "s2-other", Row(70000, 100, 3, arch));
        fake.SeedArchive(SharedTable.Main, "s2-other", Row(70000, 100, 3, arch));
        fake.SeedArchive(SharedTable.Main, "s1-only", Row(80000, 100, 3, 0));
        PlayerPrefs.SetString(SharedLeaderboardService.BoundUidKey, fake.Uid);
        PlayerPrefs.SetString(SharedLeaderboardService.SubmittedKey,
            "{\"main\":{\"name\":\"KANEDA\",\"platform\":\"android\",\"score\":50000,\"dust\":9000,\"worlds\":12,\"season\":2,\"rounds\":40},\"power\":{}}");
        PlayerPrefs.SetString(SharedLeaderboardService.PendingKey,
            "{\"main\":{\"name\":\"\",\"platform\":\"\",\"score\":60000,\"dust\":0,\"worlds\":0,\"season\":2},\"power\":{}}");
        PlayerPrefs.SetString(SharedLeaderboardService.RoundsKey, "{\"main\":2,\"power\":0}");
        PlayerPrefs.SetString(SharedLeaderboardService.CacheKey(SharedTable.Main, SharedColumn.Score), "{}");
        PlayerPrefs.DeleteKey(SharedLeaderboardService.BoardSeasonKey);
        Check("fresh 1.5.0: the board-season reset runs once", SharedLeaderboardService.MigrateBoardSeason() && !SharedLeaderboardService.MigrateBoardSeason()
              && PlayerPrefs.GetInt(SharedLeaderboardService.BoardSeasonKey) == cur);
        Check("fresh 1.5.0: the queued Season 2 run and the Season 2 record are gone, the old one-order page too",
              !svc.Pending(SharedTable.Main).IsFull && !svc.Submitted(SharedTable.Main).IsFull
              && !PlayerPrefs.HasKey(SharedLeaderboardService.CacheKey(SharedTable.Main, SharedColumn.Score)));
        Check("fresh 1.5.0: the unsent rounds and the uid binding stay (rounds are lifetime)",
              svc.UnsentRounds(SharedTable.Main) == 2 && PlayerPrefs.GetString(SharedLeaderboardService.BoundUidKey, "") == fake.Uid);
        Check("fresh 1.5.0: nothing from Season 2 is sent (the rounds wait for the first Season 3 best)", !svc.HasPending);
        Advance(svc, 30f);
        Check("fresh 1.5.0: no upload, the Season 2 row is untouched", fake.UploadCalls == 0 && fake.Get(SharedTable.Main, fake.Uid).score == 50000);
        Check("fresh 1.5.0: no Season 3 best known yet", svc.KnownBest(SharedTable.Main, SharedColumn.Score) == 0);
        Loaded(svc, SharedTable.Main, SharedColumn.Score, false, out var s3);
        Check("fresh 1.5.0: the S3 board (the default) is not empty: the player still shows their Season 2 row, badged S2, until their first Season 3 score",
              s3.page.Ok && s3.page.entries.Count == 2 && s3.page.hasPlayer && s3.page.player.rank == 2 && s3.page.player.runScore == 50000
              && s3.page.entries[1].isLocalPlayer && s3.page.entries[1].season == arch && LeaderboardPanel.PastSeason(s3.page.entries[1])
              && SeasonConfig.SeasonTag(s3.page.entries[1].season) == "S2" && s3.page.entries[0].playerId == "s2-other" && LeaderboardPanel.PastSeason(s3.page.entries[0])
              && fake.LoadSeasons[fake.LoadSeasons.Count - 1] == cur);
        SharedLeaderboardService.Loaded s2 = null;
        svc.LoadBoard(SharedTable.Main, SharedColumn.Score, arch, false, l => s2 = l);
        Check("fresh 1.5.0: the S2 board keeps the Season 2 history, the player's row in it",
              s2 != null && s2.page.Ok && s2.page.entries.Count == 3 && s2.page.hasPlayer && s2.page.player.runScore == 50000
              && s2.page.entries[0].playerId == "s1-only" && fake.LoadSeasons[fake.LoadSeasons.Count - 1] == arch);
        Check("fresh 1.5.0: in the S2 view only the Season 1 row carries a badge (S1)",
              LeaderboardPanel.PastSeason(s2.page.entries[0], arch) && !LeaderboardPanel.PastSeason(s2.page.entries[1], arch)
              && SeasonConfig.SeasonTag(s2.page.entries[0].season) == "S1");

        // THE FIRST SEASON 3 SCORE: lower than the Season 2 best, it still goes up, as Season 3; the archive is untouched.
        Check("first S3 score: queued in every column despite the higher Season 2 best", svc.OfferRun(Stats(1200, 2f, 1, 1), finished: true) == 3);
        Advance(svc, 3f);
        var mine = fake.Get(SharedTable.Main, fake.Uid);
        Check("first S3 score: the upload says season 3 and replaces the live row",
              fake.Uploads.Count == 1 && fake.Uploads[0].season == cur && mine.score == 1200 && mine.season == cur
              && svc.Submitted(SharedTable.Main).season == cur && !svc.HasPending);
        Check("first S3 score: lifetime rounds carry over (40 on the server + 2 unsent + this run)", mine.rounds == 43 && svc.UnsentRounds(SharedTable.Main) == 0);
        var archived = fake.GetArchived(SharedTable.Main, fake.Uid);
        Check("first S3 score: the Season 2 archive row is untouched", archived != null && archived.score == 50000 && archived.season == arch && archived.rounds == 40);
        Loaded(svc, SharedTable.Main, SharedColumn.Score, true, out s3);
        Check("first S3 score: the S3 board lists the player's new Season 3 row at #1, ABOVE the higher Season 2 row of another player, no badge on it",
              s3.page.Ok && s3.page.entries.Count == 2 && s3.page.entries[0].isLocalPlayer && s3.page.entries[0].rank == 1 && s3.page.entries[0].runScore == 1200
              && s3.page.hasPlayer && s3.page.player.rank == 1 && !LeaderboardPanel.PastSeason(s3.page.entries[0])
              && LeaderboardPanel.PastSeason(s3.page.entries[1]) && s3.page.entries[1].rank == 2 && s3.page.entries[1].runScore == 70000);
        svc.LoadBoard(SharedTable.Main, SharedColumn.Score, arch, true, l => s2 = l);
        Check("first S3 score: the S2 board still shows the player's Season 2 best", s2.page.Ok && s2.page.hasPlayer && s2.page.player.runScore == 50000);

        // A 1.4.x client of the same player still running: its Season 2 write can not touch the Season 3 row.
        var oldDevice = Row(99999, 99999, 99, arch);
        SharedResult oldResult = SharedResult.Error;
        SharedDoc oldDoc = null;
        fake.Upload(SharedTable.Main, "OLD", oldDevice, (r, d) => { oldResult = r; oldDoc = d; });
        Check("1.4.x client: its write leaves the Season 3 row as it was",
              fake.Get(SharedTable.Main, fake.Uid).score == 1200 && fake.Get(SharedTable.Main, fake.Uid).season == cur && fake.Uploads.Count == 1);

        // Reads: the S3 view holds every player's latest row, ranked together (a 1.4.x player's Season 2 row stays on it,
        // badged S2); its own cache key (the live key it always had); the archive's pages are their own.
        svc = Service();
        PlayerPrefs.SetInt(SharedLeaderboardService.BoardSeasonKey, cur);
        for (int i = 0; i < 40; i++) fake.Seed(SharedTable.Main, "r" + i.ToString("D2"), Row(10000 - i * 100, 100 + i, i % 7, i % 4 == 0 ? arch : cur));
        for (int i = 0; i < 30; i++) fake.SeedArchive(SharedTable.Main, "a" + i.ToString("D2"), Row(90000 - i * 100, 100 + i, i % 7, i % 3 == 0 ? 0 : arch));
        Loaded(svc, SharedTable.Main, SharedColumn.Score, false, out var live);
        bool ranked = true;
        int s2Rows = 0;
        for (int i = 0; i < live.page.entries.Count; i++) { if (LeaderboardPanel.PastSeason(live.page.entries[i])) s2Rows++; ranked &= live.page.entries[i].rank == i + 1; }
        Check("reads: the S3 board lists the Season 3 rows first (by score), every Season 2 row after them, ranks continuous",
              live.page.entries.Count == 10 && ranked && live.page.entries[0].playerId == "r01" && s2Rows == 0
              && !LeaderboardPanel.PastSeason(live.page.entries[0]) && !LeaderboardPanel.PastSeason(live.page.entries[1]));
        SharedLeaderboardService.Loaded more = null;
        svc.LoadMore(SharedTable.Main, SharedColumn.Score, SharedCursor.From(live.page.entries[live.page.entries.Count - 1]), 11, l => more = l);
        Check("reads: the next S3 page continues the same ranking", more != null && more.page.Ok && more.page.entries.Count == 25
              && more.page.entries[0].rank == 11 && more.page.entries[0].playerId == "r14" && fake.LoadSeasons[fake.LoadSeasons.Count - 1] == cur);
        SharedLeaderboardService.Loaded old = null;
        svc.LoadBoard(SharedTable.Main, SharedColumn.Score, arch, false, l => old = l);
        int badged = 0;
        foreach (var e in old.page.entries) if (LeaderboardPanel.PastSeason(e, arch)) badged++;
        Check("reads: the S2 board reads the archive, its Season 1 rows badged S1", old.page.Ok && old.page.entries.Count == 10
              && old.page.entries[0].playerId == "a00" && badged == 4);
        svc.LoadMore(SharedTable.Main, SharedColumn.Score, arch, SharedCursor.From(old.page.entries[9]), 11, l => more = l);
        Check("reads: the next S2 page continues the archive", more.page.Ok && more.page.entries.Count == 20 && more.page.entries[0].playerId == "a10");
        Check("reads: each season has its own cached page: the live key is the one it always was, the archive adds _a2",
              SharedLeaderboardService.CacheKey(SharedTable.Main, SharedColumn.Score, cur) == SharedLeaderboardService.CachePrefix + "0_0"
              && SharedLeaderboardService.CacheKey(SharedTable.Main, SharedColumn.Score, arch) == SharedLeaderboardService.CachePrefix + "0_0_a2"
              && PlayerPrefs.HasKey(SharedLeaderboardService.CacheKey(SharedTable.Main, SharedColumn.Score, cur))
              && PlayerPrefs.HasKey(SharedLeaderboardService.CacheKey(SharedTable.Main, SharedColumn.Score, arch)));
        int loads = fake.LoadCalls;
        Loaded(svc, SharedTable.Main, SharedColumn.Score, false, out live);
        svc.LoadBoard(SharedTable.Main, SharedColumn.Score, arch, false, l => old = l);
        Check("reads: both pages are served from their caches", fake.LoadCalls == loads && live.fromCache && old.fromCache
              && live.page.entries[0].playerId == "r01" && old.page.entries[0].playerId == "a00");

        // DELETE MY DATA removes the archive row as well.
        svc = Service();
        PlayerPrefs.SetInt(SharedLeaderboardService.BoardSeasonKey, cur);
        fake.Seed(SharedTable.Main, fake.Uid, Row(1200, 0, 0, cur));
        fake.SeedArchive(SharedTable.Main, fake.Uid, Row(50000, 0, 0, arch));
        fake.SeedArchive(SharedTable.Power, fake.Uid, Row(40000, 0, 0, arch));
        SharedLeaderboardService.DeleteReport report = null;
        svc.DeleteMyScores(r => report = r);
        Check("delete: the live rows and the Season 2 archive rows go", report != null && report.docsDeleted
              && fake.Get(SharedTable.Main, fake.Uid) == null && fake.GetArchived(SharedTable.Main, fake.Uid) == null
              && fake.GetArchived(SharedTable.Power, fake.Uid) == null);

        // the retired filter's device-local keys are forgotten
        PlayerPrefs.SetInt(SharedLeaderboardService.LegacySeasonFilterKey, 1);
        string legacyPage = SharedLeaderboardService.CacheKey(SharedTable.Main, SharedColumn.Score) + "_s1";
        PlayerPrefs.SetString(legacyPage, "{}");
        SharedLeaderboardService.ForgetSeasonFilter();
        Check("seasons: the old SEASON filter setting and its per-season pages are dropped",
              !PlayerPrefs.HasKey(SharedLeaderboardService.LegacySeasonFilterKey) && !PlayerPrefs.HasKey(legacyPage));
    }

    // ---- 6 the hook ----

    // ---- 8 lifetime rounds ----

    // The live board lists every Season 3 row above every older row (S2 / S1), each group by the tab's own order, ranks continuous.
    static void RankGroups()
    {
        int cur = SeasonConfig.BoardSeason, arch = SeasonConfig.ArchiveSeason;
        Check("groups: the rank group is 0 for a live-season row and 1 for any older one; the archive is one group",
              SharedBoardLimits.RankGroup(cur, cur) == 0 && SharedBoardLimits.RankGroup(arch, cur) == 1 && SharedBoardLimits.RankGroup(1, cur) == 1
              && SharedBoardLimits.RankGroup(arch, arch) == 0 && SharedBoardLimits.RankGroup(1, arch) == 0);
        var s = Service();
        // 60 players: every third is Season 2, every seventh Season 1 (no season field); the older rows have the HIGHEST bests.
        for (int i = 0; i < 60; i++)
        {
            int season = i % 7 == 0 ? 0 : i % 3 == 0 ? arch : cur;
            long boost = season == cur ? 0 : 50000;
            fake.Seed(SharedTable.Main, "g" + i.ToString("D2"), Row(10000 - i * 10 + boost, 100 + i * 3 + boost, i % 5, season));
        }
        foreach (var column in new[] { SharedColumn.Score, SharedColumn.Dust, SharedColumn.Worlds })
        {
            Loaded(s, SharedTable.Main, column, true, out var first);
            var all = new List<LeaderboardEntry>(first.page.entries);
            while (all.Count < 60)
            {
                SharedLeaderboardService.Loaded more = null;
                s.LoadMore(SharedTable.Main, column, SharedCursor.From(all[all.Count - 1]), all.Count + 1, l => more = l);
                if (more == null || !more.page.Ok || more.page.entries.Count == 0) break;
                all.AddRange(more.page.entries);
            }
            bool groups = true, ranks = true, order = true, seenOld = false;
            var ids = new HashSet<string>();
            for (int i = 0; i < all.Count; i++)
            {
                bool old = all[i].season != cur;
                if (old) seenOld = true; else if (seenOld) groups = false;   // a live row after an older one
                if (all[i].rank != i + 1) ranks = false;
                ids.Add(all[i].playerId);
                if (i > 0 && old == (all[i - 1].season != cur) && all[i].value > all[i - 1].value) order = false;
            }
            Check("groups " + column + ": every Season 3 row ranks above every older row, over page boundaries", all.Count == 60 && ids.Count == 60 && groups && seenOld);
            Check("groups " + column + ": ranks run 1..60 without a gap and each group keeps the tab's order", ranks && order);
            Check("groups " + column + ": the Season 1 and Season 2 rows are all there, ranked below the live ones",
                  all[all.Count - 1].season != cur && all[0].season == cur);
        }
        // The player's own row is ranked in the same order (on the first page).
        fake.Seed(SharedTable.Main, fake.Uid, Row(500, 5, 1, cur));
        unix += 301;   // the cached first pages have expired
        Loaded(s, SharedTable.Main, SharedColumn.Score, true, out var mineFirst);
        Check("groups: YOUR ROW is a live row: below the other live rows' scores it still ranks above every older row",
              mineFirst.page.hasPlayer && !LeaderboardPanel.PastSeason(mineFirst.page.player));
        var s2Page = new SharedBoardPager(s);
        s2Page.Start(SharedTable.Main, SharedColumn.Score, cur, true);
        while (s2Page.RequestMore()) { }
        int mineAt = s2Page.PlayerIndex, firstOld = -1;
        for (int i = 0; i < s2Page.Count; i++) if (s2Page.Rows[i].season != cur) { firstOld = i; break; }
        Check("groups: the pager ranks the player's live row above the first older row, and PlayerRank follows the rows",
              mineAt >= 0 && firstOld > mineAt && s2Page.PlayerRank == mineAt + 1);
        // The archive view is one frozen group in plain score order.
        fake.SeedArchive(SharedTable.Main, "x1", Row(100, 1, 1, arch));
        fake.SeedArchive(SharedTable.Main, "x2", Row(900, 1, 1, 0));
        fake.SeedArchive(SharedTable.Main, "x3", Row(500, 1, 1, arch));
        SharedLeaderboardService.Loaded arc = null;
        s.LoadBoard(SharedTable.Main, SharedColumn.Score, arch, true, l => arc = l);
        Check("groups: the S2 archive stays one list in score order", arc.page.Ok && arc.page.entries.Count == 3 && arc.page.entries[0].playerId == "x2"
              && arc.page.entries[1].playerId == "x3" && arc.page.entries[2].playerId == "x1");
    }

    // Last seen: the player's last login is bumped on launch / sign-in / resume, throttled, only while sharing is on, and
    // never changes a score, season, rank or updatedAt.
    static void LastSeen()
    {
        int cur = SeasonConfig.BoardSeason;
        // The rules' mirror.
        var row = Row(1000, 10, 1, cur);
        Check("last seen: rules mirror: a bump needs more than the hour gap, and a row", SharedBoardLimits.AllowTouch(row, 3601) && !SharedBoardLimits.AllowTouch(row, 3600)
              && !SharedBoardLimits.AllowTouch(row, 5) && !SharedBoardLimits.AllowTouch(null, 99999)
              && SharedBoardLimits.MinLastSeenGapSeconds < SharedLeaderboardService.LastSeenIntervalSeconds);
        // The label: last login wins, an older build's row falls back to its last update.
        long nowMs = 1800000000000L;
        LeaderboardAge.OverrideClockForTests(() => nowMs);
        var d = Row(1000, 10, 1, cur);
        d.updatedAtMs = nowMs - 10 * LeaderboardAge.DayMs;
        Check("last seen: a row without lastSeen shows its update time", SharedBoardRows.ToEntry(1, "u", d, SharedColumn.Score, false).ActivityMs == d.updatedAtMs);
        d.lastSeenMs = nowMs - 2 * LeaderboardAge.DayMs;
        var entry = SharedBoardRows.ToEntry(1, "u", d, SharedColumn.Score, false);
        Check("last seen: with lastSeen the row shows the login time (LAST SEEN, not last updated)", entry.ActivityMs == d.lastSeenMs && entry.updatedAtMs == d.updatedAtMs
              && LeaderboardFullRow.Updated(entry.ActivityMs) == "SEEN 2D" && LeaderboardFullRow.Updated(0) == LeaderboardFullRow.Dash);
        LeaderboardAge.OverrideClockForTests(null);
        var back = JsonUtility.FromJson<LeaderboardEntry>(JsonUtility.ToJson(entry));
        Check("last seen: the login time survives the page cache's JSON", back.lastSeenMs == entry.lastSeenMs && back.ActivityMs == entry.ActivityMs);

        // The service: signed in, a row on both tables.
        var s = Service();
        fake.Seed(SharedTable.Main, fake.Uid, Row(2000, 20, 2, cur));
        fake.Seed(SharedTable.Power, fake.Uid, WithPower(Row(900, 9, 1, cur)));
        fake.Get(SharedTable.Main, fake.Uid).updatedAtMs = 1000000L * 1000 - 5 * 3600000L;
        fake.Get(SharedTable.Power, fake.Uid).updatedAtMs = 1000000L * 1000 - 5 * 3600000L;
        var mainBefore = fake.Get(SharedTable.Main, fake.Uid);
        long scoreBefore = mainBefore.score, updatedBefore = mainBefore.updatedAtMs;
        int seasonBefore = mainBefore.season, roundsBefore = mainBefore.rounds;
        Advance(s, 1f);
        Check("last seen: the first tick after sign-in bumps both of the player's rows, once", fake.TouchCalls == 2 && fake.Touches.Count == 2 && s.TouchCount == 1
              && fake.Get(SharedTable.Main, fake.Uid).lastSeenMs > 0 && fake.Get(SharedTable.Power, fake.Uid).lastSeenMs > 0);
        var after = fake.Get(SharedTable.Main, fake.Uid);
        Check("last seen: a bump changes ONLY lastSeen: score, season, rounds and updatedAt stay", after.score == scoreBefore && after.updatedAtMs == updatedBefore
              && after.season == seasonBefore && after.rounds == roundsBefore && fake.UploadCalls == 0);
        Advance(s, 600f);
        Advance(s, 600f);
        Check("last seen: throttled: ticks inside the interval write nothing", fake.TouchCalls == 2);
        unix += SharedLeaderboardService.LastSeenIntervalSeconds; fake.Now += SharedLeaderboardService.LastSeenIntervalSeconds;
        Advance(s, 1f);
        Check("last seen: after the interval (a relaunch, a resume) the next tick bumps again", fake.TouchCalls == 4 && s.TouchCount == 2);
        // A relaunch inside the interval: a new service on the same prefs writes nothing.
        var again = new SharedLeaderboardService(fake, () => now) { PlatformSignedIn = () => true, Disconnected = () => false, PlayerName = () => "KANEDA", UnixNow = () => unix };
        Advance(again, 1f);
        Check("last seen: a relaunch inside the interval writes nothing (the time is kept on the device)", fake.TouchCalls == 4 && again.TouchCount == 0);

        // Sharing off: nothing is written, even after the interval.
        SharedLeaderboardService.SharingOn = false;
        unix += SharedLeaderboardService.LastSeenIntervalSeconds * 2; fake.Now += SharedLeaderboardService.LastSeenIntervalSeconds * 2;
        Advance(s, 1f);
        Check("last seen: sharing off writes nothing at all", fake.TouchCalls == 4 && !s.TouchLastSeen());
        SharedLeaderboardService.SharingOn = true;
        Advance(s, 1f);
        Check("last seen: turned back on, the next tick bumps", fake.TouchCalls == 6);

        // No row, signed out, offline.
        s = Service();
        PlayerPrefs.DeleteKey(SharedLeaderboardService.LastSeenKey);
        Advance(s, 1f);
        Check("last seen: a player with no row has nothing to bump: no row is created, nothing written", fake.TouchCalls == 2 && fake.Touches.Count == 0
              && fake.Get(SharedTable.Main, fake.Uid) == null && fake.UploadCalls == 0);
        s = Service(signedIn: false);
        fake.SignInSucceeds = false;
        Advance(s, 1f);
        Check("last seen: signed out of Firebase writes nothing", fake.TouchCalls == 0);
        s = Service();
        fake.Seed(SharedTable.Main, fake.Uid, Row(2000, 20, 2, cur));
        fake.Fail = SharedResult.Offline;
        Advance(s, 1f);
        int offlineCalls = fake.TouchCalls;
        Advance(s, 10f);
        Check("last seen: offline: tried once, not hammered (retries after a pause)", offlineCalls == 2 && fake.TouchCalls == 2);
        fake.Fail = null;
        Advance(s, SharedLeaderboardService.LastSeenRetrySeconds + 1f);
        Check("last seen: and bumped when the network is back", fake.TouchCalls == 4 && fake.Get(SharedTable.Main, fake.Uid).lastSeenMs > 0);

        // The server clock refuses a bump inside the hour (the rules): a full write counts as a login too.
        s = Service();
        fake.Seed(SharedTable.Main, fake.Uid, Row(2000, 20, 2, cur));
        fake.Get(SharedTable.Main, fake.Uid).updatedAtMs = (long)(fake.Now * 1000.0) - 60000L;   // written a minute ago
        SharedResult denied = SharedResult.Ok;
        fake.Touch(SharedTable.Main, r => denied = r);
        Check("last seen: the rules refuse a second bump inside the hour", denied == SharedResult.Denied);
        fake.Get(SharedTable.Main, fake.Uid).lastSeenMs = (long)(fake.Now * 1000.0) - 120000L;
        s.OfferRun(Stats(5000, 2f, 3), finished: true);
        Advance(s, 20f);
        var written = fake.Get(SharedTable.Main, fake.Uid);
        Check("last seen: a score write sends no lastSeen (it replaces the row; the label shows the write time until the next bump), so an app that ships before the rules still uploads scores",
              written.score == 5000 && written.lastSeenMs == 0 && written.updatedAtMs > 0
              && SharedBoardRows.ToEntry(1, "u", written, SharedColumn.Score, true).ActivityMs == written.updatedAtMs);

        // A bump that never answers (offline: the write waits for the network) is given up on and retried; a late answer is ignored.
        s = Service();
        fake.Seed(SharedTable.Main, fake.Uid, Row(2000, 20, 2, cur));
        fake.DeferTouch = true;
        Advance(s, 1f);
        Advance(s, 10f);
        Check("last seen: a bump still out is not sent twice", fake.TouchCalls == 2 && s.TouchCount == 1);
        Advance(s, SharedLeaderboardService.SendTimeoutSeconds + 1f);
        fake.DeferTouch = false;
        Advance(s, SharedLeaderboardService.LastSeenRetrySeconds + 1f);
        Check("last seen: it gives up on a call that never answers and bumps again after the retry pause", s.TouchCount == 2 && fake.Touches.Count == 1);
        fake.CompleteLoads();   // the first calls answer late
        Check("last seen: a late answer changes nothing", s.TouchCount == 2 && !s.TouchLastSeen());

        // Another account on the same device inside the interval is bumped at once (the stored time is per uid).
        fake.Uid = "uid-second";
        fake.Seed(SharedTable.Main, fake.Uid, Row(300, 3, 1, cur));
        int callsBefore = fake.TouchCalls;
        Advance(s, 1f);
        Check("last seen: a different account is not held back by the last one's throttle", fake.TouchCalls == callsBefore + 2);
        fake.Uid = "uid-local";

        // DELETE MY DATA forgets the throttle and turns sharing off.
        bool deleted = false;
        s.DeleteMyScores(r => deleted = r.docsDeleted);
        Check("last seen: DELETE MY DATA clears the device's last-bump time", deleted && !PlayerPrefs.HasKey(SharedLeaderboardService.LastSeenKey));
        SharedLeaderboardService.SharingOn = true;
    }

    // ---- 9 highest level ----

    static LeaderboardRunStats WithLevel(LeaderboardRunStats s, int level) { s.highestLevel = level; return s; }

    static void Level()
    {
        int cur = SeasonConfig.BoardSeason;
        string prov = SharedBoardLimits.ProviderAndroid;

        // The model: the run's level, the best across runs, merged, never lowered, restarted by a new season.
        var r = SharedRun.From(WithLevel(Stats(5000, 1f, 1), 12));
        Check("level: a run carries its highest LV", r.level == 12);
        var d = new SharedDoc { season = cur };
        d.Offer(r);
        var lower = SharedRun.From(WithLevel(Stats(9000, 1f, 1), 7));
        d.Offer(lower);
        Check("level: the best across runs stays 12 while a better-scoring run reached only LV 7", d.level == 12 && d.score == 9000);
        var higher = SharedRun.From(WithLevel(Stats(100, 0.1f, 0), 15));
        Check("level: a run that beats only the level changes the document", d.Offer(higher) && d.level == 15 && d.score == 9000);
        Check("level: the same level again changes nothing", !d.Offer(higher));
        bool ch;
        var ov = new SharedDoc { season = cur }; ov.Offer(SharedRun.From(WithLevel(Stats(10, 0.1f, 0), 4)));
        var kept = SharedBoardMerge.Apply(d, ov, "P", out ch);
        Check("level: the merge never lowers a stored level (server 15, device 4)", kept.level == 15 && !ch);
        var mine = new SharedDoc { season = cur + 1, level = 3, score = 1 };
        var fresh = SharedBoardMerge.Apply(d, mine, "P", out ch);
        Check("level: a new season starts the level again (a lower one is written)", ch && fresh.level == 3);
        Check("level: Prune drops a level the server already holds", PrunedLevel(8, 15) == 0 && PrunedLevel(20, 15) == 20);
        {
            // A level-only run queued while an upload was in flight: after the upload's Prune the record still has something to send.
            var p = new SharedDoc { score = 100, dust = 10, level = 20 };
            p.Prune(new SharedDoc { score = 5000, dust = 900, level = 14 });
            Check("level: a pending level the server lacks keeps the pending record sendable (not empty)", !p.IsEmpty && p.level == 20);
        }

        // The rules mirror (firebase/firestore.rules levelOk / validLevel; the vectors check both against each other).
        SharedDoc Mk(int level, int season = -1, long score = 1000) { var x = Row(score, 900, 5, season < 0 ? cur : season); x.level = level; x.rounds = 3; return x; }
        Check("level mirror: 0..99 is valid, 100 and -1 are not",
              SharedBoardLimits.AllowCreate(Mk(99), SharedTable.Main, prov) && SharedBoardLimits.AllowCreate(Mk(0), SharedTable.Main, prov)
              && !SharedBoardLimits.AllowCreate(Mk(100), SharedTable.Main, prov) && !SharedBoardLimits.AllowCreate(Mk(-1), SharedTable.Main, prov));
        Check("level mirror: it goes up or stays, never down; an older client (none) can not wipe it",
              SharedBoardLimits.AllowUpdate(Mk(12), Mk(14), SharedTable.Main, 100, prov) && SharedBoardLimits.AllowUpdate(Mk(12), Mk(12, score: 2000), SharedTable.Main, 100, prov)
              && !SharedBoardLimits.AllowUpdate(Mk(12), Mk(11, score: 2000), SharedTable.Main, 100, prov)
              && !SharedBoardLimits.AllowUpdate(Mk(12), Mk(0, score: 5000), SharedTable.Main, 100, prov)
              && SharedBoardLimits.AllowUpdate(Mk(0), Mk(0, score: 5000), SharedTable.Main, 100, prov));
        Check("level mirror: a season-up write may start it again",
              SharedBoardLimits.AllowUpdate(Mk(30, cur - 1, 50000), Mk(2, cur, 10), SharedTable.Main, 100, prov));

        // The service: a run's level goes up with the row; a later run that beats ONLY the level is still sent; a lower one is not.
        var s = Service();
        Check("level: a finished run queues its score and level", s.OfferRun(WithLevel(Stats(5000, 1f, 1), 9), finished: true) > 0);
        Advance(s, 3f);
        var row = fake.Get(SharedTable.Main, fake.Uid);
        Check("level: the first write carries the level (9) and the score", row != null && row.level == 9 && row.score == 5000);
        Check("level: the device's submitted record keeps it", s.Submitted(SharedTable.Main).level == 9);
        Check("level: it reaches the row the panel draws", SharedBoardRows.ToEntry(1, "u", row, SharedColumn.Score, true).level == 9);
        Check("level: a lower level and a lower score queue nothing", s.OfferRun(WithLevel(Stats(100, 0.1f, 0), 5), finished: true) == 0);
        Advance(s, 20f);
        int calls = fake.UploadCalls;
        Check("level: a run that beats only the level is queued", s.OfferRun(WithLevel(Stats(100, 0.1f, 0), 14), finished: true) > 0 && s.HasPending);
        Advance(s, 20f);
        row = fake.Get(SharedTable.Main, fake.Uid);
        Check("level: it is written, the bests stay (score 5000, level 14), the rules mirror agreed",
              fake.UploadCalls > calls && row.level == 14 && row.score == 5000 && fake.Uploads[fake.Uploads.Count - 1].level == 14 && !s.HasPending);
        Check("level: the Power-Ups table keeps its own level",
              s.OfferRun(WithLevel(Stats(7000, 1f, 1, 7, 1), 4), finished: true) > 0 && PowerLevelAfter(s) == 4 && fake.Get(SharedTable.Main, fake.Uid).level == 14);

        // Unknown stays unknown: a run with no level (level-ups off) adds none and the stored one stays.
        s = Service();
        s.OfferRun(Stats(5000, 1f, 1), finished: true);
        Advance(s, 3f);
        row = fake.Get(SharedTable.Main, fake.Uid);
        Check("level: a run without a level writes none (0 = unknown)", row != null && row.level == 0 && row.score == 5000);

        // Old rows (no level field) load: an unknown level, a dash, and the cache a pre-level build saved parses with level 0.
        var old = new SharedDoc { name = "OLD", platform = SharedBoardLimits.Android, score = 777, season = cur };
        old.run = SharedRun.Blank();
        var entry = SharedBoardRows.ToEntry(3, "o", old, SharedColumn.Score, false);
        Check("level: a row written before the field has level 0, shown as a dash", entry.level == 0 && LeaderboardFullRow.From(entry, SharedTable.Main).level == LeaderboardFullRow.Dash);
        var withLevel = SharedBoardRows.ToEntry(3, "o", Mk(12), SharedColumn.Score, false);
        Check("level: a known level is a plain number", LeaderboardFullRow.From(withLevel, SharedTable.Main).level == "12");
        var cached = JsonUtility.FromJson<LeaderboardEntry>("{\"playerName\":\"CACHED\",\"rank\":2,\"value\":900,\"hasRounds\":true,\"rounds\":4}");
        Check("level: a cached page from before the field still loads (level 0)", cached.playerName == "CACHED" && cached.level == 0 && cached.rounds == 4);
        var oldStore = JsonUtility.FromJson<SharedDoc>("{\"name\":\"P\",\"platform\":\"android\",\"score\":500,\"dust\":0,\"worlds\":0,\"season\":" + cur + ",\"rounds\":2}");
        Check("level: a stored device record from before the field loads (level 0)", oldStore != null && oldStore.score == 500 && oldStore.level == 0);
    }

    static int PrunedLevel(int pending, int known)
    {
        var p = new SharedDoc { score = 10, level = pending };
        p.Prune(new SharedDoc { score = 10, level = known });
        return p.level;
    }

    static int PowerLevelAfter(SharedLeaderboardService s)
    {
        Advance(s, 20f);
        var p = fake.Get(SharedTable.Power, fake.Uid);
        return p != null ? p.level : -1;
    }

    static SharedDoc WithPower(SharedDoc d) { var r = d.run; r.powerUps = 1; d.run = r; return d; }

    static SharedDoc WithRounds(SharedDoc d, int rounds) { d.rounds = rounds; d.hasRounds = true; return d; }

    static void Rounds()
    {
        int cur = SeasonConfig.BoardSeason;
        string prov = SharedBoardLimits.ProviderAndroid;

        // Counting: per table, by the same routing as the bests; only a finished run counts; the same gates.
        var s = Service();
        s.OfferRun(Stats(5000, 1f, 1), finished: true);
        s.OfferRun(Stats(100, 0.1f, 0), finished: true);   // improves nothing, still a round
        s.OfferRun(Stats(5000, 1f, 1, 7, 1), finished: true);
        Check("rounds: finished runs count per table (2 Main, 1 Power-Ups)", s.UnsentRounds(SharedTable.Main) == 2 && s.UnsentRounds(SharedTable.Power) == 1);
        s.OfferRun(Stats(9000, 1f, 1));   // a mid-run offer (quit / background with a new best): not a round
        Check("rounds: a mid-run offer counts nothing (a run is counted once, at its end)", s.UnsentRounds(SharedTable.Main) == 2);
        Check("rounds: a finished run that says nothing still counts, and queues no best",
              s.OfferRun(Stats(0, 0f, 0), finished: true) == 0 && s.UnsentRounds(SharedTable.Main) == 3);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        s.OfferRun(Stats(5000, 1f, 1), finished: true);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        Check("rounds: developer mode counts nothing", s.UnsentRounds(SharedTable.Main) == 3);
        SharedLeaderboardService.SharingOn = false;
        s.OfferRun(Stats(5000, 1f, 1), finished: true);
        SharedLeaderboardService.SharingOn = true;
        Check("rounds: sharing off counts nothing", s.UnsentRounds(SharedTable.Main) == 3);
        Check("rounds: the count is kept in PlayerPrefs", PlayerPrefs.HasKey(SharedLeaderboardService.RoundsKey));
        Advance(s, 3f);
        var main = fake.Get(SharedTable.Main, fake.Uid);
        var power = fake.Get(SharedTable.Power, fake.Uid);
        Check("rounds: the first write of each table carries its count",
              main != null && main.rounds == 3 && main.hasRounds && power != null && power.rounds == 1);
        Check("rounds: the sent runs leave the device count, the lifetime view stays",
              s.UnsentRounds(SharedTable.Main) == 0 && s.UnsentRounds(SharedTable.Power) == 0 && s.LocalRounds(SharedTable.Main) == 3
              && s.Submitted(SharedTable.Main).rounds == 3 && !s.HasPending);

        // A run that improves nothing: a rounds-only write. Inside the 15 s throttle runs accumulate and ride together.
        int calls = fake.UploadCalls;
        Check("rounds: a run that improves nothing queues no best but has something to upload",
              s.OfferRun(Stats(100, 0.1f, 0), finished: true) == 0 && s.HasPending);
        Advance(s, 3f);
        Check("rounds: the rounds-only write waits out the write interval", fake.UploadCalls == calls);
        s.OfferRun(Stats(100, 0.1f, 0), finished: true);
        s.OfferRun(Stats(100, 0.1f, 0), finished: true);
        Advance(s, 3f);
        Check("rounds: still inside the interval: three rounds waiting", fake.UploadCalls == calls && s.UnsentRounds(SharedTable.Main) == 3);
        Advance(s, 10f);
        main = fake.Get(SharedTable.Main, fake.Uid);
        Check("rounds: one write carries the three, the bests are untouched (9000: the mid-run best above)",
              fake.UploadCalls == calls + 1 && main.rounds == 6 && main.score == 9000 && s.UnsentRounds(SharedTable.Main) == 0 && !s.HasPending);
        Check("rounds: the rounds-only write passed the rules mirror", fake.Uploads[fake.Uploads.Count - 1].rounds == 6);

        // Offline and signed out: the count waits and rides on the next allowed write.
        fake.Fail = SharedResult.Offline;
        Advance(s, 20f);
        s.OfferRun(Stats(100, 0.1f, 0), finished: true);
        Advance(s, 3f);
        Check("rounds: offline: the round stays on the device", s.UnsentRounds(SharedTable.Main) == 1 && fake.Get(SharedTable.Main, fake.Uid).rounds == 6);
        fake.Fail = null;
        fake.SignedIn = false;
        fake.SignInSucceeds = false;
        s.OfferRun(Stats(100, 0.1f, 0), finished: true);
        Advance(s, 10f);
        Check("rounds: signed out: it keeps counting", s.UnsentRounds(SharedTable.Main) == 2 && fake.Get(SharedTable.Main, fake.Uid).rounds == 6);
        fake.SignInSucceeds = true;
        for (int i = 0; i < 10 && s.UnsentRounds(SharedTable.Main) > 0; i++) Advance(s, 61f);
        Check("rounds: signed in again, both ride on the next write", fake.Get(SharedTable.Main, fake.Uid).rounds == 8 && s.UnsentRounds(SharedTable.Main) == 0);

        // Never lowered: a second device (or a reinstall) adds its runs to the server's count, never overwrites it.
        s = Service();
        PlayerPrefs.SetString(SharedLeaderboardService.BoundUidKey, fake.Uid);
        var row = WithRounds(Row(5000, 100, 2, cur), 50);
        row.updatedAtMs = 0;
        fake.Seed(SharedTable.Main, fake.Uid, row);
        PlayerPrefs.SetString(SharedLeaderboardService.SubmittedKey,
            "{\"main\":{\"name\":\"P\",\"platform\":\"android\",\"score\":5000,\"dust\":100,\"worlds\":2,\"season\":" + cur + ",\"rounds\":10},\"power\":{}}");
        s.OfferRun(Stats(100, 0.1f, 0), finished: true);
        s.OfferRun(Stats(100, 0.1f, 0), finished: true);
        Check("rounds: the device's view before the write: its stale server count plus its own", s.LocalRounds(SharedTable.Main) == 12);
        Advance(s, 3f);
        Check("rounds: a second device's write adds to the server's 50 (52), it does not overwrite it with 12",
              fake.Get(SharedTable.Main, fake.Uid).rounds == 52 && s.LocalRounds(SharedTable.Main) == 52 && s.UnsentRounds(SharedTable.Main) == 0);

        s = Service();   // a reinstall: nothing on the device, the server row has 50
        PlayerPrefs.SetString(SharedLeaderboardService.BoundUidKey, fake.Uid);
        fake.Seed(SharedTable.Main, fake.Uid, row);
        s.OfferRun(Stats(9000, 1f, 1), finished: true);
        Advance(s, 3f);
        Check("rounds: a reinstall's first run takes the server's count and adds one (51), the device then holds max",
              fake.Get(SharedTable.Main, fake.Uid).rounds == 51 && s.LocalRounds(SharedTable.Main) == 51);

        bool ch;
        var ov = Row(9000, 0, 0, cur); ov.newRounds = 1; ov.rounds = 80;
        Check("rounds: merge: the device's own view is a floor (max(local, server))",
              SharedBoardMerge.Apply(WithRounds(Row(5000, 0, 0, cur), 50), ov, "P", out ch).rounds == 80 && ch);
        var plain = Row(9000, 0, 0, cur);
        var keep = SharedBoardMerge.Apply(WithRounds(Row(5000, 0, 0, cur), 50), plain, "P", out ch);
        Check("rounds: merge: a better run with no rounds keeps the server's count", ch && keep.rounds == 50 && keep.roundsAdded == 0);
        var none = new SharedDoc { season = cur, newRounds = 3, rounds = 3 };
        var nothing = SharedBoardMerge.Apply(null, none, "P", out ch);
        Check("rounds: merge: rounds alone never create a row (a row needs a best)", !ch && nothing.roundsAdded == 0);
        var capped = WithRounds(Row(5000, 0, 0, cur), SharedBoardLimits.MaxRounds);
        var over = new SharedDoc { season = cur, newRounds = 5 };
        Check("rounds: merge: the count stops at the cap", SharedBoardMerge.Apply(capped, over, "P", out ch).rounds == SharedBoardLimits.MaxRounds && !ch);

        // Seasons: lifetime, so a season change carries it; the first write of a new season may lower the bests, not rounds.
        var oldSeason = WithRounds(Row(50000, 9000, 12, 0), 40);
        var s2 = Row(1200, 200, 1, cur); s2.newRounds = 1; s2.rounds = 1;
        var replaced = SharedBoardMerge.Apply(oldSeason, s2, "P", out ch);
        Check("rounds: season: the first write of a new season lowers the bests and carries the rounds (40 + 1)",
              ch && replaced.score == 1200 && replaced.season == cur && replaced.rounds == 41);
        Check("rounds: season: the rules mirror allows that write, and refuses one that resets rounds",
              SharedBoardLimits.AllowUpdate(oldSeason, replaced, SharedTable.Main, 100, prov)
              && !SharedBoardLimits.AllowUpdate(oldSeason, WithRounds(replaced.Clone(), 0), SharedTable.Main, 100, prov));

        s = Service();
        PlayerPrefs.SetString(SharedLeaderboardService.BoundUidKey, fake.Uid);
        var s1Row = WithRounds(Row(50000, 9000, 12, 0), 40);
        fake.Seed(SharedTable.Main, fake.Uid, s1Row);
        PlayerPrefs.SetString(SharedLeaderboardService.SubmittedKey,
            "{\"main\":{\"name\":\"P\",\"platform\":\"android\",\"score\":50000,\"dust\":9000,\"worlds\":12,\"season\":1,\"rounds\":40},\"power\":{}}");
        s.OfferRun(Stats(0, 0f, 0), finished: true);
        Advance(s, 3f);
        Check("rounds: season: an older season's row is not rewritten for rounds alone (it waits for the season's first best)",
              fake.UploadCalls == 0 && s.UnsentRounds(SharedTable.Main) == 1 && fake.Get(SharedTable.Main, fake.Uid).season == 0);
        s.OfferRun(Stats(1200, 2f, 1), finished: true);
        Advance(s, 3f);
        var mine = fake.Get(SharedTable.Main, fake.Uid);
        Check("rounds: season: the season's first best replaces the row and carries 40 + 2",
              mine.season == cur && mine.score == 1200 && mine.rounds == 42 && s.UnsentRounds(SharedTable.Main) == 0);

        // A newer season's row (this build is the old one): the rounds can not ride, and there is no retry loop.
        s = Service();
        PlayerPrefs.SetString(SharedLeaderboardService.BoundUidKey, fake.Uid);
        fake.Seed(SharedTable.Main, fake.Uid, WithRounds(Row(5000, 0, 0, cur + 1), 7));
        PlayerPrefs.SetString(SharedLeaderboardService.SubmittedKey,
            "{\"main\":{\"name\":\"P\",\"platform\":\"android\",\"score\":5000,\"season\":" + (cur + 1) + ",\"rounds\":7},\"power\":{}}");
        s.OfferRun(Stats(1, 0f, 0), finished: true);
        Advance(s, 3f);
        int after = fake.UploadCalls;
        for (int i = 0; i < 5; i++) Advance(s, 30f);
        Check("rounds: a newer season's row takes no rounds and is not retried in a loop",
              after == 1 && fake.UploadCalls == 1 && fake.Get(SharedTable.Main, fake.Uid).rounds == 7 && s.UnsentRounds(SharedTable.Main) == 1);

        // The rules mirror (the vectors run the same cases against the emulator).
        var a = WithRounds(Row(5000, 0, 0, cur), 7);
        Check("rounds: rules: a rounds-only update is allowed", SharedBoardLimits.AllowUpdate(a, WithRounds(a.Clone(), 8), SharedTable.Main, 100, prov));
        Check("rounds: rules: rounds may not go down, even with a better best",
              !SharedBoardLimits.AllowUpdate(a, WithRounds(Row(9000, 0, 0, cur), 6), SharedTable.Main, 100, prov));
        Check("rounds: rules: an old client (no rounds) can not update a row with a count, but can one without",
              !SharedBoardLimits.AllowUpdate(a, Row(9000, 0, 0, cur), SharedTable.Main, 100, prov)
              && SharedBoardLimits.AllowUpdate(Row(5000, 0, 0, cur), Row(9000, 0, 0, cur), SharedTable.Main, 100, prov));
        Check("rounds: rules: out of range is refused",
              !SharedBoardLimits.AllowCreate(WithRounds(Row(1, 0, 0, cur), -1), SharedTable.Main, prov)
              && !SharedBoardLimits.AllowCreate(WithRounds(Row(1, 0, 0, cur), SharedBoardLimits.MaxRounds + 1), SharedTable.Main, prov)
              && SharedBoardLimits.AllowCreate(WithRounds(Row(1, 0, 0, cur), SharedBoardLimits.MaxRounds), SharedTable.Main, prov));

        // Another account on this device does not inherit the last one's unsent rounds; delete forgets them.
        s = Service(signedIn: false);
        PlayerPrefs.SetString(SharedLeaderboardService.BoundUidKey, "uid-someone-else");
        s.OfferRun(Stats(100, 0f, 0), finished: true);
        fake.SignedIn = true;
        s.Flush();
        Check("rounds: a different uid drops the unsent rounds of the last one", s.UnsentRounds(SharedTable.Main) == 0);
        s.OfferRun(Stats(100, 0f, 0), finished: true);
        s.DeleteMyScores(r => { });
        Check("rounds: delete my shared scores forgets the count", !PlayerPrefs.HasKey(SharedLeaderboardService.RoundsKey));
        SharedLeaderboardService.SharingOn = true;
    }

    static void Hook()
    {
        var s = Service();
        var platform = new FakeLeaderboards();
        var native = new LeaderboardService(platform, () => now) { Ios = false, PlayerId = () => "p1" };
        LeaderboardService.Instance = native;
        int accepted = native.SubmitRun(Stats(5000, 2f, 3));
        Check("hook: SubmitRun feeds the native boards and the shared board", accepted > 0 && !s.Pending(SharedTable.Main).IsEmpty);
        Check("hook: the shared queue holds the same run the native tag describes", s.Pending(SharedTable.Main).score == 5000 && s.Pending(SharedTable.Main).run.ship == 7);
        Check("hook: a mid-run SubmitRun is not a round", s.UnsentRounds(SharedTable.Main) == 0);
        native.SubmitRun(Stats(10, 0f, 0), finished: true);
        native.SubmitRun(Stats(10, 0f, 0, 7, 1), finished: true);
        Check("hook: a finished SubmitRun counts one round on its route's table",
              s.UnsentRounds(SharedTable.Main) == 1 && s.UnsentRounds(SharedTable.Power) == 1);

        s = Service();
        native = new LeaderboardService(platform, () => now) { Ios = false, PlayerId = () => "p1" };
        LeaderboardService.Instance = native;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        native.SubmitRun(Stats(5000, 2f, 3));
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        Check("hook: a blocked run reaches neither", !s.HasPending);

        // A failing shared board never touches the native boards.
        s = Service();
        fake.Fail = SharedResult.Error;
        native = new LeaderboardService(platform, () => now) { Ios = false, PlayerId = () => "p1" };
        LeaderboardService.Instance = native;
        native.SubmitRun(Stats(6000, 2f, 3));
        native.Flush();
        Advance(s, 3f);
        Check("hook: a failing shared board leaves the native submission alone", platform.Submissions.Count > 0 && s.HasPending);

        // Native SyncNow: queued again and resent.
        s = Service();
        platform = new FakeLeaderboards();
        native = new LeaderboardService(platform, () => now) { Ios = false, PlayerId = () => "p1" };
        LeaderboardService.Instance = native;
        native.SubmitRun(Stats(7000, 2f, 3));
        native.Flush();
        int first = platform.Submissions.Count;
        for (int i = 0; i < 10; i++) { now += 5f; native.Tick(); }
        int settled = platform.Submissions.Count;
        int queuedAgain = native.SyncNow();
        Check("native sync: the confirmed marks go out again", first > 0 && queuedAgain > 0 && platform.Submissions.Count > settled);
        var report = LeaderboardSync.Now();
        Check("sync now: one call reports both", report.native >= 0 && report.shared >= 0);
    }
}
