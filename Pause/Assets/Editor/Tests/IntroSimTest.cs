using System.Collections.Generic;
using UnityEngine;

// The home intro's pure parts on a fake clock (IntroSim, IntroLayout,
// IntroLaunch, Haptics): the N3 mock's timings and order, the sound cues on
// that timeline (the HapticGate clip once, its hit on the doors, the music at
// the surge), a tap opening the shut gate (N3) and fast-forwarding after
// that, the 0.15 s lockout, the hand-off's end state, cold start only, and no
// allocation per frame. The built intro over the real home scene
// is HomeIntroTest's.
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

        Check("doors: shut at 0, 5 px inward at 0.09 s, 210 px off their side at 0.9 s",
              IntroSim.DoorShiftAt(0f) == 0f && Near(IntroSim.DoorShiftAt(.09f), -5f, .05f) && Near(IntroSim.DoorShiftAt(.9f), 210f, .01f) && IntroSim.DoorShiftAt(2f) == 210f);

        Check("seam: holds bright at the gate for 0.85 s", IntroSim.SeamAlphaAt(0, .5f) == 1f && IntroSim.SeamTravelAt(0, .84f) == 0f);
        Check("seam: on the first bar at 1.33 s", Near(IntroSim.SeamTravelAt(0, 1.326f), 1f, .001f) && IntroSim.SeamTravelAt(0, 1.1f) > .4f && IntroSim.SeamTravelAt(0, 1.1f) < .6f);
        Check("second seam: nothing before 0.85 s, split off by 0.9 s, on the second bar at 1.36 s",
              IntroSim.SeamAlphaAt(1, .84f) == 0f && Near(IntroSim.SeamAlphaAt(1, .902f), 1f, .01f) && Near(IntroSim.SeamTravelAt(1, 1.36f), 1f, .001f));
        Check("both seams flicker once after landing (dip to 0.3 and back)",
              Near(IntroSim.SeamAlphaAt(0, 1.428f), .3f, .02f) && Near(IntroSim.SeamAlphaAt(0, 1.496f), 1f, .02f) &&
              Near(IntroSim.SeamAlphaAt(1, 1.462f), .3f, .02f) && Near(IntroSim.SeamAlphaAt(1, 1.53f), 1f, .02f));
        Check("both seams are gone by 1.7 s", IntroSim.SeamAlphaAt(0, 1.7f) == 0f && IntroSim.SeamAlphaAt(1, 1.7f) == 0f && IntroSim.SeamAlphaAt(0, 1.69f) < .1f);

        Check("bars: dark before 1.45 s, then the stepped buzz (on, off, on, 0.2, on)",
              IntroSim.BarsAlphaAt(1.44f) == 0f && IntroSim.BarsAlphaAt(1.46f) == 1f && IntroSim.BarsAlphaAt(1.55f) == 0f &&
              IntroSim.BarsAlphaAt(1.62f) == 1f && IntroSim.BarsAlphaAt(1.68f) == .2f && IntroSim.BarsAlphaAt(1.8f) == 1f && IntroSim.BarsAlphaAt(9f) == 1f);
        float[] at = { 2.0f, 2.2f, 2.35f, 2.55f, 2.7f };
        bool letters = true;
        for (int i = 0; i < IntroSim.Letters; i++)
        {
            float len = IntroSim.LetterSeconds[i];
            letters &= IntroSim.LetterAt[i] == at[i] && len >= .45f && len <= .55f;
            letters &= IntroSim.LetterAlphaAt(i, at[i] - .01f) == 0f && IntroSim.LetterAlphaAt(i, at[i] + .01f) == 1f;
            letters &= IntroSim.LetterAlphaAt(i, at[i] + len * .27f) == 0f && IntroSim.LetterAlphaAt(i, at[i] + len * .42f) == .8f;
            letters &= IntroSim.LetterAlphaAt(i, at[i] + len * .9f) == .4f && IntroSim.LetterAlphaAt(i, at[i] + len + .001f) == 1f;
        }
        Check("letters: P 2.0, A 2.2, U 2.35, S 2.55, E 2.7, each a stepped flicker that ends lit", letters);
        Check("surge: 1 before 3.0 s, peak 1.9 at 3.125 s, back to exactly 1 at 3.5 s",
              IntroSim.SignBrightnessAt(2.99f) == 1f && Near(IntroSim.SignBrightnessAt(3.125f), 1.9f, .01f) && IntroSim.SignBrightnessAt(3.5f) == 1f &&
              IntroSim.SignBrightnessAt(3.3f) > 1f && IntroSim.SignBrightnessAt(3.3f) < 1.9f);
        Check("the seam's heartbeat is a 1.1 s double beat between 0.55 and 1",
              Near(IntroSim.BeatAlpha(0f), .55f) && Near(IntroSim.BeatAlpha(.132f), 1f) && Near(IntroSim.BeatAlpha(.264f), .7f) &&
              Near(IntroSim.BeatAlpha(.396f), 1f) && Near(IntroSim.BeatAlpha(1.1f + .132f), 1f));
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
            s.Beat = () => Add("beat");
            s.GateSound = from => { Add("gate"); gateFrom = from; };
            s.DoorsOpened = () => Add("doors");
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

    const string NaturalOrder = "beat,gate,beat,doors,bars,letter0,letter1,letter2,letter3,letter4,surge,ready";

    static void NaturalRun()
    {
        var sim = new IntroSim();
        var log = new Log(sim);
        Check("starts shut, at speed 1", sim.stage == IntroSim.Stage.Closed && sim.Speed == 1f && sim.DoorShiftPx == 0f);
        Check("the wordmark is hidden at first, the seam beats alone", sim.WordAlpha == 0f && sim.SeamAlpha(0) > .5f && sim.SeamAlpha(1) == 0f);
        float worldAtStart = sim.WorldScale, veilAtStart = sim.VeilAlpha;
        while (sim.time < 1.0f) sim.Advance(Dt);
        Check("0.3 s in the wordmark fades in (full by 0.8 s)", sim.WordAlpha == 1f && sim.stage == IntroSim.Stage.Closed);
        Check("the world waits pushed out (1.25) and dimmed to 15 % behind the doors", worldAtStart == 1.25f && Near(veilAtStart, .85f, .001f));
        Check("the unlit sign: dark moon (alpha 0.5, brightness 0.12), no letter lit",
              Near(sim.MoonAlpha, .5f, .001f) && Near(sim.MoonBrightness, .12f, .001f) && sim.BarsAlpha == 0f && sim.LetterAlpha(0) == 0f && sim.UnlitAlpha == 1f);
        while (sim.stage == IntroSim.Stage.Closed) sim.Advance(Dt);
        Check("the doors open by themselves at 1.6 s (" + sim.time.ToString("F3") + ")", Near(sim.time, 1.6f, Dt * 1.01f));
        while (sim.stage == IntroSim.Stage.Open) sim.Advance(Dt);
        Check("TAP TO START at open + 3.7 s = 5.3 s (" + sim.time.ToString("F3") + ")", sim.stage == IntroSim.Stage.Ready && Near(sim.time, 5.3f, Dt * 1.01f));
        Check("events in order: " + string.Join(",", log.events), string.Join(",", log.events) == NaturalOrder);
        Check("two heartbeats before the doors (0.13 s, 1.23 s)", Near(log.at[0], .132f, Dt * 1.01f) && Near(log.at[2], 1.232f, Dt * 1.01f));
        Check("the HapticGate clip starts once at 0.49 s, from its start, so its latch hit (1.11 s in) lands on the doors at 1.6 s (" + log.At("gate").ToString("F3") + ", from " + log.gateFrom.ToString("F4") + ")",
              log.Count("gate") == 1 && Near(log.At("gate"), .49f, Dt * 1.01f) && log.gateFrom >= 0f && log.gateFrom < Dt * 1.01f &&
              Near(log.At("gate") - log.gateFrom + IntroSim.GateHit, log.At("doors"), Dt * 1.01f) && IntroSim.GateHit == GateAudio.OpenImpactSeconds);
        bool timeline = Near(log.At("doors"), 1.6f, .05f) && Near(log.At("bars"), 1.6f + 1.45f, .05f) && Near(log.At("surge"), 1.6f + 3.0f, .05f) && Near(log.At("ready"), 1.6f + 3.7f, .05f);
        float[] letterAt = { 2.0f, 2.2f, 2.35f, 2.55f, 2.7f };
        for (int i = 0; i < IntroSim.Letters; i++) timeline &= Near(log.At("letter" + i), 1.6f + letterAt[i], .05f);
        Check("the N3 timeline within 50 ms: doors 1.6, bars open + 1.45, P A U S E open + 2.0 / 2.2 / 2.35 / 2.55 / 2.7, surge (music) open + 3.0, TAP TO START open + 3.7", timeline);
        Check("at TAP TO START the doors, wordmark and seams are gone and the whole sign is lit",
              sim.DoorsGone && sim.WordAlpha == 0f && sim.SeamAlpha(0) == 0f && sim.SeamAlpha(1) == 0f &&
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
        Check("first launch: a tap on the shut gate does not open it", !sim.Tap() && sim.stage == IntroSim.Stage.Closed && sim.tapsTaken == 0 && log.Count("doors") == 0);
        while (sim.stage == IntroSim.Stage.Closed) sim.Advance(Dt);
        Check("first launch: the gate opens on its own time (" + sim.real.ToString("F2") + " s)", sim.stage == IntroSim.Stage.Open && Near(sim.real, IntroSim.OpenAt, .03f));
        Check("first launch: taps on the open gate never speed it up", !sim.Tap() && !sim.Tap() && sim.Speed == 1f);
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
        Check("a tap on the shut gate opens it at once (N3), at normal speed",
              sim.Tap() && sim.stage == IntroSim.Stage.Open && sim.time == IntroSim.OpenAt && sim.Speed == 1f && log.Count("doors") == 1);
        Check("... the HapticGate clip starts right on its latch hit, before the doors' event, once",
              string.Join(",", log.events) == "beat,gate,doors" && log.gateFrom == IntroSim.GateHit && sim.GateSoundStarted);
        Check("taps on the open gate raise the speed to 2.5x, then 4x, capped", sim.Tap() && sim.Speed == 2.5f && sim.Tap() && sim.Speed == 4f && sim.Tap() && sim.Speed == 4f);
        float real = sim.real;
        while (sim.stage != IntroSim.Stage.Ready && sim.real < 20f) { sim.Advance(Dt); real = sim.real; }
        Check("fast-forwarded, the rest still plays once each, in order (" + string.Join(",", log.events) + ")",
              string.Join(",", log.events) == "beat,gate,doors,bars,letter0,letter1,letter2,letter3,letter4,surge,ready");
        Check("... it only takes less time: " + real.ToString("F2") + " s instead of 5.3 s", Near(real, .2f + 3.7f / 4f, .03f));
        Check("TAP TO START is back at normal speed", sim.Speed == 1f && sim.stage == IntroSim.Stage.Ready);

        // the tap after the clip has begun: no second clip (the view moves the one playing to the hit)
        sim = new IntroSim();
        log = new Log(sim);
        while (sim.time < 1.0f) sim.Advance(Dt);
        Check("a tap at 1.0 s opens the doors; the clip that began at 0.49 s is not started again",
              sim.Tap() && sim.stage == IntroSim.Stage.Open && log.Count("gate") == 1 && log.Count("doors") == 1 && log.Count("beat") == 1);
        while (sim.stage != IntroSim.Stage.Ready) sim.Advance(Dt);
        Check("... and every later event fires once", log.Count("surge") == 1 && log.Count("letter4") == 1 && log.Count("gate") == 1 && log.Count("doors") == 1);

        // a tap in the middle of the ignition
        sim = new IntroSim();
        log = new Log(sim);
        while (sim.Open < 2.1f) sim.Advance(Dt);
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
        // the frame's own seam: rows 87 - 306 of the 512 px frame, so 220 + 54.375 .. 220 + 191.25 mock px down
        Check("the gate is 320 px wide; the seam is the frame's own: 6 x 136.875 px, centred 342.8 px down, its glow pad 56 px",
              Near(l.gateWidth, 3.2f, 1e-4f) && Near(l.gateCentre.y, 4.22f - 3.428125f, 1e-4f) && Near(l.seamSize.x, .06f, 1e-5f) &&
              Near(l.seamSize.y, 1.36875f, 1e-4f) && Near(l.seamGlowPad, .56f, 1e-5f));
        var taller = IntroLayout.Compute(3.9f, 8.44f * 1.2f);   // a taller screen: the seam keeps its place on the art
        Check("on a taller screen the seam stays on the frame's seam (same offset from the gate image's centre)",
              Near(taller.gateCentre.y - taller.gateArtCentre.y, l.gateCentre.y - l.gateArtCentre.y, 1e-5f) && Near(taller.seamSize.y, l.seamSize.y, 1e-5f));
        Check("the gate image (the HapticGate gate frame) is 320 x 320 px from 220 px down, centred on the seam's column",
              Near(l.gateArtCentre.y, 4.22f - 3.8f, 1e-4f) && l.gateArtCentre.x == 0f && l.gateCentre.x == 0f);
        Check("the moon is 56 % of the width at the top centre", Near(l.moonSize / 3.9f, .564f, .001f) && Near(l.moonCentre.y, 4.22f - 1.5f, 1e-4f) && l.moonCentre.x == 0f);
        Check("the sign starts at the centre of the screen", l.logoCentre.x == 0f && Near(l.logoCentre.y, 4.22f - 3.9f, 1e-4f) && Near(l.logoSize, 4.2f, 1e-4f));
        // the mock's seam targets: left 49 top 361 8 x 88, left 64 top 361 8 x 63 (px)
        Rect a = IntroLayout.BarRect(0, l.logoCentre, Vector2.one * l.logoSize), b = IntroLayout.BarRect(1, l.logoCentre, Vector2.one * l.logoSize);
        Check("the seams land where the mock puts them (first bar " + a + ")",
              Near(a.xMin, -1.95f + .49f, .03f) && Near(a.yMax, 4.22f - 3.61f, .03f) && Near(a.height, .88f, .04f) &&
              Near(b.xMin, -1.95f + .64f, .03f) && Near(b.height, .63f, .03f) && Near(a.width, .08f, .06f));
        bool cols = IntroLayout.Columns.Length == IntroSim.Letters + 2 && IntroLayout.Columns[0] == 0f && IntroLayout.Columns[IntroSim.Letters + 1] == 1f;
        for (int i = 1; i < IntroLayout.Columns.Length; i++) cols &= IntroLayout.Columns[i] > IntroLayout.Columns[i - 1];
        Check("the six column ranges (bars, P, A, U, S, E) tile the whole image with no gap or overlap", cols);
        Check("both bars sit inside the bars' column range", IntroLayout.Bars[0].xMax < IntroLayout.Bars[1].xMin && IntroLayout.Bars[1].xMax < IntroLayout.Columns[1]);
        Check("the doors clear the screen: the panel travels more than its own width", l.DoorShift(210f) > l.panelWidth && l.panelWidth >= 3.9f * .5f && Near(l.DoorShift(-5f), -.05f, 1e-5f));

        var wide = IntroLayout.Compute(16f, 10f);   // a tablet in landscape
        Check("wide screens: sizes follow the height, the door panels still cover half the view each and clear it",
              Near(wide.unit, 10f / 844f, 1e-5f) && wide.panelWidth >= 8f && wide.DoorShift(210f) > wide.panelWidth && wide.moonSize < 3f);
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
        Check("a replay jumps to the lit sign and TAP TO START, with no event (no gate sound, no buzz, no tick, no music cue)",
              replay.stage == IntroSim.Stage.Ready && replayLog.events.Count == 0 && replay.DoorsGone && replay.BarsAlpha == 1f && replay.LetterAlpha(4) == 1f &&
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
            sink += sim.DoorShiftPx + sim.WordAlpha + sim.WordDropPx + sim.WorldScale + sim.SeamAlpha(0) + sim.SeamAlpha(1) + sim.SeamTravel(0) + sim.SeamTravel(1)
                  + sim.BarsAlpha + sim.SignBrightness + sim.BarsHum + sim.UnlitAlpha + sim.MoonAlpha + sim.MoonBrightness + sim.MoonTurn + sim.GlowAlpha
                  + sim.GlowScale + sim.VeilAlpha + sim.PromptAlpha + sim.MoonLeaveK + sim.WipeK + sim.DockK;
            for (int i = 0; i < IntroSim.Letters; i++) sink += sim.LetterAlpha(i) + sim.ButtonK(i);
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
