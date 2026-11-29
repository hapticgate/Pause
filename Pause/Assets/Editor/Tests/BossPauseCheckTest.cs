using System.Collections.Generic;
using UnityEngine;

// THE PAUSE CHECK (BossPauseCheck, docs/boss-rhythm-patterns.md): each boss's one sealed wall -- the deliberate exception to "every
// pattern can be dodged without a pause". Per boss, on a phone, a tall phone and a wide screen:
//
//   1  sealed    the wall has no gap a ship fits, rail to rail, and the survivable-path solver (a ship at top speed, knowing
//                everything) finds NO way through it by flying: it is a real pause check
//   2  warning   at least BossPauseCheck.MinWarning seconds from the start of the tell until the wall moves; its line and its weak
//                spot are marked from the first frame; it hangs (all but still) before it falls
//   3  pause     a pause gets through: frozen with the wall in the ship's rows, there is room above it to blink to, and the ship
//                is never touched
//   4  gun       basic-gun fire opens a gap in time: ONE drone bullet fired straight up while the wall hangs takes a shot and its
//                two neighbours, the hole is wider than the ship, and the ship flies through it untouched
//   5  no pause  with 0 pauses and no gun the weak spot crumbles before the wall moves (and the moment the last pause is spent
//                while it falls): a ship that walks to the marked weak spot is never touched -- there is always a way out
//   6  schedule  BossSpecials lands it on a bar line in a signature pattern's place, at most once a phase, never as the opener,
//                on the first landing after the song turns into a drop when there is one; BossPauseCheck.Enabled = false: never
//   7  pool      the real boss's pooled shots carry their place in the wall, a player projectile's sweep (HostileShots) shoots
//                one down, and the actor's host calls see it gone and end its neighbours
//   8  encounter THE BOT, BY DESIGN: the dodge bot (no pauses, no gun) flies the real BossEncounter on the real song with the
//                signature library on. The boss does launch its wall; with no pause in hand the weak spot crumbles (two shots a
//                wall) and the hits the bot takes from wall shots are logged; told the player HAS a pause the wall stays whole.
//                (The other bot suites fly with the signature library off or on the timed rotation: they never meet the wall,
//                and their checks are untouched.)
public static class BossPauseCheckTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PAUSECHECK] PASS  " : "[PAUSECHECK] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static readonly string[] Names = { "Space", "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };
    static readonly (int w, int h)[] Screens = { (1080, 1920), (1080, 2520), (2400, 1080) };
    const float Dt = .02f;
    const float ShipY = -3.2f;
    const float ShipSpeed = 7f;        // the ship's top speed (DodgeBot.Speed): the solver's
    const float WalkSpeed = 3.5f;      // half of it: the ship that walks to a hole
    const float BulletSpeed = 9f, BulletRadius = .09f;   // FloatieTuning.BulletSpeed / BulletRadius (asserted in Pool)

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            for (int w = 0; w < 7; w++) Boss(w);
            Schedule();
            Pool();
            Encounter();
        }
        finally { BossPauseCheck.Enabled = true; BossPatternScaling.LoopFactor = 1f; BossActor.CanPauseOverride = null; }
        Debug.Log("[PAUSECHECK] failures: " + fails);
        return fails;
    }

    static PatternSim Stage(int sw, int sh)
    {
        var sim = new PatternSim { cap = 256 };
        sim.FitLane(sw, sh);
        return sim;
    }

    // One wall on the sim: the tell (the ship may already move), then the pattern and its tail. `each(t, runner)` runs after every
    // step with t = seconds since the wall left the boss (negative during the tell); it may move the ship or end shots.
    sealed class Run1
    {
        public BossPatternRunner runner = new BossPatternRunner();
        public PatternSim sim;
        public Vector2 ship;
        public float worst = 99f;     // least clearance between the hull and any shot (negative: a hit)
        public float wallY = 99f;     // the wall's line now (its lowest live shot)
        public float maxHangSpeed;    // the fastest wall shot while it hangs
        public float formed = -1f;    // when every shot had reached the line
    }

    static Run1 Play(BossAttack wall, PatternSim sim, float startX, bool canPause, System.Action<float, Run1> each, float seconds = 6.5f)
    {
        var r = new Run1 { sim = sim, ship = new Vector2(startX, ShipY) };
        sim.Reset();
        sim.canPause = canPause; sim.broken = 0;
        sim.player = r.ship;
        r.runner.Begin(wall.pattern, sim, 1f, 9, BossPauseCheck.Tell);
        for (float t = -BossPauseCheck.Tell; t < 0f; t += Dt) { each?.Invoke(t, r); sim.player = r.ship; }
        var st = wall.pattern.streams[0];
        for (float t = 0f; t < seconds; t += Dt)
        {
            if (t < wall.pattern.Duration) r.runner.Step(Dt);
            sim.Advance(Dt);
            float fall = r.runner.SealFallSeconds(0);
            r.wallY = 99f;
            bool moving = false;
            for (int i = 0; i < sim.cap; i++)
            {
                if (!sim.shots[i].alive) continue;
                r.wallY = Mathf.Min(r.wallY, sim.shots[i].p.y);
                if (sim.shots[i].turnLeft > 0f) moving = true;
                else if (t < fall - .05f) r.maxHangSpeed = Mathf.Max(r.maxHangSpeed, sim.shots[i].v.magnitude);
            }
            if (!moving && r.formed < 0f && sim.live > 0) r.formed = t + Dt;
            each?.Invoke(t + Dt, r);
            sim.player = r.ship;
            for (int i = 0; i < sim.cap; i++)
            {
                if (!sim.shots[i].alive) continue;
                float d = (sim.shots[i].p - r.ship).magnitude - sim.shots[i].r - PatternSim.ShipRadius;
                if (d < r.worst) r.worst = d;
            }
        }
        return r;
    }

    // The widest room for a ship's hull between the live shots of the wall's row (or between the wall and where the ship's reach
    // ends): under the hull's width = sealed.
    static float WidestHole(PatternSim sim) => WidestHole(sim, out _);

    // ... and where a ship should sit in it (`centre`: its middle, kept inside the ship's reach).
    static float WidestHole(PatternSim sim, out float centre)
    {
        centre = 0f;
        var xs = new List<(float x, float r)>();
        for (int i = 0; i < sim.cap; i++) if (sim.shots[i].alive) xs.Add((sim.shots[i].p.x, sim.shots[i].r));
        if (xs.Count == 0) return 99f;
        xs.Sort((a, b) => a.x.CompareTo(b.x));
        // at either end the hull's own edge can go as far as the ship's reach + its radius
        float lo = -sim.shipHalf - PatternSim.ShipRadius, hi = sim.shipHalf + PatternSim.ShipRadius;
        float best = xs[0].x - xs[0].r - lo;
        centre = -sim.shipHalf;
        float right = hi - (xs[xs.Count - 1].x + xs[xs.Count - 1].r);
        if (right > best) { best = right; centre = sim.shipHalf; }
        for (int i = 1; i < xs.Count; i++)
        {
            float room = xs[i].x - xs[i].r - (xs[i - 1].x + xs[i - 1].r);
            if (room > best) { best = room; centre = Mathf.Clamp((xs[i].x + xs[i - 1].x) * .5f, -sim.shipHalf, sim.shipHalf); }
        }
        return best;
    }

    static void Boss(int w)
    {
        var boss = BossCatalog.ForWorld(w);
        var wall = BossHell.PauseCheckFor(boss, w);
        var st = wall != null && wall.pattern != null ? wall.pattern.streams[0] : null;
        bool has = st != null && BossPauseCheck.Is(wall) && wall.pattern.streams.Length == 1 && st.parts != null && st.parts.Length > 0 && wall.signature && wall.kind == BossAttackKind.Pattern
                && wall.tell >= 0 && wall.tell < BossAnim.Poses && wall.anim < BossAnim.PosesFor(boss) && !BossSpecials.IsFast(wall);
        Check(Names[w] + ": one pause check, \"" + (wall != null ? wall.name : "none") + "\" -- a sealed wall from its own muzzles, with a pose", has);
        if (!has) return;
        float hull = 2f * PatternSim.ShipRadius;
        float r0 = st.style == BossShotStyle.Bolt ? .13f : .12f;

        // ---- 1 sealed, 2 warning ----
        float widest = 0f, leastWarn = 99f, hang = 0f, lateForm = 0f; int marks = 99, shots = 0, off = 0, solved = 0, runs = 0;
        foreach (var (sw, sh) in Screens)
            foreach (float share in new[] { -1f, 0f, .7f })
            {
                var sim = Stage(sw, sh);
                float w0 = 0f; int reach = 1; bool tracking = false;
                var run = Play(wall, sim, share * sim.shipHalf, true, (t, r) =>
                {
                    if (t <= 0f) return;
                    if (r.formed > 0f && r.wallY > sim.zoneBottom - .5f && sim.live > 0) w0 = Mathf.Max(w0, WidestHole(sim));
                    if (!tracking) { sim.TrackBegin(r.ship); tracking = true; }
                    if (reach > 0) reach = sim.TrackStep(Dt, ShipSpeed, 0f);
                });
                widest = Mathf.Max(widest, w0);
                leastWarn = Mathf.Min(leastWarn, BossPauseCheck.Tell + run.runner.SealFallSeconds(0));
                hang = Mathf.Max(hang, run.maxHangSpeed); lateForm = Mathf.Max(lateForm, run.formed);
                marks = Mathf.Min(marks, sim.marks); shots += run.runner.SealShots(0); off += sim.offView;
                if (reach == 0) solved++;
                runs++;
            }
        Check(Names[w] + " / " + wall.name + ": SEALED -- the widest room between its shots is " + widest.ToString("F2") + " u (a hull is " + hull.ToString("F2") + " u) on all 3 screens, and the solver finds no way through by flying in " + solved + " of " + runs + " runs (" + shots + " shots, " + off + " spawned off view)",
              widest < hull - .02f && solved == runs && shots > 0 && off == 0);
        Check(Names[w] + " / " + wall.name + ": WARNING -- " + leastWarn.ToString("F2") + " s from the start of the tell until it moves (>= " + BossPauseCheck.MinWarning + "), its line and weak spot marked (" + marks + " marks), formed by " + lateForm.ToString("F2") + " s and hanging at " + hang.ToString("F2") + " u/s until then; it falls at " + st.speed + " u/s",
              leastWarn >= BossPauseCheck.MinWarning && marks >= 2 && hang <= BossPauseCheck.Creep + .01f && lateForm > 0f && lateForm <= .6f && st.speed >= 2f && st.speed <= 3.5f && BossPauseCheck.Tell <= BossConfig.MaxWindUpSeconds);

        // ---- 3 a pause gets through ----
        float worstPause = 99f, leastRoom = 99f; int blinks = 0;
        foreach (var (sw, sh) in Screens)
            foreach (float share in new[] { -1f, 0f, .7f })
            {
                var sim = Stage(sw, sh);
                bool blinked = false;
                var run = Play(wall, sim, share * sim.shipHalf, true, (t, r) =>
                {
                    // the wall is in the ship's rows, 1.2 u above the ship: the finger lifts (the world is frozen at this instant) and
                    // lands above the wall
                    if (blinked || r.wallY > r.ship.y + 1.2f || r.wallY > 50f) return;
                    float land = Mathf.Min(sim.zoneTop, r.wallY + 1f);
                    leastRoom = Mathf.Min(leastRoom, land - r.wallY - r0 - PatternSim.ShipRadius);
                    r.ship = new Vector2(r.ship.x, land);
                    blinked = true; blinks++;
                });
                worstPause = Mathf.Min(worstPause, run.worst);
            }
        Check(Names[w] + " / " + wall.name + ": A PAUSE gets through -- frozen with the wall 1.2 u above the ship, there is " + leastRoom.ToString("F2") + " u of clear room above the wall inside the ship's rows to blink to, and the ship is never touched (least clearance " + worstPause.ToString("F2") + " u, " + blinks + " blinks)",
              blinks == 9 && leastRoom > .2f && worstPause > .2f);

        // ---- 4 basic-gun fire opens a gap in time ----
        float worstGun = 99f, leastHole = 99f, lateHole = -99f; int holes = 0, gunRuns = 0, lost = 0;
        foreach (var (sw, sh) in Screens)
            foreach (float share in new[] { -1f, -.31f, 0f, .7f, 1f })
            {
                var sim = Stage(sw, sh);
                // one bullet, straight up from the ship, leaving when the drones are readied (FloatieBattery.ReadyWithin: .3 s after the tell)
                bool flying = false, spent = false; Vector2 bullet = Vector2.zero; float holeAt = -1f, target = 0f; int before = 0;
                var run = Play(wall, sim, share * sim.shipHalf, true, (t, r) =>
                {
                    if (!flying && !spent && t >= .3f) { flying = true; bullet = r.ship + new Vector2(0f, .3f); before = sim.live; }
                    if (flying)
                    {
                        bullet.y += BulletSpeed * Dt;
                        for (int i = 0; i < sim.cap && flying; i++)
                        {
                            if (!sim.shots[i].alive || (sim.shots[i].p - bullet).magnitude > sim.shots[i].r + BulletRadius + BulletSpeed * Dt * .5f) continue;
                            sim.shots[i].alive = false; sim.live--;   // HostileShots.ShootDown: the shot and the bullet are both spent
                            flying = false; spent = true;
                        }
                        if (bullet.y > sim.spawnTop) { flying = false; spent = true; lost++; }
                    }
                    else if (spent && holeAt < 0f && sim.live <= before - 2 && sim.live > 0) { holeAt = t; leastHole = Mathf.Min(leastHole, WidestHole(sim, out target)); holes++; }
                    if (holeAt >= 0f) r.ship.x = Mathf.MoveTowards(r.ship.x, target, WalkSpeed * Dt);
                });
                worstGun = Mathf.Min(worstGun, run.worst);
                if (holeAt >= 0f) lateHole = Mathf.Max(lateHole, holeAt - run.runner.SealFallSeconds(0));
                gunRuns++;
            }
        Check(Names[w] + " / " + wall.name + ": THE GUN opens a gap in time -- one drone bullet straight up from the ship (from the edge of its reach too) always meets the wall (" + lost + " missed) and takes a shot and its neighbours: a hole of "
              + leastHole.ToString("F2") + " u at least (a hull is " + hull.ToString("F2") + " u), open " + (-lateHole).ToString("F2") + " s before the wall moves at the latest; the ship flies through it untouched (least clearance " + worstGun.ToString("F2") + " u, " + holes + " of " + gunRuns + " runs)",
              holes == gunRuns && lost == 0 && leastHole > hull + .2f && BossPauseCheck.HoleFor(st.pitch, r0, 3) > 2f * hull && lateHole < -.3f && worstGun > .1f);

        // ---- 5 always a way out with 0 pauses ----
        float worstNone = 99f, worstLate = 99f, farthest = 0f; int crumbled = 0, noneRuns = 0, wholeWithPause = 0;
        foreach (var (sw, sh) in Screens)
            foreach (float share in new[] { -1f, -.5f, 0f, .5f, 1f })
            {
                // no pause from the start: the weak spot is marked in the tell, the ship walks to it, it crumbles before the wall moves
                var sim = Stage(sw, sh);
                var run = Play(wall, sim, share * sim.shipHalf, false, (t, r) => { r.ship.x = Mathf.MoveTowards(r.ship.x, r.runner.SealWeakX(0), WalkSpeed * Dt); });
                worstNone = Mathf.Min(worstNone, run.worst);
                farthest = Mathf.Max(farthest, Mathf.Abs(run.runner.SealWeakX(0) - share * sim.shipHalf));
                if (run.runner.SealCrumbled(0) && sim.broken == BossPauseCheck.WeakShots && Mathf.Abs(run.runner.SealWeakX(0)) <= sim.shipHalf) crumbled++;
                // the last pause spent on something else while the wall is already falling: it crumbles at once
                var sim2 = Stage(sw, sh);
                bool whole = true;
                var late = Play(wall, sim2, share * sim2.shipHalf, true, (t, r) =>
                {
                    if (t > r.runner.SealFallSeconds(0) + .25f) sim2.canPause = false;
                    else if (t > 0f && sim2.broken > 0) whole = false;
                    r.ship.x = Mathf.MoveTowards(r.ship.x, r.runner.SealWeakX(0), WalkSpeed * Dt);
                });
                worstLate = Mathf.Min(worstLate, late.worst);
                if (whole && late.runner.SealCrumbled(0)) wholeWithPause++;
                noneRuns++;
            }
        Check(Names[w] + " / " + wall.name + ": ALWAYS A WAY OUT with 0 pauses and no gun -- the weak spot (marked in the tell, " + farthest.ToString("F2") + " u from the ship at most, inside its reach) crumbles before the wall moves in " + crumbled + " of " + noneRuns
              + " runs; a ship that walks to it at " + WalkSpeed + " u/s is never touched (least clearance " + worstNone.ToString("F2") + " u)",
              crumbled == noneRuns && worstNone > .1f && farthest <= BossPauseCheck.WeakStep + .01f);
        Check(Names[w] + " / " + wall.name + ": with a pause in hand the wall stays whole; the moment the last pause is gone while it falls, the weak spot crumbles (" + wholeWithPause + " of " + noneRuns + " runs) and the ship waiting under it is untouched (least clearance " + worstLate.ToString("F2") + " u)",
              wholeWithPause == noneRuns && worstLate > .1f);

        // loop 20: faster, still sealed, still a way out
        BossPatternScaling.LoopFactor = 20f;
        float loopNone = 99f, loopWarn = 99f; int loopCrumbled = 0, loopRuns = 0;
        foreach (var (sw, sh) in Screens)
            foreach (float share in new[] { -1f, 0f, 1f })
            {
                var sim = Stage(sw, sh);
                var run = Play(wall, sim, share * sim.shipHalf, false, (t, r) => { r.ship.x = Mathf.MoveTowards(r.ship.x, r.runner.SealWeakX(0), WalkSpeed * Dt); });
                loopNone = Mathf.Min(loopNone, run.worst);
                loopWarn = Mathf.Min(loopWarn, BossPauseCheck.Tell + run.runner.SealFallSeconds(0));
                if (run.runner.SealCrumbled(0)) loopCrumbled++;
                loopRuns++;
            }
        BossPatternScaling.LoopFactor = 1f;
        Check(Names[w] + " / " + wall.name + " at loop factor 20: the same warning (" + loopWarn.ToString("F2") + " s) and the same way out (least clearance " + loopNone.ToString("F2") + " u, crumbled " + loopCrumbled + " of " + loopRuns + ")",
              loopWarn >= BossPauseCheck.MinWarning && loopNone > .1f && loopCrumbled == loopRuns);
    }

    // ---- 6 ----

    sealed class Song : IMusicBeatSource
    {
        public double now, spb = .4;
        public double dropFrom = double.PositiveInfinity;
        public bool Active => true;
        public double BeatNow => now;
        public double SecondsPerBeat => spb;
        public int BeatsPerBar => 4;
        public int DownbeatBeat => 0;
        public MusicMoment MusicNow => At(now);
        public MusicMoment MusicAhead(double beats) => At(now + beats);
        MusicMoment At(double beat) => new MusicMoment { energy = .5f, bass = .5f, accent = .5f, kind = beat >= dropFrom ? "drop" : "drive", section = beat >= dropFrom ? 1 : 0 };
    }

    // A whole fight on a manual clock: `beats` long, its progress the clock's. Returns what landed (name, beat, phase).
    static List<(string name, double beat, int phase, bool check)> Fight(int w, Song song, double beats, out BossSpecials specials)
    {
        var boss = BossCatalog.ForWorld(w);
        specials = new BossSpecials(boss, w, true);
        specials.Begin(song, 0);
        var landed = new List<(string, double, int, bool)>();
        for (double beat = 0; beat < beats; beat += .05)
        {
            song.now = beat;
            float progress = (float)(beat / beats);
            var a = specials.Due(song, .02f, progress);
            if (a == null) continue;
            if (a.signature) landed.Add((a.name, specials.LastLanding, BossCatalog.PhaseOf(progress), BossPauseCheck.Is(a)));
            specials.Done();
        }
        return landed;
    }

    static void Schedule()
    {
        for (int w = 0; w < 7; w++)
        {
            // 240 beats (96 s at 150 bpm), no drop: the pause check is the SECOND landing of each phase
            var landed = Fight(w, new Song(), 240, out var sp);
            var checks = landed.FindAll(l => l.check);
            var perPhase = new int[4];
            bool bars = true;
            foreach (var c in checks) { perPhase[c.phase]++; bars &= System.Math.Abs(c.beat % 16) < 1e-6; }
            bool second = true;
            for (int ph = 1; ph <= 3; ph++)
            {
                var inPhase = landed.FindAll(l => l.phase == ph);
                second &= inPhase.Count < 2 || (!inPhase[0].check && inPhase[1].check);
            }
            Check(Names[w] + ": in a fight of 96 s the pause check lands " + checks.Count + " times (" + string.Join(", ", checks.ConvertAll(c => "beat " + c.beat + " phase " + c.phase)) + "): once a phase at most, on a phrase line of the song, never the opener, the second pattern of its phase; "
                  + (landed.Count - checks.Count) + " ordinary patterns round it",
                  checks.Count >= 2 && checks.Count <= 3 && perPhase[1] <= 1 && perPhase[2] <= 1 && perPhase[3] <= 1 && bars && second && !landed[0].check && sp.PauseChecksFired == checks.Count && landed.Count - checks.Count >= 4);

            // the song turns into a drop at beat 108 (the first landing of phase 2 is beat 112): the wall rides the drop
            var onDrop = Fight(w, new Song { dropFrom = 108 }, 240, out _);
            var first2 = onDrop.Find(l => l.phase == 2);
            Check(Names[w] + ": when the song turns into a drop the wall lands on it (the first pattern of phase 2, beat " + first2.beat + ": " + first2.name + ")", first2.check && first2.beat == 112);

            BossPauseCheck.Enabled = false;
            var none = Fight(w, new Song(), 240, out var off);
            BossPauseCheck.Enabled = true;
            var plain = new BossSpecials(BossCatalog.ForWorld(w), w);
            Check(Names[w] + ": BossPauseCheck.Enabled = false -- no wall (" + none.FindAll(l => l.check).Count + "), and a fight without the signature library has none to schedule", none.FindAll(l => l.check).Count == 0 && off.PauseChecksFired == 0 && plain.PauseCheck == null);
        }
    }

    // ---- 7 ----

    sealed class PoolHost : IPatternHost
    {
        public BossProjectilePool pool; public BossDef boss; public Vector2 player = new Vector2(0f, -3.2f);
        public bool canPause = true;
        public Vector2 Emitter(int part) => new Vector2(part == 1 ? -1.4f : part == 2 ? 1.4f : 0f, 3.2f);
        public Vector2 Player => player;
        // (the real shots splash on the real rails, BossRails.InnerEdge: the stage is theirs)
        public float RailEdge => BossRails.InnerEdge;
        public float ShipHalfWidth => BossRails.InnerEdge - .35f;
        public float SpawnTop => 5.4f;
        public float ZoneBottom => -3.9f;
        public float ZoneTop => -.7f;
        public readonly List<BossProjectile> fired = new List<BossProjectile>();
        public readonly List<int> firedGroup = new List<int>();
        public void Fire(Vector2 at, Vector2 v, ref PShot s) { var p = pool.FireShot(boss, new Vector3(at.x, at.y, 0f), v, ref s, false); fired.Add(p); firedGroup.Add(s.group); }
        // what became of the wall's shots that are no longer in play (the failure message's diagnosis)
        public string Lost()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < fired.Count; i++)
            {
                var p = fired[i];
                if (p == null) { sb.Append(" #" + firedGroup[i] + " refused"); continue; }
                if (p.Active && p.Group == firedGroup[i]) continue;
                sb.Append(" #" + firedGroup[i] + " end " + p.EndReason + " at " + ((Vector2)p.transform.position).ToString("F2") + " from " + ((Vector2)p.LaunchedAt).ToString("F2"));
            }
            return sb.ToString();
        }
        public void Emitted() { }
        public void Mark(Vector2 a, Vector2 b, float halfWidth, float seconds) { }
        public bool PlayerCanPause => canPause;
        public bool ShotGroupAlive(int group)
        {
            foreach (var s in pool.Shots) if (s != null && s.Active && s.Group == group && s.Hitbox != null) return true;
            return false;
        }
        public void BreakShotGroup(int group)
        {
            foreach (var s in pool.Shots) if (s != null && s.Active && s.Group == group) s.ShotPop(s.transform.position);
        }
    }

    static int Live(BossProjectilePool pool) { int n = 0; foreach (var s in pool.Shots) if (s != null && s.Active && s.Group > 0) n++; return n; }

    static void Pool()
    {
        Check("the test's bullet is the drones' (" + FloatieTuning.BulletSpeed + " u/s, radius " + FloatieTuning.BulletRadius + ")", Mathf.Approximately(FloatieTuning.BulletSpeed, BulletSpeed) && Mathf.Approximately(FloatieTuning.BulletRadius, BulletRadius));
        for (int w = 0; w < 7; w += 3)   // Space, Ember, Desert: the pooled path is the same for every boss
        {
            var boss = BossCatalog.ForWorld(w);
            var wall = BossHell.PauseCheckFor(boss, w);
            var pool = new BossProjectilePool(BossConfig.ProjectilePoolMax, BossConfig.BeamPoolMax);
            try
            {
                pool.Warm(boss, 64);
                var host = new PoolHost { pool = pool, boss = boss };
                var runner = new BossPatternRunner();
                runner.Begin(wall.pattern, host, 1f, 5, BossPauseCheck.Tell);
                float t = 0f;
                for (; t < .9f; t += 1f / 60f) { runner.Step(1f / 60f); pool.Step(1f / 60f); }
                int built = runner.SealShots(0), live = Live(pool);
                string lost = live == built ? "" : "; LOST before any shot was fired at it (rail edge " + BossRails.InnerEdge.ToString("F3") + ", line y " + runner.SealFormY(0).ToString("F2") + "):" + host.Lost();
                var groups = new HashSet<int>();
                foreach (var s in pool.Shots) if (s != null && s.Active && s.Group > 0) groups.Add(s.Group);
                // a player bullet's step straight up through the wall's line, well clear of the weak spot
                float y = runner.SealFormY(0);
                // (the drones' own path: FloatieBullet.Resolve stops on the first hostile shot along its step and shoots it down)
                var struck = HostileShots.FirstAlong(new Vector2(-.7f, y - 1f), new Vector2(-.7f, y + 1f), FloatieTuning.BulletRadius, out _);
                int down = struck != null && HostileShots.ShootDown(struck) ? 1 : 0;
                for (int f = 0; f < 3; f++) { runner.Step(1f / 60f); pool.Step(1f / 60f); }
                int after = Live(pool);
                Check(Names[w] + " / " + wall.name + ": the boss's pooled shots carry their places in the wall (" + live + " live of " + built + ", " + groups.Count + " places); a player projectile through its line shoots " + down + " down and the hole opens round it (" + after + " left, " + runner.SealHoles + " hole)" + lost,
                      built > 8 && live == built && groups.Count == built && down == 1 && after == built - 3 && runner.SealHoles == 1);
                // the last pause goes: the weak spot crumbles
                host.canPause = false;
                for (; t < 2.2f; t += 1f / 60f) { runner.Step(1f / 60f); pool.Step(1f / 60f); }
                int end = Live(pool);
                Check(Names[w] + " / " + wall.name + ": with no pause left its weak spot crumbles out of the pool too (" + end + " left of " + built + ")", runner.SealCrumbled(0) && end == built - 3 - BossPauseCheck.WeakShots);
            }
            finally { pool.Dispose(); }
        }
    }

    // ---- 8 ----

    // The real fight (AttackBudgetScenarios.Rotation on the boss's song), counting what the wall did before the scenario tears down.
    sealed class WallFight : DodgeBot.IScenario
    {
        readonly AttackBudgetScenarios.Rotation inner;
        public int Walls, Breaks, WallShotsSeen;
        public WallFight(int world, float seconds) { inner = new AttackBudgetScenarios.Rotation(world, seconds) { Music = BeatMaps.For(Names[world]) }; }
        public string Name => "pausecheck:" + inner.Name;
        public float MaxSeconds => inner.MaxSeconds;
        public Transform Begin(System.Random rng, Vector2 shipStart) => inner.Begin(rng, shipStart);
        public void Step(float dt)
        {
            inner.Step(dt);
            var e = BossEncounter.Instance;
            if (e == null || e.Pool == null) return;
            int n = 0;
            foreach (var s in e.Pool.Shots) if (s != null && s.Active && s.Group > 0) n++;
            if (n > WallShotsSeen) WallShotsSeen = n;
        }
        public void Collect(List<DodgeBot.Hz> into) => inner.Collect(into);
        public bool Telling => inner.Telling;
        public bool Attacked => inner.Attacked;
        public bool Done => inner.Done;
        public void End()
        {
            var e = BossEncounter.Instance;
            if (e != null && e.Actor != null) { Walls += e.Actor.PauseChecksStarted; Breaks += e.Actor.WeakSpotBreaks; }
            inner.End();
        }
    }

    static void Encounter()
    {
        var oldNow = BeatClock.Now;
        bool counted = DodgeBot.CountHits, wasSignatures = BossSignatureTuning.Enabled, wasSpecials = BossSpecials.Enabled;
        var hook = DodgeBot.HitHook;
        DodgeBot.CountHits = true;
        BossSignatureTuning.Enabled = true; BossSpecials.Enabled = true;
        const int Rolls = 2; const float Seconds = 34f;
        try
        {
            foreach (int w in new[] { 0, 4 })   // Space (the first boss gets the full treatment) and Tide
            {
                // no pause in hand (the scenario's score.pauseCounter is 0): the weak spot crumbles
                int wallHits = 0;
                DodgeBot.HitHook = (at, id) =>
                {
                    var e = BossEncounter.Instance;
                    if (e == null || e.Pool == null || id < 400 || id >= 400 + e.Pool.Shots.Count) return;
                    var s = e.Pool.Shots[id - 400];
                    if (s != null && s.Group > 0) wallHits++;
                };
                BossActor.CanPauseOverride = null;
                var open = new WallFight(w, Seconds);
                var r = DodgeBot.Run(open, Rolls, 9191u + (uint)w);
                Debug.Log("[PAUSECHECK] INFO  " + Names[w] + " dodge bot, no pause, no gun (" + Rolls + " x " + Seconds + " s on the real song, signature library on): " + open.Walls + " walls, " + wallHits + " hits from wall shots, "
                          + (r.hitEvents / Mathf.Max(1f, r.seconds) * 60f).ToString("F1") + " hits a minute in all");
                Check(Names[w] + ": in the real fight the boss launches its wall (" + open.Walls + " in " + Rolls + " fights, up to " + open.WallShotsSeen + " wall shots live) and, the player having no pause, its weak spot crumbles (" + open.Breaks + " shots, " + BossPauseCheck.WeakShots + " a wall)",
                      open.Walls >= Rolls && open.WallShotsSeen >= 8 && open.Breaks >= open.Walls * BossPauseCheck.WeakShots);

                // told the player has a pause: the wall stays whole (the bot cannot pause: what it takes here is the price of not pausing)
                wallHits = 0;
                BossActor.CanPauseOverride = () => true;
                var whole = new WallFight(w, Seconds);
                DodgeBot.Run(whole, Rolls, 9191u + (uint)w);
                BossActor.CanPauseOverride = null;
                Debug.Log("[PAUSECHECK] INFO  " + Names[w] + " dodge bot that will not pause, against the whole wall: " + whole.Walls + " walls, " + wallHits + " hits from wall shots");
                Check(Names[w] + ": the whole wall is sealed on the real stage too -- the bot, which takes any way round there is, is hit by every one (" + wallHits + " of " + whole.Walls + ")", wallHits >= whole.Walls);
                Check(Names[w] + ": with a pause in hand nothing crumbles by itself and no hole opens (" + whole.Walls + " walls, " + whole.Breaks + " shots broken)", whole.Walls >= Rolls && whole.Breaks == 0);

                // switched off: no wall at all
                BossPauseCheck.Enabled = false;
                var off = new WallFight(w, Seconds);
                DodgeBot.Run(off, 1, 9191u + (uint)w);
                BossPauseCheck.Enabled = true;
                Check(Names[w] + ": BossPauseCheck.Enabled = false -- the real fight has no wall (" + off.Walls + ", " + off.WallShotsSeen + " wall shots)", off.Walls == 0 && off.WallShotsSeen == 0);
            }
        }
        finally
        {
            BeatClock.Now = oldNow;
            DodgeBot.CountHits = counted; DodgeBot.HitHook = hook;
            BossSignatureTuning.Enabled = wasSignatures; BossSpecials.Enabled = wasSpecials;
            BossActor.CanPauseOverride = null; BossPauseCheck.Enabled = true;
            BossCatalog.UseOverhaul = true;
            BossEncounter.ResetRun();
            BossRails.Reset();
            BossAttackTest.ReleaseAtlases();
        }
    }
}
