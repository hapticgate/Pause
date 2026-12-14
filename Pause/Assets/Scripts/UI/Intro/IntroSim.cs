using System;
using UnityEngine;

// The home intro ("the seam becomes the bars") as a pure, deterministic
// simulation: no GameObjects, no Time, no scene. HomeIntro feeds it real
// (unscaled) frame time and the player's taps; the editor tests and the
// preview stills feed it a fake clock. Every number is the reference mockup's
// CSS (Pause-N3-SeamBars; N4 adds the hand-off), see docs/intro.md.
//
//   Closed   0 .. OpenAt        the gate stands shut, the seam beats, the wordmark fades in
//   Open     open = 0 .. 3.7    doors part, the seams travel to the pause bars, the sign lights, the moon lights
//   Ready    TAP TO START blinks; a tap begins the hand-off
//   HandOff  the moon leaves, the rolled world wipes up, the logo docks, the buttons roll in
//   Done     the home screen is itself again
//
// A tap on the shut gate opens it at once (N3: "at 1.6 s, or on a tap, the
// doors part"); taps after that never skip: each one raises the playback speed
// (Speeds), so everything still plays, only quicker (N4's note). Taps in the
// first TapLockout real seconds are dropped (a stray tap carried over from the
// launch). On the first launch (noRush) every tap before TAP TO START is dropped.
//
// Sound (HomeIntro / IntroAudio play it): the user's HapticGate clip starts at
// GateSoundAt so its latch hit (GateHit seconds into the clip) lands on the
// doors; a tap that opens the doors early starts it, or moves it, to the hit.
// It fades at the surge, where the home music starts.
public sealed class IntroSim
{
    public enum Stage { Closed, Open, Ready, HandOff, Done }

    // ---- the timeline (seconds; "open" clock = time - OpenAt) ----------------
    public const float OpenAt = 1.6f;
    public const float GateHit = 1.11f;            // the latch hit inside the HapticGate clip (GateAudio.OpenImpactSeconds)
    public const float GateSoundAt = OpenAt - GateHit;   // 0.49 s: the clip starts here so the hit lands on the doors
    public const float TapLockout = 0.15f;
    public static readonly float[] Speeds = { 1f, 2.5f, 4f };

    public const float BeatPeriod = 1.1f;          // the seam's heartbeat
    public const float BeatPeak = 0.12f;           // share of the period where the beat lands
    public const float WordInAt = 0.3f, WordInSeconds = 0.5f, WordOutSeconds = 0.5f, WordDropMax = 20f;

    public const float DoorSeconds = 0.9f, DoorJoltShare = 0.1f, DoorJoltPx = 5f, DoorTravelPx = 210f;
    public const float PushDelay = 0.1f, PushSeconds = 1.8f, PushFrom = 1.25f;

    public const float SeamSeconds = 1.7f;         // both seams are gone by then
    public const float SeamHold = 0.5f;            // shares of SeamSeconds, from the mock's keyframes
    public const float SeamALands = 0.78f, SeamADip = 0.84f, SeamABack = 0.88f;
    public const float SeamBIn = 0.53f, SeamBLands = 0.80f, SeamBDip = 0.86f, SeamBBack = 0.90f;

    public const float BarsAt = 1.45f, BarsSeconds = 0.5f;
    public const int Letters = 5;                  // P A U S E
    public static readonly float[] LetterAt = { 2.0f, 2.2f, 2.35f, 2.55f, 2.7f };
    public static readonly float[] LetterSeconds = { 0.45f, 0.45f, 0.55f, 0.45f, 0.5f };
    public const float HumAt = 2.0f, HumPeriod = 1.3f, HumGain = 0.15f;
    public const float SurgeAt = 3.0f, SurgeSeconds = 0.5f, SurgePeak = 1.9f;
    public const float UnlitBrightness = 0.28f;

    public const float MoonSeconds = 0.9f, MoonDarkAlpha = 0.5f, MoonDarkBrightness = 0.12f, MoonPeakBrightness = 1.7f;
    // The moon turns on its axis like the backdrop's planets (BackdropPlanet shader): the surface slides east to
    // west across the face while the outline and the lit side stay put. MoonTurnSeconds per half turn of longitude.
    public const float MoonTurnSeconds = 40f, MoonLeaveTurn = 1.2f;
    public const float GlowSeconds = 1.4f, GlowRest = 0.6f;
    public const float VeilDark = 0.85f, VeilSeconds = 1.2f;   // the backdrop shows at 15 % until the surge

    public const float PromptAt = 3.7f, PromptInSeconds = 0.3f, BlinkAt = 4.0f, BlinkPeriod = 1.1f, BlinkLow = 0.25f;
    public const float ReadyAt = PromptAt;

    // hand-off (its own clock, always real time)
    public const float PromptOutSeconds = 0.2f, GlowOutSeconds = 0.6f, MoonLeaveSeconds = 1f;
    public const float WipeDelay = 0.15f, WipeSeconds = 0.9f;
    public const float DockDelay = 0.2f, DockSeconds = 0.8f;
    public const float ButtonsDelay = 0.55f, ButtonStagger = 0.07f, ButtonSeconds = 0.55f;

    // ---- state ---------------------------------------------------------------
    public Stage stage { get; private set; }
    public float time { get; private set; }        // the intro clock (sped up by taps before Ready)
    public float real { get; private set; }        // real seconds since the intro began
    public float handOff { get; private set; }     // seconds since the tap to start
    public int speedIndex { get; private set; }
    public int tapsTaken { get; private set; }
    public int buttons = 6;                        // rows that roll in (set by the view at the hand-off)
    // The tap to start goes into PLAY, not to the home menu (the cold open, ColdOpen: a first launch, or a replay
    // from Options): the prompt, the moon and its glow still leave, but nothing wipes, docks or rolls in, and the
    // hand-off never finishes by itself (the cold open ends by loading the run).
    public bool toPlay;
    // The first launch (HomeIntro.FirstLaunch, user 2026-12-13: "folks cannot skip it"): a tap before TAP TO START is
    // dropped: it neither opens the gate early nor speeds the intro up. TAP TO START itself still starts.
    public bool noRush;
    public float Speed { get { return Speeds[speedIndex]; } }
    public float Open { get { return time - OpenAt; } }
    public bool Running { get { return stage != Stage.Done; } }

    // ---- events (haptics / sound hooks) --------------------------------------
    public Action Beat;            // each seam heartbeat while the gate is shut
    public Action<float> GateSound; // once: start the HapticGate clip at this many seconds into it
    public Action DoorsOpened;
    public Action BarsOn;          // the pause bars buzz on
    public Action<int> LetterLit;  // 0..4 = P A U S E
    public Action Surge;
    public Action BecameReady;
    public Action HandOffBegan;
    public Action Finished;        // once

    int beats, letters;
    bool barsFired, surgeFired, gateFired;
    public bool GateSoundStarted { get { return gateFired; } }
    public bool SurgeFired { get { return surgeFired; } }

    public IntroSim() { Reset(); }

    public void Reset()
    {
        stage = Stage.Closed;
        time = real = handOff = 0f;
        speedIndex = 0; tapsTaken = 0; beats = 0; letters = 0;
        barsFired = surgeFired = gateFired = false;
    }

    // One discrete press (or Android Back). False when it was dropped.
    public bool Tap()
    {
        if (stage == Stage.Done || stage == Stage.HandOff) return false;
        if (real < TapLockout) return false;
        if (noRush && stage != Stage.Ready) return false;
        tapsTaken++;
        if (stage == Stage.Ready)
        {
            stage = Stage.HandOff;
            handOff = 0f;
            if (HandOffBegan != null) HandOffBegan();
            return true;
        }
        if (stage == Stage.Closed)
        {
            // N3: the tap opens the gate now; the clip starts on (or jumps to) its latch hit.
            time = OpenAt;
            stage = Stage.Open;
            FireGateSound(GateHit);
            if (DoorsOpened != null) DoorsOpened();
            return true;
        }
        if (speedIndex < Speeds.Length - 1) speedIndex++;
        return true;
    }

    void FireGateSound(float clipTime)
    {
        if (gateFired) return;
        gateFired = true;
        if (GateSound != null) GateSound(clipTime);
    }

    public void Advance(float dt)
    {
        if (dt <= 0f || stage == Stage.Done) return;
        real += dt;
        if (stage == Stage.HandOff)
        {
            time += dt;
            handOff += dt;
            if (!toPlay && handOff >= HandOffSeconds(buttons))
            {
                stage = Stage.Done;
                if (Finished != null) Finished();
            }
            return;
        }
        if (stage == Stage.Ready) { time += dt; return; }

        time += dt * Speed;
        while (stage == Stage.Closed && BeatTime(beats) <= time && BeatTime(beats) < OpenAt)
        {
            // events in time order even on a long frame: the clip starts before a later beat
            if (BeatTime(beats) >= GateSoundAt) FireGateSound(Mathf.Min(time - GateSoundAt, GateHit));
            beats++;
            if (Beat != null) Beat();
        }
        if (stage == Stage.Closed && time >= GateSoundAt) FireGateSound(Mathf.Min(time - GateSoundAt, GateHit));
        if (stage == Stage.Closed && time >= OpenAt)
        {
            stage = Stage.Open;
            if (DoorsOpened != null) DoorsOpened();
        }
        if (stage != Stage.Open) return;
        float o = Open;
        if (!barsFired && o >= BarsAt) { barsFired = true; if (BarsOn != null) BarsOn(); }
        while (letters < Letters && o >= LetterAt[letters])
        {
            int i = letters++;
            if (LetterLit != null) LetterLit(i);
        }
        if (!surgeFired && o >= SurgeAt) { surgeFired = true; if (Surge != null) Surge(); }
        if (o >= ReadyAt)
        {
            stage = Stage.Ready;
            speedIndex = 0;
            if (BecameReady != null) BecameReady();
        }
    }

    // Straight to the lit sign and TAP TO START, without the gate (a replay of the cold open: IntroLaunch.Replay).
    // No event fires: nothing opens, buzzes or strikes.
    public void JumpToReady()
    {
        if (stage == Stage.HandOff || stage == Stage.Done) return;
        time = OpenAt + ReadyAt + VeilSeconds;     // the veil has lifted, the moon is lit
        real = Mathf.Max(real, TapLockout);
        stage = Stage.Ready;
        speedIndex = 0;
        letters = Letters;
        barsFired = surgeFired = gateFired = true;
    }

    public static float BeatTime(int n) { return (n + BeatPeak) * BeatPeriod; }

    // How long the hand-off takes for `n` rolling rows: the last row lands (the moon and the dock are done by then).
    public static float HandOffSeconds(int n)
    {
        float rows = ButtonsDelay + ButtonStagger * (Mathf.Max(1, n) - 1) + ButtonSeconds;
        return Mathf.Max(rows, Mathf.Max(MoonLeaveSeconds, Mathf.Max(DockDelay + DockSeconds, WipeDelay + WipeSeconds)));
    }

    // ---- what the view draws (all pure functions of the clocks) ---------------

    // The left door's shift in mock pixels (390 wide): negative = the 5 px jolt inward, up to +210 = off its side.
    // The right door mirrors it.
    public float DoorShiftPx { get { return DoorShiftAt(Open); } }
    public static float DoorShiftAt(float o)
    {
        if (o <= 0f) return 0f;
        float s = Mathf.Clamp01(o / DoorSeconds);
        if (s < DoorJoltShare) return -DoorJoltPx * Ease.Bezier(.65f, 0f, .3f, 1f, s / DoorJoltShare);
        return Mathf.LerpUnclamped(-DoorJoltPx, DoorTravelPx, Ease.Bezier(.65f, 0f, .3f, 1f, (s - DoorJoltShare) / (1f - DoorJoltShare)));
    }
    public bool DoorsGone { get { return Open >= DoorSeconds; } }

    public float WordAlpha
    {
        get
        {
            float a = Mathf.Clamp01((Mathf.Min(time, OpenAt) - WordInAt) / WordInSeconds);
            return Open <= 0f ? a : a * (1f - Ease.Std(Open / WordOutSeconds));
        }
    }
    public float WordDropPx { get { return Open <= 0f ? 0f : WordDropMax * Ease.Std(Open / WordOutSeconds); } }

    // The world behind the doors pushes in from PushFrom to 1.
    public float WorldScale
    {
        get { return Mathf.Lerp(PushFrom, 1f, Ease.Bezier(.2f, .8f, .2f, 1f, (Open - PushDelay) / PushSeconds)); }
    }

    // The seam's heartbeat while the gate is shut.
    public static float BeatAlpha(float t)
    {
        float p = Mathf.Repeat(t, BeatPeriod) / BeatPeriod;
        if (p < .12f) return Mathf.Lerp(.55f, 1f, Ease.InOut(p / .12f));
        if (p < .24f) return Mathf.Lerp(1f, .7f, Ease.InOut((p - .12f) / .12f));
        if (p < .36f) return Mathf.Lerp(.7f, 1f, Ease.InOut((p - .24f) / .12f));
        return Mathf.Lerp(1f, .55f, Ease.InOut((p - .36f) / .64f));
    }

    // Seam 0 is the gate's own (lands on the first bar), seam 1 splits off it (second bar).
    // Travel: 0 = at the gate, 1 = on its bar.
    public float SeamTravel(int i) { return SeamTravelAt(i, Open); }
    public static float SeamTravelAt(int i, float o)
    {
        float s = o / SeamSeconds;
        return i == 0 ? Mathf.Clamp01((s - SeamHold) / (SeamALands - SeamHold))
                      : Mathf.Clamp01((s - SeamBIn) / (SeamBLands - SeamBIn));
    }
    public float SeamAlpha(int i) { return Open <= 0f ? (i == 0 ? BeatAlpha(time) : 0f) : SeamAlphaAt(i, Open); }
    public static float SeamAlphaAt(int i, float o)
    {
        float s = o / SeamSeconds;
        if (s >= 1f) return 0f;
        float lands = i == 0 ? SeamALands : SeamBLands, dip = i == 0 ? SeamADip : SeamBDip, back = i == 0 ? SeamABack : SeamBBack;
        if (i == 1)
        {
            if (s < SeamHold) return 0f;
            if (s < SeamBIn) return (s - SeamHold) / (SeamBIn - SeamHold);
        }
        if (s < lands) return 1f;
        if (s < dip) return Mathf.Lerp(1f, .3f, (s - lands) / (dip - lands));
        if (s < back) return Mathf.Lerp(.3f, 1f, (s - dip) / (back - dip));
        return Mathf.Lerp(1f, 0f, (s - back) / (1f - back));
    }

    // The lit pause bars: a stepped buzz (steps(1) keyframes), then on.
    public float BarsAlpha { get { return BarsAlphaAt(Open); } }
    public static float BarsAlphaAt(float o)
    {
        float s = (o - BarsAt) / BarsSeconds;
        if (s < 0f) return 0f;
        if (s < .15f) return 1f;
        if (s < .30f) return 0f;
        if (s < .40f) return 1f;
        if (s < .55f) return .2f;
        return 1f;
    }

    // Each letter's stepped flicker, then on.
    public float LetterAlpha(int i) { return LetterAlphaAt(i, Open); }
    public static float LetterAlphaAt(int i, float o)
    {
        float s = (o - LetterAt[i]) / LetterSeconds[i];
        if (s < 0f) return 0f;
        if (s < .20f) return 1f;
        if (s < .35f) return 0f;
        if (s < .50f) return .8f;
        if (s < .65f) return 0f;
        if (s < .80f) return 1f;
        if (s < 1f) return .4f;
        return 1f;
    }

    // The whole sign's brightness: 1, the surge to SurgePeak and back.
    public float SignBrightness { get { return SignBrightnessAt(Open); } }
    public static float SignBrightnessAt(float o)
    {
        float s = (o - SurgeAt) / SurgeSeconds;
        if (s <= 0f || s >= 1f) return 1f;
        if (s < .25f) return Mathf.Lerp(1f, SurgePeak, Ease.Out(s / .25f));
        return Mathf.Lerp(SurgePeak, 1f, Ease.Out((s - .25f) / .75f));
    }

    // The bars hum a little brighter (a multiplier on top of SignBrightness); it settles as the logo docks.
    public float BarsHum
    {
        get
        {
            float o = Open;
            if (o < HumAt) return 1f;
            float wave = .5f - .5f * Mathf.Cos((o - HumAt) / HumPeriod * 2f * Mathf.PI);
            return 1f + HumGain * wave * (1f - DockK);
        }
    }

    // The unlit (greyscale) copy under the lit letters: there until the surge, gone when the whole sign is on,
    // so the lit sign is pixel for pixel the logo.
    public float UnlitAlpha { get { return 1f - Mathf.Clamp01((Open - SurgeAt) / SurgeSeconds); } }

    public float MoonAlpha { get { float m = MoonK; return (m < .3f ? Mathf.Lerp(MoonDarkAlpha, 1f, Ease.Out(m / .3f)) : 1f) * (1f - MoonLeaveK); } }
    public float MoonBrightness
    {
        get
        {
            float m = MoonK;
            if (m < .3f) return Mathf.Lerp(MoonDarkBrightness, MoonPeakBrightness, Ease.Out(m / .3f));
            return Mathf.Lerp(MoonPeakBrightness, 1f, Ease.Out((m - .3f) / .7f));
        }
    }
    float MoonK { get { return Mathf.Clamp01((Open - SurgeAt) / MoonSeconds); } }
    public float MoonTurn { get { return real / MoonTurnSeconds * Mathf.PI + MoonLeaveTurn * MoonLeaveK; } }   // radians of longitude

    // The red glow round the lit moon.
    public float GlowAlpha
    {
        get
        {
            float g = Mathf.Clamp01((Open - SurgeAt) / GlowSeconds);
            float a = g < .3f ? Ease.Out(g / .3f) : Mathf.Lerp(1f, GlowRest, Ease.Out((g - .3f) / .7f));
            return stage >= Stage.HandOff ? a * (1f - Ease.Std(handOff / GlowOutSeconds)) : a;
        }
    }
    public float GlowScale
    {
        get
        {
            float g = Mathf.Clamp01((Open - SurgeAt) / GlowSeconds);
            return g < .3f ? Mathf.Lerp(.85f, 1.05f, Ease.Out(g / .3f)) : Mathf.Lerp(1.05f, 1f, Ease.Out((g - .3f) / .7f));
        }
    }

    // The dark veil over the backdrop (the mock's stars at 15 %), lifting from the surge.
    public float VeilAlpha { get { return VeilDark * (1f - Ease.Std((Open - SurgeAt) / VeilSeconds)); } }

    public float PromptAlpha
    {
        get
        {
            float o = Open;
            if (o < PromptAt) return 0f;
            float a = Mathf.Clamp01((o - PromptAt) / PromptInSeconds);
            if (o >= BlinkAt)
            {
                float p = Mathf.Repeat(o - BlinkAt, BlinkPeriod) / BlinkPeriod;   // steps(2) between 1 and BlinkLow
                a = p < .25f ? 1f : p < .5f ? (1f + BlinkLow) * .5f : p < .75f ? BlinkLow : (1f + BlinkLow) * .5f;
            }
            return stage >= Stage.HandOff ? a * (1f - Mathf.Clamp01(handOff / PromptOutSeconds)) : a;
        }
    }

    // ---- hand-off ---------------------------------------------------------------
    float Out { get { return stage >= Stage.HandOff ? (stage == Stage.Done ? 1e6f : handOff) : -1f; } }

    // 0 at rest .. 1 gone off the top right (the view moves, turns, shrinks and fades it).
    public float MoonLeaveK { get { return Out < 0f ? 0f : Ease.Bezier(.5f, 0f, .8f, .4f, Out / MoonLeaveSeconds); } }
    // 0 .. 1: how much of the screen height the rolled world has wiped up over Space.
    public float WipeK { get { return Out < 0f || toPlay ? 0f : Ease.Bezier(.5f, 0f, .2f, 1f, (Out - WipeDelay) / WipeSeconds); } }
    // 0 centre .. 1 the logo's authored home pose.
    public float DockK { get { return Out < 0f || toPlay ? 0f : Ease.Bezier(.2f, .9f, .25f, 1f, (Out - DockDelay) / DockSeconds); } }
    // Row i: 0 below the screen .. 1 in place (overshoots a little past 1 on the way).
    public float ButtonK(int i)
    {
        if (Out < 0f || toPlay) return 0f;
        return Ease.Bezier(.2f, 1.2f, .4f, 1f, (Out - ButtonsDelay - ButtonStagger * i) / ButtonSeconds);
    }
    public bool ButtonsLanded { get { return stage == Stage.Done; } }

    // CSS timing functions.
    public static class Ease
    {
        public static float Std(float x) { return Bezier(.25f, .1f, .25f, 1f, x); }      // "ease"
        public static float InOut(float x) { return Bezier(.42f, 0f, .58f, 1f, x); }
        public static float Out(float x) { return Bezier(0f, 0f, .58f, 1f, x); }

        // cubic-bezier(x1, y1, x2, y2) at x (clamped to 0..1). y may leave 0..1 (overshoot).
        public static float Bezier(float x1, float y1, float x2, float y2, float x)
        {
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            float lo = 0f, hi = 1f, t = x;
            for (int i = 0; i < 24; i++)
            {
                float u = 1f - t;
                float bx = 3f * u * u * t * x1 + 3f * u * t * t * x2 + t * t * t;
                if (Mathf.Abs(bx - x) < 1e-5f) break;
                if (bx < x) lo = t; else hi = t;
                t = (lo + hi) * .5f;
            }
            float v = 1f - t;
            return 3f * v * v * t * y1 + 3f * v * t * t * y2 + t * t * t;
        }
    }
}

// Where the intro's pieces sit, from the mock's 390 x 844 frame: sizes scale
// with the smaller of the two screen ratios (so nothing outgrows a wide
// screen), centres keep the same fractions of the screen height, and the door
// panels always cover half the view each. World units, relative to the camera
// centre (x right, y up). Pure: no scene, no Screen.
public struct IntroLayout
{
    public const float MockW = 390f, MockH = 844f;

    // The PAUSE logo's parts, as fractions of pause_title_2.png (x from the left, y from the top; measured on the
    // art's solid pixels): the two pause bars, and the column ranges of bars | P | A | U | S | E.
    public static readonly Rect[] Bars =
    {
        Rect.MinMaxRect(0.148f, 0.426f, 0.179f, 0.642f),
        Rect.MinMaxRect(0.187f, 0.426f, 0.218f, 0.580f),
    };
    public static readonly float[] Columns = { 0f, 0.221f, 0.29f, 0.4355f, 0.5715f, 0.7105f, 1f };

    // The HapticGate gate frame (HomeIntro.GateFramePath, 512 x 512), as fractions of the image from its top, measured
    // on its solid pixels (alpha >= 0.5; HomeIntroTest re-measures them): the doors' inner edges (the columns either
    // side of the cut, where the frame draws its own red seam) run from GateSeamTop to GateSeamBottom, the whole
    // frame from GateFrameTop to GateFrameBottom. The live seam is that span, its glow stays inside the frame.
    public const float GateSeamTop = 87f / 512f, GateSeamBottom = 306f / 512f;
    public const float GateFrameTop = 36f / 512f, GateFrameBottom = 359f / 512f;
    // The mock's gate image: 320 x 320 px from 220 px down. The seam is 6 px wide; its glow pads it by 56 px.
    public const float GateTopPx = 220f, GatePx = 320f, SeamWidthPx = 6f, SeamGlowPx = 56f;

    public Vector2 view;          // visible world width / height
    public float unit;            // world units per mock pixel
    public float panelWidth;      // each black door panel
    public Vector2 gateCentre;    // the seam: where the two gate halves meet (its centre)
    public Vector2 gateArtCentre; // the centre of the HapticGate gate frame (both halves together)
    public float gateWidth;       // both halves together (the whole 512 px frame, as the mock's 320 px image)
    public Vector2 seamSize;      // the seam at the gate: the frame's own seam, between the doors' inner edges
    public float seamGlowPad;     // its glow reaches this much further (in all), still inside the frame's height
    public Vector2 wordCentre; public float wordWidth;
    public Vector2 moonCentre; public float moonSize;
    public Vector2 logoCentre; public float logoSize;      // the intro's centre pose (the logo image is square)
    public float promptY;         // TAP TO START: fraction of the screen height from the top
    public float promptPx;        // its type size in mock pixels

    public static IntroLayout Compute(float viewW, float viewH)
    {
        var l = new IntroLayout();
        if (viewW <= 0f || viewH <= 0f) { viewW = 5.625f; viewH = 10f; }
        l.view = new Vector2(viewW, viewH);
        float u = l.unit = Mathf.Min(viewW / MockW, viewH / MockH);
        l.panelWidth = viewW * .5f * 1.01f;
        l.gateArtCentre = new Vector2(0f, Y(GateTopPx + GatePx * .5f, viewH));
        l.gateWidth = GatePx * u;
        // The seam is measured on the gate art, so it is placed from the art's centre in the art's own scale (u):
        // it stays on the frame's seam whatever the screen's shape.
        float seamPx = GatePx * (GateSeamBottom - GateSeamTop), framePx = GatePx * (GateFrameBottom - GateFrameTop);
        l.gateCentre = l.gateArtCentre + new Vector2(0f, (.5f - (GateSeamTop + GateSeamBottom) * .5f) * GatePx * u);
        l.seamSize = new Vector2(SeamWidthPx * u, seamPx * u);
        l.seamGlowPad = Mathf.Min(SeamGlowPx, framePx - seamPx) * u;
        l.wordCentre = new Vector2(0f, Y(643.5f, viewH));
        l.wordWidth = 220f * u;
        l.moonCentre = new Vector2(0f, Y(150f, viewH));
        l.moonSize = 220f * u;
        l.logoCentre = new Vector2(0f, Y(390f, viewH));
        l.logoSize = 420f * u;
        l.promptY = 650f / MockH;
        l.promptPx = 17f;
        return l;
    }

    static float Y(float mockTop, float viewH) { return (.5f - mockTop / MockH) * viewH; }

    // Bar i of a logo drawn with centre `c` and size `s` (world): its rect.
    public static Rect BarRect(int i, Vector2 c, Vector2 s)
    {
        Rect b = Bars[i];
        return Rect.MinMaxRect(c.x + (b.xMin - .5f) * s.x, c.y + (.5f - b.yMax) * s.y,
                               c.x + (b.xMax - .5f) * s.x, c.y + (.5f - b.yMin) * s.y);
    }

    // How far a door panel slides for a shift in mock pixels: the jolt in mock units, the travel in panel widths
    // (210 of the mock's 196 px panel), so the panel always clears a wide screen.
    public float DoorShift(float px)
    {
        return px <= 0f ? px * unit : px / IntroSim.DoorTravelPx * panelWidth * (IntroSim.DoorTravelPx / 196f);
    }
}

// Cold start only. The boot scene (bootS0, the first scene of the build) arms
// the intro before it loads the home screen; the first home load after that
// plays it, and nothing ever arms it again, so coming home from a run, the
// tutorial or another menu page never replays it. While it is armed or playing
// it holds the home screen: the traffic, the PLAY flash and the buttons wait.
// Pure (no scene, no Time): the tests drive it directly.
public static class IntroLaunch
{
    public const string BootScene = "bootS0";
    public const string HomeScene = "startS4";

    static bool armed, begun, finished, replay;

    public static bool Armed { get { return armed; } }
    // The next home load replays the cold open (ColdOpen.Launch: Options > Tutorial, or PLAY before it was ever
    // passed): the intro starts on its lit sign and TAP TO START, without the gate.
    public static bool Replay { get { return replay; } }
    public static void ArmReplay() { armed = true; begun = false; finished = false; replay = true; }
    // True from the boot scene until the intro has handed the home screen over.
    public static bool Holding { get { return armed && !finished; } }

    // The boot scene, once per process.
    public static void Arm() { if (!begun && !finished) armed = true; }

    // A scene finished loading. True exactly once: for the cold start's home screen (the caller then plays the
    // intro). Any other scene arriving first, or a second home load, lets go of the hold.
    public static bool SceneLoaded(string scene)
    {
        if (scene == BootScene || !armed || finished) return false;
        if (scene == HomeScene && !begun) { begun = true; return true; }
        finished = true;
        replay = false;
        return false;
    }

    // The intro handed over (or could not be built, or its scene went away).
    public static void Finish() { finished = true; replay = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset() { armed = begun = finished = replay = false; }
}
