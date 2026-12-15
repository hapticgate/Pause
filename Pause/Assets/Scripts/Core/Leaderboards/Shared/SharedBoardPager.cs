using System;
using System.Collections.Generic;

// One shared board (a table and its sort column) read page by page for the full-screen leaderboard
// (LeaderboardFullView): the service's cached first page (SharedLeaderboardService.LoadBoard, PanelRows rows), then
// cursor pages of PageRows (25, the rules' list limit) after the last row held, up to MaxRows (100, the website's cap
// too). SDK-free: tested against FakeSharedBoard. Rows are kept in the order the server returned them, never re-sorted;
// a player already held (who moved up a page between two reads) is not added twice, and ranks follow the rows held.
public sealed class SharedBoardPager
{
    public const int MaxRows = SharedLeaderboardService.MaxRows;

    readonly SharedLeaderboardService service;
    readonly List<LeaderboardEntry> rows = new List<LeaderboardEntry>();
    readonly HashSet<string> ids = new HashSet<string>();
    int generation;

    public SharedBoardPager(SharedLeaderboardService service) { this.service = service; }

    public SharedTable Table { get; private set; }
    public SharedColumn Column { get; private set; }
    // The season viewed: SeasonConfig.BoardSeason (live) or SeasonConfig.ArchiveSeason (the frozen archive).
    public int Season { get; private set; }
    public IList<LeaderboardEntry> Rows { get { return rows; } }
    public int Count { get { return rows.Count; } }
    // The first page came back (from the server or the cache).
    public bool Loaded { get; private set; }
    // The first page failed with no cache to fall back on (offline, signed out of the shared board ...).
    public bool Failed { get; private set; }
    public LeaderboardStatus FailStatus { get; private set; }
    public bool FromCache { get; private set; }
    public long AgeSeconds { get; private set; }
    public bool LoadingFirst { get; private set; }
    public bool LoadingMore { get; private set; }
    // The last cursor page failed; a later RequestMore tries again.
    public bool MoreFailed { get; private set; }
    // A further page may exist: the last page was full and the cap is not reached.
    public bool MoreAvailable { get; private set; }
    public bool AtCap { get { return rows.Count >= MaxRows; } }

    // The player's own row as the first page knew it (rank 0 = off the page, no number known).
    public bool HasPlayer { get; private set; }
    public LeaderboardEntry Player { get; private set; }

    // Where the player's row sits in the rows held, or -1.
    public int PlayerIndex
    {
        get
        {
            for (int i = 0; i < rows.Count; i++) if (rows[i].isLocalPlayer) return i;
            return -1;
        }
    }

    // The player's rank as far as this view knows it: their row among the rows held, else the first page's own row
    // (0 = not known).
    public int PlayerRank
    {
        get
        {
            int i = PlayerIndex;
            if (i >= 0) return rows[i].rank;
            return HasPlayer ? Math.Max(0, Player.rank) : 0;
        }
    }

    // Starts (or restarts) the board: forgets what was held and loads the first page. `force` is the RETRY button
    // (the service still limits a forced refresh to once a minute). `done` gets whether rows (or an empty board) came.
    public void Start(SharedTable table, SharedColumn column, bool force, Action<bool> done = null)
    {
        Start(table, column, SeasonConfig.BoardSeason, force, done);
    }

    public void Start(SharedTable table, SharedColumn column, int season, bool force, Action<bool> done = null)
    {
        int gen = ++generation;
        Table = table;
        Column = column;
        Season = season;
        rows.Clear();
        ids.Clear();
        Loaded = Failed = FromCache = LoadingMore = MoreFailed = MoreAvailable = HasPlayer = false;
        FailStatus = LeaderboardStatus.Ok;
        AgeSeconds = 0;
        Player = default(LeaderboardEntry);
        LoadingFirst = true;
        service.LoadBoard(table, column, season, force, loaded =>
        {
            if (gen != generation) return;   // another board was started since
            LoadingFirst = false;
            var page = loaded != null ? loaded.page : null;
            if (page == null || !page.Ok)
            {
                Failed = true;
                FailStatus = page != null ? page.status : LeaderboardStatus.Error;
                if (done != null) done(false);
                return;
            }
            Loaded = true;
            FromCache = loaded.fromCache;
            AgeSeconds = loaded.ageSeconds;
            HasPlayer = page.hasPlayer;
            if (page.hasPlayer) Player = page.player;
            foreach (var e in page.entries) Add(e);
            MoreAvailable = page.entries.Count >= SharedLeaderboardService.PanelRows && !AtCap;
            if (done != null) done(true);
        });
    }

    // Asks for the next page after the last row held. False (nothing asked) while a page is out, when there is no more,
    // or before the first page. `done` gets whether the page came.
    public bool RequestMore(Action<bool> done = null)
    {
        if (!Loaded || LoadingFirst || LoadingMore || !MoreAvailable || rows.Count == 0) return false;
        int gen = generation;
        int asked = Math.Min(SharedLeaderboardService.PageRows, MaxRows - rows.Count);
        LoadingMore = true;
        MoreFailed = false;
        service.LoadMore(Table, Column, Season, SharedCursor.From(rows[rows.Count - 1]), rows.Count + 1, loaded =>
        {
            if (gen != generation) return;
            LoadingMore = false;
            var page = loaded != null ? loaded.page : null;
            if (page == null || !page.Ok)
            {
                MoreFailed = true;
                if (done != null) done(false);
                return;
            }
            foreach (var e in page.entries) Add(e);
            MoreAvailable = page.entries.Count >= asked && !AtCap;
            if (done != null) done(true);
        });
        return true;
    }

    void Add(LeaderboardEntry e)
    {
        if (AtCap) return;
        if (!ids.Add(e.playerId ?? "#" + rows.Count)) return;
        e.rank = rows.Count + 1;   // ranks follow the rows held, so a skipped duplicate leaves no gap
        rows.Add(e);
    }
}
