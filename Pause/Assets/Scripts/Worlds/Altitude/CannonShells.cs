using UnityEngine;

// ONE CANNON VOLLEY as plain numbers (GroundCannonTuning; docs/altitude-change.md): no Unity objects, so the tests and the
// fairness budget fly exactly what the game flies. GroundCannons draws it and arms the hitboxes it says are lethal.
//
// THE SHELL. It leaves the muzzle `delay` seconds into the volley and arrives `flight` seconds later at `target`, a fixed
// point of the play layer shown by its reticle from the volley's first instant. With h = (time since launch) / flight:
//
//     drawn size  = Scale(h) = StartScale + (1 - StartScale) * h^GrowPower        .12 at the muzzle, 1 on arrival
//     it can hit  only while Scale(h) >= FullSize (.9), i.e. h >= HitFrom = ((FullSize - Start) / (1 - Start))^(1 / GrowPower)
//                 = .947, and until LingerSeconds after arrival
//
// so on a 1.9 s flight the shell is harmless for the first 1.80 s and can hit for the last .10 s plus the .07 s impact frame:
// the far, small part of the flight never hits, and the grow -- slow, then a swell -- reads as "about to arrive".
//
// THE BUDGET (Begin -> Budget): before a volley is fired, a walker slower than any real pilot (BudgetSpeed 3.2 u/s after
// BudgetReaction .25 s, a circle BudgetMargin fatter than the ship) flies it from where the ship is, walking to SafeX -- the
// nearest spot of the lane no reticle covers. A shell that would hit that walker is dropped from the volley, so the volley
// that IS fired can always be dodged by walking to the telegraphed safe lane.
public struct CannonShell
{
    public bool on;
    public float delay;        // seconds into the volley it launches (a Flak fragment: when its parent splits)
    public float flight;       // launch -> arrival
    public float age;          // seconds since launch (< 0: not launched yet)
    public Vector2 target;     // where it arrives (the reticle)
    public float radius;       // hit radius at full size
    public bool harmless;      // a Flak's carrier: it flies to the split point and never hits
    public bool tracking;      // its reticle still follows the ship (a Tracker before the lock)
    public int parent;         // the carrier a fragment splits from (-1: fired from the muzzle)
    public bool spent;         // it hit, or its hitbox was destroyed: drawn as a burst, never lethal again

    public bool Launched => age >= 0f;
    public float H => flight > 0f ? age / flight : 1f;
    public bool Arrived => age >= flight;
}

// A TRACKER'S AIM (GroundCannonTuning: AimSeconds, LockSeconds, TrackSpeed): the aim point -- the laser dot, in the ship's row --
// that the turret's barrel points at. Idle, it drifts after the ship (IdleTrackSpeed). Aiming, it chases the ship at TrackSpeed
// for AimSeconds: slower than any ship flies, so a ship moving sideways always leaves it behind. Then it LOCKS: for LockSeconds
// it does not move at all, and the volley is fired at it. Plain numbers, stepped with the world's scaled dt (a PAUSE holds it).
public struct CannonAim
{
    public Vector2 dot;
    public float clock;
    public bool aiming;

    public bool Locked => aiming && clock >= GroundCannonTuning.AimSeconds;
    public bool Done => aiming && clock >= GroundCannonTuning.AimSeconds + GroundCannonTuning.LockSeconds;

    static Vector2 InLane(Vector2 ship, float laneHalf) { return new Vector2(Mathf.Clamp(ship.x, -laneHalf, laneHalf), ship.y); }

    public void Idle(float dt, Vector2 ship, float laneHalf)
    {
        if (dt > 0f) dot = Vector2.MoveTowards(dot, InLane(ship, laneHalf), GroundCannonTuning.IdleTrackSpeed * dt);
    }

    public void Begin() { aiming = true; clock = 0f; }
    public void End() { aiming = false; clock = 0f; }

    // One step of an aim under way. True once the lock has been held and it is time to fire.
    public bool Step(float dt, Vector2 ship, float laneHalf)
    {
        if (!aiming || dt <= 0f) return Done;
        if (!Locked) dot = Vector2.MoveTowards(dot, InLane(ship, laneHalf), GroundCannonTuning.TrackSpeed * dt);
        clock += dt;
        return Done;
    }
}

public sealed class CannonVolley
{
    public readonly CannonShell[] shells = new CannonShell[GroundCannonTuning.MaxShells];
    public CannonDef Def { get; private set; }
    public float Clock { get; private set; }          // seconds since the volley was fired
    public int Fired { get; private set; }            // shells in the volley as fired (after the budget)
    public int Dropped { get; private set; }          // shells the budget took out
    public float LaneHalf { get; private set; }
    public float FlightScale { get; private set; } = 1f;

    // ---- the shell's size and its hit window ----

    public static float Scale(float h)
    {
        h = Mathf.Clamp01(h);
        return GroundCannonTuning.StartScale + (1f - GroundCannonTuning.StartScale) * Mathf.Pow(h, GroundCannonTuning.GrowPower);
    }

    // The share of the flight from which the shell is full size.
    public static float HitFrom =>
        Mathf.Pow((GroundCannonTuning.FullSize - GroundCannonTuning.StartScale) / (1f - GroundCannonTuning.StartScale), 1f / GroundCannonTuning.GrowPower);

    // Can this shell hit right now? Only launched, armed (not a carrier, not spent), at full size, and not past the impact frame.
    public static bool Lethal(in CannonShell s)
    {
        if (!s.on || s.harmless || s.spent || !s.Launched) return false;
        return s.H >= HitFrom && s.age <= s.flight + GroundCannonTuning.LingerSeconds;
    }

    // Where along its path a launched shell is drawn (0 at the muzzle .. 1 at the reticle): it leaves fast and hangs.
    public static float Path(float h)
    {
        h = Mathf.Clamp01(h);
        return 1f - (1f - h) * (1f - h);
    }

    public bool Busy
    {
        get { for (int i = 0; i < shells.Length; i++) if (shells[i].on) return true; return false; }
    }

    // Any shell still to arrive (a burst playing out is not a threat).
    public bool Threat
    {
        get { for (int i = 0; i < shells.Length; i++) if (shells[i].on && !shells[i].spent && !shells[i].harmless && shells[i].age <= shells[i].flight + GroundCannonTuning.LingerSeconds) return true; return false; }
    }

    public int Live
    {
        get { int n = 0; for (int i = 0; i < shells.Length; i++) if (shells[i].on) n++; return n; }
    }

    public void Clear()
    {
        for (int i = 0; i < shells.Length; i++) shells[i] = default(CannonShell);
        Clock = 0f; Fired = 0; Dropped = 0;
    }

    // ---- firing ----

    // Lays the volley out for a ship at `ship` in a lane `laneHalf` wide each side (its reach), y kept in [zoneBottom, zoneTop],
    // then runs it through the budget. `loopFactor`: LoopDifficulty.Current (1 on the first loop).
    public void Begin(CannonDef def, Vector2 ship, float laneHalf, float zoneBottom, float zoneTop, System.Random rng, float loopFactor = 1f)
    {
        Begin(def, ship, ship, laneHalf, zoneBottom, zoneTop, rng, loopFactor);
    }

    // ... aimed at `aim` (a tracker's locked point: where the ship was, or where its lagging dot had got to) with the ship
    // itself at `ship`: the pattern is laid out round the aim, the budget is flown from where the ship really is.
    public void Begin(CannonDef def, Vector2 aim, Vector2 ship, float laneHalf, float zoneBottom, float zoneTop, System.Random rng, float loopFactor = 1f)
    {
        Clear();
        Def = def;
        LaneHalf = laneHalf;
        FlightScale = GroundCannonTuning.FlightScale(loopFactor);
        float flight = Mathf.Max(GroundCannonTuning.MinFlight, def.flight * FlightScale);
        int extra = loopFactor >= 6f ? 1 : 0;
        float y = Mathf.Clamp(aim.y, zoneBottom, zoneTop);
        var s = new Vector2(Mathf.Clamp(aim.x, -laneHalf, laneHalf), y);
        int n = 0;
        switch (def.pattern)
        {
            case CannonPattern.Heavy:
                Add(ref n, 0f, flight, s, def.radius);
                break;
            case CannonPattern.Tracker:
                Add(ref n, 0f, flight, s, def.radius);
                shells[0].tracking = true;
                break;
            case CannonPattern.Flak:
            {
                // the carrier: harmless, to the split point; then the fragments, their discs shown from the launch
                float split = flight * GroundCannonTuning.FlakSplitShare;
                Add(ref n, 0f, split, s + new Vector2(0f, .9f), def.radius * 1.3f);
                shells[0].harmless = true;
                int frags = Mathf.Min(def.shells + extra, shells.Length - 1);
                float turn = (float)rng.NextDouble() * 6.283f;
                for (int i = 0; i < frags; i++)
                {
                    // one in the middle, the rest round it
                    Vector2 o = i == 0 ? Vector2.zero : new Vector2(Mathf.Cos(turn + i * 6.283f / (frags - 1)), Mathf.Sin(turn + i * 6.283f / (frags - 1)) * .8f) * def.spread;
                    int k = n;
                    Add(ref n, split, flight - split, new Vector2(s.x + o.x, Mathf.Clamp(s.y + o.y, zoneBottom - .4f, zoneTop + .6f)), def.radius);
                    shells[k].parent = 0;
                }
                break;
            }
            case CannonPattern.Volley:
            {
                int c = def.shells + extra;
                float dir = rng.Next(2) == 0 ? -1f : 1f;
                for (int i = 0; i < c; i++)
                    Add(ref n, i * def.stagger, flight, new Vector2(s.x + dir * (i - (c - 1) * .5f) * def.spread, s.y), def.radius);
                break;
            }
            case CannonPattern.Walk:
            {
                // from the side with more room, walking toward and past the ship
                int c = def.shells + extra;
                float dir = s.x >= 0f ? 1f : -1f;
                float x0 = s.x - dir * def.spread * (c - 2);
                for (int i = 0; i < c; i++)
                    Add(ref n, i * def.stagger, flight, new Vector2(x0 + dir * i * def.spread, s.y), def.radius);
                break;
            }
            case CannonPattern.Curtain:
            {
                // across the whole lane, one gap near the ship but not on it
                float gapHalf = GroundCannonTuning.CurtainGap * .5f + def.radius;
                float side = rng.Next(2) == 0 ? -1f : 1f;
                float g = s.x + side * (.9f + (float)rng.NextDouble() * .5f);
                if (Mathf.Abs(g) > laneHalf - GroundCannonTuning.CurtainGap * .5f) g = s.x - side * (.9f + (float)rng.NextDouble() * .5f);
                g = Mathf.Clamp(g, -laneHalf + GroundCannonTuning.CurtainGap * .5f, laneHalf - GroundCannonTuning.CurtainGap * .5f);
                float edge = laneHalf + def.radius;
                for (float x = -edge; x <= edge + 1e-3f && n < shells.Length; x += def.spread)
                {
                    if (Mathf.Abs(x - g) < gapHalf) continue;
                    Add(ref n, 0f, flight, new Vector2(x, s.y), def.radius);
                }
                break;
            }
            case CannonPattern.Ring:
            {
                int c = Mathf.Min(def.shells + extra, shells.Length);
                for (int i = 0; i < c; i++)
                {
                    float a = (i + .5f) * 6.283f / c;
                    Add(ref n, 0f, flight, s + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * def.spread, def.radius);
                }
                break;
            }
        }
        Fired = n;
        Budget(new Vector2(Mathf.Clamp(ship.x, -laneHalf, laneHalf), Mathf.Clamp(ship.y, zoneBottom, zoneTop)));
    }

    void Add(ref int n, float delay, float flight, Vector2 target, float radius)
    {
        if (n >= shells.Length) return;
        shells[n++] = new CannonShell { on = true, delay = delay, flight = Mathf.Max(.05f, flight), age = -delay, target = target, radius = radius, parent = -1 };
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
            shells[i].age += dt;
            if (shells[i].tracking)
            {
                if (shells[i].H >= GroundCannonTuning.TrackLockShare) shells[i].tracking = false;   // locked: from here it is a plain shell
                else
                {
                    var to = new Vector2(Mathf.Clamp(ship.x, -LaneHalf, LaneHalf), ship.y);
                    shells[i].target = Vector2.MoveTowards(shells[i].target, to, GroundCannonTuning.TrackSpeed * dt);
                }
            }
            if (shells[i].age > shells[i].flight + GroundCannonTuning.LingerSeconds + GroundCannonTuning.BurstSeconds) shells[i].on = false;
        }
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

    // Is `x` (at the ship's height) clear of every reticle that is showing, with `pad` to spare round the ship?
    public bool Clear(float x, float y, float pad)
    {
        for (int i = 0; i < shells.Length; i++)
        {
            if (!Shown(shells[i])) continue;
            float d = shells[i].radius + pad;
            float dy = shells[i].target.y - y;
            if (Mathf.Abs(dy) >= d) continue;
            float half = Mathf.Sqrt(d * d - dy * dy);
            if (Mathf.Abs(shells[i].target.x - x) < half) return false;
        }
        return true;
    }

    // A reticle is up for this shell: every armed shell of the volley, from the volley's first instant to its impact.
    public static bool Shown(in CannonShell s)
    {
        return s.on && !s.harmless && !s.spent && s.age <= s.flight + GroundCannonTuning.LingerSeconds;
    }

    // THE TELEGRAPHED SAFE LANE: the x nearest the ship, inside its lane, that no showing reticle covers at the ship's height
    // (pad = the ship's radius plus a margin). The ship's own x when it is already clear. When the reticles cover the whole
    // lane at this height (they never do for a budgeted volley), the ship's own x.
    public float SafeX(Vector2 ship, float pad)
    {
        float x = Mathf.Clamp(ship.x, -LaneHalf, LaneHalf);
        if (Clear(x, ship.y, pad)) return x;
        // the two edges of the reticles covering the ship, exactly (with SafeSlack to spare): the nearer one inside the lane.
        // Exact edges, not a search: the choice cannot flip as the ship walks toward it, however thin the lane it leads to.
        float need = pad + SafeSlack;
        float l = Push(x, ship.y, need, -1f), r = Push(x, ship.y, need, 1f);
        bool lo = l >= -LaneHalf, ro = r <= LaneHalf;
        if (lo && ro) return x - l <= r - x ? l : r;
        if (lo) return l;
        if (ro) return r;
        return x;
    }
    public const float SafeSlack = .1f;

    // From x, the first spot in direction `dir` that no showing reticle covers at height y (with `pad` round the ship).
    float Push(float x, float y, float pad, float dir)
    {
        for (int pass = 0; pass < shells.Length + 1; pass++)
        {
            bool moved = false;
            for (int i = 0; i < shells.Length; i++)
            {
                if (!Shown(shells[i])) continue;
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

    // Flies a slow walker through a copy of this volley and drops every shell that would hit it (see the header). The
    // volley's own state is left as laid out (clock 0), less the dropped shells.
    void Budget(Vector2 ship)
    {
        const float dt = 1f / 40f;
        float pad = GroundCannonTuning.ShipRadius + GroundCannonTuning.BudgetMargin;
        for (int pass = 0; pass < shells.Length; pass++)
        {
            var sim = Copy();
            Vector2 p = ship;
            int hit = -1;
            float until = 0f;
            for (int i = 0; i < shells.Length; i++) if (shells[i].on) until = Mathf.Max(until, shells[i].delay + shells[i].flight + GroundCannonTuning.LingerSeconds);
            for (float t = 0f; t <= until + dt && hit < 0; t += dt)
            {
                if (t >= GroundCannonTuning.BudgetReaction) p.x = Mathf.MoveTowards(p.x, sim.SafeX(p, pad + .04f), GroundCannonTuning.BudgetSpeed * dt);
                sim.Step(dt, p);
                hit = sim.Hits(p, pad);
            }
            if (hit < 0) return;
            shells[hit].on = false;
            Dropped++;
        }
    }

    // (one scratch volley for the budget: firing allocates nothing)
    static CannonVolley scratch;
    CannonVolley Copy()
    {
        if (scratch == null || scratch == this) scratch = new CannonVolley();
        var c = scratch;
        c.Def = Def; c.LaneHalf = LaneHalf; c.FlightScale = FlightScale; c.Clock = 0f;
        System.Array.Copy(shells, c.shells, shells.Length);
        return c;
    }
}
