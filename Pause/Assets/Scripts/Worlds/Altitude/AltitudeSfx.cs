using UnityEngine;

// The ground cannons' sound (Altitude Change): authored clips at Resources/Audio/Altitude/<cue>_vN, loudness-matched like the
// ultimates (loudest A-weighted 50 ms near -16 dB, peak <= -1 dBFS, mono 44.1 kHz). The booms, crumps and the rumble bed are
// PixelLab takes (Assets/Audio/AltitudeSrc~/process_pixellab_takes.py), the whistles too; the denied hit and the klaxon are
// procedural (build_altitude_sounds.py). See AltitudeSrc~/README.md.
//
// BoomGain .27 (.3 x CannonVolume): a boom every .09-.1 s for seconds on end through MaxBoomVoices voices (oldest stolen) sums to about -1 dBFS
// at worst with the 1.4 s takes; louder would clip the mix.
//
//   Boom     one cannon shot: a random take of four, never the same twice in a row, pitch +-8%
//   Whistle  an incoming shell: its rise is fitted (pitch, then a late start) so the top of the rise lands on arrival
//   Crump    a shell bursts
//   Denied   the blocked climb ("ASCENT DENIED"): the deep impact with its metal groan, and the klaxon over it
//   Whoosh   the dive punching through the cloud (AltitudeClouds): the Dove's gust take (Audio/Ultimate/Dove/gust_v2),
//            pitched down for weight; one voice
//   Pull     the dive's low rumble (the bed's own take, rumble_v1, on its own looping voice): rising in level and pitch
//            from the grab into the whoosh at the punch, then cut away (asked for every frame by AltitudeClouds)
//   Rumble   the barrage bed: one looping clip (rumble_v1) under the booms, its level asked for every frame and smoothed
//
// Distance: Boom(pos, far) with far 0 (near: punchy, bright) .. 1 (far): FarGain of the gain, a low-pass from fully open down
// to FarCutoffHz (one AudioLowPassFilter per boom voice, made with the pool) and FarPitch of the pitch, so it rolls longer.
//
// The game's pause: while Time.timeScale is 0 a one-shot call plays nothing (it still counts), the voices already sounding
// hold (paused) until the world runs again, and the rumble bed ducks to silence.
//
// The Effects bus, like CombatAudio: the sources follow AudioListener.volume (SoundSettings), nothing plays while Effects is
// off, and the level is the cue's fixed gain (the mix), nothing else. There is no AudioMixer in the project.
//
// Voices: one pooled 2D AudioSource set, made once on the first Warm (no allocation per shot). Booms and crumps steal their
// own oldest voice past MaxBoomVoices / MaxCrumpVoices, and a boom / crump inside MinGap of the last one is dropped -- a
// volley of shells in one frame is one sound; a boom inside BoomMinGap (.09 s) of the last is dropped too, so there is at
// most one BOOM per ~.1 s however fast the cannons fire (the rumble bed carries the density). A whistle is skipped when all MaxWhistleVoices are busy (cutting one would
// lose its arrival). With the cue gains below, MaxBoomVoices overlapping booms still sum under full scale.
//
// The counters count every call, played or not (edit-mode tests read them); without Application.isPlaying, or with a
// clip missing, nothing is heard and nothing throws.
public static class AltitudeSfx
{
    public const string Folder = "Audio/Altitude/";
    public const int BoomTakes = 4, WhistleTakes = 2, CrumpTakes = 3;
    public const int MaxBoomVoices = 4, MaxWhistleVoices = 3, MaxCrumpVoices = 4;
    const int DeniedVoices = 2;                                   // the impact and the klaxon
    public const string WhooshClip = "Audio/Ultimate/Dove/gust_v2";
    public const float WhooshGain = .75f, WhooshPitch = .78f;
    public const float PullGain = .55f;                           // the dive's rumble at level 1
    public const float PullPitchLow = .62f, PullPitchHigh = 1.3f; // its pitch from the grab to the punch

    // THE CANNON SHELLS' SOUNDS (user, 2026-12-01: "for all the cannon bullets can you reduce their volumes by about 10%"): the
    // boom, the whistle, the crump and the barrage bed under them, each CannonVolume x its old gain (.3, .5, .6, .35) -- the
    // same mix between them, a tenth quieter as a whole. (A wreck's crash uses the boom and the crump too.)
    public const float CannonVolume = .9f;
    public const float BoomGain = .3f * CannonVolume, WhistleGain = .5f * CannonVolume, CrumpGain = .6f * CannonVolume;
    public const float DeniedGain = .9f, KlaxonGain = .6f;
    public const float BoomPitchJitter = .08f, CrumpPitchJitter = .06f;
    public const float MinGap = .035f;                            // seconds: a crump closer than this to its last is dropped
    public const float BoomMinGap = .09f;                         // seconds: a boom closer than this to its last is dropped
    public const float FarGain = .6f, FarCutoffHz = 2500f, FarPitch = .95f;   // a boom at far = 1
    public const float OpenCutoffHz = 22000f;                     // the low-pass at far = 0 (fully open)
    public const float RumbleGain = .35f * CannonVolume;          // the bed at level 1
    public const float RumbleRise = .35f, RumbleFall = .6f;       // seconds to (about) reach a higher / lower level
    public const float WhistlePitchMin = .85f, WhistlePitchMax = 1.15f;   // the whistle is a tone: fit it gently
    public const float PanWidth = .35f;                           // stereo spread across the screen (0 = mono centre)

    public static int Booms, Whistles, Crumps, DeniedHits, Whooshes;
    public static float RumbleLevel;                              // the last level Rumble was asked for (0..1)
    public static float PullLevel, PullPitch = 1f;                // the last level / pitch Pull was asked for
    static AudioSource pullSrc;

    public static void ResetCounters() { Booms = Whistles = Crumps = DeniedHits = Whooshes = 0; }

    static AudioClip[] boomClips, whistleClips, crumpClips;
    static AudioClip deniedClip, klaxonClip, rumbleClip, whooshClip;
    static bool warmed;
    static int lastBoom = -1, lastWhistle = -1, lastCrump = -1;
    static double lastBoomTime = double.NegativeInfinity, lastCrumpTime = double.NegativeInfinity;

    static GameObject host;
    static AudioSource[] boomSrc, whistleSrc, crumpSrc, deniedSrc, whooshSrc;
    static double[] boomStart, whistleStart, crumpStart, deniedStart, whooshStart;
    static AudioLowPassFilter[] boomLowPass;
    static AudioSource rumbleSrc;
    static float rumbleVolume;
    static bool held;                                             // the one-shot voices are paused for a frozen world

    // ---- the calls

    public static void Boom(Vector2 worldPos) { Boom(worldPos, 0f); }

    // far: 0 near (punchy, bright) .. 1 far (quieter, duller, a longer roll).
    public static void Boom(Vector2 worldPos, float far)
    {
        Booms++;
        if (!Ready()) return;
        double now = Time.unscaledTimeAsDouble;
        if (now - lastBoomTime < BoomMinGap) return;
        int take = Next(boomClips, ref lastBoom);
        if (take < 0) return;
        lastBoomTime = now;
        far = Mathf.Clamp01(far);
        float gain = BoomGain * Mathf.Lerp(1f, FarGain, far);
        float pitch = Jitter(BoomPitchJitter) * Mathf.Lerp(1f, FarPitch, far);
        int voice = Fire(boomSrc, boomStart, boomClips[take], gain, pitch, Pan(worldPos), 0f, true);
        if (voice >= 0 && boomLowPass != null && boomLowPass[voice] != null)
        {
            var lp = boomLowPass[voice];
            lp.enabled = far > .001f;
            // lerped in octaves, so the middle of the range sounds like the middle
            lp.cutoffFrequency = OpenCutoffHz * Mathf.Pow(FarCutoffHz / OpenCutoffHz, far);
        }
    }

    // The barrage bed, asked for every frame while it runs: level 0..1 (0 fades it out). Smoothed by the pool's host.
    public static void Rumble(float level)
    {
        RumbleLevel = Mathf.Clamp01(level);
        if (!Application.isPlaying || RumbleLevel <= 0f) return;
        if (!warmed) Warm();
    }

    public static void Whistle(float flightSeconds)
    {
        Whistles++;
        if (!Ready()) return;
        int take = Next(whistleClips, ref lastWhistle);
        if (take < 0) return;
        var clip = whistleClips[take];
        float flight = Mathf.Max(.05f, flightSeconds);
        // played length = clip.length / pitch: fit it to the flight; when even the slowest pitch is too short start late, and
        // when even the fastest is too long start into the clip (its quiet head), so the end always lands on arrival
        float pitch = Mathf.Clamp(clip.length / flight, WhistlePitchMin, WhistlePitchMax);
        float delay = Mathf.Max(0f, flight - clip.length / pitch);
        float skip = Mathf.Clamp(clip.length - flight * pitch, 0f, clip.length * .9f);
        int voice = Fire(whistleSrc, whistleStart, clip, WhistleGain, pitch, 0f, delay, false);
        if (voice >= 0 && skip > 0f) whistleSrc[voice].time = skip;
    }

    public static void Crump(Vector2 worldPos)
    {
        Crumps++;
        if (!Ready()) return;
        double now = Time.unscaledTimeAsDouble;
        if (now - lastCrumpTime < MinGap) return;
        int take = Next(crumpClips, ref lastCrump);
        if (take < 0) return;
        lastCrumpTime = now;
        Fire(crumpSrc, crumpStart, crumpClips[take], CrumpGain, Jitter(CrumpPitchJitter), Pan(worldPos), 0f, true);
    }

    public static void Denied()
    {
        DeniedHits++;
        if (!Ready()) return;
        if (deniedClip != null) Fire(deniedSrc, deniedStart, deniedClip, DeniedGain, 1f, 0f, 0f, true, 0);
        if (klaxonClip != null) Fire(deniedSrc, deniedStart, klaxonClip, KlaxonGain, 1f, 0f, 0f, true, 1);
    }

    // The dive's rumble, asked for every frame while it runs: level 0..1 (0 stops it), pitch as a playback rate.
    public static void Pull(float level, float pitch)
    {
        PullLevel = Mathf.Clamp01(level);
        PullPitch = pitch;
        if (!Application.isPlaying || PullLevel <= 0f) return;
        if (!warmed) Warm();
    }

    // The cloud punch (AltitudeClouds): `strength` 0..1 (the climb's is lighter).
    public static void Whoosh(float strength)
    {
        Whooshes++;
        if (!Ready()) return;
        if (whooshClip == null) { whooshClip = Resources.Load<AudioClip>(WhooshClip); if (whooshClip != null && whooshClip.loadState == AudioDataLoadState.Unloaded) whooshClip.LoadAudioData(); }
        if (whooshClip != null) Fire(whooshSrc, whooshStart, whooshClip, WhooshGain * Mathf.Clamp01(strength), WhooshPitch * Jitter(.04f), 0f, 0f, true, 0);
    }

    // Loads the clips and their audio data and makes the voice pool; a no-op after the first call (until Release).
    public static void Warm()
    {
        if (warmed || !Application.isPlaying) return;
        warmed = true;
        boomClips = LoadTakes("boom", BoomTakes);
        whistleClips = LoadTakes("whistle", WhistleTakes);
        crumpClips = LoadTakes("crump", CrumpTakes);
        deniedClip = Load("denied_v1");
        klaxonClip = Load("klaxon_v1");
        rumbleClip = Load("rumble_v1");
        whooshClip = Resources.Load<AudioClip>(WhooshClip);
        if (whooshClip != null && whooshClip.loadState == AudioDataLoadState.Unloaded) whooshClip.LoadAudioData();
        EnsurePool();
    }

    // Stops the voices and drops the clips (the pool itself stays: it is a handful of components).
    public static void Release()
    {
        StopAll(boomSrc); StopAll(whistleSrc); StopAll(crumpSrc); StopAll(deniedSrc); StopAll(whooshSrc);
        if (rumbleSrc != null) { rumbleSrc.Stop(); rumbleSrc.clip = null; }
        if (pullSrc != null) { pullSrc.Stop(); pullSrc.clip = null; }
        PullLevel = 0f; PullPitch = 1f;
        Unload(boomClips); Unload(whistleClips); Unload(crumpClips);
        Unload(deniedClip); Unload(klaxonClip); Unload(rumbleClip);   // (the whoosh is the Dove's own gust take: only let go, never unloaded under it)
        boomClips = whistleClips = crumpClips = null;
        deniedClip = klaxonClip = rumbleClip = whooshClip = null;
        RumbleLevel = rumbleVolume = 0f;
        held = false;
        warmed = false;
        lastBoom = lastWhistle = lastCrump = -1;
        lastBoomTime = lastCrumpTime = double.NegativeInfinity;
    }

    // ---- internals

    static bool Ready()
    {
        if (!Application.isPlaying) return false;
        if (SoundSettings.SfxGain <= 0f) return false;
        if (Time.timeScale <= 0f) return false;                  // the world is frozen: nothing new sounds
        if (!warmed) Warm();                                     // a late first call still plays (it just loads now)
        return host != null;
    }

    static AudioClip Load(string name)
    {
        var clip = Resources.Load<AudioClip>(Folder + name);
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        return clip;
    }

    static AudioClip[] LoadTakes(string cue, int takes)
    {
        int found = 0;
        var tmp = new AudioClip[takes];
        for (int i = 1; i <= takes; i++)
        {
            var c = Load(cue + "_v" + i);
            if (c != null) tmp[found++] = c;
        }
        if (found == takes) return tmp;
        var clips = new AudioClip[found];
        System.Array.Copy(tmp, clips, found);
        return clips;
    }

    static void Unload(AudioClip[] clips)
    {
        if (clips == null) return;
        for (int i = 0; i < clips.Length; i++) Unload(clips[i]);
    }

    static void Unload(AudioClip clip)
    {
        if (clip != null) Resources.UnloadAsset(clip);
    }

    static void EnsurePool()
    {
        if (host != null) return;
        AudioSourceFactory.Host(ref host, "~AltitudeSfx");
        boomStart = new double[MaxBoomVoices];
        whistleSrc = MakeSources(MaxWhistleVoices, 96); whistleStart = new double[MaxWhistleVoices];
        crumpSrc = MakeSources(MaxCrumpVoices, 80); crumpStart = new double[MaxCrumpVoices];
        deniedSrc = MakeSources(DeniedVoices, 16); deniedStart = new double[DeniedVoices];
        whooshSrc = MakeSources(1, 40); whooshStart = new double[1];
        // a filter acts on every source of its GameObject, so each boom voice lives on its own child with its own low-pass
        boomSrc = new AudioSource[MaxBoomVoices];
        boomLowPass = new AudioLowPassFilter[MaxBoomVoices];
        for (int i = 0; i < MaxBoomVoices; i++)
        {
            var child = new GameObject("boom" + i);
            child.transform.SetParent(host.transform, false);
            var src = AudioSourceFactory.Add(child);
            src.priority = 64;
            boomSrc[i] = src;
            boomLowPass[i] = child.AddComponent<AudioLowPassFilter>();
            boomLowPass[i].cutoffFrequency = OpenCutoffHz;
            boomLowPass[i].lowpassResonanceQ = 1f;
            boomLowPass[i].enabled = false;
        }
        pullSrc = AudioSourceFactory.Add(host, true);
        pullSrc.priority = 48;
        pullSrc.volume = 0f;
        rumbleSrc = AudioSourceFactory.Add(host, true);
        rumbleSrc.priority = 112;
        rumbleSrc.volume = 0f;
        host.AddComponent<Host>();
    }

    // Every frame: the rumble bed follows its level (smoothed; ducked to silence while frozen or muted), and the one-shot
    // voices hold while the world is frozen.
    static void Tick(float unscaledDt)
    {
        bool frozen = Time.timeScale <= 0f;
        if (frozen != held)
        {
            held = frozen;
            Hold(boomSrc, frozen); Hold(whistleSrc, frozen); Hold(crumpSrc, frozen); Hold(deniedSrc, frozen); Hold(whooshSrc, frozen);
        }
        if (pullSrc != null)
        {
            float v = frozen || SoundSettings.SfxGain <= 0f || rumbleClip == null ? 0f : PullLevel * PullGain;
            if (v <= .0001f) { if (pullSrc.isPlaying) pullSrc.Pause(); }
            else
            {
                if (pullSrc.clip != rumbleClip) { pullSrc.clip = rumbleClip; pullSrc.time = 0f; }
                pullSrc.volume = v;
                pullSrc.pitch = PullPitch;
                if (!pullSrc.isPlaying) { if (pullSrc.time > 0f) pullSrc.UnPause(); else pullSrc.Play(); }
            }
        }
        if (rumbleSrc == null) return;
        float target = frozen || SoundSettings.SfxGain <= 0f || rumbleClip == null ? 0f : RumbleLevel * RumbleGain;
        float tau = target > rumbleVolume ? RumbleRise : RumbleFall;
        rumbleVolume = Mathf.MoveTowards(rumbleVolume, target, unscaledDt * Mathf.Max(RumbleGain, .01f) / tau);
        if (rumbleVolume <= .0001f)
        {
            rumbleVolume = 0f;
            if (rumbleSrc.isPlaying) rumbleSrc.Pause();          // keeps its place: the bed resumes where it was
            return;
        }
        if (rumbleSrc.clip != rumbleClip) { rumbleSrc.clip = rumbleClip; rumbleSrc.time = 0f; }
        rumbleSrc.volume = rumbleVolume;
        if (!rumbleSrc.isPlaying) { if (rumbleSrc.time > 0f) rumbleSrc.UnPause(); else rumbleSrc.Play(); }
    }

    static void Hold(AudioSource[] list, bool hold)
    {
        if (list == null) return;
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] == null) continue;
            if (hold) list[i].Pause(); else list[i].UnPause();
        }
    }

    sealed class Host : MonoBehaviour
    {
        void Update() { Tick(Time.unscaledDeltaTime); }
    }

    static AudioSource[] MakeSources(int count, int priority)
    {
        var list = new AudioSource[count];
        for (int i = 0; i < count; i++)
        {
            var s = AudioSourceFactory.Add(host);
            s.priority = priority;
            list[i] = s;
        }
        return list;
    }

    static void StopAll(AudioSource[] list)
    {
        if (list == null) return;
        for (int i = 0; i < list.Length; i++)
            if (list[i] != null) { list[i].Stop(); list[i].clip = null; }
    }

    // Plays `clip` on a voice of `pool`: a free one, else (steal) the oldest, else (no steal) nothing. `slot` >= 0 forces it.
    static int Fire(AudioSource[] pool, double[] starts, AudioClip clip, float gain, float pitch, float pan, float delay, bool steal, int slot = -1)
    {
        if (pool == null || clip == null) return -1;
        int pick = slot;
        if (pick < 0)
        {
            int oldest = -1;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == null) continue;
                if (!pool[i].isPlaying) { pick = i; break; }
                if (oldest < 0 || starts[i] < starts[oldest]) oldest = i;
            }
            if (pick < 0) { if (!steal || oldest < 0) return -1; pick = oldest; }
        }
        var src = pool[pick];
        if (src == null) return -1;
        src.Stop();
        src.clip = clip;
        src.volume = Mathf.Clamp01(gain);
        src.pitch = pitch;
        src.panStereo = pan;
        if (delay > 0f) src.PlayDelayed(delay); else src.Play();
        starts[pick] = Time.unscaledTimeAsDouble;
        return pick;
    }

    // A take of `clips`, never `last` again when there is another; -1 when there are none.
    static int Next(AudioClip[] clips, ref int last)
    {
        int n = clips != null ? clips.Length : 0;
        if (n == 0) return -1;
        int k;
        if (n == 1) k = 0;
        else if (last < 0 || last >= n) k = Mathf.Min(n - 1, (int)(Next01() * n));
        else
        {
            k = Mathf.Min(n - 2, (int)(Next01() * (n - 1)));
            if (k >= last) k++;
        }
        last = k;
        return k;
    }

    static float Jitter(float amount) { return 1f + (Next01() * 2f - 1f) * amount; }

    // A light stereo place for a shot: left / right of the camera's view, never hard-panned.
    static float Pan(Vector2 worldPos)
    {
        var cam = Camera.main;
        if (cam == null || !cam.orthographic) return 0f;
        float half = cam.orthographicSize * cam.aspect;
        if (half <= 0f) return 0f;
        return Mathf.Clamp((worldPos.x - cam.transform.position.x) / half, -1f, 1f) * PanWidth;
    }

    static uint rng = 0x2f6b3a91u;
    static float Next01()
    {
        rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
        return (rng & 0xffffff) / 16777216f;
    }
}
