using System.Collections.Generic;
using UnityEngine;

// The shared player for authored combat cues: the player ships' ultimates (UltimateAudio) and the bosses' attacks
// (BossAttackAudio). A cue is up to Takes WAV variants at Resources/<path>_v1 .. _v3; every play picks one at random and
// never the same one twice in a row (NextTake), with a little pitch jitter on top. A cue whose clips are missing plays
// nothing and says so (Result.Missing), so its caller can fall back to the old procedural sound.
//
// Level: the clips are loudness-matched when they are made (the loudest A-weighted 50 ms window, like the death cues);
// a take that came out quieter than its siblings carries a trim (Define's trimDb) so all three read the same, and the
// cue's gain is lowered just enough that no trimmed take needs more than full volume.
//
// The Effects bus: every source here follows AudioListener.volume (SoundSettings), and nothing plays while Effects is off.
//
// Voices: one shared pool of MaxVoices one-shot sources; a cue never holds more than its own `voices` of them (the oldest
// of its own is cut first), and a cue re-triggered inside its `interval` is dropped -- a volley, a chain or a barrage is
// one sound, not one per bullet. Loops get their own MaxLoops sources: a loop runs while its owner says it is alive, holds
// still while the world is frozen (Time.timeScale 0), and fades out over LoopFade when its owner ends (then its tail plays).
public static class CombatAudio
{
    public enum Result { Played, Throttled, Missing, Muted }

    public const int Takes = 3;
    public const int MaxVoices = 10, MaxLoops = 4;
    public const float LoopFade = .06f;
    public static float PitchJitter = .04f;

    // tests / tools: with Simulate on, nothing is loaded or played, every defined cue counts as having all its takes
    public static bool Simulate;
    public static System.Predicate<string> SimulateMissing;   // (tests) with Simulate: these cue paths have no clips
    public static System.Func<double> Clock;
    public static int Played { get; private set; }
    public static int Dropped { get; private set; }
    public static string LastCue { get; private set; }
    public static int LastTake { get; private set; }
    public static float LastVolume { get; private set; }
    static readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    public static int CountOf(string path) { int n; return counts.TryGetValue(path, out n) ? n : 0; }

    public sealed class Cue
    {
        public readonly string path;
        public readonly float gain, interval;
        public readonly int voices;
        public readonly float[] trim = { 1f, 1f, 1f };
        public AudioClip[] clips;
        public int count = -1, last = -1;
        public double lastTime = double.NegativeInfinity;
        public float headroom = 1f;

        public Cue(string path, float gain, float interval, int voices, float[] trimDb)
        {
            this.path = path; this.gain = gain; this.interval = interval; this.voices = Mathf.Max(1, voices);
            float most = 1f;
            for (int i = 0; trimDb != null && i < trimDb.Length && i < Takes; i++)
            {
                trim[i] = Mathf.Pow(10f, trimDb[i] / 20f);
                most = Mathf.Max(most, trim[i]);
            }
            headroom = Mathf.Min(1f, 1f / Mathf.Max(.0001f, gain * most));
        }
    }

    static readonly Dictionary<string, Cue> cues = new Dictionary<string, Cue>();

    // Defines (or returns) the cue at Resources/<path>_vN. trimDb: per-take gain in dB (0 = as made).
    public static Cue Define(string path, float gain, float interval = .07f, int voices = 2, params float[] trimDb)
    {
        Cue c;
        if (cues.TryGetValue(path, out c)) return c;
        c = new Cue(path, gain, interval, voices, trimDb);
        cues[path] = c;
        return c;
    }

    // Lets go of the clips of every cue whose path does not start with `prefix` (the flown ship's folder): the cue's
    // definition stays, its takes are found again when it is next wanted. A cue still sounding (a voice, a loop, a
    // loop's tail to come) keeps its clips. Idle sources drop their last clip too, so nothing pins it.
    public static int KeepOnly(string prefix)
    {
        int released = 0;
        foreach (var c in cues.Values)
        {
            if (c.clips == null || (prefix != null && c.path.StartsWith(prefix, System.StringComparison.Ordinal)) || Sounding(c)) continue;
            c.clips = null;
            c.count = -1;
            released++;
        }
        if (voices != null) for (int i = 0; i < voices.Length; i++) if (voices[i] != null && !voices[i].isPlaying) { voices[i].clip = null; voiceCue[i] = null; }
        if (loopSources != null) for (int i = 0; i < loopSources.Length; i++) if (loopSources[i] != null && !loops[i].on) loopSources[i].clip = null;
        return released;
    }

    static bool Sounding(Cue c)
    {
        for (int i = 0; i < loops.Length; i++) if (loops[i].on && loops[i].cue == c) return true;
        if (voices != null) for (int i = 0; i < voices.Length; i++) if (voices[i] != null && voices[i].isPlaying && voiceCue[i] == c) return true;
        return false;
    }

    // Cues holding their clips now (tests).
    public static int ResidentCues { get { int n = 0; foreach (var c in cues.Values) if (c.clips != null) n++; return n; } }

    // Builds the voice pool now (FirstUseWarm), not on the first cue's warm step or first play.
    public static void WarmVoices() { if (Application.isPlaying) EnsureHost(); }

    public static void Reset()
    {
        Played = Dropped = 0;
        LastCue = null; LastTake = -1; LastVolume = 0f;
        counts.Clear();
        foreach (var c in cues.Values) { c.last = -1; c.lastTime = double.NegativeInfinity; }
        for (int i = 0; i < loops.Length; i++) loops[i] = default(Loop);
        if (loopSources != null) for (int i = 0; i < loopSources.Length; i++) if (loopSources[i] != null) loopSources[i].Stop();
        if (voices != null) for (int i = 0; i < voices.Length; i++) if (voices[i] != null) voices[i].Stop();
    }

    // The take to play next of `count`, never `last` again when there is another: u is uniform in [0, 1).
    public static int NextTake(int count, int last, float u)
    {
        if (count <= 1) return 0;
        u = Mathf.Clamp(u, 0f, .99999f);
        if (last < 0 || last >= count) return Mathf.Min(count - 1, (int)(u * count));
        int k = Mathf.Min(count - 2, (int)(u * (count - 1)));
        return k >= last ? k + 1 : k;
    }

    // How many takes the cue has (loads them the first time; Simulate: all of them).
    public static int TakesOf(Cue c)
    {
        if (c == null) return 0;
        if (Simulate) return SimulateMissing != null && SimulateMissing(c.path) ? 0 : Takes;
        if (c.count >= 0) return c.count;
        if (!Application.isPlaying) return Takes;
        var found = new List<AudioClip>(Takes);
        for (int i = 1; i <= Takes; i++)
        {
            var clip = Resources.Load<AudioClip>(c.path + "_v" + i);
            if (clip != null) found.Add(clip);
        }
        c.clips = found.ToArray();
        c.count = c.clips.Length;
        return c.count;
    }

    // Loads the takes and their audio data now, so the first play does not decode (FirstUseWarm).
    public static void Warm(Cue c)
    {
        if (!Application.isPlaying || TakesOf(c) == 0 || c.clips == null) return;
        foreach (var clip in c.clips) if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        Voice(null);
    }

    static bool Live => Application.isPlaying || Simulate;

    public static Result Play(Cue c, float scale = 1f)
    {
        if (c == null || !Live) return Result.Missing;
        if (SoundSettings.SfxGain <= 0f) return Result.Muted;
        int n = TakesOf(c);
        if (n == 0) return Result.Missing;
        double now = Now();
        if (now - c.lastTime < c.interval) { Dropped++; return Result.Throttled; }
        c.lastTime = now;
        int take = NextTake(n, c.last, Next01());
        c.last = take;
        float volume = Mathf.Clamp01(c.gain * c.headroom * c.trim[Mathf.Min(take, Takes - 1)] * scale);
        Played++;
        LastCue = c.path; LastTake = take; LastVolume = volume;
        int was; counts.TryGetValue(c.path, out was); counts[c.path] = was + 1;
        if (Simulate || !Application.isPlaying) return Result.Played;

        var clip = c.clips[take];
        var src = Voice(c);
        src.Stop();
        src.clip = clip;
        src.volume = volume;
        src.pitch = 1f + (Next01() * 2f - 1f) * PitchJitter;
        src.Play();
        voiceCue[voiceIndex] = c;
        voiceStart[voiceIndex] = now;
        return Result.Played;
    }

    // ---- one-shot voices
    static AudioSource[] voices;
    static readonly Cue[] voiceCue = new Cue[MaxVoices];
    static readonly double[] voiceStart = new double[MaxVoices];
    static int voiceIndex;
    static Host host;

    static void EnsureHost()
    {
        if (host != null) return;
        var go = new GameObject("~CombatAudio");
        Object.DontDestroyOnLoad(go);
        host = go.AddComponent<Host>();
        voices = new AudioSource[MaxVoices];
        for (int i = 0; i < MaxVoices; i++) voices[i] = NewSource(go, false);
        loopSources = new AudioSource[MaxLoops];
        for (int i = 0; i < MaxLoops; i++) loopSources[i] = NewSource(go, true);
    }

    static AudioSource NewSource(GameObject go, bool loop)
    {
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false; s.spatialBlend = 0f; s.loop = loop;
        return s;
    }

    // A source for `c`: its own oldest when it already holds its share, else a free one, else the oldest of all.
    static AudioSource Voice(Cue c)
    {
        EnsureHost();
        int own = 0, ownOldest = -1, free = -1, oldest = 0;
        for (int i = 0; i < MaxVoices; i++)
        {
            bool busy = voices[i].isPlaying;
            if (!busy) { if (free < 0) free = i; continue; }
            if (voiceStart[i] < voiceStart[oldest]) oldest = i;
            if (c != null && voiceCue[i] == c) { own++; if (ownOldest < 0 || voiceStart[i] < voiceStart[ownOldest]) ownOldest = i; }
        }
        voiceIndex = c != null && own >= c.voices ? ownOldest : free >= 0 ? free : oldest;
        return voices[voiceIndex];
    }

    // ---- loops
    struct Loop
    {
        public bool on, fading;
        public Cue cue;
        public System.Func<bool> alive;
        public System.Action ended;
        public float fade, volume;
    }
    static readonly Loop[] loops = new Loop[MaxLoops];
    static AudioSource[] loopSources;

    public static int ActiveLoops
    {
        get { int n = 0; for (int i = 0; i < loops.Length; i++) if (loops[i].on) n++; return n; }
    }

    // Starts the cue as a loop (a random take) for as long as `alive` says; `ended` runs when it fades out (its tail).
    // Returns false when it could not start (Effects off, no clips, no free loop source).
    public static bool StartLoop(Cue c, System.Func<bool> alive, System.Action ended = null, float scale = 1f)
    {
        if (c == null || alive == null || !Live || SoundSettings.SfxGain <= 0f) return false;
        int n = TakesOf(c);
        if (n == 0) return false;
        int slot = -1;
        for (int i = 0; i < loops.Length && slot < 0; i++) if (!loops[i].on) slot = i;
        if (slot < 0) return false;
        int take = NextTake(n, c.last, Next01());
        c.last = take;
        float volume = Mathf.Clamp01(c.gain * c.headroom * c.trim[Mathf.Min(take, Takes - 1)] * scale);
        loops[slot] = new Loop { on = true, cue = c, alive = alive, ended = ended, volume = volume };
        Played++;
        LastCue = c.path; LastTake = take; LastVolume = volume;
        int was; counts.TryGetValue(c.path, out was); counts[c.path] = was + 1;
        if (Simulate || !Application.isPlaying) return true;
        EnsureHost();
        var src = loopSources[slot];
        src.clip = c.clips[take];
        src.volume = volume;
        src.pitch = 1f + (Next01() * 2f - 1f) * PitchJitter * .5f;
        src.Play();
        return true;
    }

    // Every frame (the host; tests call it): ends the loops whose owner is gone, holds them while the world is frozen.
    public static void TickLoops(float unscaledDt)
    {
        bool frozen = Application.isPlaying && Time.timeScale <= 0f;
        for (int i = 0; i < loops.Length; i++)
        {
            if (!loops[i].on) continue;
            var src = loopSources != null ? loopSources[i] : null;
            if (!loops[i].fading)
            {
                bool alive;
                try { alive = loops[i].alive(); } catch { alive = false; }
                if (!alive) { loops[i].fading = true; loops[i].fade = 0f; }
            }
            if (src != null && Application.isPlaying)
            {
                if (frozen && src.isPlaying && !loops[i].fading) src.Pause();
                else if (!frozen && !src.isPlaying && !loops[i].fading) src.UnPause();
            }
            if (!loops[i].fading) continue;
            loops[i].fade += unscaledDt;
            float k = Mathf.Clamp01(1f - loops[i].fade / LoopFade);
            if (src != null) src.volume = loops[i].volume * k;
            if (k > 0f) continue;
            if (src != null) src.Stop();
            var ended = loops[i].ended;
            loops[i] = default(Loop);
            if (ended != null) ended();
        }
    }

    sealed class Host : MonoBehaviour
    {
        void Update() { TickLoops(Time.unscaledDeltaTime); }
    }

    static double Now()
    {
        if (Clock != null) return Clock();
        return Application.isPlaying ? Time.unscaledTimeAsDouble : Time.realtimeSinceStartupAsDouble;
    }

    static uint rng = 0x6c8e9cf5u;
    public static void Seed(uint s) { rng = s == 0 ? 1u : s; }
    static float Next01()
    {
        rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
        return (rng & 0xffffff) / 16777216f;
    }
}
