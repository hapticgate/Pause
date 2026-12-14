using UnityEngine;
using UnityEngine.SceneManagement;

// Idle ship traffic behind the home screen (startS4).
//
// The whole roster flies around behind the menu in three depth layers:
//
//   Back   small, slow, hazed (TitleTrafficHaze: desaturated, dimmed, mixed
//          toward the INDIGO_1 night sky), drawn behind the PAUSE logo.
//   Mid    full colour at a modest size, also behind the logo.
//   Front  big, crisp and quick, drawn in front of the world (the menu
//          buttons are a screen-space overlay, so nothing here can ever sit
//          over them). Front ships pick lanes that avoid the logo and the
//          menu column and fade through fast if they cross either.
//
// Scale, speed, haze and sorting order all come from the layer (Depths).
//
// Flight is cartoon, not physics: ships cruise on gentle curves toward
// waypoints, leaning into the turns with a little bob; now and then one hits
// the boost (the hull's own ShipExhaust boost flame flares, a squash on the
// anticipation, a stretch and an Akira light streak on the burst, then it
// settles), throws a loop or a barrel roll, or two of them fly a short
// formation before the wingman peels off.
//
// Zips move the way ships leave the space dock, on the very same curves
// (DockLaunch, shared with SpaceDock.LaunchRoutine): a ship drifts to a
// pause, backs off and lifts, banks, then accelerates hard along the launch
// Bezier with its exhaust flaring and flies off-screen. Zoomers are that move
// in reverse: they coast in from off-screen on the mirrored curve, ease to a
// stop on a spot, settle, and a moment later zip off again (how ships enter:
// TitleScreenTraffic.Entry.cs). Poses (squash,
// stretch, roll) are held, as docs/art-style.md section 3 asks.
//
// Crashes are rare and cute: every 6-12 s two ships on the same layer pick a
// fight (only same-layer ships ever collide, so depth reads right). On
// contact one blows apart -- the pooled WeaponFx flash, shockwave ring and
// metal cel explosion, at a size scaled to the layer, while its hull breaks
// into four spinning pieces -- and the other usually tumbles off dizzy with
// little stars round its head, then either pops or shakes it off and boosts
// away. The population is topped back up from offscreen.
//
// Everything is pooled up front (one ship per roster id, so no two hulls in
// the air are ever the same), nothing allocates per frame, and the whole
// thing runs on unscaled time: moveBackGround can freeze Time.timeScale on
// the menu after a run. Purely cosmetic: no colliders, no UI graphics, all on
// the Ignore Raycast layer, and it never recolours or resizes the logo or a
// button (a crash into one is drawn on top of it; the logo gives a small
// shake and a button's label a wobble, and both settle back exactly).
//
// More in the partial files: TitleScreenTraffic.Entry.cs (how ships come
// into the sky), TitleScreenTraffic.Combat.cs (ultimates,
// shoot-downs into the walls, crashes into the logo and buttons),
// TitleScreenTraffic.Touch.cs (the finger pushes ships around),
// TitleScreenTraffic.Skins.cs (every ship flies all of its skins),
// TitleScreenTraffic.Elite.cs (every ~40 s an enemy elite snipes the sky
// clear) and TitleScreenTraffic.Logo.cs (the logo shakes when hit).
public partial class TitleScreenTraffic : MonoBehaviour
{
    public enum Depth { Back = 0, Mid = 1, Front = 2 }

    public struct DepthSpec
    {
        public float scale;        // x the 0.58u reference hull
        public float speed;        // cruise, world units per second
        public float turnRate;     // max steering, radians per second
        public int sortBase;       // first sorting order of the layer's band
        public int fxSort;         // explosions / debris on this layer
        public bool haze;          // TitleTrafficHaze material
        public Color fxTint;       // multiplies explosions on this layer
    }

    // Ordered back to front. Every field that reads as depth grows forward.
    public static readonly DepthSpec[] Depths =
    {
        new DepthSpec { scale = .55f, speed = .42f, turnRate = .75f,
                        sortBase = -300, fxSort = -215, haze = true,
                        fxTint = new Color(.62f, .64f, .80f, .9f) },
        new DepthSpec { scale = .92f, speed = .78f, turnRate = 1.0f,
                        sortBase = -200, fxSort = -115, haze = false,
                        fxTint = Color.white },
        new DepthSpec { scale = 1.45f, speed = 1.25f, turnRate = 1.25f,
                        sortBase = 10, fxSort = 95, haze = false,
                        fxTint = Color.white },
    };

    public const int SortSlots = 5;            // per ship: trail x2, flame, hull, spare

    // THE home-screen density knob: the sky holds this many times the ships it
    // did originally (cap 12, cruisers 5/4/2 -> 17, 7/6/3). The roster has
    // only 15 hulls and no two may share the sky until they must, so the pool
    // adds a couple of repeat hulls ("twins", see PoolSize) to hold it. The
    // respawn / zoom / formation / crash intervals are left alone: replacing
    // ships as they leave keeps the cadence smooth, not bursty.
    public const float DensityScale = 1.4f;
    public static int Scaled(int n) { return Mathf.RoundToInt(n * DensityScale); }

    // Most ships ever in the air; also the pool size when the roster is
    // smaller (the extras are twins). 17 slots x SortSlots = 85 sorting
    // orders, exactly what a layer's band holds below its fx sort.
    public const int MaxCap = 17;

    [Tooltip("Most ships in the air at once (about 1.4x the old 12).")]
    [Range(1, MaxCap)] public int maxShips = Scaled(12);

    [Tooltip("Cruising ships kept on each layer, back to front. Zoomers and " +
             "formation wingmen come on top, up to maxShips.")]
    public int[] layerTargets = { Scaled(5), Scaled(4), Scaled(2) };

    [Tooltip("Seconds between crashes.")]
    public Vector2 crashInterval = new Vector2(6f, 9f);

    [Tooltip("Seconds between zoomers.")]
    public Vector2 zoomInterval = new Vector2(6f, 12f);

    [Tooltip("Seconds between formation fly-bys.")]
    public Vector2 formationInterval = new Vector2(10f, 18f);

    [Tooltip("Seconds before a lost ship is replaced from offscreen.")]
    public Vector2 respawnDelay = new Vector2(.6f, 2.0f);

    public const float Tick = 1f / 24f;
    const float ReferenceHull = shopingShips.ReferenceHullSize;
    const float IdleFlame = .42f;

    // docs/art-style.md palette
    static readonly Color Red = new Color(.847f, .137f, .173f, 1f);     // #D8232C
    static readonly Color Amber = new Color(1f, .706f, .235f, 1f);      // #FFB43C
    static readonly Color Bone = new Color(.957f, .918f, .831f, 1f);    // #F4EAD4
    static readonly Color Haze = new Color(.165f, .18f, .42f, 1f);      // #2A2E6B

    public enum State { Idle, Cruise, Boost, ZipIn, ZipOut, Pursue, Formation, Dizzy, Plunge, Arrive }
    public enum Trick { None, Loop, Roll }

    // One pooled ship per roster id, plus twins (a repeat of a hull, flown
    // only when every original is already in the air).
    public class Flyer
    {
        public int id;
        public GameObject go;
        public Transform tr;
        public SpriteRenderer hull;
        public Transform boost;               // ShipExhaust's "Boost<id>" flame root
        public SpriteRenderer[] nozzles;
        public ShipRotors rotors;             // Turtle's helicopter blades (null for the rest)
        public float normScale;               // NormalizedHullScale for its sprite
        public bool wind;                     // Ninja / UFO: spinning craft, no flame
        public ShipSpinDrift drift;           // ...their spin drift instead (gameplay's)
        public int slot;                      // pool index, for sorting
        public bool twin;                     // a repeat hull: stock skin only, no wardrobe of its own

        public bool active;
        public Depth layer;
        public State state;
        public Vector2 pos;
        public float heading;                 // radians, 0 = +x
        public float speed, baseSpeed, scale, radius;
        public float turn;                    // this frame's steering, rad/s
        public Vector2 waypoint;
        public int waypointsLeft;
        public float stateT, spin, spinVel, alpha, phase, wobF, wobA, born;
        public float hullSpin;                // spinners: the hull's own turn, degrees
        public float nextBoost, nextTrick;
        public Trick trick;
        public float trickT, trickDir;
        public float speedMul, flame, stretchX, stretchY;
        public Flyer partner;                 // pursuit target / formation leader
        public Vector2 wingOffset;
        public Vector2 tumble;              // dizzy knock-back velocity
        public bool zoomer;
        // dock-launch zips (DockLaunch curves): Bezier p0 -> p1 -> p2
        public Vector2 zipP0, zipP1, zipP2, zipRest, zipDir;
        public float zipHeading, zipBank, grow = 1f, nextZip;
        public bool zipFlying;
        // the opening fly-in (Arrive): a curved path from off-screen to the resting spot it would have popped in at
        public Vector2 arriveFrom, arriveBend, arriveRest;
        public float arriveDelay, arriveHeading;
        public ArriveEdge arriveEdge;         // where it came in from (Entry.cs)
        // Entry.cs: the entry's arc length, duration and starting speed (Arrive: x cruise; ZipIn: world units / s)
        public float entryLength, entrySeconds, entryLead;
        public Trail trail;
        public bool pendingPop;
        // skins (Skins.cs)
        public int skin;                      // the skin this flight wears
        public int resident;                  // its decoded non-stock skin (0: none yet)
        public DeathCrash.FragmentSet stockFrags, residentFrags;
        public float fragsBusyUntil;           // its pieces are on screen until then
        public ShipFlameFlipbook[] flames;
        public Sprite mountedFor;             // the hull frame the boost plumes are mounted on
        // combat (Combat.cs)
        public float ultAt;                   // when its ultimate goes off (MaxValue: not this flight)
        public bool ulting;
        public float ultT;
        public Flyer aim;                     // the ship it lines up on
        public Vector2 plungeAt;              // where it hits the logo / a button
        public int plungeInto;                // -1 the logo, else a button index
        public bool stricken;                 // shot and going down
        public float emit;
        // touch (Touch.cs)
        public Vector2 push;
        // elite (Elite.cs): a shot is on its way to it
        public bool sniped;
        public float flingUntil;              // Touch.cs: no second fling impulse before this time
        public DeathCrash.FragmentSet Frags => skin != ShipSkins.Stock && residentFrags != null ? residentFrags : stockFrags;
    }

    // An Akira tail-light streak: RED outer, AMBER middle, BONE core, hard
    // flat bands like the ultimate's shot trail. Pooled; ships borrow one
    // while boosting or zooming.
    public class Trail
    {
        public const int Segments = 6;
        public const float Spacing = .14f;
        public SpriteRenderer[] outer = new SpriteRenderer[Segments];
        public SpriteRenderer[] mid = new SpriteRenderer[Segments];
        public SpriteRenderer[] core = new SpriteRenderer[Segments];
        public readonly Vector3[] hist = new Vector3[Segments + 1];
        public int count;
        public Flyer owner;
        public bool releasing;
        public float width, alpha, clock;
        public bool InUse => owner != null || releasing;
    }

    class Shard
    {
        public SpriteRenderer sr;
        public Vector2 vel;
        public float spin, age, life, size;
        public bool on;
    }

    class Star
    {
        public SpriteRenderer sr;
        public Flyer owner;
        public int index;
    }

    public const int TrailPool = 4, ShardPool = 16, StarPool = 6, FxTrack = 16;

    Flyer[] pool;
    readonly Trail[] trails = new Trail[TrailPool];
    readonly Shard[] shards = new Shard[ShardPool];
    readonly Star[] stars = new Star[StarPool];
    readonly FlipbookFx[] fx = new FlipbookFx[FxTrack];
    int fxCount;
    Material hazeMaterial, spriteMaterial;
    bool built;

    // ---- clock and pacing (own clock: deterministic in tests, unscaled in play)
    float now;
    float nextCrashAt, pursuitStarted;
    float nextZoomAt, nextFormationAt;
    readonly float[] nextSpawnAt = new float[3];
    Flyer pursuerA, pursuerB;

    // ---- screen geometry (world units)
    Camera cam;
    Rect view, safe, logo, menu;
    int screenW = -1, screenH = -1;
    float camSize = -1f, camAspect = -1f;
    Transform menuPanel;
    SpriteRenderer logoRenderer;
    float logoRestY;
    readonly Vector3[] corners = new Vector3[4];

    // ---- stats, read by the tests
    public const int CrashLog = 64;
    readonly float[] crashTimes = new float[CrashLog];
    readonly int[] crashLayers = new int[CrashLog];
    readonly Vector2[] crashSites = new Vector2[CrashLog];
    bool geometryPinned;
    public int Crashes { get; private set; }
    public int CrossLayerCrashes { get; private set; }
    public int Boosts { get; private set; }
    public int Zooms { get; private set; }
    public int Zips { get; private set; }
    public int Formations { get; private set; }
    public int Loops { get; private set; }
    public int Rolls { get; private set; }
    public int Explosions { get; private set; }
    public int DizzyBeats { get; private set; }
    public FlipbookFx LastExplosion { get; private set; }
    public float Now => now;
    public float NextCrashAt { get => nextCrashAt; set => nextCrashAt = value; }
    public float NextZoomAt { get => nextZoomAt; set => nextZoomAt = value; }
    public static int PoolSize => Mathf.Max(ShipId.Count, MaxCap);
    public Flyer[] Pool => pool;
    public Trail[] Trails => trails;
    public int ShardPoolSize => ShardPool;
    public int TrackedFx => fxCount;
    public Rect View => view;
    public Rect LogoRect => logo;
    public Rect MenuRect => menu;
    public float CrashTime(int i) => crashTimes[i % CrashLog];
    public int CrashLayer(int i) => crashLayers[i % CrashLog];
    public Vector2 CrashSite(int i) => crashSites[i % CrashLog];
    public Rect Safe => safe;

    // Tests: pretend the screen is a given shape (world-space view and safe
    // area) instead of reading the camera and Screen.
    public void PinGeometry(Rect worldView, Rect worldSafe)
    {
        geometryPinned = true;
        view = worldView;
        safe = worldSafe;
    }

    public int ActiveCount
    {
        get { int n = 0; for (int i = 0; i < pool.Length; i++) if (pool[i].active) n++; return n; }
    }

    public int CountIn(Depth d)
    {
        int n = 0;
        for (int i = 0; i < pool.Length; i++) if (pool[i].active && pool[i].layer == d) n++;
        return n;
    }

    int CruisersIn(Depth d)
    {
        int n = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            var f = pool[i];
            if (f.active && f.layer == d && !f.zoomer && f.state != State.Formation) n++;
        }
        return n;
    }

    // ------------------------------------------------------------------ setup

    void Start() { Init(); }

    // Idempotent; public so the edit-mode tests can build it without Play.
    public void Init()
    {
        if (built) return;
        built = true;
        maxShips = Mathf.Clamp(maxShips, 1, MaxCap);
        gameObject.layer = 2; // Ignore Raycast

        var shader = Resources.Load<Shader>("TitleTraffic/TitleTrafficHaze");
        if (shader != null && shader.isSupported)
        {
            hazeMaterial = new Material(shader) { name = "TitleTrafficHaze" };
        }

        BuildPool();
        BuildTrails();
        BuildShards();
        BuildStars();
        BuildCombat();
        BuildTouch();
        BuildElite();
        FindScene();
        RefreshGeometry(true);
        FindTouchUi();
        StartSkins();

        now = 0f;
        nextCrashAt = Random.Range(crashInterval.x * .6f, crashInterval.y * .6f);
        nextZoomAt = Random.Range(1.5f, 4f);
        nextFormationAt = Random.Range(3f, 7f);
        for (int i = 0; i < 3; i++) nextSpawnAt[i] = 0f;
        nextPlungeAt = Random.Range(plungeInterval.x * .5f, plungeInterval.y * .6f);

        // open on a populated sky rather than an empty one filling up: each opening ship flies in from off-screen
        // to the spot it would have appeared at (BeginArrival), cruising in at its own speed, one after another at
        // random moments and from a random mix of edges (StartArrivals; its own seeded RNG), so nothing
        // pops in or gets yanked on screen when the home screen comes up (after TAP TO START, and on every return home)
        int opening = 0;
        for (int d = 0; d < 3; d++)
            for (int i = 0; i < layerTargets[d] && ActiveCount < maxShips; i++)
            {
                var f = Launch((Depth)d, true, false, null);
                if (f != null) arrivals[opening++] = f;
            }
        StartArrivals(opening, new System.Random(Random.Range(int.MinValue, int.MaxValue)));

        StartElite();
    }

    void BuildPool()
    {
        pool = new Flyer[PoolSize];
        int slot = 0;
        int twins = pool.Length - ShipId.Count;
        for (int n = 0; n < pool.Length; n++)
        {
            bool twin = n >= ShipId.Count;
            int id = ShipId.First + n;
            if (twin)
            {
                // spread over the roster, skipping the spinners (they carry
                // a drift component and look odd twice)
                id = ShipId.First + (n - ShipId.Count) * ShipId.Count / twins;
                while (ShipExhaust.UsesWind(id)) id = id == ShipId.Last ? ShipId.First : id + 1;
            }
            var go = new GameObject(ShipId.ObjectName(id) + (twin ? "_twin" : ""));
            go.layer = 2;
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = Depths[1].sortBase + slot * SortSlots + 3;

            // The same dressing gameplay ships get: roster hull art (whatever
            // the hull redraw puts behind shopingShips/OriginalShipArt), its
            // normalised size and the ship's own nozzle-mounted boost flame.
            spawnShips.ApplyHull(go, id);
            go.name = ShipId.ObjectName(id) + (twin ? "_twin" : "");

            var f = new Flyer { id = id, go = go, tr = go.transform, hull = sr, slot = slot, twin = twin };
            f.wind = ShipExhaust.UsesWind(id);
            // Ships with a rotors file (Turtle) wear their spinning blades, as in the dock.
            f.rotors = ShipRotors.Attach(go, id, sr, true);
            if (f.rotors != null)
                foreach (var r in f.rotors.GetComponentsInChildren<Transform>(true)) r.gameObject.layer = 2;
            f.normScale = sr.sprite != null ? shopingShips.NormalizedHullScale(sr.sprite) : 1f;
            var boost = go.transform.Find("Boost" + id);
            f.boost = boost;
            if (boost != null)
            {
                boost.gameObject.layer = 2;
                // lit for nozzle ships (it is their flame); a spinner's stays dark,
                // since ShipSpinDrift reads a lit holder as "boosting"
                boost.gameObject.SetActive(!f.wind);
                f.nozzles = boost.GetComponentsInChildren<SpriteRenderer>(true);
                for (int i = 0; i < f.nozzles.Length; i++) f.nozzles[i].gameObject.layer = 2;
                f.flames = boost.GetComponentsInChildren<ShipFlameFlipbook>(true);
            }
            else f.nozzles = new SpriteRenderer[0];
            if (f.flames == null) f.flames = new ShipFlameFlipbook[0];
            if (f.wind)
            {
                // Spinners get gameplay's spin drift. The hull spins as it
                // does in play (Draw turns it at the drift's own rate), so
                // the ring, parented to the hull, rides that spin; the wake
                // hangs behind the travel heading Draw hands it (traffic
                // flies every direction). Disabled so it doesn't tick on
                // scaled time; Step drives it on unscaled time.
                var drift = go.AddComponent<ShipSpinDrift>();
                drift.spinHull = false;
                drift.spinRing = false;
                drift.wakeFollowsHeading = true;
                drift.headingFromOwner = true;
                drift.respondToPause = false;
                drift.Rebuild();
                drift.enabled = false;
                foreach (var r in go.GetComponentsInChildren<Transform>(true)) r.gameObject.layer = 2;
                f.drift = drift;
            }
            go.SetActive(false);
            pool[slot++] = f;
        }
        spriteMaterial = pool.Length > 0 ? pool[0].hull.sharedMaterial : null;
    }

    void BuildTrails()
    {
        for (int t = 0; t < TrailPool; t++)
        {
            var trail = new Trail();
            for (int i = 0; i < Trail.Segments; i++)
            {
                trail.outer[i] = Renderer("~trail", WeaponFx.Solid);
                trail.mid[i] = Renderer("~trail", WeaponFx.Solid);
                trail.core[i] = Renderer("~trail", WeaponFx.Solid);
            }
            trails[t] = trail;
        }
    }

    void BuildShards()
    {
        for (int i = 0; i < ShardPool; i++) shards[i] = new Shard { sr = Renderer("~debris", null) };
    }

    void BuildStars()
    {
        for (int i = 0; i < StarPool; i++) stars[i] = new Star { sr = Renderer("~dizzy", null), index = i % 3 };
    }

    SpriteRenderer Renderer(string name, Sprite sprite)
    {
        var go = new GameObject(name);
        go.layer = 2;
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.enabled = false;
        return sr;
    }

    // Reads (never writes) where the logo and the menu column are, so lanes
    // and crash sites can keep clear of them.
    void FindScene()
    {
        var title = GameObject.Find("menuTitle");
        logoRenderer = title != null ? title.GetComponent<SpriteRenderer>() : null;
        var panel = GameObject.Find("UIPanel");
        menuPanel = panel != null ? panel.transform : null;
        FindButtons();
    }

    void RefreshGeometry(bool force)
    {
        if (geometryPinned) return;
        if (cam == null) cam = Camera.main;
        float size = cam != null && cam.orthographic ? cam.orthographicSize : 5f;
        float aspect = cam != null ? cam.aspect : .5625f;
        if (!(aspect > .2f && aspect < 4f)) aspect = .5625f;
        // the home layout lifts the logo and the column on tall screens: re-read them when the logo moves
        float logoY = (logoRenderer != null ? logoRenderer.transform.position.y - (logoShaking ? logoTf.localPosition.y - logoRestPos.y : 0f) : 0f)
                      + (menuPanel != null ? menuPanel.position.y : 0f);
        if (!force && ScreenInfo.Width == screenW && ScreenInfo.Height == screenH && size == camSize && aspect == camAspect &&
            Mathf.Approximately(logoY, logoRestY))
            return;
        logoRestY = logoY;
        screenW = ScreenInfo.Width; screenH = ScreenInfo.Height; camSize = size; camAspect = aspect;

        Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
        float halfH = size, halfW = size * aspect;
        view = new Rect(c.x - halfW, c.y - halfH, halfW * 2f, halfH * 2f);

        safe = view;
        if (screenW > 0 && screenH > 0)
        {
            Rect sa = ScreenInfo.SafeArea;
            safe = new Rect(view.x + view.width * sa.x / screenW, view.y + view.height * sa.y / screenH,
                            view.width * sa.width / screenW, view.height * sa.height / screenH);
            if (safe.width <= 0f || safe.height <= 0f) safe = view;
        }

        logo = Rect.zero;
        if (logoRenderer != null)
        {
            Bounds b = logoRenderer.bounds;
            logo = new Rect(b.min.x, b.min.y, b.size.x, b.size.y);
        }

        menu = Rect.zero;
        var rt = menuPanel as RectTransform;
        if (rt != null && screenW > 0 && screenH > 0)
        {
            rt.GetWorldCorners(corners);   // screen pixels for an overlay canvas
            Vector2 a = ScreenToWorld(corners[0]), b = ScreenToWorld(corners[2]);
            menu = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
    }

    Vector2 ScreenToWorld(Vector3 p)
    {
        return new Vector2(view.x + view.width * p.x / screenW, view.y + view.height * p.y / screenH);
    }

    // ------------------------------------------------------------------ loop

    void Update()
    {
        // Unscaled and clamped: the menu's moveBackGround may freeze
        // timeScale, and a resumed app must not leap ships across the sky.
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        if (built) ReadInput(dt);
        Step(dt);
    }

    public void Step(float dt)
    {
        if (!built) Init();
        if (dt <= 0f) return;
        now += dt;
        RefreshGeometry(false);

        TickSkins();
        Populate();
        Matchmake();
        MaybePlunge();

        for (int i = 0; i < pool.Length; i++)
            if (pool[i].active) Fly(pool[i], dt);

        ApplyPush(dt);
        Separate(dt);
        DetectCrashes();
        TickUltimates(dt);
        TickElite(dt);

        for (int i = 0; i < pool.Length; i++)
            if (pool[i].active) Draw(pool[i], dt);

        TickTrails(dt);
        TickShards(dt);
        TickStars(dt);
        TickCombatFx(dt);
        TickFx(dt);
        TickLogoShake(dt);
    }

    // ------------------------------------------------------------- spawning

    void Populate()
    {
        if (EliteBusy) return;   // the elite clears the sky; nothing new until it's gone
        for (int d = 0; d < 3; d++)
        {
            if (now < nextSpawnAt[d]) continue;
            if (CruisersIn((Depth)d) >= layerTargets[d] || ActiveCount >= maxShips) continue;
            nextSpawnAt[d] = now + RespawnGap();

            var lead = Launch((Depth)d, false, false, null);
            // now and then a pair comes in together
            if (lead != null && d > 0 && now >= nextFormationAt && ActiveCount < maxShips)
            {
                if (Launch((Depth)d, false, false, lead) != null) Formations++;
                nextFormationAt = now + Random.Range(formationInterval.x, formationInterval.y);
            }
        }

        if (now >= nextZoomAt)
        {
            nextZoomAt = now + Random.Range(zoomInterval.x, zoomInterval.y);
            if (ActiveCount < maxShips)
                Launch(Random.value < .6f ? Depth.Front : Depth.Mid, false, true, null);
        }
    }

    Flyer FreeFlyer()
    {
        // originals first (no repeat hull in the air while one is free)
        int n = Mathf.Min(ShipId.Count, pool.Length), start = Random.Range(0, n);
        for (int k = 0; k < n; k++)
        {
            var f = pool[(start + k) % n];
            if (!f.active && f.hull.sprite != null) return f;
        }
        for (int i = n; i < pool.Length; i++)
            if (!pool[i].active && pool[i].hull.sprite != null) return pool[i];
        return null;
    }

    // leader != null: launch as that ship's wingman.
    public Flyer Launch(Depth layer, bool insideView, bool zoomer, Flyer leader)
    {
        if (ActiveCount >= maxShips) return null;
        var f = FreeFlyer();
        if (f == null) return null;
        var spec = Depths[(int)layer];

        f.active = true;
        f.layer = layer;
        f.zoomer = zoomer;
        f.state = zoomer ? State.ZipIn : State.Cruise;
        f.stateT = 0f;
        f.scale = spec.scale * Random.Range(.92f, 1.08f);
        f.radius = ReferenceHull * f.scale * .42f;
        f.baseSpeed = spec.speed * Random.Range(.85f, 1.15f);
        f.speed = f.baseSpeed;
        f.speedMul = 1f;
        f.flame = IdleFlame;
        f.stretchX = 1f; f.stretchY = 1f;
        f.grow = 1f;
        f.zipFlying = false;
        f.nextZip = float.MaxValue;
        f.alpha = 1f;
        f.spin = 0f; f.spinVel = 0f;
        f.hullSpin = Random.Range(0f, 360f);
        f.phase = Random.Range(0f, 6.283f);
        f.wobF = Random.Range(2.2f, 3.6f);
        f.wobA = ReferenceHull * f.scale * Random.Range(.04f, .08f);
        f.trick = Trick.None;
        f.partner = null;
        f.tumble = Vector2.zero;
        f.pendingPop = false;
        f.born = now;
        f.nextBoost = now + Random.Range(2.5f, 8f);
        f.nextTrick = now + Random.Range(4f, 11f);
        f.turn = 0f;
        f.push = Vector2.zero;
        f.stricken = false;
        f.sniped = false;
        f.ulting = false;
        f.aim = null;
        f.plungeInto = -1;
        f.skin = PickSkin(f);
        Flights++;
        // about one flight in seven lets its ultimate go at some point
        f.ultAt = float.MaxValue;
        if (Random.value < UltChance) { f.ultAt = now + Random.Range(ultDelay.x, ultDelay.y); UltsPlanned++; }

        if (leader != null && leader.active)
        {
            f.layer = leader.layer;
            f.state = State.Formation;
            f.partner = leader;
            f.scale = leader.scale;
            f.radius = leader.radius;
            float side = Random.value < .5f ? -1f : 1f;
            f.wingOffset = new Vector2(-1.25f, 1.15f * side) * ReferenceHull * f.scale;
            f.heading = leader.heading;
            f.pos = leader.pos + Rotate(f.wingOffset, leader.heading);
            f.stateT = Random.Range(3f, 5f);   // time left in formation
            f.baseSpeed = leader.baseSpeed;
            f.speed = leader.speed;
            KeepWingmanOffscreen(f, leader);
        }
        else if (insideView)
        {
            f.pos = PickWaypoint(layer);
            f.heading = Random.Range(0f, 6.283f);
            f.waypoint = PickWaypoint(layer);
            f.waypointsLeft = Random.Range(0, 2);
        }
        else
        {
            EnterFromEdge(f);
        }

        ApplyLook(f);
        f.go.SetActive(true);
        if (zoomer) { Zooms++; PlanZoomerEntry(f); }
        Draw(f, 0f);
        return f;
    }

    void EnterFromEdge(Flyer f)
    {
        float m = ReferenceHull * f.scale + .4f;
        int edge = Random.value < .7f ? Random.Range(0, 2) : Random.Range(2, 4); // sides more often
        Vector2 p;
        switch (edge)
        {
            case 0: p = new Vector2(view.xMin - m, Random.Range(view.yMin + 1f, view.yMax - 1f)); break;
            case 1: p = new Vector2(view.xMax + m, Random.Range(view.yMin + 1f, view.yMax - 1f)); break;
            case 2: p = new Vector2(Random.Range(view.xMin, view.xMax), view.yMin - m); break;
            default: p = new Vector2(Random.Range(view.xMin, view.xMax), view.yMax + m); break;
        }
        f.pos = p;
        if (f.zoomer)
        {
            // The dock launch in reverse: coast in from offscreen along the
            // launch curve, easing to a stop on a spot clear of the logo.
            Vector2 rest = PickWaypoint(f.layer);
            Vector2 dIn = ZoomerInbound(rest);   // in from the nearest edge: a short run, not across the screen
            float bank = (Random.value < .5f ? -1f : 1f) * Random.Range(.4f, .9f);
            f.zipP0 = rest;
            f.zipP1 = rest - dIn * DockLaunch.ApproachDistance * f.scale;
            Vector2 away = -Rotate(dIn, bank);
            f.zipP2 = f.zipP1 + away * (RayExit(f.zipP1, away) + ReferenceHull * f.scale + 1.2f);
            f.zipDir = dIn;
            f.pos = f.zipP2;
            Vector2 t0 = -(Vector2)DockTween.BezierTangent(f.zipP0, f.zipP1, f.zipP2, 1f);
            f.heading = Mathf.Atan2(t0.y, t0.x);
            f.waypoint = rest;
            f.waypointsLeft = 0;
        }
        else
        {
            f.waypoint = PickWaypoint(f.layer);
            f.waypointsLeft = Random.Range(0, 2);
            Vector2 d = f.waypoint - p;
            f.heading = Mathf.Atan2(d.y, d.x) + Random.Range(-.35f, .35f);
        }
    }

    // A point inside the safe area. Front-layer lanes keep off the logo and
    // the menu column when they can (a few tries, then accept).
    Vector2 PickWaypoint(Depth layer)
    {
        Rect r = safe;
        float inset = .35f;
        Vector2 p = r.center;
        for (int tries = 0; tries < 10; tries++)
        {
            p = new Vector2(Random.Range(r.xMin + inset, r.xMax - inset), Random.Range(r.yMin + inset, r.yMax - inset));
            if (layer != Depth.Front) break;
            if (Overlaps(logo, p, .9f)) continue;
            if (tries < 7 && Overlaps(menu, p, .35f)) continue;
            break;
        }
        return p;
    }

    // Distance from p (inside or near the view) along unit d to the view's edge.
    float RayExit(Vector2 p, Vector2 d)
    {
        float tx = d.x > 1e-4f ? (view.xMax - p.x) / d.x : d.x < -1e-4f ? (view.xMin - p.x) / d.x : float.MaxValue;
        float ty = d.y > 1e-4f ? (view.yMax - p.y) / d.y : d.y < -1e-4f ? (view.yMin - p.y) / d.y : float.MaxValue;
        return Mathf.Max(0f, Mathf.Min(tx, ty));
    }

    Vector2 ExitPoint(Flyer f)
    {
        // carry on roughly the way it's going, out past the nearest far edge
        Vector2 dir = new Vector2(Mathf.Cos(f.heading), Mathf.Sin(f.heading));
        float reach = view.width + view.height;
        Vector2 p = f.pos + dir * reach;
        p.x = Mathf.Clamp(p.x, view.xMin - 2f, view.xMax + 2f);
        p.y = Mathf.Clamp(p.y, view.yMin - 2f, view.yMax + 2f);
        if (view.Contains(p)) p.x = dir.x >= 0f ? view.xMax + 2f : view.xMin - 2f;
        return p;
    }

    // The flame follows the drawing on show: the nozzles sit in different
    // places on the bob and bank frames, as ShipThruster.Remount does in play.
    public static void RemountPlumes(Flyer f)
    {
        var sprite = f.hull.sprite;
        if (sprite == f.mountedFor || f.boost == null || f.wind) return;
        f.mountedFor = sprite;
        ShipExhaust.RemountBoost(f.boost, sprite, f.id);
    }

    void ApplyLook(Flyer f)
    {
        var spec = Depths[(int)f.layer];
        int order = SortOrderOf(f);
        f.hull.sortingOrder = order + 3;
        var mat = spec.haze && hazeMaterial != null ? hazeMaterial : spriteMaterial;
        if (mat != null) f.hull.sharedMaterial = mat;
        f.hull.color = Color.white;
        var rest = ShipHullArt.Get(f.id, f.skin, 0, 0);
        if (rest != null) f.hull.sprite = rest;
        RemountPlumes(f);
        if (f.rotors != null && mat != null) f.rotors.SetMaterial(mat);
        for (int i = 0; i < f.flames.Length; i++) f.flames[i].skinOverride = f.skin;
        for (int i = 0; i < f.nozzles.Length; i++)
        {
            f.nozzles[i].sortingOrder = order + 2;
            if (mat != null) f.nozzles[i].sharedMaterial = mat;
            // the exhaust wears this flight's skin on either material
            ExhaustRemap.Apply(f.nozzles[i], f.id, f.skin);
        }
        if (f.drift != null && f.drift.Ring != null)
        {
            f.drift.Ring.sortingOrder = order + 2;
            f.drift.Wake.sortingOrder = order + 1;
            if (mat != null) { f.drift.Ring.sharedMaterial = mat; f.drift.Wake.sharedMaterial = mat; }
            f.drift.skinOverride = f.skin;
            f.drift.RefreshSkin();
        }
    }

    void Retire(Flyer f)
    {
        f.active = false;
        f.state = State.Idle;
        EndUltimate(f);
        f.push = Vector2.zero;
        if (f.trail != null) ReleaseTrail(f);
        if (pursuerA == f || pursuerB == f) EndPursuit();
        for (int i = 0; i < StarPool; i++) if (stars[i].owner == f) { stars[i].owner = null; stars[i].sr.enabled = false; }
        f.go.SetActive(false);
        // a wingman whose leader leaves breaks off on its own
        for (int i = 0; i < pool.Length; i++)
            if (pool[i].active && pool[i].partner == f) BreakFormation(pool[i]);
    }

    // ------------------------------------------------------------- helpers

    static Vector2 Rotate(Vector2 v, float radians)
    {
        float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

    static bool Overlaps(Rect r, Vector2 p, float pad)
    {
        if (r.width <= 0f || r.height <= 0f) return false;
        return p.x > r.xMin - pad && p.x < r.xMax + pad && p.y > r.yMin - pad && p.y < r.yMax + pad;
    }

    bool InsideSafe(Vector2 p, float inset)
    {
        return p.x > safe.xMin + inset && p.x < safe.xMax - inset && p.y > safe.yMin + inset && p.y < safe.yMax - inset;
    }

    void OnDestroy() { Shutdown(); }

    // Leaving the home screen: frees the skin wardrobe, settles any button
    // mid-wobble, hands the explosions back. OnDestroy calls it; the
    // edit-mode tests (no Awake, so no OnDestroy) call it themselves.
    public void Shutdown()
    {
        ReleaseSkins();
        RestoreButtons();
        CancelElite();
        SettleLogo();
        // hand any explosions we were driving back to their own clock
        for (int i = 0; i < fxCount; i++) if (fx[i] != null) fx[i].enabled = true;
        fxCount = 0;
        if (hazeMaterial != null)
        {
            if (Application.isPlaying) Destroy(hazeMaterial);
            else DestroyImmediate(hazeMaterial);
            hazeMaterial = null;
        }
    }
}

public static class TitleScreenTrafficBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != IntroLaunch.HomeScene) return;
        // The cold start's intro (HomeIntro) owns the home screen first: it calls Attach when it hands over.
        if (IntroLaunch.Holding) return;
        Attach();
    }

    public static void Attach()
    {
        if (SceneManager.GetActiveScene().name != IntroLaunch.HomeScene) return;
        if (Object.FindFirstObjectByType<TitleScreenTraffic>() != null) return;
        new GameObject("~TitleScreenTraffic").AddComponent<TitleScreenTraffic>();
    }
}
