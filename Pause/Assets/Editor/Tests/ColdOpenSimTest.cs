using System.Collections.Generic;
using UnityEngine;

// THE FIRST PAUSE on a fake clock (ColdOpenSim, the cold open's pure rules; docs/tutorial.md): the mock's beats and
// timings (C-first-pause.html), the ship above the finger, HOLD done by steering, the curtain's approach and the
// scripted drag, LET GO, time stopping itself, TAP PAST IT accepting only a blink across the curtain, the retry when
// the curtain is dragged through, the snap (shatter, PAUSE, five pips), SKIP at every beat, signs that can be tapped
// away and that never sit under the finger, the whole thing in about ten seconds, and no allocation per frame.
// The built cold open over the real home scene is ColdOpenTest's.
public static class ColdOpenSimTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[COLDSIM] PASS  " : "[COLDSIM] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 120f;
    // A phone-shaped view: 5.7 x 12.35 world units, so one mock pixel is 5.7 / 390 units.
    const float HalfW = 2.85f, HalfH = 6.175f;
    const float U = HalfW * 2f / ColdOpenSim.MockW;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        Frame();
        BarsDrop();
        Hold();
        CurtainHeldTooLong();
        CurtainLetGo();
        TapPastIt();
        DraggedThrough();
        Snap();
        PassPace(1f / 60f);
        PassPace(1f / 30f);
        PauseSignDwell();
        SkipAnywhere();
        Signs();
        TenSeconds();
        Allocations();
        Debug.Log("[COLDSIM] failures: " + fails);
        return fails;
    }

    static bool Near(float a, float b, float eps = 0.02f) { return Mathf.Abs(a - b) <= eps; }

    static ColdOpenSim New(List<ColdOpenSim.Cue> cues = null)
    {
        var sim = new ColdOpenSim();
        if (cues != null) sim.Raise = cues.Add;
        sim.Begin(HalfW, HalfH, U);
        return sim;
    }

    static void Run(ColdOpenSim sim, float seconds) { for (float t = 0f; t < seconds - 1e-5f; t += Dt) sim.Advance(Dt); }

    static int Count(List<ColdOpenSim.Cue> cues, ColdOpenSim.Cue cue)
    {
        int n = 0;
        foreach (var c in cues) if (c == cue) n++;
        return n;
    }

    // Through the bars' drop and HOLD: a finger under the ship, steered sideways. Ends in the Curtain beat, held.
    static Vector2 FlyToCurtain(ColdOpenSim sim)
    {
        Run(sim, ColdOpenSim.BarsDropSeconds + .05f);
        Vector2 finger = sim.ship - new Vector2(0f, ColdOpenSim.Off * U);
        sim.Press(finger);
        for (int i = 0; i < 400 && sim.beat == ColdOpenSim.Beat.Hold; i++)
        {
            finger.x += (i < 60 ? 1.5f : 0f) * U;
            sim.Move(finger);
            sim.Advance(Dt);
        }
        return finger;
    }

    // ... and on, still holding, until the curtain is close (LET GO).
    static Vector2 FlyToNear(ColdOpenSim sim)
    {
        Vector2 finger = FlyToCurtain(sim);
        for (int i = 0; i < 2000 && !sim.near; i++) sim.Advance(Dt);
        return finger;
    }

    static void Frame()
    {
        var sim = New();
        Check("the frame: mock tops map onto the view (0 = top edge, 844 = bottom edge, 422 = the middle)",
              Near(sim.Y(0f), HalfH, 1e-4f) && Near(sim.Y(ColdOpenSim.MockH), -HalfH, 1e-4f) && Near(sim.Y(422f), 0f, 1e-4f));
        Check("the ship rests at 74 % of the way down, in the middle", Near(sim.RestPoint.x, 0f, 1e-5f) && Near(sim.RestPoint.y, sim.Y(ColdOpenSim.MockH * .74f), 1e-4f));
        Vector2 finger = new Vector2(.4f, -1f);
        Vector2 perch = sim.PerchFor(finger);
        Check("the ship rides 64 mock px ABOVE the finger, never under it", Near(perch.x, finger.x, 1e-5f) && Near(perch.y - finger.y, 64f * U, 1e-4f));
        Check("until the curtain is passed the ship flies only in the lower 55 % of the screen (a blink past it may land higher)",
              Near(sim.PerchFor(new Vector2(0f, 99f)).y, sim.Y(ColdOpenSim.MockH * .45f), 1e-4f) && Near(sim.LandFor(new Vector2(0f, 99f)).y, sim.ShipTop, 1e-4f) &&
              sim.Ceiling < sim.ShipTop);
        Check("... and stays inside the lane and the play band wherever the finger goes",
              sim.PerchFor(new Vector2(99f, 99f)).x <= sim.ShipReachX + 1e-5f && sim.PerchFor(new Vector2(99f, 99f)).y <= sim.ShipTop + 1e-5f &&
              sim.PerchFor(new Vector2(-99f, -99f)).x >= -sim.ShipReachX - 1e-5f && sim.PerchFor(new Vector2(-99f, -99f)).y >= sim.ShipBottom - 1e-5f);
        Check("a blink across the curtain is from 16 px under it to 34 px over it (pure)",
              ColdOpenSim.Crosses(-1f, 1f, 0f, U) && !ColdOpenSim.Crosses(-15f * U, 1f, 0f, U) && !ColdOpenSim.Crosses(-1f, 33f * U, 0f, U) &&
              !ColdOpenSim.Crosses(1f, 2f, 0f, U) && !ColdOpenSim.Crosses(-1f, -.5f, 0f, U));
        Check("three words of text and the sign that pays them off",
              ColdOpenSim.Text(ColdOpenSim.Word.Hold) == "HOLD" && ColdOpenSim.Text(ColdOpenSim.Word.LetGo) == "LET GO" &&
              ColdOpenSim.Text(ColdOpenSim.Word.TapPastIt) == "TAP PAST IT" && ColdOpenSim.Text(ColdOpenSim.Word.Pause) == "PAUSE" &&
              ColdOpenSim.PauseSub.StartsWith(score.RealRunPauses + " A RUN") && ColdOpenSim.Pips == score.RealRunPauses);
    }

    static void BarsDrop()
    {
        var cues = new List<ColdOpenSim.Cue>();
        var sim = New(cues);
        Check("it starts on the bars' drop: scripted, the ship below the view, the logo still lit, the bars on the logo",
              sim.beat == ColdOpenSim.Beat.BarsDrop && sim.Scripted && sim.ship.y < -HalfH && Near(sim.LogoAlpha, 1f, 1e-4f) &&
              sim.BarK(0) == 0f && sim.BarK(1) == 0f && Count(cues, ColdOpenSim.Cue.BarsDrop) == 1 && sim.word == ColdOpenSim.Word.None);
        // a finger already down (the tap to start, still held) does nothing yet
        sim.Press(new Vector2(1f, 1f));
        Run(sim, .35f);
        Check("no control during the drop: a press does not move the ship off its rise", sim.ship.x == 0f && !sim.started && sim.flown == 0f && !sim.frozen);
        Check("the bars are on their way, the second just behind the first", sim.BarK(0) > .02f && sim.BarK(0) < 1f && sim.BarK(1) < sim.BarK(0) && sim.BarsFlying);
        Run(sim, ColdOpenSim.HoldSignAt - .35f + Dt);
        Check("HOLD lights at " + ColdOpenSim.HoldSignAt + " s, with one sign cue", sim.word == ColdOpenSim.Word.Hold && sim.SignVisible && Count(cues, ColdOpenSim.Cue.Sign) == 1 && sim.beatTime >= ColdOpenSim.HoldSignAt);
        Run(sim, ColdOpenSim.BarFlightSeconds + .1f - sim.clock);
        Check("by " + (ColdOpenSim.BarFlightSeconds + .1f) + " s the bars have landed in the ship and the logo has let go of the screen", sim.BarK(0) == 1f && sim.BarK(1) == 1f && sim.LogoAlpha == 0f);
        Check("the world scrolls while the ship rises in", sim.worldTime > .9f && sim.Running);
        Run(sim, ColdOpenSim.BarsDropSeconds + .02f - sim.clock);
        Check("at " + ColdOpenSim.BarsDropSeconds + " s the pilot has the ship (HOLD), at rest; a finger held since the tap flies at once",
              sim.beat == ColdOpenSim.Beat.Hold && !sim.Scripted && sim.started && sim.pressed && sim.clock >= ColdOpenSim.BarsDropSeconds && sim.clock < ColdOpenSim.BarsDropSeconds + .05f);

        var idle = New();
        Run(idle, ColdOpenSim.BarsDropSeconds + .05f);
        Check("with no finger down the ship waits at rest, the world waits with it, and the ring shows where to touch: under the ship",
              idle.beat == ColdOpenSim.Beat.Hold && Near(Vector2.Distance(idle.ship, idle.RestPoint), 0f, 1e-4f) && !idle.started && !idle.Running &&
              idle.RingOn && Near(idle.RingPoint.y, idle.ship.y - ColdOpenSim.Off * U, 1e-4f) && Near(idle.RingPoint.x, idle.ship.x, 1e-4f));
        float world = idle.worldTime;
        Run(idle, 1f);
        Check("... for as long as it takes: nothing advances on a clock", idle.beat == ColdOpenSim.Beat.Hold && idle.worldTime == world);
    }

    static void Hold()
    {
        var sim = New();
        Run(sim, ColdOpenSim.BarsDropSeconds + .05f);
        Vector2 finger = sim.ship - new Vector2(0f, ColdOpenSim.Off * U);
        Check("the first press is not a blink (the ship is already above that finger) and starts the world", !sim.Press(finger) && sim.started && sim.Running && !sim.RingOn);
        Run(sim, .3f);
        Check("held still, nothing is flown and HOLD stays", sim.flown < 1f && sim.beat == ColdOpenSim.Beat.Hold && sim.word == ColdOpenSim.Word.Hold);
        finger.x += 30f * U;
        sim.Move(finger);
        Run(sim, .4f);
        Check("the ship follows the finger and sits above it (30 px steered so far: not done)",
              Near(sim.ship.x, finger.x, .01f) && Near(sim.ship.y - finger.y, ColdOpenSim.Off * U, .01f) && sim.flown > 25f && sim.flown < ColdOpenSim.FlownGoal &&
              sim.beat == ColdOpenSim.Beat.Hold);
        finger.x -= 30f * U;
        sim.Move(finger);
        Run(sim, .4f);
        Check("after ~50 px of steering HOLD is done: the curtain is fired, full speed, far away, and the word goes out",
              sim.beat == ColdOpenSim.Beat.Curtain && sim.curtainLive && !sim.near && sim.timeScale == 1f && sim.word == ColdOpenSim.Word.None &&
              sim.curtainY > sim.ship.y && sim.curtainY <= sim.Y(ColdOpenSim.CurtainTop) + 1e-4f);

        var early = New();
        Run(early, ColdOpenSim.BarsDropSeconds + .05f);
        early.Press(early.ship - new Vector2(0f, ColdOpenSim.Off * U));
        Run(early, .1f);
        early.Release();
        Check("letting go freezes the world, already in HOLD: the game's own rule", early.frozen && !early.selfFrozen && !early.Running && early.RingOn);
        Vector2 far = early.ship + new Vector2(120f * U, 60f * U) - new Vector2(0f, ColdOpenSim.Off * U);
        Vector2 before = early.ship;
        Check("a press somewhere else while frozen is a blink: the ship is there at once, and the world runs again",
              early.Press(far) && early.blinks == 1 && Vector2.Distance(early.ship, early.PerchFor(far)) < 1e-4f && early.lastBlinkFrom == before && !early.frozen);
        Check("a blink is not steering: HOLD still wants the 50 px", early.flown < 1f && early.beat == ColdOpenSim.Beat.Hold);
    }

    static void CurtainHeldTooLong()
    {
        var cues = new List<ColdOpenSim.Cue>();
        var sim = New(cues);
        FlyToCurtain(sim);
        float y0 = sim.curtainY;
        Run(sim, .5f);
        Check("the curtain falls at 190 mock px a second while it is far", Near((y0 - sim.curtainY) / U, ColdOpenSim.CurtainSpeed * .5f, 3f) && sim.timeScale == 1f && !sim.near);
        for (int i = 0; i < 2000 && !sim.near; i++) sim.Advance(Dt);
        float gap = (sim.curtainY - sim.ship.y) / U;
        Check("230 px from the ship: LET GO flickers on, time starts to drag, the tape-stop plays once",
              sim.near && Near(gap, ColdOpenSim.NearPx, 3f) && sim.word == ColdOpenSim.Word.LetGo && sim.timeScale < 1f && sim.timeScale > .9f &&
              Count(cues, ColdOpenSim.Cue.Slow) == 1 && sim.beat == ColdOpenSim.Beat.Curtain);
        float last = sim.timeScale, floor = 1f;
        bool monotone = true;
        for (int i = 0; i < 4000 && !sim.frozen; i++)
        {
            sim.Advance(Dt);
            if (sim.frozen) break;
            if (sim.timeScale > last + 1e-4f) monotone = false;
            last = sim.timeScale;
            floor = Mathf.Min(floor, sim.timeScale);
        }
        gap = (sim.curtainY - sim.ship.y) / U;
        Check("held on: time only ever slows, down to 12 % and no further (" + floor.ToString("F3") + ")", monotone && Near(floor, ColdOpenSim.DragFloor, .005f));
        Check("... and stops itself 70 px short of the ship: frozen, by itself, the curtain never reaches the pilot",
              sim.frozen && sim.selfFrozen && gap > ColdOpenSim.SelfFreezePx - 4f && gap <= ColdOpenSim.SelfFreezePx && sim.pressed &&
              Count(cues, ColdOpenSim.Cue.Freeze) == 1 && Count(cues, ColdOpenSim.Cue.Slow) == 1);
        sim.Advance(Dt);
        float held = sim.curtainY;
        Run(sim, 1f);
        Check("frozen: the next word is TAP PAST IT and nothing moves", sim.beat == ColdOpenSim.Beat.TapPast && sim.word == ColdOpenSim.Word.TapPastIt && sim.curtainY == held && !sim.Running);
        Vector2 ship = sim.ship;
        sim.Move(sim.ship + new Vector2(80f * U, 0f));
        Run(sim, .2f);
        Check("time that stopped itself cannot be dragged out of: the held finger moves nothing", sim.ship == ship && sim.frozen);
        sim.Release();
        Check("lifting changes nothing either (it is already frozen), and a press near the ship does not start time",
              sim.frozen && !sim.Press(sim.ship - new Vector2(0f, ColdOpenSim.Off * U)) && sim.frozen && sim.selfFrozen && sim.blinks == 0);
    }

    static void CurtainLetGo()
    {
        var cues = new List<ColdOpenSim.Cue>();
        var sim = New(cues);
        FlyToCurtain(sim);
        Run(sim, .3f);
        sim.Release();
        float y = sim.curtainY;
        Run(sim, .5f);
        Check("let go while the curtain is still far: frozen, the curtain waits, and the first word comes back (nothing else to read yet)",
              sim.frozen && sim.curtainY == y && sim.beat == ColdOpenSim.Beat.Curtain && sim.word == ColdOpenSim.Word.Hold && sim.SignVisible);
        sim.Press(sim.ship - new Vector2(0f, ColdOpenSim.Off * U));
        Run(sim, .1f);
        Check("touch again and it runs on, the word gone", !sim.frozen && sim.curtainY < y && sim.word == ColdOpenSim.Word.None);
        for (int i = 0; i < 2000 && !sim.near; i++) sim.Advance(Dt);
        Run(sim, .2f);
        sim.Release();
        sim.Advance(Dt);
        Check("LET GO, and the pilot does: frozen by their own hand, TAP PAST IT",
              sim.frozen && !sim.selfFrozen && sim.beat == ColdOpenSim.Beat.TapPast && sim.word == ColdOpenSim.Word.TapPastIt);
    }

    static void TapPastIt()
    {
        var cues = new List<ColdOpenSim.Cue>();
        var sim = New(cues);
        FlyToNear(sim);
        Run(sim, .2f);
        sim.Release();
        sim.Advance(Dt);
        Vector2 ring = sim.RingPoint;
        Check("frozen: the ring is above the curtain, over the ship's column, where a finger lands the ship 110 px past it",
              sim.RingOn && Near(ring.x, sim.ship.x, 1e-4f) && Near((ring.y + ColdOpenSim.Off * U - sim.curtainY) / U, ColdOpenSim.RingAbovePx, .5f) &&
              ColdOpenSim.Crosses(sim.ship.y, sim.PerchFor(ring).y, sim.curtainY, U));
        Check("nothing has been passed yet", !sim.passed && Count(cues, ColdOpenSim.Cue.Passed) == 0);

        // a blink that stays under the curtain is a blink, not a pass; time runs on and catches itself again
        Vector2 side = new Vector2(sim.ship.x + 90f * U, sim.ship.y - ColdOpenSim.Off * U);
        bool blinked = sim.Press(side);
        Check("a blink sideways, still under the curtain: a blink, but only a blink across it moves on",
              blinked && sim.blinks == 1 && !sim.passed && sim.beat == ColdOpenSim.Beat.TapPast && !sim.frozen);
        Run(sim, 4f);
        Check("held on from there, time drags and stops itself again: the curtain still never passes the ship",
              sim.frozen && sim.selfFrozen && sim.curtainY > sim.ship.y && !sim.passed && sim.retries == 0);
        sim.Release();

        // the blink across
        Vector2 from = sim.ship;
        ring = sim.RingPoint;
        blinked = sim.Press(ring);
        Check("a tap on the ring blinks the ship past the curtain: passed",
              blinked && sim.passed && sim.beat == ColdOpenSim.Beat.Snap && sim.ship.y > sim.shatterY && from.y < sim.shatterY && !sim.curtainLive && !sim.frozen);
        Check("the cues, in order: the blink, the pass, the shatter, the PAUSE sign",
              cues.IndexOf(ColdOpenSim.Cue.Passed) > cues.LastIndexOf(ColdOpenSim.Cue.Blink) - 1 && Count(cues, ColdOpenSim.Cue.Passed) == 1 &&
              Count(cues, ColdOpenSim.Cue.Shatter) == 1 && cues.IndexOf(ColdOpenSim.Cue.Shatter) > cues.IndexOf(ColdOpenSim.Cue.Passed) &&
              sim.word == ColdOpenSim.Word.Pause && cues.LastIndexOf(ColdOpenSim.Cue.Sign) > cues.IndexOf(ColdOpenSim.Cue.Shatter));
    }

    static void DraggedThrough()
    {
        var cues = new List<ColdOpenSim.Cue>();
        var sim = New(cues);
        Vector2 finger = FlyToNear(sim);
        Run(sim, .1f);
        // while time drags the pilot's own hand is not slowed: steering up at the curtain only meets the self-freeze
        finger.y = sim.curtainY + 80f * U;
        sim.Move(finger);
        Run(sim, .5f);
        Check("steering up into the curtain: time stops itself with the ship still under it, nothing passed",
              !sim.passed && sim.frozen && sim.selfFrozen && sim.ship.y < sim.curtainY && sim.retries == 0 && sim.beat == ColdOpenSim.Beat.TapPast);

        // One long hitch frame can carry the ship across before the freeze lands: still not a pass.
        var hitch = New(cues);
        finger = FlyToNear(hitch);
        finger.y = hitch.curtainY + 120f * U;
        hitch.Move(finger);
        hitch.Advance(.1f);
        hitch.Advance(Dt);
        hitch.Advance(Dt);
        sim = hitch;
        Check("carried through the curtain by a hitch (no blink): not a pass; time stops itself and the curtain comes again, above the ship",
              !sim.passed && sim.beat == ColdOpenSim.Beat.TapPast && sim.retries >= 1 && sim.curtainLive && sim.curtainY > sim.ship.y &&
              sim.frozen && sim.selfFrozen && Count(cues, ColdOpenSim.Cue.Retry) == sim.retries);
        sim.Release();
        Check("... and the ring is above it again", sim.RingOn && sim.RingPoint.y + ColdOpenSim.Off * U > sim.curtainY);
        bool blinked = sim.Press(sim.RingPoint);
        Check("the blink across still ends it", blinked && sim.passed && sim.beat == ColdOpenSim.Beat.Snap);

        // Wherever the pilot parks the ship, the curtain can be passed: flown to the top of its band and held there.
        var high = New();
        finger = FlyToCurtain(high);
        finger.y = HalfH;
        high.Move(finger);
        for (int i = 0; i < 4000 && !high.frozen; i++) high.Advance(Dt);
        high.Advance(Dt);
        high.Release();
        Vector2 land = high.LandFor(high.RingPoint);
        Check("ship held as high as it goes: time still stops with the curtain above it, and the ring's landing point clears the curtain",
              high.frozen && high.beat == ColdOpenSim.Beat.TapPast && high.curtainY > high.ship.y && high.retries == 0 &&
              ColdOpenSim.Crosses(high.ship.y, land.y, high.curtainY, U) && land.y <= high.ShipTop + 1e-4f);
        Check("... and tapping it passes", high.Press(high.RingPoint) && high.passed);
    }

    // The world's pace across the pass, frame by frame at `dt`: from frozen, through the blink, back up to full speed,
    // never a step bigger than .15 a frame (it used to jump from the drag straight to 1).
    static void PassPace(float dt)
    {
        var sim = New();
        FlyToNear(sim);
        Run(sim, .2f);
        sim.Release();
        sim.Advance(dt);
        float last = sim.WorldPace, worst = 0f;
        bool frozen = last == 0f;
        sim.Press(sim.RingPoint);
        bool passed = sim.passed;
        worst = Mathf.Max(worst, Mathf.Abs(sim.WorldPace - last));
        last = sim.WorldPace;
        for (int i = 0; i < Mathf.CeilToInt(1f / dt); i++)
        {
            sim.Advance(dt);
            worst = Mathf.Max(worst, Mathf.Abs(sim.WorldPace - last));
            last = sim.WorldPace;
        }
        Check("the pass at " + Mathf.RoundToInt(1f / dt) + " fps: the world goes from frozen back to full speed with no step over .15 a frame (worst " + worst.ToString("F3") + ")",
              frozen && passed && worst <= .15f + 1e-4f && Mathf.Abs(last - 1f) < 1e-4f &&
              ColdOpenSim.PassEase(0f) == ColdOpenSim.DragFloor && ColdOpenSim.PassEase(ColdOpenSim.PassEaseSeconds) == 1f);
    }

    // PAUSE goes by itself (the snap ends it): it stays lit for its strike and its reading time, sub-line included.
    static void PauseSignDwell()
    {
        var sim = New();
        FlyToNear(sim);
        Run(sim, .2f);
        sim.Release();
        sim.Advance(Dt);
        sim.Press(sim.RingPoint);
        float lit = 0f;
        for (int i = 0; i < 1000 && sim.beat != ColdOpenSim.Beat.Done; i++) { sim.Advance(Dt); if (sim.SignVisible && sim.word == ColdOpenSim.Word.Pause) lit += Dt; }
        Check("PAUSE and \"" + ColdOpenSim.PauseSub + "\" are lit " + lit.ToString("F2") + " s, at least the " + ColdOpenSim.SignMinSeconds(ColdOpenSim.Word.Pause).ToString("F2") + " s they need",
              lit >= ColdOpenSim.SignMinSeconds(ColdOpenSim.Word.Pause) - Dt);
    }

    static void Snap()
    {
        var cues = new List<ColdOpenSim.Cue>();
        var sim = New(cues);
        FlyToNear(sim);
        Run(sim, .2f);
        sim.Release();
        sim.Advance(Dt);
        sim.Press(sim.RingPoint);
        Check("the snap: the boss is still there for a moment, then pulls back", sim.BossAlpha01 > .9f && sim.BossRise01 < .1f && sim.Shatter01 < .1f);
        Run(sim, ColdOpenSim.PipsAt - .05f - sim.beatTime);
        Check((ColdOpenSim.PipsAt - .05f) + " s in: the curtain's pieces are gone, the boss has left, no pip yet",
              sim.Shatter01 == 1f && sim.BossAlpha01 == 0f && sim.pipsLit == 0 && Count(cues, ColdOpenSim.Cue.PipTick) == 0 && sim.PipK(0) == 0f);
        Run(sim, .1f);
        Check("at " + ColdOpenSim.PipsAt + " s the first pip leaves the sign, with its tick", sim.pipsLit == 1 && Count(cues, ColdOpenSim.Cue.PipTick) == 1 && sim.PipK(0) > 0f && sim.PipK(4) == 0f);
        Run(sim, ColdOpenSim.PipStagger * 4f + .6f);
        Check("five pips, five ticks, all landed", sim.pipsLit == 5 && Count(cues, ColdOpenSim.Cue.PipTick) == 5 && sim.PipK(0) == 1f && sim.PipK(4) == 1f);
        sim.Release();
        Check("the pilot keeps the ship through the snap, and letting go no longer freezes anything (the run is next)", !sim.frozen && !sim.Scripted);
        Check("not finished before " + ColdOpenSim.SnapSeconds + " s", sim.beat == ColdOpenSim.Beat.Snap && Count(cues, ColdOpenSim.Cue.Finished) == 0);
        Run(sim, ColdOpenSim.SnapSeconds);
        Check(ColdOpenSim.SnapSeconds + " s after the pass it is over, once: the run begins", sim.beat == ColdOpenSim.Beat.Done && Count(cues, ColdOpenSim.Cue.Finished) == 1 && sim.passed && !sim.skipped);
        int n = cues.Count;
        float clock = sim.clock;
        Run(sim, 1f);
        sim.Press(Vector2.zero);
        sim.Skip();
        Check("nothing happens after the end", cues.Count == n && sim.clock == clock && !sim.skipped);
    }

    static void SkipAnywhere()
    {
        for (int stage = 0; stage < 4; stage++)
        {
            var cues = new List<ColdOpenSim.Cue>();
            var sim = New(cues);
            if (stage == 1) Run(sim, ColdOpenSim.BarsDropSeconds + .2f);
            if (stage == 2) FlyToCurtain(sim);
            if (stage == 3) { FlyToNear(sim); Run(sim, 3f); }
            var at = sim.beat;
            sim.Skip();
            sim.Skip();
            Check("SKIP in " + at + ": over at once, one cue, nothing passed",
                  sim.beat == ColdOpenSim.Beat.Done && sim.skipped && !sim.passed && Count(cues, ColdOpenSim.Cue.Skipped) == 1 &&
                  Count(cues, ColdOpenSim.Cue.Finished) == 0 && !sim.SignVisible && !sim.RingOn);
        }
    }

    static void Signs()
    {
        var sim = New();
        Run(sim, ColdOpenSim.BarsDropSeconds + .05f);
        Run(sim, .6f);
        Check("a sign strikes like the logo's neon and then burns steady", sim.SignAlpha == 1f);
        var flicker = New();
        float low = 1f;
        for (int i = 0; i < 400; i++) { flicker.Advance(Dt); if (flicker.word == ColdOpenSim.Word.Hold) low = Mathf.Min(low, flicker.SignAlpha); }
        Check("... flickering on its way up (as low as " + low.ToString("F2") + ")", low < .5f && low > 0f);
        sim.DismissSign();
        Check("a tap on a sign puts it out", !sim.SignVisible && sim.SignAlpha == 0f && sim.word == ColdOpenSim.Word.Hold);
        Run(sim, .5f);
        Check("... and it stays out (the same word does not relight at once)", !sim.SignVisible);
        var stuck = New();
        Run(stuck, ColdOpenSim.BarsDropSeconds + .05f);
        stuck.DismissSign();
        Run(stuck, ColdOpenSim.RelightSeconds - .5f);
        bool dark = !stuck.SignVisible;
        Run(stuck, 1f);
        Check("... but a pilot still waiting on HOLD six seconds later gets the word back", dark && stuck.SignVisible && stuck.word == ColdOpenSim.Word.Hold && stuck.beat == ColdOpenSim.Beat.Hold);
        Vector2 finger = sim.ship - new Vector2(0f, ColdOpenSim.Off * U);
        sim.Press(finger);
        for (int i = 0; i < 300 && sim.beat == ColdOpenSim.Beat.Hold; i++) { finger.x += 1.5f * U; sim.Move(finger); sim.Advance(Dt); }
        for (int i = 0; i < 2000 && !sim.near; i++) sim.Advance(Dt);
        Check("the next word lights as usual", sim.word == ColdOpenSim.Word.LetGo && sim.SignVisible);

        Check("the finger is low: the sign is in the top band", !sim.SignAtBottom);
        sim.Move(new Vector2(0f, HalfH * .5f));
        Check("the finger goes high (above 46 % of the screen): the sign moves to the bottom, never under the finger", sim.SignAtBottom);
        sim.Move(new Vector2(0f, -HalfH * .2f));
        Check("... and back to the top when the finger comes down", !sim.SignAtBottom);
        sim.Release();
        sim.Move(new Vector2(0f, HalfH * .5f));
        Check("no finger down: the top band", !sim.SignAtBottom);
    }

    // The mock's promise: about ten seconds from TAP TO START to a live run for a pilot who does what the words say
    // (Pace times that since 2026-12-13: the first launch is slowed down).
    static void TenSeconds()
    {
        var sim = New();
        FlyToNear(sim);
        Run(sim, .25f);          // reads LET GO
        sim.Release();
        Run(sim, .6f);           // reads TAP PAST IT
        sim.Press(sim.RingPoint);
        float control = ColdOpenSim.BarsDropSeconds;
        for (int i = 0; i < 2000 && sim.beat != ColdOpenSim.Beat.Done; i++) sim.Advance(Dt);
        Check("in control at " + control.ToString("F1") + " s, in the run after " + sim.clock.ToString("F1") + " s (about ten, times the pace)",
              control <= 1.5f * ColdOpenSim.Pace && sim.beat == ColdOpenSim.Beat.Done && sim.passed && sim.clock > 6f && sim.clock < 12f * ColdOpenSim.Pace);
    }

    static void Allocations()
    {
        var sim = New();
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        Vector2 finger = sim.ship;
        long bytes = TestHarness.AllocatedBytes(() =>
        {
            for (int i = 0; i < 1200; i++)
            {
                if (i == 200) sim.Press(finger);
                if (i > 200) { finger.x = Mathf.Sin(i * .05f); sim.Move(finger); }
                sim.Advance(Dt);
                float a = sim.SignAlpha + sim.BarK(0) + sim.BossAlpha01 + sim.FreezeBars + sim.PipK(2) + sim.RingPoint.x + sim.Shatter01 + sim.LogoAlpha;
                if (a < -1e9f) break;
            }
        });
        Check("ten seconds of the cold open's clock allocate nothing (" + bytes + " B)", meter && bytes == 0);
    }
}
