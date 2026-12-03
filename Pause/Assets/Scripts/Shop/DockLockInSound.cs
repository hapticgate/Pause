using System;
using UnityEngine;

// The LOCK IN confirm (SpaceDock.LockIn): a low clamp thunk, then a short rising two-note chirp, made in code like the
// BACK click (no asset). One medium haptic pulse goes with it. Plays only in play mode; Plays counts every request
// (edit-mode tests).
public static class DockLockInSound
{
    public static int Plays { get; private set; }

    static AudioClip clip;
    static GameObject host;
    static AudioSource source;

    public static void Play()
    {
        Plays++;
        Haptics.Play(Haptics.Pulse.Medium);
        if (!Application.isPlaying) return;
        try
        {
            if (source == null) source = AudioSourceFactory.Add(AudioSourceFactory.Host(ref host, "~DockLockIn"));
            source.PlayOneShot(Clip(), .7f);
        }
        catch (Exception e) { Debug.Log("[DockLockInSound] failed: " + e.Message); }
    }

    public static AudioClip Clip()
    {
        if (clip != null) return clip;
        const int rate = 22050;
        int n = (int)(rate * .26f);
        var data = new float[n];
        var rng = new System.Random(23);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            // the clamp: a 95 Hz thump with a filtered-noise click on top
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * .25f;
            float thunk = (Mathf.Sin(2f * Mathf.PI * 95f * t) * .8f + lp * .5f) * Mathf.Exp(-t * 38f);
            // the confirm: two square-ish notes (E6 then A6), each a short blip
            float chirp = 0f;
            float a = t - .07f, b = t - .13f;
            if (a >= 0f && a < .06f) chirp += Square(1318.5f * a) * Mathf.Exp(-a * 40f) * .22f;
            if (b >= 0f) chirp += Square(1760f * b) * Mathf.Exp(-b * 28f) * .22f;
            data[i] = Mathf.Clamp(thunk + chirp, -1f, 1f);
        }
        clip = AudioClip.Create("DockLockIn", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // a soft square: the sine pushed toward its rails
    static float Square(float cycles) { return Mathf.Clamp(Mathf.Sin(2f * Mathf.PI * cycles) * 3f, -1f, 1f); }
}
