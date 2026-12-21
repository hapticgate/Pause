using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Phase 2 of the shared leaderboard (docs/shared-leaderboard.md): the UI, against FakeSharedBoard and FakeLeaderboards.
//   1  the home Leaderboard button: shared board only when sharing is on and the backend usable, else the native panel
//   2  the shared panel: sorts load from the service (never re-sorted here), own row off the page, the cache rule,
//      platform marks, the error state with the native-board fallback
//   2c seasons: Season 3 (docs/season-3-board.md): the panel shows the S3 board by default, labelled SEASON 3, every player ranked together
//      (a player who has not played Season 3 keeps their Season 2 row, badged S2); VIEW ALL's S3 | S2 switch shows the frozen Season 2 archive (S1 badges there)
//   3  the Leaderboard Settings modal: sync now results, the sharing switch, delete with its confirm step, privacy link, back
//   4  VIEW ALL: the full-screen shared board (LeaderboardFullView): the pager (25 per page, 100 cap, no repeats, own
//      rank), the row model (every number under its label, ROUNDS, dashes), the view (paging on scroll, tabs, sorts,
//      own row, offline message and retry, back), and VIEW ALL needing only the shared board
public static class LeaderboardSettingsTest
{
    static int failures;

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[LBS] PASS  " : "[LBS] FAIL  ") + what);
        if (!ok) failures++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static readonly Vector2 Phone = new Vector2(1080f, 2340f);
    static readonly Rect PhoneSafe = new Rect(0f, 63f, 1080f, 2202f);
    static float nativeNow, sharedNow;
    static long unix;
    static FakeLeaderboards nativeFake;
    static FakeSharedBoard sharedFake;

    static LeaderboardBoard[] FullTable()
    {
        return new[]
        {
            new LeaderboardBoard(LeaderboardBoards.TopScore, "CgkUScore", AchievementIds.IosPrefix + "top_score", "Top Score", "s",
                LeaderboardSort.HigherIsBetter, LeaderboardBoards.FormatScore, r => r.score, 1),
            new LeaderboardBoard(LeaderboardBoards.RunStarDust, "CgkUDust", "", "Star Dust", "d",
                LeaderboardSort.HigherIsBetter, LeaderboardBoards.FormatHundredths, r => (long)System.Math.Round(r.starDust * 100.0), 1),
            new LeaderboardBoard(LeaderboardBoards.FurthestWorld, "CgkUWorlds", "", "Worlds", "w",
                LeaderboardSort.HigherIsBetter, LeaderboardBoards.FormatWorlds, r => System.Math.Max(0, r.worldsCleared), 1),
            new LeaderboardBoard(LeaderboardBoards.BoostedRuns, "CgkUBoosted", "", "Power-Ups", "b",
                LeaderboardSort.HigherIsBetter, LeaderboardBoards.FormatScore, r => r.score, 1, true),
        };
    }

    public static int Execute()
    {
        failures = 0;
        using var sandbox = new TestHarness.Sandbox();
        var settling = LeaderboardService.CloudSettling;
        var shared = SharedLeaderboardService.HasInstance ? SharedLeaderboardService.Instance : null;
        var native = LeaderboardService.HasInstance ? LeaderboardService.Instance : null;
        var opener = ExternalLinks.Opener;
        var clock = LeaderboardSettingsPanel.Clock;
        var deviceOffline = LeaderboardSettingsPanel.DeviceOffline;
        LeaderboardService.CloudSettling = () => false;
        LeaderboardBoards.OverrideForTests(FullTable());
        try
        {
            Home();
            SharedPanel();
            Paging();
            Seasons();
            Modal();
            FullView();
        }
        finally
        {
            LeaderboardAge.OverrideClockForTests(null);
            LeaderboardPanel.Close();
            LeaderboardSettingsPanel.Close();
            LeaderboardBoards.OverrideForTests(null);
            LeaderboardService.CloudSettling = settling;
            SharedLeaderboardService.Instance = shared;
            LeaderboardService.Instance = native;
            ExternalLinks.Opener = opener;
            ExternalLinks.ResetGuard();
            LeaderboardSettingsPanel.Clock = clock;
            LeaderboardSettingsPanel.DeviceOffline = deviceOffline;
        }
        Debug.Log("[LBS] failures: " + failures);
        return failures;
    }

    static string[] Keys()
    {
        var keys = new List<string>
        {
            SharedLeaderboardService.SharingKey, SharedLeaderboardService.PendingKey, SharedLeaderboardService.SubmittedKey,
            SharedLeaderboardService.BoundUidKey, SharedLeaderboardService.RoundsKey,
            SharedLeaderboardService.SeasonBestKey, SharedLeaderboardService.BoardSeasonKey,
            LeaderboardService.PendingKey, LeaderboardService.SubmittedKey, LeaderboardService.NormalBestKey, LeaderboardService.BoostedBestKey,
            LeaderboardService.BoundPlayerKey, LeaderboardService.SeasonKey, RunScore.BestScoreKey, AccountLink.DisconnectedKey,
        };
        for (int t = 0; t < 2; t++) for (int c = 0; c < 3; c++)
            foreach (int season in SeasonConfig.BoardSeasons) keys.Add(SharedLeaderboardService.CacheKey((SharedTable)t, (SharedColumn)c, season));
        keys.Add(SharedLeaderboardService.LegacySeasonFilterKey);
        return keys.ToArray();
    }

    // Both services on fresh fakes: platform and Firebase signed in, sharing on (the default).
    static void Setup(bool sharedSignedIn = true)
    {
        LeaderboardPanel.Close();
        LeaderboardSettingsPanel.Close();
        foreach (string k in Keys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        nativeNow = 0f; sharedNow = 100f; unix = 1700000000;
        nativeFake = new FakeLeaderboards { LocalPlayerName = "KANEDA", LocalPlayerId = "local" };
        LeaderboardService.Instance = new LeaderboardService(nativeFake, () => nativeNow) { PlayerId = () => "local" };
        sharedFake = new FakeSharedBoard { SignedIn = sharedSignedIn };
        sharedFake.Now = 1000000 + sharedNow;
        SharedLeaderboardService.Instance = new SharedLeaderboardService(sharedFake, () => sharedNow)
        {
            PlatformSignedIn = () => true,
            Disconnected = () => false,
            PlayerName = () => "KANEDA",
            UnixNow = () => unix,
        };
    }

    static SharedDoc Doc(string name, string platform, long score, long dust, int worlds, int ship, int powerUps = 0, int hearts = 3, int pauses = 1)
    {
        var d = new SharedDoc { name = name, platform = platform, season = SeasonConfig.BoardSeason };   // a live-season row
        var run = SharedRun.Blank();
        run.score = score; run.dust = dust; run.worlds = worlds; run.ship = ship; run.hearts = hearts; run.endHearts = 0; run.pauses = pauses; run.powerUps = powerUps;
        d.Offer(run);
        return d;
    }

    // 12 other players on both platforms, the local player far down (off the page).
    static void SeedBoards()
    {
        for (int t = 0; t < 2; t++)
        {
            for (int i = 0; i < 12; i++)
                sharedFake.Seed((SharedTable)t, "p" + i,
                    Doc("PILOT" + i, i % 2 == 0 ? SharedBoardLimits.Android : SharedBoardLimits.Ios,
                        10000 - i * 100, 100 + i * 50, 3 + i,
                        1 + i % 9, t == 1 ? 1 : 0,
                        i == 3 ? 0 : 3 + i % 3, i == 2 ? -1 : i % 4));
            sharedFake.Seed((SharedTable)t, sharedFake.Uid, Doc("KANEDA", SharedBoardLimits.Ios, 50, 10, 1, 2, t == 1 ? 1 : 0));
        }
    }

    // ---- 4 VIEW ALL: the full-screen shared board ----

    static void FullView()
    {
        // The pager: 130 players with ties, the local player at #47 (off the first page).
        Setup();
        for (int i = 0; i < 130; i++)
        {
            string uid = i == 46 ? sharedFake.Uid : "f" + i.ToString("D3");
            var d = Doc("F" + i, i % 2 == 0 ? SharedBoardLimits.Android : SharedBoardLimits.Ios, 20000 - (i / 3) * 10, 100 + i, 1 + i % 7, 1 + i % 9);
            d.rounds = i; d.hasRounds = i % 5 != 0;
            sharedFake.Seed(SharedTable.Main, uid, d);
        }
        var svc = SharedLeaderboardService.Instance;
        var pager = new SharedBoardPager(svc);
        bool ok = false;
        pager.Start(SharedTable.Main, SharedColumn.Score, true, r => ok = r);
        Check("pager: the first page is the service's top 10, more is available",
              ok && pager.Loaded && pager.Count == 10 && pager.MoreAvailable && !pager.LoadingFirst);
        Check("pager: the player off the first page: no row held, no rank known (rank 0)",
              pager.HasPlayer && pager.PlayerIndex < 0 && pager.PlayerRank == 0);
        sharedFake.AfterLimits.Clear();
        int pages = 0;
        while (pager.RequestMore()) pages++;
        var ids = new HashSet<string>();
        bool ranks = true;
        for (int i = 0; i < pager.Count; i++) { ids.Add(pager.Rows[i].playerId); if (pager.Rows[i].rank != i + 1) ranks = false; }
        bool limits = sharedFake.AfterLimits.Count == pages;
        foreach (int l in sharedFake.AfterLimits) if (l > SharedBoardLimits.MaxListLimit) limits = false;
        Check("pager: pages of 25 up to the 100-row cap (10 + 25 + 25 + 25 + 15), then stops",
              pager.Count == 100 && pages == 4 && pager.AtCap && !pager.MoreAvailable && !pager.RequestMore() && limits);
        Check("pager: no player repeated across pages (ties included), ranks 1..100", ids.Count == 100 && ranks);
        int at = pager.PlayerIndex;
        Check("pager: the player's row is found on a later page and its rank is known",
              at >= 44 && at <= 46 && pager.Rows[at].playerId == sharedFake.Uid && pager.PlayerRank == at + 1);

        pager.Start(SharedTable.Main, SharedColumn.Dust, false);
        Check("pager: another sort starts over at the top 10", pager.Count == 10 && pager.Column == SharedColumn.Dust);
        sharedFake.Fail = SharedResult.Offline;
        Check("pager: a failed page is asked for, rows stay", pager.RequestMore() && pager.MoreFailed && pager.Count == 10 && pager.MoreAvailable);
        sharedFake.Fail = null;
        Check("pager: and a later ask gets it", pager.RequestMore() && !pager.MoreFailed && pager.Count == 35);

        Setup();
        for (int i = 0; i < 7; i++) sharedFake.Seed(SharedTable.Power, "s" + i, Doc("S" + i, SharedBoardLimits.Android, 500 - i, 10, 1, 1, 3));
        pager = new SharedBoardPager(SharedLeaderboardService.Instance);
        pager.Start(SharedTable.Power, SharedColumn.Score, false);
        Check("pager: a short board has nothing more to load", pager.Count == 7 && !pager.MoreAvailable && !pager.RequestMore() && !pager.HasPlayer && pager.PlayerRank == 0);
        Setup();
        sharedFake.Fail = SharedResult.Offline;
        pager = new SharedBoardPager(SharedLeaderboardService.Instance);
        pager.Start(SharedTable.Main, SharedColumn.Score, true);
        Check("pager: offline with no cache fails the first page", pager.Failed && !pager.Loaded && pager.Count == 0);

        // The row model.
        long nowMs = 1800000000000L;
        LeaderboardAge.OverrideClockForTests(() => nowMs);
        var full = new SharedDoc { name = "Kaneda", platform = SharedBoardLimits.Ios, score = 12345, dust = 123456, worlds = 12, season = SeasonConfig.BoardSeason,
                                   rounds = 1087, hasRounds = true, level = 14, updatedAtMs = nowMs - 3 * LeaderboardAge.DayMs };
        full.run = new SharedRun { ship = 7, hearts = 4, endHearts = 2, pauses = 3, skin = 1, powerUps = LeaderboardRunTag.PowerDust | LeaderboardRunTag.PowerClear };
        var m = LeaderboardFullRow.From(SharedBoardRows.ToEntry(12, "u", full, SharedColumn.Score, false), SharedTable.Power);
        Check("row model: every number under its label",
              m.rank == "#12" && m.name == "KANEDA" && m.platform == "ios" && m.score == "12,345" && m.dust == "1,234" && m.worlds == "12"
              && m.rounds == "1,087" && m.hearts == "4 / 2" && m.pauses == "3" && m.ship == 7 && m.skin == 1 && m.updated == "SEEN 3D" && m.season == null && m.level == "14");
        full.lastSeenMs = nowMs - 2 * 3600000L;
        var seen = LeaderboardFullRow.From(SharedBoardRows.ToEntry(12, "u", full, SharedColumn.Score, false), SharedTable.Power);
        Check("row model: the player's last login wins over the last update (3 days ago, seen 2 hours ago: SEEN TODAY)", seen.updated == LeaderboardFullRow.SeenToday);
        Check("row model: the Power-Ups table spells out the boosters", m.powerText == LeaderboardRunTag.PowerUpLabel(LeaderboardRunTag.PowerDust | LeaderboardRunTag.PowerClear)
              && m.powerText.Contains("CLEAR"));
        var bare = new SharedDoc { name = "", platform = SharedBoardLimits.Android, worlds = 2, season = 0 };
        bare.run = SharedRun.Blank();
        var b = LeaderboardFullRow.From(SharedBoardRows.ToEntry(0, "v", bare, SharedColumn.Worlds, true), SharedTable.Main);
        Check("row model: what the row does not know is a dash (no rounds field: a dash, not 0)",
              b.rank == "#--" && b.name == "PILOT" && b.score == LeaderboardFullRow.Dash && b.dust == LeaderboardFullRow.Dash && b.worlds == "2"
              && b.rounds == LeaderboardFullRow.Dash && b.hearts == LeaderboardFullRow.Dash && b.pauses == LeaderboardFullRow.Dash
              && b.ship == 0 && b.updated == LeaderboardFullRow.Dash && b.powerText == LeaderboardFullRow.Dash && b.mine);
        Check("row model: a past season's row carries its badge", b.season == "S1" && b.seasonNumber == 1);
        var zero = new SharedDoc { name = "Z", platform = SharedBoardLimits.Android, score = 5, rounds = 0, hasRounds = true, updatedAtMs = nowMs };
        var z = LeaderboardFullRow.From(SharedBoardRows.ToEntry(1, "z", zero, SharedColumn.Score, false), SharedTable.Main);
        Check("row model: a counted 0 rounds shows 0, today shows TODAY, the main table shows no boosters",
              z.rounds == "0" && z.updated == LeaderboardFullRow.SeenToday && z.powerText == LeaderboardFullRow.Dash);
        LeaderboardAge.OverrideClockForTests(null);

        // The view.
        Setup();
        for (int i = 0; i < 130; i++)
        {
            string uid = i == 60 ? sharedFake.Uid : "g" + i.ToString("D3");
            var d = Doc("G" + i, SharedBoardLimits.Android, 30000 - i * 10, 100 + i, 1 + i % 7, 1 + i % 9);
            d.rounds = 1000 + i; d.hasRounds = true;
            d.level = i % 2 == 0 ? 3 + i : 0;   // every other row is an old one with no level
            sharedFake.Seed(SharedTable.Main, uid, d);
        }
        for (int i = 0; i < 4; i++) sharedFake.Seed(SharedTable.Power, "h" + i, Doc("H" + i, SharedBoardLimits.Ios, 900 - i, 10, 1, 1, 1));
        var panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("view all: offered on the shared panel", panel.SharedMode && panel.ViewAllButton.gameObject.activeSelf);
        nativeFake.Available = false;
        panel.Reload();
        Check("view all: needs only the shared board, not Play Games / Game Center", panel.ViewAllButton.gameObject.activeSelf);
        panel.ViewAllButton.onClick.Invoke();
        var view = LeaderboardFullView.Current;
        Check("view all: opens the full-screen board on the panel's table and sort, above the panel",
              view != null && view.Table == SharedTable.Main && view.Column == SharedColumn.Score && LeaderboardPanel.IsOpen
              && view.GetComponent<Canvas>().sortingOrder > panel.GetComponent<Canvas>().sortingOrder && nativeFake.NativeUICalls.Count == 0);
        if (view == null) return;
        Check("view: populated with the first 10 rows, the footer says more is coming",
              view.CurrentState == LeaderboardFullView.State.Populated && view.RowCount == 10 && view.FooterText == LeaderboardFullView.Footer_Loading);
        Check("view: each row breaks its numbers out (rank, name, score, dust, worlds, ROUNDS, hearts, pauses, updated)",
              view.CellText(0, "Rank") == "#1" && view.CellText(0, "Name") == "G0" && view.CellText(0, "Score") == "30,000" && view.CellText(0, "Dust") == "1"
              && view.CellText(0, "Worlds") == "1" && view.CellText(0, "Rounds") == "1,000" && view.CellText(0, "Hearts") == "3 / 0"
              && view.CellText(0, "Pauses") == "1" && view.CellText(0, "RoundsLabel") == "ROUNDS" && view.CellText(0, "PowerUps") == null);
        Check("view: the LEVEL cell shows the highest LV, and a dash for a row from before the field",
              view.CellText(0, "Level") == "3" && view.CellText(0, "LevelLabel") == "LEVEL" && view.CellText(1, "Level") == LeaderboardFullRow.Dash && view.CellText(2, "Level") == "5");
        Check("view: the player's row is pinned, rank unknown while off the loaded pages", view.PlayerRankText == "#--");
        for (int i = 0; i < 10 && view.RowCount < 100; i++) view.ScrollTo(view.ContentHeight);
        Check("view: scrolling pages in 25 at a time up to the 100 cap", view.RowCount == 100 && view.FooterText == LeaderboardFullView.FooterCap
              && view.Pager.Count == 100);
        // ONLY THE ROWS ON SCREEN HAVE VIEWS: 100 rows loaded, a viewport's worth (plus the overscan) built, rebound as it scrolls
        Check("view: 100 rows loaded leave only the viewport's row views alive (" + view.RowViewCount + " views, budget " + view.RowViewBudget + ": the list's rows plus " +
              LeaderboardFullView.Overscan + " either side), not one per row",
              view.RowViewCount > 0 && view.RowViewCount <= view.RowViewBudget && view.RowViewBudget < 20
              && view.Root.Find("List/Rows").childCount <= view.RowViewBudget + 1);
        view.ScrollTo(view.ContentHeight);
        Check("view: scrolled to the bottom, the last row is bound (#100) and the first has no view", view.CellText(99, "Rank") == "#100" && view.CellText(99, "Name") == "G99"
              && view.CellText(0, "Rank") == null);
        view.ScrollToRow(59);
        Check("view: the player's row is highlighted in the list and its rank is pinned", view.RowHighlighted(60) && !view.RowHighlighted(59)
              && view.PlayerRankText == "#61" && view.CellText(60, "Name") == "G60" && view.CellText(59, "Score") == "29,410");
        view.ScrollTo(0f);
        Check("view: back at the top the first rows are bound again, with their own words (the rebound views keep nothing of the rows before)",
              view.CellText(0, "Rank") == "#1" && view.CellText(0, "Name") == "G0" && view.CellText(1, "Rank") == "#2" && !view.RowHighlighted(0) && view.CellText(0, "Rounds") == "1,000"
              && view.RowViewCount <= view.RowViewBudget && view.Pager.Count == 100);
        view.Sorts[2].onClick.Invoke();
        Check("view: a sort switches in place (worlds) and starts at the top", view.Column == SharedColumn.Worlds && view.RowCount == 10 && view.Table == SharedTable.Main);
        view.Tabs[1].onClick.Invoke();
        Check("view: the POWER-UPS tab shows its table, no sorts, the boosters cell",
              view.Table == SharedTable.Power && view.RowCount == 4 && !view.Sorts[0].gameObject.activeSelf
              && view.CellText(0, "PowerUps") == LeaderboardRunTag.PowerUpLabel(1) && view.FooterText == null);
        Check("view: the POWER-UPS tab keeps the LEVEL cell next to the boosters (a dash on rows with no level)",
              view.CellText(0, "Level") == LeaderboardFullRow.Dash && view.CellText(0, "LevelLabel") == "LEVEL" && view.CellText(0, "PowerUpsLabel") == "POWER-UPS");
        Check("view: the POWER-UPS rows are a line taller (boosters on a line of their own), MAIN rows are not", view.RowHeight > LeaderboardFullView.RowHeightMain);
        view.Tabs[0].onClick.Invoke();
        Check("view: MAIN again keeps the last sort", view.Table == SharedTable.Main && view.Column == SharedColumn.Worlds && view.Sorts[0].gameObject.activeSelf);
        Check("view: the back layer is the view's, above the panel's", ReferenceEquals(BackNavigator.Top, view));
        Check("view: back closes the view and leaves the panel open", LeaderboardFullView.CloseIfOpen() && !LeaderboardFullView.IsOpen && LeaderboardPanel.IsOpen
              && ReferenceEquals(BackNavigator.Top, panel));
        LeaderboardPanel.Close();

        // Offline: the panel's message, RETRY; closing the panel closes the view too.
        Setup();
        for (int i = 0; i < 3; i++) sharedFake.Seed(SharedTable.Main, "o" + i, Doc("O" + i, SharedBoardLimits.Android, 100 - i, 10, 1, 1));
        sharedFake.Fail = SharedResult.Offline;
        view = LeaderboardFullView.Open(SharedLeaderboardService.Instance, SharedTable.Main, SharedColumn.Score, null, Phone, PhoneSafe);
        Check("view offline: the panel's own message and RETRY", view.CurrentState == LeaderboardFullView.State.Error
              && view.MessageText == LeaderboardPanel.ErrorTitle && view.RetryButton != null && view.RowCount == 0);
        sharedFake.Fail = null;
        view.RetryButton.onClick.Invoke();
        Check("view offline: RETRY loads once back online", view.CurrentState == LeaderboardFullView.State.Populated && view.RowCount == 3
              && view.PlayerRankText == "#--" && view.FooterText == null);
        LeaderboardPanel.Open(null, null, Phone, PhoneSafe, true, SharedLeaderboardService.Instance);
        Check("view: opening or closing the panel takes the view with it", !LeaderboardFullView.IsOpen);
        LeaderboardPanel.Close();

        // The native panel on a device without the shared board: no VIEW ALL (it no longer opens the store's screen).
        Setup();
        SharedLeaderboardService.Instance = new SharedLeaderboardService(new NullSharedBoard(), () => 0f);
        panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("view all: not offered without the shared board", !panel.SharedMode && !panel.ViewAllButton.gameObject.activeSelf);
        LeaderboardPanel.Close();
    }

    // A native score mark with its run, in the submitted or the pending record.
    static void Mark(string key)
    {
        var marks = LeaderboardService.ScoreTable.Load(key);
        marks.Set(LeaderboardBoards.TopScore, 4000, LeaderboardRunTag.Encode(5, 3, 0, 1, 0, 100, 2, 0, 4000));
        marks.Save(key);
    }

    static int MarkCount(LeaderboardPanel panel)
    {
        int n = 0;
        foreach (var img in panel.GetComponentsInChildren<Image>()) if (img.name == "Platform" && img.sprite != null) n++;
        return n;
    }

    // ---- 1 the home button ----

    static void Home()
    {
        Setup();
        var panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("home: sharing on and the backend usable opens the shared board", panel.SharedMode);
        LeaderboardPanel.Close();

        SharedLeaderboardService.SharingOn = false;
        panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("home: sharing off opens the native panel", !panel.SharedMode);
        LeaderboardPanel.Close();

        Setup();
        SharedLeaderboardService.Instance = new SharedLeaderboardService(new NullSharedBoard(), () => 0f);
        panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("home: the Null backend (no SDK) opens the native panel", !panel.SharedMode);
        LeaderboardPanel.Close();

        Setup(false);
        panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("home: a backend with no Firebase user opens the native panel", !panel.SharedMode);
        LeaderboardPanel.Close();

        Setup();
        sharedFake.Available = false;
        panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("home: an unavailable backend opens the native panel", !panel.SharedMode);
        LeaderboardPanel.Close();
    }

    // ---- 2b the shared board scrolls past the top 10 ----

    static void Paging()
    {
        var screens = new[]
        {
            ("tall phone", Phone, PhoneSafe),
            ("Flip7 cover 948x1048", new Vector2(948f, 1048f), new Rect(0f, 0f, 948f, 1048f)),
            ("16:9 landscape", new Vector2(1920f, 1080f), new Rect(0f, 0f, 1920f, 1080f)),
            ("small 2:3", new Vector2(640f, 960f), new Rect(0f, 0f, 640f, 960f)),
        };
        foreach (var (name, screen, safe) in screens)
        {
            Setup();
            for (int i = 0; i < 140; i++)
                sharedFake.Seed(SharedTable.Main, "p" + i.ToString("D3"),
                    Doc("PILOT" + i, i % 2 == 0 ? SharedBoardLimits.Android : SharedBoardLimits.Ios, 20000 - i * 100, 100 + i * 5, 3 + i % 6, 1 + i % 9));
            // the local player sits at rank 16 of the score board (inside the second page)
            sharedFake.Seed(SharedTable.Main, sharedFake.Uid, Doc("KANEDA", SharedBoardLimits.Ios, 20000 - 14 * 100 - 50, 10, 1, 2));
            var panel = LeaderboardPanel.OpenHome(screen, safe, true);
            Check(name + ": shared board, top 10 first, one read, no cursor query",
                  panel.SharedMode && panel.RowCount == 10 && sharedFake.LoadCalls == 1 && sharedFake.AfterCalls == 0 && panel.MoreAvailable);
            Check(name + ": the list scrolls (a footer line follows row 10)", panel.ListScrolls && panel.ListContentHeight > panel.ListViewHeight);
            Check(name + ": a pool of row views, a screenful plus a few, never one per row",
                  panel.PoolSize >= 4 && panel.PoolSize <= 25 && ActiveRows(panel) <= panel.PoolSize);

            panel.ScrollListTo(panel.ListContentHeight - panel.ListViewHeight);
            Check(name + ": scrolling to the end loads the next 25 with one cursor query",
                  sharedFake.AfterCalls == 1 && sharedFake.AfterLimits[0] == 25 && panel.PagedRowCount == 35);
            Check(name + ": the cursor is the 10th row", sharedFake.LastCursor.uid == "p009");

            // the own row, loaded on page 2: ranks continue (#16) and it is highlighted (bone rank on the red plate)
            var rowsT = panel.PanelRoot.Find("List/Rows");
            panel.ScrollListTo(14f * 58f);
            var rank16 = rowsT.Find("Row15/Rank");
            Check(name + ": row 16 reads #16 and is the player's own, drawn highlighted",
                  rank16 != null && rank16.GetComponent<Text>().text == "#16" && rank16.GetComponent<Text>().color == AkiraPalette.Bone
                  && rowsT.Find("Row15/Name").GetComponent<Text>().text.Contains("KANEDA"));
            var rank17 = rowsT.Find("Row16/Rank");
            Check(name + ": the next row reads #17 and is not highlighted", rank17 != null && rank17.GetComponent<Text>().text == "#17" && rank17.GetComponent<Text>().color != AkiraPalette.Bone);

            int objects = rowsT.GetComponentsInChildren<Transform>(true).Length;
            for (int i = 0; i < 12; i++) panel.ScrollListTo(panel.ListContentHeight - panel.ListViewHeight);
            Check(name + ": the board stops at 100 rows; every cursor query asked for 25 or fewer",
                  panel.PagedRowCount == 100 && !panel.MoreAvailable && panel.FooterText == "TOP 100" && Max(sharedFake.AfterLimits) <= SharedBoardLimits.MaxListLimit
                  && sharedFake.AfterCalls == 4);
            int calls = sharedFake.AfterCalls;
            panel.ScrollListTo(panel.ListContentHeight - panel.ListViewHeight);
            Check(name + ": nothing more is read past the cap", sharedFake.AfterCalls == calls);
            panel.ScrollListTo(0f);
            panel.ScrollListTo(40f * 58f);
            panel.ScrollListTo(97f * 58f);
            Check(name + ": scrolling the whole board never grows the row views", ActiveRows(panel) <= panel.PoolSize);
            Check(name + ": the last row is bound at the bottom", rowsT.Find("Row99/Rank") != null && rowsT.Find("Row99/Rank").GetComponent<Text>().text == "#100");

            // another sort resets paging; the Power-Ups table stays the top 10
            panel.SelectBoard(LeaderboardBoards.RunStarDust);
            Check(name + ": switching the sort starts over at the top 10", panel.RowCount == 10 && panel.PagedRowCount == 10);
            panel.SelectBoard(LeaderboardBoards.BoostedRuns);
            Check(name + ": the Power-Ups table is not paged", panel.PagedRowCount == 0 && !panel.MoreAvailable);
            LeaderboardPanel.Close();
        }

        // a failed page keeps what is shown, says so, and retries on a later scroll
        Setup();
        for (int i = 0; i < 40; i++) sharedFake.Seed(SharedTable.Main, "q" + i.ToString("D2"), Doc("Q" + i, SharedBoardLimits.Android, 9000 - i * 10, 10, 1, 1));
        var p2 = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        sharedFake.Fail = SharedResult.Offline;
        p2.ScrollListTo(p2.ListContentHeight - p2.ListViewHeight);
        Check("a failed page: rows stay, the footer says so, more is still offered",
              p2.PagedRowCount == 10 && p2.MoreAvailable && p2.FooterText == "COULDN'T LOAD MORE" && !p2.MoreLoading);
        LeaderboardPanel.Close();
        Setup();
        sharedFake.Seed(SharedTable.Main, "a", Doc("A", SharedBoardLimits.Android, 100, 10, 1, 1));
        var p3 = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("fewer than 10 rows: nothing more to load", p3.PagedRowCount == 1 && !p3.MoreAvailable && !p3.ListScrolls);
        LeaderboardPanel.Close();
    }

    // ---- 2c seasons ----

    static int Badges(LeaderboardPanel panel, out int rows, out bool allS1)
    {
        int n = 0;
        rows = 0;
        allS1 = true;
        var rowsT = panel.PanelRoot.Find("List/Rows");
        for (int i = 0; i < rowsT.childCount; i++)
        {
            var row = rowsT.GetChild(i);
            if (!row.gameObject.activeSelf || !row.name.StartsWith("Row")) continue;
            rows++;
            var label = row.Find("Season/Label");
            if (label == null) continue;
            n++;
            if (label.GetComponent<Text>().text != "S1") allS1 = false;
        }
        return n;
    }

    static string RowName(LeaderboardPanel panel, int i)
    {
        var t = panel.PanelRoot.Find("List/Rows/Row" + i + "/Name");
        return t != null ? t.GetComponent<Text>().text : null;
    }

    static void Seasons()
    {
        Setup();
        int cur = SeasonConfig.BoardSeason, arch = SeasonConfig.ArchiveSeason;
        // Live: 12 players, p0, p3, p6, p9 still on 1.4.x (their rows are Season 2, shown badged S2 until they play Season 3); the
        // rest and the local player have a Season 3 score. The archive: the Season 2 board as copied (p1, p4, p7, p10 never played Season 2: Season 1 rows).
        for (int t = 0; t < 2; t++)
        {
            for (int i = 0; i < 12; i++)
            {
                var d = Doc("PILOT" + i, i % 2 == 0 ? SharedBoardLimits.Android : SharedBoardLimits.Ios, 10000 - i * 100, 100 + i * 50, 3 + i, 1 + i % 9, t == 1 ? 1 : 0);
                d.season = i % 3 == 0 ? arch : cur;
                sharedFake.Seed((SharedTable)t, "p" + i, d);
                var old = Doc("VETERAN" + i, i % 2 == 0 ? SharedBoardLimits.Android : SharedBoardLimits.Ios, 90000 - i * 100, 100 + i * 50, 3 + i, 1 + i % 9, t == 1 ? 1 : 0);
                old.season = i % 3 == 1 ? 0 : arch;
                sharedFake.SeedArchive((SharedTable)t, "p" + i, old);
            }
            var mine = Doc("KANEDA", SharedBoardLimits.Ios, 9650, 10, 1, 2, t == 1 ? 1 : 0);   // #5 on the live board, between PILOT3 and PILOT4
            mine.season = cur;
            sharedFake.Seed((SharedTable)t, sharedFake.Uid, mine);
            var mineOld = Doc("KANEDA", SharedBoardLimits.Ios, 99999, 10, 1, 2, t == 1 ? 1 : 0);
            mineOld.season = arch;
            sharedFake.SeedArchive((SharedTable)t, sharedFake.Uid, mineOld);
        }
        var panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        int rows; bool allS1;
        int badges = Badges(panel, out rows, out allS1);
        var desc = panel.PanelRoot.Find("Description").GetComponent<Text>().text;
        Check("seasons: the panel shows the S3 board by default, labelled SEASON 3 under the tabs",
              panel.SharedMode && panel.Tabs.Count == 2 && desc == "SEASON 3" && sharedFake.LoadSeasons.Count > 0
              && sharedFake.LoadSeasons[sharedFake.LoadSeasons.Count - 1] == cur);
        Check("seasons: the S3 board ranks every Season 3 row above the Season 2 rows (top 10 = nine Season 3 rows, then PILOT0, the best S2 row, badged S2)",
              rows == 10 && badges == 1 && RowName(panel, 0).Contains("PILOT1") && RowName(panel, 9).Contains("PILOT0")
              && panel.PanelRoot.Find("List/Rows/Row9/Season/Label").GetComponent<Text>().text == "S2"
              && panel.PanelRoot.Find("List/Rows/Row0/Season") == null
              && panel.PanelRoot.Find("List/Rows/Row0/Rank").GetComponent<Text>().text == "#1");
        panel.SelectBoard(LeaderboardBoards.BoostedRuns);
        badges = Badges(panel, out rows, out allS1);
        desc = panel.PanelRoot.Find("Description").GetComponent<Text>().text;
        Check("seasons: the Power-Ups tab is the Season 3 board too, its line names the season", rows == 10 && badges == 1 && desc.StartsWith("SEASON 3"));
        Check("seasons: the shared description line: season, then the age or the board's note",
              LeaderboardPanel.SharedDescription(LeaderboardBoards.Get(LeaderboardBoards.TopScore), null) == "SEASON 3"
              && LeaderboardPanel.SharedDescription(LeaderboardBoards.Get(LeaderboardBoards.TopScore), "UPDATED 5 MIN AGO") == "SEASON 3 \u00B7 UPDATED 5 MIN AGO");
        LeaderboardPanel.Close();

        // VIEW ALL: S3 by default, the S3 | S2 switch, S2 = the archive.
        var view = LeaderboardFullView.Open(SharedLeaderboardService.Instance, SharedTable.Main, SharedColumn.Score, null, Phone, PhoneSafe);
        Check("seasons: VIEW ALL opens on S3, the switch offers S3 and S2 with S3 lit",
              view.Season == cur && view.SeasonButtons.Count == 2
              && view.SeasonButtons[0].GetComponentInChildren<Text>().text == "S3" && view.SeasonButtons[1].GetComponentInChildren<Text>().text == "S2"
              && view.SeasonButtons[0].GetComponent<CelShape>().fill == TagPalette.InfoDeep && view.SeasonButtons[1].GetComponent<CelShape>().fill == AkiraPalette.Card);
        Check("seasons: VIEW ALL S3: Season 3 rows first, the status line says SEASON 3, the player's Season 3 row pinned at #3",
              view.CurrentState == LeaderboardFullView.State.Populated && view.RowCount == 10 && view.StatusText == "SEASON 3"
              && view.Pager.Season == cur && view.PlayerRankText == "#3");
        Check("seasons: VIEW ALL S3: a player who has not played Season 3 carries the S2 badge (below every Season 3 row), one who has none",
              LeaderboardFullRow.From(view.Pager.Rows[9], SharedTable.Main, cur).season == "S2"
              && LeaderboardFullRow.From(view.Pager.Rows[0], SharedTable.Main, cur).season == null);
        bool touchOk = true;
        foreach (var b in view.SeasonButtons)
        {
            var rt = (RectTransform)b.transform;
            var shape = b.GetComponent<CelShape>();
            touchOk &= rt.rect.height - shape.raycastPadding.y - shape.raycastPadding.w >= LeaderboardFullView.MinTapUnits - .01f;
        }
        Check("seasons: the switch is a 100-unit touch target, inside the content width", touchOk
              && ((RectTransform)view.SeasonButtons[1].transform).anchoredPosition.x + LeaderboardFullView.SeasonButtonWidth * .5f <= view.Units.x * .5f);
        view.SeasonButtons[1].onClick.Invoke();
        Check("seasons: S2 shows the frozen Season 2 archive (" + view.RowCount + " rows, " + view.CurrentState + ")",
              view.Season == arch && view.Pager.Season == arch && view.CurrentState == LeaderboardFullView.State.Populated
              && view.RowCount == 10 && view.Pager.MoreAvailable && sharedFake.LoadSeasons[sharedFake.LoadSeasons.Count - 1] == arch);
        view.ScrollToRow(9);
        Check("seasons: scrolling pages on in the archive (13 rows)", view.RowCount == 13 && sharedFake.LoadSeasons[sharedFake.LoadSeasons.Count - 1] == arch);
        view.ScrollTo(0f);
        Check("seasons: S2 is lit, the status line reads SEASON 2 \u00B7 FINAL STANDINGS (" + view.StatusText + ")",
              view.StatusText == "SEASON 2 \u00B7 FINAL STANDINGS" && view.SeasonButtons[1].GetComponent<CelShape>().fill == TagPalette.InfoDeep);
        Check("seasons: the player's Season 2 best is their S2 row (#1 at 99,999)", view.PlayerRankText == "#1" && view.CellText(0, "Score") == "99,999");
        var oldRow = LeaderboardFullRow.From(view.Pager.Rows[2], SharedTable.Main, arch);
        var s2Row = LeaderboardFullRow.From(view.Pager.Rows[1], SharedTable.Main, arch);
        Check("seasons: in S2 the Season 1 rows carry the S1 badge, the Season 2 rows none",
              view.Pager.Rows[2].playerId == "p1" && oldRow.season == "S1" && s2Row.season == null);
        view.SelectTable(SharedTable.Power);
        Check("seasons: the tabs keep the season: Power-Ups S2 is the Power-Ups archive (" + view.RowCount + ", " + view.StatusText + ")",
              view.Season == arch && view.RowCount == 10 && view.StatusText == "SEASON 2 \u00B7 FINAL STANDINGS \u00B7 BOOSTED RUNS, RANKED BY SCORE");
        view.SeasonButtons[0].onClick.Invoke();
        Check("seasons: back to S3", view.Season == cur && view.RowCount == 10 && view.StatusText == "SEASON 3 \u00B7 BOOSTED RUNS, RANKED BY SCORE");
        LeaderboardFullView.Close();
        view = LeaderboardFullView.Open(SharedLeaderboardService.Instance, SharedTable.Main, SharedColumn.Score, null, Phone, PhoneSafe);
        Check("seasons: VIEW ALL opens on S3 every time", view.Season == cur && view.RowCount == 10);
        LeaderboardFullView.Close();
    }

    static int ActiveRows(LeaderboardPanel panel)
    {
        int n = 0;
        var rowsT = panel.PanelRoot.Find("List/Rows");
        for (int i = 0; i < rowsT.childCount; i++)
            if (rowsT.GetChild(i).gameObject.activeSelf && rowsT.GetChild(i).name.StartsWith("Row")) n++;
        return n;
    }

    static int Max(List<int> v) { int m = 0; foreach (int x in v) if (x > m) m = x; return m; }

    // ---- 2 the shared panel ----

    static void SharedPanel()
    {
        Setup();
        SeedBoards();
        var panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("shared: two tabs (MAIN, POWER-UPS) and three sort headers",
              panel.SharedMode && panel.Tabs.Count == 2 && panel.Headers.Count == 3 && panel.SelectedBoard == LeaderboardBoards.TopScore);
        Check("shared: populated with the top 10 in the service's order",
              panel.CurrentState == LeaderboardPanel.State.Populated && panel.RowCount == 10 && sharedFake.LoadCalls == 1);
        Check("shared: own row shows with no rank number (off the page)",
              panel.PlayerRowShown && panel.PlayerRankText == "#--" && panel.UnrankedNote == null);
        Check("shared: every row carries a platform mark (10 rows + own)", MarkCount(panel) == 11);

        var shRows = panel.PanelRoot.Find("List/Rows");
        Check("shared: ship icon, hearts (3) and pauses (0) columns render on a normal row",
              shRows.Find("Row0/Ship").GetComponent<Image>().sprite != null && LeaderboardTest.RunCount(shRows, "Row0", "Hearts") == "3"
              && LeaderboardTest.RunCount(shRows, "Row0", "Pauses") == "0" && LeaderboardTest.RunCount(shRows, "Row1", "Pauses") == "1");
        Check("shared: unknown pauses and unknown hearts show a dash",
              LeaderboardTest.RunCount(shRows, "Row2", "Pauses") == LeaderboardPanel.Dash && LeaderboardTest.RunCount(shRows, "Row3", "Hearts") == LeaderboardPanel.Dash
              && shRows.Find("Row3/Ship") != null);
        // Paragon ranks like any ship: its row keeps its ship and hearts.
        var paragonDoc = Doc("PARAGON", SharedBoardLimits.Android, 100, 1, 1, PremiumShips.Paragon, 0, 10, 9);
        var paragon = SharedBoardRows.ToEntry(1, "x", paragonDoc, SharedColumn.Score, false);
        Check("shared: a Paragon run keeps its ship and hearts", paragon.startShip == PremiumShips.Paragon && paragon.startHearts == 10);
        panel.SelectBoard(LeaderboardBoards.RunStarDust);
        Check("shared: the DUST header loads that sort from the service", sharedFake.LoadCalls == 2 && panel.SortedBoard == LeaderboardBoards.RunStarDust);
        var first = panel.PanelRoot.Find("List/Rows/Row0/Name");
        var firstName = first != null ? first.GetComponent<Text>() : null;
        Check("shared: rows are not re-sorted client-side (dust order = PILOT11 first)", firstName != null && firstName.text.Contains("PILOT11"));
        panel.SelectBoard(LeaderboardBoards.TopScore);
        Check("shared: SCORE again is within the 5 minute cache, no new read", sharedFake.LoadCalls == 2);
        panel.SelectBoard(LeaderboardBoards.BoostedRuns);
        Check("shared: the POWER-UPS tab reads the power table", sharedFake.LoadCalls == 3 && panel.SelectedTab == LeaderboardBoards.BoostedRuns
              && panel.CurrentState == LeaderboardPanel.State.Populated);
        var puRows = panel.PanelRoot.Find("List/Rows");
        Check("shared: the POWER-UPS rows carry the ship, hearts and pauses too",
              puRows.Find("Row0/Ship") != null && LeaderboardTest.RunCount(puRows, "Row0", "Hearts") == "3"
              && LeaderboardTest.RunCount(puRows, "Row1", "Pauses") == "1" && LeaderboardTest.RunCount(puRows, "Row2", "Pauses") == LeaderboardPanel.Dash);
        LeaderboardPanel.Close();

        // The same page opened again inside the TTL costs nothing, and says nothing of its age.
        panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("shared: reopening within the cache window reads nothing", sharedFake.LoadCalls == 3 && panel.AgeNote == null);
        LeaderboardPanel.Close();

        // An aged cache shown because the load failed carries its age.
        unix += 3600;
        sharedFake.Fail = SharedResult.Offline;
        panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("shared: a failed refresh serves the cached page with its age",
              panel.CurrentState == LeaderboardPanel.State.Populated && panel.AgeNote != null && panel.AgeNote.StartsWith("UPDATED"));
        LeaderboardPanel.Close();

        // Error state with the native fallback.
        Setup();
        SeedBoards();
        sharedFake.Fail = SharedResult.Offline;
        panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        Check("fallback: a failed shared load shows the error state with RETRY and a native-board action",
              panel.CurrentState == LeaderboardPanel.State.Error && panel.ActionButton != null && panel.NativeButton != null);
        sharedFake.Fail = null;
        panel.ActionButton.onClick.Invoke();
        Check("fallback: RETRY bypasses the cache and recovers", panel.CurrentState == LeaderboardPanel.State.Populated);
        LeaderboardPanel.Close();

        Setup();
        SeedBoards();
        sharedFake.Fail = SharedResult.Offline;
        // The store id the service asks for on this build target (Android "CgkUScore", or the iOS id when the editor targets iOS).
        var nativeService = LeaderboardService.Instance;
        nativeFake.SetBoard(nativeService.Usable(LeaderboardBoards.TopScore).PlatformId(nativeService.Ios),
                            new LeaderboardEntry { rank = 1, playerId = "x", playerName = "NATIVEPILOT", value = 5000 });
        panel = LeaderboardPanel.OpenHome(Phone, PhoneSafe, true);
        panel.NativeButton.onClick.Invoke();
        Check("fallback: the action turns the panel into the native board", !panel.SharedMode && panel.NativeButton == null);
        Check("fallback: and the native board loads", panel.CurrentState == LeaderboardPanel.State.Populated && MarkCount(panel) == 0);
        LeaderboardPanel.Close();
    }

    // ---- 3 the settings modal ----

    static void Modal()
    {
        // Sync: signed out everywhere.
        Setup(false);
        nativeFake.SignedIn = false;
        var modal = LeaderboardSettingsPanel.Open(null, Phone, PhoneSafe);
        modal.SyncButton.onClick.Invoke();
        Check("sync: signed out says to sign in", modal.SyncText == LeaderboardSettingsPanel.SignInText);
        LeaderboardSettingsPanel.Close();

        // Sync: signed in, the queues drain.
        Setup();
        nativeNow = 100f;
        modal = LeaderboardSettingsPanel.Open(null, Phone, PhoneSafe);
        Mark(LeaderboardService.SubmittedKey);
        // The shared board's backfill is the season's own runs (Season 3: never the native marks): one finished with sharing off.
        SharedLeaderboardService.SharingOn = false;
        SharedLeaderboardService.Instance.OfferRun(new LeaderboardRunStats { score = 4000, starDust = 1f, worldsCleared = 2, startShip = 5, startHearts = 3 }, true);
        SharedLeaderboardService.SharingOn = true;
        modal.SyncButton.onClick.Invoke();
        Check("sync: sends the bests and says Synced",
              modal.SyncText == LeaderboardSettingsPanel.SyncedText && !modal.Syncing && sharedFake.UploadCalls >= 1);
        LeaderboardSettingsPanel.Close();

        // Sync: nothing confirms. Offline only when the device is offline; otherwise a plain "couldn't sync".
        foreach (bool offline in new[] { true, false })
        {
            Setup();
            nativeFake.SubmitSucceeds = false;
            float t = 0f;
            LeaderboardSettingsPanel.Clock = () => t;
            LeaderboardSettingsPanel.DeviceOffline = () => offline;
            Mark(LeaderboardService.PendingKey);
            modal = LeaderboardSettingsPanel.Open(null, Phone, PhoneSafe);
            modal.SyncButton.onClick.Invoke();
            Check("sync: an unconfirmed send shows Syncing first", modal.Syncing && modal.SyncText == LeaderboardSettingsPanel.SyncingText);
            t = LeaderboardSettingsPanel.SyncWaitSeconds + 1f;
            modal.SendMessage("Update");
            string want = offline ? LeaderboardSettingsPanel.OfflineText : LeaderboardSettingsPanel.FailedText;
            Check("sync: times out as " + want + (offline ? " (device offline)" : " (device online)"), !modal.Syncing && modal.SyncText == want);
            LeaderboardSettingsPanel.Clock = () => Time.unscaledTime;
            LeaderboardSettingsPanel.Close();
        }

        // The sharing switch.
        Setup();
        Check("share: on by default", SharedLeaderboardService.SharingOn);
        modal = LeaderboardSettingsPanel.Open(null, Phone, PhoneSafe);
        modal.ShareButton.onClick.Invoke();
        Check("share: the toggle turns it off and persists it", !SharedLeaderboardService.SharingOn && PlayerPrefs.GetInt(SharedLeaderboardService.SharingKey, 1) == 0);
        Check("share: turning it off deletes nothing", sharedFake.DeleteCalls == 0);
        modal.ShareButton.onClick.Invoke();
        Check("share: and back on", SharedLeaderboardService.SharingOn);
        LeaderboardSettingsPanel.Close();

        // Delete with its confirm step.
        Setup();
        SeedBoards();
        modal = LeaderboardSettingsPanel.Open(null, Phone, PhoneSafe);
        Check("delete: a separate button, no confirm yet", modal.DeleteButton != null && modal.Stage == LeaderboardSettingsPanel.DeleteStage.Idle);
        modal.DeleteButton.onClick.Invoke();
        Check("delete: pressing it asks first (CANCEL / DELETE), nothing deleted",
              modal.Stage == LeaderboardSettingsPanel.DeleteStage.Confirm && modal.ConfirmButton != null && modal.CancelButton != null
              && sharedFake.DeleteCalls == 0 && sharedFake.Get(SharedTable.Main, sharedFake.Uid) != null);
        modal.CancelButton.onClick.Invoke();
        Check("delete: CANCEL goes back and deletes nothing", modal.Stage == LeaderboardSettingsPanel.DeleteStage.Idle && sharedFake.DeleteCalls == 0);
        modal.DeleteButton.onClick.Invoke();
        modal.ConfirmButton.onClick.Invoke();
        Check("delete: DELETE removes both documents, turns sharing off and says so",
              sharedFake.DeleteCalls == 1 && sharedFake.Get(SharedTable.Main, "uid-local") == null && sharedFake.Get(SharedTable.Power, "uid-local") == null
              && !SharedLeaderboardService.SharingOn && modal.DeleteText == LeaderboardSettingsPanel.DeletedText
              && modal.Stage == LeaderboardSettingsPanel.DeleteStage.Idle);
        LeaderboardSettingsPanel.Close();

        Setup();
        SeedBoards();
        sharedFake.AuthDeleteSucceeds = false;
        modal = LeaderboardSettingsPanel.Open(null, Phone, PhoneSafe);
        modal.DeleteButton.onClick.Invoke();
        modal.ConfirmButton.onClick.Invoke();
        Check("delete: if the account could not be removed it says it signed out", modal.DeleteText == LeaderboardSettingsPanel.DeletedSignedOutText);
        LeaderboardSettingsPanel.Close();

        Setup();
        SeedBoards();
        sharedFake.DeleteFails = true;
        modal = LeaderboardSettingsPanel.Open(null, Phone, PhoneSafe);
        modal.DeleteButton.onClick.Invoke();
        modal.ConfirmButton.onClick.Invoke();
        Check("delete: a failure says so and changes nothing",
              modal.DeleteText == LeaderboardSettingsPanel.DeleteFailedText && SharedLeaderboardService.SharingOn
              && sharedFake.Get(SharedTable.Main, sharedFake.Uid) != null);
        LeaderboardSettingsPanel.Close();

        Setup();
        SharedLeaderboardService.Instance = new SharedLeaderboardService(new NullSharedBoard(), () => 0f);
        modal = LeaderboardSettingsPanel.Open(null, Phone, PhoneSafe);
        modal.DeleteButton.onClick.Invoke();
        modal.ConfirmButton.onClick.Invoke();
        Check("delete: with no shared backend it says the board isn't available", modal.DeleteText == LeaderboardSettingsPanel.UnavailableText);
        LeaderboardSettingsPanel.Close();

        // Privacy link and back.
        Setup();
        var opened = new List<string>();
        ExternalLinks.Opener = u => opened.Add(u);
        ExternalLinks.ResetGuard();
        modal = LeaderboardSettingsPanel.Open(null, Phone, PhoneSafe);
        modal.PrivacyButton.onClick.Invoke();
        Check("privacy: the link opens the privacy page", opened.Count == 1 && opened[0] == ExternalLinks.PrivacyPolicy);
        Check("back: the modal is a BackNavigator layer", LeaderboardSettingsPanel.IsOpen && BackNavigator.IsRegistered(modal));
        BackNavigator.Back();
        Check("back: the back button closes it", !LeaderboardSettingsPanel.IsOpen);

        // Sizes: 100-unit buttons, type at least 16 units, a short screen scrolls.
        Setup();
        modal = LeaderboardSettingsPanel.Open(null, Phone, PhoneSafe);
        bool tall = true, type = true;
        // The shared BACK (BackButton, top-left since 2026-12-01) is not one of the modal's panel-unit controls: it is
        // sized by the screen (48 dp / 44 pt, BackButton.WidthDp x HeightDp), not in this canvas's units, so on a phone
        // drawn above UiScale's floor it is fewer than 100 units tall. BackButtonTest and the ScreenFit BACK check size it.
        foreach (var b in modal.GetComponentsInChildren<Button>())
            if (b.GetComponent<BackButton>() == null && ((RectTransform)b.transform).rect.height < 99.9f) tall = false;
        foreach (var x in modal.GetComponentsInChildren<Text>())
            if (x.GetComponentInParent<BackButton>() == null && (x.resizeTextForBestFit ? x.resizeTextMinSize < 16 : x.fontSize < 16)) type = false;
        Check("sizes: every button is a 100-unit target", tall);
        Check("sizes: all type is 16 units or more", type);
        Check("sizes: the phone shows the whole modal without scrolling", !modal.Scrolls);
        LeaderboardSettingsPanel.Close();
        // A small 480 x 640 phone at UiScale's floor gets fewer units, and the middle scrolls.
        using (ScreenInfo.Override(480, 640, new Rect(0f, 0f, 480f, 640f)))
        {
            modal = LeaderboardSettingsPanel.Open(null, new Vector2(480f, 640f), new Rect(0f, 0f, 480f, 640f));
            Check("sizes: a short screen scrolls the middle (panel " + modal.AppliedLayout.panelSize + ")", modal.Scrolls);
            LeaderboardSettingsPanel.Close();
        }
    }
}
