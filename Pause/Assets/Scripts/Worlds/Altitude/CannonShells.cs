using UnityEngine;

// THE CANNON BARRAGE as plain numbers (GroundCannonTuning; docs/altitude-change.md): no Unity objects, so the tests and the
// fairness budget fly exactly what the game flies. GroundCannons draws it and arms the hitboxes it says are lethal.
//
// THE SHELL. It leaves the muzzle `delay` seconds after its salvo was laid and arrives `flight` seconds later (.55-.9 s) at
// `target`, a fixed point of the play layer. With h = (time since launch) / flight:
//
//     drawn size  = Scale(h) = StartScale + (1 - StartScale) * h^GrowPower        .1 at the muzzle, 1 on arrival: with
//                   GrowPower 4 it is still under a third of its size at 70% of the way, and then it RUSHES the camera
//     it can hit  only while Scale(h) >= FullSize (.9), i.e. h >= HitFrom = ((FullSize - Start) / (1 - Start))^(1 / GrowPower)
//                 = .971, and until LingerSeconds after arrival
//
// so on a .75 s flight the shell is harmless for the first .73 s and can hit for the last .02 s plus the .07 s impact frame.
//
// WHAT THE PILOT IS TOLD. The cannon's muzzle glints GlintSeconds before its salvo; every shell is seen coming the whole
// flight; and a small faint landing marker shows for the last MarkerSeconds (.3 s). No bullseye, no long lock.
//
// THE SALVO. One cannon's salvo is a SHAPE with a way out, laid all at once with its shells `gap` apart (the barrage's
// cadence: .1 s early in the pass, .05 s at its end): a column strafing through the ship (the long guns: sidestep it), a row
// running off to one side, a slanted walking line, a wall with a gap, a ring round the ship, a fan of fragments. Salvos from
// different cannons overlap in the air: every shell of every cannon lives in the one pool below.
//
// THE BUDGET (Add -> Budget): before a salvo is fired, a walker slower than the ship (BudgetSpeed 5 u/s; the ship flies 7,
// and its pilot can PAUSE and blink besides) flies the whole pool -- everything already in the air plus the new salvo -- from
// where the ship is. It knows a landing point only BudgetSight (SightSeconds less BudgetReaction: .33 s) before the impact,
// and walks to SafeX: the nearest spot of the lane none of the points it knows covers. A NEW shell that would hit that
// walker is dropped from the salvo, so what IS fired can always be dodged. TotalLaid / TotalDropped count both (the drop rate).
public struct CannonShell
{
    public bool on;
    public float delay;        // seconds after its salvo was laid that it launches (a Flak fragment: when its parent splits)
    public float flight;       // launch -> arrival
    public float age;          // seconds since launch (< 0: not launched yet)
    public Vector2 target;     // where it arrives
    public Vector2 from;       // where it leaves from (the muzzle; a fragment: its carrier's split point)
    public float radius;       // hit radius at full size
    public bool harmless;      // a Flak's carrier: it flies to the split point and never hits
    public int parent;         // the carrier a fragment splits from (-1: fired from the muzzle)
    public bool spent;         // it hit, or its hitbox was destroyed: drawn as a burst, never lethal again
    public bool fresh;         // laid by the salvo the budget is checking right now
    public bool dud;           // it burst in the air (CannonVolley's last word): it never landed
    public byte kind;          // its cannon type's index (1..PerWorld): its art
    public int salvo;          // the salvo it belongs to (its cannon flashes as each of its shells leaves)

    public bool Launched => age >= 0f;
    public float H => flight > 0f ? age / flight : 1f;
    public bool Arrived => age >= flight;
    public float ToImpact => flight - age;
}

// A TURRET'S AIM (GroundCannonTuning: GlintSeconds, IdleTrackSpeed, LeadSeconds): the point the barrel points at. Idle, it
// follows the ship (IdleTrackSpeed: the long guns look at you). When its cannon is given the next salvo the muzzle GLINTS for
// GlintSeconds -- the whole tell at the cannon -- and the salvo is fired at where the ship will be LeadSeconds on (a slight
// lead: a ship flying straight on flies into it, a ship that turns does not). Stepped with the world's scaled dt.
public struct CannonAim
{
    public Vector2 dot;
    public float clock;
    public bool aiming;

    public bool Glinting => aiming;
    public bool Done => aiming && clock >= GroundCannonTuning.GlintSeconds;

    static Vector2 InLane(Vector2 ship, float laneHalf) { return new Vector2(Mathf.Clamp(ship.x, -laneHalf, laneHalf), ship.y); }

    public void Idle(float dt, Vector2 ship, float laneHalf)
    {
        if (dt > 0f) dot = Vector2.MoveTowards(dot, InLane(ship, laneHalf), GroundCannonTuning.IdleTrackSpeed * dt);
    }

    public void Begin() { aiming = true; clock = 0f; }
    public void End() { aiming = false; clock = 0f; }

    // One step of a glint under way. True once it has been shown in full and it is time to fire.
    public bool Step(float dt, Vector2 ship, float laneHalf)
    {
        if (!aiming || dt <= 0f) return Done;
        dot = Vector2.MoveTowards(dot, InLane(ship, laneHalf), GroundCannonTuning.IdleTrackSpeed * dt);
        clock += dt;
        return Done;
    }

    // Where a salvo is aimed for a ship at `ship` moving at `velocity`: a slight lead, never out of the lane.
    public static Vector2 Lead(Vector2 ship, Vector2 velocity, float laneHalf)
    {
        float vx = Mathf.Clamp(velocity.x, -GroundCannonTuning.LeadMaxSpeed, GroundCannonTuning.LeadMaxSpeed);
        return new Vector2(Mathf.Clamp(ship.x + vx * GroundCannonTuning.LeadSeconds, -laneHalf, laneHalf), ship.y);
    }
}

public sealed class CannonVolley
{
    public readonly CannonShell[] shells = new CannonShell[GroundCannonTuning.MaxShells];
    public CannonDef Def { get; private set; }        // the last salvo's type
    public float Clock { get; private set; }          // seconds since the pool was last empty and a salvo was laid
    public int Fired { get; private set; }            // shells of the last salvo as fired (after the budget)
    public int Dropped { get; private set; }          // shells the budget took out of the last salvo
    public float LaneHalf { get; private set; }
    public float FlightScale { get; private set; } = 1f;
    public int Salvos { get; private set; }           // salvos laid into this pool since it was cleared
    // Every salvo of every pool since the last ResetTotals: shells laid out, and shells the budget dropped (the drop rate).
    public static int TotalLaid, TotalDropped;
    public static void ResetTotals() { TotalLaid = 0; TotalDropped = 0; TotalDuds = 0; }

    // ---- the shell's size and its hit window ----

    public static float Scale(float h)
    {
        h = Mathf.Clamp01(h);
        float h2 = h * h;
        return GroundCannonTuning.StartScale + (1f - GroundCannonTuning.StartScale) * (GroundCannonTuning.GrowPower == 4f ? h2 * h2 : Mathf.Pow(h, GroundCannonTuning.GrowPower));
    }

    // The share of the flight from which the shell is full size.
    public static readonly float HitFrom =
        Mathf.Pow((GroundCannonTuning.FullSize - GroundCannonTuning.StartScale) / (1f - GroundCannonTuning.StartScale), 1f / GroundCannonTuning.GrowPower);

    // Can this shell hit right now? Only launched, armed (not a carrier, not spent), at full size, and not past the impact frame.
    public static bool Lethal(in CannonShell s)
    {
        if (!s.on || s.harmless || s.spent || !s.Launched) return false;
        return s.H >= HitFrom && s.age <= s.flight + GroundCannonTuning.LingerSeconds;
    }

    // Where along its path a launched shell is drawn (0 at the muzzle .. 1 at its landing point): straight and steady, so
    // where it is heading can be read off its flight.
    public static float Path(float h) { return Mathf.Clamp01(h); }

    public bool Busy
    {
        get { for (int i = 0; i < shells.Length; i++) if (shells[i].on) return true; return false; }
    }

    // Any shell still to arrive (a burst playing out is not a threat).
    public bool Threat
    {
        get { for (int i = 0; i < shells.Length; i++) if (Armed(shells[i])) return true; return false; }
    }

    public int Live
    {
        get { int n = 0; for (int i = 0; i < shells.Length; i++) if (shells[i].on) n++; return n; }
    }

    public void Clear()
    {
        for (int i = 0; i < shells.Length; i++) shells[i] = default(CannonShell);
        Clock = 0f; Fired = 0; Dropped = 0; Salvos = 0; Duds = 0;
    }

    // ---- firing ----

    // ONE salvo on its own (tests, previews): the pool is cleared first.
    public void Begin(CannonDef def, Vector2 ship, float laneHalf, float zoneBottom, float zoneTop, System.Random rng, float loopFactor = 1f)
    {
        Begin(def, ship, ship, laneHalf, zoneBottom, zoneTop, rng, loopFactor);
    }

    public void Begin(CannonDef def, Vector2 aim, Vector2 ship, float laneHalf, float zoneBottom, float zoneTop, System.Random rng, float loopFactor = 1f)
    {
        Clear();
        Add(def, aim, ship, aim + new Vector2(0f, 4f), laneHalf, zoneBottom, zoneTop, rng, loopFactor, 0f);
    }

    // Lays `def`'s salvo INTO the pool beside whatever is already flying, for a ship at `ship` in a lane `laneHalf` wide each
    // side, y kept in [zoneBottom, zoneTop], aimed at `aim` (the led point) and leaving from `from` (the muzzle); then runs
    // the pool through the budget. `loopFactor`: LoopDifficulty.Current (1 on the first loop). `intensity`: 0 at the start
    // of the pass .. 1 at its end (the gap between shells, how many a salvo has). Returns the shells fired.
    public int Add(CannonDef def, Vector2 aim, Vector2 ship, Vector2 from, float laneHalf, float zoneBottom, float zoneTop, System.Random rng, float loopFactor, float intensity)
    {
        if (!Busy) Clock = 0f;
        Def = def;
        LaneHalf = laneHalf;
        FlightScale = GroundCannonTuning.FlightScale(loopFactor);
        float flight = Mathf.Max(GroundCannonTuning.MinFlight, def.flight * FlightScale);
        float gap = GroundCannonTuning.ShotGap(intensity);
        int count = GroundCannonTuning.SalvoShells(def, intensity, loopFactor);
        float y = Mathf.Clamp(aim.y, zoneBottom, zoneTop);
        var s = new Vector2(Mathf.Clamp(aim.x, -laneHalf, laneHalf), y);
        // the open side: where the ship has more of the lane to leave into; the salvo is shaped to leave that way out
        float open = ship.x > .15f ? -1f : ship.x < -.15f ? 1f : (rng.Next(2) == 0 ? -1f : 1f);
        int salvo = ++Salvos;
        int laid = 0;
        switch (def.pattern)
        {
            case CannonPattern.Heavy:
            case CannonPattern.Tracker:
            {
                // a strafing column down the lane through the led point: sidestep it
                float top = s.y + def.spread * (count - 1) * .5f;
                for (int i = 0; i < count; i++)
                    laid += Lay(def, salvo, i * gap, flight, new Vector2(s.x, top - i * def.spread), from, -1, false);
                break;
            }
            case CannonPattern.Flak:
            {
                // the carrier: harmless, to the split point above the ship; then a fan of fragments on the side away from the way out
                float split = flight * GroundCannonTuning.FlakSplitShare;
                Vector2 burst = s + new Vector2(0f, .9f);
                int carrier = Slot();
                if (carrier < 0) break;
                Put(carrier, def, salvo, 0f, split, burst, from, -1, true);
                laid++;
                float turn = ((float)rng.NextDouble() - .5f) * .5f;
                for (int i = 0; i < count; i++)
                {
                    // one on the led point, the rest fanned out behind it
                    float a = turn + (i - 1 - (count - 2) * .5f) * (2.6f / Mathf.Max(1, count - 1));
                    Vector2 o = i == 0 ? Vector2.zero : new Vector2(-open * Mathf.Cos(a), Mathf.Sin(a) * .9f) * def.spread;
                    int k = Slot();
                    if (k < 0) break;
                    Put(k, def, salvo, split + i * gap, flight - split, new Vector2(s.x + o.x, Mathf.Clamp(s.y + o.y, zoneBottom - .4f, zoneTop + .6f)), burst, carrier, false);
                    laid++;
                }
                break;
            }
            case CannonPattern.Volley:
            {
                // a row from the led point running off AWAY from the way out
                for (int i = 0; i < count; i++)
                    laid += Lay(def, salvo, i * gap, flight, new Vector2(s.x - open * i * def.spread, s.y), from, -1, false);
                break;
            }
            case CannonPattern.Walk:
            {
                // a slanted line walking down the lane and across the led point, leaning away from the way out
                float mid = (count - 1) * .5f;
                for (int i = 0; i < count; i++)
                    laid += Lay(def, salvo, i * gap, flight, new Vector2(s.x - open * (i - mid) * def.spread * .45f, s.y + (mid - i) * def.spread), from, -1, false);
                break;
            }
            case CannonPattern.Curtain:
            {
                // a wall across the whole lane with one gap near the ship but not on it, landing from the far side inward
                float gapHalf = GroundCannonTuning.CurtainGap * .5f + def.radius;
                float g = s.x + open * (GroundCannonTuning.CurtainNear + (float)rng.NextDouble() * .3f);
                g = Mathf.Clamp(g, -laneHalf + GroundCannonTuning.CurtainGap * .5f, laneHalf - GroundCannonTuning.CurtainGap * .5f);
                float edge = laneHalf + def.radius;
                int n = 0;
                for (float x = -edge; x <= edge + 1e-3f; x += def.spread)
                {
                    if (Mathf.Abs(x - g) < gapHalf) continue;
                    laid += Lay(def, salvo, n++ * gap, flight, new Vector2(x, s.y), from, -1, false);
                }
                break;
            }
            case CannonPattern.Ring:
            {
                // a ring round the led point, landing round the clock: hold your ground inside it
                float turn = (float)rng.NextDouble() * 6.283f;
                for (int i = 0; i < count; i++)
                {
                    float a = turn + i * 6.283f / count;
                    laid += Lay(def, salvo, i * gap, flight, s + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * def.spread, from, -1, false);
                }
                break;
            }
        }
        Dropped = 0;
        Budget(new Vector2(Mathf.Clamp(ship.x, -laneHalf, laneHalf), Mathf.Clamp(ship.y, zoneBottom, zoneTop)));
        int fired = 0;
        for (int i = 0; i < shells.Length; i++)
            if (shells[i].on && shells[i].fresh) { shells[i].fresh = false; fired++; }
        Fired = fired;
        TotalLaid += laid; TotalDropped += Dropped;
        return fired;
    }

    int Slot()
    {
        for (int i = 0; i < shells.Length; i++) if (!shells[i].on) return i;
        return -1;
    }

    int Lay(CannonDef def, int salvo, float delay, float flight, Vector2 target, Vector2 from, int parent, bool harmless)
    {
        int k = Slot();
        if (k < 0) return 0;
        Put(k, def, salvo, delay, flight, target, from, parent, harmless);
        return 1;
    }

    void Put(int k, CannonDef def, int salvo, float delay, float flight, Vector2 target, Vector2 from, int parent, bool harmless)
    {
        shells[k] = new CannonShell
        {
            on = true, delay = delay, flight = Mathf.Max(.05f, flight), age = -delay, target = target, from = from, radius = def.radius,
            parent = parent, harmless = harmless, fresh = true, kind = (byte)def.index, salvo = salvo,
        };
    }

    // ---- stepping ----

    // One step: dt is the world's scaled dt (0 under PAUSE: every shell hangs exactly where it is, and nothing is replayed).
    public void Step(float dt, Vector2 ship)
    {
        if (dt <= 0f) return;
        Clock += dt;
        for (int i = 0; i < shells.Length; i++)
        {
            if (!shells[i].on) continue;
            bool unseen = shells[i].ToImpact > GroundCannonTuning.BudgetSight;
            shells[i].age += dt;
            // THE LAST WORD (the live pool only): the instant a shell's landing point becomes known, the walker is flown from
            // where the ship REALLY is through everything known. If this shell would get it, the shell is a DUD: it bursts
            // in the air where it is and never lands. So whatever the salvos overlapping in the air add up to, what lands
            // can be dodged from where the pilot actually is, by walking to the nearest clear spot.
            if (!scratchPool && unseen && shells[i].ToImpact <= GroundCannonTuning.BudgetSight && Armed(shells[i]) && !Survives(ship)) Dud(i);
            if (shells[i].age > shells[i].flight + GroundCannonTuning.LingerSeconds + GroundCannonTuning.BurstSeconds) shells[i].on = false;
        }
    }

    bool scratchPool;
    public int Duds { get; private set; }             // shells of this pool that burst in the air (the last word)
    public static int TotalDuds;

    // Would the walker, from `ship`, get through every landing point it knows right now?
    bool Survives(Vector2 ship)
    {
        const float dt = 1f / 60f;
        float pad = GroundCannonTuning.ShipRadius + GroundCannonTuning.BudgetMargin;
        var sim = Copy();
        for (int i = 0; i < sim.shells.Length; i++)
            if (sim.shells[i].on && !Known(sim.shells[i], GroundCannonTuning.BudgetSight)) sim.shells[i].on = false;
        Vector2 p = new Vector2(Mathf.Clamp(ship.x, -LaneHalf, LaneHalf), ship.y);
        for (float t = 0f; t <= GroundCannonTuning.BudgetSight + GroundCannonTuning.LingerSeconds + dt; t += dt)
        {
            p.x = Mathf.MoveTowards(p.x, sim.SafeX(p, pad + .04f), GroundCannonTuning.BudgetSpeed * dt);
            sim.Step(dt, p);
            if (sim.Hits(p, pad) >= 0) return false;
        }
        return true;
    }

    // The shell bursts where it is, now, small as it is, and is gone.
    void Dud(int i)
    {
        float h = Mathf.Clamp01(shells[i].H);
        shells[i].target = Vector2.LerpUnclamped(shells[i].from, shells[i].target, Path(h));
        shells[i].radius *= Mathf.Max(.25f, Scale(h));
        shells[i].flight = Mathf.Max(.01f, shells[i].age);
        shells[i].spent = true;
        shells[i].dud = true;
        shells[i].age = shells[i].flight + GroundCannonTuning.LingerSeconds;
        Duds++; TotalDuds++;
    }

    // A shell is used up (it hit, or the pilot's blink blast took its hitbox): it plays out as a burst and cannot hit again.
    public void Spend(int i)
    {
        if (i < 0 || i >= shells.Length || !shells[i].on) return;
        shells[i].spent = true;
        if (shells[i].age < shells[i].flight) shells[i].age = shells[i].flight + GroundCannonTuning.LingerSeconds;
    }

    // ---- what the pilot is told, and what would hit ----

    // The first shell that hits a ship of radius `r` at `ship` right now, or -1.
    public int Hits(Vector2 ship, float r)
    {
        for (int i = 0; i < shells.Length; i++)
        {
            if (!Lethal(shells[i])) continue;
            float d = shells[i].radius + r;
            if ((shells[i].target - ship).sqrMagnitude < d * d) return i;
        }
        return -1;
    }

    // An armed shell still to land (or landing).
    public static bool Armed(in CannonShell s)
    {
        return s.on && !s.harmless && !s.spent && s.age <= s.flight + GroundCannonTuning.LingerSeconds;
    }

    // The landing marker is up for this shell: an armed shell in the last MarkerSeconds of its flight.
    public static bool Shown(in CannonShell s) { return Armed(s) && s.ToImpact <= GroundCannonTuning.MarkerSeconds; }

    // The walker knows this shell's landing point: an armed shell `sight` seconds or less from its impact.
    static bool Known(in CannonShell s, float sight) { return Armed(s) && s.ToImpact <= sight; }

    // Is `x` (at the ship's height) clear of every landing point known `sight` seconds ahead, with `pad` round the ship?
    public bool Clear(float x, float y, float pad, float sight = GroundCannonTuning.BudgetSight)
    {
        for (int i = 0; i < shells.Length; i++)
        {
            if (!Known(shells[i], sight)) continue;
            float d = shells[i].radius + pad;
            float dy = shells[i].target.y - y;
            if (Mathf.Abs(dy) >= d) continue;
            float half = Mathf.Sqrt(d * d - dy * dy);
            if (Mathf.Abs(shells[i].target.x - x) < half) return false;
        }
        return true;
    }

    // THE SAFE LANE: the x nearest the ship, inside its lane, that no known landing point covers at the ship's height
    // (pad = the ship's radius plus a margin). The ship's own x when it is already clear, or when the whole lane is covered
    // at this height (never for a budgeted salvo).
    public float SafeX(Vector2 ship, float pad, float sight = GroundCannonTuning.BudgetSight)
    {
        float x = Mathf.Clamp(ship.x, -LaneHalf, LaneHalf);
        if (Clear(x, ship.y, pad, sight)) return x;
        // the two edges of the discs covering the ship, exactly (with SafeSlack to spare): the nearer one inside the lane.
        // Exact edges, not a search: the choice cannot flip as the ship walks toward it, however thin the lane it leads to.
        float need = pad + SafeSlack;
        float l = Push(x, ship.y, need, -1f, sight), r = Push(x, ship.y, need, 1f, sight);
        bool lo = l >= -LaneHalf, ro = r <= LaneHalf;
        if (lo && ro) return x - l <= r - x ? l : r;
        if (lo) return l;
        if (ro) return r;
        return x;
    }
    public const float SafeSlack = .1f;

    // From x, the first spot in direction `dir` that no known landing point covers at height y (with `pad` round the ship).
    float Push(float x, float y, float pad, float dir, float sight)
    {
        for (int pass = 0; pass < shells.Length + 1; pass++)
        {
            bool moved = false;
            for (int i = 0; i < shells.Length; i++)
            {
                if (!Known(shells[i], sight)) continue;
                float d = shells[i].radius + pad, dy = shells[i].target.y - y;
                if (Mathf.Abs(dy) >= d) continue;
                float half = Mathf.Sqrt(d * d - dy * dy);
                if (Mathf.Abs(shells[i].target.x - x) < half) { x = shells[i].target.x + dir * (half + 1e-3f); moved = true; }
            }
            if (!moved) break;
        }
        return x;
    }

    // ---- the budget ----

    // Flies the walker through a copy of the whole pool and drops every FRESH shell that would hit it (see the header) --
    // and, when the new salvo walks it into a shell that was already in the air (one it would not have met without the
    // salvo), the fresh shell that pushed it there: the one that landed last before that hit, nearest the walker. So adding a
    // salvo never makes what is already flying any harder. The pool's own state is left as laid out, less the dropped shells.
    void Budget(Vector2 ship)
    {
        float pad = GroundCannonTuning.ShipRadius + GroundCannonTuning.BudgetMargin;
        // what the walker meets with none of the new salvo in the air: not this salvo's doing
        long met = Walk(ship, pad, false, out _, out _);
        for (int pass = 0; pass < shells.Length; pass++)
        {
            int hit; Vector2 at;
            Walk(ship, pad, true, out hit, out at, met);
            if (hit < 0) return;
            if (!shells[hit].fresh)
            {
                // pushed into an old shell: take out the fresh shell nearest the place it happened, among those landing by then
                int push = -1; float best = float.MaxValue;
                float when = shells[hit].ToImpact;
                for (int i = 0; i < shells.Length; i++)
                {
                    if (!shells[i].on || !shells[i].fresh || shells[i].harmless || shells[i].ToImpact > when + GroundCannonTuning.SightSeconds) continue;
                    float d = (shells[i].target - at).sqrMagnitude;
                    if (d < best) { best = d; push = i; }
                }
                if (push < 0)
                    for (int i = 0; i < shells.Length && push < 0; i++) if (shells[i].on && shells[i].fresh && !shells[i].harmless) push = i;
                if (push < 0) return;
                hit = push;
            }
            shells[hit].on = false;
            Dropped++;
        }
    }

    // One walk of the budget's walker through a copy of the pool (with or without the fresh shells). Returns the old shells
    // it met as bits; `hit`: the first shell that counts against the new salvo (a fresh one, or an old one not in `allowed`).
    long Walk(Vector2 ship, float pad, bool withFresh, out int hit, out Vector2 at, long allowed = 0L)
    {
        const float dt = 1f / 40f;
        var sim = Copy();
        float until = 0f;
        for (int i = 0; i < sim.shells.Length; i++)
        {
            if (!sim.shells[i].on) continue;
            if (!withFresh && sim.shells[i].fresh) { sim.shells[i].on = false; continue; }
            until = Mathf.Max(until, sim.shells[i].ToImpact + GroundCannonTuning.LingerSeconds);
        }
        Vector2 p = ship;
        long met = 0L;
        hit = -1; at = p;
        for (float t = 0f; t <= until + dt; t += dt)
        {
            p.x = Mathf.MoveTowards(p.x, sim.SafeX(p, pad + .04f), GroundCannonTuning.BudgetSpeed * dt);
            sim.Step(dt, p);
            int h = sim.Hits(p, pad);
            while (h >= 0)
            {
                bool old = !sim.shells[h].fresh;
                if (old) met |= 1L << h;
                if (withFresh && (!old || (allowed & (1L << h)) == 0L)) { hit = h; at = p; return met; }
                sim.shells[h].spent = true;
                h = sim.Hits(p, pad);
            }
        }
        return met;
    }

    // (one scratch pool for the budget: firing allocates nothing)
    static CannonVolley scratch;
    CannonVolley Copy()
    {
        if (scratch == null || scratch == this) scratch = new CannonVolley { scratchPool = true };
        var c = scratch;
        c.Def = Def; c.LaneHalf = LaneHalf; c.FlightScale = FlightScale; c.Clock = 0f;
        System.Array.Copy(shells, c.shells, shells.Length);
        return c;
    }
}
