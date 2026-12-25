using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The leaderboard panel, part 3: the paged, pooled row list and how each row is drawn and fitted.
public partial class LeaderboardPanel
{
    // ---- the shared main board scrolls past the top 10 ----
    //
    // The first 10 rows come from the service's cached first page; scrolling to the end asks the service for the next
    // page (a cursor query, 25 rows, up to 100 in all). Only a screenful of rows (plus a few) exist as GameObjects:
    // a fixed pool of row views that are re-filled as they scroll in, so scrolling allocates no new objects (a view is
    // rebuilt only when the incoming row has a different shape, e.g. no ship or no platform mark).

    sealed class RowView
    {
        public RectTransform rt;
        public int index = -1;
        public bool hasShip, hasMark, hasRow, hasBadge, hasAge;
        public int shipSlot = -1;
        public CelShape plate;
        public Text rank, name, shipNone, hearts, pauses, badge, age;
        public CelShape agePlate;
        public Image ship, mark, heart, bar0, bar1;
        public Text[] cells;
    }

    readonly List<LeaderboardEntry> pagedEntries = new List<LeaderboardEntry>();
    readonly HashSet<string> pagedIds = new HashSet<string>();
    RowView[] pool;
    LeaderboardBoard pagedBoard;
    bool moreAvail, moreLoading;
    float moreRetryAt;
    Text footer;

    public int PagedRowCount { get { return pagedEntries.Count; } }
    public int PoolSize { get { return pool != null ? pool.Length : 0; } }
    public bool MoreAvailable { get { return moreAvail; } }
    public bool MoreLoading { get { return moreLoading; } }
    public string FooterText { get { return footer != null ? footer.text : null; } }
    // Tests and tools: scroll the list to a content offset (panel units from the top) as a drag would.
    public void ScrollListTo(float y)
    {
        rows.anchoredPosition = new Vector2(0f, Mathf.Max(0f, y));
        OnListScrolled(Vector2.zero);
    }
    public float ListContentHeight { get { return rows != null ? rows.sizeDelta.y : 0f; } }
    public float ListViewHeight { get { return ListHeight; } }
    public int PooledRowObjects { get { return rows != null ? rows.childCount : 0; } }

    void ResetPaging()
    {
        pagedEntries.Clear();
        pagedIds.Clear();
        pool = null;
        pagedBoard = null;
        moreAvail = moreLoading = false;
        moreRetryAt = 0f;
        footer = null;
    }

    void BuildPagedRows(LeaderboardBoard board, LeaderboardPage top, LeaderboardEntry? player)
    {
        pagedBoard = board;
        foreach (var e in top.entries)
            if (pagedIds.Add(e.playerId ?? "#" + pagedEntries.Count)) pagedEntries.Add(e);
        moreAvail = top.entries.Count >= SharedLeaderboardService.PanelRows && pagedEntries.Count < SharedLeaderboardService.MaxRows;
        int size = Mathf.Clamp(Mathf.CeilToInt(ListHeight / RowStep) + 3, 4, SharedLeaderboardService.MaxRows);
        pool = new RowView[size];
        for (int i = 0; i < size; i++) pool[i] = new RowView();
        RowCount = pagedEntries.Count;
        Relayout();
        BindWindow();
    }

    // Content height (rows + the footer line while there is more or the cap is reached), scrolling on or off.
    void Relayout()
    {
        int n = pagedEntries.Count;
        bool showFooter = moreAvail || (n >= SharedLeaderboardService.MaxRows);
        float content = n > 0 ? (n - 1) * RowStep + RowHeight : 0f;
        if (showFooter) content += RowStep;
        rows.sizeDelta = new Vector2(0f, content);
        SetScrolling(content > ListHeight + .5f);
        if (footer != null) { Destroy(footer.gameObject); footer = null; }
        if (showFooter)
        {
            var f = Place(rows, "Footer", 0f, n * RowStep, Inner, RowHeight);
            footer = Label(f, "", 20, AkiraPalette.Muted, TextAnchor.MiddleCenter, 2f);
            footer.text = FooterMessage(null);
        }
        RowCount = n;
    }

    string FooterMessage(string error)
    {
        if (error != null) return error;
        if (moreLoading || moreAvail) return "LOADING MORE";
        return "TOP " + SharedLeaderboardService.MaxRows;
    }

    void OnListScrolled(Vector2 unused)
    {
        if (pool == null) return;
        BindWindow();
        float y = rows.anchoredPosition.y;
        // Near the end of what is loaded (and the player has really scrolled): the next page.
        if (y > 1f && y + ListHeight >= rows.sizeDelta.y - 2f * RowStep) RequestMore();
    }

    // Every pooled view shows the row of its window position: row i lives in view i % pool.Length.
    void BindWindow()
    {
        int n = pagedEntries.Count;
        int first = Mathf.Max(0, Mathf.FloorToInt(rows.anchoredPosition.y / RowStep));
        int last = Mathf.Min(n - 1, first + pool.Length - 1);
        for (int i = first; i <= last; i++)
        {
            var view = pool[i % pool.Length];
            if (view.index != i) BindView(view, i);
        }
    }

    void BindView(RowView v, int i)
    {
        var e = pagedEntries[i];
        bool mine = e.isLocalPlayer;
        if (!TryRefill(v, e, mine))
        {
            // Another shape (no ship, no platform mark ...) or a first use: a fresh view in its place.
            if (v.rt != null) { v.rt.gameObject.SetActive(false); Destroy(v.rt.gameObject); }
            v.rt = Place(rows, "Row" + i, 0f, i * RowStep, Inner, RowHeight);
            int before = shipImages.Count;
            Row(v.rt, e, pagedBoard, mine, false);
            Capture(v, e, before);
        }
        v.index = i;
        v.rt.name = "Row" + i;
        v.rt.anchoredPosition = new Vector2(0f, -i * RowStep - RowHeight * .5f);
        shipDrawing = -1;   // the next frame swaps the idle flipbook onto the refilled ship
    }

    // The shape of a main-board row: what the entry has decides which children exist.
    static void Shape(ref LeaderboardEntry e, out bool hasShip, out bool hasMark, out bool hasRow, out bool hasBadge, out bool hasAge)
    {
        hasShip = ShipHullArt.Has(e.startShip);
        hasMark = PlatformMark.For(e.platform) != null;
        hasRow = e.rank > 0 || e.value != 0;
        hasBadge = hasRow && PastSeason(e);
        hasAge = hasRow && LeaderboardAge.Label(e.ActivityMs) != null;
    }

    // The age chip fits the run line of a name column this wide (panel units).
    public static bool AgeFits(float nameWidth) { return nameWidth >= RunLineAgeLeft + RunLineAgeWidth; }

    // A shared row written in an earlier season than the one viewed (the live board season by default): it shows the
    // season badge ("S2", or "S1"). The live view holds a player's older row until they play the live season, so the badge
    // shows there too, and in the S2 archive view (its Season 1 rows).
    public static bool PastSeason(LeaderboardEntry e, int season = SeasonConfig.BoardSeason) { return e.season > 0 && e.season < season; }

    // Finds the children of a freshly built row so a later refill needs no lookups.
    void Capture(RowView v, LeaderboardEntry e, int shipsBefore)
    {
        bool hasShip, hasMark, hasRow, hasBadge, hasAge;
        Shape(ref e, out hasShip, out hasMark, out hasRow, out hasBadge, out hasAge);
        v.hasShip = hasShip; v.hasMark = hasMark; v.hasRow = hasRow; v.hasBadge = hasBadge; v.hasAge = hasAge;
        var rt = v.rt;
        v.plate = rt.GetComponent<CelShape>();
        v.rank = rt.Find("Rank").GetComponent<Text>();
        v.name = rt.Find("Name").GetComponent<Text>();
        var shipT = rt.Find("Ship"); v.ship = shipT != null ? shipT.GetComponent<Image>() : null;
        var noneT = rt.Find("ShipNone"); v.shipNone = noneT != null ? noneT.GetComponent<Text>() : null;
        var markT = rt.Find("Platform"); v.mark = markT != null ? markT.GetComponent<Image>() : null;
        var badgeT = rt.Find("Season/Label"); v.badge = badgeT != null ? badgeT.GetComponent<Text>() : null;
        var ageT = rt.Find("Age"); v.age = ageT != null ? ageT.Find("Label").GetComponent<Text>() : null;
        v.agePlate = ageT != null ? ageT.GetComponent<CelShape>() : null;
        // A built row adds its ship to the animated list; a view keeps one slot there for its whole life.
        if (shipImages.Count > shipsBefore)
        {
            var img = shipImages[shipsBefore]; int id = shipIds[shipsBefore], skin = shipSkins[shipsBefore];
            shipImages.RemoveRange(shipsBefore, shipImages.Count - shipsBefore);
            shipIds.RemoveRange(shipsBefore, shipIds.Count - shipsBefore);
            shipSkins.RemoveRange(shipsBefore, shipSkins.Count - shipsBefore);
            if (v.shipSlot < 0) { v.shipSlot = shipImages.Count; shipImages.Add(img); shipIds.Add(id); shipSkins.Add(skin); }
            else { shipImages[v.shipSlot] = img; shipIds[v.shipSlot] = id; shipSkins[v.shipSlot] = skin; }
        }
        else if (v.shipSlot >= 0) shipImages[v.shipSlot] = null;
        if (!hasRow) return;
        var h = rt.Find("Hearts"); v.heart = h.Find("Glyph").GetComponent<Image>(); v.hearts = h.Find("Count").GetComponent<Text>();
        var p = rt.Find("Pauses"); v.pauses = p.Find("Count").GetComponent<Text>();
        v.bar0 = p.Find("Glyph/Bar0").GetComponent<Image>(); v.bar1 = p.Find("Glyph/Bar1").GetComponent<Image>();
        int n = mainColumns.Count;
        v.cells = new Text[n];
        for (int c = 0; c < n; c++) v.cells[c] = rt.Find("Cell_" + mainColumns[c].id).GetComponent<Text>();
    }

    // Re-fills a view in place when the entry has the view's shape; false means build a new one. Mirrors Row().
    bool TryRefill(RowView v, LeaderboardEntry e, bool mine)
    {
        if (v.rt == null) return false;
        bool hasShip, hasMark, hasRow, hasBadge, hasAge;
        Shape(ref e, out hasShip, out hasMark, out hasRow, out hasBadge, out hasAge);
        if (hasShip != v.hasShip || hasMark != v.hasMark || hasRow != v.hasRow || hasBadge != v.hasBadge || hasAge != v.hasAge) return false;
        if (hasAge && v.age != null) FillAge(v.agePlate, v.age, LeaderboardAge.Label(e.ActivityMs), mine);
        if (hasBadge && v.badge != null) v.badge.text = SeasonConfig.SeasonTag(e.season);
        v.plate.SetFill(mine ? TagPalette.InfoDeep : AkiraPalette.Card);
        FitRank(v.rank, e.rank);
        v.rank.color = mine ? AkiraPalette.Bone : AkiraPalette.Amber;
        if (hasShip)
        {
            v.ship.sprite = ShipHullArt.Get(e.startShip, e.startSkin, 0, 0);
            if (v.shipSlot >= 0) { shipIds[v.shipSlot] = e.startShip; shipSkins[v.shipSlot] = e.startSkin; }
        }
        else if (hasRow && v.shipNone != null) v.shipNone.color = mine ? AkiraPalette.Bone : AkiraPalette.Muted;
        float markRoom = 0f;
        if (hasMark) { v.mark.sprite = PlatformMark.For(e.platform); markRoom = MarkRoom(hasRow, MainNameWidth); }
        string who = string.IsNullOrEmpty(e.playerName) ? "PILOT" : e.playerName.ToUpperInvariant();
        FitName(v.name, who, MainNameWidth - markRoom - 4f, LayoutScale);
        if (!hasRow) return true;
        int hearts = e.startHearts > 0 ? e.startHearts : -1;
        int pauses = e.hasPauses ? Mathf.Clamp(e.pauses, 0, LeaderboardRunTag.MostPauses) : -1;
        Color numColor = mine ? AkiraPalette.Bone : AkiraPalette.Amber;
        v.heart.color = mine ? HeartOnRed : Color.white;
        FillCount(v.hearts, hearts, RunLineHeartsWidth, numColor, mine);
        Color barColor = pauses >= 0 ? numColor : (mine ? AkiraPalette.Bone : AkiraPalette.Muted);
        v.bar0.color = barColor;
        v.bar1.color = barColor;
        FillCount(v.pauses, pauses, RunLinePausesWidth, numColor, mine);
        for (int c = 0; c < v.cells.Length; c++)
        {
            var col = mainColumns[c];
            FillCell(v.cells[c], col, e, pagedBoard != null && col.id == pagedBoard.id, mine);
        }
        return true;
    }

    void RequestMore()
    {
        if (shared == null || !moreAvail || moreLoading || pagedEntries.Count == 0) return;
        if (Time.unscaledTime < moreRetryAt) return;
        moreLoading = true;
        if (footer != null) footer.text = FooterMessage(null);
        int token = request;
        int start = pagedEntries.Count + 1;
        int asked = Mathf.Min(SharedLeaderboardService.PageRows, SharedLeaderboardService.MaxRows - pagedEntries.Count);
        string boardId = SelectedBoard;
        shared.LoadMore(TableOf(boardId), ColumnOf(boardId), SharedCursor.From(pagedEntries[pagedEntries.Count - 1]), start, loaded =>
        {
            if (this == null || token != request) return;   // closed, or another tab / reload since
            moreLoading = false;
            var page = loaded != null ? loaded.page : null;
            if (page == null || !page.Ok)
            {
                moreRetryAt = Time.unscaledTime + 5f;   // try again on a later scroll, not in a loop
                if (footer != null) footer.text = FooterMessage("COULDN'T LOAD MORE");
                return;
            }
            foreach (var e in page.entries)
            {
                if (pagedEntries.Count >= SharedLeaderboardService.MaxRows) break;
                if (!pagedIds.Add(e.playerId ?? "#" + pagedEntries.Count)) continue;   // a player who moved up a page meanwhile
                var row = e;
                row.rank = pagedEntries.Count + 1;
                pagedEntries.Add(row);
            }
            moreAvail = page.entries.Count >= asked && pagedEntries.Count < SharedLeaderboardService.MaxRows;
            Relayout();
            BindWindow();
        });
    }

    void Row(RectTransform rt, LeaderboardEntry e, LeaderboardBoard board, bool mine, bool own)
    {
        var shape = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, mine ? TagPalette.InfoDeep : AkiraPalette.Card,
                                 own ? 4f : 3f).Cuts(false, true, false, true);
        shape.cut = 12f;
        if (own) shape.Shadow(AkiraPalette.Ink, new Vector2(6f, -6f));

        Color rankColor = mine ? AkiraPalette.Bone : AkiraPalette.Amber;
        Color nameColor = AkiraPalette.Bone;
        Color valueColor = mine ? AkiraPalette.Bone : AkiraPalette.Cyan;

        var rank = Child(rt, "Rank");
        Anchor(rank, RankLeft, RankWidth);
        FitRank(Label(rank, "#--", RankSize, rankColor, TextAnchor.MiddleLeft, 2.5f, ValueMinSize), e.rank);

        if (ShipHullArt.Has(e.startShip))
        {
            var ship = Child(rt, "Ship");
            Anchor(ship, ShipLeft, ShipWidth);
            var image = ship.gameObject.AddComponent<Image>();
            image.sprite = ShipHullArt.Get(e.startShip, e.startSkin, 0, 0);
            image.preserveAspect = true;
            image.raycastTarget = false;
            shipImages.Add(image);
            shipIds.Add(e.startShip);
            shipSkins.Add(e.startSkin);
        }
        bool hasRow = e.rank > 0 || e.value != 0;   // the "no score yet" own row has nothing to show but its name
        if (hasRow && !ShipHullArt.Has(e.startShip))
        {
            var none = Child(rt, "ShipNone");
            Anchor(none, ShipLeft, ShipWidth);
            Label(none, Dash, 22, mine ? AkiraPalette.Bone : AkiraPalette.Muted, TextAnchor.MiddleCenter, 2f, ValueMinSize);
        }
        if (hasRow && PastSeason(e)) SeasonBadge(rt, e.season);

        bool boosted = board != null && board.poweredUpOnly;
        float nameWidth = boosted ? BoostedNameWidth : MainNameWidth;
        var name = Child(rt, "Name");
        float markRoom = 0f;
        var markSprite = PlatformMark.For(e.platform);
        if (markSprite != null)
        {
            // Shared board: the robot / apple mark sits before the name and takes its room from the name column.
            // A name column too narrow to spare it (a small phone) puts the mark on the run line instead (MarkRoom).
            var mark = Child(rt, "Platform");
            markRoom = MarkRoom(hasRow, nameWidth);
            bool onRunLine = hasRow && markRoom == 0f;
            float markY = onRunLine ? NameBand * .5f : hasRow ? (NameBand + 1f) * .5f : .5f;   // level with its line
            float markSize = onRunLine ? RunLineMarkUnits : PlatformMark.Units;
            mark.anchorMin = new Vector2(0f, markY);
            mark.anchorMax = new Vector2(0f, markY);
            mark.pivot = new Vector2(0f, .5f);
            mark.sizeDelta = new Vector2(markSize, markSize);
            mark.anchoredPosition = new Vector2(onRunLine ? NameLeft + RunLineAgeLeft : NameLeft, 0f);
            var markImage = mark.gameObject.AddComponent<Image>();
            markImage.sprite = markSprite;
            markImage.preserveAspect = true;
            markImage.raycastTarget = false;
        }
        Anchor(name, NameLeft + markRoom, nameWidth - markRoom);
        if (hasRow) { name.anchorMin = new Vector2(0f, NameBand); name.anchorMax = new Vector2(0f, 1f); }
        string who = string.IsNullOrEmpty(e.playerName) ? "PILOT" : e.playerName.ToUpperInvariant();
        var nameText = Label(name, who, NameSize, nameColor, TextAnchor.MiddleLeft, 2.5f);
        float nameRoom = nameWidth - markRoom - 4f;
        // The own row's "YOU" goes first when the name would be cut for it: the red plate and YOUR RANK already say whose row it is.
        if (own && e.rank > 0)
        {
            FitName(nameText, YouPrefix + who, nameRoom, LayoutScale);
            if (nameText.text.EndsWith(Ellipsis)) FitName(nameText, who, nameRoom, LayoutScale);
        }
        else FitName(nameText, who, nameRoom, LayoutScale);

        if (hasRow) RunLine(rt, e, mine, nameWidth);

        if (!boosted)
        {
            // The main tab: the offered columns (SCORE, DUST, WORLDS); hearts and pauses ride on the run line under the name.
            // A row with nothing to show (the "no score yet" own row) draws no cells.
            if (hasRow) MainCells(rt, e, board, mine);
            return;
        }

        // Star dust and worlds of the player's best powered-up run, from its score tag; blank without one.
        if (e.hasRunStats && e.starDustHundredths >= 0 && e.worlds >= 0)
        {
            var stats = Child(rt, "Stats");
            Anchor(stats, NameLeft + nameWidth + 2f, StatsWidth - 4f);
            var statsText = Label(stats, "DUST " + Compact(e.starDustHundredths / 100) + "\nWORLDS " + Mathf.Min(e.worlds, 99),
                                  StatsSize, AkiraPalette.Amber, TextAnchor.MiddleLeft, 2f, ValueMinSize);
            statsText.lineSpacing = .9f;
            FitText(statsText, StatsSize, ValueMinSize, StatsWidth - FitMargin);
        }

        if (e.rank > 0 || e.value != 0)
        {
            var value = Child(rt, "Value");
            bool hasPowerUps = e.hasRunStats && LeaderboardRunTag.PowerUpShort(e.powerUps).Length > 0;
            value.anchorMin = new Vector2(1f, hasPowerUps ? .38f : 0f);
            value.anchorMax = new Vector2(1f, 1f);
            value.pivot = new Vector2(1f, .5f);
            float valueWidth = BoostedValueWidth;
            value.sizeDelta = new Vector2(valueWidth, 0f);
            value.anchoredPosition = new Vector2(-ValueInset, 0f);
            string shown = board.Format(e.value, e.season);   // (a Season 2 row reads at 7 worlds a pass)
            int valueSize = hasPowerUps ? 26 : 30;
            var valueText = Label(value, shown, valueSize, valueColor, TextAnchor.MiddleRight, 3f, ValueMinSize);
            FitText(valueText, valueSize, ValueMinSize, valueWidth);
            if (hasPowerUps)
            {
                var used = Child(rt, "PowerUps");
                used.anchorMin = new Vector2(1f, 0f);
                used.anchorMax = new Vector2(1f, .4f);
                used.pivot = new Vector2(1f, .5f);
                used.sizeDelta = new Vector2(valueWidth - 8f, 0f);
                used.anchoredPosition = new Vector2(-ValueInset - 8f, 0f);   // clear of the italic overhang and the ink stroke
                PowerIcons(used, e.powerUps, mine);
            }
        }
    }

    // The past-season badge: a violet plate with ink, "S1" in bone, over the ship cell's lower-right corner so it takes
    // no width from the name (the narrowest name column has none to spare).
    void SeasonBadge(RectTransform row, int season)
    {
        var rt = Child(row, "Season");
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.sizeDelta = new Vector2(SeasonBadgeWidth, SeasonBadgeHeight);
        rt.anchoredPosition = new Vector2(ShipLeft + ShipWidth + 4f, 1f);
        SeasonPlate(font, rt, season);
    }

    // The badge's plate and "S1" label inside `rt` (also the full-screen board's badge).
    internal static void SeasonPlate(Font font, RectTransform rt, int season)
    {
        var plate = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, AkiraPalette.Violet, 2f);
        plate.cut = 6f;
        var label = Child(rt, "Label");
        Stretch(label);
        var text = LabelWith(font, label, SeasonConfig.SeasonTag(season), SeasonBadgeSize, AkiraPalette.Bone, TextAnchor.MiddleCenter, 1.5f, SeasonBadgeSize);
        text.resizeTextForBestFit = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
    }

    const float PowerIconSize = 20f, PowerIconGap = 3f;

    // One small point-filtered icon per booster used (HUD order), right-aligned; no text. If an icon is missing from
    // Resources the short text stands in, so a row never shows empty.
    void PowerIcons(RectTransform used, int powerUps, bool mine)
    {
        var names = LeaderboardRunTag.PowerUpIcons(powerUps);
        // (any icon without art, the Rez's until it is ordered: the whole row reads as text, and nothing is built twice)
        bool allArt = true;
        for (int i = 0; i < names.Length; i++) allArt &= ShopIconArt.Get(names[i]) != null;
        for (int i = 0; i < names.Length; i++)
        {
            var sprite = ShopIconArt.Get(names[i]);
            if (!allArt)
            {
                for (int k = used.childCount - 1; k >= 0; k--) Object.Destroy(used.GetChild(k).gameObject);
                var usedText = Label(used, LeaderboardRunTag.PowerUpShort(powerUps), StatsSize, mine ? AkiraPalette.Bone : AkiraPalette.Amber,
                                     TextAnchor.MiddleRight, 2f, ValueMinSize);
                FitText(usedText, StatsSize, ValueMinSize, used.sizeDelta.x - FitMargin);
                usedText.horizontalOverflow = HorizontalWrapMode.Wrap;
                return;
            }
            var icon = Child(used, "Icon" + i);
            icon.anchorMin = icon.anchorMax = new Vector2(1f, .5f);
            icon.pivot = new Vector2(1f, .5f);
            icon.sizeDelta = new Vector2(PowerIconSize, PowerIconSize);
            icon.anchoredPosition = new Vector2(-(names.Length - 1 - i) * (PowerIconSize + PowerIconGap), 0f);   // children stay in HUD order, laid out from the right
            var img = icon.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }
    }

    // The run line under the name: "Hearts" (heart glyph + the start hearts) and "Pauses" (two bars + the pauses left at the end).
    // A value the entry does not carry (an old score, a store with no tag) shows a dash.
    void RunLine(RectTransform rt, LeaderboardEntry e, bool mine, float nameWidth)
    {
        float left = NameLeft;
        int hearts = e.startHearts > 0 ? e.startHearts : -1;
        int pauses = e.hasPauses ? Mathf.Clamp(e.pauses, 0, LeaderboardRunTag.MostPauses) : -1;
        Color numColor = mine ? AkiraPalette.Bone : AkiraPalette.Amber;

        var h = RunSlot(rt, "Hearts", left + RunLineHeartsLeft, RunLineHeartsWidth);
        var heart = Child(h, "Glyph");
        GlyphBox(heart);
        var heartImage = heart.gameObject.AddComponent<Image>();
        heartImage.sprite = Resources.Load<Sprite>(ShipLivesIndicator.HeartSpritePath);
        heartImage.preserveAspect = true;
        heartImage.raycastTarget = false;
        heartImage.color = mine ? HeartOnRed : Color.white;   // the red heart vanishes on the red own row; rows are rebuilt each render so it never sticks
        RunCount(h, hearts, RunLineHeartsWidth, numColor, mine);

        var p = RunSlot(rt, "Pauses", left + RunLinePausesLeft, RunLinePausesWidth);
        var glyph = Child(p, "Glyph");
        GlyphBox(glyph);
        for (int i = 0; i < 2; i++)
        {
            var bar = Child(glyph, "Bar" + i);
            bar.anchorMin = bar.anchorMax = new Vector2(0f, .5f);
            bar.pivot = new Vector2(0f, .5f);
            bar.sizeDelta = new Vector2(4f, RunLineGlyph - 2f);
            bar.anchoredPosition = new Vector2(2f + i * 7f, 0f);
            var img = bar.gameObject.AddComponent<Image>();
            img.color = pauses >= 0 ? numColor : (mine ? AkiraPalette.Bone : AkiraPalette.Muted);
            img.raycastTarget = false;
        }
        RunCount(p, pauses, RunLinePausesWidth, numColor, mine);

        string age = LeaderboardAge.Label(e.ActivityMs);
        if (age != null && AgeFits(nameWidth)) AgeChip(rt, age, mine);
    }

    // The age chip (the player's last login, VIEW ALL's "SEEN 3D": no room for the word here): a small chamfered plate in the row's own muted tones, the label in muted type ("3D"), lit cyan for
    // a player seen in the last 24 hours ("TODAY"). Vertically centred on the run line, after the pauses slot.
    void AgeChip(RectTransform row, string label, bool mine)
    {
        var rt = Child(row, "Age");
        float y = NameBand * .5f;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, y);
        rt.pivot = new Vector2(0f, .5f);
        rt.sizeDelta = new Vector2(RunLineAgeWidth, RunLineAgeHeight);
        rt.anchoredPosition = new Vector2(NameLeft + RunLineAgeLeft, 0f);
        var plate = CelShape.Add(rt.gameObject, CelShape.Kind.Chamfer, AkiraPalette.Indigo0, 2f);
        plate.cut = 5f;
        var text = Child(rt, "Label");
        Stretch(text);
        var t = Label(text, label, RunLineAgeSize, AkiraPalette.Muted, TextAnchor.MiddleCenter, 1.5f, RunLineAgeSize);
        t.resizeTextForBestFit = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        FillAge(plate, t, label, mine);
    }

    // The chip's text and tones; shared by a new row and a recycled one.
    static void FillAge(CelShape plate, Text text, string label, bool mine)
    {
        text.text = label;
        bool fresh = label == LeaderboardAge.Today;
        text.color = mine ? AkiraPalette.Bone : fresh ? AkiraPalette.Cyan : AkiraPalette.Muted;
        if (plate != null) plate.SetFill(mine ? AkiraPalette.Card : AkiraPalette.Indigo0);
    }

    RectTransform RunSlot(RectTransform rt, string name, float left, float width)
    {
        var slot = Child(rt, name);
        slot.anchorMin = new Vector2(0f, 0f);
        slot.anchorMax = new Vector2(0f, NameBand);
        slot.pivot = new Vector2(0f, .5f);
        slot.sizeDelta = new Vector2(width, 0f);
        slot.anchoredPosition = new Vector2(left, 0f);
        return slot;
    }

    static void GlyphBox(RectTransform glyph)
    {
        glyph.anchorMin = glyph.anchorMax = new Vector2(0f, .5f);
        glyph.pivot = new Vector2(0f, .5f);
        glyph.sizeDelta = new Vector2(RunLineGlyph, RunLineGlyph);
        glyph.anchoredPosition = Vector2.zero;
    }

    void RunCount(RectTransform slot, int value, float width, Color color, bool mine)
    {
        var count = Child(slot, "Count");
        float x = RunLineGlyph + 2f;
        count.anchorMin = new Vector2(0f, 0f);
        count.anchorMax = new Vector2(0f, 1f);
        count.pivot = new Vector2(0f, .5f);
        count.sizeDelta = new Vector2(width - x, 0f);
        count.anchoredPosition = new Vector2(x, 0f);
        var text = Label(count, Dash, RunLineSize, Color.white, TextAnchor.MiddleLeft, 2f, ValueMinSize);
        text.alignByGeometry = true;   // a slanted "4" leans left of its first advance, past the glyph slot's edge
        FillCount(text, value, width, color, mine);
    }

    // The number (or dash) of a run-line slot: shared by a new row and a recycled one.
    void FillCount(Text text, int value, float width, Color color, bool mine)
    {
        text.text = value >= 0 ? value.ToString() : Dash;
        text.color = value >= 0 ? color : (mine ? AkiraPalette.Bone : AkiraPalette.Muted);
        FitText(text, RunLineSize, ValueMinSize, width - (RunLineGlyph + 2f) - 2f);
    }

    // The row's number cells on the main tab, one per offered column ("Cell_<board id>"). The column being sorted shows the
    // board's own value (its real rank's value); the others come from the row's score tag, or a dash when the row has none.
    void MainCells(RectTransform rt, LeaderboardEntry e, LeaderboardBoard sortedBoard, bool mine)
    {
        int n = mainColumns.Count;
        for (int i = 0; i < n; i++)
        {
            var col = mainColumns[i];
            bool sorted = sortedBoard != null && col.id == sortedBoard.id;
            var cell = Child(rt, "Cell_" + col.id);
            cell.anchorMin = new Vector2(1f, 0f);
            cell.anchorMax = new Vector2(1f, 1f);
            cell.pivot = new Vector2(1f, .5f);
            float width = ColWidth - 8f;
            cell.sizeDelta = new Vector2(width, 0f);
            cell.anchoredPosition = new Vector2(-ValueInset - (n - 1 - i) * ColWidth - 4f, 0f);
            int size = sorted ? SortedCellSize : OtherCellSize;
            FillCell(Label(cell, Dash, size, Color.white, TextAnchor.MiddleRight, sorted ? 3f : 2f, ValueMinSize), col, e, sorted, mine);
        }
    }

    // One number cell's text, colour and fit; shared by a new row and a recycled one.
    void FillCell(Text text, LeaderboardBoard col, LeaderboardEntry e, bool sorted, bool mine)
    {
        string full, compact;
        CellText(col, e, sorted, out full, out compact);
        float width = ColWidth - 8f;
        int size = sorted ? SortedCellSize : OtherCellSize;
        text.text = full;
        text.color = full == Dash ? (mine ? AkiraPalette.Bone : AkiraPalette.Muted)
                   : sorted ? (mine ? AkiraPalette.Bone : AkiraPalette.Cyan)
                   : (mine ? AkiraPalette.Bone : AkiraPalette.Amber);
        FitText(text, size, ValueMinSize, width - FitMargin);
        // The full number does not fit even at the 16-unit floor (a long score): the compact form (1.2M) does.
        if (compact != full && MeasuredWidth(text, LayoutScale, false) > width - FitMargin)
        {
            text.text = compact;
            FitText(text, size, ValueMinSize, width - FitMargin);
        }
    }

    // One cell's text: the full form and the compact form (the same unless the number can be long).
    static void CellText(LeaderboardBoard col, LeaderboardEntry e, bool sorted, out string full, out string compact)
    {
        full = compact = Dash;
        switch (col.id)
        {
            case LeaderboardBoards.TopScore:
                // a shared row can have no known score (0): a dash, never "0"
                if ((sorted && e.value > 0) || (!sorted && e.hasScore))
                {
                    long v = sorted ? e.value : e.runScore;
                    full = LeaderboardBoards.FormatScore(v);
                    compact = Compact(v);
                }
                break;
            case LeaderboardBoards.RunStarDust:
                // star dust in hundredths, shown whole and compact like the Power-Ups rows
                if ((sorted && e.value > 0) || (!sorted && e.hasRunStats && e.starDustHundredths >= 0))
                    full = compact = Compact((sorted ? e.value : e.starDustHundredths) / 100L);
                break;
            case LeaderboardBoards.FurthestWorld:
                if (sorted || (e.hasRunStats && e.worlds >= 0))
                {
                    long n = System.Math.Max(0L, sorted ? e.value : (long)e.worlds);
                    full = n.ToString();
                    compact = Compact(n);   // the store caps worlds at 9999; the compact form is only a net for an absurd value
                }
                break;
            default:
                if (sorted) full = compact = col.Format(e.value);
                break;
        }
    }

    // A number in five characters at most: 999 as is, then three significant figures with K / M / B / T (1.23K, 12.3K, 123K,
    // 1.5M, 9.99B), trailing zeros dropped (1K, 12K). Cut down, never rounded up: a board never shows more than was scored,
    // and two close scores (9,999,999,999 and 9,991,000,000) still read apart (9.99B, 9.99B is the worst case, not 9999M).
    public static string Compact(long v)
    {
        if (v < 1000L) return System.Math.Max(0L, v).ToString();
        string[] units = { "K", "M", "B", "T" };
        long scale = 1000L;
        int u = 0;
        while (u < units.Length - 1 && v >= scale * 1000L) { scale *= 1000L; u++; }
        long whole = v / scale;
        int decimals = whole >= 100L ? 0 : whole >= 10L ? 1 : 2;
        long step = scale;
        for (int i = 0; i < decimals; i++) step /= 10L;
        long digits = v / step;   // the significant figures, cut down
        string s = digits.ToString();
        if (decimals > 0)
        {
            string frac = s.Substring(s.Length - decimals).TrimEnd('0');
            s = s.Substring(0, s.Length - decimals) + (frac.Length > 0 ? "." + frac : "");
        }
        return s + units[u];
    }

    // ---- the rank column ----
    //
    // Ranks are whole while they fit the column at the 16 floor or more ("#1" .. "#9999" at 26 shrinking to 16); then the
    // "#" goes ("99996"); then the number is abbreviated ("99.9K", "1.23M"). Never wrapped, never under the floor, never
    // into the ship cell (a 6-digit own rank used to shrink to 13 units and wrap onto two lines).
    const float RankLeft = 14f;
    const int RankSize = 26;
    public const string YouPrefix = "YOU  ";

    public static string[] RankForms(int rank)
    {
        if (rank <= 0) return new[] { "#--" };
        string n = rank.ToString();
        return new[] { "#" + n, n, Compact(rank) };
    }

    void FitRank(Text text, int rank)
    {
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        float width = RankWidth - 2f;   // the bold italic leans past its last advance; the ship cell starts 2 units on
        var forms = RankForms(rank);
        // The form is picked on the widest digits ("0") and unit (M), so it depends on the number of digits only: the
        // ranks of one column all keep or all drop their "#" (#9991 and 9992 would otherwise sit under each other).
        string form = forms[forms.Length - 1];
        for (int i = 0; i < forms.Length; i++)
        {
            text.text = WidestGlyphs(forms[i]);
            FitText(text, RankSize, ValueMinSize, width);
            if (MeasuredWidth(text, LayoutScale, false) <= width) { form = forms[i]; break; }
        }
        text.text = form;
        FitText(text, RankSize, ValueMinSize, width);
        OneSizeText.FitNow(text);
    }

    static string WidestGlyphs(string s)
    {
        var c = s.ToCharArray();
        for (int i = 0; i < c.Length; i++)
            c[i] = char.IsDigit(c[i]) ? '0' : char.IsLetter(c[i]) ? 'M' : c[i];
        return new string(c);
    }

    // How much of the name line a row's platform mark takes: PlatformMark.Reserve before the name -- or none when the name
    // column has no room for the age chip (a small phone): the mark then sits on the run line in the chip's place, and
    // the name keeps those 28 units (about two characters).
    const float RunLineMarkUnits = 20f;
    public static float MarkRoom(bool hasRow, float nameWidth)
    {
        bool runLine = hasRow && !AgeFits(nameWidth) && nameWidth >= RunLineAgeLeft + RunLineMarkUnits + 4f;
        return runLine ? 0f : PlatformMark.Reserve;
    }

    // `text` at `size`, one unit at a time down to `min` until its widest line fits `width` (never smaller, never cut).
    void FitText(Text text, int size, int min, float width)
    {
        text.resizeTextForBestFit = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        float scale = LayoutScale;
        for (; size > min; size--)
        {
            text.fontSize = size;
            if (MeasuredWidth(text, scale, false) <= width) return;
        }
        text.fontSize = min;
    }

    // The board's description (or the native note) under the tabs: one line at 20, shrinking to ValueMinSize; one too
    // long even then (a long description on a narrow panel) wraps onto a second line at ValueMinSize, inside the fit
    // margin, its box growing down into the sort headers' band, which only the MAIN tab shows (and its note is one line).
    void FitDescription()
    {
        var text = descriptionText;
        var rt = text.rectTransform;
        text.lineSpacing = 1f;
        text.alignByGeometry = true;   // the italic's descender leans left of the first advance: keep it inside the box
        rt.sizeDelta = new Vector2(Inner, DescriptionHeight);
        rt.anchoredPosition = new Vector2(0f, -DescriptionTop - DescriptionHeight * .5f);
        FitText(text, 20, ValueMinSize, Inner - FitMargin);
        if (MeasuredWidth(text, LayoutScale, false) <= Inner - FitMargin) return;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.lineSpacing = .9f;
        float w = Inner - FitMargin;
        rt.sizeDelta = new Vector2(w, DescriptionHeight);
        float h = Mathf.Max(DescriptionHeight, Mathf.Ceil(text.preferredHeight) + 4f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(-(Inner - w) * .5f, -DescriptionTop - h * .5f);   // the left edge stays put
    }

    // The scale the panel is laid out at. The canvas takes it from the scaler a frame later (CanvasScaler.Update), so
    // text measured while a row is built would otherwise be measured at the previous scale.
    float LayoutScale { get { return AppliedLayout.scale; } }

    static readonly TextGenerator measureGen = new TextGenerator();
    static bool fontRebuilt;
    static void OnFontRebuilt(Font f) { fontRebuilt = true; }

    // How wide `text` draws at its current text and size, in its own units, measured with a generator of its own at
    // `scale` (<= 0: the canvas's current one). Measured again when the measuring put new glyphs in the font's texture
    // and that rebuilt it: a line measured across a rebuild comes out far too narrow (a long CJK name read as fitting
    // whole). `ink`: the drawn glyphs' right edge from the box's left when wider than the advance -- the type is bold
    // italic, and its slant leans past the last advance (more for a fallback font's synthesised italic).
    static float MeasuredWidth(Text text, float scale, bool ink)
    {
        if (text.font == null || string.IsNullOrEmpty(text.text)) return text.preferredWidth;
        var rt = text.rectTransform;
        // The advance as Text.preferredWidth takes it (no extents: the line's own width), the ink laid out in the box.
        var advance = MeasureSettings(text, Vector2.zero, scale);
        float unitsPerPixel = 1f / Mathf.Max(advance.scaleFactor, .0001f);
        float width = MeasurePopulate(text.text, advance).rectExtents.width * unitsPerPixel;
        if (!ink) return width;
        var verts = MeasurePopulate(text.text, MeasureSettings(text, rt.rect.size, scale)).verts;
        float right = float.MinValue;
        for (int i = 0; i + 3 < verts.Count; i += 4)
        {
            Vector3 a = verts[i].position, c = verts[i + 2].position;
            if (Mathf.Approximately(a.x, c.x) || Mathf.Approximately(a.y, c.y)) continue;   // whitespace
            for (int k = 0; k < 4; k++) right = Mathf.Max(right, verts[i + k].position.x);
        }
        if (right == float.MinValue) return width;
        return Mathf.Max(width, right * unitsPerPixel - rt.rect.xMin);
    }

    static TextGenerationSettings MeasureSettings(Text text, Vector2 extents, float scale)
    {
        var settings = text.GetGenerationSettings(extents);
        if (scale > 0f && text.font.dynamic) settings.scaleFactor = scale;
        settings.horizontalOverflow = HorizontalWrapMode.Overflow;
        settings.verticalOverflow = VerticalWrapMode.Overflow;
        settings.resizeTextForBestFit = false;
        settings.updateBounds = true;   // rectExtents is the laid-out line only with this (TextGenerator.GetPreferredWidth sets it too)
        return settings;
    }

    // measureGen laid out afresh, again while the font's texture rebuilt under it.
    static TextGenerator MeasurePopulate(string s, TextGenerationSettings settings)
    {
        Font.textureRebuilt -= OnFontRebuilt;
        Font.textureRebuilt += OnFontRebuilt;
        try
        {
            for (int pass = 0; pass < 3; pass++)
            {
                fontRebuilt = false;
                measureGen.Invalidate();
                measureGen.Populate(s, settings);
                if (!fontRebuilt) break;
            }
        }
        finally { Font.textureRebuilt -= OnFontRebuilt; }
        return measureGen;
    }

    // One line at NameSize .. NameMinSize; a name too long even at the
    // smallest keeps as many characters as fit, then "...". Measured with the
    // font itself (wide glyphs, any script), once, when the row is built.
    public static void FitName(Text text, string full, float width, float scale = 0f)
    {
        text.resizeTextForBestFit = false;
        // Lined up by the glyphs, not the first advance: bold italic leans the part of a glyph below the baseline left of
        // its origin, so a name would start a pixel outside its column.
        text.alignByGeometry = true;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.text = full;
        for (int size = NameSize; size >= NameMinSize; size -= 2)
        {
            text.fontSize = size;
            if (MeasuredWidth(text, scale, true) <= width) { PinSize(text, size); return; }
        }
        text.fontSize = NameMinSize;
        int lo = 0, hi = full.Length;   // longest prefix that fits with the ellipsis
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            text.text = Cut(full, mid);
            if (MeasuredWidth(text, scale, true) <= width) lo = mid; else hi = mid - 1;
        }
        text.text = Cut(full, lo);
        PinSize(text, NameMinSize);
    }

    // The size FitName settled on is the size drawn: the label's own one-size fit (OneSizeText, which knows nothing of the
    // stroke or the margin) may shrink it further but never grows it back.
    static void PinSize(Text text, int size)
    {
        if (text.GetComponent<OneSizeText>() == null) return;
        text.resizeTextMaxSize = Mathf.Max(text.resizeTextMinSize, size);
        OneSizeText.FitNow(text);
    }

    static string Cut(string s, int n)
    {
        if (n > 0 && n < s.Length && char.IsHighSurrogate(s[n - 1])) n--;   // never split a surrogate pair
        return s.Substring(0, n).TrimEnd() + Ellipsis;
    }
}
