using UnityEngine;

// The cold open's and the first-time hints' own sounds (docs/tutorial.md), synthesised once at runtime like the
// intro's neon sounds (IntroAudio: no audio files). The signs reuse IntroAudio's buzz and tick.
//
//   TapeStop   time dragging to a stop: a tone and its hum sliding down an octave and a half, slowing (0.7 s)
//   Snap       the unpause: a hard click and a bright rising chirp (0.16 s)
//   Shatter    the curtain breaking: a burst of glassy pings over falling noise (0.55 s)
//   Catch      a hint's self-pause: a soft, short breath of the tape stop (0.3 s)
//
// Same switches as IntroAudio / GateAudio: GateAudio.Simulate (tests count, nothing plays), GateAudio.MutedSource
// (EFFECTS off: nothing starts); AudioListener.volume (the EFFECTS slider) scales whatever plays.
public static class ColdOpenAudio
{
    public const int Rate = IntroAudio.Rate;
    public const float TapeStopSeconds = .7f, SnapSeconds = .16f, ShatterSeconds = .55f, CatchSeconds = .3f;
    public const float TapeStopGain = .3f, SnapGain = .42f, ShatterGain = .36f, CatchGain = .2f;

    public enum Sound { TapeStop, Snap, Shatter, Catch }

    static readonly AudioClip[] clips = new AudioClip[4];
    static readonly int[] plays = new int[4];
    static AudioSource[] voices;
    static GameObject host;

    public static int Plays(Sound s) { return plays[(int)s]; }
    public static void Reset() { for (int i = 0; i < plays.Length; i++) plays[i] = 0; }

    public static AudioClip Clip(Sound s) { Make(); return clips[(int)s]; }

    public static void Make()
    {
        for (int i = 0; i < clips.Length; i++) if (clips[i] == null) MakeClip(i);
    }

    static void MakeClip(int i)
    {
        switch (i)
        {
            case 0: clips[0] = NewClip("coldopen_tape_stop", TapeStopSamples(TapeStopSeconds, 1f)); break;
            case 1: clips[1] = NewClip("coldopen_snap", SnapSamples()); break;
            case 2: clips[2] = NewClip("coldopen_shatter", ShatterSamples()); break;
            default: clips[3] = NewClip("hint_time_catch", TapeStopSamples(CatchSeconds, .6f)); break;
        }
    }

    // Every clip synthesised and every voice made before it is needed (the cold open's HOLD beat: the snap and the
    // shatter land on the pass frame, where nothing should be built). One piece per call; true once all are ready.
    public static bool Prewarm()
    {
        for (int i = 0; i < clips.Length; i++) if (clips[i] == null) { MakeClip(i); return false; }
        if (!Application.isPlaying) return true;
        EnsureHost();
        for (int i = 0; i < voices.Length; i++)
            if (voices[i] == null) { voices[i] = AudioSourceFactory.Add(host, ignoreListenerPause: true); voices[i].clip = clips[i]; return false; }
        return true;
    }

    static void EnsureHost()
    {
        if (host != null) return;
        host = new GameObject("ColdOpenVoices");
        Object.DontDestroyOnLoad(host);
        voices = new AudioSource[clips.Length];
    }

    static AudioClip NewClip(string name, float[] data)
    {
        var c = AudioClip.Create(name, data.Length, 1, Rate, false);
        c.SetData(data, 0);
        c.hideFlags = HideFlags.DontSave;
        return c;
    }

    // A motor running down: the pitch falls from 330 Hz by an octave and a half, faster at first, with the neon
    // hum's harmonics under it and a little flutter. `depth` scales the fall (the hint's catch is gentler).
    public static float[] TapeStopSamples(float seconds, float depth)
    {
        int n = Mathf.RoundToInt(seconds * Rate);
        var d = new float[n];
        double phase = 0.0;
        for (int i = 0; i < n; i++)
        {
            float s = i / (float)n;
            float fall = 1f - (1f - s) * (1f - s);                          // ease-out: most of the drop early
            float hz = 330f * Mathf.Pow(2f, -1.5f * depth * fall) * (1f + .01f * Mathf.Sin(s * 40f));
            phase += hz / Rate;
            float ph = (float)(phase - System.Math.Floor(phase));
            float tone = .6f * Mathf.Sin(ph * 2f * Mathf.PI) + .25f * Mathf.Sin(ph * 4f * Mathf.PI) + .1f * (2f * ph - 1f);
            float env = Mathf.Clamp01(i / (Rate * .01f)) * Mathf.Pow(1f - s, .6f);
            d[i] = Mathf.Clamp(tone * env, -1f, 1f);
        }
        return d;
    }

    public static float[] SnapSamples()
    {
        int n = Mathf.RoundToInt(SnapSeconds * Rate);
        var d = new float[n];
        uint rng = 0x51a9c3u;
        double phase = 0.0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, s = i / (float)n;
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            float noise = (rng & 0xffff) / 32768f - 1f;
            float click = noise * Mathf.Exp(-t * 260f);
            float hz = Mathf.Lerp(700f, 2600f, s * s);                      // the world springing back up to speed
            phase += hz / Rate;
            float chirp = Mathf.Sin((float)phase * 2f * Mathf.PI) * Mathf.Exp(-t * 22f);
            float attack = Mathf.Clamp01(i / (Rate * .0006f));
            float tail = Mathf.Clamp01((n - 1 - i) / (Rate * .004f));
            d[i] = Mathf.Clamp((click * .8f + chirp * .6f) * attack * tail, -1f, 1f);
        }
        return d;
    }

    public static float[] ShatterSamples()
    {
        int n = Mathf.RoundToInt(ShatterSeconds * Rate);
        var d = new float[n];
        uint rng = 0x0bada55u;
        // a handful of glass pings, each struck a few milliseconds after the last
        float[] hz = { 3100f, 4250f, 2380f, 5200f, 3650f, 2900f, 4700f };
        float[] at = { 0f, .012f, .03f, .05f, .085f, .13f, .19f };
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            float noise = (rng & 0xffff) / 32768f - 1f;
            lp += (noise - lp) * .35f;
            float hiss = (noise - lp) * Mathf.Exp(-t * 9f) * .5f;          // bright noise, falling away
            float pings = 0f;
            for (int k = 0; k < hz.Length; k++)
            {
                float u = t - at[k];
                if (u < 0f) continue;
                pings += Mathf.Sin(u * hz[k] * 2f * Mathf.PI) * Mathf.Exp(-u * 26f) * (1f - k * .08f);
            }
            float attack = Mathf.Clamp01(i / (Rate * .0008f));
            float tail = Mathf.Clamp01((n - 1 - i) / (Rate * .01f));
            d[i] = Mathf.Clamp((hiss + pings * .22f) * attack * tail, -1f, 1f);
        }
        return d;
    }

    public static void Play(Sound s)
    {
        if (!(Application.isPlaying || GateAudio.Simulate)) return;
        if (GateAudio.MutedSource != null && GateAudio.MutedSource()) return;
        plays[(int)s]++;
        if (GateAudio.Simulate) return;
        Make();
        var clip = clips[(int)s];
        if (clip == null) return;
        EnsureHost();
        var v = voices[(int)s];
        if (v == null) v = voices[(int)s] = AudioSourceFactory.Add(host, ignoreListenerPause: true);
        v.Stop();
        v.clip = clip;
        v.volume = Gain(s);
        v.Play();
    }

    public static float Gain(Sound s)
    {
        switch (s)
        {
            case Sound.TapeStop: return TapeStopGain;
            case Sound.Snap: return SnapGain;
            case Sound.Shatter: return ShatterGain;
            default: return CatchGain;
        }
    }
}
