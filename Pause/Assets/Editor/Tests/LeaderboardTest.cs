using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Leaderboard foundation: board registry, submission rules (improvement only,
// debounced, offline queue flushed once on sign-in, nothing from developer
// mode or the tutorial, a send only counts once the board shows it, marks tied
// to the store player and a gated one-time backfill), and the in-game panel built from FakeLeaderboards in
// every state, at several screen shapes, opened from the real Options button.
public static partial class LeaderboardTest
{
    static int failures;

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[LB] PASS  " : "[LB] FAIL  ") + what);
        if (!ok) failures++;
    }

    public static void Run()
    {
        TestHarness.Exit(Execute());
    }

    public static int Execute()
    {
        failures = 0;
        using var sandbox = new TestHarness.Sandbox();

        // The real table (no speed board; the score board waits for its Play
        // Console id) ...
        Registry();
        RetiredSpeedBoard();
        RetiredNativeBoards();
        // ... and a table with the score and world boards switched on, so the
        // submission rules and the panel have live boards to work on.
        LeaderboardBoards.OverrideForTests(LiveTable());
        try
        {
            ImprovementOnly();
            OfflineQueue();
            Blocked();
            RunTagsAndParagon();
            FurthestLoopShipHearts();
            PausesColumn();
            ShipSkinInTag();
            PausesAtDeath();
            StarDustSurvivesLedgerReset();
            LevelReached();
            ConfirmBeforeDone();
            AccountBinding();
            BackfillGates();
            PanelStates();
            OpenFlushesPending();
            SafeAreaFit();
            OptionsButton();
        }
        finally
        {
            LeaderboardBoards.OverrideForTests(null);
        }

        Debug.Log("[LB] failures: " + failures);
        return failures;
    }

    // ---- helpers ----

    static float now;

    static void RealRunContext()
    {
        PlayerPrefs.DeleteKey(LeaderboardService.PendingKey);
        PlayerPrefs.DeleteKey(LeaderboardService.SubmittedKey);
        PlayerPrefs.DeleteKey(LeaderboardService.NormalBestKey);   // the tracker's per-route local bests
        PlayerPrefs.DeleteKey(LeaderboardService.BoostedBestKey);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        LeaderboardPanel.Close();
    }

    static LeaderboardService Service(FakeLeaderboards fake)
    {
        now = 0f;
        // No store player unless a test names one (account binding is off).
        var service = new LeaderboardService(fake, () => now) { Ios = false, PlayerId = () => null };
        LeaderboardService.Instance = service;
        return service;
    }

    // The live boards the submission and panel checks use: Top Score and
    // Furthest World with test ids on both stores, Star Dust still a
    // placeholder. (With the speed board retired, the real table has no
    // enabled board until the Play Console score id is pasted in.)
    const string TestScoreAndroid = "CgkTestTopScore", TestWorldAndroid = "CgkTestFurthestWorld";
    internal static LeaderboardBoard[] LiveTable()
    {
        return new[]
        {
            new LeaderboardBoard(LeaderboardBoards.TopScore, TestScoreAndroid, AchievementIds.IosPrefix + "top_score",
                "Top Score", "Best score in a single run.", LeaderboardSort.HigherIsBetter,
                LeaderboardBoards.FormatScore, r => r.score, 1),
            new LeaderboardBoard(LeaderboardBoards.RunStarDust, "", "", "Star Dust",
                "Most star dust collected in a single run.", LeaderboardSort.HigherIsBetter,
                LeaderboardBoards.FormatHundredths, r => (long)System.Math.Round(r.starDust * 100.0), 1),
            new LeaderboardBoard(LeaderboardBoards.FurthestWorld, TestWorldAndroid, AchievementIds.IosPrefix + "furthest_world",
                "Worlds", "Most worlds cleared in a single run, across loops.", LeaderboardSort.HigherIsBetter,
                LeaderboardBoards.FormatWorlds, r => System.Math.Max(0, r.worldsCleared), 1),
        };
    }

    static string TopScoreId { get { return LeaderboardBoards.Get(LeaderboardBoards.TopScore).PlatformId(false); } }

    // ---- registry ----

    static void Registry()
    {
        var ids = new HashSet<string>();
        bool unique = true;
        foreach (var b in LeaderboardBoards.All) unique &= ids.Add(b.id);
        Check("registry: logical ids are unique", unique);
        Check("registry: the score board never takes a zero", LeaderboardBoards.Get(LeaderboardBoards.TopScore).minValue == 1);

        bool both = true, named = true;
        foreach (var b in LeaderboardBoards.Enabled())
        {
            both &= !string.IsNullOrEmpty(b.PlatformId());
            named &= !string.IsNullOrEmpty(b.displayName) && !string.IsNullOrEmpty(b.description);
        }
        Check("registry: every enabled board has an id for the running platform", both);
        Check("registry: every enabled board has a name and description", named);

        // Speed is capped (SpeedRamp.Cap): there is no speed board any more.
        bool noSpeedBoard = LeaderboardBoards.Get(LeaderboardBoards.RetiredSpeedBoard) == null;
        foreach (var b in LeaderboardBoards.All)
            noSpeedBoard &= b.androidId != "CgkI3eXNjrQcEAIQAA" &&
                            !b.iosId.EndsWith("highest_speed") && !b.displayName.ToLowerInvariant().Contains("speed");
        Check("registry: no speed board (no top_speed id, no Highest Speed ids or name)", noSpeedBoard);
        Check("registry: AchievementIds has no entry for the retired speed board",
              AchievementCatalog.All.All(d => AchievementIds.AndroidId(d) != "CgkI3eXNjrQcEAIQAA"));
        var score = LeaderboardBoards.Get(LeaderboardBoards.TopScore);
        Check("Top Score is the first (primary) board", LeaderboardBoards.All.Length > 0 && LeaderboardBoards.All[0] == score);
        Check("Top Score uses the NEW Season 3 Game Center id on iOS (me.hapticgate.pause.top_score_s3), not the earlier seasons' board",
              score != null && score.iosId == SeasonConfig.GameCenterBoardIds.TopScore && score.iosId != SeasonConfig.Season2BoardIds.GameCenterTopScore
              && score.iosId == "me.hapticgate.pause.top_score_s3");

        // Star Dust and Worlds are retired as native boards: not in the table, so never enabled, queued or submitted.
        var dust = LeaderboardBoards.Get(LeaderboardBoards.RunStarDust);
        var world = LeaderboardBoards.Get(LeaderboardBoards.FurthestWorld);
        Check("native table: exactly Top Score and Power-Ups",
              LeaderboardBoards.All.Length == 2 && LeaderboardBoards.All[0].id == LeaderboardBoards.TopScore && LeaderboardBoards.All[1].id == LeaderboardBoards.BoostedRuns);
        Check("Android ids: Top Score and Power-Ups are the NEW Season 3 ids (SeasonConfig, created in Play Console on 2026-12-20), not Season 1's or 2's",
              score.androidId == SeasonConfig.PlayGamesBoardIds.TopScore && LeaderboardBoards.Get(LeaderboardBoards.BoostedRuns).androidId == SeasonConfig.PlayGamesBoardIds.BoostedRuns
              && score.androidId != SeasonConfig.Season1BoardIds.PlayTopScore && LeaderboardBoards.Get(LeaderboardBoards.BoostedRuns).androidId != SeasonConfig.Season1BoardIds.PlayBoostedRuns
              && score.androidId != SeasonConfig.Season2BoardIds.PlayTopScore && LeaderboardBoards.Get(LeaderboardBoards.BoostedRuns).androidId != SeasonConfig.Season2BoardIds.PlayBoostedRuns);
        var boosted = LeaderboardBoards.Get(LeaderboardBoards.BoostedRuns);
        Check("iOS: Top Score and Power-Ups both have a Game Center id; Power-Ups is the Season 3 id and is usable on iOS",
              score.EnabledOn(true) && boosted.EnabledOn(true) && boosted.iosId == SeasonConfig.GameCenterBoardIds.BoostedRuns
              && boosted.PlatformId(true) == SeasonConfig.GameCenterBoardIds.BoostedRuns && boosted.iosId == "me.hapticgate.pause.boosted_runs_s3");
        Check("Star Dust / Worlds are column descriptors only: no store ids, never enabled, not in All",
              dust != null && world != null && !dust.EnabledOn(false) && !dust.EnabledOn(true) && !world.EnabledOn(false) && !world.EnabledOn(true)
              && !LeaderboardBoards.All.Contains(dust) && !LeaderboardBoards.All.Contains(world) && dust.androidId == "" && world.androidId == "");
        Check("Worlds: value is the cumulative worlds cleared, no cap; below 1 is never offered",
              world.Measure(new LeaderboardRunStats { worldsCleared = 1 }) == 1 && world.Measure(new LeaderboardRunStats { worldsCleared = 40 }) == 40 &&
              world.Measure(new LeaderboardRunStats()) == 0 && world.minValue == 1);
        WorldsFormatter();
        Check("formatters: hundredths", LeaderboardBoards.FormatHundredths(1234) == "12.34");

        var lower = new LeaderboardBoard("t", "a", "i", "T", "d", LeaderboardSort.LowerIsBetter, null, r => 0);
        Check("sort order: lower-is-better compares the other way", lower.IsBetter(5, 9) && !lower.IsBetter(9, 5));

        RealRunContext();
        var fake = new FakeLeaderboards();
        var service = Service(fake);
        Check("offer to an unknown/disabled board is skipped", !service.Offer("no_such_board", 500));
        long v;
        Check("nothing queued for a disabled board", !service.HasPending("no_such_board", out v));
        int accepted = service.SubmitRun(new LeaderboardRunStats { score = 500, starDust = 3f, worldsCleared = 2 });
        Check("a run end only queues enabled boards", accepted == LeaderboardBoards.Enabled().FindAll(b => !b.poweredUpOnly).Count);
        Check("only enabled boards appear as panel tabs", service.UsableBoards().Count == LeaderboardBoards.Enabled().Count);
    }

    // 2026-11-08: the native boards are just Top Score and Power-Ups. Real table, no override.
    static void RetiredNativeBoards()
    {
        string topId = LeaderboardBoards.Get(LeaderboardBoards.TopScore).androidId;
        string boostedId = LeaderboardBoards.Get(LeaderboardBoards.BoostedRuns).androidId;
        string dustStore = "CgkIopqxqbAPEAIQPw", worldsStore = "CgkIopqxqbAPEAIQQA";   // the old store boards, left unused
        long v;

        // A normal run: Top Score only, whatever its dust and worlds.
        RealRunContext();
        var fake = new FakeLeaderboards();
        var service = Service(fake);
        int n = service.SubmitRun(new LeaderboardRunStats { score = 900, starDust = 12f, worldsCleared = 4, startShip = 7, startHearts = 4 });
        now = 60f;
        service.Tick();
        Check("only 2 native boards are submitted to: a normal run queues one board", n == 1 && fake.SubmissionsTo(topId) == 1 && fake.Submissions[0].score == 900);
        Check("... nothing is queued for Star Dust or Worlds",
              !service.HasPending(LeaderboardBoards.RunStarDust, out v) && !service.HasPending(LeaderboardBoards.FurthestWorld, out v));
        Check("... and the store saw Top Score only, never the old Star Dust / Worlds boards",
              fake.SubmissionsTo(topId) == 1 && fake.SubmissionsTo(dustStore) == 0 && fake.SubmissionsTo(worldsStore) == 0 && fake.Submissions.Count == 1);
        Check("... the score tag still carries dust and worlds for the rows",
              LeaderboardRunTag.TryParse(fake.Submissions[0].tag, out int s0, out int h0, out int e0, out int p0, out int k0, out long d0, out int w0, out int u0, out long r0)
              && d0 == 1200 && w0 == 4);
        Check("... offers to the retired ids are refused", !service.Offer(LeaderboardBoards.RunStarDust, 500) && !service.Offer(LeaderboardBoards.FurthestWorld, 5));

        // A boosted run: Power-Ups only.
        RealRunContext();
        fake = new FakeLeaderboards();
        service = Service(fake);
        n = service.SubmitRun(new LeaderboardRunStats { score = 800, starDust = 3f, worldsCleared = 2, powerUps = LeaderboardRunTag.PowerDust, dustEarned = 6f });
        now = 60f;
        service.Tick();
        Check("a boosted run goes to the Power-Ups board only", n == 1 && fake.Submissions.Count == 1 && fake.SubmissionsTo(boostedId) == 1);

        // Leftovers from an older build: pending and submitted marks for the retired ids.
        RealRunContext();
        var pending = new LeaderboardService.ScoreTable();
        pending.Set(LeaderboardBoards.RunStarDust, 900, "s7h4e1d900w3r500");
        pending.Set(LeaderboardBoards.FurthestWorld, 5, "s7h4e1");
        pending.Set(LeaderboardBoards.TopScore, 700, "s7h4e1");
        pending.Save(LeaderboardService.PendingKey);
        var sub = new LeaderboardService.ScoreTable();
        sub.Set(LeaderboardBoards.RunStarDust, 800);
        sub.Save(LeaderboardService.SubmittedKey);
        LeaderboardService.MigrateRetiredBoards();
        Check("pending Star Dust / Worlds entries are dropped, Top Score stays",
              !LeaderboardService.ScoreTable.Load(LeaderboardService.PendingKey).TryGet(LeaderboardBoards.RunStarDust, out v)
              && !LeaderboardService.ScoreTable.Load(LeaderboardService.PendingKey).TryGet(LeaderboardBoards.FurthestWorld, out v)
              && LeaderboardService.ScoreTable.Load(LeaderboardService.PendingKey).TryGet(LeaderboardBoards.TopScore, out v) && v == 700);
        Check("the submitted Star Dust mark is dropped too", !LeaderboardService.ScoreTable.Load(LeaderboardService.SubmittedKey).TryGet(LeaderboardBoards.RunStarDust, out v));

        // And even without the migration, a flush never sends a retired entry (no usable board) and clears it.
        RealRunContext();
        pending = new LeaderboardService.ScoreTable();
        pending.Set(LeaderboardBoards.RunStarDust, 900, "s7h4e1");
        pending.Set(LeaderboardBoards.FurthestWorld, 5, "s7h4e1");
        pending.Save(LeaderboardService.PendingKey);
        fake = new FakeLeaderboards();
        service = Service(fake);
        service.FlushNow();
        now = 60f;
        service.Tick();
        Check("a flush never sends a retired entry and the queue empties",
              fake.Submissions.Count == 0 && LeaderboardService.ScoreTable.Load(LeaderboardService.PendingKey).entries.Count == 0);

        // Sync now: nothing for the retired boards is re-queued from an old submitted mark.
        RealRunContext();
        sub = new LeaderboardService.ScoreTable();
        sub.Set(LeaderboardBoards.FurthestWorld, 5, "s7h4e1");
        sub.Save(LeaderboardService.SubmittedKey);
        fake = new FakeLeaderboards();
        service = Service(fake);
        service.SyncNow();
        Check("Sync now does not re-queue a retired board", !service.HasPending(LeaderboardBoards.FurthestWorld, out v) && fake.SubmissionsTo(worldsStore) == 0);

        // The native panel: score only; DUST and WORLDS headers are there but disabled, with the note.
        RealRunContext();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var panel = OpenPanel(FakeLeaderboards.Demo());
        Check("native panel: SCORE, DUST, WORLDS headers in that order",
              panel.Headers.Count == 3 && panel.HeaderBoards[0] == LeaderboardBoards.TopScore && panel.HeaderBoards[1] == LeaderboardBoards.RunStarDust
              && panel.HeaderBoards[2] == LeaderboardBoards.FurthestWorld);
        Check("native panel: the DUST and WORLDS headers are disabled, SCORE is live",
              panel.Headers[0].interactable && !panel.Headers[1].interactable && !panel.Headers[2].interactable);
        panel.SelectBoard(LeaderboardBoards.RunStarDust);
        panel.SelectBoard(LeaderboardBoards.FurthestWorld);
        Check("native panel: tapping a disabled header changes nothing, it stays ranked by score",
              panel.SelectedBoard == LeaderboardBoards.TopScore && panel.SortedBoard == LeaderboardBoards.TopScore);
        var note = panel.PanelRoot.Find("Description");
        Check("native panel: a short note points to the shared board",
              note != null && note.GetComponent<UnityEngine.UI.Text>().text == LeaderboardPanel.NativeSortNote && LeaderboardPanel.NativeSortNote.Length <= 40);
        LeaderboardPanel.Close();
        RealRunContext();
    }

    // A score an older build queued for the speed board while signed out is
    // dropped on the next flush and never sent; a run end offers score, star
    // dust and world only.
    static void RetiredSpeedBoard()
    {
        RealRunContext();
        LeaderboardBoards.OverrideForTests(LiveTable());
        try
        {
            var fake = new FakeLeaderboards { SignedIn = false };
            var service = Service(fake);
            var old = new LeaderboardService.ScoreTable();
            old.Set(LeaderboardBoards.RetiredSpeedBoard, 46);
            old.Save(LeaderboardService.PendingKey);
            long v;
            Check("retired speed board: an old build's queued value loads", service.HasPending(LeaderboardBoards.RetiredSpeedBoard, out v) && v == 46);
            fake.SignedIn = true;
            service.Flush();
            Check("retired speed board: dropped on flush, nothing sent", fake.Submissions.Count == 0 &&
                  !service.HasPending(LeaderboardBoards.RetiredSpeedBoard, out v));
            Check("retired speed board: an offer to it is refused", !service.Offer(LeaderboardBoards.RetiredSpeedBoard, 50));

            int accepted = service.SubmitRun(new LeaderboardRunStats { score = 1234, starDust = 2.5f, worldsCleared = 1 });
            now = 60f;
            service.Tick();
            bool onlyLive = true;
            foreach (var sub in fake.Submissions)
                onlyLive &= sub.board == TestScoreAndroid || sub.board == TestWorldAndroid;
            Check("a run end submits score and world (dust is a placeholder) and nothing else: " + accepted,
                  accepted == 2 && fake.Submissions.Count == 2 && onlyLive &&
                  fake.SubmissionsTo(TestScoreAndroid) == 1 && fake.SubmissionsTo(TestWorldAndroid) == 1);
        }
        finally
        {
            LeaderboardBoards.OverrideForTests(null);
        }
    }

    // ---- submission ----

    static void ImprovementOnly()
    {
        RealRunContext();
        var fake = new FakeLeaderboards();
        var service = Service(fake);

        Check("a 0-score run is not queued", !service.Offer(LeaderboardBoards.TopScore, 0));
        Check("0.00 star dust is not queued", !service.Offer(LeaderboardBoards.RunStarDust, 0));
        Check("1 point is queued", service.Offer(LeaderboardBoards.TopScore, 1));
        // (the test table's Star Dust board has no store id yet, so it is never Usable here: the floor is checked on the board)
        Check("0.01 star dust clears the board's floor", LeaderboardBoards.Get(LeaderboardBoards.RunStarDust).minValue == 1);
        RealRunContext();
        fake = new FakeLeaderboards();
        service = Service(fake);

        Check("first score is accepted", service.Offer(LeaderboardBoards.TopScore, 100));
        service.Tick();
        Check("debounced: nothing sent straight away", fake.Submissions.Count == 0);
        now = LeaderboardService.DebounceSeconds + .01f;
        service.Tick();
        Check("sent after the debounce", fake.SubmissionsTo(TopScoreId) == 1 && fake.Submissions[0].score == 100);
        long v;
        Check("submitted value recorded", service.HasSubmitted(LeaderboardBoards.TopScore, out v) && v == 100);
        Check("queue empty after success", !service.HasPending(LeaderboardBoards.TopScore, out v));

        Check("a worse score is dropped", !service.Offer(LeaderboardBoards.TopScore, 90));
        Check("an equal score is dropped", !service.Offer(LeaderboardBoards.TopScore, 100));
        now += 10f;
        service.Tick();
        Check("nothing sent for non-improvements", fake.Submissions.Count == 1);

        // Two offers inside the debounce window: one submission, the better value.
        Check("improvement accepted", service.Offer(LeaderboardBoards.TopScore, 110));
        now += .5f;
        Check("further improvement accepted", service.Offer(LeaderboardBoards.TopScore, 115));
        now += .5f;
        service.Tick();
        Check("still waiting inside the window", fake.Submissions.Count == 1);
        now += LeaderboardService.DebounceSeconds;
        service.Tick();
        Check("one submission for the burst", fake.Submissions.Count == 2);
        Check("the burst sent its best value", fake.Submissions[1].score == 115);
        service.Tick();
        service.Flush();
        Check("flushing again sends nothing", fake.Submissions.Count == 2);

        // A run end goes through the same rule.
        service.SubmitRun(new LeaderboardRunStats { score = 80 });
        Check("run end below best: not queued", !service.HasPending(LeaderboardBoards.TopScore, out v));
        service.SubmitRun(new LeaderboardRunStats { score = 130 });
        Check("run end above best: queued",
              service.HasPending(LeaderboardBoards.TopScore, out v) && v == 130);
    }

    static void OfflineQueue()
    {
        RealRunContext();
        var fake = new FakeLeaderboards { SignedIn = false };
        var service = Service(fake);

        service.Offer(LeaderboardBoards.TopScore, 150);
        Check("signed out: a lower score than the pending one is dropped", !service.Offer(LeaderboardBoards.TopScore, 140));
        service.Offer(LeaderboardBoards.TopScore, 160);
        now = 60f;
        service.Tick();
        Check("signed out: nothing sent", fake.Submissions.Count == 0);

        var table = LeaderboardService.ScoreTable.Load(LeaderboardService.PendingKey);
        int forBoard = 0;
        foreach (var e in table.entries) if (e.board == LeaderboardBoards.TopScore) forBoard++;
        Check("queue persisted in PlayerPrefs under PendingKey", PlayerPrefs.HasKey(LeaderboardService.PendingKey));
        Check("queue holds one entry per board", forBoard == 1);
        long v;
        Check("queue holds the best pending value", table.TryGet(LeaderboardBoards.TopScore, out v) && v == 160);

        // Relaunch: a fresh service reads the same queue.
        var relaunched = Service(fake);
        Check("queue survives a relaunch", relaunched.HasPending(LeaderboardBoards.TopScore, out v) && v == 160);

        // A failed send keeps it queued.
        fake.SignedIn = true;
        fake.SubmitSucceeds = false;
        relaunched.Flush();
        Check("failed send stays queued", relaunched.HasPending(LeaderboardBoards.TopScore, out v) && v == 160);
        fake.SubmitSucceeds = true;
        fake.Submissions.Clear();

        // Sign-in success flushes, exactly once.
        // (a device already on the shipped season: Install's MigrateSeason would otherwise wipe the queue, Season 2 onward)
        // (and one past the one-time best-score reset, which Install would otherwise run and wipe the queue)
        PlayerPrefs.SetInt(NewBestReset.FlagKey, 1);
        PlayerPrefs.SetInt(LeaderboardService.SeasonKey, LeaderboardBoards.CurrentSeason);
        LeaderboardService.Install();
        SocialBridge.NotifySignedIn();
        Check("sign-in flushes the queue", fake.SubmissionsTo(TopScoreId) == 1 && fake.Submissions[0].score == 160);
        SocialBridge.NotifySignedIn();
        LeaderboardService.Install();
        SocialBridge.NotifySignedIn();
        Check("a second sign-in sends nothing more", fake.Submissions.Count == 1);
        Check("queue cleared after the flush", !relaunched.HasPending(LeaderboardBoards.TopScore, out v));
        Check("pending key removed once empty", !PlayerPrefs.HasKey(LeaderboardService.PendingKey));
        PlayerPrefs.DeleteKey(LeaderboardService.SeasonKey);
    }

    static void Blocked()
    {
        RealRunContext();
        var fake = new FakeLeaderboards();
        var service = Service(fake);
        var run = new LeaderboardRunStats { score = 999, worldsCleared = 1 };
        long v;

        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        Check("developer mode: run not submitted", service.SubmitRun(run) == 0);
        Check("developer mode: offer refused", !service.Offer(LeaderboardBoards.TopScore, 999));
        service.SubmitRun(run);
        Check("developer mode: nothing queued", !service.HasPending(LeaderboardBoards.TopScore, out v));
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);

        startMenu.youAreInTutorial = true;
        Check("tutorial: run not submitted", service.SubmitRun(run) == 0);
        startMenu.youAreInTutorial = false;

        Check("a flagged practice run is a tutorial run", score.IsTutorialRun("gameS1", true));
        Check("a game run is not a tutorial run", !score.IsTutorialRun("gameS1", false));

        // A run whose tutorial flag is missing (a lost flag, a cloud-restored
        // or mid-way install) still ranks.
        PlayerPrefs.DeleteKey("HasDoneTut");
        Check("tutorial flag missing in a real run: not blocked", !LeaderboardService.SubmissionBlocked());
        PlayerPrefs.SetString("HasDoneTut", "false");
        Check("tutorial flag false in a real run: run submitted", service.SubmitRun(new LeaderboardRunStats { score = 1000 }) > 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        Check("completed tutorial: not blocked", !LeaderboardService.SubmissionBlocked());

        // Back to a clean queue for the checks below.
        PlayerPrefs.DeleteKey(LeaderboardService.PendingKey);
        PlayerPrefs.DeleteKey(LeaderboardService.SubmittedKey);
        service = Service(fake);

        now = 60f;
        service.Tick();
        service.Flush();
        Check("blocked runs never reach the store", fake.Submissions.Count == 0);
        Check("a real run is submitted (score and world)", service.SubmitRun(run) == LeaderboardBoards.Enabled().Count);
    }


    // ---- panel ----

    static readonly Vector2 Phone = new Vector2(1080f, 2340f);
    static readonly Rect PhoneSafe = new Rect(0f, 63f, 1080f, 2202f);

    static LeaderboardPanel OpenPanel(FakeLeaderboards fake)
    {
        var service = Service(fake);
        return LeaderboardPanel.Open(service, null, Phone, PhoneSafe);
    }

    // Opening the panel sends the queue at once, ignoring a backoff wait.
    static void OpenFlushesPending()
    {
        long v;
        // A refused score sits in its backoff; opening the panel sends it now.
        ConfirmContext();
        var fake = new FakeLeaderboards { SilentlyRejects = true };
        var service = Service(fake);
        service.Offer(LeaderboardBoards.TopScore, 700);
        now = LeaderboardService.DebounceSeconds + .01f;
        service.Tick();
        now += LeaderboardService.BackoffSeconds(0) + .01f;
        service.Tick();   // second read: refused, backing off
        service.Flush();
        Check("open flush: the refused score is backing off", fake.Submissions.Count == 1);
        fake.SilentlyRejects = false;
        service.Flush();
        Check("open flush: a plain Flush still waits out the backoff", fake.Submissions.Count == 1);
        LeaderboardPanel.Open(service, null, Phone, PhoneSafe);
        Check("open flush: opening the panel sends inside the backoff", fake.Submissions.Count == 2);
        Check("open flush: and the score is confirmed",
              service.HasSubmitted(LeaderboardBoards.TopScore, out v) && v == 700 && !service.HasPending(LeaderboardBoards.TopScore, out v));
        LeaderboardPanel.Close();

        // Signed out: nothing is sent, the queue stays.
        ConfirmContext();
        fake = new FakeLeaderboards { SignedIn = false };
        service = Service(fake);
        service.Offer(LeaderboardBoards.TopScore, 800);
        LeaderboardPanel.Open(service, null, Phone, PhoneSafe);
        Check("open flush: signed out sends nothing, score stays queued",
              fake.Submissions.Count == 0 && service.HasPending(LeaderboardBoards.TopScore, out v) && v == 800);
        LeaderboardPanel.Close();

        // Developer mode switched on after queueing still blocks the send.
        ConfirmContext();
        fake = new FakeLeaderboards();
        service = Service(fake);
        service.Offer(LeaderboardBoards.TopScore, 900);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        LeaderboardPanel.Open(service, null, Phone, PhoneSafe);
        Check("open flush: developer mode still blocks the send", fake.Submissions.Count == 0);
        LeaderboardPanel.Close();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
    }

    static void PanelStates()
    {
        RealRunContext();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Populated (player outside the top 10).
        var fake = FakeLeaderboards.Demo();
        var panel = OpenPanel(fake);
        Check("populated: state", panel.CurrentState == LeaderboardPanel.State.Populated);
        Check("populated: top 10 rows", panel.RowCount == 10);
        Check("populated: own rank row shown", panel.PlayerRowShown && panel.PlayerRankText == "#14");
        Check("populated: the main tab (the table has no Power-Ups board here), one header per enabled normal board",
              panel.Tabs.Count == 1 && panel.TabBoards[0] == LeaderboardPanel.MainTab && panel.Headers.Count == 3 && !panel.Headers[1].interactable);
        Check("populated: first tab selected, sorted on score", panel.SelectedBoard == LeaderboardBoards.TopScore && panel.SortedBoard == LeaderboardBoards.TopScore);
        Check("populated: no View all without the shared board (it opens the full-screen shared board, never the store's screen)",
              !panel.ViewAllButton.gameObject.activeSelf);
        var row0 = panel.PanelRoot.Find("List/Rows/Row0");
        var shape0 = row0 != null ? row0.GetComponent<CelShape>() : null;
        Check("populated: other players' rows are card-coloured", shape0 != null && shape0.fill == AkiraPalette.Card);
        var own = panel.PanelRoot.Find("PlayerRow/Row");
        var ownShape = own != null ? own.GetComponent<CelShape>() : null;
        Check("populated: own row is the info highlight", ownShape != null && ownShape.fill == TagPalette.InfoDeep);

        // Player inside the top 10: their list row turns red too.
        var mine = new FakeLeaderboards();
        mine.SetBoard(TopScoreId, FakeLeaderboards.Entry(1, "TETSUO", 300), FakeLeaderboards.Entry(2, "KANEDA", 250, true),
                      FakeLeaderboards.Entry(3, "KAI", 200));
        panel = OpenPanel(mine);
        var row1 = panel.PanelRoot.Find("List/Rows/Row1");
        Check("top-10 player: list row highlighted (info)",
              row1 != null && row1.GetComponent<CelShape>().fill == TagPalette.InfoDeep);
        Check("top-10 player: rows match entries", panel.RowCount == 3 && panel.PlayerRankText == "#2");

        // Server-supplied names render literally: no rich text.
        var rich = new FakeLeaderboards();
        rich.SetBoard(TopScoreId, FakeLeaderboards.Entry(1, "<size=200>X", 300));
        panel = OpenPanel(rich);
        Text richName = null;
        foreach (var t in panel.PanelRoot.GetComponentsInChildren<Text>(true)) if (t.text == "<SIZE=200>X" || t.text == "<size=200>X") richName = t;
        Check("rich names: the name label shows the markup literally with rich text off", richName != null && !richName.supportRichText);

        // A stored score the store gave no public rank (rank -1): shown without a rank, never "#-1".
        var unranked = new FakeLeaderboards();
        unranked.SetBoard(TopScoreId, FakeLeaderboards.Entry(-1, "KANEDA", 250, true));
        panel = OpenPanel(unranked);
        Check("unranked player: own row shows the score with a dash for the rank",
              panel.PlayerRowShown && panel.PlayerRankText == "#--");
        Check("unranked player: the private-profile note is shown, inside the player row",
              panel.UnrankedNote == LeaderboardPanel.UnrankedMessage("Fake") && panel.UnrankedNote.Contains("private") &&
              panel.PanelRoot.Find("PlayerRow/UnrankedNote") != null);
        Check("unranked note: Game Center wording differs and does not mention a private profile",
              LeaderboardPanel.UnrankedMessage("Game Center").Contains("Game Center") &&
              !LeaderboardPanel.UnrankedMessage("Game Center").Contains("private"));
        Check("ranked player: no unranked note", OpenPanel(mine).UnrankedNote == null);
        var noScore = new FakeLeaderboards();
        noScore.SetBoard(TopScoreId, FakeLeaderboards.Entry(1, "TETSUO", 300));
        panel = OpenPanel(noScore);
        Check("no player entry: no unranked note", panel.UnrankedNote == null && panel.PanelRoot.Find("PlayerRow/UnrankedNote") == null);

        // 25 entries: exactly the top 10 in rank order, plus the player's own row when they rank outside it.
        var big = new FakeLeaderboards();
        var entries = new LeaderboardEntry[25];
        for (int i = 0; i < 25; i++)
            entries[i] = i == 17 ? FakeLeaderboards.Entry(i + 1, "KANEDA", 1000 - i * 10, true)
                                 : FakeLeaderboards.Entry(i + 1, "PILOT" + (i + 1), 1000 - i * 10);
        big.SetBoard(TopScoreId, entries);
        panel = OpenPanel(big);
        bool ordered = true;
        for (int i = 0; i < 10; i++)
        {
            var r = panel.PanelRoot.Find("List/Rows/Row" + i + "/Rank");
            var t = r != null ? r.GetComponent<UnityEngine.UI.Text>() : null;
            ordered &= t != null && t.text == "#" + (i + 1);
        }
        Check("25 entries: exactly 10 rows", panel.RowCount == 10 && panel.PanelRoot.Find("List/Rows/Row9") != null &&
              panel.PanelRoot.Find("List/Rows/Row10") == null);
        Check("25 entries: rows are ranks 1 to 10 in order", ordered);
        Check("25 entries: own row #18 shown below the list", panel.PlayerRowShown && panel.PlayerRankText == "#18");
        entries[17] = FakeLeaderboards.Entry(18, "PILOT18", 820);
        entries[3] = FakeLeaderboards.Entry(4, "KANEDA", 960, true);
        big.SetBoard(TopScoreId, entries);
        panel = OpenPanel(big);
        Check("25 entries, player in the top 10: still 10 rows and own rank shown",
              panel.RowCount == 10 && panel.PlayerRankText == "#4");

        // Signed out -> one tap signs in, then loads.
        var signedOut = FakeLeaderboards.Demo();
        signedOut.SignedIn = false;
        panel = OpenPanel(signedOut);
        Check("signed out: state", panel.CurrentState == LeaderboardPanel.State.SignedOut);
        Check("signed out: message", panel.MessageText == "SIGN IN TO SEE RANKINGS");
        Check("signed out: sign-in button", panel.ActionButton != null);
        Check("signed out: no View all", !panel.ViewAllButton.gameObject.activeSelf);
        panel.ActionButton.onClick.Invoke();
        Check("signed out: tap runs one interactive sign-in", signedOut.SignInCalls == 1);
        Check("signed out: rankings load after sign-in", panel.CurrentState == LeaderboardPanel.State.Populated);

        // Sign-in refused: back to signed out.
        var refused = FakeLeaderboards.Demo();
        refused.SignedIn = false;
        refused.SignInSucceeds = false;
        panel = OpenPanel(refused);
        panel.ActionButton.onClick.Invoke();
        Check("sign-in refused: stays signed out", panel.CurrentState == LeaderboardPanel.State.SignedOut);

        // Loading.
        var slow = FakeLeaderboards.Demo();
        slow.DeferLoads = true;
        panel = OpenPanel(slow);
        Check("loading: state", panel.CurrentState == LeaderboardPanel.State.Loading);
        Check("loading: no rows", panel.RowCount == 0 && !panel.PlayerRowShown);
        slow.CompleteLoads();
        Check("loading -> populated", panel.CurrentState == LeaderboardPanel.State.Populated && panel.RowCount == 10);

        // Empty.
        var empty = new FakeLeaderboards();
        panel = OpenPanel(empty);
        Check("empty: state", panel.CurrentState == LeaderboardPanel.State.Empty);
        Check("empty: message", panel.MessageText == "NO SCORES YET");

        // Error / offline, with retry.
        var broken = FakeLeaderboards.Demo();
        broken.LoadsFail = true;
        panel = OpenPanel(broken);
        Check("error: state", panel.CurrentState == LeaderboardPanel.State.Error);
        Check("error: retry button", panel.ActionButton != null);
        broken.LoadsFail = false;
        panel.ActionButton.onClick.Invoke();
        Check("error: retry loads", panel.CurrentState == LeaderboardPanel.State.Populated);

        // No store on this device (editor, Mac).
        panel = LeaderboardPanel.Open(Service(null), null, Phone, PhoneSafe);
        Check("null platform: unavailable state", panel.CurrentState == LeaderboardPanel.State.Unavailable);

        // A stale load for a tab the player left is ignored.
        var stale = FakeLeaderboards.Demo();
        stale.DeferLoads = true;
        panel = OpenPanel(stale);                        // request 1: waits
        var saved = stale.Boards[TopScoreId];
        stale.DeferLoads = false;
        stale.SetBoard(TopScoreId);
        panel.Reload();                                  // request 2: answers at once, empty
        stale.Boards[TopScoreId] = saved;
        stale.CompleteLoads();                           // request 1 answers late, populated
        Check("a stale answer doesn't overwrite the newer one", panel.CurrentState == LeaderboardPanel.State.Empty);

        LeaderboardPanel.Close();
        Check("close removes the panel", !LeaderboardPanel.IsOpen);
    }

    static void SafeAreaFit()
    {
        RealRunContext();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cases = new[]
        {
            ("9:16 phone", new Vector2(1080, 1920), new Rect(0, 0, 1080, 1920)),
            ("9:19.5 notch", new Vector2(1170, 2532), new Rect(0, 102, 1170, 2361)),
            ("9:20 punch-hole", new Vector2(1080, 2400), new Rect(0, 0, 1080, 2310)),
            ("9:21 tall", new Vector2(1080, 2520), new Rect(0, 90, 1080, 2340)),
            ("9:22 tall", new Vector2(1080, 2640), new Rect(0, 90, 1080, 2460)),
            ("9:24 tall", new Vector2(1080, 2880), new Rect(0, 90, 1080, 2700)),
            ("Z Fold cover", new Vector2(968, 2376), new Rect(0, 60, 968, 2226)),
            ("3:4 tablet", new Vector2(1536, 2048), new Rect(0, 40, 1536, 1968)),
            ("16:9 landscape", new Vector2(1920, 1080), new Rect(0, 0, 1920, 1080)),
            ("landscape notch", new Vector2(2532, 1170), new Rect(141, 63, 2250, 1107)),
            ("small 2:3", new Vector2(640, 960), new Rect(0, 0, 640, 960)),
        };
        foreach (var (name, screen, safe) in cases)
        {
            var layout = LeaderboardPanel.ComputeLayout(screen, safe);
            var p = layout.panelPixels;
            bool inside = p.xMin >= safe.xMin - .5f && p.xMax <= safe.xMax + .5f &&
                          p.yMin >= safe.yMin - .5f && p.yMax <= safe.yMax + .5f;
            Check(name + ": panel inside the safe area", inside);
            bool big = p.width >= safe.width * .5f || p.height >= safe.height * .9f;
            Check(name + ": panel uses the space (not tiny)", big);
            Check(name + ": row type stays readable (>= 18 px)", 24f * layout.scale >= 18f || screen.x < 700);

            var panel = LeaderboardPanel.Open(Service(FakeLeaderboards.Demo()), null, screen, safe);
            var a = panel.SafeRoot;
            bool anchors = Mathf.Abs(a.anchorMin.x - safe.xMin / screen.x) < 1e-4f &&
                           Mathf.Abs(a.anchorMax.y - safe.yMax / screen.y) < 1e-4f &&
                           Mathf.Abs(a.anchorMin.y - safe.yMin / screen.y) < 1e-4f &&
                           Mathf.Abs(a.anchorMax.x - safe.xMax / screen.x) < 1e-4f;
            Check(name + ": built panel is anchored to the safe area", anchors);
            var scaler = panel.GetComponent<CanvasScaler>();
            Check(name + ": canvas scale applied", scaler != null && Mathf.Approximately(scaler.scaleFactor, layout.scale));
            Check(name + ": everything drawn stays inside the panel", ContentInsidePanel(panel));
        }
        LeaderboardPanel.Close();
    }

    // Every rect under the panel, in panel units, inside the panel (plus the
    // few units a hard cel shadow reaches out).
    static bool ContentInsidePanel(LeaderboardPanel panel)
    {
        var root = panel.PanelRoot;
        float hx = panel.PanelSize.x * .5f + 10f, hy = panel.PanelSize.y * .5f + 10f;
        var corners = new Vector3[4];
        foreach (var rt in root.GetComponentsInChildren<RectTransform>(true))
        {
            if (rt == root) continue;
            // rows inside the scrolling list are clipped to it (the list itself is checked)
            if (rt.parent != null && rt.GetComponentInParent<RectMask2D>() != null && rt.GetComponent<RectMask2D>() == null) continue;
            rt.GetWorldCorners(corners);
            foreach (var c in corners)
            {
                var local = root.InverseTransformPoint(c);
                if (Mathf.Abs(local.x) > hx || Mathf.Abs(local.y) > hy)
                {
                    Debug.Log("[LB] outside the panel: " + rt.name + " at " + local);
                    return false;
                }
            }
        }
        return true;
    }

    static void OptionsButton()
    {
        RealRunContext();
        // The leaderboard moved from Options to the home screen (2026-10-12).
        EditorSceneManager.OpenScene("Assets/Scenes/leaderboardS3.unity", OpenSceneMode.Single);
        Check("Options no longer has a LeaderBoard button",
              GameObject.Find("pullUpLeaderBoard") == null && GameObject.Find("LeaderboardButton") == null);
        EditorSceneManager.OpenScene("Assets/Scenes/startS4.unity", OpenSceneMode.Single);
        var fake = FakeLeaderboards.Demo();
        Service(fake);

        var go = GameObject.Find("LeaderboardButton");
        var button = go != null ? go.GetComponent<Button>() : null;
        Check("home has the Leaderboard button", button != null);
        if (button == null) return;
        Check("... in the main menu column", go.transform.parent != null && go.transform.parent.name == "UIPanel");
        int calls = button.onClick.GetPersistentEventCount();
        Object target = calls > 0 ? button.onClick.GetPersistentTarget(0) : null;
        Check("Leaderboard button calls startMenu.leaderboard",
              calls == 1 && target is startMenu && button.onClick.GetPersistentMethodName(0) == "leaderboard");
        var caption = go.GetComponentInChildren<Text>(true);
        Check("... and reads Leaderboard", caption != null && caption.text == "Leaderboard");

        // Persistent calls are runtime-only; invoke the same method directly.
        ((startMenu)target).leaderboard();
        var panel = LeaderboardPanel.Current;
        Check("LeaderBoard button opens the in-game panel", panel != null);
        if (panel == null) return;
        Check("panel is populated from the fake", panel.CurrentState == LeaderboardPanel.State.Populated);
        Check("panel uses the scene's Orbitron",
              panel.GetComponentInChildren<Text>().font != null &&
              panel.GetComponentInChildren<Text>().font.name.Contains("Orbitron"));
        Check("panel sits above the home canvas", panel.GetComponent<Canvas>().sortingOrder > GameObject.Find("MainMenuCanvas").GetComponent<Canvas>().sortingOrder);

        panel.ViewAllButton.onClick.Invoke();
        Check("View all no longer opens the store's native screen (and is not offered without the shared board)",
              fake.NativeUICalls.Count == 0 && !panel.ViewAllButton.gameObject.activeSelf && !LeaderboardFullView.IsOpen);

        Check("back closes the panel instead of leaving Options", LeaderboardPanel.CloseIfOpen());
        Check("panel gone", !LeaderboardPanel.IsOpen && !LeaderboardPanel.CloseIfOpen());
    }
}
