using UnityEngine;

// THE DENIED CLIMB, as a hit (docs/altitude-change.md "The denied climb"; low boss worlds: the Desert, the Tide). The pull-up
// has stalled, the lock slams shut (AltitudePass.Locks) and from that instant, on the world's scaled clock (a PAUSE holds
// all of it):
//
//   0.00  THE HIT    the deep impact and the klaxon (AltitudeSfx.Denied) over the boss warning's own announce; the hit
//                    shake (HitFeedback: the hard jolt); the banner slams in (WorldBanner.Style.Alarm); a firm haptic;
//                    the music is CUT (AltitudeFeel.Duck: the filter shut to DeniedDuckCutoff)
//   0.00-1.0  THE RUMBLE  the camera keeps shaking, DeniedRumble dying away over DeniedRumbleSeconds (CameraKick, under
//                    its own ceiling so the board stays readable); haptic pulses every DeniedHapticStep, firm then lighter
//   0 / .42 / .84  THE ALARM  DeniedPulses red pulses on the screen's edges (HitFeedback.Flash)
//   0.55  THE SLAM   the music comes back all at once, on the song's next beat when it has a clock, with one more kick
//
// and the ship itself fights it (AltitudeShipFx: nose up, the thrusters sputtering, then dragged back down). Every strength
// is a knob in AltitudeTuning. There is no reduced-motion setting in the game; the red flash and the hit shake are
// HitFeedback's (HitFeedback.Enabled), the vibration is OPTIONS > VIBRATION's (Haptics).
public static class AltitudeDenied
{
    static float clock = -1f;          // seconds since the hit (-1: nothing running)
    static int pulses;
    static float hapticClock;
    static bool ducked;
    static double slamBeat;

    public static bool Active => clock >= 0f;
    public static float Clock => clock;
    public static int Hits { get; private set; }         // denied climbs played
    public static int Flashes { get; private set; }      // red pulses asked for
    public static int Haptic { get; private set; }       // haptic pulses asked for
    public static int Slams { get; private set; }        // the music slamming back in
    public static float Shake { get; private set; }      // the rumble's strength this frame (world units)
    public static bool Ducking => ducked;

    // The rumble `t` seconds after the hit: DeniedRumble at once, dying away (squared) to nothing at DeniedRumbleSeconds.
    public static float RumbleAt(float t)
    {
        if (t < 0f || t >= AltitudeTuning.DeniedRumbleSeconds) return 0f;
        float k = 1f - t / AltitudeTuning.DeniedRumbleSeconds;
        return Mathf.Min(AltitudeTuning.DeniedShakeCap, AltitudeTuning.DeniedRumble * k * k);
    }

    // How many red pulses have started by `t`.
    public static int PulsesBy(float t)
    {
        if (t < 0f) return 0;
        return Mathf.Min(AltitudeTuning.DeniedPulses, 1 + (int)(t / AltitudeTuning.DeniedPulseEvery));
    }

    // The haptic at `t`: the impact, a firm rumble, then lighter until it is over.
    public static Haptics.Pulse? HapticAt(float t)
    {
        if (t < 0f || t >= AltitudeTuning.DeniedHapticSeconds) return null;
        float k = t / AltitudeTuning.DeniedHapticSeconds;
        return k < .35f ? Haptics.Pulse.Firm : k < .7f ? Haptics.Pulse.Medium : Haptics.Pulse.Light;
    }

    public static void Begin()
    {
        Hits++;
        clock = 0f;
        pulses = 0;
        hapticClock = AltitudeTuning.DeniedHapticStep;   // (the first pulse on the hit itself)
        ducked = true;
        slamBeat = double.NaN;
        AltitudeSfx.Denied();
        AltitudeFeel.Duck(true);
        if (!Application.isPlaying) return;
        HitFeedback.Play();
        BossWarningAudio.Play(BossWarningBeat.Announce, 0);
    }

    // One frame (AltitudeChange.Step), dt scaled.
    public static void Step(float dt)
    {
        if (clock < 0f || dt <= 0f) return;
        clock += dt;
        Shake = RumbleAt(clock);
        // (the hit's own jolt rings out first: the two never add up on the camera)
        if (Shake > 0f && clock >= HitFeedback.ShakeTime) CameraKick.Kick(Shake);
        int due = PulsesBy(clock);
        while (pulses < due)
        {
            pulses++;
            Flashes++;
            if (Application.isPlaying && pulses > 1) HitFeedback.Flash(AltitudeTuning.DeniedFlash);   // (the first is the hit's own)
        }
        hapticClock += dt;
        if (hapticClock >= AltitudeTuning.DeniedHapticStep)
        {
            hapticClock -= AltitudeTuning.DeniedHapticStep;
            var p = HapticAt(clock);
            if (p.HasValue) { Haptic++; Haptics.Play(p.Value); }
        }
        if (ducked && clock >= AltitudeTuning.DeniedDuckSeconds)
        {
            // back on the beat: the first beat boundary after the cut has run (no clock: now)
            double beat = AltitudeFeel.BeatNow;
            if (double.IsNaN(slamBeat)) slamBeat = double.IsNaN(beat) ? double.NegativeInfinity : System.Math.Ceiling(beat);
            if (double.IsNaN(beat) || beat >= slamBeat || clock >= AltitudeTuning.DeniedDuckSeconds + AltitudeTuning.DeniedSlamWait)
            {
                ducked = false;
                Slams++;
                AltitudeFeel.Duck(false);
                CameraKick.Kick(AltitudeTuning.DeniedSlamKick);
                Haptics.Play(Haptics.Pulse.Firm);
            }
        }
        if (clock >= AltitudeTuning.DeniedSeconds && !ducked) { clock = -1f; Shake = 0f; }
    }

    public static void Reset()
    {
        if (ducked) AltitudeFeel.Duck(false);
        ducked = false;
        clock = -1f;
        pulses = 0;
        Shake = 0f;
    }

    public static void ResetCounters() { Hits = 0; Flashes = 0; Haptic = 0; Slams = 0; }
}
