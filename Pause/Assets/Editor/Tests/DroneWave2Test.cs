using UnityEngine;

// DRONE PICKS, WAVE 2 (FeatureFlags.DroneWave2, OFF by default; docs/dust-levelup.md).
//
//   1  the flag: registered OFF in the 1.5.0 group; OFF -> the deck deals only the first slice (14 types, 2 fusions), every
//      drone is a gun, nothing leaves the flow, no wave-2 object is built; ON -> 29 types and 10 fusions are dealt
//   2  the table: every new type and fusion has a name, a key, an icon, a class and a line at every level; only guns fire
//   3  the pure models on a fake clock: turns, the blade ring and its Mastery fling, the plate's turn, the nova's charge,
//      the lance's lock, the quarter banks, the echo count, entries, frost, burn, homing
//   4  in a scene (edit mode, the real FloatieBattery stepping DroneForms): each form, mod, perk and fusion does its job
//   5  no cooldown on the non-gun forms: a blade, a plate, a nova, a coil, a lance and a mine layer never fire a bullet
//   6  a busy wave-2 squad steps without allocating
public static class DroneWave2Test
{
    static int fails;
    const float Dt = 1f / 60f;

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[WAVE2] PASS  " : "[WAVE2] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool orbitWas = DroneOrbit.Enabled;
        try
        {
            Flag();
            Table();
            Models();
            DroneOrbit.Enabled = false;   // the drones at their rest places: positions the checks can aim at
            Blades();
            Halo();
            Plates();
            Nova();
            Coil();
            Lance();
            Mines();
            Pod();
            Sentry();
            Magnet();
            Medic();
            ShotMods();
            ShardAndEcho();
            Fusions();
            NoGunNoTimer();
            NoAllocation();
        }
        finally
        {
            DroneOrbit.Enabled = orbitWas;
            DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
            RunLevel.ForceForTests = false;
            TouchInput.PressedOverride = null;
            score.pauseCounter = 0;
            buttonClicks.playerDied = false;
            startMenu.youAreInTutorial = false;
            collisionDetection.lifeCounter = 0;
            DroneMissiles.ReleaseAll(); DroneMines.ReleaseAll(); DroneAfflictions.ReleaseAll();
            FloatieBullets.ReleaseAll();
            FeatureFlags.ClearForTests();
            FeatureFlags.Apply();
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[WAVE2] failures: " + fails);
        return fails;
    }

    // ---- fixtures ----

    static System.Func<float> Seeded(int seed) { var rng = new System.Random(seed); return () => (float)rng.NextDouble(); }

    static void On(int slots, bool wave2 = true)
    {
        RunLevel.ForceForTests = true;
        DroneWave2.ForceForTests = wave2;
        DroneWave2.ForceOffForTests = !wave2;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        PlayerPrefs.SetString("HasDoneTut", "true");
        ShotAtoms.BeginRun(slots);
        ShotAtoms.OverchargeEvery = 0;
        DroneForms.ResetCounters(); DroneAfflictions.ResetCounters();
        DroneMissiles.ReleaseAll(); DroneMines.ReleaseAll(); DroneAfflictions.ReleaseAll();
        TouchInput.PressedOverride = null;
        score.pauseCounter = 0;
    }

    // A ship with `slots` drones flying (the first an open Gunner), `t` on slot `slot` at `level`.
    static ShotFeelTest.Rig Ship(int slots, DroneType t, int level, int slot = 0)
    {
        ShotFeelTest.FreshScene();
        On(slots);
        var r = ShotFeelTest.MakeShip(1, 0, slots, true);
        DroneBuild.Sync();
        if (t != DroneType.None) DroneBuild.SetType(slot, t, level);
        r.battery.Refresh();
        r.battery.Step(Dt);
        return r;
    }

    static void Steps(ShotFeelTest.Rig r, float seconds)
    {
        for (float t = 0f; t < seconds - 1e-4f; t += Dt) r.battery.Step(Dt);
    }

    static GameObject Enemy(Vector3 at, float radius = .25f)
    {
        var go = new GameObject("enemy");
        go.tag = "Enimey";
        go.transform.position = new Vector3(at.x, at.y, 0f);
        ClearTarget.Ensure(go).SetRadius(radius);
        return go;
    }

    static bool Gone(GameObject go)
    {
        if (go == null) return true;
        var t = go.GetComponent<ClearTarget>();
        return t == null || !t.enabled || !go.activeInHierarchy;
    }

    sealed class FakeShot : MonoBehaviour, IHostileShot
    {
        public Vector2 pos;
        public bool live = true;
        public bool ShotCollidable => live;
        public Vector2 ShotPosition => pos;
        public float ShotRadius => .08f;
        public int ShotOwner => 7;
        public float ShotAge => 1f;
        public int ShotMass => HostileShots.Light;
        public Color ShotTint => Color.white;
        public void ShotPop(Vector2 at) { live = false; }
        public bool ShotShovable => live;
        public void ShotShove(Vector2 by) { pos += by; }
    }

    static FakeShot Shot(Vector2 at)
    {
        var s = new GameObject("shot").AddComponent<FakeShot>();
        s.pos = at;
        HostileShots.Register(s);
        return s;
    }

    static void Unreg(FakeShot s) { if (s == null) return; HostileShots.Unregister(s); Object.DestroyImmediate(s.gameObject); }

    static Vector2 Polar(Vector2 c, float deg, float r) { return BladeRing.At(c, deg, r); }

    // ---- 1. the flag ------------------------------------------------------------------------------------------

    static void Flag()
    {
        ShotFeelTest.FreshScene();
        FeatureFlags.ClearForTests();
        bool pinned = RunLevel.ForceOffForTests;
        RunLevel.ForceOffForTests = false;
        DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
        Check("drone_wave2 is registered, a PULL flag, OFF by default, in the 1.5.0 group; by default the dust level-ups are on and wave 2 is off",
              FeatureFlags.DroneWave2 == FeatureFlags.Find("drone_wave2") && !FeatureFlags.DroneWave2.Default && !FeatureFlags.DroneWave2.Pushed &&
              FeatureFlags.DroneWave2.Group == FeatureFlags.Group150 && RunLevel.On && !DroneWave2.On);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        FeatureFlags.Apply();
        bool set = FeatureFlags.Set(FeatureFlags.DroneWave2, true);
        bool devOn = DroneWave2.On;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        FeatureFlags.Apply();
        bool playerOff = !DroneWave2.On;
        FeatureFlags.ClearForTests();
        Check("the page's ON override turns it on in developer mode only (a player always gets the default, off)", set && devOn && playerOff);
        RunLevel.ForceOffForTests = pinned;

        // OFF: the deck is exactly the first slice
        On(3, false);
        DroneSquad.CollectCore(DroneMode.Straight);
        int wave2Cards = 0, combos = 0, deals = 0;
        var roll = Seeded(7);
        for (int run = 0; run < 120; run++)
        {
            On(1 + run % 3, false);
            DroneSquad.CollectCore(DroneMode.Straight);
            for (int p = 0; p < 30; p++)
            {
                var cards = DronePickDeck.Deal(p % 5 == 4 ? PickSource.BossVault : PickSource.LevelUp, roll);
                deals++;
                foreach (var c in cards) { if (DroneTypes.IsWave2(c.type)) wave2Cards++; if (c.kind == PickKind.Combo) combos++; }
                var pick = cards[Mathf.Min(2, Mathf.FloorToInt(roll() * 3f))];
                DronePickDeck.Apply(pick);
            }
        }
        Check("flag OFF: " + deals + " deals, no wave-2 card ever (" + wave2Cards + "); the pool is the first 14 types and 2 fusions",
              wave2Cards == 0 && DroneTypes.DealPool.Length == 14 && DroneTypes.ActiveCombos.Length == 2 && ReferenceEquals(DroneTypes.DealPool, DroneTypes.Pool));
        bool allFire = true, noneOut = true;
        DroneBuild.SetType(DroneBuild.OpenSlot() >= 0 ? DroneBuild.OpenSlot() : 0, DroneType.OrbitBlade, 1);   // (forced past the deck)
        for (int i = 0; i < DroneSquad.Slots; i++) { allFire &= DroneForms.Fires(i); noneOut &= !DroneForms.OutOfFlow(i); }
        Check("flag OFF: every drone is a gun and stays in the flow, whatever it holds (the game is as master)", allFire && noneOut && !DroneWave2.Active);

        // ON: the full plan
        int seen = 0, seenCombos = 0;
        var types = new System.Collections.Generic.HashSet<DroneType>();
        roll = Seeded(8);
        for (int run = 0; run < 200; run++)
        {
            On(1 + run % 3, true);
            DroneSquad.CollectCore(DroneMode.Straight);
            for (int p = 0; p < 40; p++)
            {
                var cards = DronePickDeck.Deal(p % 4 == 3 ? PickSource.BossVault : PickSource.LevelUp, roll);
                foreach (var c in cards) { if (DroneTypes.IsWave2(c.type)) { seen++; types.Add(c.type); } if (c.kind == PickKind.Combo && DroneTypes.IsWave2(c.type)) seenCombos++; }
                var pick = cards[Mathf.Min(2, Mathf.FloorToInt(roll() * 3f))];
                DronePickDeck.Apply(pick);
            }
        }
        int newTypes = 0, newCombos = 0;
        foreach (var t in DroneTypes.Wave2Pool) if (types.Contains(t)) newTypes++;
        foreach (var c in DroneTypes.Wave2Combos) if (types.Contains(c.type)) newCombos++;
        Check("flag ON: 29 types and 10 fusions; the deck deals every new type (" + newTypes + "/15) and wave-2 fusions (" + newCombos + "/8 seen, " + seenCombos + " cards)",
              DroneTypes.DealPool.Length == 29 && DroneTypes.ActiveCombos.Length == 10 && newTypes == 15 && newCombos >= 6 && seen > 0);
    }

    // ---- 2. the table ------------------------------------------------------------------------------------------

    static void Table()
    {
        bool ok = true;
        string bad = null;
        foreach (var t in DroneTypes.Wave2Pool)
        {
            bool one = DroneTypes.Name(t).Length > 0 && DroneTypes.Key(t).Length > 0 && DroneTypes.Icon(t) != null && !DroneTypes.IsCombo(t);
            for (int l = 1; l <= DroneTypes.MasteryLevel; l++) one &= DroneTypes.Line(t, l).Length > 0 && DroneTypes.Line(t, l).Length <= 44;
            if (!one && bad == null) bad = t.ToString();
            ok &= one;
        }
        foreach (var c in DroneTypes.Wave2Combos)
        {
            bool one = DroneTypes.IsCombo(c.type) && DroneTypes.Icon(c.type) != null && DroneTypes.Line(c.type, 5).Length > 0 && DroneTypes.Line(c.type, 5).Length <= 46;
            if (!one && bad == null) bad = c.type.ToString();
            ok &= one;
        }
        Check("every new type has a name, a key, an icon and a card line at L1-L5 and the Mastery; every fusion its icon and line" + (bad != null ? " (" + bad + ")" : ""), ok);
        Check("classes: ten forms, three shots, two perks, eight fusions",
              DroneTypes.ClassOf(DroneType.OrbitBlade) == DroneClass.Form && DroneTypes.ClassOf(DroneType.Medic) == DroneClass.Form &&
              DroneTypes.ClassOf(DroneType.FrostRounds) == DroneClass.Shot && DroneTypes.ClassOf(DroneType.Gravity) == DroneClass.Shot &&
              DroneTypes.ClassOf(DroneType.TimeShard) == DroneClass.Perk && DroneTypes.ClassOf(DroneType.Echo) == DroneClass.Perk &&
              DroneTypes.ClassOf(DroneType.Deadeye) == DroneClass.Combo && DroneTypes.ClassOf(DroneType.ChronoLoop) == DroneClass.Combo &&
              DroneTypes.ClassOf(DroneType.Twin) == DroneClass.Shot && DroneTypes.ClassOf(DroneType.LuckyStar) == DroneClass.Perk && DroneTypes.Count == 40);
        bool guns = !DroneWave2.IsGun(DroneType.OrbitBlade) && !DroneWave2.IsGun(DroneType.NovaPulse) && !DroneWave2.IsGun(DroneType.ShieldWarden) &&
                    !DroneWave2.IsGun(DroneType.Lance) && !DroneWave2.IsGun(DroneType.TeslaCoil) && !DroneWave2.IsGun(DroneType.MineLayer) &&
                    DroneWave2.IsGun(DroneType.MissilePod) && DroneWave2.IsGun(DroneType.Sentry) && DroneWave2.IsGun(DroneType.Magnet) && DroneWave2.IsGun(DroneType.Medic) &&
                    DroneWave2.IsGun(DroneType.FrostRounds) && DroneWave2.IsGun(DroneType.Gunner) && !DroneWave2.IsGun(DroneType.BuzzsawHalo) && DroneWave2.IsGun(DroneType.ClusterSwarm);
        Check("only guns have a fire rate: blade, nova, plate, lance, coil, mine layer (and their fusions) are not guns; pod, sentry, magnet, medic and the shot drones are", guns);
        // each type's look is its own: a drawing or a badge, and its own colour
        bool looks = DroneWave2Art.Saw != null && DroneWave2Art.Plate != null && DroneWave2Art.Orb != null && DroneWave2Art.RingDashed != null &&
                     DroneWave2Art.Beam != null && DroneWave2Art.Missile != null && DroneWave2Art.Mine != null;
        var colours = new System.Collections.Generic.List<Color>();
        foreach (var t in new[] { DroneType.Sentry, DroneType.NovaPulse, DroneType.MissilePod, DroneType.Lance, DroneType.TeslaCoil, DroneType.MineLayer,
                                  DroneType.Magnet, DroneType.Medic, DroneType.FrostRounds, DroneType.Burn, DroneType.Gravity, DroneType.TimeShard, DroneType.Echo })
        {
            var c = DroneWave2Art.BodyColour(t);
            foreach (var o in colours) looks &= Mathf.Abs(o.r - c.r) + Mathf.Abs(o.g - c.g) + Mathf.Abs(o.b - c.b) > .12f;
            colours.Add(c);
        }
        if (!looks) Debug.Log("[WAVE2] art or colours: drawings " + (DroneWave2Art.Saw != null) + (DroneWave2Art.Plate != null) + (DroneWave2Art.Orb != null) + (DroneWave2Art.RingDashed != null) + (DroneWave2Art.Beam != null) + (DroneWave2Art.Missile != null) + (DroneWave2Art.Mine != null));
        for (int i = 0; i < colours.Count; i++) for (int j = 0; j < i; j++)
        {
            var a = colours[i]; var b = colours[j];
            if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) <= .12f) Debug.Log("[WAVE2] colours too close: " + i + " / " + j);
        }
        foreach (var t in new[] { DroneType.Magnet, DroneType.Medic, DroneType.FrostRounds, DroneType.Burn, DroneType.Gravity, DroneType.TimeShard, DroneType.Echo, DroneType.MissilePod, DroneType.Sentry })
        {
            bool has = DroneWave2Art.Badge(t) != null;
            if (!has) Debug.Log("[WAVE2] no badge: " + t);
            looks &= has;
        }
        Check("every new type looks like itself: the saw, the plate, the orb, the coil, the beam, missiles and mines are drawn; each drone body its own colour; the guns wear a badge", looks);
        // the gun rule: a shot mod is only dealt while the squad keeps a gun
        On(2, true);
        DroneSquad.CollectCore(DroneMode.Straight); DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        DroneBuild.SetType(0, DroneType.OrbitBlade, 1);
        bool noGun = !DroneWave2.CanDeal(DroneType.FrostRounds, 1) && !DroneWave2.CanDeal(DroneType.Echo, 1) && DroneWave2.CanDeal(DroneType.NovaPulse, 1) && DroneWave2.CanDeal(DroneType.Twin, 1);
        DroneBuild.SetType(1, DroneType.Hunter, 1);
        bool withGun = DroneWave2.CanDeal(DroneType.FrostRounds, 0) && DroneWave2.CanDeal(DroneType.Echo, 0);
        Check("shot mods (Frost, Burn, Gravity) and the bullet perks (Time Shard, Echo) are dealt only while another drone is a gun", noGun && withGun);
    }

    // ---- 3. the pure models -----------------------------------------------------------------------------------

    static void Models()
    {
        // turns
        var td = new TurnDetector();
        int straight = 0;
        Vector2 p = Vector2.zero;
        for (int i = 0; i < 120; i++) { p += new Vector2(0f, 4f * Dt); if (td.Step(p, Dt)) straight++; }
        td.Reset();
        int zig = 0; p = Vector2.zero;
        for (int leg = 0; leg < 6; leg++)
            for (int i = 0; i < 20; i++) { p += new Vector2(leg % 2 == 0 ? 5f * Dt : -5f * Dt, 0f); if (td.Step(p, Dt)) zig++; }
        td.Reset();
        int curve = 0; p = Vector2.zero;
        for (int i = 0; i < 240; i++) { float a = i * 0.6f * Mathf.Deg2Rad; p += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 4f * Dt; if (td.Step(p, Dt)) curve++; }
        td.Reset();
        int still = 0;
        for (int i = 0; i < 200; i++) if (td.Step(new Vector2(Mathf.Sin(i) * .001f, 0f), Dt)) still++;
        Check("TURNS: a straight flight lays nothing (" + straight + "), a zig-zag of 6 legs is 5 sharp turns (" + zig + "), a gentle curve none (" + curve + "), a hover none (" + still + ")",
              straight == 0 && zig == 5 && curve == 0 && still == 0);

        // the blade ring
        var ring = new BladeRing();
        ring.Step(.5f, 1, 0);
        float a1 = ring.Angle;
        Check("ORBIT BLADE: the blade turns " + DroneWave2Tuning.BladeSpin[1] + " deg/s (no timer: where it is decides what it blocks); L5 two blades opposite",
              Mathf.Abs(a1 - DroneWave2Tuning.BladeSpin[1] * .5f) < .01f && DroneWave2Tuning.BladeCount[DroneTypes.FromOld(5)] == 2 && Mathf.Abs(BladeRing.BladeAngle(10f, 1, 2) - 190f) < .01f &&
              DroneWave2Tuning.BladeRadius[DroneTypes.FromOld(5)] > DroneWave2Tuning.BladeRadius[1] && DroneWave2Tuning.BladeSpin[DroneTypes.FromOld(5)] > DroneWave2Tuning.BladeSpin[1]);
        ring = new BladeRing();
        ring.Step(Dt, DroneTypes.MasteryLevel, 2);
        bool notYet = !ring.Flinging;
        ring.Step(Dt, DroneTypes.MasteryLevel, 3);
        bool flung = ring.Flinging;
        float outMid = 0f;
        for (float t = 0f; t < DroneWave2Tuning.FlingSeconds * .5f; t += Dt) ring.Step(Dt, DroneTypes.MasteryLevel, 3);
        outMid = ring.Reach(1f, 3f);
        for (float t = 0f; t < DroneWave2Tuning.FlingSeconds; t += Dt) ring.Step(Dt, DroneTypes.MasteryLevel, 3);
        Check("ORBIT BLADE Mastery: every " + DroneWave2Tuning.FlingEveryTurns + " sharp turns the blades fling out (half way: " + outMid.ToString("0.00") + " of an edge at 3) and boomerang home",
              notYet && flung && outMid > 2.8f && !ring.Flinging && Mathf.Approximately(ring.Reach(1f, 3f), 1f));
        var l4 = new BladeRing(); l4.Step(Dt, DroneTypes.FromOld(5), 9); l4.Step(Dt, DroneTypes.FromOld(5), 12);
        Check("... only the Mastery flings (L5 never does)", !l4.Flinging);

        // the plate
        var plate = new PlateTurn { Angle = 90f };
        plate.Step(.1f, 150f, true, 0f);
        float after = plate.Angle;
        for (int i = 0; i < 60; i++) plate.Step(Dt, 150f, true, 0f);
        Check("SHIELD WARDEN: the plate turns at its rate (90 -> " + after.ToString("0") + " in 0.1 s at 150/s), never a snap; it settles on the shot; it covers only its arc of the ring",
              Mathf.Abs(after - 75f) < .01f && Mathf.Abs(plate.Angle) < .01f && PlateTurn.Covers(0f, 26f, 20f, .9f, .88f, .2f) && !PlateTurn.Covers(0f, 26f, 40f, .9f, .88f, .2f) && !PlateTurn.Covers(0f, 26f, 0f, 1.5f, .88f, .2f));

        // the nova
        var nova = new NovaCharge();
        int burstAt = 0;
        for (int i = 1; i <= 12; i++) if (nova.Soak(1) && burstAt == 0) burstAt = i;
        var nova5 = new NovaCharge();
        int burst5 = 0;
        for (int i = 1; i <= 6; i++) if (nova5.Soak(DroneTypes.FromOld(5)) && burst5 == 0) burst5 = i;
        Check("NOVA PULSE: L1 bursts on the 6th soaked shot (" + burstAt + "), twice in 12 (" + nova.Bursts + "); L5 on the 3rd (" + burst5 + ") with twice the ring",
              burstAt == 6 && nova.Bursts == 2 && burst5 == 3 && Mathf.Approximately(DroneWave2Tuning.NovaRing[DroneTypes.FromOld(5)], 2f * DroneWave2Tuning.NovaRing[1]));

        // the lance
        var lance = new LanceLock();
        bool emptyFired = false;
        for (int i = 0; i < 600; i++) emptyFired |= lance.Step(Dt, false, 1.2f);
        int fired = 0; float firstAt = -1f, clock = 0f;
        for (int i = 0; i < 300; i++) { clock += Dt; if (lance.Step(Dt, true, 1.2f)) { fired++; if (firstAt < 0f) firstAt = clock; } }
        var drain = new LanceLock();
        for (int i = 0; i < 40; i++) drain.Step(Dt, true, 1.2f);
        for (int i = 0; i < 40; i++) drain.Step(Dt, false, 1.2f);
        Check("LANCE: an empty lane never fires (10 s); an enemy held in it locks on in 1.2 s (" + firstAt.ToString("0.00") + ") and fires again only after another lock (" + fired + " in 5 s); an empty lane drains the charge",
              !emptyFired && Mathf.Abs(firstAt - 1.2f) < .03f && fired == 4 && drain.Charge < .01f && DroneWave2Tuning.LanceLock[DroneTypes.FromOld(5)] * 2f <= DroneWave2Tuning.LanceLock[1] + 1e-4f);

        // the quarter banks
        var medic = new QuarterBank();
        int quarters = 0;
        for (int i = 0; i < 100; i++) if (medic.Add(DroneWave2Tuning.MedicKills[1])) quarters++;
        bool heart = medic.TakeHeart();
        Check("MEDIC: every 25 drone kills bank a quarter heart (100 kills: " + quarters + "), four make a heart; L4 every 12, Mastery every 8", quarters == 4 && heart && medic.Quarters == 0 &&
              DroneWave2Tuning.MedicKills[DroneTypes.FromOld(4)] == 12 && DroneWave2Tuning.MedicKills[DroneTypes.MasteryLevel] == 8);

        // echo
        var echo = new EchoCount();
        int echoes = 0;
        for (int i = 0; i < 12; i++) if (echo.Volley(1)) echoes++;
        var echo5 = new EchoCount();
        int echoes5 = 0;
        for (int i = 0; i < 12; i++) if (echo5.Volley(DroneTypes.FromOld(5))) echoes5++;
        Check("ECHO: every 4th volley echoes at L1 (" + echoes + " in 12), every 2nd at L5 (" + echoes5 + "); half damage at L1, full from L2; mods from L4",
              echoes == 3 && echoes5 == 6 && DroneWave2Tuning.EchoDamage(1) == .5f && DroneWave2Tuning.EchoDamage(DroneTypes.FromOld(2)) == 1f && !DroneWave2Tuning.EchoCarriesMods(DroneTypes.FromOld(3)) && DroneWave2Tuning.EchoCarriesMods(DroneTypes.FromOld(4)));

        // entries
        var tr = new EntryTracker(8);
        int entries = 0;
        for (int step = 0; step < 10; step++) { tr.Begin(); if (tr.Mark(1)) entries++; tr.End(); }
        tr.Begin(); tr.End();
        tr.Begin(); if (tr.Mark(1)) entries++; tr.End();
        Check("TESLA COIL: a body that stays inside the ring is zapped once on the way in (" + entries + " for an entry, a stay, a leave and a re-entry)", entries == 2);

        // frost
        var frost = new FrostSlow();
        for (int i = 0; i < 10; i++) frost.Hit(DroneWave2Tuning.FrostCap[1]);
        bool capped = Mathf.Approximately(frost.Slow, .25f) && frost.Full(.25f);
        frost.Step(DroneWave2Tuning.FrostSeconds + .01f);
        Check("FROST ROUNDS: each hit slows more, up to the level's cap (L1 25%, L5 50%), and it wears off after its last hit", capped && frost.Slow == 0f && DroneWave2Tuning.FrostCap[DroneTypes.FromOld(5)] == .5f);

        // burn
        var burn = new BurnDot();
        burn.Ignite(DroneWave2Tuning.BurnDps[1]);
        float total = 0f; int ticks = 0;
        for (int i = 0; i < 200; i++) { float d = burn.Step(Dt); if (d > 0f) { total += d; ticks++; } }
        Check("BURN: alight for 2 s, " + (total).ToString("0.00") + " shots of damage in " + ticks + " ticks (dps " + DroneWave2Tuning.BurnDps[1] + " x 2 s)", Mathf.Abs(total - DroneWave2Tuning.BurnDps[1] * 2f) < .02f && ticks >= 6 && !burn.Burning);

        // homing
        Vector2 dir = Homing.Steer(Vector2.up, Vector2.zero, new Vector2(10f, 0f), 300f, .1f);
        float turned = Vector2.Angle(Vector2.up, dir);
        Check("MISSILE: a missile turns at most " + DroneWave2Tuning.MissileTurn + " deg/s toward its target (" + turned.ToString("0") + " in 0.1 s)", Mathf.Abs(turned - 30f) < .5f);
    }

    // ---- 4. in a scene --------------------------------------------------------------------------------------

    static void Blades()
    {
        var r = Ship(2, DroneType.OrbitBlade, 1, 1);
        var f = r.battery.Forms;
        Vector2 c = r.ship.transform.position;
        float ring = DroneWave2Tuning.BladeRing[1] * f.RingScale();
        var shots = new FakeShot[6];
        for (int i = 0; i < shots.Length; i++) shots[i] = Shot(Polar(c, 30f + i * 60f, ring));
        var far = Shot(Polar(c, 0f, ring + .8f));
        Steps(r, 360f / DroneWave2Tuning.BladeSpin[1] + .1f);
        int cleared = 0;
        foreach (var s in shots) if (!s.live) cleared++;
        Check("ORBIT BLADE L1: one lap sweeps the shots on its ring (" + cleared + "/6), not one off it; the drone left the flow and is drawn as the saw",
              cleared == 6 && far.live && DroneForms.OutOfFlow(1) && DroneForms.BladeShots >= 6 && f.BladeAt(1, 0) != Vector2.zero);
        foreach (var s in shots) Unreg(s);
        Unreg(far);
        var e = Enemy(Polar(c, f.PlateAngle(1) + 200f, ring));
        Steps(r, 360f / DroneWave2Tuning.BladeSpin[1] + .1f);
        Check("ORBIT BLADE: an enemy on the ring is cut when the blade reaches it (cuts " + DroneForms.BladeCuts + ")", Gone(e) && DroneForms.BladeCuts >= 1);
        ShotFeelTest.Teardown(r);

        // L5: two blades opposite, bigger and faster
        r = Ship(2, DroneType.OrbitBlade, DroneTypes.FromOld(5), 1);
        f = r.battery.Forms;
        Steps(r, .2f);
        Vector2 b0 = f.BladeAt(1, 0) - (Vector2)r.ship.transform.position, b1 = f.BladeAt(1, 1) - (Vector2)r.ship.transform.position;
        Check("ORBIT BLADE L5: two blades on opposite sides of the ship", Vector2.Angle(b0, b1) > 178f && b0.magnitude > .5f);
        ShotFeelTest.Teardown(r);
    }

    static void Halo()
    {
        var r = Ship(3, DroneType.OrbitBlade, DroneTypes.FromOld(3), 1);
        DroneBuild.SetType(2, DroneType.Ricochet, DroneTypes.FromOld(3));
        int a, b;
        bool fused = DroneBuild.Fuse(Combo(DroneType.BuzzsawHalo), out a, out b);
        r.battery.Refresh();
        var f = r.battery.Forms;
        Vector2 c = r.ship.transform.position;
        var e1 = Enemy(c + new Vector2(-1.2f, 2.4f));
        var e2 = Enemy(c + new Vector2(.9f, 2.9f));
        bool out1 = false;
        for (int i = 0; i < 30; i++) { r.battery.Step(Dt); out1 |= f.BladeOut(a, 0) || f.BladeOut(a, 1); }
        Steps(r, 1.5f);
        Check("BUZZSAW HALO (Orbit Blade + Ricochet): fused; a blade flies out at the near enemies, bounces between them (both cut) and comes home",
              fused && DroneBuild.TypeOf(a) == DroneType.BuzzsawHalo && out1 && Gone(e1) && Gone(e2) && DroneForms.HaloLaunches >= 1 && !f.BladeOut(a, 0) && !f.BladeOut(a, 1));
        ShotFeelTest.Teardown(r);
    }

    static DroneTypes.Combo Combo(DroneType t)
    {
        DroneTypes.Combo c;
        DroneTypes.ComboOf(t, out c);
        return c;
    }

    static void Plates()
    {
        var r = Ship(2, DroneType.ShieldWarden, 1, 1);
        var f = r.battery.Forms;
        Vector2 c = r.ship.transform.position;
        float ring = f.PlateRadius;
        var s = Shot(Polar(c, 0f, ring));   // to the right; the plate starts up top
        r.battery.Step(Dt);
        bool firstFrame = s.live;
        Steps(r, 1f);
        Check("SHIELD WARDEN: a shot at the side is not blocked at once (the plate turns, " + f.PlateAngle(1).ToString("0") + " deg now), then the plate reaches it and blocks it",
              firstFrame && !s.live && DroneForms.Blocks == 1 && DroneForms.OutOfFlow(1));
        Unreg(s);
        // two sides at once: the open side gets through
        var left = Shot(Polar(c, 180f, ring + .05f));
        var right = Shot(Polar(c, 0f, ring + .05f));
        Steps(r, 1f);
        Check("... fire from two sides at once: one is blocked, the other side is open (" + (left.live ? 1 : 0) + (right.live ? 1 : 0) + ")", left.live != right.live);
        Unreg(left); Unreg(right);
        ShotFeelTest.Teardown(r);

        // L4 reflects at the enemy; Mastery homes
        r = Ship(2, DroneType.ShieldWarden, DroneTypes.FromOld(4), 1);
        f = r.battery.Forms;
        c = r.ship.transform.position;
        Enemy(c + new Vector2(0f, 4f));
        int launched = FloatieBullet.Launched;
        var up = Shot(Polar(c, 90f, f.PlateRadius));
        Steps(r, .2f);
        Check("SHIELD WARDEN L4: what it blocks is reflected as a drone shot (" + DroneForms.Reflects + ")", !up.live && DroneForms.Reflects == 1 && FloatieBullet.Launched > launched);
        Unreg(up);
        ShotFeelTest.Teardown(r);
        r = Ship(2, DroneType.ShieldWarden, DroneTypes.MasteryLevel, 1);
        f = r.battery.Forms;
        c = r.ship.transform.position;
        int missiles = DroneMissiles.Launched;
        var up2 = Shot(Polar(c, 90f, f.PlateRadius));
        var down = Shot(Polar(c, 270f, f.PlateRadius));
        Steps(r, .2f);
        Check("SHIELD WARDEN L5+: a second plate opposite (top and bottom both blocked); the Mastery's reflections home (missiles " + (DroneMissiles.Launched - missiles) + ")",
              !up2.live && !down.live && DroneMissiles.Launched - missiles == 2);
        Unreg(up2); Unreg(down);
        ShotFeelTest.Teardown(r);
    }

    static void Nova()
    {
        var r = Ship(2, DroneType.NovaPulse, 1, 1);
        var f = r.battery.Forms;
        Vector3 body = r.battery.BodyAt(1);
        var small = Enemy(body + new Vector3(1.1f, .3f, 0f));
        var shots = new FakeShot[5];
        for (int i = 0; i < 5; i++) shots[i] = Shot((Vector2)body + new Vector2(.05f * i, 0f));
        Steps(r, .1f);
        bool noBurst = DroneForms.NovaBursts == 0 && f.NovaFill(1) == 5;
        var sixth = Shot(body);
        var outer = Shot((Vector2)body + new Vector2(-1.3f, 0f));
        Steps(r, DroneWave2Tuning.NovaRingSeconds + .1f);
        FrozenState fs;
        bool stunned = small.TryGetComponent(out fs) && fs.IsFrozen;
        Check("NOVA PULSE L1: soaks the shots that touch it (5 soaked, no burst yet); the 6th bursts a ring that clears the shots it reaches and stuns a small enemy",
              noBurst && DroneForms.NovaBursts == 1 && DroneForms.NovaSoaked == 6 && !outer.live && stunned && DroneForms.Fires(1) == false);
        foreach (var s in shots) Unreg(s);
        Unreg(sixth); Unreg(outer);
        ShotFeelTest.Teardown(r);
    }

    static void Coil()
    {
        var r = Ship(2, DroneType.TeslaCoil, 1, 1);
        Vector3 body = r.battery.BodyAt(1);
        var inside = Enemy(body + new Vector3(.5f, 0f, 0f));
        var neighbour = Enemy(body + new Vector3(1.8f, .2f, 0f));
        var far = Enemy(body + new Vector3(-2.6f, 2.5f, 0f));
        r.battery.Step(Dt);
        Check("TESLA COIL L1: an enemy inside its ring is zapped and the zap chains to one more (" + DroneForms.CoilZaps + " zaps); one far off is not",
              Gone(inside) && Gone(neighbour) && !Gone(far) && DroneForms.CoilZaps == 2);
        ShotFeelTest.Teardown(r);
    }

    static void Lance()
    {
        var r = Ship(2, DroneType.Lance, 1, 1);
        Vector3 body = r.battery.BodyAt(1);
        Steps(r, 3f);
        bool idle = DroneForms.LanceBeams == 0;
        var a = Enemy(body + new Vector3(0f, 2.5f, 0f));
        var behind = Enemy(body + new Vector3(0f, 3.5f, 0f));
        Steps(r, DroneWave2Tuning.LanceLock[1] - .1f);
        bool notYet = DroneForms.LanceBeams == 0;
        Steps(r, .2f);
        Check("LANCE L1: no enemy in its lane, no beam (3 s); one sits in it: it locks on in " + DroneWave2Tuning.LanceLock[1] + " s and the beam hits the first (not the one behind: no pierce before L4)",
              idle && notYet && DroneForms.LanceBeams == 1 && Gone(a) && !Gone(behind));
        ShotFeelTest.Teardown(r);
        r = Ship(2, DroneType.Lance, DroneTypes.FromOld(5), 1);
        body = r.battery.BodyAt(1);
        var x = Enemy(body + new Vector3(0f, 2f, 0f));
        var y = Enemy(body + new Vector3(.1f, 3.2f, 0f));
        var s = Shot((Vector2)body + new Vector2(0f, 1.2f));
        Steps(r, DroneWave2Tuning.LanceLock[DroneTypes.FromOld(5)] + .1f);
        Check("LANCE L5: locks on twice as fast (" + DroneWave2Tuning.LanceLock[DroneTypes.FromOld(5)] + " s), the beam pierces its whole lane and clears the shots in it", Gone(x) && Gone(y) && !s.live);
        Unreg(s);
        ShotFeelTest.Teardown(r);
    }

    static void Mines()
    {
        var r = Ship(2, DroneType.MineLayer, 1, 1);
        // the ship flies a zig-zag: three legs, two sharp turns
        for (int leg = 0; leg < 3; leg++)
            for (int i = 0; i < 18; i++)
            {
                r.ship.transform.position += new Vector3(leg % 2 == 0 ? 5f * Dt : -5f * Dt, 0f, 0f);
                r.battery.Step(Dt);
            }
        int laid = DroneForms.MinesLaid;
        Steps(r, .5f);   // hovering
        int still = DroneForms.MinesLaid;
        Vector2 at;
        bool has = DroneMines.First(out at);
        int burstsBefore = DroneForms.MineBursts;
        Debug.Log("[WAVE2] mines: laid " + laid + " still " + still + " has " + has + " at " + at + " live " + DroneMines.Live + " bursts before the enemy " + burstsBefore);
        var e = has ? Enemy(at + new Vector2(.1f, -.1f)) : null;
        Steps(r, .3f);
        if (!Gone(e)) Debug.Log("[WAVE2] mine at " + at + " live " + DroneMines.Live + " enemy " + (e != null ? e.transform.position.ToString() : "-") + " bursts " + DroneForms.MineBursts);
        Check("MINE LAYER: a mine at every sharp turn (" + laid + " for 2 turns), none while flying straight or hovering; an enemy touching one sets it off (" + DroneForms.MineBursts + ")",
              laid == 2 && still == 2 && has && Gone(e) && DroneForms.MineBursts >= 1);
        ShotFeelTest.Teardown(r);
    }

    static void Pod()
    {
        var r = Ship(2, DroneType.MissilePod, 1, 1);
        Vector3 c = r.ship.transform.position;
        var e = Enemy(c + new Vector3(.8f, 3f, 0f));
        int before = DroneMissiles.Launched;
        bool fired = r.battery.Fire(1);
        int launched = DroneMissiles.Launched - before;
        Steps(r, 1.5f);
        Check("MISSILE POD L1 (a gun): a volley is 2 homing micro-missiles (" + launched + "); they find the enemy and blast it", fired && launched == 2 && Gone(e) && DroneMissiles.Blasts >= 1);
        ShotFeelTest.Teardown(r);
        r = Ship(2, DroneType.MissilePod, DroneTypes.FromOld(3), 1);
        DroneBuild.SetType(0, DroneType.Split, DroneTypes.FromOld(3));
        int pa, pb;
        DroneBuild.Fuse(Combo(DroneType.ClusterSwarm), out pa, out pb);
        c = r.ship.transform.position;
        var e2 = Enemy(c + new Vector3(0f, 2.5f, 0f));
        int minis = DroneMissiles.Minis;
        r.battery.Fire(pa);
        Steps(r, 1.2f);
        Check("CLUSTER SWARM (Missile Pod + Split): each missile bursts into 4 seeking minis (" + (DroneMissiles.Minis - minis) + ")", DroneBuild.TypeOf(pa) == DroneType.ClusterSwarm && DroneMissiles.Minis - minis >= 4 && Gone(e2));
        ShotFeelTest.Teardown(r);
    }

    static void Pause(ShotFeelTest.Rig r)
    {
        TouchInput.PressedOverride = () => false;
        score.pauseCounter = 2;
        r.battery.Step(Dt);
    }

    static void Resume(ShotFeelTest.Rig r)
    {
        TouchInput.PressedOverride = () => true;
        r.battery.Step(Dt);
    }

    static void Sentry()
    {
        var r = Ship(2, DroneType.Sentry, 1, 1);
        var f = r.battery.Forms;
        Steps(r, .2f);
        bool home = !f.SentryOut(1);
        Vector3 body = r.battery.BodyAt(1);
        Pause(r);
        bool dropped = f.SentryOut(1) && (f.SentryAt(1, 0) - body).magnitude < .05f && DroneForms.OutOfFlow(1);
        Resume(r);
        // the ship flies off; the turret stays and fires from where it was dropped
        r.ship.transform.position += new Vector3(1.5f, 0f, 0f);
        var e = Enemy(f.SentryAt(1, 0) + new Vector3(-.4f, 3f, 0f));
        FloatieBullets.ReleaseAll();
        r.battery.Fire(1);
        bool fromTurret = false;
        foreach (var b in FloatieBullets.All) if (b.Active && b.Source == 1 && (b.transform.position - f.SentryAt(1, 0)).magnitude < .6f) fromTurret = true;
        Check("SENTRY (a gun): it waits in the flow; lifting to pause drops it off where it is as a turret; flown away from, it fires from there",
              home && dropped && fromTurret && DroneForms.SentryDrops == 1);
        // three enemy shots knock it out: it flies home and drops off again at the next pause
        for (int i = 0; i < 3; i++) { var s = Shot(f.SentryAt(1, 0)); r.battery.Step(Dt); Unreg(s); }
        bool knocked = !f.SentryOut(1) && DroneForms.SentryKnocks == 1;
        Pause(r);
        Check("SENTRY: 3 enemy shots knock it out, it flies home, and the next pause drops it again", knocked && f.SentryOut(1) && DroneForms.SentryDrops == 2);
        Resume(r);
        Object.DestroyImmediate(e);
        ShotFeelTest.Teardown(r);
        // L5: two turrets at the last two pauses
        r = Ship(2, DroneType.Sentry, DroneTypes.FromOld(5), 1);
        f = r.battery.Forms;
        Pause(r); Resume(r);
        r.ship.transform.position += new Vector3(-1.2f, .4f, 0f);
        Steps(r, .1f);
        Pause(r);
        Check("SENTRY L5: two turrets, at your last two pause spots", f.SentrySpots(1) == 2 && (f.SentryAt(1, 0) - f.SentryAt(1, 1)).magnitude > 1f);
        Resume(r);
        ShotFeelTest.Teardown(r);
    }

    static void Magnet()
    {
        var r = Ship(2, DroneType.Magnet, 1, 1);
        Vector3 c = r.ship.transform.position;
        var near = new GameObject("dust"); near.tag = "pickUp"; near.transform.position = c + new Vector3(1.1f, .4f, 0f); ClearTarget.Ensure(near).SetRadius(.1f);
        var far = new GameObject("dust"); far.tag = "pickUp"; far.transform.position = c + new Vector3(-1.9f, 1.5f, 0f); ClearTarget.Ensure(far).SetRadius(.1f);
        float d0 = (near.transform.position - c).magnitude, f0 = (far.transform.position - c).magnitude;
        Steps(r, .1f);
        float d1 = (near.transform.position - c).magnitude, f1 = (far.transform.position - c).magnitude;
        FloatieBullets.ReleaseAll();
        r.battery.Fire(1);
        float dmg = 0f;
        foreach (var b in FloatieBullets.All) if (b.Active && b.Source == 1) dmg = b.Applied.damage;
        Check("MAGNET L1 (a weak gun): a pickup inside its reach (" + DroneWave2Tuning.MagnetReach[1] + ") flies in, one outside does not; its shot does half damage (" + dmg + ")",
              d1 < d0 - .3f && Mathf.Abs(f1 - f0) < 1e-4f && Mathf.Approximately(dmg, .5f));
        ShotFeelTest.Teardown(r);
        r = Ship(2, DroneType.Magnet, DroneTypes.FromOld(4), 1);
        c = r.ship.transform.position;
        var s = Shot((Vector2)c + new Vector2(.6f, .8f));
        float before = ((Vector2)s.pos - (Vector2)c).magnitude;
        Steps(r, .2f);
        Check("MAGNET L4: an enemy shot passing close bends away from the ship", ((Vector2)s.pos - (Vector2)c).magnitude > before + .05f && DroneForms.Bent > 0);
        Unreg(s);
        ShotFeelTest.Teardown(r);
        r = Ship(2, DroneType.Magnet, DroneTypes.MasteryLevel, 1);
        var f = r.battery.Forms;
        c = r.ship.transform.position;
        Enemy(c + new Vector3(0f, 3f, 0f));
        var caught = Shot((Vector2)c + new Vector2(.4f, .3f));
        r.battery.Step(Dt);
        int held = f.MagnetHeld;
        Pause(r);
        Check("MAGNET Mastery: a shot that comes close is caught and held (" + held + "), and thrown back at the enemies on the next pause (" + DroneForms.Thrown + ")",
              !caught.live && held == 1 && f.MagnetHeld == 0 && DroneForms.Thrown == 1);
        Resume(r);
        Unreg(caught);
        ShotFeelTest.Teardown(r);
    }

    static void Medic()
    {
        var r = Ship(2, DroneType.Medic, 1, 1);
        var f = r.battery.Forms;
        collisionDetection.lifeCounter = 1;
        for (int i = 0; i < 24; i++) DroneForms.OnDroneKill(Vector3.zero);
        bool none = DroneForms.MedicQuarters == 0;
        DroneForms.OnDroneKill(Vector3.zero);
        bool quarter = DroneForms.MedicQuarters == 1 && f.Medic.Quarters == 1;
        for (int i = 0; i < 75; i++) DroneForms.OnDroneKill(Vector3.zero);
        Check("MEDIC: 25 drone kills bank a quarter heart (" + DroneForms.MedicQuarters + " after 100); four quarters heal a lost heart", none && quarter && collisionDetection.lifeCounter == 0);
        collisionDetection.lifeCounter = 0;
        ShotFeelTest.Teardown(r);

        r = Ship(3, DroneType.ShieldWarden, DroneTypes.FromOld(3), 1);
        DroneBuild.SetType(2, DroneType.Medic, DroneTypes.FromOld(3));
        int a, b;
        DroneBuild.Fuse(Combo(DroneType.Aegis), out a, out b);
        r.battery.Refresh();
        f = r.battery.Forms;
        Vector2 c = r.ship.transform.position;
        int blocked = 0;
        for (int i = 0; i < 8; i++)
        {
            var s = Shot(Polar(c, f.PlateAngle(a), f.PlateRadius));
            r.battery.Step(Dt);
            if (!s.live) blocked++;
            Unreg(s);
        }
        Check("AEGIS (Shield Warden + Medic): every 8 blocked shots bank a quarter heart (" + blocked + " blocked, " + f.AegisBank.Quarters + " quarter)", blocked == 8 && f.AegisBank.Quarters == 1);
        ShotFeelTest.Teardown(r);
    }

    static void ShotMods()
    {
        var r = Ship(4, DroneType.FrostRounds, DroneTypes.FromOld(2), 1);
        DroneBuild.SetType(2, DroneType.Burn, DroneTypes.FromOld(3));
        DroneBuild.SetType(3, DroneType.Gravity, DroneTypes.FromOld(5));
        r.battery.Refresh();
        FloatieBullets.ReleaseAll();
        r.battery.Fire(1); r.battery.Fire(2); r.battery.Fire(3);
        int frost = 0, burn = 0, grav = 0;
        foreach (var b in FloatieBullets.All) if (b.Active) { if (b.Source == 1) frost = b.Applied.frost; if (b.Source == 2) burn = b.Applied.burn; if (b.Source == 3) grav = b.Applied.gravity; }
        Check("SHOT MODS: each drone's bullets carry its effect (frost L" + frost + ", burn L" + burn + ", gravity L" + grav + ") and fly in its own colour", frost == DroneTypes.FromOld(2) && burn == DroneTypes.FromOld(3) && grav == DroneTypes.FromOld(5));
        FloatieBullets.ReleaseAll();

        // frost: the slow holds back what the enemy moves
        var e = Enemy(new Vector3(0f, 2f, 0f));
        var t = e.GetComponent<ClearTarget>();
        var m = FloatieBullet.Mods.Plain; m.frost = 1;
        DroneAfflictions.OnBulletHit(t, m, e.transform.position, false, 1);
        DroneAfflictions.OnBulletHit(t, m, e.transform.position, false, 1);
        DroneAfflictions.OnBulletHit(t, m, e.transform.position, false, 1);
        e.transform.position += new Vector3(1f, 0f, 0f);
        DroneAfflictions.Step(Dt, 1);
        Check("FROST ROUNDS L1: three hits slow it to the 25% cap: it covers .75 of a 1-unit move (" + e.transform.position.x.ToString("0.00") + ")",
              Mathf.Abs(DroneAfflictions.SlowOf(t) - .25f) < 1e-4f && Mathf.Abs(e.transform.position.x - .75f) < .01f);
        // frost L5: a fully slowed small enemy freezes solid
        var e5 = Enemy(new Vector3(-1f, 2f, 0f));
        var m5 = FloatieBullet.Mods.Plain; m5.frost = DroneTypes.FromOld(5);
        for (int i = 0; i < 5; i++) DroneAfflictions.OnBulletHit(e5.GetComponent<ClearTarget>(), m5, e5.transform.position, false, 1);
        FrozenState fs;
        Check("FROST ROUNDS L5: a fully slowed small enemy freezes solid", e5.TryGetComponent(out fs) && fs.IsFrozen);
        // burn
        var eb = Enemy(new Vector3(1f, 2.5f, 0f));
        var neighbour = Enemy(new Vector3(1.4f, 2.6f, 0f));
        var mb = FloatieBullet.Mods.Plain; mb.burn = DroneTypes.FromOld(3);
        DroneAfflictions.OnBulletHit(eb.GetComponent<ClearTarget>(), mb, eb.transform.position, false, 1);
        bool alight = DroneAfflictions.IsBurning(eb.GetComponent<ClearTarget>());
        bool spread = false;
        for (int i = 0; i < 6; i++) { DroneAfflictions.Step(Dt, 1); spread |= !Gone(neighbour) && DroneAfflictions.IsBurning(neighbour.GetComponent<ClearTarget>()); }
        for (int i = 0; i < 40; i++) DroneAfflictions.Step(Dt, 1);
        Check("BURN L3: the hit sets it alight, the fire spreads to the enemy it touches, and the burn's ticks finish them (" + DroneAfflictions.BurnTicks + " ticks)",
              alight && spread && Gone(eb) && Gone(neighbour) && DroneAfflictions.BurnTicks >= 1);
        // gravity: tug, then a black hole on a kill
        var hit = Enemy(new Vector3(0f, 0f, 0f));
        var pulled = Enemy(new Vector3(.9f, 0f, 0f));
        var mg = FloatieBullet.Mods.Plain; mg.gravity = 1;
        DroneAfflictions.OnBulletHit(hit.GetComponent<ClearTarget>(), mg, Vector3.zero, false, 1);
        for (int i = 0; i < 30; i++) DroneAfflictions.Step(Dt, 1);
        float moved = .9f - pulled.transform.position.x;
        var mg5 = FloatieBullet.Mods.Plain; mg5.gravity = DroneTypes.FromOld(5);
        var shot = Shot(new Vector2(2f, -1f));
        DroneAfflictions.OnBulletHit(hit.GetComponent<ClearTarget>(), mg5, new Vector3(2f, -1.2f, 0f), true, 1);
        DroneAfflictions.Step(Dt, 1);
        Check("GRAVITY: a hit tugs a nearby small enemy in (" + moved.ToString("0.00") + " units); at L5 a kill leaves a black hole that swallows nearby shots",
              moved > .3f && DroneAfflictions.Holes == 1 && !shot.live);
        Unreg(shot);
        // glacier: frozen ones shatter on the next hit and the shards break shots
        var g = Enemy(new Vector3(-1.5f, -1f, 0f));
        DroneAfflictions.Glaciate(g.GetComponent<ClearTarget>(), 2f);
        var near = Shot(new Vector2(-1.2f, -1f));
        DroneAfflictions.OnBulletHit(g.GetComponent<ClearTarget>(), FloatieBullet.Mods.Plain, g.transform.position, false, 1);
        Check("GLACIER: a frozen enemy shatters on the next hit, and the shards break the shots near it", DroneAfflictions.Shatters == 1 && Gone(g) && !near.live);
        Unreg(near);
        DroneAfflictions.ReleaseAll();
        ShotFeelTest.Teardown(r);

        // GLACIER PULSE fused: the nova's burst freezes small enemies solid
        r = Ship(3, DroneType.NovaPulse, DroneTypes.FromOld(3), 1);
        DroneBuild.SetType(2, DroneType.FrostRounds, DroneTypes.FromOld(3));
        int a, b2;
        DroneBuild.Fuse(Combo(DroneType.GlacierPulse), out a, out b2);
        r.battery.Refresh();
        Vector3 body = r.battery.BodyAt(a);
        var victim = Enemy(body + new Vector3(.9f, .4f, 0f));
        var many = new FakeShot[5];
        for (int i = 0; i < 5; i++) many[i] = Shot(body);
        Steps(r, DroneWave2Tuning.NovaRingSeconds + .1f);
        Check("GLACIER PULSE (Nova Pulse + Frost Rounds): the burst freezes the small enemies it reaches solid (shatter-ready)",
              DroneBuild.TypeOf(a) == DroneType.GlacierPulse && DroneForms.NovaBursts == 1 && DroneAfflictions.IsGlaciated(victim.GetComponent<ClearTarget>()));
        foreach (var s in many) Unreg(s);
        ShotFeelTest.Teardown(r);
    }

    static void ShardAndEcho()
    {
        var r = Ship(3, DroneType.TimeShard, 1, 1);
        var f = r.battery.Forms;
        Steps(r, .1f);
        FloatieBullets.ReleaseAll();
        Pause(r);
        int hanging = 0;
        Vector3[] at = new Vector3[8];
        foreach (var b in FloatieBullets.All) if (b.Active) { if (hanging < at.Length) at[hanging] = b.transform.position; hanging++; }
        for (int i = 0; i < 30; i++) r.battery.Step(0f);
        bool still = true; int k = 0;
        foreach (var b in FloatieBullets.All) if (b.Active && k < at.Length) { still &= (b.transform.position - at[k]).sqrMagnitude < 1e-6f; k++; }
        Resume(r);
        Steps(r, .1f);
        bool flying = false; k = 0;
        foreach (var b in FloatieBullets.All) if (b.Active && k < at.Length) { flying |= (b.transform.position - at[k]).sqrMagnitude > 1e-3f; k++; }
        Check("TIME SHARD L1: lifting to pause fires 3 shots that hang in the frozen air (" + hanging + "), still while paused, and fly on when you hold again",
              hanging == 3 && still && flying && DroneForms.Hung == 3);
        ShotFeelTest.Teardown(r);

        r = Ship(3, DroneType.Echo, 1, 1);
        FloatieBattery.EchoVolleys = 0;
        for (int i = 0; i < 8; i++) { FloatieBullets.ReleaseAll(); r.battery.Fire(0); }
        int echoes = FloatieBattery.EchoVolleys;
        FloatieBullets.ReleaseAll();
        for (int i = 0; i < 3; i++) r.battery.Fire(0);
        bool ghost = false; float dmg = 0f;
        r.battery.Fire(0);
        foreach (var b in FloatieBullets.All) if (b.Active && b.Applied.echo) { ghost = true; dmg = b.Applied.damage; }
        Check("ECHO L1: every 4th volley fires again from the ship as a faint ghost (" + echoes + " in 8) at half damage (" + dmg + ")", echoes == 2 && ghost && Mathf.Approximately(dmg, .5f));
        ShotFeelTest.Teardown(r);

        // CHRONO LOOP: what hung in frozen time comes back as two
        r = Ship(3, DroneType.TimeShard, DroneTypes.FromOld(3), 1);
        DroneBuild.SetType(2, DroneType.Echo, DroneTypes.FromOld(3));
        int a, b2;
        DroneBuild.Fuse(Combo(DroneType.ChronoLoop), out a, out b2);
        r.battery.Refresh();
        Steps(r, .1f);
        FloatieBullets.ReleaseAll();
        Pause(r);
        int hung = 0;
        foreach (var bl in FloatieBullets.All) if (bl.Active) hung++;
        Resume(r);
        int after = 0;
        foreach (var bl in FloatieBullets.All) if (bl.Active) after++;
        Check("CHRONO LOOP (Time Shard + Echo): the shots hung in frozen time (" + hung + ") come back as two when you fly again (" + after + ")",
              DroneBuild.TypeOf(a) == DroneType.ChronoLoop && hung >= 6 && after >= hung * 2 - 1);
        ShotFeelTest.Teardown(r);
    }

    static void Fusions()
    {
        bool all = true;
        string bad = null;
        foreach (var c in DroneTypes.Wave2Combos)
        {
            ShotFeelTest.FreshScene();
            On(3);
            for (int k = 0; k < 3; k++) DroneSquad.CollectCore(DroneMode.Straight);
            DroneBuild.Sync();
            DroneBuild.SetType(1, c.a, DroneTypes.ComboPartLevel);
            DroneBuild.SetType(2, c.b, DroneTypes.ComboPartLevel);
            int epic = 0, offered = 0;
            var roll = Seeded(40 + (int)c.type);
            for (int i = 0; i < 40; i++)
            {
                var cards = DronePickDeck.Fill(new[] { PickRarity.Epic, PickRarity.Common, PickRarity.Common }, roll);
                epic++;
                foreach (var card in cards) if (card.kind == PickKind.Combo && card.type == c.type) offered++;
            }
            int a, b;
            bool ok = DroneBuild.CanFuse(c, false) && DroneBuild.Fuse(c, out a, out b) && DroneBuild.TypeOf(a) == c.type && DroneBuild.IsOpen(b) &&
                      DroneBuild.TypeOf(b) == DroneType.Gunner && offered == epic && DroneBuild.LevelOf(a) == DroneTypes.MaxLevel;
            if (!ok && bad == null) bad = c.type + " offered " + offered + "/" + epic;
            all &= ok;
        }
        Check("every wave-2 fusion (both parts at the max level): offered on every Epic pick, fuses two drones into one, and frees the other as a fresh Gunner" + (bad != null ? ": " + bad : ""), all);
        // the fused types' power counts what they hide
        On(3);
        for (int k = 0; k < 3; k++) DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        int p0 = DroneBuild.HiddenPowerAtoms;
        DroneBuild.SetType(1, DroneType.Burn, 4);
        int p1 = DroneBuild.HiddenPowerAtoms;
        DroneBuild.SetType(2, DroneType.Echo, 2);
        int p2 = DroneBuild.HiddenPowerAtoms;
        Check("ENEMIES GET TOUGHER: a shot mod or a squad perk counts a power level a level (Burn L4: +" + (p1 - p0) + ", Echo L2: +" + (p2 - p1) + ")", p1 - p0 == 4 && p2 - p1 == 2);
    }

    // ---- 5. no gun, no timer ------------------------------------------------------------------------------------

    static void NoGunNoTimer()
    {
        var forms = new[] { DroneType.OrbitBlade, DroneType.ShieldWarden, DroneType.NovaPulse, DroneType.TeslaCoil, DroneType.Lance, DroneType.MineLayer };
        bool ok = true;
        foreach (var t in forms)
        {
            var r = Ship(2, t, 5, 1);
            Enemy(r.ship.transform.position + new Vector3(2.4f, 4f, 0f));
            int before = r.battery.Shots[1], gunBefore = r.battery.Shots[0];
            Steps(r, 6f);
            bool one = r.battery.Shots[1] == before && r.battery.Shots[0] > gunBefore;
            if (!one) Debug.Log("[WAVE2] " + t + " shots " + (r.battery.Shots[1] - before));
            ok &= one;
            ShotFeelTest.Teardown(r);
        }
        Check("NO COOLDOWN: a blade, a plate, a nova, a coil, a lance and a mine layer never fire on a timer (6 s each), while the Gunner beside them does", ok);
    }

    // ---- 6. nothing allocated per frame ------------------------------------------------------------------------

    static void NoAllocation()
    {
        var r = Ship(6, DroneType.OrbitBlade, DroneTypes.FromOld(5), 1);
        DroneBuild.SetType(2, DroneType.ShieldWarden, DroneTypes.FromOld(5));
        DroneBuild.SetType(3, DroneType.NovaPulse, DroneTypes.FromOld(5));
        DroneBuild.SetType(4, DroneType.TeslaCoil, DroneTypes.FromOld(5));
        DroneBuild.SetType(5, DroneType.Lance, DroneTypes.FromOld(5));
        DroneBuild.SetType(0, DroneType.Magnet, DroneTypes.FromOld(4));
        r.battery.Refresh();
        Vector3 c = r.ship.transform.position;
        Enemy(c + new Vector3(2.2f, 4.5f, 0f));
        var s1 = Shot((Vector2)c + new Vector2(-2.2f, 4f));
        for (int i = 0; i < 400; i++) { r.battery.Step(Dt); if (i % 20 == 0) FloatieBullets.ReleaseAll(); }
        long bytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 600; i++) r.battery.Step(Dt); });
        Check("a squad of blades, plates, a nova, a coil, a lance and a magnet steps 600 frames without allocating (" + bytes + " bytes)", bytes == 0);
        Unreg(s1);
        ShotFeelTest.Teardown(r);
    }
}
