using System;
using UnityEngine;

// THE FIRST PAUSE: the cold open's clock and rules (docs/tutorial.md), the way IntroSim is the intro's.
//
// A first launch's TAP TO START goes straight into play. The logo's two pause bars drop into the ship, one neon word
// says HOLD, a dim Space boss fires a full-width pink curtain, time drags as it closes in and LET GO flickers on, the
// world freezes (the pilot let go, or time stopped itself), TAP PAST IT, and only a blink from below the curtain to
// above it moves on: the curtain shatters, the boss pulls back, PAUSE lights as a sign and its bars become the five
// pause pips. About ten seconds, three words.
//
// Pure: no scene, no Time, no input. The view (ColdOpen) feeds it presses in its own frame -- world units, origin at
// the centre of the view, y up -- and draws what it says. All time is unscaled seconds; the slow motion is the sim's
// own (the game has none, and this one is scripted and only here).
//
//   beat      ends when
//   BarsDrop  1.3 s (scripted: the ship rises in, no control)
//   Hold      the held finger steered FlownGoal mock px
//   Curtain   the curtain is near and the world is frozen
//   TapPast   a blink crossed the curtain
//   PullBack  (1.3.0, lesson two) a sudden pull of the held finger toward the bottom of the screen, once the ultimate is charged
//   Fire      0.8 s (the ultimate goes off and hits the boss)
//   Snap      3.2 s (PAUSE and its line stay lit long enough to read: SignMinSeconds)
//   Done      (the view loads the first real run)
//
// TWO LESSONS (1.3.0, pullLesson; FeatureFlags.PullbackUltimate): JUMP OVER (the blink past the curtain, as ever) and
// FIRE THE ULTIMATE. The blink shatters the curtain but the boss stays; the ship's ultimate charges in ChargeSeconds,
// PULL BACK lights, and the same detector the run uses (PullBackDetector, fed the held finger in millimetres) waits for
// one real pull. It fires, the boss takes the hit and leaves, and only then does the tutorial count as passed. With
// pullLesson off the blink itself is the pass, exactly as before.
public sealed class ColdOpenSim
{
    public enum Beat { BarsDrop, Hold, Curtain, TapPast, PullBack, Fire, Snap, Done }
    public enum Cue { BarsDrop, Sign, Slow, Freeze, Unfreeze, Blink, Retry, Passed, Shatter, PipTick, Finished, Skipped, Crossed, Charged, PullFire, BossHit }
    public enum Word { None, Hold, LetGo, TapPastIt, Pause, PullBack }
    public const int Words = 6;

    // The mock's frame (C-first-pause.html, engine.js): every length below is in its pixels.
    public const float MockW = 390f, MockH = 844f;
    public const float Off = 64f;                 // the ship rides this far above the finger (the mock's; the view sets the run's own perch)
    public const float ShipRestTop = MockH * .74f;
    public const float ShipTopLimit = 150f, ShipBottomMargin = 40f, ShipSideMargin = 30f;
    // Until the curtain is passed the ship FLIES only in the lower part of the screen (a blink may land above it):
    // wherever the pilot takes it, there is room over the curtain to land in.
    public const float CeilingTop = MockH * .45f;
    public const float FollowRate = 22f;          // 1/s: the ship eases onto the finger
    public const float FlownGoal = 50f;           // HOLD is done after this much steering
    public const float BlinkMin = 34f;            // a press this far from the ship while frozen is a blink
    public const float CurtainTop = 170f, CurtainSpeed = 190f;
    public const float NearPx = 230f;             // LET GO, and time starts to drag
    public const float DragZeroPx = 60f, DragSpanPx = 170f, DragFloor = .12f;
    public const float SelfFreezePx = 70f;        // held on too long: time stops itself
    public const float RingAbovePx = 110f;        // the ring's landing point above the curtain
    public const float CrossBelowPx = 16f, CrossAbovePx = 34f;
    public const float RetryAbovePx = 150f, RetrySpeed = 120f;
    public const float SignHighShare = .46f;      // a finger above this share of the screen sends the sign to the bottom

    public const float BarsDropSeconds = 1.3f, BarFlightSeconds = .9f, ShipRiseSeconds = 1.1f, HoldSignAt = .7f;
    public const float BossInSeconds = .6f, BossAwaySeconds = .8f, BossAlpha = .75f;
    public const float SnapSeconds = 3.2f, PipsAt = .9f, PipStagger = .09f, ShatterSeconds = .5f;
    public const float SignFlickerSeconds = .5f, FreezeBuzzSeconds = .5f;
    public const float RelightSeconds = 6f;       // a sign tapped away comes back if the beat is still waiting on the pilot
    // After the pass the world does not jump from the drag to full speed in one frame: it eases from the drag's floor
    // back to 1 over this (smoothstep: never more than ~.075 a frame at 60 fps, ~.15 at 30).
    public const float PassEaseSeconds = .3f;
    // Reading time (FirstTimeHints' rule): a sign that goes by itself is lit at least ReadBase + ReadPerChar a character
    // after its strike flicker. The prompts that wait on the pilot (HOLD, LET GO, TAP PAST IT) go when the pilot acts.
    public const float ReadBase = 1.2f, ReadPerChar = .06f;
    public const int Pips = 5;

    // ---- lesson two: PULL BACK ----
    public const float ChargeSeconds = .7f;       // the ultimate charges, on real time, once the curtain is passed
    public const float FireSeconds = .8f;         // the shot and the hit, before PAUSE lights
    public const float BeamSeconds = .28f;        // the shot is on screen this long
    public const float BossHitAt = .08f, BossHitSeconds = .45f;
    public const float CoachSeconds = 2.2f;       // a near miss's coaching line stays this long
    // The demonstration (the pull, drawn): every PullLoopSeconds a ghost of the ship and the touch ring snap PullShowPx
    // down in PullSnapSeconds after holding PullHoldSeconds, then fade.
    public const float PullLoopSeconds = 1.35f, PullHoldSeconds = .45f, PullSnapSeconds = .12f, PullFadeSeconds = .45f, PullShowPx = 84f;
    // The mock's frame as a phone in the hand (the view sets the real screen's own: SetMmPerUnit).
    public const float MockScreenMm = 150f;

    public Beat beat { get; private set; }
    public float beatTime { get; private set; }   // seconds in this beat
    public float clock { get; private set; }      // seconds since Begin
    public float worldTime { get; private set; }  // the world's own seconds (scrolls the sky): stops when frozen
    public float timeScale { get; private set; }  // the scripted drag, 1 away from the curtain
    public Vector2 ship { get; private set; }
    public bool pressed { get; private set; }
    public bool frozen { get; private set; }
    public bool selfFrozen { get; private set; }  // time stopped itself: only a blink starts it again
    public bool started { get; private set; }     // the first press has landed
    public float flown { get; private set; }      // how far the held finger has steered, mock px
    public bool curtainLive { get; private set; }
    public float curtainY { get; private set; }
    public bool near { get; private set; }
    public int blinks { get; private set; }
    public int retries { get; private set; }
    public bool crossed { get; private set; }     // the curtain was crossed (lesson one)
    public float crossedAt { get; private set; }  // clock of the crossing (-1: not yet)
    public bool passed { get; private set; }      // the tutorial counts as done from here: the pull fired (the crossing, with pullLesson off)
    // Lesson two is part of this cold open. Off in a bare sim; the view switches it on (ColdOpen.Build, from
    // UltimateSettings.Available) before Begin.
    public bool pullLesson;
    // 1.3.0 update (TriggerLesson): ONLY lesson two, for a pilot who already knows the rest. The bars drop, then straight
    // to PULL BACK (no HOLD, no curtain); the boss fades in over BossInSeconds. Implies pullLesson. Set before Begin.
    public bool pullOnly;
    public float charge01 { get; private set; }   // the ultimate's charge in lesson two, 0 .. 1
    public bool charged { get { return charge01 >= 1f; } }
    public bool pullFired { get; private set; }
    public int pullMisses { get; private set; }   // attempts that were not a pull (coached)
    public PullBackDetector.Miss coach { get; private set; }
    public PullBackDetector Detector { get { return detector; } }
    public bool skipped { get; private set; }
    public Word word { get; private set; }
    public float wordAt { get; private set; }     // clock when the word lit
    public bool wordDismissed { get; private set; }
    public float frozeAt { get; private set; }    // clock of the last freeze (-1: never)
    public Vector2 lastBlinkFrom { get; private set; }
    public Vector2 lastBlinkTo { get; private set; }
    public float lastBlinkAt { get; private set; }
    public int pipsLit { get; private set; }
    public float shatterY { get; private set; }

    public float halfW { get; private set; }
    public float halfH { get; private set; }
    public float unit { get; private set; }       // world units per mock pixel

    public Action<Cue> Raise;

    Vector2 target, finger;
    Vector2 perchPx = new Vector2(0f, Off);

    // Where the ship rides relative to the finger, in mock px (x sideways, y up). The view sets the run's own perch
    // (ShipReach: 1.25 u + 1 mm, the pilot's SHIP PERCH setting) so the ship does not shift when the run takes over.
    public void SetPerch(float xPx, float yPx) { perchPx = new Vector2(xPx, Mathf.Max(8f, yPx)); }
    // The same, in this view's units.
    public Vector2 Perch { get { return perchPx * unit; } }
    float curtainSpeed, dismissedAt;
    bool slowRaised;
    readonly PullBackDetector detector = new PullBackDetector();
    float mmPerUnit, coachAt = -99f;
    int missesSeen;
    bool hitRaised;

    // Millimetres of screen per world unit of this view (the view: from the real screen's density; a pure sim: the
    // mock frame held as a MockScreenMm phone).
    public void SetMmPerUnit(float mm) { mmPerUnit = Mathf.Max(0f, mm); }
    public float MmPerUnit { get { return mmPerUnit > 0f ? mmPerUnit : MockScreenMm / MockH / unit; } }

    public ColdOpenSim() { Begin(MockW * .5f, MockH * .5f, 1f); }

    // Starts the cold open in a view of half extents (halfW, halfH), `unit` world units to a mock pixel.
    public void Begin(float halfW, float halfH, float unit)
    {
        this.halfW = Mathf.Max(halfW, 0.001f);
        this.halfH = Mathf.Max(halfH, 0.001f);
        this.unit = Mathf.Max(unit, 0.00001f);
        beat = Beat.BarsDrop;
        beatTime = clock = worldTime = 0f;
        timeScale = 1f;
        pressed = frozen = selfFrozen = started = false;
        flown = 0f;
        curtainLive = near = passed = skipped = slowRaised = false;
        crossed = pullFired = hitRaised = false;
        crossedAt = -1f; charge01 = 0f; pullMisses = missesSeen = 0; coach = PullBackDetector.Miss.None; coachAt = -99f;
        detector.Reset();
        blinks = retries = pipsLit = 0;
        word = Word.None; wordAt = 0f; wordDismissed = false;
        frozeAt = -1f; lastBlinkAt = -1f;
        ship = new Vector2(0f, -this.halfH - 60f * this.unit);
        target = RestPoint;
        finger = RestPoint - Perch;
        if (Raise != null) Raise(Cue.BarsDrop);
    }

    // The frame changed (rotation, a resized window): lengths follow, the state stays.
    public void Resize(float halfW, float halfH, float unit)
    {
        if (halfW <= 0f || halfH <= 0f || unit <= 0f) return;
        float ky = halfH / this.halfH, kx = halfW / this.halfW;
        this.halfW = halfW; this.halfH = halfH; this.unit = unit;
        ship = Clamp(new Vector2(ship.x * kx, ship.y * ky));
        target = new Vector2(target.x * kx, target.y * ky);
        curtainY *= ky;
    }

    // ---- the frame --------------------------------------------------------------------------------------------

    // A mock "top" (pixels below the top edge) as a height in this view.
    public float Y(float mockTop) { return (.5f - mockTop / MockH) * halfH * 2f; }
    public Vector2 RestPoint { get { return new Vector2(0f, Y(ShipRestTop)); } }
    public float ShipTop { get { return Y(ShipTopLimit); } }
    public float Ceiling { get { return crossed ? ShipTop : Y(CeilingTop); } }
    public float ShipBottom { get { return -halfH + ShipBottomMargin * unit; } }
    public float ShipReachX { get { return Mathf.Max(0f, halfW - ShipSideMargin * unit); } }

    public Vector2 Clamp(Vector2 p) { return Clamp(p, Ceiling); }

    Vector2 Clamp(Vector2 p, float top)
    {
        return new Vector2(Mathf.Clamp(p.x, -ShipReachX, ShipReachX), Mathf.Clamp(p.y, ShipBottom, top));
    }

    // Where the ship sits for a finger at `at`: above it, never under it.
    public Vector2 PerchFor(Vector2 at) { return Clamp(at + Perch); }
    // Where a blink past the curtain lands for a finger at `at`: the same perch, with the whole band open.
    public Vector2 LandFor(Vector2 at) { return Clamp(at + Perch, ShipTop); }

    // ---- input ------------------------------------------------------------------------------------------------

    public bool Scripted { get { return beat == Beat.BarsDrop || beat == Beat.Done; } }
    public bool Running { get { return !frozen && (started || beat == Beat.BarsDrop); } }

    // The finger went down at `at`. True when it was a blink.
    public bool Press(Vector2 at)
    {
        finger = at;
        if (beat == Beat.Done || skipped) return false;
        pressed = true;
        if (Scripted) return false;
        Vector2 to = beat == Beat.TapPast && frozen ? LandFor(at) : PerchFor(at);
        bool far = Vector2.Distance(to, ship) > BlinkMin * unit;
        bool blinked = false;
        if (!started) started = true;
        else if (frozen && far) { Blink(to); blinked = true; }
        // Time that stopped itself only starts again with a blink; a pause the pilot made ends on any press.
        if (frozen && (!selfFrozen || blinked)) Unfreeze();
        if (!frozen) target = PerchFor(at);
        return blinked;
    }

    public void Move(Vector2 at)
    {
        Vector2 was = finger;
        finger = at;
        if (!pressed || frozen || Scripted) return;
        // Steering is the finger moving (the ship's first glide onto a finger that just landed is not).
        flown += Vector2.Distance(at, was) / unit;
        target = PerchFor(at);
    }

    public void Release()
    {
        if (!pressed) return;
        pressed = false;
        if (!started || Scripted || beat == Beat.Snap || beat == Beat.Fire || skipped) return;
        if (!frozen) Freeze(false);
    }

    // SKIP (always on screen), and Android Back.
    public void Skip()
    {
        if (beat == Beat.Done || skipped) return;
        skipped = true;
        beat = Beat.Done;
        beatTime = 0f;
        if (Raise != null) Raise(Cue.Skipped);
    }

    // A tap on the sign puts it out (every prompt can be tapped away); the next word lights as usual.
    public void DismissSign() { if (!wordDismissed) { wordDismissed = true; dismissedAt = clock; } }

    void Freeze(bool self)
    {
        frozen = true;
        selfFrozen = self;
        frozeAt = clock;
        if (Raise != null) Raise(Cue.Freeze);
    }

    void Unfreeze()
    {
        frozen = selfFrozen = false;
        if (Raise != null) Raise(Cue.Unfreeze);
    }

    void Blink(Vector2 to)
    {
        Vector2 from = ship;
        ship = target = to;
        blinks++;
        lastBlinkFrom = from; lastBlinkTo = to; lastBlinkAt = clock;
        if (Raise != null) Raise(Cue.Blink);
        if (curtainLive && beat == Beat.TapPast && Crosses(from.y, to.y, curtainY, unit)) Pass();
    }

    // A blink from below the curtain to above it (pure).
    public static bool Crosses(float fromY, float toY, float curtainY, float unit)
    {
        return fromY < curtainY - CrossBelowPx * unit && toY > curtainY + CrossAbovePx * unit;
    }

    // The curtain is crossed (lesson one). With lesson two ahead the boss stays and the ultimate starts charging;
    // without it this is the pass.
    void Pass()
    {
        crossed = true;
        crossedAt = clock;
        shatterY = curtainY;
        curtainLive = false;
        near = false;
        timeScale = DragFloor;   // (eased back to 1 over PassEaseSeconds: PassEase)
        if (pullLesson)
        {
            Enter(Beat.PullBack);
            detector.Release();
            if (Raise != null) { Raise(Cue.Crossed); Raise(Cue.Shatter); }
            Say(Word.PullBack);
            return;
        }
        passed = true;
        Enter(Beat.Snap);
        if (Raise != null) { Raise(Cue.Passed); Raise(Cue.Shatter); }
        Say(Word.Pause);
    }

    // The pull-only lesson (TriggerLesson): lesson two on its own, as if the curtain had just been passed (crossed: the
    // whole band is open and the lesson draws), with no curtain to shatter and no drag to ease out of.
    void BeginPullOnly()
    {
        pullLesson = true;
        crossed = true;
        crossedAt = clock - PassEaseSeconds;
        timeScale = 1f;
        Enter(Beat.PullBack);
        detector.Release();
        if (pressed) { started = true; target = PerchFor(finger); }   // a finger already down flies at once
        Say(Word.PullBack);
    }

    // The pull (lesson two): the ultimate fires. The tutorial is passed here.
    void PullFire()
    {
        pullFired = true;
        passed = true;
        coach = PullBackDetector.Miss.None;
        Enter(Beat.Fire);
        Say(Word.None);
        if (Raise != null) { Raise(Cue.PullFire); Raise(Cue.Passed); }
    }

    // Lesson two, each frame: the charge builds, and the held finger is the detector's (in millimetres, on real time).
    void StepPull(float dt)
    {
        if (charge01 < 1f)
        {
            charge01 = Mathf.Min(1f, charge01 + dt / ChargeSeconds);
            if (charge01 >= 1f && Raise != null) Raise(Cue.Charged);
        }
        if (!pressed || frozen) { detector.Release(); return; }
        bool pulled = detector.Sample(finger * MmPerUnit, dt);
        if (detector.Misses != missesSeen)
        {
            // an attempt that was not a pull: say what it lacked (once charged; before that there is nothing to fire)
            missesSeen = detector.Misses;
            if (charged) { pullMisses++; coach = detector.LastMiss; coachAt = clock; }
        }
        if (pulled && charged) PullFire();
    }

    void Say(Word w)
    {
        if (word == w && !wordDismissed) return;
        word = w;
        wordAt = clock;
        wordDismissed = false;
        if (w != Word.None && Raise != null) Raise(Cue.Sign);
    }

    void Enter(Beat b) { beat = b; beatTime = 0f; }

    // ---- the clock --------------------------------------------------------------------------------------------

    public void Advance(float dt)
    {
        if (dt <= 0f || beat == Beat.Done) return;
        clock += dt;
        beatTime += dt;

        if (beat == Beat.BarsDrop)
        {
            float k = IntroSim.Ease.Out(Mathf.Clamp01(beatTime / ShipRiseSeconds));
            ship = new Vector2(0f, Mathf.Lerp(-halfH - 60f * unit, RestPoint.y, k));
            worldTime += dt;
            if (beatTime >= HoldSignAt && word == Word.None && !pullOnly) Say(Word.Hold);
            if (beatTime >= BarsDropSeconds)
            {
                ship = target = RestPoint;
                if (pullOnly) { BeginPullOnly(); return; }
                Enter(Beat.Hold);
                if (pressed) { started = true; target = PerchFor(finger); }   // a finger already down flies at once
            }
            return;
        }

        // The scripted drag: time slows as the curtain closes on the ship.
        float gap = curtainLive ? ship.y - curtainY : float.MaxValue;   // negative while the curtain is above
        float d = curtainLive ? -gap / unit : float.MaxValue;           // mock px between ship and curtain above it
        if ((beat == Beat.Curtain || beat == Beat.TapPast) && curtainLive)
        {
            bool nowNear = d < NearPx;
            timeScale = nowNear ? Mathf.Max(DragFloor, (d - DragZeroPx) / DragSpanPx) : 1f;
            if (nowNear && !near) { near = true; if (beat == Beat.Curtain) Say(Word.LetGo); }
            if (nowNear && !slowRaised && !frozen) { slowRaised = true; if (Raise != null) Raise(Cue.Slow); }
            if (!nowNear) slowRaised = false;
            if (d < SelfFreezePx && !frozen) Freeze(true);
        }
        else timeScale = crossed ? PassEase(clock - crossedAt) : 1f;

        float wdt = Running ? dt * timeScale : 0f;
        worldTime += wdt;

        // A sign that was tapped away, in a beat that only the pilot can end, lights again after a while.
        if (wordDismissed && word != Word.None && (beat == Beat.Hold || beat == Beat.TapPast || beat == Beat.PullBack) && clock - dismissedAt >= RelightSeconds)
        {
            wordDismissed = false;
            wordAt = clock;
            if (Raise != null) Raise(Cue.Sign);
        }

        // The ship follows the finger while the world runs (real time: the drag never slows the pilot's own hand).
        if (!frozen)
        {
            float k = 1f - Mathf.Exp(-FollowRate * dt);
            ship = Clamp(Vector2.Lerp(ship, target, k));
        }

        if (curtainLive) curtainY -= curtainSpeed * unit * wdt;

        switch (beat)
        {
            case Beat.Hold:
                if (word == Word.None) Say(Word.Hold);
                if (flown > FlownGoal)
                {
                    Enter(Beat.Curtain);
                    Say(Word.None);
                    // from the boss, and never closer than LET GO needs to have its moment
                    SpawnCurtain(Mathf.Max(Y(CurtainTop), ship.y + (NearPx + 40f) * unit), CurtainSpeed);
                }
                break;
            case Beat.Curtain:
                // Let go before the curtain is close: nothing to read yet, so the first word comes back.
                if (!near && frozen) { if (word != Word.Hold) Say(Word.Hold); }
                else if (!near && word == Word.Hold) Say(Word.None);
                if (near && frozen)
                {
                    Enter(Beat.TapPast);
                    timeScale = 1f;
                    Say(Word.TapPastIt);
                }
                break;
            case Beat.TapPast:
                // The ship is no longer clearly under the curtain, without a blink across it (a hitch carried it up in the
                // drag): no blink could cross from here, so the curtain comes again, above the ship.
                if (curtainLive && curtainY < ship.y + CrossBelowPx * unit)
                {
                    retries++;
                    SpawnCurtain(Mathf.Min(ship.y + RetryAbovePx * unit, ShipTop - (CrossAbovePx + 20f) * unit), RetrySpeed);
                    if (!frozen) Freeze(true); else selfFrozen = true;
                    if (Raise != null) Raise(Cue.Retry);
                }
                if (word != Word.TapPastIt) Say(Word.TapPastIt);
                break;
            case Beat.PullBack:
                if (word != Word.PullBack) Say(Word.PullBack);
                if (coach != PullBackDetector.Miss.None && clock - coachAt >= CoachSeconds) coach = PullBackDetector.Miss.None;
                StepPull(dt);
                break;
            case Beat.Fire:
                if (!hitRaised && beatTime >= BossHitAt) { hitRaised = true; if (Raise != null) Raise(Cue.BossHit); }
                if (beatTime >= FireSeconds)
                {
                    Enter(Beat.Snap);
                    Say(Word.Pause);
                }
                break;
            case Beat.Snap:
                int lit = beatTime < PipsAt ? 0 : Mathf.Min(Pips, 1 + Mathf.FloorToInt((beatTime - PipsAt) / PipStagger));
                while (pipsLit < lit) { pipsLit++; if (Raise != null) Raise(Cue.PipTick); }
                if (beatTime >= SnapSeconds)
                {
                    beat = Beat.Done;
                    beatTime = 0f;
                    if (Raise != null) Raise(Cue.Finished);
                }
                break;
        }
    }

    // The world's pace `t` seconds after the pass: the drag's floor eased back to 1 (pure).
    public static float PassEase(float t)
    {
        float x = Mathf.Clamp01(t / PassEaseSeconds);
        return Mathf.Lerp(DragFloor, 1f, x * x * (3f - 2f * x));
    }

    // The world's pace as the view draws it: the scripted drag while it runs, nothing while it is frozen.
    public float WorldPace { get { return Running ? timeScale : 0f; } }

    // How long a sign that goes by itself is lit at least: its strike flicker, then its reading time (pure).
    public static float SignMinSeconds(Word w)
    {
        int chars = Text(w).Length + (w == Word.Pause ? PauseSub.Length : 0);
        return SignFlickerSeconds + ReadBase + ReadPerChar * chars;
    }

    void SpawnCurtain(float y, float speed)
    {
        curtainLive = true;
        curtainY = y;
        curtainSpeed = speed;
        near = false;
        slowRaised = false;
    }

    // ---- what the view draws (pure functions of the state) ------------------------------------------------------

    // The finger is where the ring says to put it.
    public bool RingOn
    {
        get
        {
            if (skipped) return false;
            if (beat == Beat.Hold) return !pressed;
            if (beat == Beat.TapPast) return frozen;
            if (beat == Beat.PullBack) return !pressed;   // (held: the demonstration draws its own ring, PullDemo)
            return false;
        }
    }

    // Where to touch: under the ship (HOLD), or under the landing point above the curtain (TAP PAST IT).
    public Vector2 RingPoint
    {
        get
        {
            if (beat == Beat.TapPast)
                return new Vector2(Mathf.Clamp(ship.x - Perch.x, -halfW + 40f * unit, halfW - 40f * unit),
                                   Mathf.Min(curtainY + RingAbovePx * unit - Perch.y, ShipTop - Perch.y));
            return ship - Perch;
        }
    }

    // The sign leaves the top band for the bottom when the finger is high, so it is never under it.
    public bool SignAtBottom { get { return pressed && finger.y > (.5f - SignHighShare) * halfH * 2f; } }

    public bool SignVisible { get { return word != Word.None && !wordDismissed && beat != Beat.Done; } }

    public static string Text(Word w)
    {
        switch (w)
        {
            case Word.Hold: return "HOLD";
            case Word.LetGo: return "LET GO";
            case Word.TapPastIt: return "TAP PAST IT";
            case Word.Pause: return "PAUSE";
            case Word.PullBack: return "PULL BACK";
            default: return "";
        }
    }
    public const string PauseSub = "5 A RUN · TOP LEFT";
    // Under PULL BACK: what to do, then (after an attempt that was not a pull) what it lacked.
    // (1.3.0: a relaxed straight pull fires now, PullBackDetector's tug, so the words no longer ask for speed: "FAST" and
    // "LIKE A TRIGGER" taught the hard flick the device test showed players don't make)
    public const string PullSub = "SWIPE DOWN TO FIRE", PullChargingSub = "ULTIMATE CHARGING";
    public const string CoachFaster = "A LITTLE QUICKER", CoachFarther = "A LITTLE FARTHER", CoachStraight = "STRAIGHT DOWN", CoachSteady = "HOLD STILL, THEN PULL";

    public static string CoachLine(PullBackDetector.Miss miss)
    {
        switch (miss)
        {
            case PullBackDetector.Miss.TooSlow: return CoachFaster;
            case PullBackDetector.Miss.TooShort: return CoachFarther;
            case PullBackDetector.Miss.Sideways: return CoachStraight;
            case PullBackDetector.Miss.NotCalm: return CoachSteady;
            default: return PullSub;
        }
    }

    // The line under the sign's word right now.
    public string SubLine
    {
        get
        {
            if (word == Word.Pause) return PauseSub;
            if (word != Word.PullBack) return "";
            if (!charged) return PullChargingSub;
            return CoachLine(coach);
        }
    }

    // ---- lesson two, drawn ----

    // The demonstration is playing (charged, the world running, the finger down or not).
    public bool PullDemoOn { get { return beat == Beat.PullBack && charged && !frozen && !skipped; } }
    // Its loop, as two numbers: how far down the ghost has snapped (0 .. 1) and how strongly it shows (0 .. 1).
    public float PullDemoK
    {
        get
        {
            float t = Mathf.Repeat(clock, PullLoopSeconds) - PullHoldSeconds;
            if (t <= 0f) return 0f;
            float k = Mathf.Clamp01(t / PullSnapSeconds);
            return k * k;   // slow out of the hold, fast into the stop: a snap
        }
    }
    public float PullDemoAlpha
    {
        get
        {
            float t = Mathf.Repeat(clock, PullLoopSeconds);
            if (t < PullHoldSeconds) return Mathf.Clamp01(t / .15f);
            float after = t - PullHoldSeconds - PullSnapSeconds;
            return after <= 0f ? 1f : 1f - Mathf.Clamp01(after / PullFadeSeconds);
        }
    }
    // The shot: 1 at the pull, 0 once it is gone. The boss's flash from the hit: 1 at the hit, 0 after it.
    public float Beam01 { get { return beat == Beat.Fire ? 1f - Mathf.Clamp01(beatTime / BeamSeconds) : 0f; } }
    public float BossHit01
    {
        get
        {
            if (beat != Beat.Fire || beatTime < BossHitAt) return 0f;
            return 1f - Mathf.Clamp01((beatTime - BossHitAt) / BossHitSeconds);
        }
    }
    // Seconds since the pull fired (-1: it has not).
    public float FiredFor { get { return !pullFired ? -1f : beat == Beat.Fire ? beatTime : FireSeconds + (beat == Beat.Snap ? beatTime : 99f); } }

    // The sign strikes like the logo's neon: the intro's letter flicker for its first half second, then steady.
    public float SignAlpha
    {
        get
        {
            if (!SignVisible) return 0f;
            float s = (clock - wordAt) / SignFlickerSeconds;
            return s >= 1f ? 1f : Mathf.Max(.15f, IntroAudio.Level(false, s));
        }
    }

    // Bar i (0, 1) of the logo on its way into the ship's exhaust: 0 on the logo, 1 in the ship.
    public float BarK(int i)
    {
        if (beat != Beat.BarsDrop) return 1f;
        return IntroSim.Ease.Bezier(.5f, 0f, .3f, 1f, Mathf.Clamp01((beatTime - i * .06f) / BarFlightSeconds));
    }
    public bool BarsFlying { get { return beat == Beat.BarsDrop && beatTime < BarFlightSeconds + .1f; } }

    // The logo lets go of the screen as its bars leave it.
    public float LogoAlpha { get { return beat != Beat.BarsDrop ? 0f : 1f - IntroSim.Ease.Std(beatTime / .6f); } }

    // The dim boss: in as the curtain is fired, up and away after the snap.
    public float BossAlpha01
    {
        get
        {
            if (beat == Beat.Curtain) return IntroSim.Ease.Std(beatTime / BossInSeconds);
            if (beat == Beat.PullBack && pullOnly && beatTime < BossInSeconds && !pullFired) return IntroSim.Ease.Std(beatTime / BossInSeconds);
            if (beat == Beat.TapPast || beat == Beat.PullBack || beat == Beat.Fire) return 1f;
            if (beat == Beat.Snap) return 1f - IntroSim.Ease.Std(beatTime / BossAwaySeconds);
            return 0f;
        }
    }
    public float BossRise01 { get { return beat == Beat.Snap ? IntroSim.Ease.Std(beatTime / BossAwaySeconds) : 0f; } }

    // The frozen look: on with the freeze, with the bars' buzz flicker for its first half second.
    public float FreezeBars
    {
        get
        {
            if (!frozen || frozeAt < 0f) return 0f;
            float s = (clock - frozeAt) / FreezeBuzzSeconds;
            return s >= 1f ? .16f : .5f * Mathf.Max(.1f, IntroAudio.Level(true, s));
        }
    }

    public float Shatter01 { get { return !crossed || pullOnly ? 0f : beat == Beat.Done ? 1f : Mathf.Clamp01((clock - crossedAt) / ShatterSeconds); } }

    // Pip i's flight from the sign's bars to its place in the HUD row: 0 at the sign, 1 landed.
    public float PipK(int i)
    {
        if (beat != Beat.Snap && !(beat == Beat.Done && passed)) return 0f;
        if (beat == Beat.Done) return 1f;
        return IntroSim.Ease.Bezier(.2f, .8f, .2f, 1f, Mathf.Clamp01((beatTime - PipsAt - i * PipStagger) / .45f));
    }
}
