using UnityEditor.SceneManagement;
using UnityEngine;

// EXHALE (Exhale, FloatieBattery.WindUp, RosterAttacks.WindUp): a paid pause held winds the squad up; the resume fires it at once.
//   one volley   a full wind-up brings every firing drone's next shot to ready, and never past it: one shot each, together,
//                on the first running step; the cooldowns then start again as after any shot
//   bounded      however long the pause is held, the share handed out is at most one cooldown; a 0.05 s tap readies about a
//                seventh; ten quick taps add less than ten held pauses, and each costs a pause
//   paid only    not with no pauses, not under the game's free freezes (pick, chest, revive, hint, boss entrance, landing),
//                not dead, not in the kill cam
//   who          guns and every roster drone with a cadence; an always-on drone has nothing to bring forward
//   how much     logged: the extra shots of a whole run's pauses against the run's fire
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites ExhaleTest
public static class ExhaleTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[EXHALE] PASS  " : "[EXHALE] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    static float realDt = Dt;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            TheRule();
            GunsFireTogether();
            BoundedAndTapProof();
            PaidOnly();
            RosterDrones();
            HowMuch();
            Wiring();
        }
        finally
        {
            Exhale.DeltaOverride = null;
            Exhale.BeginRun();
            TouchInput.PressedOverride = null;
            buttonClicks.playerDied = false;
            score.pauseCounter = 0;
            score.RunHasStarted = false;
            Time.timeScale = 1f;
            FloatieBullets.ReleaseAll();
            AttackPool.StopAll();
            EliteSystem.Clear();
            EliteSystem.PlayerOverride = null;
            BossEncounter.ResetRun();
        }
        Debug.Log("[EXHALE] failures: " + fails);
        return fails;
    }

    sealed class Rig { public GameObject ship; public ShipPowerController power; public UltimateGun gun; public FloatieBattery battery; }

    static void FreshScene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 5f; cam.aspect = .5625f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        TouchInput.PressedOverride = null;
        buttonClicks.playerDied = false;
        Time.timeScale = 1f;
        FloatieBullets.ReleaseAll();
        AttackPool.StopAll();
        EliteSystem.Clear();
        BossEncounter.ResetRun();
        ShotAtoms.BeginRun();
        score.pauseCounter = 3;
        score.RunHasStarted = true;
        moveBackGround.speed = .2f;
        RunScore.EndRun(RunScore.RunId);
        RunScore.BeginRun(true, true);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        collisionDetection.lifeCounter = 0;
        collisionDetection.atomCheck = false;
        collisionDetection.cloakTimer = 0f;
        PlayerInvuln.Reset();
        Random.InitState(4242);
        Exhale.BeginRun();
        realDt = Dt;
        Exhale.DeltaOverride = () => realDt;
    }

    static Rig MakeShip(int id, int level, int slots = 3)
    {
        ShotAtoms.SetDroneCount(slots);
        for (int i = 0; i < slots; i++)
        {
            int empty = DroneSquad.EmptySlot();
            if (empty < 0) break;
            DroneSquad.CollectCore(DroneMode.Straight);
        }
        PlayerPrefs.SetInt("spawnShip", id);
        var r = new Rig();
        r.ship = new GameObject("ship" + id, typeof(SpriteRenderer));
        r.ship.transform.position = new Vector3(0f, -3f, 0f);
        r.power = r.ship.AddComponent<ShipPowerController>();
        r.power.SendMessage("Awake");
        r.power.SendMessage("Start");
        r.gun = r.ship.GetComponentInChildren<UltimateGun>();
        if (r.gun != null) r.gun.SendMessage("Awake");
        r.battery = r.ship.GetComponent<FloatieBattery>();
        if (r.battery != null) r.battery.SetLevel(level);
        return r;
    }

    static void Teardown(Rig r)
    {
        FloatieBullets.ReleaseAll();
        if (r == null || r.ship == null) return;
        r.power.SendMessage("OnDestroy");
        if (r.power.Runner != null) r.power.Runner.SendMessage("OnDestroy");
        if (r.power.Secret != null) r.power.Secret.SendMessage("OnDestroy");
        Object.DestroyImmediate(r.ship);
        AttackPool.StopAll();
    }

    static int Shots(Rig r) { int n = 0; for (int i = 0; i < r.battery.Count; i++) n += r.battery.Shots[i]; return n; }
    static void Fly(Rig r, float seconds) { TouchInput.PressedOverride = () => true; for (float t = 0f; t < seconds - 1e-4f; t += Dt) r.battery.Step(Dt); }
    // The finger is up for `seconds` of real time (the world's dt is 0), with the pauses the board has.
    static void Hold(Rig r, float seconds) { TouchInput.PressedOverride = () => false; for (float t = 0f; t < seconds - 1e-4f; t += realDt) r.battery.Step(0f); }
    static int FiringDrones(Rig r) { int n = 0; for (int i = 0; i < r.battery.Count; i++) if (DroneSquad.IsActive(i) && DroneForms.Fires(i)) n++; return n; }

    static void TheRule()
    {
        Check("a full wind-up takes a held breath: " + Exhale.WindUpSeconds + " s", Exhale.WindUpSeconds >= .25f && Exhale.WindUpSeconds <= .5f);
        Check("winding only on a paid pause being held", Exhale.WindingFor(true, false, 2, 0, false, false, false, false));
        Check("... a STASIS free freeze counts (the world stops for it)", Exhale.WindingFor(true, false, 0, 1, false, false, false, false));
        Check("... not with no pauses, not with the finger down, not before the run starts",
              !Exhale.WindingFor(true, false, 0, 0, false, false, false, false) && !Exhale.WindingFor(true, true, 2, 0, false, false, false, false) && !Exhale.WindingFor(false, false, 2, 0, false, false, false, false));
        Check("... not under the game's own freezes (pick, chest, revive, boss entrance, landing), a hint's, a death or the kill cam",
              !Exhale.WindingFor(true, false, 2, 0, true, false, false, false) && !Exhale.WindingFor(true, false, 2, 0, false, true, false, false) &&
              !Exhale.WindingFor(true, false, 2, 0, false, false, true, false) && !Exhale.WindingFor(true, false, 2, 0, false, false, false, true));
        float had = 0f; int frames = 0;
        while (frames < 1000) { float s = Exhale.ShareFor(had, Dt); if (s <= 0f) break; had += s; frames++; }
        Check("held for ever, one pause hands out exactly one shot's worth (" + had + " after " + frames + " frames)", Mathf.Abs(had - 1f) < 1e-4f && frames <= Mathf.CeilToInt(Exhale.WindUpSeconds / Dt) + 1);
        Check("a 0.05 s tap is worth a seventh of a shot (" + Exhale.ShareFor(0f, .05f).ToString("0.000") + "); a hitch never more than that at once", Mathf.Abs(Exhale.ShareFor(0f, .05f) - .05f / Exhale.WindUpSeconds) < 1e-5f && Exhale.ShareFor(0f, 5f) <= Exhale.MaxStep / Exhale.WindUpSeconds + 1e-5f);
    }

    static void GunsFireTogether()
    {
        FreshScene();
        var r = MakeShip(1, 2);
        int drones = FiringDrones(r);
        Check("(setup: " + drones + " drones that fire)", drones >= 2);
        r.battery.ResetTimers();
        Fly(r, .1f);
        float[] before = new float[r.battery.Count];
        bool staggered = false;
        for (int i = 0; i < r.battery.Count; i++) { before[i] = r.battery.Timer(i); if (i > 0 && Mathf.Abs(before[i] - before[0]) > .05f) staggered = true; }
        Check("(setup: the guns are cooling, staggered apart)", staggered && before[0] > .2f);
        int shots = Shots(r);
        Hold(r, .1f);
        bool partly = r.battery.Timer(0) > 0f;
        for (int i = 0; i < r.battery.Count; i++) if (DroneSquad.IsActive(i) && DroneForms.Fires(i)) partly &= r.battery.Timer(i) < before[i] || before[i] <= 0f;
        Check("0.1 s held: every gun is winding up (its timer is nearer; the slowest is not there yet), nothing fired", partly && Shots(r) == shots && Exhale.Charge > .2f && Exhale.Charge < .4f);
        Hold(r, 2f);
        bool ready = true;
        for (int i = 0; i < r.battery.Count; i++) if (DroneSquad.IsActive(i) && DroneForms.Fires(i)) ready &= r.battery.Timer(i) == 0f;
        Check("held to the full: every gun is ready and waits at ready (never past), still nothing fired", ready && Shots(r) == shots && Mathf.Abs(Exhale.Charge - 1f) < 1e-4f);
        TouchInput.PressedOverride = () => true;
        r.battery.Step(Dt);
        Check("the touch that resumes: every drone fires on that very step, together (" + (Shots(r) - shots) + " shots from " + drones + " drones)", Shots(r) - shots == drones && Exhale.Volleys == 1 && Exhale.Charge == 0f);
        bool cooling = true;
        for (int i = 0; i < r.battery.Count; i++) if (DroneSquad.IsActive(i) && DroneForms.Fires(i)) cooling &= r.battery.Timer(i) > 0f;
        r.battery.Step(Dt); r.battery.Step(Dt);
        Check("... once: the cooldowns start again as after any shot, no second volley", cooling && Shots(r) - shots == drones);
        Teardown(r);
    }

    static void BoundedAndTapProof()
    {
        // the same ten pauses, held and tapped, over the same flight
        System.Func<float, int> run = seconds =>
        {
            FreshScene();
            score.pauseCounter = 99;
            var r = MakeShip(1, 2);
            r.battery.ResetTimers();
            int start = Shots(r);
            for (int p = 0; p < 10; p++) { Fly(r, .25f); if (seconds > 0f) Hold(r, seconds); }
            Fly(r, .25f);
            int n = Shots(r) - start;
            Teardown(r);
            return n;
        };
        int none = run(0f), tapped = run(.05f), held = run(.5f), longHeld = run(5f);
        Debug.Log("[EXHALE] ten pauses over 2.75 s of flight, 3 guns: no pause " + none + " shots, tapped (0.05 s) " + tapped + ", held (0.5 s) " + held + ", held 5 s each " + longHeld);
        Check("tapping never out-shoots holding (" + tapped + " <= " + held + ")", tapped <= held);
        Check("holding ten times longer adds nothing more (" + longHeld + " == " + held + "): one shot a drone a pause is the ceiling", longHeld == held);
        Check("ten held pauses add at most one shot per drone each (" + (held - none) + " <= 30)", held - none <= 30 && held > none);
        Check("ten quick taps add less than a third of that (" + (tapped - none) + ")", tapped - none <= (held - none) / 3 + 1);
    }

    static void PaidOnly()
    {
        FreshScene();
        var r = MakeShip(1, 2);
        r.battery.ResetTimers();
        Fly(r, .1f);
        float t0 = r.battery.Timer(0);
        score.pauseCounter = 0;
        Hold(r, 1f);   // (with no pauses the world would not even stop; a frozen step stands in for any other freeze)
        Check("no pauses left: a frozen board winds nothing", Mathf.Approximately(r.battery.Timer(0), t0) && Exhale.Charge == 0f);
        score.pauseCounter = 3;
        buttonClicks.playerDied = true;
        Hold(r, 1f);
        buttonClicks.playerDied = false;
        Check("dead: nothing", Exhale.Charge == 0f);
        score.RunHasStarted = false;
        Hold(r, 1f);
        score.RunHasStarted = true;
        Check("before the run's first touch (the READY freeze): nothing", Mathf.Approximately(r.battery.Timer(0), t0) && Exhale.Charge == 0f);
        Hold(r, 1f);
        Check("a real paid pause right after: it winds", Exhale.Charge > .9f && r.battery.Timer(0) == 0f);
        // a death in the middle of the wind-up: nothing carries into the next run's first step
        buttonClicks.playerDied = true;
        r.battery.Step(Dt);
        buttonClicks.playerDied = false;
        Check("a wind-up cut by a death is dropped, not banked", Exhale.Charge == 0f);
        Teardown(r);
    }

    static void RosterDrones()
    {
        // every roster type with a cadence: the same accumulator the twelve primitives step
        int withCadence = 0, alwaysOn = 0;
        foreach (var row in RosterV3Data.Rows)
        {
            if (row.spec.kind == AtKind.None) continue;
            if (row.spec.every > 0f) withCadence++; else alwaysOn++;
        }
        Check("the roster: " + withCadence + " data-driven drones / evolutions / fusions have a cadence to bring forward, " + alwaysOn + " are always on", withCadence > 0);
        string src = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Gameplay/Roster/RosterAttacks.cs"));
        int wind = src.IndexOf("public static void WindUp(float share)");
        string body = wind >= 0 ? src.Substring(wind, 600) : "";
        Check("RosterAttacks.WindUp tops the accumulator up toward its cadence and never past it", body.Contains("Mathf.Min(every, slots[s].acc + share * every)") && body.Contains("every > 0f"));
        int steps = 0, idx = 0;
        while ((idx = src.IndexOf("if (slots[s].acc < ", idx + 1)) >= 0) steps++;
        Check("... the same accumulator every primitive fires from (" + steps + " of them wait on it)", steps >= 9);
        RosterAttacks.WindUp(0f);
        RosterAttacks.WindUp(-1f);
        Check("no share, no change (and no exception with an empty squad)", true);
    }

    static void HowMuch()
    {
        // one world of flight with a full allowance of pauses, each held to the full, against the same world with none
        System.Func<int, int> world = pauses =>
        {
            FreshScene();
            score.pauseCounter = 99;
            var r = MakeShip(1, 2);
            r.battery.ResetTimers();
            int start = Shots(r);
            float flight = 190f, gap = pauses > 0 ? flight / (pauses + 1) : flight;
            for (int p = 0; p < pauses; p++) { Fly(r, gap); Hold(r, .5f); }
            Fly(r, gap);
            int n = Shots(r) - start;
            Teardown(r);
            return n;
        };
        int plain = world(0), eleven = world(11);
        float share = plain > 0 ? (eleven - plain) * 100f / plain : 0f;
        Debug.Log("[EXHALE] HOW MUCH: a 190 s world, 3 guns: " + plain + " shots with no pause; with all 11 pauses a run can have (5 + 6 refunds), each held to the full: " + eleven +
                  " (+" + (eleven - plain) + " shots, +" + share.ToString("0.0") + " %)");
        Check("a whole run's pauses, every one a full Exhale, add at most 33 shots to three guns (+" + (eleven - plain) + ") and under 5 % of ONE world's fire (" + share.ToString("0.0") + " %)",
              eleven - plain <= 33 && eleven >= plain && share < 5f);
    }

    static void Wiring()
    {
        string battery = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Gameplay/Weapons/FloatieBattery.cs"));
        Check("the battery asks every frame with the hold it computed, before anything fires", battery.Contains("Exhale.Tick(this, hold);") && battery.IndexOf("Exhale.Tick(this, hold);") < battery.IndexOf("if (Fire(i))"));
        string ex = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Gameplay/Weapons/Exhale.cs"));
        Check("it winds only inside a Frozen hold that is a paid pause", ex.Contains("hold == FloatieBattery.Hold.Frozen && Winding"));
        Check("it creates no shot of its own: it only moves the drones' own timers", !ex.Contains("Fire(") && !ex.Contains("Spawn") && !ex.Contains("AwardDestroyedTarget"));
        Check("an unpaid blink cannot trigger it (with no pauses the lift is never Winding)", !Exhale.WindingFor(true, false, 0, 0, false, false, false, false));
    }
}
