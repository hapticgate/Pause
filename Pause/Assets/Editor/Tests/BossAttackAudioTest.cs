using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The bosses' own attack sounds (BossAttackAudio through CombatAudio):
//
//   CLIPS     every cue has its three takes in Resources/Audio/BossAttack/<World|Shared>, 44.1 kHz mono; loops Vorbis, one-shots
//             PCM, decompressed on load
//   VOLLEY    a fast rhythm pattern plays ONE tick a volley (never one per bullet), a signature pattern one cue a volley, on every
//             boss; the pattern shots themselves fire with no pew (BossActor's IPatternHost.Fire)
//   FREEZE    frozen for 2.5 s of the song, a pattern plays nothing meanwhile and replays nothing after
//   WALL      the pause check: the shared klaxon, the wall forming once and slamming once, a hole / crumble when it breaks
//   HOOKS     beams (charge, burn loop), hazards (vine lash, trunk, eruption: a boss's only), bomb burst and mine pop are wired
//   TAKES     a random take a play, never the same twice in a row
//   EFFECTS   nothing plays while Effects is off
public static class BossAttackAudioTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BSFX] PASS  " : "[BSFX] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static double clock;
    const float Dt = 1f / 60f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool sim = CombatAudio.Simulate;
        var oldClock = CombatAudio.Clock;
        try
        {
            CombatAudio.Simulate = true;
            CombatAudio.Clock = () => clock;
            clock = 100.0;
            SoundSettings.SetSfxOn(true);
            SoundSettings.SetSfxVolume(1f);

            ClipsAreInstalled();
            TakesNeverRepeat();
            FastPatternsTickOncePerVolley();
            SignaturesPlayOncePerVolley();
            AFreezeReplaysNothing();
            TheWallSoundsItsMoments();
            HooksAreWired();
            EffectsOff();
        }
        finally
        {
            CombatAudio.Simulate = sim;
            CombatAudio.Clock = oldClock;
            CombatAudio.Reset();
            BossAttackAudio.Reset();
        }
        Debug.Log("[BSFX] failures: " + fails);
        return fails;
    }

    // ---- a host that plays the pattern on the sim and its cues through BossAttackAudio, counting them ----------------

    sealed class CueHost : IMusicPatternHost
    {
        public readonly PatternSim sim;
        public readonly int world;
        public readonly int[] cues = new int[8];
        public bool frozen;
        public int frozenCues;
        public int frame, lastCueFrame = -1, sameFrame;   // two cues in one frame: a doubled-up (replayed) volley
        public int replayed;                               // volleys after the freeze scheduled from inside it
        public CueHost(PatternSim s, int w) { sim = s; world = w; }
        IMusicPatternHost S => sim;
        public Vector2 Emitter(int part) => S.Emitter(part);
        public Vector2 Player => S.Player;
        public float RailEdge => S.RailEdge;
        public float ShipHalfWidth => S.ShipHalfWidth;
        public float SpawnTop => S.SpawnTop;
        public float ZoneBottom => S.ZoneBottom;
        public float ZoneTop => S.ZoneTop;
        public void Fire(Vector2 at, Vector2 velocity, ref PShot shot) => S.Fire(at, velocity, ref shot);
        public void Emitted() => S.Emitted();
        public void EmittedFrom(int part, float holdSeconds) => S.EmittedFrom(part, holdSeconds);
        public void Mark(Vector2 a, Vector2 b, float halfWidth, float seconds) => S.Mark(a, b, halfWidth, seconds);
        public float ShotSpeedScale => S.ShotSpeedScale;
        public float LaneDensity => S.LaneDensity;
        public bool PlayerCanPause => S.PlayerCanPause;
        public bool ShotGroupAlive(int group) => S.ShotGroupAlive(group);
        public void BreakShotGroup(int group) => S.BreakShotGroup(group);
        public int ActiveMusicShots => S.ActiveMusicShots;
        public int MusicShotCapacity => S.MusicShotCapacity;
        public void Cue(BossCue cue)
        {
            cues[(int)cue]++;
            if (frozen) frozenCues++;
            if (cue == BossCue.Rhythm) { if (frame == lastCueFrame) sameFrame++; lastCueFrame = frame; }
            BossAttackAudio.Play(world, cue);
        }
    }

    sealed class Song : IMusicBeatSource
    {
        public double now, spb = .4;
        public bool Active => true;
        public double BeatNow => now;
        public double SecondsPerBeat => spb;
        public int BeatsPerBar => 4;
        public int DownbeatBeat => 0;
        public MusicMoment MusicNow => At(now);
        public MusicMoment MusicAhead(double beats) => At(now + beats);
        MusicMoment At(double beat) => new MusicMoment { energy = .5f, bass = .5f, accent = .5f, kind = "drive", section = 0 };
    }

    static PatternSim Far()
    {
        var sim = new PatternSim { cap = 256 };
        sim.zoneTop = sim.zoneBottom = -90f;
        return sim;
    }

    // Plays `pat` on the song from beat 16 for `frames` frames; `frozen(f)`: that frame the game is frozen (the song runs on).
    static BossPatternRunner PlayOnSong(BossPattern pat, CueHost host, int world, int frames, System.Func<int, bool> frozen = null, int resumeFrame = -1)
    {
        double resumeBeat = 16 + resumeFrame / 60.0 / .4, frameBeats = 1 / 60.0 / .4;
        var song = new Song();
        var runner = new BossPatternRunner();
        song.now = 16;
        runner.Begin(pat, host, BossSignatureTuning.RateForPhase(3), 7, 0f, song, BossBeatTuning.For(world));
        runner.StartOnBeat(16);
        for (int f = 0; f < frames; f++)
        {
            song.now = 16 + f / 60.0 / song.spb;
            clock += Dt;
            host.frozen = frozen != null && frozen(f);
            if (host.frozen) continue;
            host.frame = f;
            int before = runner.Emissions;
            runner.Step(Dt, Dt);
            if (resumeFrame >= 0 && f >= resumeFrame && runner.Emissions > before && runner.LastScheduledBeat < resumeBeat - frameBeats - 1e-6) host.replayed++;
            host.sim.Advance(Dt);
        }
        return runner;
    }

    static string W(int w) => BossAttackAudio.WorldKey(w);
    static string PathOf(int w, string phase) => BossAttackAudio.PathOf(W(w), phase);

    // ---- cases ------------------------------------------------------------------------------------------------------

    static void ClipsAreInstalled()
    {
        int cues = 0, missing = 0, wrong = 0, imports = 0;
        var bad = new List<string>();
        foreach (var kv in BossAttackAudio.All())
        {
            cues++;
            for (int v = 1; v <= CombatAudio.Takes; v++)
            {
                string res = BossAttackAudio.PathOf(kv.Key, kv.Value) + "_v" + v;
                var clip = Resources.Load<AudioClip>(res);
                if (clip == null) { missing++; bad.Add(res); continue; }
                if (clip.channels != 1 || clip.frequency != 44100 || clip.length < .03f || clip.length > 3.5f) { wrong++; bad.Add(res + " " + clip.length); }
                var imp = AssetImporter.GetAtPath("Assets/Audio/Resources/" + res + ".wav") as AudioImporter;
                bool loop = CombatAudioImporter.IsLoop(res + ".wav");
                if (imp == null || imp.defaultSampleSettings.loadType != AudioClipLoadType.DecompressOnLoad ||
                    imp.defaultSampleSettings.compressionFormat != (loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM))
                { imports++; bad.Add(res + " import"); }
            }
        }
        Check("the bosses have their cues (" + cues + ")", cues >= 54);
        Check("every cue has its three takes, 44.1 kHz mono (" + missing + " missing, " + wrong + " wrong: " + string.Join(", ", bad.Take(6)) + ")", missing == 0 && wrong == 0);
        Check("loops import as Vorbis, one-shots as PCM, decompressed on load (" + imports + " off)", imports == 0);
    }

    static void TakesNeverRepeat()
    {
        CombatAudio.Reset();
        var cue = CombatAudio.Define("Audio/Test/bosstakes", .5f, .05f, 1);
        int prev = -1, repeats = 0;
        var seen = new int[3];
        for (int i = 0; i < 300; i++)
        {
            clock += .2;
            if (CombatAudio.Play(cue) != CombatAudio.Result.Played) continue;
            if (CombatAudio.LastTake == prev) repeats++;
            prev = CombatAudio.LastTake;
            seen[prev]++;
        }
        Check("a cue never plays the same take twice in a row (" + repeats + "), all three heard (" + string.Join("/", seen) + ")", repeats == 0 && seen.All(n => n > 50));
    }

    static List<BossAttack> Signatures(int world, bool fast)
    {
        var list = new List<BossAttack>();
        var sig = BossCatalog.ForWorld(world).signatures;
        if (sig != null) foreach (var a in sig) if (BossSpecials.IsFast(a) == fast) list.Add(a);
        return list;
    }

    static void FastPatternsTickOncePerVolley()
    {
        for (int w = 0; w < 7; w++)
            foreach (var a in Signatures(w, true))
            {
                CombatAudio.Reset();
                var host = new CueHost(Far(), w);
                var runner = PlayOnSong(a.pattern, host, w, 60 * 5);
                int ticks = host.cues[(int)BossCue.Rhythm], played = CombatAudio.CountOf(PathOf(w, "rhythm_tick"));
                Check(W(w) + " / " + a.name + ": one tick a volley (" + runner.Emissions + " volleys, " + ticks + " ticks, " + played + " played, "
                      + host.sim.fires + " bullets)",
                      runner.Emissions > 10 && ticks == runner.Emissions && played == ticks && host.sim.fires >= ticks);
            }
    }

    static void SignaturesPlayOncePerVolley()
    {
        for (int w = 0; w < 7; w++)
        {
            var sigs = Signatures(w, false);
            if (sigs.Count == 0) { Check(W(w) + ": has signature patterns", false); continue; }
            var a = sigs[0];
            CombatAudio.Reset();
            var host = new CueHost(Far(), w);
            var runner = PlayOnSong(a.pattern, host, w, 60 * 5);
            int n = host.cues[(int)BossCue.Signature], played = CombatAudio.CountOf(PathOf(w, "signature_volley"));
            Check(W(w) + " / " + a.name + ": one cue a volley (" + runner.Emissions + " volleys, " + n + " cues, " + played + " played after the throttle, " + host.sim.fires + " bullets)",
                  runner.Emissions > 0 && n == runner.Emissions && played >= 1 && played <= n && host.sim.fires >= n);
        }
    }

    static void AFreezeReplaysNothing()
    {
        const int Freeze0 = 80, Freeze1 = 230;   // 2.5 s of the song
        for (int w = 0; w < 7; w++)
        {
            var fast = Signatures(w, true);
            if (fast.Count == 0) continue;
            CombatAudio.Reset();
            var free = new CueHost(Far(), w);
            var freeRun = PlayOnSong(fast[0].pattern, free, w, 60 * 7);
            CombatAudio.Reset();
            var host = new CueHost(Far(), w);
            var runner = PlayOnSong(fast[0].pattern, host, w, 60 * 7, f => f >= Freeze0 && f < Freeze1, Freeze1);
            int ticks = host.cues[(int)BossCue.Rhythm];
            // the pattern runs in game time (BossRhythmTest.Pause): the freeze removes and adds no volley, and none from inside it
            // comes back after -- so the ticks are the volleys, one a frame at most, none replayed
            Check(W(w) + ": frozen for 2.5 s, nothing plays meanwhile (" + host.frozenCues + "), nothing is replayed after (" + host.replayed + " from the freeze, "
                  + host.sameFrame + " doubled up in a frame; " + ticks + " ticks for " + runner.Emissions + " volleys, " + freeRun.Emissions + " unfrozen)",
                  host.frozenCues == 0 && host.replayed == 0 && host.sameFrame == 0 && ticks == runner.Emissions && Mathf.Abs(runner.Emissions - freeRun.Emissions) <= 3);
        }
    }

    static void TheWallSoundsItsMoments()
    {
        for (int w = 0; w < 7; w++)
        {
            var boss = BossCatalog.ForWorld(w);
            var wall = BossHell.PauseCheckFor(boss, w);
            if (wall == null) { Check(W(w) + ": has a pause check", false); continue; }
            foreach (bool canPause in new[] { true, false })
            {
                CombatAudio.Reset();
                var sim = new PatternSim { cap = 256 };   // the real stage: the wall hangs over the ship's reach (Far's would drop it off the floor)
                sim.canPause = canPause;
                var host = new CueHost(sim, w);
                var runner = new BossPatternRunner();
                runner.Begin(wall.pattern, host, 1f, 9, BossPauseCheck.Tell);
                for (float t = 0f; t < 6.5f; t += Dt)
                {
                    clock += Dt;
                    if (t < wall.pattern.Duration) runner.Step(Dt);
                    sim.Advance(Dt);
                }
                int form = host.cues[(int)BossCue.WallForm], slam = host.cues[(int)BossCue.WallSlam], hole = host.cues[(int)BossCue.WallHole];
                Check(W(w) + " / " + wall.pattern.name + (canPause ? " (a pause in hand)" : " (no pause left)") + ": forms once (" + form + "), slams once (" + slam + ")"
                      + (canPause ? ", no hole by itself (" + hole + ")" : ", its weak spot crumbles with a sound (" + hole + ")"),
                      form == 1 && slam == 1 && (canPause ? hole == 0 : hole >= 1)
                      && CombatAudio.CountOf(PathOf(w, "wall_form")) == 1 && CombatAudio.CountOf(PathOf(w, "wall_slam")) == 1);
            }
            CombatAudio.Reset();
            BossAttackAudio.Play(w, BossCue.Klaxon);
            Check(W(w) + ": the pause check's klaxon is the shared one", CombatAudio.CountOf(BossAttackAudio.PathOf(BossAttackAudio.Shared, "pause_klaxon")) == 1);
        }
    }

    static void HooksAreWired()
    {
        string Read(string p) => File.ReadAllText(Path.Combine("Assets/Scripts", p));
        string actor = Read("Bosses/BossActor.cs"), pattern = Read("Bosses/Patterns/BossPattern.cs"), director = Read("Bosses/Patterns/BossMusicDirector.cs"),
               check = Read("Bosses/Patterns/BossPauseCheck.cs"), proj = Read("Bosses/BossProjectiles.cs"), hazard = Read("Gameplay/Enemies/Attacks/AttackHazard.cs");
        Check("the pattern shots fire with no pew of their own (the volley plays its cue)", actor.Contains("FireShot(boss, new Vector3(at.x, at.y, 0f), velocity, ref shot, false)"));
        Check("the actor plays the volley cues and the klaxon", actor.Contains("void IPatternHost.Cue(BossCue cue) => BossAttackAudio.Play(World, cue)") && actor.Contains("BossAttackAudio.Play(World, BossCue.Klaxon)"));
        Check("every emitted volley calls its cue (timed and on the beat)", Count(pattern, "host.Cue(CueFor(s.kind))") == 2);
        Check("the director's waves and accents call theirs", Count(director, "host.Cue(BossCue.Wave)") == 3);
        Check("the wall's slam, hole and crumble call theirs", check.Contains("host.Cue(BossCue.WallSlam)") && Count(check, "host.Cue(BossCue.WallHole)") == 2);
        Check("beams: the charge with the tell, the loop at ignite", proj.Contains("BossAttackAudio.BeamTell(") && proj.Contains("BossAttackAudio.BeamIgnite("));
        Check("bombs and mines: their burst / pop", proj.Contains("BossAttackAudio.Detonated(boss, burst > 0)"));
        Check("hazards: a boss's lash, trunk and eruption", hazard.Contains("BossAttackAudio.HazardIgnited(shooter, audioWorld, Label)")
              && BossAttackAudio.HazardPhase(2, "vine lash") == "vine_lash" && BossAttackAudio.HazardPhase(2, "trunk") == "trunk_roll"
              && BossAttackAudio.HazardPhase(3, "strike") == "eruption" && BossAttackAudio.HazardPhase(4, "surf wave") == null && BossAttackAudio.HazardPhase(5, "strike") == null);

        CombatAudio.Reset();
        var go = new GameObject("not a boss");
        BossAttackAudio.HazardIgnited(go, 2, "vine lash");
        Object.DestroyImmediate(go);
        Check("an elite's or a rider's hazard plays no boss cue", CombatAudio.Played == 0);

        CombatAudio.Reset();
        BossAttackAudio.Detonated(BossCatalog.ForWorld(3), true);
        clock += 1;
        BossAttackAudio.Detonated(BossCatalog.ForWorld(6), false);
        clock += 1;
        BossAttackAudio.Detonated(BossCatalog.ForWorld(0), true);   // no Space bomb cue: silent
        Check("the Drake's bomb bursts and the Dune-Eater's mine pops (" + CombatAudio.Played + ")",
              CombatAudio.CountOf(PathOf(3, "bomb_burst")) == 1 && CombatAudio.CountOf(PathOf(6, "mine_pop")) == 1 && CombatAudio.Played == 2);

        CombatAudio.Reset();
        for (int w = 0; w < 7; w++) { clock += 1; BossAttackAudio.BeamTell(w); }
        Check("every boss with a beam has its charge (" + CombatAudio.Played + ")", CombatAudio.Played == 6 && CombatAudio.CountOf(PathOf(2, "beam_charge")) == 0);
    }

    static int Count(string s, string what)
    {
        int n = 0, i = 0;
        while ((i = s.IndexOf(what, i, System.StringComparison.Ordinal)) >= 0) { n++; i += what.Length; }
        return n;
    }

    static void EffectsOff()
    {
        CombatAudio.Reset();
        SoundSettings.SetSfxOn(false);
        var fast = Signatures(0, true);
        var host = new CueHost(Far(), 0);
        if (fast.Count > 0) PlayOnSong(fast[0].pattern, host, 0, 60 * 2);
        Check("Effects off: the volleys still fire but nothing plays (" + CombatAudio.Played + ")", CombatAudio.Played == 0 && host.cues[(int)BossCue.Rhythm] > 0);
        SoundSettings.SetSfxOn(true);
    }
}
