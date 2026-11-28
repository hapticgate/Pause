using System.Collections.Generic;
using UnityEngine;

// THE BOSS SIGNATURE BULLET PATTERNS (BossSignatureTables, ShotMotion, BossSignatureTuning, BossTrigPatterns): five patterns a boss,
// IN ADDITION to its own rotation.
//
//   1  assignment  every boss has 5 signature patterns (two from phase 1, two more at phase 2, the last at phase 3), built from the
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
//   10 depth       the 3D feel is drawing only: the hit circle keeps its world radius at every height, the shadow is no hitbox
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
    const int Kinds = 16;   // 9 signature + 7 trig stream kinds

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
            bool phased = ok, news = ok, resolved = ok, major = ok, quick = ok;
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
                    }
                }
            Check(Names[w] + ": " + BossSignatureTables.PerBoss + " signature patterns (" + (ok ? string.Join(", ", System.Array.ConvertAll(sig, a => a.name)) : "none") + "), phases 1 1 2 2 3, all signature / trig stream kinds, muzzles resolved, telegraphs on, tells .3-1 s, a pose each",
                  ok && phased && news && resolved && major && quick);
            Check(Names[w] + ": its set of patterns is its own (no other boss fires the same streams from the same parts)", ok && sets.Add(set));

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

    static void Depth()
    {
        var boss = BossCatalog.ForWorld(1);
        var pool = new BossProjectilePool(8, 2);
        bool was = BossShotDepth.Enabled;
        try
        {
            BossShotDepth.Enabled = true;
            var ps = new PShot { style = BossShotStyle.Shard, rail = BossRailMode.Pass, depth = .9f, depthHz = .8f };
            var s = pool.FireShot(boss, new Vector3(0f, 3f, 0f), new Vector2(0f, -2f), ref ps, false);
            var col = s.Hitbox.GetComponent<CircleCollider2D>();
            float size = BossConfig.ShotWorldSizeFor(boss, BossShotStyle.Shard);
            bool launchFlat = Mathf.Abs(s.transform.lossyScale.x - size) < 1e-5f;
            float worstHit = 0f, minScale = 9f, maxScale = 0f, maxOff = 0f, minOff = 9f, pathErr = 0f; bool shadowOk = s.Shadow != null && s.Shadow.enabled;
            float sAlpha = 0f;
            for (int f = 1; f <= 150; f++)
            {
                pool.Step(1f / 60f);
                if (!s.Active) break;
                float scale = s.transform.lossyScale.x;
                worstHit = Mathf.Max(worstHit, Mathf.Abs(col.radius * scale - BossConfig.ShardHitRadius));
                minScale = Mathf.Min(minScale, scale / size); maxScale = Mathf.Max(maxScale, scale / size);
                var off = (Vector2)(s.Shadow.transform.position - s.transform.position);
                maxOff = Mathf.Max(maxOff, off.magnitude); minOff = Mathf.Min(minOff, off.magnitude);
                sAlpha = Mathf.Max(sAlpha, s.Shadow.color.a);
                shadowOk &= s.Shadow.sortingOrder < HostileGlow.SortBehindShots && s.Shadow.GetComponent<Collider2D>() == null && off.y < 0f;
                pathErr = Mathf.Max(pathErr, Mathf.Abs(s.transform.position.x) + Mathf.Abs(s.transform.position.y - (3f - 2f * f / 60f)));
            }
            Check("depth: a pattern shot leaves at its authored size, then is drawn x" + minScale.ToString("F2") + ".." + maxScale.ToString("F2") + " (perspective), on its flat 2D path (off by " + pathErr.ToString("F4") + " u)",
                  launchFlat && s.Deep && minScale >= BossShotDepth.MinScale - 1e-4f && maxScale <= BossShotDepth.MaxScale + 1e-4f && maxScale > 1.1f && minScale < .99f && pathErr < 1e-3f);
            Check("depth: the hit circle keeps its world radius at every height (worst error " + worstHit.ToString("E1") + " u)", worstHit < 1e-5f && Mathf.Abs(s.Radius - BossConfig.ShardHitRadius) < 1e-6f);
            Check("depth: the shadow is a dark soft blob under and beside the shot (" + minOff.ToString("F2") + ".." + maxOff.ToString("F2") + " u away, alpha <= " + sAlpha.ToString("F2") + "), behind every shot, with no collider",
                  shadowOk && maxOff > .15f && maxOff < 1f && sAlpha <= BossShotDepth.ShadowAlpha + 1e-4f && sAlpha < .5f);
            // a legacy volley stays flat, and the switch turns the feel off
            var flat = pool.Fire(boss, BossShotStyle.Bolt, new Vector3(1f, 3f, 0f), Vector2.down);
            pool.Step(.2f);
            BossShotDepth.Enabled = false;
            var ps2 = new PShot { style = BossShotStyle.Bolt, rail = BossRailMode.Pass };
            var plain = pool.FireShot(boss, new Vector3(-1f, 3f, 0f), new Vector2(0f, -2f), ref ps2, false);
            pool.Step(.2f);
            float bolt = BossConfig.ShotWorldSizeFor(boss, BossShotStyle.Bolt);
            Check("depth: a legacy volley shot is drawn flat (no shadow), and BossShotDepth.Enabled = false turns it off for pattern shots too",
                  !flat.Deep && !flat.Shadow.enabled && Mathf.Abs(flat.transform.lossyScale.x - bolt) < 1e-5f && !plain.Deep && !plain.Shadow.enabled && Mathf.Abs(plain.transform.lossyScale.x - bolt) < 1e-5f);
            Check("depth: rise and land -- height 0 at the muzzle, " + BossShotDepth.Launch01(BossShotDepth.RiseSeconds).ToString("F2") + " at its top, 0 again " + (BossShotDepth.RiseSeconds + BossShotDepth.LandSeconds) + " s on, well before the ship's rows",
                  BossShotDepth.Launch01(0f) == 0f && BossShotDepth.Launch01(BossShotDepth.RiseSeconds) > .95f && BossShotDepth.Launch01(BossShotDepth.RiseSeconds + BossShotDepth.LandSeconds) < 1e-4f && BossShotDepth.RiseSeconds + BossShotDepth.LandSeconds < 1.2f);
        }
        finally { BossShotDepth.Enabled = was; pool.Dispose(); }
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
