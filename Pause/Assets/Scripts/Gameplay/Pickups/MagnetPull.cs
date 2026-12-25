using UnityEngine;

// The Magnetic Atom (prefab "magnetAtom", PickupKind.Magnet). Collecting it (collisionDetection) calls Begin; this
// component, added to the ship, then runs the pull for PullSeconds on the game clock. What it moves is decided every
// frame by MagnetCombo (the rules and the tunables live there):
//
//   * ALWAYS: every goodie on screen -- star dust and the other atoms -- is hauled into the hull, faster the longer
//     the pull has run. Reaching the hull collects it the ordinary way (collisionDetection / ShipHitbox).
//   * WHILE THE BLUE-ATOM SHIELD IS ALSO UP (MagnetCombo.EnemyPullActive, read live from
//     collisionDetection.atomCheck): every plain enemy and rock (tag Astr) on screen is sucked in toward the hull,
//     ramping from a slide to a rush (MagnetCombo.EnemySpeed); the shield destroys what touches it. The instant
//     either power ends, the pulled enemies are let go (their movers switched back on) and fly on.
//     Never pulled: bosses, elites, what elites fly, hostile shots and beams, rail mines, backdrop scenery, and
//     nothing at all in the tutorial.
//
//   RANGE: everything inside MagnetCombo.PullRect, for the goodies and the enemies alike.
//   SYNC: catching the magnet with the shield up, or the shield while the magnet runs, restarts BOTH to
//   MagnetCombo.SyncSeconds (collisionDetection calls Sync); the pull ends the frame the shield does. Every further
//   catch restarts both again (chaining, without limit). Death ends the pull.
//
// Per frame it walks ClearTarget's live registry once: nothing allocates.
public class MagnetPull : MonoBehaviour
{
    public const string ObjectName = "magnetAtom";
    public const string Word = "MAGNET";

    public const float PullSeconds = 6f;
    public const float DustRampSeconds = 1.4f;
    public const float DustSpeedStart = 8f, DustSpeedEnd = 24f;   // u/s, ramping over DustRampSeconds
    public const float SyncSlack = .05f;                          // s: a synced pull follows the shield's clock within this
    public const float StopDistance = .3f;                        // a pulled enemy hands over to the shield's collision at this range

    public static float DustSpeed(float elapsed)
    {
        return Mathf.Lerp(DustSpeedStart, DustSpeedEnd, Mathf.Clamp01(elapsed / DustRampSeconds));
    }

    public static bool IsDust(GameObject go) { return PickupArt.IsStarDust(go) || DustBitPickup.Is(go); }   // (the fractional pieces are dust too)

    // Is this registry entry star dust? Asked once per pickup (ClearTarget.DustCache) -- a body that is not tagged "pickUp" is
    // answered by the tag alone, so no enemy ever reads its name.
    public static bool IsDustTarget(ClearTarget t)
    {
        if (t.DustCache < 0) t.DustCache = (sbyte)(t.gameObject.CompareTag(ClearTarget.PickupTag) && IsDust(t.gameObject) ? 1 : 0);
        return t.DustCache == 1;
    }

    // What the magnet sees in `t` (MagnetCombo.Classify over its tags and parts).
    public static MagnetCombo.Kind KindOf(ClearTarget t)
    {
        var go = t.gameObject;
        bool pickup = go.CompareTag("pickUp");
        bool enemy = !pickup && go.CompareTag("Enimey");
        bool elite = enemy && go.TryGetComponent(out EliteShip _);
        bool boss = enemy && !elite && (go.TryGetComponent(out BossTarget _) || go.TryGetComponent(out BossActor _) ||
                                        go.TryGetComponent(out IShipAttackTarget _));
        bool rock = !pickup && go.CompareTag("Astr");
        return MagnetCombo.Classify(t.Scenery, pickup, pickup && IsDust(go), rock, enemy,
                                    boss, elite, (enemy || rock) && t.Mother != null,
                                    enemy && (t.IsShotHitbox || RunScore.IsHostileShot(go)),
                                    enemy && go.TryGetComponent(out RailMineMount _));
    }

    // The blue-atom shield, as the combo reads it.
    static bool ShieldUp => collisionDetection.atomCheck && !buttonClicks.playerDied;
    static bool Tutorial => startMenu.youAreInTutorial;

    // ---- state ----
    public static MagnetPull Active { get; private set; }
    public static int Pulls { get; private set; }               // atoms collected this session (tests)
    // The enemy pull is on (magnet running AND shield up), as of the last step.
    public bool Shielded { get; private set; }
    // Restarted together with the shield (Sync): the pull ends with the shield.
    public bool Synced { get; private set; }
    // Catches in the current unbroken combo (1 = it just started; MagnetCombo.NextChain).
    public static int Chain { get; private set; }
    public float ComboSeconds { get; private set; }             // how long the enemy pull has been on (its ramp)
    public float Elapsed { get; private set; }
    public float Duration { get; private set; } = PullSeconds;
    public bool Running => Elapsed < Duration;
    public float Remaining => Mathf.Max(0f, Duration - Elapsed);
    public int DraggedLast { get; private set; }
    public int DustLast { get; private set; }
    public int AtomsLast { get; private set; }
    public int EnemiesLocked => enemyCount;

    // The switched-off movers, kept to turn back on. Sized for the whole goodie population a boss's dust pour can put on
    // screen (DustDrops: up to 248 pieces, plus the ordinary shower and atoms) so a burst never overflows it; should a
    // pull ever see more, the list doubles (once, at that moment -- never an allocation per frame). Each pickup is locked
    // once (ClearTarget.PullLocked) and only when its mover really was switched off; the dead slots (collected,
    // destroyed, back in their pool) are compacted at most once a frame, when the list is full.
    public const int StartGoodies = 704, StartEnemies = 96;
    Behaviour[] goodies = new Behaviour[StartGoodies];
    Behaviour[] enemies = new Behaviour[StartEnemies];
    int goodyCount, enemyCount;
    bool compactedGoodies, compactedEnemies;   // this frame (Step)
    public int GoodiesLocked => goodyCount;
    public int GoodyCapacity => goodies.Length;
    // Tests: how many times a tracking list was compacted (ever), and grown.
    public static int Compactions { get; private set; }
    public static int Growths { get; private set; }

    // Starts (or re-arms) the pull on `ship`. Whether enemies come too is
    // read live each frame (MagnetCombo), not decided here.
    public static MagnetPull Begin(GameObject ship)
    {
        if (ship == null) return null;
        var pull = ship.GetComponent<MagnetPull>();
        if (pull == null) pull = ship.AddComponent<MagnetPull>();
        pull.Elapsed = 0f;
        pull.Duration = PullSeconds;
        pull.Synced = false;
        pull.DustOnly = false;
        Active = pull;
        Pulls++;
        return pull;
    }

    // THE DUST VACUUM (the altitude change's climb, AltitudeChange): for `seconds` every star dust in the whole view flies
    // into the ship -- only star dust (no atoms, never an enemy, whatever the shield), and never over a magnet that is
    // already running (that one pulls the dust anyway). Not a magnet atom: Pulls does not count it.
    public bool DustOnly { get; private set; }
    public static int Vacuums { get; private set; }
    public static MagnetPull Vacuum(GameObject ship, float seconds)
    {
        if (ship == null || seconds <= 0f) return null;
        var running = Active;
        if (running != null && running.Running && !running.DustOnly && running.gameObject == ship) return running;   // (a real magnet is already pulling the dust)
        var pull = ship.GetComponent<MagnetPull>();
        if (pull == null) pull = ship.AddComponent<MagnetPull>();
        pull.Elapsed = 0f;
        pull.Duration = seconds;
        pull.Synced = false;
        pull.DustOnly = true;
        Active = pull;
        Vacuums++;
        return pull;
    }

    // Is a magnet pull running right now?
    public static bool MagnetRunning
    {
        get { var p = Active; return p != null && p.isActiveAndEnabled && p.Running && !p.DustOnly; }   // (a dust vacuum is not a magnet)
    }

    // Magnet running and the blue-atom shield up (the timers; the enemy pull
    // also stays off in the tutorial).
    public static bool ComboOn => MagnetRunning && ShieldUp;

    // Restarts the running pull to `seconds` in step with the shield (the
    // caller sets the shield's clock to the same) and counts the chain.
    // `comboBefore`: both were already up before this catch. False if no
    // pull is running.
    public static bool Sync(float seconds, bool comboBefore)
    {
        var pull = Active;
        if (pull == null || !pull.isActiveAndEnabled || !pull.Running || pull.DustOnly) return false;
        pull.Elapsed = 0f;
        pull.Duration = seconds;
        pull.Synced = true;
        Chain = MagnetCombo.NextChain(Chain, comboBefore);
        return true;
    }

    // Ends the pull at once (death, world change).
    public void End()
    {
        Elapsed = Duration;
        Shielded = false;
        Synced = false;
        Chain = 0;
        ComboSeconds = 0f;
        ReleaseAll();
    }

    void Update()
    {
        if (buttonClicks.playerDied) { End(); return; }
        float dt = Time.deltaTime;
        if (!Running) { AmbientStep(dt); if (dt <= 0f) TickRush(Time.unscaledDeltaTime); return; }
        Step(dt);
        AmbientStep(dt);   // (latched dust stays latched; the running pull hauls it, the rush still ticks)
        if (dt <= 0f) TickRush(Time.unscaledDeltaTime);
    }

    // THE SHIP'S OWN DUST GATHER (DustReach, DustGather): every star dust piece that comes within DustReach.Radius of the hull
    // LATCHES, and from then on follows the hull slowly and smoothly (DustGather.Step), wherever it goes, until it is within the
    // catch reach and absorbed the ordinary way (ShipHitbox / collisionDetection). Dust only; the piece's mover is switched off
    // when it latches (it must not scroll or age while it follows; a pool puts it back), never allocated for. A running pull
    // already hauls every piece (Step), so this stands down for it, but latched pieces stay latched and are hauled with the rest.
    // One walk of the registry, no allocation.
    public int AmbientLast { get; private set; }
    public int LatchedLast { get; private set; }     // pieces moved by the gather this step (latched, following)
    public static int Latches { get; private set; }  // pieces latched this session (tests)
    public void AmbientStep(float dt)
    {
        AmbientLast = LatchedLast = 0;
        if (dt <= 0f || buttonClicks.playerDied) return;
        compactedGoodies = false;
        bool move = !Running;
        if (!move) { TickRush(dt); return; }   // (a running pull hauls everything, latched pieces too; only the rush clock still ticks)
        bool rush = RushLeft > 0f;
        float radius = DustReach.Radius, r2 = radius * radius;
        Rect view = rush ? ShipTargets.View() : default(Rect);   // (a rush also takes the dust that is still on screen, latched or not)
        Vector2 at = transform.position;
        var live = ClearTarget.Live;
        for (int i = 0; i < live.Count; i++)
        {
            var t = live[i];
            if (t == null || t.DustCache == 0) continue;
            if (t.DustCache < 0 && !t.gameObject.CompareTag(ClearTarget.PickupTag)) { t.DustCache = 0; continue; }   // (an enemy or a shot is answered once, by its tag)
            if (!t.isActiveAndEnabled) continue;
            if (!t.GatherLatched)
            {
                Vector3 p = t.transform.position;
                float dx = at.x - p.x, dy = at.y - p.y;
                if (dx * dx + dy * dy > r2 && !(rush && view.Contains(p))) continue;
                if (!IsDustTarget(t)) continue;
                // not before it has left the death point (a pouring piece's collider is off until it is out)
                if (!DustPourPiece.CanCatch(t.gameObject)) continue;
                t.GatherLatched = true;
                t.GatherSeed = DustGather.SeedFor(t.GetInstanceID());
                t.GatherAge = 0f;
                t.GatherVel = Vector2.zero;
                Latches++;
            }
            if (!t.PullLocked) t.PullLocked = LockGoody(t.gameObject);   // (its mover off: no scroll; asked again if the pull's release put it back)
            t.GatherAge += dt;
            Vector2 now = t.transform.position;
            Vector2 vel = t.GatherVel;
            Vector2 to = DustGather.Step(ref vel, now, at, t.GatherSeed, t.GatherAge, dt, rush);
            t.GatherVel = vel;
            var z = t.transform.position.z;
            t.transform.position = new Vector3(to.x, to.y, z);
            AmbientLast++;
            LatchedLast++;
        }
        TickRush(dt);
    }

    // ---- THE RUSH: the board is cleared (planetfall, a world change): gathered dust is not left behind ----
    // Every latched piece, and every piece of dust still on the screen, hurries in (DustGather.Rush*), and RushSeconds later
    // whatever is still on its way is collected on the spot (collisionDetection.CollectPickup: the ordinary absorb, its burst and sound), so nothing the player gathered is lost.
    public static float RushLeft { get; private set; }
    public static int Rushes { get; private set; }
    public static int RushCollected { get; private set; }
    public static void Rush()
    {
        if (RushLeft > 0f) return;   // (one rush at a time: a planetfall's clear and the world change's clear are the same beat)
        RushLeft = DustGather.RushSeconds;
        Rushes++;
    }
    public static void ResetRush() { RushLeft = 0f; }

    // One piece of dust is gathered at once, wherever it is (BoardSweep); the rush's end collects it if the hull has not.
    public void Latch(ClearTarget t)
    {
        if (t.GatherLatched) return;
        t.GatherLatched = true;
        t.GatherSeed = DustGather.SeedFor(t.GetInstanceID());
        t.GatherAge = 0f;
        t.GatherVel = Vector2.zero;
        Latches++;
    }

    // The world is changing now: whatever is latched is collected on the spot.
    public void FinishRush()
    {
        RushLeft = 0f;
        CollectGathered();
    }

    // Ticks the rush down by `seconds` (game time in a step; real time when the game's clock is stopped) and, when it has run
    // out, collects what is left.
    public void TickRush(float seconds)
    {
        if (RushLeft <= 0f) return;
        RushLeft -= seconds;
        if (RushLeft > 0f) return;
        RushLeft = 0f;
        CollectGathered();
    }

    // Collects every latched piece now (the rush's end).
    public int CollectGathered()
    {
        if (owner == null) owner = GetComponent<collisionDetection>();
        int n = 0;
        var live = ClearTarget.Live;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            if (i >= live.Count) continue;   // (collecting pools pieces, which leave the registry)
            var t = live[i];
            if (t == null || !t.GatherLatched || !t.isActiveAndEnabled) continue;
            if (owner != null && (t.TryGetComponent(out DustPourPiece dust) && dust.Managed
                    ? owner.CatchDust(dust) : t.TryGetComponent(out Collider2D c) && owner.CollectPickup(c)))
            {
                n++; RushCollected++;
                ClearTarget.Release(t.gameObject);   // (its destroy waits for the frame's end: never collected twice)
            }
        }
        return n;
    }
    collisionDetection owner;

    // The pull component on `ship`, added idle (not running) if it has none: the ambient pull lives on it.
    public static MagnetPull Ensure(GameObject ship)
    {
        if (ship == null) return null;
        var pull = ship.GetComponent<MagnetPull>();
        if (pull == null)
        {
            pull = ship.AddComponent<MagnetPull>();
            pull.Elapsed = pull.Duration;   // (idle: Begin / Vacuum start it)
        }
        return pull;
    }

    // One step of the pull (public so a headless test can drive it).
    public void Step(float dt)
    {
        if (dt <= 0f || !Running) return;
        Vector3 at = transform.position;
        float speed = DustSpeed(Elapsed);
        Elapsed += dt;
        DraggedLast = DustLast = AtomsLast = 0;
        compactedGoodies = compactedEnemies = false;

        bool shield = ShieldUp, tutorial = Tutorial;
        if (Synced)
        {
            // restarted with the shield: never outlasts it, ends the frame it does
            if (!shield) { Elapsed = Duration; Shielded = false; Synced = false; Chain = 0; ComboSeconds = 0f; ReleaseAll(); return; }
            // the two clocks run the same world time: the pull reads the
            // shield's, so they cannot drift apart by a frame. (Only a shield
            // topped up well past it -- a premium Aegis shield -- is left to
            // run on alone after the pull.)
            float left = Mathf.Max(0f, collisionDetection.invTimer);
            if (left <= Remaining + SyncSlack) Elapsed = Duration - left;
            if (!Running) { Shielded = false; Synced = false; Chain = 0; ComboSeconds = 0f; ReleaseAll(); return; }
        }
        bool combo = !DustOnly && MagnetCombo.EnemyPullActive(true, shield, tutorial);
        if (combo) ComboSeconds += dt;
        else
        {
            ComboSeconds = 0f;
            if (enemyCount > 0) Release(enemies, ref enemyCount);   // either power ended: let them go now
            if (!shield) Chain = 0;
        }
        Shielded = combo;

        Rect view = ShipTargets.View();
        float enemySpeed = MagnetCombo.EnemySpeed(ComboSeconds, view.height);
        Rect field = MagnetCombo.PullRect(view);
        // LIFELINE (magnet + heal, AtomFusions): the goodies come from the
        // whole view and just above it; the enemy pull keeps its own field
        bool lifeline = AtomFusions.LifelineActive;
        Rect goodyField = lifeline ? AtomFusions.LifelineField(view) : field;
        if (DustOnly) { lifeline = true; goodyField = new Rect(view.xMin - 1f, view.yMin - 1f, view.width + 2f, view.height + 3f); }   // (the whole view and what is just coming in)
        var live = ClearTarget.Live;
        for (int i = 0; i < live.Count; i++)
        {
            var t = live[i];
            if (t == null || !t.isActiveAndEnabled) continue;
            var go = t.gameObject;
            Vector3 p = go.transform.position;
            bool inField = field.Contains(p);
            if (!inField && !(lifeline && goodyField.Contains(p)) && !t.GatherLatched) continue;
            if (!combo && !go.CompareTag("pickUp")) continue;   // magnet alone: only goodies, skip the lookups
            if (DustOnly)
            {
                // the dust vacuum: what a pickup is and whether its mover is already off are asked once per pickup, not
                // every frame (no name read, no component lookups while it flies in)
                if (!IsDustTarget(t)) continue;
                if (!t.PullLocked) t.PullLocked = LockGoody(go);
                go.transform.position = Vector3.MoveTowards(p, at, speed * dt);
                DustLast++;
                continue;
            }
            var kind = KindOf(t);
            if (!MagnetCombo.Pulls(kind, true, shield, tutorial)) continue;
            if (kind == MagnetCombo.Kind.Enemy || kind == MagnetCombo.Kind.Rock)
            {
                if (!inField) continue;
                Vector2 d = at - p;
                if (d.sqrMagnitude <= StopDistance * StopDistance) continue;
                LockHazard(go);
                go.transform.position = Vector3.MoveTowards(p, at, enemySpeed * dt);
                DraggedLast++;
                continue;
            }
            if (DustOnly && kind != MagnetCombo.Kind.Dust) continue;
            if (!t.PullLocked) t.PullLocked = LockGoody(go);   // (once per pickup: a locked one skips the lookups)
            go.transform.position = Vector3.MoveTowards(p, at, speed * dt);
            if (kind == MagnetCombo.Kind.Dust) DustLast++; else AtomsLast++;
        }

        if (!Running) { Shielded = false; Synced = false; Chain = 0; ComboSeconds = 0f; ReleaseAll(); }
    }

    const int PerLock = 4;   // the most movers one body has switched off (HazardMovers.DisableRock)

    // Room in `list` for one more body's movers: a full list is compacted at most once a frame, and grown (doubled) only
    // when that freed too little.
    static void Room(ref Behaviour[] list, ref int count, ref bool compactedThisFrame)
    {
        if (count + PerLock <= list.Length) return;
        if (!compactedThisFrame) { compactedThisFrame = true; count = Compact(list, count); }
        if (count + PerLock <= list.Length) return;
        System.Array.Resize(ref list, list.Length * 2);
        Growths++;
    }

    // Switches off a goodie's mover and keeps it. True only when a mover really was switched off (one whose mover is
    // already off -- held by something else -- is tried again next frame).
    bool LockGoody(GameObject go)
    {
        Room(ref goodies, ref goodyCount, ref compactedGoodies);
        int before = goodyCount;
        goodyCount = HazardMovers.Disable(go, goodies, goodyCount);
        return goodyCount > before;
    }

    // A pulled hazard: its own mover is switched off (a Space field rock drives itself, FieldAsteroid).
    void LockHazard(GameObject go)
    {
        Room(ref enemies, ref enemyCount, ref compactedEnemies);
        enemyCount = HazardMovers.DisableRock(go, enemies, enemyCount);
    }

    static int Compact(Behaviour[] list, int count)
    {
        Compactions++;
        int n = 0;
        for (int i = 0; i < count; i++)
        {
            // (a pooled pickup that went back to its pool is gone, like a destroyed one)
            if (list[i] != null && !(list[i].TryGetComponent(out PooledObject pooled) && pooled.IsFree)) list[n++] = list[i];
        }
        for (int i = n; i < count; i++) list[i] = null;
        return n;
    }

    static void Release(Behaviour[] list, ref int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (list[i] != null)
            {
                list[i].enabled = true;
                if (list[i].TryGetComponent(out ClearTarget t)) t.PullLocked = false;   // (let go: a later pull locks it afresh)
            }
            list[i] = null;
        }
        count = 0;
    }

    void ReleaseAll()
    {
        Release(goodies, ref goodyCount);
        Release(enemies, ref enemyCount);
    }

    void Awake() { RushLeft = 0f; }   // (a new ship starts with no rush left over from the last run)
    void OnDisable() { ReleaseAll(); }
    void OnDestroy() { ReleaseAll(); if (Active == this) Active = null; }
}
