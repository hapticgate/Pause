using UnityEngine;

// Space's story sites (user-approved 2026-11-28, pl/stories/space_v1..v4.md; mock space_props_v<n> r1): one hand-placed site per
// sky, laid out on that sky's own nebula so the story stays lined up with it --
//
//   sky_01  The Salvage Line           a broken freighter on the river's dark left bank, a salvage tug tethered to its bow, the
//                                      tug's tow line of recovered containers ending at a collection buoy, amber warning buoys
//   sky_02  The Nebula Harvest         a gas rig on its captured asteroid with its scoop boom in the magenta wall, ore barges
//                                      tethered under it, a relay mast on a split-off fragment
//   sky_03  The Picket at the Rift     a navy picket with its docked frigate inside the rift's bend, four sensor buoys along the
//                                      rift's edge, a crashed fighter nose-deep in a rock on the far bank
//   sky_04  The Maelstrom Observatory  an observatory asteroid on the whirlpool's outer rim, the habitat pod truss tethered behind
//                                      it, a relay mast further down the rim
//
// FLOATING. Space has no ground: a site is a group that rides the sky tile itself (its depth: the sky's slow scroll), pinned to
// its spot of the nebula, so it enters when that part of the sky scrolls in and leaves with it (every copy of the wrapping
// tile carries it). It is alive but calm: the whole group bobs a couple of sky pixels on slow sines; a part on a tether (the tug,
// the container chain, the collection buoy, the barges, the mast rock, the habitat truss) swings a degree or two about the
// tether's end on its parent, so the line stays taut and the chain moves as one; the moored buoys rock and bob on their own;
// the big hulls turn a fraction of a degree. Lamps fade in and out (beacons blink slowly, work lights breathe); nothing glows
// beyond the lamps. All of it runs on the director's scaled clock, so a paused game is a still frame.
//
// KEEP-OUT. Every part holds a disc (KeepOutShare x half its drawn size, centred on it) that no drifting body enters while the
// site is in view: the director's Fits (planets and their companions, stations, planetoids, the launch docks), the debris, and
// the drifting asteroids (spawn path + steering) all ask StoryFit / StoryClearPath. SpaceSitesTest checks it over seeded runs.
//
// LANES. Every part hugs a screen edge, outside the lane (20 - 80 % of the width) but for the tips the mock already had; the
// art is graded dark (the mock's grade), carries no pink and no outline. Drawn between the planets and the cover boulders, so
// gameplay (boulders, hazards, shots) always draws over a site and the backdrop's sky, stars, nebula and sun stay behind it.
//
// Art: Backdrop/sites.png (+ .json), baked by Art/Worlds/Space/src~/sites/build_sites_atlas.py from the approved PixelLab art;
// the part table below is the one that script prints (--table).
public partial class SpaceDirector
{
    public struct StoryPart
    {
        public int layout;          // 1..4: the sky it belongs to (sky_0<layout>)
        public string kind;
        public float x, y, w, h;    // centre and drawn size, native sky px (448 x 896, y down)
        public int parent;          // index (within the layout) of the part it hangs from, -1 free
        public float pivotX, pivotY;    // the point it swings about (the tether's end on its parent; its centre when free)
        public bool tether;         // a tether line runs from the pivot to (nearX, nearY) on this part
        public float nearX, nearY;
        public float swayDeg, swaySeconds, bob;     // swing amplitude / period; bob: a free part's own bob (sky px)
        public bool blink;          // lamps: beacons that blink (else work lights that breathe)
        public int order;           // drawn above the layout's other parts (+1)
    }

    public const string StoryAtlas = "sites";
    public const int StoryLayouts = 4;
    public const float StorySkyW = 448f, StorySkyH = 896f;
    public const float KeepOutShare = 1.25f;        // a part's keep-out radius: this x half its drawn size (the mock's discs)
    public const float StoryClearance = .1f;        // extra gap (world u) a body keeps from a keep-out disc
    public const float StoryBobX = 1.2f, StoryBobY = 1.6f, StoryBobXSeconds = 23f, StoryBobYSeconds = 17f;   // the group's bob, sky px
    public const float LampOff = .30f;              // the baked OFF brightness of a lamp (build_sites_atlas.py)
    public const float BlinkSecondsMin = 2.8f, BlinkSecondsMax = 4.0f, GlowSeconds = 4.6f, GlowLow = .72f;
    public const int StoryCopies = 3;               // tile copies a part can be drawn in at once (pool slots per part)
    // Sorting: above every planet (a near planet sinks SpaceDirector.NearPlanetSink under planet_near, so planets and their
    // moons pass BEHIND a site and need no keep-out), under the cover boulders (BoulderOrder) and every structure layer
    // (deep..near), so gameplay always draws over a site.
    public const int StoryTetherUnderOffset = -2, StoryPartOffset = -1, StoryTetherOverOffset = 1, StoryLampOffset = 2;   // from Order("planet_near") + 1

    public static readonly StoryPart[] StoryParts =
    {
        new StoryPart { layout = 1, kind = "freighter", x = 25f, y = 455f, w = 150f, h = 137f, parent = -1, pivotX = 25f, pivotY = 455f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 0.25f, swaySeconds = 27f, bob = 0f, blink = false, order = 0 },
        new StoryPart { layout = 1, kind = "tug", x = 70f, y = 575f, w = 38f, h = 41f, parent = 0, pivotX = 66f, pivotY = 532f, tether = true, nearX = 70f, nearY = 560f, swayDeg = 1.2f, swaySeconds = 12f, bob = 0f, blink = false, order = 0 },
        new StoryPart { layout = 1, kind = "containers", x = 42f, y = 650f, w = 78f, h = 66f, parent = 1, pivotX = 64f, pivotY = 590f, tether = true, nearX = 78f, nearY = 628f, swayDeg = 0.9f, swaySeconds = 14f, bob = 0f, blink = false, order = 0 },
        new StoryPart { layout = 1, kind = "buoy", x = 18f, y = 712f, w = 22f, h = 28f, parent = 2, pivotX = 6f, pivotY = 680f, tether = true, nearX = 16f, nearY = 702f, swayDeg = 1.6f, swaySeconds = 9f, bob = 0f, blink = true, order = 0 },
        new StoryPart { layout = 1, kind = "buoy", x = 82f, y = 330f, w = 15f, h = 22f, parent = -1, pivotX = 82f, pivotY = 330f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 2.4f, swaySeconds = 6.8f, bob = 0.7f, blink = true, order = 0 },
        new StoryPart { layout = 1, kind = "buoy", x = 84f, y = 770f, w = 15f, h = 22f, parent = -1, pivotX = 84f, pivotY = 770f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 2.2f, swaySeconds = 7.9f, bob = 0.7f, blink = true, order = 0 },
        new StoryPart { layout = 1, kind = "buoy", x = 80f, y = 860f, w = 15f, h = 23f, parent = -1, pivotX = 80f, pivotY = 860f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 2.5f, swaySeconds = 8.6f, bob = 0.7f, blink = true, order = 0 },
        new StoryPart { layout = 2, kind = "gasrig", x = 32f, y = 440f, w = 150f, h = 138f, parent = -1, pivotX = 32f, pivotY = 440f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 0.25f, swaySeconds = 25f, bob = 0f, blink = false, order = 0 },
        new StoryPart { layout = 2, kind = "barges", x = 42f, y = 575f, w = 72f, h = 58f, parent = 0, pivotX = 40f, pivotY = 500f, tether = true, nearX = 44f, nearY = 548f, swayDeg = 1f, swaySeconds = 15f, bob = 0f, blink = false, order = 0 },
        new StoryPart { layout = 2, kind = "mast", x = 44f, y = 712f, w = 40f, h = 84f, parent = 0, pivotX = 30f, pivotY = 505f, tether = true, nearX = 40f, nearY = 690f, swayDeg = 0.8f, swaySeconds = 19f, bob = 0f, blink = true, order = 0 },
        new StoryPart { layout = 3, kind = "picket", x = 432f, y = 210f, w = 140f, h = 120f, parent = -1, pivotX = 432f, pivotY = 210f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 0.25f, swaySeconds = 29f, bob = 0f, blink = true, order = 0 },
        new StoryPart { layout = 3, kind = "buoy", x = 40f, y = 150f, w = 15f, h = 23f, parent = -1, pivotX = 40f, pivotY = 150f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 2.4f, swaySeconds = 7.1f, bob = 0.7f, blink = true, order = 0 },
        new StoryPart { layout = 3, kind = "buoy", x = 72f, y = 232f, w = 15f, h = 23f, parent = -1, pivotX = 72f, pivotY = 232f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 2.2f, swaySeconds = 8.3f, bob = 0.7f, blink = true, order = 0 },
        new StoryPart { layout = 3, kind = "buoy", x = 396f, y = 360f, w = 15f, h = 23f, parent = -1, pivotX = 396f, pivotY = 360f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 2.5f, swaySeconds = 6.6f, bob = 0.7f, blink = true, order = 0 },
        new StoryPart { layout = 3, kind = "buoy", x = 402f, y = 470f, w = 15f, h = 23f, parent = -1, pivotX = 402f, pivotY = 470f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 2.3f, swaySeconds = 7.7f, bob = 0.7f, blink = true, order = 0 },
        new StoryPart { layout = 3, kind = "crashfighter", x = 34f, y = 470f, w = 74f, h = 75f, parent = -1, pivotX = 34f, pivotY = 470f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 1.2f, swaySeconds = 26f, bob = 0f, blink = true, order = 0 },
        new StoryPart { layout = 4, kind = "observatory", x = 28f, y = 345f, w = 118f, h = 147f, parent = -1, pivotX = 28f, pivotY = 345f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 0.25f, swaySeconds = 28f, bob = 0f, blink = false, order = 1 },
        new StoryPart { layout = 4, kind = "habitat", x = 26f, y = 225f, w = 66f, h = 100f, parent = 0, pivotX = 30f, pivotY = 300f, tether = true, nearX = 40f, nearY = 270f, swayDeg = 1.1f, swaySeconds = 17f, bob = 0f, blink = false, order = 0 },
        new StoryPart { layout = 4, kind = "mast", x = 42f, y = 720f, w = 38f, h = 70f, parent = -1, pivotX = 42f, pivotY = 720f, tether = false, nearX = 0f, nearY = 0f, swayDeg = 1f, swaySeconds = 21f, bob = 0f, blink = true, order = 0 },
    };

    public static int StoryPartCount(int layout)
    {
        int n = 0;
        foreach (var p in StoryParts) if (p.layout == layout) n++;
        return n;
    }

    BackdropAtlas storyAtlas;
    BackdropPool storyPieces, storyLamps, storyTethers;
    BackdropTile storySky;
    int storyLayout;                    // the sky this run flies (0: none)
    int storyFirst, storyCount;         // its parts: StoryParts[storyFirst .. storyFirst + storyCount)
    Sprite[] storyArt, storyLampArt;    // per part of the layout
    Sprite storyTetherArt;
    // per part (this frame): its pivot in world units relative to its copy's sky origin, and its accumulated sway (degrees)
    Vector2[] storyPivot;
    float[] storyAngle;
    float storyLastV = 10f;

    public int StoryLayout { get { return storyLayout; } }
    public BackdropPool StoryPieces { get { return storyPieces; } }
    public BackdropPool StoryLamps { get { return storyLamps; } }
    public BackdropPool StoryTethers { get { return storyTethers; } }
    public Sprite StoryArt(int part) { return storyArt != null && part >= 0 && part < storyArt.Length ? storyArt[part] : null; }
    public Sprite StoryLampArt(int part) { return storyLampArt != null && part >= 0 && part < storyLampArt.Length ? storyLampArt[part] : null; }

    // Tests and previews: the variant whose sky must be flying. Normally SpaceSkySelection's pick (the sky tile's own texture).
    static int SkyLayoutOf(BackdropTile sky)
    {
        string n = sky != null ? sky.SpriteName : null;
        if (string.IsNullOrEmpty(n) || n.Length != 6 || !n.StartsWith("sky_0", System.StringComparison.Ordinal)) return 0;
        int v = n[5] - '0';
        return v >= 1 && v <= StoryLayouts ? v : 0;
    }

    void BuildStory()
    {
        foreach (var t in set.Tiles) if (t.layer.name == "sky") storySky = t;
        storyLayout = SkyLayoutOf(storySky);
        if (storyLayout == 0) return;
        storyAtlas = set.Atlas(StoryAtlas);
        if (storyAtlas.Count == 0) { storyLayout = 0; return; }
        storyFirst = -1;
        storyCount = 0;
        for (int i = 0; i < StoryParts.Length; i++)
            if (StoryParts[i].layout == storyLayout) { if (storyFirst < 0) storyFirst = i; storyCount++; }
        storyArt = new Sprite[storyCount];
        storyLampArt = new Sprite[storyCount];
        for (int j = 0; j < storyCount; j++)
        {
            string name = "s" + storyLayout + "_" + j;
            storyArt[j] = storyAtlas.Get(name);
            storyLampArt[j] = storyAtlas.Get(name + "_lamp");
            if (storyArt[j] == null) { storyLayout = 0; return; }
        }
        storyTetherArt = storyAtlas.Get("tether");
        storyPivot = new Vector2[storyCount];
        storyAngle = new float[storyCount];
        int baseOrder = set.Spec.Order("planet_near") + 1;
        storyPieces = Pool("planet_near", storyCount * StoryCopies, false, 1 + StoryPartOffset);
        storyLamps = Pool("planet_near", storyCount * StoryCopies, false, 1 + StoryLampOffset);
        storyTethers = Pool("planet_near", storyCount * StoryCopies, false, 1 + StoryTetherOverOffset);
        for (int j = 0; j < storyCount; j++)
            for (int c = 0; c < StoryCopies; c++)
            {
                var p = storyPieces.items[j * StoryCopies + c];
                SetSprite(p, storyArt[j], StoryParts[storyFirst + j].w * StoryPxToWorld);
                p.sr.sortingOrder = baseOrder + StoryPartOffset + StoryParts[storyFirst + j].order;
                var l = storyLamps.items[j * StoryCopies + c];
                SetSprite(l, storyLampArt[j], StoryParts[storyFirst + j].w * StoryPxToWorld);
                var t = storyTethers.items[j * StoryCopies + c];
                t.sr.sprite = storyTetherArt;
                t.sr.sortingOrder = baseOrder + (StoryUnder(storyLayout) ? StoryTetherUnderOffset : StoryTetherOverOffset);
            }
    }

    // v2 / v4 draw their tethers under the parts (the mock's tethers_under), v1 / v3 over them.
    public static bool StoryUnder(int layout) { return layout == 2 || layout == 4; }

    // World units per sky px: the sky tile spans its width in 448 px (and is drawn square-pixelled).
    float StoryPxToWorld { get { return storySky != null ? storySky.TileWidth / StorySkyW : 7.5f / StorySkyW; } }

    // The sky's shown share of its art per copy (BackdropSkyWrap: 1 - wrapBlend; the art is 1 : 2).
    float StoryShown { get { return storySky != null && storySky.TileWidth > 0f ? storySky.TileHeight / (storySky.TileWidth * 2f) : 1f; } }

    // A sky point (native px, y down) of tile copy `k`, in the set's local world units, at the sky's current scroll.
    public Vector2 StoryWorld(float sx, float sy, int k)
    {
        if (storySky == null) return Vector2.zero;
        float u = sx / StorySkyW, tv = (1f - sy / StorySkyH) / Mathf.Max(.01f, StoryShown);
        if (storySky.HalfTurn) { u = 1f - u; tv = 1f - tv; }
        double h = storySky.TileHeight;
        double gy = tv * h - HalfH + k * h;
        return new Vector2((u - .5f) * storySky.TileWidth, (float)(gy - storySky.travel));
    }

    // The tile copy index whose copy of sky row `sy` is nearest screen y `y`.
    int StoryCopyNear(float sy, float y)
    {
        if (storySky == null || storySky.TileHeight <= 0f) return 0;
        Vector2 w0 = StoryWorld(StorySkyW * .5f, sy, 0);
        return Mathf.RoundToInt((y - w0.y) / storySky.TileHeight);
    }

    public static float StoryRadiusPx(StoryPart p) { return KeepOutShare * Mathf.Max(p.w, p.h) * .5f; }

    // ---- keep-out ---------------------------------------------------------------------------------------------------

    // Would a body entering at (x, y), half-extent `reach`, scrolling at `rate` (a catalog layer's rate; faster than the sky)
    // and drifting sideways by up to `slack` over its crossing, keep clear of every keep-out disc for as long as it is in view?
    // Relative to the sky it slides straight down from its entry to its exit, a distance that does not depend on the speed.
    // (the landmark in view, SpaceLandmarks, holds its discs too: every Story* check answers for both)
    public bool StoryFit(float x, float y, float reach, float rate, float slack = 0f)
    {
        return LandmarkFit(x, y, reach, rate, slack) && StoryFitSites(x, y, reach, rate, slack);
    }

    // ... the story site's discs alone.
    bool StoryFitSites(float x, float y, float reach, float rate, float slack = 0f)
    {
        if (storyLayout == 0 || storySky == null || storySky.TileHeight <= 0f) return true;
        float skyRate = storySky.layer.rate;
        float exitY = -HalfH - reach * 2f - 1f;
        float d = Mathf.Max(0f, y - exitY);
        float rel = rate > skyRate ? d * (1f - skyRate / rate) : 0f;     // how far it slides down the sky before it leaves
        float k = StoryPxToWorld;
        for (int j = 0; j < storyCount; j++)
        {
            var p = StoryParts[storyFirst + j];
            float r = StoryRadiusPx(p) * k + reach + StoryClearance;
            int c0 = StoryCopyNear(p.y, y);
            for (int c = c0 - 2; c <= c0 + 2; c++)
            {
                Vector2 w = StoryWorld(p.x, p.y, c);
                if (Mathf.Abs(x - w.x) >= r + slack) continue;
                // in the sky's frame the body covers y .. y - rel; the disc sits at w.y
                if (w.y < y + r && w.y > y - rel - r) return false;
            }
        }
        return true;
    }

    // Is a body of half-extent `reach` at (x, y) clear of every keep-out disc in view right now?
    public bool StoryClearAt(float x, float y, float reach)
    {
        return LandmarkClearAt(x, y, reach) && StoryClearAtSites(x, y, reach);
    }

    bool StoryClearAtSites(float x, float y, float reach)
    {
        if (storyLayout == 0 || storySky == null || storySky.TileHeight <= 0f) return true;
        float k = StoryPxToWorld;
        for (int j = 0; j < storyCount; j++)
        {
            var p = StoryParts[storyFirst + j];
            float r = StoryRadiusPx(p) * k + reach + StoryClearance;
            int c0 = StoryCopyNear(p.y, y);
            for (int c = c0 - 1; c <= c0 + 1; c++)
            {
                Vector2 w = StoryWorld(p.x, p.y, c);
                float dx = x - w.x, dy = y - w.y;
                if (dx * dx + dy * dy < r * r) return false;
            }
        }
        return true;
    }

    // A drifting asteroid (no scroll of its own: it crosses the view sideways at `vx` along screen row y): does its whole crossing
    // stay clear of the discs, with the sky scrolling at anything from StorySkySlow to StorySkyFast x its speed now?
    public const float StorySkySlow = .5f, StorySkyFast = 1.8f;
    public bool StoryClearPath(float x, float y, float reach, float vx)
    {
        if (!LandmarkClearPath(x, y, reach, vx)) return false;
        if (storyLayout == 0 || storySky == null || storySky.TileHeight <= 0f) return true;
        float s = storySky.layer.rate * Mathf.Max(1f, storyLastV);
        float sLo = s * StorySkySlow, sHi = s * StorySkyFast + .01f;
        float speed = Mathf.Max(.02f, Mathf.Abs(vx));
        float k = StoryPxToWorld;
        for (int j = 0; j < storyCount; j++)
        {
            var p = StoryParts[storyFirst + j];
            float r = StoryRadiusPx(p) * k + reach + StoryClearance;
            int c0 = StoryCopyNear(p.y, y);
            for (int c = c0 - 2; c <= c0 + 2; c++)
            {
                Vector2 w = StoryWorld(p.x, p.y, c);
                // the span of time the rock is level with the disc
                float t1 = ((w.x - r) - x) / (vx >= 0f ? speed : -speed), t2 = ((w.x + r) - x) / (vx >= 0f ? speed : -speed);
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                if (t2 < 0f) continue;
                t1 = Mathf.Max(0f, t1);
                // the disc's centre over that span: from w.y - sHi t2 (lowest) to w.y - sLo t1 (highest)
                if (y > w.y - sHi * t2 - r && y < w.y - sLo * t1 + r) return false;
            }
        }
        return true;
    }

    // Steering backup for a drifting asteroid in flight: a vertical push off any disc it is about to touch.
    internal void StoryPush(float x, float y, float reach, ref float ay)
    {
        LandmarkPush(x, y, reach, ref ay);
        if (storyLayout == 0 || storySky == null || storySky.TileHeight <= 0f) return;
        float k = StoryPxToWorld;
        for (int j = 0; j < storyCount; j++)
        {
            var p = StoryParts[storyFirst + j];
            float r = StoryRadiusPx(p) * k + reach + StoryClearance;
            int c0 = StoryCopyNear(p.y, y);
            for (int c = c0 - 1; c <= c0 + 1; c++)
            {
                Vector2 w = StoryWorld(p.x, p.y, c);
                float dx = x - w.x, dy = y - w.y, zone = r + .6f;
                if (dx * dx + dy * dy >= zone * zone) continue;
                ay += (dy >= 0f ? 1f : -1f) * (zone - Mathf.Sqrt(dx * dx + dy * dy)) / .6f;
            }
        }
    }

    // The hard backstop for a drifting asteroid (after its spawn check and the steering push): a rock whose centre line
    // has come inside a disc (+ its reach and bob) is slid vertically to the disc's edge on the side it is on, so the disc
    // (scrolling slowly with the sky) shoulders it along instead of the rock ever crossing a part. Allocation-free.
    internal void StoryResolve(float x, ref float y, float reach)
    {
        // Every disc's chord on the rock's vertical line (landmark and site together, so leaving one never drops it into the
        // other when they sit close), then the nearer way out of the run of chords it is in.
        int n = LandmarkChords(x, reach, resolveLo, resolveHi, 0);
        if (storyLayout != 0 && storySky != null && storySky.TileHeight > 0f)
        {
            float k = StoryPxToWorld;
            for (int j = 0; j < storyCount && n < resolveLo.Length; j++)
            {
                var p = StoryParts[storyFirst + j];
                float r = StoryRadiusPx(p) * k + reach + .02f;
                int c0 = StoryCopyNear(p.y, y);
                for (int c = c0 - 1; c <= c0 + 1 && n < resolveLo.Length; c++)
                {
                    Vector2 w = StoryWorld(p.x, p.y, c);
                    float dx = x - w.x;
                    if (dx * dx >= r * r) continue;
                    float h = Mathf.Sqrt(r * r - dx * dx);
                    resolveLo[n] = w.y - h; resolveHi[n] = w.y + h; n++;
                }
            }
        }
        if (n == 0) return;
        float up = y, down = y;
        for (int pass = 0; pass <= n; pass++)
        {
            bool moved = false;
            for (int i = 0; i < n; i++) if (up > resolveLo[i] && up < resolveHi[i]) { up = resolveHi[i]; moved = true; }
            if (!moved) break;
        }
        for (int pass = 0; pass <= n; pass++)
        {
            bool moved = false;
            for (int i = 0; i < n; i++) if (down > resolveLo[i] && down < resolveHi[i]) { down = resolveLo[i]; moved = true; }
            if (!moved) break;
        }
        y = up - y <= y - down ? up : down;
    }

    static readonly float[] resolveLo = new float[48], resolveHi = new float[48];

    // The keep-out discs of the parts drawn this frame (x, y, radius; world units): tests and previews. Fills `into`, returns the count.
    public int StoryDiscs(Vector3[] into)
    {
        int n = 0;
        if (storyLayout == 0 || storyPieces == null) return 0;
        float k = StoryPxToWorld;
        for (int j = 0; j < storyCount; j++)
        {
            var p = StoryParts[storyFirst + j];
            for (int c = 0; c < StoryCopies; c++)
            {
                var piece = storyPieces.items[j * StoryCopies + c];
                if (!piece.active || n >= into.Length) continue;
                into[n++] = new Vector3(piece.x, piece.y, StoryRadiusPx(p) * k);
            }
        }
        return n;
    }

    // The props a drifting asteroid can strike (SpaceAsteroidDrift's prop impacts): every story part drawn this frame and the
    // landmark's parts, as (x, y, art radius; world u) -- the art's own edge (PropHitShare of the keep-out disc), so a rock
    // touches the wreck, rig or buoy itself, not the air round it. The sun is not a prop. Allocation-free; returns the count.
    internal int PropDiscs(Vector3[] into)
    {
        int n = 0;
        if (storyLayout != 0 && storyPieces != null)
        {
            float k = StoryPxToWorld;
            for (int j = 0; j < storyCount; j++)
            {
                var p = StoryParts[storyFirst + j];
                float r = StoryRadiusPx(p) / KeepOutShare * PropHitShare * k;
                for (int c = 0; c < StoryCopies; c++)
                {
                    var piece = storyPieces.items[j * StoryCopies + c];
                    if (!piece.active || n >= into.Length) continue;
                    into[n++] = new Vector3(piece.x, piece.y, r);
                }
            }
        }
        return LandmarkPropDiscs(into, n);
    }

    // ---- motion ---------------------------------------------------------------------------------------------------------

    static float Wave(float t, float seconds, float phase) { return Mathf.Sin(t * (2f * Mathf.PI / seconds) + phase); }

    // How far a drifting body (planet with its companions, station, planetoid) reaches from its centre: tests.
    public float BodyReach(BackdropPiece p) { return Reach(p); }

    // (public: SpaceSitesTest measures it alone for allocations)
    public void StepStory(float dt, float v)
    {
        storyLastV = v;
        if (storyLayout == 0 || storySky == null || storySky.TileHeight <= 0f) return;
        float t = clock, k = StoryPxToWorld;
        bool turn = storySky.HalfTurn;
        float flip = turn ? -1f : 1f;
        // the group's bob, world units (sky px y down -> world y up; a half-turned sky turns it too)
        Vector2 bob = new Vector2(StoryBobX * Wave(t, StoryBobXSeconds, .7f * storyLayout), -StoryBobY * Wave(t, StoryBobYSeconds, 1.9f * storyLayout)) * (k * flip);
        // each part's pivot and angle, parents first (a part's parent always comes earlier in the table: its pivot is a point on it)
        for (int j = 0; j < storyCount; j++)
        {
            var p = StoryParts[storyFirst + j];
            float sway = p.swayDeg * Wave(t, p.swaySeconds, 1.7f * j + storyLayout);
            Vector2 pivot = StoryWorld(p.pivotX, p.pivotY, 0);
            if (p.parent >= 0)
            {
                var q = StoryParts[storyFirst + p.parent];
                Vector2 qp = StoryWorld(q.pivotX, q.pivotY, 0);
                pivot = storyPivot[p.parent] + Rotate(pivot - qp, storyAngle[p.parent]);
                storyAngle[j] = storyAngle[p.parent] + sway;
            }
            else
            {
                pivot += bob;
                if (p.bob > 0f) pivot.y += -p.bob * k * flip * Wave(t, p.swaySeconds * .8f, 2.3f * j);
                storyAngle[j] = sway;
            }
            storyPivot[j] = pivot;
        }
        // copy 0's sky origin is folded into StoryWorld(.., 0); copy c sits c tile heights above it
        float h = storySky.TileHeight;
        for (int j = 0; j < storyCount; j++)
        {
            var p = StoryParts[storyFirst + j];
            float reach = Mathf.Max(p.w, p.h) * k * .75f + .2f;
            Vector2 centre0 = StoryWorld(p.x, p.y, 0);
            int c0 = Mathf.CeilToInt((-HalfH - reach - centre0.y) / h);
            for (int c = 0; c < StoryCopies; c++)
            {
                var piece = storyPieces.items[j * StoryCopies + c];
                var lamp = storyLamps.items[j * StoryCopies + c];
                var line = storyTethers.items[j * StoryCopies + c];
                int copy = c0 + c;
                float cy = centre0.y + copy * h;
                bool show = cy - reach < HalfH && cy + reach > -HalfH;
                if (!show)
                {
                    if (piece.active) { piece.Show(false); lamp.Show(false); line.Show(false); }
                    continue;
                }
                if (!piece.active) { piece.Show(true); lamp.Show(storyLampArt[j] != null); line.Show(p.tether && storyTetherArt != null); }
                Vector2 at = storyPivot[j] + new Vector2(0f, copy * h);
                Quaternion rot = Quaternion.Euler(0f, 0f, -storyAngle[j] + (turn ? 180f : 0f));   // (a half-turn commutes with the sway)
                piece.x = centre0.x; piece.y = cy;          // (the disc's centre: tests / StoryDiscs)
                piece.root.localPosition = new Vector3(at.x, at.y, 0f);
                piece.root.localRotation = rot;
                piece.color = Color.white;
                Paint(piece, 1f);
                if (lamp.active)
                {
                    lamp.root.localPosition = piece.root.localPosition;
                    lamp.root.localRotation = rot;
                    lamp.color = Color.white;
                    Paint(lamp, StoryLampLevel(p, j, t));
                }
                if (line.active)
                {
                    // from the pivot (on the parent) to the near end on this part, which turns with the part
                    Vector2 near = at + Rotate(StoryWorld(p.nearX, p.nearY, 0) - StoryWorld(p.pivotX, p.pivotY, 0), storyAngle[j]);
                    Vector2 d = near - at;
                    float len = d.magnitude;
                    float cell = storyTetherArt.bounds.size.x;
                    line.root.localPosition = new Vector3((at.x + near.x) * .5f, (at.y + near.y) * .5f, 0f);
                    line.root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    line.root.localScale = new Vector3(len / cell, k / cell, 1f);
                    line.color = Color.white;
                    Paint(line, 1f);
                }
            }
        }
    }

    // Sway angles are measured in the sky picture (y down): a positive swing turns the picture clockwise on screen.
    static Vector2 Rotate(Vector2 v, float swayDeg)
    {
        float a = -swayDeg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    // A part's lamp overlay strength at time t: a beacon blinks slowly (soft on / off, ~45 % on), a work light breathes.
    public static float StoryLampLevel(StoryPart p, int j, float t)
    {
        if (p.blink)
        {
            float period = Mathf.Lerp(BlinkSecondsMin, BlinkSecondsMax, (j * .37f) % 1f);
            float s = Mathf.Repeat(t / period + j * .29f, 1f);
            return Mathf.SmoothStep(0f, 1f, s / .12f) * (1f - Mathf.SmoothStep(0f, 1f, (s - .45f) / .15f));
        }
        return GlowLow + (1f - GlowLow) * (.5f + .5f * Wave(t, GlowSeconds + .6f * (j % 3), 1.3f * j));
    }
}
