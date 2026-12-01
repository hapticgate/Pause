using UnityEngine;

// HOW THE ALTITUDE CHANGE FEELS (docs/altitude-change.md): the music and the rumble of the dive and of the climb. The ship's
// barrel roll and its ground shadow are AltitudeShipFx; this file is what is heard and felt in the hand.
//
//   MUSIC    a filter sweep over the level song on each move: a low-pass closes to SweepLowCutoff over SweepBeats beats and
//            opens again over as many, starting ON the next beat of the song (LevelBeat: the level track's own beat grid, the
//            boss rhythm work's clock over Resources/LevelBeatMaps.json). Without a clock (a track with no grid, the boss track
//            already in) it runs on a plain FallbackBeatSeconds beat. It shares the music source's one AudioLowPassFilter with
//            the kill cam's muffle (KillCamMusic) and stands down while that runs.
//   HAPTICS  one pattern per move, shaped like the move (user, 2026-11-30: "lets vibrate on acend and decent"):
//            THE DIVE   the grab (a firm double), a rumble building through the shaking, a firm triple on the punch through
//                       the cloud, and one last thud as the ship bottoms out (DivePattern, over DiveSeconds)
//            THE CLIMB  a lift: a firm double kick as the thrusters light, then medium and light pulses spreading out as the
//                       ship rises (ClimbPattern) -- every climb: the ordinary one, a forced one and "ALTITUDE RESTORED"
//            THE TRY    on a low boss world the denied pull-up starts with the same ignition kick, cut off before the lock
//                       (StallCut): from the lock on the vibration is AltitudeDenied's alone, and no tap of a move ever lands
//                       while that pattern runs. A new move replaces the one running.
//            Through Haptics.Play: OPTIONS > VIBRATION (DeathHaptics.Enabled) turns it off with the rest.
//
// The patterns run on the backdrop's scaled dt: a PAUSE mid-dive holds them and nothing is replayed after. The sweep
// follows the song, which plays on under a PAUSE.
public static class AltitudeFeel
{
    public const float OpenCutoff = 22000f;

    // One pulse of a pattern: `at` seconds into the move.
    public struct Tap
    {
        public float at;
        public Haptics.Pulse pulse;
        public Tap(float at, Haptics.Pulse pulse) { this.at = at; this.pulse = pulse; }
    }
    const Haptics.Pulse L = Haptics.Pulse.Light, M = Haptics.Pulse.Medium, F = Haptics.Pulse.Firm;
    // The dive (2.4 s): the GRAB (a firm double as gravity takes the ship), a rumble building through the shaking, the PUNCH
    // through the cloud at 1.2 s (a firm triple), then easing off into one last thud as the ship bottoms out.
    public static readonly Tap[] DivePattern =
    {
        new Tap(0f, F), new Tap(.07f, F), new Tap(.36f, L), new Tap(.55f, L), new Tap(.72f, M), new Tap(.86f, M), new Tap(.98f, M),
        new Tap(1.08f, F), new Tap(1.2f, F), new Tap(1.25f, F), new Tap(1.3f, F), new Tap(1.55f, M), new Tap(1.8f, M),
        new Tap(2.05f, L), new Tap(2.34f, F),
    };
    public const float GrabTapAt = 0f, PunchTapAt = 1.2f;   // (AltitudeShipFx.GrabSeconds; AltitudeClouds.PunchAt of DiveSeconds)
    // The climb: the thrusters light (a double kick), then the lift fading out as the ship rises. Done by 1.2 s, so even a
    // forced climb (1.4 s) plays all of it.
    public static readonly Tap[] ClimbPattern =
    {
        new Tap(0f, F), new Tap(.07f, F), new Tap(.2f, M), new Tap(.34f, M), new Tap(.5f, M), new Tap(.68f, L), new Tap(.9f, L), new Tap(1.15f, L),
    };
    // The denied pull-up plays the climb's taps up to here, well before the lock (StallRiseSeconds) where AltitudeDenied takes over.
    public static float StallCut => AltitudeTuning.StallRiseSeconds - .1f;

    static int dives, climbs, stalls;
    static Tap[] pattern;
    static float patternClock, patternCut;
    static int patternNext;
    // the sweep
    static bool sweeping;
    static double sweepStartBeat;      // on the level clock (beats); NaN: the fallback's own clock
    static float sweepSeconds;         // the fallback's clock (unscaled)
    static AudioLowPassFilter lowPass;
    static bool lowPassAdded;

    public static int Sweeps { get; private set; }      // sweeps started (tests)
    public static int Pulses { get; private set; }      // pattern pulses asked for (tests; Haptics gates the device)
    public static int DivePatterns { get; private set; }    // patterns started (tests)
    public static int ClimbPatterns { get; private set; }
    public static int StallPatterns { get; private set; }
    public static bool PatternRunning => pattern != null;
    public static bool Sweeping => sweeping;
    public static float SweepAmount { get; private set; }   // 0 open .. 1 closed
    // Tests: stands in for "the song's beat now" (null: LevelBeat).
    public static System.Func<double> BeatOverride;

    // 0 -> 1 -> 0 over p 0..1: closed at the middle, eased both ways.
    public static float Shape(float p)
    {
        if (p <= 0f || p >= 1f) return 0f;
        return AltitudePass.Ease(p < .5f ? p * 2f : 2f - p * 2f);
    }

    // Log-space cutoff for an amount (so the sweep sounds even).
    public static float CutoffFor(float amount)
    {
        return Mathf.Exp(Mathf.Lerp(Mathf.Log(OpenCutoff), Mathf.Log(AltitudeTuning.SweepLowCutoff), Mathf.Clamp01(amount)));
    }

    // One frame (AltitudeChange.Step): dt scaled, realDt not.
    public static void Step(AltitudePass pass, string world, float dt, float realDt)
    {
        if (pass.Dives != dives || pass.Climbs != climbs || pass.Stalls != stalls)
        {
            bool dived = pass.Dives > dives, climbed = pass.Climbs > climbs, stalled = pass.Stalls > stalls;
            dives = pass.Dives; climbs = pass.Climbs; stalls = pass.Stalls;
            if (dived || climbed) BeginSweep(world);
            if (climbed) { ClimbPatterns++; BeginPattern(ClimbPattern, float.PositiveInfinity); }
            else if (dived) { DivePatterns++; BeginPattern(DivePattern, float.PositiveInfinity); }
            else if (stalled) { StallPatterns++; BeginPattern(ClimbPattern, StallCut); }
        }
        StepPattern(dt);
        StepSweep(realDt);
    }

    static void BeginPattern(Tap[] taps, float cut)
    {
        pattern = taps;
        patternClock = 0f;
        patternCut = cut;
        patternNext = 0;
        StepPattern(0f);   // (the first tap on the move's first frame)
    }

    static void StepPattern(float dt)
    {
        if (pattern == null) return;
        if (dt < 0f) dt = 0f;
        patternClock += dt;
        while (patternNext < pattern.Length && pattern[patternNext].at <= patternClock)
        {
            var tap = pattern[patternNext++];
            // the denied climb's own pattern owns the hand from the lock on
            if (tap.at > patternCut || AltitudeDenied.Active) { pattern = null; return; }
            Pulses++;
            Haptics.Play(tap.pulse);
        }
        if (patternNext >= pattern.Length) pattern = null;
    }

    static void BeginSweep(string world)
    {
        Sweeps++;
        sweeping = true;
        sweepSeconds = 0f;
        if (BeatOverride != null) { sweepStartBeat = System.Math.Ceiling(BeatOverride()); return; }
        sweepStartBeat = double.NaN;
        if (!Application.isPlaying) return;
        var src = WorldMusic.BackgroundSource;
        if (!LevelBeat.Attached) LevelBeat.Attach(src, world);
        LevelBeat.Tick();
        var beat = LevelBeat.Source;
        if (beat != null) sweepStartBeat = System.Math.Ceiling(beat.BeatNow);   // it starts on the next beat
    }

    static void StepSweep(float realDt)
    {
        if (!sweeping) return;
        float p;
        float span = Mathf.Max(.5f, AltitudeTuning.SweepBeats * 2f);
        if (BeatOverride != null) p = (float)((BeatOverride() - sweepStartBeat) / span);
        else
        {
            LevelBeat.Tick();
            var beat = LevelBeat.Source;
            if (beat != null && !double.IsNaN(sweepStartBeat)) p = (float)((beat.BeatNow - sweepStartBeat) / span);
            else
            {
                // no clock (or it went with the track): a plain beat, carried on from where the sweep had got to
                sweepStartBeat = double.NaN;
                sweepSeconds += Mathf.Max(0f, realDt);
                p = sweepSeconds / (span * AltitudeTuning.FallbackBeatSeconds);
            }
            if (p > 0f && !double.IsNaN(sweepStartBeat)) sweepSeconds = p * span * AltitudeTuning.FallbackBeatSeconds;
        }
        SweepAmount = Shape(p);
        Apply(SweepAmount);
        if (p >= 1f) EndSweep();
    }

    static void Apply(float amount)
    {
        if (ducking) return;   // (the cut holds the filter shut)
        ApplyCutoff(amount <= 0f ? -1f : CutoffFor(amount));
    }

    // (hz < 0: nothing to do unless the filter is already there, then open)
    static void ApplyCutoff(float hz)
    {
        if (!Application.isPlaying || KillCamMusic.Muffling) return;   // the kill cam owns the filter while it replays
        var src = WorldMusic.BackgroundSource;
        if (src == null) return;
        if (lowPass == null)
        {
            if (hz < 0f) return;
            lowPass = src.GetComponent<AudioLowPassFilter>();
            lowPassAdded = lowPass == null;
            if (lowPass == null) lowPass = src.gameObject.AddComponent<AudioLowPassFilter>();
        }
        lowPass.enabled = true;
        lowPass.cutoffFrequency = hz < 0f ? OpenCutoff : hz;
    }

    // THE CUT (AltitudeDenied): the music's filter shut right down, at once, until it is let go -- then open again at once.
    static bool ducking;
    public static bool Ducked => ducking;
    public static int Ducks { get; private set; }
    public static void Duck(bool on)
    {
        if (on == ducking) return;
        ducking = on;
        if (on) { Ducks++; ApplyCutoff(AltitudeTuning.DeniedDuckCutoff); }
        else if (sweeping) Apply(SweepAmount);
        else EndSweep();
    }

    // The song's beat right now (NaN: it has no clock).
    public static double BeatNow
    {
        get
        {
            if (BeatOverride != null) return BeatOverride();
            if (!Application.isPlaying) return double.NaN;
            LevelBeat.Tick();
            var beat = LevelBeat.Source;
            return beat != null ? beat.BeatNow : double.NaN;
        }
    }

    static void EndSweep()
    {
        sweeping = false;
        SweepAmount = 0f;
        if (lowPass != null && !KillCamMusic.Muffling)
        {
            lowPass.cutoffFrequency = OpenCutoff;
            lowPass.enabled = false;
            if (lowPassAdded) { if (Application.isPlaying) Object.Destroy(lowPass); else Object.DestroyImmediate(lowPass); }
        }
        lowPass = null;
        lowPassAdded = false;
    }

    // A new visit, a scene change, the switch: the song is open and nothing is pending.
    public static void Reset()
    {
        ducking = false;
        if (sweeping || lowPass != null) EndSweep();
        dives = climbs = stalls = 0;
        pattern = null;
        patternClock = 0f;
        LevelBeat.Detach();
    }

    public static void ResetCounters() { Sweeps = 0; Pulses = 0; DivePatterns = 0; ClimbPatterns = 0; StallPatterns = 0; }
}
