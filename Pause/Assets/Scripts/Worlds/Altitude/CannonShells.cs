using UnityEngine;

// THE CANNON BARRAGE as plain numbers (GroundCannonTuning; docs/altitude-change.md): no Unity objects, so the tests and the
// fairness budget fly exactly what the game flies. GroundCannons draws it and arms the hitboxes it says are lethal.
//
// THE SHELL. It leaves the muzzle `delay` seconds after its salvo was laid and arrives `flight` seconds later (.62-1.01 s:
// its type's .55-.9 s x RiseStretch) at `target`, a fixed point of the play layer. With h = (time since launch) / flight and
// u = Progress(h), the share of its WAY it has come (it eases out of the barrel over the first RiseEase of the flight, then
// flies at its old steady speed: GroundCannonTuning.RiseStretch; a flak's fragment, flying on from its split, has u = h):
//
//     drawn at    = Path(u) of the way from its muzzle to its landing point
//     drawn size  = Scale(u) = 1 / (1/StartScale - (1/StartScale - 1) c(u)), c = 1 - (1-u)^2: .1 at the muzzle, 1 on arrival:
//                   1 / its distance from the camera, the distance closing fast and easing in -- a third half-way, nine
//                   tenths at 90%, and no balloon at the end (capped besides: GroundCannonTuning.DrawnSize)
//     it can hit  only from u >= HitFrom (.971: GroundCannonTuning), its dangerous moment, whatever its drawn size, until
//                 LingerSeconds after arrival
//
// so a .75 s type flies .84 s, is harmless for the first .82 s and can hit for the last .02 s plus the .07 s impact frame --
// the same last .02 s as before the slow rise, at the same speed.
//
// WHAT THE PILOT IS TOLD. The cannon's muzzle glints GlintSeconds before its salvo; every shell is seen coming the whole
// flight; and a small faint landing marker shows for the last MarkerSeconds (.3 s). No bullseye, no long lock.
//
// THE SALVO. One cannon's salvo is a SHAPE with a way out, laid all at once and fired in VOLLEYS like its art: one shell from
// each of its tubes at once, each from its own mouth (a battery's three tubes: three at a time), the volleys tubes x `gap`
// apart (the barrage's cadence: .1 s early in the pass, .05 s at its end -- the same shells a second, whatever the tubes): a column strafing through the ship (the long guns: sidestep it), a row
// running off to one side, a slanted walking line, a wall with a gap, a ring round the ship, a fan of fragments. Salvos from
// different cannons overlap in the air: every shell of every cannon lives in the one pool below.
//
// THE BUDGET (Add -> Budget): before a salvo is fired, a walker slower than the ship (BudgetSpeed 5 u/s; the ship flies 7,
// and its pilot can PAUSE and blink besides) flies the whole pool -- everything already in the air plus the new salvo -- from
// where the ship is. It knows a landing point only BudgetSight (SightSeconds less BudgetReaction: .33 s) before the impact,
// and walks to SafeX: the nearest spot of the lane none of the points it knows covers. A NEW shell that would hit that
// walker is dropped from the salvo, so what IS fired can always be dodged: its tube still fires it, as a harmless AIRBURST
// half-way up (a volley is always one shell a tube). TotalLaid / TotalDropped count both (the drop rate).
//
// AIRBURSTS. Every flak fragment and every BurstEvery-th volley of the other guns bursts in the air at its point -- flash,
// smoke puff, shrapnel ring (GroundCannons) -- and can hit only within BurstRadius of it.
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
    public byte tube;          // the tube it left (its cannon's CannonDef.TubeX), and its volley: one shell a tube at once
    public byte volley;
    public bool burst;         // it ends as an AIRBURST (flash, smoke puff, shrapnel ring), at BurstRadius if it can hit
    public bool dropped;       // the budget took it out of its volley: it still leaves its tube, a harmless burst short of the ship
    public bool eased;         // it left a muzzle: it eases out of the barrel (the slow rise); a flak's fragment does not

    public float U => UAt(H);  // the share of its way it has come (CannonVolley.Progress)
    public float UAt(float h) { return eased ? CannonVolley.Progress(h) : Mathf.Clamp01(h); }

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
    public float length;      // this glint's length (CannonDef.Glint; 0: GlintSeconds)
    public float Length => length > 0f ? length : GroundCannonTuning.GlintSeconds;
    public bool Done => aiming && clock >= Length;

    static Vector2 InLane(Vector2 ship, float laneHalf) { return new Vector2(Mathf.Clamp(ship.x, -laneHalf, laneHalf), ship.y); }

    public void Idle(float dt, Vector2 ship, float laneHalf)
    {
        if (dt > 0f) dot = Vector2.MoveTowards(dot, InLane(ship, laneHalf), GroundCannonTuning.IdleTrackSpeed * dt);
    }

    public void Begin() { Begin(GroundCannonTuning.GlintSeconds); }
    public void Begin(float seconds) { aiming = true; clock = 0f; length = seconds; }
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
    public static void ResetTotals() { TotalLaid = 0; TotalDropped = 0; TotalDuds = 0; TotalGusted = 0; }

    // ---- the shell's size and its hit window ----

    // Its drawn size, x its full size, `h` of the way: 1 / its distance from the camera (strictly rising, .1 .. 1). The
    // distance closes fast at first and eases in at the end (1 - (1-h)^2), so it reads as coming up at you all the way
    // and settles at the ship's row instead of ballooning in its last frames.
    public static float Scale(float h)
    {
        h = Mathf.Clamp01(h);
        float far = 1f / GroundCannonTuning.StartScale;
        return 1f / (far - (far - 1f) * Closed(h));
    }
    // How much of the distance it has closed, `h` of the way.
    public static float Closed(float h) { h = Mathf.Clamp01(h); return 1f - (1f - h) * (1f - h); }

    // The share of its way from which the shell can hit (its dangerous moment: not its drawn size).
    public const float HitFrom = GroundCannonTuning.HitFrom;

    // Can this shell hit right now? Only launched, armed (not a carrier, not spent), at full size, and not past the impact frame.
    public static bool Lethal(in CannonShell s)
    {
        if (!s.on || s.harmless || s.spent || !s.Launched) return false;
        return s.U >= HitFrom && s.age <= s.flight + GroundCannonTuning.LingerSeconds;
    }

    // Its age when it can first hit (u = HitFrom): the hit window's opening, for whoever plans round it (EliteEvasion).
    public static float HitAge(in CannonShell s) { return s.flight * (s.eased ? Unprogress(HitFrom) : HitFrom); }

    // Where along its path a launched shell is drawn (0 at the muzzle .. 1 at its landing point), `u` of its way: straight,
    // so where it is heading can be read off its flight.
    public static float Path(float u) { return Mathf.Clamp01(u); }

    // THE SLOW RISE (GroundCannonTuning.RiseStretch, RiseEase): the share of its way a shell from a muzzle has come, `h` of its
    // (stretched) flight. Its speed rises steadily from RiseStartSpeed of the old steady speed to that speed over the first
    // RiseEase of the flight; from there on it is that speed exactly (slope RiseStretch in h), arriving as it always did.
    public static float Progress(float h)
    {
        h = Mathf.Clamp01(h);
        float s = GroundCannonTuning.RiseStretch, a = GroundCannonTuning.RiseEase, s0 = s * GroundCannonTuning.RiseStartSpeed;
        if (h >= a) return 1f - s * (1f - h);
        return s0 * h + (s - s0) * h * h / (2f * a);
    }

    // The h at which a shell from a muzzle has come `u` of its way (Progress's inverse).
    public static float Unprogress(float u)
    {
        u = Mathf.Clamp01(u);
        float s = GroundCannonTuning.RiseStretch, a = GroundCannonTuning.RiseEase, s0 = s * GroundCannonTuning.RiseStartSpeed;
        if (u >= Progress(a)) return 1f - (1f - u) / s;
        float k = (s - s0) / (2f * a);
        return (-s0 + Mathf.Sqrt(s0 * s0 + 4f * k * u)) / (2f * k);
    }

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
        Clock = 0f; Fired = 0; Dropped = 0; Salvos = 0; Duds = 0; Gusted = 0;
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
    // side, y kept in [zoneBottom, zoneTop], aimed at `aim` (the led point) and leaving from `from` (every tube's mouth: tests,
    // previews); then runs the pool through the budget. `loopFactor`: LoopDifficulty.Current (1 on the first loop).
    // `intensity`: 0 at the start of the pass .. 1 at its end (the gap between shells, how many a salvo has). Returns the
    // shells fired.
    public int Add(CannonDef def, Vector2 aim, Vector2 ship, Vector2 from, float laneHalf, float zoneBottom, float zoneTop, System.Random rng, float loopFactor, float intensity)
    {
        oneMouth[0] = from;
        return Add(def, aim, ship, oneMouth, 1, laneHalf, zoneBottom, zoneTop, rng, loopFactor, intensity);
    }
    static readonly Vector2[] oneMouth = new Vector2[1];
    static readonly int[] carriers = new int[GroundCannonTuning.MaxTubes];

    // THE VOLLEYS (user: "each cannon will fire like their art, 3 heards 3 shots at a time"): the salvo's shells go out a
    // volley at a time -- one shell from each of its tubes at once, each from its own mouth (`mouths[k]`, world points;
    // `mouthCount` of them, repeated if fewer than its tubes) -- the volleys VolleyGap (tubes x ShotGap) apart.
    public int Add(CannonDef def, Vector2 aim, Vector2 ship, Vector2[] mouths, int mouthCount, float laneHalf, float zoneBottom, float zoneTop, System.Random rng, float loopFactor, float intensity)
    {
        if (!Busy) Clock = 0f;
        Def = def;
        LaneHalf = laneHalf;
        FlightScale = GroundCannonTuning.FlightScale(loopFactor);
        mz = mouths; mzN = Mathf.Max(1, Mathf.Min(mouthCount, mouths != null ? mouths.Length : 0));
        if (mouths == null || mouths.Length == 0) { oneMouth[0] = Vector2.zero; mz = oneMouth; mzN = 1; }
        tubes = def.Tubes;
        // its type's flight (the old one), and the muzzle shells' -- stretched by the slow rise, arriving at the same speed
        float steady = Mathf.Max(GroundCannonTuning.MinFlight, def.flight * FlightScale);
        float flight = steady * GroundCannonTuning.RiseStretch;
        float gap = GroundCannonTuning.ShotGap(intensity);
        vgap = GroundCannonTuning.VolleyGap(def, intensity);
        int count = GroundCannonTuning.SalvoShells(def, intensity, loopFactor);
        float y = Mathf.Clamp(aim.y, zoneBottom, zoneTop);
        var s = new Vector2(Mathf.Clamp(aim.x, -laneHalf, laneHalf), y);
        // the open side: where the ship has more of the lane to leave into; the salvo is shaped to leave that way out
        float open = ship.x > .15f ? -1f : ship.x < -.15f ? 1f : (rng.Next(2) == 0 ? -1f : 1f);
        int salvo = ++Salvos;
        int laid = 0, n = 0;
        Full = false;
        switch (def.pattern)
        {
            case CannonPattern.Heavy:
            case CannonPattern.Tracker:
            {
                // a strafing column down the lane through the led point: sidestep it
                float top = s.y + def.spread * (count - 1) * .5f;
                for (int i = 0; i < count; i++)
                    laid += Shot(def, salvo, n++, flight, new Vector2(s.x, top - i * def.spread));
                break;
            }
            case CannonPattern.Flak:
            {
                // the carriers, one from each tube: harmless, to their split points above the ship; then a fan of fragments
                // on the side away from the way out, each from its carrier's split, every one an AIRBURST (the carriers rise
                // slowly out of the barrel; the fragments fly on from the split at the old pace)
                float split = flight * GroundCannonTuning.FlakSplitShare, fragment = steady * (1f - GroundCannonTuning.FlakSplitShare);
                int made = 0;
                for (int k = 0; k < tubes; k++)
                {
                    Vector2 burst = s + new Vector2((k - (tubes - 1) * .5f) * .5f, .9f);
                    int c = Slot();
                    if (c < 0) break;
                    Put(c, def, salvo, 0f, split, burst, Mouth(k), -1, true);
                    shells[c].tube = (byte)k;
                    carriers[made++] = c;
                    laid++;
                }
                if (made == 0) break;
                float turn = ((float)rng.NextDouble() - .5f) * .5f;
                for (int i = 0; i < count; i++)
                {
                    // one on the led point, the rest fanned out behind it
                    float a = turn + (i - 1 - (count - 2) * .5f) * (2.6f / Mathf.Max(1, count - 1));
                    Vector2 o = i == 0 ? Vector2.zero : new Vector2(-open * Mathf.Cos(a), Mathf.Sin(a) * .9f) * def.spread;
                    int k = Slot();
                    if (k < 0) break;
                    int c = carriers[i % made];
                    Put(k, def, salvo, split + i * gap, fragment, new Vector2(s.x + o.x, Mathf.Clamp(s.y + o.y, zoneBottom - .4f, zoneTop + .6f)), shells[c].target, c, false);
                    Burst(k);
                    laid++;
                }
                break;
            }
            case CannonPattern.Volley:
            {
                // a row from the led point running off AWAY from the way out
                for (int i = 0; i < count; i++)
                    laid += Shot(def, salvo, n++, flight, new Vector2(s.x - open * i * def.spread, s.y));
                break;
            }
            case CannonPattern.Walk:
            {
                // a slanted line walking down the lane and across the led point, leaning away from the way out
                float mid = (count - 1) * .5f;
                for (int i = 0; i < count; i++)
                    laid += Shot(def, salvo, n++, flight, new Vector2(s.x - open * (i - mid) * def.spread * .45f, s.y + (mid - i) * def.spread));
                break;
            }
            case CannonPattern.Curtain:
            {
                // a wall across the whole lane with one gap near the ship but not on it, landing from the far side inward
                float gapHalf = GroundCannonTuning.CurtainGap * .5f + def.radius;
                float g = s.x + open * (GroundCannonTuning.CurtainNear + (float)rng.NextDouble() * .3f);
                g = Mathf.Clamp(g, -laneHalf + GroundCannonTuning.CurtainGap * .5f, laneHalf - GroundCannonTuning.CurtainGap * .5f);
                float edge = laneHalf + def.radius;
                for (float x = -edge; x <= edge + 1e-3f; x += def.spread)
                {
                    if (Mathf.Abs(x - g) < gapHalf) continue;
                    laid += Shot(def, salvo, n++, flight, new Vector2(x, s.y));
                }
                // (the wall's last volley filled: every tube fires -- a tube with no place on the wall bursts high, harmless)
                while (n % tubes != 0)
                {
                    int k = Shot(def, salvo, n, flight, s) > 0 ? lastLaid : -1;
                    n++;
                    if (k >= 0) Drop(k, false);
                }
                break;
            }
            case CannonPattern.Rail:
            {
                // the multi-tap: every slug on the SAME led point, RailTapGap apart (leave the spot and stay off it)
                for (int i = 0; i < count; i++)
                {
                    int got = Shot(def, salvo, n++, flight, s);
                    if (got > 0) { shells[lastLaid].delay = i * GroundCannonTuning.RailTapGap; shells[lastLaid].age = -shells[lastLaid].delay; shells[lastLaid].burst = false; shells[lastLaid].radius = def.radius; }
                    laid += got;
                }
                break;
            }
            case CannonPattern.Cross:
            {
                // an X round the led point: the centre first, then the arms outward along the diagonals (sidestep along the row)
                laid += Shot(def, salvo, n++, flight, s);
                for (int i = 1; i < count; i++)
                {
                    int arm = (i - 1) % 4, step = 1 + (i - 1) / 4;
                    float sx = (arm & 1) == 0 ? -1f : 1f, sy = (arm & 2) == 0 ? 1f : -1f;
                    laid += Shot(def, salvo, n++, flight, new Vector2(s.x + sx * step * def.spread, Mathf.Clamp(s.y + sy * step * def.spread, zoneBottom - .4f, zoneTop + .6f)));
                }
                break;
            }
            case CannonPattern.Bracket:
            {
                // the ranging pair either side of the led point, then the killing shell on it BracketDelay later
                float off = def.spread * GroundCannonTuning.BracketSpread;
                int pairs = Mathf.Max(1, (count - 1) / 2);
                for (int i = 0; i < pairs; i++)
                {
                    float o = off * (1f + i * .55f);
                    laid += Shot(def, salvo, n++, flight, new Vector2(Mathf.Clamp(s.x - o, -laneHalf, laneHalf), s.y));
                    laid += Shot(def, salvo, n++, flight, new Vector2(Mathf.Clamp(s.x + o, -laneHalf, laneHalf), s.y));
                }
                // the killing shell(s) on the led point (a long salvo's extra ones follow it a shot gap apart)
                for (int i = 0, kills = Mathf.Max(1, count - 2 * pairs); i < kills; i++)
                {
                    int got = Shot(def, salvo, n++, flight, s);
                    if (got > 0)
                    {
                        float at = shells[lastLaid].delay + GroundCannonTuning.BracketDelay;
                        shells[lastLaid].delay = at; shells[lastLaid].age = -at; shells[lastLaid].burst = false; shells[lastLaid].radius = def.radius;
                    }
                    laid += got;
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
                    laid += Shot(def, salvo, n++, flight, s + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * def.spread);
                }
                break;
            }
        }
        Dropped = 0;
        Budget(new Vector2(Mathf.Clamp(ship.x, -laneHalf, laneHalf), Mathf.Clamp(ship.y, zoneBottom, zoneTop)));
        int fired = 0;
        for (int i = 0; i < shells.Length; i++)
            if (shells[i].on && shells[i].fresh) { shells[i].fresh = false; if (!shells[i].dropped) fired++; }
        Fired = fired;
        TotalLaid += laid; TotalDropped += Dropped;
        return fired;
    }

    // this salvo's mouths and its volleys
    Vector2[] mz = oneMouth;
    int mzN = 1, tubes = 1, lastLaid = -1;
    float vgap;
    Vector2 Mouth(int k) { return mz[k % mzN]; }

    // The salvo's `n`-th shell: from tube n % tubes, in volley n / tubes (all of a volley's at once); every BurstEvery-th
    // volley bursts in the air. 1 if laid.
    int Shot(CannonDef def, int salvo, int n, float flight, Vector2 target)
    {
        int k = Slot();
        if (k < 0) return 0;
        int v = n / tubes;
        Put(k, def, salvo, v * vgap, flight, target, Mouth(n % tubes), -1, false);
        shells[k].tube = (byte)(n % tubes);
        shells[k].volley = (byte)Mathf.Min(255, v);
        if (v % GroundCannonTuning.BurstEvery == GroundCannonTuning.BurstEvery - 1) Burst(k);
        lastLaid = k;
        return 1;
    }

    // An airburst: it bursts at its point instead of coming down, hitting only within BurstRadius.
    void Burst(int k)
    {
        shells[k].burst = true;
        shells[k].radius = Mathf.Min(shells[k].radius, GroundCannonTuning.BurstRadius);
    }

    // Taken out of its volley: it still leaves its tube, but bursts AirburstShare of the way, harmless and nowhere near the ship.
    void Drop(int k, bool counted)
    {
        float share = GroundCannonTuning.AirburstShare;
        shells[k].target = Vector2.LerpUnclamped(shells[k].from, shells[k].target, share);
        shells[k].flight = Mathf.Max(.05f, shells[k].flight * share);
        shells[k].harmless = true;
        shells[k].burst = true;
        shells[k].dropped = true;
        if (counted) Dropped++;
    }

    int Slot()
    {
        for (int i = 0; i < shells.Length; i++) if (!shells[i].on) return i;
        Full = true;
        return -1;
    }
    public bool Full { get; private set; }   // the last salvo found the pool full (a volley may be short a shell)

    void Put(int k, CannonDef def, int salvo, float delay, float flight, Vector2 target, Vector2 from, int parent, bool harmless)
    {
        shells[k] = new CannonShell
        {
            on = true, delay = delay, flight = Mathf.Max(.05f, flight), age = -delay, target = target, from = from, radius = def.radius,
            parent = parent, harmless = harmless, fresh = true, kind = (byte)def.index, salvo = salvo, eased = parent < 0,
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
        BurstHere(i);
        Duds++; TotalDuds++;
    }

    void BurstHere(int i)
    {
        float u = shells[i].U;
        shells[i].target = Vector2.LerpUnclamped(shells[i].from, shells[i].target, Path(u));
        shells[i].radius *= Mathf.Max(.25f, Scale(u));
        shells[i].flight = Mathf.Max(.01f, shells[i].age);
        shells[i].spent = true;
        shells[i].dud = true;
        shells[i].burst = true;
        shells[i].age = shells[i].flight + GroundCannonTuning.LingerSeconds;
    }

    public int Gusted { get; private set; }           // shells of this pool a gust burst in the air (the player's doing)
    public static int TotalGusted;

    // THE GUST (Dove's Gale Wings): an armed shell in flight is caught by the gust and bursts where it is drawn, small as
    // it is, exactly like a dud: spent, so never Armed, Lethal or Shown again -- its landing marker and hitbox go, and it
    // burns nothing. Counted as Gusted, not as a dud: it is the player's doing, not the fairness budget's.
    public bool GustBurst(int i)
    {
        if (i < 0 || i >= shells.Length || !shells[i].Launched || !Armed(shells[i])) return false;
        BurstHere(i);
        Gusted++; TotalGusted++;
        return true;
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
            if (shells[hit].parent < 0) Drop(hit, true);   // (its tube still fires: a harmless burst short of the ship)
            else { shells[hit].on = false; Dropped++; }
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
