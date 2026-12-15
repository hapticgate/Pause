using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The leaderboard panel, part 2: tab / board selection, loading (native and shared) and the view states.
public partial class LeaderboardPanel
{
    // ---- behaviour ----

    void SelectFirstBoard()
    {
        if (TabBoards.Count == 0)
        {
            SelectedBoard = null;
            SelectedTab = null;
            Show(State.NoBoards);
            return;
        }
        SelectTab(TabBoards[0]);
    }

    // A tab: MAIN opens the column last sorted on (SCORE the first time), a Power-Ups key its own board.
    public void SelectTab(string key)
    {
        if (key == MainTab) SelectBoard(mainSort != null && IsMainColumn(mainSort) ? mainSort : mainColumns[0].id);
        else SelectBoard(key);
    }

    bool IsMainColumn(string boardId)
    {
        foreach (var b in mainColumns) if (b.id == boardId) return true;
        return false;
    }

    bool AnyDisabledHeader()
    {
        foreach (var h in Headers) if (!h.interactable) return true;
        return false;
    }

    // Loads one STORE board: a main-tab column (the header) or the Power-Ups board. Always that board's own ranks.
    public void SelectBoard(string boardId)
    {
        if (boardId != null && LeaderboardBoards.IsRetiredNative(boardId) && !ColumnEnabled(boardId)) return;   // a retired native column: no sort
        SelectedBoard = boardId;
        var board = LeaderboardBoards.Get(boardId);
        bool main = board == null || !board.poweredUpOnly;
        if (main) mainSort = boardId;
        SelectedTab = main ? MainTab : boardId;
        for (int i = 0; i < Tabs.Count; i++)
        {
            bool on = TabBoards[i] == SelectedTab;
            var shape = Tabs[i].GetComponent<CelShape>();
            shape.SetFill(on ? TagPalette.InfoDeep : AkiraPalette.Card);
            shape.hasShadow = on;
            shape.shadow = AkiraPalette.Ink;
            shape.shadowOffset = new Vector2(5f, -5f);
            var text = Tabs[i].GetComponentInChildren<Text>();
            text.color = on ? AkiraPalette.Bone : AkiraPalette.Muted;
        }
        // The active header is marked: red plate, ink shadow, bone type.
        for (int i = 0; i < Headers.Count; i++)
        {
            bool on = main && HeaderBoards[i] == boardId;
            Headers[i].gameObject.SetActive(main);
            var shape = Headers[i].GetComponent<CelShape>();
            shape.SetFill(on ? TagPalette.InfoDeep : AkiraPalette.Card);
            shape.hasShadow = on;
            shape.shadow = AkiraPalette.Ink;
            shape.shadowOffset = new Vector2(4f, -4f);
            Headers[i].GetComponentInChildren<Text>().color = !Headers[i].interactable ? AkiraPalette.WithAlpha(AkiraPalette.Muted, .4f)
                : on ? AkiraPalette.Bone : AkiraPalette.Muted;
        }
        if (descriptionText != null)
        {
            bool note = main && shared == null && AnyDisabledHeader();
            descriptionText.text = shared != null ? SharedDescription(board, null)
                                 : !main && board != null ? board.description.ToUpperInvariant() : note ? NativeSortNote : "";
            FitDescription();
        }
        Reload();
    }

    // The header's board is the active sort (main tab only); null otherwise.
    public string SortedBoard { get { return SelectedTab == MainTab ? SelectedBoard : null; } }

    public void Reload()
    {
        if (SelectedBoard == null) { Show(State.NoBoards); return; }
        if (shared != null) { ReloadShared(); return; }
        var platform = service.Platform;
        if (!platform.IsAvailable) { Show(State.Unavailable); return; }
        if (!service.SignedIn) { Show(State.SignedOut); return; }

        int token = ++request;
        string boardId = SelectedBoard;
        Show(State.Loading);
        service.LoadBoard(boardId, LeaderboardService.PanelRows, (top, me) =>
        {
            if (this == null || token != request) return;   // closed, or another tab since
            OnLoaded(boardId, top, me);
        });
    }

    // Shared mode: one load of (table, sort column) from the shared service, which owns the cache. RETRY bypasses it
    // (at most once a minute per board, the service's rule). Rows are shown in the order the service returns them.
    void ReloadShared()
    {
        int token = ++request;
        string boardId = SelectedBoard;
        bool force = forceReload;
        forceReload = false;
        Show(State.Loading);
        shared.LoadBoard(TableOf(boardId), ColumnOf(boardId), force, loaded =>
        {
            if (this == null || token != request) return;
            var page = loaded != null ? loaded.page : null;
            if (page == null || !page.Ok)
            {
                Show(State.Error);   // offline, denied, quota, signed out of the shared board: native board offered
                return;
            }
            AgeNote = loaded.fromCache && loaded.ageSeconds >= 60 ? AgeText(loaded.ageSeconds) : null;
            var board = LeaderboardBoards.Get(boardId);
            if (descriptionText != null) { descriptionText.text = SharedDescription(board, AgeNote); FitDescription(); }
            bool hasPlayer = page.hasPlayer;
            if (page.entries.Count == 0 && !hasPlayer) { Show(State.Empty); return; }
            Show(State.Populated, board, page, hasPlayer ? page.player : (LeaderboardEntry?)null);
        });
    }

    // The shared board's line under the tabs: the season it shows (always the live board season here; VIEW ALL has the
    // archive), then the cache age, else the Power-Ups board's description. "SEASON 3", "SEASON 3 · UPDATED 5 MIN AGO".
    public static string SharedDescription(LeaderboardBoard board, string ageNote)
    {
        string season = SeasonConfig.SeasonLabel(SeasonConfig.BoardSeason);
        string more = ageNote ?? (board != null && board.poweredUpOnly ? board.description.ToUpperInvariant() : "");
        return string.IsNullOrEmpty(more) ? season : season + LeaderboardBoards.WorldsSeparator + more;
    }

    public static string AgeText(long seconds)
    {
        long minutes = seconds / 60;
        return minutes < 60 ? "UPDATED " + System.Math.Max(1, minutes) + " MIN AGO" : "UPDATED " + (minutes / 60) + " H AGO";
    }

    // Shared mode, error state: this panel becomes the native Play Games / Game Center board.
    public void SwitchToNative()
    {
        if (shared == null) return;
        shared.Uploaded -= OnSharedUploaded;
        shared = null;
        AgeNote = null;
        Rebuild();
    }

    void OnLoaded(string boardId, LeaderboardPage top, LeaderboardPage me)
    {
        if (top == null || !top.Ok)
        {
            var status = top != null ? top.status : LeaderboardStatus.Error;
            Show(status == LeaderboardStatus.NotSignedIn ? State.SignedOut
               : status == LeaderboardStatus.Unavailable ? State.Unavailable : State.Error);
            return;
        }
        bool hasPlayer = me != null && me.Ok && me.hasPlayer;
        if (top.entries.Count == 0 && !hasPlayer) { Show(State.Empty); return; }
        Show(State.Populated, LeaderboardBoards.Get(boardId), top, hasPlayer ? me.player : (LeaderboardEntry?)null);
    }

    void SignIn()
    {
        Show(State.Loading);
        service.SignIn(ok =>
        {
            if (this == null) return;
            if (ok) Reload();
            else Show(State.SignedOut);
        });
    }

    void RetryShared()
    {
        forceReload = true;
        Reload();
    }

    // VIEW ALL: the full-screen shared board (LeaderboardFullView) on this tab and sort. It needs only the shared board,
    // not Play Games / Game Center. (The store's own screen, LeaderboardService.ShowNativeUI, is no longer opened from
    // here; the platform code is kept.)
    void ViewAll()
    {
        var board = FullViewBoard;
        if (board == null || SelectedBoard == null) return;
        LeaderboardFullView.Open(board, TableOf(SelectedBoard), ColumnOf(SelectedBoard), font, screenSize, safeArea, screenOverridden);
    }

    // The shared board VIEW ALL reads: this panel's (shared mode), else the shared service when it is usable (the native
    // panel on a device that also has the shared board). Null: no VIEW ALL.
    public SharedLeaderboardService FullViewBoard
    {
        get
        {
            if (shared != null) return shared;
            var s = SharedLeaderboardService.HasInstance ? SharedLeaderboardService.Instance : null;
            return s != null && s.BoardUsable ? s : null;
        }
    }

    // The list catches drags (and blocks taps under it) only while it scrolls.
    void SetScrolling(bool on)
    {
        list.GetComponent<ScrollRect>().enabled = on;
        list.GetComponent<Image>().raycastTarget = on;
    }

    // ---- states ----

    void Show(State state, LeaderboardBoard board = null, LeaderboardPage top = null, LeaderboardEntry? player = null)
    {
        CurrentState = state;
        Clear(body);
        Clear(rows);
        rows.sizeDelta = new Vector2(0f, 0f);
        rows.anchoredPosition = Vector2.zero;
        SetScrolling(false);
        ResetPaging();
        Clear(playerRow.transform);
        loadingCells.Clear();
        ActionButton = null;
        RowCount = 0;
        PlayerRowShown = false;
        PlayerRankText = null;
        UnrankedNote = null;
        MessageText = null;

        string platformName = service.Platform.PlatformName;
        NativeButton = null;
        AgeNote = state == State.Populated ? AgeNote : null;
        switch (state)
        {
            case State.SignedOut:
                Message("SIGN IN TO SEE RANKINGS", "Sign in with " + StoreName(platformName) + " to post your runs.");
                ActionButton = MakeButton(body, "SignIn", 0f, 330f, 420f, ButtonHeight, "SIGN IN", TagPalette.InfoDeep, SignIn, true);
                break;
            case State.Loading:
                Message(LoadingTitle, "");
                BuildLoadingBar();
                break;
            case State.Empty:
                Message(EmptyTitle, EmptySub);
                break;
            case State.Error:
                Message(ErrorTitle, ErrorSub);
                if (shared == null)
                {
                    ActionButton = MakeButton(body, "Retry", 0f, 330f, 420f, ButtonHeight, "RETRY", TagPalette.InfoDeep, Reload, true);
                    break;
                }
                // Shared board failed: RETRY, and the native board as the way out (never a dead end).
                if (service.Platform.IsAvailable)
                {
                    float half = (Inner - 16f) * .5f;
                    ActionButton = MakeButton(body, "Retry", -half * .5f - 8f, 330f, half, ButtonHeight, "RETRY", TagPalette.InfoDeep, RetryShared, true);
                    NativeButton = MakeButton(body, "ShowNative", half * .5f + 8f, 330f, half, ButtonHeight,
                                              "SHOW " + StoreName(platformName).ToUpperInvariant() + " BOARD", AkiraPalette.Cyan, SwitchToNative);
                }
                else ActionButton = MakeButton(body, "Retry", 0f, 330f, 420f, ButtonHeight, "RETRY", TagPalette.InfoDeep, RetryShared, true);
                break;
            case State.Unavailable:
                Message("RANKINGS UNAVAILABLE", "Leaderboards need Google Play Games or Game Center.");
                break;
            case State.NoBoards:
                Message("NO LEADERBOARDS YET", "Rankings open once the boards are set up.");
                break;
            case State.Populated:
                BuildRows(board, top, player);
                break;
        }

        // VIEW ALL needs only the shared board (offline, the full view shows the same message as here, with RETRY).
        bool viewAll = (state == State.Populated || state == State.Empty || state == State.Error) && FullViewBoard != null;
        ViewAllButton.gameObject.SetActive(viewAll);
    }

    // The state messages, shared with the full-screen board (LeaderboardFullView).
    public const string ErrorTitle = "CAN'T REACH THE RANKINGS";
    public const string ErrorSub = "You may be offline. Your best runs are kept and sent later.";
    public const string LoadingTitle = "LOADING RANKINGS";
    public const string EmptyTitle = "NO SCORES YET";
    public const string EmptySub = "Finish a run to set the first one.";

    static string StoreName(string platformName)
    {
        return platformName == "none" || string.IsNullOrEmpty(platformName) ? "your game account" : platformName;
    }

    // Shown under an own row that has a score but no public rank.
    public static string UnrankedMessage(string platformName)
    {
        return platformName == "Game Center"
            ? "Your score is saved, but Game Center has not ranked it yet. It will appear once it does."
            : "Your profile is private, so you won't appear on the public leaderboard. Make it public in the Play Games app to be ranked.";
    }

    void Message(string title, string sub)
    {
        MessageText = title;
        var t = Place(body, "MessageTitle", 0f, 130f, Inner, 60f);
        Label(t, title, 36, AkiraPalette.Bone, TextAnchor.MiddleCenter, 3f);
        if (!string.IsNullOrEmpty(sub))
        {
            var s = Place(body, "MessageSub", 0f, 200f, Inner - 40f, 90f);
            var text = Label(s, sub, 24, AkiraPalette.Muted, TextAnchor.UpperCenter, 2f);
            text.fontStyle = FontStyle.Bold;
            text.resizeTextForBestFit = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }

    // Hard segmented cells lit one after another on 2s (art-style section 3).
    void BuildLoadingBar()
    {
        const int cells = 8;
        const float w = 40f, gap = 10f;
        float total = cells * w + (cells - 1) * gap;
        for (int i = 0; i < cells; i++)
        {
            var rt = Place(body, "Cell" + i, -total * .5f + w * .5f + i * (w + gap), 230f, w, 34f);
            var cell = CelShape.Add(rt.gameObject, CelShape.Kind.Slab, AkiraPalette.Indigo0, 2.5f);
            cell.slant = 10f;
            loadingCells.Add(cell);
        }
        AnimateLoading(0f);
    }

    void AnimateLoading(float t)
    {
        int lit = Mathf.FloorToInt(t * 12f) % (loadingCells.Count + 3);   // 12 fps = 24 fps on 2s
        for (int i = 0; i < loadingCells.Count; i++)
            loadingCells[i].SetFill(i < lit ? TagPalette.Info : AkiraPalette.Indigo0);
    }

    void BuildRows(LeaderboardBoard board, LeaderboardPage top, LeaderboardEntry? player)
    {
        shipImages.Clear();
        shipIds.Clear();
        shipSkins.Clear();
        shipDrawing = -1;
        int n = Mathf.Min(top.entries.Count, LeaderboardService.PanelRows);
        if (shared != null && board != null && !board.poweredUpOnly) BuildPagedRows(board, top, player);
        else
        {
            for (int i = 0; i < n; i++)
            {
                var e = top.entries[i];
                bool mine = e.isLocalPlayer || (player.HasValue && e.rank == player.Value.rank && player.Value.rank > 0);
                var rt = Place(rows, "Row" + i, 0f, i * RowStep, Inner, RowHeight);
                Row(rt, e, board, mine, false);
            }
            RowCount = n;
            float content = n > 0 ? (n - 1) * RowStep + RowHeight : 0f;
            rows.sizeDelta = new Vector2(0f, content);
            SetScrolling(content > ListHeight + .5f);
        }

        // Own row, always: the player's rank even outside the top 10.
        PlayerRowShown = true;
        var prt = playerRow.GetComponent<RectTransform>();
        // The caption sits in the 30-unit gap between the list and the own row (4..30 above the row), clear of the list's
        // last (clipped) row on a short panel.
        var label = Place(prt, "YourRank", -Inner * .5f + 90f, -30f, 180f, 26f);
        Label(label, "YOUR RANK", 18, AkiraPalette.Muted, TextAnchor.MiddleLeft, 2f);
        var rowRect = Child(prt, "Row");
        Stretch(rowRect);
        if (player.HasValue)
        {
            var me = player.Value;
            me.isLocalPlayer = true;
            if (string.IsNullOrEmpty(me.playerName)) me.playerName = "YOU";
            Row(rowRect, me, board, true, true);
            PlayerRankText = me.rank > 0 ? "#" + me.rank : "#--";
            if (me.rank <= 0 && shared == null)
            {
                // The store kept the score but gave it no public rank: say why, under the row.
                UnrankedNote = UnrankedMessage(service.Platform.PlatformName);
                var note = Place(prt, "UnrankedNote", 0f, PlayerRowHeight + 4f, Inner, 46f);
                var text = Label(note, UnrankedNote, 18, AkiraPalette.Muted, TextAnchor.UpperLeft, 2f);
                text.fontStyle = FontStyle.Bold;
            }
        }
        else
        {
            var none = new LeaderboardEntry { rank = 0, playerName = "NO SCORE YET", isLocalPlayer = true };
            Row(rowRect, none, board, true, true);
            PlayerRankText = "#--";
        }
    }
}
