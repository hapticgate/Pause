using System.Collections.Generic;
using UnityEngine;

// The home intro's pure parts on a fake clock (IntroSim, IntroLayout,
// IntroLaunch, Haptics): the HapticGate mark's ripple (the brand's tap spring),
// its fold onto the pause bars, the sign's timings and order, the sound cues on
// that timeline (the mark's thumps, the HapticGate clip once with its hit on
// the fold, the music at the surge), a tap folding the mark and fast-forwarding
// after that, the 0.15 s lockout, the hand-off's end state, cold start only,
// and no allocation per frame. The built intro over the real home scene is
// HomeIntroTest's.
public static class IntroSimTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[INTROSIM] PASS  " : "[INTROSIM] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 120f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Curves();
            NaturalRun();
            FastForward();
            FirstLaunchNoRush();
            HandOff();
            Layout();
            ColdStartOnly();
            IntoPlay();
            HapticsGate();
            Allocations();
        }
        finally { IntroLaunch.Reset(); Haptics.ResetHooks(); }
        Debug.Log("[INTROSIM] failures: " + fails);
        return fails;
    }

    static bool Near(float a, float b, float eps = 0.02f) { return Mathf.Abs(a - b) <= eps; }

    static void Curves()
    {
        Check("cubic-bezier matches CSS 'ease' at the midpoint (0.802)", Near(IntroSim.Ease.Std(.5f), .8024f, .003f));
        Check("the easings start at 0 and end at 1", IntroSim.Ease.Bezier(.65f, 0f, .3f, 1f, 0f) == 0f && IntroSim.Ease.Bezier(.65f, 0f, .3f, 1f, 1f) == 1f);

        // the mark's ripple: the brand page's spring
        bool alternating = true;
        for (int k = 0; k < IntroSim.MarkBars; k++) alternating &= (k % 2 == 1) == (IntroSim.Push(k) > 0f);
        Check("the push alternates left / right from the top bar (left), hardest in the middle (6), 4.65 at the ends",
              alternating && Near(Mathf.Abs(IntroSim.Push(3)), 6f, 1e-5f) && Near(Mathf.Abs(IntroSim.Push(0)), 4.65f, 1e-4f) && Near(Mathf.Abs(IntroSim.Push(6)), 4.65f, 1e-4f));
        bool still = true, staggered = true, capped = true, settles = true, leftFirst = true;
        float peak0 = 0f, peak1 = 0f;
        for (int k = 0; k < IntroSim.MarkBars; k++)
        {
            float kick = IntroSim.KickAt(0, k);
            still &= IntroSim.BarOffsetAt(k, kick - .001f) == 0f && IntroSim.MarkAlphaAt(k, kick) == 0f && IntroSim.MarkAlphaAt(k, kick + IntroSim.ArriveSeconds + 1e-4f) == 1f;
            staggered &= Near(IntroSim.KickAt(0, k) - IntroSim.KickAt(0, 0), k * .028f, 1e-5f);
            float first = 0f, second = 0f;
            for (float t = kick; t < IntroSim.TapAt[1]; t += 1f / 240f)
            {
                float x = IntroSim.BarOffsetAt(k, t);
                capped &= Mathf.Abs(x) <= IntroSim.SpringCap;
                if (Mathf.Abs(x) > Mathf.Abs(first)) first = x;
            }
            for (float t = IntroSim.KickAt(1, k); t < IntroSim.OpenAt; t += 1f / 240f) second = Mathf.Max(second, Mathf.Abs(IntroSim.BarOffsetAt(k, t)));
            settles &= Mathf.Abs(IntroSim.BarOffsetAt(k, IntroSim.TapAt[1] - .01f)) < .1f;
            leftFirst &= (first > 0f) == (IntroSim.Push(k) > 0f);
            if (k == 3) { peak0 = Mathf.Abs(first); peak1 = second; }
        }
        Check("each bar appears as its push lands, 28 ms after the one above", still && staggered);
        Check("pushed the way the brand pushes, never more than 9 units off line, settled again before the second tap", leftFirst && capped && settles);
        Check("the middle bar swings nearly the whole 9 units on the arrival (" + peak0.ToString("F2") + "), less on the softer second tap (" + peak1.ToString("F2") + ")",
              peak0 > 7f && peak0 <= 9f && peak1 < peak0 - 2f && peak1 > 3f);
        // the fold
        bool order = IntroSim.StraightenAtO(0f) == 0f && IntroSim.StraightenAtO(IntroSim.StraightenAt + IntroSim.StraightenSeconds) == 1f &&
                     IntroSim.GroupTurnAt(IntroSim.TurnAt) == 0f && IntroSim.GroupTurnAt(IntroSim.TurnAt + IntroSim.TurnSeconds) == 1f &&
                     IntroSim.GroupMoveAt(IntroSim.MoveAt) == 0f && IntroSim.GroupMoveAt(IntroSim.MoveAt + IntroSim.MoveSeconds) == 1f &&
                     IntroSim.TurnAt + IntroSim.TurnSeconds <= IntroSim.MergeAt0(IntroSim.MarkBars - 1) + IntroSim.MergeSeconds * .5f;
        bool merge = true, onLine = true;
        int first0 = 0, first1 = 0;
        for (int k = 0; k < IntroSim.MarkBars; k++)
        {
            float start = IntroSim.MergeAt0(k);
            merge &= IntroSim.MergeAtO(k, start) == 0f && IntroSim.MergeAtO(k, start + IntroSim.MergeSeconds) == 1f &&
                     (k == 0 || Near(start - IntroSim.MergeAt0(k - 1), .025f, 1e-5f));
            onLine &= IntroSim.BarOffsetAt(k, IntroSim.OpenAt + IntroSim.StraightenAt + IntroSim.StraightenSeconds) == 0f;
            if (IntroSim.Target(k) == 0) first0++; else first1++;
        }
        Check("the fold: the ripple straightens, the stack turns a quarter while it travels, then the bars merge, 25 ms apart",
              order && merge && onLine && IntroSim.MergeAt0(IntroSim.MarkBars - 1) + IntroSim.MergeSeconds < IntroSim.BarsAt);
        Check("the top four bars make the first (taller) pause bar, the bottom three the second", first0 == 4 && first1 == 3 && IntroSim.Target(3) == 0 && IntroSim.Target(4) == 1);

        Check("HAPTICGATE types in from 0.5 s, a letter every 40 ms, and backspaces away within 0.25 s of the fold",
              WordAt(.49f) == 0 && WordAt(.505f) == 1 && WordAt(.5f + .04f * 4.5f) == 5 && WordAt(1.2f) == 10 && WordAt(IntroSim.OpenAt + .1f) > 0 &&
              WordAt(IntroSim.OpenAt + .1f) < 10 && WordAt(IntroSim.OpenAt + .26f) == 0);
        Check("the black stays whole until 0.15 s after the fold, then lifts by 0.9 s",
              IntroSim.CurtainAt(-1f) == 1f && IntroSim.CurtainAt(.15f) == 1f && IntroSim.CurtainAt(.5f) > 0f && IntroSim.CurtainAt(.5f) < 1f && IntroSim.CurtainAt(.9f) == 0f);

        Check("bars: dark before 1.0 s, then the stepped buzz (on, off, on, 0.2, on)",
              IntroSim.BarsAlphaAt(.99f) == 0f && IntroSim.BarsAlphaAt(1.01f) == 1f && IntroSim.BarsAlphaAt(1.1f) == 0f &&
              IntroSim.BarsAlphaAt(1.17f) == 1f && IntroSim.BarsAlphaAt(1.23f) == .2f && IntroSim.BarsAlphaAt(1.35f) == 1f && IntroSim.BarsAlphaAt(9f) == 1f);
        float[] at = { 1.5f, 1.7f, 1.85f, 2.05f, 2.2f };
        bool letters = true;
        for (int i = 0; i < IntroSim.Letters; i++)
        {
            float len = IntroSim.LetterSeconds[i];
            letters &= IntroSim.LetterAt[i] == at[i] && len >= .45f && len <= .55f;
            letters &= IntroSim.LetterAlphaAt(i, at[i] - .01f) == 0f && IntroSim.LetterAlphaAt(i, at[i] + .01f) == 1f;
            letters &= IntroSim.LetterAlphaAt(i, at[i] + len * .27f) == 0f && IntroSim.LetterAlphaAt(i, at[i] + len * .42f) == .8f;
            letters &= IntroSim.LetterAlphaAt(i, at[i] + len * .9f) == .4f && IntroSim.LetterAlphaAt(i, at[i] + len + .001f) == 1f;
        }
        Check("letters: P 1.5, A 1.7, U 1.85, S 2.05, E 2.2, each a stepped flicker that ends lit", letters);
        Check("surge: 1 before 2.5 s, peak 1.9 at 2.625 s, back to exactly 1 at 3.0 s",
              IntroSim.SignBrightnessAt(2.49f) == 1f && Near(IntroSim.SignBrightnessAt(2.625f), 1.9f, .01f) && IntroSim.SignBrightnessAt(3.0f) == 1f &&
              IntroSim.SignBrightnessAt(2.8f) > 1f && IntroSim.SignBrightnessAt(2.8f) < 1.9f);
    }

    // HAPTICGATE's letters at intro time t (a fresh sim run there).
    static int WordAt(float t)
    {
        var sim = new IntroSim();
        while (sim.time < t - 1e-5f) sim.Advance(Mathf.Min(Dt, t - sim.time));
        return sim.WordShown;
    }

    sealed class Log
    {
        public readonly List<string> events = new List<string>();
        public readonly List<float> at = new List<float>();
        public IntroSim sim;
        public float gateFrom = -1f;
        public Log(IntroSim s)
        {
            sim = s;
            s.Beat = i => Add("beat");
            s.GateSound = from => { Add("gate"); gateFrom = from; };
            s.Folded = () => Add("fold");
            s.BarsOn = () => Add("bars");
            s.LetterLit = i => Add("letter" + i);
            s.Surge = () => Add("surge");
            s.BecameReady = () => Add("ready");
            s.HandOffBegan = () => Add("handoff");
            s.Finished = () => Add("done");
        }
        void Add(string e) { events.Add(e); at.Add(sim.time); }
        public int Count(string e) { int n = 0; foreach (var x in events) if (x == e) n++; return n; }
        public float At(string e) { for (int i = 0; i < events.Count; i++) if (events[i] == e) return at[i]; return -1f; }
    }

    const string NaturalOrder = "beat,gate,beat,fold,bars,letter0,letter1,letter2,letter3,letter4,surge,ready";

    static void NaturalRun()
    {
        var sim = new IntroSim();
        var log = new Log(sim);
        Check("starts on black, at speed 1, nothing of the mark yet", sim.stage == IntroSim.Stage.Closed && sim.Speed == 1f && sim.CurtainAlpha == 1f && sim.MarkAlpha(0) == 0f && sim.WordShown == 0);
        float worldAtStart = sim.WorldScale, veilAtStart = sim.VeilAlpha;
        while (sim.time < 1.0f) sim.Advance(Dt);
        bool up = true;
        for (int k = 0; k < IntroSim.MarkBars; k++) up &= sim.MarkAlpha(k) == 1f && sim.Merge(k) == 0f && sim.GroupTurn == 0f && sim.Straighten == 0f;
        Check("1.0 s in the mark is up, every bar in its place, and HAPTICGATE is typed in full", up && sim.WordShown == IntroSim.WordLetters && sim.stage == IntroSim.Stage.Closed);
        Check("the world waits pushed out (1.25) and dimmed to 15 % under the black", worldAtStart == 1.25f && Near(veilAtStart, .85f, .001f));
        Check("the unlit sign: dark moon (alpha 0.5, brightness 0.12), no letter lit",
              Near(sim.MoonAlpha, .5f, .001f) && Near(sim.MoonBrightness, .12f, .001f) && sim.BarsAlpha == 0f && sim.LetterAlpha(0) == 0f && sim.UnlitAlpha == 1f);
        while (sim.stage == IntroSim.Stage.Closed) sim.Advance(Dt);
        Check("the mark folds by itself at 1.6 s (" + sim.time.ToString("F3") + ")", Near(sim.time, 1.6f, Dt * 1.01f));
        while (sim.stage == IntroSim.Stage.Open) sim.Advance(Dt);
        Check("TAP TO START at open + 3.2 s = 4.8 s (" + sim.time.ToString("F3") + "), half a second sooner than the gate's 5.3 s", sim.stage == IntroSim.Stage.Ready && Near(sim.time, 4.8f, Dt * 1.01f));
        Check("events in order: " + string.Join(",", log.events), string.Join(",", log.events) == NaturalOrder);
        Check("two ripples before the fold (0.25 s, 1.05 s)", Near(log.at[0], .25f, Dt * 1.01f) && Near(log.at[2], 1.05f, Dt * 1.01f));
        Check("the HapticGate clip starts once at 0.49 s, from its start, so its latch hit (1.11 s in) lands on the fold at 1.6 s (" + log.At("gate").ToString("F3") + ", from " + log.gateFrom.ToString("F4") + ")",
              log.Count("gate") == 1 && Near(log.At("gate"), .49f, Dt * 1.01f) && log.gateFrom >= 0f && log.gateFrom < Dt * 1.01f &&
              Near(log.At("gate") - log.gateFrom + IntroSim.GateHit, log.At("fold"), Dt * 1.01f) && IntroSim.GateHit == GateAudio.OpenImpactSeconds);
        bool timeline = Near(log.At("fold"), 1.6f, .05f) && Near(log.At("bars"), 1.6f + 1f, .05f) && Near(log.At("surge"), 1.6f + 2.5f, .05f) && Near(log.At("ready"), 1.6f + 3.2f, .05f);
        float[] letterAt = { 1.5f, 1.7f, 1.85f, 2.05f, 2.2f };
        for (int i = 0; i < IntroSim.Letters; i++) timeline &= Near(log.At("letter" + i), 1.6f + letterAt[i], .05f);
        Check("the timeline within 50 ms: fold 1.6, bars open + 1.0, P A U S E open + 1.5 / 1.7 / 1.85 / 2.05 / 2.2, surge (music) open + 2.5, TAP TO START open + 3.2", timeline);
        bool gone = true;
        for (int k = 0; k < IntroSim.MarkBars; k++) gone &= sim.MarkAlpha(k) == 0f && sim.Landed(k);
        Check("at TAP TO START the mark has landed and handed over, the black and HAPTICGATE are gone and the whole sign is lit",
              gone && sim.CurtainGone && sim.CurtainAlpha == 0f && sim.WordShown == 0 &&
              sim.BarsAlpha == 1f && sim.LetterAlpha(4) == 1f && sim.SignBrightness == 1f && sim.UnlitAlpha == 0f && sim.WorldScale == 1f);
        Check("the prompt fades in over 0.3 s", sim.PromptAlpha >= 0f && sim.PromptAlpha < .1f);
        for (int i = 0; i < 60; i++) sim.Advance(Dt);   // 0.5 s later: 4.2 s after opening
        Check("... then blinks", sim.PromptAlpha > 0f && sim.PromptAlpha <= 1f);
        Check("the moon is lit and stays lit; the backdrop's veil has lifted",
              sim.MoonAlpha == 1f && Near(sim.MoonBrightness, 1f, .05f) && sim.VeilAlpha < .01f && sim.GlowAlpha > .55f);
        float turn0 = sim.MoonTurn;
        for (int i = 0; i < 120 * 10; i++) sim.Advance(Dt);
        Check("the moon turns on its axis half a turn of longitude per 40 s (pi/4 in 10 s)", Near(sim.MoonTurn - turn0, Mathf.PI / 4f, .01f));
        bool lowSeen = false, highSeen = false;
        for (int i = 0; i < 120 * 3; i++) { sim.Advance(Dt); lowSeen |= sim.PromptAlpha == IntroSim.BlinkLow; highSeen |= sim.PromptAlpha == 1f; }
        Check("the prompt blinks between 1 and 0.25", lowSeen && highSeen);
        for (int i = 0; i < 120 * 60; i++) sim.Advance(Dt);
        Check("with no tap it waits on TAP TO START for good (no hand-off, the menu stays held)",
              sim.stage == IntroSim.Stage.Ready && log.Count("handoff") == 0 && sim.DockK == 0f && sim.ButtonK(0) == 0f);
    }

    // The first launch (user, 2026-12-13: "folks cannot skip it"): taps before TAP TO START are dropped.
    static void FirstLaunchNoRush()
    {
        var sim = new IntroSim { noRush = true };
        var log = new Log(sim);
        sim.Advance(.3f);
        Check("first launch: a tap on the mark does not fold it", !sim.Tap() && sim.stage == IntroSim.Stage.Closed && sim.tapsTaken == 0 && log.Count("fold") == 0);
        while (sim.stage == IntroSim.Stage.Closed) sim.Advance(Dt);
        Check("first launch: the mark folds on its own time (" + sim.real.ToString("F2") + " s)", sim.stage == IntroSim.Stage.Open && Near(sim.real, IntroSim.OpenAt, .03f));
        Check("first launch: taps after the fold never speed it up", !sim.Tap() && !sim.Tap() && sim.Speed == 1f);
        while (sim.stage != IntroSim.Stage.Ready && sim.real < 20f) sim.Advance(Dt);
        Check("first launch: the whole show plays at its own pace (" + sim.real.ToString("F2") + " s)", Near(sim.real, IntroSim.OpenAt + IntroSim.ReadyAt, .03f));
        Check("first launch: TAP TO START still starts", sim.Tap() && sim.stage == IntroSim.Stage.HandOff);
    }

    static void FastForward()
    {
        var sim = new IntroSim();
        var log = new Log(sim);
        sim.Advance(.1f);
        Check("a tap in the first 0.15 s is ignored", !sim.Tap() && sim.Speed == 1f && sim.tapsTaken == 0 && sim.stage == IntroSim.Stage.Closed);
        sim.Advance(.1f);
        Check("a tap on the mark folds it at once, at normal speed",
              sim.Tap() && sim.stage == IntroSim.Stage.Open && sim.time == IntroSim.OpenAt && sim.Speed == 1f && log.Count("fold") == 1);
        Check("... the HapticGate clip starts right on its latch hit, before the fold's event, once; the ripples it skipped never play late",
              string.Join(",", log.events) == "gate,fold" && log.gateFrom == IntroSim.GateHit && sim.GateSoundStarted && sim.BeatsFired == IntroSim.TapAt.Length);
        bool shown = true;
        for (int k = 0; k < IntroSim.MarkBars; k++) shown &= sim.MarkAlpha(k) == 1f;
        Check("... and the whole mark is there to fold, even tapped before it arrived", shown);
        Check("taps after the fold raise the speed to 2.5x, then 4x, capped", sim.Tap() && sim.Speed == 2.5f && sim.Tap() && sim.Speed == 4f && sim.Tap() && sim.Speed == 4f);
        float real = sim.real;
        while (sim.stage != IntroSim.Stage.Ready && sim.real < 20f) { sim.Advance(Dt); real = sim.real; }
        Check("fast-forwarded, the rest still plays once each, in order (" + string.Join(",", log.events) + ")",
              string.Join(",", log.events) == "gate,fold,bars,letter0,letter1,letter2,letter3,letter4,surge,ready");
        Check("... it only takes less time: " + real.ToString("F2") + " s instead of 4.8 s", Near(real, .2f + 3.2f / 4f, .03f));
        Check("TAP TO START is back at normal speed", sim.Speed == 1f && sim.stage == IntroSim.Stage.Ready);

        // the tap after the clip has begun: no second clip (the view moves the one playing to the hit)
        sim = new IntroSim();
        log = new Log(sim);
        while (sim.time < 1.0f) sim.Advance(Dt);
        Check("a tap at 1.0 s folds the mark; the clip that began at 0.49 s is not started again, the second ripple never comes",
              sim.Tap() && sim.stage == IntroSim.Stage.Open && log.Count("gate") == 1 && log.Count("fold") == 1 && log.Count("beat") == 1);
        while (sim.stage != IntroSim.Stage.Ready) sim.Advance(Dt);
        Check("... and every later event fires once", log.Count("surge") == 1 && log.Count("letter4") == 1 && log.Count("gate") == 1 && log.Count("fold") == 1 && log.Count("beat") == 1);

        // a tap in the middle of the ignition
        sim = new IntroSim();
        log = new Log(sim);
        while (sim.Open < 1.6f) sim.Advance(Dt);
        Check("a tap mid-ignition speeds the rest up, it does not light the sign at once",
              sim.Tap() && sim.Speed == 2.5f && sim.stage == IntroSim.Stage.Open && sim.LetterAlpha(4) == 0f && log.Count("letter4") == 0);
        while (sim.stage == IntroSim.Stage.Open) sim.Advance(Dt);
        Check("... and the remaining letters and the surge still fire once each",
              log.Count("letter4") == 1 && log.Count("surge") == 1 && log.Count("letter0") == 1 && log.Count("ready") == 1);

        // a huge frame cannot lose events
        sim = new IntroSim();
        log = new Log(sim);
        sim.Advance(30f);
        Check("one enormous step still fires everything once, in order", string.Join(",", log.events) == NaturalOrder && sim.stage == IntroSim.Stage.Ready && log.gateFrom == IntroSim.GateHit);
    }

    static void HandOff()
    {
        var sim = new IntroSim();
        var log = new Log(sim);
        while (sim.stage != IntroSim.Stage.Ready) sim.Advance(Dt);
        sim.buttons = 6;
        Check("the tap on TAP TO START begins the hand-off", sim.Tap() && sim.stage == IntroSim.Stage.HandOff && log.Count("handoff") == 1);
        Check("taps during the hand-off do nothing", !sim.Tap() && !sim.Tap() && log.Count("handoff") == 1);
        Check("at the tap: the moon is still there, nothing has moved yet",
              sim.MoonLeaveK == 0f && sim.WipeK == 0f && sim.DockK == 0f && sim.ButtonK(0) == 0f && sim.ButtonK(5) == 0f);
        Check("six rows take 1.45 s (0.55 + 5 x 0.07 + 0.55)", Near(IntroSim.HandOffSeconds(6), 1.45f, .0001f) && Near(IntroSim.HandOffSeconds(9), 1.66f, .0001f));
        Check("never shorter than the moon's second, whatever the rows", IntroSim.HandOffSeconds(1) >= 1.05f);

        bool overshoot = false, staggered = true, promptGone = false, order = true;
        float prevWipe = 0f, prevDock = 0f;
        while (sim.stage == IntroSim.Stage.HandOff)
        {
            sim.Advance(Dt);
            float h = sim.handOff;
            if (sim.stage != IntroSim.Stage.HandOff) break;
            for (int i = 0; i < 6; i++) overshoot |= sim.ButtonK(i) > 1.001f;
            for (int i = 1; i < 6; i++) staggered &= sim.ButtonK(i) <= sim.ButtonK(i - 1) + .2f;
            if (h < .55f) order &= sim.ButtonK(0) == 0f;
            if (h > .55f + .07f * 5f + .001f) order &= sim.ButtonK(5) > 0f;
            if (h < .62f) order &= sim.ButtonK(1) == 0f;
            if (h >= .25f) promptGone |= sim.PromptAlpha == 0f;
            order &= sim.WipeK >= prevWipe - 1e-4f && sim.DockK >= prevDock - 1e-4f;
            prevWipe = sim.WipeK; prevDock = sim.DockK;
            if (h < .15f) order &= sim.WipeK == 0f;
            if (h < .2f) order &= sim.DockK == 0f;
            if (h >= 1.0f) order &= sim.MoonLeaveK == 1f && sim.DockK == 1f;
            if (h >= 1.05f) order &= sim.WipeK == 1f;
        }
        Check("the rows roll in 70 ms apart, 0.55 s each, with a slight overshoot", overshoot && staggered && order);
        Check("the prompt is gone 0.2 s after the tap", promptGone);
        Check("done when the last row has landed (" + sim.handOff.ToString("F3") + " s), once", sim.stage == IntroSim.Stage.Done && Near(sim.handOff, 1.45f, Dt * 1.01f) && log.Count("done") == 1);
        bool rows = true;
        for (int i = 0; i < 6; i++) rows &= sim.ButtonK(i) == 1f;
        Check("end state: the logo is docked (exactly 1), every row is in place (exactly 1), the moon and the prompt are gone",
              sim.DockK == 1f && rows && sim.WipeK == 1f && sim.MoonAlpha == 0f && sim.PromptAlpha == 0f && sim.ButtonsLanded && sim.BarsHum == 1f && sim.SignBrightness == 1f);
        float t = sim.time;
        sim.Advance(1f);
        Check("after that it is inert", sim.time == t && !sim.Tap() && log.Count("done") == 1 && !sim.Running);
    }

    static void Layout()
    {
        var l = IntroLayout.Compute(3.9f, 8.44f);   // the mock's shape, 100 px per unit
        Check("mock shape: one mock pixel is the same on both axes", Near(l.unit, .01f, 1e-6f));
        Check("the mark's box is 132 px, centred 368 px down; HAPTICGATE 214 px wide, 470 px down, both centred",
              Near(l.markUnit * IntroSim.MarkBox, 1.32f, 1e-5f) && Near(l.markCentre.y, 4.22f - 3.68f, 1e-4f) && l.markCentre.x == 0f &&
              Near(l.wordWidth, 2.14f, 1e-5f) && Near(l.wordCentre.y, 4.22f - 4.70f, 1e-4f) && l.wordCentre.x == 0f);
        float spanL = 0f, spanR = 0f;
        for (int k = 0; k < IntroSim.MarkBars; k++)
        {
            Vector2 c = l.MarkBarCentre(k);
            spanL = Mathf.Min(spanL, c.x - IntroSim.MarkBarW * .5f * l.markUnit);
            spanR = Mathf.Max(spanR, c.x + IntroSim.MarkBarW * .5f * l.markUnit);
        }
        Check("the bars sit in the box as the brand draws them: the top one at x 0, the bottom one ending at 105, 13 units apart",
              Near(spanL, -.66f, 1e-4f) && Near(spanR, .66f, 1e-4f) && Near(l.MarkBarCentre(0).y - l.MarkBarCentre(1).y, 13f * l.markUnit, 1e-5f) &&
              Near(l.MarkBarCentre(0).y, (52.5f - 13.5f) * l.markUnit, 1e-5f));
        Check("the moon is 56 % of the width at the top centre", Near(l.moonSize / 3.9f, .564f, .001f) && Near(l.moonCentre.y, 4.22f - 1.5f, 1e-4f) && l.moonCentre.x == 0f);
        Check("the sign starts at the centre of the screen", l.logoCentre.x == 0f && Near(l.logoCentre.y, 4.22f - 3.9f, 1e-4f) && Near(l.logoSize, 4.2f, 1e-4f));
        // the mock's seam targets: left 49 top 361 8 x 88, left 64 top 361 8 x 63 (px)
        Rect a = IntroLayout.BarRect(0, l.logoCentre, Vector2.one * l.logoSize), b = IntroLayout.BarRect(1, l.logoCentre, Vector2.one * l.logoSize);
        Check("the pause bars are where the mock puts them (first bar " + a + ")",
              Near(a.xMin, -1.95f + .49f, .03f) && Near(a.yMax, 4.22f - 3.61f, .03f) && Near(a.height, .88f, .04f) &&
              Near(b.xMin, -1.95f + .64f, .03f) && Near(b.height, .63f, .03f) && Near(a.width, .08f, .06f));
        bool cols = IntroLayout.Columns.Length == IntroSim.Letters + 2 && IntroLayout.Columns[0] == 0f && IntroLayout.Columns[IntroSim.Letters + 1] == 1f;
        for (int i = 1; i < IntroLayout.Columns.Length; i++) cols &= IntroLayout.Columns[i] > IntroLayout.Columns[i - 1];
        Check("the six column ranges (bars, P, A, U, S, E) tile the whole image with no gap or overlap", cols);
        Check("both bars sit inside the bars' column range", IntroLayout.Bars[0].xMax < IntroLayout.Bars[1].xMin && IntroLayout.Bars[1].xMax < IntroLayout.Columns[1]);

        var wide = IntroLayout.Compute(16f, 10f);   // a tablet in landscape
        Check("wide screens: sizes follow the height", Near(wide.unit, 10f / 844f, 1e-5f) && wide.moonSize < 3f && wide.markUnit * IntroSim.MarkBox < 2f);
        var tall = IntroLayout.Compute(4.2f, 10f);  // 21:9
        Check("tall screens: sizes follow the width, centres keep their share of the height",
              Near(tall.unit, 4.2f / 390f, 1e-5f) && Near(tall.logoCentre.y / 10f, .5f - 390f / 844f, 1e-4f));
        Check("the moon stays on screen on a tall phone", tall.moonCentre.y + tall.moonSize * .5f <= 5f);
    }

    // The tap to start that goes into PLAY (the cold open, ColdOpen), and the replay that starts on the lit sign.
    static void IntoPlay()
    {
        var sim = new IntroSim();
        var log = new Log(sim);
        while (sim.stage != IntroSim.Stage.Ready) sim.Advance(Dt);
        sim.toPlay = true;
        Check("into play: the tap still begins a hand-off (the prompt, the moon and its glow leave)", sim.Tap() && sim.stage == IntroSim.Stage.HandOff && log.Count("handoff") == 1);
        bool still = true;
        for (float t = 0f; t < 20f; t += Dt)
        {
            sim.Advance(Dt);
            still &= sim.WipeK == 0f && sim.DockK == 0f && sim.ButtonK(0) == 0f && sim.ButtonK(5) == 0f;
        }
        Check("... but nothing wipes, docks or rolls in, for as long as the cold open plays", still);
        Check("... the prompt and the moon are gone", sim.PromptAlpha == 0f && sim.MoonLeaveK == 1f && sim.GlowAlpha == 0f);
        Check("... and it never finishes by itself (the cold open ends by loading the run)", sim.stage == IntroSim.Stage.HandOff && sim.Running && log.Count("done") == 0);

        var replay = new IntroSim();
        var replayLog = new Log(replay);
        replay.JumpToReady();
        Check("a replay jumps to the lit sign and TAP TO START, with no event (no ripple, no HapticGate clip, no buzz, no tick, no music cue)",
              replay.stage == IntroSim.Stage.Ready && replayLog.events.Count == 0 && replay.CurtainGone && replay.MarkAlpha(0) == 0f && replay.WordShown == 0 &&
              replay.BarsAlpha == 1f && replay.LetterAlpha(4) == 1f &&
              replay.UnlitAlpha == 0f && replay.VeilAlpha == 0f && replay.PromptAlpha > 0f && replay.GateSoundStarted && replay.SurgeFired);
        Check("... and takes the tap at once", replay.Tap() && replay.stage == IntroSim.Stage.HandOff);
        replay.Advance(1f);
        Check("... with nothing fired late", replayLog.events.Count == 1 && replayLog.Count("handoff") == 1);
        var done = new IntroSim();
        while (done.stage != IntroSim.Stage.Ready) done.Advance(Dt);
        done.Tap();
        done.JumpToReady();
        Check("JumpToReady never pulls a hand-off back", done.stage == IntroSim.Stage.HandOff);

        IntroLaunch.Reset();
        IntroLaunch.Arm();
        IntroLaunch.SceneLoaded(IntroLaunch.HomeScene);
        IntroLaunch.Finish();
        Check("after a launch's intro, nothing is held and no replay is asked for", !IntroLaunch.Holding && !IntroLaunch.Replay);
        IntroLaunch.ArmReplay();
        Check("ArmReplay (Options > Tutorial) holds the home screen again, even after the launch's intro", IntroLaunch.Holding && IntroLaunch.Replay && IntroLaunch.Armed);
        Check("another scene's load is not the cue... but drops it (the request is for the home screen)",
              !IntroLaunch.SceneLoaded("leaderboardS3") && !IntroLaunch.Replay && !IntroLaunch.Holding);
        IntroLaunch.ArmReplay();
        Check("the next home load plays it, once", IntroLaunch.SceneLoaded(IntroLaunch.HomeScene) && IntroLaunch.Replay && !IntroLaunch.SceneLoaded(IntroLaunch.HomeScene) && !IntroLaunch.Replay);
        IntroLaunch.Reset();
        Check("Reset clears the replay too", !IntroLaunch.Replay && !IntroLaunch.Armed);
    }

    static void ColdStartOnly()
    {
        IntroLaunch.Reset();
        Check("without the boot scene nothing plays (a scene opened directly in the editor)",
              !IntroLaunch.Holding && !IntroLaunch.SceneLoaded(IntroLaunch.HomeScene) && !IntroLaunch.Holding);

        IntroLaunch.Reset();
        IntroLaunch.Arm();
        Check("the boot scene arms it: the home screen is held from then on", IntroLaunch.Armed && IntroLaunch.Holding);
        Check("the boot scene's own load is not the cue", !IntroLaunch.SceneLoaded(IntroLaunch.BootScene) && IntroLaunch.Holding);
        Check("the first home load of the launch plays the intro", IntroLaunch.SceneLoaded(IntroLaunch.HomeScene) && IntroLaunch.Holding);
        IntroLaunch.Finish();
        Check("the hand-over releases the home screen", !IntroLaunch.Holding);
        bool again = false;
        foreach (string scene in new[] { "gameS1", "startS4", "shopS6", "startS4", "leaderboardS3", "startS4", "creditsS7", "startS4" })
            again |= IntroLaunch.SceneLoaded(scene) || IntroLaunch.Holding;
        Check("coming home from a run, the dock, Options or the credits never replays it", !again);
        IntroLaunch.Arm();
        Check("it cannot be armed twice in one launch", !IntroLaunch.Holding && !IntroLaunch.SceneLoaded(IntroLaunch.HomeScene));

        IntroLaunch.Reset();
        IntroLaunch.Arm();
        Check("if another scene arrives first, the hold is dropped and the home screen is never taken",
              !IntroLaunch.SceneLoaded("gameS1") && !IntroLaunch.Holding && !IntroLaunch.SceneLoaded(IntroLaunch.HomeScene));

        IntroLaunch.Reset();
        IntroLaunch.Arm();
        IntroLaunch.SceneLoaded(IntroLaunch.HomeScene);
        Check("a second home load while it plays does not start a second intro", !IntroLaunch.SceneLoaded(IntroLaunch.HomeScene) && !IntroLaunch.Holding);
        IntroLaunch.Reset();
        Check("the names are the build's scenes", IntroLaunch.BootScene == "bootS0" && IntroLaunch.HomeScene == BackNavigator.HomeScene && IntroLaunch.HomeScene == MenuStyler.HomeScene);
    }

    static void HapticsGate()
    {
        Check("pulses only with the setting on, on a phone",
              Haptics.ShouldFire(true, true) && !Haptics.ShouldFire(false, true) && !Haptics.ShouldFire(true, false));
        bool valid = Haptics.Millis.Length == 3 && Haptics.Amplitudes.Length == 3;
        for (int i = 0; valid && i < 3; i++) valid &= Haptics.Millis[i] > 0 && Haptics.Millis[i] <= 40 && Haptics.Amplitudes[i] >= 1 && Haptics.Amplitudes[i] <= 255;
        Check("three short pulses, light < medium < firm, amplitudes 1..255",
              valid && Haptics.Amplitudes[0] < Haptics.Amplitudes[1] && Haptics.Amplitudes[1] < Haptics.Amplitudes[2] && Haptics.Millis[0] < Haptics.Millis[2]);

        var heard = new List<Haptics.Pulse>();
        System.Action<Haptics.Pulse> hook = heard.Add;
        Haptics.Played += hook;
        try
        {
            Haptics.SupportedSource = () => true;
            DeathHaptics.Enabled = true;
            Haptics.Play(Haptics.Pulse.Light); Haptics.Play(Haptics.Pulse.Firm);
            Check("with VIBRATION on a pulse goes out", heard.Count == 2 && heard[1] == Haptics.Pulse.Firm);
            DeathHaptics.Enabled = false;
            Haptics.Play(Haptics.Pulse.Medium);
            Check("OPTIONS > VIBRATION off silences it (the death vibration's own setting)", heard.Count == 2);
            DeathHaptics.Enabled = true;
            Haptics.SupportedSource = () => false;
            Haptics.Play(Haptics.Pulse.Medium);
            Check("no pulse off a phone (editor, desktop)", heard.Count == 2);
        }
        finally { Haptics.Played -= hook; Haptics.ResetHooks(); }
    }

    static void Allocations()
    {
        var sim = new IntroSim();
        float sink = 0f;
        System.Action frame = () =>
        {
            sim.Advance(1f / 60f);
            sink += sim.CurtainAlpha + sim.WordShown + sim.WorldScale + sim.BarsAlpha + sim.SignBrightness + sim.BarsHum + sim.UnlitAlpha + sim.MoonAlpha + sim.MoonBrightness + sim.MoonTurn + sim.GlowAlpha
                  + sim.GlowScale + sim.VeilAlpha + sim.PromptAlpha + sim.MoonLeaveK + sim.WipeK + sim.DockK;
            for (int i = 0; i < IntroSim.Letters; i++) sink += sim.LetterAlpha(i) + sim.ButtonK(i);
            for (int k = 0; k < IntroSim.MarkBars; k++) sink += sim.BarOffset(k) + sim.MarkAlpha(k) + sim.Merge(k) + sim.Recolour(k);
            sink += sim.Straighten + sim.GroupTurn + sim.GroupMove;
        };
        for (int i = 0; i < 30; i++) frame();
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        long bytes = TestHarness.AllocatedBytes(() =>
        {
            for (int i = 0; i < 400; i++) frame();        // through the ignition to TAP TO START
            sim.Tap();
            for (int i = 0; i < 200; i++) frame();        // the hand-off and beyond
        });
        Check("the allocation meter works (control " + control + " B)", meter);
        Check("the sim allocates nothing per frame (" + bytes + " bytes over 600 frames, stage " + sim.stage + ")", meter && bytes == 0 && sim.stage == IntroSim.Stage.Done && sink != 0f);
    }
}
