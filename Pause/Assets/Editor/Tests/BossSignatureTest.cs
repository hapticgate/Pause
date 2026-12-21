using System.Collections.Generic;
using UnityEngine;

// THE BOSS SIGNATURE BULLET PATTERNS (BossSignatureTables, ShotMotion, BossSignatureTuning, BossTrigPatterns, BossFormations3D, BossRhythmPatterns,
// BossGeometryPatterns): nine patterns a boss (five shapes, two geometric waves and two fast rhythm patterns: BossRhythmTest has their beat, pause and lane-follower checks),
// IN ADDITION to its own rotation.
//
//   1  assignment  every boss has 7 signature patterns (two from phase 1, two more at phase 2, one at phase 3; the fast two at 1 and 2), built from the
//                  signature and trig stream kinds, no two bosses with the same set; none winds up longer than 2 s;
//                  every original attack (its rotation, its legacy lasers / vines / flames) is still in its table, unchanged
//   2  motion      every pattern's shots stay finite and inside the stage on a phone, a tall 1080x2520 cover and a wide screen
//   3  fairness    at every sampled instant the ship's rows keep a free run at least the hitbox width + a margin wide, for
//                  every ship position, on every screen; telegraphs are laid; nothing starts off a muzzle; the live cap holds
//   4  pooling     shots come out of the boss's pool, prewarmed at its spawn: firing a whole pattern creates no new object
//   5  art         each stream wears one of the boss's own attack-shot rows (the ones its rotation uses); pink only in Space
//   7  loops       BossPatternScaling.LoopFactor: 1 changes nothing; at 20 the density, speed, arm and shot caps hold, the gaps too
//   6  specials    BossSpecials schedules them between its own specials and never changes the originals' cadence; the first
//                  lands OpenerBars bars into the fight
//   8  trig        the new motions are the maths they say (surge, epicycle, Lissajous, fork); the golden angle; mirror symmetry
//   9  beat        with a beat clock the volleys land on the grid, swell on the bar line and turn bar by bar
//   11 geometry    every boss has at least two geometric waves (Fibonacci fans, factorial / doubling bursts, star polygons,
//                  Sierpinski rows, prime-gap fans, interference, log spirals) with numbers no other boss shares; the sequences are
//                  the maths they say (F(n), n! capped, Pascal mod 2 = Gould's 2^popcount, the primes); a factorial never floods
//                  (its burst is capped); their free run, live cap and telegraphs are 3 (fairness) like every signature's
//   10 depth       the 3D formations: a shot IS its projected position (path, hit circle); the flat sprite is only drawn larger and
//                  in front on the near side, never smaller than authored; no shadow, no shading; other shots are untouched
public static class BossSignatureTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SIGNATURE] PASS  " : "[SIGNATURE] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static readonly string[] Names = { "Space", "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };
    static readonly int[] Originals = { 5, 5, 6, 6, 7, 7, 7 };
    static readonly (int w, int h)[] Screens = { (1080, 1920), (1080, 2520), (2400, 1080) };

    static bool IsNew(StreamKind k) => BossPatternRunner.IsSignature(k);
    const int Kinds = 32;   // 9 signature + 7 trig + 5 3D-formation + 4 rhythm + 7 geometry stream kinds (BossRhythmTest covers the rhythm four's beat and lane)

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Assignment();
            Motion();
            Fairness();
            Pooling();
            Art();
            Specials();
            Loops();
            Trig();
            BeatSync();
            Depth();
            Geometry();
        }
        finally { BossPatternScaling.LoopFactor = 1f; BossEncounter.ResetRun(); BossRails.Reset(); }
        Debug.Log("[SIGNATURE] failures: " + fails);
        return fails;
    }

    // ---- 1 ----

    static void Assignment()
    {
        var kinds = new HashSet<StreamKind>();
        var sets = new HashSet<string>();
        for (int w = 0; w < 7; w++)
        {
            var boss = BossCatalog.ForWorld(w);
            var sig = boss.signatures;
            bool ok = sig != null && sig.Length == BossSignatureTables.PerBoss;
            bool phased = ok, news = ok, resolved = ok, major = ok, quick = ok, bound = ok;
            string set = "";
            if (ok)
                for (int i = 0; i < sig.Length; i++)
                {
                    phased &= sig[i].minPhase == BossSignatureTables.Phases[i] && sig[i].signature && sig[i].kind == BossAttackKind.Pattern;
                    major &= sig[i].IsMajor;
                    // a readable telegraph, never a long wind-up
                    quick &= sig[i].tellSeconds >= .3f && sig[i].tellSeconds <= 1f && sig[i].tellSeconds <= BossConfig.MaxWindUpSeconds;
                    quick &= sig[i].anim < BossAnim.PosesFor(boss) && sig[i].tell >= 0 && sig[i].tell < BossAnim.Poses;
                    foreach (var st in sig[i].pattern.streams) set += st.kind + (st.emitters.Length > 0 ? "@" + st.emitters[0] : "") + " ";
                    foreach (var st in sig[i].pattern.streams)
                    {
                        news &= IsNew(st.kind);
                        kinds.Add(st.kind);
                        resolved &= st.parts != null && st.parts.Length > 0;
                        // the stream is bound to THIS boss's parts: what its emitter names mean on this boss, each a real muzzle
                        var own = BossEmitters.Resolve(boss, st.emitters);
                        bound &= st.parts != null && st.parts.Length == own.Length;
                        for (int k = 0; bound && k < own.Length; k++) bound &= st.parts[k] == own[k] && own[k] >= 0;
                    }
                }
            Check(Names[w] + ": " + BossSignatureTables.PerBoss + " signature patterns (" + (ok ? string.Join(", ", System.Array.ConvertAll(sig, a => a.name)) : "none") + "), phases 1 1 2 2 3, 2 3 for the two geometric waves and 1 2 for the two fast ones, all signature / trig / rhythm stream kinds, muzzles resolved, telegraphs on, tells .3-1 s, a pose each",
                  ok && phased && news && resolved && major && quick);
            Check(Names[w] + ": its set of patterns is its own (no other boss fires the same streams from the same parts)", ok && sets.Add(set));
            Check(Names[w] + ": every signature stream fires from the muzzles its names mean on this boss (no table shared with a boss built after it)", bound);

            // the originals: untouched, in the same order, the same phases
            var table = boss.attacks;
            var slots = BossPatternTables.For(w);
            bool same = table.Length == Originals[w] && slots.Length == Originals[w] && ReferenceEquals(table, boss.hell);
            for (int i = 0; same && i < slots.Length; i++)
            {
                same &= table[i].name == slots[i].name && table[i].minPhase == slots[i].minPhase && !table[i].signature;
                if (slots[i].legacy != null) same &= table[i].kind != BossAttackKind.Pattern;
            }
            Check(Names[w] + ": all " + Originals[w] + " original attacks still in its rotation (its lasers, vines, flames and waves included), none replaced by a signature", same);
        }
        Check("the library is used: every signature and trig stream kind has a boss (" + kinds.Count + " of " + Kinds + ")", kinds.Count == Kinds);
    }

    // ---- shared flight helpers ----

    static PatternSim Stage(int sw, int sh)
    {
        var sim = new PatternSim { cap = 256 };
        sim.FitLane(sw, sh);
        return sim;
    }

    // Plays one pattern through the real runner and the sim at the boss's phase rate; `each` is called every step.
    static void Play(BossPattern pat, PatternSim sim, Vector2 player, int world, int phase, float dt, System.Action<float> each)
    {
        sim.Reset();
        sim.player = player;
        // the muzzles: where the boss's own parts are (spread over its width, like the real boss)
        var runner = new BossPatternRunner();
        float rate = BossSignatureTuning.RateForPhase(phase);
        runner.Begin(pat, sim, rate, 11 + world, 1f);
        float t = 0f;
        while (t < pat.Duration + 3.2f)
        {
            if (t < pat.Duration) runner.Step(dt);
            sim.Advance(dt);
            t += dt;
            each(t);
        }
    }

    // ---- 2 ----

    static void Motion()
    {
        for (int w = 0; w < 7; w++)
        {
            var sig = BossCatalog.ForWorld(w).signatures;
            foreach (var sl in sig)
            {
                bool finite = true, inside = true;
                int peak = 0, fired = 0;
                foreach (var (sw, sh) in Screens)
                {
                    var sim = Stage(sw, sh);
                    float lim = Mathf.Max(sim.railEdge, sim.viewHalfWidth) + 2f;
                    Play(sl.pattern, sim, new Vector2(0f, -3.2f), w, 3, .02f, t =>
                    {
                        for (int i = 0; i < sim.cap; i++)
                        {
                            if (!sim.shots[i].alive) continue;
                            var p = sim.shots[i].p;
                            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.x) || float.IsInfinity(p.y)) finite = false;
                            if (Mathf.Abs(p.x) > lim || p.y > sim.spawnTop + 2f) inside = false;
                        }
                    });
                    peak = Mathf.Max(peak, sim.maxLive); fired += sim.fired;
                }
                Check(Names[w] + " / " + sl.name + ": positions finite and inside the stage on 9:16, 1080x2520 and wide screens (" + fired + " shots)", finite && inside && fired > 0);
            }
        }
        // the paths are the maths they say
        var sine = new PMotion { kind = MotionKind.Sway, amp = 1f, hz = .5f };
        var p0 = new Vector2(0f, 3f); var v0 = new Vector2(0f, -3f);
        float maxX = 0f;
        for (float t = .02f; t < 4f; t += .02f) { p0 += v0 * .02f; PatternMotion.Apply(ref sine, ref p0, ref v0, t, .02f); maxX = Mathf.Max(maxX, Mathf.Abs(p0.x)); }
        Check("sway: weaves +-" + maxX.ToString("F2") + " u about its line (amp 1) at constant speed", maxX > .95f && maxX < 1.05f && Mathf.Abs(v0.y + 3f) < 1e-4f);
        var acc = new PMotion { kind = MotionKind.Accel, a = 4f, sec = 1.5f };
        var pv = new Vector2(0f, -1f); var pp = Vector2.zero;
        for (float t = .02f; t < 2f; t += .02f) { pp += pv * .02f; PatternMotion.Apply(ref acc, ref pp, ref pv, t, .02f); }
        Check("accel: starts slow and ends " + pv.magnitude.ToString("F2") + " u/s (x4 of 1)", Mathf.Abs(pv.magnitude - 4f) < .05f);
        var orb = new PMotion { kind = MotionKind.Orbit, amp = 1f, hz = .5f, sec = 1.2f, a = 3f, b = .55f, anchor = new Vector2(0f, 3f) };
        var op = new Vector2(0f, 3f); var ov = Vector2.zero;
        for (float t = .02f; t < 1.5f; t += .02f) { op += ov * .02f; PatternMotion.Apply(ref orb, ref op, ref ov, t, .02f); }
        Check("orbit: circles its anchor, then is released outward and down at its speed (" + ov.magnitude.ToString("F2") + " u/s, vy " + ov.y.ToString("F2") + ")", Mathf.Abs(ov.magnitude - 3f) < .01f && ov.y < 0f);
    }

    // ---- 3 ----

    // The widest run of free x inside the ship's reach, over the shots that cross the ship's rows (the band the ship lives in).
    static float FreeRun(PatternSim sim)
    {
        float lo = -sim.shipHalf, hi = sim.shipHalf;
        var edges = new List<(float a, float b)>();
        for (int i = 0; i < sim.cap; i++)
        {
            ref var s = ref sim.shots[i];
            if (!s.alive) continue;
            if (s.p.y < sim.zoneBottom - s.r || s.p.y > sim.zoneTop + s.r) continue;
            edges.Add((s.p.x - s.r, s.p.x + s.r));
        }
        edges.Sort((x, y) => x.a.CompareTo(y.a));
        float best = 0f, cursor = lo;
        foreach (var e in edges)
        {
            best = Mathf.Max(best, e.a - cursor);
            cursor = Mathf.Max(cursor, e.b);
        }
        return Mathf.Max(best, hi - cursor);
    }

    static void Fairness()
    {
        float need = 2f * PatternSim.ShipRadius + BossSignatureTuning.GapMargin;
        for (int w = 0; w < 7; w++)
        {
            var sig = BossCatalog.ForWorld(w).signatures;
            for (int i = 0; i < sig.Length; i++)
            {
                var sl = sig[i];
                float worst = 99f; float worstAt = 0f; int peak = 0, dropped = 0, off = 0, marks = 0;
                string where = "";
                foreach (var (sw, sh) in Screens)
                    for (int phase = sl.minPhase; phase <= 3; phase++)
                        foreach (float px in new[] { -1.8f, 0f, 1.8f })
                        {
                            var sim = Stage(sw, sh);
                            float w0 = 99f;
                            Play(sl.pattern, sim, new Vector2(px, -3.2f), w, phase, .05f, t =>
                            {
                                float g = FreeRun(sim);
                                if (g < w0) w0 = g;
                                if (g < worst) { worst = g; worstAt = t; where = sw + "x" + sh + " phase " + phase + " ship " + px; }
                            });
                            peak = Mathf.Max(peak, sim.maxLive); dropped += sim.dropped; off += sim.offView; marks += sim.marks;
                        }
                Check(Names[w] + " / " + sl.name + ": a free run of " + worst.ToString("F2") + " u at worst (need " + need.ToString("F2") + ", " + where + " at " + worstAt.ToString("F1") + " s), " + peak + " live at most (cap " + BossSignatureTuning.MaxLive + "), telegraph marks " + marks + ", off-view spawns " + off,
                      worst >= need && peak <= BossSignatureTuning.MaxLive && dropped == 0 && off == 0 && marks > 0);
            }
        }
    }

    // ---- 4 ----

    sealed class PoolHost : IPatternHost
    {
        public BossProjectilePool pool; public BossDef boss; public Vector2 player = new Vector2(0f, -3.2f);
        public int nulls, peak;
        public Vector2 Emitter(int part) => new Vector2(part == 1 ? -1.4f : part == 2 ? 1.4f : 0f, 3.2f);
        public Vector2 Player => player;
        public float RailEdge => 2.6f;
        public float ShipHalfWidth => 2.25f;
        public float SpawnTop => 5.4f;
        public float ZoneBottom => -3.9f;
        public float ZoneTop => -.7f;
        public void Fire(Vector2 at, Vector2 v, ref PShot s)
        {
            if (pool.FireShot(boss, new Vector3(at.x, at.y, 0f), v, ref s, false) == null) nulls++;
        }
        public void Emitted() { }
        public void Mark(Vector2 a, Vector2 b, float halfWidth, float seconds) { }
    }

    static void Pooling()
    {
        for (int w = 0; w < 7; w++)
        {
            var boss = BossCatalog.ForWorld(w);
            var pool = new BossProjectilePool(BossConfig.ProjectilePoolMax, BossConfig.BeamPoolMax);
            try
            {
                int warm = BossLadder.WarmShots(w);
                pool.Warm(boss, warm);
                int created = pool.Created;
                bool moved = false, finite = true;
                int nulls = 0, peak = 0;
                foreach (var sl in boss.signatures)
                {
                    pool.RecycleAll();
                    var host = new PoolHost { pool = pool, boss = boss };
                    var runner = new BossPatternRunner();
                    runner.Begin(sl.pattern, host, BossSignatureTuning.Rate(1f), 5, 1f);
                    float t = 0f;
                    while (t < sl.pattern.Duration + 1f)
                    {
                        if (t < sl.pattern.Duration) runner.Step(1f / 60f);
                        pool.Step(1f / 60f);
                        t += 1f / 60f;
                        peak = Mathf.Max(peak, pool.ActiveShots);
                        if (t > .5f && t < 2f)
                            foreach (var s in pool.Shots)
                            {
                                if (!s.Active) continue;
                                var p = s.transform.position;
                                if (float.IsNaN(p.x) || float.IsNaN(p.y)) finite = false;
                            }
                    }
                    nulls += host.nulls;
                    foreach (var s in pool.Shots) if (s.Patterned) moved = true;
                }
                Check(Names[w] + ": the boss's pool is prewarmed to " + warm + " (>= " + BossSignatureTuning.MaxLive + ") at its spawn; all its signature patterns fire from it with no new object (" + pool.Created + " built, " + created + " before), none refused (" + nulls + "), peak " + peak + " live",
                      warm >= BossSignatureTuning.MaxLive && created == warm && pool.Created == created && nulls == 0 && peak <= BossSignatureTuning.MaxLive && finite && moved);
            }
            finally { pool.Dispose(); }
        }
    }

    // ---- 5 ----

    static void Art()
    {
        for (int w = 0; w < 7; w++)
        {
            var boss = BossCatalog.ForWorld(w);
            var own = new HashSet<int>();
            foreach (var sl in BossPatternTables.For(w))
                if (sl.pattern != null) foreach (var st in sl.pattern.streams) own.Add(st.art);
            bool ok = true; string bad = "";
            foreach (var sl in boss.signatures)
                foreach (var st in sl.pattern.streams)
                {
                    bool ids = own.Contains(st.art) && st.rail == BossRailMode.Absorb;
                    bool sprite = st.art == 0 || BossArt.AttackShot(boss, st.art, 0) != null;
                    if (!ids || !sprite) { ok = false; bad += " " + sl.name + "#" + st.art; }
                }
            Check(Names[w] + ": every signature stream wears one of the boss's own attack-shot rows (" + string.Join(",", own) + "), no sprite of another world, no pink outside Space" + bad, ok);
        }
    }


    // ---- 7 ----

    static void Loops()
    {
        BossPatternScaling.LoopFactor = 1f;
        float d1 = BossPatternScaling.Density, s1 = BossPatternScaling.Speed;
        Check("LoopFactor 1: density x" + d1 + ", speed x" + s1 + ", no extra arms, rates are the authored ones, nothing held back",
              d1 == 1f && s1 == 1f && BossPatternScaling.ExtraArms == 0 && !BossPatternScaling.Scaled && BossPatternScaling.Count(30) == 30
              && Mathf.Approximately(BossSignatureTuning.RateForPhase(1), BossSignatureTuning.AttackRate));
        // a factor under 1 is no easier than 1, and 1 fires exactly what the unscaled library fires
        int diffs = 0;
        for (int w = 0; w < 7; w++)
            foreach (var sl in BossCatalog.ForWorld(w).signatures)
            {
                int a, b;
                BossPatternScaling.LoopFactor = 1f; a = Fired(sl.pattern, w);
                BossPatternScaling.LoopFactor = .3f; b = Fired(sl.pattern, w);
                if (a != b || a == 0) diffs++;
            }
        Check("LoopFactor 1 (and anything under it) fires the identical shots, " + diffs + " patterns differ", diffs == 0);

        BossPatternScaling.LoopFactor = 20f;
        bool caps = BossPatternScaling.Density == BossPatternScaling.MaxDensity && BossPatternScaling.Speed == BossPatternScaling.MaxSpeed
                 && BossPatternScaling.ExtraArms == BossPatternScaling.MaxExtraArms && BossPatternScaling.Count(1000) <= BossPatternScaling.RingCap;
        Check("LoopFactor 20: density, speed, extra arms and ring size sit at their caps (x" + BossPatternScaling.Density + ", x" + BossPatternScaling.Speed + ", +" + BossPatternScaling.ExtraArms + ")", caps);
        float need = 2f * PatternSim.ShipRadius + BossSignatureTuning.GapMargin;
        for (int w = 0; w < 7; w++)
            foreach (var sl in BossCatalog.ForWorld(w).signatures)
            {
                float worst = 99f; int peak = 0, dropped = 0, maxVolleys = 0, allowed = 0;
                foreach (var (sw, sh) in Screens)
                    foreach (float px in new[] { -1.8f, 0f, 1.8f })
                    {
                        var sim = Stage(sw, sh);
                        Play(sl.pattern, sim, new Vector2(px, -3.2f), w, 3, .05f, t => { worst = Mathf.Min(worst, FreeRun(sim)); });
                        peak = Mathf.Max(peak, sim.maxLive); dropped += sim.dropped;
                    }
                // the fastest stream may not volley faster than MinInterval
                foreach (var st in sl.pattern.streams)
                {
                    float step = Mathf.Max(BossPatternScaling.MinInterval, st.interval / BossSignatureTuning.RateForPhase(3));
                    allowed += Mathf.CeilToInt(st.duration / step) + 1;
                }
                maxVolleys = allowed;
                var probe = Stage(1080, 2520);
                int vol = 0;
                var runner = new BossPatternRunner();
                runner.Begin(sl.pattern, probe, BossSignatureTuning.RateForPhase(3), 3, 1f);
                for (float t = 0f; t < sl.pattern.Duration; t += .01f) { runner.Step(.01f); probe.Advance(.01f); }
                vol = runner.Emissions;
                Check(Names[w] + " / " + sl.name + " at loop factor 20: free run " + worst.ToString("F2") + " u (need " + need.ToString("F2") + "), " + peak + " live (cap " + BossSignatureTuning.MaxLive + "), " + vol + " volleys (<= " + maxVolleys + " at the " + BossPatternScaling.MinInterval + " s floor), " + dropped + " dropped",
                      worst >= need && peak <= BossSignatureTuning.MaxLive && vol <= maxVolleys && dropped == 0);
            }
        BossPatternScaling.LoopFactor = 1f;
    }

    static int Fired(BossPattern pat, int w)
    {
        var sim = Stage(1080, 1920);
        Play(pat, sim, new Vector2(0f, -3.2f), w, 2, .02f, t => { });
        return sim.fired;
    }

    // ---- 8 ----

    static void Trig()
    {
        const float dt = .01f;
        // surge: along the heading, r = v t + A sin(w t)
        var surge = new PMotion { kind = MotionKind.Surge, amp = .5f, hz = .5f };
        var p = Vector2.zero; var v = new Vector2(0f, -2f);
        float worst = 0f, side = 0f;
        for (float t = dt; t < 4f; t += dt)
        {
            p += v * dt; PatternMotion.Apply(ref surge, ref p, ref v, t, dt);
            if (t > PatternMotion.RampSeconds) worst = Mathf.Max(worst, Mathf.Abs(-p.y - (2f * t + .5f * Mathf.Sin(6.2831853f * .5f * t))));
            side = Mathf.Max(side, Mathf.Abs(p.x));
        }
        Check("surge: the shot rides v t + A sin(w t) along its own heading (off by " + worst.ToString("F3") + " u, sideways " + side.ToString("F3") + ")", worst < .02f && side < 1e-4f);
        // epicycle: a circle of radius A about the straight line
        var epi = new PMotion { kind = MotionKind.Epi, amp = .4f, hz = 1f, a = 1f };
        p = Vector2.zero; v = new Vector2(0f, -3f);
        float rMin = 9f, rMax = 0f;
        for (float t = dt; t < 3f; t += dt)
        {
            p += v * dt; PatternMotion.Apply(ref epi, ref p, ref v, t, dt);
            if (t > PatternMotion.RampSeconds) { float r = (p - new Vector2(0f, -3f * t)).magnitude; rMin = Mathf.Min(rMin, r); rMax = Mathf.Max(rMax, r); }
        }
        Check("epicycle: the shot circles its straight line at radius " + rMin.ToString("F3") + ".." + rMax.ToString("F3") + " u (.4): a trochoid", rMin > .39f && rMax < .41f && Mathf.Abs(v.y + 3f) < 1e-4f);
        // Lissajous: x = A sin(w t + phi), y = A b sin(a w t)
        var lis = new PMotion { kind = MotionKind.Lissa, amp = .6f, hz = .5f, a = 2f, b = .5f };
        p = Vector2.zero; v = new Vector2(0f, -3f);
        float ex = 0f, ey = 0f;
        for (float t = dt; t < 4f; t += dt)
        {
            p += v * dt; PatternMotion.Apply(ref lis, ref p, ref v, t, dt);
            if (t <= PatternMotion.RampSeconds) continue;
            float w = 6.2831853f * .5f * t;
            ex = Mathf.Max(ex, Mathf.Abs(p.x - .6f * Mathf.Sin(w))); ey = Mathf.Max(ey, Mathf.Abs(p.y + 3f * t - .3f * Mathf.Sin(2f * w)));
        }
        Check("Lissajous: offset (A sin wt, A b sin 2wt) about its line (off by " + ex.ToString("F3") + ", " + ey.ToString("F3") + " u)", ex < .01f && ey < .01f);
        // fork: the heading snaps +a at the delay and +b a little later; the speed never changes
        var fork = new PMotion { kind = MotionKind.Fork, a = 20f, b = -10f, delay = .5f, sec = .5f };
        p = Vector2.zero; v = new Vector2(0f, -3f);
        float hEarly = 0f, hMid = 0f;
        for (float t = dt; t < 2f; t += dt)
        {
            p += v * dt; PatternMotion.Apply(ref fork, ref p, ref v, t, dt);
            float h = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
            if (Mathf.Abs(t - .4f) < dt * .6f) hEarly = h;
            if (Mathf.Abs(t - .8f) < dt * .6f) hMid = h;
        }
        float hEnd = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        Check("fork: straight (" + hEarly.ToString("F0") + "), +20 deg at .5 s (" + hMid.ToString("F0") + "), -10 deg at 1 s (" + hEnd.ToString("F0") + "), speed kept",
              Mathf.Abs(hEarly + 90f) < .01f && Mathf.Abs(hMid + 70f) < .01f && Mathf.Abs(hEnd + 80f) < .01f && Mathf.Abs(v.magnitude - 3f) < 1e-3f);

        // the golden angle: a phyllotaxis head never repeats a heading; consecutive seeds are 137.5 deg apart
        float g = BossPatternRunner.GoldenDeg;
        var seen = new HashSet<int>();
        for (int n = 0; n < 144; n++) seen.Add(Mathf.RoundToInt(Mathf.Repeat(n * g, 360f) * 10f));
        Check("golden angle " + g + " deg = 360 / phi^2: 144 seeds, " + seen.Count + " distinct headings", Mathf.Abs(g - 360f / (1.6180339f * 1.6180339f)) < .01f && seen.Count >= 140);

        // mirror symmetry: a helix and a hook fire the same shots left and right of straight down (a ship in the middle, a lane
        // that cannot matter: the stage's safe lane is checked in Fairness)
        foreach (var kind in new[] { StreamKind.Helix, StreamKind.Hook })
        {
            var st = new PatternStream { kind = kind, parts = new[] { 0 }, duration = 1.2f, interval = .3f, count = 2, angle = 30f, spread = 20f, period = 2f, speed = 3f, turnDeg = 40f, turnSeconds = 1f, holdSeconds = .2f };
            var sim = new PatternSim { cap = 256 };
            sim.zoneTop = sim.zoneBottom = -30f;      // no ship rows in view: nothing is dropped for the lane
            var runner = new BossPatternRunner();
            runner.Begin(new BossPattern { name = "mirror", streams = new[] { st } }, sim, 1f, 3, 0f);
            float sum = 0f, absSum = 0f; int n = 0;
            for (float t = 0f; t < 1.6f; t += .02f)
            {
                runner.Step(.02f); sim.Advance(.02f);
                for (int i = 0; i < sim.cap; i++) if (sim.shots[i].alive) { sum += sim.shots[i].p.x; absSum += Mathf.Abs(sim.shots[i].p.x); n++; }
            }
            Check(kind + ": mirror-symmetric about straight down (sum of x " + sum.ToString("F3") + " over " + n + " samples, |x| " + absSum.ToString("F1") + ")", n > 20 && absSum > 1f && Mathf.Abs(sum) < 1e-2f * absSum);
        }
    }

    // ---- 9 ----

    static void BeatSync()
    {
        // a Lissajous stream on a 120 bpm clock: volleys on the sixteenth grid, `swell` more shots on each bar line
        var st = new PatternStream { kind = StreamKind.Lissa, parts = new[] { 0 }, duration = 8f, interval = .5f, beats = 2f, count = 2, swell = 2, spread = 20f, amp = .3f, speed = 3f };
        var sim = new PatternSim { cap = 256 };
        sim.zoneTop = sim.zoneBottom = -30f;
        var music = new Beat { now = 0 };
        var runner = new BossPatternRunner();
        runner.Begin(new BossPattern { name = "beat", streams = new[] { st } }, sim, 1f, 3, 0f, music, new BeatTuning { beatsScale = 1f });
        runner.StartOnBeat(0);
        bool grid = true; int volleys = 0, bars = 0, off = 0, last = 0;
        int downShots = 0, offShots = 0;
        for (int f = 0; f < 4 * 60 * 4; f++)
        {
            music.now = f / 60.0 / music.SecondsPerBeat;
            int before = runner.Emissions, firedBefore = sim.fires;
            runner.Step(1f / 60f, 1f / 60f);
            if (runner.Emissions == before) continue;
            volleys++;
            double b = runner.LastScheduledBeat;
            grid &= System.Math.Abs(b / BossPatternRunner.GridBeats - System.Math.Round(b / BossPatternRunner.GridBeats)) < 1e-6 && runner.LastEmitLateBeats < .1;
            last = sim.fires - firedBefore;
            if (System.Math.Abs(b % 4) < 1e-6) { bars++; downShots += last; } else { off++; offShots += last; }
        }
        float perDown = bars > 0 ? downShots / (float)bars : 0f, perOff = off > 0 ? offShots / (float)off : 0f;
        Check("beat: " + volleys + " volleys, every one on the sixteenth grid; " + bars + " on a bar line carry " + perDown.ToString("F1") + " shots, the " + off + " others " + perOff.ToString("F1") + " (the density swells on the downbeat)",
              grid && volleys >= 6 && bars >= 2 && off >= 4 && Mathf.Abs(perDown - 4f) < 1e-3f && Mathf.Abs(perOff - 2f) < 1e-3f);

        // barTurn: a hook's claws swing to one side on bar 1 and back through the middle on bar 2 (timed fallback: 2 s bars)
        var hook = new PatternStream { kind = StreamKind.Hook, parts = new[] { 0 }, duration = 8f, interval = 2f, count = 1, angle = 20f, speed = 3f, turnDeg = 0f, holdSeconds = 9f, barTurn = 15f };
        var sim2 = new PatternSim { cap = 64 };
        sim2.zoneTop = sim2.zoneBottom = -30f;
        var r2 = new BossPatternRunner();
        r2.Begin(new BossPattern { name = "turn", streams = new[] { hook } }, sim2, 1f, 3, 0f);
        var means = new List<float>();
        for (float t = 0f; t < 7.9f; t += .02f)
        {
            int before = sim2.fires;
            r2.Step(.02f);
            if (sim2.fires > before)
            {
                float sum = 0f; int n = 0;
                for (int i = 0; i < sim2.cap; i++) if (sim2.shots[i].alive && sim2.shots[i].age <= 0f) { sum += Mathf.Atan2(sim2.shots[i].v.y, sim2.shots[i].v.x) * Mathf.Rad2Deg; n++; }
                if (n > 0) means.Add(sum / n);
            }
            sim2.Advance(.02f);
        }
        Check("bar turn: the claws' centre line swings bar by bar (" + string.Join(", ", means.ConvertAll(m => m.ToString("F0"))) + " deg: centre, +15, centre, -15)",
              means.Count == 4 && Mathf.Abs(means[0] + 90f) < .5f && Mathf.Abs(means[1] + 75f) < .5f && Mathf.Abs(means[2] + 90f) < .5f && Mathf.Abs(means[3] + 105f) < .5f);
    }

    // ---- 10 ----

    // ---- 11 ----

    static string Fingerprint(PatternStream st) =>
        st.kind + "|" + string.Join("+", st.emitters) + "|" + st.count + "|" + st.burst + "|" + st.petals + "|" + st.amp + "|" + st.spread + "|" + st.gain + "|" + st.rotStep + "|" + st.speed + "|" + st.interval + "|" + st.beats + "|" + st.art;

    static void Geometry()
    {
        var prints = new Dictionary<string, string>();
        var kindsBy = new Dictionary<StreamKind, int>();
        bool unique = true; string clash = "";
        for (int w = 0; w < 7; w++)
        {
            var sig = BossCatalog.ForWorld(w).signatures;
            var geo = new List<string>();
            foreach (var a in sig)
                foreach (var st in a.pattern.streams)
                {
                    if (!BossPatternRunner.IsGeometry(st.kind)) continue;
                    geo.Add(a.name + " (" + st.kind + ", phase " + a.minPhase + ")");
                    kindsBy[st.kind] = kindsBy.TryGetValue(st.kind, out int n) ? n + 1 : 1;
                    string f = Fingerprint(st);
                    if (prints.TryGetValue(f, out string other)) { unique = false; clash += " " + Names[w] + "/" + a.name + " = " + other; }
                    else prints[f] = Names[w] + "/" + a.name;
                }
            Check(Names[w] + ": at least two geometric waves in its rotation (" + string.Join(", ", geo) + ")", geo.Count >= 2);
        }
        Check("no two geometric waves share their numbers (" + prints.Count + " waves)" + clash, unique);
        bool spread = true; string uses = "";
        for (var k = StreamKind.FiboRing; k <= StreamKind.LogSpiral; k++) { int n = kindsBy.TryGetValue(k, out int c) ? c : 0; uses += " " + k + " x" + n; spread &= n >= 1; }
        Check("every geometry kind has a boss:" + uses, spread);

        // the sequences
        var fib = new int[8];
        for (int n = 0; n < 8; n++) fib[n] = BossPatternRunner.Fibonacci(n);
        Check("Fibonacci: " + string.Join(", ", fib), string.Join(",", fib) == "1,1,2,3,5,8,13,21");
        var fact = new int[5]; var dbl = new int[6];
        for (int n = 0; n < 5; n++) fact[n] = BossPatternRunner.GrowthCapped(n, 0f, 12);
        for (int n = 0; n < 6; n++) dbl[n] = BossPatternRunner.GrowthCapped(n, 2f, 16);
        Check("factorial capped at 12: " + string.Join(", ", fact) + "; doubling capped at 16: " + string.Join(", ", dbl),
              string.Join(",", fact) == "1,2,6,12,12" && string.Join(",", dbl) == "1,2,4,8,16,16");
        bool gould = true;
        for (int r = 0; r < 16; r++)
        {
            int odd = 0, pop = 0;
            for (int j = 0; j <= r; j++) if (BossPatternRunner.PascalOdd(r, j)) odd++;
            for (int b = r; b > 0; b >>= 1) pop += b & 1;
            long c = 1; bool same = true;
            for (int j = 0; j <= r; j++) { same &= BossPatternRunner.PascalOdd(r, j) == ((c & 1) == 1); c = c * (r - j) / (j + 1); }
            gould &= odd == (1 << pop) && same;
        }
        Check("Sierpinski: a row's odd binomials are C(r, j) mod 2 and number 2^popcount(r) (Gould's sequence), rows 0-15", gould);
        bool prime = true;
        foreach (int p in BossPatternRunner.Primes) for (int d = 2; d * d <= p; d++) prime &= p % d != 0;
        Check("the prime table is primes, in order, none skipped (" + BossPatternRunner.Primes.Length + ")", prime && BossPatternRunner.Primes[0] == 2 && BossPatternRunner.Primes.Length == 30 && BossPatternRunner.Primes[29] == 113);

        // a factorial / Fibonacci volley never floods: the runner's own count for the largest term on a free stage
        int most = 0;
        for (int w = 0; w < 7; w++)
            foreach (var a in BossCatalog.ForWorld(w).signatures)
                foreach (var st in a.pattern.streams)
                {
                    if (st.kind != StreamKind.Factorial && st.kind != StreamKind.FiboRing) continue;
                    int cap = st.kind == StreamKind.Factorial ? st.burst : BossPatternRunner.Fibonacci(st.count - 1);
                    most = Mathf.Max(most, cap);
                }
        Check("the biggest growing volley is " + most + " shots (<= 16): factorial and Fibonacci growth is capped", most > 0 && most <= 16);
    }

    static void Depth()
    {
        // the projection: a hoop leaned 60 deg, seen from 7 u -- its near side wider and nearer the camera than its far side
        var near = PatternMotion.Project(new Vector3(0f, 0f, 1f), 1f, 0f, 60f, 7f, out float zNear);
        var far = PatternMotion.Project(new Vector3(0f, 0f, -1f), 1f, 0f, 60f, 7f, out float zFar);
        var side = PatternMotion.Project(new Vector3(1f, 0f, 0f), 1f, 0f, 60f, 7f, out float zSide);
        Check("projection: a leaned hoop's near point is drawn " + near.magnitude.ToString("F2") + " u from its centre (depth " + zNear.ToString("F2") + "), its far point " + far.magnitude.ToString("F2") + " u (depth " + zFar.ToString("F2") + "), its side point 1 u across (depth 0): perspective, bounded",
              near.y < 0f && far.y > 0f && near.magnitude > far.magnitude * 1.1f && zNear > .4f && zFar < -.4f && Mathf.Abs(zSide) < 1e-4f && Mathf.Abs(side.x - 1f) < 1e-4f
              && near.magnitude <= PatternMotion.MaxNear + 1e-4f && far.magnitude >= PatternMotion.MinFar * Mathf.Sin(60f * Mathf.Deg2Rad) - 1e-4f);
        // without perspective a turning hoop's point stays on its ellipse (R across, R sin(lean) high)
        var hoop = new PMotion { kind = MotionKind.Spin3D, p0 = new Vector3(1f, 0f, 0f), amp = .8f, spin = 120f, tilt = 30f };
        var hp = Vector2.zero; var hv = new Vector2(0f, -2f);
        float worstEllipse = 0f, zMin = 9f, zMax = -9f;
        for (float t = .01f; t < 4f; t += .01f)
        {
            hp += hv * .01f; PatternMotion.Apply(ref hoop, ref hp, ref hv, t, .01f);
            if (t <= PatternMotion.RampSeconds) continue;
            float ox = hp.x / .8f, oy = (hp.y + 2f * t) / (.8f * Mathf.Sin(30f * Mathf.Deg2Rad));
            worstEllipse = Mathf.Max(worstEllipse, Mathf.Abs(ox * ox + oy * oy - 1f));
            zMin = Mathf.Min(zMin, hoop.z); zMax = Mathf.Max(zMax, hoop.z);
        }
        Check("hoop: a point of a turning, leaned hoop rides its ellipse round the falling centre (off by " + worstEllipse.ToString("F4") + "), its depth swinging " + zMin.ToString("F2") + ".." + zMax.ToString("F2"),
              worstEllipse < 2e-3f && zMin < -.7f && zMax > .7f && Mathf.Abs(hv.y + 2f) < 1e-5f);
        // the trefoil closes: a lap later the shot is back at the same place on its knot
        var knot = new PMotion { kind = MotionKind.Knot3D, amp = .6f, hz = .5f, tilt = 20f, persp = 6f };
        var kp = Vector2.zero; var kv = new Vector2(0f, -2f);
        Vector2 at1 = Vector2.zero, at3 = Vector2.zero; float reach = 0f;
        for (int f = 1; f <= 300; f++)
        {
            float t = f * .01f;
            kp += kv * .01f; PatternMotion.Apply(ref knot, ref kp, ref kv, t, .01f);
            var off = kp + new Vector2(0f, 2f * t);
            reach = Mathf.Max(reach, off.magnitude);
            if (f == 100) at1 = off;
            if (f == 300) at3 = off;
        }
        Check("knot: the trefoil is a closed curve (a lap later the shot is " + (at1 - at3).magnitude.ToString("F4") + " u from where it was), never further than its radius x the near limit (" + reach.ToString("F2") + " u)",
              (at1 - at3).magnitude < 2e-3f && reach > .3f && reach <= .6f * PatternMotion.MaxNear + 1e-3f);

        var boss = BossCatalog.ForWorld(1);
        var pool = new BossProjectilePool(8, 2);
        bool was = BossShotDepth.Enabled;
        var look = BossShotDepth.Look;
        try
        {
            BossShotDepth.Enabled = true;
            BossShotDepth.Look = BossShotLook.Flat2D;
            var ps = new PShot { style = BossShotStyle.Shard, rail = BossRailMode.Pass,
                                 motion = new PMotion { kind = MotionKind.Spin3D, p0 = new Vector3(1f, 0f, 0f), amp = .8f, spin = 150f, tilt = 20f, persp = 7f } };
            var s = pool.FireShot(boss, new Vector3(0f, 3f, 0f), new Vector2(0f, -2f), ref ps, false);
            var col = s.Hitbox.GetComponent<CircleCollider2D>();
            var art = s.GetComponent<SpriteRenderer>();
            float size = BossConfig.ShotWorldSizeFor(boss, BossShotStyle.Shard);
            bool launchFlat = Mathf.Abs(s.transform.lossyScale.x - size) < 1e-5f;
            float worstHit = 0f, minScale = 9f, maxScale = 0f, pathErr = 0f, orderErr = 0f, dimmest = 1f;
            bool follows = true;
            int children = s.transform.childCount;
            for (int f = 1; f <= 150; f++)
            {
                pool.Step(1f / 60f);
                if (!s.Active) break;
                float t = f / 60f, scale = s.transform.lossyScale.x / size;
                worstHit = Mathf.Max(worstHit, Mathf.Abs(col.radius * s.transform.lossyScale.x - BossConfig.ShardHitRadius));
                minScale = Mathf.Min(minScale, scale); maxScale = Mathf.Max(maxScale, scale);
                follows &= Mathf.Abs(scale - BossShotDepth.Scale(s.Depth)) < 1e-4f;
                orderErr = Mathf.Max(orderErr, Mathf.Abs(s.transform.position.z - BossShotDepth.ZOffset(s.Depth)));
                dimmest = Mathf.Min(dimmest, art.color.r);
                follows &= art.color.a == 1f;
                if (t > PatternMotion.RampSeconds + .02f)
                {
                    var want = new Vector2(0f, 3f - 2f * t) + PatternMotion.Project(new Vector3(1f, 0f, 0f), .8f, 150f * t, 20f, 7f, out _);
                    pathErr = Mathf.Max(pathErr, ((Vector2)s.transform.position - want).magnitude);
                }
            }
            Check("depth: a 3D formation's shot IS its projected position (off by " + pathErr.ToString("F4") + " u), its hit circle the style's world radius at every depth (worst error " + worstHit.ToString("E1") + " u)",
                  s.Deep && pathErr < 2e-3f && worstHit < 1e-5f && Mathf.Abs(s.Radius - BossConfig.ShardHitRadius) < 1e-6f);
            Check("depth: the flat sprite leaves at its authored size and is drawn x" + minScale.ToString("F2") + ".." + maxScale.ToString("F2") + " after (never under 1: the hit circle is never larger than the art shows; never over " + BossShotDepth.NearScale + "), following its depth",
                  launchFlat && follows && minScale >= 1f - 1e-4f && minScale < 1.04f && maxScale > 1.2f && maxScale <= BossShotDepth.NearScale + 1e-4f);
            Check("depth: the near side is drawn in front (z off by " + orderErr.ToString("E1") + "), the far side a touch darker (" + dimmest.ToString("F2") + ") and never transparent",
                  orderErr < 1e-5f && dimmest < .9f && dimmest >= 1f - BossShotDepth.FarDim - 1e-4f);
            // every other shot is untouched; and the switch turns it off
            var ps2 = new PShot { style = BossShotStyle.Bolt, rail = BossRailMode.Pass, motion = new PMotion { kind = MotionKind.Sway, amp = .5f, hz = .5f } };
            var weave = pool.FireShot(boss, new Vector3(-1f, 3f, 0f), new Vector2(0f, -2f), ref ps2, false);
            var legacy = pool.Fire(boss, BossShotStyle.Bolt, new Vector3(1f, 3f, 0f), Vector2.down);
            pool.Step(.3f);
            BossShotDepth.Enabled = false;
            var off3 = pool.FireShot(boss, new Vector3(0f, 2f, 0f), new Vector2(0f, -2f), ref ps, false);
            pool.Step(.3f); pool.Step(.3f);
            float bolt = BossConfig.ShotWorldSizeFor(boss, BossShotStyle.Bolt);
            Check("depth: a shot that is not in a 3D formation (a weave, a legacy volley) is drawn exactly as before (and a formation's shot has no shadow or renderer they lack), and BossShotDepth.Enabled = false flattens the formations too",
                  !weave.Deep && !legacy.Deep && Mathf.Abs(weave.transform.lossyScale.x - bolt) < 1e-5f && Mathf.Abs(legacy.transform.lossyScale.x - bolt) < 1e-5f
                  && weave.transform.position.z == 0f && s.transform.childCount == children && children == legacy.transform.childCount
                  && s.GetComponentsInChildren<SpriteRenderer>(true).Length == legacy.GetComponentsInChildren<SpriteRenderer>(true).Length && !off3.Deep && Mathf.Abs(off3.transform.lossyScale.x - size) < 1e-5f);
        }
        finally { BossShotDepth.Enabled = was; BossShotDepth.Look = look; pool.Dispose(); }
        LitLook();
    }

    // The lit 3D look (BossShotDepth.Look = Lit3D, the default): every pattern shot rises, lands and casts a ground
    // shadow. The gameplay is the flat look's: same path, same hit circle.
    static void LitLook()
    {
        var boss = BossCatalog.ForWorld(1);
        var pool = new BossProjectilePool(8, 2);
        bool was = BossShotDepth.Enabled;
        var look = BossShotDepth.Look;
        try
        {
            Check("the default look is the lit 3D one (the flat 2D look is the switch's other side)", look == BossShotLook.Lit3D);
            BossShotDepth.Enabled = true;
            BossShotDepth.Look = BossShotLook.Lit3D;
            var ps = new PShot { style = BossShotStyle.Shard, rail = BossRailMode.Pass };
            var s = pool.FireShot(boss, new Vector3(0f, 3f, 0f), new Vector2(0f, -2f), ref ps, false);
            var col = s.Hitbox.GetComponent<CircleCollider2D>();
            float size = BossConfig.ShotWorldSizeFor(boss, BossShotStyle.Shard);
            float worstHit = 0f, maxScale = 0f, maxOff = 0f, pathErr = 0f;
            bool shadowOk = s.Lit && s.Shadow != null && s.Shadow.enabled;
            for (int f = 1; f <= 120 && shadowOk; f++)
            {
                pool.Step(1f / 60f);
                worstHit = Mathf.Max(worstHit, Mathf.Abs(col.radius * s.transform.lossyScale.x - BossConfig.ShardHitRadius));
                maxScale = Mathf.Max(maxScale, s.transform.lossyScale.x / size);
                var off = (Vector2)(s.Shadow.transform.position - s.transform.position);
                maxOff = Mathf.Max(maxOff, off.magnitude);
                shadowOk &= s.Shadow.sortingOrder < HostileGlow.SortBehindShots && s.Shadow.GetComponent<Collider2D>() == null && off.y < 0f && s.Shadow.color.a <= BossShotDepth.ShadowAlpha + 1e-4f;
                pathErr = Mathf.Max(pathErr, Mathf.Abs(s.transform.position.x) + Mathf.Abs(s.transform.position.y - (3f - 2f * f / 60f)));
            }
            Check("Lit3D look (switchable): a pattern shot rises and lands (drawn up to x" + maxScale.ToString("F2") + "), casts a soft shadow beside it (up to " + maxOff.ToString("F2") + " u, no collider, behind every shot), on the same flat path (off by " + pathErr.ToString("F4") + " u) with the same hit circle (worst error " + worstHit.ToString("E1") + " u)",
                  shadowOk && maxScale > 1.1f && maxScale <= BossShotDepth.MaxScale + 1e-4f && maxOff > .1f && maxOff < 1f && pathErr < 1e-3f && worstHit < 1e-5f);
            // back to the flat look: the same pooled shot, relaunched, is flat again and its shadow is off
            pool.RecycleAll();
            BossShotDepth.Look = BossShotLook.Flat2D;
            var again = pool.FireShot(boss, new Vector3(0f, 3f, 0f), new Vector2(0f, -2f), ref ps, false);
            pool.Step(.2f);
            Check("... and switching back to Flat2D relaunches the same shot flat, its shadow off",
                  ReferenceEquals(again, s) && !again.Lit && !again.Deep && !again.Shadow.enabled && Mathf.Abs(again.transform.lossyScale.x - size) < 1e-5f);
        }
        finally { BossShotDepth.Enabled = was; BossShotDepth.Look = look; pool.Dispose(); }
    }

    // ---- 6 ----

    sealed class Beat : IBeatSource
    {
        public double now;
        public bool Active => true;
        public double BeatNow => now;
        public double SecondsPerBeat => .5;
        public int BeatsPerBar => 4;
        public int DownbeatBeat => 0;
    }

    static void Specials()
    {
        for (int w = 0; w < 7; w++)
        {
            var boss = BossCatalog.ForWorld(w);
            var music = new Beat();
            // without the library: the specials as before
            var plain = new BossSpecials(boss, w);
            var with = new BossSpecials(boss, w, true);
            Check(Names[w] + ": BossSpecials built without the library has no signature (" + plain.SignatureCount + "), with it " + with.SignatureCount, plain.SignatureCount == 0 && with.SignatureCount == BossSignatureTables.PerBoss);
            plain.Begin(music, 0); with.Begin(music, 0);
            var firedWith = new List<string>(); var firedPlain = new List<string>();
            var landed = new List<double>();
            for (double beat = 0; beat < 4.0 * 4 * 60; beat += .25)
            {
                music.now = beat;
                float progress = Mathf.Min(1f, (float)(beat / (4.0 * 4 * 60)));
                var a = plain.Due(music, .02f, progress);
                if (a != null) { firedPlain.Add(a.name); plain.Done(); }
                var b = with.Due(music, .02f, progress);
                if (b != null) { firedWith.Add((b.signature ? "*" : "") + b.name); landed.Add(with.LastLanding); with.Done(); }
            }
            var specialsOnly = firedWith.FindAll(n => !n.StartsWith("*")).ConvertAll(n => n);
            bool same = specialsOnly.Count >= firedPlain.Count - 1;
            for (int i = 0; same && i < System.Math.Min(specialsOnly.Count, firedPlain.Count); i++) same &= specialsOnly[i] == firedPlain[i];
            int sigs = firedWith.FindAll(n => n.StartsWith("*")).Count;
            Check(Names[w] + ": the specials fire the same order with the library (" + firedPlain.Count + " vs " + specialsOnly.Count + "), and " + sigs + " signature patterns come between them", same && sigs >= 3);
            // full guns blazing: the first signature pattern lands OpenerBars bars in, on a bar line, before the first special
            var opener = new BossSpecials(boss, w, true);
            var m2 = new Beat();
            opener.Begin(m2, 0);
            double firstSig = double.NaN;
            for (double beat = 0; beat < 4.0 * 8 && double.IsNaN(firstSig); beat += .25)
            {
                m2.now = beat;
                var a = opener.Due(m2, .02f, 0f);
                if (a != null) { if (a.signature) firstSig = opener.LastLanding; opener.Done(); }
            }
            Check(Names[w] + ": the first signature pattern lands " + BossSpecials.OpenerBars + " bars into the fight (beat " + firstSig + "), on a bar line, its hold " + BossSpecials.SignatureHoldBeats + " beats",
                  firstSig == BossSpecials.OpenerBars * 4 && BossSpecials.OpenerBars * 4 * m2.SecondsPerBeat <= 8.0 && BossSpecials.SignatureHoldBeats <= BossSpecials.HoldBeats);
        }
    }
}
