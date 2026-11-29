using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The cold open's end is not a cut (docs/tutorial.md, "The hand-off"): the first real run takes over as the same
// flight. What used to jump when gameS1 simply loaded, and what carries each across:
//
//   the load hitch        gameS1 is preloaded while the cold open plays (ColdOpen.BeginPreload, activation held), so
//                         the hand-off only activates it; the one frame that runs its Awake / Start shows the cold
//                         open's last frame (a screenshot over everything), never a blank or half-built screen
//   the view              the cold open zooms the home camera out to the run's field of view during the bars' drop,
//                         so the sky, the ship and the lane are already at the run's scale
//   the sky               the run flies the same Space sky (variant and orientation: TakeSky), and each tile layer
//                         starts from the scroll the cold open's had reached (ApplyTiles), at the same speed
//   the ship              the run's ship starts where the cold open's was (ShipWorld), the same hull, size and perch
//                         above the finger; no portal arrival, no READY / GO (the run is pinned to Space like a
//                         replay: WorldManager.PinStartWorld, movePlayer.SkipCountdown)
//   the rails             the visible transition: the run's side rails fly in from the top over RailSeconds (stand-ins
//                         drawn with the rails' own mesh and material; the real rails never move, so the lane, the
//                         ship's reach and the rail mines are exact from the first frame), over the same scrolling sky
//   the HUD               it fades in under the screenshot as it dissolves (FadeSeconds); the five pips fly from where
//                         they landed onto the HUD's own pause counter
//   the finger            a finger (or mouse button) that is down at the hand-off is still down in the run: the load
//                         clears Unity's input state, so the hold is carried over it (TouchInput.CarryHold) and the
//                         pilot never has to lift and touch again; a lift is the pause, as ever
//   the music             the cold open's song (ColdOpenMusic) fades out over the run's song rising (WorldMusic's own
//                         swap rise, TakeMusicRise): a cross-fade, nothing is cut or restarted
//
// The plan is plain data set by ColdOpen at its last frame and taken piece by piece by the run as it starts; this
// object (DontDestroyOnLoad) only carries the screenshot and the pips across and deletes itself after the fade.
public class ColdOpenHandOff : MonoBehaviour
{
    public const string RunScene = "gameS1";
    public const string PauseCounterName = "PauseCounter";
    public const float FadeSeconds = .55f;        // the screenshot dissolving into the live run
    public const float SettleFrames = 2;          // frames of the run drawn under the cover before it starts to fade
    public const float PipSeconds = .5f;          // the pips' flight onto the pause counter
    public const float RailSeconds = .9f;         // the run's rails flying in from the top
    public static readonly string[] RailNames = { "leftPipe", "rightPipe" };
    public const float MaxWaitSeconds = 10f;      // the run never arrived: let go
    public const int SortingOrder = 30000;

    public struct Plan
    {
        public bool valid;
        public bool hasShip;
        public Vector2 shipViewport;      // where the cold open's ship was, 0..1 of the view
        public bool sky;
        public int skyVariant;
        public bool skyHalfTurn;
        public string[] tileLayers;       // the backdrop's tile layers, and how far each had scrolled
        public double[] tileTravel;
        public float speed;               // the run speed (moveBackGround.speed) the cold open flew at
        public Vector2[] pipViewport;     // the landed pips
        public Vector2 pipSizeViewport;   // one pip's two bars together
    }

    public static Plan Pending;
    static bool skyDue, tilesDue, countdownDue, musicDue, shipDue;

    // The cold open's last frame: everything the run should pick up.
    public static void Set(Plan plan)
    {
        Pending = plan;
        Pending.valid = true;
        skyDue = plan.sky;
        tilesDue = plan.sky && plan.tileLayers != null && plan.tileTravel != null;
        countdownDue = true;
        musicDue = true;
        shipDue = plan.hasShip;
    }

    public static void Clear()
    {
        Pending = new Plan();
        skyDue = tilesDue = countdownDue = musicDue = shipDue = false;
    }

    public static bool Active { get { return Pending.valid; } }
    public static bool ShipDue { get { return shipDue; } }

    // SpaceSkySelection.BeginRun: fly the sky the cold open flew.
    public static bool TakeSky(out int variant, out bool halfTurn)
    {
        variant = Pending.skyVariant; halfTurn = Pending.skyHalfTurn;
        if (!skyDue) return false;
        skyDue = false;
        return true;
    }

    // WorldBackdrop.Show: each tile layer carries on from the cold open's scroll. Returns how many layers matched.
    public static int ApplyTiles(BackdropSet set)
    {
        if (!tilesDue || set == null || set.Spec == null || set.Spec.world != "Space") return 0;
        tilesDue = false;
        int matched = 0;
        foreach (var tile in set.Tiles)
        {
            int i = System.Array.IndexOf(Pending.tileLayers, tile.layer.name);
            if (i < 0 || i >= Pending.tileTravel.Length) continue;
            tile.travel = Pending.tileTravel[i];
            matched++;
        }
        return matched;
    }

    // movePlayer.Start: no READY / GO on a run that is already being flown.
    public static bool TakeSkipCountdown()
    {
        if (!countdownDue) return false;
        countdownDue = false;
        return true;
    }

    // WorldMusic's first song of the run rises (its swap's own curve) instead of starting at full.
    public static bool TakeMusicRise()
    {
        if (!musicDue) return false;
        musicDue = false;
        return true;
    }

    // Where the run's ship goes: the same place in the view (pure).
    public static Vector3 ShipWorld(Vector2 viewport, Camera cam, float z)
    {
        if (cam == null) return new Vector3(0f, 0f, z);
        float hh = cam.orthographicSize, hw = hh * cam.aspect;
        Vector3 c = cam.transform.position;
        return new Vector3(c.x + (viewport.x - .5f) * 2f * hw, c.y + (viewport.y - .5f) * 2f * hh, z);
    }

    // Puts the run's ship where the cold open's was (inside the run's own reach). True once it is done.
    public static bool PlaceShip(GameObject ship, Camera cam)
    {
        if (!shipDue || ship == null || cam == null) return false;
        shipDue = false;
        Vector3 at = ShipWorld(Pending.shipViewport, cam, ship.transform.position.z);
        ship.transform.position = new Vector3(ShipReach.ClampX(at.x), movePlayer.ClampPlayerY(at.y), at.z);
        return true;
    }

    // How far in the rails are `t` seconds after the run arrived: 0 above the view .. 1 in place (eases out, no overshoot).
    public static float RailK(float t) { return IntroSim.Ease.Bezier(.16f, .84f, .3f, 1f, Mathf.Clamp01(t / RailSeconds)); }

    // The cover's alpha `t` seconds into the fade, and pip i's flight (0 where it landed .. 1 on the counter).
    public static float CoverAlpha(float t) { float k = Mathf.Clamp01(t / FadeSeconds); return 1f - k * k * (3f - 2f * k); }
    public static float PipK(float t) { return IntroSim.Ease.Bezier(.4f, 0f, .2f, 1f, Mathf.Clamp01(t / PipSeconds)); }
    public static float PipAlpha(float t) { return 1f - Mathf.Clamp01((t - PipSeconds * .7f) / (PipSeconds * .5f)); }

    // ------------------------------------------------------------------ the live cover

    public static ColdOpenHandOff Live { get; private set; }
    public static System.Func<string> ActiveScene = () => SceneManager.GetActiveScene().name;

    public bool Arrived { get { return arrived; } }
    public float FadeTime { get { return fadeTime; } }
    public RawImage Cover { get { return cover; } }

    public RailFlight Rails { get { return rails; } }

    Texture2D frame;
    RawImage cover;
    RailFlight rails;
    float railTime;
    readonly Image[] pips = new Image[ColdOpenSim.Pips * 2];
    readonly Vector2[] pipFrom = new Vector2[ColdOpenSim.Pips];
    Vector2 pipTo, pipSize;
    bool arrived, hasCounter;
    int settle;
    float waited, fadeTime;

    // The cold open's last frame, held over everything until the run is up. `frame` may be null (no capture): the run
    // is then simply faded in from the plan.
    public static ColdOpenHandOff Begin(Texture2D frame)
    {
        if (Live != null) Live.Finish();
        var go = new GameObject("~ColdOpenHandOff", typeof(RectTransform), typeof(Canvas)) { layer = 5 };
        if (Application.isPlaying) DontDestroyOnLoad(go);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        var h = go.AddComponent<ColdOpenHandOff>();
        h.frame = frame;
        h.Build(canvas);
        Live = h;
        return h;
    }

    void Build(Canvas canvas)
    {
        var coverGo = new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)) { layer = 5 };
        coverGo.transform.SetParent(canvas.transform, false);
        cover = coverGo.GetComponent<RawImage>();
        cover.texture = frame;
        cover.raycastTarget = false;
        cover.enabled = frame != null;
        var rt = cover.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;

        var plan = Pending;
        float w = ScreenInfo.Width, h = ScreenInfo.Height;
        pipSize = new Vector2(plan.pipSizeViewport.x * w, plan.pipSizeViewport.y * h);
        int n = plan.pipViewport != null ? Mathf.Min(ColdOpenSim.Pips, plan.pipViewport.Length) : 0;
        for (int i = 0; i < ColdOpenSim.Pips; i++)
        {
            if (i < n) pipFrom[i] = new Vector2(plan.pipViewport[i].x * w, plan.pipViewport[i].y * h);
            for (int b = 0; b < 2; b++)
            {
                var go = new GameObject("Pip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)) { layer = 5 };
                go.transform.SetParent(canvas.transform, false);
                var img = go.GetComponent<Image>();
                img.color = ColdOpen.Red;
                img.raycastTarget = false;
                img.enabled = i < n;
                var prt = img.rectTransform;
                prt.anchorMin = prt.anchorMax = Vector2.zero;
                prt.pivot = new Vector2(.5f, .5f);
                pips[i * 2 + b] = img;
            }
        }
        pipTo = n > 0 ? pipFrom[0] : Vector2.zero;
        Apply(0f);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
        if (!arrived)
        {
            waited += dt;
            if (ActiveScene() == RunScene) Arrive();
            else if (waited >= MaxWaitSeconds) { TouchInput.EndCarry(); Finish(); }   // (no run to carry the hold into)
            return;
        }
        // the ship may spawn a frame after the scene (spawnShips.Start): it is placed the moment it exists
        if (shipDue) PlaceShip(ShipSpawn.Live, CameraFit.Main);
        if (settle < SettleFrames) { settle++; return; }
        fadeTime += dt;
        railTime += dt;
        if (rails != null) rails.Apply(RailK(railTime));
        Apply(fadeTime);
        if (fadeTime >= Mathf.Max(Mathf.Max(FadeSeconds, PipSeconds * 1.2f), RailSeconds)) Finish();
    }

    // The run's scene is up: its ship goes where the cold open's was, the pips learn where the pause counter is, and
    // the cold open's song starts to fade under the run's.
    public void Arrive()
    {
        if (arrived) return;
        arrived = true;
        PlaceShip(ShipSpawn.Live, CameraFit.Main);
        var counter = SceneUtil.FindAny(PauseCounterName);
        var crt = counter != null ? counter.transform as RectTransform : null;
        if (crt != null)
        {
            var canvas = crt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            pipTo = RectTransformUtility.WorldToScreenPoint(cam, crt.TransformPoint(crt.rect.center));
            hasCounter = true;
        }
        ColdOpenMusic.End(ColdOpenMusic.FadeOutSeconds);
        rails = RailFlight.Begin(CameraFit.Main);
        if (rails != null) rails.Apply(0f);
    }

    public void Apply(float t)
    {
        if (cover != null && cover.enabled) cover.color = new Color(1f, 1f, 1f, CoverAlpha(t));
        float k = hasCounter ? PipK(t) : 0f, a = arrived ? PipAlpha(t) : 1f;
        for (int i = 0; i < ColdOpenSim.Pips; i++)
        {
            // they close up as they converge on the counter
            Vector2 to = pipTo + new Vector2((i - 2) * pipSize.x * .6f, 0f);
            Vector2 at = Vector2.LerpUnclamped(pipFrom[i], to, k);
            for (int b = 0; b < 2; b++)
            {
                var img = pips[i * 2 + b];
                if (img == null || !img.enabled) continue;
                img.rectTransform.anchoredPosition = at + new Vector2((b == 0 ? -.3f : .3f) * pipSize.x, 0f);
                img.rectTransform.sizeDelta = new Vector2(pipSize.x * .36f, pipSize.y);
                img.color = new Color(ColdOpen.Red.r, ColdOpen.Red.g, ColdOpen.Red.b, a);
            }
        }
    }

    public void Finish()
    {
        if (Live == this) Live = null;
        Clear();
        if (rails != null) { rails.End(); rails = null; }
        ColdOpenMusic.End(ColdOpenMusic.FadeOutSeconds);
        if (frame != null) { if (Application.isPlaying) Destroy(frame); else DestroyImmediate(frame); frame = null; }
        if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
    }

    void OnDestroy() { if (Live == this) Live = null; if (rails != null) { rails.End(); rails = null; } }
}

// The run's rails flying in: stand-ins of the two rails (their own mesh, their own material instance, so the art and its
// scroll are the rails' own) start above the view and come down into the rails' places, while the real rails wait
// hidden exactly where they belong. Nothing that reads the rails (the lane, RailFit, the mines) ever sees them move.
public class RailFlight
{
    struct Piece { public Renderer real; public Transform standIn; public Vector3 rest; }

    readonly System.Collections.Generic.List<Piece> pieces = new System.Collections.Generic.List<Piece>();
    readonly GameObject root;
    readonly float drop;

    public int Count { get { return pieces.Count; } }
    public float Drop { get { return drop; } }
    public bool Ended { get; private set; }
    public Renderer Real(int i) { return pieces[i].real; }
    public Transform StandIn(int i) { return pieces[i].standIn; }
    public Vector3 Rest(int i) { return pieces[i].rest; }

    RailFlight(float drop)
    {
        this.drop = drop;
        root = new GameObject("~RailFlight");
    }

    // Null when the scene has no rails to fly in.
    public static RailFlight Begin(Camera cam)
    {
        float viewH = cam != null && cam.orthographic ? cam.orthographicSize * 2f : 2f * CameraFit.AuthoredSize;
        RailFlight flight = null;
        foreach (string name in ColdOpenHandOff.RailNames)
        {
            var go = SceneUtil.FindAny(name);
            if (go == null) continue;
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue;
                Transform copy = Copy(r);
                if (copy == null) continue;
                if (flight == null) flight = new RailFlight(viewH * 1.15f);
                copy.SetParent(flight.root.transform, true);
                flight.pieces.Add(new Piece { real = r, standIn = copy, rest = copy.position });
                r.enabled = false;
            }
        }
        return flight;
    }

    // The same picture as `r`, and nothing else: no collider, no script.
    static Transform Copy(Renderer r)
    {
        var go = new GameObject("rail " + r.name) { layer = r.gameObject.layer };
        go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
        go.transform.localScale = r.transform.lossyScale;
        Renderer made = null;
        var mesh = r.GetComponent<MeshFilter>();
        var sprite = r as SpriteRenderer;
        if (r is MeshRenderer && mesh != null)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            made = go.AddComponent<MeshRenderer>();
        }
        else if (sprite != null)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite.sprite; sr.color = sprite.color; sr.flipX = sprite.flipX; sr.flipY = sprite.flipY;
            sr.drawMode = sprite.drawMode; sr.size = sprite.size;
            made = sr;
        }
        if (made == null) { BackdropAtlas.Kill(go); return null; }
        made.sharedMaterials = r.sharedMaterials;   // the rail's own material instance: its art, and its scroll
        made.sortingLayerID = r.sortingLayerID;
        made.sortingOrder = r.sortingOrder;
        return go.transform;
    }

    // k: 0 above the view .. 1 in place.
    public void Apply(float k)
    {
        if (Ended) return;
        foreach (var p in pieces)
            if (p.standIn != null) p.standIn.position = p.rest + new Vector3(0f, (1f - k) * drop, 0f);
    }

    // The real rails show again (exactly where the stand-ins ended) and the stand-ins go.
    public void End()
    {
        if (Ended) return;
        Ended = true;
        foreach (var p in pieces) if (p.real != null) p.real.enabled = true;
        BackdropAtlas.Kill(root);
    }
}

// The cold open's song (the old tutorial's track, Resources/Audio/Tutorial), quiet under the cold open's effects.
// It rises over the home music as the cold open starts (the home music falls away under it) and falls away under the
// run's own song at the hand-off: cross-fades both ways, never a cut, never a restart. It is on the music bus: the
// MUSIC switch and slider apply every frame (SoundSettings.MusicGain), and the effects volume does not touch it.
public class ColdOpenMusic : MonoBehaviour
{
    public const string ClipPath = "Audio/Tutorial";
    public const float Level = .42f;              // of full music level: the tape-stop, snap and shatter stay on top
    public const float FadeInSeconds = 1.2f, FadeOutSeconds = 1.5f;

    public static ColdOpenMusic Live { get; private set; }
    public static int Starts { get; private set; }
    public static int Ends { get; private set; }
    public static System.Func<float> Clock = () => Time.unscaledTime;
    public static void ResetCounters() { Starts = Ends = 0; }

    public AudioSource Source { get { return source; } }
    public float Volume { get; private set; }       // what the source is set to (also when no source: tests)
    public float HomeGain { get; private set; }     // what is left of the home music under it, 1 .. 0
    public bool Ending { get { return endAt >= 0f; } }

    AudioSource source, home;
    float startAt, endAt = -1f, endSeconds, homeBase = 1f;

    // The gain at a moment (pure): up over FadeInSeconds from the start, down over `endSeconds` from the end.
    public static float GainAt(float sinceStart, float sinceEnd, float endSeconds)
    {
        float up = Mathf.Clamp01(sinceStart / FadeInSeconds);
        up = up * up * (3f - 2f * up);
        if (sinceEnd < 0f) return up;
        float down = 1f - Mathf.Clamp01(sinceEnd / Mathf.Max(.01f, endSeconds));
        return up * down * down;
    }

    // Starts the song under the cold open (once: a second call is the same song carrying on).
    public static ColdOpenMusic Begin()
    {
        if (Live != null) return Live;
        var go = new GameObject("~ColdOpenMusic");
        if (Application.isPlaying) DontDestroyOnLoad(go);
        var m = go.AddComponent<ColdOpenMusic>();
        Live = m;
        Starts++;
        m.startAt = Clock();
        m.home = MenuMusic.Keeper;
        float gain = SoundSettings.MusicGain;
        if (m.home != null) m.homeBase = gain > .001f ? m.home.volume / gain : 1f;
        if (!GateAudio.Simulate && Application.isPlaying)
        {
            var clip = Resources.Load<AudioClip>(ClipPath);
            if (clip != null)
            {
                m.source = go.AddComponent<AudioSource>();
                m.source.clip = clip;
                m.source.loop = true;
                m.source.playOnAwake = false;
                m.source.spatialBlend = 0f;
                m.source.volume = 0f;
                SoundSettings.MarkMusic(m.source);
                m.source.Play();
            }
        }
        m.Tick();
        return m;
    }

    // Lets the song fall away over `seconds` and go (the run's song is rising over it). Safe to call twice.
    public static void End(float seconds)
    {
        var m = Live;
        if (m == null || m.Ending) return;
        m.endAt = Clock();
        m.endSeconds = seconds;
        Ends++;
        m.Tick();
    }

    void Update() { Tick(); }

    public void Tick()
    {
        float now = Clock();
        float g = GainAt(now - startAt, endAt < 0f ? -1f : now - endAt, endSeconds);
        float bus = SoundSettings.MusicGain;
        Volume = Level * bus * g;
        if (source != null) source.volume = Volume;
        // the home music falls away as this rises (and never comes back: the run ends it)
        float up = Mathf.Clamp01((now - startAt) / FadeInSeconds);
        HomeGain = 1f - up * up * (3f - 2f * up);
        if (home != null) home.volume = homeBase * bus * HomeGain;
        if (endAt >= 0f && now - endAt >= endSeconds) Stop();
    }

    void Stop()
    {
        if (Live == this) Live = null;
        if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
    }

    void OnDestroy() { if (Live == this) Live = null; }
}
