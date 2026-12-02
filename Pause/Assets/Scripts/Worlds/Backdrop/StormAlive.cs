using UnityEngine;

// Storm's STORY LIFE (2026-11-30, the user's alive pass: "proper smoke and things that make the env feel alive", "abandoned but not too
// abandoned"). Each layout is a story (Art/Worlds/Storm/backdrop_story~/story.md: v1 The Halyard Concession, v2 The Anvil Field, v3 The Last
// Lamp, v4 The Shelf Line) and everything below is placed by it, as DATA in the layout's folder (Backdrop3/v<n>/alive.json, its sprites in
// the layout's own atlas v<n>/life, both drawn by backdrop_story~/alive_storm.py from the finished tile and Codex's loops):
//
//   spots     a looped strip PINNED to a tile texel, unscaled (one strip px = one screen px of the 1080 px view) and ungraded, each copy in
//             the tile's columns and rows (BackdropDirector.PlaceOverlayCopies): the smoke off the refinery's flare stack, the steam the
//             rods vent after a strike, the wreck's and the gunship's smoulder, the tug's exhaust, the skimmer's intake vapour (each sprite
//             pivots on its SOURCE pixel on the painted prop, the plume trailing toward the lower right with the planet's ONE wind), the
//             rain shafts under dark cells, the scud tearing off the shelf arcs, the night side's aurora. r (texels): the spot's KEEP-OUT.
//   nests     the lightning painted into the deck's canyons: a lit cut of the tile's own pixels over the canyon, dark until the weather
//             fires a pulse while it is in view; then it lights with that pulse's envelope (StormLightning.Envelope x peak x NestAlpha) and the
//             pulse's glow is drawn at the nest. Nests only ever light on StormLightning's pulses, so its photosensitivity limits hold.
//   circles   creatures haunting a place (the approved aloft strips, drawn small at deck level): manta rays riding an updraft, sky jellies
//             grazing the static by a cell, n of them evenly spaced on a slow circle of r texels.
//   props     the vortex and the lightning cell where the story puts them (placed once per pass of the loop, never dealt at random)
//   sites     the elite launch strips where the story puts them (never dealt at random; StorySite)
//   zones     where the landmarks (gantry, turbine raft, relay dish) may stand: the works. Outside every zone the planner keeps them out
//             (landmarks only: the altitude's ground cannons and everything else still stand anywhere the painted and story keep-outs allow).
// Movers keep clear: every spot's, nest's, circle's and story prop's keep-out joins the planner's KeepOut (nothing is placed on it) and
// ClearOfPinned / StretchClear (fork bolts, debris and the aloft slide pass round the creature circles as round a prop). A layout without alive.json
// shows none of it. Everything runs on the director's scaled clock (a paused game is a still frame); nothing is allocated per frame.
public static class StormAliveTuning
{
    public const string File = "alive", Atlas = "life";      // (the atlas is a texture + manifest pair: it cannot share the data's name)
    public const int Frames = 8, Copies = 6;
    public const float NestAlpha = .9f;
    public const float CreatureFps = 6f;
    public static readonly Color CreatureTint = new Color(.86f, .89f, .96f, .9f);
    // the planet's one wind (tile texels, y down): every plume trails this way from its source (alive.json carries each strip's measured drift)
    public static readonly Vector2 Wind = new Vector2(1f, .8f);

    // a spot: its sprite pivots on (x, y) (a plume's SOURCE pixel); its keep-out is the disc (kx, ky, r) over what it covers; (dx, dy) the strip's
    // measured drift from the source (px, y down: the wind's way for a plume)
    [System.Serializable] public class Spot { public int i; public string kind; public float x, y, kx, ky, r, dx, dy; public int w, h, ms; }
    [System.Serializable] public class Nest { public int i; public float x, y, r; public int w, h; }
    [System.Serializable] public class Circle { public string kind; public int variant, n; public float x, y, r, w, period; }
    [System.Serializable] public class Placed { public string kind; public float x, y; }
    [System.Serializable] public class Zone { public float x, y, r; }
    [System.Serializable] public class Data
    {
        public Spot[] spots = new Spot[0]; public Nest[] nests = new Nest[0]; public Circle[] circles = new Circle[0];
        public Placed[] props = new Placed[0]; public Placed[] sites = new Placed[0]; public Zone[] zones = new Zone[0];
    }

    public static Data Load(string folder)
    {
        var t = WorldArtPreload.Load<TextAsset>(folder + File);
        var d = t != null ? JsonUtility.FromJson<Data>(t.text) : null;
        if (d == null) return new Data();
        if (d.spots == null) d.spots = new Spot[0];
        if (d.nests == null) d.nests = new Nest[0];
        if (d.circles == null) d.circles = new Circle[0];
        if (d.props == null) d.props = new Placed[0];
        if (d.sites == null) d.sites = new Placed[0];
        if (d.zones == null) d.zones = new Zone[0];
        return d;
    }

    public static string SpotCell(int i, int f) { return "sp" + i + "_" + f.ToString("00"); }
    public static string NestCell(int i) { return "nest" + i; }
    public static int Kind(string prop) { return System.Array.IndexOf(StormPropsTuning.Ground, prop); }
    public static int Creature(string kind) { return System.Array.IndexOf(StormPropsTuning.Aloft, kind); }
}

public partial class StormDirector
{
    StormAliveTuning.Data alive = new StormAliveTuning.Data();
    BackdropPool spotPool, nestPool, creaturePool;
    BackdropPiece[] spotPieces = new BackdropPiece[0], nestPieces = new BackdropPiece[0], creaturePieces = new BackdropPiece[0];
    Sprite[][] spotFrames = new Sprite[0][], nestFrames = new Sprite[0][];
    Sprite[][] creatureFrames = new Sprite[0][];        // per circle
    float[] spotPhase = new float[0];
    float[] nestAge = new float[0], nestPeak = new float[0];
    double[] storySiteAt = new double[0];               // per story launch strip: the ground row of its last copy tried (NaN none)
    double[] storyPropAt = new double[0];               // per story prop: the ground row of its last copy put up (NaN none)
    bool landmarkPlacing;                               // a landmark (Spot / Pair) is being placed: the land zones apply (never to cannons, sites)

    public StormAliveTuning.Data Alive => alive;
    public BackdropPool AliveSpots => spotPool;
    public BackdropPool AliveNests => nestPool;
    public BackdropPool AliveCreatures => creaturePool;
    public bool StoryPropsOn => alive.props.Length > 0;
    public bool StorySitesOn => alive.sites.Length > 0;
    public bool LandZonesOn => alive.zones.Length > 0;
    // the spots / nests whose frames are missing from the atlas (tests: 0)
    public int AliveWithoutArt
    {
        get
        {
            int n = 0;
            foreach (var f in spotFrames) if (f == null || f.Length != StormAliveTuning.Frames || f[0] == null) n++;
            foreach (var f in nestFrames) if (f == null || f.Length != 1 || f[0] == null) n++;
            return n;
        }
    }
    public int NestsLit { get; private set; }
    public float NestLight(int i) { return i >= 0 && i < nestAge.Length ? StormLightning.Envelope(nestAge[i]) * nestPeak[i] * StormAliveTuning.NestAlpha : 0f; }
    public int SpotFrame(int i) { return SpotFrameAt(i, clock); }
    int SpotFrameAt(int i, float t)
    {
        int ms = Mathf.Max(40, alive.spots[i].ms);
        return (int)Mathf.Repeat(Mathf.Floor((t + spotPhase[i]) * 1000f / ms), StormAliveTuning.Frames);
    }

    // Called from BuildProps, after BuildBaked (its keep-outs are wrapped by ours).
    void BuildAlive()
    {
        alive = StormAliveTuning.Load(BackdropCatalog.TileFolder("Storm", set.Variant));
        aliveGuns = GunGround.Load(BackdropCatalog.TileFolder("Storm", set.Variant));     // (now: the opening deal's landmarks keep off it)
        if (!planner.Ready) { alive = new StormAliveTuning.Data(); return; }
        var art = set.VariantAtlas(StormAliveTuning.Atlas);
        int ns = alive.spots.Length, nn = alive.nests.Length;
        spotFrames = new Sprite[ns][]; spotPhase = new float[ns];
        for (int i = 0; i < ns; i++)
        {
            var f = new Sprite[StormAliveTuning.Frames];
            for (int k = 0; k < f.Length; k++) f[k] = art != null ? art.Get(StormAliveTuning.SpotCell(alive.spots[i].i, k)) : null;
            spotFrames[i] = f;
            spotPhase[i] = PRand(0f, StormAliveTuning.Frames * Mathf.Max(40, alive.spots[i].ms) / 1000f);   // its own phase: nothing in step
        }
        nestFrames = new Sprite[nn][]; nestAge = new float[nn]; nestPeak = new float[nn];
        for (int i = 0; i < nn; i++) { nestFrames[i] = new[] { art != null ? art.Get(StormAliveTuning.NestCell(alive.nests[i].i)) : null }; nestAge[i] = 99f; }
        int nc = 0;
        creatureFrames = new Sprite[alive.circles.Length][];
        for (int c = 0; c < alive.circles.Length; c++)
        {
            var d = alive.circles[c];
            int kd = StormAliveTuning.Creature(d.kind);
            Sprite[] fr = null;
            if (kd >= 0 && aloftStrips != null) { var vs = aloftStrips[kd]; fr = vs[Mathf.Clamp(d.variant, 0, vs.Length - 1)] ?? vs[0]; }
            creatureFrames[c] = fr ?? new Sprite[0];
            if (creatureFrames[c].Length > 0) nc += Mathf.Max(0, d.n);
        }
        storyPropAt = new double[alive.props.Length];
        for (int i = 0; i < storyPropAt.Length; i++) storyPropAt[i] = double.NaN;
        storySiteAt = new double[alive.sites.Length];
        for (int i = 0; i < storySiteAt.Length; i++) storySiteAt[i] = double.NaN;

        int ground = set.Spec.Order("ground"), mid = set.Spec.Order("mid");
        // nests: on the deck itself (just above the baked overlays: mid + 2), under the vapour strip and every prop
        if (nn > 0)
        {
            nestPool = Pool("ground", nn * StormAliveTuning.Copies, false, mid + 2 - ground);
            nestPieces = new BackdropPiece[nn * StormAliveTuning.Copies];
            InitOverlayCopies(nestPool, nestPieces, nestFrames, "ground");
        }
        // spots: over the props (a plume leaves its stack over the hull), under the aloft layer and the weather
        if (ns > 0)
        {
            spotPool = Pool("ground", ns * StormAliveTuning.Copies, false, 3);
            spotPieces = new BackdropPiece[ns * StormAliveTuning.Copies];
            InitOverlayCopies(spotPool, spotPieces, spotFrames, "ground");
        }
        if (nc > 0)
        {
            creaturePool = Pool("ground", nc, false, 4);
            creaturePieces = new BackdropPiece[nc];
            for (int i = 0; i < nc; i++) creaturePieces[i] = creaturePool.Spawn();
            foreach (var p in creaturePieces) if (p != null) { p.rate = set.Spec.Rate("ground"); p.Show(false); }
        }
        if (alive.spots.Length + alive.nests.Length + alive.circles.Length + alive.props.Length + alive.zones.Length > 0)
        {
            var bakedKeep = planner.KeepOut;
            planner.KeepOut = (x, gy, rx, ry) => (bakedKeep != null && bakedKeep(x, gy, rx, ry)) || InAliveKeepout(x, gy, rx, ry, landmarkPlacing);
        }
    }

    // ---- gun ground: the story's discs are Backdrop3/v<n>/guns.json (GunGround, BackdropDirector.Guns; story.md's placement table and
    // backdrop_story~/guns_v<n>.py). The search there sets the painted keep-outs aside (the discs were checked clear of every work,
    // plume, nest, circle, story prop and launch strip offline: gun_ground.py check), so it refuses only a live prop's footprint.
    public override bool GroundPropsTaken(float x, double gy, float rx, float ry) { return PropsTouch(x, gy, rx, ry); }
    // (loaded with the story in BuildAlive, before the opening deal; BackdropDirector.Init loads the same file only after Build)
    public override GunGround Guns => aliveGuns ?? base.Guns;
    GunGround aliveGuns;
    bool PropsTouch(float x, double gy, float rx, float ry)
    {
        foreach (var pool in new[] { props, cells })      // (a placement-time check, a few times a pass: not per frame)
        {
            if (pool == null) continue;
            foreach (var p in pool.items)
            {
                if (!p.active) continue;
                float h = KeepX(p.kind, p.size);
                if (Mathf.Abs(p.x - x) < h + rx && System.Math.Abs(p.gy - gy) < h * .8f + ry) return true;
            }
        }
        return false;
    }

    // ---- the tile's texel <-> the ground ----
    float AliveTexelUnits { get { return planner.Tile.TileWidth / StormBaked.TileW; } }
    void AliveGround(float tx, float ty, double near, out float x, out double gy)
    {
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        x = (tx / StormBaked.TileW - .5f) * tw;
        double g0 = (1.0 - ty / StormBaked.TileH) * th - HalfH;
        gy = g0 + System.Math.Round((near - g0) / th) * th;
    }

    // Does a ground box (centre x, gy; half-sizes rx, ry, world units) meet the story's keep-outs: a spot's, a nest's, a circle's or a story
    // prop's disc, or (`landmark`: a piece the planner places) lie outside every land zone?
    public bool InAliveKeepout(float x, double gy, float rx, float ry, bool landmark)
    {
        if (planner == null || !planner.Ready) return false;
        float tx, ty, hx, hy;
        ToTexels(x, gy, rx, ry, out tx, out ty, out hx, out hy);
        foreach (var s in alive.spots) if (s.r > 0f && DiscTouches(tx, ty, hx, hy, s.kx, s.ky, s.r)) return true;
        foreach (var n in alive.nests) if (n.r > 0f && DiscTouches(tx, ty, hx, hy, n.x, n.y, n.r)) return true;
        foreach (var c in alive.circles) if (DiscTouches(tx, ty, hx, hy, c.x, c.y, c.r + c.w * .5f)) return true;
        for (int i = 0; i < alive.props.Length; i++)
        {
            int kd = StormAliveTuning.Kind(alive.props[i].kind);
            if (kd < 0) continue;
            float r = StoryPropSize(kd) * .5f * StormPropsTuning.KeepK[kd] / AliveTexelUnits;
            if (DiscTouches(tx, ty, hx, hy, alive.props[i].x, alive.props[i].y, r)) return true;
        }
        var gg = landmark ? Guns : null;      // a landmark never stands on the gun ground (the cannons' story ground stays theirs)
        if (gg != null)
            foreach (var d in gg.Discs) if (DiscTouches(tx, ty, hx, hy, d.x, d.y, d.r)) return true;
        if (landmark && alive.zones.Length > 0)
        {
            bool inside = false;
            foreach (var z in alive.zones)
                if (Wrapped(tx, z.x, StormBaked.TileW) + hx <= z.r && Wrapped(ty, z.y, StormBaked.TileH) + hy <= z.r) { inside = true; break; }
            if (!inside) return true;
        }
        return false;
    }

    static bool DiscTouches(float tx, float ty, float hx, float hy, float cx, float cy, float r)
    {
        float dx = Mathf.Max(0f, Wrapped(tx, cx, StormBaked.TileW) - hx), dy = Mathf.Max(0f, Wrapped(ty, cy, StormBaked.TileH) - hy);
        return dx * dx + dy * dy < r * r;
    }

    // A screen box touches none of the story's creature haunts (ClearOfPinned / StretchClear: fork bolts, debris and the aloft slide pass round
    // a ray or jelly school as round a prop; a bolt through a plume or a rain shaft is only weather).
    public bool ClearOfAlive(float x, float y, float hx, float hy)
    {
        if (alive.circles.Length == 0 || planner == null || !planner.Ready) return true;
        float tx, ty, kx, ky;
        ToTexels(x, planner.GroundY(y), hx, hy, out tx, out ty, out kx, out ky);
        foreach (var c in alive.circles) if (DiscTouches(tx, ty, kx, ky, c.x, c.y, c.r + c.w * .5f)) return false;
        return true;
    }

    float StoryPropSize(int kd) { return Mathf.Min(StormPropsTuning.GroundSize(kd), StormPropsTuning.MaxSize); }

    // ---- the story's props: each where its story puts it, one copy a pass ----
    void StepStoryProps()
    {
        if (alive.props.Length == 0 || props == null) return;
        double lo = planner.Travel + HalfH + StormTuning.SpawnAbove, hi = lo + StormTuning.SpawnBand + StormPropsTuning.SpawnAhead;
        for (int i = 0; i < alive.props.Length; i++)
        {
            var d = alive.props[i];
            int kd = StormAliveTuning.Kind(d.kind);
            if (kd < 0 || !HasGroundArt(kd)) continue;
            float x; double gy;
            AliveGround(d.x, d.y, (lo + hi) * .5, out x, out gy);
            if (gy < lo || gy > hi) continue;
            if (!double.IsNaN(storyPropAt[i]) && System.Math.Abs(storyPropAt[i] - gy) < 1.0) continue;   // this copy is up already
            if (Commit(kd, x, gy, StoryPropSize(kd), -1) != null) storyPropAt[i] = gy;
        }
    }

    // ---- the story's launch sites (alive.json "sites": each kind where its story puts it) ----
    // Put up a story site at the next copy of its spot ahead of the view. The director's own cadence (`want` -1) takes any story spot in the
    // usual spawn band and nothing else: no strip is ever dealt at random. A call for one kind (an elite's launch, `want` >= 0) takes a story
    // spot of that kind within `reach` ahead; false sends it to the regular placement (an elite cannot wait a whole loop for its strip).
    bool StorySite(int want, double reach)
    {
        double lo = planner.Travel + HalfH + StormTuning.SpawnAbove, hi = lo + reach;
        int best = -1; float bx = 0f; double bgy = double.MaxValue;
        for (int i = 0; i < alive.sites.Length; i++)
        {
            int kind = System.Array.IndexOf(StormTuning.SiteNames, alive.sites[i].kind);
            if (kind < 0 || siteClosed[kind] == null || siteOpen[kind] == null) continue;
            if (want >= 0 && kind != want) continue;
            float x; double gy;
            AliveGround(alive.sites[i].x, alive.sites[i].y, lo + planner.Tile.TileHeight * .5, out x, out gy);
            if (gy < lo || gy > hi) continue;
            if (gy < bgy) { best = i; bx = x; bgy = gy; }
        }
        return best >= 0 && PutStorySite(best, bx, bgy);
    }

    // The director's own cadence for a story layout: each launch strip goes up as its spot enters the spawn band, once per pass of the loop
    // (one dock on the ground at a time, as ever). The ground cadence alone rarely met a strip's narrow band (Storm v2: one kind in 240 s).
    void StepStorySites()
    {
        if (sites == null || DockGrade.AnyOnGround(sites, HalfH)) return;
        double lo = planner.Travel + HalfH + StormTuning.SpawnAbove, hi = lo + StormTuning.SpawnBand;
        for (int i = 0; i < alive.sites.Length; i++)
        {
            float x; double gy;
            AliveGround(alive.sites[i].x, alive.sites[i].y, (lo + hi) * .5, out x, out gy);
            if (gy < lo || gy > hi) continue;
            if (!double.IsNaN(storySiteAt[i]) && System.Math.Abs(storySiteAt[i] - gy) < 1.0) continue;   // this copy is up (or refused) already
            storySiteAt[i] = gy;
            if (PutStorySite(i, x, gy)) return;
        }
    }

    bool PutStorySite(int i, float bx, double bgy)
    {
        int k = System.Array.IndexOf(StormTuning.SiteNames, alive.sites[i].kind);
        if (k < 0 || siteClosed[k] == null || siteOpen[k] == null) return false;
        storySiteAt[i] = bgy;
        float size = .5f * (StormTuning.SiteMin + StormTuning.SiteMax) * StormTuning.SiteWidthK[k];
        var rule = StormTuning.Rule(StormTuning.SiteClosed[k]);
        float rx = GroundPlanner.HalfX(rule, size), ry = GroundPlanner.HalfY(rule, size);
        if (!planner.Free(bx, bgy, rx, ry) && !StorySiteGround(bx, bgy, rx, ry)) return false;
        var p = Put(sites, siteLaunch[k] != null ? dockArt : siteArt, StormTuning.SiteClosed[k], size, bx, bgy, false);
        if (p == null) return false;
        p.dockTint = dockTints[k];
        Tinted(p, 1f);
        p.kind = k;
        p.tier = 0;
        p.life = 0f;
        int si = sites.items.IndexOf(p);
        if (si >= 0 && lamps[si] != null) { lamps[si].sprite = lampsOff; lamps[si].enabled = lampsOff != null && siteLaunch[k] == null; }
        SitesSpawned++;
        return true;
    }

    // A story site's own spot counts as free of the land-zone rule (it is not a landmark) but never of a painted site, a story keep-out or a
    // remembered footprint.
    bool StorySiteGround(float x, double gy, float rx, float ry)
    {
        var keep = planner.KeepOut;
        if (siteKeep == null) siteKeep = (a, b, c, d) => InKeepout(a, b, c, d) || InAliveKeepout(a, b, c, d, false);   // (made once: no allocation a spawn)
        planner.KeepOut = siteKeep;
        bool free = planner.Free(x, gy, rx, ry);
        planner.KeepOut = keep;
        return free;
    }
    System.Func<float, double, float, float, bool> siteKeep;

    // ---- the weather lights the nests ----
    // A pulse that starts now: the nest in view nearest the screen's upper middle takes it (its envelope, its peak); returns its position
    // (false: no nest in view, the glow goes where the weather puts it).
    bool NestPulse(float peak, out float gx, out float gy)
    {
        gx = gy = 0f;
        if (alive.nests.Length == 0 || planner == null || !planner.Ready) return false;
        int best = -1; float bd = float.MaxValue, bx = 0f, by = 0f;
        float tw = planner.Tile.TileWidth;
        for (int i = 0; i < alive.nests.Length; i++)
        {
            float x; double g;
            AliveGround(alive.nests[i].x, alive.nests[i].y, planner.Travel, out x, out g);
            float y = planner.Y(g);
            for (int c = -1; c <= 1; c++)
            {
                float cx = x + c * tw;
                if (Mathf.Abs(cx) > HalfW * .9f || y < -HalfH * .2f || y > HalfH * .9f) continue;
                float d = Mathf.Abs(cx) + Mathf.Abs(y - HalfH * .35f);
                if (d < bd) { bd = d; best = i; bx = cx; by = y; }
            }
        }
        if (best < 0) return false;
        nestAge[best] = 0f; nestPeak[best] = peak;
        NestsLit++;
        // (a nest still glowing from the last pulse restarts its envelope now: its pieces follow at once, never shown dark for a frame)
        float a = NestLight(best);
        for (int c = 0; c < StormAliveTuning.Copies; c++)
        {
            int j = best * StormAliveTuning.Copies + c;
            var p = j < nestPieces.Length ? nestPieces[j] : null;
            if (p == null || !p.active) continue;
            if (a <= .002f) p.Show(false); else p.sr.color = new Color(1f, 1f, 1f, a * set.Alpha);
        }
        gx = bx; gy = by;
        return true;
    }

    void StepAlive(float dt)
    {
        if (planner == null || !planner.Ready) return;
        if (alive.props.Length > 0) StepStoryProps();
        if (alive.sites.Length > 0) StepStorySites();
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        double travel = planner.Travel;
        float u = OverlayUnitsPerPx, k = u * BackdropAtlas.PixelsPerUnit;
        for (int i = 0; i < alive.spots.Length; i++)
        {
            var s = alive.spots[i];
            var fr = spotFrames[i];
            if (fr[0] == null) continue;
            float x0 = (s.x / StormBaked.TileW - .5f) * tw;
            double g0 = (1.0 - s.y / StormBaked.TileH) * th - HalfH;
            PlaceOverlayCopies(spotPieces, i, tw, th, travel, x0, g0, Mathf.Max(s.w, s.h) * u, s.w * u, k, fr, SpotFrame(i));
        }
        for (int i = 0; i < alive.nests.Length; i++)
        {
            var n = alive.nests[i];
            if (nestAge[i] < 50f) nestAge[i] += dt;
            float a = NestLight(i);
            var fr = nestFrames[i];
            if (fr[0] == null) continue;
            float x0 = (n.x / StormBaked.TileW - .5f) * tw;
            double g0 = (1.0 - n.y / StormBaked.TileH) * th - HalfH;
            if (a <= .002f)
            {
                for (int c = 0; c < StormAliveTuning.Copies; c++) { var p = nestPieces[i * StormAliveTuning.Copies + c]; if (p != null && p.active) p.Show(false); }
                continue;
            }
            PlaceOverlayCopies(nestPieces, i, tw, th, travel, x0, g0, Mathf.Max(n.w, n.h) * u, n.w * u, k, fr, 0);
            for (int c = 0; c < StormAliveTuning.Copies; c++)
            {
                var p = nestPieces[i * StormAliveTuning.Copies + c];
                if (p != null && p.active) p.sr.color = new Color(1f, 1f, 1f, a * set.Alpha);
            }
        }
        int b = 0;
        float tu = AliveTexelUnits;
        for (int c = 0; c < alive.circles.Length; c++)
        {
            var d = alive.circles[c];
            var fr = creatureFrames[c];
            if (fr.Length == 0) continue;
            float cx; double cgy;
            AliveGround(d.x, d.y, travel, out cx, out cgy);
            float cy = planner.Y(cgy);
            for (int j = 0; j < d.n && b < creaturePieces.Length; j++, b++)
            {
                var p = creaturePieces[b];
                if (p == null) continue;
                float a = 2f * Mathf.PI * (clock / Mathf.Max(1f, d.period) + j / (float)d.n);
                float x = cx + Mathf.Cos(a) * d.r * tu, y = cy + Mathf.Sin(a) * d.r * tu * .8f;
                float w = d.w * tu;
                if (x > HalfW + w) x -= tw; else if (x < -HalfW - w) x += tw;
                if (Mathf.Abs(y) > HalfH + w || Mathf.Abs(x) > HalfW + w) { if (p.active) p.Show(false); continue; }
                if (!p.active) p.Show(true);
                SetSprite(p, fr[(int)(clock * StormAliveTuning.CreatureFps + j * 3) % fr.Length], w);
                p.x = x; p.y = y;
                Place(p);
                // heading: the circle's tangent (counter-clockwise); the strips face up
                p.body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(Mathf.Cos(a) * .8f, -Mathf.Sin(a)) * Mathf.Rad2Deg - 90f);
                Color t = StormAliveTuning.CreatureTint; t.a *= set.Alpha;
                p.sr.color = t;
            }
        }
    }
}
