using UnityEngine;

// HOW THE ALTITUDE CHANGE FEELS (docs/altitude-change.md): the music and the rumble of the dive and of the climb. The ship's
// barrel roll and its ground shadow are AltitudeShipFx; this file is what is heard and felt in the hand.
//
//   MUSIC    a filter sweep over the level song on each move: a low-pass closes to SweepLowCutoff over SweepBeats beats and
//            opens again over as many, starting ON the next beat of the song (LevelBeat: the level track's own beat grid, the
//            boss rhythm work's clock over Resources/LevelBeatMaps.json). Without a clock (a track with no grid, the boss track
//            already in) it runs on a plain FallbackBeatSeconds beat. It shares the music source's one AudioLowPassFilter with
//            the kill cam's muffle (KillCamMusic) and stands down while that runs.
//   HAPTICS  a rumble: Haptics pulses every RumbleStep of the move's own (scaled) clock, as strong as the ground is rushing
//            (the ease's speed: light at both ends, firm through the middle). OPTIONS > VIBRATION turns it off with the rest.
//
// The rumble is stepped with the backdrop's scaled dt: a PAUSE mid-dive holds it and nothing is replayed after. The sweep
// follows the song, which plays on under a PAUSE.
public static class AltitudeFeel
{
    public const float RumbleStep = .16f;
    public const float OpenCutoff = 22000f;

    static int dives, climbs;
    static float rumbleClock;
    // the sweep
    static bool sweeping;
    static double sweepStartBeat;      // on the level clock (beats); NaN: the fallback's own clock
    static float sweepSeconds;         // the fallback's clock (unscaled)
    static AudioLowPassFilter lowPass;
    static bool lowPassAdded;

    public static int Sweeps { get; private set; }      // sweeps started (tests)
    public static int Pulses { get; private set; }      // rumble pulses asked for (tests; Haptics gates the device)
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

    // How hard the rumble is `t` (0..1) through a move: the ease's speed, 0..1 (smootherstep's derivative peaks at 1.875).
    public static float RumbleStrength(float t)
    {
        t = Mathf.Clamp01(t);
        return 30f * t * t * (1f - t) * (1f - t) / 1.875f;
    }

    public static Haptics.Pulse? PulseFor(float strength)
    {
        if (strength >= .75f) return Haptics.Pulse.Firm;
        if (strength >= .4f) return Haptics.Pulse.Medium;
        if (strength >= .1f) return Haptics.Pulse.Light;
        return null;
    }

    // One frame (AltitudeChange.Step): dt scaled, realDt not.
    public static void Step(AltitudePass pass, string world, float dt, float realDt)
    {
        if (pass.Dives != dives || pass.Climbs != climbs)
        {
            bool started = pass.Dives > dives || pass.Climbs > climbs;
            dives = pass.Dives; climbs = pass.Climbs;
            if (started) { rumbleClock = RumbleStep; BeginSweep(world); }
        }
        if (pass.Moving && dt > 0f)
        {
            rumbleClock += dt;
            if (rumbleClock >= RumbleStep)
            {
                rumbleClock -= RumbleStep;
                var p = PulseFor(RumbleStrength(pass.MoveProgress));
                if (p.HasValue) { Pulses++; Haptics.Play(p.Value); }
            }
        }
        StepSweep(realDt);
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
        dives = climbs = 0;
        rumbleClock = 0f;
        LevelBeat.Detach();
    }

    public static void ResetCounters() { Sweeps = 0; Pulses = 0; }
}
