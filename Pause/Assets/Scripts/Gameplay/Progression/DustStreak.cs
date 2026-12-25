using UnityEngine;

// THE CATCH STREAK (RunLevel.Active): vacuuming up a stream of dust ticks, and the tick's pitch climbs while the pieces
// keep coming. Each caught piece within Window of the last one is one more step of the streak (a semitone a step, up to
// MaxSteps); a gap longer than Window starts over. A 3 and a 5 tick a little louder. The tick is a short synthesised
// blip (no asset), played on its own source so it never cuts the pickups' other sounds. Unscaled time.
public static class DustStreak
{
    public const float Window = .7f;          // s between catches that keeps a streak alive
    public const int MaxSteps = 14;           // semitones the pitch climbs at most
    // (2.0.0, "still a bit loud": both 35 % quieter, x0.65 of .28 / .4. This is the only gain a star's catch has.)
    public const float BaseGain = .182f, BigGain = .26f;
    const int Rate = 44100;
    const float Seconds = .05f, Hertz = 1320f;

    public static int Streak { get; private set; }     // pieces in the running streak
    public static int Ticks { get; private set; }      // played this session (tests)
    public static float LastPitch { get; private set; } = 1f;
    static float lastAt = -100f;
    static AudioSource voice;
    static AudioClip clip;
    // Tests: the clock (null: Time.unscaledTime).
    public static System.Func<float> Clock;

    // The pitch of streak step `step` (0 = the first piece): a semitone a step.
    public static float PitchFor(int step) { return Mathf.Pow(2f, Mathf.Clamp(step, 0, MaxSteps) / 12f); }

    public static void Reset() { Streak = 0; lastAt = -100f; LastPitch = 1f; }

    // `silent`: a piece that had joined the one just caught (DustField) counts in the streak without its own tick.
    public static void OnCatch(DustSize size, bool silent = false)
    {
        float now = Clock != null ? Clock() : Time.unscaledTime;
        Streak = now - lastAt <= Window ? Streak + 1 : 1;
        lastAt = now;
        LastPitch = PitchFor(Streak - 1);
        if (silent) return;
        Ticks++;
        if (!Application.isPlaying) return;
        if (voice == null)
        {
            var go = new GameObject("~DustStreak");
            Object.DontDestroyOnLoad(go);
            voice = go.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
        }
        if (clip == null) clip = Build();
        voice.pitch = LastPitch;
        voice.PlayOneShot(clip, size == DustSize.Small ? BaseGain : BigGain);
    }

    static AudioClip Build()
    {
        int n = Mathf.RoundToInt(Rate * Seconds);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, env = Mathf.Exp(-t * 70f) * Mathf.Clamp01(i / (Rate * .002f));
            data[i] = (Mathf.Sin(t * Hertz * 2f * Mathf.PI) * .8f + Mathf.Sin(t * Hertz * 4f * Mathf.PI) * .2f) * env;
        }
        var c = AudioClip.Create("dustTick", n, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }
}
