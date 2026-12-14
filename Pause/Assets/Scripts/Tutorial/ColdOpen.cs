using UnityEngine;
using UnityEngine.UI;

// THE FIRST PAUSE, drawn (docs/tutorial.md): the playable cold open that a first launch's TAP TO START goes into,
// on top of the home screen's intro (HomeIntro) and its Space, before the first real run.
//
// ColdOpenSim is the clock and the rules (pure, fake-clock tested); this class reads the finger, builds the pieces
// and places them each frame. Nothing here is new art: the ship is Neon Comet's own hull frame, the boss is the
// Space boss's body drawn dim through the intro's neon shader, the curtain is its shot, and the bars, signs, ring,
// freeze and pips are drawn in code in the intro's neon red and white. Pink is the Space cue, and this is Space.
//
// The ship rides above the finger; the signs sit in the top band and move to the bottom when the finger is high, so
// a prompt is never under it. A tap on a sign puts it out. SKIP (Android Back does the same) is on screen only for a
// replay of a passed tutorial or the update's pull-only lesson: the first launch cannot be skipped (SkipAllowed).
// 1.3.0: TWO LESSONS (ColdOpenSim.pullLesson). After the blink past the curtain the boss stays, the ship's own charge
// drawing (WeaponArt) fills at its nose, PULL BACK lights, and THE SLINGSHOT shows the pull (2026-12-13: players kept
// tapping): a ghost fingertip presses under the ship, drags straight down on an elastic band from the ship's wings, the
// ship stretches back with it, and the band snaps; chevrons run down the ship's sides. It plays with the finger lifted
// too. A held finger gets a live band that tightens as it comes down, and taps in a row light a stronger hint (the
// demonstration grows, draws its track, and the line says DON'T TAP); one real pull of the held finger
// (PullBackDetector) fires a shot into the boss.
// The tutorial counts as done (HasDoneTut) the moment that shot fires (the moment the curtain is passed, with the
// lesson off), or on SKIP; then the first real run
// loads, where the first-time hints (FirstTimeHints) name everything else as it appears. The way out is the game's
// own gateway: the vortex opens at the ship, the ship dives in (the exit, ColdOpenHandOff.Exit*), and the run begins
// with its portal arrival at the same place (SKIP leaves at once; the run's arrival is then its whole gateway).
// There is no song here: the home music the intro started fades out as the cold open takes the screen (MusicFadeSeconds)
// and stays silent through it; the run's own music starts with the run, as after any PLAY.
public class ColdOpen : MonoBehaviour
{
    public const string DoneKey = "HasDoneTut";          // (ProgressSnapshot.TutorialKey: synced, merged by OR)
    public const string RunScene = "gameS1";
    public const string CanvasName = "~ColdOpenUi";

    public static bool Done { get { return PlayerPrefs.GetString(DoneKey) == "true"; } }
    // The next TAP TO START plays it: never passed, or a replay was asked for (Options > Tutorial).
    public static bool Due { get { return !Done || IntroLaunch.Replay; } }

    // Plays the cold open from anywhere: the home screen loads on its lit sign and TAP TO START (no gate), and the
    // tap goes into play. Options > Tutorial, and every PLAY before the cold open was ever passed.
    public static System.Action<string> LoadHome = name => MenuNav.Load(name);
    public static void Launch()
    {
        IntroLaunch.ArmReplay();
        LoadHome(IntroLaunch.HomeScene);
    }

    // The tutorial is done: the flag (kept by the cloud save), and First Flight.
    public static void MarkDone()
    {
        if (!Done)
        {
            PlayerPrefs.SetString(DoneKey, "true");
            // (the pass: the file is written at the hand-off, behind its held frame, not under the blink -- SaveOwed; a
            // trip to the background before then writes it too, PrefsSaverRunner)
            if (holdSave) { PrefsSaver.MarkDirty(); saveOwed = true; }
            else PrefsSaver.SaveNow();
        }
        FirstFlightRamp.Arm();   // the run that follows starts gently
        AchievementTracker.OnTutorialDone();
    }

    // What passing the curtain (or SKIP) does. Tests and the screen-fit rig replace it. On a pass it is called
    // PassDeferFrames frames after the blink (nothing of it is seen, and the blink's frame has enough to do), and the
    // tutorial flag's disk write waits for the hand-off.
    public static System.Action Completed = MarkDone;
    public const int PassDeferFrames = 2;
    // The second lesson was passed with a real pull: the pilot flies PULL BACK from here (unless they chose a mode in
    // Options). Tests and the screen-fit rig replace it.
    public static System.Action PullPassed = UltimateSettings.OnTutorialPull;
    // Tests (TestHarness.Sandbox pins false, so every suite written for the one-lesson cold open runs as it always
    // has; the pull-back suites and previews set true). Null in the game: the feature flag decides.
    public static bool? PullLessonOverride;
    // FIRST LAUNCH CANNOT BE SKIPPED (user, 2026-12-13: "folks cannot skip it either"): while the tutorial has never been
    // passed (Done false: the first launch, or PLAY before it was ever passed) there is no SKIP button and Android Back is
    // consumed and does nothing. A replay of a passed tutorial (Options > Tutorial) and the update's pull-only lesson
    // (TriggerLesson: an existing pilot) keep SKIP. Decided once, in Build. Tests (TestHarness.Sandbox pins true, so the
    // suites that skip through it run as they always have; ColdOpenTest's first-launch checks set false). Null in the game.
    public static bool? SkipOverride;
    public static bool SkipAllowed { get { return SkipOverride ?? Done; } }
    bool skippable;
    public bool Skippable { get { return skippable; } }
    // The 1.3.0 update's pull-only lesson (TriggerLesson): decided in Build (TriggerLesson.Due while the full cold open is
    // not). It marks TriggerLesson done instead of the tutorial (already done). Tests and the screen-fit rig replace it.
    public static System.Action LessonCompleted = TriggerLesson.MarkDone;
    public bool PullOnly { get { return sim.pullOnly; } }
    static bool holdSave, saveOwed;
    public static bool SaveOwed { get { return saveOwed; } }

    // Into the first real run, exactly as PLAY does it (startMenu.play). Tests replace it.
    public static System.Action LoadRun = DefaultLoadRun;
    public static void DefaultLoadRun()
    {
        startMenu.youAreInTutorial = false;
        moveBackGround.speed = 0f;
        score.totalCurrency = 0;
        // The run carries on in Space, whatever the pilot's start rule says: pinned like a replay (the pin goes when
        // the pilot next goes home, GameStateReset). It still arrives through the gateway (ColdOpenHandOff.EntryDue).
        WorldManager.PinStartWorld(0);
        if (preload != null) { preload.allowSceneActivation = true; preload = null; }
        else MenuNav.Load(RunScene);
    }

    // gameS1 is read and built in the background while the cold open plays, activation held: the hand-off then only
    // has to switch it on. Tests replace it (and count); out of play nothing loads.
    static AsyncOperation preload;
    public static bool Preloading { get { return preload != null; } }
    public static System.Action<string> BeginPreload = DefaultBeginPreload;
    public static void DefaultBeginPreload(string scene)
    {
        if (!Application.isPlaying || preload != null) return;
        preload = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(scene);
        if (preload != null) preload.allowSceneActivation = false;
    }

    // The zoom from the home screen's view out to the run's, over the bars' drop.
    public const float ZoomSeconds = ColdOpenSim.BarsDropSeconds;
    public static float ZoomK(float clock) { return IntroSim.Ease.InOut(Mathf.Clamp01(clock / ZoomSeconds)); }
    // The run's camera size on this screen (CameraFit's rule for the gameplay scenes).
    public static float RunCameraSize()
    {
        return CameraFit.ComputeSize(CameraFit.AuthoredSize, CameraFit.GameplayHalfWidth, ScreenInfo.Width, ScreenInfo.Height);
    }

    // Every cue the sim raised, after its sound and haptic (tests).
    public static event System.Action<ColdOpenSim.Cue> Cued;

    public static ColdOpen Instance { get; private set; }

    // Sorting, inside the intro's world: over the stand-in sign (0..1), under the doors (2000).
    public const int DrainOrder = -338, BossOrder = 6, CurtainOrder = 10, GateOrder = 14, ShipOrder = 20, BarOrder = 25, RingOrder = 40, FreezeOrder = 50, PipOrder = 60;
    public const int BeamOrder = 12, ChargeOrder = 24, DemoOrder = 38;
    // the slingshot: the band (mock px), its glow, the tap-spam hint's growth and track
    public const float BandPx = 2.5f, BandStretchPx = 2f, BandGlowPx = 12f, HelpGrow = .15f;
    public const int TrackDots = 5;
    public const float TrackDotPx = 7f;
    public const int Chevrons = 3;                    // a side
    public const float ChevronPx = 13f, ChevronThickPx = 3.5f, ChevronGapPx = 15f, ChevronLean = 38f;
    public const int Shots = 13;
    public const float ShipPx = 58f, BossPx = 240f, ShotPx = 22f, RingPx = 56f;   // (ShipPx: the mock's; the ship is drawn at the run's own size, ShipShare)
    // The home music fades out over this, from the moment the cold open begins (then it is stopped).
    public const float MusicFadeSeconds = .6f;
    public const float SignUnits = 94f, SubUnits = 24f, SkipUnits = 22f;    // type sizes on the 800-unit canvas
    public const float SkipW = 132f, SkipH = 56f, SkipPad = 22f;            // the pill, and the extra reach of its tap
    // From the safe area's top and right: the whole tap area stays clear of a rounded corner and of a corner camera hole.
    public const float SkipMargin = SkipPad + 30f;
    public const float SkipInkUnits = 3f;                                       // the plate's ink outline (BackButton.InkDp)

    public static readonly Color Red = HomeIntro.SeamRed;
    public static readonly Color Ink = new Color32(0xf4, 0xee, 0xf8, 0xff);

    public ColdOpenSim Sim { get { return sim; } }
    public bool Built { get { return built; } }
    public bool Left { get { return left; } }
    // The gateway is open and taking the ship (the run is asked for when it has: Left).
    public bool Exiting { get { return exiting; } }
    public float ExitTime { get { return exitTime; } }
    public SpriteRenderer Gate { get { return gate; } }
    public Text Sign { get { return sign; } }
    public Text Sub { get { return sub; } }
    public Text SkipLabel { get { return skipLabel; } }
    public RectTransform SkipRect { get { return skipRect; } }
    public RectTransform SignRect { get { return signRect; } }
    public Canvas Ui { get { return canvas; } }
    public SpriteRenderer Ship { get { return ship; } }
    public SpriteRenderer Boss { get { return boss; } }
    public SpriteRenderer Ring { get { return ring; } }
    public SpriteRenderer Shot(int i) { return shots[i]; }
    public SpriteRenderer Bar(int i) { return bars[i]; }
    public SpriteRenderer Pip(int i) { return pips[i]; }
    // Lesson two's pieces: the charge drawing at the nose, the demonstration (ghost, ring, chevron bars), the shot.
    public SpriteRenderer Charge { get { return charge; } }
    public SpriteRenderer PullGhost { get { return pullGhost; } }
    public SpriteRenderer PullRing { get { return pullRing; } }
    public SpriteRenderer Chevron(int i) { return chevrons[i]; }
    public SpriteRenderer Band(int i) { return bands[i]; }
    public SpriteRenderer PullDot { get { return pullDot; } }
    public SpriteRenderer TrackDot(int i) { return track[i]; }
    public SpriteRenderer Beam { get { return beam; } }

    readonly ColdOpenSim sim = new ColdOpenSim();
    HomeIntro intro;
    Camera cam;
    bool built, left, wasDown, exiting, completed;
    int completeIn = -1, prewarmStep;
    float rate, drain, exitTime, homeBase = 1f;
    Vector2 exitAt;
    AudioSource home;
    float musicClock;
    float menuSize, runSize, shipShare = ShipPx / ColdOpenSim.MockW;
    int shipId = ShipId.Starter;

    // The ship's drawn width as a share of the view's width: the flown ship's in the run.
    public float ShipShare { get { return shipShare; } }
    public int ShipFlown { get { return shipId; } }
    public float MenuCameraSize { get { return menuSize; } }
    public float RunSize { get { return runSize; } }

    SpriteRenderer ship, ghost, boss, bossGlow, ring, ringPulse, strip, stripGlow, drainVeil, edge, gate, gateCore, gateSparks;
    readonly SpriteRenderer[] bars = new SpriteRenderer[2], barGlows = new SpriteRenderer[2];
    readonly SpriteRenderer[] freezeBars = new SpriteRenderer[2];
    readonly SpriteRenderer[] shots = new SpriteRenderer[Shots], shards = new SpriteRenderer[Shots];
    readonly SpriteRenderer[] pips = new SpriteRenderer[ColdOpenSim.Pips * 2];
    SpriteRenderer charge, pullGhost, pullRing, beam, beamGlow, hitFlash, pullDot, snapFlash;
    readonly SpriteRenderer[] bands = new SpriteRenderer[2], bandGlows = new SpriteRenderer[2];
    readonly SpriteRenderer[] track = new SpriteRenderer[TrackDots];
    readonly SpriteRenderer[] chevrons = new SpriteRenderer[Chevrons * 2 * 2];   // (side, row, bar)
    readonly Rect[] barFrom = new Rect[2];
    Material neon;
    MaterialPropertyBlock block;
    Texture2D ringTex, edgeTex;
    Sprite ringSprite, edgeSprite, white, soft;

    Canvas canvas;
    RectTransform signRect, skipRect;
    Text sign, sub, skipLabel;
    Image skipPlate, skipInk;
    CelPress skipPress;
    bool skipHeld, skipOver;
    public Image SkipPlate { get { return skipPlate; } }
    public Image SkipInk { get { return skipInk; } }
    public bool SkipHeld { get { return skipHeld; } }
    Image signGlow;
    CanvasGroup signGroup;

    static readonly int ClipId = Shader.PropertyToID("_Clip");
    static readonly int GreyId = Shader.PropertyToID("_Grey");
    static readonly int BrightId = Shader.PropertyToID("_Bright");

    // The intro's tap to start went into play: the cold open takes the screen from here.
    public static ColdOpen Begin(HomeIntro intro)
    {
        if (intro == null) return null;
        var go = new GameObject("~ColdOpen") { layer = 2 };
        go.transform.SetParent(intro.transform, false);
        var open = go.AddComponent<ColdOpen>();
        open.intro = intro;
        open.Build();
        return open;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        BackdropAtlas.Kill(ringSprite); BackdropAtlas.Kill(edgeSprite);
        BackdropAtlas.Kill(ringTex); BackdropAtlas.Kill(edgeTex);
    }

    // ------------------------------------------------------------------ build

    public bool Build()
    {
        if (built) return true;
        if (intro == null || !intro.Built) return false;
        Instance = this;
        built = true;
        cam = intro.Cam != null ? intro.Cam : Camera.main;
        white = intro.WhiteSprite; soft = intro.SoftSprite; neon = intro.NeonMaterial;
        block = new MaterialPropertyBlock();
        MakeSprites();

        drainVeil = Make("drain", white, DrainOrder, null); drainVeil.color = new Color(0f, 0f, 0f, 0f);

        var def = BossCatalog.ForWorld(0);
        Sprite body = def != null ? BossArt.Body(def, BossArt.IdleStart(def)) : null;
        Sprite shotArt = def != null ? BossArt.Shot(def, 0) : null;
        bossGlow = Make("boss glow", soft, BossOrder - 1, null);
        boss = Make("boss", body, BossOrder, neon);
        stripGlow = Make("curtain glow", soft, CurtainOrder - 1, null);
        strip = Make("curtain line", white, CurtainOrder, null);
        for (int i = 0; i < Shots; i++)
        {
            shots[i] = Make("curtain shot " + i, shotArt != null ? shotArt : soft, CurtainOrder + 1, shotArt != null ? neon : null);
            shards[i] = Make("curtain shard " + i, white, CurtainOrder + 2, null);
        }

        // The ship is the one the run will fly (the starter on a first launch), at the run's own size on screen.
        shipId = ShipId.Equipped();
        Sprite hull = shopingShips.SpriteFor(shipId);
        if (hull == null) { shipId = ShipId.Starter; hull = ShipHullArt.StockRest(ShipId.Starter); }
        // the gateway the ship leaves through (the portal's own frames), under the ship
        gate = Make("gate", TeleportPortalSprites.FrameAt(0), GateOrder, null);
        gateCore = Make("gate core", TeleportPortalSprites.FrameAt(4), GateOrder + 1, null);
        gateSparks = Make("gate sparks", TeleportPortalSprites.FrameAt(8), GateOrder + 2, null);
        ghost = Make("ship ghost", hull, ShipOrder - 2, null);
        for (int i = 0; i < 2; i++)
        {
            barGlows[i] = Make("bar glow " + i, soft, BarOrder - 7, null);
            bars[i] = Make("bar " + i, white, BarOrder - 6, null);
        }
        ship = Make("ship", hull, ShipOrder, null);
        // lesson two: the shot, the charge at the nose, the pull's demonstration
        beamGlow = Make("shot glow", soft, BeamOrder, null);
        beam = Make("shot", white, BeamOrder + 1, null);
        hitFlash = Make("boss hit", soft, BossOrder + 1, null);
        charge = Make("charge", WeaponArt.Charge(shipId, 0), ChargeOrder, null);
        pullGhost = Make("pull ghost", hull, DemoOrder, null);
        for (int i = 0; i < chevrons.Length; i++) chevrons[i] = Make("pull chevron " + i, white, DemoOrder + 1, null);

        for (int i = 0; i < 2; i++)
        {
            bandGlows[i] = Make("pull band glow " + i, soft, DemoOrder - 2, null);
            bands[i] = Make("pull band " + i, white, DemoOrder - 1, null);
        }
        for (int i = 0; i < TrackDots; i++) track[i] = Make("pull track " + i, soft, DemoOrder, null);
        snapFlash = Make("pull snap", soft, DemoOrder + 1, null);
        pullDot = Make("pull dot", soft, DemoOrder + 2, null);
        pullRing = Make("pull ring", ringSprite, DemoOrder + 3, null);
        ringPulse = Make("ring pulse", ringSprite, RingOrder, null);
        ring = Make("ring", ringSprite, RingOrder + 1, null);
        edge = Make("freeze edge", edgeSprite, FreezeOrder, null);
        for (int i = 0; i < 2; i++) freezeBars[i] = Make("freeze bar " + i, white, FreezeOrder + 1, null);
        for (int i = 0; i < pips.Length; i++) pips[i] = Make("pip " + i, white, PipOrder, null);

        BuildUi();

        // where the logo's two bars are right now: they drop from there
        Vector3 origin = intro.transform.position;
        for (int i = 0; i < 2; i++)
        {
            Rect r = intro.BarRect(i);
            barFrom[i] = new Rect(r.x - origin.x, r.y - origin.y, r.width, r.height);
        }

        float hw, hh;
        ViewExtents(out hw, out hh);

        // The run's view, ship size and perch, so nothing changes scale or place when the run takes over.
        menuSize = cam != null && cam.orthographic ? cam.orthographicSize : hh;
        runSize = Mathf.Max(menuSize, RunCameraSize());
        float aspect = hh > 0f ? hw / hh : 9f / 19.5f;
        float runViewW = runSize * aspect * 2f;
        if (hull != null && runViewW > 0f)
            shipShare = hull.bounds.size.x * shopingShips.NormalizedHullScale(hull) * ShipScale.Main / runViewW;
        float perch = (ShipReach.BaseFingerOffset + ShipReach.MmToWorld(ShipReach.ExtraFingerMm, ScreenInfo.Dpi, ScreenInfo.Height, runSize * 2f)) * PerchSettings.Scale;
        // (in mock px of the run's view: the sim's unit there is the smaller of width / 390 and height / 844)
        float runUnit = IntroLayout.Compute(runViewW, runSize * 2f).unit;
        if (runUnit > 0f) sim.SetPerch(perch * PerchSettings.SinTilt / runUnit, perch * PerchSettings.CosTilt / runUnit);

        // No music under the first flight: the home music fades from here (Apply) and is stopped.
        home = MenuMusic.HushForTutorial();
        float musicBus = SoundSettings.MusicGain;
        homeBase = home != null && musicBus > .001f ? home.volume / musicBus : 1f;
        musicClock = 0f;

        // Lesson two belongs to the pull-back ultimate; and the install's default way to fire is decided before this
        // cold open can set the tutorial flag (UltimateSettings.Resolve: a new pilot gets PULL BACK).
        UltimateSettings.Resolve();
        // An existing pilot after the update: only the pull (TriggerLesson); the full cold open always wins.
        sim.pullOnly = !Due && TriggerLesson.Due;
        skippable = SkipAllowed;
        if (skipRect != null) skipRect.gameObject.SetActive(skippable);   // the first launch has no SKIP at all
        sim.pullLesson = sim.pullOnly || (PullLessonOverride ?? UltimateSettings.Available);
        sim.Raise = OnCue;
        sim.Begin(hw, hh, IntroLayout.Compute(hw * 2f, hh * 2f).unit);
        Apply(0f);
        if (Application.isPlaying)
        {
            var menu = Object.FindFirstObjectByType<startMenu>();
            if (menu != null) menu.enabled = false;   // (the held menu need not re-lay itself out as the view zooms)
        }
        if (BeginPreload != null) BeginPreload(RunScene);
        return true;
    }

    SpriteRenderer Make(string name, Sprite sprite, int order, Material material)
    {
        var go = new GameObject(name) { layer = 2 };
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        if (material != null) sr.sharedMaterial = material;
        sr.enabled = false;
        return sr;
    }

    void MakeSprites()
    {
        // ring: a thin white ring with a dot at its centre (the mock's touch ring). edge: nothing in the middle,
        // rising to the frame's edges (the freeze's red inner glow).
        const int n = 64;
        ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        edgeTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var rp = new Color32[n * n];
        var ep = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = (x + .5f) / n, fy = (y + .5f) / n;
                float d = Mathf.Sqrt((fx - .5f) * (fx - .5f) + (fy - .5f) * (fy - .5f)) * 2f;
                rp[y * n + x] = new Color32(255, 255, 255, (byte)(RingAlpha(d) * 255f));
                ep[y * n + x] = new Color32(255, 255, 255, (byte)(EdgeAlpha(fx, fy) * 255f));
            }
        ringTex.SetPixels32(rp); ringTex.Apply(false, true);
        edgeTex.SetPixels32(ep); edgeTex.Apply(false, true);
        ringSprite = Sprite.Create(ringTex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n, 0, SpriteMeshType.FullRect);
        edgeSprite = Sprite.Create(edgeTex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n, 0, SpriteMeshType.FullRect);
        ringSprite.hideFlags = edgeSprite.hideFlags = HideFlags.HideAndDontSave;
    }

    // The ring's alpha at `d` (0 centre .. 1 edge of the sprite): the dot, then the ring near the rim.
    public static float RingAlpha(float d)
    {
        float dot = Mathf.Clamp01((.2f - d) / .06f);
        float band = Mathf.Clamp01(1f - Mathf.Abs(d - .86f) / .07f);
        return Mathf.Max(dot, band);
    }

    // The freeze's inner glow at a point of the frame (0..1 each way).
    public static float EdgeAlpha(float fx, float fy)
    {
        float e = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
        float a = Mathf.Clamp01(1f - e / .16f);
        return a * a;
    }

    void BuildUi()
    {
        canvas = CodexUi.NewOverlayCanvas(CanvasName, 60, false, CodexUi.TapUnits, CodexUi.TextUnits);
        canvas.transform.SetParent(transform, false);
        Font font = intro.Prompt != null && intro.Prompt.font != null ? intro.Prompt.font : CodexUi.FindFont();
        FontStyle style = intro.Prompt != null ? intro.Prompt.fontStyle : FontStyle.Bold;

        var holder = new GameObject("Sign", typeof(RectTransform), typeof(CanvasGroup));
        holder.transform.SetParent(canvas.transform, false);
        signRect = (RectTransform)holder.transform;
        signGroup = holder.GetComponent<CanvasGroup>();
        signGroup.blocksRaycasts = false; signGroup.interactable = false;

        signGlow = CodexUi.NewImage("Glow", signRect, soft, new Color(Red.r, Red.g, Red.b, .32f));
        signGlow.raycastTarget = false;
        CodexUi.Stretch(signGlow.rectTransform);
        signGlow.rectTransform.offsetMin = new Vector2(-30f, -24f);
        signGlow.rectTransform.offsetMax = new Vector2(30f, 24f);

        // (no best-fit on the big word: best-fit asks the dynamic font for every size it tries in one frame, and at a tablet's
        // scale the sign's sizes overflowed Orbitron's 4096 atlas -- "Failed to update dynamic font", glyphs dropped. ApplyUi
        // fits one size from the word's advances instead: SignSizeFor)
        sign = NeonText("Word", signRect, font, style, Mathf.RoundToInt(SignUnits), Color.white);
        var srt = sign.rectTransform;
        srt.anchorMin = new Vector2(0f, 0f); srt.anchorMax = new Vector2(1f, 1f);
        srt.offsetMin = new Vector2(0f, SubUnits + 8f); srt.offsetMax = Vector2.zero;

        sub = NeonText("Sub", signRect, font, style, Mathf.RoundToInt(SubUnits), Ink);
        OneSizeText.Apply(sub, Mathf.CeilToInt(CodexUi.TextUnits), Mathf.RoundToInt(SubUnits));
        var brt = sub.rectTransform;
        brt.anchorMin = new Vector2(0f, 0f); brt.anchorMax = new Vector2(1f, 0f);
        brt.pivot = new Vector2(.5f, 0f);
        brt.offsetMin = Vector2.zero; brt.offsetMax = new Vector2(0f, SubUnits + 8f);

        // SKIP in the game's NEUTRAL button style, drawn as the shared BACK is (BackButton; user, 2026-12-01): BONE Orbitron at one
        // fitted size (OneSizeText) with an ink stroke, on the CARD plate (#151B30) inside an INK outline (SkipInkUnits wide), the same
        // cartoon press (CelPress), click and light haptic (BackButton.Feedback). Its tap area (the plate and SkipPad round it) is
        // over 44 pt; it sits top right inside the safe area (Layout).
        var skip = new GameObject("Skip", typeof(RectTransform));
        skip.transform.SetParent(canvas.transform, false);
        skipRect = (RectTransform)skip.transform;
        skipRect.anchorMin = skipRect.anchorMax = skipRect.pivot = new Vector2(1f, 1f);
        skipRect.sizeDelta = new Vector2(SkipW, SkipH);
        skipInk = CodexUi.NewImage("Ink", skipRect, white, TagPalette.Ink);
        skipInk.raycastTarget = false;
        CodexUi.Stretch(skipInk.rectTransform);
        skipPlate = CodexUi.NewImage("Plate", skipRect, white, TagPalette.NeutralPlate);
        skipPlate.raycastTarget = false;
        CodexUi.Stretch(skipPlate.rectTransform);
        skipPlate.rectTransform.offsetMin = new Vector2(SkipInkUnits, SkipInkUnits);
        skipPlate.rectTransform.offsetMax = new Vector2(-SkipInkUnits, -SkipInkUnits);
        Font ui = font != null && font.name.StartsWith("Orbitron") ? font : CodexUi.FindFont();   // (the game's UI face)
        skipLabel = CodexUi.NewText("Label", skipRect, ui, "SKIP", Mathf.RoundToInt(SkipUnits), TagPalette.Neutral, TextAnchor.MiddleCenter);
        skipLabel.fontStyle = FontStyle.Bold;
        skipLabel.raycastTarget = false;
        OneSizeText.Apply(skipLabel, Mathf.CeilToInt(CodexUi.TextUnits), Mathf.RoundToInt(SkipUnits));
        CodexUi.Stretch(skipLabel.rectTransform);
        skipLabel.rectTransform.offsetMin = new Vector2(10f, 4f);
        skipLabel.rectTransform.offsetMax = new Vector2(-10f, -4f);
        var ink = skipLabel.gameObject.AddComponent<Outline>();
        ink.effectColor = TagPalette.Ink;
        ink.effectDistance = new Vector2(1.5f, -1.5f);
        skipPress = CelPress.AddTo(skip, skipRect);
    }

    // White type in a red glow: the sign's lit tube (two red outlines, tight and wide, around a white core).
    // The sign's type size (canvas units) for `word` in a band `width` wide: SignUnits when it fits, else as large as fits, never
    // under the canvas's body size. Measured from the glyph advances at one small size (SignMeasureSize) -- advances scale with
    // the size -- so the font is asked for one extra small size, never for the run of large ones best-fit would try.
    public const int SignMeasureSize = 32;
    public const float SignOutlineRoom = 10f;   // the wide outline's 4 units each side, and a little air
    // The sign's size for each word at the band's current width (measured once a word: SignWarm does it ahead of time).
    readonly int[] signSizes = new int[ColdOpenSim.Words];
    float signSizesWidth = -1f;

    int SignSize(string word, float w)
    {
        if (!Mathf.Approximately(w, signSizesWidth)) { signSizesWidth = w; System.Array.Clear(signSizes, 0, signSizes.Length); }
        int i = WordIndex(word);
        if (signSizes[i] == 0) signSizes[i] = SignSizeFor(sign.font, sign.fontStyle, word, w - SignOutlineRoom);
        return signSizes[i];
    }

    static int WordIndex(string word)
    {
        for (int i = 1; i < ColdOpenSim.Words; i++) if (ColdOpenSim.Text((ColdOpenSim.Word)i) == word) return i;
        return 0;
    }

    // The sign's band width on this screen (canvas units).
    float SignBandWidth()
    {
        if (canvas == null) return 120f;
        Rect area = ((RectTransform)canvas.transform).rect;
        float sf = Mathf.Max(canvas.scaleFactor, .0001f);
        Rect safe = ScreenInfo.SafeArea;
        float safeRight = Mathf.Max(0f, ScreenInfo.Width - safe.xMax) / sf, safeLeft = Mathf.Max(0f, safe.xMin) / sf;
        return Mathf.Max(120f, area.width - safeLeft - safeRight - 48f);
    }

    public static int SignSizeFor(Font font, FontStyle style, string word, float width)
    {
        int max = Mathf.RoundToInt(SignUnits), min = Mathf.CeilToInt(CodexUi.TextUnits);
        if (font == null || string.IsNullOrEmpty(word)) return max;
        font.RequestCharactersInTexture(word, SignMeasureSize, style);
        float at = 0f;
        for (int i = 0; i < word.Length; i++)
        {
            CharacterInfo info;
            at += font.GetCharacterInfo(word[i], out info, SignMeasureSize, style) ? info.advance : SignMeasureSize * .6f;
        }
        if (at <= 0f) return max;
        return Mathf.Clamp(Mathf.FloorToInt(width * SignMeasureSize / at), min, max);
    }

    static Text NeonText(string name, RectTransform parent, Font font, FontStyle style, int size, Color colour)
    {
        var t = CodexUi.NewText(name, parent, font, "", size, colour, TextAnchor.MiddleCenter);
        t.fontStyle = style;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        var wide = t.gameObject.AddComponent<Outline>();
        wide.effectColor = new Color(Red.r, Red.g, Red.b, .35f);
        wide.effectDistance = new Vector2(4f, -4f);
        var tight = t.gameObject.AddComponent<Outline>();
        tight.effectColor = new Color(Red.r, Red.g, Red.b, .9f);
        tight.effectDistance = new Vector2(1.5f, -1.5f);
        return t;
    }

    void ViewExtents(out float halfW, out float halfH)
    {
        if (cam != null && cam.orthographic) { halfH = cam.orthographicSize; halfW = halfH * cam.aspect; }
        else { halfW = CameraFit.GameplayHalfWidth; halfH = halfW * 19.5f / 9f; }
    }

    // ------------------------------------------------------------------ input

    void Update()
    {
        if (!built || left) return;
        bool down = TouchInput.IsPressed;
        Vector2 at = TouchInput.Position;
        if (down && !wasDown) PointerDown(at);
        else if (down) PointerMove(at);
        else if (wasDown) PointerUp();
        wasDown = down;
        Step(Mathf.Min(Time.unscaledDeltaTime, .1f));
    }

    // Advance and redraw by dt seconds (tests and previews; Update does the same while playing).
    public void Step(float dt)
    {
        if (!built || left) return;
        // out to the run's field of view while the bars drop (the logo is letting go of the screen)
        if (cam != null && cam.orthographic && runSize > menuSize)
        {
            float size = Mathf.Lerp(menuSize, runSize, ZoomK(sim.clock + dt));
            if (!Mathf.Approximately(cam.orthographicSize, size))
            {
                cam.orthographicSize = size;
                // the sky covers the wider view in this same frame (never a bare edge while it zooms)
                var sky = intro != null && intro.backdrop != null ? intro.backdrop : MenuBackdrop.Instance;
                if (sky != null) sky.Refit();
            }
        }
        float hw, hh;
        ViewExtents(out hw, out hh);
        float unit = IntroLayout.Compute(hw * 2f, hh * 2f).unit;
        if (!Mathf.Approximately(hw, sim.halfW) || !Mathf.Approximately(hh, sim.halfH)) sim.Resize(hw, hh, unit);
        // the pull is measured in millimetres of this screen (the view is zooming during the bars' drop)
        if (hh > 0f && ScreenInfo.Height > 0) sim.SetMmPerUnit(PullBackInput.MmPerPixel * ScreenInfo.Height / (hh * 2f));
        sim.Advance(dt);
        if (exiting) exitTime += dt;
        if (completeIn > 0 && --completeIn == 0) Complete(true);
        Prewarm();
        Apply(dt);
        if (exiting && !left && exitTime >= ColdOpenHandOff.ExitSeconds) Leave();
    }

    Vector2 Local(Vector2 screen)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return Vector2.zero;
        Vector3 w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
        Vector3 c = cam.transform.position;
        return new Vector2(w.x - c.x, w.y - c.y);
    }

    // A screen point on SKIP (with its extra reach), or on the lit sign.
    public bool OnSkip(Vector2 screen) { return skippable && Hit(skipRect, screen, SkipPad); }
    // SKIP's whole tap area in canvas units (the pill and its reach): at least a finger's size on any phone.
    public static Vector2 SkipTapUnits { get { return new Vector2(SkipW + 2f * SkipPad, SkipH + 2f * SkipPad); } }
    public bool OnSign(Vector2 screen) { return sim.SignVisible && Hit(signRect, screen, 0f); }

    bool Hit(RectTransform rt, Vector2 screen, float padUnits)
    {
        if (rt == null) return false;
        // (a screen-space overlay's rects are laid out in screen pixels: the point is already in their world)
        Vector2 p = rt.InverseTransformPoint(new Vector3(screen.x, screen.y, rt.position.z));
        Rect r = rt.rect;
        r.xMin -= padUnits; r.xMax += padUnits; r.yMin -= padUnits; r.yMax += padUnits;
        return r.Contains(p);
    }

    bool uiPress;

    public void PointerDown(Vector2 screen)
    {
        if (!built || left) return;
        uiPress = false;
        // SKIP is a button: it squashes under the finger and skips when the finger lifts on it (slide off to cancel)
        if (OnSkip(screen)) { uiPress = true; skipHeld = skipOver = true; if (skipPress != null) skipPress.Press(); return; }
        if (OnSign(screen)) { uiPress = true; sim.DismissSign(); return; }   // a tap on a sign only puts it out
        sim.Press(Local(screen));
    }

    public void PointerMove(Vector2 screen)
    {
        if (skipHeld)
        {
            bool over = OnSkip(screen);
            if (over != skipOver && skipPress != null) { if (over) skipPress.Press(); else skipPress.Release(); }
            skipOver = over;
        }
        if (!built || left || uiPress) return;
        sim.Move(Local(screen));
    }

    public void PointerUp()
    {
        if (!built || left) return;
        if (skipHeld)
        {
            skipHeld = false;
            if (skipPress != null) skipPress.Release();
            if (skipOver) { uiPress = false; SkipTapped(); return; }
        }
        if (uiPress) { uiPress = false; return; }
        sim.Release();
    }

    // A tap on SKIP: the shared BACK's feel (the press above, its click and light pulse: BackButton.Feedback), then SKIP.
    void SkipTapped()
    {
        BackButton.Feedback();
        Skip();
    }

    public void Skip()
    {
        if (!built || left || !skippable) return;   // (the first launch: SKIP and Back do nothing)
        sim.Skip();
    }

    // ------------------------------------------------------------------ cues

    void OnCue(ColdOpenSim.Cue cue)
    {
        switch (cue)
        {
            case ColdOpenSim.Cue.BarsDrop:
                IntroAudio.PlayBars();
                Haptics.Play(Haptics.Pulse.Light);
                break;
            case ColdOpenSim.Cue.Sign:
                IntroAudio.PlayLetter();                 // the intro's tick and neon buzz, as each sign strikes
                break;
            case ColdOpenSim.Cue.Slow:
                ColdOpenAudio.Play(ColdOpenAudio.Sound.TapeStop);
                break;
            case ColdOpenSim.Cue.Freeze:
                IntroAudio.PlayBars();
                Haptics.Play(Haptics.Pulse.Medium);
                break;
            case ColdOpenSim.Cue.Blink:
                if (Application.isPlaying)
                {
                    Vector3 o = transform.position;
                    TeleportFx.Play(o + (Vector3)sim.lastBlinkFrom, o + (Vector3)sim.lastBlinkTo);   // the run's own blink
                }
                break;
            case ColdOpenSim.Cue.Passed:
                // what is felt and heard lands on the blink (lesson two: on the shot, PullFire); the mark (and its
                // save) a couple of frames later
                if (!sim.pullFired) { ColdOpenAudio.Play(ColdOpenAudio.Sound.Snap); Haptics.Play(Haptics.Pulse.Firm); }
                if (!completed && completeIn < 0) completeIn = PassDeferFrames;
                break;
            case ColdOpenSim.Cue.Crossed:
                // lesson one is done (the blink): the same snap, but the tutorial is not passed yet
                ColdOpenAudio.Play(ColdOpenAudio.Sound.Snap);
                Haptics.Play(Haptics.Pulse.Firm);
                break;
            case ColdOpenSim.Cue.Charged:
                IntroAudio.PlayTick();
                Haptics.Play(Haptics.Pulse.Light);
                break;
            case ColdOpenSim.Cue.PullFire:
                UltimateShotSound.Play(shipId);          // the ship's own shot
                Haptics.Play(Haptics.Pulse.Firm);
                if (PullPassed != null) PullPassed();
                break;
            case ColdOpenSim.Cue.TapHelp:
                // taps in a row: the stronger hint lights with a nudge (the sign strikes again)
                IntroAudio.PlayLetter();
                Haptics.Play(Haptics.Pulse.Medium);
                break;
            case ColdOpenSim.Cue.BossHit:
                ColdOpenAudio.Play(ColdOpenAudio.Sound.Shatter);
                Haptics.Play(Haptics.Pulse.Medium);
                break;
            case ColdOpenSim.Cue.Shatter:
                ColdOpenAudio.Play(ColdOpenAudio.Sound.Shatter);
                break;
            case ColdOpenSim.Cue.PipTick:
                IntroAudio.PlayTick();
                Haptics.Play(Haptics.Pulse.Light);
                break;
            case ColdOpenSim.Cue.Skipped:
                Complete(false);
                Leave();
                break;
            case ColdOpenSim.Cue.Finished:
                BeginExit();
                break;
        }
        if (Cued != null) Cued(cue);
    }

    // The tutorial counts as done: once, whichever way (the pass's deferred frame, SKIP, or the hand-off if neither came).
    void Complete(bool holdTheSave)
    {
        completeIn = -1;
        if (completed) return;
        completed = true;
        holdSave = holdTheSave;
        try
        {
            // the pull-only lesson marks itself, not the tutorial; any cold open that taught the pull marks it too
            if (!sim.pullOnly && Completed != null) Completed();
            if (sim.pullLesson && LessonCompleted != null) LessonCompleted();
        }
        finally { holdSave = false; }
    }

    // The save the pass held back: written at the hand-off (its frame is held on screen while the run loads).
    static void WriteOwedSave()
    {
        if (!saveOwed) return;
        saveOwed = false;
        PrefsSaver.SaveNow();
    }

    // ------------------------------------------------------------------ prewarm

    // Everything the pass frame and the way out would otherwise build or load on the spot, made ready while the pilot is
    // still flying the HOLD (and the curtain's approach): one piece a frame, so no frame carries it all. The run's own
    // blink effect (its runner, voice, clip and flash rigs: TeleportFx.Prewarm), the snap's and the shatter's voices
    // (ColdOpenAudio.Prewarm), the later signs' type sizes and glyphs, the gateway's frames.
    public bool Prewarmed { get { return prewarmStep >= PrewarmSteps; } }
    const int PrewarmSteps = 7;

    void Prewarm()
    {
        if (prewarmStep >= PrewarmSteps || sim.beat == ColdOpenSim.Beat.BarsDrop) return;
        switch (prewarmStep)
        {
            case 0: if (ColdOpenAudio.Prewarm()) prewarmStep++; break;
            case 1: SignWarm(ColdOpenSim.Word.LetGo); prewarmStep++; break;
            case 2: SignWarm(ColdOpenSim.Word.TapPastIt); prewarmStep++; break;
            case 3: SignWarm(ColdOpenSim.Word.Pause); prewarmStep++; break;
            case 4:
                if (sim.pullLesson)
                {
                    SignWarm(ColdOpenSim.Word.PullBack);
                    for (int i = 0; i < WeaponArt.ChargeFrames; i++) WeaponArt.Charge(shipId, i);   // (the sheet, cut once)
                }
                prewarmStep++;
                break;
            case 5:
                for (int i = 0; i < TeleportPortalSprites.FrameCount; i++) TeleportPortalSprites.FrameAt(i);
                prewarmStep++;
                break;
            default:
                if (TeleportFx.Prewarm()) prewarmStep++;   // (a piece a frame; the clip loads off the main thread)
                break;
        }
    }

    // A sign's type size for the band it will have, and its glyphs (and PAUSE's line under it) in the font's atlas.
    void SignWarm(ColdOpenSim.Word w)
    {
        if (sign == null || sign.font == null) return;
        string word = ColdOpenSim.Text(w);
        int size = SignSize(word, SignBandWidth());
        sign.font.RequestCharactersInTexture(word, size, sign.fontStyle);
        if (sub == null || sub.font == null) return;
        if (w == ColdOpenSim.Word.Pause) sub.font.RequestCharactersInTexture(ColdOpenSim.PauseSub, sub.fontSize, sub.fontStyle);
        if (w == ColdOpenSim.Word.PullBack)
            sub.font.RequestCharactersInTexture(ColdOpenSim.PullSub + ColdOpenSim.PullChargingSub + ColdOpenSim.CoachFaster + ColdOpenSim.CoachFarther +
                                                ColdOpenSim.CoachStraight + ColdOpenSim.CoachSteady + ColdOpenSim.CoachNoTap + ColdOpenSim.CoachLift, sub.fontSize, sub.fontStyle);
    }

    // The cold open is over: the gateway opens at the ship and takes it, and then the run is asked for (Step). The
    // ship is the gateway's from here (a finger still steers nothing; it is carried into the run as it is).
    void BeginExit()
    {
        if (left || exiting) return;
        exiting = true;
        exitTime = 0f;
        exitAt = sim.ship;
    }

    // The home music's share of its volume, t seconds after the cold open began: 1 down to 0 over MusicFadeSeconds.
    public static float MusicK(float t)
    {
        float gone = Mathf.Clamp01(t / MusicFadeSeconds);
        return 1f - gone * gone * (3f - 2f * gone);
    }

    void FadeMusic(float dt)
    {
        if (home == null) return;
        musicClock += dt;
        float k = MusicK(musicClock);
        if (k <= 0f) { home.volume = 0f; if (home.isPlaying) home.Stop(); home = null; return; }
        home.volume = homeBase * SoundSettings.MusicGain * k;
    }

    void Leave()
    {
        if (left) return;
        left = true;
        if (sim.passed) Complete(true);   // (never left before the mark)
        if (home != null) { home.volume = 0f; home.Stop(); home = null; }   // (SKIP before the fade is done: silent now)
        if (intro != null) intro.WorldRate = 1f;
        var plan = PlanHandOff();
        if (Application.isPlaying && isActiveAndEnabled) { StartCoroutine(HandOff(plan)); return; }
        ColdOpenHandOff.Set(plan);
        WriteOwedSave();
        // a finger that is down stays down across the load (the run is being flown, not resumed); a tap on SKIP is no hold
        if (!uiPress) TouchInput.CarryHold();
        if (LoadRun != null) LoadRun();
    }

    // The last frame, held over the switch to the run (ColdOpenHandOff): SKIP and the pips are taken out of it (the
    // cover draws the pips itself, so they can fly on to the run's pause counter).
    System.Collections.IEnumerator HandOff(ColdOpenHandOff.Plan plan)
    {
        if (skipRect != null) skipRect.gameObject.SetActive(false);
        for (int i = 0; i < pips.Length; i++) Show(pips[i], false);
        yield return new WaitForEndOfFrame();
        Texture2D frame = null;
        try { frame = ScreenCapture.CaptureScreenshotAsTexture(); }
        catch (System.Exception e) { Debug.LogException(e); }
        ColdOpenHandOff.Set(plan);
        ColdOpenHandOff.Begin(frame);
        WriteOwedSave();   // (behind the held frame)
        // a finger that is down stays down across the load (the run is being flown, not resumed); a tap on SKIP is no hold
        if (!uiPress) TouchInput.CarryHold();
        if (LoadRun != null) LoadRun();
    }

    // What the run picks up: where the ship is in the view, the sky and how far each of its layers has scrolled, the
    // speed, and where the pips landed.
    public ColdOpenHandOff.Plan PlanHandOff()
    {
        var plan = new ColdOpenHandOff.Plan();
        float hw = sim.halfW, hh = sim.halfH;
        plan.hasShip = sim.beat != ColdOpenSim.Beat.BarsDrop && !(sim.skipped && !sim.started && sim.clock < ColdOpenSim.BarsDropSeconds);
        plan.shipViewport = new Vector2(.5f + sim.ship.x / (2f * hw), .5f + sim.ship.y / (2f * hh));
        plan.portalOpen = exiting;
        plan.speed = RunSpeed;
        var mb = intro != null && intro.backdrop != null ? intro.backdrop : MenuBackdrop.Instance;
        if (mb != null && mb.Set != null && mb.Pick.world == "Space")
        {
            plan.sky = true;
            plan.skyVariant = mb.Pick.variant;
            plan.skyHalfTurn = mb.Pick.halfTurn;
            int n = mb.Set.Tiles.Count;
            plan.tileLayers = new string[n];
            plan.tileTravel = new double[n];
            for (int i = 0; i < n; i++) { plan.tileLayers[i] = mb.Set.Tiles[i].layer.name; plan.tileTravel[i] = mb.Set.Tiles[i].travel; }
        }
        if (sim.passed)
        {
            plan.pipViewport = new Vector2[ColdOpenSim.Pips];
            for (int i = 0; i < ColdOpenSim.Pips; i++)
            {
                Vector2 at = PipAt(i, sim.PipK(i));
                plan.pipViewport[i] = new Vector2(.5f + at.x / (2f * hw), .5f + at.y / (2f * hh));
            }
            plan.pipSizeViewport = new Vector2(8f * sim.unit / (2f * hw), 11f * sim.unit / (2f * hh));
        }
        return plan;
    }

    // Pip i's centre (view frame) at flight k: from under the sign to the top left, where the run's HUD is.
    Vector2 PipAt(int i, float k)
    {
        float u = sim.unit, hw = sim.halfW, hh = sim.halfH;
        float safeTop = ScreenInfo.Height > 0 ? Mathf.Max(0f, ScreenInfo.Height - ScreenInfo.SafeArea.yMax) / ScreenInfo.Height * hh * 2f : 0f;
        float safeLeft = ScreenInfo.Width > 0 ? Mathf.Max(0f, ScreenInfo.SafeArea.xMin) / ScreenInfo.Width * hw * 2f : 0f;
        Vector2 from = new Vector2((i - 2) * 9f * u, sim.Y(238f));
        Vector2 to = new Vector2(-hw + safeLeft + (20f + i * 17f) * u, sim.Y(112f) - safeTop);
        return Vector2.LerpUnclamped(from, to, k);
    }

    // ------------------------------------------------------------------ draw

    // The backdrop's pace against the menu's slow drift while the cold open flies: a run's opening speed.
    public static float RunSpeed { get { return WorldManager.RunStartSpeed(0f); } }
    public static float PlayRate
    {
        get
        {
            float rest = WorldBackdrop.ScrollVelocity(0f);
            return rest <= 1e-5f ? 1f : Mathf.Clamp(WorldBackdrop.ScrollVelocity(RunSpeed) / rest, 1f, 10f);
        }
    }

    void Apply(float dt)
    {
        float u = sim.unit, hw = sim.halfW, hh = sim.halfH;
        bool frozen = sim.frozen;

        // ---- the world's pace, and the colour draining out of it while it is frozen
        float goal = sim.Running ? sim.timeScale * PlayRate : 0f;
        rate = dt > 0f ? Mathf.Lerp(rate, goal, 1f - Mathf.Exp(-14f * dt)) : goal;
        drain = dt > 0f ? Mathf.MoveTowards(drain, frozen ? 1f : 0f, dt / .08f) : (frozen ? 1f : 0f);
        if (intro != null) { intro.WorldRate = rate; intro.SignFade = sim.LogoAlpha; }
        Show(drainVeil, drain > 0f);
        Place(drainVeil, Vector2.zero, new Vector2(hw * 2.4f, hh * 2.4f));
        drainVeil.color = new Color(0f, 0f, 0f, .38f * drain);

        // ---- the boss, dim
        float bossA = sim.BossAlpha01;
        Show(boss, bossA > 0f && boss.sprite != null);
        Show(bossGlow, bossA > 0f);
        if (bossA > 0f)
        {
            float w = BossPx * u;
            float h = boss.sprite != null ? w * boss.sprite.bounds.size.y / Mathf.Max(boss.sprite.bounds.size.x, .0001f) : w;
            // (lesson two: the shot's hit shakes it and lights it up)
            float hit = sim.BossHit01;
            Vector2 at = new Vector2(Mathf.Sin(sim.clock * 95f) * 7f * u * hit, sim.Y(-40f) - h * .5f + sim.BossRise01 * 300f * u);
            bossAt = at;
            if (boss.sprite != null)
            {
                Size(boss, at, w);
                boss.color = new Color(1f, 1f, 1f, Mathf.Lerp(ColdOpenSim.BossAlpha, 1f, hit) * bossA);
                Neon(boss, Mathf.Lerp(.35f, 1f, drain) * (1f - hit), .55f + 1.6f * hit);
            }
            Place(bossGlow, at, new Vector2(w * 1.5f, w * 1.5f));
            Color pink = WorldCue.Body(0);
            bossGlow.color = new Color(pink.r, pink.g, pink.b, .22f * bossA * (1f - .6f * drain));
        }

        // ---- the curtain, or its pieces
        DrawCurtain(u, hw);

        // ---- the home music, fading out (none plays under the cold open)
        FadeMusic(dt);

        // ---- the way out: the gateway opens at the ship
        float dive = 1f;   // the ship's size as a share of its own: 1 until the gateway takes it, 0 once it is through
        if (exiting)
        {
            dive = ColdOpenHandOff.ExitShipScale(exitTime);
            PortalArrival.DrawVortex(gate, gateCore, gateSparks, WorldManager.Worlds[0].portalColor, exitTime,
                                     ColdOpenHandOff.ExitPortalScale(exitTime), ColdOpenHandOff.ExitPortalAlpha(exitTime));
            gate.transform.localPosition = gateCore.transform.localPosition = gateSparks.transform.localPosition = new Vector3(exitAt.x, exitAt.y, 0f);
        }

        // ---- the ship, its two bars, a blink's afterimage
        Vector2 s = exiting ? exitAt : sim.ship;
        Show(ship, ship.sprite != null && dive > 0f);
        float shipW = shipShare * hw * 2f;
        if (ship.enabled) Size(ship, s, shipW * dive);
        float shipHalfH = (ship.sprite != null ? shipW * ship.sprite.bounds.size.y / Mathf.Max(ship.sprite.bounds.size.x, .0001f) * .5f : 25f * u) * dive;
        for (int i = 0; i < 2; i++)
        {
            // the exhaust they become: two short bars under the hull, flickering while the world runs
            float flick = sim.Running ? .8f + .2f * Mathf.Sin(sim.clock * 38f + i * 1.7f) : .55f;
            Vector2 size = new Vector2(5f * u, 22f * u * flick) * dive;
            Vector2 slot = new Vector2(s.x + (i == 0 ? -6f : 6f) * u * dive, s.y - shipHalfH - size.y * .5f + 6f * u * dive);
            float k = sim.BarK(i);
            if (k < 1f && intro != null && intro.Built)
            {
                // (the view is zooming out: the sign's bars are wherever the sign is drawn right now)
                Rect r = intro.BarRect(i);
                Vector3 o = intro.transform.position;
                barFrom[i] = new Rect(r.x - o.x, r.y - o.y, r.width, r.height);
            }
            Vector2 at = Vector2.LerpUnclamped(barFrom[i].center, slot, k);
            Vector2 sz = Vector2.LerpUnclamped(barFrom[i].size, size, k);
            Show(bars[i], dive > 0f); Show(barGlows[i], dive > 0f);
            Place(bars[i], at, sz);
            bars[i].color = Red;
            float pad = Mathf.Lerp(14f, 8f, k) * u * dive;
            Place(barGlows[i], at, sz + new Vector2(pad, pad));
            barGlows[i].color = new Color(Red.r, Red.g, Red.b, Mathf.Lerp(.5f, .3f, k));
        }
        float since = sim.lastBlinkAt < 0f ? 9f : sim.clock - sim.lastBlinkAt;
        Show(ghost, since < .35f && ghost.sprite != null);
        if (ghost.enabled)
        {
            Size(ghost, sim.lastBlinkFrom, shipW);
            ghost.color = new Color(1f, 1f, 1f, .5f * (1f - since / .35f));
        }

        DrawPullLesson(u, s, shipW, shipHalfH, dive);

        // ---- the ring: where to touch
        bool ringOn = sim.RingOn;
        Show(ring, ringOn); Show(ringPulse, ringOn);
        if (ringOn)
        {
            Vector2 at = sim.RingPoint;
            float phase = Mathf.Repeat(sim.clock, 1f);
            Place(ring, at, Vector2.one * RingPx * u);
            ring.color = Color.white;
            Place(ringPulse, at, Vector2.one * RingPx * u * (1f + .6f * phase));
            ringPulse.color = new Color(Red.r, Red.g, Red.b, .9f * (1f - phase));
        }

        // ---- frozen: the red inner glow and the giant pause bars
        float fb = sim.FreezeBars;
        Show(edge, drain > 0f);
        Place(edge, Vector2.zero, new Vector2(hw * 2f, hh * 2f));
        edge.color = new Color(Red.r, Red.g, Red.b, .45f * drain);
        for (int i = 0; i < 2; i++)
        {
            Show(freezeBars[i], fb > 0f);
            Place(freezeBars[i], new Vector2((i == 0 ? -28f : 28f) * u, sim.Y(ColdOpenSim.MockH * .44f)), new Vector2(30f * u, 120f * u));
            freezeBars[i].color = new Color(Red.r, Red.g, Red.b, fb);
        }

        // ---- the five pips: the sign's bars, split, landing where the run's HUD keeps the pause count (top left)
        for (int i = 0; i < ColdOpenSim.Pips; i++)
        {
            float k = sim.PipK(i);
            bool on = k > 0f;
            Vector2 at = PipAt(i, k);
            float lit = i < sim.pipsLit ? 1f : .5f;
            for (int b = 0; b < 2; b++)
            {
                var p = pips[i * 2 + b];
                Show(p, on);
                if (!on) continue;
                Place(p, at + new Vector2((b == 0 ? -2.5f : 2.5f) * u, 0f), new Vector2(3f * u, Mathf.Lerp(20f, 11f, k) * u));
                p.color = new Color(Red.r, Red.g, Red.b, lit);
            }
        }

        ApplyUi();
    }

    // ---- lesson two: the charge at the nose, the pull's demonstration, the shot and its hit
    Vector2 bossAt;

    void DrawPullLesson(float u, Vector2 s, float shipW, float shipHalfH, float dive)
    {
        bool lesson = sim.pullLesson && sim.crossed && !sim.skipped && dive > 0f;

        // the ship's own charge drawing, filling, then ready, then its release frames as the shot leaves
        float firedFor = sim.FiredFor;
        bool chargeOn = lesson && (firedFor < 0f || firedFor < ChargeIndicator.ReleaseSeconds) && charge.sprite != null;
        Show(charge, chargeOn);
        float chargeW = ChargeIndicator.WorldSize / (CameraFit.GameplayHalfWidth * 2f) * sim.halfW * 2f;
        Vector2 nose = new Vector2(s.x, s.y + shipHalfH + chargeW * .5f);
        if (chargeOn)
        {
            if (firedFor >= 0f)
                charge.sprite = WeaponArt.Release(shipId, Mathf.Clamp(WeaponArt.FrameAt(WeaponArt.ReleaseTicks, firedFor + WeaponArt.ReleaseTicks[0] * WeaponArt.Tick, false), 1, WeaponArt.ReleaseFrames - 1));
            else if (sim.charged)
                charge.sprite = WeaponArt.Ready(shipId, WeaponArt.FrameAt(WeaponArt.ReadyTicks, sim.clock, true));
            else
                charge.sprite = WeaponArt.Charge(shipId, ChargeIndicator.ChargeFrameFor(sim.charge01));
            if (charge.sprite != null) Size(charge, nose, chargeW);
            else Show(charge, false);
        }

        // THE SLINGSHOT: a ghost fingertip presses under the ship and drags straight down on an elastic band from the ship's
        // wings; the ghost ship is pulled back with it, then the band snaps and the ship springs home with a flash. With
        // the tap-spam hint lit it grows and draws its track. Chevrons run down the ship's sides as it drags.
        bool demo = lesson && sim.PullDemoOn;
        float k = sim.PullDemoK, a = sim.PullDemoAlpha, help = sim.TapHelp01, press = sim.PullDemoPress, snap = sim.PullDemoSnap;
        float reach = ColdOpenSim.PullShowPx * u * (1f + HelpGrow * help);
        Vector2 tip0 = s - sim.Perch, tip = tip0 + new Vector2(0f, -reach * k);
        Vector2 ghostAt = s + new Vector2(0f, -reach * ColdOpenSim.PullShipShare * sim.PullDemoShip);
        Show(pullGhost, demo && pullGhost.sprite != null && (k > 0f || snap > 0f));
        if (pullGhost.enabled)
        {
            Size(pullGhost, ghostAt, shipW);
            pullGhost.color = new Color(1f, 1f, 1f, (.45f + .2f * help) * a);
        }
        Show(snapFlash, demo && snap > 0f);
        if (snapFlash.enabled)
        {
            Place(snapFlash, ghostAt + new Vector2(0f, shipHalfH * .6f), Vector2.one * shipW * (1.1f + .8f * (1f - snap)));
            snapFlash.color = new Color(1f, 1f, 1f, .75f * snap * a);
        }
        Show(pullRing, demo);
        if (demo)
        {
            Place(pullRing, tip, Vector2.one * RingPx * u * (1f - .22f * press) * (1f + HelpGrow * help));
            pullRing.color = new Color(1f, 1f, 1f, .9f * a);
        }
        Show(pullDot, demo && press > 0f);
        if (pullDot.enabled)
        {
            Place(pullDot, tip, Vector2.one * RingPx * u * .62f * press * (1f + HelpGrow * help));
            pullDot.color = new Color(1f, 1f, 1f, .8f * a * press);
        }
        // the track (the hint): dots from where the fingertip lands to where it lets go, each lit as it passes
        for (int i = 0; i < TrackDots; i++)
        {
            bool on = demo && help > 0f;
            Show(track[i], on);
            if (!on) continue;
            float share = (i + 1f) / (TrackDots + 1f);
            float lit = k >= share ? 1f : .3f;
            Place(track[i], tip0 + new Vector2(0f, -reach * share), Vector2.one * TrackDotPx * u * (1f + .4f * lit));
            track[i].color = new Color(Red.r, Red.g, Red.b, help * a * lit);
        }

        // the band: the live one (the real finger held, and pulling) wins over the demonstration's
        float live = lesson ? sim.LiveStretch01 : 0f;
        bool liveOn = lesson && sim.LiveBandOn && live > .02f;
        bool bandOn = liveOn || (demo && sim.PullDemoBand);
        Vector2 bandFrom = liveOn ? s : ghostAt, bandTo = liveOn ? sim.Finger : tip;
        float tight = liveOn ? live : k, bandA = liveOn ? .35f + .65f * live : a * (.55f + .45f * k);
        for (int side = 0; side < 2; side++)
        {
            Show(bands[side], bandOn); Show(bandGlows[side], bandOn);
            if (!bandOn) continue;
            Vector2 wing = bandFrom + new Vector2((side == 0 ? -1f : 1f) * shipW * .42f, -shipHalfH * .15f);
            Vector2 d = bandTo - wing;
            float len = Mathf.Max(d.magnitude, .0001f);
            Quaternion turn = Quaternion.Euler(0f, 0f, Mathf.Atan2(-d.x, d.y) * Mathf.Rad2Deg);
            Place(bands[side], (wing + bandTo) * .5f, new Vector2((BandPx + BandStretchPx * tight) * u, len));
            bands[side].transform.localRotation = turn;
            bands[side].color = new Color(Mathf.Lerp(Red.r, 1f, .35f * tight), Mathf.Lerp(Red.g, 1f, .35f * tight), Mathf.Lerp(Red.b, 1f, .35f * tight), bandA);
            Place(bandGlows[side], (wing + bandTo) * .5f, new Vector2(BandGlowPx * u, len * 1.05f));
            bandGlows[side].transform.localRotation = turn;
            bandGlows[side].color = new Color(Red.r, Red.g, Red.b, .3f * bandA * (.4f + .6f * tight));
        }
        for (int side = 0; side < 2; side++)
            for (int row = 0; row < Chevrons; row++)
            {
                // (each chevron is two bars leaning into a point that faces down; they light top to bottom with the drag)
                float lit = demo ? a * (.28f + .72f * Mathf.Clamp01(k * Chevrons - row + .25f)) : 0f;
                Vector2 chev = new Vector2(s.x + (side == 0 ? -1f : 1f) * (shipW * .5f + 20f * u), s.y - (6f + row * ChevronGapPx) * u);
                for (int bar = 0; bar < 2; bar++)
                {
                    var c = chevrons[(side * Chevrons + row) * 2 + bar];
                    Show(c, demo);
                    if (!demo) continue;
                    float lean = (bar == 0 ? -1f : 1f) * ChevronLean;
                    float len = ChevronPx * u;
                    Vector2 mid = chev + (Vector2)(Quaternion.Euler(0f, 0f, lean) * Vector3.up) * (len * .5f);
                    Place(c, mid, new Vector2(ChevronThickPx * u, len));
                    c.transform.localRotation = Quaternion.Euler(0f, 0f, lean);
                    c.color = new Color(1f, 1f, 1f, lit);
                }
            }

        // the shot: from the nose into the boss, a white core in the Space pink, gone in a blink
        float shot = lesson ? sim.Beam01 : 0f;
        Show(beam, shot > 0f); Show(beamGlow, shot > 0f);
        if (shot > 0f)
        {
            Color pink = WorldCue.Body(0);
            Vector2 to = bossAt, d = to - nose;
            float len = d.magnitude;
            Quaternion turn = Quaternion.Euler(0f, 0f, Mathf.Atan2(-d.x, d.y) * Mathf.Rad2Deg);
            Place(beam, (nose + to) * .5f, new Vector2(9f * u * shot, len));
            beam.transform.localRotation = turn;
            beam.color = new Color(1f, 1f, 1f, .95f);
            Place(beamGlow, (nose + to) * .5f, new Vector2(46f * u * (.5f + .5f * shot), len * 1.04f));
            beamGlow.transform.localRotation = turn;
            beamGlow.color = new Color(pink.r, pink.g, pink.b, .7f * shot);
        }
        float flash = lesson ? sim.BossHit01 : 0f;
        Show(hitFlash, flash > 0f);
        if (flash > 0f)
        {
            float w = BossPx * u * (1.1f + .9f * (1f - flash));
            Place(hitFlash, bossAt, new Vector2(w, w));
            hitFlash.color = new Color(1f, 1f, 1f, .75f * flash);
        }
    }

    void DrawCurtain(float u, float hw)
    {
        bool live = sim.curtainLive;
        float burst = sim.Shatter01;
        bool pieces = !live && sim.crossed && !sim.pullOnly && burst < 1f;   // (the pull-only lesson had no curtain)
        Color pink = WorldCue.Body(0);
        Show(strip, live); Show(stripGlow, live);
        if (live)
        {
            Place(strip, new Vector2(0f, sim.curtainY), new Vector2(hw * 2f, 3f * u));
            strip.color = new Color(pink.r, pink.g, pink.b, .55f * (1f - .5f * drain));
            Place(stripGlow, new Vector2(0f, sim.curtainY), new Vector2(hw * 2.2f, 34f * u));
            stripGlow.color = new Color(pink.r, pink.g, pink.b, .3f * (1f - .5f * drain));
        }
        float span = hw * 2f - 48f * u;
        for (int i = 0; i < Shots; i++)
        {
            float x = -span * .5f + span * i / (Shots - 1);
            Show(shots[i], live || pieces);
            Show(shards[i], pieces);
            if (live)
            {
                Size(shots[i], new Vector2(x, sim.curtainY), ShotPx * u);
                shots[i].color = shots[i].sharedMaterial == neon ? Color.white : pink;
                if (shots[i].sharedMaterial == neon) Neon(shots[i], drain, 1f);
            }
            else if (pieces)
            {
                // each shot bursts: itself up and out, a shard down and out, both fading
                float a = 1f - burst;
                float dir = Mathf.Sin(i * 12.9898f) * 43758.5453f;
                dir = (dir - Mathf.Floor(dir)) * 2f - 1f;
                Vector2 fly = new Vector2(dir * 46f, 38f + 30f * Mathf.Abs(dir)) * (u * IntroSim.Ease.Out(burst));
                Size(shots[i], new Vector2(x, sim.shatterY) + fly, ShotPx * u * (1f - .5f * burst));
                shots[i].color = shots[i].sharedMaterial == neon ? new Color(1f, 1f, 1f, a) : new Color(pink.r, pink.g, pink.b, a);
                if (shots[i].sharedMaterial == neon) Neon(shots[i], 0f, 1.3f);
                Place(shards[i], new Vector2(x, sim.shatterY) + new Vector2(-fly.x * .7f, -fly.y * .8f - 60f * u * burst * burst), new Vector2(7f * u, 3f * u) * (1f - .4f * burst));
                shards[i].transform.localRotation = Quaternion.Euler(0f, 0f, dir * 180f + burst * 240f);
                shards[i].color = new Color(pink.r, pink.g, pink.b, a);
            }
        }
    }

    void ApplyUi()
    {
        if (canvas == null) return;
        Rect area = ((RectTransform)canvas.transform).rect;
        float sf = Mathf.Max(canvas.scaleFactor, .0001f);
        Rect safe = ScreenInfo.SafeArea;
        float safeTop = Mathf.Max(0f, ScreenInfo.Height - safe.yMax) / sf, safeBottom = Mathf.Max(0f, safe.yMin) / sf;
        float safeRight = Mathf.Max(0f, ScreenInfo.Width - safe.xMax) / sf, safeLeft = Mathf.Max(0f, safe.xMin) / sf;

        // (its whole tap area, the pill and its reach, stays inside the safe area)
        skipRect.anchoredPosition = new Vector2(-(safeRight + SkipMargin), -(safeTop + SkipMargin));

        bool on = sim.SignVisible;
        if (signGroup.gameObject.activeSelf != on) signGroup.gameObject.SetActive(on);
        if (!on) return;
        string word = ColdOpenSim.Text(sim.word);
        if (sign.text != word) sign.text = word;
        string under = sim.SubLine;
        if (sub.text != under) sub.text = under;
        signGroup.alpha = sim.SignAlpha * .92f;
        // the lifted reminder breathes: the line swells a touch and brightens toward white with the pulse
        float liftPulse = sim.LiftPulse01;
        float swell = 1f + .06f * liftPulse;
        sub.rectTransform.localScale = new Vector3(swell, swell, 1f);
        sub.color = Color.Lerp(Ink, Color.white, liftPulse);

        // The top band (the mock's 150 of 844 px down, never under SKIP), or the bottom when the finger is high.
        // (as wide as the safe area lets it be, centred on it: a waterfall edge or a landscape notch never clips a word)
        float w = Mathf.Max(120f, area.width - safeLeft - safeRight - 48f), h = SignUnits * 1.15f + SubUnits + 8f;
        float cx = (safeLeft - safeRight) * .5f;
        bool bottom = sim.SignAtBottom;
        signRect.anchorMin = signRect.anchorMax = new Vector2(.5f, bottom ? 0f : 1f);
        signRect.pivot = new Vector2(.5f, bottom ? 0f : 1f);
        signRect.sizeDelta = new Vector2(w, h);
        int fit = SignSize(word, w);
        if (sign.fontSize != fit) sign.fontSize = fit;
        float top = Mathf.Max(area.height * ColdOpenSim.ShipTopLimit / ColdOpenSim.MockH, safeTop + SkipMargin + SkipH + 12f);
        signRect.anchoredPosition = bottom ? new Vector2(cx, safeBottom + area.height * 70f / ColdOpenSim.MockH) : new Vector2(cx, -top);
    }

    static void Show(SpriteRenderer sr, bool on) { if (sr.enabled != on) sr.enabled = on; }

    void Place(SpriteRenderer sr, Vector2 centre, Vector2 size)
    {
        // (utility sprites are one world unit square)
        Vector2 native = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        sr.transform.localPosition = new Vector3(centre.x, centre.y, 0f);
        sr.transform.localScale = new Vector3(size.x / Mathf.Max(native.x, .0001f), size.y / Mathf.Max(native.y, .0001f), 1f);
    }

    // A sprite drawn `width` wide, its own shape kept.
    void Size(SpriteRenderer sr, Vector2 centre, float width)
    {
        float k = width / Mathf.Max(sr.sprite.bounds.size.x, .0001f);
        sr.transform.localPosition = new Vector3(centre.x, centre.y, 0f);
        sr.transform.localScale = new Vector3(k, k, 1f);
    }

    void Neon(SpriteRenderer sr, float grey, float bright)
    {
        sr.GetPropertyBlock(block);
        block.SetVector(ClipId, new Vector4(0f, 2f, 0f, 0f));
        block.SetFloat(GreyId, grey);
        block.SetFloat(BrightId, bright);
        sr.SetPropertyBlock(block);
    }
}
