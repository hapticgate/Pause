using UnityEngine;

// Space's LANDMARKS: the Old Courier Lane (user-approved 2026-11-30, concept space_landmarks_concept_v1; Art/Worlds/Space/src~/landmarks/story.md).
// Before the gateways, haulers flew a courier lane from world to world. Most of the traffic is gone; what is left along it is a few
// things parked, wrecked or forgotten on each stretch, and a few stubborn people who stayed. One landmark per stretch, each hinting at
// the two worlds it lies between, each quiet but with one sign of life (a lamp, a lit window, a drone) and at most one thing drifting
// away from it:
//
//   Space level (-> Frost)   THE HALVARD ICE TENDER   an ice freighter out of Port Halvard broken in two within sight of Frost; its
//                                                     stern light still blinks; frozen cargo slips from the split hold, down and out
//   Frost -> Verdant leg     THE SEED ARK "VERITY"    a seed-bank barge parked halfway when the lane closed: grow-lights breathe under
//                                                     its dome, the keeper's window is lit, seed husks puff from a cracked vent
//   Verdant -> Ember leg     HEARTHWELL PROSPECT      the Ember company's dead mining claim (Ember v1: Cinder Lake drowned its railway):
//                                                     the caretaker's window, the claim beacon, ore dust sifting from the dead chute
//   Ember -> Tide leg        THE LONG RELAY           the relay that carried Ember's ore orders to Tide and Tide's weather back; its
//                                                     dish turned up (toward Tide), a beacon still pinging, a drone circling the dish
//   Tide -> Storm leg        THE WANDERER             a water-ice comet Tide's charts mark on every return, bent through here by the
//                                                     gas giant: its tail points away from the sun (so always off the edge), it glides
//   Storm -> Desert leg      THE DUST ROAD BUOYS      three lane buoys rising toward Desert: the nearest blinks, the middle one
//                                                     flickers, the last is dead (Storm lightning snapped its mast); the lamp man's
//                                                     skiff moored at the middle one
//   (Desert -> Space, the loop's leg: none; it flows into the Space level, which has the Ice Tender and its sky's story site.)
//
// WHERE. Always on the edge OPPOSITE the run's sun (SpaceSunPick.Side), so its lit face reads and nothing crowds the sun; the art is
// drawn for the RIGHT edge, lit from the upper left, and mirrored on the left (a mirrored landmark is lit from the upper right: the
// sun's side). Outside the lane (20 - 80 % of the width) but for the tips. A LEG landmark is laid out under the lift-off's clouds
// (just before LiftoffTimeline.BreakAt) in the upper band, at the first anchor of LegAnchors that keeps every part clear of the sky's
// story site, so it is simply there when the clouds break; it rides the sky tile's own travel (exactly with the story sites) and
// leaves with the next planetfall's clouds. The ICE TENDER enters from the top once the Space level is TenderAt flown, on the
// planet_near rate, when its entry is clear of the story site and of every drifting body (trying the other edge too); with a site
// ahead in its column it eases back to the sky's pace and rides behind it until the way is clear. Once per Space visit.
//
// ALIVE BUT CALM. The parts bob a sky px or two and turn a fraction of a degree; lamps blink (beacons), breathe (work lights),
// flicker (the failing buoy) or burn steady. Every drifting thing STARTS AT ITS SOURCE (the hold breach, the vent, the chute mouth)
// and moves ONE WAY (outward, off the edge), fading in where it is born and out before its life ends; the relay's drone circles
// its dish on a fixed ellipse inside the keep-out. All of it on the director's scaled clock: a paused game is a still frame.
//
// KEEP-OUT. Every part holds a disc (KeepOutShare x half its drawn size) that no drifting body enters: the landmark discs answer
// inside StoryFit / StoryClearAt / StoryClearPath / StoryPush / StoryResolve, so planets' companions, debris, docks and asteroids
// keep off them exactly as off the story sites. SpaceLandmarksTest checks it.
//
// Drawn exactly where the story sites are (above every planet, under the cover boulders and all gameplay); graded dark, no pink,
// lamps amber / white / pale green (red is the player's colour). Art: Backdrop/courier.png (+ .json), baked by
// Art/Worlds/Space/src~/landmarks/build_landmarks_atlas.py from the Codex sheet (pixel finish with the Frost v2 / Forge City anchors).
public partial class SpaceDirector
{
    public enum Landmark { None = -1, IceTender = 0, SeedArk = 1, Prospect = 2, Relay = 3, Comet = 4, DustRoad = 5 }
    public enum LampMode { None = 0, Blink = 1, Glow = 2, Flicker = 3, Steady = 4 }

    public struct LandmarkPart
    {
        public Landmark landmark;
        public string cell;             // atlas cell; its lamp overlay is cell + "_lamp"
        public float x, y;              // its pivot: x sky px out from the view's centre line (RIGHT edge; mirrored on the left),
                                        // y sky px above the landmark's anchor
        public float w;                 // drawn width, sky px
        public float swayDeg, swaySeconds, bob;
        public LampMode lamp;
        public float keep;              // its keep-out share (x half its drawn size); 0: KeepOutShare
    }

    public struct LandmarkMover
    {
        public Landmark landmark;
        public int part;                // the part it comes from (index within its landmark)
        public float sx, sy;            // its SOURCE: sky px from that part's pivot (right-edge art, y up)
        public float dirX, dirY;        // its one way (unit; +x outward on the right edge, +y up). Orbit: the ellipse's radii, sky px
        public float speed;             // sky px / s along it. Orbit: seconds per turn
        public float everyMin, everyMax, life;      // seconds between births; seconds it lives
        public string cell;
        public int cells;               // cell_0 .. cell_<n-1>; 0: `cell` itself
        public float w, spin;           // drawn width (sky px); tumble (deg / s)
        public bool orbit;
    }

    public const string LandmarkAtlas = "courier";
    public const int LandmarkKinds = 6;
    public const float TenderAt = .68f;                 // share of the Space level flown when the Ice Tender enters
    public const float LegRevealLead = .4f;             // laid out this long before the lift-off's cloud break (still hidden)
    // The anchor's height (share of the half-height) on the side opposite the sun, best first: the upper band the clouds open on, then
    // further down; else, when the sky's story site fills that edge, the sun's side BELOW the sun (LegSunSideAnchors).
    public static readonly float[] LegAnchors = { .42f, .60f, .24f, .06f, -.12f, -.30f, -.48f, .76f };
    public static readonly float[] LegSunSideAnchors = { -.30f, -.48f, -.12f, -.64f };
    public const float CometGlide = 1.5f;               // sky px / s the Wanderer slides down its edge band (one way)
    public const float CometLook = 14f;                 // sky px ahead the glide must find clear of the story site, or it eases to a stop
    public const float TenderLookSeconds = 2.5f, TenderEaseSeconds = .8f;   // the tender's look ahead (s of its slide) and ease to the sky's pace
    public const float CometEase = 1f;                  // sky px / s^2 the glide eases in and out by (stops well inside CometLook)
    public const float LandmarkMoverFadeIn = .6f, LandmarkMoverFadeOut = .35f;     // seconds; share of the life
    public const int LandmarkPartsMax = 4, LandmarkMoversMax = 8;
    // (sorting: the story sites' orders; movers just over their parts, lamps over both)
    public const int LandmarkMoverOffset = 0;

    // A landmark is free to go on the RIGHT edge; x is the pivot's distance from the centre line (the lane's edge is ~133 sky px out,
    // the view's ~221). Lamp points live in the art (build_landmarks_atlas.py), not here.
    public static readonly LandmarkPart[] LandmarkParts =
    {
        new LandmarkPart { landmark = Landmark.IceTender, cell = "tender",   x = 200f, y = 0f,    w = 150f, swayDeg = .25f, swaySeconds = 27f, bob = 0f,  lamp = LampMode.Blink },
        new LandmarkPart { landmark = Landmark.SeedArk,   cell = "ark",      x = 186f, y = 0f,    w = 120f, swayDeg = .30f, swaySeconds = 24f, bob = 0f,  lamp = LampMode.Glow },
        new LandmarkPart { landmark = Landmark.Prospect,  cell = "prospect", x = 186f, y = 0f,    w = 118f, swayDeg = .30f, swaySeconds = 26f, bob = 0f,  lamp = LampMode.Blink },
        new LandmarkPart { landmark = Landmark.Relay,     cell = "relay",    x = 184f, y = 0f,    w = 118f, swayDeg = .50f, swaySeconds = 21f, bob = 0f,  lamp = LampMode.Blink },
        new LandmarkPart { landmark = Landmark.Comet,     cell = "comet",    x = 166f, y = 0f,    w = 150f, swayDeg = .40f, swaySeconds = 19f, bob = 0f,  lamp = LampMode.Glow, keep = .95f },   // (a long thin tail: a tighter disc)
        new LandmarkPart { landmark = Landmark.DustRoad,  cell = "buoy",     x = 164f, y = 150f,  w = 16f,  swayDeg = 2.4f, swaySeconds = 7.1f, bob = .7f, lamp = LampMode.Blink },
        new LandmarkPart { landmark = Landmark.DustRoad,  cell = "buoy",     x = 188f, y = 0f,    w = 16f,  swayDeg = 2.2f, swaySeconds = 8.3f, bob = .7f, lamp = LampMode.Flicker },
        new LandmarkPart { landmark = Landmark.DustRoad,  cell = "buoydead", x = 206f, y = -150f, w = 16f,  swayDeg = 2.6f, swaySeconds = 6.6f, bob = .7f, lamp = LampMode.None },
        new LandmarkPart { landmark = Landmark.DustRoad,  cell = "skiff",    x = 211f, y = -12f,  w = 30f,  swayDeg = 1.4f, swaySeconds = 9.5f, bob = .5f, lamp = LampMode.Steady },
    };

    public static readonly LandmarkMover[] LandmarkMovers =
    {
        // the tender's frozen cargo: from the split hold, along the hulk's old heading (down and out)
        new LandmarkMover { landmark = Landmark.IceTender, part = 0, sx = 2f,   sy = -4f, dirX = .5f,  dirY = -.866f, speed = 9f, everyMin = 3.5f, everyMax = 6f,   life = 14f, cell = "cargo", cells = 3, w = 11f, spin = 12f },
        // the ark's seed husks: from the cracked vent on the dome's rim, out past the edge
        new LandmarkMover { landmark = Landmark.SeedArk,   part = 0, sx = -30f, sy = 22f, dirX = .94f, dirY = .342f,  speed = 7f, everyMin = 1.6f, everyMax = 3.2f, life = 12f, cell = "husk",  cells = 0, w = 4f,  spin = 0f },
        // the prospect's ore dust: from the dead chute's mouth, up and out
        new LandmarkMover { landmark = Landmark.Prospect,  part = 0, sx = 50f,  sy = 42f, dirX = .6f,  dirY = .8f,    speed = 6f, everyMin = 1.2f, everyMax = 2.6f, life = 10f, cell = "dust",  cells = 2, w = 6f,  spin = 20f },
        // the relay's drone: round its dish on a fixed ellipse (radii 30 x 12 sky px, 11 s a turn), inside the keep-out
        new LandmarkMover { landmark = Landmark.Relay,     part = 0, sx = 28f,  sy = 34f, dirX = 30f,  dirY = 12f,    speed = 11f, everyMin = 0f, everyMax = 0f,    life = 0f,  cell = "drone", cells = 0, w = 9f,  spin = 0f, orbit = true },
    };

    // Tests / previews: the side the landmarks take (+1 right, -1 left; 0: opposite the run's sun).
    public static float LandmarkSideOverride = 0f;
    public static float LandmarkSideFor(float sunSide) { return LandmarkSideOverride != 0f ? LandmarkSideOverride : (sunSide < 0f ? 1f : -1f); }

    public static int LandmarkPartCount(Landmark l)
    {
        int n = 0;
        foreach (var p in LandmarkParts) if (p.landmark == l) n++;
        return n;
    }

    // The leg's landmark: the planet just left (WorldManager.CurrentIndex during the space leg) names it; Desert's (6, the loop) has none.
    public static Landmark LegLandmark(int fromWorld)
    {
        return fromWorld >= 1 && fromWorld <= 5 ? (Landmark)fromWorld : Landmark.None;
    }

    BackdropAtlas lmAtlas;
    BackdropPool lmPieces, lmLamps, lmMovers;
    Sprite[] lmArt, lmLampArt;          // per LandmarkParts row
    Sprite[][] lmMoverArt;              // per LandmarkMovers row
    float[] lmH;                        // per LandmarkParts row: drawn height (sky px)
    Landmark lmShown = Landmark.None;
    bool lmTenderDone, lmLegDone;
    int lmFirst, lmCount, lmMoverFirst, lmMoverCount;
    float lmSide = 1f, lmAnchorY, lmRate, lmGlide, lmLastV = 10f, lmTenderWait, lmPace = 1f, lmCometAngle;
    double lmTravel;                    // the sky tile's travel at the last step (a sky-riding landmark moves exactly with it)
    readonly float[] lmNext = new float[LandmarkMoversMax];         // per mover row: seconds to its next birth
    readonly int[] lmMoverRow = new int[LandmarkMoversMax];         // per mover piece: its LandmarkMovers row
    readonly Vector2[] lmMoverAt = new Vector2[LandmarkMoversMax];  // per mover piece: offset from the anchor (world u)
    readonly Vector2[] lmDisc = new Vector2[LandmarkPartsMax];      // per shown part: its keep-out disc's centre (set-local world u)
    readonly float[] lmDiscR = new float[LandmarkPartsMax];
    readonly System.Random lmRng = new System.Random(5521);

    public Landmark LandmarkShown { get { return lmShown; } }
    public float LandmarkSide { get { return lmSide; } }
    public float LandmarkAnchorY { get { return lmAnchorY; } }
    public BackdropPool LandmarkPieces { get { return lmPieces; } }
    public BackdropPool LandmarkLamps { get { return lmLamps; } }
    public BackdropPool LandmarkMoverPieces { get { return lmMovers; } }
    public int LandmarkMoverRow(int piece) { return lmMoverRow[piece]; }
    public bool HasLandmarkArt { get { return lmArt != null; } }

    float LmK { get { return StoryPxToWorld; } }

    void BuildLandmarks()
    {
        lmAtlas = set.Atlas(LandmarkAtlas);
        if (lmAtlas.Count == 0) return;
        lmArt = new Sprite[LandmarkParts.Length];
        lmLampArt = new Sprite[LandmarkParts.Length];
        lmH = new float[LandmarkParts.Length];
        for (int i = 0; i < LandmarkParts.Length; i++)
        {
            var p = LandmarkParts[i];
            lmArt[i] = lmAtlas.Get(p.cell);
            if (lmArt[i] == null) { lmArt = null; return; }
            lmLampArt[i] = p.lamp != LampMode.None ? lmAtlas.Get(p.cell + "_lamp") : null;
            var b = lmArt[i].bounds.size;
            lmH[i] = p.w * b.y / Mathf.Max(.0001f, b.x);
        }
        lmMoverArt = new Sprite[LandmarkMovers.Length][];
        for (int i = 0; i < LandmarkMovers.Length; i++)
        {
            var m = LandmarkMovers[i];
            int n = Mathf.Max(1, m.cells);
            lmMoverArt[i] = new Sprite[n];
            for (int c = 0; c < n; c++)
            {
                lmMoverArt[i][c] = lmAtlas.Get(m.cells > 0 ? m.cell + "_" + c : m.cell);
                if (lmMoverArt[i][c] == null) { lmArt = null; return; }
            }
        }
        int baseOrder = set.Spec.Order("planet_near") + 1;
        lmPieces = Pool("planet_near", LandmarkPartsMax, false, 1 + StoryPartOffset);
        lmMovers = Pool("planet_near", LandmarkMoversMax, false, 1 + LandmarkMoverOffset);
        lmLamps = Pool("planet_near", LandmarkPartsMax, false, 1 + StoryLampOffset);
        foreach (var p in lmPieces.items) p.sr.sortingOrder = baseOrder + StoryPartOffset;
        foreach (var p in lmMovers.items) p.sr.sortingOrder = baseOrder + LandmarkMoverOffset;
        foreach (var p in lmLamps.items) p.sr.sortingOrder = baseOrder + StoryLampOffset;
    }

    // ---- choosing and placing -------------------------------------------------------------------------------------------------

    // Tests and previews (and the game, through StepLandmarks): show landmark `l` now. A leg landmark is laid out at the first clear
    // anchor (anchorY NaN) or at `anchorY` (share of the half-height); the Ice Tender enters at the top (NaN) or at that height.
    // False: no art, or no clear place.
    public bool ShowLandmark(Landmark l, float anchorY = float.NaN)
    {
        if (lmArt == null || l == Landmark.None) return false;
        HideLandmark();
        lmFirst = -1; lmCount = 0; lmMoverFirst = -1; lmMoverCount = 0;
        for (int i = 0; i < LandmarkParts.Length; i++)
            if (LandmarkParts[i].landmark == l) { if (lmFirst < 0) lmFirst = i; lmCount++; }
        for (int i = 0; i < LandmarkMovers.Length; i++)
            if (LandmarkMovers[i].landmark == l) { if (lmMoverFirst < 0) lmMoverFirst = i; lmMoverCount++; }
        if (lmCount == 0 || lmCount > LandmarkPartsMax) return false;
        float sunSide = set.Sun != null ? set.Sun.Side : SpaceSunPick.Side;
        lmSide = LandmarkSideFor(sunSide);
        lmGlide = l == Landmark.Comet ? CometGlide : 0f;
        if (l == Landmark.IceTender)
        {
            lmRate = set.Spec.Rate("planet_near");
            lmAnchorY = float.IsNaN(anchorY) ? HalfH + TenderReach() + .3f : anchorY * HalfH;
        }
        else
        {
            lmRate = storySky != null ? storySky.layer.rate : set.Spec.Rate("sky");
            if (!float.IsNaN(anchorY)) lmAnchorY = anchorY * HalfH;
            else if (!PickLegAnchor(l)) { lmCount = 0; return false; }
        }
        for (int j = 0; j < lmCount; j++)
        {
            int i = lmFirst + j;
            var piece = lmPieces.items[j];
            piece.Show(true);
            SetSprite(piece, lmArt[i], LandmarkParts[i].w * LmK);
            piece.sr.flipX = lmSide < 0f;
            piece.color = Color.white;
            var lamp = lmLamps.items[j];
            if (lmLampArt[i] != null)
            {
                lamp.Show(true);
                SetSprite(lamp, lmLampArt[i], LandmarkParts[i].w * LmK);
                lamp.sr.flipX = lmSide < 0f;
                lamp.color = Color.white;
            }
        }
        for (int m = 0; m < lmMoverCount; m++)
        {
            var row = LandmarkMovers[lmMoverFirst + m];
            lmNext[m] = row.orbit ? 0f : Mathf.Lerp(row.everyMin, row.everyMax, (float)lmRng.NextDouble()) * .4f;
        }
        lmCometAngle = l == Landmark.Comet ? CometAngleAt(lmAnchorY) : 0f;
        lmShown = l;
        lmPace = 1f;
        lmTravel = storySky != null ? storySky.travel : 0d;
        StepLandmarkPose(0f);
        return true;
    }

    void SetLandmarkSide(float side)
    {
        lmSide = side;
        for (int j = 0; j < lmCount; j++) { lmPieces.items[j].sr.flipX = lmSide < 0f; lmLamps.items[j].sr.flipX = lmSide < 0f; }
        StepLandmarkPose(0f);
    }

    void HideLandmark()
    {
        if (lmPieces == null) return;
        foreach (var p in lmPieces.items) if (p.active) p.Show(false);
        foreach (var p in lmLamps.items) if (p.active) p.Show(false);
        foreach (var p in lmMovers.items) if (p.active) p.Show(false);
        lmShown = Landmark.None;
    }

    float TenderReach()
    {
        int i = 0;
        while (LandmarkParts[i].landmark != Landmark.IceTender) i++;
        return Mathf.Max(LandmarkParts[i].w, lmH != null ? lmH[i] : LandmarkParts[i].w) * .5f * LmK;
    }

    // A part's keep-out disc at rest (no bob, no sway), for anchor height y: centre and radius (world u).
    Vector2 RestDisc(int i, float anchorY, out float r)
    {
        var p = LandmarkParts[i];
        float k = LmK, flip = lmSide < 0f ? -1f : 1f;
        Vector3 bc = lmArt[i].bounds.center;
        float s = p.w * k / Mathf.Max(.0001f, lmArt[i].bounds.size.x);
        r = KeepShare(p) * Mathf.Max(p.w, lmH[i]) * .5f * k;
        float angle = p.landmark != Landmark.Comet ? 0f : lmShown == Landmark.Comet ? lmCometAngle : CometAngleAt(anchorY);
        Vector2 off = Rot(new Vector2(flip * bc.x * s, bc.y * s), angle);
        return new Vector2(lmSide * p.x * k + off.x, anchorY + p.y * k + off.y);
    }

    // The comet's turn laid out at anchor y: its tail streams away from the sun (from the sun's centre through the nucleus), at most
    // 35 degrees off the edge. Set once when it is laid out (a slow body: its tail keeps that bearing), so its keep-out disc stays
    // where the placement checked it.
    float CometAngleAt(float anchorY)
    {
        int i = 0;
        while (LandmarkParts[i].landmark != Landmark.Comet) i++;
        var p0 = LandmarkParts[i];
        float k = LmK, sunX = SpaceSunLayer.SunCentreX(-lmSide), sunY = HalfH * .5f;
        float nx = lmSide * p0.x * k, ny = anchorY + p0.y * k;
        float a = Mathf.Atan2(ny - sunY, nx - sunX) * Mathf.Rad2Deg - (lmSide < 0f ? 180f : 0f);
        return Mathf.Clamp(Mathf.DeltaAngle(0f, a), -35f, 35f);
    }

    // The first anchor (LegAnchors, then LegSunSideAnchors on the sun's side) where every part keeps clear of the sky's story site, for the
    // whole leg (the comet: along its glide too).
    bool PickLegAnchor(Landmark l)
    {
        float side = lmSide;
        for (int a = 0; a < LegAnchors.Length; a++)
            if (LegClear(LegAnchors[a] * HalfH, 0f)) { lmAnchorY = LegAnchors[a] * HalfH; return true; }
        // (the comet never takes the sun's side: away from the sun would point its tail across the lane)
        if (l != Landmark.Comet)
        {
            lmSide = -side;     // the sun's side, below the sun
            for (int a = 0; a < LegSunSideAnchors.Length; a++)
                if (LegClear(LegSunSideAnchors[a] * HalfH, 0f)) { lmAnchorY = LegSunSideAnchors[a] * HalfH; return true; }
        }
        lmSide = side;
        return false;
    }

    // Every part clear of the story site at anchor y and all the way `glide` (world u) further down the sky.
    bool LegClear(float anchorY, float glide, bool inView = true)
    {
        for (int j = 0; j < lmCount; j++)
        {
            float r;
            Vector2 c = RestDisc(lmFirst + j, anchorY, out r);
            for (float d = 0f; ; d += .5f)
            {
                float at = Mathf.Min(d, glide);
                if (!StoryClearAtSites(c.x, c.y - at, r)) return false;
                if (at >= glide) break;
            }
            if (inView && Mathf.Abs(c.y) > HalfH * .98f) return false;
        }
        return true;
    }

    // Would the Ice Tender entering at the top now keep clear of the story site (where it enters; further down it eases behind a
    // site: StepLandmarks) and of every drifting body?
    bool TenderEntryClear(float anchorY)
    {
        for (int j = 0; j < lmCount; j++)
        {
            float r;
            Vector2 c = RestDisc(lmFirst + j, anchorY, out r);
            if (!StoryClearAtSites(c.x, c.y, r) || !StoryClearAtSites(c.x, c.y - 1f, r)) return false;   // (beyond: it eases behind a site)
            foreach (var pool in bodies)
                foreach (var e in pool.items)
                {
                    if (!e.active || e.parent != null || e.kind == Planet) continue;
                    if (Near(c, r + Reach(e) + StoryClearance, e.x, e.y)) return false;
                }
            if (docks != null) foreach (var d in docks.items) if (d.active && Near(c, r + d.size * DockReach + StoryClearance, d.x, d.y)) return false;
            if (debris != null) foreach (var d in debris.items) if (d.active && Near(c, r + d.size * .5f + StoryClearance, d.x, d.y)) return false;
        }
        return true;
    }

    public static float KeepShare(LandmarkPart p) { return p.keep > 0f ? p.keep : KeepOutShare; }

    static bool Near(Vector2 c, float r, float x, float y) { float dx = x - c.x, dy = y - c.y; return dx * dx + dy * dy < r * r; }

    // ---- stepping -------------------------------------------------------------------------------------------------------------

    // (public: SpaceLandmarksTest measures it alone for allocations)
    public void StepLandmarks(float dt, float v)
    {
        lmLastV = v;
        if (lmArt == null) return;
        if (lmShown == Landmark.None) TryShowLandmark(dt);
        if (lmShown == Landmark.None) return;
        // ride the sky exactly (its tile's own travel, so the story site and the landmark never slip against each other), plus
        // the landmark's own slide down it: the comet's glide, the tender's faster depth
        float skyRate = storySky != null ? storySky.layer.rate : set.Spec.Rate("sky");
        float skyStep = skyRate * v * dt;
        if (storySky != null) { skyStep = (float)(storySky.travel - lmTravel); lmTravel = storySky.travel; }
        float own = 0f;
        if (lmShown == Landmark.Comet)
        {
            // the Wanderer slides down its edge only while the way ahead is clear of the story site; else it eases to a stop and
            // rides the sky with it (still one way: never back up)
            if (dt > 0f) lmGlide = Mathf.MoveTowards(lmGlide, LegClear(lmAnchorY, CometLook * LmK, false) ? CometGlide : 0f, CometEase * dt);
            own = lmGlide * LmK * dt;
        }
        else if (lmShown == Landmark.IceTender)
        {
            // the tender drifts at its own nearer depth, faster than the sky; with a story site ahead in its column it eases back
            // to the sky's pace (riding behind it) until the way is clear again
            float slide = Mathf.Max(0f, lmRate - skyRate) * Mathf.Max(0f, v);
            if (dt > 0f)
            {
                float look = slide * TenderLookSeconds + .3f;
                lmPace = Mathf.MoveTowards(lmPace, LegClear(lmAnchorY, look, false) ? 1f : 0f, dt / TenderEaseSeconds);
            }
            own = slide * lmPace * dt;
        }
        lmAnchorY -= skyStep + own;
        StepLandmarkPose(dt);
        StepLandmarkMovers(dt);
        // gone below the view: done for this visit
        float lowestTop = float.MinValue;
        for (int j = 0; j < lmCount; j++) lowestTop = Mathf.Max(lowestTop, lmDisc[j].y + lmDiscR[j]);
        if (lowestTop < -HalfH - .5f) HideLandmark();
    }

    void TryShowLandmark(float dt)
    {
        var wm = WorldManager.Instance;
        if (wm == null || !Application.isPlaying) return;
        if (WorldManager.InSpaceLeg)
        {
            if (lmLegDone) return;
            var l = LegLandmark(WorldManager.CurrentIndex);
            if (l == Landmark.None) { lmLegDone = true; return; }
            var lift = Liftoff.Live;
            if (lift != null && lift.Seconds < LiftoffTimeline.BreakAt - LegRevealLead) return;
            lmLegDone = true;
            ShowLandmark(l);
            return;
        }
        if (lmTenderDone || WorldManager.CurrentIndex != 0 || Quiet || wm.Progress01 < TenderAt) return;
        lmTenderWait -= dt;
        if (lmTenderWait > 0f) return;
        lmTenderWait = .5f;
        EnterTender();
    }

    // The Ice Tender enters at the top if its path is clear now (else it waits: false). Tests and previews call it directly.
    public bool EnterTender()
    {
        if (lmArt == null) { lmTenderDone = true; return false; }
        if (!ShowLandmark(Landmark.IceTender)) { lmTenderDone = true; return false; }
        if (!TenderEntryClear(lmAnchorY))
        {
            // the story site's column on this edge (or a body in the way): try the other edge
            SetLandmarkSide(-lmSide);
            if (!TenderEntryClear(lmAnchorY)) { HideLandmark(); return false; }
        }
        lmTenderDone = true;
        return true;
    }

    // Parts and lamps at the current anchor and clock; the keep-out discs with them.
    void StepLandmarkPose(float dt)
    {
        float t = clock, k = LmK, flip = lmSide < 0f ? -1f : 1f;
        float bobX = StoryBobX * Wave(t, StoryBobXSeconds, .9f) * k, bobY = StoryBobY * Wave(t, StoryBobYSeconds, 2.1f) * k;
        float comet = lmShown == Landmark.Comet ? lmCometAngle : 0f;
        for (int j = 0; j < lmCount; j++)
        {
            int i = lmFirst + j;
            var p = LandmarkParts[i];
            float sway = p.swayDeg * Wave(t, p.swaySeconds, 1.3f * j + (int)lmShown);
            float own = p.bob > 0f ? p.bob * k * Wave(t, p.swaySeconds * .8f, 2.3f * j) : 0f;
            float angle = comet - flip * sway;
            var piece = lmPieces.items[j];
            piece.root.localPosition = new Vector3(lmSide * p.x * k + bobX * flip, lmAnchorY + p.y * k - bobY + own, 0f);
            piece.root.localRotation = Quaternion.Euler(0f, 0f, angle);
            // the disc: the drawing's centre (the comet's pivot is its nucleus)
            Vector3 bc = lmArt[i].bounds.center;
            float s = piece.root.localScale.x;
            Vector2 off = Rot(new Vector2(flip * bc.x * s, bc.y * s), angle);
            lmDisc[j] = new Vector2(piece.root.localPosition.x + off.x, piece.root.localPosition.y + off.y);
            lmDiscR[j] = KeepShare(p) * Mathf.Max(p.w, lmH[i]) * .5f * k;
            piece.x = lmDisc[j].x; piece.y = lmDisc[j].y;
            Paint(piece, 1f);
            var lamp = lmLamps.items[j];
            if (lamp.active)
            {
                lamp.root.localPosition = piece.root.localPosition;
                lamp.root.localRotation = piece.root.localRotation;
                lamp.x = piece.x; lamp.y = piece.y;
                Paint(lamp, LandmarkLampLevel(p.lamp, j, t));
            }
        }
    }

    static Vector2 Rot(Vector2 v, float deg)
    {
        float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    // The world point (set-local) a mover row is born at, now: its source on its part, turned with the part.
    public Vector2 LandmarkMoverSource(int row)
    {
        var m = LandmarkMovers[row];
        int j = m.part;
        if (lmShown != m.landmark || j >= lmCount) return Vector2.zero;
        var piece = lmPieces.items[j];
        float k = LmK, flip = lmSide < 0f ? -1f : 1f;
        Vector2 off = Rot(new Vector2(flip * m.sx * k, m.sy * k), piece.root.localEulerAngles.z);
        return new Vector2(piece.root.localPosition.x + off.x, piece.root.localPosition.y + off.y);
    }

    // A mover row's one way, in the set's frame (mirrored with the landmark).
    public Vector2 LandmarkMoverWay(int row)
    {
        var m = LandmarkMovers[row];
        return new Vector2((lmSide < 0f ? -1f : 1f) * m.dirX, m.dirY).normalized;
    }

    void StepLandmarkMovers(float dt)
    {
        float k = LmK;
        // births: each row from its source
        for (int m = 0; m < lmMoverCount; m++)
        {
            int row = lmMoverFirst + m;
            var mv = LandmarkMovers[row];
            if (mv.orbit)
            {
                if (lmNext[m] > -1f) { Born(row, 0); lmNext[m] = -2f; }
                continue;
            }
            lmNext[m] -= dt;
            if (lmNext[m] > 0f) continue;
            lmNext[m] = Mathf.Lerp(mv.everyMin, mv.everyMax, (float)lmRng.NextDouble());
            Born(row, mv.cells > 0 ? lmRng.Next(mv.cells) : 0);
        }
        for (int i = 0; i < lmMovers.items.Count; i++)
        {
            var p = lmMovers.items[i];
            if (!p.active) continue;
            var mv = LandmarkMovers[lmMoverRow[i]];
            p.age += dt;
            Vector2 at;
            if (mv.orbit)
            {
                // round its centre (the source) on the dish: the anchor-relative centre moves with the part
                Vector2 c = LandmarkMoverSource(lmMoverRow[i]);
                float a = p.phase + p.age * (2f * Mathf.PI / Mathf.Max(.1f, mv.speed));
                at = new Vector2(c.x + Mathf.Cos(a) * mv.dirX * k, c.y + Mathf.Sin(a) * mv.dirY * k);
                p.sr.sortingOrder = lmPieces.items[0].sr.sortingOrder + (Mathf.Sin(a) > 0f ? -1 : 1);   // behind the dish on its far half
                Paint(p, 1f);
            }
            else
            {
                lmMoverAt[i] += new Vector2(p.vx, p.vy) * dt;
                at = new Vector2(lmMoverAt[i].x, lmAnchorY + lmMoverAt[i].y);
                float fadeOut = mv.life * LandmarkMoverFadeOut;
                float a = Mathf.Min(Mathf.Clamp01(p.age / LandmarkMoverFadeIn), Mathf.Clamp01((mv.life - p.age) / Mathf.Max(.01f, fadeOut)));
                if (p.age >= mv.life || Mathf.Abs(at.x) > HalfW + .6f) { p.Show(false); continue; }
                p.root.localRotation = Quaternion.Euler(0f, 0f, p.turn + p.spin * p.age);
                Paint(p, a);
            }
            p.x = at.x; p.y = at.y;
            p.root.localPosition = new Vector3(at.x, at.y, 0f);
        }
    }

    void Born(int row, int cell)
    {
        BackdropPiece p = null; int slot = -1;
        for (int i = 0; i < lmMovers.items.Count; i++) if (!lmMovers.items[i].active) { p = lmMovers.items[i]; slot = i; break; }
        if (p == null) return;
        var mv = LandmarkMovers[row];
        p.Show(true);
        SetSprite(p, lmMoverArt[row][cell], mv.w * LmK);
        p.sr.flipX = lmSide < 0f;
        p.sr.sortingOrder = lmPieces.items[0].sr.sortingOrder + 1;
        p.color = Color.white;
        p.age = 0f;
        p.phase = 0f;
        p.turn = (float)lmRng.NextDouble() * 360f * (mv.spin > 0f ? 1f : 0f);
        p.spin = mv.spin * (lmRng.NextDouble() < .5 ? -1f : 1f);
        Vector2 way = LandmarkMoverWay(row) * mv.speed * LmK;
        p.vx = way.x; p.vy = way.y;
        Vector2 src = LandmarkMoverSource(row);
        lmMoverAt[slot] = new Vector2(src.x, src.y - lmAnchorY);
        lmMoverRow[slot] = row;
        p.x = src.x; p.y = src.y;
        p.root.localPosition = new Vector3(src.x, src.y, 0f);
        p.root.localRotation = Quaternion.Euler(0f, 0f, p.turn);
        Paint(p, 0f);
    }

    // A lamp overlay's strength at time t: a beacon blinks, a work light breathes, a failing lamp flickers, a cabin light burns steady.
    public static float LandmarkLampLevel(LampMode mode, int j, float t)
    {
        switch (mode)
        {
            case LampMode.Blink:
            {
                float period = Mathf.Lerp(BlinkSecondsMin, BlinkSecondsMax, (j * .37f + .2f) % 1f);
                float s = Mathf.Repeat(t / period + j * .29f, 1f);
                return Mathf.SmoothStep(0f, 1f, s / .12f) * (1f - Mathf.SmoothStep(0f, 1f, (s - .45f) / .15f));
            }
            case LampMode.Glow: return GlowLow + (1f - GlowLow) * (.5f + .5f * Wave(t, GlowSeconds + .6f * (j % 3), 1.3f * j));
            case LampMode.Flicker:
            {
                // on most of the time, dropping out in short irregular runs (a fixed hash of the 0.13 s step: no random)
                uint h = (uint)Mathf.FloorToInt(t / .13f) * 2654435761u + (uint)j * 40503u;
                h ^= h >> 13; h *= 2246822519u; h ^= h >> 16;
                return (h % 100u) < 64u ? 1f : .08f;
            }
            case LampMode.Steady: return 1f;
        }
        return 0f;
    }

    // ---- keep-out (answered inside the Story* checks) ---------------------------------------------------------------------------

    // The keep-out discs of the landmark in view (x, y, radius; world u): tests and previews. Fills `into`, returns the count.
    public int LandmarkDiscs(Vector3[] into)
    {
        if (lmShown == Landmark.None) return 0;
        int n = 0;
        for (int j = 0; j < lmCount && n < into.Length; j++) into[n++] = new Vector3(lmDisc[j].x, lmDisc[j].y, lmDiscR[j]);
        return n;
    }

    // The landmark's parts as props a drifting rock can strike (x, y, art radius; world u): SpaceSites.PropDiscs.
    int LandmarkPropDiscs(Vector3[] into, int n)
    {
        if (lmShown == Landmark.None) return n;
        for (int j = 0; j < lmCount && n < into.Length; j++)
            into[n++] = new Vector3(lmDisc[j].x, lmDisc[j].y, lmDiscR[j] * LandmarkHitShare);
        return n;
    }

    bool LandmarkFit(float x, float y, float reach, float rate, float slack)
    {
        if (lmShown == Landmark.None) return true;
        float exitY = -HalfH - reach * 2f - 1f;
        float d = Mathf.Max(0f, y - exitY);
        float rel = rate > lmRate ? d * (1f - lmRate / rate) : 0f;
        for (int j = 0; j < lmCount; j++)
        {
            float r = lmDiscR[j] + reach + StoryClearance;
            Vector2 w = lmDisc[j];
            if (Mathf.Abs(x - w.x) >= r + slack) continue;
            if (w.y < y + r && w.y > y - rel - r) return false;
        }
        return true;
    }

    bool LandmarkClearAt(float x, float y, float reach)
    {
        if (lmShown == Landmark.None) return true;
        for (int j = 0; j < lmCount; j++)
            if (Near(lmDisc[j], lmDiscR[j] + reach + StoryClearance, x, y)) return false;
        return true;
    }

    bool LandmarkClearPath(float x, float y, float reach, float vx)
    {
        if (lmShown == Landmark.None) return true;
        float s = lmRate * Mathf.Max(1f, lmLastV) + lmGlide * LmK;
        float sLo = s * StorySkySlow, sHi = s * StorySkyFast + .01f;
        float speed = Mathf.Max(.02f, Mathf.Abs(vx));
        for (int j = 0; j < lmCount; j++)
        {
            float r = lmDiscR[j] + reach + StoryClearance;
            Vector2 w = lmDisc[j];
            float t1 = ((w.x - r) - x) / (vx >= 0f ? speed : -speed), t2 = ((w.x + r) - x) / (vx >= 0f ? speed : -speed);
            if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
            if (t2 < 0f) continue;
            t1 = Mathf.Max(0f, t1);
            if (y > w.y - sHi * t2 - r && y < w.y - sLo * t1 + r) return false;
        }
        return true;
    }

    void LandmarkPush(float x, float y, float reach, ref float ay)
    {
        if (lmShown == Landmark.None) return;
        for (int j = 0; j < lmCount; j++)
        {
            float r = lmDiscR[j] + reach + StoryClearance, zone = r + .6f;
            float dx = x - lmDisc[j].x, dy = y - lmDisc[j].y;
            if (dx * dx + dy * dy >= zone * zone) continue;
            ay += (dy >= 0f ? 1f : -1f) * (zone - Mathf.Sqrt(dx * dx + dy * dy)) / .6f;
        }
    }

    // The landmark's discs' chords on a vertical line at x (for StoryResolve): fills lo/hi from `n`, returns the new count.
    int LandmarkChords(float x, float reach, float[] lo, float[] hi, int n)
    {
        if (lmShown == Landmark.None) return n;
        for (int j = 0; j < lmCount && n < lo.Length; j++)
        {
            float r = lmDiscR[j] + reach + .02f, dx = x - lmDisc[j].x;
            if (dx * dx >= r * r) continue;
            float h = Mathf.Sqrt(r * r - dx * dx);
            lo[n] = lmDisc[j].y - h; hi[n] = lmDisc[j].y + h; n++;
        }
        return n;
    }
}
