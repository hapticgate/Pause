using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The full-screen leaderboard: the leaderboard panel's VIEW ALL (LeaderboardPanel.ViewAll). It reads the shared
// (Firebase) board only, through SharedBoardPager: the cached first page, then 25 rows per cursor page as the player
// scrolls, up to 100 rows (the website's cap). It does not need Play Games / Game Center.
//
// Every row breaks its numbers out under their own labels (LeaderboardFullRow), a dash for what the row does not know:
//
//   #12  [ship in its skin] (S1)  [robot / apple] NAME                         3D AGO
//   SCORE        DUST         WORLDS        ROUNDS
//   12,345       1,234        12            87
//   HEARTS       PAUSES       POWER-UPS (the Power-Ups table)
//   4 / 2        3            DUST x2 + CLEAR
//
// The sorted column's number is lit cyan. The player's own row is the teal highlight wherever it is in the list, and is
// pinned at the bottom with its rank (the rank of the row in the pages held, else the rank the first page knew, else
// "#--"). MAIN / POWER-UPS tabs and the SCORE / DUST / WORLDS sorts switch the board in place. BACK (the shared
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
    public const float RowHeight = 178f, RowStep = 188f;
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
    public Button RetryButton { get; private set; }
    public BackButton BackControl { get; private set; }
    public string MessageText { get; private set; }
    public string StatusText { get { return status != null ? status.text : null; } }
    public string FooterText { get { return footer != null ? footer.text : null; } }
    public int RowCount { get { return rowViews.Count; } }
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
    readonly List<RectTransform> rowViews = new List<RectTransform>();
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

    void OnUploaded(SharedTable table) { if (table == Table) Load(); }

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
        BackControl = BackButton.Create(transform, font != null ? font : CodexUi.FindFont());
    }

    void Rebuild()
    {
        Tabs.Clear();
        Sorts.Clear();
        rowViews.Clear();
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var child = root.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
        }
        BuildContent();
        Render();
    }

    void BuildContent()
    {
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

    void BuildTabs()
    {
        string[] captions = { "MAIN", "POWER-UPS" };
        float w = (width - TabGap) * .5f;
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
        pager.Start(Table, Column, force, ok =>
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
        rowViews.Clear();
        footer = null;
        RetryButton = null;
        MessageText = null;
        PlayerRankText = null;
        rows.anchoredPosition = Vector2.zero;
        rows.sizeDelta = Vector2.zero;
        status.text = Table == SharedTable.Power ? "BOOSTED RUNS, RANKED BY SCORE" : "";
        switch (CurrentState)
        {
            case State.Loading: Message(LeaderboardPanel.LoadingTitle, ""); break;
            case State.Empty: Message(LeaderboardPanel.EmptyTitle, LeaderboardPanel.EmptySub); break;
            case State.Error:
                Message(LeaderboardPanel.ErrorTitle, LeaderboardPanel.ErrorSub);
                RetryButton = LeaderboardPanel.ButtonWith(font, body, "Retry", 0f, 330f, 420f, 100f, "RETRY", TagPalette.InfoDeep, Retry, true);
                break;
            case State.Populated:
                if (Pager.FromCache && Pager.AgeSeconds >= 60) status.text = LeaderboardPanel.AgeText(Pager.AgeSeconds);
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

    // Builds the rows from `from` on (a new page appends; earlier rows stay), then the footer and the content height.
    void AppendRows(int from)
    {
        if (footer != null) { Discard(footer.gameObject); footer = null; }
        for (int i = from; i < Pager.Count; i++)
        {
            var rt = LeaderboardPanel.Place(rows, "Row" + i, 0f, i * RowStep, width, RowHeight);
            BuildRow(rt, LeaderboardFullRow.From(Pager.Rows[i], Table), false);
            rowViews.Add(rt);
        }
        float content = Pager.Count > 0 ? (Pager.Count - 1) * RowStep + RowHeight : 0f;
        string note = FooterNote();
        if (note != null)
        {
            var f = LeaderboardPanel.Place(rows, "Footer", 0f, Pager.Count * RowStep, width, 52f);
            footer = LeaderboardPanel.LabelWith(font, f, note, 20, AkiraPalette.Muted, TextAnchor.MiddleCenter, 2f);
            content = Pager.Count * RowStep + 52f;
        }
        rows.sizeDelta = new Vector2(0f, content);
        BuildPlayerRow();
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
        var model = LeaderboardFullRow.From(me, Table);
        PlayerRankText = model.rank;
        var slot = LeaderboardPanel.Child(playerRow, "Row");
        LeaderboardPanel.Stretch(slot);
        slot.offsetMin = slot.offsetMax = Vector2.zero;
        BuildRow(slot, model, true);
    }

    // One row: the identity line (rank, ship in its skin, season badge, platform mark, name, age), then the labelled
    // numbers in two lines of four cells. `own` is the pinned copy (ink shadow, like the panel's own row).
    void BuildRow(RectTransform rt, LeaderboardFullRow r, bool own)
    {
        bool mine = r.mine;
        var shape = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, mine ? TagPalette.InfoDeep : AkiraPalette.Card, own ? 4f : 3f)
                            .Cuts(false, true, false, true);
        shape.cut = 12f;
        if (own) shape.Shadow(AkiraPalette.Ink, new Vector2(6f, -6f));
        Color accent = mine ? AkiraPalette.Bone : AkiraPalette.Amber;

        var rank = Box(rt, "Rank", RankLeft, 0f, RankWidth, TopBand);
        LeaderboardPanel.LabelWith(font, rank, r.rank, RankSize, accent, TextAnchor.MiddleLeft, 2.5f, ValueMin);

        var ship = Box(rt, "Ship", ShipLeft, 4f, ShipWidth, TopBand - 8f);
        if (r.ship != 0)
        {
            var image = ship.gameObject.AddComponent<Image>();
            image.sprite = ShipHullArt.Get(r.ship, r.skin, 0, 0);
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
        else LeaderboardPanel.LabelWith(font, ship, LeaderboardFullRow.Dash, 22, mine ? AkiraPalette.Bone : AkiraPalette.Muted, TextAnchor.MiddleCenter, 2f, ValueMin);
        if (r.season != null)
        {
            var badge = Box(rt, "Season", ShipLeft + ShipWidth - LeaderboardPanel.SeasonBadgeWidth + 8f, TopBand - LeaderboardPanel.SeasonBadgeHeight,
                            LeaderboardPanel.SeasonBadgeWidth, LeaderboardPanel.SeasonBadgeHeight);
            LeaderboardPanel.SeasonPlate(font, badge, r.seasonNumber);
        }

        float nameLeft = NameLeft;
        var markSprite = PlatformMark.For(r.platform);
        if (markSprite != null)
        {
            var mark = Box(rt, "Platform", NameLeft, (TopBand - PlatformMark.Units) * .5f, PlatformMark.Units, PlatformMark.Units);
            var markImage = mark.gameObject.AddComponent<Image>();
            markImage.sprite = markSprite;
            markImage.preserveAspect = true;
            markImage.raycastTarget = false;
            nameLeft += PlatformMark.Reserve;
        }
        float nameWidth = width - nameLeft - UpdatedWidth - Inset - 6f;
        var name = Box(rt, "Name", nameLeft, 0f, nameWidth, TopBand);
        var nameText = LeaderboardPanel.LabelWith(font, name, r.name, LeaderboardPanel.NameSize, AkiraPalette.Bone, TextAnchor.MiddleLeft, 2.5f);
        LeaderboardPanel.FitName(nameText, r.name, nameWidth - 4f, Scale);

        var updated = Box(rt, "Updated", width - Inset - UpdatedWidth, 0f, UpdatedWidth, TopBand);
        LeaderboardPanel.LabelWith(font, updated, r.updated, 18, r.updated == LeaderboardAge.Today && !mine ? AkiraPalette.Cyan : mine ? AkiraPalette.Bone : AkiraPalette.Muted,
                                   TextAnchor.MiddleRight, 2f, ValueMin);

        // The numbers, each under its label. The sorted column's number is lit (cyan), as on the panel.
        float cellW = (width - 2f * Inset) / 4f;
        Cell(rt, "Score", 0, 0, 1, cellW, "SCORE", r.score, Table == SharedTable.Power || Column == SharedColumn.Score, mine);
        Cell(rt, "Dust", 1, 0, 1, cellW, "DUST", r.dust, Table == SharedTable.Main && Column == SharedColumn.Dust, mine);
        Cell(rt, "Worlds", 2, 0, 1, cellW, "WORLDS", r.worlds, Table == SharedTable.Main && Column == SharedColumn.Worlds, mine);
        Cell(rt, "Rounds", 3, 0, 1, cellW, "ROUNDS", r.rounds, false, mine);
        Cell(rt, "Hearts", 0, 1, 1, cellW, "HEARTS IN / OUT", r.hearts, false, mine);
        Cell(rt, "Pauses", 1, 1, 1, cellW, "PAUSES", r.pauses, false, mine);
        if (Table == SharedTable.Power) Cell(rt, "PowerUps", 2, 1, 2, cellW, "POWER-UPS", r.powerText, false, mine);
    }

    void Cell(RectTransform row, string key, int col, int line, int span, float cellW, string caption, string value, bool sorted, bool mine)
    {
        float left = Inset + col * cellW, y = LineTop + line * LineStep, w = cellW * span - 8f;
        var label = Box(row, key + "Label", left, y, w, LabelHeight);
        LeaderboardPanel.LabelWith(font, label, caption, LabelSize, mine ? AkiraPalette.Bone : AkiraPalette.Muted, TextAnchor.MiddleLeft, 1.5f, ValueMin);
        var cell = Box(row, key, left, y + LabelHeight, w, ValueHeight);
        Color color = value == LeaderboardFullRow.Dash ? (mine ? AkiraPalette.Bone : AkiraPalette.Muted)
                    : mine ? AkiraPalette.Bone : sorted ? AkiraPalette.Cyan : AkiraPalette.Amber;
        LeaderboardPanel.LabelWith(font, cell, value, sorted ? ValueSize + 2 : ValueSize, color, TextAnchor.MiddleLeft, sorted ? 3f : 2f, ValueMin);
    }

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

    // The text of one cell of a built row ("Row3", "Rounds"), for tests.
    public string CellText(int row, string key)
    {
        if (row < 0 || row >= rowViews.Count) return null;
        var t = rowViews[row].Find(key);
        var text = t != null ? t.GetComponent<Text>() : null;
        return text != null ? text.text : null;
    }

    public bool RowHighlighted(int row)
    {
        if (row < 0 || row >= rowViews.Count) return false;
        var shape = rowViews[row].GetComponent<CelShape>();
        return shape != null && shape.fill == TagPalette.InfoDeep;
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
