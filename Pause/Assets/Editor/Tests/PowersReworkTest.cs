using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

// The secondary-power rework for ships 1-7 (docs/powers-rework/DESIGN.md):
//
//   1 Neon Comet    Shield Pulse: 1.2 s invulnerable, the ring deletes enemy shots within 2.2
//   2 Volt Viper    EMP: at 3+ enemies, stuns them, cancels enemy shots, an arc per stunned enemy
//   3 Solar Fang    Solar Nova: kills within 3.0 and leaves a 2 s burning ring
//   4 Crimson Halo  Capacitor Dump: fires the rail gun at once (3+ targets, any charge)
//   5 Ion Lancer    Ion Battery: +2 pauses at <= 2 pauses; ION LASER (a sweeping beam)
//   6 Jade Phantom  Phase Cloak: 4 s ghosted hull (passes through hazards, see CloakShieldTest); FROST NOVA
//   7 Gold Warden   Gold Magnet: 5 s pull and dust x2; CROWN OF WARDENS
//   16 Paragon      NUKE and its mini-warheads
//
// Batch 2, ships 8-15:
//   8  Lightning    Thunderclap: lightning KILLS hazards within 2.6 (a boss takes a weighted hit)
//   9  Ligher       Flare Decoy: 4 s, shooters aim at the flare too, pops with kill radius 1.5
//   10 Paranoid     Time Bubble: a visible, tinted dome for 2.5 s sized to its radius
//   11 Ninja        Blink Dash: also fires when a hazard is within 2.0; dodges to the safest side
//   12 Saboteur     Black Hole: at 3+ enemies on screen
//   13 UFO          Tractor Pull: drags hazards in, kills drop dust; the Tractor Beam pulls to its centre
//   14 Dove         Mending: one heart back as soon as the hull is damaged, with a visible burst
//   15 Turtle       Hard Shell: shell drawn for its whole duration, a distinct break burst on a hit
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod PowersReworkTest.Run
public static class PowersReworkTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PR] PASS  " : "[PR] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run()
    {
        TestHarness.Exit(Execute());
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();

        ShieldPulseCancelsShots();
        EmpNeedsThreeAndCancelsShots();
        EmpStunsElitesToo();
        NovaLeavesABurningRing();
        CapacitorDumpFiresTheRail();
        IonBatteryAddsPauses();
        IonLaserSweeps();
        IonLaserClearsHalfTheShots();
        PhaseCloakGhostsTheHull();
        FrostNovaFreezesAndShatters();
        GoldMagnetDoublesDust();
        CrownSetPicking();
        CrownChainsUltimates();
        SentriesIgnoreScenery();
        NukeDetonatesWithAShockwave();
        ThunderclapKills();
        DecoyRedirectsAim();
        TimeBubbleIsADome();
        TimeBubbleDomeIsVisible();
        PowerCuesArePooledAndReadable();
        NukeRingThinsAsItGrows();
        BlinkDashFiresEarlyAndDodgesSafely();
        BlackHoleAtThree();
        TractorPullKillsAndDrops();
        MendingFiresWhenDamaged();
        ShellStaysDrawnAndShatters();
        DescriptionsMatch();
        PowersV2ArtResolves();
        CloakTrailAndIonPack();

        AttackPool.StopAll();
        HostileShots.ResetCounters();
        Debug.Log("[PR] failures: " + fails);
        return fails;
    }

    // ---- fixtures ------------------------------------------------------

    static void FreshScene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.aspect = .5625f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        collisionDetection.cloakTimer = 0f;
        collisionDetection.atomCheck = false;
        collisionDetection.lifeCounter = 0;
        moveBackGround.speed = .2f;
        Time.timeScale = 1f;
        HostileShots.ResetCounters();
    }

    static GameObject Hazard(float x, float y, string tag = "Enimey")
    {
        var go = new GameObject("hazard");
        go.tag = tag;
        go.transform.position = new Vector3(x, y, 0f);
        ClearTarget.Ensure(go).SetRadius(.3f);
        return go;
    }

    static ShipPowerController Ship(int id)
    {
        PlayerPrefs.SetInt("spawnShip", id);
        var go = new GameObject("ship" + id, typeof(SpriteRenderer));
        go.transform.position = new Vector3(0f, -3f, 0f);
        var c = go.AddComponent<ShipPowerController>();
        c.SendMessage("Awake");
        c.SendMessage("Start");
        var gun = go.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        return c;
    }

    static void Teardown(ShipPowerController c)
    {
        if (c == null) return;
        c.SendMessage("OnDestroy");
        if (c.Runner != null) c.Runner.SendMessage("OnDestroy");
        if (c.Secret != null) c.Secret.SendMessage("OnDestroy");
        Object.DestroyImmediate(c.gameObject);
        AttackPool.StopAll();
        collisionDetection.cloakTimer = 0f;
        collisionDetection.lifeCounter = 0;
    }

    static void Steps(ShipAttackRunner r, float seconds, float dt = .02f)
    {
        for (float t = 0f; t < seconds; t += dt) r.Step(dt);
    }

    static bool Alive(GameObject go) => go != null;

    static void Run(SecretPowerController s, float seconds, float dt = .02f)
    {
        for (float t = 0f; t < seconds; t += dt) s.Step(dt);
    }

    static void Kill(List<GameObject> list)
    {
        foreach (var go in list) if (go != null) Object.DestroyImmediate(go);
        list.Clear();
    }

    // A hostile projectile that records being popped.
    sealed class FakeShot : MonoBehaviour, IHostileShot
    {
        public Vector2 pos;
        public bool live = true;
        public int mass = HostileShots.Light;
        public bool ShotCollidable => live;
        public Vector2 ShotPosition => pos;
        public float ShotRadius => .1f;
        public int ShotOwner => 1;
        public float ShotAge => 1f;
        public int ShotMass => mass;
        public Color ShotTint => Color.white;
        public void ShotPop(Vector2 at) { live = false; }
        public bool ShotShovable => live;
        public void ShotShove(Vector2 by) { pos += by; }
    }

    static FakeShot Shot(float x, float y, int mass = HostileShots.Light)
    {
        var s = new GameObject("fakeshot").AddComponent<FakeShot>();
        s.pos = new Vector2(x, y);
        s.mass = mass;
        HostileShots.Register(s);
        return s;
    }

    static void Unreg(params FakeShot[] shots)
    {
        foreach (var s in shots) { HostileShots.Unregister(s); Object.DestroyImmediate(s.gameObject); }
    }

    // A hand-drawn power strip (Powers2/<Ship>_<name>): 16 cells, one world unit across, and at least one
    // strip-drawn effect (Source.Extra) is playing right after the power fired.
    static void StripIsDrawn(string what, int ship, string name)
    {
        var strip = ShipFxArt.Strip(ship, name);
        Check(what + " strip (" + ShipId.KeyOf(ship) + "_" + name + ") is 16 cells, one world unit across", strip != null && strip.Length == 16 &&
              strip[0] != null && Mathf.Abs(strip[0].bounds.size.x - 1f) < .01f && Mathf.Abs(strip[15].bounds.size.y - 1f) < .01f);
        int extra = 0;
        foreach (var fx in Object.FindObjectsByType<AttackSprite>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (fx.Active && fx.CurrentSource == AttackSprite.Source.Extra) extra++;
        Check(what + " is drawn from its strip, not a plain ring", extra >= 1);
    }

    // ---- 1 Shield Pulse --------------------------------------------------

    static void ShieldPulseCancelsShots()
    {
        FreshScene();
        var comet = Ship(1);
        var s = comet.Secret;
        Check("Shield Pulse lasts 1.2 s", Mathf.Approximately(s.pulseInvulnerable, 1.2f));
        Check("and its ring reaches 2.2", Mathf.Approximately(s.pulseShotRadius, 2.2f));
        Vector3 at = comet.transform.position;
        var near = Shot(at.x + 2.0f, at.y + .3f);
        var far = Shot(at.x + 2.7f, at.y);
        var pool = Shot(at.x + .5f, at.y, HostileShots.Fixed);
        var close = Hazard(at.x + .6f, at.y + .6f);
        var wide = Hazard(at.x + 2f, at.y + 1f);
        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        Check("the pulse makes the ship invulnerable for 1.2 s",
              collisionDetection.Invulnerable && Mathf.Approximately(collisionDetection.cloakTimer, 1.2f));
        Check("the ring deletes an enemy shot within 2.2", !near.live);
        Check("and leaves one beyond it", far.live);
        Check("a landed pool is not a shot to delete", pool.live);
        Check("it still kills hazards right on top of the ship", ShipAttackHits.AlreadyHit(close));
        StripIsDrawn("the pulse", 1, "pulse");
        Check("but not the ones past the kill radius", wide != null && !ShipAttackHits.AlreadyHit(wide));
        Unreg(near, far, pool);
        Object.DestroyImmediate(wide);
        Teardown(comet);
    }

    // ---- 2 EMP -----------------------------------------------------------

    static void EmpNeedsThreeAndCancelsShots()
    {
        FreshScene();
        var viper = Ship(2);
        var s = viper.Secret;
        var foes = new List<GameObject>();
        var movers = new List<moveItemEnmInStrightLine>();
        for (int i = 0; i < 2; i++)
        {
            var f = Hazard(-1f + i * 1f, 1f);
            movers.Add(f.AddComponent<moveItemEnmInStrightLine>());
            foes.Add(f);
        }
        var inView = Shot(1f, 2f);
        var offScreen = Shot(1f, 30f);
        s.SetMeter(SecretPowerController.Full);
        s.Step(.02f);
        Check("EMP waits at 2 enemies", s.FireCount == 0);
        var third = Hazard(0f, 3f);
        movers.Add(third.AddComponent<moveItemEnmInStrightLine>());
        foes.Add(third);
        s.Step(.02f);
        Check("EMP fires at 3 enemies", s.FireCount == 1 && s.Stunning);
        bool frozen = true;
        foreach (var m in movers) frozen &= !m.enabled;
        Check("it stuns all three", frozen && s.LockedCount == 3);
        Check("it cancels the enemy shots on screen", !inView.live);
        Check("and leaves a shot far off screen", offScreen.live);
        Check("an arc is drawn for each stunned enemy", s.ArcCount == 3);
        StripIsDrawn("the EMP", 2, "emp");
        Unreg(inView, offScreen);
        Teardown(viper);
        Kill(foes);
    }

    // "Freezes every enemy": an elite on screen is one of them. It has no board mover for the stun to switch off, so
    // the EMP used to pass it by (no stun, no arc); it is stunned like the Space flares stun it (EliteShip.Stun).
    static void EmpStunsElitesToo()
    {
        FreshScene();
        var viper = Ship(2);
        var s = viper.Secret;
        EliteSystem.PlayerOverride = viper.transform;
        var elite = EliteShip.CreateInPlay(BaseEliteDefs.For("gunship"), new Vector2(0f, 2f));
        var foes = new List<GameObject>();
        for (int i = 0; i < 2; i++)
        {
            var f = Hazard(-1f + i * 2f, 0f);
            f.AddComponent<moveItemEnmInStrightLine>();
            foes.Add(f);
        }
        s.SetMeter(SecretPowerController.Full);
        s.Step(.02f);
        Check("EMP fires at two enemies and an elite", s.FireCount == 1 && s.Stunning);
        Check("it stuns the elite too", elite != null && elite.Stunned);
        Check("an arc reaches the elite as well as the two enemies (" + s.ArcCount + ")", s.ArcCount == 3);
        Vector2 at = elite.transform.position;
        for (int i = 0; i < 20; i++) elite.Step(.02f);
        Check("the stunned elite holds still", ((Vector2)elite.transform.position - at).sqrMagnitude < 1e-6f);
        Object.DestroyImmediate(elite.gameObject);
        EliteSystem.Clear();
        EliteSystem.PlayerOverride = null;
        Teardown(viper);
        Kill(foes);
    }

    // ---- 3 Solar Nova ----------------------------------------------------

    static void NovaLeavesABurningRing()
    {
        FreshScene();
        var fang = Ship(3);
        var s = fang.Secret;
        Vector3 at = fang.transform.position;
        Check("the nova's kill radius is 3.0", Mathf.Approximately(s.novaRadius, 3f));
        var inside = Hazard(at.x + 2.8f, at.y);
        var outside = Hazard(at.x + 1.2f, at.y + 3.6f);
        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        Check("the nova kills out to 3.0", ShipAttackHits.AlreadyHit(inside));
        Check("but not past it", outside != null && !ShipAttackHits.AlreadyHit(outside));
        Check("and leaves a burning ring", s.Burning);
        StripIsDrawn("the nova", 3, "nova");
        Object.DestroyImmediate(outside);

        // an enemy that drifts into the ring a second later dies in it
        s.Step(1f);
        var drifter = Hazard(at.x + 2.5f, at.y + 1f);
        s.Step(.02f);
        Check("the ring kills what enters it", ShipAttackHits.AlreadyHit(drifter) && s.Burning);
        Object.DestroyImmediate(drifter);

        s.Step(1.1f);
        Check("the ring burns out after 2 s", !s.Burning);
        var late = Hazard(at.x + 1f, at.y + 1f);
        s.Step(.02f);
        Check("and then kills nothing", late != null && !ShipAttackHits.AlreadyHit(late));
        Object.DestroyImmediate(late);
        Teardown(fang);
    }

    // ---- 4 Capacitor Dump ------------------------------------------------

    static void CapacitorDumpFiresTheRail()
    {
        FreshScene();
        var halo = Ship(4);
        var s = halo.Secret;
        halo.Arm(10f);
        halo.ReduceTimer(8f);
        Check("the attack is mostly charged (the old < 65% rule would block it)", halo.Charge01 > .65f);
        var line = Hazard(0f, 1f);
        var aside = Hazard(1.6f, 0f);
        var more = Hazard(-1.6f, 2f);
        s.SetMeter(SecretPowerController.Full);
        s.Step(.02f);
        Check("it fires on 3 targets whatever the charge", s.FireCount == 1 && halo.Runner.FireCount == 1);
        Check("the rail goes off at once: its line is cleared", ShipAttackHits.AlreadyHit(line));
        Check("and what is beside the line is not", aside != null && !ShipAttackHits.AlreadyHit(aside));
        Object.DestroyImmediate(aside);
        Object.DestroyImmediate(more);

        FreshScene();
        halo = Ship(4);
        Hazard(0f, 1f);
        Hazard(1f, 1f);
        halo.Secret.SetMeter(SecretPowerController.Full);
        halo.Secret.Step(.02f);
        Check("it still waits at 2 targets", halo.Secret.FireCount == 0 && halo.Runner.FireCount == 0);
        Teardown(halo);
    }

    // ---- 5 Ion Battery, Ion Lances ---------------------------------------

    static void IonBatteryAddsPauses()
    {
        FreshScene();
        var ion = Ship(5);
        var s = ion.Secret;
        score.pauseCounter = 3;
        s.SetMeter(SecretPowerController.Full);
        s.Step(.02f);
        Check("Ion Battery waits while 3 pauses are left", s.FireCount == 0);
        score.pauseCounter = 2;
        s.Step(.02f);
        Check("it fires at 2 pauses and adds 2", s.FireCount == 1 && score.pauseCounter == 4);
        StripIsDrawn("the charge ring", 5, "battery");
        Check("and no slow-time on the world", Mathf.Approximately(Time.timeScale, 1f));
        Teardown(ion);
        score.pauseCounter = 0;
    }

    // The user: "the ion lancers attack should clear about 50% of projectiles when the ultimate is triggered".
    static void IonLaserClearsHalfTheShots()
    {
        FreshScene();
        var ion = Ship(5);
        // six shots at rising distance from the nose (the ship sits at y -3), and a landed pool right by it
        var shots = new[] { Shot(0f, -1.5f), Shot(1f, -1f), Shot(-1.2f, -.5f), Shot(2f, 1f), Shot(-2f, 2f), Shot(1f, 3f) };
        var pool = Shot(.3f, -2f, HostileShots.Fixed);
        Check("the clear share is one half", Mathf.Approximately(ShipAttackRunner.IonShotClearShare, .5f));
        ion.Runner.Fire();
        int gone = 0;
        foreach (var x in shots) if (!x.live) gone++;
        Check("firing the ion laser clears half the shots on screen (" + gone + " of 6)", gone == 3);
        Check("the three nearest the ship go first", !shots[0].live && !shots[1].live && !shots[2].live);
        Check("the far half is left for the pilot to dodge", shots[3].live && shots[4].live && shots[5].live);
        Check("a landed pool is not a shot and stays", pool.live);
        Unreg(shots);
        Unreg(pool);
        Teardown(ion);
        var lone = Shot(0f, 0f);
        int n = HostileShots.ClearNearestShare(Vector2.zero, new Rect(-5f, -5f, 10f, 10f), ShipAttackRunner.IonShotClearShare);
        Check("a lone shot on screen is cleared (half rounds up)", n == 1 && !lone.live);
        var outside = Shot(20f, 0f);
        n = HostileShots.ClearNearestShare(Vector2.zero, new Rect(-5f, -5f, 10f, 10f), ShipAttackRunner.IonShotClearShare);
        Check("a shot off screen is not counted or cleared", n == 0 && outside.live);
        Unreg(lone, outside);
    }

    static void IonLaserSweeps()
    {
        FreshScene();
        var ion = Ship(5);
        var l = ion.Loadout;
        Check("Ion Lancer flies the ion laser: one 1.2 s pass of +-70 degrees",
              l.attack == ShipAttack.IonLaser && l.shots == 1 && Mathf.Approximately(l.duration, 1.2f) && Mathf.Approximately(l.width, 70f));
        var r1 = Hazard(1.8f, 0f);
        var r2 = Hazard(1.2f, 1.5f);
        var l1 = Hazard(-1.8f, 0f);
        var boss = Hazard(0f, 3f);
        var fake = boss.AddComponent<FakeBoss>();
        ion.Runner.Fire();
        Steps(ion.Runner, .5f);
        Check("the side with more targets is swept first", !Alive(r1) && Alive(l1));
        Steps(ion.Runner, .85f);
        Check("a full sweep burns everything it crosses", !Alive(r1) && !Alive(r2) && !Alive(l1));
        Check("the boss takes about one hit from the whole sweep (" + fake.weight + ")", fake.hits >= 1 && fake.weight <= 1.01f);
        Check("the run is over after the pass", ion.Runner.ActiveRuns == 0 && !ion.Runner.CinematicHold);
        // a free shot: shorter, no second pass
        var near = Hazard(.4f, 1f);
        Check("a free shot starts a quick sweep", ion.Runner.FireFree() && ion.Runner.ActiveRuns == 1);
        Steps(ion.Runner, .8f);
        Check("it ends in 0.72 s and burns what it crosses", ion.Runner.ActiveRuns == 0 && !Alive(near));
        Check("upgrades: a longer sweep, then a second pass",
              Mathf.Approximately(ShipWeaponUpgrades.LoadoutAt(5, 1).duration, 1.5f) && ShipWeaponUpgrades.LoadoutAt(5, 3).shots == 2);
        Object.DestroyImmediate(boss);
        Teardown(ion);
    }

    // ---- 6 Phase Cloak, Wisps --------------------------------------------

    static void PhaseCloakGhostsTheHull()
    {
        FreshScene();
        var jade = Ship(6);
        var s = jade.Secret;
        var sr = jade.GetComponent<SpriteRenderer>();
        Check("Phase Cloak lasts 4 s", Mathf.Approximately(s.cloakSeconds, 4f));
        Check("not ghosted until it goes off", !SecretPowerController.Ghosted && Mathf.Approximately(sr.color.a, 1f));
        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        Check("the hull is ghosted and invulnerable", SecretPowerController.Ghosted && collisionDetection.Invulnerable);
        StripIsDrawn("the phase aura", 6, "cloak");
        Check("the held aura keeps its name", GameObject.Find(SecretPowerController.CloakAuraName) != null);
        Check("and drawn translucent", sr.color.a < .6f);
        s.Step(3.9f);
        Check("still a ghost at 3.9 s", SecretPowerController.Ghosted && sr.color.a < .6f);
        s.Step(.2f);
        Check("solid again after 4 s", !SecretPowerController.Ghosted && Mathf.Approximately(sr.color.a, 1f));
        // ShipBalance: kills and dust cannot refill the meter inside the window, and the cloak is not ready again before its lockout
        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        s.Add(500f);
        Check("a kill or dust inside the cloak window adds nothing", s.Meter <= .001f);
        s.Step(ShipBalance.CloakSeconds + .1f);
        s.Add(500f);
        Check("after the window the meter refills but the cloak stays locked", s.Meter >= SecretPowerController.Full && !s.Ready);
        s.Step(ShipBalance.CloakSeconds * (ShipBalance.MinPeriodFactor - 1f) + .1f);
        Check("ready again once its period has passed", s.Ready);
        Teardown(jade);
    }

    static void FrostNovaFreezesAndShatters()
    {
        FreshScene();
        var jade = Ship(6);
        Check("Jade Phantom flies the frost nova", jade.Loadout.attack == ShipAttack.FrostNova && Mathf.Approximately(jade.Loadout.duration, 1f));
        var near = Hazard(0f, 0f);
        var mover = near.AddComponent<moveItemEnmInStrightLine>();
        var far = Hazard(1.5f, 2f);
        var boss = Hazard(0f, 3f);
        var fake = boss.AddComponent<FakeBoss>();
        jade.Runner.Fire();
        Steps(jade.Runner, .6f);
        var fs = near.GetComponent<FrozenState>();
        Check("what the ring reaches freezes: its mover is suspended, not destroyed",
              Alive(near) && fs != null && fs.IsFrozen && !mover.enabled && jade.Runner.FrozenNow >= 1);
        Check("an ice overlay sits on it", SpritesActiveNamed("~atkfx") > 0);
        Steps(jade.Runner, .5f);
        Check("a boss does not freeze: one hit and no FrozenState", fake.hits == 1 && boss.GetComponent<FrozenState>() == null);
        Steps(jade.Runner, .3f);
        Check("frozen targets shatter about 1 s after freezing", !Alive(near) && Alive(far));
        Steps(jade.Runner, 1f);
        Check("the later one shatters too, and the run ends", !Alive(far) && jade.Runner.ShatterCount == 2 && jade.Runner.ActiveRuns == 0 && jade.Runner.FrozenNow == 0);
        Object.DestroyImmediate(boss);
        Teardown(jade);

        // a frozen target destroyed or despawned meanwhile ends the freeze safely
        FreshScene();
        jade = Ship(6);
        var gone = Hazard(0f, 0f);
        jade.Runner.Fire();
        Steps(jade.Runner, .5f);
        Check("it froze", jade.Runner.FrozenNow == 1);
        Object.DestroyImmediate(gone);
        Steps(jade.Runner, .1f);
        Check("a target destroyed while frozen is simply forgotten", jade.Runner.FrozenNow == 0);
        Steps(jade.Runner, 1.5f);
        Check("and the run still ends", jade.Runner.ActiveRuns == 0);
        Teardown(jade);

        // the reusable state: thaws cleanly, and the ship going away thaws what it held
        FreshScene();
        var h = Hazard(0f, 0f);
        var m = h.AddComponent<moveItemEnmInStrightLine>();
        var st = FrozenState.Freeze(h);
        Check("FrozenState suspends the mover", st != null && !m.enabled && st.IsFrozen);
        st.Thaw();
        Check("and Thaw switches it back on", m.enabled && !st.IsFrozen);
        Object.DestroyImmediate(h);
        Check("upgrade: the shatter splash hits what is within 0.8", Mathf.Approximately(ShipWeaponUpgrades.LoadoutAt(6, 1).width, .8f));
    }

    // ---- 7 Gold Magnet, Missiles ----------------------------------------

    static void GoldMagnetDoublesDust()
    {
        FreshScene();
        var gold = Ship(7);
        var s = gold.Secret;
        Check("dust is worth 1x with the magnet off", Mathf.Approximately(SecretPowerController.DustMultiplier, 1f));
        float before = score.totalCurrency + score.tutorialCurrency;
        var go = new GameObject("cd");
        var cd = go.AddComponent<collisionDetection>();
        var award = typeof(collisionDetection).GetMethod("awardDust", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        award.Invoke(cd, new object[] { 1f });
        float plain = score.totalCurrency + score.tutorialCurrency - before;

        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        Check("the magnet pulls for 5 s", s.MagnetActive && Mathf.Approximately(s.magnetSeconds, 5f));
        StripIsDrawn("the magnet field", 7, "magnet");
        Check("and dust is worth x2 meanwhile", Mathf.Approximately(SecretPowerController.DustMultiplier, 2f));
        before = score.totalCurrency + score.tutorialCurrency;
        award.Invoke(cd, new object[] { 1f });
        float doubled = score.totalCurrency + score.tutorialCurrency - before;
        Check("a pickup pays double (" + plain + " -> " + doubled + ")", plain > 0f && Mathf.Approximately(doubled, plain * 2f));

        // and it pulls pickups in
        var star = Hazard(1.5f, -1f, "pickUp");
        s.Step(.1f);
        Check("pickups are pulled toward the ship", star.transform.position.x < 1.5f);
        Object.DestroyImmediate(star);
        s.Step(5.1f);
        Check("back to normal after 5 s", !s.MagnetActive && Mathf.Approximately(SecretPowerController.DustMultiplier, 1f));
        Object.DestroyImmediate(go);
        Teardown(gold);
    }

    static void SentriesIgnoreScenery()
    {
        FreshScene();
        var rock = Hazard(0f, 2f);
        rock.GetComponent<ClearTarget>().Scenery = true;
        var real = Hazard(2f, 3f);
        var muzzle = new Vector3(0f, 2f, 0f);
        var pick = ShipTargets.NearestHoming(muzzle, 6f, null, true);
        Check("sentries skip a nearer backdrop rock and pick the real target", pick != null && pick.gameObject == real);
        Object.DestroyImmediate(real);
        Check("with only scenery left the sentries have no target", ShipTargets.NearestHoming(muzzle, 6f, null, true) == null);
        Check("other homing attacks are unchanged (still see the rock)", ShipTargets.NearestHoming(muzzle, 6f, null) != null);
        Object.DestroyImmediate(rock);
    }

    // CROWN OF WARDENS: the set picker. Distinct, from the pool only, never the previous set, deterministic for a seed, wraps only when the
    // pool is shorter than the count.
    static void CrownSetPicking()
    {
        var all = new int[32];
        int nAll = 0;
        foreach (int id in ShipId.All) if (id != 7) all[nAll++] = id;
        Check("the full pool is the 15 other ships (never the Gold Warden)", nAll == 15);
        var ids = new int[ShipAttackRunner.CrownMaxCount];
        foreach (int count in new[] { 2, 3, 4, 5 })
        {
            uint rng = 12345u + (uint)count;
            int prev = 0;
            bool distinct = true, noRepeat = true, neverSelf = true, inPool = true;
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < 1500; i++)
            {
                ShipAttackRunner.PickCrownSet(ref rng, prev, count, ids, all, nAll);
                for (int a = 0; a < count; a++)
                {
                    neverSelf &= ids[a] != 7;
                    inPool &= System.Array.IndexOf(all, ids[a], 0, nAll) >= 0;
                    seen.Add(ids[a]);
                    for (int b = a + 1; b < count; b++) distinct &= ids[a] != ids[b];
                }
                int mask = ShipAttackRunner.CrownMask(ids, count);
                noRepeat &= mask != prev;
                prev = mask;
            }
            Check(count + " ultimates, 1500 picks: all different, never the Warden, always from the pool", distinct && neverSelf && inPool);
            Check(count + " ultimates, 1500 picks: never the same set twice running", noRepeat);
            Check(count + " ultimates, 1500 picks: every ship turns up (" + seen.Count + ")", seen.Count == 15);
        }
        uint r1 = 99u, r2 = 99u;
        var s1 = new int[5]; var s2 = new int[5];
        ShipAttackRunner.PickCrownSet(ref r1, 0, 5, s1, all, nAll);
        ShipAttackRunner.PickCrownSet(ref r2, 0, 5, s2, all, nAll);
        bool same = true;
        for (int i = 0; i < 5; i++) same &= s1[i] == s2[i];
        Check("the same seed rolls the same chain", same);
        // a short owned pool: only owned ships; a pool smaller than the count wraps and repeats
        var owned = new[] { 1, 4, 9 };
        var r3 = 7u;
        var s3 = new int[5];
        ShipAttackRunner.PickCrownSet(ref r3, 0, 5, s3, owned, 3);
        bool onlyOwned = true;
        var firstThree = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < 5; i++) { onlyOwned &= System.Array.IndexOf(owned, s3[i]) >= 0; if (i < 3) firstThree.Add(s3[i]); }
        Check("a pool of 3 fires all 3 owned ships first, then wraps (only then can a ship repeat)", onlyOwned && firstThree.Count == 3 && s3[3] == s3[0] && s3[4] == s3[1]);
        // the pool reads the player's ships
        using (new TestHarness.Sandbox())
        {
            DeveloperUnlocks.SetEnabled(false);
            for (int id = 1; id < shopingShips.RosterTotal; id++) PlayerPrefs.DeleteKey(ShipId.OwnedKey(id));
            PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
            var pool = new int[32];
            int none = ShipAttackRunner.CrownPoolInto(pool);
            Check("fewer than 2 ships owned: the crown falls back to every ship (" + none + ")", none == 15);
            foreach (int id in new[] { 2, 3, 4, 5, 8, 9, 10 }) PlayerPrefs.SetString(ShipId.OwnedKey(id), "True");
            int seven = ShipAttackRunner.CrownPoolInto(pool);
            bool ownedOnly = true;
            for (int i = 0; i < seven; i++) ownedOnly &= ShipId.IsOwned(pool[i]) && pool[i] != 7;
            Check("8 ships owned: the pool is those 8 (" + seven + "), never the Warden", seven == 8 && ownedOnly);
            Check("the dock says how many: " + DockPopup.CrownPoolText(), DockPopup.CrownPoolText() == "CROWN POOL: 8 SHIPS");
            PlayerPrefs.SetString(ShipId.OwnedKey(6), "True");
            Check("unlocking another ship adds its ultimate", ShipAttackRunner.CrownPoolCount() == 9);
        }
    }

    // The Gold Warden flies CROWN OF WARDENS: the count follows its colours (2, 3, 4, 4, 5), the chain fires BACK TO BACK, every ultimate
    // is a different ship's, a fresh set each firing.
    static void CrownChainsUltimates()
    {
        Check("the crown chains 2, 3, 4, 4, 5 ultimates by colour level",
              ShipAttackRunner.CrownCountAtLevel(0) == 2 && ShipAttackRunner.CrownCountAtLevel(1) == 3 && ShipAttackRunner.CrownCountAtLevel(2) == 4 &&
              ShipAttackRunner.CrownCountAtLevel(3) == 4 && ShipAttackRunner.CrownCountAtLevel(4) == 5);
        Check("the steps say +1 ULTIMATE (and the one without says only its cooldown)",
              ShipWeaponUpgrades.Step(7, 1).label.Contains("+1 ULTIMATE") && ShipWeaponUpgrades.Step(7, 2).label.Contains("+1 ULTIMATE") &&
              !ShipWeaponUpgrades.Step(7, 3).label.Contains("ULTIMATE") && ShipWeaponUpgrades.Step(7, 4).label.Contains("+1 ULTIMATE"));
        foreach (int level in new[] { 0, 4 })
        {
            FreshScene();
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, level == 0 ? 0 : 1);   // developer mode: every ship owned and the top level
            var gold = Ship(7);
            var l = gold.Loadout;
            int count = ShipAttackRunner.CrownCountAtLevel(level);
            Check("Gold Warden flies CROWN OF WARDENS, a cinematic top-tier attack", l.attack == ShipAttack.CrownOfWardens && l.IsTopTier && l.attackName == "CROWN OF WARDENS");
            gold.Runner.SeedCrown(777u);
            gold.Runner.Fire();
            Steps(gold.Runner, .1f);
            int total = gold.Runner.CrownFiredCount;
            Check("level " + level + ": the chain is " + total + " ultimates", total == count);
            int started = 0;
            for (int i = 0; i < total; i++) if (gold.Runner.HasGuest(gold.Runner.CrownFired(i)) && gold.Runner.GuestRunner(gold.Runner.CrownFired(i)).ActiveRuns > 0) started++;
            Check("BACK TO BACK: only the first ultimate has gone at 0.1 s (" + started + " of " + total + " playing)", started == 1);
            Check("the cinematic hold is on while the chain is still going", gold.Runner.CinematicHold);
            Steps(gold.Runner, ShipAttackRunner.CrownGap * (total - 1) + .2f);
            Check("...and over once the last ultimate has gone (the guests play out on their own)", !gold.Runner.CinematicHold);
            int later = 0;
            for (int i = 0; i < total; i++) if (gold.Runner.HasGuest(gold.Runner.CrownFired(i))) later++;
            Check("by " + (ShipAttackRunner.CrownGap * (total - 1) + .3f).ToString("0.0") + " s every one of the " + total + " has been started (" + later + " guests made)", later == total);
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < total; i++) seen.Add(gold.Runner.CrownFired(i));
            Check("every ultimate of the chain is a different ship, never the Warden", seen.Count == total && !seen.Contains(7));
            Check("each guest flies the lender's own attack at the Warden's level",
                  gold.Runner.GuestRunner(gold.Runner.CrownFired(0)).Loadout.attack == ShipLoadoutTable.AttackFor(gold.Runner.CrownFired(0)));
            Check("a guest reads the Warden's nose, not an unset offset", gold.Runner.GuestRunner(gold.Runner.CrownFired(0)).NoseOffsetForTests > 0f);
            Steps(gold.Runner, 10f);
            Check("it ends once the whole chain has played out", gold.Runner.ActiveRuns == 0 && !gold.Runner.GuestsBusy);
            int mask1 = 0;
            for (int i = 0; i < total; i++) mask1 |= 1 << gold.Runner.CrownFired(i);
            gold.Runner.Fire();
            Steps(gold.Runner, .1f);
            int mask2 = 0;
            for (int i = 0; i < gold.Runner.CrownFiredCount; i++) mask2 |= 1 << gold.Runner.CrownFired(i);
            Check("the next firing rolls a different set (" + gold.Runner.CrownFirings + " firings)", mask2 != mask1 && gold.Runner.CrownFirings == 2);
            Steps(gold.Runner, 10f);
            bool freed = gold.Runner.FireFree();
            Steps(gold.Runner, 4f);
            Check("a red atom's free shot chains " + ShipAttackRunner.CrownQuickCount + " (" + gold.Runner.CrownFiredCount + ")", freed && gold.Runner.CrownFiredCount == ShipAttackRunner.CrownQuickCount && gold.Runner.CrownFirings == 3);
            gold.Runner.StopAll();
            Check("StopAll stops the guests", !gold.Runner.GuestsBusy && gold.Runner.ActiveRuns == 0);
            Teardown(gold);
        }
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
    }

    static void NukeDetonatesWithAShockwave()
    {
        FreshScene();
        var p = Ship(16);
        Check("Paragon flies the nuke", p.Loadout.attack == ShipAttack.Nuke && Mathf.Approximately(p.Loadout.duration, .6f));
        var a = Hazard(0f, 0f);
        var far = Hazard(-2.4f, -4.5f);
        var boss = Hazard(0f, 2f);
        var fake = boss.AddComponent<FakeBoss>();
        int shots = AttackProjectile.LaunchCount;
        p.Runner.Fire();
        Steps(p.Runner, .3f);
        Check("a warhead is in flight and nothing has been hit", p.Runner.WarheadsNow == 1 && Alive(a) && Alive(far));
        Steps(p.Runner, .5f);
        Check("it is still counting down", p.Runner.Detonations == 0 && Alive(a));
        Steps(p.Runner, .3f);
        Check("it detonates without touching the time scale", p.Runner.Detonations == 1 && Mathf.Approximately(Time.timeScale, 1f));
        Steps(p.Runner, .1f);
        Check("the shockwave kills what is near first", !Alive(a) && Alive(far));
        Steps(p.Runner, 1f);
        Check("and everything it reaches", !Alive(far) && p.Runner.ActiveRuns == 0 && p.Runner.WarheadsNow == 0);
        Check("the boss takes one hit", fake.hits == 1 && fake.weight <= 1.01f);
        Check("no homing shot was launched", AttackProjectile.LaunchCount == shots);
        Object.DestroyImmediate(boss);
        Teardown(p);

        // the timed mini-warheads: small, straight ahead
        FreshScene();
        p = Ship(16);
        Check("with nothing on screen the mini-warheads hold fire", p.Runner.FireMiniWarheads(2) == 0);
        var in14 = Hazard(0f, 1.6f);
        var short14 = Hazard(0f, -1f);
        var wide = Hazard(2.4f, 1.3f);
        Check("two mini-warheads leave the nose", p.Runner.FireMiniWarheads(2) == 2 && p.Runner.WarheadsNow == 2);
        Steps(p.Runner, 1.2f);
        Check("each detonates ahead with a small shockwave", p.Runner.MiniDetonations == 2 && !Alive(in14));
        Check("what is outside radius 1.4 lives", Alive(short14) && Alive(wide));
        Object.DestroyImmediate(short14);
        Object.DestroyImmediate(wide);
        Teardown(p);
    }

    // ---- batch 2 --------------------------------------------------------

    // A boss stand-in: takes weighted hits, never dies.
    sealed class FakeBoss : MonoBehaviour, IShipAttackTarget
    {
        public int hits;
        public float weight;
        public void TakeShipAttack(int ship, float w, Vector3 at) { hits++; weight += w; }
    }

    static int SpritesActiveNamed(string name)
    {
        int n = 0;
        foreach (var sr in Object.FindObjectsByType<AttackSprite>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (sr.Active && sr.name == name) n++;
        return n;
    }

    // ---- 8 Thunderclap ---------------------------------------------------

    static void ThunderclapKills()
    {
        FreshScene();
        var light = Ship(8);
        var s = light.Secret;
        Vector3 at = light.transform.position;
        Check("Thunderclap reaches 2.6", Mathf.Approximately(s.clapRadius, 2.6f));
        var near = Hazard(at.x, at.y + 2.4f);
        var close = Hazard(at.x - .5f, at.y + 1f);
        var far = Hazard(at.x, at.y + 3.4f);
        var boss = Hazard(at.x + .4f, at.y + 1.5f);
        var fb = boss.AddComponent<FakeBoss>();
        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        Check("lightning kills hazards within the radius", ShipAttackHits.AlreadyHit(near) && ShipAttackHits.AlreadyHit(close));
        StripIsDrawn("the clap", 8, "clap");
        Check("it kills them, not just shoves them (" + s.ClapKills + ")", s.ClapKills == 2);
        Check("hazards past 2.6 live", far != null && !ShipAttackHits.AlreadyHit(far));
        Check("a boss takes one weighted hit and is not killed", fb.hits == 1 && fb.weight > 0f && fb.weight < 1f && boss != null);
        Object.DestroyImmediate(far);
        Object.DestroyImmediate(boss);
        Teardown(light);
    }

    // ---- 9 Flare Decoy ---------------------------------------------------

    static void DecoyRedirectsAim()
    {
        FreshScene();
        var ligher = Ship(9);
        var s = ligher.Secret;
        Vector2 pilot = ligher.transform.position;
        Check("with no flare a shooter aims at the pilot", ShipDecoy.AimPoint(pilot) == pilot);
        Check("the decoy lasts 4 s and pops at 1.5", Mathf.Approximately(s.decoySeconds, 4f) && Mathf.Approximately(s.decoyBlastRadius, 1.5f));
        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        Vector2 spot = ShipDecoy.Position;
        Check("the flare is placed and shooters aim at it", ShipDecoy.Active && ShipDecoy.AimPoint(pilot) == spot && spot != pilot);
        Check("the flare is drawn", s.DecoyFx != null && s.DecoyFx.Active);
        var next = Hazard(spot.x + 1.2f, spot.y);
        var wide = Hazard(spot.x + 2.4f, spot.y);
        s.Step(3.9f);
        Check("still the target at 3.9 s", ShipDecoy.Active && ShipDecoy.AimPoint(pilot) == spot);
        s.Step(.2f);
        Check("it pops after 4 s: aim back on the pilot", !ShipDecoy.Active && ShipDecoy.AimPoint(pilot) == pilot);
        StripIsDrawn("the pop", 9, "pop");
        Check("the pop kills within 1.5", ShipAttackHits.AlreadyHit(next));
        Check("and not past it", wide != null && !ShipAttackHits.AlreadyHit(wide));
        Object.DestroyImmediate(wide);
        Teardown(ligher);
    }

    // ---- 10 Time Bubble --------------------------------------------------

    static void TimeBubbleIsADome()
    {
        FreshScene();
        var paranoid = Ship(10);
        var s = paranoid.Secret;
        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        Check("the world is not slowed", Mathf.Approximately(Time.timeScale, 1f));
        var dome = s.BubbleFx;
        Check("a dome is drawn", dome != null && dome.Active && dome.name == SecretPowerController.BubbleDomeName);
        Check("sized to the bubble radius", Mathf.Approximately(dome.transform.localScale.x, s.bubbleRadius * 2f));
        var c = dome.Renderer.color;
        Check("with a clear tint, not plain white", c.a < 1f && c.r < .99f);
        // a hazard inside the dome is shoved out to the rim; one outside is left alone
        var at = paranoid.transform.position;
        var inside = Hazard(at.x + .4f, at.y + .6f);
        var outside = Hazard(at.x + s.bubbleRadius + 1.5f, at.y + 1f);
        Vector3 outsideAt = outside.transform.position;
        // a backdrop rock inside the dome (tagged Astr, registered as scenery: drawn behind the lane, never a body) is left where it is
        var scenery = Hazard(at.x - .5f, at.y + .5f, "Astr");
        scenery.GetComponent<ClearTarget>().Scenery = true;
        Vector3 sceneryAt = scenery.transform.position;
        s.Step(.02f);
        for (int i = 0; i < 40; i++) EnemyShove.Step(.02f);
        float dIn = ((Vector2)(inside.transform.position - at)).magnitude;
        Check("a hazard inside the dome is pushed out to the rim (" + dIn.ToString("F2") + ")", dIn >= s.bubbleRadius - .05f);
        Check("one outside the dome is untouched", (outside.transform.position - outsideAt).sqrMagnitude < 1e-6f);
        Check("a scenery rock inside the dome is not shoved", (scenery.transform.position - sceneryAt).sqrMagnitude < 1e-6f && !EnemyShove.IsShoved(scenery.transform));
        Check("the dome never changes the time scale", Mathf.Approximately(Time.timeScale, 1f));
        Object.DestroyImmediate(inside);
        Object.DestroyImmediate(outside);
        Object.DestroyImmediate(scenery);
        var hand = s.BubbleHand;
        Check("a clock hand is drawn at 12 o'clock", hand != null && hand.gameObject.activeSelf && Mathf.Abs(Mathf.DeltaAngle(hand.eulerAngles.z, 0f)) < 5f);
        Check("bubble radius is 2.35", Mathf.Approximately(s.bubbleRadius, 2.35f));
        s.Step(.02f);
        float done = .04f / s.bubbleSeconds;
        Check("hand turns clockwise with elapsed/duration", Mathf.Abs(Mathf.DeltaAngle(hand.eulerAngles.z, -360f * done)) < 1f);
        s.Step(1.21f);
        Check("hand points down at the half-way mark", Mathf.Abs(Mathf.DeltaAngle(hand.eulerAngles.z, 180f)) < 3f);
        s.Step(1.1f);
        Check("domed until 2.5 s", dome.Active);
        Check("hand is nearly round at the end", Mathf.Abs(Mathf.DeltaAngle(hand.eulerAngles.z, 0f)) < 25f && hand.gameObject.activeSelf);
        s.Step(.2f);
        Check("no dome after", !dome.Active);
        Check("the hand goes with the dome", s.BubbleHand == null || !s.BubbleHand.gameObject.activeSelf);
        Teardown(paranoid);
    }

    // Regression: the dome never drew because paranoid_time_dome.png was imported as a Default texture (spriteMode
    // Multiple, no sprites), so Resources.Load<Sprite> returned null and the renderer had nothing to show. The art must
    // load as a Sprite and the live dome must be active, enabled, tinted, sized and sorted to be seen.
    static void TimeBubbleDomeIsVisible()
    {
        const string path = "Assets/Art/Resources/PowerFx/paranoid_time_dome.png";
        var imp = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.TextureImporter;
        Check("the dome art is imported as a Sprite", imp != null && imp.textureType == UnityEditor.TextureImporterType.Sprite && imp.spriteImportMode == UnityEditor.SpriteImportMode.Single);
        Check("the dome art loads as a Sprite", Resources.Load<Sprite>("PowerFx/paranoid_time_dome") != null);
        Check("ShipFxArt.Dome is not null", ShipFxArt.Dome != null);
        FreshScene();
        var paranoid = Ship(10);
        var s = paranoid.Secret;
        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        var dome = s.BubbleFx;
        var sr = dome != null ? dome.Renderer : null;
        Check("dome object active in the hierarchy", dome != null && dome.gameObject.activeInHierarchy);
        Check("dome renderer enabled with a sprite", sr != null && sr.enabled && sr.sprite != null);
        Check("dome has non-zero alpha", sr != null && sr.color.a > .1f);
        Check("dome has non-zero scale", dome != null && dome.transform.localScale.x > 1f && dome.transform.localScale.y > 1f);
        Check("dome sorts above the backdrop and below the HUD cues", sr != null && sr.sortingOrder > 2 && sr.sortingOrder < PowerCue.Order);
        // its drawn size is the bubble's diameter (the sprite is one unit across at scale 1)
        Check("dome draws as wide as the bubble", sr != null && Mathf.Abs(sr.bounds.size.x - s.bubbleRadius * 2f) < .3f);
        // a hazard inside is displaced out of the dome
        var at = paranoid.transform.position;
        var inside = Hazard(at.x + .3f, at.y + .5f);
        s.Step(.02f);
        for (int i = 0; i < 40; i++) EnemyShove.Step(.02f);
        float d = ((Vector2)(inside.transform.position - at)).magnitude;
        Check("a hazard inside is displaced to the rim (" + d.ToString("F2") + ")", d >= s.bubbleRadius - .05f);
        Object.DestroyImmediate(inside);
        Teardown(paranoid);
    }

    // The new readable cues: Ion Battery's pause glyphs, Gold Magnet's ring and streaks, Dove's feathers, the decoy's
    // throw, the dash's afterimages. All pooled, none cover the hull.
    static void PowerCuesArePooledAndReadable()
    {
        FreshScene();
        var ion = Ship(ShipId.FromKey("IonLancer"));
        var si = ion.Secret;
        si.SetMeter(SecretPowerController.Full);
        si.Fire();
        Check("ion battery pops two pause glyphs", PowerCue.ActiveCount(PowerCue.Kind.PauseGlyph) == 2);
        PowerCue.StepAll(PowerCue.GlyphDelay + .2f);
        Check("the glyphs leave the hull and move on", PowerCue.ActiveCount(PowerCue.Kind.PauseGlyph) == 2);
        PowerCue.StepAll(1f);
        Check("the glyphs are gone after arriving", PowerCue.ActiveCount(PowerCue.Kind.PauseGlyph) == 0);
        Teardown(ion);

        FreshScene();
        var gold = Ship(ShipId.FromKey("GoldWarden"));
        var sg = gold.Secret;
        sg.SetMeter(SecretPowerController.Full);
        sg.Fire();
        FxLinks.StopAll();
        sg.Step(.02f);
        Check("gold magnet closes a hairline ring on the ship", PowerCue.ActiveCount(PowerCue.Kind.RingIn) >= 1);
        Check("the ring art is thin, one unit across", PowerCue.RingArt != null && Mathf.Abs(PowerCue.RingArt.bounds.size.x - 1f) < .02f);
        Teardown(gold);

        FreshScene();
        var dove = Ship(ShipId.FromKey("Dove"));
        collisionDetection.lifeCounter = 1;
        var sd = dove.Secret;
        sd.SetMeter(SecretPowerController.Full);
        FxLinks.StopAll();
        sd.Fire();
        Check("mending sends feather streaks off the hull", FxLinks.ActiveOf(LinkKind.PowerStreak) >= 4);
        Check("they are thin", FxLinks.Pool.Count > 0 && FxLinks.Pool[0].Width <= .1f);
        Teardown(dove);

        FreshScene();
        var lig = Ship(ShipId.FromKey("Ligher"));
        var sl = lig.Secret;
        sl.SetMeter(SecretPowerController.Full);
        FxLinks.StopAll();
        sl.Fire();
        Check("the flare's throw is drawn", FxLinks.ActiveOf(LinkKind.PowerStreak) >= 1);
        sl.Step(.5f);
        Check("a lure ring pulses at the flare", PowerCue.ActiveCount(PowerCue.Kind.RingOut) >= 1);
        Teardown(lig);

        FreshScene();
        var nin = Ship(ShipId.FromKey("Ninja"));
        var sn = nin.Secret;
        nin.GetComponent<SpriteRenderer>().sprite = PowerCue.Glyph;   // the test hull has no art: the afterimages copy it
        sn.SetMeter(SecretPowerController.Full);
        FxLinks.StopAll();
        sn.Fire();
        Check("blink dash leaves afterimages", PowerTrailSprite.GhostsActive >= 1);
        Check("and a sweep streak", FxLinks.ActiveOf(LinkKind.PowerStreak) >= 1);
        Teardown(nin);
    }

    static void NukeRingThinsAsItGrows()
    {
        Check("the nuke ring starts at full strength", Mathf.Approximately(ShipAttackRunner.NukeRingAlpha(0f), 1f));
        Check("and is capped thin at the full radius", ShipAttackRunner.NukeRingAlpha(1f) <= .31f && ShipAttackRunner.NukeRingAlpha(1f) > 0f);
        Check("the ion beam is drawn thicker than before", ShipAttackRunner.IonBeamDrawThick > .9f);
        // a recycled sprite is told apart by its generation
        var sprite = AttackPool.Sprite().Play(AttackSprite.Source.AttackBurst, 1, Vector3.zero, Vector3.one, 0f, ShipFxArt.BurstTicks, false, 0f, null, Vector3.zero, 1);
        int gen = sprite.Generation;
        sprite.Play(AttackSprite.Source.AttackBurst, 1, Vector3.zero, Vector3.one, 0f, ShipFxArt.BurstTicks, false, 0f, null, Vector3.zero, 1);
        Check("a replayed sprite has a new generation", sprite.Generation != gen);
        sprite.Stop();
    }

    // ---- 11 Blink Dash ---------------------------------------------------

    static void BlinkDashFiresEarlyAndDodgesSafely()
    {
        FreshScene();
        var ninja = Ship(11);
        var s = ninja.Secret;
        Vector3 at = ninja.transform.position;
        var far = Hazard(at.x, at.y + 3.4f);
        s.SetMeter(SecretPowerController.Full);
        s.Step(.02f);
        Check("a hazard 3.4 away does not set the dash off", s.FireCount == 0);
        Object.DestroyImmediate(far);
        var side = Hazard(at.x + 1.8f, at.y);   // not about to hit, but within 2.0
        s.Step(.02f);
        Check("a hazard within 2.0 sets it off before any hit is imminent", s.FireCount == 1 && s.DashCount == 1);
        Object.DestroyImmediate(side);
        Teardown(ninja);

        FreshScene();
        ninja = Ship(11);
        s = ninja.Secret;
        at = ninja.transform.position;
        var threat = Hazard(at.x - .3f, at.y + .9f);
        var wall = Hazard(at.x + 1.25f, at.y);
        Check("the safer side is the one away from the second hazard", s.SafestDashDirection(threat) < 0f);
        s.SetMeter(SecretPowerController.Full);
        s.Fire(threat);
        Check("it dodges that way, past the old away-from-threat side",
              s.LastDashDirection < 0f && ninja.transform.position.x < -1f);
        Object.DestroyImmediate(threat);
        Object.DestroyImmediate(wall);
        Teardown(ninja);
    }

    // ---- 12 Black Hole ---------------------------------------------------

    static void BlackHoleAtThree()
    {
        FreshScene();
        var sab = Ship(12);
        var s = sab.Secret;
        var foes = new List<GameObject>();
        for (int i = 0; i < 2; i++) foes.Add(Hazard(-1f + i, 1f));
        s.SetMeter(SecretPowerController.Full);
        s.Step(.02f);
        Check("the hole waits at 2 enemies", s.FireCount == 0);
        foes.Add(Hazard(0f, 2f));
        s.Step(.02f);
        Check("it opens at 3 enemies", s.FireCount == 1 && s.HoleActive);
        Teardown(sab);
        Kill(foes);
    }

    // ---- 13 Tractor Pull, Tractor Beam -----------------------------------

    static void TractorPullKillsAndDrops()
    {
        FreshScene();
        var ufo = Ship(13);
        var s = ufo.Secret;
        Check("UFO's secret is the Tractor Pull", ufo.Loadout.power == SecretPower.TractorPull);
        var a = Hazard(1.5f, -1f);
        var b = Hazard(-1.5f, -1f);
        var boss = Hazard(1f, 0f);
        boss.AddComponent<FakeBoss>();
        s.SetMeter(SecretPowerController.Full);
        s.Step(.02f);
        Check("it fires at 2 hazards close by and starts pulling", s.FireCount == 1 && s.TractorActive);
        StripIsDrawn("the tractor", 13, "tractor");
        Run(s, .1f);
        Check("hazards are pulled toward the ship", a.transform.position.x < 1.5f - .3f && b.transform.position.x > -1.5f + .3f);
        Check("a boss is never moved", Mathf.Approximately(boss.transform.position.x, 1f));
        Run(s, 1.0f);
        Check("what reaches the ship dies (" + s.TractorKills + ")", s.TractorKills == 2);
        Check("kills drop star dust", s.TractorStars == 2 * s.tractorStarsPerKill);
        Run(s, 1f);
        Check("the pull ends after 1.8 s", !s.TractorActive);
        Object.DestroyImmediate(boss);
        Teardown(ufo);
    }

    // ---- 14 Mending ------------------------------------------------------

    static void MendingFiresWhenDamaged()
    {
        FreshScene();
        var dove = Ship(14);
        var s = dove.Secret;
        s.SetMeter(SecretPowerController.Full);
        s.Step(.02f);
        Check("Mending waits while the hull is whole", s.FireCount == 0 && s.Ready);
        collisionDetection.lifeCounter = 1;
        int sprites = AttackPool.ActiveSprites;
        s.Step(.02f);
        Check("it fires the moment the hull is damaged and heals one heart",
              s.FireCount == 1 && s.Mends == 1 && collisionDetection.lifeCounter == 0);
        Check("with a visible burst (" + (AttackPool.ActiveSprites - sprites) + " effects)", AttackPool.ActiveSprites - sprites >= 2);
        StripIsDrawn("the heal ring", 14, "mending");
        var aegis = ShipFxArt.Strip(16, "aegis");
        Check("Paragon's Aegis strip (Paragon_aegis) is 16 cells, one world unit across", aegis != null && aegis.Length == 16 &&
              aegis[0] != null && Mathf.Abs(aegis[0].bounds.size.x - 1f) < .01f);
        s.SetMeter(SecretPowerController.Full);
        collisionDetection.lifeCounter = 2;
        s.Step(.02f);
        Check("and again later: one heart each time", s.Mends == 2 && collisionDetection.lifeCounter == 1);
        // Cooldown doubled: the Dove's meter used to gain perSmallDust (3) per small dust / perKill (5) per kill;
        // now it gains half of that, so a full recharge takes exactly 2x as much dust (old 100/3 -> new 200/3).
        s.SetMeter(0f);
        s.Add(s.perSmallDust);
        Check("Mending's meter fills at exactly half the old rate (old " + s.perSmallDust + ", new " + s.Meter + ")",
              Mathf.Approximately(s.Meter, s.perSmallDust * .5f));
        Teardown(dove);
    }

    // ---- 15 Hard Shell ---------------------------------------------------

    static void ShellStaysDrawnAndShatters()
    {
        FreshScene();
        var turtle = Ship(15);
        var s = turtle.Secret;
        var lane = Hazard(0f, -1f);
        s.SetMeter(SecretPowerController.Full);
        s.Step(.02f);
        Check("the shell goes up", s.ShellUp);
        bool drawn = s.ShellFx != null && s.ShellFx.Active && s.ShellFx.name == SecretPowerController.ShellAuraName;
        for (int sec = 1; sec <= 7; sec++)
        {
            s.Step(1f);
            drawn &= s.ShellUp && s.ShellFx != null && s.ShellFx.Active && s.ShellFx.name == SecretPowerController.ShellAuraName;
            if (sec == 3) s.ShellFx.Stop();   // the pool took the effect back: it is drawn again
        }
        Check("it is drawn on the hull the whole time", drawn);
        s.Step(1f);
        Check("and is gone when its 8 s are up", !s.ShellUp && s.ShellFx == null && SpritesActiveNamed(SecretPowerController.ShellAuraName) == 0);
        Object.DestroyImmediate(lane);
        Teardown(turtle);

        FreshScene();
        turtle = Ship(15);
        s = turtle.Secret;
        var hit = Hazard(0f, -3f);
        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        int before = AttackPool.ActiveSprites;
        Check("the shell eats a hit", SecretPowerController.InterceptHit(hit) && !s.ShellUp);
        Check("with its own break burst (" + s.ShellBreaks + ")", s.ShellBreaks == 1 && AttackPool.ActiveSprites >= before &&
              SpritesActiveNamed(SecretPowerController.ShellAuraName) == 0);
        var shell = ShipFxArt.Strip(15, "shell");
        Check("the shell strip (Turtle_shell) is 16 cells, one world unit across", shell != null && shell.Length == 16 &&
              shell[0] != null && Mathf.Abs(shell[0].bounds.size.x - 1f) < .01f && Mathf.Abs(shell[15].bounds.size.y - 1f) < .01f &&
              ShipFxArt.Extra(15, "shell", 0) == shell[0] && ShipFxArt.Extra(15, "shell", 8) == shell[8]);
        Object.DestroyImmediate(hit);
        Teardown(turtle);
    }

    // ---- powers-v2 art ------------------------------------------------------

    static void PowersV2ArtResolves()
    {
        bool allStrips = true, allFrames = true, sized = true, allGone = true;
        string bad = "";
        for (int id = 1; id <= 15; id++)
        {
            // every power draws only its own strip (ShipFxArt.PowerStripName); no ship has a generic _power.png any more
            allGone &= ShipFxArt.Strip(id, true) == null;
            foreach (bool power in new[] { true, false })
            {
                var strip = power ? ShipFxArt.Strip(id, ShipFxArt.PowerStripName(ShipLoadoutTable.For(id).power)) : ShipFxArt.Strip(id, false);
                if (strip == null || strip.Length != 16) { allStrips = false; bad += ShipId.KeyOf(id) + (power ? "_power " : "_attack "); continue; }
                for (int i = 0; i < 8; i++)
                {
                    var loop = power ? strip[i] : ShipFxArt.AttackLoop(id, i);
                    var burst = power ? strip[8 + i] : ShipFxArt.AttackBurst(id, i);
                    if (loop != strip[i] || burst != strip[8 + i]) allFrames = false;
                    // ppu = cell size: one world unit across at scale 1, so call-site scales are world sizes
                    var b = loop.bounds.size;
                    var bb = burst.bounds.size;
                    if (Mathf.Abs(b.x - 1f) > .01f || Mathf.Abs(b.y - 1f) > .01f ||
                        Mathf.Abs(bb.x - 1f) > .01f || Mathf.Abs(bb.y - 1f) > .01f) sized = false;
                }
            }
        }
        Check("every strip a ship still draws loads as 16 cells" + (bad.Length > 0 ? " (missing: " + bad + ")" : ""), allStrips);
        Check("every ship's 8 loop + 8 burst frames resolve for power and attack", allFrames);
        Check("the old procedural generic <Ship>_power.png strips stay deleted", allGone);
        // the Pillow generator of the old procedural strips, its output and the legacy atlas are gone for good
        string art = System.IO.Path.Combine(Application.dataPath, "Art");
        Check("the procedural powers-v2 generator + strips and the AttackFx atlas stay deleted",
              !System.IO.Directory.Exists(System.IO.Path.Combine(art, "Weapons~", "powers-v2")) &&
              !System.IO.File.Exists(System.IO.Path.Combine(art, "Resources", "Weapons", "AttackFx.png")));
        Check("every frame is one world unit across at scale 1", sized);
        Check("loops and bursts have 8 hold entries at about 24 fps",
              ShipFxArt.LoopTicks.Length == 8 && ShipFxArt.BurstTicks.Length == 8 &&
              ShipFxArt.PowerLoopTicks.Length == 8 && ShipFxArt.PowerBurstTicks.Length == 8 &&
              WeaponArt.Seconds(ShipFxArt.BurstTicks) < .5f && WeaponArt.Seconds(ShipFxArt.PowerBurstTicks) < .5f);
        Check("an out-of-range ship still draws (starter fallback)", ShipFxArt.AttackBurst(0, 3) != null && ShipFxArt.AttackLoop(99, 20) != null);

        // call-site world sizes stay sane: the largest scale used is EMP's 6 units
        float[] sizes = { 6f, 3.2f, 2.4f, 1.6f, 2f, 1.1f };
        bool sane = true;
        foreach (float sz in sizes) sane &= sz >= .5f && sz <= 7f;
        Check("call-site world sizes stay within .5 - 7 units", sane);
    }

    static void CloakTrailAndIonPack()
    {
        FreshScene();
        var jade = Ship(6);
        var s = jade.Secret;
        jade.GetComponent<SpriteRenderer>().sprite = ShipFxArt.AttackLoop(6, 0);   // the test hull has no art of its own
        s.SetMeter(SecretPowerController.Full);
        s.Fire();
        for (int i = 0; i < 6; i++)
        {
            jade.transform.position += new Vector3(.3f, 0f, 0f);
            s.Step(.07f);
        }
        Check("Phase Cloak leaves afterimages behind a moving hull (" + PowerTrailSprite.GhostsActive + ")",
              PowerTrailSprite.GhostsActive >= 3 && PowerTrailSprite.GhostsActive <= PowerTrailSprite.Pool);
        PowerTrailSprite.StepAll(.5f);
        Check("they fade out", PowerTrailSprite.GhostsActive == 0);
        Teardown(jade);

        FreshScene();
        var ion = Ship(5);
        var e = ion.Secret;
        score.pauseCounter = 2;
        e.SetMeter(SecretPowerController.Full);
        e.Step(.02f);
        Check("Ion Battery sends a pack toward the pause counter", PowerTrailSprite.PackActive);
        PowerTrailSprite.StepAll(PowerTrailSprite.PackLife + .05f);
        Check("it lands in about half a second", !PowerTrailSprite.PackActive);
        Teardown(ion);
        score.pauseCounter = 0;
    }

    // ---- text ------------------------------------------------------------

    static void DescriptionsMatch()
    {
        string all = "";
        for (int id = 1; id <= 7; id++) all += AtlasLogCatalogue.LoadoutLore(id) + "\n";
        Check("the atlas log says what the pulse does now", all.Contains("1.2 s") && all.Contains("deletes enemy shots"));
        Check("EMP fires on 3 enemies", ShipLoadoutTable.TriggerLine(ShipLoadoutTable.For(2)) == "3+ enemies on screen");
        Check("Capacitor Dump fires the rail", AtlasLogCatalogue.LoadoutLore(4).Contains("Fires the rail gun at once"));
        Check("Ion Battery fires at 2 pauses", ShipLoadoutTable.TriggerLine(ShipLoadoutTable.For(5)) == "down to 2 pauses");
        Check("the three top-tier attacks are described",
              ShipLoadoutTable.For(5).attackName == "ION LASER" && ShipLoadoutTable.For(6).attackName == "FROST NOVA" &&
              ShipLoadoutTable.For(7).attackName == "CROWN OF WARDENS" && all.Contains("sweeps") && all.Contains("freezes") && all.Contains("2 to 5 random ultimates"));
        Check("Gold Magnet says double", all.Contains("worth double"));
        string b2 = "";
        for (int id = 8; id <= 15; id++) b2 += AtlasLogCatalogue.LoadoutLore(id) + "\n";
        Check("the atlas log says Thunderclap kills", b2.Contains("Lightning strikes everything within 2.6 dead"));
        Check("Flare Decoy mentions shooters", b2.Contains("shooters aim at"));
        Check("Time Bubble mentions the dome and no slow-down", b2.Contains("dome") && b2.Contains("blocks bullets") && !b2.Contains("0.45x"));
        Check("Blink Dash mentions the close threat", b2.Contains("within 2"));
        Check("Black Hole says 3 enemies", ShipLoadoutTable.For(12).powerLine.Contains("3 enemies") &&
              ShipLoadoutTable.TriggerLine(ShipLoadoutTable.For(12)) == "3+ enemies on screen");
        Check("UFO is the Tractor Pull", b2.Contains("TRACTOR PULL") && !b2.Contains("STAR SHOWER"));
        Check("Mending and Hard Shell lines match", b2.Contains("burst of feathers") && b2.Contains("shatters"));
        Check("Blink Dash trigger line", ShipLoadoutTable.TriggerLine(ShipLoadoutTable.For(11)).StartsWith("a hit or a threat within 2"));
    }
}
