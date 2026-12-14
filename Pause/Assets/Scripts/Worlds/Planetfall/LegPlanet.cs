using UnityEngine;

// The planet the ship flies to after a lift-off (user-approved 2026-11-30, space_leg_flight_timeline_v3): from the cloud break
// (LiftoffTimeline.FlyFrom) the next world's planet peeks in at the TOP edge and the ship closes on it at a constant speed, so it
// grows as 1 / distance -- slow at first, swelling at the end -- and comes down to its station (Planetfall.StationRadius at
// Planetfall.StationHeight, its home x) at LiftoffTimeline.ArriveAt, the gateway. There the planetfall's approach takes over in the
// very same pose (Planetfall.Spawn with a station x: already on station, the same turn), with its reticle and its
// pressure -- landing is the pilot's choice, never automatic. On the last world's way round there is no planetfall: the planet
// (Frost's, the Space level's own destination) holds on station behind the portal and lets go once the loop has begun.
//
// It is the world's one planet (PlanetFlipbooks' sheet) and turns the one way every world planet turns (PlanetSpin: a continuous
// rotation, never frames swapping), on the same clock the planetfall then carries on.
//
// CRISP AT EVERY SIZE. The rotation sheets (Worlds/Dock/<world>_rot_bare, 1024 px frames) are point-filtered pixel art with no
// mipmaps: right from about half size up (the station, the descent's swell), but at first sight the disc is ~1/20 of its source,
// where point sampling sparkles and crawls as it turns. So the far end draws the FAR sheet (<world>_rot_far: the same frames
// area-averaged to 256 px, mipmapped, trilinear) and cross-fades to the full sheet between FarBelow -/+ FarBlend of radius;
// both are turned by PlanetSpin on the same clock, so they always show the same pose.
//
// Clock: Liftoff poses it every running frame from its own clock (Pose); holding on station it steps itself on running frames
// only (WorldManager.Flying). Everything is built once; a frame allocates nothing.
public class LegPlanet : MonoBehaviour
{
    // ---- tunables ----
    // Radius (world u) below which the far sheet draws, and the half-width of the cross-fade to the full sheet.
    public static float FarBelow = .8f, FarBlend = .15f;
    // At first sight its x is this many times its home x (a little wider), easing home as it nears.
    public static float FirstXScale = 1.4f;
    // How fast it lets go once the loop has begun (alpha per second).
    public static float FadeRate = .8f;
    public const string FarSuffix = "_rot_far";
    // Sorting: the planetfall planet's (between Space's nearest bodies and its dust).
    public const int FarOrder = Planetfall.PlanetOrder, NearOrder = Planetfall.PlanetOrder + 2, RimOrder = Planetfall.PlanetOrder + 4;

    // The one in flight or holding, if any.
    public static LegPlanet Live { get; private set; }

    // It owns the sky's hero-planet slot now (SpaceDirector.Quiet): in flight, or holding behind a portal still open --
    // not once it is letting go (the world has changed; it only fades).
    public static bool HoldsSky
    {
        get
        {
            var p = Live;
            if (p == null) return false;
            if (!p.holding) return true;
            var wm = WorldManager.Instance;
            return !p.letGo && wm != null && wm.PortalIsOpen;
        }
    }

    int world = -1;
    float homeX = float.NaN, cueA = .45f;
    Color cue = new Color(.55f, .95f, .85f, 1f);
    bool nearRequested, holding, letGo, shown;
    float holdSeconds, alpha = 1f;
    Sprite[] near, far;
    Texture2D farTex;
    SpriteRenderer farR, nearR, rim;
    // (made in Build: Unity refuses a MaterialPropertyBlock in a MonoBehaviour's field initializer)
    MaterialPropertyBlock farBlock, nearBlock;

    public int World { get { return world; } }
    public float HomeX { get { return homeX; } }
    public float Radius { get; private set; }
    public Vector3 Centre { get; private set; }
    public bool Holding { get { return holding; } }
    public bool Shown { get { return shown; } }
    // Which sheet carries the disc now (tests): the far one's share, 0..1.
    public float FarShare { get; private set; }
    public SpriteRenderer FarRenderer { get { return farR; } }
    public SpriteRenderer NearRenderer { get { return nearR; } }

    // Liftoff.Spawn: the flight's planet for `world` (WorldManager index >= 1), hidden until the break. Null when it has no art.
    public static LegPlanet Begin(int world, Sprite ring)
    {
        End();
        if (world < 1 || PlanetFlipbooks.PathOf(world) == null || PlanetFlipbooks.Missing(world) || PlanetSpin.Material == null) return null;
        var go = new GameObject("~LegPlanet");
        var p = go.AddComponent<LegPlanet>();
        p.world = world;
        foreach (var d in PlanetfallCatalog.All) if (d != null && d.world == world) p.cue = d.cue;
        p.Build(ring);
        Live = p;
        return p;
    }

    // Gone at once (a reset, the planetfall taking over).
    public static void End()
    {
        if (Live != null) BossUtil.Kill(Live.gameObject);
        Live = null;
    }

    // The far sheet's Resources path for `world`.
    public static string FarPathOf(int world)
    {
        string p = PlanetFlipbooks.PathOf(world);
        return p != null ? p.Replace("_rot_bare", FarSuffix) : null;
    }

    void Build(Sprite ring)
    {
        nearRequested = PlanetFlipbooks.Request(world);   // (async while playing: it has the whole climb to arrive)
        farTex = Resources.Load<Texture2D>(FarPathOf(world));
        if (farTex != null)
        {
            var l = FlipbookGrid.Find(farTex.width, farTex.height, PlanetFlipbooks.FrameCount);
            if (l.Valid) far = FlipbookGrid.Cut(farTex, l, "leg_far");
        }
        farBlock = new MaterialPropertyBlock();
        nearBlock = new MaterialPropertyBlock();
        farR = Part("Far", FarOrder);
        nearR = Part("Near", NearOrder);
        farR.sharedMaterial = nearR.sharedMaterial = PlanetSpin.Material;
        rim = Part("Rim", RimOrder);
        rim.sprite = ring;
    }

    SpriteRenderer Part(string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    // The home x the planet flies to and holds at (Planetfall's station x). Chosen once, on the side away from `awaySide`
    // (the leg landmark's edge): set by Liftoff at the break.
    public void SetHome(float awaySide)
    {
        if (!float.IsNaN(homeX)) return;
        float side = awaySide > 0f ? -1f : 1f;
        homeX = side * Random.Range(Planetfall.HomeMinX, Planetfall.HomeMaxX);
    }

    // One flight frame at the lift-off's clock `t` in the view (centre, half sizes).
    public void Pose(float t, Vector3 centre, float halfW, float halfH)
    {
        if (holding) return;
        if (t < LiftoffTimeline.FlyFrom) { Hide(); return; }
        if (float.IsNaN(homeX)) SetHome(LegSkirmish.LandmarkSideNow());
        float r1 = Planetfall.StationRadius;
        float r = LiftoffTimeline.FlightRadius(t, r1), p = LiftoffTimeline.Flight01(t, r1);
        float top = centre.y + halfH + r * .35f;                                  // first sight: peeking in over the top edge
        float station = Mathf.Lerp(centre.y - halfH, centre.y + halfH, Planetfall.StationHeight);
        float x = centre.x + homeX * Mathf.Lerp(FirstXScale, 1f, p);
        float a = LiftoffTimeline.Ramp(t, LiftoffTimeline.FlyFrom, LiftoffTimeline.FlyFrom + .4f);
        Draw(new Vector3(x, Mathf.Lerp(top, station, p), 0f), r, a, Planetfall.ArriveSeconds - (LiftoffTimeline.ArriveAt - t));
    }

    // The gateway has opened and no planetfall took the planet over (the last world's portal round to Space, or a planet whose
    // planetfall art is missing): it holds on station, drifting like the planetfall's, until the world changes.
    public void Hold()
    {
        holding = true;
        holdSeconds = 0f;
        StepHold(0f);
    }

    void Update()
    {
        if (holding && WorldManager.Flying) StepHold(Time.deltaTime);
    }

    // One holding frame (public: edit-mode tests step it).
    public void StepHold(float dt)
    {
        if (!holding) return;
        holdSeconds += dt;
        var wm = WorldManager.Instance;
        if (wm == null || !wm.PortalIsOpen) letGo = true;      // the way on was flown: the loop (or the world) has begun
        if (letGo)
        {
            alpha -= dt * FadeRate;
            if (alpha <= 0f) { if (Live == this) Live = null; BossUtil.Kill(gameObject); return; }
        }
        Vector3 centre; float halfW, halfH;
        View(out centre, out halfW, out halfH);
        float x = centre.x + homeX + Planetfall.DriftHalf * Mathf.Sin(holdSeconds * 2f * Mathf.PI / Mathf.Max(.1f, Planetfall.DriftSeconds));
        float y = Mathf.Lerp(centre.y - halfH, centre.y + halfH, Planetfall.StationHeight);
        Draw(new Vector3(x, y, 0f), Planetfall.StationRadius, alpha, Planetfall.ArriveSeconds + holdSeconds);
    }

    static void View(out Vector3 centre, out float halfW, out float halfH)
    {
        var cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            centre = cam.transform.position;
            halfH = cam.orthographicSize;
            halfW = halfH * cam.aspect;
        }
        else
        {
            centre = Vector3.zero;
            halfW = CameraFit.GameplayHalfWidth;
            halfH = halfW * 19.5f / 9f;
        }
        centre.z = 0f;
    }

    void Hide()
    {
        shown = false;
        farR.enabled = nearR.enabled = rim.enabled = false;
    }

    // The disc centred on `at`, `r` world units, at `a`, its turn at `seconds` (the planetfall's clock at the hand-off).
    void Draw(Vector3 at, float r, float a, float seconds)
    {
        Radius = r;
        Centre = at;
        if (near == null && nearRequested) near = PlanetFlipbooks.Frames(world);
        if (a <= .002f || (near == null && far == null)) { Hide(); return; }
        shown = true;
        // far below FarBelow, the full sheet above, cross-faded (the near one drawn over the far one, so the disc never thins)
        float farShare = far == null ? 0f : near == null ? 1f : 1f - LiftoffTimeline.Ramp(r, FarBelow - FarBlend, FarBelow + FarBlend);
        FarShare = farShare;
        float w = 2f * r / PlanetFlipbooks.DiscShare;
        Disc(farR, farBlock, far, seconds, at, w, farShare > .002f ? a : 0f);
        Disc(nearR, nearBlock, near, seconds, at, w, a * (1f - farShare));
        rim.transform.position = at;
        rim.transform.localScale = Vector3.one * (2f * r * 1.015f / PlanetfallArt.RingRadius);
        Color c = cue;
        c.a = a * cueA;
        rim.color = c;
        rim.enabled = rim.sprite != null && c.a > .002f;
    }

    // One cell of the sheet, never swapped; PlanetSpin turns it to `seconds`.
    static void Disc(SpriteRenderer sr, MaterialPropertyBlock block, Sprite[] frames, float seconds, Vector3 at, float w, float a)
    {
        if (frames == null || a <= .002f) { sr.enabled = false; return; }
        if (sr.sprite != frames[0]) sr.sprite = frames[0];
        sr.transform.position = at;
        sr.transform.localScale = Vector3.one * w;
        sr.color = new Color(1f, 1f, 1f, a);
        PlanetSpin.Apply(sr, block, seconds);
        sr.enabled = true;
    }

    void OnDestroy()
    {
        if (Live == this) Live = null;
        if (far != null) foreach (var s in far) if (s != null) BossUtil.Kill(s);
        far = null;
        if (farTex != null) Resources.UnloadAsset(farTex);
        farTex = null;
        if (nearRequested) PlanetFlipbooks.Release(world);
        nearRequested = false;
        near = null;
    }
}
