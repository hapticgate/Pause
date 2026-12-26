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
    // THE POOLS (fixed, built on first use). NO SILENT CAPS (2026-12-24): every pool below is as big as what a full squad with every module
    // can ask of it, and what still does not fit is never dropped: its damage is paid to the same drone (Owe -> the drone's next hit).
    //   balls   BallsPerSlot a drone (ModuleFit.MaxObjects flown, one more for HYPERBALL), ModuleFit.SquadBalls in the whole squad
    //   orbs    every shot, ball and mine that can be alive is drawn (they used to hit unseen past 40)
    //   arms    turning lasers are drawn from state, one sprite an arm (they used to take a line a frame each and flush the beams)
    const int Cap = DroneSquad.Capacity, BallsPerSlot = ModuleFit.MaxObjectsTop, MaxShots = 96, MaxMines = 40, MaxZones = 32, MaxLines = 48, MaxArms = 64,
              MaxRings = 32, GateSize = 256, GateProbes = 12, MaxEchoes = 24, MaxOrbs = MaxShots + ModuleFit.SquadBalls + MaxMines + 1;
    public const float MarkBonus = .25f, Reach = 9f;
    // HYPERBALL: its balls speed up x1.08 a bounce to this (a fusion's speeding ball still goes to x3), and its bounce ring is this share of a hit.
    // The speed is KEPT through a world change and a knock-out (it used to start again at x1 on every world).
    public const float HyperballSpeedCap = 1.5f, HyperballShock = .25f, BallSpeedCap = 3f, BallShock = .4f;

    // ---- the ladders: a drone's L1..L7, an evolution's E1..E3, a fusion's one tier ----
    public struct Live
    {
        public AtSpec s; public float dmg, radius, every; public int count;
        // what the drone's modules add (ModuleFit): TWIN's extra objects and their share, BIG SHOT's size, the hit gate's gap
        public int extra, slot; public float share, size, gap;
        public float faster;   // the rate lane: x how much faster it beats (also a ball's speed and a patrol saw's sweep, which have no beat)
    }

    public static Live Scaled(DroneType t, int level)
    {
        var row = DroneTypes.Row(t);
        var s = row.spec;
        var r = new Live { s = s, dmg = s.dmg, radius = s.radius, every = s.every, count = Mathf.Max(1, s.count), size = 1f, faster = 1f, slot = -1 };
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
            // AN EVOLUTION IS NEVER WEAKER THAN THE L7 DRONE IT CAME FROM: the spec's e1 lifts E1's damage to that floor and tapers away by E3
            // (x e1 at E1, half of it at E2, nothing at E3), so the strong end of an evolution is not made stronger.
            if (s.e1 > 1f) r.dmg *= 1f + (s.e1 - 1f) * (DroneTypes.EvoMaxLevel - E) / (float)(DroneTypes.EvoMaxLevel - 1);
        }
        else if (row.cls == DroneClass.Fusion)
        {
            // A FUSION GROWS WITH ITS OWN LEVELS (F1..F3: FusionPower): harder hits and a quicker beat
            int F = Mathf.Clamp(level, 1, FusionPower.MaxLevel);
            r.dmg *= 1f + FusionPower.LevelDamage * (F - 1); r.every *= 1f - FusionPower.LevelBeat * (F - 1);
        }
        r.dmg *= AmpMul;
        r.gap = GapOf(row.cls, s.kind, r.every, 1f);
        return r;
    }
    // THE HIT GATE'S GAP of a ball or a turning blade: a drone's and an evolution's own period (so its levels and the rate lane count; never
    // under ModuleFit.MinPeriod). A FUSION keeps the gaps it always had (.4 s a ball, its beat but at least .25 s a blade: its `every` was
    // never written as a hit cadence), only quickened by the rate lane.
    public const float FusionBallGap = .4f, FusionBladeGap = .25f;
    static float GapOf(DroneClass cls, AtKind kind, float every, float faster)
    {
        if (cls == DroneClass.Fusion) return Mathf.Max(ModuleFit.MinPeriod, kind == AtKind.Ball ? FusionBallGap / faster : Mathf.Max(FusionBladeGap / faster, every));
        return Mathf.Max(ModuleFit.MinPeriod, every);
    }
    static bool CountGrows(AtKind k) { return k == AtKind.Blade || k == AtKind.Ball || k == AtKind.Beam || k == AtKind.Summon || k == AtKind.Volley; }
    public static int Count(DroneType t, int level) { return Scaled(t, level).count; }
    public static float Radius(DroneType t, int level) { return Scaled(t, level).radius; }

    // THE DRONE ON A SLOT, WITH ITS MODULES: the level sets the base, each module adds to one lane (ModuleFit).
    public static Live LiveFor(int slot, DroneType t, int level)
    {
        var L = Scaled(t, level);
        var m = ModuleFit.For(slot);
        L.slot = slot;
        if (m.shape == FitShape.Gun || m.shape == FitShape.None) return L;   // (VANGUARD fires the Picket's gun: its modules are the gun's)
        L.extra = m.extra; L.share = m.share; L.size = m.size;
        L.radius *= m.size;
        float faster, paid;
        ModuleFit.Rate(L.every, out faster, out paid);
        // THE BOOST of a fusion (over its stronger parent) or of an evolution (its floor): faster beats first, then harder hits, then size
        float boost = DroneBuild.Boost(slot);
        if (boost != 1f)
        {
            float quick, harder, bigger;
            FusionPower.Split(boost, L.every / faster, FusionPower.BeatsCount(L.s), out quick, out harder, out bigger);
            faster *= quick; L.dmg *= harder;
            if (FusionPower.Grows(L.s)) { L.size *= bigger; L.radius *= bigger; }
        }
        L.every /= faster; L.dmg *= paid; L.faster = faster;
        L.gap = GapOf(DroneTypes.Row(t).cls, L.s.kind, L.every, faster);
        return L;
    }

    // What a support on a slot adds to every drone's damage: an evolution's grows with its level (+35% a step), a fusion's with its own
    // (FusionPower.LevelDamage) and is never under SupportGain x the support it was made from (DroneBuild.SupportFloor).
    public static float SupportBonus(int slot, DroneType t, int level)
    {
        float own = DroneTypes.Row(t).spec.dmg;
        if (DroneTypes.IsEvolution(t)) return own * (1f + .35f * (Mathf.Clamp(level, 1, DroneTypes.EvoMaxLevel) - 1));
        if (DroneTypes.IsFusion(t)) return Mathf.Max(own, DroneBuild.SupportFloor(slot)) * (1f + FusionPower.LevelDamage * (Mathf.Clamp(level, 1, FusionPower.MaxLevel) - 1));
        return own;
    }

    // AMPLIFIER (+10% a level) and a VANGUARD's support: every drone hits harder
    public static float AmpMul { get { return 1f + Mathf.Max(0f, SquadBonus) + AmplifierBonus(); } }
    public static float AmplifierBonus() { return RunLevel.Active ? RosterTexts.Amplifier(DroneBuild.ActiveLevel(DroneType.Amplifier)) : 0f; }
    public static float SquadBonus { get; private set; }

    // ---- state ----
    struct Ball { public bool on; public Vector2 at, vel; public float speedMul, size; public int bounces; }
    struct Shot { public bool on, homing, lob; public Vector2 at, dir, to; public float life, dmg, blast, speed, size; public AtFx fx; public int slot, pierce, bounces; public ClearTarget last; public bool boss; }
    struct Mine { public bool on; public Vector2 at; public float life, dmg, blast; public AtFx fx; public int slot; }
    struct Zone { public bool on; public Vector2 at; public float life, tick, dmg, r; public AtFx fx; public int slot; }
    struct Line { public bool on; public Vector2 a, b; public float life, width; public Color c; }
    struct Arm { public Vector2 a, b; public float width; public Color c; }
    struct Ring { public bool on; public Vector2 at; public float r, max, life, total; public Color c; public bool hits; public float dmg; public AtFx fx; public int slot; }
    struct Echo { public bool on; public ClearTarget t; public Vector2 at; public float due, dmg; public int slot; }
    struct Slot { public DroneType type; public int level; public float acc, angle, pendIn, shield; public int beat, pend; public bool side, fwd; }
    static readonly Slot[] slots = new Slot[Cap];
    static readonly Ball[] balls = new Ball[Cap * BallsPerSlot];   // (one dimension: the test sandbox snapshots static collections)
    static readonly Shot[] shots = new Shot[MaxShots];
    static readonly Mine[] mines = new Mine[MaxMines];
    static readonly Zone[] zones = new Zone[MaxZones];
    static readonly Line[] lines = new Line[MaxLines];
    static readonly Arm[] arms = new Arm[MaxArms];
    static readonly Ring[] rings = new Ring[MaxRings];
    static readonly Echo[] echoes = new Echo[MaxEchoes];
    static readonly int[] gateId = new int[GateSize], gateWho = new int[GateSize];
    static readonly float[] gateUntil = new float[GateSize];
    // per drone: the damage a full pool could not show (paid on its next hit), its on-hit extras' next moment, its hits toward the next echo,
    // the balls it may fly this frame, and the speed its balls have reached
    static readonly float[] owed = new float[Cap], procUntil = new float[Cap], ballSpeed = new float[Cap];
    static readonly int[] echoCount = new int[Cap], ballAllow = new int[Cap];
    static readonly DroneType[] ballType = new DroneType[Cap];
    static readonly ClearTarget[] picked = new ClearTarget[8];
    static int lineNext, ringNext, zoneNext, armCount;
    static float clock;
    static Vector2 pauseAnchor;
    static bool pauseSet;
    static FloatieBattery.Hold lastHold = FloatieBattery.Hold.None;
    static ClearTarget marked;
    static float markClock;
    static int shipId;
    static Wave2Pool linePool, armPool, orbPool, ringPool;
    public static int Hits, Fired, Bursts, Chains, Pulses, Placed, Marks, Crits, Shards, Arcs, Echoes, Paid;
    // (tests: the damage landed in all, and by each drone)
    public static float Dealt;
    static readonly float[] dealtBy = new float[Cap];
    public static float DealtBy(int slot) { return slot >= 0 && slot < Cap ? dealtBy[slot] : 0f; }
    public static void ResetCounters()
    {
        Hits = Fired = Bursts = Chains = Pulses = Placed = Marks = Crits = Shards = Arcs = Echoes = Paid = Ricochets = Shields = 0; Dealt = 0f; FiredSize = 0f;
        for (int i = 0; i < Cap; i++) { dealtBy[i] = 0f; bossBy[i] = 0f; bossRosterBy[i] = 0f; bossReachBy[i] = 0f; }
    }

    public static bool Has(DroneType t) { return DroneTypes.Row(t).spec.kind != AtKind.None; }
    // (DroneForms tells it whose drones these are before the older forms strike through ModHit: they step ahead of Step)
    public static void NoteShip(int ship) { shipId = ship; }
    public static int LiveLines { get { int n = 0; for (int i = 0; i < MaxLines; i++) if (lines[i].on) n++; return n; } }
    public static int Ricochets, Shields;
    // THE DAMAGE METER (tests, the fusion arena): what each drone has landed, whatever code path it hits through. A gun's bullets note theirs here.
    public static void NoteDamage(int slot, float dmg) { Dealt += dmg; if (slot >= 0 && slot < Cap) dealtBy[slot] += dmg; }
    // (what each drone took off a BOSS: all of it, and the part that came from roster attacks rather than gun bullets)
    static readonly float[] bossBy = new float[Cap], bossRosterBy = new float[Cap];
    public static float BossDealtBy(int slot) { return slot >= 0 && slot < Cap ? bossBy[slot] : 0f; }
    public static float BossRosterDealtBy(int slot) { return slot >= 0 && slot < Cap ? bossRosterBy[slot] : 0f; }
    public static void NoteBossDamage(int slot, float dmg) { if (slot >= 0 && slot < Cap) bossBy[slot] += dmg; }
    // (the reports: everything about bosses and elites as it is on master -- no boss weight, a shot looking its enemy up by its centre)
    public static bool AsOnMasterForTests;
    public static float FiredSize;   // (tests: the biggest shot fired since the counters were reset: BIG SHOT)
    public static float CritRollForTests = -1f;
    public static bool OldShotLandingForTests;   // (the boss report: a shot looks its enemy up again by its centre, as it did before the fix)   // (tests: stand in for CRIT's roll, 0..1; negative: roll it)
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
        if (hold == FloatieBattery.Hold.Dead || hold == FloatieBattery.Hold.Transition) { KillDarts(); reachFight = null; HideAll(); return; }
        if (running) { clock += dt; armCount = 0; }
        // the boss in the fight, if there is one: the attacks that fire behind or under the ship send part of their fire at it (BossAhead)
        bossNow = null; bossBody = null;
        // (bossBody: the boss while its fight is on; bossNow: while it is also on the screen. A boss that dips out of view is not thrown at,
        //  but the darts already in the air fly on and land, and nobody's beat starts again.)
        // (the fight phase only: the body is still there while the boss dies in slow motion, and nothing lashes at a dead boss)
        if (!AsOnMasterForTests && BossEncounter.Running && BossEncounter.Instance.State == BossEncounter.Phase.Fight && BossEncounter.Instance.Actor != null && BossEncounter.Instance.Actor.BodyHitbox != null)
        {
            var body = BossEncounter.Instance.Actor.BodyHitbox.GetComponent<ClearTarget>();
            if (Live_(body)) { bossBody = body; if (ViewRect().Contains(body.transform.position)) bossNow = body; }
        }
        lastShip = shipAt;
        hullClear = HullReach(shipId) * (battery != null ? Mathf.Abs(battery.transform.lossyScale.x) : 1f);
        if (bossBody == null) KillDarts();
        else
        {
            bossWorld = BossEncounter.Instance.Boss.WorldIndex;
            // (the drones throw one after another: each starts a little further into its beat -- once, when a new boss's fight begins)
            if (!ReferenceEquals(reachFight, BossEncounter.Instance)) { reachFight = BossEncounter.Instance; for (int s = 0; s < Cap; s++) reachAcc[s] = (s % 6) * ReachStagger; }
            if (running) { if (bossNow != null) BossReach(dt, shipAt, battery); StepDarts(dt); }
        }
        // the squad buff first (every slot reads the finished total, whatever its place); and how many balls each ball drone may fly
        SquadBonus = 0f;
        int ballDrones = 0, ballWant = 0;
        for (int s = 0; s < Cap; s++)
        {
            ballAllow[s] = 0;
            if (s >= DroneSquad.Slots) continue;
            var st0 = DroneBuild.ActiveType(s);
            if (st0 == DroneType.None || !Has(st0)) continue;
            var sp0 = DroneTypes.Row(st0).spec;
            int lv0 = DroneBuild.LevelOf(s);
            if (sp0.kind == AtKind.Support) SquadBonus += SupportBonus(s, st0, lv0);
            if (sp0.kind == AtKind.Ball)
            {
                ballAllow[s] = Mathf.Min(Scaled(st0, lv0).count + ModuleFit.For(s).extra, st0 == DroneType.Hyperball ? ModuleFit.MaxObjectsTop : ModuleFit.MaxObjects);
                ballDrones++; ballWant += ballAllow[s];
            }
        }
        if (ballWant > ModuleFit.SquadBalls)
        {
            // more balls asked for than the squad flies: every ball drone keeps an even share, the rest go round in slot order
            int each = ModuleFit.SquadBalls / Mathf.Max(1, ballDrones), left = ModuleFit.SquadBalls;
            for (int s = 0; s < Cap; s++) if (ballAllow[s] > 0) { int take = Mathf.Min(ballAllow[s], each); left -= take; ballAllow[s] = -take - 1; }   // (negative: its even share, the wish is read again below)
            for (int s = 0; s < Cap; s++)
            {
                if (ballAllow[s] >= 0) continue;
                int have = -ballAllow[s] - 1;
                var t0 = DroneBuild.ActiveType(s);
                int wish = Mathf.Min(Scaled(t0, DroneBuild.LevelOf(s)).count + ModuleFit.For(s).extra, t0 == DroneType.Hyperball ? ModuleFit.MaxObjectsTop : ModuleFit.MaxObjects);
                int more = Mathf.Min(left, wish - have);
                ballAllow[s] = have + more; left -= more;
            }
        }
        for (int s = 0; s < Cap; s++)
        {
            var t = s < DroneSquad.Slots ? DroneBuild.ActiveType(s) : DroneType.None;
            int lv = s < DroneSquad.Slots ? DroneBuild.LevelOf(s) : 0;
            if (t != DroneType.None && !Has(t)) t = DroneType.None;
            if (slots[s].type != t) { Reset(s); slots[s].type = t; }
            slots[s].level = lv;
            if (t == DroneType.None) continue;
            var L = LiveFor(s, t, lv);
            if (L.every > 1f) RosterSprites.SetCharge(s, slots[s].acc / L.every);
            Vector2 body = battery != null ? (Vector2)battery.BodyAt(s) : (Vector2)shipAt;
            bodyAt[s] = body;
            if (!running) continue;
            // A FUSION MADE FROM A PULSAR KEEPS ITS SHIELD: a thin ring from the ship that clears the enemy shots round it (both parents' jobs show)
            if (DroneBuild.Shielded(s))
            {
                slots[s].shield += dt;
                if (slots[s].shield >= FusionPower.ShieldEvery)
                {
                    slots[s].shield = 0f; Shields++;
                    HostileShots.ClearWithin(shipAt, FusionPower.ShieldRadius);
                    AddRing(shipAt, FusionPower.ShieldRadius, .4f, DroneWave2Art.CoilBlue, false, 0f, AtFx.None, s);
                }
            }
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
        if (running) { StepShots(dt); StepMines(dt); StepZones(dt); StepRings(dt); StepLines(dt); StepEchoes(dt); }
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

    // EXHALE (Exhale): a paid pause is being held. Every drone with a cadence comes `share` of it nearer its next beat, never
    // past ready (an always-on kind -- every <= 0 -- has nothing to bring forward).
    public static void WindUp(float share)
    {
        if (share <= 0f) return;
        for (int s = 0; s < Cap; s++)
        {
            if (slots[s].type == DroneType.None) continue;
            float every = LiveFor(s, slots[s].type, slots[s].level).every;   // (the slot's real cadence: its modules included)
            if (every > 0f && slots[s].acc < every) slots[s].acc = Mathf.Min(every, slots[s].acc + share * every);
        }
    }
    // (Exhale: a free pause gives its wind-up back)
    static readonly float[] savedAcc = new float[Cap];
    public static void SaveCadence() { for (int s = 0; s < Cap; s++) savedAcc[s] = slots[s].acc; }
    public static void RestoreCadence() { for (int s = 0; s < Cap; s++) slots[s].acc = savedAcc[s]; }

    // The cadence accumulator of slot `s` and its length (tests).
    public static float Acc(int s) { return s >= 0 && s < Cap ? slots[s].acc : 0f; }

    static void Reset(int s)
    {
        slots[s] = default(Slot);
        for (int k = 0; k < BallsPerSlot; k++) balls[s * BallsPerSlot + k].on = false;
        for (int i = 0; i < MaxShots; i++) if (shots[i].slot == s) { shots[i].on = false; shots[i].last = null; }
        for (int i = 0; i < MaxMines; i++) if (mines[i].slot == s) mines[i].on = false;
        owed[s] = 0f; procUntil[s] = 0f; skipUntil[s] = 0f; echoCount[s] = 0;
    }

    // The world is being left (BoardSweep): everything set down or in flight fades. The drones' own charge carries on, and so does the
    // speed a HYPERBALL's balls have reached (ballSpeed).
    public static void ClearWorld(bool ghosts = true)
    {
        if (ghosts && linePool != null) { linePool.Ghost(); armPool.Ghost(); orbPool.Ghost(); ringPool.Ghost(); }
        ClearFlying();
        HideAll();
    }

    static void ClearFlying()
    {
        for (int i = 0; i < balls.Length; i++) balls[i].on = false;
        for (int i = 0; i < MaxShots; i++) { shots[i].on = false; shots[i].last = null; }
        for (int i = 0; i < MaxMines; i++) mines[i].on = false;
        for (int i = 0; i < MaxZones; i++) zones[i].on = false;
        for (int i = 0; i < MaxLines; i++) lines[i].on = false;
        KillDarts(); reachFight = null;
        for (int i = 0; i < MaxRings; i++) rings[i].on = false;
        for (int i = 0; i < MaxEchoes; i++) { echoes[i].on = false; echoes[i].t = null; }
        armCount = 0;
        marked = null;
    }

    public static void ReleaseAll()
    {
        for (int s = 0; s < Cap; s++) { Reset(s); ballSpeed[s] = 0f; ballType[s] = DroneType.None; }
        ClearFlying();
        for (int i = 0; i < GateSize; i++) { gateId[i] = 0; gateWho[i] = 0; gateUntil[i] = 0f; }
        pauseSet = false; clock = 0f; SquadBonus = 0f; RosterSprites.Reset();
        bossClock = -1f; bossSlot = -1; for (int s = 0; s < Cap; s++) { bossBank[s] = 0f; reachAcc[s] = 0f; }
        HideAll();
    }

    // ================= helpers =================

    static bool Live_(ClearTarget t) { return t != null && t.isActiveAndEnabled && FloatieAim.Valid(t); }

    // THE HIT GATE: one hit per ENEMY, per DRONE, per OBJECT of that drone (ball k, laser arm k, saw line k, ring k) every gap seconds of the
    // world's clock. The gap is the drone's own period (Live.gap: never under ModuleFit.MinPeriod, so never a hit a frame), which is why a
    // level or a rate module that shortens the period counts. It used to be one gate per enemy for ALL drones with fixed gaps: drones blocked
    // each other (one ARC WELDER swipe shut every other gated drone out of that enemy for up to 1.8 s), and a second ball or laser on a big
    // target added nothing. Fixed table, open addressing; when a probe run is full of live entries the one that ends soonest is reused
    // (that enemy may be hit once early: never a hit lost).
    static bool Gate(int slot, int obj, ClearTarget t, float gap)
    {
        int id = t.GetInstanceID(), who = (slot + 1) * 64 + obj;
        int h = ((id * 31) ^ (who * 131)) & (GateSize - 1);
        int free = -1, evict = h;
        float soonest = float.MaxValue;
        for (int p = 0; p < GateProbes; p++)
        {
            int i = (h + p) & (GateSize - 1);
            if (gateWho[i] == who && gateId[i] == id)
            {
                if (gateUntil[i] > clock) return false;
                gateUntil[i] = clock + gap;
                return true;
            }
            if (gateUntil[i] <= clock) { if (free < 0) free = i; }
            else if (gateUntil[i] < soonest) { soonest = gateUntil[i]; evict = i; }
        }
        int at = free >= 0 ? free : evict;
        gateId[at] = id; gateWho[at] = who; gateUntil[at] = clock + gap;
        return true;
    }
    // (tests) is the gate of this drone's object closed on that enemy now?
    public static bool GateClosed(int slot, int obj, ClearTarget t)
    {
        int id = t.GetInstanceID(), who = (slot + 1) * 64 + obj;
        for (int i = 0; i < GateSize; i++) if (gateWho[i] == who && gateId[i] == id) return gateUntil[i] > clock;
        return false;
    }

    // Damage a full pool could not show goes to the drone's next hit (nothing a module adds is ever dropped).
    public static void Owe(int slot, float dmg) { if (slot >= 0 && slot < Cap && dmg > 0f) { owed[slot] += dmg; Paid++; } }
    public static float OwedTo(int slot) { return slot >= 0 && slot < Cap ? owed[slot] : 0f; }

    static Color FxColour(AtFx fx)
    {
        if ((fx & AtFx.Freeze) != 0) return DroneWave2Art.Ice;
        if ((fx & AtFx.Burn) != 0) return DroneWave2Art.Flame;
        if ((fx & AtFx.Shock) != 0) return DroneWave2Art.CoilBlue;
        if ((fx & AtFx.Pull) != 0) return DroneWave2Art.Grav;
        if ((fx & AtFx.Dust) != 0) return DroneWave2Art.PlateGold;
        return DroneWave2Art.SawCyan;
    }


    // ONE HIT of a drone, with its modules: CRIT's roll (x3, the crit spark), the damage owed to it, then the strike; and after a hit of its
    // own (primary: not a shard, a link or an echo) the on-hit extras (SPLIT, ARC, ECHO). 0: nothing was there, 1: it was hit, 2: it died.
    // A ROSTER ATTACK ON A BOSS (2026-12-25). Every other attack is converted on its way to a boss: the guns fire once every
    // FloatieTuning.BossCooldown (5 s, against 2 s: one heart every 5 s, a fifth of a heart a second for each gun), an ultimate takes
    // ShipAttackHits.UltimateBossDamageScale (x0.75). The roster's attacks had no conversion at all, and against one big body they land 3 to 15
    // hearts a second each (a GATLING WING: 2 shots of .4 every .22 s, more with its levels): 15 to 70 guns' worth, a boss dead in 2 to
    // 10 s. Nobody saw it because their shots did nothing to a boss (the bug fixed in Land(int, ClearTarget) below). So a boss takes
    // BossWeight of every roster hit. Bosses only: ordinary enemies and elites take the hit as it is. No cap, no window, no boss health.
    public static float BossWeight = .02f;
    // A BOSS IS ABOVE THE SHIP, and six fusions fire behind it, under it or round it (SHRAPNEL WALL, STORMWALL, SHREDDER SCREEN, VOID SCYTHE,
    // SAPPER, MAELSTROM BLADE): against a boss they did nothing at all. While a boss is in the fight every second volley or field of one
    // that fires to the rear goes at the boss, a saw line that patrols under the ship patrols across the boss's underside, every second
    // charge laid at the top of the lane is laid on the boss, and the first shot of a spiral flies at it.
    static ClearTarget bossNow;

    // A CLOSE-RANGE DRONE REACHES A BOSS (2026-12-25). A ring, a blade, a saw, a coil or a charge laid round the ship never touches a
    // boss from the row a pilot usually flies: an average squad was a gun or two and passengers. While a boss is in the fight every
    // such DRONE or EVOLUTION throws a DART at it once every ReachEvery, worth ReachShare of what its attack does to one enemy in that
    // time, with its burn or its frost. Up close its own attack lands as well, so closing in still pays about twice over. Bosses
    // only; nothing changes for any other enemy.
    // THE DART (user, on the phone: "the first boss keeps shooting a quick lazer at player"). It was a thin line from the drone to the
    // boss, there at full length for a sixth of a second in the world's cue colour -- the colour of the boss's own attacks: it read as
    // the boss shooting the pilot. Now it plainly LEAVES THE DRONE AND FLIES UP: the drone's own small shot (a saw, a charge, a
    // spark, a flame, a shard) with a short tail, in the drone's own colour and never the world's cue colour or pink, and a small
    // hit mark where it lands. The drones throw one after another, not all on one frame. The fusions that send part of their fire
    // forward use the same dart: SHREDDER SCREEN's and VOID SCYTHE's saw, SAPPER's charge, STORMWALL's field.
    public const float ReachEvery = 1.2f, ReachShare = .6f, ReachClose = 1.4f, ReachNear = 1.2f, ReachFar = 3.5f;
    public const float DartSpeed = 15f, DartTail = .55f, DartSize = .3f, ReachStagger = .2f;
    public const int MaxDarts = 24;
    struct Dart { public bool on; public Vector2 at, from; public float dmg, radius, life; public AtFx fx; public int slot, kind; public DroneType type; public Color c; }
    static readonly Dart[] darts = new Dart[MaxDarts];
    static Wave2Pool dartPool, dartTailPool;
    static readonly float[] reachAcc = new float[Cap], bossReachBy = new float[Cap];
    static readonly Vector2[] bodyAt = new Vector2[Cap];
    static Vector2 lastShip; static float hullClear; static int bossWorld;
    static ClearTarget bossBody; static object reachFight;
    static bool reaching;
    public static float BossReachDealtBy(int slot) { return slot >= 0 && slot < Cap ? bossReachBy[slot] : 0f; }
    public static int Reaches;
    public static int LiveDarts { get { int n = 0; for (int i = 0; i < MaxDarts; i++) if (darts[i].on) n++; return n; } }
    public static bool DartAt(int k, out Vector2 at) { at = Vector2.zero; for (int i = 0; i < MaxDarts; i++) if (darts[i].on && k-- == 0) { at = darts[i].at; return true; } return false; }
    public static bool ReachesBoss(DroneType t)
    {
        if (t == DroneType.None || DroneTypes.IsModule(t)) return false;
        // (the two fusions whose saw line patrols under the ship: their saw is thrown at the boss)
        if (t == DroneType.ShredderScreen || t == DroneType.VoidScythe) return true;
        if (DroneTypes.IsFusion(t)) return false;
        // (the drones on the older code: the saws, the coils, the mines)
        if (t == DroneType.OrbitBlade || t == DroneType.BuzzsawHalo || t == DroneType.TeslaCoil || t == DroneType.StormFront || t == DroneType.MineLayer) return true;
        var sp = DroneTypes.Row(t).spec;
        return sp.kind == AtKind.Aura || sp.kind == AtKind.Pulse || sp.kind == AtKind.Blade || (sp.kind == AtKind.Trap && sp.aim != AtAim.Column) || (sp.kind == AtKind.Zone && sp.aim == AtAim.Ship);
    }

    // The dart's art: the drone's own small shot (DroneWave2Art, all of it in the game already).
    public static Sprite ReachArt(DroneType t)
    {
        switch (t)
        {
            case DroneType.OrbitBlade: case DroneType.BuzzsawHalo: case DroneType.ArcWelder: case DroneType.PlasmaScythe: case DroneType.PrismRing:
            case DroneType.Spectrum: case DroneType.ShredderScreen: case DroneType.VoidScythe: return DroneWave2Art.Saw;
            // (a charge is thrown as the squad's small white missile: the mine itself is a dark ball, lost on a night sky and an enemy's mine to the eye)
            case DroneType.MineLayer: case DroneType.DemolitionField: case DroneType.Sapper: return DroneWave2Art.Missile;
            case DroneType.TeslaCoil: case DroneType.StormFront: case DroneType.Stormwall: return DroneWave2Art.Spark;
            case DroneType.Corona: case DroneType.PlasmaMantle: return DroneWave2Art.FlameSprite;
            case DroneType.AbsoluteZero: return DroneWave2Art.Frost;
            // (a pulse throws a spark: the orb carries a violet rim of its own, too near pink)
            default: return DroneWave2Art.Spark;
        }
    }

    // The dart's colour: the drone's own (DroneLooks, where no two families read alike), unless that is pink or close to the world's cue
    // colour -- the colour of everything the boss throws -- when it is the first of the roster's element colours that is neither.
    static readonly Color[] reachSpare = { new Color(.35f, 1f, .95f), new Color(1f, .86f, .35f), new Color(.6f, 1f, .45f), Color.white };
    // (pink, rose, salmon, magenta: red well above green, with blue up at green's level or over it. Orange and gold have no blue, violet no such red.)
    public static bool Pinkish(Color c) { return c.r > .7f && c.r - c.g > .2f && c.b > c.g - .08f && c.b > .4f; }
    public static bool NearCue(Color c, int world)
    {
        Color cue = BeamKeyline.CueColour(world);
        float dr = c.r - cue.r, dg = c.g - cue.g, db = c.b - cue.b;
        return dr * dr + dg * dg + db * db < .2f;
    }
    public static Color ReachColour(DroneType t, int world)
    {
        // (lifted toward white: a dart is small and has to read on a dark sky)
        Color own = Color.Lerp(DroneLooks.FamilyColour(t), Color.white, .35f); own.a = 1f;
        if (!Pinkish(own) && !NearCue(own, world)) return own;
        for (int i = 0; i < reachSpare.Length; i++) if (!NearCue(reachSpare[i], world)) return reachSpare[i];
        return Color.white;
    }

    // The head's tint. A sprite with a body of its own (the saw's steel, the missile's casing) is multiplied by it, so those take the
    // drone's colour lifted most of the way to white: the dart reads as a light, friendly shot of that colour, never a dark ball.
    public static Color ReachHead(DroneType t, int world)
    {
        Color c = ReachColour(t, world);
        var art = ReachArt(t);
        return art == DroneWave2Art.Saw || art == DroneWave2Art.Missile || art == DroneWave2Art.Orb ? Color.Lerp(c, Color.white, .6f) : c;
    }

    // Throws a dart from the drone (kind 0: one hit of the reach; 1: a charge that bursts; 2: a field that opens where it lands). With no
    // dart free, or nothing of its path clear of the ship, it lands at once: nothing is lost.
    static void Throw(int s, DroneType t, Vector2 body, float dmg, AtFx fx, int kind, float radius, float life)
    {
        Vector2 bossAt = bossNow.transform.position;
        Vector2 end = bossAt + (body - bossAt).normalized * bossNow.Radius * .6f;
        Vector2 from = body;
        bool clear = ClipOffHull(ref from, end, lastShip, hullClear);
        int free = -1;
        for (int i = 0; i < MaxDarts && free < 0; i++) if (!darts[i].on) free = i;
        var d = new Dart { on = true, at = from, from = body, dmg = dmg, radius = radius, life = life, fx = fx, slot = s, kind = kind, type = t, c = ReachColour(t, bossWorld) };
        if (clear) { LastReachFrom = from; LastReachTo = end; LastReachColour = d.c; }
        if (!clear || free < 0) { LandDart(ref d, end); return; }
        darts[free] = d;
    }

    static void LandDart(ref Dart d, Vector2 at)
    {
        d.on = false;
        if (bossBody == null) return;
        if (d.kind == 1) { Burst(d.slot, at, d.radius, d.dmg, d.fx, false); AddRing(at, d.radius, .3f, FxColour(d.fx), false, 0f, AtFx.None, d.slot); }
        else if (d.kind == 2) AddZone(d.slot, bossBody.transform.position, d.radius, d.life, d.dmg, d.fx, true);
        else
        {
            reaching = true;
            try { Hit(d.slot, bossBody, d.dmg, d.from, d.fx, 0, false); } finally { reaching = false; }
        }
    }

    static void StepDarts(float dt)
    {
        for (int i = 0; i < MaxDarts; i++)
        {
            if (!darts[i].on) continue;
            Vector2 bossAt = bossBody.transform.position;
            Vector2 end = bossAt + (darts[i].at - bossAt).normalized * bossBody.Radius * .6f;
            Vector2 to = end - darts[i].at;
            float step = DartSpeed * dt;
            if (to.magnitude <= step) { LandDart(ref darts[i], end); continue; }
            darts[i].at += to.normalized * step;
        }
    }
    static void KillDarts() { for (int i = 0; i < MaxDarts; i++) darts[i].on = false; }

    static void BossReach(float dt, Vector2 shipAt, FloatieBattery battery)
    {
        Vector2 bossAt = bossNow.transform.position;
        for (int s = 0; s < Cap && s < DroneSquad.Slots; s++)
        {
            var t = DroneBuild.ActiveType(s);
            if (!ReachesBoss(t) || !DroneSquad.IsActive(s)) { reachAcc[s] = 0f; continue; }
            reachAcc[s] += dt;
            if (reachAcc[s] < ReachEvery) continue;
            reachAcc[s] = 0f;
            int lv = DroneBuild.LevelOf(s);
            float dmg; AtFx fx = AtFx.None;
            if (Has(t))
            {
                var L = LiveFor(s, t, lv);
                dmg = ReachShare * L.dmg * ReachEvery / (L.every > .05f ? L.every : .5f);
                fx = L.s.fx & ~(AtFx.Shock | AtFx.Mark | AtFx.Pull | AtFx.Dust);
            }
            else dmg = ReachShare * (1f + .2f * (lv - 1));
            Vector2 body = battery != null ? (Vector2)battery.BodyAt(s) : shipAt;
            // (up close the dart is harder: ReachClose within ReachNear of the boss's hull, falling to x1 at ReachFar)
            dmg *= Mathf.Lerp(ReachClose, 1f, Mathf.InverseLerp(ReachNear, ReachFar, (body - bossAt).magnitude - bossNow.Radius));
            Throw(s, t, body, dmg, fx, 0, 0f, 0f);
            Reaches++;
        }
    }
    public static Vector2 LastReachFrom, LastReachTo;   // (tests: where the last dart left from, clear of the ship, and where it is going)
    public static Color LastReachColour;

    // How far the ship's drawing reaches from its centre (ship-local units).
    static int hullShip = -1; static float hullReach;
    public static float HullReach(int ship)
    {
        if (ship == hullShip) return hullReach;
        var shape = ShipHitbox.ShapeFor(ship);
        // (the hit polygon is smaller than the art; the shield line runs round the whole drawing, so that is what is kept clear)
        float reach = ShipHitbox.PickupRadius;
        if (shape != null) foreach (var p in shape.shield) reach = Mathf.Max(reach, p.magnitude - ShipHitbox.ShieldMargin);
        hullShip = ship; hullReach = reach;
        return reach;
    }

    // Moves the line's start past the circle round the ship when the line would cross it; false: nothing of it is left to draw. (pure)
    public static bool ClipOffHull(ref Vector2 a, Vector2 b, Vector2 centre, float r)
    {
        Vector2 d = b - a, m = a - centre;
        float A = d.sqrMagnitude;
        if (A < 1e-8f) return false;
        float B = 2f * Vector2.Dot(m, d), C = m.sqrMagnitude - r * r, disc = B * B - 4f * A * C;
        if (disc <= 0f) return true;   // never meets it
        float root = Mathf.Sqrt(disc), t0 = (-B - root) / (2f * A), t1 = (-B + root) / (2f * A);
        if (t1 <= 0f || t0 >= 1f) return true;   // the circle is behind the start or past the end
        if (t1 >= 1f) return false;              // it ends inside
        a += d * t1;
        return true;
    }

    static bool BossAhead(int s) { if (bossNow == null) return false; slots[s].fwd = !slots[s].fwd; return slots[s].fwd; }
    static float bossClock = -1f; static int bossSlot = -1; static Vector2 bossFrom;
    static readonly float[] bossBank = new float[Cap];

    static int Land(int slot, ClearTarget t, float dmg, Vector2 from, Color tint, bool primary, out Vector2 at)
    {
        at = from;
        if (!Live_(t)) return 0;
        bool boss = !AsOnMasterForTests && ShipTargets.IsBossTarget(t);
        if (boss)
        {
            // ONE ATTACK HITS THE BOSS ONCE: a blast, a ring, a beam or a field that covers both bodies of the Hollow Warden (one health
            // pool, two bodies) is one hit, not two (the same drone, the same instant, from the same point)
            if (bossClock == clock && bossSlot == slot && (bossFrom - from).sqrMagnitude < 1e-8f) return 0;
            bossClock = clock; bossSlot = slot; bossFrom = from;
        }
        at = t.transform.position;
        var m = ModuleFit.For(slot);
        bool crit = primary && m.critChance > 0f && (CritRollForTests >= 0f ? CritRollForTests : Random.value) < m.critChance;
        if (crit) { dmg *= DroneTypes.CritDamage; Crits++; }
        if (primary && slot >= 0 && slot < Cap && owed[slot] > 0f) { dmg += owed[slot]; owed[slot] = 0f; }
        if (t == marked) dmg *= 1f + MarkBonus;
        float full = dmg;   // (what the hit is worth to its procs: shards and arcs fly on to ordinary enemies)
        if (boss)
        {
            dmg *= BossWeight;
            // (each drone's own trim on a boss, and its lash's: FusionPower.BossTrim / BossReachTrim)
            if (slot >= 0 && slot < Cap) dmg *= reaching && !DroneTypes.IsFusion(DroneBuild.TypeOf(slot)) ? FusionPower.BossReachTrim(DroneBuild.TypeOf(slot), DroneBuild.LevelOf(slot)) : FusionPower.BossTrim(DroneBuild.TypeOf(slot), DroneBuild.LevelOf(slot));
            // (with the health bars off a hit is rounded UP to a quarter heart: a share of one would count as a whole quarter, so it is
            //  banked for the drone and paid in whole quarters)
            if (!EnemyHp.Bars && slot >= 0 && slot < Cap)
            {
                bossBank[slot] += dmg;
                dmg = Mathf.Floor(bossBank[slot] * HeartDamage.PerHeart + 1e-4f) * HeartDamage.Quarter;
                bossBank[slot] -= dmg;
                if (dmg <= 0f) return 1;
            }
        }
        bool dead = DroneForms.Strike(t.gameObject, shipId, dmg, from, tint);
        Hits++; Dealt += dmg;
        if (slot >= 0 && slot < Cap) { dealtBy[slot] += dmg; if (boss) { bossBy[slot] += dmg; bossRosterBy[slot] += dmg; if (reaching) bossReachBy[slot] += dmg; } }
        if (crit) DroneLookFx.Crit(at, ((Vector3)(at - from)).sqrMagnitude > 1e-6f ? (Vector3)(at - from).normalized : Vector3.up, false);
        if (primary) Procs(slot, m, t, at, full);
        return dead ? 2 : 1;
    }

    // one hit with the build's statuses; false when the enemy is gone
    static bool Hit(int slot, ClearTarget t, float dmg, Vector2 from, AtFx fx, int jumps = 2, bool primary = true)
    {
        Vector2 at;
        int r = Land(slot, t, dmg, from, FxColour(fx), primary, out at);
        if (r == 0) return false;
        if (r == 2) { if ((fx & AtFx.Dust) != 0) score.AwardStarDust(.4f); return true; }
        if (t == null || !t.isActiveAndEnabled) return true;
        var go = t.gameObject;
        // (A FUSION'S STATUSES ARE STRONGER than an evolution's: it freezes longer, burns and tugs one step harder -- FusionPower.ControlGain)
        bool fused = slot >= 0 && slot < Cap && DroneTypes.IsFusion(slots[slot].type);
        if ((fx & AtFx.Freeze) != 0)
        {
            if (DroneForms.Ordinary(go, true)) DroneAfflictions.Glaciate(t, fused ? 1.8f * FusionPower.ControlGain : 1.8f); else DroneAfflictions.Slow(t, fused ? 4 : 3);
        }
        if ((fx & AtFx.Burn) != 0) DroneAfflictions.Ignite(t, fused ? 4 : 3);
        if ((fx & AtFx.Pull) != 0) DroneAfflictions.Tug(at, fused ? 4 : 3, t);
        if ((fx & AtFx.Mark) != 0 && marked != t) { marked = t; markClock = 0f; Marks++; }
        if ((fx & AtFx.Shock) != 0 && jumps > 0) ChainFrom(slot, t, dmg * .5f, jumps, fx & ~AtFx.Shock, 2.2f);
        return true;
    }

    // A HIT FROM A DRONE THAT RUNS ON THE OLDER CODE (a saw, a coil, a lance, a mine, a missile: DroneForms, DroneMines, DroneMissiles), so the
    // same modules reach it: AMPLIFIER and a VANGUARD's bonus (they never did), the evolution's own level, the rate lane paid as damage where
    // the drone has no beat to speed up (ratePaid), CRIT, SPLIT, ARC, ECHO. True when the enemy died.
    public static bool ModHit(int slot, ClearTarget t, float dmg, Vector2 from, Color tint, bool primary = true, bool ratePaid = false)
    {
        Vector2 at;
        dmg *= AmpMul * DroneBuild.EvoStep(slot) * (ratePaid ? ModuleFit.RatePaid : 1f);
        return Land(slot, t, dmg, from, tint, primary, out at) == 2;
    }

    // THE ON-HIT EXTRAS of a drone's own hit. ECHO: every Nth hit goes again EchoDelay later as a ghost, at a share. SPLIT: shards to the
    // nearest other enemies. ARC: a chain on from the enemy. Split and Arc at most once every ProcGap seconds a drone (a ring that ticks ten
    // enemies throws one set, not ten).
    static void Procs(int slot, ModuleFit.Mods m, ClearTarget t, Vector2 at, float dmg)
    {
        if (slot < 0 || slot >= Cap || m.shape == FitShape.None || m.shape == FitShape.Gun) return;
        int echo = m.shape == FitShape.Pod ? 0 : ModuleFit.SquadEcho;   // (a missile pod's echo is a whole second volley: the gun's)
        if (echo > 0 && ++echoCount[slot] >= ModuleFit.EchoEvery(echo))
        {
            echoCount[slot] = 0;
            QueueEcho(slot, t, at, dmg * ModuleFit.EchoShare(echo));
        }
        if ((m.split <= 0 && (m.arc <= 0 || m.shape == FitShape.Coil)) || clock < procUntil[slot]) return;
        bool did = false;
        if (m.split > 0) did |= ThrowShards(slot, at, t, dmg * ModuleFit.SplitShare(m.split), ModuleFit.SplitShards(m.split)) > 0;
        if (m.arc > 0 && m.shape != FitShape.Coil) did |= ChainAt(slot, at, t, dmg * ModuleFit.ArcShare(m.arc), ModuleFit.ArcJumps(m.arc), AtFx.None, ModuleFit.ArcReach) > 0;
        if (did) procUntil[slot] = clock + ModuleFit.ProcGap;
    }

    // The n nearest enemies within reach of a point, one aside, into `picked` (nearest first); returns how many.
    static int PickOthers(Vector2 at, ClearTarget skip, int n, float reach)
    {
        int found = 0;
        var live = ClearTarget.Hazards;
        for (int k = 0; k < n && k < picked.Length; k++)
        {
            ClearTarget best = null;
            float bestSq = reach * reach;
            for (int i = 0; i < live.Count; i++)
            {
                var e = live[i];
                if (e == null || e == skip || !e.isActiveAndEnabled) continue;
                float sq = ((Vector2)e.transform.position - at).sqrMagnitude;
                if (sq >= bestSq) continue;
                bool used = false;
                for (int p = 0; p < found; p++) if (picked[p] == e) { used = true; break; }
                if (used || !FloatieAim.Valid(e)) continue;
                bestSq = sq; best = e;
            }
            if (best == null) break;
            picked[found++] = best;
        }
        return found;
    }

    // SPLIT: a thin shard line from the hit to each of the n nearest other enemies in reach, each hit for dmg.
    static int ThrowShards(int slot, Vector2 at, ClearTarget skip, float dmg, int n)
    {
        Color c = ShotAtoms.Colour(ShotAtom.Split);
        int found = PickOthers(at, skip, n, ModuleFit.SplitReach);
        for (int p = 0; p < found; p++)
        {
            var e = picked[p]; picked[p] = null;
            if (e == null) continue;
            AddLine(at, e.transform.position, .14f, .035f, c);
            Hit(slot, e, dmg, at, AtFx.None, 0, false);
            Shards++;
        }
        return found;
    }

    // RICOCHET on a saw: the cut skips on to the n nearest other enemies (a thin line and a bounce spark each), every skip a hit of dmg. At
    // most once every ProcGap seconds a drone. Returns how many it reached.
    static readonly float[] skipUntil = new float[Cap];
    public static int Skip(int slot, Vector2 at, ClearTarget skip, float dmg, int n, float reach, Color tint)
    {
        if (slot < 0 || slot >= Cap || n <= 0 || clock < skipUntil[slot]) return 0;
        int found = PickOthers(at, skip, n, reach);
        for (int p = 0; p < found; p++)
        {
            var e = picked[p]; picked[p] = null;
            if (e == null) continue;
            Vector2 to = e.transform.position;
            AddLine(at, to, .12f, .04f, tint);
            FloatieFx.Spark(FloatieFx.Kind.Bounce, to, (to - at).sqrMagnitude > 1e-6f ? (Vector3)(to - at).normalized : Vector3.up, tint);
            Vector2 hitAt;
            Land(slot, e, dmg, at, tint, false, out hitAt);
        }
        if (found > 0) skipUntil[slot] = clock + ModuleFit.ProcGap;
        return found;
    }

    static void ChainFrom(int slot, ClearTarget start, float dmg, int jumps, AtFx fx, float reach)
    {
        if (start == null) return;
        Chains += ChainAt(slot, start.transform.position, start, dmg, jumps, fx, reach);
    }

    // lightning from a point on to the nearest enemy, then the next (never back to the one before): every link a hit of dmg
    static int ChainAt(int slot, Vector2 from, ClearTarget skip, float dmg, int jumps, AtFx fx, float reach)
    {
        ClearTarget cur = skip, prev = null;
        Vector2 at = from;
        int links = 0;
        for (int j = 0; j < jumps; j++)
        {
            var next = DroneForms.NearestEnemy(at, reach, cur, prev);
            if (next == null) break;
            Vector2 to = next.transform.position;
            AddLine(at, to, .15f, .05f, DroneWave2Art.CoilBlue);
            Hit(slot, next, dmg, at, fx, 0, false);
            links++; Arcs++;
            prev = cur; cur = next; at = to;
        }
        return links;
    }

    static void QueueEcho(int slot, ClearTarget t, Vector2 at, float dmg)
    {
        for (int i = 0; i < MaxEchoes; i++)
        {
            if (echoes[i].on) continue;
            echoes[i] = new Echo { on = true, t = t, at = at, due = ModuleFit.EchoDelay, dmg = dmg, slot = slot };
            return;
        }
        Owe(slot, dmg);
    }

    // ECHO's ghosts: the hit goes again where it landed (on the same enemy if it lives, else on whatever is nearest that spot)
    static void StepEchoes(float dt)
    {
        for (int i = 0; i < MaxEchoes; i++)
        {
            if (!echoes[i].on) continue;
            echoes[i].due -= dt;
            if (echoes[i].due > 0f) continue;
            var e = echoes[i];
            echoes[i].on = false; echoes[i].t = null;
            var t = Live_(e.t) ? e.t : DroneForms.NearestEnemy(e.at, .9f);
            if (t == null) continue;
            AddRing(t.transform.position, .38f, .22f, DroneWave2Art.Echo, false, 0f, AtFx.None, e.slot);
            Hit(e.slot, t, e.dmg, e.at, AtFx.None, 0, false);
            Echoes++;
        }
    }

    // every enemy within r of at (a burst); returns how many were hit
    static int Burst(int slot, Vector2 at, float r, float dmg, AtFx fx, bool clearShots)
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
            if (Hit(slot, t, dmg, at, fx)) n++;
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

    // TWIN on a beat: the extra objects follow the beat one by one (an echo ring, a second pulse), spaced so they all fit before the next beat
    static float ExtraGap(Live L) { return Mathf.Min(.14f, L.every / (L.extra + 1f)); }

    static void StepAura(int s, Live L, Vector2 ship, float dt)
    {
        if (slots[s].pend > 0)
        {
            slots[s].pendIn -= dt;
            if (slots[s].pendIn <= 0f)
            {
                slots[s].pend--; slots[s].pendIn = ExtraGap(L);
                Burst(s, ship, L.radius, L.dmg * L.share, L.s.fx, false);
                AddRing(ship, L.radius, .3f, FxColour(L.s.fx), false, 0f, AtFx.None, s);
            }
        }
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f; RosterSprites.NoteFire(s);
        Burst(s, ship, L.radius, L.dmg, L.s.fx, slots[s].level >= DroneTypes.FromOld(3) || DroneTypes.IsEvolution(slots[s].type));
        AddRing(ship, L.radius, .3f, FxColour(L.s.fx), false, 0f, AtFx.None, s);
        slots[s].pend = L.extra; slots[s].pendIn = ExtraGap(L);
    }

    // BLADE: pattern 0 swipes (a crescent each side on the beat), 1 turning arms, 2 a patrol line under the ship, 3 a turning fan, 4 one giant arm
    static void StepBlade(int s, Live L, Vector2 ship, float dt)
    {
        var sl = slots[s];
        Color c = FxColour(L.s.fx);
        if (L.s.pattern == 0)
        {
            slots[s].acc += dt;
            if (slots[s].acc < L.every) return;
            slots[s].acc = 0f; slots[s].side = !slots[s].side; RosterSprites.NoteFire(s);
            // (TWIN: each extra swipe is one more crescent a little farther out, at its share)
            for (int pass = 0; pass <= L.extra; pass++)
            {
                float reach = L.radius * (1f + .15f * pass), dmg = pass == 0 ? L.dmg : L.dmg * L.share;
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
                        if (d.x * sx < -.1f || d.sqrMagnitude > (reach + t.Radius) * (reach + t.Radius)) continue;
                        Hit(s, t, dmg, ship, L.s.fx);
                    }
                    AddLine(ship, ship + new Vector2(sx * reach, .25f + .22f * pass), .16f, pass == 0 ? .09f : .06f, c);
                }
            }
            return;
        }
        float speed = L.s.speed > 0f ? L.s.speed : 90f;
        if (L.s.pattern != 2) slots[s].angle = Mathf.Repeat(sl.angle + speed * dt, 360f);
        if (L.s.pattern == 2)
        {
            // (its sweep is the slot's own phase, 1.3 radians a second, so the rate lane can quicken it: a saw line has no beat)
            slots[s].angle = Mathf.Repeat(sl.angle + PatrolSweep * L.faster * dt, 360f);
            float phase = slots[s].angle * Mathf.Deg2Rad;
            // A PATROL SAW: a line under the ship that sweeps from side to side. A DRONE's line is as long as its level's reach (ARC WELDER: its
            // reach did nothing before); a fusion's keeps the 2.4 it always had. TWIN: one more line a little lower on its own phase, at its share.
            float half = (DroneTypes.Row(sl.type).cls == DroneClass.Form ? L.radius : 1.2f * L.size), sweep = ViewRect().width * .5f * .8f;
            int linesN = 1 + L.extra;
            for (int k = 0; k < linesN; k++)
            {
                float y = ship.y - .9f - .32f * k;
                float x = ship.x + Mathf.Sin(phase + k * 6.2832f / linesN) * sweep;
                Vector2 a = new Vector2(x - half, y), b = new Vector2(x + half, y);
                AddArm(a, b, k == 0 ? .07f : .05f, c);
                BladeHit(s, k, ship, a, b, k == 0 ? L.dmg : L.dmg * L.share, L);
            }
            return;
        }
        // TURNING ARMS. The drone's own arms (a fan: three a count; the giant scythe: one), then TWIN's extra arms at their share, all spread
        // evenly. No drone flies more than its cap of lasers: what a module asks past it is shared out over the arms that fly.
        int own = L.s.pattern == 3 ? L.count * 3 : (L.s.pattern == 4 ? 1 : L.count);
        int cap = L.s.pattern == 3 ? MaxArms / 2 : ModuleFit.MaxObjects;
        int n = Mathf.Min(own + L.extra, Mathf.Max(own, cap));
        float lost = ShareOfLost(L.dmg, own, L.extra, L.share, n);
        for (int a = 0; a < n; a++)
        {
            bool extra = a >= own;
            float ang = (slots[s].angle + 360f * a / n) * Mathf.Deg2Rad;
            float len = extra && L.s.pattern == 4 ? L.radius * .6f : L.radius;
            Vector2 tip = ship + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * len;
            Vector2 root = ship + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * .55f;
            AddArm(root, tip, (L.s.pattern == 4 ? .16f : .07f) * (extra ? .7f : 1f), c);
            BladeHit(s, a, ship, root, tip, (extra ? L.dmg * L.share : L.dmg) + lost, L);
        }
    }

    // NOTHING A CAP HIDES IS LOST: a drone that wants own + extra objects (the extras at a share of dmg) but flies only fly of them gives each
    // flying object this much more damage, so the whole is what it would have been.
    public static float ShareOfLost(float dmg, int own, int extra, float share, int fly)
    {
        fly = Mathf.Max(1, fly);
        float all = dmg * (own + extra * share), flown = 0f;
        for (int k = 0; k < fly && k < own + extra; k++) flown += k < own ? dmg : dmg * share;
        return Mathf.Max(0f, all - flown) / fly;
    }

    public const float PatrolSweep = 74.4845f;   // degrees a second (1.3 radians: what the patrol saw always swept at)

    static void BladeHit(int s, int obj, Vector2 from, Vector2 a, Vector2 b, float dmg, Live L)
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
            if (!Live_(t) || !Gate(s, obj, t, L.gap)) continue;
            Hit(s, t, dmg, from, L.s.fx);
        }
    }

    static void StepBalls(int s, Live L, float dt)
    {
        Rect v = ViewRect();
        float speed = L.s.speed > 0f ? L.s.speed : 5f;
        var type = slots[s].type;
        bool hyper = type == DroneType.Hyperball;
        if (ballType[s] != type) { ballType[s] = type; ballSpeed[s] = 0f; }   // (a new kind of ball drone on this slot starts at x1; the same one back from a knock-out or in a new world does not)
        // THE BALLS: the drone's own, then TWIN's extras at their share. It flies as many as it may (ballAllow: 7 a drone, 8 for HYPERBALL,
        // 24 in the squad); the damage of the ones that do not fly is shared out over the ones that do.
        int want = L.count + L.extra, fly = Mathf.Clamp(ballAllow[s], 1, Mathf.Min(want, BallsPerSlot));
        float lost = ShareOfLost(L.dmg, L.count, L.extra, L.share, fly);
        for (int k = 0; k < BallsPerSlot; k++)
        {
            if (k >= fly) { balls[s * BallsPerSlot + k].on = false; continue; }
            bool extra = k >= L.count;
            if (!balls[s * BallsPerSlot + k].on)
            {
                float a = (50f + 40f * k) * Mathf.Deg2Rad;
                balls[s * BallsPerSlot + k] = new Ball { on = true, at = new Vector2(v.center.x, v.yMin + v.height * .35f), vel = new Vector2(Mathf.Cos(a) * (k % 2 == 0 ? 1f : -1f), Mathf.Sin(a)), speedMul = Mathf.Max(1f, ballSpeed[s]) };
            }
            ref Ball b = ref balls[s * BallsPerSlot + k];
            b.size = L.size * (extra ? .7f + .3f * L.share : 1f);
            b.at += b.vel.normalized * (speed * b.speedMul * L.faster * dt);   // (the rate lane: a ball has no beat, it flies faster)
            bool bounced = false;
            if (b.at.x < v.xMin) { b.at.x = v.xMin; b.vel.x = Mathf.Abs(b.vel.x); bounced = true; }
            if (b.at.x > v.xMax) { b.at.x = v.xMax; b.vel.x = -Mathf.Abs(b.vel.x); bounced = true; }
            if (b.at.y < v.yMin) { b.at.y = v.yMin; b.vel.y = Mathf.Abs(b.vel.y); bounced = true; }
            if (b.at.y > v.yMax) { b.at.y = v.yMax; b.vel.y = -Mathf.Abs(b.vel.y); bounced = true; }
            float dmg = (extra ? L.dmg * L.share : L.dmg) + lost;
            if (bounced)
            {
                b.bounces++;
                if (L.s.pattern == 1 || DroneTypes.IsEvolution(type))   // it speeds up per bounce
                {
                    b.speedMul = Mathf.Min(hyper ? HyperballSpeedCap : BallSpeedCap, b.speedMul * 1.08f);
                    if (b.speedMul > ballSpeed[s]) ballSpeed[s] = b.speedMul;
                }
                if ((L.s.fx & AtFx.Shock) != 0) AddRing(b.at, .6f, .25f, FxColour(L.s.fx), true, dmg * (hyper ? HyperballShock : BallShock), AtFx.None, s);
            }
            var live = ClearTarget.Hazards;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (i >= live.Count) continue;
                var t = live[i];
                if (t == null || !t.isActiveAndEnabled) continue;
                float reach = L.radius + t.Radius;
                if (((Vector2)t.transform.position - b.at).sqrMagnitude > reach * reach) continue;
                if (!Live_(t) || !Gate(s, k, t, L.gap)) continue;
                Hit(s, t, dmg, b.at, L.s.fx);
            }
        }
    }

    // ---- shots (Volley, Summon, Turret) ----
    static void Fire(int s, Vector2 from, Vector2 dir, Live L, float dmg, bool homing, bool lob, Vector2 to)
    {
        var m = ModuleFit.For(s);
        for (int i = 0; i < MaxShots; i++)
        {
            if (shots[i].on) continue;
            shots[i] = new Shot { on = true, at = from, dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up, to = to, homing = homing, lob = lob,
                                  life = (lob ? 1.4f : 2.2f) + .12f * ModuleFit.Bounces(m.ricochet),
                                  dmg = dmg, blast = L.s.kind == AtKind.Volley && L.s.pattern == 3 ? L.radius : (L.radius > 1.2f ? L.radius * .6f : 0f),
                                  speed = Mathf.Max(3f, L.s.speed), fx = L.s.fx, slot = s, size = L.size,
                                  pierce = lob ? 0 : ModuleFit.PierceThrough(m.pierce), bounces = lob || homing ? 0 : ModuleFit.Bounces(m.ricochet) };
            Fired++;
            if (L.size > FiredSize) FiredSize = L.size;
            return;
        }
        Owe(s, dmg);   // (no shot free: its damage rides on the drone's next hit)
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
        if (L.s.aim == AtAim.Rear)
        {
            dir = Vector2.down;
            if (BossAhead(s)) { aim = bossNow.transform.position; dir = aim - body; }   // (a boss in the fight: every second volley goes at it)
        }
        Vector2 atBoss = bossNow != null ? (Vector2)bossNow.transform.position - body : Vector2.zero;
        // (TWIN: the extra shots join the volley's own shape at their share: the row, the fan and the ring are simply wider)
        int own = L.s.pattern == 4 ? L.count * 3 : L.count, n = own + L.extra;
        for (int k = 0; k < n; k++)
        {
            float dmg = k < own ? L.dmg : L.dmg * L.share;
            switch (L.s.pattern)
            {
                case 1: Fire(s, body, Rot(dir, (k - (n - 1) * .5f) * 12f), L, dmg, false, false, aim); break;
                case 2: Fire(s, body, Rot(dir, (k - (n - 1) * .5f) * 18f), L, dmg, true, false, aim); break;
                case 3: Fire(s, body, dir, L, dmg, false, true, aim + new Vector2((k - (n - 1) * .5f) * .5f, 0f)); break;
                case 4: Fire(s, body, Rot(Vector2.up, 360f * k / n), L, dmg, false, false, aim); break;
                case 5: Fire(s, body, k == 0 && bossNow != null ? atBoss : Rot(dir, slots[s].beat * 23f + k * 40f), L, dmg, false, false, aim); break;   // (a boss in the fight: the spiral's first shot flies at it)
                default: Fire(s, body + new Vector2((k - (n - 1) * .5f) * .22f, 0f), dir, L, dmg, false, false, aim); break;
            }
        }
    }

    static Vector2 Rot(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), si = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * si, v.x * si + v.y * c);
    }

    static void StepShots(float dt)
    {
        Rect v = ShipTargets.View(.6f), inner = ViewRect();
        for (int i = 0; i < MaxShots; i++)
        {
            if (!shots[i].on) continue;
            ref Shot sh = ref shots[i];
            sh.life -= dt;
            if (sh.homing)
            {
                var t = DroneForms.NearestEnemy(sh.at, 6f, sh.last);
                if (t != null) sh.dir = Homing.Steer(sh.dir, sh.at, t.transform.position, 520f, dt);
            }
            if (sh.lob)
            {
                Vector2 d = sh.to - sh.at;
                float step = sh.speed * dt;
                if (d.magnitude <= step + .05f) { Land(i, null); continue; }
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
                    if (t == null || t == sh.last) continue;
                    // (distance first: every shot asks every hazard every frame, and the tag / scenery checks are native calls)
                    float reach = .22f * sh.size + t.Radius;
                    if (((Vector2)t.transform.position - sh.at).sqrMagnitude > reach * reach) continue;
                    // (ONE SHOT HITS THE BOSS ONCE: a piercing shot inside the Hollow Warden's two bodies went from one to the other and back)
                    if (sh.boss && ShipTargets.IsBossTarget(t)) continue;
                    if (t.isActiveAndEnabled && FloatieAim.Valid(t)) hit = t;
                }
                if (hit != null)
                {
                    // PIERCE: it hits and flies on through (never the same enemy twice in a row)
                    if (sh.pierce > 0) { sh.pierce--; if (ShipTargets.IsBossTarget(hit)) sh.boss = true; Strike(i, hit); sh.last = hit; }
                    else { Land(i, hit); continue; }
                }
                // RICOCHET: it turns back off the screen's edge instead of leaving
                if (sh.bounces > 0 && !inner.Contains(sh.at))
                {
                    if (sh.at.x < inner.xMin || sh.at.x > inner.xMax) sh.dir.x = -sh.dir.x;
                    if (sh.at.y < inner.yMin || sh.at.y > inner.yMax) sh.dir.y = -sh.dir.y;
                    sh.at = new Vector2(Mathf.Clamp(sh.at.x, inner.xMin, inner.xMax), Mathf.Clamp(sh.at.y, inner.yMin, inner.yMax));
                    sh.bounces--; sh.last = null; Ricochets++;
                    FloatieFx.Spark(FloatieFx.Kind.Bounce, sh.at, sh.dir, FxColour(sh.fx));
                }
            }
            if (sh.life <= 0f || (v.width < 1e4f && !v.Contains(sh.at))) { sh.on = false; sh.last = null; }
        }
    }

    // what a shot does where it is: its blast, or one hit on what it touched
    static void Strike(int i, ClearTarget touched)
    {
        ref Shot sh = ref shots[i];
        if (sh.blast > .3f) Burst(sh.slot, sh.at, sh.blast, sh.dmg, sh.fx, false);
        else
        {
            var t = touched != null ? touched : DroneForms.NearestEnemy(sh.at, .5f);
            if (t != null) Hit(sh.slot, t, sh.dmg, sh.at, sh.fx);
        }
    }

    // (touched: the enemy the shot ran into. It used to be looked up again within .5 of the shot, by its CENTRE: a shot that reached the edge
    //  of anything bigger than an ordinary enemy -- an elite, a boss -- landed on nothing. GATLING WING, FORTRESS and SALVAGE FLEET and
    //  every shot fusion did no damage at all to a boss.)
    static void Land(int i, ClearTarget touched)
    {
        ref Shot sh = ref shots[i];
        sh.on = false; sh.last = null;
        // AN ELITE TAKES A SHOT EXACTLY AS IT DID (user, 2026-12-25: enemy difficulty is fine as it is; no elite may end up easier or
        // tougher than before). Before the fix a shot landed only on an enemy whose CENTRE was within .5 of it on the frame it touched:
        // nearly always on a small elite, seldom or never on a big one. The fix would have made every elite die faster to GATLING WING,
        // FORTRESS and SALVAGE FLEET, so for an elite the old rule stands; a boss and everything else take the shot where it touches.
        bool asBefore = OldShotLandingForTests || AsOnMasterForTests || (touched != null && touched.Elite != null);
        Strike(i, asBefore ? null : touched);
        // a lob that leaves a pool (SOLAR FLARE)
        var row = DroneTypes.Row(slots[sh.slot].type);
        if (sh.lob && row.spec.dur > 0f) AddZone(sh.slot, sh.at, Mathf.Max(.8f, sh.blast), row.spec.dur, sh.dmg * .25f, sh.fx, true);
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
                BeamLine(s, new Vector2(cx + dx, v.yMin), new Vector2(cx + dx, v.yMax), L, L.dmg);
                BeamLine(s, new Vector2(v.xMin, cy + dy), new Vector2(v.xMax, cy + dy), L, L.dmg);
            }
            // (TWIN: more lines at their share, the first two through the very middle, the third farther out)
            for (int e = 0; e < L.extra; e++)
            {
                if (e == 1) BeamLine(s, new Vector2(v.xMin, cy), new Vector2(v.xMax, cy), L, L.dmg * L.share);
                else { float x = cx + (e == 0 ? 0f : 1.6f); BeamLine(s, new Vector2(x, v.yMin), new Vector2(x, v.yMax), L, L.dmg * L.share); }
            }
            return;
        }
        Vector2 end;
        if (L.s.pattern == 1 && target != null) end = body + (aim - body).normalized * Reach;
        else end = new Vector2(body.x, v.yMax);
        BeamLine(s, body, end, L, L.dmg);
        // (TWIN: thinner beams beside the first, left then right, at their share)
        Vector2 along = end - body;
        Vector2 across = along.sqrMagnitude > 1e-6f ? new Vector2(along.y, -along.x).normalized : Vector2.right;
        for (int e = 0; e < L.extra; e++)
        {
            Vector2 off = across * (.3f * (1 + e / 2) * (e % 2 == 0 ? -1f : 1f));
            BeamLine(s, body + off, end + off, L, L.dmg * L.share, .06f);
        }
    }

    static void BeamLine(int s, Vector2 a, Vector2 b, Live L, float dmg, float width = .09f)
    {
        AddLine(a, b, L.s.dur > 0f ? L.s.dur : .18f, width * Mathf.Max(1f, L.size), FxColour(L.s.fx));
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
            Hit(s, t, dmg, a, L.s.fx);
        }
    }

    static void StepTrap(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f;
        int mine = 0;
        for (int i = 0; i < MaxMines; i++) if (mines[i].on && mines[i].slot == s) mine++;
        // (TWIN: that many more mines at once, laid beside the beat's own at their share)
        int room = L.count + L.extra - mine;
        if (room <= 0) return;
        ClearTarget target;
        Vector2 at = Aim(L.s.aim, ship, out target);
        // (a boss in the fight: every second charge is thrown at it from the drone and bursts on it)
        // (TWIN: the extra charges it would have laid beside it ride in the one that is thrown, at their share: nothing a module adds is lost)
        if (L.s.aim == AtAim.Column && BossAhead(s)) { Throw(s, slots[s].type, bodyAt[s], L.dmg * (1f + L.share * Mathf.Max(0, Mathf.Min(L.extra, room - 1))), L.s.fx, 1, L.radius, 0f); return; }
        for (int k = 0; k <= L.extra && k < room; k++)
        {
            float dmg = k == 0 ? L.dmg : L.dmg * L.share;
            Vector2 spot = at + new Vector2(.4f * ((k + 1) / 2) * (k % 2 == 0 ? 1f : -1f), 0f);
            bool laid = false;
            for (int i = 0; i < MaxMines && !laid; i++)
                if (!mines[i].on) { mines[i] = new Mine { on = true, at = spot, life = L.s.dur > 0f ? L.s.dur : 8f, dmg = dmg, blast = L.radius, fx = L.s.fx, slot = s }; Placed++; laid = true; }
            if (!laid) Owe(s, dmg);
        }
    }

    static void StepMines(float dt)
    {
        for (int i = 0; i < MaxMines; i++)
        {
            if (!mines[i].on) continue;
            mines[i].life -= dt;
            if (mines[i].life <= 0f) { mines[i].on = false; continue; }
            if (!Touching(mines[i].at, .25f)) continue;   // (.25 past an enemy's edge: what .55 from its centre was for an ordinary one, and now a big one sets it off too)
            mines[i].on = false;
            Burst(mines[i].slot, mines[i].at, mines[i].blast, mines[i].dmg, mines[i].fx, false);
            AddRing(mines[i].at, mines[i].blast, .3f, FxColour(mines[i].fx), false, 0f, AtFx.None, mines[i].slot);
        }
    }

    // Is any enemy's edge within pad of the point?
    static bool Touching(Vector2 at, float pad)
    {
        var live = ClearTarget.Hazards;
        for (int k = 0; k < live.Count; k++)
        {
            var t = live[k];
            if (t == null) continue;
            float reach = pad + t.Radius;
            if (((Vector2)t.transform.position - at).sqrMagnitude > reach * reach) continue;
            if (t.isActiveAndEnabled && FloatieAim.Valid(t)) return true;
        }
        return false;
    }

    static void StepZone(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f;
        ClearTarget target;
        Vector2 at = Aim(L.s.aim, ship, out target);
        float life = L.s.dur > 0f ? L.s.dur : 4f;
        // (a boss in the fight: every second field is thrown at it from the drone and opens where it lands)
        // (TWIN: the extra fields' damage is in the one that is thrown, as it is when no field is free for them)
        if (L.s.aim == AtAim.Rear && BossAhead(s)) { Throw(s, slots[s].type, bodyAt[s], L.dmg * (1f + L.share * L.extra), L.s.fx, 2, L.radius, life); return; }
        int main = AddZone(s, at, L.radius, life, L.dmg, L.s.fx, true);
        // (TWIN: more fields beside it, right then left, at their share; with no field free their damage is added to the first one)
        for (int e = 0; e < L.extra; e++)
        {
            Vector2 off = new Vector2(L.radius * (1 + e / 2) * (e % 2 == 0 ? 1f : -1f), 0f);
            if (AddZone(s, at + off, L.radius, life, L.dmg * L.share, L.s.fx, false) < 0 && main >= 0) { zones[main].dmg += L.dmg * L.share; Paid++; }
        }
    }

    // a field; with none free the drone's own oldest is replaced when it must stand (force), else -1
    static int AddZone(int slot, Vector2 at, float r, float life, float dmg, AtFx fx, bool force)
    {
        int i = -1;
        for (int k = 0; k < MaxZones && i < 0; k++) { int c = (zoneNext + k) % MaxZones; if (!zones[c].on) i = c; }
        if (i < 0)
        {
            if (!force) return -1;
            float least = float.MaxValue;
            for (int k = 0; k < MaxZones; k++) if (zones[k].slot == slot && zones[k].life < least) { least = zones[k].life; i = k; }
            if (i < 0) i = zoneNext;
        }
        zoneNext = (i + 1) % MaxZones;
        zones[i] = new Zone { on = true, at = at, life = life, tick = 0f, dmg = dmg, r = r, fx = fx, slot = slot };
        return i;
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
                Hit(zones[i].slot, t, zones[i].dmg, zones[i].at, zones[i].fx, 0);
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
        Vector2 first = target.transform.position;
        // (TWIN: a second, third bolt at the next-nearest enemies, at their share; they do not chain on. With nobody else on screen the
        //  extra bolts strike the first enemy again. Picked before the main bolt lands.)
        int more = PickOthers(first, target, L.extra, Reach);
        for (int p = 0; p < more; p++) extraBolt[p] = picked[p];
        for (int p = 0; p < picked.Length; p++) picked[p] = null;
        AddLine(ship, first, .15f, .05f * Mathf.Max(1f, L.size), FxColour(L.s.fx));
        Hit(s, target, L.dmg, ship, L.s.fx & ~AtFx.Shock, 0);
        ChainFrom(s, target, L.dmg, L.count, L.s.fx & ~AtFx.Shock, 2.2f * L.size);
        for (int p = 0; p < L.extra && p < extraBolt.Length; p++)
        {
            var e = p < more ? extraBolt[p] : target;
            extraBolt[p] = null;
            if (e == null || !Live_(e)) { Owe(s, L.dmg * L.share); continue; }
            AddLine(ship + new Vector2(.12f * (p + 1), 0f), e.transform.position, .15f, .035f, FxColour(L.s.fx));
            Hit(s, e, L.dmg * L.share, ship, L.s.fx & ~AtFx.Shock, 0, false);
        }
    }
    static readonly ClearTarget[] extraBolt = new ClearTarget[4];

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
        beat.dmg = SupportBeatDamage * AmpMul * (L.s.dmg > 0f ? L.dmg / (L.s.dmg * AmpMul) : 1f);   // (the rate lane's paid share rides along)
        if (L.s.aim == AtAim.Pause)
        {
            Vector2 at = pauseSet ? pauseAnchor : ship + Vector2.up * 1.2f;
            // (one hit each, now: a HITTING ring strikes every frame an enemy stays in its band and clears enemy shots as it grows,
            //  neither of which a support's beat should do; the ring here is only the picture)
            // (TWIN: the beat strikes again, a little wider, at its share)
            for (int e = 0; e <= L.extra; e++)
            {
                float reach = SupportBeatReach * L.size * (1f + .12f * e);
                Burst(s, at, reach, e == 0 ? beat.dmg : beat.dmg * L.share, L.s.fx, false);
                AddRing(at, reach, .45f, FxColour(L.s.fx), false, 0f, AtFx.None, s);
            }
            Pulses++;
            return;
        }
        beat.radius = .25f * L.size;
        float top = ViewRect().yMax;
        BeamLine(s, ship, new Vector2(ship.x, top), beat, beat.dmg);
        for (int e = 0; e < L.extra; e++)
        {
            float x = ship.x + .3f * (1 + e / 2) * (e % 2 == 0 ? -1f : 1f);
            BeamLine(s, new Vector2(x, ship.y), new Vector2(x, top), beat, beat.dmg * L.share, .06f);
        }
    }

    static void StepSummon(int s, Live L, Vector2 ship, float dt)
    {
        slots[s].acc += dt;
        slots[s].angle = Mathf.Repeat(slots[s].angle + 70f * dt, 360f);
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f;
        int n = L.count + L.extra;   // (TWIN: more pods round the ship, firing at their share)
        for (int k = 0; k < n; k++)
        {
            float a = (slots[s].angle + 360f * k / n) * Mathf.Deg2Rad;
            Vector2 pod = ship + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.1f;
            Fire(s, pod, Vector2.up, L, k < L.count ? L.dmg : L.dmg * L.share, true, false, pod + Vector2.up);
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
        int own = Mathf.Max(1, L.count), n = own + L.extra;   // (TWIN: a wider fan)
        for (int k = 0; k < n; k++) Fire(s, at, Rot(dir, (k - (n - 1) * .5f) * 8f), L, k < own ? L.dmg : L.dmg * L.share, false, false, t.transform.position);
    }

    static void StepPulse(int s, Live L, Vector2 ship, float dt)
    {
        // (TWIN: one more ring after the beat's own, and another, at their share)
        if (slots[s].pend > 0)
        {
            slots[s].pendIn -= dt;
            if (slots[s].pendIn <= 0f)
            {
                slots[s].pend--; slots[s].pendIn = ExtraGap(L) * 1.5f;
                AddRing(ship, L.radius, .55f, FxColour(L.s.fx), true, L.dmg * L.share, L.s.fx, s);
            }
        }
        slots[s].acc += dt;
        if (slots[s].acc < L.every) return;
        slots[s].acc = 0f;
        Pulses++; RosterSprites.NoteFire(s);
        AddRing(ship, L.radius, .55f, FxColour(L.s.fx), true, L.dmg, L.s.fx, s);
        slots[s].pend = L.extra; slots[s].pendIn = ExtraGap(L) * 1.5f;
    }

    // ---- rings: an expanding ring that hits what it crosses once ----
    static void AddRing(Vector2 at, float max, float life, Color c, bool hits, float dmg, AtFx fx, int slot)
    {
        int i = ringNext; ringNext = (ringNext + 1) % MaxRings;
        rings[i] = new Ring { on = true, at = at, r = .2f, max = max, life = life, total = life, c = c, hits = hits, dmg = dmg, fx = fx, slot = slot };
    }

    // A HITTING RING STRIKES EACH ENEMY ONCE, WHATEVER THE FRAME RATE. It used to strike on every frame the enemy stood in the ring's band:
    // about 7 times a pass at 60 fps for a PULSAR ring, half that at 30 fps, some 15 for a HYPERBALL bounce ring. The one hit now carries
    // what those frames added up to at 60 fps (RingPassHits: the band's width over the ring's step), so nothing got weaker or stronger on a
    // 60 fps phone, and a slow frame no longer costs damage.
    public static float RingPassHits(float max, float life, float distance, float enemyRadius)
    {
        float step = (max - .2f) / Mathf.Max(.01f, life) / 60f;
        if (step <= 1e-5f) return 1f;
        float band = Mathf.Min(max, distance + enemyRadius) - Mathf.Max(.2f, distance - enemyRadius);
        return Mathf.Max(1f, 1f + band / step);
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
                    if (!Live_(t) || !Gate(rings[i].slot, 32 + i, t, rings[i].total + .25f)) continue;
                    Hit(rings[i].slot, t, rings[i].dmg * RingPassHits(rings[i].max, rings[i].total, d, t.Radius), rings[i].at, rings[i].fx, 0);
                }
                HostileShots.ClearWithin(rings[i].at, rings[i].r * .5f);
            }
            if (rings[i].life <= 0f) rings[i].on = false;
        }
    }

    // (public: the older forms draw TWIN's extra beams and RICOCHET's skips with it)
    public static void AddLine(Vector2 a, Vector2 b, float life, float width, Color c)
    {
        int i = lineNext; lineNext = (lineNext + 1) % MaxLines;
        lines[i] = new Line { on = true, a = a, b = b, life = life, width = width, c = c };
    }

    // a turning arm or a saw line: drawn while it is there (no life: the list is rebuilt every running frame and stays as it is through a pause)
    static void AddArm(Vector2 a, Vector2 b, float width, Color c)
    {
        if (armCount >= MaxArms) return;
        arms[armCount++] = new Arm { a = a, b = b, width = width, c = c };
    }

    static void StepLines(float dt)
    {
        for (int i = 0; i < MaxLines; i++) if (lines[i].on) { lines[i].life -= dt; if (lines[i].life <= 0f) lines[i].on = false; }
    }

    // ================= drawing (pooled sprites; the world's clock, so a pause freezes them as they are) =================

    public static void HideAll()
    {
        if (linePool != null) linePool.HideAll();
        if (armPool != null) armPool.HideAll();
        if (orbPool != null) orbPool.HideAll();
        if (ringPool != null) ringPool.HideAll();
        if (dartPool != null) { dartPool.HideAll(); dartTailPool.HideAll(); }
    }

    static void DrawLine(SpriteRenderer sr, Vector2 a, Vector2 b, float width, Color c)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        var size = sr.sprite.bounds.size;
        sr.transform.position = new Vector3(a.x, a.y, 0f);
        sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
        sr.transform.localScale = new Vector3(width / Mathf.Max(.001f, size.x), len / Mathf.Max(.001f, size.y), 1f);
        sr.color = c;
    }

    static void Draw()
    {
        if (linePool == null)
        {
            linePool = new Wave2Pool("rosterLine", MaxLines, 77); armPool = new Wave2Pool("rosterArm", MaxArms, 77);
            orbPool = new Wave2Pool("rosterOrb", MaxOrbs, 77); ringPool = new Wave2Pool("rosterRing", MaxRings + MaxZones + 2, 71);
        }
        if (dartPool == null) { dartPool = new Wave2Pool("rosterDart", MaxDarts, 78); dartTailPool = new Wave2Pool("rosterDartTail", MaxDarts, 77); }
        for (int i = 0; i < MaxDarts; i++)
        {
            if (!darts[i].on || bossBody == null) { dartPool.Hide(i); dartTailPool.Hide(i); continue; }
            // the head: the drone's own small shot, nose to the boss; the tail: a short thin streak behind it, back toward the drone
            Vector2 nose = darts[i].at, dir = ((Vector2)bossBody.transform.position - nose).normalized;
            var head = dartPool.Get(i, ReachArt(darts[i].type));
            head.transform.position = new Vector3(nose.x, nose.y, 0f);
            head.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            head.transform.localScale = Vector3.one * (DartSize / Mathf.Max(.001f, Mathf.Max(head.sprite.bounds.size.x, head.sprite.bounds.size.y)));
            head.color = ReachHead(darts[i].type, bossWorld);
            float tail = Mathf.Min(DartTail, (nose - darts[i].from).magnitude);
            Color tc = darts[i].c; tc.a = .7f;
            DrawLine(dartTailPool.Get(i, DroneWave2Art.Beam), nose - dir * tail, nose, .04f, tc);
        }
        for (int i = 0; i < MaxLines; i++)
        {
            if (!lines[i].on) { linePool.Hide(i); continue; }
            DrawLine(linePool.Get(i, DroneWave2Art.Beam), lines[i].a, lines[i].b, lines[i].width, lines[i].c);
        }
        for (int i = 0; i < MaxArms; i++)
        {
            if (i >= armCount) { armPool.Hide(i); continue; }
            DrawLine(armPool.Get(i, DroneWave2Art.Beam), arms[i].a, arms[i].b, arms[i].width, arms[i].c);
        }
        int o = 0;
        for (int s = 0; s < Cap; s++)
            for (int k = 0; k < BallsPerSlot; k++)
                if (balls[s * BallsPerSlot + k].on && o < MaxOrbs) DrawOrb(o++, balls[s * BallsPerSlot + k].at, .3f * Mathf.Max(.5f, balls[s * BallsPerSlot + k].size), FxColour(DroneTypes.Row(slots[s].type).spec.fx));
        for (int i = 0; i < MaxShots && o < MaxOrbs; i++)
        {
            if (!shots[i].on) continue;
            // (in a boss fight no shot of the squad wears the boss's colour: one that would is drawn in its drone's own)
            Color sc = FxColour(shots[i].fx);
            if (bossNow != null && (Pinkish(sc) || NearCue(sc, bossWorld))) sc = ReachColour(slots[shots[i].slot].type, bossWorld);
            DrawOrb(o++, shots[i].at, .16f * Mathf.Max(1f, shots[i].size), sc);
        }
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
    public static int LiveMinesOf(int slot) { int n = 0; for (int i = 0; i < MaxMines; i++) if (mines[i].on && mines[i].slot == slot) n++; return n; }
    public static int LiveZones { get { int n = 0; for (int i = 0; i < MaxZones; i++) if (zones[i].on) n++; return n; } }
    public static int LiveRings { get { int n = 0; for (int i = 0; i < MaxRings; i++) if (rings[i].on) n++; return n; } }
    public static int LiveBalls(int slot) { int n = 0; for (int k = 0; k < BallsPerSlot; k++) if (balls[slot * BallsPerSlot + k].on) n++; return n; }
    public static int LiveBallsAll { get { int n = 0; for (int i = 0; i < balls.Length; i++) if (balls[i].on) n++; return n; } }
    public static int LiveArms { get { return armCount; } }
    // (tests) the most a live shot carries: PIERCE's enemies to pass, RICOCHET's bounces, BIG SHOT's size
    public static int ShotPierce { get { int n = 0; for (int i = 0; i < MaxShots; i++) if (shots[i].on && shots[i].pierce > n) n = shots[i].pierce; return n; } }
    public static int ShotBounces { get { int n = 0; for (int i = 0; i < MaxShots; i++) if (shots[i].on && shots[i].bounces > n) n = shots[i].bounces; return n; } }
    public static float ShotSize { get { float n = 0f; for (int i = 0; i < MaxShots; i++) if (shots[i].on && shots[i].size > n) n = shots[i].size; return n; } }
    public static float BallSpeed(int slot) { return slot >= 0 && slot < Cap ? ballSpeed[slot] : 0f; }
    public const int ShotPool = MaxShots, MinePool = MaxMines, ZonePool = MaxZones, LinePool = MaxLines, OrbPool = MaxOrbs, RingPool = MaxRings;
    // (tests) set the world's clock on, so a gate or an on-hit gap can be stepped without a squad
    public static float Clock { get { return clock; } }
}
