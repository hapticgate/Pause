using UnityEngine;

// THE SHIP'S SIDE OF THE ALTITUDE CHANGE (docs/altitude-change.md): its barrel roll, the safe roll, and its own shadow on the
// ground. All of it is drawing: the ship's root, colliders, hitbox, speed and control are never touched.
//
//   BARREL ROLL  on the dive, the climb back and when a low boss world's lock breaks: one full turn in RollSeconds, left or
//                right at random (RollDirection). A stand-in renderer under the ship draws it while the hull's own renderer is
//                off (restored exactly at the end): the hull's ROLL FRAMES (ShipHullArt.Roll, in the current damage state and
//                skin) played forward for left and backward for right; a hull without roll frames is its sprite squashed by
//                the cosine of the turn (mirrored and shaded on its back). Tilted a few degrees and lifted toward the camera;
//                exhaust plumes ride the nozzles (FlameAt, ShipThruster). STALLED: the denied climb of a low boss world -- the
//                turn gets to StallTurn degrees, judders, and falls back.
//   PITCH/FLARE  the dive noses the hull DOWN (drawn DivePitch shorter) and the engines FLARE (EngineFlare, read by
//                ShipThruster: up to x1+DiveFlare); the climb noses it up with a lighter flare. Drawn by the same stand-in.
//   THE PULL     the dive drags the ship down, on the dive's own clock (DiveSeconds; a PAUSE holds every part):
//                  GRAB  0 - GrabSeconds: the hull is yanked DOWN (GrabDrop, half given back), engines sputter, a camera kick
//                        (GrabKick) and a haptic double (AltitudeFeel.DivePattern);
//                  SWAY  the hull sways (SwayPeak at SwayHz) and the camera shakes (ShakePeak), building to the punch through
//                        the cloud (AltitudeClouds.PunchAt) and dying to the bottom (Envelope);
//                  ROLLS a barrel roll as the grab lets go, and at SecondRollAt a second -- full, or a half-roll wobble that
//                        falls back (Roll.Wobble) -- each its own random way.
//                The pilot only weakly fights it (AltitudeChange.PullStep) and nothing can hit the ship (DiveShield).
//   SAFE ROLL    the ship cannot be hit while a roll (or a stall) runs: RollShield, read by collisionDetection beside the boss
//                entrance's guarantee. The roll's clock is the backdrop's scaled dt, so a PAUSE holds roll and shield.
//   SHADOW       the ship's shadow on the ground, down-right of it (light is upper-left): at cruise far below, small, soft and
//                invisible; as the ship descends it GROWS (ShadowCruise -> ShadowLow of the hull's size), comes in under the
//                ship and SHARPENS -- four hull silhouettes converge from a blur into one crisp shape. Under the cloud veil.
public static class AltitudeShipFx
{
    public enum Roll { None, Full, Stalled, Wobble }

    public const float StallTurn = 100f;          // degrees the stalled roll reaches
    public const float StallTail = .12f;          // the stalled roll (and its shield) runs this long past the denied climb
    public const float TiltDegrees = 14f;         // the hull tips this far with the turn
    public const float Lift = .12f;               // ... and swells this much at the middle of it
    public const float BackShade = .72f;          // the hull's back (mirrored half of the turn) is drawn this much darker
    public const float ShadowSpreadCruise = .2f;  // how far apart the shadow's copies start (units): the blur
    public const int ShadowCopies = 4;
    public const int ShadowOrder = AltitudeVeil.Order - 1;
    public const float DivePitch = .14f, ClimbPitch = .08f;     // the hull drawn this much shorter (dive) / longer (climb) at the move's middle
    public const float DiveFlare = .6f, ClimbFlare = .35f;      // the plumes this much larger at the move's middle
    // THE PULL (seconds into the dive)
    public const float GrabSeconds = .3f;          // the grab beat, before the first roll
    public const float GrabDrop = .3f;             // the hull yanked this far down (world units), half of it given back by the end of the grab
    public const float GrabKick = .05f;            // the camera kick of the grab (CameraKick: .07 is its ceiling)
    public const float SecondRollAt = 1.32f;       // the second roll (full or a wobble) starts just past the punch (1.2 s)
    public const float SecondFullChance = .55f;    // ... a full roll this often, else the half-roll wobble
    public const float WobbleSeconds = .7f, WobbleTurn = 110f;   // the wobble: up to this many degrees and back
    public const float SwayPeak = .14f, SwayHz = 3.1f, SwayTilt = 6f;   // the hull's left-right sway (world units) and its tilt (degrees)
    public const float ShakePeak = .06f;           // the camera's shake at the punch (under CameraKick.MaxAmplitude)
    static readonly Vector2 ShadowDir = new Vector2(.55f, -.835f);

    static Roll roll;
    static float rollTime, rollLength;
    static System.Random rng = new System.Random();
    static GameObject ship;
    static SpriteRenderer hull, standIn;
    static bool hullWasOn;
    static Transform shadowRoot;
    static readonly SpriteRenderer[] shadows = new SpriteRenderer[ShadowCopies];
    static MaterialPropertyBlock block;

    // Tests: the ship (a GameObject with the hull's SpriteRenderer) instead of ShipSpawn.Live.
    public static GameObject ShipOverride;

    public static Roll Rolling => roll;
    // (a COSMETIC roll -- the PERFECT PAUSE's -- is only a look: it shields nothing)
    public static bool RollShield => roll != Roll.None && !cosmetic;

    // ---- THE ROLL POSE: one place. The stand-in hull is drawn from it, the plumes ride it (FlameAt) and every shield
    // wrapped round the hull turns with it (PlaceBubble), so nothing attached is left behind and nobody copies the maths. ----
    public struct RollPose
    {
        public bool on;          // the hull is drawn by the stand-in right now (a roll, or the dive's pitch / pull alone)
        public bool turning;     // ... and it is a turn (not just the pitch)
        public float across;     // the cosine of the turn: 1 face on, 0 edge on, -1 its back (signed)
        public float lift;       // the swell toward the camera at the middle of the turn
        public float pitchY;     // the hull drawn this much shorter / longer (the dive's nose-down)
        public float tilt;       // degrees: the hull tips with the turn (and the dive's sway)
        public Vector2 offset;   // where the hull is drawn off its spot, in the ship's local units
        public float degrees;    // how far through the turn (0..360)
        public float progress;   // 0..1 through the roll
    }
    public static RollPose Pose { get; private set; }
    static Transform poseShip;

    // The pose of the roll `shipRoot`'s hull is in; false (and an upright pose) when it is not being rolled.
    public static bool PoseFor(Transform shipRoot, out RollPose pose)
    {
        pose = Pose;
        if (pose.on && shipRoot != null && shipRoot == poseShip && standIn != null && standIn.enabled) return true;
        pose = Upright;
        return false;
    }
    public static readonly RollPose Upright = new RollPose { across = 1f, lift = 1f, pitchY = 1f };

    // A SHIELD IS A BUBBLE, not a sticker: turned edge on, a bubble still has its depth. Its width through the turn runs
    // from 1 (face on) down to BubbleEdge (edge on), never to a line, and it does not mirror (a bubble has no back).
    public const float BubbleEdge = .58f;
    public static float BubbleAcross(float across) { return Mathf.Lerp(BubbleEdge, 1f, Mathf.Abs(across)); }

    // Puts a shield (a child of the ship, at rest at `restPosition` / `restScale`) where the rolled hull is: the same lift,
    // pitch, tilt and offset, frame for frame, its width the bubble's.
    public static void PlaceBubble(Transform t, RollPose pose, Vector3 restPosition, Vector3 restScale)
    {
        if (t == null) return;
        if (!pose.on) { t.localPosition = restPosition; t.localRotation = Quaternion.identity; t.localScale = restScale; return; }
        t.localPosition = new Vector3(restPosition.x + pose.offset.x, restPosition.y + pose.offset.y, restPosition.z);
        t.localRotation = Quaternion.Euler(0f, 0f, pose.tilt);
        t.localScale = new Vector3(restScale.x * BubbleAcross(pose.across) * pose.lift, restScale.y * pose.lift * pose.pitchY, restScale.z);
    }

    // ---- THE PERFECT PAUSE'S ROLL (PerfectPause): the same barrel roll, quicker, on REAL time (the world is frozen while the
    // finger is up), and only a look: no shield, no hit-area change. Never on top of a roll already running. ----
    public const float PerfectRollSeconds = .5f;
    static bool cosmetic;
    public static bool Cosmetic => cosmetic && roll != Roll.None;
    public static int CosmeticRolls { get; private set; }

    public static bool BeginPerfectRoll(int direction)
    {
        if (roll != Roll.None || standIn != null) return false;   // (a dive, a climb or a stall owns the hull)
        BeginRoll(Roll.Full, direction);
        cosmetic = true;
        rollLength = PerfectRollSeconds;
        CosmeticRolls++;
        return true;
    }

    // Every frame, real seconds (movePlayer): the perfect roll turns through the freeze and finishes in flight.
    public static void StepCosmetic(float realDt)
    {
        if (roll == Roll.None || !cosmetic) return;
        Adopt(ShipOverride != null ? ShipOverride : Application.isPlaying ? ShipSpawn.Live : null);
        bool dead = Application.isPlaying && buttonClicks.playerDied;
        if (ship == null || hull == null || dead) { EndRoll(); return; }
        rollTime += Mathf.Clamp(realDt, 0f, .05f);
        DrawRoll();
        if (rollTime >= rollLength) EndRoll();
    }

    static void Adopt(GameObject s)
    {
        if (s == ship) return;
        if (standIn != null) { BossUtil.Kill(standIn.gameObject); standIn = null; }
        DropShadow();
        ship = s;
        hull = s != null ? s.GetComponent<SpriteRenderer>() : null;
    }
    public static float RollProgress => roll == Roll.None ? 0f : Mathf.Clamp01(rollTime / Mathf.Max(.01f, rollLength));
    public static float RollDegrees { get; private set; }   // how far through the turn (0..360), whichever way it goes
    public static int RollDirection { get; private set; } = 1;   // +1 rolls left (roll frames forward), -1 rolls right (backward)
    public static int RollFrame { get; private set; } = -1;      // the roll frame drawn now (ShipHullArt.Roll), -1: the squash
    public static int Rolls { get; private set; }
    public static SpriteRenderer StandIn => standIn;
    public static float ShadowAlpha { get; private set; }
    public static float ShadowSize { get; private set; }
    public static float ShadowSpread { get; private set; }
    public static float ShadowOffset { get; private set; }
    public static Transform ShadowRoot => shadowRoot;
    public static float Pitch { get; private set; }               // > 0 nose down (the dive), < 0 nose up (the climb)
    public static Vector2 PullOffset { get; private set; }        // where the pull draws the hull off its spot now (world units)
    public static float Shake { get; private set; }               // the camera shake asked for this frame
    public static bool Grabbing { get; private set; }
    public static int Grabs { get; private set; }
    // the last dive's rolls (tests): their directions and the second one's kind
    public static int FirstRollDirection { get; private set; }
    public static int SecondRollDirection { get; private set; }
    public static Roll SecondRollKind { get; private set; }
    public static int DiveRolls { get; private set; }             // rolls the last dive started (2)
    static int stage;                                             // the dive's beats: 0 none, 1 grab, 2 first roll, 3 second roll
    static AltitudePhase seenPhase = AltitudePhase.Cruise;
    public static float EngineFlare { get; private set; } = 1f;   // ShipThruster's plumes x this
    static float FlameY = 1f;

    // The turn `u` (0..1) through a roll, in degrees.
    public static float Degrees(Roll kind, float u)
    {
        u = Mathf.Clamp01(u);
        if (kind == Roll.Full) return 360f * AltitudePass.Ease(u);
        if (kind == Roll.Wobble) return WobbleTurn * Mathf.Sin(Mathf.PI * AltitudePass.Ease(u));
        if (kind == Roll.Stalled)
        {
            // up to StallTurn over the first two thirds (the pull-up), a judder at the top, then it falls back
            float rise = AltitudeTuning.StallRiseSeconds / (AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds + StallTail);
            if (u < rise) return StallTurn * AltitudePass.Ease(u / rise) + (u > rise * .7f ? 5f * Mathf.Sin(u * 90f) : 0f);
            float d = (u - rise) / Mathf.Max(.01f, 1f - rise);
            return StallTurn * (1f - d) * (1f - d);
        }
        return 0f;
    }

    // THE STRUGGLE (the stalled roll): where the hull is drawn, off the ship's own spot, `u` (0..1) through it. It noses UP
    // (StallLift) through the pull-up with a growing side-to-side judder, and at the lock it is DRAGGED DOWN (DeniedDrag
    // below its spot, at once) and then settles. Drawn only: the ship itself, and what can hit it, stay where they are.
    public static Vector2 StallOffset(float u)
    {
        u = Mathf.Clamp01(u);
        float rise = AltitudeTuning.StallRiseSeconds / (AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds + StallTail);
        if (u < rise)
        {
            float k = u / rise;
            return new Vector2(AltitudeTuning.StallJudder * k * k * Mathf.Sin(u * 140f), AltitudeTuning.StallLift * AltitudePass.Ease(k));
        }
        float d = (u - rise) / Mathf.Max(.01f, 1f - rise);
        // the snap down takes the first eighth, the rest is the settle
        float y = d < .125f ? Mathf.Lerp(AltitudeTuning.StallLift, -AltitudeTuning.DeniedDrag, d / .125f) : -AltitudeTuning.DeniedDrag * (1f - AltitudePass.Ease((d - .125f) / .875f));
        return new Vector2(0f, y);
    }

    // The thrusters SPUTTER through the struggle: are they lit `t` seconds into it? (Out more and more often toward the lock.)
    public static bool StallThrust(float t, float u)
    {
        float beat = Mathf.Repeat(t * AltitudeTuning.StallSputterHz, 1f);
        return beat > Mathf.Lerp(.25f, .7f, Mathf.Clamp01(u));
    }

    // The shadow's numbers at a depth (0 cruise .. 1 low).
    public static float SizeAt(float depth) { return Mathf.Lerp(AltitudeTuning.ShadowCruise, AltitudeTuning.ShadowLow, Mathf.Clamp01(depth)); }
    public static float AlphaAt(float depth) { return Mathf.Lerp(AltitudeTuning.ShadowAlphaCruise, AltitudeTuning.ShadowAlphaLow, Mathf.Clamp01(depth)); }
    public static float SpreadAt(float depth) { return Mathf.Lerp(ShadowSpreadCruise, 0f, Mathf.Clamp01(depth)); }
    public static float OffsetAt(float depth) { return Mathf.Lerp(AltitudeTuning.ShadowOffsetCruise, AltitudeTuning.ShadowOffsetLow, Mathf.Clamp01(depth)); }

    // The sway and the shake through the dive, `t` seconds in: nothing in the grab, building to 1 at the punch through the
    // cloud, dying away to 0 at the bottom.
    public static float Envelope(float t)
    {
        float punch = AltitudeClouds.PunchAt * AltitudeTuning.DiveSeconds;
        if (t <= GrabSeconds || t >= AltitudeTuning.DiveSeconds) return 0f;
        if (t < punch) return AltitudePass.Ease((t - GrabSeconds) / (punch - GrabSeconds));
        return 1f - AltitudePass.Ease((t - punch) / (AltitudeTuning.DiveSeconds - punch));
    }

    // The grab's yank, `t` seconds into the dive: down GrabDrop in .06 s, half of it given back by GrabSeconds, the rest
    // eased out over the next half second.
    public static float GrabY(float t)
    {
        if (t <= 0f) return 0f;
        if (t < .06f) return -GrabDrop * (t / .06f);
        if (t < GrabSeconds) return -GrabDrop * Mathf.Lerp(1f, .5f, AltitudePass.Ease((t - .06f) / (GrabSeconds - .06f)));
        return -GrabDrop * .5f * (1f - AltitudePass.Ease((t - GrabSeconds) / .5f));
    }

    // Where the pull draws the hull `t` seconds into the dive (the yank down and the sway across).
    public static Vector2 PullAt(float t)
    {
        return new Vector2(SwayPeak * Envelope(t) * Mathf.Sin(2f * Mathf.PI * SwayHz * t), GrabY(t));
    }

    // Seeds the left/right coin (tests: the same seed, the same directions).
    public static void SeedRolls(int seed) { rng = new System.Random(seed); }

    // A roll in a random direction, left or right.
    public static void BeginRoll(Roll kind) { BeginRoll(kind, rng.Next(2) == 0 ? 1 : -1); }

    public static void BeginRoll(Roll kind, int direction)
    {
        if (kind == Roll.None) return;
        RollDirection = direction < 0 ? -1 : 1;
        if (roll != Roll.None) EndRoll();
        cosmetic = false;
        roll = kind;
        rollTime = 0f;
        rollLength = kind == Roll.Full ? AltitudeTuning.RollSeconds : kind == Roll.Wobble ? WobbleSeconds : AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds + StallTail;   // (it outlasts the stall: safe to the last frame)
        RollDegrees = 0f;
        Rolls++;
    }

    // One frame (AltitudeChange.Step), dt scaled: 0 under PAUSE, so the roll and the shadow hold still.
    public static void Step(AltitudePass pass, BackdropSet set, float dt)
    {
        // another ship (a new scene, a respawn): the stand-in and the shadow were the old one's; a roll that has just been
        // asked for carries on over the new hull
        Adopt(ShipOverride != null ? ShipOverride : Application.isPlaying ? ShipSpawn.Live : null);
        // the pitch and the flare follow the move (its progress holds under PAUSE, so they do too)
        float bell = pass != null && (pass.Phase == AltitudePhase.Dive || pass.Phase == AltitudePhase.Climb) ? Mathf.Sin(Mathf.PI * pass.MoveProgress) : 0f;
        bool diving = pass != null && pass.Phase == AltitudePhase.Dive;
        Pitch = bell * (diving ? DivePitch : -ClimbPitch);
        EngineFlare = 1f + bell * (diving ? DiveFlare : ClimbFlare);
        bool dead = Application.isPlaying && buttonClicks.playerDied;
        StepPull(pass, dt, dead);
        if (roll != Roll.None && cosmetic) { }   // (the perfect roll runs on real time: StepCosmetic)
        else if (roll != Roll.None)
        {
            if (ship == null || hull == null || dead) EndRoll();
            else
            {
                rollTime += Mathf.Max(0f, dt);
                DrawRoll();
                // (still pitched for the dive: the turn ends, the stand-in stays and carries the pitch on)
                if (rollTime >= rollLength) { if (Mathf.Abs(Pitch) > .004f || PullOffset.sqrMagnitude > 1e-8f) EndTurn(); else EndRoll(); }
            }
        }
        else if ((Mathf.Abs(Pitch) > .004f || PullOffset.sqrMagnitude > 1e-8f || Grabbing) && ship != null && hull != null && !dead) DrawRoll();   // (the pitch and the pull alone: no turn)
        else if (standIn != null) EndRoll();
        DrawShadow(pass.Depth);
    }

    // THE PULL: the dive's beats (the grab, the first roll as it lets go, the second roll past the punch), the hull's offset
    // and the camera's shake, all on the dive's own clock (pass.PhaseTime: held by a PAUSE).
    static void StepPull(AltitudePass pass, float dt, bool dead)
    {
        var phase = pass != null ? pass.Phase : AltitudePhase.Cruise;
        if (phase == AltitudePhase.Dive && seenPhase != AltitudePhase.Dive && !dead)
        {
            stage = 1; Grabs++; DiveRolls = 0;
            CameraKick.Kick(GrabKick);
        }
        seenPhase = phase;
        if (phase != AltitudePhase.Dive || dead)
        {
            if (stage != 0) { stage = 0; if (roll == Roll.None) EndSputter(); }
            Grabbing = false; PullOffset = Vector2.zero; Shake = 0f;
            return;
        }
        float t = pass.PhaseTime;
        grabClock = t;
        if (stage == 1 && t >= GrabSeconds)
        {
            stage = 2;
            EndSputter();
            BeginRoll(Roll.Full);
            FirstRollDirection = RollDirection; DiveRolls++;
        }
        if (stage == 2 && t >= SecondRollAt)
        {
            stage = 3;
            var kind = rng.NextDouble() < SecondFullChance ? Roll.Full : Roll.Wobble;
            BeginRoll(kind);
            SecondRollDirection = RollDirection; SecondRollKind = kind; DiveRolls++;
        }
        Grabbing = stage == 1;
        PullOffset = PullAt(t);
        Shake = ShakePeak * Envelope(t);
        if (dt > 0f && Shake > .002f) CameraKick.Kick(Shake);   // (held for this frame; CameraKick holds still under a PAUSE)
    }

    static void DrawRoll()
    {
        if (standIn == null)
        {
            var go = new GameObject("~RollStandIn");
            go.transform.SetParent(ship.transform, false);
            standIn = go.AddComponent<SpriteRenderer>();
            hullWasOn = hull.enabled;
        }
        if (block == null) block = new MaterialPropertyBlock();
        float deg = roll != Roll.None ? Degrees(roll, RollProgress) : 0f;
        RollDegrees = deg;
        float rad = deg * Mathf.Deg2Rad;
        float across = Mathf.Cos(rad);
        float lift = 1f + Lift * Mathf.Sin(Mathf.PI * RollProgress);
        // never thinner than a sliver: an edge-on hull is still a line of its own colours
        float sx = Mathf.Sign(across == 0f ? 1f : across) * Mathf.Max(.08f, Mathf.Abs(across));
        // the hull's own roll frames when it has them (whatever ship, skin and damage state it is showing)
        int id, skin, state;
        Sprite frame = null;
        RollFrame = -1;
        if (roll != Roll.None && ShipHullArt.TryFrameOf(hull.sprite, out id, out skin, out state))
        {
            int f = ShipHullArt.RollFrameAt(deg, RollDirection);
            frame = ShipHullArt.Roll(id, skin, state, f);
            if (frame != null) { RollFrame = f; sx = 1f; across = 1f; }
        }
        FlameAcross = Mathf.Cos(rad);
        standIn.sprite = frame != null ? frame : hull.sprite;
        standIn.sharedMaterial = hull.sharedMaterial;
        hull.GetPropertyBlock(block);
        standIn.SetPropertyBlock(block);
        standIn.flipX = hull.flipX; standIn.flipY = hull.flipY;
        standIn.sortingLayerID = hull.sortingLayerID;
        standIn.sortingOrder = hull.sortingOrder;
        Color c = hull.color;
        float shade = across < 0f ? Mathf.Lerp(1f, BackShade, Mathf.Clamp01(-across * 2f)) : 1f;
        standIn.color = new Color(c.r * shade, c.g * shade, c.b * shade, c.a);
        Vector2 off = (roll == Roll.Stalled ? StallOffset(RollProgress) : Vector2.zero) + PullOffset;
        StandInOffset = off;
        // (the ship's own scale is not 1: the offset is in world units)
        Vector3 ls = ship.transform.lossyScale;
        standIn.transform.localPosition = new Vector3(off.x / Mathf.Max(.01f, Mathf.Abs(ls.x)), off.y / Mathf.Max(.01f, Mathf.Abs(ls.y)), 0f);
        if (roll == Roll.Stalled) Sputter(StallThrust(rollTime, RollProgress));   // (the flames go where the hull is drawn: FlameAt)
        else if (Grabbing) Sputter(StallThrust(GrabClock, Mathf.Clamp01(GrabClock / GrabSeconds)));   // (the grab: the engines choke)
        FlameY = 1f - Pitch;
        standIn.transform.localScale = new Vector3(sx * lift, lift * FlameY, 1f);
        // a roll to the left noses left (anticlockwise), to the right the other way
        float swayTilt = AltitudeTuning.DiveSeconds > 0f && PullOffset.x != 0f ? -SwayTilt * PullOffset.x / SwayPeak : 0f;
        standIn.transform.localRotation = Quaternion.Euler(0f, 0f, TiltDegrees * Mathf.Sin(rad) * RollDirection + swayTilt);
        FlameLift = lift;
        standIn.enabled = true;
        hull.enabled = false;
        poseShip = ship.transform;
        Pose = new RollPose { on = true, turning = roll != Roll.None, across = Mathf.Cos(rad), lift = lift, pitchY = FlameY,
                              tilt = TiltDegrees * Mathf.Sin(rad) * RollDirection + swayTilt,
                              offset = standIn.transform.localPosition, degrees = deg, progress = RollProgress };
    }

    public static Vector2 StandInOffset { get; private set; }
    public static int Sputters { get; private set; }      // times the thrusters cut out in a struggle
    static ShipFlameFlipbook[] flames;
    static SpriteRenderer[] flameSr;
    static bool[] flameWasOn;
    static bool thrustLit = true;
    static float FlameAcross = 1f, FlameLift = 1f;

    // Is `h` the hull being rolled? (ShipThruster: then its plumes are placed by FlameAt.)
    public static bool Carries(SpriteRenderer h) { return h != null && h == hull && standIn != null && standIn.enabled; }

    // Where a plume mounted at `rest` (the ship's local space) goes while the hull rolls: its nozzle carried across
    // the turn (x by the turn's cosine; a nozzle sits on the roll axis' plane), then the stand-in's lift, tilt and offset.
    public static Vector3 FlameAt(Vector3 rest)
    {
        if (standIn == null) return rest;
        var t = standIn.transform;
        Vector3 p = t.localRotation * new Vector3(rest.x * FlameAcross * FlameLift, rest.y * FlameLift * FlameY, 0f) + t.localPosition;
        return new Vector3(p.x, p.y, rest.z);
    }

    // ... and its turn (the stand-in's tilt).
    public static Quaternion FlameTurn { get { return standIn != null ? standIn.transform.localRotation : Quaternion.identity; } }

    // The ship's exhaust flames, lit or out (found once a struggle; put back as they were when it ends).
    static void Sputter(bool lit)
    {
        if (lit == thrustLit && flames != null) return;
        if (flames == null)
        {
            flames = ship != null ? ship.GetComponentsInChildren<ShipFlameFlipbook>() : new ShipFlameFlipbook[0];
            flameSr = new SpriteRenderer[flames.Length];
            flameWasOn = new bool[flames.Length];
            for (int i = 0; i < flames.Length; i++)
            {
                flameSr[i] = flames[i] != null ? flames[i].GetComponent<SpriteRenderer>() : null;
                flameWasOn[i] = flameSr[i] != null && flameSr[i].enabled;
            }
        }
        if (!lit && thrustLit) Sputters++;
        thrustLit = lit;
        for (int i = 0; i < flameSr.Length; i++)
            if (flameSr[i] != null && flameWasOn[i]) flameSr[i].enabled = lit;
    }

    static void EndSputter()
    {
        if (flames == null) return;
        for (int i = 0; i < flameSr.Length; i++)
            if (flameSr[i] != null && flameWasOn[i]) flameSr[i].enabled = true;
        flames = null; flameSr = null; flameWasOn = null;
        thrustLit = true;
    }

    static void EndTurn()
    {
        EndSputter();
        StandInOffset = Vector2.zero;
        roll = Roll.None;
        rollTime = 0f;
        RollDegrees = 0f;
        RollFrame = -1;
        FlameAcross = FlameLift = 1f;
        cosmetic = false;
        if (standIn != null) standIn.transform.localPosition = Vector3.zero;
        var p = Pose; p.turning = false; p.across = 1f; p.degrees = 0f; p.progress = 0f; p.tilt = 0f; p.lift = 1f; p.offset = Vector2.zero; Pose = p;
    }

    static void EndRoll(bool restore = true)
    {
        EndSputter();
        StandInOffset = Vector2.zero;
        if (standIn != null)
        {
            if (restore && hull != null) hull.enabled = hullWasOn;
            BossUtil.Kill(standIn.gameObject);
        }
        standIn = null;
        roll = Roll.None;
        rollTime = 0f;
        RollDegrees = 0f;
        RollFrame = -1;
        FlameAcross = FlameLift = FlameY = 1f;
        cosmetic = false;
        Pose = Upright;
    }

    static void DrawShadow(float depth)
    {
        ShadowAlpha = AlphaAt(depth);
        ShadowSize = SizeAt(depth);
        ShadowSpread = SpreadAt(depth);
        ShadowOffset = OffsetAt(depth);
        bool on = depth > .02f && ship != null && hull != null && hull.sprite != null && !(Application.isPlaying && buttonClicks.playerDied);
        if (!on) { if (shadowRoot != null && shadowRoot.gameObject.activeSelf) shadowRoot.gameObject.SetActive(false); return; }
        if (shadowRoot == null)
        {
            shadowRoot = new GameObject("~ShipGroundShadow").transform;
            for (int i = 0; i < ShadowCopies; i++)
            {
                var go = new GameObject("Copy" + i);
                go.transform.SetParent(shadowRoot, false);
                shadows[i] = go.AddComponent<SpriteRenderer>();
                shadows[i].sortingOrder = ShadowOrder;
            }
        }
        if (!shadowRoot.gameObject.activeSelf) shadowRoot.gameObject.SetActive(true);
        Vector3 at = ship.transform.position + (Vector3)(ShadowDir * ShadowOffset);
        shadowRoot.position = new Vector3(at.x, at.y, 0f);
        shadowRoot.rotation = ship.transform.rotation;
        Vector3 hs = ship.transform.lossyScale;
        // the roll turns the shadow with the hull (its roll frame, or the squash)
        bool framed = roll != Roll.None && RollFrame >= 0 && standIn != null;
        float across = roll != Roll.None && !framed ? Mathf.Max(.08f, Mathf.Abs(Mathf.Cos(RollDegrees * Mathf.Deg2Rad))) : 1f;
        shadowRoot.localScale = new Vector3(hs.x * ShadowSize * across, hs.y * ShadowSize, 1f);
        // four copies each at `a` cover like one at ShadowAlpha once they sit on top of each other
        float a = 1f - Mathf.Pow(1f - Mathf.Clamp01(ShadowAlpha), 1f / ShadowCopies);
        float inv = 1f / Mathf.Max(.01f, hs.x * ShadowSize);
        for (int i = 0; i < ShadowCopies; i++)
        {
            var sr = shadows[i];
            sr.sprite = framed ? standIn.sprite : hull.sprite;
            sr.flipX = hull.flipX; sr.flipY = hull.flipY;
            sr.color = new Color(0f, 0f, 0f, a);
            float ox = (i & 1) == 0 ? -1f : 1f, oy = i < 2 ? -1f : 1f;
            sr.transform.localPosition = new Vector3(ox * ShadowSpread * inv, oy * ShadowSpread * inv, 0f);
        }
    }

    static void DropShadow()
    {
        if (shadowRoot != null) BossUtil.Kill(shadowRoot.gameObject);
        shadowRoot = null;
        for (int i = 0; i < shadows.Length; i++) shadows[i] = null;
    }

    static float GrabClock => grabClock;
    static float grabClock;

    public static void Reset()
    {
        EndRoll();
        stage = 0; seenPhase = AltitudePhase.Cruise; Grabbing = false; PullOffset = Vector2.zero; Shake = 0f; grabClock = 0f;
        Pitch = 0f;
        EngineFlare = 1f;
        DropShadow();
        ship = null;
        hull = null;
    }

    public static void ResetCounters() { Rolls = 0; Grabs = 0; }
}
