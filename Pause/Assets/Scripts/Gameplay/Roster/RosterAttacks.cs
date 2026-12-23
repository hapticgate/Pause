using UnityEngine;

// THE v3 ATTACKS ON SHARED PRIMITIVES (docs/roster-v3.md). The four new drones, the fifteen new evolutions and the hundred fusions are
// DATA (RosterV3Data: an AtSpec each: kind, aim, status, cadence, count, damage, radius), run by the twelve primitives below:
//
//   Aura    a ring round the ship that ticks          Volley  projectiles from the drone (straight, fan, homing, lob, ring, spiral)
//   Beam    a thin line (a column, to a target, a grid)   Blade   turning arms / swipes round the ship
//   Ball    bouncing orbs                              Trap    mines laid ahead / at the pause point that burst on touch
//   Zone    a standing hazard                          Chain   lightning from enemy to enemy
//   Support a squad buff + a marked target             Summon  pods round the ship that fire
//   Turret  a gun left where the finger lifted         Pulse   a ring that runs out from the ship
//
// The statuses (AtFx): FREEZE (frozen solid, the next hit shatters), BURN, SHOCK (a short chain), PULL (a tug), MARK (+25% from every
// drone), DUST (a kill pays star dust). Fixed pools, built on first use; nothing allocates per frame; nothing runs while the world is
// held (the pause rule). DroneForms.Step calls Step every frame. All numbers are STARTING VALUES in RosterV3Data.
public static class RosterAttacks
{
    const int Cap = DroneSquad.Capacity, MaxBalls = 4, MaxShots = 64, MaxMines = 16, MaxZones = 16, MaxLines = 28, MaxOrbs = 40, MaxRings = 20, GateSize = 64;
    public const float MarkBonus = .25f, Reach = 9f;

    // ---- the ladders: a drone's L1..L7, an evolution's E1..E3, a fusion's one tier ----
    public struct Live { public AtSpec s; public float dmg, radius, every; public int count; }

    public static Live Scaled(DroneType t, int level)
    {
        var row = DroneTypes.Row(t);
        var s = row.spec;
        var r = new Live { s = s, dmg = s.dmg, radius = s.radius, every = s.every, count = Mathf.Max(1, s.count) };
        if (row.cls == DroneClass.Form)
        {
            int L = Mathf.Clamp(level, 1, DroneTypes.MaxLevel);
            r.dmg *= 1f + .22f * (L - 1); r.radius *= 1f + .07f * (L - 1); r.every *= Mathf.Max(.6f, 1f - .05f * (L - 1));
            if (CountGrows(s.kind)) r.count += (L >= 3 ? 1 : 0) + (L >= 5 ? 1 : 0) + (L >= 7 ? 1 : 0);
        }
        else if (row.cls == DroneClass.Evolution)
        {
            int E = Mathf.Clamp(level, 1, DroneTypes.EvoMaxLevel);
            r.dmg *= 1f + .35f * (E - 1); r.radius *= 1f + .06f * (E - 1); r.every *= 1f - .12f * (E - 1);
            if (CountGrows(s.kind) || s.kind == AtKind.Trap || s.kind == AtKind.Turret) r.count += E - 1;
        }
        r.dmg *= AmpMul;
        return r;
    }
    static bool CountGrows(AtKind k) { return k == AtKind.Blade || k == AtKind.Ball || k == AtKind.Beam || k == AtKind.Summon || k == AtKind.Volley; }
    public static int Count(DroneType t, int level) { return Scaled(t, level).count; }
    public static float Radius(DroneType t, int level) { return Scaled(t, level).radius; }

    // AMPLIFIER (+10% a level) and a VANGUARD's support: every drone hits harder
    public static float AmpMul { get { return 1f + Mathf.Max(0f, SquadBonus) + AmplifierBonus(); } }
    public static float AmplifierBonus() { return RunLevel.Active ? RosterTexts.Amplifier(DroneBuild.ActiveLevel(DroneType.Amplifier)) : 0f; }
    public static float SquadBonus { get; private set; }

    // ---- state ----
    struct Ball { public bool on; public Vector2 at, vel; public float speedMul; public int bounces; }
    struct Shot { public bool on, homing, lob; public Vector2 at, dir, to; public float life, dmg, blast, speed; public AtFx fx; public int slot; }
    struct Mine { public bool on; public Vector2 at; public float life, dmg, blast; public AtFx fx; public int slot; }
    struct Zone { public bool on; public Vector2 at; public float life, tick, dmg, r; public AtFx fx; }
    struct Line { public bool on; public Vector2 a, b; public float life, width; public Color c; }
    struct Ring { public bool on; public Vector2 at; public float r, max, life, total; public Color c; public bool hits; public float dmg; public AtFx fx; public int slot; }
    struct Slot { public DroneType type; public int level; public float acc, angle; public int beat; public bool side; }
    static readonly Slot[] slots = new Slot[Cap];
    static readonly Ball[] balls = new Ball[Cap * MaxBalls];   // (one dimension: the test sandbox snapshots static collections)
    static readonly Shot[] shots = new Shot[MaxShots];
    static readonly Mine[] mines = new Mine[MaxMines];
    static readonly Zone[] zones = new Zone[MaxZones];
    static readonly Line[] lines = new Line[MaxLines];
    static readonly Ring[] rings = new Ring[MaxRings];
    static readonly int[] gateId = new int[GateSize];
    static readonly float[] gateUntil = new float[GateSize];
    static int gateNext, lineNext, ringNext, zoneNext;
    static float clock;
    static Vector2 pauseAnchor;
    static bool pauseSet;
    static FloatieBattery.Hold lastHold = FloatieBattery.Hold.None;
    static ClearTarget marked;
    static float markClock;
    static int shipId;
    static Wave2Pool linePool, orbPool, ringPool;
    public static int Hits, Fired, Bursts, Chains, Pulses, Placed, Marks;
    public static void ResetCounters() { Hits = Fired = Bursts = Chains = Pulses = Placed = Marks = 0; }

    public static bool Has(DroneType t) { return DroneTypes.Row(t).spec.kind != AtKind.None; }
    public static ClearTarget Marked { get { return marked != null && marked.isActiveAndEnabled ? marked : null; } }

    static Rect ViewRect()
    {
        Rect v = ShipTargets.View(-.15f);
        return v.width > 1e4f || v.width < .5f ? new Rect(-2.5f, -4.5f, 5f, 9f) : v;
    }

    // ================= the step =================

    public static void Step(float dt, FloatieBattery.Hold hold, Vector3 shipAt, int ship, FloatieBattery battery)
    {
        shipId = ship;
        bool running = hold == FloatieBattery.Hold.None && dt > 0f;
        if (hold == FloatieBattery.Hold.Frozen && lastHold == FloatieBattery.Hold.None) { pauseAnchor = shipAt; pauseSet = true; }
        lastHold = hold;
        if (hold == FloatieBattery.Hold.Dead || hold == FloatieBattery.Hold.Transition) { HideAll(); return; }
        if (running) clock += dt;
        // the squad buff first (every slot reads the finished total, whatever its place)
        SquadBonus = 0f;
        for (int s = 0; s < DroneSquad.Slots && s < Cap; s++)
        {
            var st0 = DroneBuild.ActiveType(s);
            if (st0 == DroneType.None || !Has(st0) || DroneTypes.Row(st0).spec.kind != AtKind.Support) continue;
            int lv0 = DroneBuild.LevelOf(s);
            SquadBonus += DroneTypes.Row(st0).spec.dmg * (DroneTypes.IsEvolution(st0) ? 1f + .35f * (lv0 - 1) : 1f);
        }
        for (int s = 0; s < Cap; s++)
        {
            var t = s < DroneSquad.Slots ? DroneBuild.ActiveType(s) : DroneType.None;
            int lv = s < DroneSquad.Slots ? DroneBuild.LevelOf(s) : 0;
            if (t != DroneType.None && !Has(t)) t = DroneType.None;
            if (slots[s].type != t) { Reset(s); slots[s].type = t; }
            slots[s].level = lv;
            if (t == DroneType.None) continue;
            var L = Scaled(t, lv);
            if (L.every > 1f) RosterSprites.SetCharge(s, slots[s].acc / L.every);
            Vector2 body = battery != null ? (Vector2)battery.BodyAt(s) : (Vector2)shipAt;
            if (!running) continue;
            switch (L.s.kind)
            {
                case AtKind.Aura: StepAura(s, L, shipAt, dt); break;
                case AtKind.Blade: StepBlade(s, L, shipAt, dt); break;
                case AtKind.Ball: StepBalls(s, L, dt); break;
                case AtKind.Volley: StepVolley(s, L, body, shipAt, dt); break;
                case AtKind.Beam: StepBeam(s, L, body, shipAt, dt); break;
                case AtKind.Trap: StepTrap(s, L, shipAt, dt); break;
                case AtKind.Zone: StepZone(s, L, shipAt, dt); break;
                case AtKind.Chain: StepChain(s, L, shipAt, dt); break;
                case AtKind.Support: StepSupport(s, L, shipAt, dt); break;
                case AtKind.Summon: StepSummon(s, L, shipAt, dt); break;
                case AtKind.Turret: StepTurret(s, L, shipAt, dt); break;
                case AtKind.Pulse: StepPulse(s, L, shipAt, dt); break;
            }
        }
        if (running) TractorPull(shipAt, dt);
        if (running) { StepShots(dt); StepMines(dt); StepZones(dt); StepRings(dt); StepLines(dt); }
        Draw();
    }

    // TRACTOR: pickups near the ship are drawn in (the same goodies the magnet pulls)
    static void TractorPull(Vector2 ship, float dt)
    {
        float reach = RosterModules.TractorReach;
        if (reach <= 0f) return;
        reach += .8f;
        var live = ClearTarget.Live;
        for (int i = 0; i < live.Count; i++)
        {
            var t = live[i];
            if (t == null || !t.isActiveAndEnabled || !t.gameObject.CompareTag("pickUp")) continue;
            Vector3 p = t.transform.position;
            if (((Vector2)p - ship).sqrMagnitude > reach * reach) continue;
            if (MagnetPull.IsDustTarget(t)) continue;   // (star dust: the ship's own pull, widened by this module -- DustReach)
            t.transform.position = Vector3.MoveTowards(p, ship, 6f * dt);
        }
    }

    static void Reset(int s)
    {
        slots[s] = default(Slot);
        for (int k = 0; k < MaxBalls; k++) balls[s * MaxBalls + k].on = false;
        for (int i = 0; i < MaxShots; i++) if (shots[i].slot == s) shots[i].on = false;
        for (int i = 0; i < MaxMines; i++) if (mines[i].slot == s) mines[i].on = false;
    }

    // The world is being left (BoardSweep): everything set down or in flight fades. The drones' own charge carries on.
    public static void ClearWorld()
    {
        if (linePool != null) { linePool.Ghost(); orbPool.Ghost(); ringPool.Ghost(); }
        for (int i = 0; i < balls.Length; i++) balls[i].on = false;
        for (int i = 0; i < MaxShots; i++) shots[i].on = false;
        for (int i = 0; i < MaxMines; i++) mines[i].on = false;
        for (int i = 0; i < MaxZones; i++) zones[i].on = false;
        for (int i = 0; i < MaxLines; i++) lines[i].on = false;
        for (int i = 0; i < MaxRings; i++) rings[i].on = false;
        marked = null;
        HideAll();
    }

    public static void ReleaseAll()
    {
        for (int s = 0; s < Cap; s++) Reset(s);
        for (int i = 0; i < MaxShots; i++) shots[i].on = false;
        for (int i = 0; i < MaxMines; i++) mines[i].on = false;
        for (int i = 0; i < MaxZones; i++) zones[i].on = false;
        for (int i = 0; i < MaxLines; i++) lines[i].on = false;
        for (int i = 0; i < MaxRings; i++) rings[i].on = false;
        marked = null; pauseSet = false; clock = 0f; SquadBonus = 0f; RosterSprites.Reset();
        HideAll();
    }

    // ================= helpers =================

    static bool Live_(ClearTarget t) { return t != null && t.isActiveAndEnabled && FloatieAim.Valid(t); }

    // one hit per enemy per `gap` seconds of the world's clock
    static bool Gate(ClearTarget t, float gap)
    {
        int id = t.GetInstanceID();
        for (int i = 0; i < GateSize; i++)
            if (gateId[i] == id) { if (gateUntil[i] > clock) return false; gateUntil[i] = clock + gap; return true; }
        gateId[gateNext] = id; gateUntil[gateNext] = clock + gap;
        gateNext = (gateNext + 1) % GateSize;
        return true;
    }

    static Color FxColour(AtFx fx)
    {
        if ((fx & AtFx.Freeze) != 0) return DroneWave2Art.Ice;
        if ((fx & AtFx.Burn) != 0) return DroneWave2Art.Flame;
        if ((fx & AtFx.Shock) != 0) return DroneWave2Art.CoilBlue;
        if ((fx & AtFx.Pull) != 0) return DroneWave2Art.Grav;
        if ((fx & AtFx.Dust) != 0) return DroneWave2Art.PlateGold;
        return DroneWave2Art.SawCyan;
    }

    // one hit with the build's statuses; false when the enemy is gone or the gap is closed
    static bool Hit(ClearTarget t, float dmg, Vector2 from, AtFx fx, float gap, int jumps = 2)
    {
        if (!Live_(t) || (gap > 0f && !Gate(t, gap))) return false;
        if (t == marked) dmg *= 1f + MarkBonus;
        Vector2 at = t.transform.position;
        var go = t.gameObject;
        bool dead = DroneForms.Strike(go, shipId, dmg, from, FxColour(fx));
        Hits++;
        if (dead) { if ((fx & AtFx.Dust) != 0) score.AwardStarDust(.4f); return true; }
        if (t == null || !t.isActiveAndEnabled) return true;
        if ((fx & AtFx.Freeze) != 0)
        {
            if (DroneForms.Ordinary(go, true)) DroneAfflictions.Glaciate(t, 1.8f); else DroneAfflictions.Slow(t, 3);
        }
        if ((fx & AtFx.Burn) != 0) DroneAfflictions.Ignite(t, 3);
        if ((fx & AtFx.Pull) != 0) DroneAfflictions.Tug(at, 3, t);
        if ((fx & AtFx.Mark) != 0 && marked != t) { marked = t; markClock = 0f; Marks++; }
        if ((fx & AtFx.Shock) != 0 && jumps > 0) ChainFrom(t, dmg * .5f, jumps, fx & ~AtFx.Shock);
        return true;
    }

    static void ChainFrom(ClearTarget start, float dmg, int jumps, AtFx fx)
    {
        ClearTarget cur = start, prev = null;
        for (int j = 0; j < jumps; j++)
        {
            if (cur == null) break;   // (the link's start died of the hit that began the chain and is already gone)
            var next = DroneForms.NearestEnemy(cur.transform.position, 2.2f, cur, prev);
            if (next == null) break;
            AddLine(cur.transform.position, next.transform.position, .15f, .05f, DroneWave2Art.CoilBlue);
            Hit(next, dmg, cur.transform.position, fx, 0f, 0);
            Chains++;
            prev = cur; cur = next;
            if (!Live_(cur)) break;
        }
    }

    // every enemy within r of at (a burst); returns how many were hit
    static int Burst(Vector2 at, float r, float dmg, AtFx fx, bool clearShots)
    {
        int n = 0;
        var live = ClearTarget.Hazards;
        for (int k = live.Count - 1; k >= 0; k--)
        {
            if (k >= live.Count) continue;
            var t = live[k];
            if (t == null || !t.isActiveAndEnabled) continue;
            float reach = r + t.Radius;
            if (((Vector2)t.transform.position - at).sqrMagnitude > reach * reach) continue;
            if (Hit(t, dmg, at, fx, 0f)) n++;
        }
        if (clearShots) HostileShots.ClearWithin(at, r);
        DroneAfflictions.Flash(at, r, FxColour(fx));
        Bursts++;
        return n;
    }

    // where an AtAim points: a point, and the enemy there (null for a pure position)
    static Vector2 Aim(AtAim aim, Vector2 from, out ClearTarget target)
    {
        target = null;
        Rect v = ViewRect();
        switch (aim)
        {
            case AtAim.Ship: return from;
            case AtAim.Column: return new Vector2(from.x, v.yMax);
            case AtAim.Rear: return new Vector2(from.x, v.yMin);
            case AtAim.Ahead: return from + new Vector2(Mathf.Sin(clock * 1.7f) * .8f, 2.6f);
            case AtAim.Pause: return pauseSet ? pauseAnchor : from + Vector2.up * 1.2f;
            case AtAim.Screen: return new Vector2(Mathf.Lerp(v.xMin, v.xMax, Mathf.Repeat(clock * .37f, 1f)), Mathf.Lerp(v.center.y, v.yMax, Mathf.Repeat(clock * .23f, 1f)));
        }
        var live = ClearTarget.Hazards;
        float best = aim == AtAim.Farthest ? -1f : float.MaxValue;
        for (int i = 0; i < live.Count; i++)
        {
            var t = live[i];
            if (t == null || !Live_(t) || !v.Contains(t.transform.position)) continue;
            Vector2 p = t.transform.position;
            float score_;
            switch (aim)
            {
                case AtAim.Toughest: score_ = -t.Radius; break;
                case AtAim.Densest:
                {
                    int near = 0;
                    for (int j = 0; j < live.Count; j++) { var o = live[j]; if (o != null && o != t && ((Vector2)o.transform.position - p).sqrMagnitude < 2.4f) near++; }
                    score_ = -near;
                    break;
                }
                case AtAim.Farthest: score_ = (p - from).sqrMagnitude; if (score_ > best) { best = score_; target = t; } continue;
                default: score_ = (p - from).sqrMagnitude; break;
            }
            if (aim != AtAim.Farthest && score_ < best) { best = score_; target = t; }
        }
        if (target != null) return target.transform.position;
        return from + Vector2.up * 3f;
    }

    // ================= the primitives =================

    static void StepAura(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f; RosterSprites.NoteFire(s);
        Burst(ship, L.radius, L.dmg, L.s.fx, slots[s].level >= DroneTypes.FromOld(3) || DroneTypes.IsEvolution(slots[s].type));
        AddRing(ship, L.radius, .3f, FxColour(L.s.fx), false, 0f, AtFx.None, s);
    }

    // BLADE: pattern 0 swipes (a crescent each side on the beat), 1 turning arms, 2 a patrol line under the ship, 3 a turning fan, 4 one giant arm
    static void StepBlade(int s, Live L, Vector2 ship, float dt)
    {
        var sl = slots[s];
        if (L.s.pattern == 0)
        {
            slots[s].acc += dt;
            if (slots[s].acc < L.every) return;
            slots[s].acc = 0f; slots[s].side = !slots[s].side; RosterSprites.NoteFire(s);
            for (int side = 0; side < (L.count >= 2 ? 2 : 1); side++)
            {
                float sx = (L.count >= 2 ? (side == 0 ? -1f : 1f) : (slots[s].side ? 1f : -1f));
                var live = ClearTarget.Hazards;
                for (int k = live.Count - 1; k >= 0; k--)
                {
                    if (k >= live.Count) continue;
                    var t = live[k];
                    if (t == null || !t.isActiveAndEnabled) continue;
                    Vector2 d = (Vector2)t.transform.position - ship;
                    if (d.x * sx < -.1f || d.sqrMagnitude > (L.radius + t.Radius) * (L.radius + t.Radius)) continue;
                    Hit(t, L.dmg, ship, L.s.fx, 0f);
                }
                AddLine(ship, ship + new Vector2(sx * L.radius, .25f), .16f, .09f, FxColour(L.s.fx));
            }
            return;
        }
        float speed = L.s.speed > 0f ? L.s.speed : 90f;
        slots[s].angle = Mathf.Repeat(sl.angle + speed * dt, 360f);
        int arms = L.s.pattern == 3 ? L.count * 3 : (L.s.pattern == 4 ? 1 : (L.s.pattern == 2 ? 1 : L.count));
        if (L.s.pattern == 2)
        {
            float y = ship.y - .9f, half = ViewRect().width * .5f;
            float x = ship.x + Mathf.Sin(clock * 1.3f) * half * .8f;
            AddLine(new Vector2(x - 1.2f, y), new Vector2(x + 1.2f, y), .05f, .07f, FxColour(L.s.fx));
            BladeHit(ship, new Vector2(x - 1.2f, y), new Vector2(x + 1.2f, y), L);
            return;
        }
        for (int a = 0; a < arms; a++)
        {
            float ang = (slots[s].angle + 360f * a / arms) * Mathf.Deg2Rad;
            Vector2 tip = ship + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * L.radius;
            Vector2 root = ship + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * .55f;
            AddLine(root, tip, .05f, L.s.pattern == 4 ? .16f : .07f, FxColour(L.s.fx));
            BladeHit(ship, root, tip, L);
        }
    }

    static void BladeHit(Vector2 from, Vector2 a, Vector2 b, Live L)
    {
        var live = ClearTarget.Hazards;
        for (int k = live.Count - 1; k >= 0; k--)
        {
            if (k >= live.Count) continue;
            var t = live[k];
            if (t == null || !t.isActiveAndEnabled) continue;
            Vector2 p = t.transform.position;
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float u = len2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
            float reach = .2f + t.Radius + (L.s.pattern == 4 ? .2f : 0f);
            if ((p - (a + ab * u)).sqrMagnitude > reach * reach) continue;
            Hit(t, L.dmg, from, L.s.fx, Mathf.Max(.25f, L.every));
        }
    }

    static void StepBalls(int s, Live L, float dt)
    {
        Rect v = ViewRect();
        float speed = L.s.speed > 0f ? L.s.speed : 5f;
        for (int k = 0; k < MaxBalls; k++)
        {
            if (k >= L.count) { balls[s * MaxBalls + k].on = false; continue; }
            if (!balls[s * MaxBalls + k].on)
            {
                float a = (50f + 40f * k) * Mathf.Deg2Rad;
                balls[s * MaxBalls + k] = new Ball { on = true, at = new Vector2(v.center.x, v.yMin + v.height * .35f), vel = new Vector2(Mathf.Cos(a) * (k % 2 == 0 ? 1f : -1f), Mathf.Sin(a)), speedMul = 1f };
            }
            ref Ball b = ref balls[s * MaxBalls + k];
            b.at += b.vel.normalized * (speed * b.speedMul * dt);
            bool bounced = false;
            if (b.at.x < v.xMin) { b.at.x = v.xMin; b.vel.x = Mathf.Abs(b.vel.x); bounced = true; }
            if (b.at.x > v.xMax) { b.at.x = v.xMax; b.vel.x = -Mathf.Abs(b.vel.x); bounced = true; }
            if (b.at.y < v.yMin) { b.at.y = v.yMin; b.vel.y = Mathf.Abs(b.vel.y); bounced = true; }
            if (b.at.y > v.yMax) { b.at.y = v.yMax; b.vel.y = -Mathf.Abs(b.vel.y); bounced = true; }
            if (bounced)
            {
                b.bounces++;
                if (L.s.pattern == 1 || DroneTypes.IsEvolution(slots[s].type)) b.speedMul = Mathf.Min(3f, b.speedMul * 1.08f);   // it speeds up per bounce (to x3)
                if ((L.s.fx & AtFx.Shock) != 0) AddRing(b.at, .6f, .25f, FxColour(L.s.fx), true, L.dmg * .4f, AtFx.None, s);
            }
            var live = ClearTarget.Hazards;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (i >= live.Count) continue;
                var t = live[i];
                if (t == null || !t.isActiveAndEnabled) continue;
                float reach = L.radius + t.Radius;
                if (((Vector2)t.transform.position - b.at).sqrMagnitude > reach * reach) continue;
                Hit(t, L.dmg, b.at, L.s.fx, .4f);
            }
        }
    }

    // ---- shots (Volley, Summon, Turret) ----
    static void Fire(int s, Vector2 from, Vector2 dir, Live L, float dmg, bool homing, bool lob, Vector2 to)
    {
        for (int i = 0; i < MaxShots; i++)
        {
            if (shots[i].on) continue;
            shots[i] = new Shot { on = true, at = from, dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up, to = to, homing = homing, lob = lob, life = lob ? 1.4f : 2.2f,
                                  dmg = dmg, blast = L.s.kind == AtKind.Volley && L.s.pattern == 3 ? L.radius : (L.radius > 1.2f ? L.radius * .6f : 0f),
                                  speed = Mathf.Max(3f, L.s.speed), fx = L.s.fx, slot = s };
            Fired++;
            return;
        }
    }

    static void StepVolley(int s, Live L, Vector2 body, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f; slots[s].beat++; RosterSprites.NoteFire(s);
        ClearTarget target;
        Vector2 aim = Aim(L.s.aim, body, out target);
        if ((L.s.aim == AtAim.Nearest || L.s.aim == AtAim.Toughest || L.s.aim == AtAim.Densest || L.s.aim == AtAim.Farthest) && target == null) return;   // nothing to shoot at
        Vector2 dir = aim - body;
        if (L.s.aim == AtAim.Column) dir = Vector2.up;
        if (L.s.aim == AtAim.Rear) dir = Vector2.down;
        int n = L.count;
        switch (L.s.pattern)
        {
            case 1: for (int k = 0; k < n; k++) Fire(s, body, Rot(dir, (k - (n - 1) * .5f) * 12f), L, L.dmg, false, false, aim); break;
            case 2: for (int k = 0; k < n; k++) Fire(s, body, Rot(dir, (k - (n - 1) * .5f) * 18f), L, L.dmg, true, false, aim); break;
            case 3: for (int k = 0; k < n; k++) Fire(s, body, dir, L, L.dmg, false, true, aim + new Vector2((k - (n - 1) * .5f) * .5f, 0f)); break;
            case 4: for (int k = 0; k < n * 3; k++) Fire(s, body, Rot(Vector2.up, 360f * k / (n * 3)), L, L.dmg, false, false, aim); break;
            case 5: for (int k = 0; k < n; k++) Fire(s, body, Rot(dir, slots[s].beat * 23f + k * 40f), L, L.dmg, false, false, aim); break;
            default: for (int k = 0; k < n; k++) Fire(s, body + new Vector2((k - (n - 1) * .5f) * .22f, 0f), dir, L, L.dmg, false, false, aim); break;
        }
    }

    static Vector2 Rot(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), si = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * si, v.x * si + v.y * c);
    }

    static void StepShots(float dt)
    {
        Rect v = ShipTargets.View(.6f);
        for (int i = 0; i < MaxShots; i++)
        {
            if (!shots[i].on) continue;
            ref Shot sh = ref shots[i];
            sh.life -= dt;
            if (sh.homing)
            {
                var t = DroneForms.NearestEnemy(sh.at, 6f);
                if (t != null) sh.dir = Homing.Steer(sh.dir, sh.at, t.transform.position, 520f, dt);
            }
            if (sh.lob)
            {
                Vector2 d = sh.to - sh.at;
                float step = sh.speed * dt;
                if (d.magnitude <= step + .05f) { Land(i); continue; }
                sh.at += d.normalized * step;
            }
            else sh.at += sh.dir * (sh.speed * dt);
            if (!sh.lob)
            {
                var live = ClearTarget.Hazards;
                ClearTarget hit = null;
                for (int k = 0; k < live.Count && hit == null; k++)
                {
                    var t = live[k];
                    if (t == null) continue;
                    // (distance first: up to 64 shots ask every hazard every frame, and the tag / scenery checks are native calls)
                    float reach = .22f + t.Radius;
                    if (((Vector2)t.transform.position - sh.at).sqrMagnitude > reach * reach) continue;
                    if (t.isActiveAndEnabled && FloatieAim.Valid(t)) hit = t;
                }
                if (hit != null) { Land(i); continue; }
            }
            if (sh.life <= 0f || (v.width < 1e4f && !v.Contains(sh.at))) sh.on = false;
        }
    }

    static void Land(int i)
    {
        ref Shot sh = ref shots[i];
        sh.on = false;
        if (sh.blast > .3f) Burst(sh.at, sh.blast, sh.dmg, sh.fx, false);
        else
        {
            var t = DroneForms.NearestEnemy(sh.at, .5f);
            if (t != null) Hit(t, sh.dmg, sh.at, sh.fx, 0f);
        }
        // a lob that leaves a pool (SOLAR FLARE)
        var row = DroneTypes.Row(slots[sh.slot].type);
        if (sh.lob && row.spec.dur > 0f) AddZone(sh.at, Mathf.Max(.8f, sh.blast), row.spec.dur, sh.dmg * .25f, sh.fx);
    }

    static void StepBeam(int s, Live L, Vector2 body, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f; RosterSprites.NoteFire(s);
        ClearTarget target;
        Vector2 aim = Aim(L.s.aim, body, out target);
        Rect v = ViewRect();
        if (L.s.pattern == 2)
        {
            // a lattice: two vertical and two horizontal lines through the crowd's heart
            float cx = target != null ? aim.x : ship.x, cy = target != null ? aim.y : Mathf.Lerp(v.yMin, v.yMax, .6f);
            for (int k = 0; k < 2; k++)
            {
                float dx = (k == 0 ? -.8f : .8f), dy = (k == 0 ? -.8f : .8f);
                BeamLine(new Vector2(cx + dx, v.yMin), new Vector2(cx + dx, v.yMax), L);
                BeamLine(new Vector2(v.xMin, cy + dy), new Vector2(v.xMax, cy + dy), L);
            }
            return;
        }
        Vector2 end;
        if (L.s.pattern == 1 && target != null) end = body + (aim - body).normalized * Reach;
        else end = new Vector2(body.x, v.yMax);
        BeamLine(body, end, L);
    }

    static void BeamLine(Vector2 a, Vector2 b, Live L)
    {
        AddLine(a, b, L.s.dur > 0f ? L.s.dur : .18f, .09f, FxColour(L.s.fx));
        var live = ClearTarget.Hazards;
        for (int k = live.Count - 1; k >= 0; k--)
        {
            if (k >= live.Count) continue;
            var t = live[k];
            if (t == null || !t.isActiveAndEnabled) continue;
            Vector2 p = t.transform.position, ab = b - a;
            float len2 = ab.sqrMagnitude;
            float u = len2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
            float reach = L.radius + t.Radius;
            if ((p - (a + ab * u)).sqrMagnitude > reach * reach) continue;
            Hit(t, L.dmg, a, L.s.fx, 0f);
        }
    }

    static void StepTrap(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f;
        int mine = 0;
        for (int i = 0; i < MaxMines; i++) if (mines[i].on && mines[i].slot == s) mine++;
        if (mine >= Mathf.Min(MaxMines, L.count)) return;
        ClearTarget target;
        Vector2 at = Aim(L.s.aim, ship, out target);
        for (int i = 0; i < MaxMines; i++)
            if (!mines[i].on) { mines[i] = new Mine { on = true, at = at, life = L.s.dur > 0f ? L.s.dur : 8f, dmg = L.dmg, blast = L.radius, fx = L.s.fx, slot = s }; Placed++; return; }
    }

    static void StepMines(float dt)
    {
        for (int i = 0; i < MaxMines; i++)
        {
            if (!mines[i].on) continue;
            mines[i].life -= dt;
            if (mines[i].life <= 0f) { mines[i].on = false; continue; }
            var t = DroneForms.NearestEnemy(mines[i].at, .55f);
            if (t == null) continue;
            mines[i].on = false;
            Burst(mines[i].at, mines[i].blast, mines[i].dmg, mines[i].fx, false);
            AddRing(mines[i].at, mines[i].blast, .3f, FxColour(mines[i].fx), false, 0f, AtFx.None, mines[i].slot);
        }
    }

    static void StepZone(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f;
        ClearTarget target;
        Vector2 at = Aim(L.s.aim, ship, out target);
        AddZone(at, L.radius, L.s.dur > 0f ? L.s.dur : 4f, L.dmg, L.s.fx);
    }

    static void AddZone(Vector2 at, float r, float life, float dmg, AtFx fx)
    {
        int i = zoneNext; zoneNext = (zoneNext + 1) % MaxZones;
        zones[i] = new Zone { on = true, at = at, life = life, tick = 0f, dmg = dmg, r = r, fx = fx };
    }

    static void StepZones(float dt)
    {
        for (int i = 0; i < MaxZones; i++)
        {
            if (!zones[i].on) continue;
            zones[i].life -= dt; zones[i].tick -= dt;
            if (zones[i].life <= 0f) { zones[i].on = false; continue; }
            if (zones[i].tick > 0f) continue;
            zones[i].tick = .5f;
            var live = ClearTarget.Hazards;
            for (int k = live.Count - 1; k >= 0; k--)
            {
                if (k >= live.Count) continue;
                var t = live[k];
                if (t == null || !t.isActiveAndEnabled) continue;
                float reach = zones[i].r + t.Radius;
                if (((Vector2)t.transform.position - zones[i].at).sqrMagnitude > reach * reach) continue;
                Hit(t, zones[i].dmg, zones[i].at, zones[i].fx, 0f, 0);
            }
        }
    }

    static void StepChain(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f; RosterSprites.NoteFire(s);
        ClearTarget target;
        Vector2 aimed = Aim(L.s.aim, ship, out target);
        // (an aim that is a PLACE, not an enemy -- SQUALL LINE sweeps the screen -- strikes the enemy nearest that place: with no
        //  target of its own the chain never fired at all)
        if (target == null) target = DroneForms.NearestEnemy(aimed, Reach);
        if (target == null) return;
        AddLine(ship, target.transform.position, .15f, .05f, FxColour(L.s.fx));
        Hit(target, L.dmg, ship, L.s.fx & ~AtFx.Shock, 0f, 0);
        ChainFrom(target, L.dmg, L.count, L.s.fx & ~AtFx.Shock);
    }

    // SUPPORT: the squad buff is read in Step; every beat it also MARKS the toughest enemy (+25% from everything)
    static void StepSupport(int s, Live L, Vector2 ship, float dt)
    {
        if ((L.s.fx & AtFx.Mark) == 0) { StepSupportBeat(s, L, ship, dt); return; }
        markClock += dt;
        if (marked != null && marked.isActiveAndEnabled && markClock < L.every * 2f) return;
        markClock = 0f;
        ClearTarget target;
        Aim(AtAim.Toughest, ship, out target);
        if (target != null) { marked = target; Marks++; }
    }

    // A SUPPORT THAT MARKS NOTHING STILL ACTS ON ITS BEAT. A squad buff alone cannot be seen: EVENT SPEAR, CRYSTAL CITADEL and DRUMBEAT
    // (three Legendary fusions) flew along doing nothing the pilot could notice. On every beat: a column support throws its slug up the
    // ship's lane (a thin line with the fusion's statuses), a pause support rings out from the pylon where the finger last lifted.
    public const float SupportBeatDamage = 2f, SupportBeatReach = 1.6f;
    static void StepSupportBeat(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < Mathf.Max(.4f, L.every)) return;
        slots[s].acc = 0f; RosterSprites.NoteFire(s);
        var beat = L;
        beat.dmg = SupportBeatDamage * AmpMul;
        if (L.s.aim == AtAim.Pause)
        {
            Vector2 at = pauseSet ? pauseAnchor : ship + Vector2.up * 1.2f;
            // (one hit each, now: a HITTING ring strikes every frame an enemy stays in its band and clears enemy shots as it grows,
            //  neither of which a support's beat should do; the ring here is only the picture)
            Burst(at, SupportBeatReach, beat.dmg, L.s.fx, false);
            AddRing(at, SupportBeatReach, .45f, FxColour(L.s.fx), false, 0f, AtFx.None, s);
            Pulses++;
            return;
        }
        beat.radius = .25f;
        BeamLine(ship, new Vector2(ship.x, ViewRect().yMax), beat);
    }

    static void StepSummon(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        slots[s].angle = Mathf.Repeat(slots[s].angle + 70f * dt, 360f);
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f;
        for (int k = 0; k < L.count; k++)
        {
            float a = (slots[s].angle + 360f * k / L.count) * Mathf.Deg2Rad;
            Vector2 pod = ship + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.1f;
            Fire(s, pod, Vector2.up, L, L.dmg, true, false, pod + Vector2.up);
        }
    }

    static void StepTurret(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f;
        Vector2 at = pauseSet ? pauseAnchor : ship + Vector2.up * 1.2f;
        var t = DroneForms.NearestEnemy(at, Reach);
        if (t == null) return;
        Vector2 dir = (Vector2)t.transform.position - at;
        int n = Mathf.Max(1, L.count);
        for (int k = 0; k < n; k++) Fire(s, at, Rot(dir, (k - (n - 1) * .5f) * 8f), L, L.dmg, false, false, t.transform.position);
    }

    static void StepPulse(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f;
        Pulses++; RosterSprites.NoteFire(s);
        AddRing(ship, L.radius, .55f, FxColour(L.s.fx), true, L.dmg, L.s.fx, s);
    }

    // ---- rings: an expanding ring that hits what it crosses once ----
    static void AddRing(Vector2 at, float max, float life, Color c, bool hits, float dmg, AtFx fx, int slot)
    {
        int i = ringNext; ringNext = (ringNext + 1) % MaxRings;
        rings[i] = new Ring { on = true, at = at, r = .2f, max = max, life = life, total = life, c = c, hits = hits, dmg = dmg, fx = fx, slot = slot };
    }

    static void StepRings(float dt)
    {
        for (int i = 0; i < MaxRings; i++)
        {
            if (!rings[i].on) continue;
            float prev = rings[i].r;
            rings[i].life -= dt;
            float u = 1f - Mathf.Clamp01(rings[i].life / Mathf.Max(.01f, rings[i].total));
            rings[i].r = Mathf.Lerp(.2f, rings[i].max, u);
            if (rings[i].hits)
            {
                var live = ClearTarget.Hazards;
                for (int k = live.Count - 1; k >= 0; k--)
                {
                    if (k >= live.Count) continue;
                    var t = live[k];
                    if (t == null || !t.isActiveAndEnabled) continue;
                    float d = ((Vector2)t.transform.position - rings[i].at).magnitude;
                    if (d < prev - t.Radius || d > rings[i].r + t.Radius) continue;
                    Hit(t, rings[i].dmg, rings[i].at, rings[i].fx, 0f, 0);
                }
                HostileShots.ClearWithin(rings[i].at, rings[i].r * .5f);
            }
            if (rings[i].life <= 0f) rings[i].on = false;
        }
    }

    static void AddLine(Vector2 a, Vector2 b, float life, float width, Color c)
    {
        int i = lineNext; lineNext = (lineNext + 1) % MaxLines;
        lines[i] = new Line { on = true, a = a, b = b, life = life, width = width, c = c };
    }

    static void StepLines(float dt)
    {
        for (int i = 0; i < MaxLines; i++) if (lines[i].on) { lines[i].life -= dt; if (lines[i].life <= 0f) lines[i].on = false; }
    }

    // ================= drawing (pooled sprites; the world's clock, so a pause freezes them as they are) =================

    public static void HideAll()
    {
        if (linePool != null) linePool.HideAll();
        if (orbPool != null) orbPool.HideAll();
        if (ringPool != null) ringPool.HideAll();
    }

    static void Draw()
    {
        if (linePool == null) { linePool = new Wave2Pool("rosterLine", MaxLines, 77); orbPool = new Wave2Pool("rosterOrb", MaxOrbs, 77); ringPool = new Wave2Pool("rosterRing", MaxRings + MaxZones + 2, 71); }
        for (int i = 0; i < MaxLines; i++)
        {
            if (!lines[i].on) { linePool.Hide(i); continue; }
            var sr = linePool.Get(i, DroneWave2Art.Beam);
            Vector2 d = lines[i].b - lines[i].a;
            float len = d.magnitude;
            var size = sr.sprite.bounds.size;
            sr.transform.position = new Vector3(lines[i].a.x, lines[i].a.y, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            sr.transform.localScale = new Vector3(lines[i].width / Mathf.Max(.001f, size.x), len / Mathf.Max(.001f, size.y), 1f);
            sr.color = lines[i].c;
        }
        int o = 0;
        for (int s = 0; s < Cap; s++)
            for (int k = 0; k < MaxBalls; k++)
                if (balls[s * MaxBalls + k].on && o < MaxOrbs) DrawOrb(o++, balls[s * MaxBalls + k].at, .3f, FxColour(DroneTypes.Row(slots[s].type).spec.fx));
        for (int i = 0; i < MaxShots && o < MaxOrbs; i++) if (shots[i].on) DrawOrb(o++, shots[i].at, .16f, FxColour(shots[i].fx));
        for (int i = 0; i < MaxMines && o < MaxOrbs; i++) if (mines[i].on) DrawOrb(o++, mines[i].at, .22f, FxColour(mines[i].fx));
        if (marked != null && marked.isActiveAndEnabled && o < MaxOrbs) DrawOrb(o++, marked.transform.position, .5f, DroneWave2Art.PlateGold);
        for (; o < MaxOrbs; o++) orbPool.Hide(o);
        int r = 0;
        for (int i = 0; i < MaxRings; i++)
        {
            if (!rings[i].on) continue;
            var sr = ringPool.Get(r++, DroneWave2Art.Ring);
            sr.transform.position = new Vector3(rings[i].at.x, rings[i].at.y, 0f);
            sr.transform.localScale = Vector3.one * (rings[i].r * 2f / Mathf.Max(.001f, sr.sprite.bounds.size.x));
            sr.transform.rotation = Quaternion.identity;
            var c = rings[i].c; c.a = Mathf.Clamp01(rings[i].life / Mathf.Max(.01f, rings[i].total)) * .85f; sr.color = c;
        }
        for (int i = 0; i < MaxZones; i++)
        {
            if (!zones[i].on) continue;
            var sr = ringPool.Get(r++, DroneWave2Art.Ring);
            sr.transform.position = new Vector3(zones[i].at.x, zones[i].at.y, 0f);
            sr.transform.localScale = Vector3.one * (zones[i].r * 2f / Mathf.Max(.001f, sr.sprite.bounds.size.x));
            var c = FxColour(zones[i].fx); c.a = .45f; sr.color = c;
        }
        for (; r < MaxRings + MaxZones + 2; r++) ringPool.Hide(r);
    }

    static void DrawOrb(int i, Vector2 at, float diameter, Color c)
    {
        var sr = orbPool.Get(i, DroneWave2Art.Orb);
        sr.transform.position = new Vector3(at.x, at.y, 0f);
        sr.transform.localScale = Vector3.one * (diameter / Mathf.Max(.001f, sr.sprite.bounds.size.x));
        sr.color = c;
    }

    // ---- tests ----
    public static int LiveShots { get { int n = 0; for (int i = 0; i < MaxShots; i++) if (shots[i].on) n++; return n; } }
    public static int LiveMines { get { int n = 0; for (int i = 0; i < MaxMines; i++) if (mines[i].on) n++; return n; } }
    public static int LiveZones { get { int n = 0; for (int i = 0; i < MaxZones; i++) if (zones[i].on) n++; return n; } }
    public static int LiveBalls(int slot) { int n = 0; for (int k = 0; k < MaxBalls; k++) if (balls[slot * MaxBalls + k].on) n++; return n; }
}
