using System.Collections.Generic;
using UnityEngine;

// DEPTH SOFTNESS: the backdrop rocks read as a further layer than the crisp hazard rocks of SpaceAsteroidField: they are
// tinted grey and dim (DriftRockTint), slightly see-through (DriftHaze: lower contrast against the sky), and the four
// strip types are sampled one mip level softer (mipBias +1 in their importers: a tiny blur at no runtime cost). No
// post effect, no extra pass, no extra material. The hazard rocks have their own art and are never softened.
//
// Space's drifting asteroid field: Codex's three cratered rocks with the
// glowing magenta cracks (asteroid_00..02), plus four more rock types (ice, molten, iron, geode: SpaceRockTypes, each
// with its own 4-frame glow loop instead of cracks), cross the backdrop like comets,
// tumbling, their cracks blinking and smoke trailing off them. They are the
// BACKGROUND rocks: they must never be mistaken for the hazard rocks of
// SpaceAsteroidField (they have their own, different art: those fall from the top, full colour, and
// cost a heart), so these differ in three ways:
//
//   look       noticeably bigger than any hazard rock (the smallest is wider
//              than the largest hazard), tinted toward grey and dimmer
//              (DriftRockTint) with muted cracks, so they read as distant.
//   motion     purely horizontal: in from the left edge and across to the
//              right, or in from the right and across to the left (the side
//              with fewer rocks in flight is preferred, so both are always
//              used). NO scroll with the backdrop parallax and no random
//              heading: they never travel down (nor up) the screen. Only a tiny
//              sideways-axis bob (AsteroidSwayMin..Max, zero net) and a gentle
//              dodge round planets keep them from being rulers.
//   presence   a steady few in flight (AsteroidDensity), recycled through a
//              fixed pool once they have left the view. Space only (only
//              SpaceDirector builds this).
//   size       every rock its own size: a continuous AsteroidSizeMin..Max x
//              AsteroidBaseSize, weighted toward the smaller end with a few
//              big ones, capped at AsteroidMaxScreenShare of the screen width.
//              The size picks the depth tier (big -> near: brighter, sorted in
//              front; small -> deep: hazed and dim) with some overlap, so any
//              size can turn up at any depth. Speed: small rocks faster, big
//              ones slower, far ones slower (AsteroidSpeedMin..Max u/s), and a
//              slow tumble of AsteroidSpinMin..Max deg/s either way.
//   events     purely decorative (they never touch the ship or gameplay and
//              pay nothing). COLLISIONS (the user, 2026-12-01: "can they crash
//              into each other or crash into props?"): two rocks of one depth
//              band (Band: deep+far, mid+near) never pass through each other.
//              Every other rock dodges (a vertical slide: near misses), and
//              about every EventGapMin..Max s the event clock deliberately lines
//              one rock up with something ahead of it (a meeting course it
//              eases onto, AimSpeed). What happens on contact:
//                - alike rocks (sizes within AlikeSizeT): a glancing BOUNCE --
//                  momentum traded along the travel (BounceRestitution), a
//                  vertical kick apart, a spin change and a puff of dust;
//                - unalike: the smaller SHATTERS into FragsMin..Max pixel
//                  fragments that drift and step-fade, with dust and a flash;
//                  the bigger is only shaken (a flash, a spin nudge);
//                - into a story site part or a landmark (PropDiscs: a wreck,
//                  the rig, the picket, the observatory, buoys...): an impact
//                  flash on the part's edge, dust and chips; a small rock
//                  shatters, a big one deflects (it turns back). The prop
//                  never moves or changes (movers never damage props);
//                - into the belt clump: the small rock shatters on it;
//                - into a backdrop planet / planetoid: a flash on its surface,
//                  a smoke plume and a crater glow that fades over MarkLife
//                  (it rides with the planet); the rock breaks up.
//              (The sun is never a target: it is not a body of the field.)
//              The effects are this field's own pooled sprites in the rock's
//              own backdrop layer, never the gameplay explosion.
//   clump      THE BELT CLUMP (SpaceBeltClump.cs): the Space cover boulder (one
//              huge lone asteroid) is retired; now and then a slow claim-staked
//              clump of the old belt crosses instead (see the sky story.md).
//   blink      only the cracks: an additive mask of the crack pixels
//              (crack{i}_*, baked by build_asteroid_drift.py from the
//              saturated magenta pixels of each PNG) stepped through three
//              brightness levels by one of three patterns (slow pulse,
//              double blink, flicker), each rock on its own phase and pace.
//              1-3 crack hot spots also pop a small hard-edged spark.
//   smoke      pixel puffs (puff{i}x{64|32|16}_00..03: Codex's asteroid_fx
//              smoke flipbook frames for that rock, hardened to two alpha
//              steps, point-sampled from the copy nearest the puff's size)
//              shed from the crack hot spots, inheriting part of the rock's
//              velocity and pushed back against its travel, so they trail
//              behind it while they grow through their four stages and fade.
//              Bigger rocks smoke more, bigger and longer.
//   scenery    the rocks are purely decorative: no collider, no hit body, nothing the ship, its shots, auto-aim,
//              homing or powers can touch; no score, dust, codex or kill credit. They only meet each other and
//              the planets (decorative events below). Hazard rocks are SpaceAsteroidField's.
//
// Pixel look without mipmaps (the backdrop has none): the atlas carries
// each rock pre-shrunk to 256 / 128 / 64 px (Codex's 512 original above
// that) and a rock picks, when it spawns, the copy nearest its drawn size,
// so the art is never minified more than ~1.6x and stays crisp as it turns.
//
// Cost: AsteroidSlots pooled pieces (each: rock + crack mask + 2 spark
// renderers, made once) and AsteroidPuffCap pooled puff renderers. Per frame
// a few float ops per rock and per live puff; no allocations. Everything
// integrates the scaled dt the backdrop is handed, so a paused game freezes
// drift, tumble, blink and smoke mid-motion.
public partial class SpaceDirector
{
    // ---- presence ----
    public const int AsteroidDensity = 4;               // rocks kept in flight (target: 2-5 visible at once: they are big)
    public const int AsteroidSlots = 8;                 // pool: never more than this
    public const float AsteroidSpawnGapMin = 0.8f, AsteroidSpawnGapMax = 2.4f;   // s between arrivals
    // ---- size (drawn sprite width = AsteroidBaseSize x a multiplier) ----
    // Hazard rocks are at most SpaceAsteroidField.Width[2] = 1.25 u wide: even the smallest backdrop rock is wider.
    public const float AsteroidBaseSize = 1.5f;         // world units at multiplier 1
    public const float AsteroidSizeMin = 0.85f, AsteroidSizeMax = 2.1f;
    public const float AsteroidSizeSkew = 2.0f;         // > 1: most rocks small / medium, a few big
    public const float AsteroidArtFill = 0.86f;         // the rock's art spans this share of its sprite
    public const float AsteroidMaxScreenShare = 0.36f;  // the biggest rock's art: at most this share of the screen width (was .42:
                                                        // no drift rock reads as a second lone giant now the clump is the big one)
    // ---- motion ----
    public const float AsteroidSpeedMin = 0.12f, AsteroidSpeedMax = 0.55f;       // own (horizontal) speed, u/s
    public const float AsteroidSpeedSmall = 0.48f, AsteroidSpeedBig = 0.16f;    // ... at the smallest / biggest size
    public static readonly float[] AsteroidDepthSpeed = { 0.78f, 0.88f, 1f, 1f };   // per tier, far -> near
    public const float AsteroidSpinMin = 3f, AsteroidSpinMax = 15f;             // tumble, deg/s, either way
    public const float AsteroidSwayMin = 0.02f, AsteroidSwayMax = 0.06f;        // vertical bob amplitude, u (zero net)
    public const float AsteroidClearance = 0.15f;      // gap kept to a station / rock at the same depth
    public const float AsteroidDodgeSpeed = 0.9f;       // u/s a rock slides up / down to clear something at its depth
    // Greyed out and a bit dimmer than the hazard rocks (which are drawn in full colour).
    public static readonly Color DriftRockTint = new Color(0.60f, 0.62f, 0.67f);
    public const float DriftHaze = 0.86f;               // rock opacity x depth light: the black sky shows through (lower contrast, a further layer)
    public const float AsteroidEnterMargin = 0.1f;      // spawn this far outside the view
    public const float AsteroidLeaveMargin = 0.6f;      // ... recycled once this far outside
    // ---- blink ----
    public const int BlinkPulse = 0, BlinkDouble = 1, BlinkFlicker = 2;
    public static readonly float[] AsteroidBlinkPeriods = { 1.4f, 2.2f, 1.1f };
    public const float CrackGain = 0.55f;               // additive strength of the brightest step (muted: background rocks)
    public static readonly Color CrackTint = new Color(0.86f, 0.58f, 0.86f);     // muted magenta-pink (Space's cue colour)
    // ---- rock health (only a rock-on-rock collision shakes a bigger rock) ----
    public const int RockHitsSmall = 1, RockHitsMedium = 2, RockHitsBig = 3;   // collision shakes a rock survives
    public const float RockHitFlash = 0.09f;            // s a hit lights the rock
    public const float RockHurtSmoke = 0.45f;           // smoke gap x this on the last hit point (1 at full health)
    public const float RockBigShare = 0.5f;             // sizeT from here the burst is Medium, below Small
    // The burst events happen while a run is on (the world manager) or when a test forces them.
    public static bool RunOnOverride;
    public static bool RunOn { get { return RunOnOverride || WorldManager.Instance != null; } }

    public static int RockHitsFor(float sizeT)
    {
        return sizeT < 1f / 3f ? RockHitsSmall : sizeT < 2f / 3f ? RockHitsMedium : RockHitsBig;
    }

    // ---- decorative events (fated rocks) ----
    public const float RockCollideChance = 0.20f;       // share of spawns fated to hit another rock
    public const float PlanetImpactChance = 0.22f;      // ... to fly into a planet / planetoid
    public const float AimSpeed = 0.4f;                 // u/s a fated rock slides vertically onto its target's line
    public const float CollideShare = 0.75f;            // rocks collide when closer than this x the sum of their reaches
    public const float PlanetRadiusShare = 0.42f;       // a planet's surface radius as a share of its drawn size
    public const float AlikeSizeT = 0.3f;               // sizes closer than this burst together; else the bigger survives
    public const int ImpactPuffs = 4, PlumePuffs = 5;   // smoke debris of a rock collision / of a planet impact
    public const float DebrisSpeedMin = 0.2f, DebrisSpeedMax = 0.5f;   // u/s the debris flies out at
    public static bool EventsDisabled;                  // test switch: no fates, no collisions, no impacts
    // Like the hit bodies, the burst events (real explosion effects) only happen while a run is on (or a test forces them),
    // never in the menus / codex viewer.
    public static bool EventsOn { get { return !EventsDisabled && RunOn; } }
    public const int MarkSlots = 4;                     // pooled crater marks
    public const float MarkLife = 3.2f;                 // s a crater mark glows
    public const float MarkPerSize = 0.22f, MarkSizeMin = 0.12f;       // mark width: x rock size (u)
    public const int MarkOrder = 1;                     // sorting offset over the planet it sits on

    // ---- collisions: rock vs rock / clump / prop (pure scenery; see the header) ----
    public const float EventGapMin = 4f, EventGapMax = 9f;      // s between deliberate events (the clock restarts on every contact; a meeting that
                                                                // will not line up lets the next one slip, so the pace lands around 6-12 s)
    public const float EventMeetMin = 1.5f, EventMeetMax = 9f;  // a lined-up meeting happens this many s ahead
    public const float BounceRestitution = 0.8f;        // share of the closing speed a bounce gives back
    public const float BounceKick = 0.22f;              // u/s vertical push apart (eases out at KickDrag)
    public const float KickDrag = 1.4f;                 // 1/s
    public const float BounceSpinKick = 9f;             // deg/s added to a bounced rock's tumble (less for a big one)
    public const float BounceSpeedMin = AsteroidSpeedMin;   // u/s a rock keeps after a bounce or a deflection
    public const float ShatterBelow = 0.5f;             // sizeT under which a rock shatters on a prop (else it deflects)
    public const float PropHitShare = 0.8f;             // a prop's art radius: this x its keep-out radius / KeepOutShare
    public const float LandmarkHitShare = 0.62f;        // ... a landmark part's: this x its keep-out radius
    public const float PropGrace = 3f;                  // s a deflected rock backs off before the keep-out backstop holds it again
    public const int PropDiscsMax = 40;
    public const int FragSlots = 24, FragsMin = 3, FragsMax = 5, FragShapes = 4, FragTexels = 8;
    public const float FragLifeMin = 1.3f, FragLifeMax = 2.2f;          // s
    public const float FragSpeedMin = 0.10f, FragSpeedMax = 0.34f;      // u/s out from the break
    public const float FragInherit = 0.5f, FragDrag = 0.45f, FragFlipSeconds = 0.28f;
    public const float FragPerSize = 0.09f, FragSizeMin = 0.05f, FragSizeMax = 0.14f;   // drawn width (u): 8 texels
    public const int FlashSlots = 4;
    public const float FlashLife = 0.22f, FlashPerSize = 0.34f, FlashSizeMin = 0.12f, FlashSizeMax = 0.5f;
    public static readonly Color FlashTint = new Color(1f, 0.93f, 0.80f);     // warm white: rock on rock / metal
    public const int FragOrder = 7, FlashOrder = 8;     // (inside the tier's layer: under the next layer at +10)
    // The fragments' three tones (lit from the upper left, like every backdrop), x the drift grey of the rock they came from.
    public static readonly Color32[] FragTones =
    {
        new Color32(196, 190, 212, 255), new Color32(138, 132, 156, 255), new Color32(84, 80, 102, 255),
    };

    // ---- sparks ----
    public const float AsteroidSparkMin = 1.6f, AsteroidSparkMax = 4.2f, AsteroidSparkLife = 0.24f;
    public const float AsteroidSparkPerSize = 0.07f, AsteroidSparkSizeMin = 0.035f, AsteroidSparkSizeMax = 0.09f;
    // ---- smoke ----
    public const int AsteroidPuffsPer = 4, AsteroidPuffCap = 24, AsteroidPuffStages = 4;
    public const float PuffEmitSmall = 1.1f, PuffEmitBig = 0.5f;     // s between puffs
    public const float PuffLifeSmall = 1.5f, PuffLifeBig = 2.8f;     // s
    public const float PuffPerSize = 0.30f, PuffSizeMin = 0.05f;     // birth width (u); 0.05 u ~ 10 px on a 2532 px phone
    public const float PuffGrow = 1.8f;                 // width at death / at birth
    public const float PuffInherit = 0.55f;             // share of the rock's velocity a puff is born with
    public const float PuffAway = 0.10f;                // u/s pushed back against the rock's travel (x size factor)
    public const float PuffDrag = 0.6f;                 // 1/s: a puff's own velocity decays
    public const float AsteroidPuffAlpha = 0.5f;        // peak opacity (x depth light): see-through
    public static readonly Color[] AsteroidPuffTints =
    {
        // x the smoke's baked 0.58..0.75 grey (build_asteroid_drift.py)
        new Color(0.81f, 0.77f, 1.00f), new Color(0.80f, 0.83f, 0.96f), new Color(0.87f, 0.71f, 1.00f),
    };
    // Sorting offsets inside the tier's layer (stations: 0, their lamps / steam 1-2):
    // the smoke over its rock (it rises out of the cracks), the crack glow over both.
    public const int RockOrder = 3, PuffOrder = 4, CrackOrder = 5, SparkOrder = 6;

    // Seeded hook: tests pin the field's own random stream (the director's
    // spawns are on their own stream and untouched either way).
    public const int AsteroidSeed = 7151;
    public static int AsteroidSeedOverride = -1;
    // Screen height in pixels used to pick a rock's pre-shrunk copy; 0: the
    // main camera's (or a 2532 px phone when there is none).
    public static float AsteroidPixelHeightOverride;

    SpaceAsteroidDrift asteroidDrift;
    public SpaceAsteroidDrift AsteroidDrift { get { return asteroidDrift; } }

    void BuildAsteroidDrift()
    {
        var pool = Pool(Tiers[0].layer, AsteroidSlots);
        string folder = BackdropCatalog.Folder("Space");
        // (both through the next-world preload, which queues them with Space's other atlases: WorldArtPreload.AtlasesOf)
        var atlas = BackdropAtlas.Load(folder + SpaceAsteroidDrift.AtlasName);
        var fxAtlas = BackdropAtlas.Load(folder + SpaceAsteroidDrift.FxAtlasName);
        // smoke stages and sparks are tiny pixel sprites drawn magnified: point
        // sampling keeps their pixels hard (the rocks stay bilinear: they turn)
        if (fxAtlas.texture != null) fxAtlas.texture.filterMode = FilterMode.Point;
        asteroidDrift = new SpaceAsteroidDrift(this, pool, atlas, fxAtlas, asteroids);
    }

    void TickAsteroidDrift(float dt, float v)
    {
        if (asteroidDrift != null) asteroidDrift.Tick(dt, v);
    }

    void TeardownAsteroidDrift()
    {
        if (asteroidDrift != null) asteroidDrift.Destroy();
        asteroidDrift = null;
    }

    // What the field needs from its director (all private there).
    internal float DriftHalfW { get { return HalfW; } }
    internal float DriftHalfH { get { return HalfH; } }
    internal float DriftAlpha { get { return set.Alpha; } }
    internal BackdropCatalog.Spec DriftSpec { get { return set.Spec; } }
    internal Color DriftLit(int tier) { return Lit(DriftRockTint, Tiers[tier]); }
    // Lone structures (planetoids) the rocks keep clear of.
    internal BackdropPool DriftPlanetoids { get { return planetoids; } }
    internal BackdropPool DriftPlanets { get { return planets; } }
    internal float DriftReach(BackdropPiece p) { return Reach(p); }

    // A rock's crack brightness step (0, Mid or 1) under `pattern` at phase
    // f (0..1 through its period). CPU only; the tests read it too.
    public const float CrackMid = 0.45f;
    public static float CrackLevel(int pattern, float f, float seed)
    {
        f -= Mathf.Floor(f);
        switch (pattern)
        {
            case BlinkPulse:        // slow pulse: dark, rising, bright, falling
                return f < 0.34f ? 0f : f < 0.5f ? CrackMid : f < 0.72f ? 1f : f < 0.86f ? CrackMid : 0f;
            case BlinkDouble:       // two quick flashes, then a dim tail
                return f < 0.07f ? 1f : f < 0.14f ? 0f : f < 0.21f ? 1f : f < 0.34f ? CrackMid : 0f;
            default:                // flicker: a new step every twelfth of the period
            {
                float slot = Mathf.Floor(f * 12f);
                float h = Mathf.Sin(slot * 12.9898f + seed * 78.233f) * 43758.5453f;
                h -= Mathf.Floor(h);
                return h < 0.42f ? 0f : h < 0.74f ? CrackMid : 1f;
            }
        }
    }
}

public class SpaceAsteroidDrift
{
    public const string AtlasName = "asteroid_drift", FxAtlasName = "asteroid_drift_fx";
    public const string AdditiveShader = "BackdropShaders/BackdropAdditive";
    public const int Levels = 4;                // atlas copies: 256, 128, 64, 32 px
    public static readonly int[] LevelPx = { 256, 128, 64, 32 };
    public const float MaxMinify = 1.6f;        // a copy is never drawn smaller than 1 / this of its pixels

    // Crack hot spots per asteroid (fractions of the sprite width from its
    // centre, x right, y up): the brightest crack clusters, measured by
    // build_asteroid_drift.py (AsteroidDriftTest checks they sit on crack
    // pixels of the mask).
    public static readonly Vector2[][] HotSpots =
    {
        new[] { new Vector2(0.032f, 0.028f), new Vector2(-0.155f, 0.087f), new Vector2(0.280f, -0.200f) },
        new[] { new Vector2(-0.075f, -0.021f), new Vector2(-0.249f, 0.218f), new Vector2(0.171f, -0.165f) },
        new[] { new Vector2(0.036f, 0.050f), new Vector2(-0.103f, 0.282f), new Vector2(-0.122f, -0.126f) },
    };

    // The art pool: the three cracked rocks (0..2, atlas + crack blink) and the four SpaceRockTypes (3..6: ice, molten,
    // iron, geode, a 4-frame blink strip each, no crack mask). Equal weights.
    public const int CrackedArts = 3;
    public static int ArtKinds { get { return CrackedArts + SpaceRockTypes.Count; } }
    public static bool IsStripArt(int art) { return art >= CrackedArts; }

    public class Rock
    {
        public Sprite[] strip;                  // a strip rock's shared blink frames (null for the cracked rocks)
        public int frame;                       // the strip frame shown now
        public float stripPhase;                // seconds into the loop at birth (random: rocks don't pulse in sync)
        public BackdropPiece piece;
        public SpriteRenderer crack;
        public SpriteRenderer[] sparks = new SpriteRenderer[2];
        public bool active;
        public int art, level;                  // level -1: Codex's 512 original
        public float sizeMul, sizeT;            // multiplier on AsteroidBaseSize; 0 smallest .. 1 biggest
        public float heading, speed, spin, rot; // heading deg (0 = travelling right, 180 = left), speed u/s, spin deg/s, rotation deg
        public int id;                          // bumped on every spawn (a fated rock's aim checks it)
        public int fate;                        // 0 none, FateRock: meets aimRock, FatePlanet: flies into aimPlanet
        public Rock aimRock; public int aimId;
        public BackdropPiece aimPlanet; public float aimAge;
        public float baseX, baseY;              // centre before sway
        public float swayAmp, swayRate, swayPhase;
        public int pattern;
        public float blinkPeriod, blinkPhase, blinkSeed, crackLevel;
        public int spots;                       // hot spots in use (1-3)
        public float emitIn, emitEvery, puffLife;
        public int livePuffs;
        public float sparkIn, sparkAge = -1f, sparkPace;
        public int sparkSpot;
        public float light;
        public int maxHealth;
        public float health, flash;
        public float ppu;                       // screen pixels per world unit when it spawned
        public int order;                       // the rock's sorting order
        public float kickVy;                    // u/s vertical push of a bounce / deflection, easing out (piece.vy stays 0)
        public float grace;                     // s a deflected rock backs off a prop before the keep-out backstop holds it again
        public float aimPropX, aimPropY;        // FateProp: the prop disc it is lined up with (tracked as it scrolls)
        public float vx { get { return piece.vx; } }
        public float vy { get { return piece.vy; } }
    }

    public readonly List<Rock> Rocks = new List<Rock>();
    // Puffs: one shared pool; owner < 0 = free.
    public readonly SpriteRenderer[] Puffs = new SpriteRenderer[SpaceDirector.AsteroidPuffCap];
    public readonly int[] PuffOwner = new int[SpaceDirector.AsteroidPuffCap];
    public readonly float[] PuffAge = new float[SpaceDirector.AsteroidPuffCap];
    readonly float[] puffLife = new float[SpaceDirector.AsteroidPuffCap];
    readonly float[] puffX = new float[SpaceDirector.AsteroidPuffCap], puffY = new float[SpaceDirector.AsteroidPuffCap];
    readonly float[] puffVx = new float[SpaceDirector.AsteroidPuffCap], puffVy = new float[SpaceDirector.AsteroidPuffCap];
    readonly float[] puffW = new float[SpaceDirector.AsteroidPuffCap], puffRate = new float[SpaceDirector.AsteroidPuffCap];
    readonly int[] puffArt = new int[SpaceDirector.AsteroidPuffCap];
    readonly Color[] puffTint = new Color[SpaceDirector.AsteroidPuffCap];

    public const int FateNone = 0, FateRock = 1, FatePlanet = 2, FateProp = 3, FateClump = 4;
    public int Spawned, PuffsEmitted, SparksPopped, SpawnRejects;
    public int RockCollisions, PlanetImpacts;       // decorative events so far (tests)
    public int RockFates, PlanetFates;              // rocks fated (at spawn or lined up by the event clock)
    public int PropFates, ClumpFates, PropImpacts, ClumpHits;
    public int Bounces, Shatters, Deflects, FragsSpawned, Events;
    // Every contact so far (rock, clump, prop or planet): the event clock's pace is measured on it.
    public float EventIn { get { return eventIn; } }
    // Depth band of a tier: deep + far (0), mid + near (1). Rocks of one band never pass through each other.
    public static int Band(int tier) { return tier >> 1; }
    // Crater marks: pooled glows pinned on a planet; owner piece null = free.
    public readonly SpriteRenderer[] Marks = new SpriteRenderer[SpaceDirector.MarkSlots];
    public readonly BackdropPiece[] MarkPlanet = new BackdropPiece[SpaceDirector.MarkSlots];
    public readonly float[] MarkAge = new float[SpaceDirector.MarkSlots];
    readonly float[] markPlanetAge = new float[SpaceDirector.MarkSlots];
    readonly float[] markOffX = new float[SpaceDirector.MarkSlots], markOffY = new float[SpaceDirector.MarkSlots];
    readonly float[] markW = new float[SpaceDirector.MarkSlots];
    public int LiveMarks
    {
        get { int n = 0; for (int i = 0; i < MarkPlanet.Length; i++) if (MarkPlanet[i] != null) n++; return n; }
    }
    public BackdropAtlas Atlas { get { return atlas; } }
    public BackdropAtlas FxAtlas { get { return fxAtlas; } }
    public Material CrackMaterial { get { return additive; } }
    // (the belt clump draws with the field's own art and materials)
    internal Material RockMaterial { get { return pool.items[0].sr.sharedMaterial; } }
    internal Sprite SparkSprite(int i) { return sparkSprites[i]; }
    internal float PixelsPerUnitNow() { return PixelsPerUnit(); }
    // A cracked rock's art for a drawn size in screen px: the pre-shrunk copy nearest 1:1 (Codex's original when that fits).
    internal Sprite RockArt(int art, float drawnPx)
    {
        int level = LevelFor(drawnPx);
        if (level < 0 && (originals == null || originals[art] == null)) level = 0;
        return level < 0 ? originals[art] : rockLevels[art][level];
    }
    public Sprite[][][] PuffStages { get { return puffStages; } }
    public static readonly int[] PuffPx = { 64, 32, 16 };

    readonly SpaceDirector director;
    readonly BackdropPool pool;
    readonly BackdropAtlas atlas, fxAtlas;
    readonly Sprite[] originals;               // Codex's asteroid_00..02
    readonly Sprite[][] rockLevels = new Sprite[3][], crackLevels = new Sprite[3][];
    readonly Sprite[][][] puffStages = new Sprite[3][][];   // [art][size copy][stage]
    readonly int[] puffLevel = new int[SpaceDirector.AsteroidPuffCap];
    readonly Sprite[] sparkSprites = new Sprite[2];
    readonly System.Random rng;
    Material additive;
    float spawnIn;
    int nextId;
    bool ready;

    // ---- collisions: the event clock, the props in view, the pooled fragments and flashes ----
    readonly System.Random evRng;               // its own stream: the field's spawns stay as seeded
    float eventIn;
    readonly Vector3[] props = new Vector3[SpaceDirector.PropDiscsMax];    // x, y, art radius (u) of every prop in view
    int propCount;
    public int PropCount { get { return propCount; } }
    public Vector3 Prop(int i) { return props[i]; }
    Texture2D fragTex;
    readonly Sprite[] fragSprites = new Sprite[SpaceDirector.FragShapes];
    public readonly SpriteRenderer[] Frags = new SpriteRenderer[SpaceDirector.FragSlots];
    public readonly float[] FragAge = new float[SpaceDirector.FragSlots];
    readonly float[] fragLife = new float[SpaceDirector.FragSlots];
    readonly float[] fragX = new float[SpaceDirector.FragSlots], fragY = new float[SpaceDirector.FragSlots];
    readonly float[] fragVx = new float[SpaceDirector.FragSlots], fragVy = new float[SpaceDirector.FragSlots];
    readonly float[] fragW = new float[SpaceDirector.FragSlots], fragFlip = new float[SpaceDirector.FragSlots];
    readonly int[] fragFlipStep = new int[SpaceDirector.FragSlots];
    readonly Color[] fragTint = new Color[SpaceDirector.FragSlots];
    readonly bool[] fragLive = new bool[SpaceDirector.FragSlots];
    public readonly SpriteRenderer[] Flashes = new SpriteRenderer[SpaceDirector.FlashSlots];
    public readonly float[] FlashAge = new float[SpaceDirector.FlashSlots];
    readonly float[] flashW = new float[SpaceDirector.FlashSlots];
    readonly bool[] flashLive = new bool[SpaceDirector.FlashSlots];
    public Sprite[] FragSprites { get { return fragSprites; } }
    public int LiveFrags { get { int n = 0; for (int i = 0; i < fragLive.Length; i++) if (fragLive[i]) n++; return n; } }
    public int LiveFlashes { get { int n = 0; for (int i = 0; i < flashLive.Length; i++) if (flashLive[i]) n++; return n; } }
    SpaceBeltClump clump;
    public SpaceBeltClump Clump { get { return clump; } }

    public SpaceAsteroidDrift(SpaceDirector director, BackdropPool pool, BackdropAtlas atlas, BackdropAtlas fxAtlas,
                              Sprite[] originals)
    {
        this.director = director;
        this.pool = pool;
        this.atlas = atlas;
        this.fxAtlas = fxAtlas;
        this.originals = originals;
        rng = new System.Random(SpaceDirector.AsteroidSeedOverride >= 0 ? SpaceDirector.AsteroidSeedOverride
                                                                          : SpaceDirector.AsteroidSeed);
        evRng = new System.Random((SpaceDirector.AsteroidSeedOverride >= 0 ? SpaceDirector.AsteroidSeedOverride
                                                                            : SpaceDirector.AsteroidSeed) * 31 + 17);
        ready = atlas != null && atlas.Count > 0 && fxAtlas != null && fxAtlas.Count > 0;
        for (int i = 0; i < 3 && ready; i++)
        {
            rockLevels[i] = atlas.Frames("rock" + i);
            crackLevels[i] = atlas.Frames("crack" + i);
            ready &= rockLevels[i].Length == Levels && crackLevels[i].Length == Levels;
            puffStages[i] = new Sprite[PuffPx.Length][];
            for (int k = 0; k < PuffPx.Length; k++)
            {
                puffStages[i][k] = fxAtlas.Frames("puff" + i + "x" + PuffPx[k]);
                ready &= puffStages[i][k].Length == SpaceDirector.AsteroidPuffStages;
            }
        }
        if (ready)
        {
            sparkSprites[0] = fxAtlas.Get("spark_00");
            sparkSprites[1] = fxAtlas.Get("spark_01");
            ready = sparkSprites[0] != null && sparkSprites[1] != null;
        }
        if (!ready) return;

        var shader = WorldArtPreload.Load<Shader>(AdditiveShader);
        if (shader != null) additive = new Material(shader) { name = "SpaceAsteroidCracks" };

        foreach (var p in pool.items)
        {
            var r = new Rock { piece = p };
            r.crack = Child(p.body, "cracks");
            for (int k = 0; k < r.sparks.Length; k++) r.sparks[k] = Child(p.body, "spark");
            Rocks.Add(r);
        }
        var holder = new GameObject("asteroid smoke").transform;
        holder.SetParent(pool.items[0].root.parent, false);
        for (int i = 0; i < Puffs.Length; i++)
        {
            var go = new GameObject("puff");
            go.transform.SetParent(holder, false);
            Puffs[i] = go.AddComponent<SpriteRenderer>();
            Puffs[i].enabled = false;
            PuffOwner[i] = -1;
        }
        for (int i = 0; i < Marks.Length; i++)
        {
            Marks[i] = Child(holder, "crater");
            Marks[i].sprite = sparkSprites[1];
        }
        BuildFragments(holder);
        for (int i = 0; i < Flashes.Length; i++) Flashes[i] = Child(holder, "flash");
        // (the layer every rock draws in: the fragments, flashes and clump share it, so they stay in the backdrop)
        int layerId = pool.items[0].sr.sortingLayerID;
        for (int i = 0; i < Frags.Length; i++) Frags[i].sortingLayerID = layerId;
        for (int i = 0; i < Flashes.Length; i++) Flashes[i].sortingLayerID = layerId;
        clump = new SpaceBeltClump(this, director, holder, layerId,
                                   SpaceDirector.AsteroidSeedOverride >= 0 ? SpaceDirector.AsteroidSeedOverride : SpaceDirector.AsteroidSeed);
        eventIn = EvRand(SpaceDirector.EventGapMin, SpaceDirector.EventGapMax);

        // The field is already there when the world opens (not in a
        // lift-off's calm interlude: SpaceDirector.Quiet).
        if (!SpaceDirector.Quiet) for (int i = 0; i < SpaceDirector.AsteroidDensity; i++) Spawn(false);
        spawnIn = Rand(SpaceDirector.AsteroidSpawnGapMin, SpaceDirector.AsteroidSpawnGapMax);
    }

    SpriteRenderer Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        if (additive != null) sr.sharedMaterial = additive;
        sr.enabled = false;
        return sr;
    }

    public bool Ready { get { return ready; } }

    float Rand(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
    float HalfW { get { return director.DriftHalfW; } }
    float HalfH { get { return director.DriftHalfH; } }

    public int ActiveCount
    {
        get { int n = 0; foreach (var r in Rocks) if (r.active) n++; return n; }
    }

    // Rocks whose art overlaps the view right now.
    public int VisibleCount
    {
        get
        {
            int n = 0;
            foreach (var r in Rocks)
                if (r.active && Mathf.Abs(r.piece.x) < HalfW + Reach(r) && Mathf.Abs(r.piece.y) < HalfH + Reach(r)) n++;
            return n;
        }
    }

    public int LivePuffs
    {
        get { int n = 0; for (int i = 0; i < PuffOwner.Length; i++) if (PuffOwner[i] >= 0) n++; return n; }
    }

    public static float Reach(Rock r) { return r.piece.size * SpaceDirector.AsteroidArtFill * 0.5f; }

    // ------------------------------------------------------------- spawn --

    // Which way the next rock crosses: toward the side with fewer rocks in flight (random on a tie),
    // so left-to-right and right-to-left are both always in the sky.
    int FreshDirection()
    {
        int right = 0, left = 0;
        foreach (var r in Rocks) if (r.active) { if (r.heading < 90f) right++; else left++; }
        if (right == left) return rng.Next(2) == 0 ? 1 : -1;
        return right < left ? 1 : -1;
    }

    float PixelsPerUnit()
    {
        float h = SpaceDirector.AsteroidPixelHeightOverride;
        if (h <= 0f)
        {
            var cam = Camera.main;
            h = cam != null ? cam.pixelHeight : 2532f;
        }
        return h / Mathf.Max(0.01f, 2f * HalfH);
    }

    // The biggest copy that is minified no more than MaxMinify (copies double,
    // so it is magnified at most 2 / MaxMinify = 1.25x): Codex's 512 original
    // once that fits, else the 256 / 128 / 64 / 32 px copies.
    public static int LevelFor(float drawnPx)
    {
        if (512f <= drawnPx * MaxMinify) return -1;
        for (int k = 0; k < Levels; k++)
            if (LevelPx[k] <= drawnPx * MaxMinify) return k;
        return Levels - 1;
    }

    bool Spawn(bool entering)
    {
        Rock r = null;
        int slot = -1;
        for (int i = 0; i < Rocks.Count; i++) if (!Rocks[i].active) { r = Rocks[i]; slot = i; break; }
        if (r == null) return false;

        // Size first (continuous, skewed small), then the depth it implies.
        float u = (float)rng.NextDouble();
        float m = Mathf.Lerp(SpaceDirector.AsteroidSizeMin, SpaceDirector.AsteroidSizeMax,
                             Mathf.Pow(u, SpaceDirector.AsteroidSizeSkew));
        float cap = SpaceDirector.AsteroidMaxScreenShare * 2f * HalfW / SpaceDirector.AsteroidArtFill /
                    SpaceDirector.AsteroidBaseSize;
        m = Mathf.Max(SpaceDirector.AsteroidSizeMin, Mathf.Min(m, cap));
        float sizeT = Mathf.InverseLerp(SpaceDirector.AsteroidSizeMin, SpaceDirector.AsteroidSizeMax, m);
        int tier = Mathf.Clamp(Mathf.FloorToInt(sizeT * 4f + Rand(-0.75f, 0.75f)), 0, SpaceDirector.Tiers.Length - 1);
        float size = SpaceDirector.AsteroidBaseSize * m;

        // Which way it crosses (left -> right is heading 0, right -> left 180): never up or down.
        int dir = FreshDirection();
        float heading = dir > 0 ? 0f : 180f;

        // Now and then fated to meet another rock or a planet at its depth (it takes its target's depth).
        int fate = FateNone;
        Rock aimRock = null;
        BackdropPiece aimPlanet = null;
        if (entering && SpaceDirector.EventsOn)
        {
            double roll = rng.NextDouble();
            if (roll < SpaceDirector.RockCollideChance) aimRock = PickAimRock(dir, slot);
            else if (roll < SpaceDirector.RockCollideChance + SpaceDirector.PlanetImpactChance) aimPlanet = PickAimPlanet(dir);
            // (the event clock paces the meetings: a spawn is only fated when one is due and none is under way; the
            // picks above still draw from the stream, so the field's seeded sequence is unchanged)
            if (eventIn > 3f || AnyFated()) { aimRock = null; aimPlanet = null; }
            if (aimRock != null) { fate = FateRock; tier = aimRock.piece.tier; }
            else if (aimPlanet != null) { fate = FatePlanet; tier = Mathf.Clamp(aimPlanet.tier, 0, SpaceDirector.Tiers.Length - 1); }
        }
        float reach = size * SpaceDirector.AsteroidArtFill * 0.5f;
        string layer = SpaceDirector.LayerOf(tier, false);

        float speed = Mathf.Clamp(Mathf.Lerp(SpaceDirector.AsteroidSpeedSmall, SpaceDirector.AsteroidSpeedBig, sizeT) *
                                  Rand(0.85f, 1.15f) * SpaceDirector.AsteroidDepthSpeed[tier],
                                  SpaceDirector.AsteroidSpeedMin, SpaceDirector.AsteroidSpeedMax);
        float vx = dir * speed, vy = 0f;

        // Where: across the edge it crosses in from (just outside the view), or (the opening field) anywhere in
        // view. A fated rock starts on its target's line. Clear of the planetoids and rocks at its depth.
        float x = 0f, y = 0f;
        bool placed = false;
        for (int attempt = 0; attempt < 4 && !placed; attempt++)
        {
            y = Rand(-HalfH * 0.75f, HalfH * 0.85f);
            if (fate == FateRock) y = aimRock.baseY + Rand(-0.3f, 0.3f);
            else if (fate == FatePlanet) y = aimPlanet.y + Rand(-0.3f, 0.3f);
            if (entering) x = -dir * (HalfW + reach + SpaceDirector.AsteroidEnterMargin);
            else x = Rand(-HalfW + reach * 0.5f, HalfW - reach * 0.5f);
            placed = Clear(x, y, reach, tier, slot, fate) && director.StoryClearPath(x, y, reach, vx);   // (its whole crossing: SpaceSites)
        }
        if (!placed) { SpawnRejects++; return false; }

        var p = pool.items[slot];
        p.Show(true);
        p.age = 0f;
        r.active = true;
        r.art = rng.Next(ArtKinds);
        r.strip = IsStripArt(r.art) ? SpaceRockTypes.All[r.art - CrackedArts].Frames : null;
        if (r.strip == null) r.art %= CrackedArts;      // (strip art missing: a cracked rock instead)
        r.sizeMul = m;
        r.sizeT = sizeT;
        r.ppu = PixelsPerUnit();
        r.level = LevelFor(size * r.ppu);
        if (r.level < 0 && r.strip == null && (originals == null || originals[r.art] == null)) r.level = 0;
        Sprite rockSprite, crackSprite = null;
        if (r.strip != null)
        {
            r.stripPhase = Rand(0f, SpaceRockTypes.BlinkFrames / SpaceRockTypes.BlinkFps);
            p.age = 0f;
            r.frame = StripFrame(r);
            rockSprite = r.strip[r.frame];
        }
        else
        {
            rockSprite = r.level < 0 ? originals[r.art] : rockLevels[r.art][r.level];
            crackSprite = crackLevels[r.art][Mathf.Max(0, r.level)];
        }
        p.sr.sharedMaterial = pool.items[0].sr.sharedMaterial;
        p.sr.sprite = rockSprite;
        float w = rockSprite.bounds.size.x;
        p.size = size;
        float k = size / Mathf.Max(1e-4f, w);
        p.root.localScale = new Vector3(k, k, 1f);
        p.kind = SpaceDirector.Planetoid;
        p.tier = tier;
        p.rate = 0f;            // no parallax scroll: the rocks never travel down with the backdrop
        p.vx = vx;
        p.vy = vy;
        p.x = r.baseX = x;
        p.y = r.baseY = y;
        r.heading = heading;
        r.speed = speed;
        r.id = ++nextId;
        r.fate = fate;
        r.aimRock = aimRock;
        r.aimId = aimRock != null ? aimRock.id : 0;
        r.aimPlanet = aimPlanet;
        r.aimAge = aimPlanet != null ? aimPlanet.age : 0f;
        r.kickVy = 0f;
        r.grace = 0f;
        if (fate == FateRock) RockFates++; else if (fate == FatePlanet) PlanetFates++;
        r.spin = Mathf.Clamp(Mathf.Lerp(SpaceDirector.AsteroidSpinMax, SpaceDirector.AsteroidSpinMin, sizeT) *
                             Rand(0.85f, 1.15f), SpaceDirector.AsteroidSpinMin, SpaceDirector.AsteroidSpinMax) *
                 (rng.Next(2) == 0 ? -1f : 1f);
        r.rot = Rand(0f, 360f);
        r.swayAmp = Mathf.Lerp(SpaceDirector.AsteroidSwayMax, SpaceDirector.AsteroidSwayMin, sizeT);
        r.swayRate = Rand(0.8f, 1.5f);                 // rad/s
        r.swayPhase = Rand(0f, 6.283f);
        p.color = director.DriftLit(tier);
        r.light = SpaceDirector.Tiers[tier].light;

        int baseOrder = director.DriftSpec.Order(layer);
        r.order = baseOrder + SpaceDirector.RockOrder;
        p.sr.sortingOrder = r.order;
        r.crack.sortingOrder = baseOrder + SpaceDirector.CrackOrder;
        if (crackSprite != null)
        {
            r.crack.sprite = crackSprite;
            float ck = w / Mathf.Max(1e-4f, crackSprite.bounds.size.x);
            r.crack.transform.localScale = new Vector3(ck, ck, 1f);
            r.crack.enabled = true;
        }
        else r.crack.enabled = false;           // (a strip rock's glow is in its own frames)
        r.crackLevel = 0f;
        foreach (var s in r.sparks) { s.enabled = false; s.sortingOrder = baseOrder + SpaceDirector.SparkOrder; }

        r.pattern = rng.Next(3);
        r.blinkPeriod = SpaceDirector.AsteroidBlinkPeriods[r.pattern] * Mathf.Lerp(0.85f, 1.3f, sizeT) * Rand(0.9f, 1.1f);
        r.blinkPhase = Rand(0f, 1f);
        r.blinkSeed = Rand(0f, 1f);
        r.spots = 1 + rng.Next(3);
        r.emitEvery = Mathf.Lerp(SpaceDirector.PuffEmitSmall, SpaceDirector.PuffEmitBig, sizeT);
        r.puffLife = Mathf.Lerp(SpaceDirector.PuffLifeSmall, SpaceDirector.PuffLifeBig, sizeT);
        r.emitIn = Rand(0f, r.emitEvery);
        r.livePuffs = 0;      // (a broken rock's last puffs may still be in the air: counted back in below)
        for (int i = 0; i < PuffOwner.Length; i++) if (PuffOwner[i] == slot) r.livePuffs++;
        r.sparkPace = Mathf.Lerp(0.8f, 1.3f, sizeT);
        r.sparkIn = Rand(0.3f, SpaceDirector.AsteroidSparkMax) * r.sparkPace;
        r.sparkAge = -1f;
        r.maxHealth = SpaceDirector.RockHitsFor(sizeT);
        r.health = r.maxHealth;
        r.flash = 0f;
        Spawned++;
        Pose(r, 0f);
        Paint(r);
        return true;
    }

    // A rock at this depth to run into: in view, and ahead of a rock that enters on the `dir` side (it will cross
    // the whole view toward it). Null when none is suitable.
    Rock PickAimRock(int dir, int self)
    {
        Rock best = null;
        int n = 0;
        for (int i = 0; i < Rocks.Count; i++)
        {
            var o = Rocks[i];
            if (i == self || !o.active || o.fate != FateNone) continue;
            if (Mathf.Abs(o.baseX) > HalfW * 0.7f || Mathf.Abs(o.baseY) > HalfH * 0.8f) continue;
            if (o.piece.vx * dir > 0f && o.speed >= SpaceDirector.AsteroidSpeedMax * 0.5f) continue;   // fleeing ahead of it
            if (rng.Next(++n) == 0) best = o;                     // reservoir pick
        }
        return best;
    }

    // A planet / planetoid in view to fly into.
    BackdropPiece PickAimPlanet(int dir)
    {
        BackdropPiece best = null;
        int n = 0;
        for (int g = 0; g < 2; g++)
        {
            var bodies = g == 0 ? director.DriftPlanets : director.DriftPlanetoids;
            if (bodies == null) continue;
            foreach (var b in bodies.items)
            {
                if (!b.active || b.parent != null) continue;
                if (Mathf.Abs(b.x) > HalfW * 0.8f || Mathf.Abs(b.y) > HalfH * 0.8f) continue;
                if (rng.Next(++n) == 0) best = b;
            }
        }
        return best;
    }

    // Would a rock at (x, y) sit clear of every station / planetoid and rock?
    // (At spawn every body counts; in flight only its own depth, see Steer.)
    bool Clear(float x, float y, float reach, int tier, int self, int fate)
    {
        if (!director.StoryClearAt(x, y, reach)) return false;
        if (fate != FatePlanet && !ClearOf(director.DriftPlanetoids, x, y, reach)) return false;
        for (int i = 0; i < Rocks.Count; i++)
        {
            var o = Rocks[i];
            if (i == self || !o.active) continue;
            float dx = x - o.piece.x, dy = y - o.piece.y, min = reach + Reach(o) + SpaceDirector.AsteroidClearance;
            if (dx * dx + dy * dy < min * min) return false;
        }
        return true;
    }

    bool ClearOf(BackdropPool bodies, float x, float y, float reach)
    {
        if (bodies == null) return true;
        foreach (var b in bodies.items)
        {
            if (!b.active || b.parent != null) continue;
            float dx = x - b.x, dy = y - b.y, min = reach + director.DriftReach(b) + SpaceDirector.AsteroidClearance;
            if (dx * dx + dy * dy < min * min) return false;
        }
        return true;
    }

    // The rock leaves the sky at once (its puffs stay: Retire would clear them) and frees its slot.
    void Consume(Rock r)
    {
        r.active = false;
        r.fate = FateNone;
        r.crack.enabled = false;
        foreach (var sp in r.sparks) sp.enabled = false;
        r.sparkAge = -1f;
        r.piece.Show(false);
    }

    Vector3 WorldAt(float x, float y) { return pool.items[0].root.parent.TransformPoint(new Vector3(x, y, 0f)); }

    // ---- decorative events: pure scenery, no score, no ship contact ----

    float EvRand(float a, float b) { return a + (float)evRng.NextDouble() * (b - a); }

    // A contact happened: the event clock restarts (the next deliberate meeting is EventGapMin..Max away).
    void EventDone()
    {
        Events++;
        eventIn = EvRand(SpaceDirector.EventGapMin, SpaceDirector.EventGapMax);
    }

    static float Mass(Rock r) { float s = r.piece.size; return s * s; }

    // A rock's horizontal travel after a bounce or deflection: kept inside the field's speed band, its heading following it.
    static void SetTravel(Rock r, float vx, float away)
    {
        float s = Mathf.Clamp(Mathf.Abs(vx), SpaceDirector.BounceSpeedMin, SpaceDirector.AsteroidSpeedMax);
        float sign = Mathf.Abs(vx) > 1e-3f ? Mathf.Sign(vx) : (away >= 0f ? 1f : -1f);
        r.piece.vx = sign * s;
        r.speed = s;
        r.heading = sign > 0f ? 0f : 180f;
    }

    // A tumble change, kept in the field's spin band (a big rock is nudged less).
    void Nudge(Rock r, float scale)
    {
        float kick = SpaceDirector.BounceSpinKick * scale * (1f - 0.6f * r.sizeT) * Rand(0.5f, 1f) * (rng.Next(2) == 0 ? -1f : 1f);
        float s = r.spin + kick;
        float mag = Mathf.Clamp(Mathf.Abs(s), SpaceDirector.AsteroidSpinMin, SpaceDirector.AsteroidSpinMax);
        r.spin = (s >= 0f ? 1f : -1f) * mag;
    }

    // Two rocks of one depth band meet. Alike sizes bounce off each other; unalike, the smaller shatters and the bigger
    // is only shaken (a flash, a hit point, a spin nudge).
    public void Collide(Rock a, Rock b)
    {
        if (!a.active || !b.active) return;
        RockCollisions++;
        EventDone();
        Rock small = a.sizeT <= b.sizeT ? a : b, big = small == a ? b : a;
        float dx = small.piece.x - big.piece.x, dy = small.piece.y - big.piece.y, d = Mathf.Sqrt(dx * dx + dy * dy);
        float nx = d > 1e-4f ? dx / d : (small.piece.vx <= 0f ? 1f : -1f), ny = d > 1e-4f ? dy / d : 0f;   // big -> small
        float cx = big.piece.x + nx * Reach(big), cy = big.piece.y + ny * Reach(big);       // the contact point
        if (small.fate == FateRock && small.aimRock == big) small.fate = FateNone;
        if (big.fate == FateRock && big.aimRock == small) big.fate = FateNone;
        if (Mathf.Abs(a.sizeT - b.sizeT) < SpaceDirector.AlikeSizeT) { Bounce(big, small, nx, ny, d, cx, cy); return; }
        Shatter(small, cx, cy, nx, ny, big.piece.vx);
        big.health = Mathf.Max(1f, big.health - 1f);   // shaken: a hit point, a flash, a spark, a puff (it never bursts)
        big.flash = SpaceDirector.RockHitFlash;
        big.sparkIn = 0f;
        big.emitIn = 0f;
        Nudge(big, 0.3f);
    }

    // A glancing bounce: momentum traded along the travel (restitution BounceRestitution), a vertical kick apart, a spin
    // change each, a puff of dust and a small flash at the contact. `n` points from a to b.
    void Bounce(Rock a, Rock b, float nx, float ny, float d, float cx, float cy)
    {
        Bounces++;
        float ma = Mass(a), mb = Mass(b), m = ma + mb, e = SpaceDirector.BounceRestitution;
        float va = a.piece.vx, vb = b.piece.vx;
        float va2 = (ma * va + mb * vb + mb * e * (vb - va)) / m;
        float vb2 = (ma * va + mb * vb + ma * e * (va - vb)) / m;
        SetTravel(a, va2, -nx);
        SetTravel(b, vb2, nx);
        // apart vertically (the lower one down, the higher up; level: by the contact normal), the lighter one more
        float side = Mathf.Abs(ny) > 0.05f ? Mathf.Sign(ny) : (b.baseY >= a.baseY ? 1f : -1f);
        b.kickVy = side * SpaceDirector.BounceKick * 2f * ma / m;
        a.kickVy = -side * SpaceDirector.BounceKick * 2f * mb / m;
        // out of each other at once (the overlap shared by mass)
        float min = (Reach(a) + Reach(b)) * SpaceDirector.CollideShare + 0.02f;
        if (d < min)
        {
            float push = min - d, pa = push * mb / m, pb = push * ma / m;
            a.baseX -= nx * pa; a.baseY -= ny * pa; a.piece.x -= nx * pa; a.piece.y -= ny * pa;
            b.baseX += nx * pb; b.baseY += ny * pb; b.piece.x += nx * pb; b.piece.y += ny * pb;
        }
        Nudge(a, 1f);
        Nudge(b, 1f);
        Flash(cx, cy, Mathf.Min(a.piece.size, b.piece.size) * 0.6f, b);
        int ia = Rocks.IndexOf(a), ib = Rocks.IndexOf(b);
        EmitPuff(a, ia, cx, cy, -nx * 0.08f + a.piece.vx * 0.3f, -ny * 0.08f + 0.04f, 0f);
        EmitPuff(b, ib, cx, cy, nx * 0.08f + b.piece.vx * 0.3f, ny * 0.08f - 0.04f, 0f);
    }

    // A rock breaks up at (cx, cy): a flash on the contact, FragsMin..Max pixel fragments flung out of it (they keep some of
    // its travel and the other body's: `carry`), a little dust. Its slot is freed; its smoke stays in the air.
    void Shatter(Rock r, float cx, float cy, float nx, float ny, float carry)
    {
        if (!r.active) return;
        Shatters++;
        int index = Rocks.IndexOf(r);
        Flash(cx, cy, r.piece.size, r);
        int n = SpaceDirector.FragsMin + rng.Next(SpaceDirector.FragsMax - SpaceDirector.FragsMin + 1);
        float baseVx = Mathf.Lerp(r.piece.vx, carry, 0.4f) * SpaceDirector.FragInherit;
        for (int k = 0; k < n; k++)
        {
            // fanned out away from the contact (n points at the rock), some sideways
            float ang = Mathf.Atan2(ny, nx) + Rand(-1.5f, 1.5f), sp = Rand(SpaceDirector.FragSpeedMin, SpaceDirector.FragSpeedMax);
            float ox = Rand(-0.3f, 0.3f) * Reach(r), oy = Rand(-0.3f, 0.3f) * Reach(r);
            Fragment(r, r.piece.x + ox, r.piece.y + oy, baseVx + Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp);
        }
        for (int k = 0; k < 3; k++)
        {
            float ang = Rand(0f, 6.283f), sp = Rand(SpaceDirector.DebrisSpeedMin, SpaceDirector.DebrisSpeedMax) * 0.5f;
            EmitPuff(r, index, Mathf.Lerp(r.piece.x, cx, 0.5f), Mathf.Lerp(r.piece.y, cy, 0.5f),
                     baseVx + Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp, 0f);
        }
        Consume(r);
    }

    // A rock flies into a prop -- a story site part or a landmark part (disc: x, y, art radius). The prop never moves or
    // changes; on its edge a flash, dust and chips. A small rock shatters there, a big one deflects: it turns back the way
    // it came, kicked off the prop's face, and backs off (PropGrace) before the keep-out backstop holds it again.
    public void PropImpact(Rock r, Vector3 disc)
    {
        if (!r.active) return;
        PropImpacts++;
        EventDone();
        float dx = r.piece.x - disc.x, dy = r.piece.y - disc.y, d = Mathf.Sqrt(dx * dx + dy * dy);
        float nx = d > 1e-4f ? dx / d : -Mathf.Sign(r.piece.vx), ny = d > 1e-4f ? dy / d : 0f;     // prop -> rock
        float cx = disc.x + nx * disc.z, cy = disc.y + ny * disc.z;
        r.fate = FateNone;
        if (r.sizeT < SpaceDirector.ShatterBelow) { Shatter(r, cx, cy, nx, ny, 0f); return; }
        Deflect(r, nx, ny, cx, cy, 0f);
    }

    // A big rock glances off something that does not give (a prop, the clump): it turns back the way it came, kicked off
    // the face (n: from the body to the rock), a flash, chips and dust there; `bodyVx` is the body's own travel.
    void Deflect(Rock r, float nx, float ny, float cx, float cy, float bodyVx)
    {
        Deflects++;
        Flash(cx, cy, r.piece.size * 0.8f, r);
        SetTravel(r, bodyVx - (r.piece.vx - bodyVx) * SpaceDirector.BounceRestitution, nx);
        r.kickVy = (Mathf.Abs(ny) > 0.05f ? Mathf.Sign(ny) : (rng.Next(2) == 0 ? 1f : -1f)) * SpaceDirector.BounceKick;
        r.grace = SpaceDirector.PropGrace;
        r.flash = SpaceDirector.RockHitFlash;
        Nudge(r, 1f);
        int index = Rocks.IndexOf(r);
        for (int k = 0; k < 2; k++)
        {
            float ang = Mathf.Atan2(ny, nx) + Rand(-1.1f, 1.1f), sp = Rand(SpaceDirector.FragSpeedMin, SpaceDirector.FragSpeedMax);
            Fragment(r, cx, cy, Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp);
            EmitPuff(r, index, cx, cy, Mathf.Cos(ang) * sp * 0.5f, Mathf.Sin(ang) * sp * 0.5f, 0f);
        }
    }

    // A rock runs into the belt clump: it shatters on the clump's face; the clump only flashes (it is the big one).
    public void HitClump(Rock r)
    {
        if (!r.active || clump == null || !clump.Active) return;
        ClumpHits++;
        EventDone();
        float dx = r.piece.x - clump.X, dy = r.piece.y - clump.Y, d = Mathf.Sqrt(dx * dx + dy * dy);
        float nx = d > 1e-4f ? dx / d : -Mathf.Sign(r.piece.vx), ny = d > 1e-4f ? dy / d : 0f;
        float cx = clump.X + nx * clump.Reach, cy = clump.Y + ny * clump.Reach;
        r.fate = FateNone;
        clump.Struck();
        // (the steering keeps the big ones off it; one that still arrives glances off rather than breaking on a smaller body)
        if (r.sizeT >= SpaceDirector.ShatterBelow)     // (as every other contact: by sizeT, the size the fates are lined up by)
        {
            Deflect(r, nx, ny, cx, cy, clump.Vx);
            r.grace = 0f;
            float out_ = (clump.Reach + Reach(r)) * SpaceDirector.CollideShare + 0.02f - d;     // out of it at once
            if (out_ > 0f) { r.baseX += nx * out_; r.baseY += ny * out_; r.piece.x += nx * out_; r.piece.y += ny * out_; }
            return;
        }
        Shatter(r, cx, cy, nx, ny, clump.Vx);
    }

    // A rock flies into a planet / planetoid: a flash on its surface where it touched, a plume, a crater glow, chips; the
    // rock breaks up there.
    public void Impact(Rock r, BackdropPiece planet)
    {
        if (!r.active) return;
        PlanetImpacts++;
        EventDone();
        float dx = r.piece.x - planet.x, dy = r.piece.y - planet.y;
        float d = Mathf.Sqrt(dx * dx + dy * dy);
        float nx = d > 1e-4f ? dx / d : -Mathf.Sign(r.piece.vx), ny = d > 1e-4f ? dy / d : 0f;
        float radius = planet.size * SpaceDirector.PlanetRadiusShare;
        float cx = planet.x + nx * radius, cy = planet.y + ny * radius;     // the contact point on the surface
        int index = Rocks.IndexOf(r);
        Flash(cx, cy, r.piece.size, r);
        for (int k = 0; k < SpaceDirector.PlumePuffs; k++)
        {
            // a plume leaving the surface along its normal, fanned out; it rides the planet's own scroll
            float ang = Mathf.Atan2(ny, nx) + Rand(-0.9f, 0.9f), sp = Rand(SpaceDirector.DebrisSpeedMin, SpaceDirector.DebrisSpeedMax);
            EmitPuff(r, index, cx, cy, Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp, planet.rate);
        }
        for (int k = 0; k < SpaceDirector.FragsMin; k++)
        {
            float ang = Mathf.Atan2(ny, nx) + Rand(-1.2f, 1.2f), sp = Rand(SpaceDirector.FragSpeedMin, SpaceDirector.FragSpeedMax);
            Fragment(r, cx, cy, Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp);
        }
        StartMark(planet, cx - planet.x, cy - planet.y, r.piece.size * SpaceDirector.MarkPerSize);
        Consume(r);
    }

    // ---- the pooled fragments and flashes ----

    // Four 8 x 8 pixel shards in the backdrop's hand (three tones, lit from the upper left), cut into sprites ONCE and drawn
    // point-sampled, so they stay hard-edged pixels at any size. They never turn (a turn would smear the pixels): they
    // tumble by flipping (FragFlipSeconds).
    static readonly string[] FragArt =
    {
        "........" + "...12..." + "..1223.." + ".12223.." + ".22233.." + "..2333.." + "...33..." + "........",
        "........" + ".12....." + ".122...." + "..223..." + "...233.." + "....33.." + "........" + "........",
        "........" + "..112..." + ".12223.." + ".12223.." + "..2233.." + "...3...." + "........" + "........",
        "........" + "........" + "...12..." + "..1223.." + "...23..." + "........" + "........" + "........",
    };

    void BuildFragments(Transform holder)
    {
        int t = SpaceDirector.FragTexels, n = SpaceDirector.FragShapes;
        fragTex = new Texture2D(t * n, t, TextureFormat.RGBA32, false) { name = "SpaceRockFragments", filterMode = FilterMode.Point,
                                                                       wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[t * n * t];
        for (int s = 0; s < n; s++)
            for (int y = 0; y < t; y++)
                for (int x = 0; x < t; x++)
                {
                    char c = FragArt[s][y * t + x];
                    // rows are written top-down, the texture is bottom-up
                    px[(t - 1 - y) * t * n + s * t + x] = c == '.' ? new Color32(0, 0, 0, 0) : SpaceDirector.FragTones[c - '1'];
                }
        fragTex.SetPixels32(px);
        fragTex.Apply(false, false);
        for (int s = 0; s < n; s++)
        {
            fragSprites[s] = Sprite.Create(fragTex, new Rect(s * t, 0, t, t), new Vector2(0.5f, 0.5f), t, 0, SpriteMeshType.FullRect);
            fragSprites[s].name = "rockfrag_0" + s;
        }
        var mat = pool.items[0].sr.sharedMaterial;
        for (int i = 0; i < Frags.Length; i++)
        {
            var go = new GameObject("fragment");
            go.transform.SetParent(holder, false);
            Frags[i] = go.AddComponent<SpriteRenderer>();
            if (mat != null) Frags[i].sharedMaterial = mat;
            Frags[i].enabled = false;
        }
    }

    // One fragment of rock `r` at (x, y) flying at (vx, vy); false when the pool is full (it is simply not drawn).
    bool Fragment(Rock r, float x, float y, float vx, float vy)
    {
        int slot = -1;
        for (int i = 0; i < fragLive.Length; i++) if (!fragLive[i]) { slot = i; break; }
        if (slot < 0 || fragSprites[0] == null) return false;
        fragLive[slot] = true;
        FragAge[slot] = 0f;
        fragLife[slot] = Rand(SpaceDirector.FragLifeMin, SpaceDirector.FragLifeMax);
        fragX[slot] = x; fragY[slot] = y;
        fragVx[slot] = vx; fragVy[slot] = vy;
        fragW[slot] = Mathf.Clamp(r.piece.size * SpaceDirector.FragPerSize * Rand(0.75f, 1.15f), SpaceDirector.FragSizeMin,
                                  SpaceDirector.FragSizeMax);
        fragFlip[slot] = Rand(0f, SpaceDirector.FragFlipSeconds);
        fragFlipStep[slot] = rng.Next(4);
        Color c = r.piece.color;
        c.a = SpaceDirector.DriftHaze;
        fragTint[slot] = c;
        var sr = Frags[slot];
        sr.sprite = fragSprites[rng.Next(fragSprites.Length)];
        sr.sortingOrder = r.order - SpaceDirector.RockOrder + SpaceDirector.FragOrder;
        sr.enabled = true;
        FragsSpawned++;
        return true;
    }

    // A short hard flash at (x, y): the spark pop then its core, additive, warm white; `size` is the body it lights.
    void Flash(float x, float y, float size, Rock r)
    {
        int slot = -1;
        for (int i = 0; i < flashLive.Length; i++) if (!flashLive[i]) { slot = i; break; }
        if (slot < 0) return;
        flashLive[slot] = true;
        FlashAge[slot] = 0f;
        flashW[slot] = Mathf.Clamp(size * SpaceDirector.FlashPerSize, SpaceDirector.FlashSizeMin, SpaceDirector.FlashSizeMax);
        var sr = Flashes[slot];
        sr.transform.localPosition = new Vector3(x, y, 0f);
        sr.sortingOrder = r.order - SpaceDirector.RockOrder + SpaceDirector.FlashOrder;
        sr.enabled = true;
        PaintFlash(slot);
    }

    void PaintFlash(int i)
    {
        var sr = Flashes[i];
        float f = FlashAge[i] / SpaceDirector.FlashLife;
        bool pop = f < 0.45f;
        sr.sprite = sparkSprites[pop ? 0 : 1];
        float w = pop ? flashW[i] : flashW[i] * 0.6f;
        float k = w / Mathf.Max(1e-4f, sr.sprite.bounds.size.x);
        sr.transform.localScale = new Vector3(k, k, 1f);
        Color c = SpaceDirector.FlashTint;
        c.a = (pop ? 1f : 0.55f) * director.DriftAlpha;
        sr.color = c;
    }

    void TickFx(float dt)
    {
        float alpha = director.DriftAlpha;
        float drag = Mathf.Max(0f, 1f - SpaceDirector.FragDrag * dt);
        for (int i = 0; i < fragLive.Length; i++)
        {
            if (!fragLive[i]) continue;
            var sr = Frags[i];
            FragAge[i] += dt;
            float f = FragAge[i] / fragLife[i];
            if (f >= 1f) { fragLive[i] = false; sr.enabled = false; continue; }
            fragVx[i] *= drag;
            fragVy[i] *= drag;
            fragX[i] += fragVx[i] * dt;
            fragY[i] += fragVy[i] * dt;
            fragFlip[i] -= dt;
            if (fragFlip[i] <= 0f) { fragFlip[i] += SpaceDirector.FragFlipSeconds; fragFlipStep[i] = (fragFlipStep[i] + 1) & 3; }
            sr.flipX = (fragFlipStep[i] & 1) != 0;
            sr.flipY = (fragFlipStep[i] & 2) != 0;
            float k = fragW[i] / Mathf.Max(1e-4f, sr.sprite.bounds.size.x);
            var tr = sr.transform;
            tr.localPosition = new Vector3(fragX[i], fragY[i], 0f);
            tr.localScale = new Vector3(k, k, 1f);
            Color c = fragTint[i];
            c.a *= (f < 0.5f ? 1f : f < 0.75f ? 0.65f : f < 0.9f ? 0.4f : 0.2f) * alpha;     // stepped fade
            sr.color = c;
        }
        for (int i = 0; i < flashLive.Length; i++)
        {
            if (!flashLive[i]) continue;
            FlashAge[i] += dt;
            if (FlashAge[i] >= SpaceDirector.FlashLife) { flashLive[i] = false; Flashes[i].enabled = false; continue; }
            PaintFlash(i);
        }
    }

    // ---- the event clock: now and then one rock is lined up with something ahead of it ----

    bool AnyFated()
    {
        for (int i = 0; i < Rocks.Count; i++) if (Rocks[i].active && Rocks[i].fate != FateNone) return true;
        return false;
    }

    void TickEvents(float dt)
    {
        if (dt <= 0f || !SpaceDirector.EventsOn) return;
        eventIn -= dt;
        // look ahead: a meeting is lined up to land when the clock runs out (Reachable: no sooner than eventIn), so contacts come
        // EventGapMin..Max apart, not gap + search + meeting. One deliberate meeting at a time; the contact restarts the clock.
        if (eventIn > SpaceDirector.EventMeetMax || AnyFated()) return;
        int first = evRng.Next(4);
        for (int k = 0; k < 4; k++)
        {
            int kind = (first + k) & 3;
            if (kind == 0 ? LineUpRocks() : kind == 1 ? LineUpProp() : kind == 2 ? LineUpClump() : LineUpPlanet()) return;
        }
    }

    // How long until a rock at x moving at vx reaches a body at bx moving at bvx, to within `contact` (s; < 0: never).
    static float MeetIn(float x, float vx, float bx, float bvx, float contact)
    {
        float dx = bx - x, closing = (vx - bvx) * Mathf.Sign(dx);
        if (closing < 0.05f) return -1f;
        float gap = Mathf.Abs(dx) - contact;
        return gap <= 0f ? -1f : gap / closing;
    }

    bool Reachable(Rock r, float t, float targetY)
    {
        return t >= Mathf.Max(SpaceDirector.EventMeetMin, eventIn) && t <= SpaceDirector.EventMeetMax &&
               Mathf.Abs(targetY - r.baseY) <= SpaceDirector.AimSpeed * t * 0.8f &&
               Mathf.Abs(r.piece.x + r.piece.vx * t) < HalfW - 0.2f && Mathf.Abs(targetY) < HalfH * 0.85f;
    }

    bool LineUpRocks()
    {
        Rock bestA = null, bestB = null;
        int n = 0;
        for (int i = 0; i < Rocks.Count; i++)
        {
            var a = Rocks[i];
            if (!a.active || a.fate != FateNone) continue;
            for (int j = 0; j < Rocks.Count; j++)
            {
                var b = Rocks[j];
                if (j == i || !b.active || b.fate != FateNone || Band(a.piece.tier) != Band(b.piece.tier)) continue;
                if (a.sizeT > b.sizeT + 1e-4f) continue;               // the smaller (or either, alike) does the aiming
                float t = MeetIn(a.piece.x, a.piece.vx, b.piece.x, b.piece.vx, (Reach(a) + Reach(b)) * SpaceDirector.CollideShare);
                if (t < 0f || !Reachable(a, t, b.baseY)) continue;
                if (evRng.Next(++n) == 0) { bestA = a; bestB = b; }
            }
        }
        if (bestA == null) return false;
        bestA.fate = FateRock; bestA.aimRock = bestB; bestA.aimId = bestB.id;
        RockFates++;
        return true;
    }

    bool LineUpProp()
    {
        Rock best = null;
        int bestK = -1, n = 0;
        for (int i = 0; i < Rocks.Count; i++)
        {
            var r = Rocks[i];
            if (!r.active || r.fate != FateNone || r.grace > 0f) continue;
            for (int k = 0; k < propCount; k++)
            {
                float t = MeetIn(r.piece.x, r.piece.vx, props[k].x, 0f, props[k].z + Reach(r) * 0.35f);
                if (t < 0f || !Reachable(r, t, props[k].y)) continue;
                if (evRng.Next(++n) == 0) { best = r; bestK = k; }
            }
        }
        if (best == null) return false;
        best.fate = FateProp; best.aimPropX = props[bestK].x; best.aimPropY = props[bestK].y;
        PropFates++;
        return true;
    }

    bool LineUpClump()
    {
        if (clump == null || !clump.Active) return false;
        Rock best = null;
        int n = 0;
        for (int i = 0; i < Rocks.Count; i++)
        {
            var r = Rocks[i];
            if (!r.active || r.fate != FateNone || r.sizeT >= SpaceDirector.ShatterBelow || Band(r.piece.tier) != Band(clump.Tier)) continue;
            float t = MeetIn(r.piece.x, r.piece.vx, clump.X, clump.Vx, (clump.Reach + Reach(r)) * SpaceDirector.CollideShare);
            if (t < 0f || !Reachable(r, t, clump.Y)) continue;
            if (evRng.Next(++n) == 0) best = r;
        }
        if (best == null) return false;
        best.fate = FateClump;
        ClumpFates++;
        return true;
    }

    bool LineUpPlanet()
    {
        Rock best = null;
        BackdropPiece bestB = null;
        int n = 0;
        for (int g = 0; g < 2; g++)
        {
            var bodies = g == 0 ? director.DriftPlanets : director.DriftPlanetoids;
            if (bodies == null) continue;
            foreach (var b in bodies.items)
            {
                if (!b.active || b.parent != null || Mathf.Abs(b.y) > HalfH * 0.8f) continue;
                for (int i = 0; i < Rocks.Count; i++)
                {
                    var r = Rocks[i];
                    if (!r.active || r.fate != FateNone) continue;
                    if (g == 1 && Band(r.piece.tier) != Band(b.tier)) continue;     // a planetoid is struck at its own depth
                    float t = MeetIn(r.piece.x, r.piece.vx, b.x, 0f, b.size * SpaceDirector.PlanetRadiusShare + Reach(r) * 0.2f);
                    if (t < 0f || !Reachable(r, t, b.y)) continue;
                    if (evRng.Next(++n) == 0) { best = r; bestB = b; }
                }
            }
        }
        if (best == null) return false;
        best.fate = FatePlanet; best.aimPlanet = bestB; best.aimAge = bestB.age;
        PlanetFates++;
        return true;
    }

    // Two rocks of one band whose art has come together (or a rock and the clump) resolve at once: no pass-through.
    void Overlaps()
    {
        for (int i = 0; i < Rocks.Count; i++)
        {
            var a = Rocks[i];
            if (!a.active) continue;
            if (clump != null && clump.Active && Band(a.piece.tier) == Band(clump.Tier))
            {
                float cdx = a.piece.x - clump.X, cdy = a.piece.y - clump.Y, cmin = (clump.Reach + Reach(a)) * SpaceDirector.CollideShare;
                if (cdx * cdx + cdy * cdy < cmin * cmin) { HitClump(a); continue; }
            }
            for (int j = i + 1; j < Rocks.Count; j++)
            {
                var b = Rocks[j];
                if (!b.active || Band(a.piece.tier) != Band(b.piece.tier)) continue;
                float dx = a.piece.x - b.piece.x, dy = a.piece.y - b.piece.y, min = (Reach(a) + Reach(b)) * SpaceDirector.CollideShare;
                if (dx * dx + dy * dy < min * min) { Collide(a, b); if (!a.active) break; }
            }
        }
    }

    // Rocks of one band whose art overlaps right now (tests: none may stay so for more than a frame or two).
    public bool Overlapping(Rock a, Rock b)
    {
        if (!a.active || !b.active || Band(a.piece.tier) != Band(b.piece.tier)) return false;
        float dx = a.piece.x - b.piece.x, dy = a.piece.y - b.piece.y, min = (Reach(a) + Reach(b)) * SpaceDirector.CollideShare;
        return dx * dx + dy * dy < min * min;
    }

    void StartMark(BackdropPiece planet, float offX, float offY, float width)
    {
        int slot = -1;
        for (int i = 0; i < MarkPlanet.Length; i++) if (MarkPlanet[i] == null) { slot = i; break; }
        if (slot < 0) return;
        MarkPlanet[slot] = planet;
        markPlanetAge[slot] = planet.age;
        MarkAge[slot] = 0f;
        markOffX[slot] = offX;
        markOffY[slot] = offY;
        markW[slot] = Mathf.Max(SpaceDirector.MarkSizeMin, width);
        Marks[slot].sortingOrder = planet.sr.sortingOrder + SpaceDirector.MarkOrder;
        Marks[slot].enabled = true;
    }

    // The marks ride their planet, step-fade, and go when it is recycled or their time is up.
    void TickMarks(float dt)
    {
        float alpha = director.DriftAlpha;
        for (int i = 0; i < MarkPlanet.Length; i++)
        {
            var b = MarkPlanet[i];
            if (b == null) continue;
            MarkAge[i] += dt;
            var sr = Marks[i];
            if (!b.active || b.age < markPlanetAge[i] - 1e-4f || MarkAge[i] >= SpaceDirector.MarkLife)
            {
                MarkPlanet[i] = null;
                sr.enabled = false;
                continue;
            }
            markPlanetAge[i] = b.age;
            float f = MarkAge[i] / SpaceDirector.MarkLife;
            float k = markW[i] / Mathf.Max(1e-4f, sr.sprite.bounds.size.x) * (f < 0.15f ? 1.4f : 1f);
            sr.transform.localPosition = new Vector3(b.x + markOffX[i], b.y + markOffY[i], 0f);
            sr.transform.localScale = new Vector3(k, k, 1f);
            Color c = SpaceDirector.CrackTint;
            c.a = (f < 0.15f ? 1f : f < 0.5f ? 0.7f : f < 0.8f ? 0.4f : 0.2f) * alpha;      // stepped fade
            sr.color = c;
        }
    }

    // ------------------------------------------------------------- frame --

    public void Tick(float dt, float v)
    {
        if (!ready) return;
        if (dt > 0f)
        {
            propCount = director.PropDiscs(props);
            if (SpaceDirector.EventsOn) Overlaps();          // (last frame's contacts: nothing passes through)
        }
        for (int i = 0; i < Rocks.Count; i++)
        {
            var r = Rocks[i];
            if (!r.active) continue;
            var p = r.piece;
            if (dt > 0f) { Aim(r, dt); Steer(r, i, dt); }
            if (r.flash > 0f) r.flash = Mathf.Max(0f, r.flash - dt);
            p.age += dt;
            r.baseX += p.vx * dt;
            r.baseY += (p.vy + r.kickVy) * dt;     // (vy is zero: purely horizontal; a bounce's kick eases out)
            if (dt > 0f)
            {
                r.kickVy *= Mathf.Max(0f, 1f - SpaceDirector.KickDrag * dt);
                if (r.grace > 0f) r.grace -= dt;
                // never across a story site (SpaceSites) -- but a rock lined up with a prop, or backing off one it struck
                if (r.fate != FateProp && r.grace <= 0f) director.StoryResolve(r.baseX, ref r.baseY, Reach(r) + r.swayAmp);
            }
            r.rot += r.spin * dt;
            Pose(r, dt);
            if (dt > 0f && Meet(r)) continue;
            float out_ = Reach(r) + SpaceDirector.AsteroidLeaveMargin;
            if (Mathf.Abs(p.x) > HalfW + out_ || Mathf.Abs(p.y) > HalfH + out_) { Retire(r, i); continue; }
            Emit(r, i, dt);
            Sparks(r, dt);
            Paint(r);
        }
        TickPuffs(dt, v);
        TickMarks(dt);
        TickFx(dt);
        if (clump != null) clump.Tick(dt);
        TickEvents(dt);

        if (dt > 0f && !SpaceDirector.Quiet)
        {
            spawnIn -= dt;
            if (spawnIn <= 0f)
            {
                bool ok = ActiveCount >= SpaceDirector.AsteroidDensity || Spawn(true);
                spawnIn = ok ? Rand(SpaceDirector.AsteroidSpawnGapMin, SpaceDirector.AsteroidSpawnGapMax) : 0.4f;
            }
        }
    }

    // A fated rock slides vertically onto its target's line so the two meet (the target may be moving or
    // scrolling); it forgets the fate when the target is gone or was recycled for another.
    void Aim(Rock r, float dt)
    {
        float ty;
        if (r.fate == FateRock)
        {
            var o = r.aimRock;
            if (o == null || !o.active || o.id != r.aimId) { r.fate = FateNone; return; }
            ty = o.baseY;
        }
        else if (r.fate == FatePlanet)
        {
            var b = r.aimPlanet;
            if (b == null || !b.active || b.age < r.aimAge - 1e-4f) { r.fate = FateNone; return; }
            r.aimAge = b.age;
            ty = b.y;
        }
        else if (r.fate == FateProp)
        {
            // the prop scrolls and bobs with its sky: follow the disc nearest where it was last frame
            int k = NearestProp(r.aimPropX, r.aimPropY, 0.8f);
            if (k < 0 || r.piece.vx * (props[k].x - r.piece.x) <= 0f) { r.fate = FateNone; return; }   // gone, or passed
            r.aimPropX = props[k].x; r.aimPropY = props[k].y;
            ty = r.aimPropY;
        }
        else if (r.fate == FateClump)
        {
            if (clump == null || !clump.Active || r.piece.vx * (clump.X - r.piece.x) <= 0f) { r.fate = FateNone; return; }
            ty = clump.Y;
        }
        else return;
        float d = ty - r.baseY, step = SpaceDirector.AimSpeed * dt;
        r.baseY += Mathf.Clamp(d, -step, step);
    }

    int NearestProp(float x, float y, float within)
    {
        int best = -1;
        float bd = within * within;
        for (int k = 0; k < propCount; k++)
        {
            float dx = props[k].x - x, dy = props[k].y - y, d = dx * dx + dy * dy;
            if (d < bd) { bd = d; best = k; }
        }
        return best;
    }

    // Has a fated rock reached its target? Returns true when the rock was consumed.
    bool Meet(Rock r)
    {
        if (!SpaceDirector.EventsOn) return false;
        if (r.fate == FateProp)
        {
            // whichever prop it touches first (its art: the disc's radius), with a bit of its own reach
            for (int k = 0; k < propCount; k++)
            {
                float dx = r.piece.x - props[k].x, dy = r.piece.y - props[k].y, min = props[k].z + Reach(r) * 0.35f;
                if (dx * dx + dy * dy > min * min) continue;
                PropImpact(r, props[k]);
                return !r.active;
            }
            return false;
        }
        if (r.fate == FateClump)
        {
            if (clump == null || !clump.Active) return false;
            float dx = r.piece.x - clump.X, dy = r.piece.y - clump.Y, min = (clump.Reach + Reach(r)) * SpaceDirector.CollideShare;
            if (dx * dx + dy * dy > min * min) return false;
            HitClump(r);
            return true;
        }
        if (r.fate == FateRock)
        {
            var o = r.aimRock;
            if (o == null || !o.active || o.id != r.aimId) return false;
            float dx = r.piece.x - o.piece.x, dy = r.piece.y - o.piece.y;
            float min = (Reach(r) + Reach(o)) * SpaceDirector.CollideShare;
            if (dx * dx + dy * dy > min * min) return false;
            Collide(r, o);
            return !r.active;
        }
        if (r.fate == FatePlanet)
        {
            var b = r.aimPlanet;
            if (b == null || !b.active) return false;
            float dx = r.piece.x - b.x, dy = r.piece.y - b.y;
            float min = b.size * SpaceDirector.PlanetRadiusShare + Reach(r) * 0.2f;
            if (dx * dx + dy * dy > min * min) return false;
            Impact(r, b);
            return true;
        }
        return false;
    }

    // Keep clear of the planets / planetoids / rocks at the same depth by sliding up or down (a
    // rock only moves along its own horizontal line otherwise). A fated rock does not dodge its target.
    void Steer(Rock r, int self, float dt)
    {
        var p = r.piece;
        float reach = Reach(r);
        float ax = 0f, ay = 0f;
        Repel(director.DriftPlanetoids, r, reach, ref ax, ref ay);
        Repel(director.DriftPlanets, r, reach, ref ax, ref ay);
        if (r.fate != FateProp && r.grace <= 0f)
            director.StoryPush(r.baseX, r.baseY, reach, ref ay);     // (a story site's keep-out, every depth)
        // the other rocks of its depth band, and the belt clump: a near miss, unless it is lined up with one of them
        for (int i = 0; i < Rocks.Count; i++)
        {
            var o = Rocks[i];
            if (i == self || !o.active || Band(o.piece.tier) != Band(p.tier) || r.fate == FateRock || o.fate == FateRock) continue;
            Push(r.baseX - o.baseX, r.baseY - o.baseY, reach + Reach(o), ref ax, ref ay);
        }
        if (clump != null && clump.Active && r.fate != FateClump && Band(clump.Tier) == Band(p.tier))
            Push(r.baseX - clump.X, r.baseY - clump.Y, reach + clump.Reach, ref ax, ref ay);
        if (ay == 0f) return;
        r.baseY += Mathf.Clamp(ay, -1f, 1f) * SpaceDirector.AsteroidDodgeSpeed * dt;
    }

    void Repel(BackdropPool bodies, Rock r, float reach, ref float ax, ref float ay)
    {
        if (bodies == null) return;
        foreach (var b in bodies.items)
        {
            if (!b.active || b.parent != null || b.tier != r.piece.tier || b == r.aimPlanet) continue;
            Push(r.baseX - b.x, r.baseY - b.y, reach + director.DriftReach(b), ref ax, ref ay);
        }
    }

    // Accumulates a push away from something `contact` away (centre to centre)
    // once inside contact + clearance + a look-ahead zone, stronger the closer.
    static void Push(float dx, float dy, float contact, ref float ax, ref float ay)
    {
        float zone = contact + SpaceDirector.AsteroidClearance + 0.45f;
        float d2 = dx * dx + dy * dy;
        if (d2 >= zone * zone) return;
        float d = Mathf.Sqrt(d2);
        if (d < 1e-4f) { dx = 1f; dy = 0f; d = 1f; }
        float k = (zone - d) / zone;
        ax += dx / d * k;
        ay += dy / d * k;
    }

    void Pose(Rock r, float dt)
    {
        var p = r.piece;
        float h = r.heading * Mathf.Deg2Rad;
        float sway = r.swayAmp * Mathf.Sin(p.age * r.swayRate + r.swayPhase);
        p.x = r.baseX - Mathf.Sin(h) * sway;
        p.y = r.baseY + Mathf.Cos(h) * sway;
        p.root.localPosition = new Vector3(p.x, p.y, 0f);
        p.root.localRotation = Quaternion.Euler(0f, 0f, r.rot);
    }

    void Paint(Rock r)
    {
        var p = r.piece;
        float alpha = director.DriftAlpha;
        Color c = p.color;
        c.a *= alpha * SpaceDirector.DriftHaze;
        if (r.flash > 0f) c = Color.Lerp(c, new Color(1f, 1f, 1f, c.a), 0.55f * r.flash / SpaceDirector.RockHitFlash);   // a hit lights it
        p.sr.color = c;
        if (r.strip != null)
        {
            // a strip rock's own glow loop: the frame follows its age (no allocation: shared sprites)
            int f = StripFrame(r);
            if (f != r.frame) { r.frame = f; p.sr.sprite = r.strip[f]; }
            return;
        }
        // cracks: one of three brightness steps, additive, on the crack pixels only
        r.crackLevel = SpaceDirector.CrackLevel(r.pattern, p.age / r.blinkPeriod + r.blinkPhase, r.blinkSeed);
        Color k = SpaceDirector.CrackTint;
        k.a = r.crackLevel * SpaceDirector.CrackGain * r.light * alpha;
        r.crack.color = k;
    }

    // The strip frame at the rock's age: dim, mid, bright, mid at BlinkFps from its own random phase.
    static int StripFrame(Rock r)
    {
        return (int)((r.piece.age + r.stripPhase) * SpaceRockTypes.BlinkFps) % r.strip.Length;
    }

    void Retire(Rock r, int index)
    {
        r.active = false;
        r.crack.enabled = false;
        foreach (var s in r.sparks) s.enabled = false;
        r.sparkAge = -1f;
        for (int i = 0; i < PuffOwner.Length; i++)
            if (PuffOwner[i] == index) { PuffOwner[i] = -1; Puffs[i].enabled = false; }
        r.livePuffs = 0;
        r.piece.Show(false);
    }

    // A crack hot spot in world (pool) space.
    void SpotAt(Rock r, int spot, out float wx, out float wy)
    {
        var p = r.piece;
        Vector2 f = HotSpots[r.art % CrackedArts][spot];
        float a = r.rot * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
        wx = p.x + (f.x * ca - f.y * sa) * p.size;
        wy = p.y + (f.x * sa + f.y * ca) * p.size;
    }

    void Emit(Rock r, int index, float dt)
    {
        if (dt <= 0f) return;
        r.emitIn -= dt;
        if (r.emitIn > 0f) return;
        // a hurt rock smokes harder: the gap closes to RockHurtSmoke x on its last hit point
        float hurt = Mathf.Lerp(1f, SpaceDirector.RockHurtSmoke, Mathf.Clamp01((r.maxHealth - r.health) / Mathf.Max(1f, r.maxHealth - 1f)));
        r.emitIn = r.emitEvery * hurt * Rand(0.8f, 1.2f);
        if (r.livePuffs >= SpaceDirector.AsteroidPuffsPer) return;
        Puff(r, index);
    }

    // One smoke puff off a crack hot spot (false: the field-wide cap held it back).
    bool Puff(Rock r, int index)
    {
        var p = r.piece;
        float wx, wy;
        SpotAt(r, rng.Next(r.spots), out wx, out wy);
        float away = SpaceDirector.PuffAway * (0.6f + 0.8f * r.sizeT);
        float s = Mathf.Max(1e-4f, r.speed);
        float dx = p.vx / s, dy = p.vy / s;
        float jitter = Rand(-0.03f, 0.03f);
        return EmitPuff(r, index, wx, wy, p.vx * SpaceDirector.PuffInherit - dx * away - dy * jitter,
                        p.vy * SpaceDirector.PuffInherit - dy * away + dx * jitter, p.rate);
    }

    // A smoke puff at (wx, wy) with its own velocity, scrolling with `rate` (a planet's plume rides the planet).
    bool EmitPuff(Rock r, int index, float wx, float wy, float pvx, float pvy, float rate)
    {
        int slot = -1;
        for (int i = 0; i < PuffOwner.Length; i++) if (PuffOwner[i] < 0) { slot = i; break; }
        if (slot < 0) return false;
        var p = r.piece;
        PuffOwner[slot] = index;
        PuffAge[slot] = 0f;
        puffLife[slot] = r.puffLife * Rand(0.85f, 1.15f);
        puffX[slot] = wx;
        puffY[slot] = wy;
        puffVx[slot] = pvx;
        puffVy[slot] = pvy;
        puffW[slot] = Mathf.Max(SpaceDirector.PuffSizeMin, p.size * SpaceDirector.PuffPerSize);
        puffRate[slot] = rate;
        puffArt[slot] = r.art % CrackedArts;
        // the smoke copy nearest 1:1 at birth (it grows to PuffGrow x that)
        float birthPx = puffW[slot] * r.ppu;
        int lv = PuffPx.Length - 1;
        for (int k = 0; k < PuffPx.Length; k++) if (PuffPx[k] <= birthPx * 1.25f) { lv = k; break; }
        puffLevel[slot] = lv;
        Color t = SpaceDirector.AsteroidPuffTints[rng.Next(SpaceDirector.AsteroidPuffTints.Length)];
        t.r *= r.light; t.g *= r.light; t.b *= r.light;
        puffTint[slot] = t;
        var sr = Puffs[slot];
        sr.sortingOrder = r.order - SpaceDirector.RockOrder + SpaceDirector.PuffOrder;
        sr.flipX = rng.Next(2) == 0;
        sr.enabled = true;
        r.livePuffs++;
        PuffsEmitted++;
        return true;
    }

    void TickPuffs(float dt, float v)
    {
        float alpha = director.DriftAlpha;
        float drag = Mathf.Max(0f, 1f - SpaceDirector.PuffDrag * dt);
        for (int i = 0; i < Puffs.Length; i++)
        {
            int owner = PuffOwner[i];
            if (owner < 0) continue;
            PuffAge[i] += dt;
            float f = PuffAge[i] / puffLife[i];
            var sr = Puffs[i];
            if (f >= 1f)
            {
                PuffOwner[i] = -1;
                sr.enabled = false;
                if (Rocks[owner].livePuffs > 0) Rocks[owner].livePuffs--;
                continue;
            }
            puffVx[i] *= drag;
            puffVy[i] *= drag;
            puffX[i] += puffVx[i] * dt;
            puffY[i] += (puffVy[i] - puffRate[i] * v) * dt;
            int stage = Mathf.Min(SpaceDirector.AsteroidPuffStages - 1, (int)(f * SpaceDirector.AsteroidPuffStages));
            var sprite = puffStages[puffArt[i]][puffLevel[i]][stage];
            sr.sprite = sprite;
            float w = puffW[i] * Mathf.Lerp(1f, SpaceDirector.PuffGrow, f);
            float k = w / Mathf.Max(1e-4f, sprite.bounds.size.x);
            var tr = sr.transform;
            tr.localPosition = new Vector3(puffX[i], puffY[i], 0f);
            tr.localScale = new Vector3(k, k, 1f);
            // stepped fade: in, hold, thin, out
            float a = f < 0.12f ? 0.5f : f < 0.55f ? 1f : f < 0.8f ? 0.6f : 0.3f;
            Color c = puffTint[i];
            c.a = SpaceDirector.AsteroidPuffAlpha * a * alpha;
            sr.color = c;
        }
    }

    void Sparks(Rock r, float dt)
    {
        var s = r.sparks[0];
        var core = r.sparks[1];
        if (r.sparkAge < 0f)
        {
            if (dt <= 0f) return;
            r.sparkIn -= dt;
            if (r.sparkIn > 0f) return;
            r.sparkAge = 0f;
            r.sparkIn = Rand(SpaceDirector.AsteroidSparkMin, SpaceDirector.AsteroidSparkMax) * r.sparkPace;
            r.sparkSpot = rng.Next(r.spots);
            SparksPopped++;
        }
        else r.sparkAge += dt;
        if (r.sparkAge >= SpaceDirector.AsteroidSparkLife)
        {
            r.sparkAge = -1f;
            s.enabled = core.enabled = false;
            return;
        }
        // body space: the hot spot as a fraction of the sprite width
        var p = r.piece;
        float sw = p.sr.sprite.bounds.size.x;
        Vector2 f = HotSpots[r.art % CrackedArts][r.sparkSpot];
        float world = Mathf.Clamp(p.size * SpaceDirector.AsteroidSparkPerSize, SpaceDirector.AsteroidSparkSizeMin,
                                  SpaceDirector.AsteroidSparkSizeMax);
        float rootK = Mathf.Max(1e-4f, p.root.localScale.x);
        bool pop = r.sparkAge < SpaceDirector.AsteroidSparkLife * 0.45f;
        var on = pop ? s : core;
        var off = pop ? core : s;
        off.enabled = false;
        on.sprite = sparkSprites[pop ? 0 : 1];
        float k = (pop ? world : world * 0.6f) / rootK / Mathf.Max(1e-4f, on.sprite.bounds.size.x);
        on.transform.localPosition = new Vector3(f.x * sw, f.y * sw, 0f);
        on.transform.localScale = new Vector3(k, k, 1f);
        on.color = new Color(1f, 1f, 1f, (pop ? 1f : 0.6f) * r.light * director.DriftAlpha);
        on.enabled = true;
    }

    public void Destroy()
    {
        if (clump != null) clump.Destroy();
        clump = null;
        for (int s = 0; s < fragSprites.Length; s++) { BackdropAtlas.Kill(fragSprites[s]); fragSprites[s] = null; }
        BackdropAtlas.Kill(fragTex);
        fragTex = null;
        if (atlas != null) atlas.Destroy();
        if (fxAtlas != null) fxAtlas.Destroy();
        BackdropAtlas.Kill(additive);
        additive = null;
        Rocks.Clear();
    }
}
