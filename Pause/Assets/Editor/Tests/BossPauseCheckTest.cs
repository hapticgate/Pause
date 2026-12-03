using System.Collections.Generic;
using UnityEngine;

// THE PAUSE CHECK (BossPauseCheck, docs/boss-rhythm-patterns.md): once a phase each boss throws a burst of 2-3 sealed rows back to
// back, in its own way -- the deliberate exception to "every pattern can be dodged without a pause". Per boss, on a phone, a tall
// phone and a wide screen:
//
//   1  burst     2 or 3 rows from the boss's own muzzles, in its own shape, rhythm and drawing; no two bosses throw the same burst;
//                rows back to back (no more than 2.6 s apart) but never closer than BossPauseCheck.MinGapSeconds; a short settle,
//                no hang
//   2  no warn   no telegraph mark, no klaxon (the cue and its clips are gone), no on-screen PAUSE cue: it comes like any attack
//   3  sealed    every row has no gap a ship fits, rail to rail, and the survivable-path solver (a ship at top speed, knowing
//                everything) finds NO way through the burst by flying
//   4  pause     a ship that blinks over each row in turn (lands above the row it is about to meet) always has room to land between
//                rows, inside the ship's rows, and is never touched
//   5  drones    for every row the drones are readied (IPatternHost.SealRowArmed) once the row before it has gone past the ship, well
//                before the row arrives; ONE bullet fired straight up from the ship then meets THAT row, opens a hole three shots
//                wide in time, and the ship walks through every row untouched
//   6  no pause  with 0 pauses and no gun every row's two shots nearest the ship crumble when it is armed: a ship that walks to them
//                is never touched; with a pause in hand nothing crumbles until the last pause goes, then every row still to come does
//   7  music     on the song the rows land on its grid, `rowBeats` apart from the landing (wider on a fast song)
//   8  schedule  BossSpecials lands the burst on a bar line in a signature pattern's place, at most once a phase, never as the
//                opener, on the first landing after the song turns into a drop when there is one; BossPauseCheck.Enabled = false: never
//   9  pool      the real boss's pooled shots carry their places in the row, a player projectile's sweep (HostileShots) shoots
//                one down, the actor's host calls see it gone and end its neighbours, and the weak spot crumbles out of the pool
//   10 encounter EVERY BOSS IN THE REAL BossEncounter on its real song: the burst throws its 2-3 rows back to back with no mark; the
//                drones are readied for every row in time; there is room to blink above every row as it comes; with no pause
//                every row crumbles, with a pause in hand none does; switched off, no burst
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
    const float BackToBack = 2.6f;     // s: the most between two rows of a burst

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            NoWarning();
            Distinct();
            for (int w = 0; w < 7; w++) Boss(w);
            Music();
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

    // ---- 2 ----
    static void NoWarning()
    {
        bool klaxonCue = System.Array.IndexOf(System.Enum.GetNames(typeof(BossCue)), "Klaxon") >= 0;
        bool klaxonRow = false;
        foreach (var kv in BossAttackAudio.All()) klaxonRow |= kv.Value == "pause_klaxon";
        bool clip = Resources.Load<AudioClip>("Audio/BossAttack/Shared/pause_klaxon_v1") != null;
        bool cue = typeof(BossActor).Assembly.GetType("BossPauseCue") != null;
        Check("NO WARNING: no klaxon cue (" + klaxonCue + "), no klaxon row (" + klaxonRow + ") or clip (" + clip + "), no on-screen PAUSE cue (" + cue + ")", !klaxonCue && !klaxonRow && !clip && !cue);
    }

    // ---- 1: every boss its own burst ----
    static string Burst(BossAttack a)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var st in a.pattern.streams)
            sb.Append(st.row).Append(':').Append(st.shape).Append(st.rise).Append('/').Append(st.fall).Append(st.sweep).Append(st.mirror ? "m" : "")
              .Append('@').Append(string.Join("+", st.emitters)).Append(" art").Append(st.art).Append(st.style).Append(' ').Append(st.speed).Append("u/s ").Append(st.rowBeats).Append("b; ");
        return sb.ToString();
    }

    static void Distinct()
    {
        var full = new HashSet<string>(); var shape = new HashSet<string>();
        bool ok = true; string rows = "";
        for (int w = 0; w < 7; w++)
        {
            var a = BossHell.PauseCheckFor(BossCatalog.ForWorld(w), w);
            var st = a.pattern.streams[0];
            ok &= full.Add(Burst(a)) & shape.Add(BossPauseCheck.Rows(a) + "x" + st.rowBeats + " " + st.shape + " " + st.fall);
            rows += " " + Names[w] + " " + a.name + " (" + BossPauseCheck.Rows(a) + " rows, " + st.rowBeats + " beats, " + st.shape + ", " + st.fall + ")";
        }
        Check("no two bosses throw the same burst -- not even the same rows / rhythm / shape / fall:" + rows, ok);
    }

    // One burst on the sim: the tell (the ship may already move), then the rows until the last is past the ship. `each(t, run)`
    // runs after every step with t = seconds since the burst began (negative during the tell).
    sealed class Run1
    {
        public BossPatternRunner runner = new BossPatternRunner();
        public PatternSim sim;
        public Vector2 ship;
        public float worst = 99f;     // least clearance between the hull and any shot (negative: a hit)
        public bool done;
    }

    static float Seconds(BossAttack a) => a.pattern.streams[a.pattern.streams.Length - 1].start + 4.5f;

    static Run1 Play(BossAttack burst, PatternSim sim, float startX, bool canPause, System.Action<float, Run1> each)
    {
        var r = new Run1 { sim = sim, ship = new Vector2(startX, ShipY) };
        sim.Reset();
        sim.canPause = canPause; sim.broken = 0;
        sim.player = r.ship;
        r.runner.Begin(burst.pattern, sim, 1f, 9, BossPauseCheck.Tell);
        for (float t = -BossPauseCheck.Tell; t < 0f; t += Dt) { each?.Invoke(t, r); sim.player = r.ship; }
        float end = Seconds(burst);
        for (float t = 0f; t < end; t += Dt)
        {
            if (!r.done) r.done = r.runner.Step(Dt);
            sim.Advance(Dt);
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

    static bool InRow(PatternSim.Shot s, BossPatternRunner rn, int row) => s.alive && s.group >= rn.SealBase(row) && s.group < rn.SealBase(row) + rn.SealShots(row);

    // The widest room for a hull between the live shots of one row, along x (or between it and where the ship's reach ends).
    static float WidestHole(PatternSim sim, BossPatternRunner rn, int row, out float centre)
    {
        centre = 0f;
        var xs = new List<(float x, float r)>();
        for (int i = 0; i < sim.cap; i++) if (InRow(sim.shots[i], rn, row)) xs.Add((sim.shots[i].p.x, sim.shots[i].r));
        if (xs.Count == 0) return 99f;
        xs.Sort((a, b) => a.x.CompareTo(b.x));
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

    // The row's lowest / highest live shot within `reach` of x (NaN: none there).
    static void RowNear(PatternSim sim, BossPatternRunner rn, int row, float x, float reach, out float lo, out float hi)
    {
        lo = float.NaN; hi = float.NaN;
        for (int i = 0; i < sim.cap; i++)
        {
            if (!InRow(sim.shots[i], rn, row) || Mathf.Abs(sim.shots[i].p.x - x) > reach) continue;
            float y = sim.shots[i].p.y;
            if (float.IsNaN(lo) || y < lo) lo = y;
            if (float.IsNaN(hi) || y > hi) hi = y;
        }
    }

    static float Clearance(PatternSim sim, Vector2 at)
    {
        float c = 99f;
        for (int i = 0; i < sim.cap; i++)
            if (sim.shots[i].alive) c = Mathf.Min(c, (sim.shots[i].p - at).magnitude - sim.shots[i].r - PatternSim.ShipRadius);
        return c;
    }

    static void Boss(int w)
    {
        var boss = BossCatalog.ForWorld(w);
        var burst = BossHell.PauseCheckFor(boss, w);
        int rows = BossPauseCheck.Rows(burst);
        bool has = burst != null && rows == burst.pattern.streams.Length && rows >= BossPauseCheck.MinRows && rows <= BossPauseCheck.MaxRows && burst.signature && burst.kind == BossAttackKind.Pattern
                && burst.tell >= 0 && burst.tell < BossAnim.Poses && burst.anim < BossAnim.PosesFor(boss) && !BossSpecials.IsFast(burst) && burst.tellSeconds <= BossConfig.MaxWindUpSeconds;
        float leastGap = 99f, mostGap = 0f;
        for (int k = 0; has && k < rows; k++)
        {
            var st = burst.pattern.streams[k];
            has &= st.kind == StreamKind.Seal && st.row == k && st.parts != null && st.parts.Length > 0 && st.holdSeconds <= .3f && st.speed >= 2f && st.speed <= 3.5f;
            if (k > 0)
            {
                float g = st.start - burst.pattern.streams[k - 1].start;
                leastGap = Mathf.Min(leastGap, g - BossPauseCheck.MinGapSeconds(st)); mostGap = Mathf.Max(mostGap, g);
            }
        }
        Check(Names[w] + ": \"" + (burst != null ? burst.name : "none") + "\" -- " + rows + " sealed rows from its own muzzles (" + (burst != null ? Burst(burst) : "") + "), a pose, a short settle, back to back (" + mostGap.ToString("F2") + " s apart at most, "
              + leastGap.ToString("F2") + " s over the least gap)", has && leastGap >= -1e-4f && mostGap <= BackToBack);
        if (!has) return;
        float hull = 2f * PatternSim.ShipRadius;
        float r0 = burst.pattern.streams[0].style == BossShotStyle.Bolt ? .13f : .12f;

        // ---- 1 rows back to back, 2 no warning, 3 sealed ----
        float widest = 0f; int marks = 0, off = 0, solved = 0, runs = 0, thrown = 0, shots = 0;
        foreach (var (sw, sh) in Screens)
            foreach (float share in new[] { -1f, 0f, .7f })
            {
                var sim = Stage(sw, sh);
                int reach = 1; bool tracking = false;
                var run = Play(burst, sim, share * sim.shipHalf, true, (t, r) =>
                {
                    if (t <= 0f) return;
                    for (int k = 0; k < rows; k++)
                    {
                        if (r.runner.SealShots(k) == 0) continue;
                        RowNear(sim, r.runner, k, 0f, 99f, out float lo, out float hi);
                        if (float.IsNaN(lo) || lo > sim.zoneTop || lo < sim.zoneBottom - .5f || t < r.runner.SealRowAt(k) + r.runner.SealFormSeconds(k)) continue;
                        widest = Mathf.Max(widest, WidestHole(sim, r.runner, k, out _));
                    }
                    if (!tracking) { sim.TrackBegin(r.ship); tracking = true; }
                    if (reach > 0) reach = sim.TrackStep(Dt, ShipSpeed, 0f);
                });
                marks += sim.marks; off += sim.offView; thrown += run.runner.SealRows;
                for (int k = 0; k < rows; k++) shots += run.runner.SealShots(k);
                if (reach == 0) solved++;
                runs++;
            }
        Check(Names[w] + " / " + burst.name + ": NO WARNING and SEALED -- " + thrown + " rows thrown in " + runs + " runs (" + rows + " each), " + marks + " telegraph marks; the widest room in any row is " + widest.ToString("F2") + " u (a hull is " + hull.ToString("F2")
              + " u) and the solver finds no way through by flying in " + solved + " of " + runs + " runs (" + shots + " shots, " + off + " spawned off view)",
              thrown == rows * runs && marks == 0 && widest < hull - .02f && solved == runs && off == 0);

        // ---- 4 a pause-blink over each row in turn ----
        float leastRoom = 99f, worstPause = 99f; int blinks = 0, pauseRuns = 0;
        foreach (var (sw, sh) in Screens)
            foreach (float share in new[] { -1f, 0f, .7f })
            {
                var sim = Stage(sw, sh);
                int next = 0; float above = float.NaN;
                var run = Play(burst, sim, share * sim.shipHalf, true, (t, r) =>
                {
                    if (t <= 0f) return;
                    // after a blink, follow the row below down (a step above it) back toward the ship's usual row
                    float target = ShipY;
                    if (next > 0)
                    {
                        RowNear(sim, r.runner, next - 1, r.ship.x, .8f, out _, out float prevHi);
                        if (!float.IsNaN(prevHi)) target = Mathf.Max(ShipY, prevHi + 1f);
                    }
                    if (next >= rows || r.runner.SealShots(next) == 0) { r.ship.y = Mathf.MoveTowards(r.ship.y, Mathf.Min(target, sim.zoneTop), WalkSpeed * Dt); return; }
                    RowNear(sim, r.runner, next, r.ship.x, .8f, out float lo, out float hi);
                    if (!float.IsNaN(lo) && lo <= r.ship.y + 1.2f && lo > r.ship.y)
                    {
                        // the finger lifts (the world is frozen), lands a step above the row
                        float land = Mathf.Min(sim.zoneTop, hi + 1f);
                        var at = new Vector2(r.ship.x, land);
                        leastRoom = Mathf.Min(leastRoom, Mathf.Min(land - hi - r0 - PatternSim.ShipRadius, Clearance(sim, at)));
                        r.ship = at; blinks++; next++;
                        return;
                    }
                    r.ship.y = Mathf.MoveTowards(r.ship.y, Mathf.Min(target, sim.zoneTop), WalkSpeed * Dt);
                });
                worstPause = Mathf.Min(worstPause, run.worst); pauseRuns++;
            }
        Check(Names[w] + " / " + burst.name + ": A PAUSE over each row -- " + blinks + " blinks for " + rows * pauseRuns + " rows; the least room to land between rows is " + leastRoom.ToString("F2") + " u, and the ship is never touched (least clearance " + worstPause.ToString("F2") + " u)",
              blinks == rows * pauseRuns && leastRoom > .2f && worstPause > .1f);

        // ---- 5 the drones hole every row in time ----
        float worstGun = 99f, leastHole = 99f, lateHole = -99f, leastLead = 99f; int holes = 0, gunRuns = 0, wrongRow = 0, lost = 0, armedRows = 0;
        foreach (var (sw, sh) in Screens)
            foreach (float share in new[] { -1f, -.31f, 0f, .7f, 1f })
            {
                var sim = Stage(sw, sh);
                int seen = 0, row = -1; bool flying = false; Vector2 bullet = Vector2.zero; float target = share * sim.shipHalf;
                var holeAt = new float[rows]; for (int k = 0; k < rows; k++) holeAt[k] = -1f;
                var reachAt = new float[rows]; for (int k = 0; k < rows; k++) reachAt[k] = -1f;
                var shotAt = new bool[rows];
                var run = Play(burst, sim, share * sim.shipHalf, true, (t, r) =>
                {
                    if (t <= 0f) return;
                    // a row is armed: one bullet straight up from the ship (the drones are readied: FloatieBattery.ReadyWithin)
                    while (seen < sim.armed.Count)
                    {
                        var (stream, lead) = sim.armed[seen++];
                        leastLead = Mathf.Min(leastLead, lead); armedRows++;
                        row = stream; flying = true; bullet = r.ship + new Vector2(0f, .3f); shotAt[stream] = true;
                    }
                    if (flying)
                    {
                        bullet.y += BulletSpeed * Dt;
                        for (int i = 0; i < sim.cap && flying; i++)
                        {
                            if (!sim.shots[i].alive || (sim.shots[i].p - bullet).magnitude > sim.shots[i].r + BulletRadius + BulletSpeed * Dt * .5f) continue;
                            if (!InRow(sim.shots[i], r.runner, row)) wrongRow++;
                            sim.shots[i].alive = false; sim.live--;   // HostileShots.ShootDown: the shot and the bullet are both spent
                            flying = false;
                        }
                        if (bullet.y > sim.spawnTop) { flying = false; lost++; }
                    }
                    for (int k = 0; k < rows; k++)
                    {
                        if (r.runner.SealShots(k) == 0) continue;
                        if (holeAt[k] < 0f && shotAt[k] && reachAt[k] < 0f && r.runner.SealHoles > 0 && WidestHole(sim, r.runner, k, out float c) > PatternSim.ShipRadius * 2f + .2f)
                        { holeAt[k] = t; leastHole = Mathf.Min(leastHole, WidestHole(sim, r.runner, k, out _)); target = c; holes++; }
                        RowNear(sim, r.runner, k, r.ship.x, .6f, out float lo, out _);
                        if (reachAt[k] < 0f && !float.IsNaN(lo) && lo <= r.ship.y + PatternSim.ShipRadius + .14f) reachAt[k] = t;
                    }
                    r.ship.x = Mathf.MoveTowards(r.ship.x, target, WalkSpeed * Dt);
                });
                for (int k = 0; k < rows; k++) if (holeAt[k] >= 0f && reachAt[k] >= 0f) lateHole = Mathf.Max(lateHole, holeAt[k] - reachAt[k]);
                worstGun = Mathf.Min(worstGun, run.worst); gunRuns++;
            }
        Check(Names[w] + " / " + burst.name + ": THE DRONES hole every row in time -- readied for " + armedRows + " of " + rows * gunRuns + " rows, " + leastLead.ToString("F2") + " s before the row arrives at least; the bullet meets that row every time ("
              + wrongRow + " met another, " + lost + " missed); " + holes + " holes of " + leastHole.ToString("F2") + " u at least, open " + (-lateHole).ToString("F2") + " s before the row reaches the ship at the latest; the ship walks through untouched (least clearance " + worstGun.ToString("F2") + " u)",
              armedRows == rows * gunRuns && leastLead >= .6f && wrongRow == 0 && lost == 0 && holes == rows * gunRuns && leastHole > hull + .2f && lateHole < -.3f && worstGun > .1f
              && BossPauseCheck.HoleFor(burst.pattern.streams[0].pitch, r0, 3) > 2f * hull);

        // ---- 6 always a way out with 0 pauses ----
        float worstNone = 99f, worstLate = 99f; int crumbled = 0, noneRuns = 0, lateOk = 0; string why = "";
        foreach (var (sw, sh) in Screens)
            foreach (float share in new[] { -1f, -.5f, 0f, .5f, 1f })
            {
                var sim = Stage(sw, sh);
                var run = Play(burst, sim, share * sim.shipHalf, false, (t, r) => WalkToWeak(r, rows));
                worstNone = Mathf.Min(worstNone, run.worst);
                int c = 0; for (int k = 0; k < rows; k++) if (run.runner.SealCrumbled(k)) c++;
                if (c == rows && sim.broken == rows * BossPauseCheck.WeakShots) crumbled++;
                else if (why.Length < 300) why += " [" + sw + "x" + sh + " at " + share + ": " + c + " rows crumbled, " + sim.broken + " shots broken, " + sim.armed.Count + " armed]";
                // a pause in hand until the first row has gone past (the player blinks over it -- not modelled: its shots are left
                // out of the clearance): nothing crumbles; then the last pause goes: every later row does, and the ship walks
                // through them untouched
                var sim2 = Stage(sw, sh);
                bool whole = true;
                float lateWorst = 99f;
                BossPatternRunner rn2 = null;
                var late = Play(burst, sim2, share * sim2.shipHalf, true, (t, r) =>
                {
                    rn2 = r.runner;
                    if (sim2.canPause && sim2.armed.Count >= 2) sim2.canPause = false;
                    if (sim2.canPause && sim2.broken > 0) whole = false;
                    WalkToWeak(r, rows);
                    if (sim2.canPause) return;
                    for (int i = 0; i < sim2.cap; i++)
                    {
                        if (!sim2.shots[i].alive || InRow(sim2.shots[i], rn2, 0)) continue;
                        lateWorst = Mathf.Min(lateWorst, (sim2.shots[i].p - r.ship).magnitude - sim2.shots[i].r - PatternSim.ShipRadius);
                    }
                });
                int c2 = 0; for (int k = 1; k < rows; k++) if (late.runner.SealCrumbled(k)) c2++;
                if (whole && !late.runner.SealCrumbled(0) && c2 == rows - 1) lateOk++;
                worstLate = Mathf.Min(worstLate, lateWorst);
                noneRuns++;
            }
        Check(Names[w] + " / " + burst.name + ": ALWAYS A WAY OUT with 0 pauses and no gun -- every row's two shots by the ship crumble in " + crumbled + " of " + noneRuns + " runs" + why + "; a ship that walks to them at " + WalkSpeed + " u/s is never touched (least clearance " + worstNone.ToString("F2") + " u)",
              crumbled == noneRuns && worstNone > .1f);
        Check(Names[w] + " / " + burst.name + ": with a pause in hand the rows stay whole; once the last pause goes every row still to come crumbles (" + lateOk + " of " + noneRuns + " runs), and the ship is untouched (least clearance " + worstLate.ToString("F2") + " u)",
              lateOk == noneRuns && worstLate > .1f);

        // loop 20: faster, still a way out
        BossPatternScaling.LoopFactor = 20f;
        float loopNone = 99f; int loopCrumbled = 0, loopRuns = 0;
        foreach (var (sw, sh) in Screens)
            foreach (float share in new[] { -1f, 0f, 1f })
            {
                var sim = Stage(sw, sh);
                var run = Play(burst, sim, share * sim.shipHalf, false, (t, r) => WalkToWeak(r, rows));
                loopNone = Mathf.Min(loopNone, run.worst);
                int c = 0; for (int k = 0; k < rows; k++) if (run.runner.SealCrumbled(k)) c++;
                if (c == rows) loopCrumbled++;
                loopRuns++;
            }
        BossPatternScaling.LoopFactor = 1f;
        Check(Names[w] + " / " + burst.name + " at loop factor 20: the same way out (least clearance " + loopNone.ToString("F2") + " u, every row crumbled in " + loopCrumbled + " of " + loopRuns + ")", loopNone > .1f && loopCrumbled == loopRuns);
    }

    // The ship walks to the weak spot of the first row that has crumbled and is not yet past it.
    static void WalkToWeak(Run1 r, int rows)
    {
        for (int k = 0; k < rows; k++)
        {
            if (!r.runner.SealCrumbled(k)) continue;
            RowNear(r.sim, r.runner, k, r.ship.x, 99f, out _, out float hi);
            if (float.IsNaN(hi) || hi < r.ship.y - PatternSim.ShipRadius) continue;
            r.ship.x = Mathf.MoveTowards(r.ship.x, r.runner.SealWeakX(k), WalkSpeed * Dt);
            return;
        }
    }

    // ---- 7 ----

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

    static void Music()
    {
        for (int w = 0; w < 7; w++)
        {
            var burst = BossHell.PauseCheckFor(BossCatalog.ForWorld(w), w);
            int rows = BossPauseCheck.Rows(burst);
            string got = ""; bool ok = true;
            foreach (double spb in new[] { .375, .4, .63 })
            {
                var sim = Stage(1080, 1920); sim.Reset();
                var song = new Song { spb = spb, now = 8.0 };
                var runner = new BossPatternRunner();
                runner.Begin(burst.pattern, sim, 1f, 9, 0f, song, BossBeatTuning.For(w));
                runner.StartOnBeat(8.0);
                var beats = new List<double>();
                int seen = 0;
                for (int f = 0; f < 60 * 12; f++)
                {
                    song.now += (1.0 / 60.0) / spb;
                    bool done = runner.Step(1f / 60f, 1f / 60f);
                    sim.Advance(1f / 60f);
                    if (runner.SealRows > seen) { seen = runner.SealRows; beats.Add(runner.LastScheduledBeat); }
                    if (done) break;
                }
                double step = BossPauseCheck.StepBeats(burst.pattern.streams[0], spb);
                bool here = beats.Count == rows && step >= burst.pattern.streams[0].rowBeats && step * spb >= BossPauseCheck.MinGapSeconds(burst.pattern.streams[0]) - 1e-4;
                for (int k = 0; here && k < rows; k++) here &= System.Math.Abs(beats[k] - (8.0 + k * step)) < 1e-6 && System.Math.Abs(beats[k] * 2 - System.Math.Round(beats[k] * 2)) < 1e-6;
                ok &= here;
                got += " " + spb + " s/beat: beats " + string.Join(", ", beats) + ";";
            }
            Check(Names[w] + " / " + burst.name + ": ON THE SONG -- the rows land on its grid " + burst.pattern.streams[0].rowBeats + " beats apart from the landing (wider on a fast song to keep the gap):" + got, ok);
        }
    }

    // ---- 8 ----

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
            Check(Names[w] + ": in a fight of 96 s the burst lands " + checks.Count + " times (" + string.Join(", ", checks.ConvertAll(c => "beat " + c.beat + " phase " + c.phase)) + "): once a phase at most, on a phrase line of the song, never the opener, the second pattern of its phase; "
                  + (landed.Count - checks.Count) + " ordinary patterns round it",
                  checks.Count >= 2 && checks.Count <= 3 && perPhase[1] <= 1 && perPhase[2] <= 1 && perPhase[3] <= 1 && bars && second && !landed[0].check && sp.PauseChecksFired == checks.Count && landed.Count - checks.Count >= 4);

            // the song turns into a drop at beat 108 (the first landing of phase 2 is beat 112): the burst rides the drop
            var onDrop = Fight(w, new Song { dropFrom = 108 }, 240, out _);
            var first2 = onDrop.Find(l => l.phase == 2);
            Check(Names[w] + ": when the song turns into a drop the burst lands on it (the first pattern of phase 2, beat " + first2.beat + ": " + first2.name + ")", first2.check && first2.beat == 112);

            BossPauseCheck.Enabled = false;
            var none = Fight(w, new Song(), 240, out var off);
            BossPauseCheck.Enabled = true;
            var plain = new BossSpecials(BossCatalog.ForWorld(w), w);
            Check(Names[w] + ": BossPauseCheck.Enabled = false -- no burst (" + none.FindAll(l => l.check).Count + "), and a fight without the signature library has none to schedule", none.FindAll(l => l.check).Count == 0 && off.PauseChecksFired == 0 && plain.PauseCheck == null);
        }
    }

    // ---- 9 ----

    sealed class PoolHost : IPatternHost
    {
        public BossProjectilePool pool; public BossDef boss; public Vector2 player = new Vector2(1.2f, -3.2f);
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
        // what became of the row's shots that are no longer in play (the failure message's diagnosis)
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

    static int Live(BossProjectilePool pool, int b, int n) { int c = 0; foreach (var s in pool.Shots) if (s != null && s.Active && s.Group >= b && s.Group < b + n) c++; return c; }

    static void Pool()
    {
        Check("the test's bullet is the drones' (" + FloatieTuning.BulletSpeed + " u/s, radius " + FloatieTuning.BulletRadius + ")", Mathf.Approximately(FloatieTuning.BulletSpeed, BulletSpeed) && Mathf.Approximately(FloatieTuning.BulletRadius, BulletRadius));
        for (int w = 0; w < 7; w += 3)   // Space, Ember, Desert: the pooled path is the same for every boss
        {
            var boss = BossCatalog.ForWorld(w);
            var burst = BossHell.PauseCheckFor(boss, w);
            var pool = new BossProjectilePool(BossConfig.ProjectilePoolMax, BossConfig.BeamPoolMax);
            try
            {
                pool.Warm(boss, 96);
                var host = new PoolHost { pool = pool, boss = boss };
                var runner = new BossPatternRunner();
                runner.Begin(burst.pattern, host, 1f, 5, BossPauseCheck.Tell);
                float t = 0f;
                // the first row has formed on its line
                for (; runner.SealShots(0) == 0 || t < runner.SealFormSeconds(0) + .05f; t += 1f / 60f) { runner.Step(1f / 60f); pool.Step(1f / 60f); }
                int b = runner.SealBase(0), built = runner.SealShots(0), live = Live(pool, b, built);
                string lost = live == built ? "" : "; LOST before any shot was fired at it (rail edge " + BossRails.InnerEdge.ToString("F3") + ", line y " + runner.SealFormY(0).ToString("F2") + "):" + host.Lost();
                var groups = new HashSet<int>();
                foreach (var s in pool.Shots) if (s != null && s.Active && s.Group >= b && s.Group < b + built) groups.Add(s.Group);
                // a player bullet's step straight up through the row's line, well clear of the ship (and so of the weak spot)
                float y = runner.SealFormY(0);
                var struck = HostileShots.FirstAlong(new Vector2(-.7f, y - 1f), new Vector2(-.7f, y + 1.2f), FloatieTuning.BulletRadius, out _);
                int down = struck != null && HostileShots.ShootDown(struck) ? 1 : 0;
                for (int f = 0; f < 3; f++) { runner.Step(1f / 60f); pool.Step(1f / 60f); }
                int after = Live(pool, b, built);
                Check(Names[w] + " / " + burst.name + ": the boss's pooled shots carry their places in the row (" + live + " live of " + built + ", " + groups.Count + " places); a player projectile through its line shoots " + down + " down and the hole opens round it (" + after + " left, " + runner.SealHoles + " hole)" + lost,
                      built > 8 && live == built && groups.Count == built && down == 1 && after == built - 3 && runner.SealHoles == 1);
                // the last pause goes: the weak spot by the ship crumbles at once
                host.canPause = false;
                for (int f = 0; f < 3; f++) { runner.Step(1f / 60f); pool.Step(1f / 60f); }
                int end = Live(pool, b, built);
                Check(Names[w] + " / " + burst.name + ": with no pause left the two shots by the ship crumble out of the pool too (" + end + " left of " + built + ", weak spot at x " + runner.SealWeakX(0).ToString("F2") + ")",
                      runner.SealCrumbled(0) && end == built - 3 - BossPauseCheck.WeakShots && Mathf.Abs(runner.SealWeakX(0) - host.player.x) <= burst.pattern.streams[0].pitch);
            }
            finally { pool.Dispose(); }
        }
    }

    // ---- 10 ----

    // The real fight (AttackBudgetScenarios.Rotation on the boss's song), counting what each burst did before the scenario tears down.
    sealed class WallFight : DodgeBot.IScenario
    {
        readonly AttackBudgetScenarios.Rotation inner;
        public int Walls, Breaks, WallShotsSeen, Marks, Armed;
        public float LeastLead = 99f;
        public readonly List<int> RowsPerBurst = new List<int>();
        public float LeastGap = 99f, MostGap;   // s between rows of a burst
        public int RowsLooked, NoRoom;         // rows checked for a landing spot above them as they came, and those with none
        bool inBurst; int rowsNow; readonly bool[] looked = new bool[BossPatternRunner.MaxStreams];
        readonly float[] rowAt = new float[BossPatternRunner.MaxStreams];
        public WallFight(int world, float seconds) { inner = new AttackBudgetScenarios.Rotation(world, seconds) { Music = BeatMaps.For(Names[world]) }; }
        public string Name => "pausecheck:" + inner.Name;
        public float MaxSeconds => inner.MaxSeconds;
        public Transform Begin(System.Random rng, Vector2 shipStart) => inner.Begin(rng, shipStart);
        public void Step(float dt)
        {
            inner.Step(dt);
            var e = BossEncounter.Instance;
            if (e == null || e.Actor == null || e.Pool == null) return;
            var a = e.Actor;
            bool running = a.SpecialActive && BossPauseCheck.Is(a.CurrentAttack);
            var rn = a.Runner;
            if (running)
            {
                if (!inBurst) { inBurst = true; rowsNow = 0; for (int k = 0; k < looked.Length; k++) looked[k] = false; }
                while (rowsNow < rn.SealRows && rowsNow < rowAt.Length) { rowAt[rowsNow] = rn.SealRowAt(rowsNow); rowsNow++; }
                var host = (IPatternHost)a;
                for (int k = 0; k < rowsNow && k < looked.Length; k++)
                {
                    if (looked[k] || rn.SealShots(k) == 0) continue;
                    int b = rn.SealBase(k), n = rn.SealShots(k);
                    float lo = 99f; int alive = 0;
                    foreach (var s in e.Pool.Shots) if (s != null && s.Active && s.Group >= b && s.Group < b + n) { lo = Mathf.Min(lo, s.transform.position.y); alive++; }
                    if (alive < 3 || lo > host.ZoneBottom + 1.6f) continue;
                    looked[k] = true; RowsLooked++;
                    if (!LandingAbove(e.Pool, b, n, host)) NoRoom++;
                }
            }
            else if (inBurst)
            {
                inBurst = false;
                RowsPerBurst.Add(rowsNow);
                for (int k = 1; k < rowsNow; k++) { float g = rowAt[k] - rowAt[k - 1]; LeastGap = Mathf.Min(LeastGap, g); MostGap = Mathf.Max(MostGap, g); }
            }
            int c = 0;
            foreach (var s in e.Pool.Shots) if (s != null && s.Active && s.Group > 0) c++;
            if (c > WallShotsSeen) WallShotsSeen = c;
        }
        public void Collect(List<DodgeBot.Hz> into) => inner.Collect(into);
        public bool Telling => inner.Telling;
        public bool Attacked => inner.Attacked;
        public bool Done => inner.Done;
        public void End()
        {
            var e = BossEncounter.Instance;
            if (e != null && e.Actor != null)
            {
                Walls += e.Actor.PauseChecksStarted; Breaks += e.Actor.WeakSpotBreaks; Marks += e.Actor.PauseCheckMarks; Armed += e.Actor.SealRowsArmed;
                LeastLead = Mathf.Min(LeastLead, e.Actor.LeastSealLead);
            }
            inner.End();
        }
    }

    // Is there a place inside the ship's reach, above the row (`b`, `n` shots) where it is, clear of every live shot, to blink to?
    static bool LandingAbove(BossProjectilePool pool, int b, int n, IPatternHost host)
    {
        var all = new List<Vector2>(); var row = new List<Vector2>();
        foreach (var s in pool.Shots)
        {
            if (s == null || !s.Active) continue;
            Vector2 p = s.transform.position;
            all.Add(p);
            if (s.Group >= b && s.Group < b + n) row.Add(p);
        }
        float keep = PatternSim.ShipRadius + .13f + .1f;
        for (float x = -host.ShipHalfWidth; x <= host.ShipHalfWidth; x += .1f)
        {
            float top = float.NaN;
            foreach (var p in row) if (Mathf.Abs(p.x - x) < .5f && (float.IsNaN(top) || p.y > top)) top = p.y;
            if (float.IsNaN(top)) continue;
            for (float y = top + keep; y <= host.ZoneTop; y += .1f)
            {
                bool clear = true;
                foreach (var p in all) if ((p - new Vector2(x, y)).sqrMagnitude < keep * keep) { clear = false; break; }
                if (clear) return true;
            }
        }
        return false;
    }

    static void Encounter()
    {
        var oldNow = BeatClock.Now;
        bool counted = DodgeBot.CountHits, wasSignatures = BossSignatureTuning.Enabled, wasSpecials = BossSpecials.Enabled;
        DodgeBot.CountHits = true;
        BossSignatureTuning.Enabled = true; BossSpecials.Enabled = true;
        const float Seconds = 34f;
        try
        {
            for (int w = 0; w < 7; w++)
            {
                var burst = BossHell.PauseCheckFor(BossCatalog.ForWorld(w), w);
                int rows = BossPauseCheck.Rows(burst);
                float minGap = BossPauseCheck.MinGapSeconds(burst.pattern.streams[0]);
                // no pause in hand (the scenario's score.pauseCounter is 0): every row crumbles by the ship
                BossActor.CanPauseOverride = null;
                var open = new WallFight(w, Seconds);
                DodgeBot.Run(open, 1, 9191u + (uint)w);
                int thrown = 0; bool counts = open.RowsPerBurst.Count > 0;
                foreach (int n in open.RowsPerBurst) { thrown += n; counts &= n == rows; }
                Check(Names[w] + " / " + burst.name + ": IN THE REAL FIGHT the boss throws its burst (" + open.Walls + " bursts, rows " + string.Join(", ", open.RowsPerBurst) + ") back to back ("
                      + open.LeastGap.ToString("F2") + " to " + open.MostGap.ToString("F2") + " s apart, >= " + minGap.ToString("F2") + ") with no mark (" + open.Marks + "); the drones are readied for every row (" + open.Armed + " of " + thrown + ") at least "
                      + open.LeastLead.ToString("F2") + " s before it arrives; with no pause every row crumbles (" + open.Breaks + " shots, " + BossPauseCheck.WeakShots + " a row)",
                      open.Walls >= 1 && counts && open.Marks == 0 && open.LeastGap >= minGap - .05f && open.MostGap <= BackToBack + .5f && open.Armed >= thrown && open.LeastLead >= .6f
                      && open.Breaks >= thrown * BossPauseCheck.WeakShots && open.WallShotsSeen >= 8);

                // a pause in hand: nothing crumbles, and every row leaves room above it to blink to as it comes
                BossActor.CanPauseOverride = () => true;
                var whole = new WallFight(w, Seconds);
                DodgeBot.Run(whole, 1, 9191u + (uint)w);
                BossActor.CanPauseOverride = null;
                Check(Names[w] + " / " + burst.name + ": IN THE REAL FIGHT with a pause in hand nothing crumbles (" + whole.Breaks + " shots broken) and every row leaves room to blink above it as it comes (" + (whole.RowsLooked - whole.NoRoom) + " of " + whole.RowsLooked + " rows)",
                      whole.Walls >= 1 && whole.Breaks == 0 && whole.RowsLooked >= rows && whole.NoRoom == 0);
            }
            // switched off: no burst at all
            BossPauseCheck.Enabled = false;
            var off = new WallFight(0, Seconds);
            DodgeBot.Run(off, 1, 9191u);
            BossPauseCheck.Enabled = true;
            Check("Space: BossPauseCheck.Enabled = false -- the real fight has no burst (" + off.Walls + ", " + off.WallShotsSeen + " row shots)", off.Walls == 0 && off.WallShotsSeen == 0);
        }
        finally
        {
            BeatClock.Now = oldNow;
            DodgeBot.CountHits = counted;
            BossSignatureTuning.Enabled = wasSignatures; BossSpecials.Enabled = wasSpecials;
            BossActor.CanPauseOverride = null; BossPauseCheck.Enabled = true;
            BossCatalog.UseOverhaul = true;
            BossEncounter.ResetRun();
            BossRails.Reset();
            BossAttackTest.ReleaseAtlases();
        }
    }
}
