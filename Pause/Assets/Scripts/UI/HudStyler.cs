using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Restyles the in-game read-out: each stat gets a colour and an icon-ish prefix, outlines so they hold up over a bright
// starfield, and the pause counter stays plain ("PAUSES  5").
//
// Purely presentational: it never changes what the numbers say.
public class HudStyler : MonoBehaviour
{
    // Akira palette (docs/art-style.md, art-samples/ui_hud.png): CYAN speed, Kaneda red pauses that strobe bone when
    // nearly out. No star dust row (the run's dust shows on the Flight Complete card): the read-out is SCORE / SPEED /
    // PAUSES in gameS1 (PAUSES drawn as ScoreHud's icon strip: hearts, pauses, drones, ULT) and SPEED / PAUSES in the
    // tutorial.
    static readonly Color Speed = AkiraPalette.Cyan;
    static readonly Color Pause = TagPalette.BrandHi;
    static readonly Color PauseLow = TagPalette.Neutral;

    // The panel is a chamfered NIGHT plate with an INK contour and the red
    // title-card tab (Art/UI/Hud/src~/hud_panel.svg), drawn final.
    // (Per-world frames: HudSkin.)
    static readonly Color TextInk = AkiraPalette.WithAlpha(AkiraPalette.Ink, .95f);

    // The world frames' growth along the edges and corners is drawn OUTSIDE the panel's layout rect (canvas units;
    // HudSkin.BoardOut, per world), so it never reaches the text rows or changes the layout.
    static int basePadLeft = -1;
    public const string SkinFrameName = "SkinFrame";

    // The read-out's authored size and canvas, for the button panel's height
    // (ReadoutHeightFor). Set from the live read-out; gameS1's own numbers until then (SCORE, SPEED and the PAUSES row's
    // icon strip: the scene's 91 plus one row of ScoreHud.RowStep).
    public const float GameReadoutHeight = 131f;
    static float authoredHeight = GameReadoutHeight, authoredWidth = 351f;
    static Vector2 authoredReference = new Vector2(800f, 600f);
    static CanvasScaler.ScreenMatchMode authoredMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
    static float authoredMatch = 0f;

    // The score board's height in px on `screen`, at full size (no lane shrink).
    public static float ReadoutHeightFor(Vector2 screen)
    {
        return authoredHeight * ScaleWithScreenSize(screen, authoredReference, authoredMode, authoredMatch) * WideShrink(screen);
    }

    // How far the read-out would shrink to share the lane with the pair side by side
    // (the width logic of ComputeHudLayout, from the authored size): below
    // TopBand.ReadoutMinScale the pair stands in a column instead (PauseQuickActions.Vertical).
    // The HUD canvas's pixels per unit on `screen`: its scaler's plain scale raised to
    // UiScaleFloor's scene floor, as the live canvas gets it.
    static float FlooredHudScale(Vector2 screen)
    {
        float plain = ScaleWithScreenSize(screen, authoredReference, authoredMode, authoredMatch);
        return Mathf.Max(UiScale.Apply(plain, UiScaleFloor.SceneTapUnits, UiScaleFloor.SceneTextUnits), 0.0001f) * WideShrink(screen);
    }

    // The HUD canvas is authored 800x600 and width-matched, which sizes the board by the WINDOW'S WIDTH: right on
    // a portrait phone, but a 1920x1080 desktop window scales it 2.4x (a ~314 px tall board, 29% of the height).
    // On a Wide / Ultra view the board is instead sized as if the window were only WideBoardWidthShare of its height
    // wide (the play column's scale, a phone-like share of the height), centred on nothing: it keeps its place at the
    // band's left end. 1 on Tall / Square views (every portrait phone), so those are unchanged.
    public const float WideBoardWidthShare = .8f;

    public static float WideShrink(Vector2 screen)
    {
        if (screen.x <= 0f || screen.y <= 0f || ScreenFrame.Classify(screen.x, screen.y) < ScreenFrame.Aspect.Wide) return 1f;
        float plain = ScaleWithScreenSize(screen, authoredReference, authoredMode, authoredMatch);
        float column = ScaleWithScreenSize(new Vector2(Mathf.Min(screen.x, screen.y * WideBoardWidthShare), screen.y),
                                           authoredReference, authoredMode, authoredMatch);
        plain = Mathf.Max(UiScale.Apply(plain, UiScaleFloor.SceneTapUnits, UiScaleFloor.SceneTextUnits), 0.0001f);
        // the column's own floor is the DESKTOP unit's (a mouse needs no phone-sized tap floor: UiScale.UnitPxFor), which is
        // the phone's on a real device; the canvas itself keeps the phone floor (UiScale.PxPerPoint guesses a phone on a window)
        if (UiScale.Active)
            column = Mathf.Max(column, UiScale.FloorFor(UiScaleFloor.SceneTapUnits, UiScaleFloor.SceneTextUnits,
                UiScale.UnitPxFor(ScreenInfo.Dpi, ScreenInfo.IsIos, Mathf.RoundToInt(screen.x), Mathf.RoundToInt(screen.y)), ScreenInfo.IsIos));
        return Mathf.Clamp01(column / plain);
    }

    // How far the world's board frame reaches past the read-out's layout rect, in screen px at full
    // size (x = left, y = top). world < 0: the live world.
    public static Vector2 BoardGrowthPx(Vector2 screen, int world)
    {
        var o = HudSkin.BoardOut(world < 0 ? HudSkin.CurrentWorld : world);
        float k = FlooredHudScale(screen);
        return new Vector2(o.x * k, o.w * k);
    }

    // How far the world's board frame reaches BELOW the read-out's layout rect, in screen px.
    public static float BoardBottomGrowthPx(Vector2 screen, int world = -1)
    {
        return HudSkin.BoardOut(world < 0 ? HudSkin.CurrentWorld : world).y * FlooredHudScale(screen);
    }

    // How far the world's board frame's VISIBLE bottom edge hangs below the read-out's layout rect `hud` (the rect the read-out
    // really occupies, lane shrink included), in screen px. Unlike BoardBottomGrowthPx this skips the frame art's transparent
    // bottom strip (HudSkin.BoardVisibleBottomClear) and scales with the live rect, so it is the painted edge, per world.
    public static float BoardVisibleBottomPx(Rect hud, int world = -1)
    {
        if (hud.height <= 0f) return 0f;
        float k = hud.height / Mathf.Max(1f, authoredHeight);
        int w = world < 0 ? HudSkin.CurrentWorld : world;
        return Mathf.Max(0f, HudSkin.BoardOut(w).y - HudSkin.BoardVisibleBottomClear(w)) * k;
    }

    // How much wider (canvas units) the board could be at this place without shrinking (negative: it already shrinks to fit
    // beside the quick actions). The read-out's lane: the band's left end to the actions less MinGapToActions.
    public static float BoardFreeUnits(TopBand.Frame band, Vector2 screen, float hudScale, float boardWidth)
    {
        float actionScale = PauseQuickActions.CanvasScaleFor(screen);
        Rect actions = PauseQuickActions.ScreenRectFor(band, screen);
        return LaneRoom(band, screen, actions, out float extra) / (Mathf.Max(hudScale, .0001f) * WideShrink(screen)) - boardWidth - extra;
    }

    // The read-out's room in px, from the band's left end: to the quick actions, or to the DRONES button beside Home
    // (`frameOut`: the frame's overhang, canvas units, that must then fit in the room too).
    static float LaneRoom(TopBand.Frame band, Vector2 screen, Rect actions, out float frameOut)
    {
        float actionScale = PauseQuickActions.CanvasScaleFor(screen);
        float end = actions.xMin - MinGapToActions * actionScale;
        frameOut = 0f;
        if (DronesBeside(band, screen))
        {
            end = Mathf.Min(end, PauseQuickActions.DronesLeft(band, screen) - PauseQuickActions.DronesClear * actionScale);
            frameOut = HudSkin.MaxBoardOutRight();
        }
        return end - band.left;
    }

    // The shrink at which the authored board, frame included, ends left of the DRONES button beside Home.
    public static float DronesFit(TopBand.Frame band, Vector2 screen)
    {
        float room = PauseQuickActions.DronesLeft(band, screen) - PauseQuickActions.DronesClear * PauseQuickActions.CanvasScaleFor(screen) - band.left;
        return room / Mathf.Max(.0001f, (authoredWidth + HudSkin.MaxBoardOutRight()) * FlooredHudScale(screen));
    }

    // The board can give way far enough (never under TopBand.ReadoutMinScale) for the button to sit beside Home.
    public static bool DronesBeside(TopBand.Frame band, Vector2 screen)
    {
        return DronesFit(band, screen) >= TopBand.ReadoutMinScale - .0001f;
    }

    public static float SideBySideFit(TopBand.Frame band, Vector2 screen)
    {
        float actionScale = PauseQuickActions.CanvasScaleFor(screen);
        float width = authoredWidth * FlooredHudScale(screen);
        float available = band.right - PauseQuickActions.PanelWidthUnits * actionScale - MinGapToActions * actionScale - band.left;
        return width > 0f && available < width ? Mathf.Max(0.1f, available / width) : 1f;
    }

    // How far the read-out shrinks to share the lane with the quick actions (side by
    // side, or their column on a narrow lane), so the slot can match the board's drawn height.
    public static float ReadoutFitFor(TopBand.Frame band, Vector2 screen)
    {
        float actionScale = PauseQuickActions.CanvasScaleFor(screen);
        float width = authoredWidth * FlooredHudScale(screen);
        float available = band.right - PauseQuickActions.SlotWidthPx(band, screen) - MinGapToActions * actionScale - band.left;
        float fit = width > 0f && available < width ? Mathf.Max(0.1f, available / width) : 1f;
        return DronesBeside(band, screen) ? Mathf.Min(fit, DronesFit(band, screen)) : fit;
    }

    Text speedText, pauseText;
    ScoreHud statusHud;
    int skinWorld = -1;

    // Reactive motion (unscaled: the HUD lives on through the freeze).
    // A stat that changes snaps to a punch pose for a couple of ticks.
    int lastPauses = int.MinValue;
    int pauseTextFor = int.MinValue;
    float pausePunchAt = -1f;

    // The read-out's root: the child of the HUD's root canvas that holds the
    // stats (gameS1 "Model Panel").
    RectTransform hudRoot;
    Canvas hudCanvas;
    CanvasScaler hudScaler;
    Rect appliedSafeArea;
    Vector2Int appliedScreen;
    TopBand.Frame appliedBand;
    float appliedHudScale;
    Vector2 appliedHudSize;

    public RectTransform HudRoot { get { return hudRoot; } }

    // The read-out leaves with its scene: nothing (the home menu's codex
    // toasts, the next run before its HUD is placed) keeps dodging it.
    void OnDestroy()
    {
        NarrowBand = default(Rect);
        PauseQuickActions.LiveReadoutHeightPx = 0f;
        authoredHeight = GameReadoutHeight;
        authoredWidth = 351f;
        authoredReference = new Vector2(800f, 600f);
        authoredMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        authoredMatch = 0f;
    }

    void Start()
    {
        speedText = Find("SpeedText");
        pauseText = Find("PauseCounter");

        // SCORE row on top. Before placement: it grows the panel.
        if (ScoreHud.ShouldShow(speedText))
        {
            ScoreHud.Attach(gameObject, speedText);
            statusHud = ScoreHud.AttachStatusRow(gameObject, speedText);   // the icon strip (hearts, pauses, drones, ULT) drawn on the PAUSES row: no row added
            // DUST LEVEL-UPS (flag, on by default since 1.5.0): the level bar and LV plate on the SPEED row; no row added either
            if (RunLevel.Active) LevelBarHud.Attach(speedText, statusHud);
        }

        Style(speedText, Speed, ScoreHud.FontSize);
        Style(pauseText, Pause, ScoreHud.FontSize);
        // all three rows centred in their equal-height slots, so the pitch between the glyphs is equal too
        if (speedText != null) speedText.alignment = TextAnchor.MiddleLeft;
        if (pauseText != null) pauseText.alignment = TextAnchor.MiddleLeft;
        // Resume slow-mo indicator: SLOW-MO count-up + spool bar in this row.
        ResumeSpeedRow.Attach(speedText);

        hudRoot = FindHudRoot(speedText ?? pauseText, out hudCanvas);
        if (hudRoot != null)
        {
            hudScaler = hudCanvas.GetComponent<CanvasScaler>();
            StylePanel(hudRoot);
            skinWorld = HudSkin.CurrentWorld;
            if (hudScaler != null && hudScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                authoredHeight = hudRoot.rect.size.y;
                authoredWidth = hudRoot.rect.size.x;
                authoredReference = hudScaler.referenceResolution;
                authoredMode = hudScaler.screenMatchMode;
                authoredMatch = hudScaler.matchWidthOrHeight;
            }
            // Pinned by its top-left corner from here on (see PlaceHud).
            hudRoot.anchorMin = hudRoot.anchorMax = hudRoot.pivot = new Vector2(0f, 1f);
            PlaceHud(true);
        }
    }

    // ---------------------------------------------------------------------
    // Placement
    //
    // Both scenes author the read-out centre-anchored with a fixed offset (gameS1: (-137, 583) on an 800-wide, match-width
    // canvas), which only sits near the top on ~9:16 screens. It is pinned to the left end of the top band (TopBand: inside
    // the left rail's inner edge and the safe area, under any display cutout), top-aligned with the quick actions at the
    // band's right end, and re-placed whenever the band moves (rotation, foldables, window resize, a world's rails being
    // painted).
    // ---------------------------------------------------------------------

    // The direct child of the root canvas that contains `t`.
    static RectTransform FindHudRoot(Component t, out Canvas canvas)
    {
        canvas = null;
        if (t == null) return null;
        var root = t.GetComponentInParent<Canvas>();
        if (root == null) return null;
        canvas = root.rootCanvas;
        Transform cur = t.transform;
        while (cur.parent != null && cur.parent != canvas.transform) cur = cur.parent;
        return cur.parent == canvas.transform ? cur as RectTransform : null;
    }

    void PlaceHud(bool force)
    {
        if (hudRoot == null) return;
        var screen = new Vector2Int(ScreenInfo.Width, ScreenInfo.Height);
        Rect safe = ScreenInfo.SafeArea;
        if (screen.x <= 0 || screen.y <= 0) return;
        var band = TopBand.FrameFor(safe, screen);
        // The canvas's own scale (UiScaleFloor re-lowers its reference in LateUpdate, after this runs on the frame the window changes)
        // and the panel's size (its layout settles after Start) are part of what the placement depends on: the band alone would leave
        // the board at a stale scale / fit until the next band change, while everything that reads the read-out's rect predicts the new one.
        float hudScale = HudCanvasScale(hudCanvas, hudScaler, screen);
        Vector2 hudSize = hudRoot.rect.size;
        if (!force && safe == appliedSafeArea && screen == appliedScreen && band.Same(appliedBand) &&
            Mathf.Approximately(hudScale, appliedHudScale) && hudSize == appliedHudSize) return;
        appliedSafeArea = safe;
        appliedScreen = screen;
        appliedBand = band;
        appliedHudScale = hudScale;
        appliedHudSize = hudSize;
        if (hudScaler != null && hudScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
        {
            authoredHeight = hudSize.y;   // BoardVisibleBottomPx / ReadoutHeightFor read these: keep them the settled panel's
            authoredWidth = hudSize.x;
            authoredReference = hudScaler.referenceResolution;
        }

        Vector2 position;
        float fit;
        bool narrow;
        // the room the status strip may widen the board into before the lane would shrink it (ScoreHud.SizeBoard)
        if (statusHud != null && statusHud.BoardBaseWidth > 0f) statusHud.BoardFree = BoardFreeUnits(band, screen, hudScale, statusHud.BoardBaseWidth);
        ComputeHudLayout(band, screen, hudScale, hudRoot.rect.size, out position, out fit, out narrow);
        hudRoot.anchoredPosition = position;
        hudRoot.localScale = new Vector3(fit, fit, 1f);
        // the home / replay panel beside it matches this height
        PauseQuickActions.LiveReadoutHeightPx = hudRoot.rect.size.y * hudScale * fit;
        NarrowBand = narrow ? NarrowBandRect(band, screen, hudScale, hudRoot.rect.size) : default(Rect);
    }

    // Pixels per unit of the HUD's own canvas. Computed from the scaler for the
    // given screen rather than read from canvas.scaleFactor, which the scaler
    // only refreshes in its own Update -- possibly after this one runs.
    public static float HudCanvasScale(Canvas canvas, CanvasScaler scaler, Vector2 screen)
    {
        if (scaler != null && scaler.enabled && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            return ScaleWithScreenSize(screen, scaler.referenceResolution, scaler.screenMatchMode, scaler.matchWidthOrHeight);
        if (scaler != null && scaler.enabled && scaler.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize)
            return scaler.scaleFactor;
        return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
    }

    // Same maths as CanvasScaler.HandleScaleWithScreenSize.
    public static float ScaleWithScreenSize(Vector2 screen, Vector2 reference,
                                            CanvasScaler.ScreenMatchMode mode, float match)
    {
        if (screen.x <= 0f || screen.y <= 0f || reference.x <= 0f || reference.y <= 0f) return 1f;
        switch (mode)
        {
            case CanvasScaler.ScreenMatchMode.Expand:
                return Mathf.Min(screen.x / reference.x, screen.y / reference.y);
            case CanvasScaler.ScreenMatchMode.Shrink:
                return Mathf.Max(screen.x / reference.x, screen.y / reference.y);
            default:
                float logW = Mathf.Log(screen.x / reference.x, 2f);
                float logH = Mathf.Log(screen.y / reference.y, 2f);
                return Mathf.Pow(2f, Mathf.Lerp(logW, logH, match));
        }
    }

    // Gap kept between the read-out and the quick actions where the lane
    // brings them together (every phone), in quick-action canvas units.
    public const float MinGapToActions = 10f;

    // Pure, so it can be tested for any screen. `hudSize` is the panel's size
    // in its own canvas units, `hudScale` that canvas's pixels per unit.
    // Returns the anchoredPosition for a top-left anchor/pivot, and a scale
    // (<= 1) that shrinks the panel just enough to share the band with the
    // quick actions (TopBand.ReadoutMinScale: how far that goes).
    public static void ComputeHudLayout(Rect safeArea, Vector2 screen, float hudScale, Vector2 hudSize,
                                        out Vector2 anchoredPosition, out float fitScale)
    {
        ComputeHudLayout(TopBand.FrameFor(safeArea, screen), screen, hudScale, hudSize, out anchoredPosition, out fitScale);
    }

    // The read-out always sits at the band's left end, top-aligned: it shrinks to share
    // the lane with the quick actions, and where side by side would take it under
    // TopBand.ReadoutMinScale the actions stand in a column at the right edge instead
    // (PauseQuickActions.Vertical), leaving the board its width. `narrow` reports that case.
    public static void ComputeHudLayout(TopBand.Frame band, Vector2 screen, float hudScale, Vector2 hudSize,
                                        out Vector2 anchoredPosition, out float fitScale)
    {
        bool narrow;
        ComputeHudLayout(band, screen, hudScale, hudSize, out anchoredPosition, out fitScale, out narrow);
    }

    public static void ComputeHudLayout(TopBand.Frame band, Vector2 screen, float hudScale, Vector2 hudSize,
                                        out Vector2 anchoredPosition, out float fitScale, out bool narrow)
    {
        hudScale = Mathf.Max(hudScale, 0.0001f);
        float actionScale = PauseQuickActions.CanvasScaleFor(screen);
        Rect actions = PauseQuickActions.ScreenRectFor(band, screen);
        float available = LaneRoom(band, screen, actions, out float frameOut);
        float shrink = WideShrink(screen);
        float width = (hudSize.x + frameOut) * hudScale * shrink;
        fitScale = shrink * (width > 0f && available < width ? Mathf.Max(0.1f, available / width) : 1f);
        narrow = PauseQuickActions.Vertical(band, screen);
        anchoredPosition = new Vector2(band.left / hudScale, (band.top - screen.y) / hudScale);
    }

    // The whole HUD block (read-out and the quick actions' column) on a narrow lane, else
    // empty: what the atlas log toast, PORTAL DANGER's chip and the tutorial's SKIP, which sit
    // under the band, drop below. Set by the live HUD whenever it is placed (and by the
    // screen-fit rig for its device).
    public static Rect NarrowBand;

    // The block's rect: the read-out's union with the quick actions' slot.
    public static Rect NarrowBandRect(TopBand.Frame band, Vector2 screen, float hudScale, Vector2 hudSize)
    {
        Rect read = HudScreenRect(band, screen, hudScale, hudSize);
        Rect actions = PauseQuickActions.ScreenRectFor(band, screen);
        return Rect.MinMaxRect(Mathf.Min(read.xMin, actions.xMin), Mathf.Min(read.yMin, actions.yMin),
                               Mathf.Max(read.xMax, actions.xMax), Mathf.Max(read.yMax, actions.yMax));
    }

    // Where the read-out lands on screen, in pixels (origin bottom-left).
    public static Rect HudScreenRect(Rect safeArea, Vector2 screen, float hudScale, Vector2 hudSize)
    {
        return HudScreenRect(TopBand.FrameFor(safeArea, screen), screen, hudScale, hudSize);
    }

    public static Rect HudScreenRect(TopBand.Frame band, Vector2 screen, float hudScale, Vector2 hudSize)
    {
        Vector2 position;
        float fit;
        ComputeHudLayout(band, screen, hudScale, hudSize, out position, out fit);
        float w = hudSize.x * hudScale * fit, h = hudSize.y * hudScale * fit;
        float left = position.x * hudScale;
        float top = screen.y + position.y * hudScale;
        return new Rect(left, top - h, w, h);
    }

    // ---------------------------------------------------------------------
    // Styling
    // ---------------------------------------------------------------------

    public static void StylePanel(RectTransform panel)
    {
        var image = panel.GetComponent<Image>();
        if (image == null) return;
        // The scene's own panel image stays (invisible); the skin is a child
        // that reaches past the rect by HudSkin.BoardOut (per world).
        image.sprite = null;
        image.color = new Color(1f, 1f, 1f, 0f);
        var child = panel.Find(SkinFrameName);
        Image frame;
        if (child == null)
        {
            var go = new GameObject(SkinFrameName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panel, false);
            go.transform.SetAsFirstSibling();
            frame = go.GetComponent<Image>();
            frame.raycastTarget = false;
            frame.type = Image.Type.Sliced;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            var le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
        }
        else frame = child.GetComponent<Image>();
        var vlg = panel.GetComponentInChildren<VerticalLayoutGroup>();
        if (vlg != null)
        {
            if (basePadLeft < 0) basePadLeft = vlg.padding.left;
            int left = basePadLeft + Mathf.RoundToInt(HudSkin.BoardTextExtraLeft(HudSkin.CurrentWorld));
            if (vlg.padding.left != left) { vlg.padding.left = left; LayoutRebuilder.MarkLayoutForRebuild(panel); }
        }
        var o = HudSkin.BoardOut(HudSkin.CurrentWorld);
        var frt = (RectTransform)frame.transform;
        frt.offsetMin = new Vector2(-o.x, -o.y);
        frt.offsetMax = new Vector2(o.z, o.w);
        var sprite = HudSkin.Frame(HudSkin.CurrentWorld);
        if (sprite != null) { frame.sprite = sprite; frame.color = Color.white; }
        else frame.color = AkiraPalette.WithAlpha(AkiraPalette.Night1, .88f);
    }

    static Text Find(string name)
    {
        var go = SceneUtil.FindAny(name);
        return go != null ? go.GetComponent<Text>() : null;
    }

    static void Style(Text t, Color colour, int size)
    {
        if (t == null) return;
        t.color = colour;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.resizeTextForBestFit = false;

        var outline = t.GetComponent<Outline>();
        if (outline == null) outline = t.gameObject.AddComponent<Outline>();
        outline.effectColor = TextInk;
        outline.effectDistance = new Vector2(2f, -2f);
    }

    // Stepped punch: 1 tick big, 2 ticks small, then rest (24 fps ticks).
    static void Punch(RectTransform rt, float since)
    {
        if (rt == null) return;
        float k = since < 0f ? 99f : since * 24f;
        float s = k < 1f ? 1.18f : k < 3f ? .94f : 1f;
        if (!Mathf.Approximately(rt.localScale.x, s)) rt.localScale = new Vector3(s, s, 1f);
    }

    void Update()
    {
        // Each stat is independently guarded rather than one shared early return, so a single missing element (the pause
        // counter's name mismatch in the tutorial) skips only that stat.
        PlaceHud(false);
        if (hudRoot != null && skinWorld != HudSkin.CurrentWorld)
        {
            skinWorld = HudSkin.CurrentWorld;
            StylePanel(hudRoot);
        }

        if (pauseText != null)
        {
            int left = PauseSlam.ShownPauses(Mathf.Max(0, score.pauseCounter));   // a charged lift reads one less, live
            bool low = left <= 1;
            float now = Time.unscaledTime;
            if (lastPauses != int.MinValue && left != lastPauses) pausePunchAt = now;
            lastPauses = left;

            // Nearly out: a hard danger-red / bone strobe (no fading), at TagPalette.StrobeHz.
            bool blinkOn = low && TagPalette.StrobeOn(now);
            pauseText.color = blinkOn ? PauseLow : Pause;
            if (left != pauseTextFor)
            {
                pauseTextFor = left;
                pauseText.text = "PAUSES  " + left;
            }
            // (the slim line punches its own pause icon: scaling the row would swing the lifted strip)
            Punch(pauseText.rectTransform, statusHud != null && statusHud.LineAmount > 0f ? -1f : now - pausePunchAt);
        }

        if (speedText != null)
        {
            speedText.text = ResumeSpeedRow.SpeedLabel(ResumeSpeedRow.HudSpeed);
            // a hit's slowdown: the SPEED number flashes red and fades back to cyan (HitSlowdown)
            float since = Time.unscaledTime - HitSlowdown.FlashAt;
            speedText.color = since >= 0f && since < 1f ? Color.Lerp(TagPalette.DangerText, Speed, since) : Speed;
        }
    }
}

public static class HudStylerBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "gameS1") return;
        if (Object.FindFirstObjectByType<HudStyler>() != null) return;
        new GameObject("~HudStyler").AddComponent<HudStyler>();
    }
}
