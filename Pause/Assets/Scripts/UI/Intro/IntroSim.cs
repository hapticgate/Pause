using System;
using UnityEngine;

// The home intro ("the ripple becomes the pause") as a pure, deterministic
// simulation: no GameObjects, no Time, no scene. HomeIntro feeds it real
// (unscaled) frame time and the player's taps; the editor tests and the
// preview stills feed it a fake clock. See docs/intro.md.
//
//   Closed   0 .. OpenAt        the HapticGate mark on black: its seven bars arrive with the tap ripple,
//                               HAPTICGATE types itself in under them, a softer tap ripples them again
//   Open     open = 0 .. 3.2    the mark folds: a third ripple, the bars line up, the stack turns a quarter as it
//                               flies to the PAUSE logo's two pause bars, and the bars merge into them (the top four
//                               the first, the bottom three the second); the black lifts off the world, the sign
//                               lights, the moon lights
//   Ready    TAP TO START blinks; a tap begins the hand-off
//   HandOff  the moon leaves, the logo docks, the buttons roll in
//   Done     the home screen is itself again
//
// The mark's ripple is the brand's tap animation (hapticgategames.com, brand README): each bar is pushed sideways,
// TapStagger after the one above, alternating left and right and hardest in the middle; a spring pulls it back
// (velocity += -offset * SpringPull, then * SpringKeep, per 60 fps frame, at most SpringCap mark units off line).
// It is integrated here on a fixed 60 fps step, so it is a pure function of the intro clock.
//
// A tap on the mark folds it at once; taps after that never skip: each one raises the playback speed (Speeds),
// so everything still plays, only quicker. Taps in the first TapLockout real seconds are dropped (a stray tap
// carried over from the launch). On the first launch (noRush) every tap before TAP TO START is dropped.
//
// Sound (HomeIntro / IntroAudio play it): each ripple is a soft synthesised thump; the user's HapticGate clip
// starts at GateSoundAt so its latch hit (GateHit seconds into the clip) lands on the fold; a tap that folds the
// mark early starts it, or moves it, to the hit. It fades at the surge, where the home music starts.
public sealed class IntroSim
{
    public enum Stage { Closed, Open, Ready, HandOff, Done }

    // ---- the timeline (seconds; "open" clock = time - OpenAt) ----------------
    public const float OpenAt = 1.6f;              // the mark folds
    public const float GateHit = 1.11f;            // the latch hit inside the HapticGate clip (GateAudio.OpenImpactSeconds)
    public const float GateSoundAt = OpenAt - GateHit;   // 0.49 s: the clip starts here so the hit lands on the fold
    public const float TapLockout = 0.15f;
    public static readonly float[] Speeds = { 1f, 2.5f, 4f };

    // ---- the mark (HapticGateMark: the brand's 105 x 105 box, seven 81 x 9 bars, 13 apart, the red set) ----------
    public const int MarkBars = HapticGateMark.Bars;
    public const float MarkBox = HapticGateMark.Box, MarkBarW = HapticGateMark.BarW, MarkBarH = HapticGateMark.BarH;
    public static readonly float[] MarkLeft = HapticGateMark.Left;
    public static readonly float[] MarkTop = HapticGateMark.Top;
    public static readonly Color32[] MarkRed = HapticGateMark.Red;
    // The ripple: the page's spring, per 60 fps frame, in mark units.
    public const float TapStagger = HapticGateMark.TapStagger, SpringPull = HapticGateMark.SpringPull, SpringKeep = HapticGateMark.SpringKeep;
    public const float SpringCap = HapticGateMark.SpringCap, SpringFrame = HapticGateMark.SpringFrame;
    // The mark arrives with the first tap (each bar appears as its push lands); a softer one follows; the fold
    // is the third, full strength.
    public const float ArriveAt = .25f, ArriveSeconds = .08f;
    public static readonly float[] TapAt = { ArriveAt, 1.05f };
    public static readonly float[] TapStrength = { 1f, .6f };
    public const float FoldStrength = 1f;
    // HAPTICGATE types itself in under the mark (one letter per WordTypeStep), and backspaces away on the fold.
    public const int WordLetters = HapticGateMark.Letters;
    public const float WordInAt = .5f, WordTypeStep = .04f, WordOutStep = .025f;
    // The fold (open clock), three overlapping moves:
    //   straighten  the ripple settles and the bars line up, left edges together, gaps closing to TightGap units
    //   turn        the stack, as one body, turns a quarter (anticlockwise: the top bar ends on the left) while it
    //               travels to the pause bars and shrinks until a bar is as long as they are
    //   merge       bar k (top four onto the first pause bar, bottom three onto the second) slides into its bar,
    //               MergeStagger after the one above, taking its exact size and the logo's red
    public const float StraightenAt = .08f, StraightenSeconds = .26f, TightGap = 1f;
    public const float StackFill = .8f;            // the turned stack's bars fill this much of their seventh of the footprint
    public const float TurnAt = .14f, TurnSeconds = .5f, MoveAt = .1f, MoveSeconds = .56f;
    public const float MergeAt = .5f, MergeStagger = .025f, MergeSeconds = .32f;
    public const int FirstBarShare = 4;            // bars 0..3 make the first (taller) pause bar, 4..6 the second
    // The black under the mark lifts off the (still dimmed) world.
    public const float CurtainDelay = .15f, CurtainSeconds = .75f;

    public const float PushDelay = 0.1f, PushSeconds = 1.8f, PushFrom = 1.25f;

    // The sign (open clock). The bars buzz on as the last mark bar has landed.
    public const float BarsAt = 1f, BarsSeconds = 0.5f;
    public const int Letters = 5;                  // P A U S E
    public static readonly float[] LetterAt = { 1.5f, 1.7f, 1.85f, 2.05f, 2.2f };
    public static readonly float[] LetterSeconds = { 0.45f, 0.45f, 0.55f, 0.45f, 0.5f };
    public const float HumAt = 1.5f, HumPeriod = 1.3f, HumGain = 0.15f;
    public const float SurgeAt = 2.5f, SurgeSeconds = 0.5f, SurgePeak = 1.9f;
    public const float UnlitBrightness = 0.28f;

    public const float MoonSeconds = 0.9f, MoonDarkAlpha = 0.5f, MoonDarkBrightness = 0.12f, MoonPeakBrightness = 1.7f;
    // The moon turns on its axis like the backdrop's planets (BackdropPlanet shader): the surface slides east to
    // west across the face while the outline and the lit side stay put. MoonTurnSeconds per half turn of longitude.
    public const float MoonTurnSeconds = 40f, MoonLeaveTurn = 1.2f;
    public const float GlowSeconds = 1.4f, GlowRest = 0.6f;
    public const float VeilDark = 0.85f, VeilSeconds = 1.2f;   // the backdrop shows at 15 % until the surge

    public const float PromptAt = 3.2f, PromptInSeconds = 0.3f, BlinkAt = 3.5f, BlinkPeriod = 1.1f, BlinkLow = 0.25f;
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
    // dropped: it neither folds the mark early nor speeds the intro up. TAP TO START itself still starts.
    public bool noRush;
    public float Speed { get { return Speeds[speedIndex]; } }
    public float Open { get { return time - OpenAt; } }
    public bool Running { get { return stage != Stage.Done; } }

    // ---- events (haptics / sound hooks) --------------------------------------
    public Action<int> Beat;       // each ripple of the mark before the fold (0 the arrival, 1 the softer one)
    public Action<float> GateSound; // once: start the HapticGate clip at this many seconds into it
    public Action Folded;          // the mark folds (its third ripple): the bars lift off for the pause bars
    public Action BarsOn;          // the pause bars buzz on
    public Action<int> LetterLit;  // 0..4 = P A U S E
    public Action Surge;
    public Action BecameReady;
    public Action HandOffBegan;
    public Action Finished;        // once

    int beats, letters;
    bool barsFired, surgeFired, gateFired;
    float foldAt = OpenAt;         // the intro clock at the fold (OpenAt; the jump keeps it there too)
    public bool GateSoundStarted { get { return gateFired; } }
    public bool SurgeFired { get { return surgeFired; } }
    public int BeatsFired { get { return beats; } }

    public IntroSim() { Reset(); }

    public void Reset()
    {
        stage = Stage.Closed;
        time = real = handOff = 0f;
        speedIndex = 0; tapsTaken = 0; beats = 0; letters = 0;
        barsFired = surgeFired = gateFired = false;
        foldAt = OpenAt;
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
            // the tap folds the mark now; the clip starts on (or jumps to) its latch hit.
            time = OpenAt;
            stage = Stage.Open;
            beats = TapAt.Length;      // the ripples it skipped are not played late
            FireGateSound(GateHit);
            if (Folded != null) Folded();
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
        while (stage == Stage.Closed && beats < TapAt.Length && TapAt[beats] <= time && TapAt[beats] < OpenAt)
        {
            // events in time order even on a long frame: the clip starts before a later ripple
            if (TapAt[beats] >= GateSoundAt) FireGateSound(Mathf.Min(time - GateSoundAt, GateHit));
            int i = beats++;
            if (Beat != null) Beat(i);
        }
        if (stage == Stage.Closed && time >= GateSoundAt) FireGateSound(Mathf.Min(time - GateSoundAt, GateHit));
        if (stage == Stage.Closed && time >= OpenAt)
        {
            stage = Stage.Open;
            if (Folded != null) Folded();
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

    // Straight to the lit sign and TAP TO START, without the mark (a replay of the cold open: IntroLaunch.Replay).
    // No event fires: nothing ripples, buzzes or strikes.
    public void JumpToReady()
    {
        if (stage == Stage.HandOff || stage == Stage.Done) return;
        time = OpenAt + ReadyAt + VeilSeconds;     // the veil has lifted, the moon is lit
        real = Mathf.Max(real, TapLockout);
        stage = Stage.Ready;
        speedIndex = 0;
        beats = TapAt.Length;
        letters = Letters;
        barsFired = surgeFired = gateFired = true;
    }

    // How long the hand-off takes for `n` rolling rows: the last row lands (the moon and the dock are done by then).
    public static float HandOffSeconds(int n)
    {
        float rows = ButtonsDelay + ButtonStagger * (Mathf.Max(1, n) - 1) + ButtonSeconds;
        return Mathf.Max(rows, Mathf.Max(MoonLeaveSeconds, Mathf.Max(DockDelay + DockSeconds, WipeDelay + WipeSeconds)));
    }

    // ---- what the view draws (all pure functions of the clocks) ---------------

    // ---- the mark -------------------------------------------------------------

    // Bar k's push from a tap of strength 1: alternating left (k even) and right, hardest in the middle.
    public static float Push(int k) { return HapticGateMark.Push(k); }

    // The intro-clock time bar k gets the push of tap j (0, 1: the ripples on the mark; 2: the fold).
    public static float KickAt(int j, int k) { return (j < TapAt.Length ? TapAt[j] : OpenAt) + k * TapStagger; }
    static float KickStrength(int j) { return j < TapStrength.Length ? TapStrength[j] : FoldStrength; }

    // Bar k's sideways offset from its place in the mark, in mark units (+ right), at intro time t: the page's spring
    // integrated frame by frame from the first push (taps that never came, because a tap folded the mark early, are
    // the ones before the fold that t has not reached: the fold puts t at OpenAt, so they all have).
    public static float BarOffsetAt(int k, float t)
    {
        float first = KickAt(0, k);
        if (t <= first) return 0f;
        float end = OpenAt + StraightenAt + StraightenSeconds;   // straightened: on line for good
        if (t >= end) return 0f;
        float x = 0f, v = 0f, prev = 0f, sign = Push(k);
        int j = 0, kicks = TapAt.Length + 1;
        // step from the first push's frame
        int f0 = Mathf.FloorToInt(first / SpringFrame), f1 = Mathf.FloorToInt(t / SpringFrame);
        for (int f = f0; f <= f1; f++)
        {
            float ft = (f + 1) * SpringFrame;
            while (j < kicks && KickAt(j, k) <= ft - SpringFrame) { v += KickStrength(j) * sign; j++; }
            prev = x;
            HapticGateMark.Spring(ref x, ref v);
        }
        // between frames: linear, so the bar never snaps from frame to frame of the display
        float frac = Mathf.Clamp01(t / SpringFrame - f1);
        return Mathf.Lerp(prev, x, frac);
    }
    public float BarOffset(int k) { return BarOffsetAt(k, time); }

    // Bar k's alpha: it appears as its first push lands, and stays (the fold hands it over to the sign, MorphAlpha).
    public static float MarkAlphaAt(int k, float t) { return Mathf.Clamp01((t - KickAt(0, k)) / ArriveSeconds); }
    public float MarkAlpha(int k) { return Open < BarsAt ? MarkAlphaAt(k, time) : 0f; }

    // The fold, open clock. Straighten: 0 the rippling mark .. 1 the bars lined up and close together.
    public float Straighten { get { return StraightenAtO(Open); } }
    public static float StraightenAtO(float o) { return Ease.InOut((o - StraightenAt) / StraightenSeconds); }
    // The stack's quarter turn, 0 .. 1.
    public float GroupTurn { get { return GroupTurnAt(Open); } }
    public static float GroupTurnAt(float o) { return Ease.Bezier(.55f, 0f, .25f, 1f, (o - TurnAt) / TurnSeconds); }
    // The stack's travel from the mark to the pause bars (and its shrink), 0 .. 1.
    public float GroupMove { get { return GroupMoveAt(Open); } }
    public static float GroupMoveAt(float o) { return Ease.Bezier(.6f, 0f, .2f, 1f, (o - MoveAt) / MoveSeconds); }
    // Bar k sliding into its pause bar, 0 .. 1.
    public static float MergeAt0(int k) { return MergeAt + k * MergeStagger; }
    public float Merge(int k) { return MergeAtO(k, Open); }
    public static float MergeAtO(int k, float o) { return Ease.Bezier(.45f, 0f, .2f, 1f, (o - MergeAt0(k)) / MergeSeconds); }
    // 0 .. 1 from its own red to the logo's.
    public float Recolour(int k) { return Mathf.Clamp01((Open - MergeAt0(k)) / MergeSeconds); }
    // Which pause bar bar k lands on: the top four the first (taller) one, the bottom three the second.
    public static int Target(int k) { return k < FirstBarShare ? 0 : 1; }
    public bool Landed(int k) { return Open >= MergeAt0(k) + MergeSeconds; }
    public bool AllLanded { get { return Landed(MarkBars - 1); } }

    // HAPTICGATE: how many letters show (typed in left to right, backspaced away on the fold).
    public int WordShown
    {
        get
        {
            int typed = time < WordInAt ? 0 : Mathf.Min(WordLetters, 1 + Mathf.FloorToInt((Mathf.Min(time, OpenAt) - WordInAt) / WordTypeStep));
            if (Open <= 0f) return typed;
            return Mathf.Max(0, typed - Mathf.FloorToInt(Open / WordOutStep) - 1);
        }
    }

    // The black under the mark: whole until just after the fold, then lifting off the (dim) world.
    public float CurtainAlpha { get { return CurtainAt(Open); } }
    public static float CurtainAt(float o) { return 1f - Ease.Std((o - CurtainDelay) / CurtainSeconds); }
    public bool CurtainGone { get { return Open >= CurtainDelay + CurtainSeconds; } }

    // The world behind the mark pushes in from PushFrom to 1.
    public float WorldScale
    {
        get { return Mathf.Lerp(PushFrom, 1f, Ease.Bezier(.2f, .8f, .2f, 1f, (Open - PushDelay) / PushSeconds)); }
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
// screen) and centres keep the same fractions of the screen height. World
// units, relative to the camera centre (x right, y up). Pure: no scene, no Screen.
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

    // The HapticGate mark: its 105-unit box MarkPx mock px wide, centred MarkTopPx down; HAPTICGATE (the wordmark
    // texture, ten equal Martian Mono cells) WordPx wide, centred WordTopPx down. Together they sit round the
    // sign's centre (390 px down), the mark a little above it.
    public const float MarkPx = 132f, MarkTopPx = 368f, WordPx = 214f, WordTopPx = 470f;

    public Vector2 view;          // visible world width / height
    public float unit;            // world units per mock pixel
    public Vector2 markCentre;    // the centre of the mark's 105 x 105 box
    public float markUnit;        // world units per mark unit (the box is 105 of them)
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
        l.markCentre = new Vector2(0f, Y(MarkTopPx, viewH));
        l.markUnit = MarkPx * u / IntroSim.MarkBox;
        l.wordCentre = new Vector2(0f, Y(WordTopPx, viewH));
        l.wordWidth = WordPx * u;
        l.moonCentre = new Vector2(0f, Y(150f, viewH));
        l.moonSize = 220f * u;
        l.logoCentre = new Vector2(0f, Y(390f, viewH));
        l.logoSize = 420f * u;
        l.promptY = 650f / MockH;
        l.promptPx = 17f;
        return l;
    }

    static float Y(float mockTop, float viewH) { return (.5f - mockTop / MockH) * viewH; }

    // Bar k of the mark at rest, relative to the mark's centre (world): its centre. Its size is MarkBarW x MarkBarH
    // mark units.
    public Vector2 MarkBarCentre(int k)
    {
        float x = IntroSim.MarkLeft[k] + IntroSim.MarkBarW * .5f - IntroSim.MarkBox * .5f;
        float y = IntroSim.MarkBox * .5f - (IntroSim.MarkTop[k] + IntroSim.MarkBarH * .5f);
        return new Vector2(x, y) * markUnit;
    }

    // Bar i of a logo drawn with centre `c` and size `s` (world): its rect.
    public static Rect BarRect(int i, Vector2 c, Vector2 s)
    {
        Rect b = Bars[i];
        return Rect.MinMaxRect(c.x + (b.xMin - .5f) * s.x, c.y + (.5f - b.yMax) * s.y,
                               c.x + (b.xMax - .5f) * s.x, c.y + (.5f - b.yMin) * s.y);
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
