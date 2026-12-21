using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The in-game leaderboard, opened from the home screen (startS4) -> Leaderboard.
//
// Built entirely at runtime on its own overlay canvas, so the scene only
// keeps its existing button. TWO tabs: MAIN (non-boosted runs; one table with three sortable column headers, SCORE /
// DUST / WORLDS) and POWER-UPS (the Boosted board). Then the top 10, the player's own rank row, and "View all": the
// full-screen shared board (LeaderboardFullView), offered whenever the shared board is usable.
//
// Sorting a column loads THAT column's store board (Top Score / Star Dust / Worlds) and shows its real ranks; rows
// are never re-sorted on the client (a page is only the top N of one stat). Each row shows its three numbers from the
// one run (carried in the score tag); the sorted column shows the board's own value, a number the row has no tag
// for shows a dash. A header whose board is not enabled on the platform is not offered.
//
// States: signed out (one-tap sign-in), loading, empty, error/offline,
// unavailable (no store on this device), no boards configured, populated.
//
// Shared mode (OpenHome / Open with a SharedLeaderboardService): the same panel reads the cross-platform Firebase
// board instead. MAIN tab (SCORE / DUST / WORLDS headers, each loads that sort from SharedLeaderboardService, never
// re-sorted here) and POWER-UPS tab; the player's own row shows even off the page (rank 0 = no number); each row carries
// a small robot (Android) or apple (iOS) mark by the name. A failed shared load shows the error state with a
// "show Play Games / Game Center board" action that switches this panel to the native boards.
// Seasons (shared mode, docs/season-3-board.md): the panel shows the live board (SeasonConfig.BoardSeason,
// "SEASON 3" on the line under the tabs): every player's latest row, ranked together; a player who has not played Season 3
// yet shows their older row with a small "S2" (or "S1") badge on the ship cell. VIEW ALL's S3 | S2 switch shows the frozen
// Season 2 archive (final standings, S1 badges for the rows that never played Season 2).
//
// Look: docs/art-style.md -- flat cel plates with thick INK contours and one
// hard offset shadow, chamfered corners, the red title slab, Orbitron type
// with an ink stroke. Kaneda red marks the player's own row.
public partial class LeaderboardPanel : MonoBehaviour
{
    public enum State { SignedOut, Loading, Empty, Error, Unavailable, NoBoards, Populated }

    // ---- layout, in panel units (origin: panel centre, y up) ----

    public const float DesignWidth = 720f, DesignHeight = 1180f;
    // Share of the safe area the panel may take at most.
    public const float FillWidth = .94f, FillHeight = .95f;

    // Frame -> content, each side: 40 at the design width. A narrower panel (a small phone at UiScale's floor) gives
    // the frame margin to the content first -- half of every unit it lacks, down to MinSideInset -- so the name column
    // (the row's most squeezed text) keeps its characters before anything is shrunk or cut.
    const float SideInset = (DesignWidth - 640f) * .5f, MinSideInset = 24f;
    public static float SideInsetFor(float panelWidth) { return Mathf.Clamp(SideInset - (DesignWidth - panelWidth) * .5f, MinSideInset, SideInset); }
    const float RowHeight = 52f, RowStep = 58f;   // 10 rows exactly fill the list at the design height
    const float ListTop = 316f;               // from the panel top (below the sort headers)
    const float PlayerRowTop = 920f, PlayerRowHeight = 66f;
    const float ButtonsTop = 1036f, ButtonHeight = 100f;
    internal const float ButtonsTopUnits = ButtonsTop;
    public const float TabTop = 144f, TabHeight = 80f, TabTouchMargin = 10f;
    // The main tab's sort headers: 48 units of art with 26 of touch margin above and below = a 100-unit target; each
    // is as wide as its column (100), and the three columns replace the old hearts / pauses / score block.
    public const float HeaderTop = 262f, HeaderHeight = 48f, HeaderTouchMargin = 26f;
    public const float ColWidth = 100f;
    const float HeaderLabelInset = 3f;
    public const string MainTab = "main";
    public const string Dash = "-";
    // Player names: NameSize, shrinking to NameMinSize at the least for a
    // long one, then cut short with an ellipsis -- never smaller. The rank
    // and score columns keep their own boxes, so they stay aligned and whole.
    public const int NameSize = 24, NameMinSize = 20;
    // Row columns, left to right: rank, the ship the run started with (its hull
    // art), the name, the hearts it started with (the HUD heart + a count), the
    // pauses it ended with (two bars + a count), the score. Widths in panel units:
    // at the narrowest panel (a 320 dp phone, 626.7 units wide, Inner 546.7) the
    // name column is 546.7 - 130 - 14 - 170 - 6 - 2 x 66 = 94.7.
    public const float NameLeft = 130f, NameWidth = 210f;   // NameWidth: at the design width
    const float RankWidth = 62f, ShipLeft = 78f, ShipWidth = 46f;
    // The run line under the name (MAIN and Power-Ups, shared and native): the hearts the run started with (the HUD heart + a
    // count) and the pauses it ended with (two bars + a count), as two fixed slots so they line up row to row. They sit in
    // the name column's lower band, so they take no width from the numbers or the name (at a 320 dp phone the name column is
    // 96.7 units, the two slots are 94). A third and fourth column beside the name would leave it about 5 units.
    public const float RunLineHeartsLeft = 0f, RunLineHeartsWidth = 46f, RunLinePausesLeft = 48f, RunLinePausesWidth = 46f;
    const float RunLineGlyph = 16f;
    // The age chip after the pauses slot on the run line: how long ago the row's best was set ("TODAY", "3D", "1Y";
    // LeaderboardAge), shared rows only. It lives in the name column's lower band like the slots, so it takes no width
    // from the name or the numbers; a name column too narrow for it (a 320 dp phone: 96.7 units) shows no chip.
    public const float RunLineAgeLeft = 100f, RunLineAgeWidth = 72f, RunLineAgeHeight = 20f;
    const int RunLineAgeSize = 16;
    // The heart glyph's tint on the highlighted (red) row; every other row keeps the sprite's own colours (white tint).
    public static readonly Color HeartOnRed = AkiraPalette.Ink;
    const int RunLineSize = 18;
    const float NameBand = .42f;   // the name takes the top .58 of a stats row, the run line the lower .42
    const float BadgeWidth = 66f;   // the old hearts / pauses badge width; the Power-Ups name column is still derived from it
    const float ValueWidth = 170f, ValueInset = 14f;
    const int ValueMinSize = 16;
    // Tab captions shrink (or wrap onto a second line) to this at the least: four tabs share the width.
    public const int TabMinSize = 16;
    // The past-season badge on a row's ship cell ("S1"): a small plate over the cell's lower-right corner.
    public const float SeasonBadgeWidth = 34f, SeasonBadgeHeight = 22f;
    const int SeasonBadgeSize = 16;
    // The main tab's cells: the sorted column's value, and the other two (a little smaller), each shrinking to ValueMinSize.
    const int SortedCellSize = 26, OtherCellSize = 22;
    // The Boosted board's row: no hearts / pauses badges; their room holds a two-line star dust + worlds block,
    // and under the score the power-ups the run used (all at 16 units or more).
    const float StatsWidth = 150f;
    // The Boosted tab narrows the score column (170 to 150) to make room for the stats block.
    const float BoostedValueWidth = 150f;
    const int StatsSize = 18;
    // Text is fitted this far inside its box: the glyphs are laid out at pixel size on a device, a little wider than measured here.
    const float FitMargin = 12f;
    // The description line under the tabs (from the panel top).
    const float DescriptionTop = TabTop + TabHeight + 8f, DescriptionHeight = 34f;
    // UiScale's floor: the buttons and the tab are 100-unit touch targets.
    public const float MinTapUnits = 100f;
    public const string Ellipsis = "...";

    public struct Layout
    {
        public float scale;          // canvas units -> screen pixels
        public Rect safe;            // pixels: the safe area (the panel's SafeArea root is anchored to it)
        public Rect room;            // pixels: where the panel is fitted and centred (the safe area, or below BACK's band)
        public Rect panelPixels;     // pixels
        public Vector2 panelSize;    // panel units: the design size, or less on a small screen
    }

    // The whole design panel fitted into the safe area -- unless that would
    // draw it below UiScale's floor (a small phone): then it is drawn at the
    // floor, and gets fewer units: narrower (the name column gives way, names
    // cut sooner) and shorter (the top-10 list scrolls).
    // The shared BACK (BackButton) sits in the safe area's top-left corner. A panel that would reach under its band (a
    // portrait phone, where the panel spans the width) is fitted below the band instead; a panel clear of it (landscape,
    // a wide window: centred with room either side) keeps the whole safe area. Either way the SafeArea root stays
    // anchored to the safe area itself and the panel is offset inside it (Layout.room).
    public static Layout ComputeLayout(Vector2 screen, Rect safe)
    {
        if (safe.width <= 0f || safe.height <= 0f) safe = new Rect(0f, 0f, screen.x, screen.y);
        var layout = Fit(safe, safe);
        if (UnderBackBand(layout.panelPixels, safe)) layout = Fit(safe, BackButton.BelowBandPixels(safe));
        return layout;
    }

    static Layout Fit(Rect safe, Rect room)
    {
        float fit = Mathf.Min(room.width * FillWidth / DesignWidth, room.height * FillHeight / DesignHeight);
        float scale = UiScale.Apply(fit, MinTapUnits, 0f);
        var units = new Vector2(Mathf.Min(DesignWidth, room.width * FillWidth / scale),
                                Mathf.Min(DesignHeight, room.height * FillHeight / scale));
        var size = units * scale;
        return new Layout
        {
            scale = scale,
            safe = safe,
            room = room,
            panelPixels = new Rect(room.center - size * .5f, size),
            panelSize = units,
        };
    }

    // True when `panel` (pixels) reaches under the shared BACK's band in `safe`: left of the button's right edge (plus
    // its gap) and above the band's foot.
    public static bool UnderBackBand(Rect panel, Rect safe)
    {
        float u = BackButton.UnitPx;
        float right = safe.xMin + Mathf.Round(BackButton.InsetDp * u) + Mathf.Round(BackButton.WidthDp * u) + BackButton.GapDp * u;
        float foot = BackButton.BelowBandPixels(safe).yMax;
        return panel.xMin < right && panel.yMax > foot;
    }

    // ---- this panel's size (panel units) and what follows from it ----
    float panelW = DesignWidth, panelH = DesignHeight;
    float Inner { get { return panelW - 2f * SideInsetFor(panelW); } }
    float Drop { get { return DesignHeight - panelH; } }   // the lower block moves up by this
    float ListHeight { get { return PlayerRowTop - Drop - 30f - ListTop; } }
    public float BoostedNameWidth { get { return NameColumnWidth + 2f * BadgeWidth + (ValueWidth - BoostedValueWidth) - StatsWidth; } }
    // The main tab's name column: what the (offered) number columns leave.
    public float MainNameWidth { get { return Inner - NameLeft - ValueInset - 6f - ColWidth * mainColumns.Count; } }
    // The old hearts / pauses / score layout's name column; the Power-Ups tab's width is derived from it.
    public float NameColumnWidth { get { return Inner - NameLeft - ValueInset - ValueWidth - 6f - 2f * BadgeWidth; } }
    public Vector2 PanelSize { get { return new Vector2(panelW, panelH); } }
    public bool ListScrolls { get { return list != null && list.GetComponent<ScrollRect>().enabled; } }

    // ---- public surface (tests read these) ----

    public static LeaderboardPanel Current { get; private set; }

    public State CurrentState { get; private set; }
    public string SelectedBoard { get; private set; }
    public Layout AppliedLayout { get; private set; }
    public readonly List<Button> Tabs = new List<Button>();
    // The tab keys: MainTab, then the Power-Ups board's id.
    public readonly List<string> TabBoards = new List<string>();
    // The sort headers, left to right, and the store boards they load.
    public readonly List<Button> Headers = new List<Button>();
    public readonly List<string> HeaderBoards = new List<string>();
    public string SelectedTab { get; private set; }
    public Button ViewAllButton { get; private set; }
    public Button CloseButton { get { return backControl != null ? backControl.Button : null; } }
    public BackButton BackControl { get { return backControl; } }
    BackButton backControl;
    public Button ActionButton { get; private set; }   // SIGN IN / RETRY, when shown
    readonly List<Image> shipImages = new List<Image>();
    readonly List<int> shipIds = new List<int>();
    readonly List<int> shipSkins = new List<int>();
    int shipDrawing = -1;
    // The offered number columns of the main tab (usable, not Power-Ups), in table order; and the sort kept across tab switches.
    readonly List<LeaderboardBoard> mainColumns = new List<LeaderboardBoard>();
    string mainSort;
    public int RowCount { get; private set; }
    public bool PlayerRowShown { get; private set; }
    public string PlayerRankText { get; private set; }
    public string UnrankedNote { get; private set; }   // the note under an unranked own row, else null
    public string MessageText { get; private set; }

    public RectTransform SafeRoot { get { return safeRoot; } }
    public RectTransform PanelRoot { get { return panelRoot; } }

    LeaderboardService service;
    SharedLeaderboardService shared;   // non-null: the panel shows the shared board
    bool forceReload;                  // the next shared load bypasses the cache (RETRY)
    public bool SharedMode { get { return shared != null; } }
    public Button NativeButton { get; private set; }   // the error state's "show the native board" action, shared mode
    public string AgeNote { get; private set; }
    Font font;
    Canvas canvas;
    CanvasScaler scaler;
    RectTransform safeRoot, panelRoot, body, list, rows;
    Text descriptionText;
    GameObject playerRow;
    int request;
    bool screenOverridden;
    Vector2 screenSize;
    Rect safeArea;
    readonly List<CelShape> loadingCells = new List<CelShape>();

    // ---- open / close ----

    public static LeaderboardPanel Open(LeaderboardService service = null, Font font = null)
    {
        return Open(service, font, new Vector2(ScreenInfo.Width, ScreenInfo.Height), ScreenInfo.SafeArea, false);
    }

    // The home Leaderboard button: the shared board when sharing is on and the shared backend is usable, else the
    // native Play Games / Game Center panel exactly as before.
    public static LeaderboardPanel OpenHome()
    {
        return OpenHome(new Vector2(ScreenInfo.Width, ScreenInfo.Height), ScreenInfo.SafeArea, false);
    }

    // Tests pass an explicit screen and safe area.
    public static LeaderboardPanel OpenHome(Vector2 screen, Rect safe, bool overrideScreen)
    {
        var sharedService = SharedLeaderboardService.Instance;
        bool useShared = sharedService != null && sharedService.BoardUsable;
        return Open(null, null, screen, safe, overrideScreen, useShared ? sharedService : null);
    }

    // Tests pass an explicit screen and safe area.
    public static LeaderboardPanel Open(LeaderboardService service, Font font, Vector2 screen, Rect safe,
                                       bool overrideScreen = true, SharedLeaderboardService sharedBoard = null)
    {
        Close();
        var go = new GameObject("~LeaderboardPanel", typeof(RectTransform));
        var panel = go.AddComponent<LeaderboardPanel>();
        panel.shared = sharedBoard;
        panel.service = service ?? LeaderboardService.Instance;
        panel.font = font != null ? font : DockArt.FindSceneFont();
        panel.screenOverridden = overrideScreen;
        panel.screenSize = screen;
        panel.safeArea = safe;
        panel.Build();
        Current = panel;
        // Back closes the panel before the screen's own back is reached.
        BackNavigator.Register(panel, panel.OnBackPressed);
        panel.SelectFirstBoard();
        // A queued score goes out now (not after its backoff); the board
        // reloads once the store confirms it.
        panel.service.Confirmed += panel.OnConfirmed;
        panel.service.FlushNow();
        if (panel.shared != null)
        {
            panel.shared.Uploaded += panel.OnSharedUploaded;
            panel.shared.FlushNow();
        }
        return panel;
    }

    public static bool IsOpen { get { return Current != null; } }

    public static void Close()
    {
        LeaderboardFullView.Close();   // VIEW ALL's board sits on top of the panel and goes with it
        if (Current == null) return;
        var go = Current.gameObject;
        BackNavigator.Unregister(Current);
        Current = null;
        if (Application.isPlaying) Destroy(go);
        else DestroyImmediate(go);
    }

    // Android back / Escape: closes the panel instead of leaving the screen
    // (the open panel is a BackNavigator layer; see Open).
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

    void OnConfirmed(string boardId)
    {
        if (boardId == SelectedBoard) Reload();
    }

    void OnSharedUploaded(SharedTable table)
    {
        if (shared != null && SelectedBoard != null && TableOf(SelectedBoard) == table) Reload();
    }

    void OnDestroy()
    {
        if (service != null) service.Confirmed -= OnConfirmed;
        if (shared != null) shared.Uploaded -= OnSharedUploaded;
        BackNavigator.Unregister(this);
        if (Current == this) Current = null;
    }

    // ---- build ----

    void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        gameObject.AddComponent<GraphicRaycaster>();

        // Full-screen dim that also swallows taps meant for the menu buttons behind it.
        var dim = Child(transform, "Dim");
        Stretch(dim);
        var dimImage = dim.gameObject.AddComponent<Image>();
        dimImage.color = AkiraPalette.WithAlpha(AkiraPalette.Night0, .88f);

        safeRoot = Child(transform, "SafeArea");
        panelRoot = Child(safeRoot, "Panel");
        panelRoot.anchorMin = panelRoot.anchorMax = panelRoot.pivot = new Vector2(.5f, .5f);
        ApplyLayout();
        BuildPanel();
        // BACK: the shared BackButton (top-left of the safe area, as on every page); BackNavigator closes the panel
        backControl = BackButton.Create(transform, font != null ? font : AtlasLogUi.FindFont());
    }

    // Everything inside the panel, for its current size.
    void BuildPanel()
    {
        panelRoot.sizeDelta = new Vector2(panelW, panelH);
        mainColumns.Clear();
        foreach (var b in PanelBoards()) if (!b.poweredUpOnly) mainColumns.Add(b);
        // Native mode ranks by score only (the Star Dust and Worlds store boards are retired): the DUST and WORLDS
        // columns still show each row's numbers from its tag, and their headers are there but disabled.
        // Canonical order: SCORE, DUST, WORLDS (a column a store board still backs keeps its own board).
        if (shared == null && IsMainColumn(LeaderboardBoards.TopScore))
        {
            var ordered = new List<LeaderboardBoard> { mainColumns.Find(c => c.id == LeaderboardBoards.TopScore) };
            foreach (var col in LeaderboardBoards.SharedOnlyColumns)
                ordered.Add(mainColumns.Find(c => c.id == col.id) ?? col);
            foreach (var c in mainColumns) if (!ordered.Exists(o => o.id == c.id)) ordered.Add(c);
            mainColumns.Clear();
            mainColumns.AddRange(ordered);
        }

        // Frame: chamfered night plate, thick ink, inner panel line.
        var frame = CelShape.Add(Fill(panelRoot, "Frame").gameObject, CelShape.Kind.Chamfer,
                                 AkiraPalette.WithAlpha(AkiraPalette.Night1, .97f), 5f);
        frame.cut = 30f;
        frame.raycastTarget = true;   // taps on the panel body don't fall through to the dim
        var line = CelShape.Add(Place(panelRoot, "PanelLine", 0f, 10f, panelW - 20f, panelH - 20f).gameObject,
                                CelShape.Kind.Chamfer, Color.clear, 1.5f);
        line.cut = 25f;
        line.hollow = true;
        line.ink = AkiraPalette.Hairline;

        BuildTitle();
        BuildTabs();
        BuildHeaders();

        var desc = Place(panelRoot, "Description", 0f, DescriptionTop, Inner, DescriptionHeight);
        descriptionText = Label(desc, "", 20, AkiraPalette.Muted, TextAnchor.MiddleLeft, 2f, ValueMinSize);   // wrapped, never under the floor

        body = Place(panelRoot, "Body", 0f, ListTop, Inner, ListHeight);

        // The top-10 rows: a clipped viewport that scrolls when the panel is
        // too short for all of them.
        list = Place(panelRoot, "List", 0f, ListTop, Inner, ListHeight);
        list.gameObject.AddComponent<RectMask2D>();
        var scroll = list.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        var hit = list.gameObject.AddComponent<Image>();   // drags anywhere on the list scroll it
        hit.color = Color.clear;
        rows = Child(list, "Rows");
        rows.anchorMin = new Vector2(0f, 1f);
        rows.anchorMax = new Vector2(1f, 1f);
        rows.pivot = new Vector2(.5f, 1f);
        rows.offsetMin = rows.offsetMax = Vector2.zero;
        scroll.content = rows;
        scroll.viewport = list;
        scroll.onValueChanged.AddListener(OnListScrolled);
        scroll.enabled = false;

        playerRow = Place(panelRoot, "PlayerRow", 0f, PlayerRowTop - Drop, Inner, PlayerRowHeight).gameObject;

        ViewAllButton = MakeButton(panelRoot, "ViewAll", 0f, ButtonsTop - Drop, Inner * .5f - 16f, ButtonHeight,
                                   "VIEW ALL", AkiraPalette.Cyan, ViewAll);
    }

    // The boards this panel offers: the native ones the platform has ids for, or, in shared mode, all four (the shared
    // board has no per-platform ids).
    List<LeaderboardBoard> PanelBoards()
    {
        if (shared == null) return service.UsableBoards();
        var list = new List<LeaderboardBoard>();
        foreach (string id in SharedBoardIds)
        {
            var b = LeaderboardBoards.Get(id);
            if (b != null) list.Add(b);
        }
        return list;
    }

    public static readonly string[] SharedBoardIds =
    {
        LeaderboardBoards.TopScore, LeaderboardBoards.RunStarDust, LeaderboardBoards.FurthestWorld, LeaderboardBoards.BoostedRuns,
    };

    // Which shared table and sort column a board id stands for.
    public static SharedTable TableOf(string boardId) { return boardId == LeaderboardBoards.BoostedRuns ? SharedTable.Power : SharedTable.Main; }

    public static SharedColumn ColumnOf(string boardId)
    {
        return boardId == LeaderboardBoards.RunStarDust ? SharedColumn.Dust
             : boardId == LeaderboardBoards.FurthestWorld ? SharedColumn.Worlds : SharedColumn.Score;
    }

    void BuildTitle()
    {
        var slabRect = Place(panelRoot, "TitleSlab", -6f, 34f, Inner + 30f, 96f);
        var slab = CelShape.Add(slabRect.gameObject, CelShape.Kind.Slab, TagPalette.InfoSlab, 4f)
                           .Shadow(AkiraPalette.Ink, new Vector2(8f, -8f));
        slab.slant = 24f;
        // The one hard highlight kick along the slab's top edge.
        var kick = Child(slabRect, "Kick");
        kick.anchorMin = new Vector2(0f, 1f);
        kick.anchorMax = new Vector2(1f, 1f);
        kick.pivot = new Vector2(.5f, 1f);
        kick.offsetMin = new Vector2(24f, -18f);
        kick.offsetMax = new Vector2(-6f, -4f);
        var kickShape = CelShape.Add(kick.gameObject, CelShape.Kind.Slab, TagPalette.InfoPlate, 0f);
        kickShape.slant = 4f;
        var title = Child(slabRect, "Title");
        Stretch(title);
        Label(title, "LEADERBOARD", 52, AkiraPalette.Bone, TextAnchor.MiddleCenter, 3.5f);
    }

    void BuildTabs()
    {
        // Two tabs: MAIN (when any normal board is offered) and one per Power-Ups board.
        var tabs = new List<KeyValuePair<string, string>>();
        if (mainColumns.Count > 0) tabs.Add(new KeyValuePair<string, string>(MainTab, "MAIN"));
        foreach (var b in PanelBoards())
            if (b.poweredUpOnly) tabs.Add(new KeyValuePair<string, string>(b.id, b.displayName.ToUpperInvariant()));
        if (tabs.Count == 0) return;
        // 80 tall plus 10 of touch margin above and below: a 100-unit target
        // (>= 48 dp / 44 pt at UiScale's 0.5 dp-per-unit floor).
        const float gap = 14f, top = TabTop, height = TabHeight;
        float w = (Inner - gap * (tabs.Count - 1)) / tabs.Count;
        for (int i = 0; i < tabs.Count; i++)
        {
            string key = tabs[i].Key;
            float x = -Inner * .5f + w * .5f + i * (w + gap);
            var rt = Place(panelRoot, "Tab_" + key, x, top, w, height);
            var shape = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, AkiraPalette.Card, 3.5f)
                                .Cuts(true, false, true, false);
            shape.cut = 14f;
            shape.raycastTarget = true;
            shape.raycastPadding = new Vector4(0f, -TabTouchMargin, 0f, -TabTouchMargin);   // a bigger finger target, same art
            var label = Child(rt, "Label");
            Stretch(label, 10f);
            Label(label, tabs[i].Value, 26, AkiraPalette.Muted, TextAnchor.MiddleCenter, 2.5f, TabMinSize);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = shape;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => SelectTab(key));
            Tabs.Add(button);
            TabBoards.Add(key);
        }
    }

    // The main tab's sort headers, one per offered column, right-aligned over the number columns.
    void BuildHeaders()
    {
        int n = mainColumns.Count;
        if (n == 0) return;
        float right = Inner * .5f - ValueInset;
        for (int i = 0; i < n; i++)
        {
            var board = mainColumns[i];
            float x = right - (n - i - .5f) * ColWidth;
            var rt = Place(panelRoot, "Header_" + board.id, x, HeaderTop, ColWidth - 6f, HeaderHeight);
            var shape = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, AkiraPalette.Card, 3f).Cuts(true, false, true, false);
            shape.cut = 10f;
            shape.raycastTarget = true;
            shape.raycastPadding = new Vector4(-3f, -HeaderTouchMargin, -3f, -HeaderTouchMargin);   // 100 tall, columns touch
            // One line always: WORLDS is 84 units at the 16 floor, so the label keeps all but 3 units a side of its plate
            // (wrapped, it read "WORLD / S" on every phone).
            var label = Child(rt, "Label");
            Stretch(label, HeaderLabelInset);
            var caption = Label(label, HeaderLabel(board), 22, AkiraPalette.Muted, TextAnchor.MiddleCenter, 2f, TabMinSize);
            caption.horizontalOverflow = HorizontalWrapMode.Overflow;
            OneSizeText.FitNow(caption);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = shape;
            button.transition = Selectable.Transition.None;
            string id = board.id;
            button.onClick.AddListener(() => SelectBoard(id));
            button.interactable = ColumnEnabled(id);   // a disabled header is greyed (SelectBoard) and ignores taps
            Headers.Add(button);
            HeaderBoards.Add(id);
        }
    }

    // A header can be sorted on: always in shared mode, and in native mode only when a store board backs it.
    bool ColumnEnabled(string boardId)
    {
        return shared != null || service.Usable(boardId) != null;
    }

    // The short note shown under the headers in native mode while the disabled DUST / WORLDS headers are there.
    public const string NativeSortNote = "SORT DUST / WORLDS ON THE SHARED BOARD";

    public static string HeaderLabel(LeaderboardBoard board)
    {
        switch (board.id)
        {
            case LeaderboardBoards.TopScore: return "SCORE";
            case LeaderboardBoards.RunStarDust: return "DUST";
            case LeaderboardBoards.FurthestWorld: return "WORLDS";
            default: return board.displayName.ToUpperInvariant();
        }
    }

    // ---- per-frame ----

    void Update()
    {
        if (CurrentState == State.Loading && loadingCells.Count > 0) AnimateLoading(Time.unscaledTime);
        AnimateShips();
        if (!screenOverridden && (ScreenInfo.Width != screenSize.x || ScreenInfo.Height != screenSize.y
                                  || ScreenInfo.SafeArea != safeArea))
        {
            screenSize = new Vector2(ScreenInfo.Width, ScreenInfo.Height);
            safeArea = ScreenInfo.SafeArea;
            ApplyLayout();
        }
    }

    // The row ships' idle flipbook (ShipHullArt's tick table), one shared
    // clock: the drawing is worked out once a frame and sprites are swapped
    // only when it changes (a few times a second) -- at most 11 images.
    void AnimateShips()
    {
        if (shipImages.Count == 0) return;
        int drawing = ShipHullArt.IdleDrawingAt(Time.unscaledTime * ShipHullArt.TicksPerSecond);
        if (drawing == shipDrawing) return;
        shipDrawing = drawing;
        for (int i = 0; i < shipImages.Count; i++)
        {
            if (shipImages[i] == null) continue;
            var sprite = ShipHullArt.Get(shipIds[i], shipSkins[i], 0, drawing);
            if (sprite != null) shipImages[i].sprite = sprite;
        }
    }

    void ApplyLayout()
    {
        var layout = ComputeLayout(screenSize, safeArea);
        AppliedLayout = layout;
        bool resized = panelRoot.childCount > 0 && (layout.panelSize.x != panelW || layout.panelSize.y != panelH);
        panelW = layout.panelSize.x;
        panelH = layout.panelSize.y;
        scaler.scaleFactor = layout.scale;
        Vector2 screen = new Vector2(Mathf.Max(1f, screenSize.x), Mathf.Max(1f, screenSize.y));
        safeRoot.anchorMin = new Vector2(layout.safe.xMin / screen.x, layout.safe.yMin / screen.y);
        safeRoot.anchorMax = new Vector2(layout.safe.xMax / screen.x, layout.safe.yMax / screen.y);
        safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
        panelRoot.anchoredPosition = RoomOffset(layout);
        if (resized) Rebuild();   // a new size (rotation, a foldable, a window): build the panel again
    }

    // The panel's centre (Layout.room's) from the safe area's centre, in canvas units: the SafeArea root's centre anchors it.
    internal static Vector2 RoomOffset(Layout layout)
    {
        return (layout.room.center - layout.safe.center) / Mathf.Max(layout.scale, .0001f);
    }

    // Builds the panel again for its current size and mode, keeping the board it showed.
    void Rebuild()
    {
        {
            Tabs.Clear();
            TabBoards.Clear();
            Headers.Clear();
            HeaderBoards.Clear();
            loadingCells.Clear();
            for (int i = panelRoot.childCount - 1; i >= 0; i--)
            {
                var child = panelRoot.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
            BuildPanel();
            if (SelectedBoard != null) SelectBoard(SelectedBoard); else SelectFirstBoard();
        }
    }

    // ---- building blocks ----

    internal static RectTransform Child(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    internal static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, 0f);
        rt.offsetMax = new Vector2(-inset, 0f);
    }

    internal static RectTransform Fill(RectTransform parent, string name)
    {
        var rt = Child(parent, name);
        Stretch(rt);
        return rt;
    }

    // Centre x, top y (downwards from the parent's top edge), size.
    internal static RectTransform Place(RectTransform parent, string name, float x, float top, float w, float h)
    {
        var rt = Child(parent, name);
        rt.anchorMin = rt.anchorMax = new Vector2(.5f, 1f);
        rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, -top - h * .5f);
        return rt;
    }

    // Left-anchored box inside a row.
    static void Anchor(RectTransform rt, float left, float w)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, .5f);
        rt.sizeDelta = new Vector2(w, 0f);
        rt.anchoredPosition = new Vector2(left, 0f);
    }

    Text Label(RectTransform rt, string s, int size, Color color, TextAnchor align, float ink, int minSize = 0)
    {
        return LabelWith(font, rt, s, size, color, align, ink, minSize);
    }

    internal static Text LabelWith(Font font, RectTransform rt, string s, int size, Color color, TextAnchor align, float ink, int minSize = 0)
    {
        var text = rt.gameObject.AddComponent<Text>();
        text.font = font;
        text.text = s;
        text.fontSize = size;
        text.fontStyle = FontStyle.BoldAndItalic;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        text.supportRichText = false;   // server-supplied names render literally
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        OneSizeText.Apply(text, minSize > 0 ? minSize : Mathf.Max(12, size / 2), size);
        if (ink > 0f)
        {
            // Ink stroke under the type (art-style: Orbitron with an INK stroke).
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = AkiraPalette.Ink;
            outline.effectDistance = new Vector2(ink * .6f, -ink * .6f);
        }
        return text;
    }

    Button MakeButton(RectTransform parent, string name, float x, float top, float w, float h, string caption,
                      Color accent, UnityEngine.Events.UnityAction onClick, bool filled = false)
    {
        return ButtonWith(font, parent, name, x, top, w, h, caption, accent, onClick, filled);
    }

    internal static Button ButtonWith(Font font, RectTransform parent, string name, float x, float top, float w, float h, string caption,
                                      Color accent, UnityEngine.Events.UnityAction onClick, bool filled = false)
    {
        var rt = Place(parent, name, x, top, w, h);
        var shape = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, filled ? accent : AkiraPalette.Card, 4f)
                            .Shadow(filled ? AkiraPalette.Ink : accent, new Vector2(6f, -6f));
        shape.cut = 16f;
        shape.raycastTarget = true;
        var label = Child(rt, "Label");
        Stretch(label, 12f);
        LabelWith(font, label, caption, 34, AkiraPalette.Bone, TextAnchor.MiddleCenter, 3.5f);
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = shape;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(onClick);
        rt.gameObject.AddComponent<LeaderboardCelPress>();
        return button;
    }

    static void Clear(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            var child = t.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
        // Components on the container itself (a row plate) go too.
        foreach (var c in t.GetComponents<Component>())
        {
            if (c is RectTransform) continue;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }
    }
}

// Snappy press: the plate drops onto its shadow while held (no easing).
public class LeaderboardCelPress : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler,
                        UnityEngine.EventSystems.IPointerUpHandler, UnityEngine.EventSystems.IPointerExitHandler
{
    Vector2 rest;
    bool down;

    public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e)
    {
        if (down) return;
        var rt = (RectTransform)transform;
        rest = rt.anchoredPosition;
        rt.anchoredPosition = rest + new Vector2(4f, -4f);
        down = true;
    }

    public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { Release(); }
    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { Release(); }

    void Release()
    {
        if (!down) return;
        ((RectTransform)transform).anchoredPosition = rest;
        down = false;
    }
}
