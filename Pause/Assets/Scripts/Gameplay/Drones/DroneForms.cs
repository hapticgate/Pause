using UnityEngine;

// WAVE 2 IN THE WORLD (DroneWave2.Active): runs every new drone type for the ship's squad, next to the FloatieBattery that
// flies the guns (FloatieBattery.Step calls Step every frame with the world's dt and its hold; tests drive it the same way).
//
//   ORBIT BLADE     leaves the flow and spins round the ship as a saw: cuts the enemies it reaches, destroys the shots it sweeps
//   BUZZSAW HALO    (+ Ricochet) the blades fly out at a near enemy, bounce between enemies and come home
//   SHIELD WARDEN   leaves the flow as a hex plate sliding round the ship to face the nearest incoming shot; blocks what hits it
//   AEGIS           (+ Medic) every 8 blocked shots bank a quarter heart; the plate glows green as it fills
//   NOVA PULSE      an orb round its drone soaks the shots that touch it and bursts in a ring after 6 (GLACIER: + Frost)
//   TESLA COIL      a crackling ring round its drone zaps whatever crosses into it, chaining on (STORM CROWN: + Arc)
//   LANCE           glows while an enemy sits in its lane, fires a beam on lock (RAILGUN: + Pierce)
//   MINE LAYER      a mine at every sharp turn of the ship (NAPALM FIELD: + Burn)
//   SENTRY          (a gun) drops off where you lift to pause and fires from there; enemy shots knock it out
//   MISSILE POD     (a gun) homing micro-missiles (DroneMissiles; CLUSTER SWARM: + Split)
//   MAGNET          (a weak gun) pulls pickups in from afar
//   MEDIC           (a gun) drone kills bank quarter hearts
//   TIME SHARD      as you lift to pause, the guns fire one last burst that hangs in the frozen air (CHRONO LOOP: + Echo)
//   ECHO            every Nth volley fires again from the ship as a ghost (FloatieBattery.Fire)
//   FROST / BURN / GRAVITY    their drones' bullets carry the effect (DroneAfflictions)
//
// NO TIMERS on a drone that is not a gun: every one of them reacts to contact, position, soaked shots, its lane, the
// ship's turns or the pauses. Everything is built when a type first appears and reused; nothing allocates per frame.
public class DroneForms : MonoBehaviour
{
    const int Cap = DroneSquad.Capacity;
    // a saw drone's blades: its own two at most, and TWIN's extras (ModuleFit.Extras: up to three)
    public const int MaxBlades = 5;
    public const int BladeOrder = 73, PlateOrder = 73, RingOrder = 71, OrbOrder = 72, BadgeOrder = 76, LaneOrder = 70;

    public static DroneForms Current { get; private set; }
    FloatieBattery battery;
    int ship;
    Transform root;
    collisionDetection hull;

    // ---- per slot ----
    readonly DroneType[] type = new DroneType[Cap];
    readonly int[] level = new int[Cap];
    readonly BladeRing[] blades = new BladeRing[Cap];
    readonly EntryTracker[][] bladeTouch = new EntryTracker[Cap][];
    readonly PlateTurn[] plates = new PlateTurn[Cap];
    readonly NovaCharge[] nova = new NovaCharge[Cap];
    readonly float[] novaRing = new float[Cap];      // the burst's progress 0..1 (0: none running)
    readonly Vector3[] novaAt = new Vector3[Cap];
    readonly LanceLock[] lance = new LanceLock[Cap];
    readonly float[] beamLeft = new float[Cap];
    readonly float[] beamTop = new float[Cap];
    readonly EntryTracker[] coil = new EntryTracker[Cap];
    readonly float[] coilGrow = new float[Cap];
    // BUZZSAW HALO: each blade's flight
    enum Halo { Home, Out, Back }
    readonly Halo[,] halo = new Halo[Cap, MaxBlades];
    readonly Vector2[,] haloAt = new Vector2[Cap, MaxBlades];
    readonly ClearTarget[,] haloTarget = new ClearTarget[Cap, MaxBlades];
    readonly int[,] haloBounces = new int[Cap, MaxBlades];
    readonly ClearTarget[,] haloLast = new ClearTarget[Cap, MaxBlades];
    // BEACON: TWIN's extra rings still to follow the burst, and the rate lane's share of a soaked shot carried over
    readonly int[] novaExtra = new int[Cap];
    readonly float[] novaScale = new float[Cap], novaCarry = new float[Cap];
    // SENTRY
    readonly bool[] sentryOut = new bool[Cap];
    readonly Vector3[,] sentrySpot = new Vector3[Cap, 2];
    readonly int[] sentrySpots = new int[Cap];
    readonly int[] sentryHits = new int[Cap];
    readonly int[] sentryNext = new int[Cap];
    readonly SentryTurret[,] turrets = new SentryTurret[Cap, 2];

    // ---- the drawings, per slot (built on first use) ----
    readonly SpriteRenderer[,] bladeSr = new SpriteRenderer[Cap, MaxBlades];
    readonly SpriteRenderer[,] plateSr = new SpriteRenderer[Cap, 2];
    readonly SpriteRenderer[] orbSr = new SpriteRenderer[Cap];
    readonly SpriteRenderer[] burstSr = new SpriteRenderer[Cap];
    readonly SpriteRenderer[] coilSr = new SpriteRenderer[Cap];
    readonly SpriteRenderer[] coilSr2 = new SpriteRenderer[Cap];
    readonly SpriteRenderer[] laneSr = new SpriteRenderer[Cap];
    readonly SpriteRenderer[] beamSr = new SpriteRenderer[Cap];
    readonly SpriteRenderer[] badgeSr = new SpriteRenderer[Cap];
    readonly SpriteRenderer[] reachSr = new SpriteRenderer[Cap];

    // ---- squad-wide ----
    TurnDetector turns;
    public QuarterBank Medic, AegisBank;
    EchoCount echo;
    FloatieBattery.Hold lastHold = FloatieBattery.Hold.Frozen;
    int magnetHeld;
    readonly SpriteRenderer[] heldSr = new SpriteRenderer[DroneWave2Tuning.CatchMax];
    // TIME SHARD: the bullets hung on the last pause (CHRONO LOOP doubles them on the way out)
    readonly FloatieBullet[] hung = new FloatieBullet[16];
    readonly int[] hungId = new int[16];
    int hungCount;

    // Counters (tests, the GIFs' notes).
    public static int BladeCuts, BladeShots, Blocks, Reflects, NovaSoaked, NovaBursts, CoilZaps, LanceBeams, MinesLaid, MineBursts,
                      SentryDrops, SentryKnocks, MedicQuarters, Pulled, Bent, Caught, Thrown, Hung, Echoes, Shimmers, HaloLaunches;
    public static void ResetCounters()
    {
        BladeCuts = BladeShots = Blocks = Reflects = NovaSoaked = NovaBursts = CoilZaps = LanceBeams = MinesLaid = MineBursts =
            SentryDrops = SentryKnocks = MedicQuarters = Pulled = Bent = Caught = Thrown = Hung = Echoes = Shimmers = HaloLaunches = 0;
    }

    public static DroneForms Attach(FloatieBattery b, int shipId)
    {
        var f = b.GetComponent<DroneForms>();
        if (f == null) f = b.gameObject.AddComponent<DroneForms>();
        f.battery = b; f.ship = shipId;
        Current = f;
        return f;
    }

    public int TurnsSeen { get { return turns.Turns; } }

    // ---- read-outs (tests, the GIF notes) ----
    readonly Vector2[,] bladeAt = new Vector2[Cap, MaxBlades];
    public Vector2 BladeAt(int s, int k) { return halo[s, k] != Halo.Home || type[s] == DroneType.BuzzsawHalo ? haloAt[s, k] : bladeAt[s, k]; }
    public bool BladeOut(int s, int k) { return halo[s, k] != Halo.Home; }
    public float PlateAngle(int s) { return plates[s].Angle; }
    public float PlateRadius { get { return DroneWave2Tuning.PlateRing * RingScale(); } }
    public int NovaFill(int s) { return nova[s].Soaked; }
    public bool NovaBursting(int s) { return novaRing[s] > 0f; }
    public float LanceGlow(int s) { return lance[s].Charge; }
    public bool SentryOut(int s) { return sentryOut[s]; }
    public int SentrySpots(int s) { return sentrySpots[s]; }
    public Vector3 SentryAt(int s, int k) { return turrets[s, k] != null && turrets[s, k].Alive ? turrets[s, k].Pivot : Vector3.zero; }
    public int MagnetHeld { get { return magnetHeld; } }
    public int HungNow { get { return hungCount; } }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        for (int i = 0; i < Cap; i++) for (int k = 0; k < 2; k++) if (turrets[i, k] != null) turrets[i, k].Destroy();
        if (root != null)
        {
            if (Application.isPlaying) Destroy(root.gameObject); else DestroyImmediate(root.gameObject);
        }
        DroneMissiles.ReleaseAll();
        DroneMines.ReleaseAll();
        DroneAfflictions.ReleaseAll();
        RosterAttacks.ReleaseAll();
    }

    Transform Root
    {
        get
        {
            if (root == null) root = new GameObject("~DroneWave2").transform;
            return root;
        }
    }

    SpriteRenderer Sr(string name, Sprite s, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(Root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s; sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    static void Hide(SpriteRenderer sr) { if (sr != null && sr.enabled) sr.enabled = false; }

    // ================= the battery's questions =================

    public static bool Live { get { return Current != null && DroneWave2.Active; } }

    // Does drone `slot` fire bullets now (a gun)? A blade, a plate, a nova, a coil, a lance or a mine layer never does.
    public static bool Fires(int slot)
    {
        if (!DroneWave2.Active) return true;
        return DroneWave2.IsGun(DroneBuild.ActiveType(slot));
    }

    // Is drone `slot` out of the squad's flow (drawn as its blade, its plate or its turret instead)?
    public static bool OutOfFlow(int slot)
    {
        if (!DroneWave2.Active) return false;
        var t = DroneBuild.ActiveType(slot);
        if (DroneWave2.LeavesFormation(t)) return true;
        return t == DroneType.Sentry && Current != null && Current.sentryOut[slot];
    }

    // A SENTRY drone fires from its turret (alternating between two at L5); false: the drone's own muzzle.
    public bool SentryMuzzle(int slot, out Vector3 muzzle, out SentryTurret turret)
    {
        muzzle = Vector3.zero; turret = null;
        if (slot < 0 || slot >= Cap || !sentryOut[slot] || DroneBuild.ActiveType(slot) != DroneType.Sentry) return false;
        int n = Mathf.Max(1, sentrySpots[slot]);
        int k = sentryNext[slot] % n;
        sentryNext[slot]++;
        turret = turrets[slot, k];
        if (turret == null || !turret.Alive) return false;
        muzzle = turret.Muzzle;
        return true;
    }

    // ECHO / CHRONO LOOP: the squad's echo level (0: none).
    public static int EchoLevel()
    {
        if (!DroneWave2.Active) return 0;
        int e = DroneBuild.ActiveLevel(DroneType.Echo);
        if (e > 0) return e;
        return 0;
    }
    // One gun volley went out (not an echo): true when this one echoes.
    public bool NoteVolley()
    {
        int lv = EchoLevel();
        if (lv <= 0) return false;
        if (!echo.Volley(lv)) return false;
        Echoes++;
        return true;
    }

    // ================= the step =================

    // The world is being left (BoardSweep): sentries folded up and fly home, flying halos return, caught bullets go.
    public void ClearWorld()
    {
        for (int s = 0; s < Cap; s++)
        {
            if (sentryOut[s]) RecallSentry(s, true);
            sentrySpots[s] = 0;
            for (int k = 0; k < MaxBlades; k++) { halo[s, k] = Halo.Home; haloTarget[s, k] = null; haloLast[s, k] = null; }
        }
        magnetHeld = 0; hungCount = 0;
        for (int i = 0; i < heldSr.Length; i++) Hide(heldSr[i]);
    }

    public void Step(float dt, FloatieBattery.Hold hold)
    {
        if (!DroneWave2.Active) { HideAll(); lastHold = hold; return; }
        Vector3 shipAt = transform.position;
        bool running = hold == FloatieBattery.Hold.None && dt > 0f;
        bool gone = hold == FloatieBattery.Hold.Dead || hold == FloatieBattery.Hold.Transition;
        Sync();
        RosterAttacks.NoteShip(ship);

        // the finger: a pause starts (lifted) / ends (held again)
        if (hold == FloatieBattery.Hold.Frozen && lastHold == FloatieBattery.Hold.None) OnPauseStart(shipAt);
        if (hold == FloatieBattery.Hold.None && lastHold == FloatieBattery.Hold.Frozen) OnPauseEnd();
        lastHold = hold;

        if (running) turns.Step(shipAt, dt);
        if (gone) { HideAll(); return; }

        for (int s = 0; s < Cap; s++)
        {
            var t = type[s];
            int lv = level[s];
            bool active = s < DroneSquad.Slots && t != DroneType.None;
            switch (active ? t : DroneType.None)
            {
                case DroneType.OrbitBlade: StepBlades(s, lv, shipAt, dt, running); break;
                case DroneType.BuzzsawHalo: StepHalo(s, shipAt, dt, running); break;
                case DroneType.NovaPulse: StepNova(s, lv, dt, running, false); break;
                case DroneType.TeslaCoil: case DroneType.StormFront: StepCoil(s, t == DroneType.StormFront ? Mathf.Max(DroneTypes.FromOld(3), DroneBuild.PartALevel(s)) : lv, dt, running, t == DroneType.StormFront); break;
                case DroneType.Lance: case DroneType.Railgun: StepLance(s, t == DroneType.Railgun ? DroneTypes.MasteryLevel : lv, dt, running, t == DroneType.Railgun); break;
                case DroneType.Sentry: StepSentry(s, lv, dt, running); break;
                case DroneType.Magnet: StepMagnet(s, lv, shipAt, dt, running); break;
                default: HideSlot(s); break;
            }
            if (active) Badge(s, t);
        }

        // MINE LAYER / NAPALM FIELD: a mine at every sharp turn
        int mineSlot = DroneBuild.SlotOf(DroneType.MineLayer), napalm = DroneBuild.SlotOf(DroneType.NapalmField);
        int layer = mineSlot >= 0 && DroneSquad.IsActive(mineSlot) ? mineSlot : napalm >= 0 && DroneSquad.IsActive(napalm) ? napalm : -1;
        DroneMines.NoteShip(shipAt);
        if (layer >= 0) DroneMines.Layer(layer, layer == napalm ? Mathf.Max(DroneTypes.FromOld(3), DroneBuild.PartALevel(layer)) : DroneBuild.LevelOf(layer), layer == napalm, turns.Turns);
        else DroneMines.Layer(-1, 0, false, turns.Turns);
        if (running)
        {
            DroneMines.Step(dt, shipAt, ship);
            DroneMissiles.Step(dt, ship);
            DroneAfflictions.Step(dt, ship);
        }
        DroneMines.Draw();
        DroneMissiles.Draw();
        StepHeld(shipAt);
        RosterAttacks.Step(dt, hold, shipAt, ship, battery);
    }

    // Reads each slot's type and level (a change resets that slot's own state).
    void Sync()
    {
        for (int s = 0; s < Cap; s++)
        {
            var t = s < DroneSquad.Slots ? DroneBuild.ActiveType(s) : DroneType.None;
            int lv = s < DroneSquad.Slots ? DroneBuild.LevelOf(s) : 0;
            if (!DroneTypes.IsWave2(t)) t = DroneType.None;
            if (t != type[s])
            {
                HideSlot(s);
                if (type[s] == DroneType.Sentry || sentryOut[s]) RecallSentry(s, false);
                blades[s] = default(BladeRing); blades[s].TurnsSeen = turns.Turns;
                plates[s].Angle = 90f; nova[s] = default(NovaCharge); novaRing[s] = 0f; lance[s] = default(LanceLock);
                coilGrow[s] = 0f; novaExtra[s] = 0; novaCarry[s] = 0f; novaScale[s] = 1f;
                if (coil[s] != null) coil[s].Clear();
                for (int k = 0; k < MaxBlades; k++) { halo[s, k] = Halo.Home; haloTarget[s, k] = null; haloLast[s, k] = null; }
            }
            type[s] = t;   // (only wave 2's types have anything here: the rest fall to the default branch)
            level[s] = lv;
        }
    }

    void HideSlot(int s)
    {
        for (int k = 0; k < MaxBlades; k++) Hide(bladeSr[s, k]);
        for (int k = 0; k < 2; k++) Hide(plateSr[s, k]);
        Hide(orbSr[s]); Hide(burstSr[s]); Hide(coilSr[s]); Hide(coilSr2[s]); Hide(laneSr[s]); Hide(beamSr[s]); Hide(reachSr[s]);
        if (type[s] == DroneType.None) { Hide(badgeSr[s]); }
    }

    void HideAll()
    {
        for (int s = 0; s < Cap; s++) { HideSlot(s); Hide(badgeSr[s]); }
        for (int i = 0; i < heldSr.Length; i++) Hide(heldSr[i]);
        RosterAttacks.HideAll();
        DroneMines.Draw(); DroneMissiles.Draw();
    }

    // ================= helpers =================

    static bool Enemy(ClearTarget t) { return t != null && t.isActiveAndEnabled && FloatieAim.Valid(t); }

    // One drone hit of `shots` whole shots on `go` (the guns' rule: through ShipAttackHits as a drone).
    public static bool Strike(GameObject go, int ship, float shots, Vector3 from, Color tint)
    {
        if (go == null) return false;
        int before = GunImpactFeedback.Quarters(go);
        float budget = 1f;
        ShipAttackHits.HitFrom = from;
        bool dead = ShipAttackHits.Hit(go, ship, HeartDamage.InQuarters(shots), ref budget, HitKind.Drone);
        ShipAttackHits.HitFrom = null;
        Vector3 at = go != null ? go.transform.position : from;
        FloatieFx.Spark(dead || before == 0 ? FloatieFx.Kind.Kill : FloatieFx.Kind.Hit, at, (at - from).sqrMagnitude > 1e-6f ? (at - from).normalized : Vector3.up, tint);
        return dead;
    }

    // (ClearTarget.Hazards, like every loop in this file that only wants enemies: the full registry also holds every star dust piece
    //  on the board, 100-300 after a boss burst, and each homing shot, missile, mine and chain link asks this every frame)
    public static ClearTarget NearestEnemy(Vector3 from, float range, ClearTarget skipA = null, ClearTarget skipB = null)
    {
        ClearTarget best = null;
        float bestSq = range * range;
        Rect view = ShipTargets.View(0f);
        var live = ClearTarget.Hazards;
        for (int i = 0; i < live.Count; i++)
        {
            var t = live[i];
            if (t == null || t == skipA || t == skipB) continue;
            Vector3 p = t.transform.position;
            float sq = ((Vector2)(p - from)).sqrMagnitude;
            if (sq >= bestSq || !view.Contains(p) || !Enemy(t)) continue;
            bestSq = sq; best = t;
        }
        return best;
    }

    // An ordinary enemy (not an elite, a boss or a mine); `small`: one heart or less.
    public static bool Ordinary(GameObject go, bool small)
    {
        if (go == null || !DustDrops.IsOrdinaryEnemy(go) && !go.CompareTag("Astr")) return false;
        return !small || GunImpactFeedback.Quarters(go) <= 4;
    }

    Vector3 Body(int s) { return battery != null ? battery.BodyAt(s) : transform.position; }

    // A drone bullet from `at` toward the nearest enemy (or straight up): the plate's reflection, the magnet's throw, the shard.
    void Shoot(Vector3 at, Vector3 heading, Color tint, float damage, int source)
    {
        var b = FloatieBullets.Take(false);
        if (b == null) return;
        var m = FloatieBullet.Mods.Plain;
        m.damage = damage; m.source = source; m.celebrated = true;
        b.Launch(battery, ship, at, heading, tint, default(FloatieAim.Pick), m);
    }

    Vector3 Toward(Vector3 from, float range = 8f)
    {
        var t = NearestEnemy(from, range);
        if (t == null) return Vector3.up;
        Vector3 d = t.transform.position - from;
        return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up;
    }

    // ================= ORBIT BLADE =================

    SpriteRenderer hullSr;
    bool hullLooked;
    public float RingScale()
    {
        // the ring follows the hull's size a little (a big hull keeps the blades clear of it)
        if (!hullLooked) { hullSr = GetComponent<SpriteRenderer>(); hullLooked = true; }
        var sr = hullSr;
        float h = sr != null && sr.sprite != null ? Mathf.Max(sr.bounds.extents.x, sr.bounds.extents.y) : .5f;
        return Mathf.Clamp(h / .55f, .85f, 1.4f);
    }

    void StepBlades(int s, int lv, Vector3 shipAt, float dt, bool running)
    {
        // THE MODULES (ModuleFit): TWIN adds blades at a share of the cut, BIG SHOT makes them bigger, the rate lane spins them faster (what
        // its cap cannot show is paid as damage), RICOCHET lets a cut skip on (Cut)
        var mods = ModuleFit.For(s);
        float faster, paid;
        ModuleFit.Rate(0f, out faster, out paid);
        int own = DroneWave2Tuning.BladeCount[Mathf.Clamp(lv, 0, DroneTypes.MasteryLevel)], n = Mathf.Min(MaxBlades, own + mods.extra);
        float ring = DroneWave2Tuning.BladeRing[Mathf.Clamp(lv, 0, DroneTypes.MasteryLevel)] * RingScale();
        float r = DroneWave2Tuning.BladeRadius[Mathf.Clamp(lv, 0, DroneTypes.MasteryLevel)] * mods.size;
        if (running)
        {
            blades[s].Step(dt, lv, turns.Turns);
            if (faster > 1f) blades[s].Angle = Mathf.Repeat(blades[s].Angle + DroneWave2Tuning.BladeSpin[Mathf.Clamp(lv, 0, DroneTypes.MasteryLevel)] * dt * (faster - 1f), 360f);
        }
        Rect v = ShipTargets.View(0f);
        float edge = Mathf.Min(Mathf.Min(shipAt.x - v.xMin, v.xMax - shipAt.x), v.yMax - shipAt.y) - .2f;
        float reach = blades[s].Reach(ring, edge);
        if (bladeTouch[s] == null) { bladeTouch[s] = new EntryTracker[MaxBlades]; for (int k = 0; k < MaxBlades; k++) bladeTouch[s][k] = new EntryTracker(24); }
        float damage = DroneWave2Tuning.BladeDamage[Mathf.Clamp(lv, 0, DroneTypes.MasteryLevel)] * paid;
        for (int k = 0; k < MaxBlades; k++)
        {
            if (k >= n) { Hide(bladeSr[s, k]); continue; }
            float ang = BladeRing.BladeAngle(blades[s].Angle, k, n);
            Vector2 at = BladeRing.At(shipAt, ang, reach);
            bladeAt[s, k] = at;
            bool extra = k >= own;
            if (running) Cut(s, k, at, r, extra ? damage * mods.share : damage, mods.ricochet);
            DrawBlade(s, k, at, extra ? r * (.7f + .3f * mods.share) : r, blades[s].Flinging);
        }
    }

    // A blade at `at`: the shots it sweeps die, an enemy is cut once each time the blade reaches it.
    void Cut(int s, int k, Vector2 at, float r, float damage, int ricochet = 0)
    {
        int shots = HostileShots.ClearWithin(at, r);
        if (shots > 0) { BladeShots += shots; FloatieFx.Spark(FloatieFx.Kind.Hit, at, Vector3.up, DroneWave2Art.SawCyan); }
        var touch = bladeTouch[s][k];
        touch.Begin();
        var live = ClearTarget.Hazards;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            if (i >= live.Count) continue;
            var t = live[i];
            if (t == null) continue;
            Vector2 p = t.transform.position;
            float reach = r + t.Radius;
            if ((p - at).sqrMagnitude > reach * reach || !Enemy(t)) continue;
            if (!touch.Mark(t.GetInstanceID())) continue;
            BladeCuts++;
            RosterAttacks.ModHit(s, t, damage, at, DroneWave2Art.SawCyan);
            // RICOCHET on a saw: the cut skips on to the nearest other enemies, each at a share of the cut
            if (ricochet > 0) RosterAttacks.Skip(s, p, t, damage * RosterAttacks.AmpMul * ModuleFit.ExtraShare(ricochet), ModuleFit.Extras(ricochet), DroneWave2Tuning.HaloBounceReach, DroneWave2Art.SawCyan);
        }
        touch.End();
    }

    void DrawBlade(int s, int k, Vector2 at, float r, bool hot)
    {
        var sr = bladeSr[s, k];
        if (sr == null) bladeSr[s, k] = sr = Sr("blade", DroneWave2Art.Saw, BladeOrder);
        if (!sr.enabled) sr.enabled = true;
        sr.transform.position = new Vector3(at.x, at.y, 0f);
        // spun in code so it turns smoothly (a fast self-spin on top of the lap); the sprite is 24 px = .375 units
        float spin = (Time.time * 1080f + k * 45f) % 360f;
        sr.transform.rotation = Quaternion.Euler(0f, 0f, -spin);
        sr.transform.localScale = Vector3.one * (r * 2.3f / .375f);
        sr.color = hot ? new Color(1f, 1f, 1f, 1f) : Color.white;
    }

    // ================= BUZZSAW HALO (Orbit Blade + Ricochet) =================

    void StepHalo(int s, Vector3 shipAt, float dt, bool running)
    {
        int lv = Mathf.Max(DroneTypes.FromOld(3), DroneBuild.PartALevel(s));
        // THE MODULES (ModuleFit): TWIN adds blades at a share, BIG SHOT makes them bigger, the rate lane flies them faster; the evolution's
        // own level (E2, E3) and AMPLIFIER reach the cut through RosterAttacks.ModHit
        var mods = ModuleFit.For(s);
        float faster, paid;
        ModuleFit.Rate(0f, out faster, out paid);
        int n = Mathf.Min(MaxBlades, 2 + mods.extra);
        float ring = DroneWave2Tuning.BladeRing[Mathf.Clamp(lv, 0, DroneTypes.MasteryLevel)] * RingScale();
        float r = DroneWave2Tuning.BladeRadius[DroneTypes.FromOld(5)] * mods.size;   // (the old L5 slot = L7 now)
        float baseDamage = (DroneWave2Tuning.BladeDamage[Mathf.Clamp(lv, 0, DroneTypes.MasteryLevel)] + .2f) * paid;
        if (running) blades[s].Step(dt * faster, DroneTypes.FromOld(5), turns.Turns);
        if (bladeTouch[s] == null) { bladeTouch[s] = new EntryTracker[MaxBlades]; for (int k = 0; k < MaxBlades; k++) bladeTouch[s][k] = new EntryTracker(24); }
        for (int k = 0; k < MaxBlades; k++)
        {
            if (k >= n) { Hide(bladeSr[s, k]); halo[s, k] = Halo.Home; haloTarget[s, k] = null; continue; }
            float damage = k >= 2 ? baseDamage * mods.share : baseDamage;
            Vector2 home = BladeRing.At(shipAt, BladeRing.BladeAngle(blades[s].Angle, k, n), ring);
            if (halo[s, k] == Halo.Home) haloAt[s, k] = home;
            if (running)
            {
                switch (halo[s, k])
                {
                    case Halo.Home:
                    {
                        // an enemy near the ship (and not the other blade's): out it flies
                        var t = NearestEnemy(shipAt, DroneWave2Tuning.HaloReach, haloTarget[s, (k + 1) % n], n > 2 ? haloTarget[s, (k + 2) % n] : null);
                        if (t != null)
                        {
                            halo[s, k] = Halo.Out; haloTarget[s, k] = t; haloLast[s, k] = null;
                            haloBounces[s, k] = DroneWave2Tuning.HaloBounces(Mathf.Max(DroneBuild.PartBLevel(s), mods.ricochet));   // (its RICOCHET: the socket's copy, or the part it was made from: one and the same)
                            HaloLaunches++;
                        }
                        break;
                    }
                    case Halo.Out:
                    {
                        var t = haloTarget[s, k];
                        if (!Enemy(t)) { t = NearestEnemy(haloAt[s, k], DroneWave2Tuning.HaloBounceReach, haloLast[s, k]); haloTarget[s, k] = t; }
                        if (t == null) { halo[s, k] = Halo.Back; break; }
                        Vector2 to = t.transform.position;
                        haloAt[s, k] = Vector2.MoveTowards(haloAt[s, k], to, DroneWave2Tuning.HaloSpeed * faster * dt);
                        if ((haloAt[s, k] - to).sqrMagnitude <= (r + t.Radius) * (r + t.Radius))
                        {
                            BladeCuts++;
                            FloatieFx.Spark(FloatieFx.Kind.Bounce, to, Vector3.up, DroneWave2Art.SawCyan);
                            RosterAttacks.ModHit(s, t, damage, haloAt[s, k], DroneWave2Art.SawCyan);
                            haloLast[s, k] = t;
                            haloBounces[s, k]--;
                            haloTarget[s, k] = haloBounces[s, k] >= 0 ? NearestEnemy(to, DroneWave2Tuning.HaloBounceReach, t) : null;
                            if (haloTarget[s, k] == null) halo[s, k] = Halo.Back;
                        }
                        break;
                    }
                    case Halo.Back:
                        haloAt[s, k] = Vector2.MoveTowards(haloAt[s, k], home, DroneWave2Tuning.HaloSpeed * 1.2f * faster * dt);
                        if ((haloAt[s, k] - home).sqrMagnitude < .02f) { halo[s, k] = Halo.Home; haloTarget[s, k] = null; }
                        break;
                }
                // wherever it is, the blade shreds the shots it sweeps (and cuts what it brushes past at home)
                if (halo[s, k] == Halo.Home) Cut(s, k, haloAt[s, k], r, damage);
                else { int shots = HostileShots.ClearWithin(haloAt[s, k], r); BladeShots += shots; }
            }
            DrawBlade(s, k, haloAt[s, k], k >= 2 ? r * (.7f + .3f * mods.share) : r, halo[s, k] != Halo.Home);
        }
    }

    // ================= SHIELD WARDEN / AEGIS =================

    void StepPlates(int s, int lv, Vector3 shipAt, float dt, bool running, bool aegis)
    {
        int l = Mathf.Clamp(lv, 0, DroneTypes.MasteryLevel);
        int n = DroneWave2Tuning.PlateCount[l];
        float arc = DroneWave2Tuning.PlateArc[l];
        float ring = DroneWave2Tuning.PlateRing * RingScale(), thick = DroneWave2Tuning.PlateThick;
        if (running)
        {
            // the nearest incoming shot: where the plate turns to (at its rate, never a snap)
            float bestSq = DroneWave2Tuning.PlateSense * DroneWave2Tuning.PlateSense;
            bool has = false; float want = 0f;
            var shots = HostileShots.All;
            for (int i = 0; i < shots.Count; i++)
            {
                var sh = shots[i];
                if (sh == null || (Object)sh == null || !sh.ShotCollidable || sh.ShotMass == HostileShots.Fixed) continue;
                Vector2 d = sh.ShotPosition - (Vector2)shipAt;
                float sq = d.sqrMagnitude;
                if (sq >= bestSq) continue;
                bestSq = sq; has = true; want = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            }
            plates[s].Step(dt, DroneWave2Tuning.PlateTurn[l], has, want);
            // block what touches a plate
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                if (i >= shots.Count) continue;
                var sh = shots[i];
                if (sh == null || (Object)sh == null || !sh.ShotCollidable || sh.ShotMass == HostileShots.Fixed) continue;
                Vector2 d = sh.ShotPosition - (Vector2)shipAt;
                float dist = d.magnitude, ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                bool covered = false;
                for (int k = 0; k < n && !covered; k++)
                    covered = PlateTurn.Covers(plates[s].Angle + 180f * k, arc, ang, dist, ring, thick + sh.ShotRadius);
                if (!covered) continue;
                Vector2 at = sh.ShotPosition;
                if (!HostileShots.ShootDown(sh)) continue;
                Blocks++;
                FloatieFx.Spark(FloatieFx.Kind.Bounce, at, d.normalized, DroneWave2Art.PlateGold);
                if (DroneWave2Tuning.PlateHoming(l)) { DroneMissiles.Launch(at, d.normalized, ship, s, DroneWave2Tuning.MissileDamage, DroneWave2Tuning.PodBlast[1], false, false, true); Reflects++; }
                else if (DroneWave2Tuning.PlateReflects(l)) { Shoot(at, Toward(at), DroneWave2Art.PlateGold, 1f, s); Reflects++; }
            }
        }
        for (int k = 0; k < 2; k++)
        {
            if (k >= n) { Hide(plateSr[s, k]); continue; }
            float ang = plates[s].Angle + 180f * k;
            Vector2 at = BladeRing.At(shipAt, ang, ring);
            var sr = plateSr[s, k];
            if (sr == null) plateSr[s, k] = sr = Sr("plate", DroneWave2Art.Plate, PlateOrder);
            if (!sr.enabled) sr.enabled = true;
            sr.transform.position = new Vector3(at.x, at.y, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, ang - 90f);
            // the plate's width follows its arc: 26 px = .41 units at scale 1
            float width = 2f * ring * Mathf.Sin(arc * Mathf.Deg2Rad);
            sr.transform.localScale = new Vector3(width / .41f, 1.1f, 1f);
            sr.color = aegis ? Color.Lerp(Color.white, DroneWave2Art.Medic, .25f + .75f * (AegisBank.Count / (float)DroneWave2Tuning.AegisBlocksPerQuarter)) : Color.white;
        }
    }

    // ================= NOVA PULSE / GLACIER PULSE =================

    void StepNova(int s, int lv, float dt, bool running, bool glacier)
    {
        int l = Mathf.Clamp(lv, 1, DroneTypes.MasteryLevel);
        Vector3 at = Body(s);
        // THE MODULES (ModuleFit; a Beacon deals no damage, so only these three lanes reach it): BIG SHOT widens the soak and the ring; the rate
        // lane makes every soaked shot count for more (+8% a level: it bursts sooner); TWIN sends more rings after the burst, each smaller
        // by its share, clearing shots and stunning again.
        var mods = ModuleFit.For(s);
        float soak = DroneWave2Tuning.NovaSoak[l] * mods.size;
        if (novaScale[s] <= 0f) novaScale[s] = 1f;
        if (running)
        {
            int n = HostileShots.ClearWithin(at, soak);
            float rate = ModuleFit.RateBonus;
            for (int i = 0; i < n; i++)
            {
                NovaSoaked++;
                int counts = 1;
                novaCarry[s] += rate;
                while (novaCarry[s] >= 1f) { novaCarry[s] -= 1f; counts++; }
                for (int c = 0; c < counts; c++)
                    if (nova[s].Soak(l)) { novaRing[s] = .0001f; novaAt[s] = at; novaScale[s] = 1f; novaExtra[s] = mods.extra; NovaBursts++; }
            }
            if (novaRing[s] > 0f)
            {
                novaRing[s] += dt / DroneWave2Tuning.NovaRingSeconds;
                float maxR = (DroneWave2Tuning.NovaToEdge(l) ? EdgeFrom(novaAt[s]) : DroneWave2Tuning.NovaRing[l] * mods.size) * novaScale[s];
                float rNow = maxR * Mathf.Clamp01(novaRing[s]);
                HostileShots.ClearWithin(novaAt[s], rNow);
                Stun(novaAt[s], rNow, l, glacier);
                if (novaRing[s] >= 1f)
                {
                    novaRing[s] = 0f;
                    if (novaExtra[s] > 0) { novaExtra[s]--; novaRing[s] = .0001f; novaScale[s] = Mathf.Max(.3f, mods.share); }   // (TWIN: the next ring)
                }
            }
        }
        // the orb swells as it fills
        var sr = orbSr[s];
        if (sr == null) orbSr[s] = sr = Sr("nova", DroneWave2Art.Orb, OrbOrder);
        if (!sr.enabled) sr.enabled = true;
        float fill = nova[s].Fill(l);
        float pulse = 1f + .06f * Mathf.Sin(Time.time * 9f);
        sr.transform.position = at;
        // 15 px = .23 units: the orb is the soak radius' size, growing a third as it fills
        sr.transform.localScale = Vector3.one * (soak * 2f / .23f) * (.55f + .45f * fill) * pulse;
        sr.color = glacier ? Color.Lerp(DroneWave2Art.Ice, Color.white, fill * .5f) : Color.Lerp(new Color(1f, 1f, 1f, .75f), Color.white, fill);
        var ring = burstSr[s];
        if (ring == null) burstSr[s] = ring = Sr("novaRing", DroneWave2Art.Ring, RingOrder);
        if (novaRing[s] > 0f)
        {
            float maxR = (DroneWave2Tuning.NovaToEdge(l) ? EdgeFrom(novaAt[s]) : DroneWave2Tuning.NovaRing[l] * mods.size) * novaScale[s];
            float rNow = maxR * Mathf.Clamp01(novaRing[s]);
            if (!ring.enabled) ring.enabled = true;
            ring.transform.position = novaAt[s];
            ring.transform.localScale = Vector3.one * (rNow / .48f);
            Color c = glacier ? (Color)DroneWave2Art.Ice : (Color)DroneWave2Art.NovaPink;
            ring.color = new Color(c.r, c.g, c.b, 1f - .7f * Mathf.Clamp01(novaRing[s]));
        }
        else Hide(ring);
        Hide(coilSr[s]); Hide(laneSr[s]); Hide(beamSr[s]);
    }

    static float EdgeFrom(Vector3 at)
    {
        Rect v = ShipTargets.View(0f);
        if (v.width > 1e4f) return 12f;
        float dx = Mathf.Max(Mathf.Abs(v.xMin - at.x), Mathf.Abs(v.xMax - at.x));
        float dy = Mathf.Max(Mathf.Abs(v.yMin - at.y), Mathf.Abs(v.yMax - at.y));
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    // The ring stuns the small enemies it reaches (L4: medium too); a GLACIER ring freezes them solid.
    void Stun(Vector3 at, float r, int l, bool glacier)
    {
        var live = ClearTarget.Hazards;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            if (i >= live.Count) continue;
            var t = live[i];
            if (!Enemy(t)) continue;
            Vector2 d = t.transform.position - at;
            float reach = r + t.Radius;
            if (d.sqrMagnitude > reach * reach) continue;
            if (!Ordinary(t.gameObject, !DroneWave2Tuning.NovaStunsMedium(l) && !glacier)) continue;
            if (glacier) DroneAfflictions.Glaciate(t, DroneWave2Tuning.GlacierFreezeSeconds);
            else ShipSignatures.Stun(t.gameObject, DroneWave2Tuning.NovaStunSeconds);
        }
    }

    // ================= TESLA COIL / STORM CROWN =================

    void StepCoil(int s, int lv, float dt, bool running, bool storm)
    {
        int l = Mathf.Clamp(lv, 1, DroneTypes.MasteryLevel);
        Vector3 at = Body(s);
        if (coil[s] == null) coil[s] = new EntryTracker(32);
        // THE MODULES (ModuleFit): BIG SHOT widens the ring, ARC adds chain links, TWIN throws extra bolts at a share on every zap. A coil
        // has no beat to quicken (it zaps what crosses its ring), so the rate lane is paid as damage (RosterAttacks.ModHit).
        var mods = ModuleFit.For(s);
        float r = (DroneWave2Tuning.CoilRing[l] + (storm ? coilGrow[s] : 0f)) * mods.size;
        int chains = (storm ? DroneWave2Tuning.StormChains : DroneWave2Tuning.CoilChains[l]) + ModuleFit.ArcJumps(mods.arc);
        float damage = DroneWave2Tuning.CoilDamage[storm ? DroneTypes.MasteryLevel : l];
        if (running)
        {
            var tr = coil[s];
            tr.Begin();
            var live = ClearTarget.Hazards;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (i >= live.Count) continue;
                var t = live[i];
                if (!Enemy(t)) continue;
                Vector2 d = t.transform.position - at;
                float reach = r + t.Radius;
                if (d.sqrMagnitude > reach * reach) continue;
                if (!tr.Mark(t.GetInstanceID())) continue;
                Zap(s, at, t, chains, damage, l >= DroneTypes.MasteryLevel || storm);
                // TWIN: more bolts from the coil, at a share, to the next enemies near it (or the same one again when it is alone); they do not chain
                ClearTarget last = t;
                for (int e = 0; e < mods.extra; e++)
                {
                    var next = NearestEnemy(at, r + DroneWave2Tuning.CoilChainReach, t, last);
                    if (next == null || next == last) next = Enemy(t) ? t : null;
                    if (next == null) { RosterAttacks.Owe(s, damage * mods.share * RosterAttacks.AmpMul); continue; }
                    VoltArcs.Begin(at, next.transform.position, VoltArcs.LinkLife * 1.1f, ShotAtomTuning.ArcCore, ShotAtomTuning.ArcOuter, ShotAtomTuning.ArcStar);
                    CoilZaps++;
                    RosterAttacks.ModHit(s, next, damage * mods.share, at, DroneWave2Art.CoilBlue, true, true);
                    last = next;
                }
            }
            tr.End();
            if (storm) coilGrow[s] = Mathf.MoveTowards(coilGrow[s], Mathf.Min(DroneWave2Tuning.StormGrowMax, tr.Inside * DroneWave2Tuning.StormGrowPerEnemy), dt * 1.5f);
        }
        var sr = coilSr[s];
        if (sr == null) coilSr[s] = sr = Sr("coil", DroneWave2Art.RingDashed, RingOrder);
        var sr2 = coilSr2[s];
        if (sr2 == null) coilSr2[s] = sr2 = Sr("coil2", DroneWave2Art.RingDashed, RingOrder);
        if (!sr.enabled) sr.enabled = true;
        if (!sr2.enabled) sr2.enabled = true;
        // two dashed rings turning opposite ways and flickering: a crackle with no particles
        float flick = (Mathf.FloorToInt(Time.time * 18f) & 1) == 0 ? 1f : .6f;
        sr.transform.position = at; sr2.transform.position = at;
        sr.transform.rotation = Quaternion.Euler(0f, 0f, Time.time * 140f);
        sr2.transform.rotation = Quaternion.Euler(0f, 0f, -Time.time * 95f + 13f);
        sr.transform.localScale = Vector3.one * (r / .48f);
        sr2.transform.localScale = Vector3.one * (r * .93f / .48f);
        Color c = storm ? new Color(1f, .95f, .55f) : (Color)DroneWave2Art.CoilBlue;
        sr.color = new Color(c.r, c.g, c.b, .95f * flick);
        sr2.color = new Color(1f, 1f, 1f, .45f * (1.6f - flick));
        Hide(orbSr[s]); Hide(burstSr[s]); Hide(laneSr[s]); Hide(beamSr[s]);
    }

    static readonly ClearTarget[] zapped = new ClearTarget[12];   // (STORM FRONT's 6 links, ARC's 4 more, the first enemy)

    // A zap on `first`, chaining on to the nearest un-zapped enemies (each a lightning link).
    void Zap(int s, Vector3 from, ClearTarget first, int chains, float damage, bool stun)
    {
        int count = 0;
        zapped[count++] = first;
        Vector3 to = first.transform.position;
        VoltArcs.Begin(from, to, VoltArcs.LinkLife * 1.3f, ShotAtomTuning.ArcCore, ShotAtomTuning.ArcOuter, ShotAtomTuning.ArcStar);
        CoilZaps++;
        GameObject go = first.gameObject;
        Vector3 at = to;
        bool dead = RosterAttacks.ModHit(s, first, damage, from, DroneWave2Art.CoilBlue, true, true);
        if (stun && !dead && go != null && Ordinary(go, true)) ShipSignatures.Stun(go, .8f);
        for (int j = 0; j < chains && count < zapped.Length; j++)
        {
            ClearTarget next = null;
            float bestSq = DroneWave2Tuning.CoilChainReach * DroneWave2Tuning.CoilChainReach;
            var live = ClearTarget.Hazards;
            for (int i = 0; i < live.Count; i++)
            {
                var t = live[i];
                if (!Enemy(t) || !FloatieAim.InView(t.transform.position, 0f)) continue;
                bool used = false;
                for (int z = 0; z < count; z++) if (zapped[z] == t) { used = true; break; }
                if (used) continue;
                float sq = ((Vector2)(t.transform.position - at)).sqrMagnitude;
                if (sq >= bestSq) continue;
                bestSq = sq; next = t;
            }
            if (next == null) break;
            Vector3 nt = next.transform.position;
            VoltArcs.Begin(at, nt, VoltArcs.LinkLife * 1.3f, ShotAtomTuning.ArcCore, ShotAtomTuning.ArcOuter, ShotAtomTuning.ArcStar);
            zapped[count++] = next;
            CoilZaps++;
            RosterAttacks.ModHit(s, next, damage * .75f, at, DroneWave2Art.CoilBlue, false, true);
            at = nt;
        }
        for (int i = 0; i < count; i++) zapped[i] = null;
    }

    // ================= LANCE / RAILGUN =================

    void StepLance(int s, int lv, float dt, bool running, bool rail)
    {
        int l = Mathf.Clamp(lv, 1, DroneTypes.MasteryLevel);
        Vector3 at = Body(s);
        Rect v = ShipTargets.View(0f);
        // THE MODULES (ModuleFit): BIG SHOT and PIERCE widen the lane and the beam, the rate lane shortens the lock (FireBeam: TWIN's extra
        // beams, PIERCE's run through more enemies)
        var mods = ModuleFit.For(s);
        float wide = mods.size * (1f + ModuleFit.LancePierceWidth * mods.pierce);
        float laneHalf = (rail ? DroneWave2Tuning.LanceLane[DroneTypes.MasteryLevel] : DroneWave2Tuning.LanceLane[l]) * wide;
        float lockSeconds = rail ? DroneWave2Tuning.RailgunLock : DroneWave2Tuning.LanceLock[l];
        float faster, paid;
        ModuleFit.Rate(lockSeconds, out faster, out paid);
        lockSeconds /= faster;
        if (running)
        {
            bool inLane = false;
            var live = ClearTarget.Hazards;
            for (int i = 0; i < live.Count && !inLane; i++)
            {
                var t = live[i];
                if (t == null) continue;
                Vector3 p = t.transform.position;
                if (p.y <= at.y || Mathf.Abs(p.x - at.x) > laneHalf + t.Radius || !v.Contains(p) || !Enemy(t)) continue;
                inLane = true;
            }
            if (lance[s].Step(dt, inLane, lockSeconds)) FireBeam(s, l, at, v, rail, mods, wide, paid);
            if (beamLeft[s] > 0f) beamLeft[s] -= dt;
        }
        // the lane: a faint column that brightens as it locks on
        var lsr = laneSr[s];
        if (lsr == null) laneSr[s] = lsr = Sr("lane", DroneWave2Art.Lane, LaneOrder);
        if (!lsr.enabled) lsr.enabled = true;
        float glow = lance[s].Glow(lockSeconds);
        float top = v.width > 1e4f ? at.y + 10f : v.yMax;
        lsr.transform.position = at;
        lsr.transform.localScale = new Vector3(laneHalf * 2f / (3f / 64f) * .35f, Mathf.Max(.1f, top - at.y) / .5f, 1f);
        Color lc = rail ? new Color(1f, .5f, .4f) : new Color(.6f, 1f, 1f);
        lsr.color = new Color(lc.r, lc.g, lc.b, .08f + .55f * glow * glow);
        // the beam
        var bsr = beamSr[s];
        if (bsr == null) beamSr[s] = bsr = Sr("beam", DroneWave2Art.Beam, LaneOrder + 4);
        if (beamLeft[s] > 0f)
        {
            if (!bsr.enabled) bsr.enabled = true;
            float k = Mathf.Clamp01(beamLeft[s] / DroneWave2Tuning.LanceBeamSeconds);
            float half = (rail ? DroneWave2Tuning.LanceBeam[DroneTypes.MasteryLevel] * 1.4f : DroneWave2Tuning.LanceBeam[l]) * wide;
            bsr.transform.position = at;
            bsr.transform.localScale = new Vector3(half * 2f / (7f / 64f) * (.6f + .4f * k), Mathf.Max(.1f, beamTop[s] - at.y) / (4f / 64f), 1f);
            bsr.color = rail ? new Color(1f, .75f, .65f, k) : new Color(1f, 1f, 1f, k);
        }
        else Hide(bsr);
        Hide(orbSr[s]); Hide(burstSr[s]); Hide(coilSr[s]); Hide(coilSr2[s]);
    }

    static readonly ClearTarget[] beamHits = new ClearTarget[24];

    void FireBeam(int s, int l, Vector3 at, Rect v, bool rail, ModuleFit.Mods mods, float wide, float paid)
    {
        LanceBeams++;
        float half = (rail ? DroneWave2Tuning.LanceBeam[DroneTypes.MasteryLevel] * 1.4f : DroneWave2Tuning.LanceBeam[l]) * wide;
        bool pierce = rail || DroneWave2Tuning.LancePierces(l);
        // PIERCE on a beam that stops at the first enemy: it runs on through that many more
        int through = pierce ? beamHits.Length : 1 + ModuleFit.PierceThrough(mods.pierce);
        float top = v.width > 1e4f ? at.y + 10f : v.yMax;
        float damage = (rail ? DroneWave2Tuning.RailgunDamage : DroneWave2Tuning.LanceDamage[l]) * paid;
        Color c = rail ? new Color(1f, .6f, .5f) : new Color(.7f, 1f, 1f);
        float reached = BeamColumn(s, at, at.x, top, half, through, damage, c);
        beamTop[s] = pierce ? top : reached;
        beamLeft[s] = DroneWave2Tuning.LanceBeamSeconds;
        if (rail || DroneWave2Tuning.LanceClears(l)) HostileShots.ShootDownAlong(at, new Vector2(at.x, beamTop[s]), half + .05f);
        // TWIN: thinner beams beside the first (left, right, left), each hitting what stands in its own column at a share
        for (int e = 0; e < mods.extra; e++)
        {
            float x = at.x + (half * 2f + .25f) * (1 + e / 2) * (e % 2 == 0 ? -1f : 1f);
            float end = BeamColumn(s, new Vector3(x, at.y, 0f), x, top, half * .6f, through, damage * mods.share, c);
            RosterAttacks.AddLine(new Vector2(x, at.y), new Vector2(x, pierce ? top : end), DroneWave2Tuning.LanceBeamSeconds, Mathf.Max(.04f, half * 1.2f), new Color(c.r, c.g, c.b, .85f));
        }
        FloatieFx.Spark(FloatieFx.Kind.UpgradeMuzzle, at, Vector3.up, c);
    }

    // One beam up a column from `from`: the lowest `through` enemies in it are hit (all of them for a piercing beam). Returns how high it reached.
    float BeamColumn(int s, Vector3 from, float x, float top, float half, int through, float damage, Color c)
    {
        int n = 0;
        var live = ClearTarget.Hazards;
        for (int i = 0; i < live.Count; i++)
        {
            var t = live[i];
            if (t == null) continue;
            Vector3 p = t.transform.position;
            if (p.y <= from.y || p.y > top || Mathf.Abs(p.x - x) > half + t.Radius || !Enemy(t)) continue;
            if (n < beamHits.Length) beamHits[n++] = t;
        }
        float reached = top;
        int hits = Mathf.Min(n, through);
        for (int h = 0; h < hits; h++)
        {
            // the lowest one not struck yet
            int low = -1;
            for (int i = 0; i < n; i++) if (beamHits[i] != null && (low < 0 || beamHits[i].transform.position.y < beamHits[low].transform.position.y)) low = i;
            if (low < 0) break;
            var t = beamHits[low];
            beamHits[low] = null;
            if (through < beamHits.Length) reached = t.transform.position.y;   // (a beam that does not pierce everything ends on the last enemy it strikes)
            if (t.isActiveAndEnabled) RosterAttacks.ModHit(s, t, damage, from, c);
        }
        for (int i = 0; i < n; i++) beamHits[i] = null;
        return reached;
    }

    // ================= SENTRY =================

    void StepSentry(int s, int lv, float dt, bool running)
    {
        HideSlot(s);
        if (!sentryOut[s]) return;
        int n = Mathf.Max(1, sentrySpots[s]);
        for (int k = 0; k < n; k++)
        {
            var tr = turrets[s, k];
            if (tr == null || !tr.Alive) continue;
            var target = NearestEnemy(tr.Pivot, FloatieTuning.SeekerRange + 2f);
            tr.Aim(target != null ? target.transform.position : (Vector3?)null, dt);
            tr.Tick(dt);
            if (!running) continue;
            // enemy shots that reach it are hits: three (L2: five ...) knock it out
            int hits = HostileShots.ClearWithin(tr.Pivot, DroneWave2Tuning.SentryBody);
            if (hits > 0)
            {
                sentryHits[s] += hits;
                tr.Hurt(tr.Pivot + Vector3.up);
                if (sentryHits[s] >= DroneWave2Tuning.SentryHits[Mathf.Clamp(lv, 1, DroneTypes.MasteryLevel)]) { KnockSentry(s, lv); return; }
            }
        }
    }

    void KnockSentry(int s, int lv)
    {
        SentryKnocks++;
        Vector3 at = turrets[s, 0] != null && turrets[s, 0].Alive ? turrets[s, 0].Pivot : Body(s);
        if (DroneWave2Tuning.SentryBursts(lv))
            for (int k = 0; k < Mathf.Max(1, sentrySpots[s]); k++)
                if (turrets[s, k] != null && turrets[s, k].Alive) HostileShots.ClearWithin(turrets[s, k].Pivot, DroneWave2Tuning.SentryBurst);
        FloatieFx.Spark(FloatieFx.Kind.Kill, at, Vector3.up, new Color(1f, .85f, .35f));
        RecallSentry(s, true);
    }

    // The turret folds away and the drone flies home to the flow (it drops off again at the next pause).
    void RecallSentry(int s, bool flyHome)
    {
        Vector3 from = turrets[s, 0] != null && turrets[s, 0].Alive ? turrets[s, 0].Pivot : transform.position;
        for (int k = 0; k < 2; k++) if (turrets[s, k] != null) turrets[s, k].Hide();
        bool was = sentryOut[s];
        sentryOut[s] = false; sentryHits[s] = 0;
        if (flyHome && was && battery != null) battery.JoinDrone(s, from);
    }

    void DropSentry(int s, int lv, Vector3 spot)
    {
        int max = DroneWave2Tuning.SentryCount[Mathf.Clamp(lv, 1, DroneTypes.MasteryLevel)];
        // the newest spot first; at L5 the one before stays as the second turret
        if (max > 1 && sentrySpots[s] >= 1) sentrySpot[s, 1] = sentrySpot[s, 0];
        sentrySpot[s, 0] = spot;
        sentrySpots[s] = Mathf.Min(max, sentrySpots[s] + 1);
        sentryOut[s] = true; sentryHits[s] = 0;
        float size = lv >= DroneTypes.FromOld(5) ? .55f : .45f;
        for (int k = 0; k < 2; k++)
        {
            if (k >= sentrySpots[s]) { if (turrets[s, k] != null) turrets[s, k].Hide(); continue; }
            if (turrets[s, k] == null) turrets[s, k] = new SentryTurret();
            turrets[s, k].Show(sentrySpot[s, k], size);
            turrets[s, k].Unfold(1f);
        }
        SentryDrops++;
        FloatieFx.Spark(FloatieFx.Kind.UpgradeMuzzle, spot, Vector3.down, new Color(1f, .85f, .35f));
    }

    // ================= MAGNET =================

    void StepMagnet(int s, int lv, Vector3 shipAt, float dt, bool running)
    {
        HideSlot(s);
        int l = Mathf.Clamp(lv, 1, DroneTypes.MasteryLevel);
        float reach = DroneWave2Tuning.MagnetReach[l];
        Rect v = ShipTargets.View(0f);
        if (running)
        {
            var live = ClearTarget.Live;
            float step = DroneWave2Tuning.MagnetPullSpeed * dt;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (i >= live.Count) continue;
                var t = live[i];
                if (t == null || !t.isActiveAndEnabled) continue;
                var go = t.gameObject;
                if (!go.CompareTag("pickUp")) continue;
                Vector3 p = t.transform.position;
                Vector2 d = shipAt - p;
                if (d.sqrMagnitude > reach * reach || !v.Contains(p)) continue;
                if (MagnetPull.IsDustTarget(t)) continue;   // (star dust is the ship's own pull, widened by this drone: DustReach)
                if (!DroneWave2Tuning.MagnetChests(l) && go.TryGetComponent(out DroneChestPickup _)) continue;
                float dist = d.magnitude;
                if (dist < .05f) continue;
                t.transform.position = p + (Vector3)(d / dist) * Mathf.Min(dist, step * (1f + 1.5f * (1f - Mathf.Clamp01(dist / Mathf.Max(1f, Mathf.Min(reach, 6f))))));
                Pulled++;
            }
            var shots = HostileShots.All;
            if (DroneWave2Tuning.MagnetBends(l))
                for (int i = shots.Count - 1; i >= 0; i--)
                {
                    if (i >= shots.Count) continue;
                    var sh = shots[i];
                    if (sh == null || (Object)sh == null || !sh.ShotCollidable || sh.ShotMass == HostileShots.Fixed) continue;
                    Vector2 d = sh.ShotPosition - (Vector2)shipAt;
                    float dist = d.magnitude;
                    if (DroneWave2Tuning.MagnetCatches(l) && dist < DroneWave2Tuning.CatchReach && magnetHeld < DroneWave2Tuning.CatchMax)
                    {
                        if (HostileShots.ShootDown(sh)) { magnetHeld++; Caught++; }
                        continue;
                    }
                    if (dist > DroneWave2Tuning.BendReach || dist < .01f || !sh.ShotShovable) continue;
                    sh.ShotShove(d / dist * DroneWave2Tuning.BendPush * dt * (1f - dist / DroneWave2Tuning.BendReach + .25f));
                    Bent++;
                }
        }
        // the dust reach, faintly (DustReach.Radius: the ship's own pull plus every source that widens it)
        var sr = reachSr[s];
        if (sr == null) reachSr[s] = sr = Sr("reach", DroneWave2Art.RingDashed, RingOrder - 1);
        float ringReach = DustReach.Radius;   // (the whole stacked radius, one ring per drone slot)
        if (ringReach < 20f && !DustReach.TopTier)   // (a near-screen pull, L5+ and Salvage Fleet, draws no ring)
        {
            if (!sr.enabled) sr.enabled = true;
            sr.transform.position = shipAt;
            sr.transform.rotation = Quaternion.Euler(0f, 0f, -Time.time * 30f);
            sr.transform.localScale = Vector3.one * (ringReach / .48f);
            sr.color = new Color(1f, .35f, .45f, .22f);
        }
        else Hide(sr);
    }

    // MAGNET Mastery: the caught shots circle the ship until the next pause, then fly at the enemies.
    void StepHeld(Vector3 shipAt)
    {
        for (int i = 0; i < heldSr.Length; i++)
        {
            if (i >= magnetHeld) { Hide(heldSr[i]); continue; }
            var sr = heldSr[i];
            if (sr == null) heldSr[i] = sr = Sr("held", DroneWave2Art.Spark, BadgeOrder);
            if (!sr.enabled) sr.enabled = true;
            float a = Time.time * 200f + i * 360f / Mathf.Max(1, magnetHeld);
            sr.transform.position = (Vector3)BladeRing.At(shipAt, a, .55f);
            sr.transform.localScale = Vector3.one * 2.2f;
            sr.color = DroneWave2Art.Magnet;
        }
    }

    // ================= the badges (the gun drones with a job of their own) =================

    void Badge(int s, DroneType t)
    {
        var sprite = DroneWave2Art.Badge(t);
        var sr = badgeSr[s];
        if (sprite == null || OutOfFlow(s)) { Hide(sr); return; }
        if (sr == null) badgeSr[s] = sr = Sr("badge", sprite, BadgeOrder);
        if (sr.sprite != sprite) sr.sprite = sprite;
        if (!sr.enabled) sr.enabled = true;
        var body = battery != null ? battery.DroneRenderer(s) : null;
        Vector3 at = Body(s);
        float lift = body != null ? body.bounds.extents.y : .18f;
        sr.transform.position = at + new Vector3(0f, -lift * .55f, 0f);   // on the drone's chin, clear of its body
        sr.transform.localScale = Vector3.one * 1.9f;
        float blink = 1f;
        sr.color = new Color(1f, 1f, 1f, blink);
    }

    // ================= the finger: a pause starts / ends =================

    void OnPauseStart(Vector3 shipAt)
    {
        // SENTRY: drops off where you lifted
        for (int s = 0; s < Cap; s++)
            if (type[s] == DroneType.Sentry && s < DroneSquad.Slots) DropSentry(s, level[s], Body(s));
        // MAGNET Mastery: the caught shots are thrown at the enemies
        if (magnetHeld > 0)
        {
            int ms = DroneBuild.SlotOf(DroneType.Magnet);
            for (int i = 0; i < magnetHeld; i++)
            {
                Vector3 from = BladeRing.At(shipAt, i * 360f / magnetHeld, .55f);
                Shoot(from, Toward(from), DroneWave2Art.Magnet, 1.5f, Mathf.Max(0, ms));
                Thrown++;
            }
            magnetHeld = 0;
        }
        // TIME SHARD / CHRONO LOOP: one last burst hangs in the frozen air
        int shard = DroneBuild.ActiveLevel(DroneType.TimeShard);
        if (shard > 0) HangShards(shard);
    }

    void OnPauseEnd()
    {
        hungCount = 0;
    }

    static bool ShardSource(int slot) { return DroneSquad.IsActive(slot) && ModuleFit.HasBody(ModuleFit.ShapeAt(slot)); }

    void HangShards(int lv)
    {
        int n = DroneWave2Tuning.ShardBullets[Mathf.Clamp(lv, 1, DroneTypes.MasteryLevel)];
        bool fan = DroneWave2Tuning.ShardFan(lv);
        // spread over the drones that are flying in the formation (ModuleFit: every drone with a body hangs shards from it now, not only the
        // guns; a saw is out of the formation and hangs none)
        int guns = 0;
        for (int i = 0; i < DroneSquad.Slots; i++) if (ShardSource(i)) guns++;
        if (guns == 0) return;
        hungCount = 0;
        int k = 0;
        Color tint = new Color(.5f, 1f, .95f);
        for (int b = 0; b < n; b++)
        {
            int slot = -1, seen = 0;
            for (int i = 0; i < DroneSquad.Slots; i++)
                if (ShardSource(i)) { if (seen == b % guns) { slot = i; break; } seen++; }
            if (slot < 0) break;
            Vector3 from = battery != null ? battery.MuzzleFor(slot) : transform.position;
            Vector3 heading = fan ? Quaternion.Euler(0f, 0f, Mathf.Lerp(-40f, 40f, n > 1 ? b / (float)(n - 1) : .5f)) * Vector3.up : Toward(from);
            // each shard a little further along its line, so a burst reads as a frozen spray
            from += heading * (.18f + .1f * (b / guns));
            var bullet = FloatieBullets.Take(false);
            if (bullet == null) break;
            var m = FloatieBullet.Mods.Plain;
            m.source = slot; m.celebrated = true;
            bullet.Launch(battery, ship, from, heading, tint, default(FloatieAim.Pick), m);
            if (k < hung.Length) { hung[k] = bullet; hungId[k] = bullet.LaunchId; k++; }
            Hung++;
        }
        hungCount = k;
    }

    // ================= MEDIC / AEGIS =================

    // A drone kill (ShipAttackHits, HitKind.Drone): nothing in the roster reacts to it now (the Medic's quarter hearts are gone).
    public static void OnDroneKill(Vector3 at) { }
}
