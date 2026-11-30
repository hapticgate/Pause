using UnityEngine;

// Frost elites (see FrostElites.cs for the shared rules and FrostFlight): Glacier Tender (carrier, hatch): its brain, the drone deploy and the tender rig built on it (the drone itself, a MonoBehaviour, EliteDrone, stays in FrostElites.cs).

// Glacier Tender: a slow support tug. Hangs topMargin under the top of the view (never above the player's reach) over the spot the
// script gives it (token "C" the middle, "L" / "R" a hand off it), a slow bob, no sliding about -- it does not follow the pilot. When
// the pilot comes within keepDistance it scurries off sideways, fast, until the pilot is 1.4x that away again. Attacks (releases
// drones, or vents fog) while it has room for more drones, or when the beat is a vent.
public class CarrierBrain : EliteBrain
{
    public const float FleeScale = 1.7f, Release = 1.4f, SlideRate = .35f;
    bool fleeing, init;
    float trackX, fleeSide = 1f, hang;
    public bool Fleeing => fleeing;
    public float Hang => hang;
    public int Flights { get; private set; }
    public float Amplitude => Mathf.Max(0f, Mathf.Min(def.laneOffset, FrostFlight.Edge(def, .4f)));
    public float Height => ship.ZoneY(ship.ReachY(EliteSystem.ViewTop - def.topMargin));

    public CarrierBrain() { Id = "carrier"; }

    // "C" / "L" / "R": where it hangs this beat.
    public override void OnScriptMove(string token)
    {
        if (token == "C") hang = 0f;
        else if (token == "L") hang = -1f;
        else if (token == "R") hang = 1f;
    }

    public override Vector2 Goal(Vector2 seen, float dt)
    {
        Clock += dt;
        float edge = FrostFlight.Edge(def, .4f);
        if (!init) { trackX = Pos.x; init = true; }
        float dist = (Pos - seen).magnitude;
        bool was = fleeing;
        fleeing = dist < def.keepDistance * (was ? Release : 1f);
        if (fleeing && !was)
        {
            Flights++;
            // away from the pilot, mostly sideways (the top of the view is close); a rail that way: the other
            fleeSide = Pos.x >= seen.x ? 1f : -1f;
            if (edge - fleeSide * Pos.x < .8f) fleeSide = -fleeSide;
        }
        if (fleeing)
        {
            trackX = Mathf.Clamp(Pos.x + fleeSide * 1.6f, -edge, edge);
            return new Vector2(trackX, Mathf.Max(Pos.y, seen.y + def.keepDistance) + .4f);
        }
        trackX = Mathf.MoveTowards(trackX, hang * Amplitude, def.speed * .35f * dt);
        return new Vector2(trackX + Mathf.Sin(Clock * SlideRate) * .12f, Height + Mathf.Sin(Clock * .9f) * .1f);
    }

    public override float SpeedScale => fleeing ? FleeScale : .7f;
    public override float MinAttackAbove => 1.8f;

    public override bool WantsAttack(Vector2 seen)
    {
        var dd = ship.Attack as DroneDeployAttack;
        // (a vent beat goes off whatever its drones are doing; a launch beat waits for room)
        bool vent = FrostFlight.Is(ship.Script.Step.attack, "vent");
        return !fleeing && Pos.y > seen.y + MinAttackAbove && (vent || dd == null || dd.Live < dd.Cap);
    }

    public override Vector2 JoinFrom => Vector2.up;
}

// Glacier Tender: drone deploy. The tell charges the drone pods; the action
// releases 2-3 ice drones (Frost's Flake fighter, hazardSize scale, its own
// movers off: EliteDrone) out of the pods, never more than Cap (hazardCount)
// alive, each on a glowing cyan tether. They fan out lobAhead below it
// (FanDeg apart) and sway there at hazardSpeed -- never lower than
// DroneFloor above the pilot -- a wall of targets and hazards. While two or
// more live, the Tender is shield-linked (a blinking cyan ring): no hit but
// a pause jump, a shielded ram or a rail costs it a heart. Kill the drones
// first. Killing the Tender scuttles every drone it still has.
public class DroneDeployAttack : EliteAttack
{
    public const string DroneKey = "frost_fighter_1";
    public const float FanDeg = 38f, DroneFloor = 1.1f, BlockFlash = .15f;
    public const int Link = 2;
    readonly GameObject[] drones = new GameObject[4];
    readonly int[] pod = new int[4];
    SpriteRenderer[] tethers;
    SpriteRenderer shield;
    float clock, flash;

    public DroneDeployAttack() { Id = "drone_deploy"; }
    public override bool Shoots => false;
    public int Cap => Mathf.Clamp(def.hazardCount, Link, drones.Length);
    public int Released { get; private set; }
    public int Blocked { get; private set; }
    public bool ShieldShown => shield != null && shield.enabled;
    public bool TetherShown(int i) => tethers != null && i < tethers.Length && tethers[i].enabled;

    public int Live
    {
        get
        {
            int n = 0;
            for (int i = 0; i < drones.Length; i++) if (Alive(drones[i])) n++;
            return n;
        }
    }

    public bool Linked => Live >= Link;
    public GameObject Drone(int i) => i >= 0 && i < drones.Length && Alive(drones[i]) ? drones[i] : null;

    static bool Alive(GameObject go) => go != null && go.activeInHierarchy;

    public override bool FriendlyInLine(Vector2 seen) =>
        EliteOnLine(ship.Position, Vector2.down, def.lobAhead + .5f, def.lobAhead * .7f);

    public override void BeginAction()
    {
        base.BeginAction();
        int want = Mathf.Clamp(def.shotCount, 2, 4);   // (the script's variants say how many: pair 2, trio 3, all 4)
        int pods = Mathf.Max(1, def.muzzles.Length);
        for (int i = 0; i < Cap && want > 0; i++)
        {
            if (Alive(drones[i])) continue;
            int m = Released % pods;
            var go = SpawnDrone(ship.MuzzleWorld(m), i);
            if (go == null) break;
            drones[i] = go;
            pod[i] = m;
            ship.OnFired(m, 270f);
            Fired++;
            Released++;
            want--;
        }
    }

    public override bool StepAction(float dt)
    {
        t += dt;
        return t >= def.actionSeconds;
    }

    GameObject SpawnDrone(Vector2 at, int slot)
    {
        var d = EnemyRoster.Find(DroneKey);
        if (d == null) return null;
        var go = EnemyFactory.Create(d, new Vector3(at.x, at.y, 0f), Quaternion.identity, 1f, true, false);   // (an elite is built and destroyed, never pooled)
        if (go == null) return null;
        go.transform.SetParent(EliteSystem.Root, true);   // (gone with the elites on a clear)
        go.transform.localScale *= Mathf.Max(.2f, def.hazardSize);
        // the Tender flies it on its tether: its own movers off
        var mover = go.GetComponent<moveItemEnmInStrightLine>();
        if (mover != null) mover.enabled = false;
        var brain = go.GetComponent<EnemyBrain>();
        if (brain != null) brain.enabled = false;
        var drone = go.AddComponent<EliteDrone>();
        drone.mother = ship;
        drone.slot = slot;
        SpawnFootprint.Bind(go, drone);
        var ct = ClearTarget.Ensure(go);
        if (ct != null) ct.Mother = ship;
        return go;
    }

    // Where drone slot i hangs: fanned out below the Tender, swaying.
    public Vector2 SlotSpot(int i)
    {
        float deg = -90f + (i - (Cap - 1) * .5f) * FanDeg;
        Vector2 p = ship.Position + Unit(deg) * def.lobAhead + new Vector2(Mathf.Sin(clock * 1.9f + i * 2.1f) * .18f, Mathf.Sin(clock * 1.3f + i) * .08f);
        float edge = EliteSystem.RailEdge - .35f;
        p.x = Mathf.Clamp(p.x, -edge, edge);
        p.y = Mathf.Max(p.y, ship.Seen.y + DroneFloor);
        return p;
    }

    public override void Passive(float dt)
    {
        clock += dt;
        if (flash > 0f) flash -= dt;
        if (tethers == null) Build();
        for (int i = 0; i < drones.Length; i++)
        {
            var go = drones[i];
            if (!Alive(go))
            {
                drones[i] = null;
                if (i < tethers.Length) tethers[i].enabled = false;
                continue;
            }
            Vector2 p = go.transform.position;
            p = Vector2.MoveTowards(p, SlotSpot(i), Mathf.Max(.5f, def.hazardSpeed) * dt);
            go.transform.position = new Vector3(p.x, p.y, 0f);
            // the tether: pod to drone, glowing in hard steps
            var line = tethers[i];
            Vector2 from = ship.MuzzleWorld(pod[i]);
            Vector2 to = p - from;
            line.enabled = true;
            bool lit = Mathf.FloorToInt((clock + i * .1f) / (5f * EliteArt.Tick)) % 2 == 0;
            BeamKeyline.SquareSight(line, from, Deg(to), to.magnitude, TelegraphStyle.LineWidth, def.ShotColor, lit ? TelegraphStyle.LineAlpha : TelegraphStyle.LineAlphaLow);
        }
        bool linked = Linked;
        shield.enabled = linked;
        if (linked)
        {
            Color c = flash > 0f ? def.ShotCore : def.ShotColor;
            c.a = flash > 0f ? 1f : Mathf.FloorToInt(clock / (6f * EliteArt.Tick)) % 2 == 0 ? .75f : .45f;
            shield.color = c;
        }
    }

    void Build()
    {
        tethers = new SpriteRenderer[drones.Length];
        for (int i = 0; i < tethers.Length; i++)
        {
            var go = new GameObject("Tether" + i);
            go.transform.SetParent(ship.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = EliteFxArt.Sight;
            sr.sortingOrder = EliteShip.PlayOrder - 1;
            sr.enabled = false;
            tethers[i] = sr;
        }
        var sg = new GameObject("ShieldLink");
        sg.transform.SetParent(ship.transform, false);
        shield = sg.AddComponent<SpriteRenderer>();
        shield.sprite = EliteFxArt.Ring;
        shield.sortingOrder = EliteShip.PlayOrder + 2;
        sg.transform.localScale = Vector3.one * def.hullRadius * 2.9f / Mathf.Max(.01f, EliteFxArt.Ring.bounds.size.x);
        shield.enabled = false;
    }

    // The shield link: two drones up, only a pause jump, a shielded ram or a rail gets through.
    public override bool Absorbs(EliteDamage cause, Vector3 at)
    {
        if (!Linked || cause == EliteDamage.Teleport || cause == EliteDamage.ShieldRam || cause == EliteDamage.Domino || cause == EliteDamage.Rail) return false;
        Blocked++;
        flash = BlockFlash;
        EliteSystem.Fx.Sparks(at, def.ShotCore, 6);
        return true;
    }

    // Its drones go down with it (a blast each, nothing paid).
    public override void OnDeath()
    {
        for (int i = 0; i < drones.Length; i++)
        {
            var go = drones[i];
            drones[i] = null;
            if (Alive(go)) EliteDrone.Scuttle(go);
        }
        if (tethers != null) foreach (var l in tethers) if (l != null) l.enabled = false;
        if (shield != null) shield.enabled = false;
    }
}

// Glacier Tender: the carrier. Attacks alternate while its shield is down (fewer than two drones): it launches drones (drone_deploy:
// 2-3 tethered ice drones, shield-linked while two live) and VENTS A FOG -- a cold cone straight down from its belly pods (the
// themed frost jet, AttackJet: the cone's outline is drawn from the first frame of the tell, FogLength long, FogTip half-wide at the
// far end, planted for the whole tell), then it burns for FogLive and hurts anything it touches. A shielded Tender with room for more
// drones just launches. And its drones are armed: every MineEvery seconds (less for every heart lost) one of them drops a FROST MINE
// on the pilot's lane -- the spot is ringed from the moment the drone is picked (MineTell), then the mine slides out of the drone to
// it, rides the board on a fuse ring and pops into MineArms short shards. One player shot defuses it. All of it goes with the Tender.
public class TenderRigAttack : DroneDeployAttack
{
    public const float MineEvery = 4.2f, MineEveryLost = .45f, MineEveryMin = 2.4f, MineTell = .9f, MineGlide = .6f, MineFuse = 1.6f;
    public const float MineAhead = 1.5f, MineRing = .38f, MineScale = .5f, MineArmSpeed = 2.4f, MineArmSeconds = .8f, MineBelowDrone = .6f;
    public const float FogLength = 3.6f, FogBase = .3f, FogTip = 1.15f, FogLive = .55f;
    public const int MineArms = 5, MineCap = 3;
    readonly EliteShot[] mines = new EliteShot[MineCap];
    EliteMarks marks;
    AttackJet fog;
    bool venting, minePending;
    int casts, mineDrone;
    float mineClock, mineT;
    Vector2 mineSpot;

    public TenderRigAttack() { Id = "tender_rig"; }
    protected override void OnBind() { marks = new EliteMarks(ship, 1); }

    public override bool HoldsDuringTell => venting;
    public bool Venting => venting;
    public int Casts => casts;
    public AttackJet Fog => fog;
    public int Vents { get; private set; }
    public int MinesDropped { get; private set; }
    public bool MinePending => minePending;
    public Vector2 MineSpot => mineSpot;
    public EliteMarks Marks => marks;
    public EliteShot Mine(int i) => i >= 0 && i < mines.Length ? mines[i] : null;
    public float MineGap => Mathf.Max(MineEveryMin, MineEvery - MineEveryLost * Mathf.Max(0, def.hearts - ship.ScriptHearts));

    // The cone's nozzle: between the two lower pods.
    public Vector2 FogOrigin => def.muzzles.Length >= 4 ? (ship.MuzzleWorld(2) + ship.MuzzleWorld(3)) * .5f : ship.MuzzleWorld(0);

    public static JetSpec FogSpec(int world) => new JetSpec
    {
        style = JetStyle.Frost, length = FogLength, maxLength = 0f, baseHalf = FogBase, tipHalf = FogTip, liveSeconds = FogLive, sweepDeg = 0f, centered = false, ride = 0f, world = world,
    };

    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        // shield down: every other attack is the fog; shielded, it only launches
        // (scripted: a "vent" beat vents when the shield is down; unscripted: every other attack while it is)
        if (FrostFlight.Declares(ship, "vent")) venting = !Linked && FrostFlight.Is(ship.Script.VariantName, "vent");
        else venting = !Linked && casts++ % 2 == 1;
        if (!venting) return;
        Vector2 o = FogOrigin;
        fog = AttackJet.Arm(FogSpec(Mathf.Max(1, def.WorldIndex)), o, o + Vector2.down * FogLength, TellSeconds, ship.gameObject);
        if (fog != null) fog.Follow(ship.transform, o - ship.Position);
    }

    public override void Cancel()
    {
        if (fog != null) { fog.Cancel(); fog = null; }
        venting = false;
    }

    public override void BeginAction()
    {
        if (!venting) { base.BeginAction(); return; }
        t = 0f;
        Vents++;
        Fired++;
        ship.OnFired(Mathf.Min(2, def.muzzles.Length - 1), 270f);
        if (fog != null) fog.Ignite();
    }

    public override bool StepAction(float dt)
    {
        if (!venting) return base.StepAction(dt);
        t += dt;
        return t >= Mathf.Max(def.actionSeconds, FogLive + .1f);
    }

    public override void End()
    {
        fog = null;
        venting = false;
    }

    // ---- the mines ----

    public override void Passive(float dt)
    {
        base.Passive(dt);
        marks.Step(dt);
        if (ship.State == EliteState.Dead) return;
        if (Live == 0)
        {
            // no drone, no mine
            if (minePending) { minePending = false; marks.HideAll(); }
            mineClock = 0f;
            return;
        }
        if (!minePending)
        {
            mineClock += dt;
            if (mineClock >= MineGap) PlanMine();
            return;
        }
        mineT += dt;
        mineSpot.y -= EliteSystem.Scroll * dt;   // (the spot is on the board)
        marks.Set(0, mineSpot, MineRing, def.ShotColor, mineT > MineTell * .55f);
        if (mineT >= MineTell) DropMine();
    }

    bool MineSlotFree()
    {
        for (int i = 0; i < mines.Length; i++) if (mines[i] == null || !mines[i].Active || mines[i].Owner != ship) return true;
        return false;
    }

    void PlanMine()
    {
        if (!MineSlotFree()) return;
        for (int k = 0; k < 4; k++)
        {
            int i = (mineDrone + k) % 4;
            var d = Drone(i);
            if (d == null) continue;
            float edge = EliteSystem.RailEdge - .5f;
            Vector2 seen = ship.Seen;
            // the pilot's lane, a little ahead of it -- and under the drone that drops it
            mineSpot = new Vector2(Mathf.Clamp(seen.x, -edge, edge), Mathf.Max(EliteSystem.ViewBottom + .8f, Mathf.Min(seen.y + MineAhead, d.transform.position.y - MineBelowDrone)));
            mineDrone = i;
            minePending = true;
            mineT = 0f;
            mineClock = 0f;
            return;
        }
    }

    void DropMine()
    {
        minePending = false;
        marks.HideAll();
        // from the planned drone, or any other that is left
        GameObject d = Drone(mineDrone);
        for (int k = 1; d == null && k < 4; k++) d = Drone((mineDrone + k) % 4);
        if (d == null) return;
        Vector2 at = d.transform.position;
        var orb = FireFrom(at, Deg(mineSpot - at), 0f, EliteShots.Kind.Orb);
        if (orb == null) return;
        orb.Shrink(MineScale);
        orb.Mine(mineSpot, MineGlide, MineGlide + MineFuse, MineArms, MineArmSpeed, MineArmSeconds, 0f, Vector2.zero, 1);
        for (int i = 0; i < mines.Length; i++)
            if (mines[i] == null || !mines[i].Active || mines[i].Owner != ship) { mines[i] = orb; break; }
        MinesDropped++;
        mineDrone = (mineDrone + 1) % 4;
    }

    public override void OnDeath()
    {
        base.OnDeath();
        if (fog != null) { fog.Cancel(); fog = null; }
        venting = minePending = false;
        marks.HideAll();
        for (int i = 0; i < mines.Length; i++)
        {
            var m = mines[i];
            mines[i] = null;
            if (m != null && m.Active && m.Owner == ship && m.IsMine) { EliteSystem.Fx.Sparks(m.transform.position, def.ShotColor, 6); m.Recycle(); }
        }
    }
}
