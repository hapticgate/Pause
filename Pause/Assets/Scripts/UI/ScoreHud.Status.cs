using UnityEngine;
using UnityEngine.UI;

// The read-out's STATUS strip: the board shows the hearts and whether the ultimate can fire. It takes over the PAUSES
// row: one row of large icons, each with its count in bold, instead of word labels:
//
//   [heart] 3   [pause] 5   [drone] 2   ULT                 LOOP 2
//
//   heart  the hearts left (ShipLives.Left): the hull hearts' own heart (Vfx/lifeHeart). MAGENTA; it punches as a heart
//          is lost or comes back, and on the last heart it strobes danger-red / bone.
//   pause  the pauses left, as the PAUSES row counted them (PauseSlam.ShownPauses): the PAUSED icon's slanted red bars
//          (PauseIcon: Resources/PauseGlow), not the red atom (the in-world PICKUP's drawing only). The count wears the
//          PAUSES row's own colour (HudStyler) and punches with it.
//   drone  the drones flying (DroneSquad.ActiveCount): the flown ship's own drone drawing (DroneArt), else the dock's
//          drone mark (DockLoadoutArt.Drone; never the ship's roster tile). CYAN.
//   ULT    a lamp, only in PULL BACK: LIT reward gold (punching as it lights) while a charge is banked, else a dim outline.
//
// WHILE FLYING the strip leaves its row and is the slim line at the top of the panel (ScoreHud.Fade).
//
// The PAUSES row stays in the layout (HudStyler and score.cs still write it) but its own word is not drawn (its
// CanvasRenderer alpha is 0): the strip is drawn in its place, as its children, so it punches with the row. The LOOP
// badge stays at the row's right end. No row is added: the board is SCORE, SPEED and this strip, 131 units tall
// (HudStyler.GameReadoutHeight).
//
// NOTHING CLIPS: the strip lives in the board frame's CLEAR inside (BoardClear: HudSkin.BoardClearPx, measured from
// each world's art), ClearMargin in from it on every side (PlaceStrip). Its band is the PAUSES row cut to that area
// (reaching RowReach up into the gap); icons are sized from the band's height (at most PauseIconUnits / IconUnits) and
// centred. ScreenFit (BandChecks) checks every device and world with the widest content against the frame's pixels.
//
// NEVER UNDER 0.9x: FitStrip may shrink the strip (e.g. beside "LOOP 999"), but SizeBoard first makes room, every tick:
//   1. it fits at full size beside the LOOP badge: nothing changes (the board stays 351 x 131);
//   2. else the board WIDENS to the right, up to BoardFree (HudStyler.BoardFreeUnits), if that brings the strip to
//      MinStripScale or more beside the badge; the frame's nine-slice stretches with it;
//   3. else the LOOP badge moves UNDER the board (right-aligned) and the board widens until the strip fits at full
//      size on its row alone (past BoardFree if it must, never into the quick actions).
public partial class ScoreHud
{
    public const string StatusRowName = "StatusStrip";
    public const string HeartsIconName = "HeartsIcon", PausesIconName = "PausesIcon", DronesIconName = "DronesIcon";
    public const string HeartsCountName = "HeartsCount", PausesCountName = "PausesCount", DronesCountName = "DronesCount";
    public const string UltimateLampName = "UltimateReady";
    public const string UltimateLampLabel = "ULT";
    public const string HeartIconPath = "Vfx/lifeHeart";
    public const string PauseIconPath = "Pickups/Atoms/pause_idle_0";   // (the pause PICKUP's drawing: only the fallback here)
    // The pause count's icon: the PAUSED icon's red bars (the first Resources/PauseGlow variant: the drawing the in-run
    // PAUSED icon and the time-stopped hint chip use); the pickup's drawing only if that art were ever missing.
    public static Sprite PauseIcon()
    {
        var glows = PausedOverlayAnim.Glows();
        return glows != null && glows.Length > 0 && glows[0] != null ? glows[0] : Resources.Load<Sprite>(PauseIconPath);
    }
    // The icons' DRAWN height (the art's own padding trimmed: SizeIcon), bigger than the rows' type (19): about the SCORE
    // row's full height. The counts in bold at 21.
    // At most: smaller when the band (the row inside the frame's clear area) is shorter (PauseIconFor / IconFor).
    public const float IconUnits = 24f, PauseIconUnits = 26f, IconGap = 4f, GroupGap = 10f;
    public const float ClearMargin = 3f;   // the strip's gap from the frame's clear inside (bezel pieces included)
    public const float RowReach = 3f;      // how far the band may reach up into the gap over the PAUSES row
    public const float MinStripScale = .9f;   // FitStrip never goes under this: SizeBoard makes room first
    public const float MaxBoardExtra = 160f;  // the most the board widens (units)
    public const float LoopUnderGap = 2f;     // the LOOP badge's glyphs under the frame's painted bottom edge
    public const int CountFontSize = 21;
    public const float LoopClear = 6f;   // the strip keeps this clear of the LOOP badge's glyphs (it shrinks to, never under)
    public const float UltimateDimAlpha = .32f;

    static readonly Color HeartsColour = AkiraPalette.Magenta;
    static readonly Color DronesColour = AkiraPalette.Cyan;
    static readonly Color UltimateLit = TagPalette.Reward;
    static readonly Color UltimateDim = AkiraPalette.WithAlpha(TagPalette.Muted, UltimateDimAlpha);

    RectTransform statusStrip;
    Text pauseRowText;
    Image heartsIcon, pausesIcon, dronesIcon;
    Text heartsText, pausesText, dronesText, ultimateLamp;
    int heartsLeftFor = int.MinValue, heartsMaxFor = int.MinValue, pausesFor = int.MinValue, dronesFor = int.MinValue;
    float heartsPunchAt = -1f, pausesPunchAt = -1f, dronesPunchAt = -1f, ultimateLitAt = -1f;
    CanvasGroup stripGroup;
    Outline heartsEdge, pausesEdge;
    float fit = 1f;   // FitStrip's scale on the row (the line is drawn at full size)
    bool ultimateWasLit, stripDirty;
    string loopFor;
    RectTransform boardPanel, rowsRect;
    float bandFor = -1f;
    float boardBaseWidth = -1f, rowsBaseWidth = -1f, rowsBaseLeft, roomPlanned = -1f;
    bool loopUnder;

    // How much wider the board may grow before the read-out's lane shrinks it (HudStyler sets it as it places the board;
    // 0 until then: widening past it still never runs into the quick actions, it only shrinks the board to fit).
    [System.NonSerialized] public float BoardFree;
    public float BoardBaseWidth { get { return boardBaseWidth; } }
    public float BoardExtra { get { return boardPanel != null && boardBaseWidth > 0f ? boardPanel.rect.width - boardBaseWidth : 0f; } }
    public bool LoopUnderBoard { get { return loopUnder; } }

    // Sources the board reads (tests set worst cases: a run never flies 100 drones).
    public static System.Func<int> DronesSource = () => DroneSquad.ActiveCount;
    public static System.Func<bool> LampShownSource;   // null: UltimateLampShown(the controller's mode)
    public static System.Func<bool> LampReadySource;   // null: UltimateReady(the controller's mode and bank)

    public RectTransform StatusStrip { get { return statusStrip; } }
    public RectTransform BoardPanel { get { return boardPanel; } }
    public Image HeartsIcon { get { return heartsIcon; } }
    public Image PausesIcon { get { return pausesIcon; } }
    public Image DronesIcon { get { return dronesIcon; } }
    public Text HeartsText { get { return heartsText; } }
    public Text PausesText { get { return pausesText; } }
    public Text DronesText { get { return dronesText; } }
    public Text UltimateLamp { get { return ultimateLamp; } }
    public bool UltimateLampLit { get { return ultimateWasLit; } }

    // The hearts' count (pure): the hearts left, never under 0 or over the run's maximum.
    public static string HeartsLabel(int left, int max)
    {
        max = Mathf.Max(0, max);
        return Mathf.Clamp(left, 0, max).ToString();
    }

    // The lamp is drawn: the pilot fires the ultimate (PULL BACK). In AUTO nothing can be fired (pure).
    public static bool UltimateLampShown(bool manual) { return manual; }

    // The lamp is LIT: the ultimate can be fired right now -- fired by the pilot, a charge banked, alive (pure).
    public static bool UltimateReady(bool manual, int banked, bool dead) { return manual && banked > 0 && !dead; }

    // The pauses the board shows (HudStyler's own count for the PAUSES row).
    public static int PausesShown { get { return PauseSlam.ShownPauses(Mathf.Max(0, score.pauseCounter)); } }

    // The drone drawing: the flown ship's own (the drone HUD strip's picture), else the dock's drone mark.
    public static Sprite DroneIconSprite()
    {
        Sprite art = null;
        try { art = DroneArt.Current(ShipId.Equipped(), DroneArt.TierForSlot(0), 0f); }
        catch (System.Exception) { art = null; }
        return art != null ? art : DockLoadoutArt.Drone;
    }

    // Puts the STATUS strip on the PAUSES row (idempotent). No row is added: the board does not grow.
    public static ScoreHud AttachStatusRow(GameObject host, Text speedText)
    {
        var rows = speedText != null ? speedText.transform.parent as RectTransform : null;
        if (rows == null) return null;
        var pauseRow = rows.Find(LoopRowName);
        if (pauseRow == null) return null;   // (no PAUSES row: nothing to draw over)
        var hud = host.GetComponent<ScoreHud>();
        if (hud == null) hud = host.AddComponent<ScoreHud>();
        if (hud.font == null) hud.font = speedText.font;
        hud.pauseRowText = pauseRow.GetComponent<Text>();

        var existing = pauseRow.Find(StatusRowName) as RectTransform;
        if (existing == null)
        {
            var go = new GameObject(StatusRowName, typeof(RectTransform));
            go.transform.SetParent(pauseRow, false);
            go.transform.SetSiblingIndex(0);   // under the LOOP badge
            existing = (RectTransform)go.transform;
            existing.anchorMin = Vector2.zero; existing.anchorMax = Vector2.one;
            existing.offsetMin = existing.offsetMax = Vector2.zero;
        }
        existing.pivot = new Vector2(0f, .5f);   // FitStrip scales about the left end (PlaceStrip sets the offsets)
        hud.statusStrip = existing;
        hud.boardPanel = rows.parent as RectTransform;
        hud.rowsRect = rows;
        hud.bandFor = -1f;
        if (hud.boardBaseWidth < 0f && hud.boardPanel != null)
        {
            hud.boardBaseWidth = hud.boardPanel.rect.width;
            hud.rowsBaseWidth = rows.rect.width;
            hud.rowsBaseLeft = LeftIn(rows, hud.boardPanel);
        }
        hud.heartsIcon = Icon(existing, HeartsIconName, Resources.Load<Sprite>(HeartIconPath), IconUnits);
        hud.heartsText = Count(existing, HeartsCountName, hud.font, HeartsColour);
        hud.pausesIcon = Icon(existing, PausesIconName, PauseIcon(), PauseIconUnits);
        hud.pausesText = Count(existing, PausesCountName, hud.font, Color.white);
        hud.dronesIcon = Icon(existing, DronesIconName, DroneIconSprite(), IconUnits);
        hud.dronesText = Count(existing, DronesCountName, hud.font, DronesColour);
        hud.ultimateLamp = Count(existing, UltimateLampName, hud.font, UltimateDim);
        hud.ultimateLamp.fontSize = FontSize;
        hud.heartsLeftFor = hud.heartsMaxFor = hud.pausesFor = hud.dronesFor = int.MinValue;
        hud.ultimateWasLit = false;
        hud.stripDirty = true;
        hud.stripGroup = existing.GetComponent<CanvasGroup>();
        if (hud.stripGroup == null) hud.stripGroup = existing.gameObject.AddComponent<CanvasGroup>();
        hud.BuildPauseWindow();   // the x2 kill window's plate, a child of the pause count (ScoreHud.PauseWindow)
        hud.heartsEdge = Edge(hud.heartsIcon);
        hud.pausesEdge = Edge(hud.pausesIcon);
        hud.AttachBoardGroup(rows.parent as RectTransform);   // see-through while flying (ScoreHud.Fade)
        hud.TickStatus(Time.unscaledTime);
        return hud;
    }

    static Image Icon(RectTransform strip, string name, Sprite sprite, float units)
    {
        var found = strip.Find(name);
        var img = found != null ? found.GetComponent<Image>() : new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        if (found == null) img.transform.SetParent(strip, false);
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, .5f);
        rt.pivot = new Vector2(0f, .5f);
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        SizeIcon(img, units);
        return img;
    }

    // The icon's ink edge, on only in the slim line.
    static Outline Edge(Image img)
    {
        var edge = img.GetComponent<Outline>();
        if (edge == null) edge = img.gameObject.AddComponent<Outline>();
        edge.effectColor = TextInk;
        edge.effectDistance = new Vector2(IconEdge, -IconEdge);
        edge.enabled = false;
        return edge;
    }

    // What the slim line adds and drops: the board's alpha no longer reaches the strip, the drone count and an unlit ULT
    // fade out, the icons get their edge. (Renderer alpha and group flags only: nothing is rebuilt.)
    void ShowLineParts()
    {
        if (stripGroup == null) return;
        bool on = line > 0f;
        if (stripGroup.ignoreParentGroups != on) stripGroup.ignoreParentGroups = on;
        if (heartsEdge != null && heartsEdge.enabled != on) heartsEdge.enabled = on;
        if (pausesEdge != null && pausesEdge.enabled != on) pausesEdge.enabled = on;
        Dim(dronesIcon, 1f - line);
        Dim(dronesText, 1f - line);
        Dim(ultimateLamp, ultimateWasLit ? 1f : 1f - line);
    }

    static void Dim(Graphic g, float alpha)
    {
        if (g != null && g.canvasRenderer.GetAlpha() != alpha) g.canvasRenderer.SetAlpha(alpha);
    }

    // The drawn part of a sprite (its tight mesh's extent), as fractions of its full rect: x, y, width, height.
    public static Rect DrawnShare(Sprite sprite)
    {
        if (sprite == null || sprite.rect.width <= 0f || sprite.rect.height <= 0f || sprite.pixelsPerUnit <= 0f) return new Rect(0f, 0f, 1f, 1f);
        Vector2 full = sprite.rect.size / sprite.pixelsPerUnit, pivot = sprite.pivot / sprite.pixelsPerUnit;
        // the tight mesh's vertices (Sprite.bounds is the whole rect); a full-rect sprite's are its corners
        var verts = sprite.vertices;
        if (verts == null || verts.Length == 0) return new Rect(0f, 0f, 1f, 1f);
        Vector2 lo = verts[0], hi = verts[0];
        for (int i = 1; i < verts.Length; i++) { lo = Vector2.Min(lo, verts[i]); hi = Vector2.Max(hi, verts[i]); }
        var r = new Rect((lo.x + pivot.x) / full.x, (lo.y + pivot.y) / full.y, (hi.x - lo.x) / full.x, (hi.y - lo.y) / full.y);
        return r.width > .05f && r.height > .05f ? r : new Rect(0f, 0f, 1f, 1f);
    }

    // The icon's box is sized so its DRAWN part (not the art's transparent padding) is `units` tall.
    static void SizeIcon(Image img, float units)
    {
        if (img == null) return;
        var share = DrawnShare(img.sprite);
        float aspect = img.sprite != null && img.sprite.rect.height > 0f ? img.sprite.rect.width / img.sprite.rect.height : 1f;
        float h = units / share.height;
        img.rectTransform.sizeDelta = new Vector2(h * aspect, h);
    }

    // The drawn part's width, and where the box goes so the drawing starts at x, centred on the row (box units).
    static float DrawnWidth(Image img) { return img.rectTransform.sizeDelta.x * DrawnShare(img.sprite).width; }
    static Vector2 DrawnOffset(Image img)
    {
        var share = DrawnShare(img.sprite);
        Vector2 size = img.rectTransform.sizeDelta;
        return new Vector2(-share.x * size.x, (.5f - (share.y + share.height * .5f)) * size.y);
    }

    static Text Count(RectTransform strip, string name, Font font, Color colour)
    {
        var found = strip.Find(name);
        var t = found != null ? found.GetComponent<Text>() : new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        if (found == null) t.transform.SetParent(strip, false);
        Style(t, font, CountFontSize, colour, TextAnchor.MiddleLeft);
        var rt = t.rectTransform;
        rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, .5f);
        rt.sizeDelta = new Vector2(60f, 0f);
        return t;
    }

    // The pause icon's drawn height in a band this tall, and the heart's / drone's (a little smaller, as before).
    public static float PauseIconFor(float band) { return Mathf.Max(1f, Mathf.Min(PauseIconUnits, band)); }
    public static float IconFor(float band) { return PauseIconFor(band) * IconUnits / PauseIconUnits; }

    // The board frame's clear inside in `space`'s local units: HudSkin.BoardClearPx through the frame's nine-slice (the
    // frame drawn by HudStyler.StylePanel, the SkinFrame child). Without frame art: the panel's own rect.
    public static Rect BoardClear(RectTransform panel, RectTransform space)
    {
        if (panel == null || space == null) return default(Rect);
        var child = panel.Find(HudStyler.SkinFrameName);
        var frame = child != null ? child.GetComponent<Image>() : null;
        if (frame == null || frame.sprite == null) return Into(panel, panel.rect, space);
        return Into(frame.rectTransform, ClearInFrame(frame, HudSkin.BoardClearPx(HudSkin.CurrentWorld)), space);
    }

    // Sprite px in from a sliced frame's edges ({ left, bottom, right, top }) -> the frame's local rect: the borders are
    // drawn at their own size, the centre stretched.
    public static Rect ClearInFrame(Image frame, Vector4 px)
    {
        Rect r = frame.rectTransform.rect;
        var s = frame.sprite;
        float ppu = Mathf.Max(.0001f, frame.pixelsPerUnit * frame.pixelsPerUnitMultiplier);
        Vector4 b = frame.type == Image.Type.Sliced ? s.border : Vector4.zero;
        float l = SliceUnits(px.x, b.x, b.z, s.rect.width, r.width, ppu), rt = SliceUnits(px.z, b.z, b.x, s.rect.width, r.width, ppu);
        float bo = SliceUnits(px.y, b.y, b.w, s.rect.height, r.height, ppu), t = SliceUnits(px.w, b.w, b.y, s.rect.height, r.height, ppu);
        return Rect.MinMaxRect(r.xMin + l, r.yMin + bo, r.xMax - rt, r.yMax - t);
    }

    // `p` sprite px in from the edge whose border is `near` (the far edge's is `far`), in local units, for a sliced image
    // drawn `size` units across from `native` px. No border: the whole sprite stretched.
    public static float SliceUnits(float p, float near, float far, float native, float size, float ppu)
    {
        if (near + far <= 0f) return native > 0f ? p * size / native : 0f;
        float borders = (near + far) / ppu;
        if (size < borders) { float k = size / borders; return Mathf.Min(p, near) / ppu * k; }   // (Unity shrinks the borders)
        if (p <= near) return p / ppu;
        float centre = native - near - far;
        return near / ppu + (centre > 0f ? (p - near) * (size - borders) / centre : 0f);
    }

    static Rect Into(RectTransform from, Rect r, RectTransform to)
    {
        Vector3 a = to.InverseTransformPoint(from.TransformPoint(new Vector3(r.xMin, r.yMin, 0f)));
        Vector3 c = to.InverseTransformPoint(from.TransformPoint(new Vector3(r.xMax, r.yMax, 0f)));
        return Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
    }

    // The strip's band: the PAUSES row (and RowReach over it) cut to the frame's clear inside less ClearMargin; the icons
    // sized from its height. Every tick (the row settles with the layout; the frame changes with the world).
    void PlaceStrip()
    {
        var row = statusStrip != null ? statusStrip.parent as RectTransform : null;
        if (row == null) return;
        Rect r = row.rect;
        if (r.height < 1f || r.width < 1f) return;   // (not laid out yet: placed on a later tick)
        Rect clear = boardPanel != null ? BoardClear(boardPanel, row) : r;
        float lo = Mathf.Max(r.yMin, clear.yMin + ClearMargin), hi = Mathf.Min(r.yMax + RowReach, clear.yMax - ClearMargin);
        if (hi - lo < 8f) { lo = r.yMin; hi = r.yMax; }   // (no frame laid out yet)
        float left = Mathf.Max(0f, clear.xMin + ClearMargin - r.xMin), right = Mathf.Max(0f, r.xMax - (clear.xMax - ClearMargin));
        var min = new Vector2(left, lo - r.yMin);
        var max = new Vector2(-right, hi - r.yMax);
        if (line > 0f && boardPanel != null)
        {
            // the slim line: the same strip, slid up to the panel's top left
            Rect panel = Into(boardPanel, boardPanel.rect, row);
            var lift = new Vector2(panel.xMin + LineInset - (r.xMin + left), panel.yMax - LineInset - hi) * Mathf.SmoothStep(0f, 1f, line);
            min += lift;
            max += lift;
        }
        if ((statusStrip.offsetMin - min).sqrMagnitude > 1e-6f || (statusStrip.offsetMax - max).sqrMagnitude > 1e-6f)
        {
            statusStrip.offsetMin = min;
            statusStrip.offsetMax = max;
        }
        float band = hi - lo;
        if (Mathf.Abs(band - bandFor) > .01f)
        {
            bandFor = band;
            SizeIcon(heartsIcon, IconFor(band));
            SizeIcon(pausesIcon, PauseIconFor(band));
            SizeIcon(dronesIcon, IconFor(band));
            stripDirty = true;
        }
    }

    // Room for the strip at full size (see the header): widen the board, else move the LOOP badge under it. The widths are
    // the base board's (the extra as laid out now taken off), so the choice does not feed on itself.
    void SizeBoard()
    {
        if (boardPanel == null || rowsRect == null || statusStrip == null || boardBaseWidth <= 0f) return;
        var row = statusStrip.parent as RectTransform;
        if (row == null || row.rect.width < 1f) return;
        // the extra as the PAUSES row is laid out (the panel's own width changes at once, its rows on the next layout pass):
        // decide only on a settled layout, so a half-applied width never flips the choice
        var vlg = rowsRect.GetComponent<VerticalLayoutGroup>();
        float laidOut = rowsRect.rect.width - (vlg != null ? vlg.padding.horizontal : 0);
        if (vlg != null && vlg.childControlWidth && Mathf.Abs(row.rect.width - laidOut) > .5f) { roomPlanned = -1f; return; }
        float extra = BoardExtra;
        float natural = StripRight;
        float offRoom = statusStrip.rect.width - extra;
        bool loopShown = loopBadge != null && !string.IsNullOrEmpty(loopBadge.text);
        float onRoom = loopShown ? Mathf.Min(offRoom, row.rect.width - extra - LoopInset - loopBadge.preferredWidth - LoopClear - statusStrip.offsetMin.x) : offRoom;
        float free = Mathf.Max(0f, BoardFree);
        float want;
        bool under = false;
        if (natural <= onRoom) want = 0f;
        else if (MinStripScale * natural - onRoom <= free) want = Mathf.Min(free, natural - onRoom);
        else { under = loopShown; want = Mathf.Max(0f, natural - offRoom); }
        want = Mathf.Clamp(Mathf.Ceil(want), 0f, MaxBoardExtra);
        roomPlanned = (loopShown && !under ? onRoom : offRoom) + want;   // FitStrip's room once this width is laid out
        if (Mathf.Abs(want - extra) > .5f) SetBoardExtra(want);
        if (under != loopUnder) { loopUnder = under; stripDirty = true; }
        PlaceLoop();
    }

    // The board (and its rows) this much wider than built, growing to the right: the left edges stay put.
    void SetBoardExtra(float extra)
    {
        boardPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, boardBaseWidth + extra);
        rowsRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, rowsBaseWidth + extra);
        float shift = rowsBaseLeft - LeftIn(rowsRect, boardPanel);
        if (Mathf.Abs(shift) > .001f) rowsRect.anchoredPosition += new Vector2(shift, 0f);
        LayoutRebuilder.MarkLayoutForRebuild(boardPanel);
    }

    // rt's left edge, from `space`'s left edge (space's local units).
    static float LeftIn(RectTransform rt, RectTransform space)
    {
        return space.InverseTransformPoint(rt.TransformPoint(new Vector3(rt.rect.xMin, 0f, 0f))).x - space.rect.xMin;
    }

    // The LOOP badge: on the PAUSES row's right end, or (loopUnder) just under the frame's painted bottom edge.
    void PlaceLoop()
    {
        if (loopBadge == null) return;
        var rt = loopBadge.rectTransform;
        var row = rt.parent as RectTransform;
        float y = statusStrip != null ? (statusStrip.offsetMin.y + statusStrip.offsetMax.y) * .5f : 0f;   // on the strip's band
        if (loopUnder && row != null)
            y = FrameBottom(boardPanel, row) - LoopUnderGap - BadgeFontSize * .6f - row.rect.center.y;
        var at = new Vector2(-(loopUnder ? BadgeInset : LoopInset), y);
        if ((rt.anchoredPosition - at).sqrMagnitude > 1e-4f) rt.anchoredPosition = at;
    }

    // The LOOP badge's right end from the row's: BadgeInset, or more where the frame's clear inside ends sooner (its
    // corner pieces: the strip's own right trim, PlaceStrip).
    float LoopInset { get { return Mathf.Max(BadgeInset, statusStrip != null ? -statusStrip.offsetMax.x : 0f); } }

    // The frame's PAINTED bottom edge (its art's transparent bottom rows skipped: HudSkin.BoardVisibleBottomClear), in
    // `space`'s local units; the panel's bottom without frame art.
    public static float FrameBottom(RectTransform panel, RectTransform space)
    {
        if (panel == null || space == null) return 0f;
        var child = panel.Find(HudStyler.SkinFrameName);
        var frame = child != null ? child.GetComponent<Image>() : null;
        if (frame == null || frame.sprite == null) return Into(panel, panel.rect, space).yMin;
        Rect r = frame.rectTransform.rect;
        r.yMin += HudSkin.BoardVisibleBottomClear(HudSkin.CurrentWorld);
        return Into(frame.rectTransform, r, space).yMin;
    }

    // The band's height (tests).
    public float StripBand { get { return bandFor; } }

    // Left to right: each icon, its count right after it, a gap, the next. Only when a count's width changed.
    void LayOutStrip()
    {
        stripDirty = false;
        float x = 0f;
        x = Place(heartsIcon, heartsText, x);
        x = Place(pausesIcon, pausesText, x);
        x = Place(dronesIcon, dronesText, x);
        if (ultimateLamp != null)
        {
            var rt = ultimateLamp.rectTransform;
            rt.sizeDelta = new Vector2(Mathf.Ceil(ultimateLamp.preferredWidth) + 2f, 0f);
            // (in the line the drone count is gone: ULT closes up to the pauses)
            float afterPauses = dronesIcon != null ? dronesIcon.rectTransform.anchoredPosition.x - DrawnOffset(dronesIcon).x : x;
            afterPauses += WindowReserve;   // (the x2 window's plate sits right after the pause count while it runs)
            rt.anchoredPosition = new Vector2(Mathf.Lerp(x, afterPauses, Mathf.SmoothStep(0f, 1f, line)), 0f);
        }
    }

    // A long strip beside a LOOP badge (late in a looping run, the widest counts): the strip shrinks to fit, never overlaps.
    // Every tick: the row's width settles with the layout, after the strip was laid out.
    void FitStrip()
    {
        float room = roomPlanned > 0f ? roomPlanned : StripRoom;   // (SizeBoard's: the width it set may not be laid out yet)
        if (line <= 0f) fit = room > 0f && StripRight > room ? room / StripRight : 1f;
        float k = Mathf.Lerp(fit, 1f, line);
        if (statusStrip != null && !Mathf.Approximately(statusStrip.localScale.x, k))
        {
            statusStrip.localScale = new Vector3(k, k, 1f);
        }
    }

    // How far right the strip may reach: its own width (the row inside the frame's clear area), less the LOOP badge's
    // glyphs when it shows (the badge's right end is LoopInset in from the row's).
    public float StripRoom
    {
        get
        {
            if (statusStrip == null) return 0f;
            float w = statusStrip.rect.width;
            if (loopBadge == null || string.IsNullOrEmpty(loopBadge.text) || loopUnder) return w;
            var row = statusStrip.parent as RectTransform;
            float rowW = row != null ? row.rect.width : w;
            return Mathf.Min(w, rowW - LoopInset - loopBadge.preferredWidth - LoopClear - statusStrip.offsetMin.x);
        }
    }

    static float Place(Image icon, Text count, float x)
    {
        if (icon == null || count == null) return x;
        icon.rectTransform.anchoredPosition = new Vector2(x, 0f) + DrawnOffset(icon);
        x += DrawnWidth(icon) + IconGap;
        float w = Mathf.Ceil(count.preferredWidth) + 2f;
        count.rectTransform.sizeDelta = new Vector2(w, 0f);
        count.rectTransform.anchoredPosition = new Vector2(x, 0f);
        return x + w + GroupGap;
    }

    // The strip's right end (tests: it never runs into the LOOP badge).
    public float StripRight
    {
        get { return ultimateLamp != null && ultimateLamp.text.Length > 0 ? ultimateLamp.rectTransform.anchoredPosition.x + ultimateLamp.rectTransform.sizeDelta.x
                                                                          : dronesText != null ? dronesText.rectTransform.anchoredPosition.x + dronesText.rectTransform.sizeDelta.x : 0f; }
    }

    // Every frame (unscaled: the read-out lives on through the freeze).
    public void TickStatus(float now)
    {
        // the PAUSES row's own word is not drawn: the strip is (its text, colour and punch still run: HudStyler, score.cs)
        if (pauseRowText != null && pauseRowText.canvasRenderer.GetAlpha() != 0f) pauseRowText.canvasRenderer.SetAlpha(0f);

        if (heartsText != null)
        {
            int max = ShipLives.RunMax, left = ShipLives.Left;
            if (left != heartsLeftFor || max != heartsMaxFor)
            {
                if (heartsLeftFor != int.MinValue && left != heartsLeftFor) heartsPunchAt = now;
                heartsLeftFor = left; heartsMaxFor = max;
                heartsText.text = HeartsLabel(left, max);
                stripDirty = true;
            }
            // the last heart: a hard danger / bone strobe (no fading), at TagPalette.StrobeHz, like PAUSES nearly out
            bool last = left <= 1 && max > 1;
            heartsText.color = last ? (TagPalette.StrobeOn(now) ? TagPalette.DangerText : TagPalette.Neutral) : HeartsColour;
            Punch(heartsText.rectTransform, now - heartsPunchAt);
            Punch(heartsIcon.rectTransform, now - heartsPunchAt, 1.22f);
        }

        if (pausesText != null)
        {
            int pauses = PausesShown;
            if (pauses != pausesFor)
            {
                if (pausesFor != int.MinValue) pausesPunchAt = now;
                pausesFor = pauses; pausesText.text = pauses.ToString(); stripDirty = true;
            }
            // in the line the row's own punch is off (HudStyler): the icon and count punch alone
            float punched = line > 0f ? now - pausesPunchAt : -1f;
            Punch(pausesText.rectTransform, punched);
            Punch(pausesIcon.rectTransform, punched, 1.22f);
            // the PAUSES row's own colour: bone, or HudStyler's danger strobe when nearly out
            pausesText.color = pauseRowText != null ? pauseRowText.color : AkiraPalette.Bone;
        }

        if (dronesText != null)
        {
            int drones = DronesSource != null ? DronesSource() : DroneSquad.ActiveCount;
            if (drones != dronesFor)
            {
                if (dronesFor != int.MinValue) dronesPunchAt = now;
                dronesFor = drones; dronesText.text = drones.ToString(); stripDirty = true;
                var art = DroneIconSprite();
                if (dronesIcon != null && dronesIcon.sprite != art) { dronesIcon.sprite = art; SizeIcon(dronesIcon, IconFor(bandFor > 0f ? bandFor : PauseIconUnits)); }
            }
            Punch(dronesText.rectTransform, now - dronesPunchAt);
        }

        if (ultimateLamp != null)
        {
            var power = ShipPowerController.Instance;
            bool manual = power != null && power.Manual;
            bool ready = LampReadySource != null ? LampReadySource() : UltimateReady(manual, power != null ? power.Banked : 0, buttonClicks.playerDied);
            string text = (LampShownSource != null ? LampShownSource() : UltimateLampShown(manual)) ? UltimateLampLabel : "";
            if (ultimateLamp.text != text) { ultimateLamp.text = text; stripDirty = true; }
            if (ready && !ultimateWasLit) ultimateLitAt = now;
            ultimateWasLit = ready;
            // lit: reward gold, a bone flash on its first ticks (the stepped HUD flash); unlit: a dim outline of itself
            float since = now - ultimateLitAt;
            ultimateLamp.color = !ready ? UltimateDim : since >= 0f && since < 2f / 24f ? Color.white : UltimateLit;
            Punch(ultimateLamp.rectTransform, ready ? since : -1f, 1.3f);
        }

        string loop = loopBadge != null ? loopBadge.text : null;
        if (loop != loopFor) { loopFor = loop; stripDirty = true; }
        ShowLineParts();
        PlaceStrip();
        if (stripDirty) LayOutStrip();
        if (line <= 0f) SizeBoard();   // (the board is sized with the strip on its row)
        FitStrip();
    }
}
