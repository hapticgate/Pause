using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// THE DRONE STRIP under the score board: every drone's build reads live during a run (a pause / loadout screen was ruled
// out: pausing stops the action). One compact line per drone, all of them at once, in slot order:
//
//   [drone] 2  ||||  (TWIN) x4  (ARC) x2  (PIERCE) x1  +1
//
//   PICTURE  the drone's own drawing in the ship's skin (UltimateGun.CompanionSprite -> DroneArt; the roster tile without art), its slot
//            number in the corner (the catch label says "DRONE 2"). Dormant / knocked out: greyed.
//   PIPS     its core level: DroneSquad.MaxCoreLevel (4) upright pips lit in its MODE colour (DroneSquad.Colour), the rest a dim ghost.
//            With dust level-ups (RunLevel.Active): its BUILD level, five pips in its type's colour (DroneLooks); a level-6 MASTERY lights
//            all five gold under a gold star. Its one chip is then its CARD's icon and level.
//   CHIPS    its top upgrades with levels (DroneUpgradeView.TopUpgrades: StripChips of them, biggest first): the atom's spinning coin and
//            "x4" beside it, then "+N" for any more it has.
//   RAPID    shared by every drone: one more line after the drones, "(RAPID) ALL DRONES x3", once it has a level.
//
// Sizes are quick-action canvas units (PauseQuickActions.CanvasScaleFor): a LineUnits (30) line, CoinUnits (26) coins, FontUnits (14)
// type; one line is LineWidthUnits wide. The whole block shrinks by one factor (every part alike) to fit the score board's width and,
// with up to six drones (+ RAPID's line out of a run), MaxHeightShare of the screen's height, never into the bottom BoosterHud.LowestShare.
// It hangs GapUnits under the score board's VISIBLE frame as DRAWN (LiveHudRect reads the live read-out, so it follows the 171-unit
// panel with its STATUS row), narrows beside the booster column and the Replay / Home pair (or drops below the pair when the room beside
// it is too narrow), inside the safe area. A catch pulses its line and swells the chip that changed. All graphics ignore raycasts: the
// pilot can press anywhere to pause.
//
// UNDER RANDOM UPGRADES one line naming the gain heads the block (ShotAtomHud.Gain).
//
// HIDDEN, flying or paused: a drone gained or levelled, or an upgrade caught, shows it for PeekSeconds and it fades again
// (the pause screen's DRONES button opens the full list, PauseDronePanel). Hidden under the REVIVE card. The drones round
// the ship never change.
public partial class ShotAtomHud : MonoBehaviour
{
    public const string HostName = "~ShotAtomHud";
    public const float LineUnits = 30f;        // a line's height: the drone's picture
    public const float PipWidthUnits = 5f, PipHeightUnits = 18f, PipGapUnits = 2f;
    public const float CoinUnits = 26f;        // an upgrade's coin
    public const float ChipLabelUnits = 24f;   // room for "x10" beside it
    public const float FontUnits = 14f;        // the levels
    public const float NumberUnits = 10f;      // the slot number on the picture
    public const float CellGapUnits = 4f;
    public const float GapUnits = 3f;          // between two lines, and under the score board's visible frame
    public const float MaxHeightShare = .34f;  // of the screen's height, the most the block may take (it shrinks to fit)
    public const float MinUnitPx = .3f;        // the height share never shrinks it under this many px a unit (a 9 px line); the width always fits
    public const int SortOrder = 88;           // above the boss warning (85) and PORTAL DANGER (84), under the booster column (89)
    public const int Pips = DroneUpgradeView.MaxNotches > DroneSquad.MaxCoreLevel ? DroneUpgradeView.MaxNotches : DroneSquad.MaxCoreLevel;
    // The strip's alpha (pure): never in the tutorial or once the pilot is dead; otherwise only while a gain is shown.
    public static float StripAlpha(bool tutorial, bool died) { return tutorial || died ? 0f : 1f; }
    public const float PeekSeconds = 1.2f;

    public const int MaxLines = DroneSquad.Capacity + 1;   // every drone a limit-broken run can fly, and the shared RAPID line

    // x offsets inside a line, in units
    public const float PipsX = LineUnits + CellGapUnits;
    public const float PipsWidthUnits = Pips * PipWidthUnits + (Pips - 1) * PipGapUnits;
    public const float ChipsX = PipsX + PipsWidthUnits + 6f;
    public const float ChipUnits = CoinUnits + 2f + ChipLabelUnits;
    public const float MoreX = ChipsX + DroneUpgradeView.StripChips * (ChipUnits + CellGapUnits);
    public const float MoreUnits = 22f;
    public const float LineWidthUnits = MoreX + MoreUnits;

    public static readonly Color Backing = AkiraPalette.WithAlpha(AkiraPalette.Ink, .22f);
    public static readonly Color PipOff = AkiraPalette.WithAlpha(AkiraPalette.Muted, .3f);
    public static readonly Color Greyed = new Color(.55f, .6f, .65f, .55f);

    public struct Geometry
    {
        public float left, top, unit, line, rowPitch, width, gap;
        public int rows;
    }

    // The lines a squad needs: one per drone slot, plus RAPID's once it has a level.
    public static int LinesFor(int slots, int rapidLevel) { return Mathf.Clamp(slots, 1, DroneSquad.Capacity) + (rapidLevel > 0 ? 1 : 0); }
    // (a dust level-up run has no RAPID line: RAPID is a module now, a chip on the drone that holds it)
    public static int LiveLines => LinesFor(DroneSquad.Slots, RunLevel.Active ? 0 : ShotAtoms.Level(ShotAtom.Rapid));

    // Every rect the block must stay clear of, in screen px: the Replay/Home pair. (The boss warning's banner and chip and PORTAL
    // DANGER's chip are NOT obstacles: the block never moves for them; it is drawn above them, canvas sort order 88 over 85.
    // The score read-out and the booster column are handled in Compute: the block starts under the first and is kept beside the second.)
    public static Rect[] Obstacles(TopBand.Frame band, Rect safe, Vector2 screen, Rect hud)
    {
        return new[] { PauseQuickActions.ScreenRectFor(band, screen), PauseQuickActions.DronesRect(band, screen) };
    }

    public static Geometry Compute(TopBand.Frame band, Rect safe, Vector2 screen, Rect hud) { return Compute(band, safe, screen, hud, -1, LiveLines); }
    public static Geometry Compute(TopBand.Frame band, Rect safe, Vector2 screen, Rect hud, int world) { return Compute(band, safe, screen, hud, world, LiveLines); }

    // `world`: whose board frame is on screen (-1 = the live world). `rows`: the lines to fit.
    public static Geometry Compute(TopBand.Frame band, Rect safe, Vector2 screen, Rect hud, int world, int rows)
    {
        var g = new Geometry { rows = Mathf.Clamp(rows, 1, MaxLines) };
        float s = PauseQuickActions.CanvasScaleFor(screen);
        g.gap = Mathf.Max(1f, Mathf.Round(GapUnits * s));
        bool board = hud.height > 0f;
        g.left = Mathf.Round(Mathf.Max(board ? hud.xMin + g.gap : band.left, band.left, safe.xMin));
        float right = board ? Mathf.Min(hud.xMax - g.gap, band.right) : Mathf.Min(band.right, PauseQuickActions.ScreenRectFor(band, screen).xMin - g.gap);
        right = Mathf.Min(right, safe.xMax);
        g.top = Mathf.Min(VisibleBoardBottom(band, hud, world) - g.gap, safe.yMax);
        float lowest = Mathf.Max(screen.y * BoosterHud.LowestShare, safe.yMin);

        // the booster column, where it reaches into the block's band, narrows the block instead of pushing it down
        float tall = Mathf.Min(screen.y * MaxHeightShare, g.rows * (LineUnits * s + g.gap));
        for (int i = 0; i < BoosterHud.MaxSlots; i++)
        {
            Rect b = BoosterHud.SlotRect(band, safe, screen, hud, i);
            if (b.width <= 0f || b.xMax <= g.left || b.yMax < g.top - tall || b.yMin > g.top) continue;
            right = Mathf.Min(right, Mathf.Max(g.left, b.xMin - g.gap));
        }

        Fit(ref g, right, s, screen, g.top - lowest);
        // the Replay / Home pair: use the room beside it first; when that is too narrow, drop below it
        foreach (var obstacle in Obstacles(band, safe, screen, hud))
        {
            if (obstacle.width <= 0f || !obstacle.Overlaps(BlockRect(g))) continue;
            float narrowed = Mathf.Min(right, obstacle.xMin - g.gap);
            if (narrowed - g.left >= LineWidthUnits * s * .5f) right = narrowed;
            else g.top = Mathf.Min(g.top, obstacle.yMin - g.gap);
            Fit(ref g, right, s, screen, g.top - lowest);
        }
        // the boss's health bar hangs under the board too: the lines go under it
        Rect boss = BossSectionBar.ShowingRect;
        if (boss.height > 0f && boss.Overlaps(BlockRect(g)))
        {
            g.top = Mathf.Min(g.top, boss.yMin - g.gap);
            Fit(ref g, right, s, screen, g.top - lowest);
        }
        return g;
    }

    // The score board's visible bottom edge in screen px (its frame art's lowest opaque row; the band's top with no board).
    public static float VisibleBoardBottom(TopBand.Frame band, Rect hud, int world)
    {
        return hud.height > 0f ? hud.yMin - HudStyler.BoardVisibleBottomPx(hud, world) : band.top;
    }

    // One unit's size in px: the quick actions' scale, shrunk to the width (right - left) and to the room below (`room` px, capped at
    // MaxHeightShare of the screen). Whole-px lines.
    static void Fit(ref Geometry g, float right, float s, Vector2 screen, float room)
    {
        float k = s;
        float maxH = Mathf.Min(screen.y * MaxHeightShare, Mathf.Max(0f, room));
        float perLine = (maxH + g.gap) / g.rows - g.gap;
        if (LineUnits * k > perLine) k = Mathf.Max(MinUnitPx, perLine / LineUnits);   // (the height may give way on a tiny window...)
        float avail = Mathf.Max(1f, right - g.left);
        if (LineWidthUnits * k > avail) k = avail / LineWidthUnits;                     // (...the width never does)
        g.unit = k;
        g.line = Mathf.Max(1f, Mathf.Floor(LineUnits * k));
        g.rowPitch = g.line + g.gap;
        g.width = Mathf.Floor(LineWidthUnits * k);
    }

    // Line `row`'s screen-px rect (origin bottom-left).
    public static Rect LineRect(Geometry g, int row)
    {
        return new Rect(g.left, Mathf.Round(g.top - g.line - row * g.rowPitch), g.width, g.line);
    }

    // The whole block's rect (every line).
    public static Rect BlockRect(Geometry g)
    {
        float h = g.rows * g.rowPitch - g.gap;
        return new Rect(g.left, g.top - h, g.width, h);
    }

    // Where the parts of a line sit, as px rects inside line rect `r`.
    public static Rect PictureRect(Geometry g, Rect r) { return new Rect(r.xMin, r.yMin, g.line, g.line); }
    public static Rect PipRect(Geometry g, Rect r, int pip)
    {
        float w = Mathf.Max(1f, Mathf.Round(PipWidthUnits * g.unit)), h = Mathf.Max(2f, Mathf.Round(PipHeightUnits * g.unit));
        float x = r.xMin + Mathf.Round((PipsX + pip * (PipWidthUnits + PipGapUnits)) * g.unit);
        return new Rect(x, Mathf.Round(r.center.y - h * .5f), w, h);
    }
    public static Rect CoinRect(Geometry g, Rect r, int chip)
    {
        float size = Mathf.Max(4f, Mathf.Round(CoinUnits * g.unit));
        float x = r.xMin + Mathf.Round((ChipsX + chip * (ChipUnits + CellGapUnits)) * g.unit);
        return new Rect(x, Mathf.Round(r.center.y - size * .5f), size, size);
    }
    public static Rect ChipLabelRect(Geometry g, Rect r, int chip)
    {
        float x = r.xMin + Mathf.Round((ChipsX + chip * (ChipUnits + CellGapUnits) + CoinUnits + 2f) * g.unit);
        return new Rect(x, r.yMin, Mathf.Round(ChipLabelUnits * g.unit), r.height);
    }
    public static Rect MoreRect(Geometry g, Rect r) { float x = r.xMin + Mathf.Round(MoreX * g.unit); return new Rect(x, r.yMin, Mathf.Max(0f, r.xMax - x), r.height); }
    // MASTERY's star: a square the pips' height, over the middle of the five pips.
    public static Rect StarRect(Geometry g, Rect r)
    {
        float size = Mathf.Max(4f, Mathf.Round(PipHeightUnits * 1.15f * g.unit));
        float mid = r.xMin + Mathf.Round((PipsX + PipsWidthUnits * .5f) * g.unit);
        return new Rect(Mathf.Round(mid - size * .5f), Mathf.Round(r.center.y - size * .5f), size, size);
    }
    // RAPID's line: its words across the room after the picture.
    public static Rect RapidLabelRect(Geometry g, Rect r) { float x = r.xMin + Mathf.Round(PipsX * g.unit); return new Rect(x, r.yMin, r.xMax - x, r.height); }

    // "x2", "x10"
    public static string LevelLabel(int level) { return "x" + Mathf.Clamp(level, 0, ShotAtomTuning.MaxLevel); }
    // A build drone's card level: "L3"; a Mastery "M" (the gold star says the rest).
    public static string BuildLevelLabel(int level) { return level >= DroneTypes.MasteryLevel ? "M" : "L" + Mathf.Max(1, level); }
    // "+1": the upgrades a line has past its chips ("" for none)
    public static string MoreLabel(int total) { int more = total - DroneUpgradeView.StripChips; return more > 0 ? "+" + more : ""; }
    public static string RapidLabel(int level) { return "ALL DRONES " + LevelLabel(level); }

    public const float LabelCharWidth = .62f;   // of the font size: a wide digit in the HUD font

    // The level font: FontUnits at this unit size, shrunk so "x10" (three characters) fits its label cell; never under 6.
    public static int LabelFontSize(Geometry g)
    {
        int size = Mathf.RoundToInt(FontUnits * g.unit);
        int fit = Mathf.FloorToInt(ChipLabelUnits * g.unit / (3 * LabelCharWidth));
        return Mathf.Max(6, Mathf.Min(size, fit));
    }

    // ---- live ----

    sealed class Line
    {
        public RectTransform root;
        public Image backing, picture, star;
        public bool mastery;
        public Text number, more, rapid;
        public readonly Image[] pips = new Image[Pips];
        public readonly Image[] coins = new Image[DroneUpgradeView.StripChips];
        public readonly Text[] levels = new Text[DroneUpgradeView.StripChips];
        public readonly ShotAtom[] atoms = new ShotAtom[DroneUpgradeView.StripChips];
        public readonly int[] shownLevels = new int[DroneUpgradeView.StripChips];
        public readonly float[] swell = new float[DroneUpgradeView.StripChips];
        public readonly DroneType[] mods = new DroneType[DroneUpgradeView.StripChips];   // a build row: the module in chip c (c >= 1; chip 0 is the drone)
        public readonly int[] modLv = new int[DroneUpgradeView.StripChips];
        public int chips, lit = -1, drone = -1;
        public bool active;
        public DroneMode mode;
        public bool isRapid;
        public float pulse;      // 1 -> 0 after the line's drone changed: its backing flashes amber
    }

    public const float PulseSeconds = .6f, PulseSwell = .35f;
    public static readonly Color PulseColour = AkiraPalette.WithAlpha(AkiraPalette.Amber, .45f);

    readonly Line[] lines = new Line[MaxLines];
    readonly ShotAtom[] topAtoms = new ShotAtom[DroneUpgradeView.StripChips];
    readonly int[] topLevels = new int[DroneUpgradeView.StripChips];
    Canvas canvas;
    CanvasGroup group;
    Font font;
    int shownVersion = -1, shownSquadVersion = -1, shownBuildVersion = -1, shownLines;
    int frame;
    float clock;
    bool refreshed;

    Vector2 appliedScreen;
    Rect appliedSafe, appliedHud;
    Rect appliedBoss;
    TopBand.Frame appliedBand;
    bool placed;
    int appliedWorld = -1, appliedLines = -1;
    Geometry geometry;
    Rect liveHud;
    float shown, peekLeft;

    HudStyler styler;
    RectTransform hudRoot;
    Canvas hudCanvas;
    CanvasScaler hudScaler;
    int hudLookFrame = -1000;

    public static ShotAtomHud Instance { get; private set; }
    void OnEnable() { Instance = this; }
    void OnDisable() { if (Instance == this) Instance = null; }

    // ---- tests ----
    public int LineCount => shownLines;                         // lines showing (drones + RAPID's)
    public bool LineShown(int row) => lines[row] != null && lines[row].root.gameObject.activeSelf;
    public Sprite PictureAt(int row) => lines[row] != null ? lines[row].picture.sprite : null;
    public Color PictureColour(int row) => lines[row] != null ? lines[row].picture.color : Color.clear;
    public string NumberAt(int row) => lines[row] != null && lines[row].number.gameObject.activeSelf ? lines[row].number.text : null;
    public bool MasteryShown(int row) => lines[row] != null && lines[row].star != null && lines[row].star.gameObject.activeSelf;
    public int PipsShown(int row) { int n = 0; if (lines[row] != null) for (int p = 0; p < Pips; p++) if (lines[row].pips[p].gameObject.activeSelf) n++; return n; }
    public int PipsLit(int row) => lines[row] != null && !lines[row].isRapid ? Mathf.Max(0, lines[row].lit) : 0;
    public Color PipColour(int row, int pip) => lines[row].pips[pip].color;
    public int ChipsAt(int row) => lines[row] != null && !lines[row].isRapid ? lines[row].chips : 0;
    public ShotAtom ChipAtom(int row, int chip) => lines[row].atoms[chip];
    public string ChipLabel(int row, int chip) => chip < ChipsAt(row) ? lines[row].levels[chip].text : null;
    public Sprite ChipSprite(int row, int chip) => chip < ChipsAt(row) ? lines[row].coins[chip].sprite : null;
    public float ChipSwell(int row, int chip) => lines[row].swell[chip];
    public string MoreAt(int row) => lines[row] != null && lines[row].more.gameObject.activeSelf ? lines[row].more.text : "";
    public bool IsRapidLine(int row) => lines[row] != null && lines[row].isRapid && LineShown(row);
    public string RapidText(int row) => IsRapidLine(row) ? lines[row].rapid.text : null;
    public float LinePulse(int row) => lines[row] != null ? lines[row].pulse : 0f;
    public Geometry CurrentGeometry => geometry;
    public Rect CurrentHud => liveHud;
    public RectTransform LineRoot(int row) => lines[row] != null ? lines[row].root : null;
    public float GroupAlpha => group != null ? group.alpha : 1f;
    public void BuildForTest() { if (canvas == null) Build(); }
    public void ApplyFadeForTest() { StepFade(10f); }   // settled at once
    public float PeekLeft => peekLeft;
    public void ForceAlphaForTest(float a) { if (group != null) group.alpha = a; }
    public void ClearPulsesForTest() { for (int i = 0; i < lines.Length; i++) if (lines[i] != null) lines[i].pulse = 0f; }
    public int FrameIndex => frame;
    public void Advance(float dt) { clock += dt; }   // tests: spin by dt seconds

    void Build()
    {
        var holder = new GameObject("ShotAtomHudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        holder.transform.SetParent(transform, false);
        canvas = holder.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortOrder;      // under the booster column (89) and the quick actions (90)
        canvas.pixelPerfect = true;
        var scaler = holder.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;   // 1 canvas unit = 1 px: the rects are in screen pixels
        scaler.scaleFactor = 1f;
        group = holder.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        font = AtlasLogUi.FindFont();
        for (int i = 0; i < MaxLines; i++) lines[i] = BuildLine(holder.transform, i);
    }

    Line BuildLine(Transform parent, int i)
    {
        var l = new Line();
        var go = new GameObject("DroneLine" + i, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        l.root = Corner((RectTransform)go.transform);
        l.backing = go.GetComponent<Image>(); l.backing.color = Backing; l.backing.raycastTarget = false;
        l.picture = MakeImage("Picture", l.root);
        for (int p = 0; p < Pips; p++) { l.pips[p] = MakeImage("Pip" + p, l.root); l.pips[p].preserveAspect = false; }
        l.star = MakeImage("Mastery", l.root);
        l.star.sprite = DroneLookFx.MasteryStar();
        l.star.color = DroneLooks.MasteryGold;
        l.star.gameObject.SetActive(false);
        for (int c = 0; c < DroneUpgradeView.StripChips; c++)
        {
            l.coins[c] = MakeImage("Coin" + c, l.root);
            l.coins[c].rectTransform.pivot = new Vector2(.5f, .5f);   // the swell grows both ways inside the line
            l.levels[c] = MakeText("Level" + c, l.root, TextAnchor.MiddleLeft);
        }
        l.number = MakeText("Number", l.root, TextAnchor.LowerLeft);
        l.more = MakeText("More", l.root, TextAnchor.MiddleLeft);
        l.more.color = AkiraPalette.Muted;
        l.rapid = MakeText("Rapid", l.root, TextAnchor.MiddleLeft);
        go.SetActive(false);
        return l;
    }

    static RectTransform Corner(RectTransform rt)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        return rt;
    }

    static Image MakeImage(string name, Transform parent)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        Corner(image.rectTransform);
        image.raycastTarget = false;
        image.preserveAspect = true;
        return image;
    }

    Text MakeText(string name, Transform parent, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        Corner(t.rectTransform);
        t.font = font;
        t.alignment = anchor;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.color = AkiraPalette.Bone;
        var outline = go.GetComponent<Outline>();
        outline.effectColor = AkiraPalette.WithAlpha(AkiraPalette.Ink, .9f);
        outline.effectDistance = new Vector2(1f, -1f);
        return t;
    }

    static int Ship() { var b = FloatieBattery.Current; return b != null ? b.Ship : ShipId.Equipped(); }

    void Refresh()
    {
        int slots = Mathf.Clamp(DroneSquad.Slots, 1, DroneSquad.Capacity);
        int rapid = RunLevel.Active ? 0 : ShotAtoms.Level(ShotAtom.Rapid);
        shownLines = LinesFor(slots, rapid);
        for (int row = 0; row < MaxLines; row++)
        {
            var l = lines[row];
            bool on = row < shownLines;
            if (l.root.gameObject.activeSelf != on) l.root.gameObject.SetActive(on);
            if (!on) { l.drone = -1; l.isRapid = false; continue; }
            if (row >= slots) RefreshRapid(l, rapid);
            else RefreshDrone(l, row);
        }
        refreshed = true;
        placed = false;
    }

    void RefreshDrone(Line l, int drone)
    {
        bool fresh = l.drone != drone || l.isRapid;
        l.isRapid = false;
        bool active = DroneSquad.IsActive(drone);
        var mode = DroneSquad.Mode(drone);
        int lit = DroneUpgradeView.Notches(drone), count = DroneUpgradeView.NotchCount;
        bool build = RunLevel.Active, mastery = DroneUpgradeView.Mastery(drone);
        bool changed = !fresh && (lit != l.lit || mode != l.mode || mastery != l.mastery);
        // a gain shows the strip to a flying pilot (a loss does not)
        bool gained = refreshed && active && (fresh || !l.active || lit > l.lit || mode != l.mode || (mastery && !l.mastery));
        l.active = active;
        l.drone = drone; l.mode = mode; l.lit = lit; l.mastery = mastery;
        l.picture.sprite = UltimateGun.CompanionSprite(Ship(), drone);
        l.picture.color = active ? Color.white : Greyed;
        l.number.text = (drone + 1).ToString();
        l.number.gameObject.SetActive(true);
        l.rapid.gameObject.SetActive(false);
        Color on = build ? DroneUpgradeView.Tint(drone) : DroneSquad.Colour(mode);
        for (int p = 0; p < Pips; p++) { l.pips[p].color = p < lit ? on : PipOff; l.pips[p].gameObject.SetActive(p < count); }
        l.star.gameObject.SetActive(mastery);
        if (build)
        {
            // the drone's MODULES, one chip per socket it carries (their square chip art and levels): the picture, the pips and their colour already say
            // which drone and how strong; a chip that is new or went up a level swells
            int shownChips = 0;
            for (int c = 0; c < DroneUpgradeView.StripChips; c++)
            {
                var module = DroneBuild.ModuleAt(drone, c);
                int lv = DroneBuild.ModuleLevelAt(drone, c);
                var chip = module != DroneType.None ? DroneTypes.Icon(module) : null;
                bool has = chip != null;
                l.coins[c].gameObject.SetActive(has); l.levels[c].gameObject.SetActive(has);
                if (!has) { l.swell[c] = 0f; l.coins[c].rectTransform.localScale = Vector3.one; l.mods[c] = DroneType.None; l.modLv[c] = 0; continue; }
                l.coins[c].sprite = chip;
                l.coins[c].color = active ? Color.white : Greyed;
                l.levels[c].text = BuildLevelLabel(lv);
                if (!fresh && (l.mods[c] != module || l.modLv[c] != lv)) { l.swell[c] = 1f; changed = true; gained = true; }
                l.mods[c] = module; l.modLv[c] = lv;
                shownChips = c + 1;
            }
            l.chips = shownChips;
            l.more.gameObject.SetActive(false);
            if (changed) l.pulse = 1f;
            if (gained) peekLeft = PeekSeconds;
            return;
        }
        int total;
        int n = DroneUpgradeView.TopUpgrades(drone, topAtoms, topLevels, DroneUpgradeView.StripChips, out total);
        for (int c = 0; c < DroneUpgradeView.StripChips; c++)
        {
            bool show = c < n;
            l.coins[c].gameObject.SetActive(show);
            l.levels[c].gameObject.SetActive(show);
            if (!show) { l.swell[c] = 0f; l.coins[c].rectTransform.localScale = Vector3.one; continue; }
            if (!fresh)
            {
                // only a chip whose atom is new to the line or went up a level swells (a reorder alone does not)
                int before = 0;
                for (int k = 0; k < l.chips; k++) if (l.atoms[k] == topAtoms[c]) before = l.shownLevels[k];
                if (before != topLevels[c]) { l.swell[c] = 1f; changed = true; if (topLevels[c] > before) gained = true; }
            }
            l.levels[c].text = LevelLabel(topLevels[c]);
            l.coins[c].sprite = Frame(topAtoms[c]);
        }
        for (int c = 0; c < n; c++) { l.atoms[c] = topAtoms[c]; l.shownLevels[c] = topLevels[c]; }
        l.chips = n;
        l.more.text = MoreLabel(total);
        l.more.gameObject.SetActive(total > DroneUpgradeView.StripChips);
        if (changed) l.pulse = 1f;
        if (gained) peekLeft = PeekSeconds;
    }

    void RefreshRapid(Line l, int rapid)
    {
        bool levelled = l.isRapid && l.lit != rapid;
        l.isRapid = true; l.drone = -1; l.lit = rapid; l.chips = 0;
        l.picture.sprite = Frame(ShotAtom.Rapid);
        l.picture.color = Color.white;
        l.number.gameObject.SetActive(false);
        for (int p = 0; p < Pips; p++) l.pips[p].gameObject.SetActive(false);
        l.star.gameObject.SetActive(false); l.mastery = false;
        for (int c = 0; c < DroneUpgradeView.StripChips; c++) { l.coins[c].gameObject.SetActive(false); l.levels[c].gameObject.SetActive(false); }
        l.more.gameObject.SetActive(false);
        l.rapid.gameObject.SetActive(true);
        l.rapid.text = RapidLabel(rapid);
        if (levelled) { l.pulse = 1f; peekLeft = PeekSeconds; }
        placed = false;   // its coin sits in the picture's place at a chip's size
    }

    void Update()
    {
        if (startMenu.youAreInTutorial) { if (group != null) group.alpha = 0f; return; }
        if ((FloatieBattery.Current != null || ShotAtoms.OrderCount > 0) && canvas == null) Build();
        if (canvas == null) return;

        Tick(Time.unscaledDeltaTime);   // (before a refresh: a change seen this frame starts its pulse at full)
        if (!refreshed || shownVersion != ShotAtoms.Version || shownSquadVersion != DroneSquad.Version || shownBuildVersion != DroneBuild.Version)
        {
            shownVersion = ShotAtoms.Version; shownSquadVersion = DroneSquad.Version; shownBuildVersion = DroneBuild.Version;
            Refresh();
        }

        // the coins' borders spin (their own flipbooks), on scaled time like every pickup; the pictures pulse (the drone's own idle)
        clock += Time.unscaledDeltaTime * Time.timeScale;
        bool moved = false;
        while (clock >= PickupArt.ShotFrameSeconds)
        {
            clock -= PickupArt.ShotFrameSeconds;
            frame = (frame + 1) % PickupArt.ShotIdleTicks.Length;
            moved = true;
        }
        if (moved) Animate();
        StepGain(Time.unscaledDeltaTime);
        Place();
        StepFade(Time.unscaledDeltaTime);
    }

    // The group's alpha by `dt` real seconds: the score board's fade timings.
    public void StepFade(float dt)
    {
        if (group == null) return;
        peekLeft = Mathf.Max(0f, peekLeft - Mathf.Min(dt, .1f));
        float target = peekLeft > 0f ? 1f : 0f;
        if (ReviveOffer.IsOpen) { shown = 0f; peekLeft = 0f; }
        else shown = Mathf.MoveTowards(shown, target, dt / (target < shown ? ScoreHud.FadeOutSeconds : ScoreHud.FadeInSeconds));
        float alpha = shown * StripAlpha(startMenu.youAreInTutorial, buttonClicks.playerDied);
        if (group.alpha != alpha) group.alpha = alpha;
    }

    void Animate()
    {
        int ship = Ship();
        for (int row = 0; row < shownLines; row++)
        {
            var l = lines[row];
            if (l.isRapid) { l.picture.sprite = Frame(ShotAtom.Rapid); continue; }
            l.picture.sprite = UltimateGun.CompanionSprite(ship, l.drone);
            if (RunLevel.Active) continue;   // a build row's chip is its drone card's icon (set in Refresh), not an atom coin
            for (int c = 0; c < l.chips; c++) l.coins[c].sprite = Frame(l.atoms[c]);
        }
    }

    // The line pulse and the chip swell, by `dt` real seconds (public: tests step it).
    public void Tick(float dt)
    {
        dt = Mathf.Max(0f, dt);
        for (int row = 0; row < shownLines; row++)
        {
            var l = lines[row];
            if (l.pulse > 0f || l.backing.color != Backing)
            {
                l.pulse = Mathf.Max(0f, l.pulse - dt / PulseSeconds);
                l.backing.color = Color.Lerp(Backing, PulseColour, l.pulse);
            }
            for (int c = 0; c < DroneUpgradeView.StripChips; c++)
            {
                if (l.swell[c] <= 0f && l.coins[c].rectTransform.localScale.x == 1f) continue;
                l.swell[c] = Mathf.Max(0f, l.swell[c] - dt / PulseSeconds);
                float k = 1f + PulseSwell * l.swell[c];
                l.coins[c].rectTransform.localScale = new Vector3(k, k, 1f);
            }
        }
    }

    Sprite Frame(ShotAtom atom)
    {
        var frames = PickupArt.Frames(PickupArt.IdleName(ShotAtoms.KindOf(atom)), PickupArt.ShotIdleTicks.Length);
        return frames[Mathf.Min(frame, frames.Length - 1)];
    }

    // Re-laid only when the screen, safe area, band, read-out, world or the number of lines changes.
    void Place()
    {
        var screen = ScreenInfo.Size;
        Rect safe = ScreenInfo.SafeArea;
        var band = TopBand.FrameFor(safe, screen);
        Rect hud = LiveHudRect(band, screen);
        int world = HudSkin.CurrentWorld;
        Rect boss = BossSectionBar.ShowingRect;
        if (placed && boss == appliedBoss && screen == appliedScreen && safe == appliedSafe && band.Same(appliedBand) && hud == appliedHud && world == appliedWorld && shownLines == appliedLines) return;
        placed = true;
        appliedWorld = world; appliedLines = shownLines;
        appliedScreen = screen; appliedSafe = safe; appliedBand = band; appliedHud = hud; appliedBoss = boss;
        liveHud = hud;
        var g = Compute(band, safe, screen, hud, world, shownLines);
        PlaceGain(ref g);
        geometry = g;
        int fontSize = LabelFontSize(g);
        int numberSize = Mathf.Max(6, Mathf.RoundToInt(NumberUnits * g.unit));
        for (int row = 0; row < MaxLines; row++)
        {
            var l = lines[row];
            Rect r = LineRect(g, row);
            l.root.anchoredPosition = r.position;
            l.root.sizeDelta = r.size;
            Rect pic = PictureRect(g, r);
            if (l.isRapid)
            {
                // RAPID's coin in the picture's place, at a chip's size
                float size = Mathf.Round(CoinUnits * g.unit);
                pic = new Rect(Mathf.Round(pic.center.x - size * .5f), Mathf.Round(pic.center.y - size * .5f), size, size);
            }
            Set(l.picture.rectTransform, r, pic);
            l.number.fontSize = numberSize;
            Set(l.number.rectTransform, r, new Rect(r.xMin + 1f, r.yMin, g.line, g.line));
            for (int p = 0; p < Pips; p++) Set(l.pips[p].rectTransform, r, PipRect(g, r, p));
            Set(l.star.rectTransform, r, StarRect(g, r));
            for (int c = 0; c < DroneUpgradeView.StripChips; c++)
            {
                Rect coin = CoinRect(g, r, c);
                var ct = l.coins[c].rectTransform;
                ct.anchoredPosition = coin.center - r.position;   // centre pivot
                ct.sizeDelta = coin.size;
                l.levels[c].fontSize = fontSize;
                Set(l.levels[c].rectTransform, r, ChipLabelRect(g, r, c));
            }
            l.more.fontSize = fontSize;
            Set(l.more.rectTransform, r, MoreRect(g, r));
            l.rapid.fontSize = fontSize;
            Set(l.rapid.rectTransform, r, RapidLabelRect(g, r));
        }
    }

    static void Set(RectTransform rt, Rect line, Rect at)
    {
        rt.anchoredPosition = at.position - line.position;
        rt.sizeDelta = at.size;
    }

    // The score read-out's screen rect (zero-sized when there is none), as BoosterHud reads it.
    Rect LiveHudRect(TopBand.Frame band, Vector2 screen)
    {
        if (hudRoot == null && Time.frameCount - hudLookFrame >= 30)
        {
            hudLookFrame = Time.frameCount;
            if (styler == null) styler = FindFirstObjectByType<HudStyler>();
            if (styler != null && styler.HudRoot != null)
            {
                hudRoot = styler.HudRoot;
                hudCanvas = hudRoot.GetComponentInParent<Canvas>();
                if (hudCanvas != null) hudCanvas = hudCanvas.rootCanvas;
                hudScaler = hudCanvas != null ? hudCanvas.GetComponent<CanvasScaler>() : null;
            }
        }
        if (hudRoot == null || !hudRoot.gameObject.activeInHierarchy) return new Rect(band.left, band.top, 0f, 0f);
        // The read-out where it is DRAWN, not where the layout maths say it should be: the board is placed by HudStyler from the
        // scale / size it saw when it last re-placed itself, so anything the strip predicted from the formulas (a stale scale after a
        // window change, a panel whose layout settled late, the taller STATUS panel) would hang the strip away from the board. The
        // corners are screen px on an overlay canvas. The formula is only the fallback (a canvas that has no size yet).
        Rect drawn = DrawnRect(hudRoot, hudCanvas);
        if (drawn.width > 1f && drawn.height > 1f) return drawn;
        return HudStyler.HudScreenRect(band, screen, HudStyler.HudCanvasScale(hudCanvas, hudScaler, screen), hudRoot.rect.size);
    }

    static readonly Vector3[] corners = new Vector3[4];

    // `rt`'s screen-px rect as drawn (quarter-pixel steps, so a float wobble never re-places the strip).
    public static Rect DrawnRect(RectTransform rt, Canvas canvas)
    {
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        rt.GetWorldCorners(corners);
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
            x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y);
        }
        x0 = Mathf.Round(x0 * 4f) * .25f; y0 = Mathf.Round(y0 * 4f) * .25f; x1 = Mathf.Round(x1 * 4f) * .25f; y1 = Mathf.Round(y1 * 4f) * .25f;
        return Rect.MinMaxRect(x0, y0, x1, y1);
    }
}

// Builds the strip when the run scene loads.
public static class ShotAtomHudBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "gameS1") return;
        if (GameObject.Find(ShotAtomHud.HostName) != null) return;
        new GameObject(ShotAtomHud.HostName).AddComponent<ShotAtomHud>();
    }
}
