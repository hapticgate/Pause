using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The full-screen leaderboard: the leaderboard panel's VIEW ALL (LeaderboardPanel.ViewAll). It reads the shared
// (Firebase) board only, through SharedBoardPager: the cached first page, then 25 rows per cursor page as the player
// scrolls, up to 100 rows (the website's cap). It does not need Play Games / Game Center.
//
// Every row breaks its numbers out under their own labels (LeaderboardFullRow), a dash for what the row does not know:
//
//   #12  [ship in its skin] (S1)  [robot / apple] NAME                         SEEN 3D
//   SCORE        DUST         WORLDS        ROUNDS
//   12,345       1,234        12            87
//   HEARTS       PAUSES       LEVEL
//   4 / 2        3            14
//   POWER-UPS (the Power-Ups table only: a third line, the boosters spelled out in the full row width)
//   DUST x2 + CLEAR
//
// ONLY THE ROWS ON SCREEN ARE BUILT: every fetched row's data is kept (Pager.Rows), but the list holds just enough row views
// for the viewport plus Overscan rows above and below (a page of 25 used to build 25 full rows of 15+ outlined texts each,
// 100 rows 1,500+ texts), and rebinds them to the rows that scroll into view.
//
// The sorted column's number is lit cyan. The player's own row is the teal highlight wherever it is in the list, and is
// pinned at the bottom with its rank (the rank of the row in the pages held, else the rank the first page knew, else
// "#--"). MAIN / POWER-UPS tabs and the SCORE / DUST / WORLDS sorts switch the board in place. The S3 | S2 switch at the
// end of the tab row picks the season (docs/season-3-board.md): S3, the live board (every player's latest row, an older one
// badged S2 until they play Season 3), is the default every time the view opens; S2 is the frozen Season 2 archive, the final
// standings (its Season 1 rows keep their S1 badge). The status line names the season. BACK (the shared
// BackButton) and the Android back key close it (a BackNavigator layer above the panel's); the panel stays open below.
// States: loading, empty and error use the panel's own messages (LeaderboardPanel.ErrorTitle ...), error with RETRY.
//
// Look: the panel's (docs/art-style.md): cel plates (CelShape) with ink, Orbitron with an ink stroke, the panel's
// building blocks (LeaderboardPanel.Place / LabelWith / ButtonWith / FitName / SeasonPlate, PlatformMark). Laid out on
// its own overlay canvas at the panel's scale rule (UiScale floor, 100-unit touch targets), inside the safe area and
// below BACK's band.
public sealed class LeaderboardFullView : MonoBehaviour
{
    public enum State { Loading, Empty, Error, Populated }

    // ---- layout, in canvas units ----
    public const float DesignWidth = LeaderboardPanel.DesignWidth, DesignHeight = LeaderboardPanel.DesignHeight;
    public const float MaxContentWidth = 960f, SideMargin = 16f;
    public const float TabHeight = 80f, TabGap = 14f, SortHeight = 56f, StatusHeight = 30f;
    // A row is two lines of numbers, or three on the Power-Ups table (HEARTS / PAUSES / LEVEL, then the boosters on a line of their own:
    // the longest, DUST x2 + CLEAR + HOMING, needs more than one cell). The slots are sized on Build, so a table change rebuilds the view.
    public const float RowHeightMain = 178f, RowGap = 10f;
    public float RowHeight { get { return Table == SharedTable.Power ? RowHeightMain + LineStep : RowHeightMain; } }
    public float RowStep { get { return RowHeight + RowGap; } }
    const float TopBand = 60f, LineTop = 64f, LineStep = 54f, LabelHeight = 20f, ValueHeight = 30f;
    const float RankLeft = 14f, RankWidth = 96f, ShipLeft = 112f, ShipWidth = 56f, NameLeft = 178f, UpdatedWidth = 150f, Inset = 14f;
    const int LabelSize = 16, ValueSize = 26, ValueMin = 16, RankSize = 30;
    public const float MinTapUnits = LeaderboardPanel.MinTapUnits;
    public const string Footer_Loading = "LOADING MORE", Footer_Failed = "COULDN'T LOAD MORE";
    public static string FooterCap { get { return "TOP " + SharedBoardPager.MaxRows; } }

    public static LeaderboardFullView Current { get; private set; }
    public static bool IsOpen { get { return Current != null; } }

    public State CurrentState { get; private set; }
    public SharedBoardPager Pager { get; private set; }
    public SharedTable Table { get; private set; }
    public SharedColumn Column { get; private set; }
    public readonly List<Button> Tabs = new List<Button>();       // MAIN, POWER-UPS
    public readonly List<Button> Sorts = new List<Button>();      // SCORE, DUST, WORLDS (main only)
    public readonly List<Button> SeasonButtons = new List<Button>();   // S3, S2 (SeasonConfig.BoardSeasons)
    // The season shown: SeasonConfig.BoardSeason (the default) or SeasonConfig.ArchiveSeason.
    public int Season { get; private set; }
    public const float SeasonButtonWidth = 96f, SeasonGap = 8f;
    public const string ArchiveNote = "FINAL STANDINGS";
    public Button RetryButton { get; private set; }
    public BackButton BackControl { get; private set; }
    public string MessageText { get; private set; }
    public string StatusText { get { return status != null ? status.text : null; } }
    public string FooterText { get { return footer != null ? footer.text : null; } }
    // Rows in the list (all fetched rows, whether a view is bound to them right now or not).
    public int RowCount { get { return listedRows; } }
    // Row views alive in the list: the viewport's rows plus the overscan, never one per fetched row.
    public int RowViewCount { get { return pool.Count; } }
    public const int Overscan = 2;
    public int RowViewBudget { get { return list != null ? Mathf.CeilToInt(list.rect.height / RowStep) + 1 + 2 * Overscan : 0; } }
    public string PlayerRankText { get; private set; }
    public RectTransform Root { get { return root; } }
    public float Scale { get; private set; }
    public Vector2 Units { get; private set; }

    SharedLeaderboardService service;
    Font font;
    Canvas canvas;
    CanvasScaler scaler;
    RectTransform safeRoot, root, list, rows, body, playerRow;
    Text status, footer;
    readonly List<RowView> pool = new List<RowView>();
    int listedRows;
    bool screenOverridden;
    Vector2 screenSize;
    Rect safeArea;
    float width, top, listTop, listBottom;
    SharedColumn mainSort = SharedColumn.Score;
    bool forceNext;

    // ---- open / close ----

    public static LeaderboardFullView Open(SharedLeaderboardService service, SharedTable table, SharedColumn column, Font font = null)
    {
        return Open(service, table, column, font, new Vector2(ScreenInfo.Width, ScreenInfo.Height), ScreenInfo.SafeArea, false);
    }

    // Tests pass an explicit screen and safe area.
    public static LeaderboardFullView Open(SharedLeaderboardService service, SharedTable table, SharedColumn column, Font font,
                                           Vector2 screen, Rect safe, bool overrideScreen = true)
    {
        Close();
        if (service == null) return null;
        var go = new GameObject("~LeaderboardFullView", typeof(RectTransform));
        var view = go.AddComponent<LeaderboardFullView>();
        view.service = service;
        view.Pager = new SharedBoardPager(service);
        view.font = font != null ? font : DockArt.FindSceneFont();
        view.screenOverridden = overrideScreen;
        view.screenSize = screen;
        view.safeArea = safe;
        view.Table = table;
        view.Season = SeasonConfig.BoardSeason;
        view.Column = table == SharedTable.Power ? SharedColumn.Score : column;
        if (table == SharedTable.Main) view.mainSort = column;
        view.Build();
        Current = view;
        BackNavigator.Register(view, view.OnBackPressed);   // newest layer: back closes this before the panel
        service.Uploaded += view.OnUploaded;
        view.Load();
        return view;
    }

    public static void Close()
    {
        if (Current == null) return;
        var go = Current.gameObject;
        BackNavigator.Unregister(Current);
        Current = null;
        if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
    }

    public static bool CloseIfOpen()
    {
        if (!IsOpen) return false;
        Close();
        return true;
    }

    bool OnBackPressed()
    {
        if (Current != this) return false;
        Close();
        return true;
    }

    // An upload changes only the live season (the archive is frozen).
    void OnUploaded(SharedTable table) { if (table == Table && !SeasonConfig.IsArchive(Season)) Load(); }

    void OnDestroy()
    {
        if (service != null) service.Uploaded -= OnUploaded;
        BackNavigator.Unregister(this);
        if (Current == this) Current = null;
    }

    void Update()
    {
        if (!screenOverridden && (ScreenInfo.Width != screenSize.x || ScreenInfo.Height != screenSize.y || ScreenInfo.SafeArea != safeArea))
        {
            screenSize = new Vector2(ScreenInfo.Width, ScreenInfo.Height);
            safeArea = ScreenInfo.SafeArea;
            Rebuild();
        }
    }

    // ---- layout ----

    // The panel's scale rule for the whole safe area: the design panel's fit, never under UiScale's floor. The view then
    // takes every unit of the safe area (a wide screen gets a wider list, up to MaxContentWidth).
    public static float ScaleFor(Rect safe)
    {
        float fit = Mathf.Min(safe.width / DesignWidth, safe.height / DesignHeight);
        return UiScale.Apply(Mathf.Max(fit, .0001f), MinTapUnits, 0f);
    }

    void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 520;   // above the leaderboard panel (500)
        scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        gameObject.AddComponent<GraphicRaycaster>();

        var dim = LeaderboardPanel.Child(transform, "Dim");
        LeaderboardPanel.Stretch(dim);
        dim.gameObject.AddComponent<Image>().color = AkiraPalette.Night0;   // full screen: nothing behind shows through

        safeRoot = LeaderboardPanel.Child(transform, "SafeArea");
        root = LeaderboardPanel.Child(safeRoot, "Content");
        BuildContent();
        BackControl = BackButton.Create(transform, font != null ? font : AtlasLogUi.FindFont());
    }

    void Rebuild()
    {
        Tabs.Clear();
        Sorts.Clear();
        SeasonButtons.Clear();
        pool.Clear();
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var child = root.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
        }
        BuildContent();
        Render();
    }

    float builtRowHeight;

    void BuildContent()
    {
        builtRowHeight = RowHeight;
        Rect safe = safeArea.width > 0f && safeArea.height > 0f ? safeArea : new Rect(0f, 0f, screenSize.x, screenSize.y);
        Vector2 screen = new Vector2(Mathf.Max(1f, screenSize.x), Mathf.Max(1f, screenSize.y));
        Scale = ScaleFor(safe);
        scaler.scaleFactor = Scale;
        safeRoot.anchorMin = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
        safeRoot.anchorMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
        safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
        LeaderboardPanel.Stretch(root);
        root.offsetMin = root.offsetMax = Vector2.zero;

        Units = new Vector2(safe.width / Scale, safe.height / Scale);
        width = Mathf.Min(MaxContentWidth, Units.x - 2f * SideMargin);
        // Content starts below BACK's band (BackButton sits in the safe area's top-left corner on every page).
        top = Mathf.Max(0f, (safe.yMax - BackButton.BelowBandPixels(safe).yMax) / Scale) + 4f;
        float h = Units.y;

        // The title, in BACK's band, right of the button.
        float backRight = (BackButton.InsetDp + BackButton.WidthDp + BackButton.GapDp) * BackButton.UnitPx / Scale;
        float titleW = Mathf.Max(0f, Units.x * .5f - backRight - SideMargin) * 2f;
        if (titleW > 160f && top > 30f)
        {
            var title = LeaderboardPanel.Place(root, "Title", 0f, Mathf.Max(0f, top * .5f - 24f), titleW, 44f);
            LeaderboardPanel.LabelWith(font, title, "LEADERBOARD", 34, AkiraPalette.Bone, TextAnchor.MiddleCenter, 3f, 20);
        }

        BuildTabs();
        BuildSorts();
        var st = LeaderboardPanel.Place(root, "Status", 0f, top + TabHeight + 14f + SortHeight + 10f, width, StatusHeight);
        status = LeaderboardPanel.LabelWith(font, st, "", 20, AkiraPalette.Muted, TextAnchor.MiddleLeft, 2f, ValueMin);

        listTop = top + TabHeight + 14f + SortHeight + 10f + StatusHeight + 8f;
        listBottom = h - (26f + RowHeight + 12f);
        float listH = Mathf.Max(RowHeight, listBottom - listTop);
        body = LeaderboardPanel.Place(root, "Body", 0f, listTop, width, listH);
        list = LeaderboardPanel.Place(root, "List", 0f, listTop, width, listH);
        list.gameObject.AddComponent<RectMask2D>();
        var scroll = list.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        list.gameObject.AddComponent<Image>().color = Color.clear;   // drags anywhere on the list scroll it
        rows = LeaderboardPanel.Child(list, "Rows");
        rows.anchorMin = new Vector2(0f, 1f);
        rows.anchorMax = new Vector2(1f, 1f);
        rows.pivot = new Vector2(.5f, 1f);
        rows.offsetMin = rows.offsetMax = Vector2.zero;
        scroll.content = rows;
        scroll.viewport = list;
        scroll.onValueChanged.AddListener(OnScrolled);

        var cap = LeaderboardPanel.Place(root, "YourRank", -width * .5f + 90f, listTop + listH + 2f, 180f, 24f);
        LeaderboardPanel.LabelWith(font, cap, "YOUR RANK", 18, AkiraPalette.Muted, TextAnchor.MiddleLeft, 2f);
        playerRow = LeaderboardPanel.Place(root, "PlayerRow", 0f, listTop + listH + 28f, width, RowHeight);
    }

    // The width the S3 | S2 switch takes at the end of the tab row (and the gap before it).
    static float SeasonBlockWidth { get { return SeasonConfig.BoardSeasons.Length * (SeasonButtonWidth + SeasonGap) - SeasonGap + TabGap; } }

    void BuildTabs()
    {
        string[] captions = { "MAIN", "POWER-UPS" };
        float tabsWidth = width - SeasonBlockWidth;
        float w = (tabsWidth - TabGap) * .5f;
        for (int i = 0; i < 2; i++)
        {
            var table = i == 0 ? SharedTable.Main : SharedTable.Power;
            float x = -width * .5f + w * .5f + i * (w + TabGap);
            var rt = LeaderboardPanel.Place(root, "Tab_" + captions[i], x, top, w, TabHeight);
            var shape = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, AkiraPalette.Card, 3.5f).Cuts(true, false, true, false);
            shape.cut = 14f;
            shape.raycastTarget = true;
            shape.raycastPadding = new Vector4(0f, -LeaderboardPanel.TabTouchMargin, 0f, -LeaderboardPanel.TabTouchMargin);
            var label = LeaderboardPanel.Child(rt, "Label");
            LeaderboardPanel.Stretch(label, 10f);
            LeaderboardPanel.LabelWith(font, label, captions[i], 26, AkiraPalette.Muted, TextAnchor.MiddleCenter, 2.5f, LeaderboardPanel.TabMinSize);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = shape;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => SelectTable(table));
            Tabs.Add(button);
        }
        BuildSeasonSwitch(-width * .5f + tabsWidth + TabGap);
    }

    // S3 | S2: one chamfered plate per season, like the tabs (the same 80 + 2 x 10 touch target), the selected one lit.
    void BuildSeasonSwitch(float left)
    {
        var seasons = SeasonConfig.BoardSeasons;
        for (int i = 0; i < seasons.Length; i++)
        {
            int season = seasons[i];
            string caption = SeasonConfig.SeasonTag(season);
            float x = left + SeasonButtonWidth * .5f + i * (SeasonButtonWidth + SeasonGap);
            var rt = LeaderboardPanel.Place(root, "Season_" + caption, x, top, SeasonButtonWidth, TabHeight);
            var shape = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, AkiraPalette.Card, 3.5f).Cuts(true, false, true, false);
            shape.cut = 14f;
            shape.raycastTarget = true;
            shape.raycastPadding = new Vector4(-SeasonGap * .5f, -LeaderboardPanel.TabTouchMargin, -SeasonGap * .5f, -LeaderboardPanel.TabTouchMargin);
            var label = LeaderboardPanel.Child(rt, "Label");
            LeaderboardPanel.Stretch(label, 6f);
            LeaderboardPanel.LabelWith(font, label, caption, 26, AkiraPalette.Muted, TextAnchor.MiddleCenter, 2.5f, LeaderboardPanel.TabMinSize);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = shape;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => SelectSeason(season));
            SeasonButtons.Add(button);
        }
    }

    void BuildSorts()
    {
        string[] captions = { "SCORE", "DUST", "WORLDS" };
        float w = (width - 2f * TabGap) / 3f;
        float y = top + TabHeight + 14f;
        for (int i = 0; i < 3; i++)
        {
            var column = (SharedColumn)i;
            float x = -width * .5f + w * .5f + i * (w + TabGap);
            var rt = LeaderboardPanel.Place(root, "Sort_" + captions[i], x, y, w, SortHeight);
            var shape = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, AkiraPalette.Card, 3f).Cuts(true, false, true, false);
            shape.cut = 10f;
            shape.raycastTarget = true;
            float pad = (MinTapUnits - SortHeight) * .5f;
            shape.raycastPadding = new Vector4(0f, -pad, 0f, -pad);   // 100 units tall to the finger
            var label = LeaderboardPanel.Child(rt, "Label");
            LeaderboardPanel.Stretch(label, 6f);
            LeaderboardPanel.LabelWith(font, label, captions[i], 22, AkiraPalette.Muted, TextAnchor.MiddleCenter, 2f, LeaderboardPanel.TabMinSize);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = shape;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => SelectColumn(column));
            Sorts.Add(button);
        }
    }

    // ---- switching ----

    public void SelectTable(SharedTable table)
    {
        Table = table;
        Column = table == SharedTable.Power ? SharedColumn.Score : mainSort;
        if (!Mathf.Approximately(builtRowHeight, RowHeight)) Rebuild();   // the row slots change height with the table
        Load();
    }

    // A sort on the MAIN table (the Power-Ups table ranks by score only).
    public void SelectColumn(SharedColumn column)
    {
        if (Table != SharedTable.Main) return;
        mainSort = column;
        Column = column;
        Load();
    }

    // S3 (live) or S2 (the archive); the table and sort stay.
    public void SelectSeason(int season)
    {
        if (System.Array.IndexOf(SeasonConfig.BoardSeasons, season) < 0 || season == Season) return;
        Season = season;
        Load();
    }

    public void Retry()
    {
        forceNext = true;
        Load();
    }

    void MarkControls()
    {
        for (int i = 0; i < Tabs.Count; i++) Mark(Tabs[i], (i == 1) == (Table == SharedTable.Power), 5f);
        for (int i = 0; i < Sorts.Count; i++)
        {
            Sorts[i].gameObject.SetActive(Table == SharedTable.Main);
            Mark(Sorts[i], (int)Column == i, 4f);
        }
        for (int i = 0; i < SeasonButtons.Count; i++) Mark(SeasonButtons[i], SeasonConfig.BoardSeasons[i] == Season, 5f);
    }

    // The status line's season part: "SEASON 3", "SEASON 3 · BOOSTED RUNS, RANKED BY SCORE", "SEASON 2 · FINAL STANDINGS".
    public static string SeasonStatus(int season, SharedTable table)
    {
        string s = SeasonConfig.SeasonLabel(season);
        if (SeasonConfig.IsArchive(season)) s += LeaderboardBoards.WorldsSeparator + ArchiveNote;
        if (table == SharedTable.Power) s += LeaderboardBoards.WorldsSeparator + "BOOSTED RUNS, RANKED BY SCORE";
        return s;
    }

    static void Mark(Button b, bool on, float shadow)
    {
        var shape = b.GetComponent<CelShape>();
        shape.SetFill(on ? TagPalette.InfoDeep : AkiraPalette.Card);
        shape.hasShadow = on;
        shape.shadow = AkiraPalette.Ink;
        shape.shadowOffset = new Vector2(shadow, -shadow);
        b.GetComponentInChildren<Text>().color = on ? AkiraPalette.Bone : AkiraPalette.Muted;
    }

    // ---- loading ----

    void Load()
    {
        bool force = forceNext;
        forceNext = false;
        CurrentState = State.Loading;
        Render();
        var pager = Pager;
        pager.Start(Table, Column, Season, force, ok =>
        {
            if (this == null || pager != Pager) return;
            CurrentState = !ok ? State.Error : pager.Count == 0 && !pager.HasPlayer ? State.Empty : State.Populated;
            Render();
            MoreIfShort();
        });
    }

    void OnScrolled(Vector2 unused)
    {
        if (CurrentState != State.Populated) return;
        BindVisible();
        float y = rows.anchoredPosition.y;
        float view = list.rect.height;
        if (y > 1f && y + view >= rows.sizeDelta.y - 2f * RowStep) RequestMore();
    }

    // Tests and tools: scroll to a content offset as a drag would.
    public void ScrollTo(float y)
    {
        rows.anchoredPosition = new Vector2(0f, Mathf.Max(0f, y));
        OnScrolled(Vector2.zero);
    }

    // Tests and tools: scrolls so row `row` is at the top of the list (or as far as the list goes).
    public void ScrollToRow(int row)
    {
        float most = Mathf.Max(0f, rows.sizeDelta.y - list.rect.height);
        ScrollTo(Mathf.Min(most, Mathf.Max(0, row) * RowStep));
    }

    public float ContentHeight { get { return rows != null ? rows.sizeDelta.y : 0f; } }

    public void RequestMore()
    {
        int before = Pager.Count;
        bool asked = Pager.RequestMore(ok =>
        {
            if (this == null) return;
            AppendRows(before);
            MoreIfShort();
        });
        if (asked) UpdateFooter();
    }

    // A tall screen whose loaded rows do not fill the list: there is nothing to scroll, so the next page comes on its own.
    void MoreIfShort()
    {
        if (CurrentState == State.Populated && Pager.MoreAvailable && !Pager.MoreFailed && rows.sizeDelta.y <= list.rect.height) RequestMore();
    }

    // ---- drawing ----

    void Render()
    {
        MarkControls();
        Clear(body);
        Clear(rows);
        Clear(playerRow);
        pool.Clear();
        listedRows = 0;
        footer = null;
        RetryButton = null;
        MessageText = null;
        PlayerRankText = null;
        rows.anchoredPosition = Vector2.zero;
        rows.sizeDelta = Vector2.zero;
        status.text = SeasonStatus(Season, Table);
        switch (CurrentState)
        {
            case State.Loading: Message(LeaderboardPanel.LoadingTitle, ""); break;
            case State.Empty: Message(LeaderboardPanel.EmptyTitle, LeaderboardPanel.EmptySub); break;
            case State.Error:
                Message(LeaderboardPanel.ErrorTitle, LeaderboardPanel.ErrorSub);
                RetryButton = LeaderboardPanel.ButtonWith(font, body, "Retry", 0f, 330f, 420f, 100f, "RETRY", TagPalette.InfoDeep, Retry, true);
                break;
            case State.Populated:
                if (Pager.FromCache && Pager.AgeSeconds >= 60)
                    status.text = SeasonConfig.SeasonLabel(Season) + LeaderboardBoards.WorldsSeparator + LeaderboardPanel.AgeText(Pager.AgeSeconds);
                AppendRows(0);
                break;
        }
        list.GetComponent<ScrollRect>().enabled = CurrentState == State.Populated;
        if (CurrentState == State.Empty) BuildPlayerRow();   // Populated: AppendRows built it
    }

    void Message(string title, string sub)
    {
        MessageText = title;
        var t = LeaderboardPanel.Place(body, "MessageTitle", 0f, 130f, width, 60f);
        LeaderboardPanel.LabelWith(font, t, title, 36, AkiraPalette.Bone, TextAnchor.MiddleCenter, 3f);
        if (string.IsNullOrEmpty(sub)) return;
        var s = LeaderboardPanel.Place(body, "MessageSub", 0f, 200f, width - 40f, 90f);
        var text = LeaderboardPanel.LabelWith(font, s, sub, 24, AkiraPalette.Muted, TextAnchor.UpperCenter, 2f);
        text.fontStyle = FontStyle.Bold;
    }

    // A new page arrived (or the first): the content height and the footer cover every fetched row; the views on screen
    // are bound (BindVisible). `from` is kept for the callers' sake: the earlier rows' data stays as it was.
    void AppendRows(int from)
    {
        if (footer != null) { Discard(footer.gameObject); footer = null; }
        listedRows = Pager.Count;
        float content = Pager.Count > 0 ? (Pager.Count - 1) * RowStep + RowHeight : 0f;
        string note = FooterNote();
        if (note != null)
        {
            var f = LeaderboardPanel.Place(rows, "Footer", 0f, Pager.Count * RowStep, width, 52f);
            footer = LeaderboardPanel.LabelWith(font, f, note, 20, AkiraPalette.Muted, TextAnchor.MiddleCenter, 2f);
            content = Pager.Count * RowStep + 52f;
        }
        rows.sizeDelta = new Vector2(0f, content);
        BindVisible();
        BuildPlayerRow();
    }

    // The rows in view (and Overscan either side) get a view each: views are made only up to RowViewBudget, then the ones
    // that scrolled out are rebound to the rows that scrolled in (view k always shows a row with index k mod the pool's size).
    void BindVisible()
    {
        int count = listedRows;
        int want = Mathf.Min(count, RowViewBudget);
        while (pool.Count < want)
        {
            var rt = LeaderboardPanel.Place(rows, "Row", 0f, 0f, width, RowHeight);
            pool.Add(MakeRow(rt, false));
        }
        int n = pool.Count;
        if (n == 0) return;
        int first = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0f, rows.anchoredPosition.y) / RowStep) - Overscan, 0, Mathf.Max(0, count - n));
        for (int i = first; i < first + n && i < count; i++)
        {
            var v = pool[i % n];
            if (v.index == i) continue;
            v.index = i;
            v.rt.anchoredPosition = new Vector2(0f, -i * RowStep - RowHeight * .5f);   // (LeaderboardPanel.Place's top)
            Bind(v, LeaderboardFullRow.From(Pager.Rows[i], Table, Season));
        }
    }

    void UpdateFooter()
    {
        string note = FooterNote();
        if (footer != null && note != null) footer.text = note;
    }

    // What the line under the last row says: the next page is on its way, it failed (a later scroll retries), or the cap.
    string FooterNote()
    {
        if (Pager.LoadingMore || Pager.MoreAvailable && !Pager.MoreFailed) return Footer_Loading;
        if (Pager.MoreFailed) return Footer_Failed;
        if (Pager.AtCap) return FooterCap;
        return null;
    }

    void BuildPlayerRow()
    {
        if (CurrentState != State.Populated && CurrentState != State.Empty) return;
        Clear(playerRow);
        int index = Pager.PlayerIndex;
        LeaderboardEntry me;
        if (index >= 0) me = Pager.Rows[index];
        else if (Pager.HasPlayer) { me = Pager.Player; me.rank = Pager.PlayerRank; }
        else me = new LeaderboardEntry { playerName = "NO SCORE YET", rank = 0, endHearts = -1 };
        me.isLocalPlayer = true;
        var model = LeaderboardFullRow.From(me, Table, Season);
        PlayerRankText = model.rank;
        var slot = LeaderboardPanel.Child(playerRow, "Row");
        LeaderboardPanel.Stretch(slot);
        slot.offsetMin = slot.offsetMax = Vector2.zero;
        Bind(MakeRow(slot, true), model);
    }

    // ---- one row view: built once with every part a row can have, then bound to any row (Bind) ----

    sealed class RowView
    {
        public RectTransform rt, season, platform, name;
        public CelShape shape;
        public Text rank, shipDash, seasonLabel, nameText, updated;
        public Image ship, mark;
        public readonly List<Text> captions = new List<Text>(), values = new List<Text>();
        public readonly List<bool> sorted = new List<bool>();
        public int index = -1;
        public bool own;
    }

    // The identity line (rank, ship in its skin, season badge, platform mark, name, age), then the labelled numbers in two
    // lines of four cells. `own` is the pinned copy (ink shadow, like the panel's own row). The colours and words are Bind's.
    RowView MakeRow(RectTransform rt, bool own)
    {
        var v = new RowView { rt = rt, own = own };
        v.shape = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, AkiraPalette.Card, own ? 4f : 3f).Cuts(false, true, false, true);
        v.shape.cut = 12f;
        if (own) v.shape.Shadow(AkiraPalette.Ink, new Vector2(6f, -6f));

        var rank = Box(rt, "Rank", RankLeft, 0f, RankWidth, TopBand);
        v.rank = LeaderboardPanel.LabelWith(font, rank, "", RankSize, AkiraPalette.Amber, TextAnchor.MiddleLeft, 2.5f, ValueMin);

        // the ship in its skin, or a dash when the row does not know it
        var ship = Box(rt, "Ship", ShipLeft, 4f, ShipWidth, TopBand - 8f);
        v.ship = ship.gameObject.AddComponent<Image>();
        v.ship.preserveAspect = true;
        v.ship.raycastTarget = false;
        var dash = LeaderboardPanel.Child(ship, "Dash");
        LeaderboardPanel.Stretch(dash);
        dash.offsetMin = dash.offsetMax = Vector2.zero;
        v.shipDash = LeaderboardPanel.LabelWith(font, dash, LeaderboardFullRow.Dash, 22, AkiraPalette.Muted, TextAnchor.MiddleCenter, 2f, ValueMin);

        v.season = Box(rt, "Season", ShipLeft + ShipWidth - LeaderboardPanel.SeasonBadgeWidth + 8f, TopBand - LeaderboardPanel.SeasonBadgeHeight,
                       LeaderboardPanel.SeasonBadgeWidth, LeaderboardPanel.SeasonBadgeHeight);
        LeaderboardPanel.SeasonPlate(font, v.season, 1);
        v.seasonLabel = v.season.Find("Label").GetComponent<Text>();

        v.platform = Box(rt, "Platform", NameLeft, (TopBand - PlatformMark.Units) * .5f, PlatformMark.Units, PlatformMark.Units);
        v.mark = v.platform.gameObject.AddComponent<Image>();
        v.mark.preserveAspect = true;
        v.mark.raycastTarget = false;

        v.name = Box(rt, "Name", NameLeft, 0f, width - NameLeft - UpdatedWidth - Inset - 6f, TopBand);
        v.nameText = LeaderboardPanel.LabelWith(font, v.name, "", LeaderboardPanel.NameSize, AkiraPalette.Bone, TextAnchor.MiddleLeft, 2.5f);

        var updated = Box(rt, "Updated", width - Inset - UpdatedWidth, 0f, UpdatedWidth, TopBand);
        v.updated = LeaderboardPanel.LabelWith(font, updated, "", 18, AkiraPalette.Muted, TextAnchor.MiddleRight, 2f, ValueMin);

        // The numbers, each under its label. The sorted column's number is lit (cyan), as on the panel. (A view lives only
        // as long as its table and sort: switching either rebuilds the list.)
        float cellW = (width - 2f * Inset) / 4f;
        Cell(v, "Score", 0, 0, 1, cellW, "SCORE", Table == SharedTable.Power || Column == SharedColumn.Score);
        Cell(v, "Dust", 1, 0, 1, cellW, "DUST", Table == SharedTable.Main && Column == SharedColumn.Dust);
        Cell(v, "Worlds", 2, 0, 1, cellW, "WORLDS", Table == SharedTable.Main && Column == SharedColumn.Worlds);
        Cell(v, "Rounds", 3, 0, 1, cellW, "ROUNDS", false);
        Cell(v, "Hearts", 0, 1, 1, cellW, "HEARTS IN / OUT", false);
        Cell(v, "Pauses", 1, 1, 1, cellW, "PAUSES", false);
        Cell(v, "Level", 2, 1, 1, cellW, "LEVEL", false);
        if (Table == SharedTable.Power) Cell(v, "PowerUps", 0, 2, 4, cellW, "POWER-UPS", false);
        return v;
    }

    void Cell(RowView v, string key, int col, int line, int span, float cellW, string caption, bool sorted)
    {
        float left = Inset + col * cellW, y = LineTop + line * LineStep, w = cellW * span - 8f;
        var label = Box(v.rt, key + "Label", left, y, w, LabelHeight);
        v.captions.Add(LeaderboardPanel.LabelWith(font, label, caption, LabelSize, AkiraPalette.Muted, TextAnchor.MiddleLeft, 1.5f, ValueMin));
        var cell = Box(v.rt, key, left, y + LabelHeight, w, ValueHeight);
        v.values.Add(LeaderboardPanel.LabelWith(font, cell, "", sorted ? ValueSize + 2 : ValueSize, AkiraPalette.Amber, TextAnchor.MiddleLeft, sorted ? 3f : 2f, ValueMin));
        v.sorted.Add(sorted);
    }

    // Puts row `r` into a view: words, colours, which parts show, where the name starts.
    void Bind(RowView v, LeaderboardFullRow r)
    {
        bool mine = r.mine;
        Color plate = mine ? TagPalette.InfoDeep : AkiraPalette.Card;
        if (v.shape.fill != plate) v.shape.SetFill(plate);
        Color accent = mine ? AkiraPalette.Bone : AkiraPalette.Amber;
        Color quiet = mine ? AkiraPalette.Bone : AkiraPalette.Muted;
        Set(v.rank, r.rank, accent);

        bool hasShip = r.ship != 0;
        v.ship.sprite = hasShip ? ShipHullArt.Get(r.ship, r.skin, 0, 0) : null;
        v.ship.enabled = hasShip;
        Show(v.shipDash.gameObject, !hasShip);
        if (!hasShip) Set(v.shipDash, LeaderboardFullRow.Dash, quiet);

        Show(v.season.gameObject, r.season != null);
        if (r.season != null) Set(v.seasonLabel, r.season, AkiraPalette.Bone);

        float nameLeft = NameLeft;
        var markSprite = PlatformMark.For(r.platform);
        Show(v.platform.gameObject, markSprite != null);
        if (markSprite != null) { v.mark.sprite = markSprite; nameLeft += PlatformMark.Reserve; }
        float nameWidth = width - nameLeft - UpdatedWidth - Inset - 6f;
        v.name.sizeDelta = new Vector2(nameWidth, TopBand);
        v.name.anchoredPosition = new Vector2(nameLeft, 0f);
        Set(v.nameText, r.name, AkiraPalette.Bone);
        LeaderboardPanel.FitName(v.nameText, r.name, nameWidth - 4f, Scale);

        Set(v.updated, r.updated, r.updated == LeaderboardFullRow.SeenToday && !mine ? AkiraPalette.Cyan : quiet);

        for (int i = 0; i < v.values.Count; i++)
        {
            string value = i == 0 ? r.score : i == 1 ? r.dust : i == 2 ? r.worlds : i == 3 ? r.rounds : i == 4 ? r.hearts : i == 5 ? r.pauses : i == 6 ? r.level : r.powerText;
            v.captions[i].color = quiet;
            Color color = value == LeaderboardFullRow.Dash ? quiet : mine ? AkiraPalette.Bone : v.sorted[i] ? AkiraPalette.Cyan : AkiraPalette.Amber;
            Set(v.values[i], value, color);
        }
    }

    // A label's words (fitted again, as a new label would be) and colour.
    static void Set(Text t, string s, Color color)
    {
        if (t.text != s) { t.text = s; OneSizeText.FitNow(t); }
        t.color = color;
    }

    static void Show(GameObject go, bool on) { if (go.activeSelf != on) go.SetActive(on); }

    // Top-left anchored box inside a row: left and top from the row's top-left corner, panel units.
    static RectTransform Box(RectTransform parent, string name, float left, float top, float w, float h)
    {
        var rt = LeaderboardPanel.Child(parent, name);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(left, -top);
        return rt;
    }

    // The view bound to row `row` right now (null: the row is off screen, no view shows it).
    RowView ViewOf(int row)
    {
        if (row < 0 || row >= listedRows || pool.Count == 0) return null;
        var v = pool[row % pool.Count];
        return v.index == row ? v : null;
    }

    // The text of one cell of a row on screen (3, "Rounds"), for tests; null when the row has no view bound right now.
    public string CellText(int row, string key)
    {
        var v = ViewOf(row);
        if (v == null) return null;
        var t = v.rt.Find(key);
        var text = t != null ? t.GetComponent<Text>() : null;
        return text != null ? text.text : null;
    }

    public bool RowHighlighted(int row)
    {
        var v = ViewOf(row);
        return v != null && v.shape.fill == TagPalette.InfoDeep;
    }

    static void Discard(GameObject go)
    {
        if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
    }

    // Containers here hold only children (a row plate is a child of the pinned slot), so only children go.
    static void Clear(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--) Discard(t.GetChild(i).gameObject);
    }
}
