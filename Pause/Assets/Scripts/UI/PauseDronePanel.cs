using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// WHAT'S IN MY SQUAD, while time is stopped: a compact panel listing the run's DRONES, one row each, in slot order, with the MODULES
// each one carries beside it (a module is not a drone: it rides in one of the drone's sockets).
//
//   [picture]  NAME                       L3   [chip] L4
//              what it does, in one line       [chip] L1
//
//   PICTURE  a drone's own sprite (its level's art; no card frame), an evolution / fusion its own sprite
//            (the pick screen's art: DronePickView.IconFor's rules, DroneTypes.Icon)
//   NAME     DroneTypes.Name; LEVEL  L1..L7, MASTERY, an evolution E1..E3, a fusion FUSION, in the item's rarity colour
//   LINE     DroneTypes.Line(type, level): the very text the pick card reads (nothing typed twice)
//   CHIPS    the drone's modules, each its square chip (the pick card's art) and its level, stacked at the row's right edge
//
// Closed by default: the paused screen's DRONES quick action (PauseQuickActions) opens and closes it, and each new pause starts
// closed.
//
// It can show only while the world is STOPPED by a lift (PauseSlam.ShouldSlam's rules plus no pick / chest holding the
// world, not the tutorial, not a death): with no pauses left a lift does not stop anything, so there is nothing to read. It appears
// on the tap (a short fade, unscaled time) and is GONE the same frame the finger comes back down: it never
// delays a resume. Every graphic ignores raycasts (CanvasGroup blocksRaycasts off), so a press anywhere resumes, even on the panel.
//
// It never covers the ship / the PAUSED slam or icon: of the two free bands above and below the ship it takes the roomier one (the
// top band starts under the drone strip), and it never reaches the Replay / Home pair (those sit above the strip). Sizes are
// quick-action canvas units (PauseQuickActions.CanvasScaleFor) shrunk to the width of the safe area and the height of its band.
public class PauseDronePanel : MonoBehaviour
{
    public const string HostName = "~PauseDronePanel";
    public const int SortOrder = 87;           // under the drone strip (88) and the quick actions (90); over the slam (85)
    public const float RowUnits = 58f;         // a row's height (name, line, module chips)
    public const float PictureUnits = 38f;
    public const float PanelWidthUnits = 396f;
    public const float PadUnits = 14f, GapUnits = 4f;   // (the pad keeps the rows clear of the world frame's inner edge and corner brackets)
    public const float FrameBorderUnits = 20f;           // the frame's sliced border, drawn this many canvas units wide (its art reaches ~half of it in)
    public const float FrameAlpha = .96f;                // (the frame's own dark fill; just short of solid so the world still shows faintly)
    public const float LineTint = .3f;                   // how far the one-line text leans from muted grey to the world's pale cue colour
    public const float NameFontUnits = 15f, LineFontUnits = 11f;
    public const float ChipUnits = 16f, ChipGapUnits = 3f, ChipLevelUnits = 20f, ChipSpaceUnits = 8f, ChipFontUnits = 10f, ChipBandUnits = 21f;   // a module chip, its level's word, the band they sit in
    public const float FadeInSeconds = .12f;
    public const float ShipClearShare = .14f;  // of the screen's height kept clear above / below the ship (the PAUSED slam and icon)
    public const float IconClearShare = .06f;  // ... and round the PAUSED icon the slam shrinks into
    public const float MarginShare = .02f;     // of the screen's height kept from the safe area's bottom edge
    public const int MinFont = 7;
    public const int MaxRows = DroneSquad.Capacity;

    // THE WORLD'S LOOK: the panel wears the death panel's frame art for the world the run is on (HudSkin.DeathPanel, the FLIGHT COMPLETE
    // frame, nine-sliced), over the same font and the same text colours as the score board and death panel (Bone names, rarity-coloured
    // levels). The one-line text leans to the world's pale cue colour (WorldCue.Trace; Space keeps plain muted grey, so no pink anywhere
    // outside Space). No outlines, no row boxes: the frame's dark inside is the backing.
    public static readonly Color Backing = new Color(1f, 1f, 1f, FrameAlpha);
    public static readonly Color RowBacking = new Color(0f, 0f, 0f, 0f);
    public static Color LineColour(int world)
    {
        return WorldCue.IsSpace(world) ? AkiraPalette.Muted : Color.Lerp(AkiraPalette.Muted, WorldCue.Trace(world), LineTint);
    }
    public static readonly Color Greyed = new Color(.55f, .6f, .65f, .55f);
    public static readonly Color EmptySocket = new Color(.55f, .65f, .75f, .35f), LockedSocket = new Color(.35f, .4f, .45f, .22f), LockedText = new Color(.6f, .65f, .7f, .7f);

    // ---- what is listed (pure over the run's state) ----
    public struct Row
    {
        public int slot;
        public DroneType type;
        public int level;
        public bool module, knockedOut;
        public string name, levelLabel, line;
        public Color levelColour;
        // the drone's modules (its sockets, fullest first as they were taken)
        public int moduleCount, socketCount;      // modules held, sockets open now (the drone's level opens them: DroneBuild.SocketLevels)
        public DroneType mod0, mod1, mod2;
        public int modLevel0, modLevel1, modLevel2;
        public DroneType ModAt(int k) { return k == 0 ? mod0 : k == 1 ? mod1 : mod2; }
        public int ModLevelAt(int k) { return k == 0 ? modLevel0 : k == 1 ? modLevel1 : modLevel2; }
    }
    static readonly DroneType[] modTmp = new DroneType[DroneBuild.Sockets];
    static readonly int[] modLvTmp = new int[DroneBuild.Sockets];

    // The word for a level: "L3", "MASTERY", an evolution "E2", a fusion "FUSION".
    public static string LevelLabel(DroneType type, int level)
    {
        if (DroneTypes.IsFusion(type)) return level >= 2 ? "F" + Mathf.Min(level, FusionPower.MaxLevel) : "FUSION";   // (F2, F3 once it has levelled)
        if (DroneTypes.IsEvolution(type)) return "E" + Mathf.Clamp(level, 1, DroneTypes.EvoMaxLevel);
        return DroneTypes.LevelWord(Mathf.Max(1, level));
    }

    // The type a slot flies as and its level: the build's (dust level-ups), else the gun's mode and core level.
    public static bool Describe(int slot, out DroneType type, out int level)
    {
        type = DroneType.None; level = 0;
        if (slot < 0 || slot >= DroneSquad.Slots) return false;
        if (!DroneSquad.IsActive(slot) && !DroneSquad.IsKnockedOut(slot)) return false;
        if (RunLevel.Active)
        {
            type = DroneLooks.LookOf(slot);
            level = Mathf.Max(1, DroneBuild.LevelOf(slot));
        }
        else
        {
            var mode = DroneSquad.Mode(slot);
            type = mode == DroneMode.Alternating ? DroneType.Sweeper : mode == DroneMode.Aimed ? DroneType.Hunter : DroneType.Gunner;
            level = Mathf.Max(1, DroneSquad.CoreLevel(slot));
        }
        return type != DroneType.None;
    }

    // Every drone and module the run flies now, in slot order.
    public static int Collect(List<Row> into)
    {
        into.Clear();
        int slots = Mathf.Clamp(DroneSquad.Slots, 0, MaxRows);
        for (int slot = 0; slot < slots; slot++)
        {
            DroneType type; int level;
            if (!Describe(slot, out type, out level)) continue;
            int mods = RunLevel.Active ? DroneBuild.ModulesOf(slot, modTmp, modLvTmp) : 0;
            into.Add(new Row
            {
                moduleCount = mods, socketCount = RunLevel.Active ? DroneBuild.SocketsFor(slot) : 0,
                mod0 = mods > 0 ? modTmp[0] : DroneType.None, modLevel0 = mods > 0 ? modLvTmp[0] : 0,
                mod1 = mods > 1 ? modTmp[1] : DroneType.None, modLevel1 = mods > 1 ? modLvTmp[1] : 0,
                mod2 = mods > 2 ? modTmp[2] : DroneType.None, modLevel2 = mods > 2 ? modLvTmp[2] : 0,
                slot = slot, type = type, level = level,
                module = DroneTypes.IsModule(type),
                knockedOut = DroneSquad.IsKnockedOut(slot),
                name = DroneTypes.Name(type),
                levelLabel = LevelLabel(type, level),
                line = FirstSentence(DroneTypes.Line(type, level)),
                levelColour = DronePickDeck.RarityColour(DroneTypes.RarityOf(type)),
            });
        }
        return into.Count;
    }

    // Some catalog lines run to several sentences (a fusion's recipe): the row keeps the first, which is the one-line "what it does".
    public static string FirstSentence(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        int i = text.IndexOf(". ", System.StringComparison.Ordinal);
        if (i < 0 && text.EndsWith(".")) i = text.Length - 1;
        string first = i > 0 ? text.Substring(0, i) : text;
        return first.Length > 90 ? first.Substring(0, 88).TrimEnd() + "..." : first;
    }

    // The picture: a drone's own sprite for its level, an evolution / fusion its own, a module its chip.
    public static Sprite IconFor(DroneType type, int level)
    {
        if (DroneTypes.ClassOf(type) == DroneClass.Form)
        {
            var own = Resources.Load<Sprite>(DroneTypes.OwnArtRoot + DroneTypes.ArtKey(type) + "_L" + DroneTypes.ArtLevel(level));
            if (own != null) return own;
        }
        return DroneTypes.Icon(type);
    }

    // ---- when it shows (pure) ----
    public static bool ShouldShow(bool runStarted, bool touching, int pausesLeft, bool dead, bool killCam, bool crash, bool tutorial, bool holdsWorld)
    {
        return PauseSlam.ShouldSlam(runStarted, pausesLeft, dead, killCam) && !touching && !crash && !tutorial && !holdsWorld;
    }

    // Closed on every new pause; the DRONES quick action opens and closes it; a resume closes it the same frame.
    public bool Open { get; private set; }
    public void Toggle() { Open = !Open && ShowNow(); SyncBack(); }

    // While it is open the panel is a Back layer (BackNavigator: Back undoes one level): Android Back closes it; without the
    // layer the press fell through to the run's root and abandoned the run.
    bool backLayer;
    bool OnBack()
    {
        if (!Open) return false;
        Open = false;
        SyncBack();
        return true;
    }
    void SyncBack()
    {
        if (Open == backLayer) return;
        backLayer = Open;
        if (Open) BackNavigator.Register(this, OnBack); else BackNavigator.Unregister(this);
    }

    // Is there anything to list? (No allocation: asked every frame of a pause.)
    public static bool AnyDrone()
    {
        int slots = Mathf.Clamp(DroneSquad.Slots, 0, MaxRows);
        for (int slot = 0; slot < slots; slot++)
            if (Describe(slot, out _, out _)) return true;
        return false;
    }

    public static bool ShowNow()
    {
        return ShouldShow(score.RunHasStarted, TouchInput.IsPressed, score.pauseCounter, buttonClicks.playerDied, KillCam.Playing,
                          DeathCrash.Running, startMenu.youAreInTutorial, DronePicks.HoldsWorld || FirstTimeHints.HoldsWorld || ReviveOffer.HoldsWorld);
    }

    // ---- where it goes (pure) ----
    public struct Geometry
    {
        public Rect panel;       // screen px, origin bottom-left
        public float unit;       // px per canvas unit
        public int rows;
        public bool above;       // true: in the band above the ship
    }

    public static float RowHeight(Geometry g) { return Mathf.Floor(RowUnits * g.unit); }

    // Three free areas, the roomiest wins: ABOVE the ship (under the drone strip), BESIDE the strip (right of it, under the score board)
    // and BELOW the ship. `top`: the y the top area starts from (under the strip). `side`: the area right of the strip (empty: none).
    // `shipY`: the ship / PAUSED icon's screen y.
    public static Geometry Compute(Vector2 screen, Rect safe, float top, float shipY, int rows, Rect side = default(Rect), float iconY = -1f)
    {
        var g = new Geometry { rows = Mathf.Clamp(rows, 0, MaxRows) };
        float s = PauseQuickActions.CanvasScaleFor(screen);
        float clear = screen.y * ShipClearShare, margin = screen.y * MarginShare;
        // the keep-clear band: the ship (where the PAUSED!! slam lands) and the PAUSED icon it then flies to, a smaller one
        float lo = shipY - clear, hi = shipY + clear;
        if (iconY >= 0f) { lo = Mathf.Min(lo, iconY - screen.y * IconClearShare); hi = Mathf.Max(hi, iconY + screen.y * IconClearShare); }
        float aboveLow = hi, aboveHigh = Mathf.Min(top, safe.yMax - margin);
        float belowLow = safe.yMin + margin, belowHigh = Mathf.Min(lo, aboveHigh);   // (never up into the strip either)
        var areas = new List<Rect>(3);
        areas.Add(new Rect(safe.x + safe.width * .04f, aboveLow, safe.width * .92f, Mathf.Max(0f, aboveHigh - aboveLow)));
        if (side.width > 0f && side.height > 0f)
            areas.Add(new Rect(side.xMin, Mathf.Max(aboveLow, side.yMin), side.width, Mathf.Max(0f, side.yMax - Mathf.Max(aboveLow, side.yMin))));
        areas.Add(new Rect(safe.x + safe.width * .04f, belowLow, safe.width * .92f, Mathf.Max(0f, belowHigh - belowLow)));

        float need = Mathf.Max(1, g.rows) * RowUnits + 2f * PadUnits + Mathf.Max(0, g.rows - 1) * GapUnits;
        int best = 0; float bestK = -1f;
        for (int i = 0; i < areas.Count; i++)
        {
            float k = Mathf.Min(s, Mathf.Min(areas[i].width / PanelWidthUnits, areas[i].height / need));
            if (k > bestK * 1.01f) { bestK = k; best = i; }   // (a tie keeps the earlier area: above, then beside, then below)
        }
        Rect area = areas[best];
        g.above = best != areas.Count - 1;
        float u = Mathf.Max(.25f, bestK);   // (the height may give way on a tiny window: the rows stay legible to 7 px type)
        g.unit = u;
        float w = Mathf.Floor(PanelWidthUnits * u), h = Mathf.Floor(need * u);
        float x = Mathf.Round(area.center.x - w * .5f);
        float y = g.above ? Mathf.Round(area.yMax - h) : Mathf.Round(area.yMin);
        g.panel = new Rect(x, y, w, h);
        return g;
    }

    // Row `i`'s rect inside the panel (screen px, first row on top).
    public static Rect RowRect(Geometry g, int i)
    {
        float pad = Mathf.Round(PadUnits * g.unit), gap = Mathf.Round(GapUnits * g.unit), rh = RowHeight(g);
        return new Rect(g.panel.xMin + pad, g.panel.yMax - pad - (i + 1) * rh - i * gap, g.panel.width - 2f * pad, rh);
    }

    // The module chips sit in a band along the row's bottom: each is [chip][level] and there are Sockets of them (a filled socket shows its
    // module's chip and level, an open one a dim empty square, a locked one a dim square that says the drone level that opens it).
    public static float ChipPitch(Geometry g) { return Mathf.Floor((ChipUnits + ChipGapUnits + ChipLevelUnits + ChipSpaceUnits) * g.unit); }
    public static Rect ChipRect(Geometry g, Rect row, int k)
    {
        float pad = Mathf.Round(PadUnits * g.unit), chip = Mathf.Floor(ChipUnits * g.unit);
        float x0 = row.xMin + pad * .5f + Mathf.Floor(PictureUnits * g.unit) + pad;
        return new Rect(x0 + k * ChipPitch(g), row.yMin + Mathf.Round(2f * g.unit), chip, chip);
    }
    public static Rect ChipLevelRect(Geometry g, Rect row, int k)
    {
        var chip = ChipRect(g, row, k);
        return new Rect(chip.xMax + Mathf.Round(ChipGapUnits * g.unit), chip.yMin, Mathf.Floor(ChipLevelUnits * g.unit), chip.height);
    }
    // The text region of a row (name, level, line): above the chip band, right of the picture.
    public static Rect TextRegion(Geometry g, Rect row)
    {
        float pad = Mathf.Round(PadUnits * g.unit);
        float x = row.xMin + pad * .5f + Mathf.Floor(PictureUnits * g.unit) + pad;
        float bottom = row.yMin + Mathf.Floor(ChipBandUnits * g.unit);
        return new Rect(x, bottom, Mathf.Max(1f, row.xMax - pad * .5f - x), Mathf.Max(1f, row.yMax - bottom));
    }

    // ---- the view ----
    class RowView
    {
        public RectTransform root;
        public Image backing, picture;
        public Text name, level, line;
        public readonly Image[] chips = new Image[DroneBuild.Sockets];
        public readonly Text[] chipLevels = new Text[DroneBuild.Sockets];
    }

    Canvas canvas;
    CanvasGroup group;
    RectTransform panelRt;
    Image panelBacking;
    int skinWorld = -1;
    Font font;
    readonly RowView[] views = new RowView[MaxRows];
    readonly List<Row> rows = new List<Row>();
    bool shown;
    float shownFor;
    int shownSquad = -1, shownBuild = -1, shownShots = -1;
    Transform icon;
    int iconLookFrame = -999;
    Geometry geometry;

    public static PauseDronePanel Instance { get; private set; }
    void OnEnable() { Instance = this; }
    void Start() { if (canvas == null) Build(); }   // built at scene start: the first lift of the run costs no hitch
    void OnDisable() { if (Instance == this) Instance = null; Open = false; SyncBack(); }

    // ---- tests ----
    public bool Showing => shown;
    public float GroupAlpha => group != null ? group.alpha : 0f;
    public bool BlocksRaycasts => group != null && group.blocksRaycasts;
    public Geometry CurrentGeometry => geometry;
    public IList<Row> CurrentRows => rows;
    public int RowsShown { get { int n = 0; for (int i = 0; i < views.Length; i++) if (views[i] != null && views[i].root.gameObject.activeSelf) n++; return n; } }
    public string NameAt(int i) => views[i] != null && views[i].root.gameObject.activeSelf ? views[i].name.text : null;
    public string LevelAt(int i) => views[i] != null && views[i].root.gameObject.activeSelf ? views[i].level.text : null;
    public string LineAt(int i) => views[i] != null && views[i].root.gameObject.activeSelf ? views[i].line.text : null;
    public Sprite PictureAt(int i) => views[i] != null ? views[i].picture.sprite : null;
    public Sprite ChipAt(int i, int k) => views[i] != null && views[i].root.gameObject.activeSelf && views[i].chips[k].gameObject.activeSelf ? views[i].chips[k].sprite : null;
    public string ChipLevelAt(int i, int k) => views[i] != null && views[i].root.gameObject.activeSelf && views[i].chips[k].gameObject.activeSelf ? views[i].chipLevels[k].text : null;
    public Rect PanelRect => geometry.panel;
    public Sprite FrameSprite => panelBacking != null ? panelBacking.sprite : null;
    public int SkinWorld => skinWorld;
    public Color LineColourAt(int i) => views[i] != null ? views[i].line.color : Color.clear;
    public float FrameBorderPx => panelBacking != null && panelBacking.sprite != null ? panelBacking.sprite.border.x / (panelBacking.pixelsPerUnit * panelBacking.pixelsPerUnitMultiplier) : 0f;
    public bool Visible => canvas != null && canvas.enabled;
    public void StepForTest(bool show, Vector2 shipScreen, float dt, float iconY = -1f) { Step(show, shipScreen, dt, iconY); }

    void Build()
    {
        var holder = new GameObject("PauseDronePanelCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        holder.transform.SetParent(transform, false);
        canvas = holder.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortOrder;
        canvas.pixelPerfect = true;
        var scaler = holder.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;   // 1 canvas unit = 1 px: the rects are in screen pixels
        scaler.scaleFactor = 1f;
        group = holder.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;     // never takes a press: a touch anywhere resumes
        group.interactable = false;
        font = AtlasLogUi.FindFont();
        var back = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        back.transform.SetParent(holder.transform, false);
        panelRt = Corner((RectTransform)back.transform);
        panelBacking = back.GetComponent<Image>();
        panelBacking.color = Backing;
        panelBacking.type = Image.Type.Sliced;
        panelBacking.raycastTarget = false;
        for (int i = 0; i < MaxRows; i++) views[i] = BuildRow(panelRt, i);
        canvas.enabled = false;
    }

    RowView BuildRow(Transform parent, int i)
    {
        var v = new RowView();
        var go = new GameObject("DroneRow" + i, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        v.root = Corner((RectTransform)go.transform);
        v.backing = go.GetComponent<Image>(); v.backing.color = RowBacking; v.backing.raycastTarget = false;
        var pic = new GameObject("Picture", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        pic.transform.SetParent(v.root, false);
        Corner(pic.rectTransform);
        pic.raycastTarget = false; pic.preserveAspect = true;
        v.picture = pic;
        v.name = MakeText("Name", v.root, TextAnchor.MiddleLeft, AkiraPalette.Bone);
        v.level = MakeText("Level", v.root, TextAnchor.MiddleRight, TagPalette.Reward);
        v.line = MakeText("Line", v.root, TextAnchor.UpperLeft, AkiraPalette.Muted);
        v.line.horizontalOverflow = HorizontalWrapMode.Wrap;
        for (int k = 0; k < DroneBuild.Sockets; k++)
        {
            var chip = new GameObject("Chip" + k, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            chip.transform.SetParent(v.root, false);
            Corner(chip.rectTransform);
            chip.raycastTarget = false; chip.preserveAspect = true;
            v.chips[k] = chip;
            v.chipLevels[k] = MakeText("ChipLevel" + k, v.root, TextAnchor.MiddleLeft, AkiraPalette.Bone);
            chip.gameObject.SetActive(false); v.chipLevels[k].gameObject.SetActive(false);
        }
        go.SetActive(false);
        return v;
    }

    Text MakeText(string name, Transform parent, TextAnchor anchor, Color colour)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        Corner(t.rectTransform);
        t.font = font;
        t.fontStyle = FontStyle.Bold;
        t.alignment = anchor;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.color = colour;
        return t;
    }

    static RectTransform Corner(RectTransform rt)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        return rt;
    }

    static void Set(RectTransform rt, Rect parent, Rect at)
    {
        rt.anchoredPosition = at.position - parent.position;
        rt.sizeDelta = at.size;
    }

    void LateUpdate()   // (after ShotAtomHud's Update: it places its strip, and the panel hangs under it)
    {
        bool show = ShowNow();
        if (!show) { Open = false; SyncBack(); }
        show &= Open;
        Vector2 ship = Vector2.zero; float iconY = -1f;
        if (show) Where(out ship, out iconY);   // (only looked up while it is up)
        Step(show, ship, Time.unscaledDeltaTime, iconY);
    }

    // The ship's place on screen (where the PAUSED!! slam lands: PauseSlam.Begin) and the PAUSED icon it shrinks into.
    void Where(out Vector2 ship, out float iconY)
    {
        if (icon == null && Time.frameCount - iconLookFrame >= 30) { iconLookFrame = Time.frameCount; var go = SceneUtil.FindAny("paused"); icon = go != null ? go.transform : null; }
        var cam = Camera.main;
        ship = new Vector2(ScreenInfo.Width * .5f, ScreenInfo.Height * .3f);
        iconY = -1f;
        if (cam == null) return;
        var live = ShipSpawn.Live;
        if (live != null) { Vector3 p = cam.WorldToScreenPoint(live.transform.position); ship = new Vector2(p.x, p.y); }
        if (icon != null) iconY = cam.WorldToScreenPoint(icon.position).y;
    }

    void Step(bool show, Vector2 shipScreen, float dt, float iconY)
    {
        if (!show)
        {
            if (shown) { shown = false; if (canvas != null) { group.alpha = 0f; canvas.enabled = false; } }   // gone the same frame the finger is down
            return;
        }
        if (canvas == null) Build();
        if (canvas == null) return;
        bool first = !shown;
        if (first) { shown = true; shownFor = 0f; shownSquad = -1; }
        int world = HudSkin.CurrentWorld;
        if (world != skinWorld) { ApplySkin(world); appliedRows = -1; }   // (a new world re-skins and re-lays the frame; nothing per frame otherwise)
        if (first || shownSquad != DroneSquad.Version || shownBuild != DroneBuild.Version || shownShots != ShotAtoms.Version)
        {
            shownSquad = DroneSquad.Version; shownBuild = DroneBuild.Version; shownShots = ShotAtoms.Version;
            Collect(rows);
            Refresh();
        }
        if (first || rows.Count != appliedRows || ScreenInfo.Size != appliedScreen || Mathf.Abs(shipScreen.y - appliedShipY) > 2f || Mathf.Abs(iconY - appliedIconY) > 2f) Place(shipScreen, iconY);
        shownFor += Mathf.Max(0f, dt);
        group.alpha = Mathf.Clamp01(shownFor / FadeInSeconds);
        canvas.enabled = rows.Count > 0;
    }

    Vector2 appliedScreen;
    float appliedShipY, appliedIconY;
    int appliedRows = -1;

    // The frame and text colours of a world (built once per world change).
    void ApplySkin(int world)
    {
        skinWorld = world;
        panelBacking.sprite = HudSkin.DeathPanel(world);
        var line = LineColour(world);
        for (int i = 0; i < MaxRows; i++) views[i].line.color = line;
    }

    // The sliced border's on-screen width: FrameBorderUnits canvas units at the panel's scale (image ppu = sprite ppu x multiplier / reference ppu).
    void ScaleFrame(float unit)
    {
        var sprite = panelBacking.sprite;
        if (sprite == null) return;
        float want = Mathf.Max(1f, FrameBorderUnits * unit);
        panelBacking.pixelsPerUnitMultiplier = sprite.border.x * canvas.referencePixelsPerUnit / (sprite.pixelsPerUnit * want);
    }

    void Refresh()
    {
        for (int i = 0; i < MaxRows; i++)
        {
            var v = views[i];
            bool on = i < rows.Count;
            if (v.root.gameObject.activeSelf != on) v.root.gameObject.SetActive(on);
            if (!on) continue;
            var r = rows[i];
            v.name.text = r.name;
            v.level.text = r.levelLabel;
            v.level.color = r.levelColour;
            v.line.text = r.knockedOut ? "KNOCKED OUT, BACK SOON" : r.line;
            var sprite = IconFor(r.type, r.level);
            v.picture.sprite = sprite;
            v.picture.color = r.knockedOut ? Greyed : Color.white;
            v.picture.enabled = sprite != null;
            for (int k = 0; k < DroneBuild.Sockets; k++)
            {
                var m = r.ModAt(k);
                bool has = m != DroneType.None, open = !has && k < r.socketCount, show = RunLevel.Active;
                v.chips[k].gameObject.SetActive(show); v.chipLevels[k].gameObject.SetActive(show);
                if (!show) continue;
                if (has)
                {
                    var chip = DroneTypes.Icon(m);
                    v.chips[k].sprite = chip; v.chips[k].enabled = chip != null;
                    v.chips[k].color = r.knockedOut ? Greyed : Color.white;   // (a knocked-out drone's modules are paused with it)
                    v.chipLevels[k].text = DroneTypes.LevelWord(r.ModLevelAt(k));
                    v.chipLevels[k].color = r.knockedOut ? Greyed : DronePickDeck.RarityColour(DroneTypes.RarityOf(m));
                }
                else
                {
                    // an open socket: a dim empty square; a locked one: the same, with the drone level that opens it
                    v.chips[k].sprite = null; v.chips[k].enabled = true;
                    v.chips[k].color = open ? EmptySocket : LockedSocket;
                    v.chipLevels[k].text = open ? "" : "L" + DroneBuild.LevelForSocket(k);
                    v.chipLevels[k].color = LockedText;
                }
            }
        }
    }

    void Place(Vector2 shipScreen, float iconY)
    {
        var screen = ScreenInfo.Size;
        appliedScreen = screen; appliedShipY = shipScreen.y; appliedIconY = iconY; appliedRows = rows.Count;
        Rect safe = ScreenInfo.SafeArea;
        // under the drone strip's place, and under the DRONES button where that hangs lower
        float top = Mathf.Min(StripBottom(safe, screen), PauseQuickActions.DronesRect(TopBand.FrameFor(safe, screen), screen).yMin - 4f);
        var g = Compute(screen, safe, top, shipScreen.y, rows.Count, SideArea(safe, screen), iconY);
        geometry = g;
        Set(panelRt, new Rect(0f, 0f, 0f, 0f), g.panel);
        ScaleFrame(g.unit);
        int nameFont = Mathf.Max(MinFont, Mathf.RoundToInt(NameFontUnits * g.unit));
        int lineFont = Mathf.Max(MinFont, Mathf.RoundToInt(LineFontUnits * g.unit));
        float pad = Mathf.Round(PadUnits * g.unit);
        for (int i = 0; i < rows.Count; i++)
        {
            var v = views[i];
            Rect r = RowRect(g, i);
            Set(v.root, g.panel, r);
            float pic = Mathf.Floor(PictureUnits * g.unit);
            var picRect = new Rect(r.xMin + pad * .5f, Mathf.Round(r.center.y - pic * .5f), pic, pic);
            Set(v.picture.rectTransform, r, picRect);
            // the chip band along the bottom (up to three chips with their levels), the text above it
            var text = TextRegion(g, r);
            float tx = text.xMin, tw = text.width;
            int chipFont = Mathf.Max(MinFont, Mathf.RoundToInt(ChipFontUnits * g.unit));
            for (int k = 0; k < DroneBuild.Sockets; k++)
            {
                Set(v.chips[k].rectTransform, r, ChipRect(g, r, k));
                v.chipLevels[k].fontSize = chipFont;
                Set(v.chipLevels[k].rectTransform, r, ChipLevelRect(g, r, k));
            }
            float half = Mathf.Floor(text.height * .5f);
            v.name.fontSize = nameFont; v.level.fontSize = nameFont; v.line.fontSize = lineFont;
            float levelW = Mathf.Min(tw * .45f, Mathf.Round(110f * g.unit));
            Set(v.name.rectTransform, r, new Rect(tx, text.yMax - half, tw - levelW, half));
            Set(v.level.rectTransform, r, new Rect(tx + tw - levelW, text.yMax - half, levelW, half));
            Set(v.line.rectTransform, r, new Rect(tx, text.yMin, tw, text.height - half));
            v.line.resizeTextForBestFit = true;
            v.line.resizeTextMinSize = MinFont;
            v.line.resizeTextMaxSize = lineFont;
        }
    }

    // The free area right of the drone strip, under the score board (empty with no strip).
    static Rect SideArea(Rect safe, Vector2 screen)
    {
        var strip = ShotAtomHud.Instance;
        if (strip == null || strip.CurrentGeometry.rows <= 0) return default(Rect);
        var g = strip.CurrentGeometry;
        float left = ShotAtomHud.BlockRect(g).xMax + 6f, right = safe.xMax - screen.x * .02f;
        return new Rect(left, safe.yMin, Mathf.Max(0f, right - left), Mathf.Max(0f, g.top - safe.yMin));
    }

    // The y the panel's top band may start from: under the drone strip's block (or the score board when the strip is empty).
    static float StripBottom(Rect safe, Vector2 screen)
    {
        var strip = ShotAtomHud.Instance;
        if (strip != null && strip.CurrentGeometry.rows > 0) return ShotAtomHud.BlockRect(strip.CurrentGeometry).yMin - 4f;
        if (strip != null && strip.CurrentHud.height > 0f) return strip.CurrentHud.yMin - 4f;
        return safe.yMax - screen.y * .2f;
    }
}

public static class PauseDronePanelBootstrap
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
        if (Object.FindFirstObjectByType<PauseDronePanel>() != null) return;
        new GameObject(PauseDronePanel.HostName).AddComponent<PauseDronePanel>();
    }
}
