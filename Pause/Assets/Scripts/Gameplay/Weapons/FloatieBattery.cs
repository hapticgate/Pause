using UnityEngine;

// Extra companions use the ship's own drone art (DroneArt: DroneSquad slot 1 = its T2 drawing, slot 2 = T3, slots 3-5
// cycle T1-T3; the roster tile when the ship has none) in wings outside the central heart orbit.
// Both the resting bodies and their full hover ranges need that clearance: otherwise
// several heart styles can never find room for a loop or turn-back. Recruits occupy
// outer columns; DroneFormation folds them inside the view near screen edges.
public class FloatieCompanion : MonoBehaviour
{
    public const float SideReach = 3.2f;     // leave the hearts' orbit clear inside the extra wings
    public const float SlotOneRise = .85f;    // x the hull's half height, above the middle
    public const float SlotTwoDrop = 1f;      // x the hull's half height, below the middle
    public const float OuterReach = 4.4f;     // recruits sit outside the opening wings
    public const float OuterDrop = .35f, OuterRise = .2f;   // x the hull's half height
    public const float HoverShare = .15f;      // of the main floatie's hover drift: they keep to their own corner

    public const float TurnDegreesPerSecond = 420f;   // how fast it swings to face its aim
    int ship, slot;
    Transform hull;
    SpriteRenderer sr;
    float aim, aimTarget;     // degrees off straight up (+ is to the left), as the bullet's angle
    float bodyScale, kick, arrivalAge = 1f;
    Vector3 arrivalFrom;
    bool folded, ownArt;
    Vector3 rest;
    int hullOrder;
    // Over the front of the flow: over the hull (and its exhaust), under the hearts' front. Round its back (DroneOrbit.Behind): under
    // the hull and under the hearts' back.
    public const int FrontOrderOverHull = 1, BackOrderUnderHull = -2;

    public int Slot => slot;
    public SpriteRenderer Renderer => sr;
    public Vector3 RestLocal => rest;
    public bool Shown => sr != null && sr.enabled && gameObject.activeInHierarchy;

    public static FloatieCompanion Create(Transform hullTransform, int shipId, int slotIndex)
    {
        var go = new GameObject("~Floatie" + (slotIndex + 1));
        go.transform.SetParent(hullTransform, false);
        var c = go.AddComponent<FloatieCompanion>();
        c.Build(hullTransform, shipId, slotIndex);
        return c;
    }

    void Build(Transform hullTransform, int shipId, int slotIndex)
    {
        hull = hullTransform;
        ship = shipId;
        slot = slotIndex;
        var hr = hull.GetComponent<SpriteRenderer>();
        Vector2 e = hr != null && hr.sprite != null ? (Vector2)hr.sprite.bounds.extents : new Vector2(.4f, .5f);
        float side = ship % 2 == 0 ? -1f : 1f;   // the main floatie's side
        switch (slot)
        {
            case 0: rest = new Vector3(-side * e.x * SideReach, e.y * SlotOneRise, .02f); break;
            case 1: rest = new Vector3(side * e.x * SideReach, -e.y * SlotTwoDrop, .02f); break;
            case 2: rest = new Vector3(-side * e.x * SideReach, -e.y * SlotTwoDrop, .02f); break;
            case 3: rest = new Vector3(side * e.x * OuterReach, -e.y * OuterDrop, .02f); break;
            default:
                float wing = slot % 2 == 0 ? -side : side;
                int row = (slot - 4) / 2;
                float height = row % 2 == 0 ? (row / 2 + 1) * .75f : -(row / 2 + 1) * .75f;
                rest = new Vector3(wing * e.x * (OuterReach + .7f), e.y * height, .02f);
                break;
        }

        var body = new GameObject("Body", typeof(SpriteRenderer));
        body.transform.SetParent(transform, false);
        sr = body.GetComponent<SpriteRenderer>();
        sr.sprite = UltimateGun.CompanionSprite(ship, slot + 1);   // DroneSquad slot slot+1 (slot 0 is the UltimateGun)
        ownArt = DroneArt.Has(ship, DroneArt.TierForSlot(slot + 1));
        hullOrder = hr != null ? hr.sortingOrder : 0;
        sr.sortingOrder = hullOrder + FrontOrderOverHull;
        bodyScale = 1f;
        if (sr.sprite != null)
        {
            float fit = Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y);
            bodyScale = (e.y * .72f) / Mathf.Max(.0001f, fit);   // the main floatie's size
        }
        body.transform.localScale = Vector3.one * bodyScale;
        Place();
        ShipUiSlots.Register(hull, this, () => ShipUiSlots.GunToWorld(hull, ship, LocalRestEnvelope()),
                             () => ShipUiSlots.DrawnBounds(transform));
    }

    Vector3 Hover()
    {
        // each slot its own hover behaviour (the roster's four), and a calmer drift
        return UltimateGun.HoverAt(ship + 1 + slot, Time.time + slot * 1.7f) * HoverShare;
    }

    // Hull-local: every place its drawing can be (the whole hover drift), for the hearts and the other ship UI.
    public Bounds LocalRestEnvelope()
    {
        Vector2 a = UltimateGun.HoverAmplitude(ship + 1 + slot) * HoverShare;
        Vector3 size = new Vector3(a.x * 2f, a.y * 2f, 0f);
        Vector3 center = rest;
        if (sr != null && sr.sprite != null)
        {
            var sb = sr.sprite.bounds;
            center += sb.center * bodyScale;
            size += sb.size * bodyScale;
        }
        center.z = 0f;
        return new Bounds(center, size);
    }

    public Bounds WorldRestEnvelope() { return folded && sr != null ? sr.bounds : ShipUiSlots.GunToWorld(hull, ship, LocalRestEnvelope()); }

    // Where a bullet leaves it: the top of the drawing (the nose of the barrel, turned with it).
    public Vector3 Muzzle
    {
        get
        {
            if (sr == null) return transform.position;
            Bounds sb = sr.sprite != null ? sr.sprite.bounds : new Bounds(Vector3.zero, Vector3.one);
            Vector3 p = sr.transform.TransformPoint(new Vector3(sb.center.x, sb.max.y, 0f));
            p.z = 0f;
            return p;
        }
    }

    // The way it faces now (the bullet's direction when it fires), and its angle off straight up (+ left).
    public float Aim => aim;
    public float AimTarget => aimTarget;
    public Vector3 FacingDir => Quaternion.Euler(0f, 0f, aim) * Vector3.up;

    // Turn to face `degrees` (eased by StepAim); `snap` faces it at once (the instant it fires).
    public void AimAt(float degrees, bool snap = false)
    {
        aimTarget = degrees;
        if (snap) { aim = degrees; Apply(); }
    }

    public void Kick() { kick = .12f; Apply(); }
    public void JoinFrom(Vector3 from) { arrivalFrom = from; arrivalAge = 0f; }

    public void StepAim(float dt)
    {
        kick = Mathf.Max(0f, kick - dt);
        if (dt > 0f) aim = Mathf.MoveTowardsAngle(aim, aimTarget, TurnDegreesPerSecond * dt);
        Apply();
    }

    void Apply()
    {
        if (sr != null)
        {
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, aim);
            sr.transform.localPosition = Vector3.down * bodyScale * .08f * (kick / .12f);
        }
    }

    public void Place()
    {
        if (hull == null) return;
        bool orbit = FloatieBattery.Orbiting(slot + 1);
        Vector3 target = orbit ? (Vector3)DroneOrbit.Local(slot + 1) + Hover() : rest + Hover();
        target.z = .02f;
        if (sr != null) sr.enabled = DroneOrbit.Ready ? orbit || DroneOrbit.IsMember(slot + 1) : true;   // a knocked-out drone is gone from the flow until it returns
        if (ShipUiSlots.Spins(ship))
        {
            // Ninja and UFO spin their whole hull: stay upright beside it, as the main floatie does.
            transform.position = hull.position + Vector3.Scale(target, hull.lossyScale);
            transform.rotation = Quaternion.identity;
        }
        else transform.localPosition = target;
        if (sr != null)
        {
            if (orbit) { folded = false; transform.position = DroneOrbit.Clamp(transform.position, sr.bounds, ShipTargets.View()); }
            else transform.position = DroneFormation.KeepVisible(hull, transform.position, sr.bounds, out folded);
        }
        // the flow's depth: smaller and under the hull round the back, a touch larger over the front (off the flow: 1, over the hull)
        float depthScale = orbit ? DroneOrbit.DepthScaleOf(slot + 1) : 1f;
        depthScale *= DroneUpgradeView.GrowthScale(DroneSquad.CoreLevel(slot + 1));   // a little bigger per core level
        if (sr != null)
        {
            int order = hullOrder + (orbit && DroneOrbit.Behind(slot + 1) ? BackOrderUnderHull : FrontOrderOverHull);
            if (sr.sortingOrder != order) sr.sortingOrder = order;
        }
        if (arrivalAge < .7f)
        {
            arrivalAge += Time.deltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(arrivalAge / .7f));
            transform.position = Vector3.Lerp(arrivalFrom, transform.position, u);
            transform.localScale = Vector3.one * (Mathf.Lerp(.4f, 1f, u) * depthScale);
        }
        else if (transform.localScale.x != depthScale) transform.localScale = Vector3.one * depthScale;
    }

    void LateUpdate()
    {
        Place();
        if (ownArt && sr != null) sr.sprite = UltimateGun.CompanionSprite(ship, slot + 1);   // the idle light pulse (same rect every frame)
        RosterSprites.Wear(slot + 1, sr);   // roster v3: a typed drone wears its own sprite (idle / fire / recoil)
    }

    void OnDestroy() { ShipUiSlots.Unregister(this); }
}

// Runs the floaties' small guns for one ship: how many there are (by weapon level), their cooldowns, when they hold fire, and the
// shots. Attached by ShipPowerController next to the UltimateGun. Public Step so edit-mode tests can drive it with a real dt.
public class FloatieBattery : MonoBehaviour
{
    public enum Hold { None, Frozen, Dead, Transition, Entrance }   // (the ultimate no longer holds the gun)

    int ship;
    UltimateGun gun;
    ShipAttackRunner runner;
    DroneForms forms;
    public DroneForms Forms => forms;
    readonly FloatieCompanion[] extras = new FloatieCompanion[FloatieTuning.MaxFloaties - 1];
    readonly float[] timer = new float[FloatieTuning.MaxFloaties];
    int level = -1, count, roundRobin, squadVersion = -1;
    readonly float[] upgradeGlow = new float[FloatieTuning.MaxFloaties];
    readonly int[] celebrationShots = new int[FloatieTuning.MaxFloaties];
    readonly bool[] sweepLeft = new bool[FloatieTuning.MaxFloaties];
    int levelOverride = -1;
    Color tint = Color.white;
    int previewSlot = -1;
    float previewUntil;
    public const float ArtTint = .25f;   // how much of the mode colour a drone with its own art takes
    const float AimLead = .3f;   // floatie #2 tilts to its next angle this long before the shot
    float pendingAngle;
    bool pendingSet;

    // Counters and the last shot's numbers (tests, previews).
    public readonly int[] Shots = new int[FloatieTuning.MaxFloaties];
    public static int Crits;   // DUST LEVEL-UPS: crit bullets fired this session (tests)
    public readonly float[] LastAngle = new float[FloatieTuning.MaxFloaties];   // degrees off straight up (+ left)
    public bool LastSeekerLocked { get; private set; }
    public Hold CurrentHold { get; private set; }

    public int Count => count;
    public int Level => level;
    public int Ship => ship;
    public float Timer(int index) { return timer[index]; }
    public FloatieCompanion Extra(int slot) { return slot >= 0 && slot < extras.Length ? extras[slot] : null; }
    public bool BossActive => BossEncounter.Running;
    public float Cooldown(int index) { return FloatieTuning.Cooldown(index, level, BossActive); }

    // The battery of the ship in play (the upgrade popup names a drone through it); null when there is none.
    public static FloatieBattery Current { get; private set; }

    // "LEFT DRONE": where drone `index` hovers. The main floatie is on the ship's own side (even ids left, odd right); with three or more
    // drones the name also says its row (TOP / LOW / OUTER) so no two share a name.
    public string DroneName(int index)
    {
        bool mainLeft = ship % 2 == 0;
        string[] sides = { mainLeft ? "LEFT" : "RIGHT", mainLeft ? "RIGHT" : "LEFT" };
        string side = sides[index % 2 == 0 ? 0 : 1];
        if (count <= 2) return side + " DRONE";
        string[] rows = { "TOP", "TOP", "LOW", "LOW", "OUTER", "OUTER" };
        return side + " " + rows[Mathf.Clamp(index, 0, 5)] + " DRONE";
    }

    public static FloatieBattery Attach(GameObject shipObject, int shipId, UltimateGun companion)
    {
        var existing = shipObject.GetComponent<FloatieBattery>();
        if (existing != null) return existing;
        var b = shipObject.AddComponent<FloatieBattery>();
        b.Build(shipId, companion);
        Current = b;
        return b;
    }

    void Build(int shipId, UltimateGun companion)
    {
        ship = shipId;
        gun = companion;
        tint = WeaponStyleTable.For(shipId).energy;
        DroneOrbit.Reset();
        FloatieBullets.Prebuild(FloatieTuning.PoolSize);
        FloatieFx.Prebuild();
        GunImpactFeedback.Prewarm();   // the three hit clips and their voices, built now, not on the first hit of a fight
        if (RunLevel.Active) DroneLooks.Prewarm();   // (bolts are also built on first use, so a run that turns it on later still works)
        // every type's bolts and the looks' effect sprites, now, not on a drone's first shot
        DroneUpgradeMarks.Attach(this);   // each drone's core notches and upgrade badges, round it in the world
        DroneModuleLooks.Attach(this);   // a module that changes the shot also changes how the drone looks (frost rim, flame vents, needle barrel ...)
        forms = DroneForms.Attach(this, shipId);   // DRONE PICKS WAVE 2: the blades, plates, novas ... (idle with the flag off)
        Refresh();
    }

    // Re-reads the weapon level (a colour bought) and adds or hides floaties to match. A new one starts staggered.
    public void Refresh()
    {
        SetLevel(levelOverride >= 0 ? levelOverride : ShipWeaponUpgrades.Level(ship));
    }

    // Tests and previews: fly at this level whatever the saved skins say.
    public void SetLevel(int newLevel)
    {
        levelOverride = newLevel;
        newLevel = Mathf.Clamp(newLevel, 0, ShipWeaponUpgrades.MaxLevel);
        int before = count;
        level = newLevel;
        squadVersion = DroneSquad.Version;
        count = DroneSquad.Slots;
        ShotAtoms.SetDroneCount(count);
        for (int slot = 0; slot < extras.Length; slot++)
        {
            bool want = count > slot + 1;
            if (want && extras[slot] == null) extras[slot] = FloatieCompanion.Create(transform, ship, slot);
            if (extras[slot] != null) extras[slot].gameObject.SetActive(want && CurrentHold != Hold.Dead);
        }
        for (int i = before; i < count; i++) timer[i] = Stagger(i);
        if (before == 0) timer[0] = Stagger(0);
        for (int i = count; i < timer.Length; i++) timer[i] = 0f;
    }

    // A fresh floatie waits its cooldown, the second half of it and the seeker a quarter of it, so they do not all go off at once.
    float Stagger(int index)
    {
        float cd = FloatieTuning.Cooldown(index, level, BossActive);
        if (index == 0) return cd;
        // spread the rest over the wait so they never all go off at once: index 1 at the half, then eighths
        return index == 1 ? cd * .5f : cd * (.25f + .1f * ((index - 2) % 4));
    }

    // THE PAUSE CHECK (BossPauseCheck): a row of a boss's burst is formed and is the next one coming at the ship. Every active
    // drone's next shot is set to leave between `after` and `before` seconds from now (a moment apart from each other), so each
    // fires at that row in time to open a hole in it -- a cooling drone is readied.
    public void ReadyWithin(float after, float before)
    {
        float step = count > 1 ? Mathf.Min(.12f, Mathf.Max(0f, before - after) / count) : 0f;
        for (int i = 0; i < count; i++)
            if (DroneSquad.IsActive(i)) timer[i] = Mathf.Max(0f, after) + step * i;
    }

    // EXHALE (Exhale): a paid pause is being held. Every gun's next shot comes `share` of its cooldown nearer, never past ready.
    public void WindUp(float share)
    {
        if (share <= 0f) return;
        for (int i = 0; i < count; i++)
            if (DroneSquad.IsActive(i) && DroneForms.Fires(i)) timer[i] = Mathf.Max(0f, timer[i] - share * Cooldown(i));
    }

    // (Exhale: a free pause gives its wind-up back)
    readonly float[] savedTimer = new float[FloatieTuning.MaxFloaties];
    public void SaveTimers() { System.Array.Copy(timer, savedTimer, timer.Length); }
    public void RestoreTimers() { System.Array.Copy(savedTimer, timer, timer.Length); }

    public void ResetTimers()
    {
        for (int i = 0; i < count; i++) timer[i] = Stagger(i);
    }

    void Update() { Step(ShipAttackRunner.ScaledDelta()); }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        FloatieBullets.ReleaseAll(this);
        for (int i = 0; i < extras.Length; i++)
            if (extras[i] != null)
            {
                if (Application.isPlaying) Object.Destroy(extras[i].gameObject);
                else Object.DestroyImmediate(extras[i].gameObject);
            }
    }

    // ---- when it holds fire ---------------------------------------------

    public Hold ComputeHold(float dt)
    {
        if (buttonClicks.playerDied || DeathCrash.Running) return Hold.Dead;
        if (WorldTransition.InProgress) return Hold.Transition;
        if (BossEncounter.ScriptedEntrance) return Hold.Entrance;
        // the world is frozen (a pause: finger up with pauses left)
        if (dt <= 0f || Time.timeScale <= 0f || (!TouchInput.IsPressed && score.pauseCounter > 0)) return Hold.Frozen;
        return Hold.None;
    }

    // The ultimate is sliding out, firing or its attack is still running (information only: it no longer holds the gun).
    public bool UltimateBusy
    {
        get
        {
            if (gun != null && gun.Busy) return true;
            if (ShipPowerController.CinematicClearActive) return true;
            if (runner == null) TryGetComponent(out runner);
            return runner != null && runner.ActiveRuns > 0;
        }
    }

    // ---- the step -------------------------------------------------------

    public void Step(float dt)
    {
        var hold = ComputeHold(dt);
        CurrentHold = hold;
        Exhale.Tick(this, hold);   // a paid pause held: the squad winds up, and fires together on the resume
        if (level < 0 || squadVersion != DroneSquad.Version) Refresh();
        // DUST LEVEL-UPS: OVERCLOCK's clock runs while the finger flies and starts over on every pause
        if (RunLevel.Active) DroneBuild.TickHold(hold == Hold.None ? dt : 0f, hold == Hold.Frozen);
        // DRONE PICKS WAVE 2 (DroneForms): every new type steps here, on the same clock and hold as the guns
        if (forms != null) forms.Step(dt, hold);
        if (RunLevel.Active && hold == Hold.None) Embers(dt);

        bool gone = hold == Hold.Dead || hold == Hold.Transition;
        for (int slot = 0; slot < extras.Length; slot++)
        {
            var e = extras[slot];
            if (e != null) e.gameObject.SetActive(count > slot + 1 && hold != Hold.Dead);
        }
        if (gone) { FloatieBullets.ReleaseAll(this); return; }

        FloatieFx.Tick(dt);
        DroneSquad.TickKnockOuts(dt);
        StepOrbit(dt);
        // bullets already in the air fly on (not while the world is frozen: dt is 0 then)
        var all = FloatieBullets.All;
        for (int i = 0; i < all.Count; i++)
        {
            var b = all[i];
            if (b.Active && b.Owner == this) b.Tick(dt);
        }
        if (hold != Hold.None)
        {
            for (int slot = 0; slot < extras.Length; slot++)
                if (extras[slot] != null) { extras[slot].AimAt(0f); extras[slot].StepAim(dt); }
            return;   // timers hold, nothing is lost
        }

        bool boss = BossActive;
        // ROUND-ROBIN: the floatie that is looked at first rotates every step, so when several are due in the same step (and the bullet cap
        // is close) the first one does not always get the room.
        roundRobin = (roundRobin + 1) % Mathf.Max(1, count);
        for (int j = 0; j < count; j++)
        {
            int i = (roundRobin + j) % count;
            if (!DroneSquad.IsActive(i)) continue;
            if (!DroneForms.Fires(i)) continue;   // (wave 2: a blade, a plate, a nova ... has no gun and no timer)
            float cd = FloatieTuning.Cooldown(i, level, boss);
            if (timer[i] > cd) timer[i] = cd;   // a boss's 5 s never stretches a wait already running; leaving it never lengthens one
            timer[i] -= dt;
            if (i > 0) AimExtra(i, timer[i], dt);
            else if (gun != null)
            {
                float look = 0f;
                if (DroneSquad.Mode(0) == DroneMode.Aimed && FloatieAim.Nearest(gun.DroneMuzzle, FloatieTuning.SeekerRange, out var primaryPick))
                { var d = primaryPick.at - gun.DroneMuzzle; look = Mathf.Atan2(-d.x, d.y) * Mathf.Rad2Deg; }
                else if (DroneSquad.Mode(0) == DroneMode.Alternating) look = sweepLeft[0] ? -25f : 25f;
                gun.AimDrone(look);
            }
            if (timer[i] > 0f) continue;
            if (Fire(i)) timer[i] = cd;
            else timer[i] = .15f;   // no bullet free right now: try again in a moment
        }
    }


    // The squad's flow (DroneOrbit): who flies, and the hull's size and place, once a frame.
    HeartOrbit hearts;
    SpriteRenderer hullRenderer;
    void StepOrbit(float dt)
    {
        if (!DroneOrbit.Enabled) return;
        int mask = 0;
        for (int i = 0; i < count; i++) if ((i == 0 || !DroneSquad.IsKnockedOut(i)) && !DroneForms.OutOfFlow(i)) mask |= 1 << i;   // (wave 2: a blade, a plate, a dropped sentry leave the flow)
        if (hullRenderer == null) hullRenderer = GetComponent<SpriteRenderer>();
        var hr = hullRenderer;
        Vector2 e = hr != null && hr.sprite != null ? (Vector2)hr.sprite.bounds.extents : new Vector2(.4f, .5f);
        float scale = Mathf.Max(.0001f, Mathf.Abs(transform.lossyScale.x));
        if (hearts == null) hearts = GetComponentInChildren<HeartOrbit>(true);
        if (hearts == null && Time.frameCount % 30 == 0) hearts = FindFirstObjectByType<ShipLivesIndicator>();   // (found once; the lives indicator may be built after the battery)
        // the hearts' live outer reach (their orbit, a loop and half a heart), in the hull's local units: over the front the drones stay outside it
        float heartClear = hearts != null && hearts.isActiveAndEnabled ? (hearts.OrbitRadius + HeartOrbit.LoopRadius + hearts.heartSize * .5f) / scale : 0f;
        DroneOrbit.Advance(dt, mask, count, e, e.y * .72f, heartClear, transform.position, scale, ShipTargets.View());
    }

    public static bool Orbiting(int slot) { return DroneOrbit.Ready && DroneOrbit.IsMember(slot); }

    // Floatie #2 tilts to its next random angle just before the shot; the seeker tracks its nearest target all the time (and eases
    // back to straight up with none).
    void AimExtra(int index, float timeLeft, float dt)
    {
        var e = extras[index - 1];
        if (e == null) return;
        var mode = DroneSquad.Mode(index);
        if (mode == DroneMode.Alternating)
            e.AimAt(timeLeft <= AimLead ? (sweepLeft[index] ? -25f : 25f) : 0f);
        else if (mode == DroneMode.Aimed)
        {
            FloatieAim.Pick pick;
            if (FloatieAim.Nearest(e.Muzzle, FloatieTuning.SeekerRange, out pick))
            {
                Vector3 to = pick.at - e.Muzzle;
                e.AimAt(Mathf.Atan2(-to.x, to.y) * Mathf.Rad2Deg);
            }
            else e.AimAt(0f);
        }
        else e.AimAt(0f);
        e.StepAim(dt);
    }

    void RollPending()
    {
        if (pendingSet) return;
        pendingAngle = FloatieTuning.SpreadAngle(Random.value, Random.value);
        pendingSet = true;
    }

    // Running count of this battery's bullets in the air, per source floatie (FloatieBullets keeps it).
    readonly int[] liveBy = new int[DroneSquad.Capacity + 1];
    internal void NoteLive(int source, int d)
    {
        if (source >= 0 && source < liveBy.Length) liveBy[source] = Mathf.Max(0, liveBy[source] + d);
    }

    // The bullets of floatie `index` in the air now.
    public int LiveBy(int index)
    {
        if (index >= 0 && index < liveBy.Length) return liveBy[index];
        int n = 0;
        var all = FloatieBullets.All;
        for (int i = 0; i < all.Count; i++) if (all[i].Active && all[i].Owner == this && all[i].Source == index) n++;
        return n;
    }

    public Vector3 MuzzleFor(int index) => MuzzleOf(index);
    // Drone `index`'s drawing (0: the UltimateGun's barrel, the main drone); null when it has none.
    public SpriteRenderer DroneRenderer(int index) => index == 0 ? (gun != null ? gun.BarrelRenderer : null) : index > 0 && index - 1 < extras.Length && extras[index - 1] != null ? extras[index - 1].Renderer : null;
    // The main drone is the ultimate's barrel: sliding out to fire it, it is not a drone for a moment (its marks step aside).
    public bool MainDroneBusy => gun != null && gun.Busy;
    // Where drone `index`'s body is now (a hunter's bolt tests against it).
    public Vector3 BodyAt(int index) => index > 0 && index - 1 < extras.Length && extras[index - 1] != null ? extras[index - 1].transform.position : (gun != null && gun.BarrelRenderer != null ? gun.BarrelRenderer.transform.position : transform.position);
    public void PreviewDrone(int index) { previewSlot = index; previewUntil = Time.unscaledTime + .15f; }

    Vector3 MuzzleOf(int index)
    {
        if (index > 0 && extras[index - 1] != null) return extras[index - 1].Muzzle;
        if (gun != null && gun.BarrelRenderer != null)
        {
            return gun.DroneMuzzle;
        }
        return transform.position + Vector3.up * .5f;
    }

    // One shot from floatie `index` (0-based). False when no bullet was free.
    // DRONE PICKS WAVE 2: an ECHO's ghost volley is this same Fire, from the ship's nose (echoing)
    bool echoing;
    int echoLevel;
    public static int EchoVolleys;

    public bool Fire(int index)
    {
        if (index < 0 || index >= count || !DroneSquad.IsActive(index)) return false;
        RosterSprites.NoteFire(index);
        bool w2 = DroneWave2.Active;
        DroneType w2type = w2 ? DroneBuild.ActiveType(index) : DroneType.None;
        if (w2 && (w2type == DroneType.MissilePod || w2type == DroneType.ClusterSwarm)) return FirePod(index, w2type);
        Vector3 from = MuzzleOf(index);
        // a SENTRY fires from its turret; an ECHO from the ship's nose (neither turns the drone's own body)
        bool detached = false;
        SentryTurret turret = null;
        if (w2type == DroneType.Sentry && forms != null && !echoing && forms.SentryMuzzle(index, out var muzzle, out turret)) { from = muzzle; detached = true; }
        if (echoing) { from = EchoMuzzle; detached = true; }
        Vector3 heading = Vector3.up;
        var pick = default(FloatieAim.Pick);
        float angle = 0f;
        var companion = index > 0 && !detached ? extras[index - 1] : null;
        if (DroneSquad.Mode(index) == DroneMode.Alternating)
        {
            angle = sweepLeft[index] ? -25f : 25f;
            sweepLeft[index] = !sweepLeft[index];
            if (companion != null) { companion.AimAt(angle, true); from = companion.Muzzle; }
            heading = Quaternion.Euler(0f, 0f, angle) * Vector3.up;
        }
        else if (FloatieTuning.IsSeeker(index) || turret != null)
        {
            // the seeker AIMS, then fires straight: its bullet never turns after it leaves
            bool locked = FloatieAim.Nearest(from, FloatieTuning.SeekerRange, out pick);
            LastSeekerLocked = locked;
            if (locked)
            {
                // turn the floatie to face the target, then fire along that facing (the nose moves a little as it turns: twice settles it)
                for (int pass = 0; pass < 2; pass++)
                {
                    heading = pick.at - from;
                    angle = Mathf.Atan2(-heading.x, heading.y) * Mathf.Rad2Deg;
                    if (companion == null)
                    {
                        if (gun != null && !detached) { gun.AimDrone(angle); from = gun.DroneMuzzle; }
                        continue;
                    }
                    companion.AimAt(angle, true);
                    from = companion.Muzzle;
                }
                heading = pick.at - from;
            }
            else
            {
                pick = default(FloatieAim.Pick);
                if (companion != null) companion.AimAt(0f, true);
            }
        }
        // The volley (the shot atoms, ShotAtoms.cs): TWIN's bullets, each carrying PIERCE / RICOCHET / SPLIT / ARC. Level 0 of
        // every atom is the one plain bullet.
        // (PER DRONE: this floatie's own levels; only RAPID is shared by all of them)
        int twin = ShotAtoms.Level(index, ShotAtom.Twin);
        int pierce = ShotAtoms.Level(index, ShotAtom.Pierce), split = ShotAtoms.Level(index, ShotAtom.Split);
        int ricochet = ShotAtoms.Level(index, ShotAtom.Ricochet), arc = ShotAtoms.Level(index, ShotAtom.Arc);
        int n = ShotAtomTuning.TwinShots[twin];
        float[] angles = ShotAtomTuning.TwinAngles[twin], offsets = ShotAtomTuning.TwinOffsets[twin];
        // a near-straight shot leans a little with RICOCHET, so it can reach a side edge at all (not a seeker's locked one)
        float lean = 0f;
        if (ricochet > 0 && pick.lockOn == null && Mathf.Abs(angle) < ShotAtomTuning.RicochetStraightWithin)
            lean = Random.value < .5f ? ShotAtomTuning.RicochetLeanDegrees : -ShotAtomTuning.RicochetLeanDegrees;
        Vector3 side = new Vector3(heading.y, -heading.x, 0f).normalized;
        // FAIR SHARE: the volley leaves room for every other floatie that has nothing in the air (they are about to fire), but always
        // fires at least one bullet.
        int roomLeft = FloatieTuning.PoolSize - FloatieBullets.Active, waiting = 0;
        for (int d = 0; d < count; d++) if (d != index && DroneSquad.IsActive(d) && LiveBy(d) == 0) waiting++;
        n = Mathf.Min(n, Mathf.Max(1, roomLeft - waiting));
        int fired = 0;
        // DUST LEVEL-UPS (DroneBuild): BIG SHOT scales this drone's damage, CRIT triples a share of its bullets, a DEADEYE's
        // first shot at each new target always crits. All 1 / 0 / false with the flag off.
        bool build = RunLevel.Active;
        float amp = build ? DroneBuild.DamageScale(index) : 1f, bigShot = build ? DroneBuild.SizeScale(index) : 1f, critChance = build ? DroneBuild.CritChance(index) : 0f;
        bool deadeye = build && DroneBuild.DeadeyeFirstShot(index, pick.lockOn);
        // its LOOK (DroneLooks): the type draws the bolt, the muzzle and the hit cues; the sparks take its colour
        DroneType formType = build ? DroneLooks.LookOf(index) : DroneType.None;
        DroneType lookType = build ? DroneLooks.BoltLookOf(index) : DroneType.None;   // (the bolt follows the strongest shot module; the aim stays the form's)
        var look = DroneLooks.For(lookType);
        // a type with a registered row (DroneLooks.Set) draws its look; one without (the wave-2 types) draws its own bolt and colour (DroneWave2Art, below)
        bool ownLook = build && DroneLooks.Has(lookType);
        bool mastery = build && DroneLooks.IsMastery(index);
        bool hot = build && DroneLooks.HyperHeld && DroneLooks.Heat >= DroneLooks.HotFrom;
        Color shotTint = ownLook ? ShotColour(look.colour) : tint;
        for (int k = 0; k < n; k++)
        {
            var bullet = FloatieBullets.Take(true);
            if (bullet == null) break;   // at the bullet cap: the rest of the volley is not fired
            var mods = FloatieBullet.Mods.Plain;
            mods.damage = ShotAtomTuning.TwinDamage[twin];
            if (build)
            {
                mods.damage *= amp;
                if (deadeye || (critChance > 0f && Random.value < critChance)) { mods.damage *= DroneTypes.CritDamage; mods.celebrated = true; mods.crit = true; Crits++; }
                mods.look = ownLook ? lookType : DroneType.None; mods.mastery = mastery; mods.hot = hot; mods.heavy = bigShot;
            }
            mods.pierce = ShotAtomTuning.PierceThrough[pierce];
            mods.bounces = ShotAtomTuning.Bounces[ricochet];
            mods.life = ShotAtomTuning.RicochetLife[ricochet];   // 0: the plain lifetime
            mods.shards = split;
            mods.arc = arc;
            mods.source = index;
            mods.tier = GunBoltArt.Tier(index);
            mods.celebrated |= celebrationShots[index] > 0;
            mods.rapid = ShotAtoms.Level(index, ShotAtom.Rapid) > 0;
            Color boltTint = shotTint;   // (a wave-2 type's own colour, or an ECHO's ghost, replaces the look's for this bullet)
            if (w2) Wave2Mods(index, w2type, ref mods, ref boltTint);
            Vector3 h = Quaternion.Euler(0f, 0f, angles[k] + lean) * heading;
            bullet.Launch(this, ship, from + side * offsets[k], h, boltTint, pick, mods);
            if (twin > 0 && k < 2) FloatieFx.Spark(FloatieFx.Kind.Muzzle, from + side * offsets[k], h, boltTint);
            fired++;
        }
        if (fired == 0) return false;
        FloatieFx.Spark(celebrationShots[index] > 0 ? FloatieFx.Kind.UpgradeMuzzle : build ? MuzzleKind(look.muzzle) : FloatieFx.Kind.Muzzle, from, heading, shotTint);
        // HUNTER / DEADEYE: the lock-on reticle snaps onto what it fired at
        if (build && DroneLooks.For(formType).reticle && pick.lockOn != null) DroneLookFx.LockOn(pick.lockOn, DroneLooks.For(formType).colour, deadeye || formType == DroneType.Deadeye);
        if (echoing) return true;
        if (companion != null) companion.Kick();
        LastAngle[index] = angle;
        Shots[index]++;
        if (celebrationShots[index] > 0) celebrationShots[index]--;
        if (w2) Echo(index);
        return true;
    }

    // ---- DRONE PICKS WAVE 2 (DroneWave2; nothing here runs with the flag off) ----

    // The ship's nose: where an ECHO's ghost leaves.
    Vector3 EchoMuzzle
    {
        get
        {
            var hr = GetComponent<SpriteRenderer>();
            float up = hr != null && hr.sprite != null ? hr.bounds.extents.y : .5f;
            return transform.position + Vector3.up * up;
        }
    }

    // ECHO / CHRONO LOOP: every Nth volley of the squad goes again from the ship as a ghost copy.
    void Echo(int index)
    {
        if (forms == null || !forms.NoteVolley()) return;
        echoLevel = DroneForms.EchoLevel();
        echoing = true;
        try { if (Fire(index)) EchoVolleys++; }
        finally { echoing = false; }
    }

    // What a wave-2 type does to its own bullets: MAGNET's weak shot, FROST / BURN / GRAVITY's effect, an ECHO's ghost.
    void Wave2Mods(int index, DroneType t, ref FloatieBullet.Mods mods, ref Color shotTint)
    {
        int lv = DroneBuild.LevelOf(index);
        switch (t)
        {
            case DroneType.Magnet: mods.damage *= DroneWave2Tuning.MagnetShotDamage; break;
            case DroneType.FrostRounds: mods.frost = lv; break;
            case DroneType.Burn: mods.burn = lv; break;
            case DroneType.Gravity: mods.gravity = lv; break;
        }
        var own = DroneWave2Art.BulletColour(t);
        if (own.a > 0f) shotTint = own;
        if (!echoing) return;
        mods.echo = true;
        mods.damage *= DroneWave2Tuning.EchoDamage(echoLevel);
        shotTint = DroneWave2Art.Echo;
        if (!DroneWave2Tuning.EchoCarriesMods(echoLevel))
        {
            mods.pierce = 0; mods.bounces = 0; mods.shards = 0; mods.arc = 0; mods.frost = mods.burn = mods.gravity = 0; mods.life = 0f;
        }
    }

    // MISSILE POD / CLUSTER SWARM: a volley of homing micro-missiles fanned out of the pod (DroneMissiles).
    bool FirePod(int index, DroneType t)
    {
        bool cluster = t == DroneType.ClusterSwarm;
        int lv = cluster ? Mathf.Max(DroneTypes.FromOld(3), DroneBuild.PartALevel(index)) : DroneBuild.LevelOf(index);
        int l = Mathf.Clamp(lv, 1, DroneTypes.MasteryLevel);
        // THE MODULES (ModuleFit): TWIN adds missiles to the fan at a share of the blast, BIG SHOT widens the blast (and the missile). The rest
        // (AMPLIFIER, CRIT, SPLIT, ARC, the evolution's level) land with the blast: DroneMissiles -> RosterAttacks.ModHit.
        var podMods = ModuleFit.For(index);
        int own = DroneWave2Tuning.PodMissiles[l], n = own + podMods.extra;
        Vector3 from = echoing ? EchoMuzzle : MuzzleOf(index);
        int launched = 0;
        for (int k = 0; k < n; k++)
        {
            float a = n > 1 ? Mathf.Lerp(-38f, 38f, k / (float)(n - 1)) : 0f;
            Vector2 dir = Quaternion.Euler(0f, 0f, a) * Vector3.up;
            if (DroneMissiles.Launch(from, dir, ship, index, DroneWave2Tuning.MissileDamage * (k < own ? 1f : podMods.share) * (echoing ? DroneWave2Tuning.EchoDamage(echoLevel) : 1f),
                                     DroneWave2Tuning.PodBlast[l] * podMods.size, DroneWave2Tuning.PodBreaksShots(l), cluster, false, podMods.size)) launched++;
        }
        if (launched == 0) return false;
        FloatieFx.Spark(FloatieFx.Kind.Muzzle, from, Vector3.up, new Color(1f, .5f, .3f));
        if (echoing) return true;
        var companion = index > 0 ? extras[index - 1] : null;
        if (companion != null) companion.Kick();
        Shots[index]++;
        if (celebrationShots[index] > 0) celebrationShots[index]--;
        Echo(index);
        return true;
    }

    static FloatieFx.Kind MuzzleKind(MuzzleStyle m)
    {
        switch (m)
        {
            case MuzzleStyle.Fan: return FloatieFx.Kind.Fan;
            case MuzzleStyle.Flicker: return FloatieFx.Kind.Flicker;
            case MuzzleStyle.Puff: return FloatieFx.Kind.Puff;
            default: return FloatieFx.Kind.Muzzle;
        }
    }

    // A look's colour under OVERCLOCK / HYPERDRIVE's heat: the squad's sparks run hot orange as the ramp climbs.
    static Color ShotColour(Color colour)
    {
        float heat = DroneLooks.Heat;
        return heat > 0f ? Color.Lerp(colour, DroneLooks.HyperHeld ? Color.white : DroneLooks.HotOrange, heat * .6f) : colour;
    }

    public void JoinDrone(int index, Vector3 from)
    {
        Refresh();
        if (index > 0 && extras[index - 1] != null) extras[index - 1].JoinFrom(from);
        NotifyUpgrade(index);
    }

    public void NotifyUpgrade(int index)
    {
        if (index < 0 || index >= count) return;
        upgradeGlow[index] = 1.2f; celebrationShots[index] = 3; timer[index] = 0f;
    }

    void LateUpdate()
    {
        for (int i = 0; i < count; i++)
        {
            upgradeGlow[i] = Mathf.Max(0f, upgradeGlow[i] - Time.unscaledDeltaTime);
            var sr = i == 0 ? (gun != null ? gun.BarrelRenderer : null) : (extras[i - 1] != null ? extras[i - 1].Renderer : null);
            if (sr == null || (i == 0 && gun.Busy)) continue;
            Color colour = DroneSquad.IsActive(i) ? Color.Lerp(tint, DroneSquad.Colour(DroneSquad.Mode(i)), .35f) : new Color(.24f, .3f, .36f, .45f);
            // the ship's own (skinned, full-colour) drone art takes only a hint of the mode colour, so the skin reads
            if (DroneSquad.IsActive(i) && DroneArt.Has(ship, DroneArt.TierForSlot(i))) colour = Color.Lerp(Color.white, colour, ArtTint);
            // DRONE PICKS WAVE 2: a new type wears its own colour (no two read alike); a blade, a plate, a dropped sentry is drawn as that instead
            float shown = 1f;
            if (DroneWave2.Active)
            {
                var w2 = DroneBuild.ActiveType(i);
                if (DroneTypes.IsWave2(w2)) colour = Color.Lerp(Color.white, DroneWave2Art.BodyColour(w2), .7f);
                if (DroneForms.OutOfFlow(i)) shown = 0f;
            }
            // DUST LEVEL-UPS: the drone wears its TYPE's colour (its card's), hotter with OVERCLOCK's ramp (DroneLooks)
            // (a wave-2 type keeps its own colour above: DroneWave2Art draws it)
            if (RunLevel.Active && DroneSquad.IsActive(i) && DroneLooks.Has(DroneLooks.LookOf(i))) colour = LookColour(i);
            float highlight = upgradeGlow[i] > 0f ? .5f + .5f * Mathf.Sin(upgradeGlow[i] * 32f) : (previewSlot == i && Time.unscaledTime < previewUntil ? .35f : 0f);
            // a MASTERY drone breathes a little light
            if (highlight <= 0f && RunLevel.Active && DroneLooks.IsMastery(i)) highlight = .12f + .12f * Mathf.Sin(Time.time * 5f + i);
            Color c = Color.Lerp(colour, Color.white, highlight);
            if (RosterSprites.Wears(i)) c = Color.Lerp(Color.white, c, .12f);   // the roster art has its own colours
            sr.color = new Color(c.r, c.g, c.b, c.a * shown);   // full colour at every angle of the orbit: a drone never dims or fades
            if (RunLevel.Active) RosterSprites.SetCharge(i, 1f - Mathf.Clamp01(timer[i] / Mathf.Max(.05f, Cooldown(i))));
            if (i == 0 && gun != null) gun.DroneTint = sr.color;
        }
    }

    public const float LookTint = .7f, LookArtTint = .5f, HeatTint = .65f;
    public const float EmberEvery = .09f;
    float emberClock;

    // Drone `i`'s body colour with dust level-ups on: its type's colour (a plain drawing takes most of it, the ship's own drone art half),
    // run toward hot orange (HYPERDRIVE: white) by the ramp, the squad-wide perk the whole squad shows.
    Color LookColour(int i)
    {
        Color look = DroneLooks.ColourOf(DroneLooks.LookOf(i));
        bool art = DroneArt.Has(ship, DroneArt.TierForSlot(i));
        Color c = art ? Color.Lerp(Color.white, look, LookArtTint) : Color.Lerp(tint, look, LookTint);
        float heat = DroneLooks.Heat;
        if (heat > 0f) c = Color.Lerp(c, DroneLooks.HyperHeld ? new Color(1f, .97f, .85f) : DroneLooks.HotOrange, heat * HeatTint);
        return c;
    }

    // OVERCLOCK / HYPERDRIVE past half heat: embers lift off the drones (one at a time, round the squad).
    void Embers(float dt)
    {
        float heat = DroneLooks.Heat;
        if (heat < .4f || dt <= 0f) { emberClock = 0f; return; }
        emberClock += dt * heat;
        if (emberClock < EmberEvery) return;
        emberClock = 0f;
        int i = roundRobinEmber = (roundRobinEmber + 1) % Mathf.Max(1, count);
        if (!DroneSquad.IsActive(i)) return;
        Vector3 at = BodyAt(i) + new Vector3(Random.Range(-.12f, .12f), -.05f, 0f);
        FloatieFx.Ember(at, DroneLooks.HyperHeld ? Color.white : Color.Lerp(DroneLooks.HotOrange, Color.white, Random.value * .5f));
    }
    int roundRobinEmber;

    // World boxes of the extra floaties' resting places (HeartOrbit hurries past them like the main floatie's); the count.
    public int ExtraRestBounds(Bounds[] into)
    {
        int n = 0;
        for (int i = 0; i < extras.Length && n < into.Length; i++)
            if (extras[i] != null && extras[i].gameObject.activeSelf) into[n++] = extras[i].WorldRestEnvelope();
        return n;
    }
}
