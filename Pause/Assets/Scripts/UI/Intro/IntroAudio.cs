using UnityEngine;

// The home intro's neon sounds (docs/intro.md), quiet and short, synthesised
// once at runtime (no audio files, nothing downloaded):
//
//   BarsBuzz    the pause bars buzzing on: a 120 Hz transformer hum whose
//               level follows the bars' stepped flicker (on, off, on, 0.2, on)
//               and dies away as they settle (0.5 s)
//   LetterBuzz  the same hum, shorter, following a letter's flicker (0.45 s)
//   Tick        a light glassy click as each letter strikes (35 ms)
//   Tap         the HapticGate mark's ripple: a soft, low thump, felt more than
//               heard (a sine falling 150 to 55 Hz under a short knock, 0.16 s)
//
// The HapticGate clip itself is GateAudio's (PlayOpen / AlignOpen / StopOpen).
// Same switches as GateAudio: GateAudio.Simulate (tests count, nothing plays),
// GateAudio.MutedSource (EFFECTS off: nothing starts), and AudioListener.volume
// (the EFFECTS slider) scales whatever plays. No allocation per cue.
public static class IntroAudio
{
    public const int Rate = 44100;
    public const float BuzzHz = 120f;
    public const float BarsBuzzSeconds = .5f, LetterBuzzSeconds = .45f, TickSeconds = .035f;
    public const float TapSeconds = .16f;
    public const float BuzzGain = .16f, TickGain = .2f, TapGain = .5f;   // kept under the HapticGate clip (0.9)
    public const int Voices = 3;                          // letters 0.15 - 0.2 s apart overlap a little

    public static int Buzzes { get; private set; }
    public static int Ticks { get; private set; }
    public static int Taps { get; private set; }

    static AudioClip barsBuzz, letterBuzz, tick, tap;
    static readonly AudioSource[] voices = new AudioSource[Voices];
    static AudioSource tickVoice, tapVoice;
    static int next;
    static GameObject host;

    public static AudioClip BarsBuzz { get { Make(); return barsBuzz; } }
    public static AudioClip LetterBuzz { get { Make(); return letterBuzz; } }
    public static AudioClip Tick { get { Make(); return tick; } }
    public static AudioClip Tap { get { Make(); return tap; } }

    // Builds the four clips (once). HomeIntro calls it while building, so the first cue costs nothing.
    public static void Make()
    {
        if (barsBuzz != null && letterBuzz != null && tick != null && tap != null) return;
        barsBuzz = Clip("intro_neon_bars", BarsBuzzSeconds, BuzzSamples(BarsBuzzSeconds, true));
        letterBuzz = Clip("intro_neon_letter", LetterBuzzSeconds, BuzzSamples(LetterBuzzSeconds, false));
        tick = Clip("intro_neon_tick", TickSeconds, TickSamples());
        tap = Clip("intro_mark_tap", TapSeconds, TapSamples());
    }

    static AudioClip Clip(string name, float seconds, float[] data)
    {
        var c = AudioClip.Create(name, data.Length, 1, Rate, false);
        c.SetData(data, 0);
        c.hideFlags = HideFlags.DontSave;
        return c;
    }

    // The flicker the sound follows: IntroSim's bars / letter steps, as a share of the clip.
    public static float Level(bool bars, float s)
    {
        if (bars)
        {
            if (s < .15f) return 1f;
            if (s < .30f) return 0f;
            if (s < .40f) return 1f;
            if (s < .55f) return .2f;
            return 1f;
        }
        if (s < .20f) return 1f;
        if (s < .35f) return 0f;
        if (s < .50f) return .8f;
        if (s < .65f) return 0f;
        if (s < .80f) return 1f;
        return .4f;
    }

    public static float[] BuzzSamples(float seconds, bool bars)
    {
        int n = Mathf.RoundToInt(seconds * Rate);
        var d = new float[n];
        uint rng = bars ? 0x1234567u : 0x7654321u;
        float level = 0f, crackle = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, s = t / seconds;
            // the step pattern, smoothed over ~3 ms so the steps do not click
            level += (Level(bars, s) - level) * .008f;
            float tail = s < .7f ? 1f : Mathf.Clamp01((1f - s) / .3f);
            float ph = t * BuzzHz;
            float hum = .55f * Mathf.Sin(ph * 2f * Mathf.PI) + .25f * Mathf.Sin(ph * 4f * Mathf.PI) + .12f * Mathf.Sin(ph * 6f * Mathf.PI);
            // the gas ionising: a soft saw edge and sparse crackle
            float saw = .15f * (2f * (ph - Mathf.Floor(ph)) - 1f);
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            float noise = (rng & 0xffff) / 32768f - 1f;
            if ((rng >> 20) % 900 == 0) crackle = 1f;
            crackle *= .992f;
            float v = (hum + saw) * level * tail + noise * .35f * crackle * level;
            float edge = Mathf.Clamp01(i / (Rate * .004f)) * Mathf.Clamp01((n - 1 - i) / (Rate * .004f));
            d[i] = Mathf.Clamp(v * edge, -1f, 1f);
        }
        return d;
    }

    public static float[] TickSamples()
    {
        int n = Mathf.RoundToInt(TickSeconds * Rate);
        var d = new float[n];
        uint rng = 0x2468aceu;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Exp(-t * 140f);
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            float noise = (rng & 0xffff) / 32768f - 1f;
            float ping = Mathf.Sin(t * 2400f * 2f * Mathf.PI) * .7f + Mathf.Sin(t * 3700f * 2f * Mathf.PI) * .3f;
            float attack = Mathf.Clamp01(i / (Rate * .0008f));
            d[i] = Mathf.Clamp((ping * .7f + noise * .3f) * env * attack, -1f, 1f);
        }
        return d;
    }

    // The mark's thump: a sine sliding from 150 to 55 Hz with a fast exponential decay, and a 4 ms knock of filtered
    // noise on top so a phone speaker (which cannot play 55 Hz) still hears the touch. Ends at rest.
    public static float[] TapSamples()
    {
        int n = Mathf.RoundToInt(TapSeconds * Rate);
        var d = new float[n];
        uint rng = 0x13579bdu;
        float phase = 0f, knock = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float hz = 55f + 95f * Mathf.Exp(-t * 38f);
            phase += hz / Rate;
            float body = Mathf.Sin(phase * 2f * Mathf.PI) * Mathf.Exp(-t * 26f);
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            float noise = (rng & 0xffff) / 32768f - 1f;
            knock += (noise - knock) * .35f;                       // a soft low-passed knock
            float click = knock * Mathf.Exp(-t * 900f) * .6f;
            float attack = Mathf.Clamp01(i / (Rate * .0015f));
            float release = Mathf.Clamp01((n - 1 - i) / (Rate * .01f));
            d[i] = Mathf.Clamp((body * .9f + click) * attack * release, -1f, 1f);
        }
        return d;
    }

    // The mark ripples (strength 1 on its arrival, softer after).
    public static void PlayTap(float strength)
    {
        if (!Ready()) return;
        Taps++;
        if (GateAudio.Simulate || tap == null) return;
        if (tapVoice == null) tapVoice = NewSource();
        tapVoice.Stop();
        tapVoice.clip = tap;
        tapVoice.volume = TapGain * Mathf.Clamp01(strength);
        tapVoice.Play();
    }

    // The bars buzz on.
    public static void PlayBars() { if (Ready()) Buzz(true); }

    // A letter strikes: a tick, and its own short buzz.
    public static void PlayLetter()
    {
        if (!Ready()) return;
        Ticks++;
        if (!GateAudio.Simulate && tick != null)
        {
            if (tickVoice == null) tickVoice = NewSource();
            tickVoice.Stop();
            tickVoice.clip = tick;
            tickVoice.volume = TickGain;
            tickVoice.Play();
        }
        Buzz(false);
    }

    // The tick alone (a pip landing, a hint chip): no buzz.
    public static void PlayTick()
    {
        if (!Ready()) return;
        Ticks++;
        if (GateAudio.Simulate || tick == null) return;
        if (tickVoice == null) tickVoice = NewSource();
        tickVoice.Stop();
        tickVoice.clip = tick;
        tickVoice.volume = TickGain;
        tickVoice.Play();
    }

    static bool Ready()
    {
        if (!(Application.isPlaying || GateAudio.Simulate)) return false;
        if (GateAudio.MutedSource != null && GateAudio.MutedSource()) return false;
        if (!GateAudio.Simulate) Make();
        return true;
    }

    static void Buzz(bool bars)
    {
        Buzzes++;
        if (GateAudio.Simulate) return;
        var clip = bars ? barsBuzz : letterBuzz;
        if (clip == null) return;
        var v = voices[next];
        if (v == null) v = voices[next] = NewSource();
        next = (next + 1) % Voices;
        v.Stop();
        v.clip = clip;
        v.volume = BuzzGain;
        v.Play();
    }

    static AudioSource NewSource()
    {
        return AudioSourceFactory.Add(AudioSourceFactory.Host(ref host, "IntroNeonVoices"));
    }

    // Counters only (tests).
    public static void Reset() { Buzzes = Ticks = Taps = 0; }
}
