using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The one-shot intro that plays ON TOP of the home screen at a cold start
// ("the seam becomes the bars", docs/intro.md): the HapticGate gate stands
// shut over the home screen's own backdrop -- the world the game would load
// into (MenuBackdropSelection.ColdStart) -- its red seam beats, the doors
// part, the seam travels onto the PAUSE logo's pause bars, the sign flickers
// on like neon and, as it surges, the dark lifts off that world. On Space
// (and only there) the moon lights over it. TAP TO START blinks, and the tap
// hands the screen over: the moon (if any) leaves, the logo docks to its
// authored pose and the buttons roll up into place over the same backdrop.
// Then this object deletes itself and the home screen is exactly what it
// always was.
//
// IntroSim is the clock and every curve (pure, fake-clock tested); this class
// only builds the sprites and places them each frame. All time is unscaled.
// Nothing in the scene is edited: the real menuTitle is only hidden
// (forceRenderingOff) while a stand-in built from the SAME sprite plays the
// ignition, and the menu canvas is held by a CanvasGroup. The backdrop is the
// menu's own, untouched (only pushed in with the world, and its pace set by
// the cold open).
public class HomeIntro : MonoBehaviour
{
    public const string ShaderPath = "Intro/IntroNeon";
    // The HapticGate gate itself: the closed frame of the approved gate-opening animation (the credits' flipbook,
    // 512 x 512, transparent), the mock's "HapticGate gate" image. Each door carries one half of it, cut at runtime.
    public const string GateFramePath = GateOpenFrames.Folder + "/" + GateOpenFrames.Prefix + "00";
    public const string WordmarkPath = "HapticGate/HapticGate_title_red";
    public const string MoonName = "luna_moon";
    public const string PromptText = "TAP TO START";

    // Sound (docs/intro.md). Every cue is also raised on SoundCue (tests).
    //   GateCue      the user's HapticGate clip (GateAudio.PlayOpen), once, its latch hit on the doors
    //   GateFadeCue  it fades out under the music at the surge (GateFadeSeconds)
    //   NeonBuzzCue  the bars buzzing on (IntroAudio.PlayBars)
    //   NeonTickCue  each letter striking: a tick and a short buzz (IntroAudio.PlayLetter)
    //   MusicCue     the home music starts (MenuMusic.ReleaseIntro): at the surge, when PAUSE is fully lit
    public const string GateCue = "gate_open";
    public const string GateFadeCue = "gate_open_fade";
    public const string NeonBuzzCue = "intro_neon_buzz";
    public const string NeonTickCue = "intro_neon_tick";
    public const string MusicCue = "menu_music";
    public const float GateFadeSeconds = .8f;
    public static event System.Action<string> SoundCue;

    // Where presses come from (legacy Input by default; tests replace it).
    public static System.Func<bool> InputSource = ReadPress;

    // Does TAP TO START go into play (the cold open, ColdOpen) instead of handing the home menu over? Asked at the
    // tap: a first launch, or a replay from Options. Tests replace it.
    public static System.Func<bool> PlayDue = () => ColdOpen.Due || TriggerLesson.Due;
    // Only the update's pull-back lesson is due (TriggerLesson): when the cold open cannot run, nothing is marked (the
    // tutorial is already done; the lesson waits for the next TAP TO START).
    // The first launch (the tutorial never passed: ColdOpen.SkipAllowed is false): the intro cannot be hurried
    // (IntroSim.noRush) and the cold open after it has no SKIP. Tests replace it.
    public static System.Func<bool> FirstLaunch = () => !ColdOpen.SkipAllowed;
    static bool LessonOnly { get { return !ColdOpen.Due && TriggerLesson.Due; } }

    public static readonly Color SeamRed = new Color32(0xff, 0x2a, 0x2a, 0xff);
    public static readonly Color GlowRed = new Color32(0xff, 0x28, 0x28, 0xff);

    // Sorting: the veil, glow and moon sit just above the backdrop and below the far traffic (-300); the
    // stand-in logo is where the real one is (0); the doors cover everything in the world.
    public const int VeilOrder = -350, GlowOrder = -345, MoonOrder = -340, LogoOrder = 0, DoorOrder = 2000;

    public static HomeIntro Instance { get; private set; }

    public IntroSim Sim { get { return sim; } }
    public IntroLayout Layout { get { return layout; } }
    public bool Built { get { return built; } }
    public bool Ended { get { return ended; } }
    public SpriteRenderer RealLogo { get { return realLogo; } }
    public SpriteRenderer UnlitLogo { get { return unlit; } }
    public SpriteRenderer LitPart(int i) { return lit[i]; }          // 0 bars, 1..5 P A U S E
    public SpriteRenderer Seam(int i) { return seams[i]; }
    public SpriteRenderer Door(int i) { return doorPanels[i]; }      // the black panels
    public SpriteRenderer DoorArt(int i) { return doorArt[i]; }
    public SpriteRenderer Moon { get { return moon; } }
    public SpriteRenderer Wordmark { get { return word; } }
    public Text Prompt { get { return prompt; } }
    // The moon (and its glow) belongs to Space: it is only there when the backdrop behind the intro is Space.
    public bool MoonShown { get { return moonOn; } }
    // The world behind the intro (the menu backdrop's; null when the scene keeps its own background).
    public string World { get { return menuBackdrop != null && menuBackdrop.Set != null ? menuBackdrop.Pick.world : null; } }
    public int RowCount { get { return rows.Count; } }
    public RectTransform Row(int i) { return rows[i]; }
    public CanvasGroup MenuGroup { get { return menuGroup; } }
    public ColdOpen ColdOpen { get { return coldOpen; } }
    // What the cold open borrows: the intro's utility sprites, its neon material, and the sign's place.
    public Sprite WhiteSprite { get { return white; } }
    public Sprite SoftSprite { get { return soft; } }
    public Material NeonMaterial { get { return neon; } }
    public Camera Cam { get { return cam; } }
    // The stand-in sign's alpha (the cold open fades it as its bars drop) and the backdrop's pace (1 = the menu's).
    public float SignFade = 1f, WorldRate = 1f;
    // Bar i of the stand-in sign as drawn right now (world).
    public Rect BarRect(int i) { Rect r = SignRect; return IntroLayout.BarRect(i, r.center, r.size); }

    // Optional: the menu backdrop to work with (edit-mode tests / previews; at runtime MenuBackdrop.Instance).
    public MenuBackdrop backdrop;

    readonly IntroSim sim = new IntroSim();
    IntroLayout layout;
    bool built, ended, wired;
    ColdOpen coldOpen;
    int lastTapFrame = -1;

    Camera cam;
    SpriteRenderer realLogo, unlit, moon, glow, veil, word;
    readonly SpriteRenderer[] lit = new SpriteRenderer[IntroSim.Letters + 1];
    readonly SpriteRenderer[] seams = new SpriteRenderer[2], seamGlows = new SpriteRenderer[2];
    readonly SpriteRenderer[] doorPanels = new SpriteRenderer[2], doorArt = new SpriteRenderer[2];
    readonly Sprite[] gateHalves = new Sprite[2];
    bool musicStarted;
    Material neon, moonMat;   // moonMat: the backdrop's turning-sphere shader (SpaceDirector.PlanetShader), or null
    Vector4 moonDisc;
    MaterialPropertyBlock block;
    Texture2D whiteTex, softTex, ringTex;
    Sprite white, soft, ring;
    Vector2 logoNative;

    Canvas promptCanvas;
    CanvasScaler promptScaler;
    Text prompt;
    CanvasRenderer promptRenderer;
    int promptW = -1, promptH = -1;

    CanvasGroup menuGroup;
    bool addedMenuGroup;
    RectTransform menuCanvas;
    readonly List<RectTransform> rows = new List<RectTransform>();
    Vector2[] rowBase, rowApplied;
    bool rolling;

    MenuBackdrop menuBackdrop;
    bool moonOn = true;

    static readonly int ClipId = Shader.PropertyToID("_Clip");
    static readonly int GreyId = Shader.PropertyToID("_Grey");
    static readonly int BrightId = Shader.PropertyToID("_Bright");
    static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    static readonly int DiscId = Shader.PropertyToID("_Disc");
    static readonly int SpinId = Shader.PropertyToID("_Spin");
    static readonly int DimId = Shader.PropertyToID("_Dim");

    // The cold start's home screen just loaded: play.
    public static HomeIntro Begin()
    {
        if (Instance != null) return Instance;
        return new GameObject("~HomeIntro").AddComponent<HomeIntro>();
    }

    void Awake()
    {
        Instance = this;
        gameObject.layer = 2;   // Ignore Raycast
        // The intro is the first thing the player sees: re-assert the 60 fps target (cheap, idempotent).
        if (Application.isPlaying) FrameRateBootstrap.Apply();
    }

    // Start, not Awake: MenuBackdrop (added by its own sceneLoaded listener) exists by now whatever the listener order.
    void Start()
    {
        if (!Build())
        {
            // No intro, so no TAP TO START to play the cold open from: it must not stand between the pilot and PLAY.
            if (PlayDue != null && PlayDue() && !LessonOnly) ColdOpen.Completed?.Invoke();
            End(true);
            return;
        }
        // A replay of the cold open (Options > Tutorial): the sign is already lit, TAP TO START is up.
        if (IntroLaunch.Replay) { sim.JumpToReady(); StartMusic(); }
        Apply(0f);
    }

    void OnEnable() { if (Application.isPlaying) BackNavigator.Register(this, OnBackPressed); }
    void OnDisable() { BackNavigator.Unregister(this); }

    // Android Back does what a tap does, and never reaches the home screen's "press back again to quit". In the cold
    // open it is SKIP, which the first launch does not have: there it is consumed and does nothing.
    public bool OnBackPressed()
    {
        if (coldOpen != null) { coldOpen.Skip(); return true; }   // in the cold open, Back is SKIP
        Tap();
        return true;
    }

    // A press is discrete: only the frame a button / finger goes DOWN counts, and any number of fingers (and the
    // mouse that touch emulates) in one frame are one press. Escape is BackNavigatorRunner's alone; if a key
    // press and Back land in the same frame, Tap() counts them once.
    public static bool ReadPress()
    {
        bool press = Input.GetMouseButtonDown(0);
        for (int i = 0; i < Input.touchCount; i++)
            if (Input.GetTouch(i).phase == TouchPhase.Began) press = true;
        if (!press && Input.anyKeyDown) press = true;
        return press;
    }

    void Update()
    {
        if (!built || ended) return;
        // The cold open reads the finger itself; a message over the screen (Season 2) takes the tap first.
        if (coldOpen == null && !MessageUp() && InputSource != null && InputSource()) Tap();
        // Unscaled and clamped: a leftover timeScale of 0 cannot stall it, a loading hitch cannot skip the show.
        sim.Advance(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
    }

    // LateUpdate: CameraFit and startMenu have settled the camera size and the logo's home pose for this frame.
    void LateUpdate()
    {
        if (!built || ended) return;
        Apply(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
    }

    // One discrete press. Before TAP TO START it only speeds the intro up; on it, it starts the hand-off.
    public bool Tap()
    {
        if (!built || ended) return false;
        int frame = Application.isPlaying ? Time.frameCount : lastTapFrame + 1;
        if (frame == lastTapFrame) return false;
        lastTapFrame = frame;
        // TAP TO START waits for the launch update check (at most ForceUpdate.TimeoutSeconds) and refuses a build
        // that must update (ForceUpdateCard is up): never into the cold open or the menu past it.
        if (sim.stage == IntroSim.Stage.Ready && ForceUpdate.BlocksPlay) return false;
        if (sim.stage == IntroSim.Stage.Ready) sim.toPlay = PlayDue != null && PlayDue();
        return sim.Tap();
    }

    static bool MessageUp()
    {
        if (ForceUpdateCard.Current != null) return true;   // UPDATE REQUIRED takes every tap
        var popup = Season2Popup.Current;
        return popup != null && popup.Showing;
    }

    // Holds the Season 2 message until TAP TO START is up, and through the cold open (it then shows on the next
    // home screen): never over the gate, the sign striking, or the first pause.
    public static bool HoldsMessages
    {
        get
        {
            if (!IntroLaunch.Holding) return false;
            var intro = Instance;
            return intro == null || !intro.built || intro.ended || intro.sim.stage != IntroSim.Stage.Ready;
        }
    }

    // Advance and redraw by dt seconds (tests and previews; Update / LateUpdate do the same while playing).
    public void Step(float dt)
    {
        if (!built || ended) return;
        dt = Mathf.Min(dt, 0.1f);
        sim.Advance(dt);
        if (ended) return;
        Apply(dt);
        if (!Application.isPlaying) ApplyRows();
    }

    static void Cue(string name)
    {
        if (SoundCue != null) SoundCue(name);
    }

    // The home music, once: at the surge, or when the intro ends without reaching it.
    void StartMusic()
    {
        if (musicStarted) return;
        musicStarted = true;
        MenuMusic.ReleaseIntro();
        Cue(MusicCue);
    }

    // One half (0 left, 1 right) of the gate frame, as its own sprite; the two meet edge to edge on the seam.
    static Sprite GateHalf(Sprite frame, int i)
    {
        Rect r = frame.rect;
        float w = r.width * .5f;
        var half = Sprite.Create(frame.texture, new Rect(r.x + i * w, r.y, w, r.height), new Vector2(.5f, .5f), frame.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        half.name = i == 0 ? "gate half left" : "gate half right";
        half.hideFlags = HideFlags.HideAndDontSave;
        return half;
    }

    // ------------------------------------------------------------------ build

    // Idempotent; public so the edit-mode tests and previews can build it without Play. False when the art,
    // the shader or the scene's logo is missing: the home screen then simply shows as it is.
    public bool Build()
    {
        if (built) return true;
        sim.noRush = FirstLaunch != null && FirstLaunch();   // the first launch: the intro cannot be hurried
        cam = Camera.main;
        var title = GameObject.Find("menuTitle");
        realLogo = title != null ? title.GetComponent<SpriteRenderer>() : null;
        var shader = Resources.Load<Shader>(ShaderPath);
        var gateFrame = Resources.Load<Sprite>(GateFramePath);
        var wordSprite = Resources.Load<Sprite>(WordmarkPath);
        var moonSprite = Resources.Load<Sprite>(BackdropCatalog.Folder("Space") + MoonName);
        if (cam == null || realLogo == null || realLogo.sprite == null || shader == null || !shader.isSupported ||
            gateFrame == null || wordSprite == null || moonSprite == null)
        {
            Debug.LogWarning("[HomeIntro] art, shader or logo missing: the intro is skipped");
            return false;
        }
        built = true;

        MakeUtilitySprites();
        for (int i = 0; i < 2; i++) gateHalves[i] = GateHalf(gateFrame, i);
        neon = new Material(shader) { name = "IntroNeon", hideFlags = HideFlags.HideAndDontSave };
        block = new MaterialPropertyBlock();
        logoNative = realLogo.sprite.bounds.size;

        veil = Make("veil", white, VeilOrder, null);
        veil.color = Color.black;
        glow = Make("moon glow", ring, GlowOrder, null);
        // The moon turns on its axis like a planet (the backdrop's own luna does the same): the sphere shader slides
        // its surface east to west while the outline, rim light and terminator stay fixed. No sphere shader: a still moon.
        var sphere = Resources.Load<Shader>(SpaceDirector.PlanetShader);
        if (sphere != null && sphere.isSupported)
        {
            moonMat = new Material(sphere) { name = "IntroMoon", hideFlags = HideFlags.HideAndDontSave };
            moonDisc = SpaceDirector.DiscOf(moonSprite);
        }
        moon = Make("moon", moonSprite, MoonOrder, moonMat != null ? moonMat : neon);
        unlit = Make("logo unlit", realLogo.sprite, LogoOrder, neon);
        for (int i = 0; i < lit.Length; i++) lit[i] = Make("logo lit " + i, realLogo.sprite, LogoOrder + 1, neon);
        for (int i = 0; i < 2; i++)
        {
            doorPanels[i] = Make(i == 0 ? "door left" : "door right", white, DoorOrder, null);
            doorPanels[i].color = Color.black;
            doorArt[i] = Make(i == 0 ? "gate left" : "gate right", gateHalves[i], DoorOrder + 1, null);
        }
        word = Make("wordmark", wordSprite, DoorOrder + 5, null);
        for (int i = 0; i < 2; i++)
        {
            seamGlows[i] = Make("seam glow " + i, soft, DoorOrder + 10, null);
            seams[i] = Make("seam " + i, white, DoorOrder + 11, null);
        }
        BuildPrompt();
        HoldMenu();
        BuildBackdrop();
        realLogo.forceRenderingOff = true;

        if (!GateAudio.Simulate) IntroAudio.Make();
        sim.Beat = () => Haptics.Play(Haptics.Pulse.Light);
        sim.GateSound = from => { GateAudio.PlayOpen(from); Cue(GateCue); };
        sim.DoorsOpened = () => { Haptics.Play(Haptics.Pulse.Firm); GateAudio.AlignOpen(IntroSim.GateHit); };
        sim.BarsOn = () => { IntroAudio.PlayBars(); Cue(NeonBuzzCue); };
        sim.LetterLit = i => { Haptics.Play(Haptics.Pulse.Light); IntroAudio.PlayLetter(); Cue(NeonTickCue); };
        sim.Surge = () => { Haptics.Play(Haptics.Pulse.Medium); GateAudio.StopOpen(GateFadeSeconds); Cue(GateFadeCue); StartMusic(); };
        sim.HandOffBegan = BeginHandOff;
        sim.Finished = () => End(true);
        wired = true;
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
        return sr;
    }

    void MakeUtilitySprites()
    {
        whiteTex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
        var wp = new Color32[16];
        for (int i = 0; i < 16; i++) wp[i] = new Color32(255, 255, 255, 255);
        whiteTex.SetPixels32(wp); whiteTex.Apply(false, true);
        white = Sprite.Create(whiteTex, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 4f, 0, SpriteMeshType.FullRect);

        // soft: a round falloff (the seam's glow). ring: nothing inside the moon's disc, brightest at its rim
        // (0.72 of the half size), fading out to the edge (the lit moon's red glow).
        const int n = 64;
        softTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var sp = new Color32[n * n];
        var rp = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - n / 2 + .5f) * (x - n / 2 + .5f) + (y - n / 2 + .5f) * (y - n / 2 + .5f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - d); a *= a;
                sp[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                float r = d < MoonInGlow ? Mathf.Clamp01((d - MoonInGlow * .8f) / (MoonInGlow * .2f)) : Mathf.Clamp01((1f - d) / (1f - MoonInGlow));
                rp[y * n + x] = new Color32(255, 255, 255, (byte)(r * r * 255f));
            }
        softTex.SetPixels32(sp); softTex.Apply(false, true);
        ringTex.SetPixels32(rp); ringTex.Apply(false, true);
        soft = Sprite.Create(softTex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n, 0, SpriteMeshType.FullRect);
        ring = Sprite.Create(ringTex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n, 0, SpriteMeshType.FullRect);
    }

    // The moon's radius as a share of its glow sprite's half size.
    public const float MoonInGlow = 0.72f;

    void BuildPrompt()
    {
        var go = new GameObject("~HomeIntroPrompt", typeof(Canvas), typeof(CanvasScaler)) { layer = 5 };
        go.transform.SetParent(transform, false);
        promptCanvas = go.GetComponent<Canvas>();
        promptCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        promptCanvas.sortingOrder = 50;
        promptScaler = go.GetComponent<CanvasScaler>();
        promptScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        var textGo = new GameObject("TapToStart", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)) { layer = 5 };
        textGo.transform.SetParent(go.transform, false);
        prompt = textGo.GetComponent<Text>();
        // the home screen's own label: PLAY's font, then the shared menu style (bone type, ink outline, red cel drop)
        var play = SceneUtil.FindAny(MenuStyler.PrimaryButton);
        var playLabel = play != null ? play.GetComponentInChildren<Text>(true) : null;
        if (playLabel != null) { prompt.font = playLabel.font; prompt.fontStyle = playLabel.fontStyle; }
        prompt.text = PromptText;
        prompt.alignment = TextAnchor.MiddleCenter;
        prompt.horizontalOverflow = HorizontalWrapMode.Overflow;
        prompt.verticalOverflow = VerticalWrapMode.Overflow;
        prompt.raycastTarget = false;
        prompt.fontSize = Mathf.RoundToInt(layout.promptPx > 0f ? layout.promptPx : 17f);
        MenuStyler.StyleLabel(prompt);
        // StyleLabel's offsets are sized for the menu's 38-unit labels: scale them to this type size.
        float k = prompt.fontSize / 38f;
        foreach (var s in textGo.GetComponents<Shadow>()) s.effectDistance *= k;
        promptRenderer = textGo.GetComponent<CanvasRenderer>();
        promptRenderer.SetAlpha(0f);
    }

    // The menu waits, unseen and untouchable, until the hand-off.
    void HoldMenu()
    {
        var canvas = SceneUtil.FindAny("MainMenuCanvas");
        if (canvas == null) return;
        menuCanvas = canvas.transform as RectTransform;
        menuGroup = canvas.GetComponent<CanvasGroup>();
        if (menuGroup == null) { menuGroup = canvas.AddComponent<CanvasGroup>(); addedMenuGroup = true; }
        // Raycasts off is what makes it untouchable. `interactable` stays on: switching it off would draw every
        // button in its Disabled tint (a grey plate) while the rows roll in.
        menuGroup.alpha = 0f;
        menuGroup.blocksRaycasts = false;
    }

    // The backdrop behind the gate is the menu's own: on a cold start that is the world the game would load into
    // (MenuBackdropSelection.ColdStart). The moon is Space's: on any other world there is none.
    void BuildBackdrop()
    {
        menuBackdrop = backdrop != null ? backdrop : MenuBackdrop.Instance;
        moonOn = menuBackdrop == null || menuBackdrop.Set == null || menuBackdrop.Pick.world == "Space";
        if (!moonOn) { moon.enabled = false; glow.enabled = false; }
    }

    void ViewExtents(out float halfW, out float halfH)
    {
        if (cam != null && cam.orthographic) { halfH = cam.orthographicSize; halfW = halfH * cam.aspect; }
        else { halfW = CameraFit.GameplayHalfWidth; halfH = halfW * 19.5f / 9f; }
    }

    // ------------------------------------------------------------------ hand-off

    void BeginHandOff()
    {
        if (sim.toPlay)
        {
            // Into play: the menu stays held and Space stays up; the cold open takes the screen from here.
            try { coldOpen = ColdOpen.Begin(this); }
            catch (System.Exception e) { Debug.LogException(e); }
            if (coldOpen != null && coldOpen.Built) return;
            // It could not be built: never leave the pilot on an empty screen. The tutorial counts as passed (PLAY
            // then goes to a run, where the first-time hints still teach) and the home menu comes in as usual.
            Debug.LogWarning("[HomeIntro] the cold open could not be built: handing the home menu over instead");
            if (coldOpen != null) BackdropAtlas.Kill(coldOpen.gameObject);
            coldOpen = null;
            if (!LessonOnly) ColdOpen.Completed?.Invoke();
            sim.toPlay = false;
        }
        if (menuGroup != null) menuGroup.alpha = 1f;   // seen again, still not clickable
        rows.Clear();
        var panel = SceneUtil.FindAny("UIPanel");
        if (panel != null)
            foreach (Transform child in panel.transform)
                if (child.gameObject.activeSelf && child is RectTransform) rows.Add((RectTransform)child);
        foreach (string name in FooterRows)
        {
            var go = SceneUtil.FindAny(name);
            if (go != null && go.activeInHierarchy && go.transform is RectTransform) rows.Add((RectTransform)go.transform);
        }
        sim.buttons = Mathf.Max(1, rows.Count);
        rowBase = new Vector2[rows.Count];
        rowApplied = new Vector2[rows.Count];
        for (int i = 0; i < rows.Count; i++) { rowBase[i] = rows[i].anchoredPosition; rowApplied[i] = new Vector2(float.NaN, float.NaN); }
        rolling = true;
        // After the layout pass, so a rebuild in the same frame cannot put a row back in place early.
        if (Application.isPlaying) Canvas.willRenderCanvases += ApplyRows;
        ApplyRows();

    }

    // The footer under the menu column, in the order it rolls in after the column's rows.
    public static readonly string[] FooterRows = { startMenu.PrivacyButtonName, HomeSignIn.ButtonName, "QuitButton" };

    // How far below its place a row starts, as a share of the canvas height (the mock's 520 of 844 px).
    public const float RollShare = 520f / IntroLayout.MockH;

    // Each row sits (1 - k) of the roll distance below its laid-out place. Whatever lays the menu out (the
    // column's layout group, startMenu.LayoutHome) keeps owning the real positions: when one of them moves a
    // row, that becomes its new base.
    public void ApplyRows()
    {
        if (!rolling) return;
        float distance = menuCanvas != null ? menuCanvas.rect.height * RollShare : 800f;
        for (int i = 0; i < rows.Count; i++)
        {
            var rt = rows[i];
            if (rt == null) continue;
            Vector2 at = rt.anchoredPosition;
            if (Moved(at, rowApplied[i])) rowBase[i] = at;
            Vector2 to = rowBase[i] + new Vector2(0f, -(1f - sim.ButtonK(i)) * distance);
            rowApplied[i] = to;
            rt.anchoredPosition = to;
        }
    }

    void SettleRows()
    {
        if (!rolling) return;
        rolling = false;
        Canvas.willRenderCanvases -= ApplyRows;
        for (int i = 0; i < rows.Count; i++)
        {
            var rt = rows[i];
            if (rt == null) continue;
            if (!Moved(rt.anchoredPosition, rowApplied[i])) rt.anchoredPosition = rowBase[i];
        }
    }

    // Someone else placed the row since the intro last did (an anchoredPosition read back is only equal to what
    // was written to within float rounding; a layout pass moves a rolling row by far more than this).
    static bool Moved(Vector2 at, Vector2 applied)
    {
        return !(Mathf.Abs(at.x - applied.x) <= RowEpsilon && Mathf.Abs(at.y - applied.y) <= RowEpsilon);
    }
    const float RowEpsilon = 0.02f;

    // ------------------------------------------------------------------ draw

    void Apply(float dt)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        float hw, hh;
        ViewExtents(out hw, out hh);
        layout = IntroLayout.Compute(hw * 2f, hh * 2f);
        Vector3 c3 = cam.transform.position;
        Vector2 c = new Vector2(c3.x, c3.y);
        transform.position = new Vector3(c.x, c.y, 0f);
        float u = layout.unit;
        float ws = sim.WorldScale;

        // ---- backdrop -------------------------------------------------------
        if (menuBackdrop != null && menuBackdrop.Set != null) menuBackdrop.transform.localScale = new Vector3(ws, ws, 1f);
        if (coldOpen != null) MenuBackdrop.RateScale = WorldRate;

        Place(veil.transform, c, new Vector2(hw * 2f * 1.4f, hh * 2f * 1.4f));
        SetAlpha(veil, sim.VeilAlpha);

        // ---- moon -------------------------------------------------------------
        if (moonOn)
        {
            float leave = sim.MoonLeaveK;
            Vector2 moonRest = c + layout.moonCentre * ws;
            Vector2 moonAt = moonRest + new Vector2(260f, 320f) * (u * leave);
            float moonSize = layout.moonSize * ws * (1f - .5f * leave);
            Size(moon, moonAt, moonSize);
            SetAlpha(moon, sim.MoonAlpha);
            if (moonMat != null) TurnMoon(sim.MoonTurn, sim.MoonBrightness);
            else Neon(moon, 0f, 2f, 0f, sim.MoonBrightness);
            Place(glow.transform, moonRest, Vector2.one * (layout.moonSize * ws / MoonInGlow * sim.GlowScale));
            glow.color = new Color(GlowRed.r, GlowRed.g, GlowRed.b, sim.GlowAlpha);
        }

        // ---- the sign -----------------------------------------------------------
        // Centre pose, pushed in with the world; docks to wherever the real menuTitle is laid out right now.
        float dock = sim.DockK;
        Vector2 introCentre = c + layout.logoCentre * ws;
        float introScale = Mathf.Min(layout.logoSize, SignFit(hw)) * ws / Mathf.Max(logoNative.x, 0.0001f);
        Vector3 homeScale = realLogo.transform.lossyScale;
        Vector3 homePos = realLogo.transform.position;
        Vector3 logoScale = Vector3.LerpUnclamped(new Vector3(introScale, introScale, 1f), homeScale, dock);
        Vector3 logoPos = Vector3.LerpUnclamped(new Vector3(introCentre.x, introCentre.y, homePos.z), homePos, dock);
        float bright = sim.SignBrightness;
        float unlitAlpha = sim.UnlitAlpha;
        Pose(unlit, logoPos, logoScale);
        unlit.enabled = unlitAlpha > 0f;
        SetAlpha(unlit, unlitAlpha);
        Neon(unlit, 0f, 2f, 1f, IntroSim.UnlitBrightness);
        for (int i = 0; i < lit.Length; i++)
        {
            float a = (i == 0 ? sim.BarsAlpha : sim.LetterAlpha(i - 1)) * SignFade;
            lit[i].enabled = a > 0f;
            Pose(lit[i], logoPos, logoScale);
            SetAlpha(lit[i], a);
            Neon(lit[i], IntroLayout.Columns[i], IntroLayout.Columns[i + 1], 0f, bright * (i == 0 ? sim.BarsHum : 1f));
        }

        // ---- doors, wordmark, seams ----------------------------------------------
        bool doors = !sim.DoorsGone;
        float shift = layout.DoorShift(sim.DoorShiftPx);
        Vector2 gate = c + layout.gateCentre;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            doorPanels[i].enabled = doors;
            doorArt[i].enabled = doors;
            if (!doors) continue;
            Place(doorPanels[i].transform, new Vector2(c.x + side * (layout.panelWidth * .5f + shift), c.y),
                  new Vector2(layout.panelWidth, hh * 2f * 1.04f));
            Vector2 native = doorArt[i].sprite.bounds.size;
            float s = layout.gateWidth * .5f / Mathf.Max(native.x, 0.0001f);
            doorArt[i].transform.position = new Vector3(c.x + side * (layout.gateWidth * .25f + shift), c.y + layout.gateArtCentre.y, 0f);
            doorArt[i].transform.localScale = new Vector3(s, s, 1f);
        }
        float wordAlpha = sim.WordAlpha;
        word.enabled = wordAlpha > 0f;
        if (word.enabled)
        {
            Vector2 native = word.sprite.bounds.size;
            float s = layout.wordWidth / Mathf.Max(native.x, 0.0001f);
            word.transform.position = new Vector3(c.x + layout.wordCentre.x, c.y + layout.wordCentre.y - sim.WordDropPx * u, 0f);
            word.transform.localScale = new Vector3(s, s, 1f);
            SetAlpha(word, wordAlpha);
        }
        Vector2 drawn = new Vector2(logoNative.x * logoScale.x, logoNative.y * logoScale.y);
        for (int i = 0; i < 2; i++)
        {
            float a = sim.SeamAlpha(i);
            seams[i].enabled = seamGlows[i].enabled = a > 0f;
            if (a <= 0f) continue;
            float k = sim.SeamTravel(i);
            Rect bar = IntroLayout.BarRect(i, logoPos, drawn);
            Vector2 at = Vector2.Lerp(gate, bar.center, k);
            Vector2 size = Vector2.Lerp(layout.seamSize, bar.size, k);
            Place(seams[i].transform, at, size);
            seams[i].color = new Color(SeamRed.r, SeamRed.g, SeamRed.b, a);
            // the glow tightens as the seam becomes a bar, so nothing glows over the sign once it has landed
            float pad = Mathf.Lerp(layout.seamGlowPad, 14f * u, k);
            Place(seamGlows[i].transform, at, size + new Vector2(pad, pad));
            seamGlows[i].color = new Color(SeamRed.r, SeamRed.g, SeamRed.b, a * Mathf.Lerp(.7f, .35f, k));
        }

        // ---- TAP TO START ----------------------------------------------------------
        int w = ScreenInfo.Width, h2 = ScreenInfo.Height;
        if (w != promptW || h2 != promptH)
        {
            promptW = w; promptH = h2;
            float px = Mathf.Max(0.01f, Mathf.Min(w / IntroLayout.MockW, h2 / IntroLayout.MockH));
            promptScaler.scaleFactor = px;
            promptCanvas.scaleFactor = px;
            var rt = prompt.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f - layout.promptY);
            rt.anchorMax = new Vector2(1f, 1f - layout.promptY);
            rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 40f);
        }
        promptRenderer.SetAlpha(sim.PromptAlpha);
    }

    // The sign's letters reach 0.425 of the image to the right of its centre (the E's top bar): the largest image
    // size that keeps them, and a small margin, inside the safe area's sides (waterfall edges, a landscape notch).
    public const float SignReach = 0.425f, SignMargin = 0.012f;
    static float SignFit(float halfW)
    {
        float w = ScreenInfo.Width;
        if (w <= 0f) return float.MaxValue;
        Rect safe = ScreenInfo.SafeArea;
        float inset = Mathf.Clamp(Mathf.Max(safe.xMin, w - safe.xMax), 0f, w * .25f);
        return halfW * (1f - 2f * inset / w) / (SignReach + SignMargin);
    }

    static void Place(Transform t, Vector2 centre, Vector2 size)
    {
        t.position = new Vector3(centre.x, centre.y, 0f);
        t.localScale = new Vector3(size.x, size.y, 1f);
    }

    // A square sprite drawn `size` wide, centred.
    static void Size(SpriteRenderer sr, Vector2 centre, float size)
    {
        float s = size / Mathf.Max(sr.sprite.bounds.size.x, 0.0001f);
        sr.transform.position = new Vector3(centre.x, centre.y, 0f);
        sr.transform.localScale = new Vector3(s, s, 1f);
    }

    static void Pose(SpriteRenderer sr, Vector3 position, Vector3 scale)
    {
        sr.transform.position = position;
        sr.transform.localScale = scale;
    }

    static void SetAlpha(SpriteRenderer sr, float a)
    {
        Color c = sr.color;
        if (c.a == a) return;
        c.a = a;
        sr.color = c;
    }

    // The moon's axial turn (radians of longitude) and brightness, through the sphere shader.
    void TurnMoon(float turn, float bright)
    {
        moon.GetPropertyBlock(block);
        block.SetTexture(MainTexId, moon.sprite.texture);
        block.SetVector(DiscId, moonDisc);
        block.SetFloat(SpinId, turn);
        block.SetFloat(DimId, bright);
        moon.SetPropertyBlock(block);
    }

    // The moon's material right now (tests): the turning sphere when the shader is there.
    public Material MoonMaterial { get { return moon != null ? moon.sharedMaterial : null; } }

    void Neon(SpriteRenderer sr, float clipMin, float clipMax, float grey, float bright)
    {
        sr.GetPropertyBlock(block);
        block.SetVector(ClipId, new Vector4(clipMin, clipMax, 0f, 0f));
        block.SetFloat(GreyId, grey);
        block.SetFloat(BrightId, bright);
        sr.SetPropertyBlock(block);
    }

    // The stand-in sign's drawn rect right now (world), and seam i's (tests).
    public Rect SignRect
    {
        get
        {
            Vector3 p = unlit.transform.position, s = unlit.transform.localScale;
            return new Rect(p.x - logoNative.x * s.x * .5f, p.y - logoNative.y * s.y * .5f, logoNative.x * s.x, logoNative.y * s.y);
        }
    }
    public Rect SeamRect(int i) { return Drawn(seams[i].transform); }
    public Rect SeamGlowRect(int i) { return Drawn(seamGlows[i].transform); }
    static Rect Drawn(Transform t)
    {
        Vector3 p = t.position, s = t.localScale;
        return new Rect(p.x - s.x * .5f, p.y - s.y * .5f, s.x, s.y);
    }

    // ------------------------------------------------------------------ end

    // Hands the home screen over (the sim finished, or the intro could not be built): everything the intro
    // held is released, the real logo shows again, the traffic starts, and this object goes.
    void End(bool handOver)
    {
        if (ended) return;
        ended = true;
        Release();
        IntroLaunch.Finish();
        if (handOver && Application.isPlaying) TitleScreenTrafficBootstrap.Attach();
        if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
    }

    // Skip to the end now (tests; also the safe way out if something else needs the screen).
    public void Finish() { End(true); }

    void Release()
    {
        // Ended before the surge (could not build, a test's Finish, the scene going): no gate sound left
        // ringing, and the home music still starts, once.
        if (!sim.SurgeFired) GateAudio.StopOpen(GateAudio.OpenSmashFade);
        StartMusic();
        SettleRows();
        if (menuGroup != null)
        {
            menuGroup.alpha = 1f; menuGroup.blocksRaycasts = true;
            if (addedMenuGroup) BackdropAtlas.Kill(menuGroup);
            menuGroup = null;
        }
        if (realLogo != null) realLogo.forceRenderingOff = false;
        if (menuBackdrop != null) menuBackdrop.transform.localScale = Vector3.one;
        MenuBackdrop.RateScale = 1f;
        BackdropAtlas.Kill(neon); BackdropAtlas.Kill(moonMat);
        BackdropAtlas.Kill(white); BackdropAtlas.Kill(soft); BackdropAtlas.Kill(ring);
        BackdropAtlas.Kill(whiteTex); BackdropAtlas.Kill(softTex); BackdropAtlas.Kill(ringTex);
        for (int i = 0; i < 2; i++) { BackdropAtlas.Kill(gateHalves[i]); gateHalves[i] = null; }
        neon = moonMat = null; white = soft = ring = null; whiteTex = softTex = ringTex = null;
        if (wired) { sim.Beat = null; sim.GateSound = null; sim.DoorsOpened = null; sim.BarsOn = null; sim.LetterLit = null; sim.Surge = null; sim.HandOffBegan = null; sim.Finished = null; }
    }

    // The scene went away under the intro (it cannot normally: nothing is clickable): let go without a hand-over.
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (ended) return;
        ended = true;
        Release();
        IntroLaunch.Finish();
    }
}

// Plays the intro on the cold start's home screen (IntroLaunch decides which load that is).
public static class HomeIntroBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (IntroLaunch.SceneLoaded(scene.name)) HomeIntro.Begin();
    }
}
