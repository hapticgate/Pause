using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE BOSS'S SIGNATURES AND PAUSE WALLS LAND ON THE BEAT THE SCHEDULER PLANNED, AND ITS WARM-UP IS SPREAD OUT.
//
//   1  the bug: BossSpecials planned an absolute landing beat, handed the actor a FLOAT countdown to it, and the actor
//      rebuilt the beat from that float (now + tell / spb, rounded UP): a landing on beat 48 came back as 48.0000001 and
//      so as beat 49 -- the signature or the pause wall a whole beat late. The arithmetic is shown to slip; the actor,
//      flown through whole fights on a clock seen a little late, starts every signature on Specials.LastLanding exactly.
//   2  one lateness tolerance (BossMusicDirector.AllowedLateBeats): a volley first seen 24 ms late on a 16.7 ms frame is
//      played, not dropped; a real freeze still skips, and nothing is replayed
//   3  a stream with nothing due costs no interval arithmetic; a wall's live shots are found in one pass over the pool
//   4  the projectile pool is warmed a dozen a frame over the intro (never undersized when the fight starts, however
//      short the intro), and the pause wall's cue is built in the intro, inactive, not on its first tell
//   5  the cue's distance check allocates nothing; the ultimate's sounds warm one take a step and only the flown ship's
//      clips stay resident
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod BossBeatLandingTest.Run
public static class BossBeatLandingTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BOSSBEAT] PASS  " : "[BOSSBEAT] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static readonly string[] Names = { "Space", "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool wasSpecials = BossSpecials.Enabled, wasSignatures = BossSignatureTuning.Enabled, wasCheck = BossPauseCheck.Enabled;
        try
        {
            BossSpecials.Enabled = true;
            BossSignatureTuning.Enabled = true;
            BossPauseCheck.Enabled = true;
            FloatTellSlips();
            foreach (int w in new[] { 0, 3, 6 }) SignaturesLandOnTheirBeat(w, .4, .002);
            SignaturesLandOnTheirBeat(0, .375, .0035);
            SignaturesLandOnTheirBeat(1, .43, .011);
            LatenessTolerance();
            IdleStreamsAndWallScan();
            WarmIsSpreadOverTheIntro();
            SmallWins();
        }
        finally
        {
            BossSpecials.Enabled = wasSpecials;
            BossSignatureTuning.Enabled = wasSignatures;
            BossPauseCheck.Enabled = wasCheck;
            BossEncounter.WarmOverFramesOverride = null;
            BossEncounter.ResetRun();
            BossActor.CanPauseOverride = null;
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
        }
        Debug.Log("[BOSSBEAT] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    sealed class Song : IMusicBeatSource
    {
        public double now, spb = .4;
        public bool Active => true;
        public double BeatNow => now;
        public double SecondsPerBeat => spb;
        public int BeatsPerBar => 4;
        public int DownbeatBeat => 0;
        public MusicMoment Moment = new MusicMoment { energy = .7f, bass = .7f, accent = .7f, kind = "drive" };
        public MusicMoment MusicNow => Moment;
        public MusicMoment MusicAhead(double beats) => Moment;
    }

    // ---- 1 ----
    // The old hand-over, in numbers: the tell start is seen `late` seconds after its beat, the countdown to the landing is
    // stored in a float, and the landing is rebuilt from it.
    static void FloatTellSlips()
    {
        int slipped = 0, cases = 0;
        string first = null;
        foreach (double spb in new[] { .4, .375, .43, .5 })
        {
            var song = new Song { spb = spb };
            for (int land = 16; land <= 96; land += 16)
                for (int ms = 1; ms <= 40; ms++)
                {
                    double late = ms * .0005;
                    double tellBeats = Math.Ceiling(1.0 / spb);
                    song.now = land - tellBeats + late / spb;
                    float tell = (float)Math.Max(AttackHazard.MinTellSeconds, tellBeats * spb - late);
                    double rebuilt = BeatAlign.Target(song, tell, 0f);
                    cases++;
                    if (rebuilt != land) { slipped++; first ??= "beat " + land + " at " + spb + " s a beat, seen " + (late * 1000).ToString("F1") + " ms late -> beat " + rebuilt; }
                }
        }
        Check("rebuilding the landing from the float tell slips a beat in " + slipped + " of " + cases + " cases (" + first + "): the hand-over must carry the beat itself", slipped > 0);
    }

    static void FreshScene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EliteSystem.Clear();
        AttackPools.Forget();
        AttackHazard.ForgetAll();
        AttackHazardArt.Forget();
        BossRails.Reset();
        BossEncounter.ResetRun();
        RunLoop.Reset();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .37f;
        Time.timeScale = 1f;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
    }

    // A whole fight on a clock that is always seen `seenLate` seconds past the frame's own time (an audio clock's step).
    static void SignaturesLandOnTheirBeat(int world, double spb, double seenLate)
    {
        FreshScene();
        var boss = BossCatalog.ForWorld(world);
        var actor = BossActor.Spawn(boss);
        var pool = new BossProjectilePool(BossConfig.ProjectilePoolMax, BossConfig.BeamPoolMax);
        var music = new Song { spb = spb };
        const int fps = 60;
        float dt = 1f / fps;
        var player = new Vector3(0f, -3.2f, 0f);
        int signatures = 0, walls = 0, offLanding = 0, offStart = 0, offBar = 0, late = 0;
        string detail = null;
        try
        {
            BossExecutors.WarmPools(boss);
            actor.BeginFight();
            actor.BeatOverride = music;
            bool running = false, started = false;
            double landing = double.NaN;
            BossAttack special = null;
            for (int f = 0; f < fps * 150; f++)
            {
                music.now = (f * (double)dt + seenLate) / spb;
                actor.StepFight(dt, dt, player, Mathf.Min(.95f, f / (float)(fps * 150) + .1f), pool);
                pool.Step(dt);
                if (actor.SpecialActive && !running)
                {
                    running = true; started = false;
                    special = actor.CurrentAttack;
                    landing = actor.Specials.LastLanding;
                    if (special != null && special.kind == BossAttackKind.Pattern)
                    {
                        signatures++;
                        if (BossPauseCheck.Is(special)) walls++;
                        if (Math.Abs(((landing % 4) + 4) % 4) > 1e-9) offBar++;
                        // the tell began on this step: the beat the pattern will start on is the scheduler's, to the bit
                        if (actor.AlignBeat != landing) { offLanding++; detail ??= Names[world] + " " + special.name + ": planned beat " + landing + ", the actor aims at " + actor.AlignBeat; }
                    }
                }
                if (running && special != null && special.kind == BossAttackKind.Pattern && !started && actor.PatternPhase)
                {
                    started = true;
                    if (actor.Runner.StartBeat != landing) { offStart++; detail ??= Names[world] + " " + special.name + ": planned beat " + landing + ", started on " + actor.Runner.StartBeat; }
                    // ... and it starts the frame the clock gets there, not a beat on
                    if (music.now - landing > BossMusicDirector.AllowedLateBeats(dt, spb)) late++;
                }
                if (running && !actor.SpecialActive) running = false;
            }
        }
        finally { pool.Dispose(); UnityEngine.Object.DestroyImmediate(actor.gameObject); }
        Check(Names[world] + " at " + spb + " s a beat, the clock seen " + (seenLate * 1000).ToString("F1") + " ms late: " + signatures + " signatures (" + walls +
              " pause walls), every one aimed at and started on its planned bar line (" + offLanding + " aimed off, " + offStart + " started off, " + late + " late, " + offBar + " off the bar)" +
              (detail != null ? ": " + detail : ""),
              signatures >= 4 && offLanding == 0 && offStart == 0 && late == 0 && offBar == 0);
    }

    // ---- 2 ----
    static void LatenessTolerance()
    {
        double frame = BossMusicDirector.AllowedLateBeats(1f / 60f, .4), slow = BossMusicDirector.AllowedLateBeats(.1f, .4), none = BossMusicDirector.AllowedLateBeats(-1f, .4);
        Check("a beat may be seen late by a frame or by the audio clock's step, whichever is longer (" + (frame * .4 * 1000).ToString("F0") + " ms at 60 Hz, " + (slow * .4 * 1000).ToString("F0") + " ms on a 100 ms frame)",
              Math.Abs(frame - (BossMusicDirector.AudioStepSeconds / .4 + 1e-6)) < 1e-12 && Math.Abs(slow - (.1f / .4 + 1e-6)) < 1e-6 && Math.Abs(none - frame) < 1e-12 && frame * .4 > .024);
        string pattern = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Bosses/Patterns/BossPattern.cs"));
        string actor = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Bosses/BossActor.cs"));
        string director = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Bosses/Patterns/BossMusicDirector.cs"));
        Check("the waves, the signature runner's volleys and the actor's tell-to-fire hand-over share that one tolerance",
              pattern.Contains("BossMusicDirector.AllowedLateBeats(realDt, spb)") && actor.Contains("BossMusicDirector.AllowedLateBeats(realDt, clk.SecondsPerBeat)") &&
              director.Contains("AllowedLateBeats(realDt, music.SecondsPerBeat)") && !pattern.Contains("System.Math.Max(0, realDt) / spb"));
        Check("the actor is handed the scheduler's landing beat", actor.Contains("Launch(special, player, pool, beatSource, progress01, specials.LastLanding)") &&
              actor.Contains("!double.IsNaN(landBeat) && landBeat >= src.BeatNow ? landBeat : BeatAlign.Target("));

        // a rhythm stream on a manual clock: a volley first seen 24 ms late is played; one slept through is not replayed
        foreach (int w in new[] { 0, 4 })
        {
            var boss = BossCatalog.ForWorld(w);
            BossAttack sig = null;
            if (boss.signatures != null) foreach (var a in boss.signatures) if (sig == null && a != null && a.pattern != null && !BossPauseCheck.Is(a)) sig = a;
            Check(Names[w] + " has a signature to play", sig != null);
            if (sig == null) continue;
            int steady = Emissions(boss, w, sig, 0.0, false), jitter = Emissions(boss, w, sig, .024, false), frozen = Emissions(boss, w, sig, 0.0, true);
            Check(Names[w] + " / " + sig.name + ": a clock seen 24 ms late drops no volley (" + jitter + " emissions, " + steady + " on a clean clock); a half-second freeze replays none (" + frozen + ")",
                  steady > 4 && jitter >= steady - 1 && jitter <= steady + 1 && frozen <= steady);
        }
    }

    sealed class CountingHost : IPatternHost
    {
        public BossProjectilePool pool;
        public BossDef boss;
        public Vector2 Emitter(int part) => new Vector2(part == 1 ? -1.4f : part == 2 ? 1.4f : 0f, 3.2f);
        public Vector2 Player => new Vector2(0f, -3.2f);
        public float RailEdge => BossRails.InnerEdge;
        public float ShipHalfWidth => BossRails.InnerEdge - .35f;
        public float SpawnTop => 5.4f;
        public float ZoneBottom => -3.9f;
        public float ZoneTop => -.7f;
        public void Fire(Vector2 at, Vector2 velocity, ref PShot shot) { pool.FireShot(boss, new Vector3(at.x, at.y, 0f), velocity, ref shot, false); }
        public void Emitted() { }
        public void Mark(Vector2 a, Vector2 b, float halfWidth, float seconds) { }
    }

    static int Emissions(BossDef boss, int world, BossAttack sig, double seenLate, bool freeze)
    {
        FreshScene();
        var pool = new BossProjectilePool(BossConfig.ProjectilePoolMax, BossConfig.BeamPoolMax);
        try
        {
            var song = new Song();
            var host = new CountingHost { pool = pool, boss = boss };
            var runner = new BossPatternRunner();
            var tune = BossBeatTuning.For(world);
            runner.Begin(sig.pattern, host, 1f, 7, 0f, song, tune);
            runner.StartOnBeat(8.0);
            float dt = 1f / 60f;
            double clock = 8.0 * .4;
            for (int f = 0; f < 60 * 8; f++)
            {
                bool hold = freeze && f >= 120 && f < 150;   // the world frozen half a second: the song plays on
                clock += dt;
                song.now = (clock + seenLate) / .4;
                if (hold) continue;
                if (runner.Step(dt, dt)) break;
                pool.Step(dt);
            }
            return runner.Emissions;
        }
        finally { pool.Dispose(); }
    }

    // ---- 3 ----
    static void IdleStreamsAndWallScan()
    {
        string pattern = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Bosses/Patterns/BossPattern.cs"));
        int step = pattern.IndexOf("void StepBeats(int i, PatternStream s, float realDt)", StringComparison.Ordinal);
        int early = pattern.IndexOf("if (nextBeat[i] > now) return;", step, StringComparison.Ordinal), volley = pattern.IndexOf("VolleyBeats(s)", step, StringComparison.Ordinal);
        Check("a stream with nothing due returns before its interval is worked out", step >= 0 && early > step && early < volley);
        string check = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Bosses/Patterns/BossPauseCheck.cs"));
        Check("a wall asks the pool once for all its shots, and not at all once every slot is gone", check.Contains("host.ShotGroupsAlive(sealBase[i], n)") && check.Contains("(sealSeen[i] & all) == all"));

        // the one-pass answer is the per-slot answer
        FreshScene();
        var boss = BossCatalog.ForWorld(0);
        var actor = BossActor.Spawn(boss);
        var pool = new BossProjectilePool(BossConfig.ProjectilePoolMax, BossConfig.BeamPoolMax);
        try
        {
            actor.BeginFight();
            typeof(BossActor).GetField("poolNow", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(actor, pool);   // (the pool of the pattern in play)
            var ps = new PShot { style = BossShotStyle.Bolt, rail = BossRailMode.Pass };
            int baseGroup = 500;
            foreach (int k in new[] { 0, 3, 4, 17, 40 })
            {
                ps.group = baseGroup + k;
                pool.FireShot(boss, new Vector3(-2f + k * .1f, 2f, 0f), Vector2.zero, ref ps, false);
            }
            var host = (IPatternHost)actor;
            ulong mask = host.ShotGroupsAlive(baseGroup, 48), each = 0UL;
            for (int k = 0; k < 48; k++) if (host.ShotGroupAlive(baseGroup + k)) each |= 1UL << k;
            ulong want = 1UL | 1UL << 3 | 1UL << 4 | 1UL << 17 | 1UL << 40;
            Check("the pool's one pass finds the wall's live shots exactly as slot-by-slot does (" + mask.ToString("X") + ")", mask == each && mask == want && host.ShotGroupsAlive(baseGroup, 4) == (1UL | 1UL << 3));
        }
        finally { pool.Dispose(); UnityEngine.Object.DestroyImmediate(actor.gameObject); }
    }

    // ---- 4 ----
    static void WarmIsSpreadOverTheIntro()
    {
        FreshScene();
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, 0);
        BossEncounter.WarmOverFramesOverride = true;
        BossEncounter.Begin(0, null);
        var e = BossEncounter.Instance;
        int want = BossLadder.WarmShots(0);
        e.Step(1f / 60f, 1f);   // Pending -> Intro
        int atStart = e.Pool != null ? e.Pool.Created : -1;
        bool cueAtStart = e.Actor != null && e.Actor.PauseCueBuilt;
        int worst = 0, frames = 0, last = atStart, cueFrame = -1, shotsDoneFrame = -1;
        for (int i = 0; i < 60 && e.State == BossEncounter.Phase.Intro && !e.WarmDone; i++)
        {
            e.Step(1f / 60f, 1f);
            frames++;
            int made = e.Pool.Created - last;
            last = e.Pool.Created;
            worst = Mathf.Max(worst, made);
            if (shotsDoneFrame < 0 && e.Pool.Created >= want) shotsDoneFrame = frames;
            if (cueFrame < 0 && e.Actor.PauseCueBuilt) cueFrame = frames;
        }
        Check("the intro's first frame builds no shot and no cue (" + atStart + " shots); the pool of " + want + " is then built " + BossEncounter.WarmPerFrame + " a frame (worst frame " + worst + ", " + frames + " frames)",
              atStart == 0 && !cueAtStart && want > BossEncounter.WarmPerFrame && worst <= BossEncounter.WarmPerFrame && e.Pool.Created == want && e.WarmDone);
        Check("... and the pause wall's cue on a frame of its own after them (frame " + cueFrame + " > " + shotsDoneFrame + "), inactive",
              cueFrame > shotsDoneFrame && e.Actor.PauseCueObject != null && !e.Actor.PauseCueObject.activeSelf && !e.Actor.PauseCue.Visible);
        Check("... well inside the intro (" + (frames / 60f).ToString("F2") + " s of " + BossConfig.IntroSeconds + ")", e.State == BossEncounter.Phase.Intro && frames / 60f < BossConfig.IntroSeconds * .5f);
        BossEncounter.ResetRun();

        // an intro cut short: the fight still starts with the whole pool and the cue
        FreshScene();
        BossEncounter.Begin(0, null);
        e = BossEncounter.Instance;
        e.Step(1f / 60f, 1f);
        e.Step(1f / 60f, 1f);
        int part = e.Pool.Created;
        e.BeginFight();
        Check("a fight begun two frames into the intro has its whole pool and its cue (" + part + " -> " + e.Pool.Created + ")",
              part > 0 && part < want && e.Pool.Created == want && e.Actor.PauseCueBuilt && e.State == BossEncounter.Phase.Fight);
        BossEncounter.ResetRun();
        BossEncounter.WarmOverFramesOverride = null;

        // out of play (the edit-mode suites): all at once, as before
        FreshScene();
        BossEncounter.Begin(0, null);
        e = BossEncounter.Instance;
        e.Step(1f / 60f, 1f);
        Check("out of play the intro's first step still builds the whole pool (" + e.Pool.Created + ")", e.Pool.Created == want && e.WarmDone);
        BossEncounter.ResetRun();
    }

    // ---- 5 ----
    static void SmallWins()
    {
        var box = new Rect(-1f, -1f, 2f, 1f);
        bool same = true;
        foreach (var ship in new[] { new Vector2(0f, -.5f), new Vector2(-3f, -.5f), new Vector2(3f, 2f), new Vector2(0f, 4f), new Vector2(-2f, -3f) })
        {
            float dx = Mathf.Max(box.xMin - ship.x, 0f, ship.x - box.xMax), dy = Mathf.Max(box.yMin - ship.y, 0f, ship.y - box.yMax);
            same &= Mathf.Approximately(BossPauseCue.ShipGap(box, ship), Mathf.Sqrt(dx * dx + dy * dy));
        }
        float sink = 0f;
        Action work = () => { for (int i = 0; i < 200; i++) sink += BossPauseCue.ShipGap(box, new Vector2(i * .01f, 2f)); };
        work();
        long bytes = TestHarness.AllocatedBytes(work);
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        Check("the cue's distance to the ship is the same number and allocates nothing (" + bytes + " B for 200 checks)", same && meter && bytes == 0 && sink > 0f);

        string ult = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Gameplay/Weapons/UltimateAudio.cs"));
        Check("the ultimate's sounds warm one take a step, asynchronously, the voice pool on a step of its own",
              ult.Contains("path + \"_v\" + take, typeof(AudioClip), null)") && ult.Contains("FirstUseWarm.Add(\"ultsfx:voices\"") && ult.Contains("CombatAudio.KeepOnly("));
        // only the flown ship's cues stay resident
        var a = CombatAudio.Define("Audio/Ultimate/__TestShipA/fire", 1f);
        var b = CombatAudio.Define("Audio/Ultimate/__TestShipB/fire", 1f);
        a.clips = new AudioClip[0]; a.count = 0;
        b.clips = new AudioClip[0]; b.count = 0;
        int released = CombatAudio.KeepOnly("Audio/Ultimate/__TestShipB/");
        Check("moving to another ship lets go of the last one's clips and keeps the cue itself (" + released + " released)",
              released >= 1 && a.clips == null && a.count == -1 && b.clips != null && b.count == 0 && CombatAudio.Define("Audio/Ultimate/__TestShipA/fire", 1f) == a);
        b.clips = null; b.count = -1;
    }
}
