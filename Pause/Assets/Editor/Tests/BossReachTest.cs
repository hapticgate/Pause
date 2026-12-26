using System.Collections.Generic;
using UnityEngine;

// The lash a close-range drone throws at a boss (RosterAttacks.BossReach), in a real boss fight with six such drones: pooled and free of
// garbage, the world's cue colour (pink only in Space), never across the ship, and nothing while the world is paused, landing, or the boss
// is dying.
public static class BossReachTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[REACH] PASS  " : "[REACH] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    static readonly DroneType[] Squad = { DroneType.Corona, DroneType.OrbitBlade, DroneType.TeslaCoil, DroneType.MineLayer, DroneType.ArcWelder, DroneType.PrismRing };

    public static int Execute()
    {
        fails = 0;
        using (new TestHarness.Sandbox())
        {
            bool run = RunLevel.ForceForTests, wave2 = DroneWave2.ForceForTests;
            try
            {
                RunLevel.ForceForTests = true; DroneWave2.ForceForTests = true;
                WorldManager.SpireEnabled = true;
                Geometry();
                string reachOf = "";
                for (int id = 0; id < ShipId.Count; id++) reachOf += id + ":" + RosterAttacks.HullReach(id).ToString("0.00") + " ";
                Debug.Log("[REACH] hull reach by ship " + reachOf + "; in-game scale " + ShipScale.For("playLevel").ToString("0.00"));
                NoPink();
                for (int w = 0; w < WorldManager.LiveWorldCount; w++) Fight(w);
            }
            finally { RunLevel.ForceForTests = run; DroneWave2.ForceForTests = wave2; }
        }
        Debug.Log("[REACH] RESULT: " + (fails == 0 ? "PASS" : fails + " FAILED"));
        return fails;
    }

    static float Distance(Vector2 a, Vector2 b, Vector2 p)
    {
        Vector2 d = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(1e-8f, d.sqrMagnitude));
        return (a + d * t - p).magnitude;
    }

    static void Geometry()
    {
        Vector2 a = new Vector2(0f, -2f), b = new Vector2(0f, 3f);
        bool drawn = RosterAttacks.ClipOffHull(ref a, b, Vector2.zero, .5f);
        Check("a lash from under the ship starts past it", drawn && Mathf.Abs(a.y - .5f) < 1e-3f);
        a = new Vector2(2f, 0f);
        Check("one that misses the ship is drawn whole", RosterAttacks.ClipOffHull(ref a, b, Vector2.zero, .5f) && a.x == 2f);
        a = new Vector2(0f, -2f);
        Check("one that would end on the ship is not drawn", !RosterAttacks.ClipOffHull(ref a, Vector2.zero, Vector2.zero, .5f));
    }

    // Pink is Space's alone: no dart of any drone, in any world, is pink, rose or salmon (the MINELAYER family's own colour, lifted, was).
    static void NoPink()
    {
        Check("salmon, rose and magenta are pink; flame orange, gold, cyan and violet are not",
              RosterAttacks.Pinkish(new Color(.86f, .5f, .53f)) && RosterAttacks.Pinkish(new Color(1f, .6f, .75f)) && RosterAttacks.Pinkish(new Color(1f, .31f, .88f)) &&
              !RosterAttacks.Pinkish(new Color(1f, .55f, .15f)) && !RosterAttacks.Pinkish(new Color(1f, .86f, .35f)) && !RosterAttacks.Pinkish(new Color(.35f, 1f, .95f)) && !RosterAttacks.Pinkish(new Color(.72f, .61f, 1f)));
        string bad = "";
        for (int w = 0; w < WorldManager.Worlds.Length; w++)
            for (int i = 1; i < RosterV3Data.Count; i++)
            {
                var type = (DroneType)i;
                if (!RosterAttacks.ReachesBoss(type) && type != DroneType.Sapper && type != DroneType.Stormwall) continue;
                Color tail = RosterAttacks.ReachColour(type, w), head = RosterAttacks.ReachHead(type, w);
                if (RosterAttacks.Pinkish(tail) || RosterAttacks.Pinkish(head) || RosterAttacks.NearCue(tail, w)) bad += DroneTypes.Name(type) + " in world " + w + "; ";
            }
        Check("no dart's head or tail is pink or near the world's cue colour, for every drone that throws one, in every world" + (bad.Length > 0 ? " -- " + bad : ""), bad.Length == 0);
    }

    static void Fight(int world)
    {
        ShotFeelTest.FreshScene();
        ShotAtoms.BeginRun();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        PlayerPrefs.SetInt("spawnShip", 0);
        WorldManager.PinStartWorld(0);
        DroneBuild.BeginRun();
        DroneSquad.BeginRun(Squad.Length);
        for (int k = 0; k < 6 && DroneSquad.ActiveCount < Squad.Length; k++) DroneBuild.Recruit();
        for (int i = 0; i < Squad.Length; i++) DroneBuild.SetType(i, Squad[i], 4);
        ShotAtoms.SetDroneCount(DroneSquad.ActiveCount);
        startMenu.youAreInTutorial = false;
        HeartTierRun.BeginRun(true);
        PlayerPower.Override = -1f;

        var rig = new ShotFeelTest.Rig();
        rig.ship = new GameObject("ship", typeof(SpriteRenderer));
        rig.ship.transform.position = new Vector3(0f, -3f, 0f);
        rig.power = rig.ship.AddComponent<ShipPowerController>();
        rig.power.SendMessage("Awake");
        rig.power.SendMessage("Start");
        rig.gun = rig.ship.GetComponentInChildren<UltimateGun>();
        if (rig.gun != null) rig.gun.SendMessage("Awake");
        rig.battery = rig.ship.GetComponent<FloatieBattery>();
        rig.battery.SetLevel(2);
        int frame = 0;
        float step = Dt;
        PauseClock.Reset();
        PauseClock.StepOverride = () => step;
        PauseClock.FrameOverride = () => frame;
        float? scale = BossConfig.HealthScaleOverride;
        try
        {
            BossConfig.HealthScaleOverride = 60f;
            BossEncounter.Begin(world, null);
            var e = BossEncounter.Instance;
            e.Step(.1f, 1f);
            for (int i = 0; i < 400 && e.State == BossEncounter.Phase.Intro; i++) e.Step(.1f, 1f);
            string where = "world " + world + ": ";
            if (e.State != BossEncounter.Phase.Fight) { Check(where + "the boss fight is on", false); return; }
            RosterAttacks.ResetCounters();
            RosterAttacks.Reaches = 0;
            var ship = rig.ship.transform;
            float clear = RosterAttacks.HullReach(0) * ship.lossyScale.x;
            float nearest = 99f; int seen = 0, wrong = 0, drones = DroneSquad.ActiveCount;
            int lines0 = RosterAttacks.LiveLines, most = 0, back = 0, onHull = 0, together = 0; float closest = 99f;
            System.Action tick = () => { frame++; Time.timeScale = step > 0f ? 1f : 0f; rig.battery.Step(Dt); e.Step(Dt, 1f); };
            for (int n = 0; n < 60 * 12; n++)
            {
                // (the pilot sweeps the lane under the boss, sometimes well below it)
                ship.position = new Vector3(Mathf.Sin(n * .02f) * 1.8f, -3f + Mathf.Sin(n * .013f), 0f);
                int before = RosterAttacks.Reaches;
                tick();
                // every dart in the air: off the hull, and nearer the boss than it was a frame ago
                Vector2 bossAt = e.Actor.transform.position;
                most = Mathf.Max(most, RosterAttacks.LiveDarts);
                for (int k = 0; k < RosterAttacks.MaxDarts; k++)
                {
                    Vector2 dartAt;
                    bool on = RosterAttacks.DartAt(k, out dartAt);
                    if (on && ((Vector2)ship.position - dartAt).magnitude < clear - .02f) onHull++;
                    if (on) closest = Mathf.Min(closest, (dartAt - bossAt).magnitude);
                }
                if (RosterAttacks.Reaches - before > 1) together++;
                if (RosterAttacks.Reaches == before) continue;
                seen++;
                nearest = Mathf.Min(nearest, Distance(RosterAttacks.LastReachFrom, RosterAttacks.LastReachTo, ship.position));
                // it leaves the drone's side of the screen, far from the boss, and flies up
                if ((RosterAttacks.LastReachFrom - (Vector2)ship.position).magnitude > (RosterAttacks.LastReachFrom - bossAt).magnitude || RosterAttacks.LastReachTo.y <= RosterAttacks.LastReachFrom.y) back++;
                if (RosterAttacks.LastReachColour == BeamKeyline.CueColour(world) || RosterAttacks.NearCue(RosterAttacks.LastReachColour, world) || RosterAttacks.Pinkish(RosterAttacks.LastReachColour)) wrong++;
            }
            Check(where + "six close-range drones lash the boss from the row (" + RosterAttacks.Reaches + " lashes in 12 s by " + drones + ")", drones == 6 && RosterAttacks.Reaches >= 6 * 8);
            Check(where + "no dart wears the world's cue colour (the boss's own) or anything near it, and none is pink", seen > 0 && wrong == 0);
            Check(where + "a reach is never a line: it draws none (" + RosterAttacks.LiveLines + " lines live, " + lines0 + " before), it is a dart in the air (up to " + most + " at once)", RosterAttacks.LiveLines <= lines0 && most >= 1 && most <= RosterAttacks.MaxDarts);
            Check(where + "every dart leaves from beside the ship and flies up to the boss (" + seen + " thrown, " + back + " the wrong way; the nearest came within " + closest.ToString("0.00") + " of the boss)", seen > 0 && back == 0 && closest < 1.5f);
            Check(where + "the drones throw one after another, never two on one frame (" + together + ")", together == 0);
            Check(where + "the darts land: the reach takes its share off the boss", RosterAttacks.BossReachDealtBy(1) > 0f || RosterAttacks.BossReachDealtBy(0) > 0f || RosterAttacks.BossReachDealtBy(2) > 0f);
            Check(where + "no dart is over the ship (" + onHull + " frames; its path's nearest " + nearest.ToString("0.00") + ", hull " + clear.ToString("0.00") + ")", nearest >= clear - .01f && onHull == 0);

            // garbage: warm the pools, then the lash itself
            int lines = RosterAttacks.LiveLines;
            var reach = typeof(RosterAttacks).GetMethod("BossReach", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var call = (System.Action<float, Vector2, FloatieBattery>)System.Delegate.CreateDelegate(typeof(System.Action<float, Vector2, FloatieBattery>), reach);
            Vector2 at = ship.position;
            for (int k = 0; k < 60; k++) call(RosterAttacks.ReachEvery, at, rig.battery);
            int was = RosterAttacks.Reaches;
            long bytes = System.GC.GetAllocatedBytesForCurrentThread();
            for (int k = 0; k < 60; k++) call(RosterAttacks.ReachEvery, at, rig.battery);
            long used = System.GC.GetAllocatedBytesForCurrentThread() - bytes;
            int shots = RosterAttacks.Reaches - was;
            Check(where + shots + " lashes allocate nothing to speak of (" + used + " bytes)", shots == 360 && used < shots * 8);
            Check(where + "the lines are pooled (never more than the pool: " + RosterAttacks.LiveLines + " of " + RosterAttacks.LinePool + ")", RosterAttacks.LiveLines <= RosterAttacks.LinePool);

            // paused (and the boss drain, which holds the same freeze)
            was = RosterAttacks.Reaches; step = 0f;
            for (int n = 0; n < 600; n++) tick();
            Check(where + "nothing lashes while the world is frozen", RosterAttacks.Reaches == was);
            {
                // (a dart in the air holds still with the world)
                Vector2 held0, held1; bool a0 = RosterAttacks.DartAt(0, out held0);
                tick();
                bool a1 = RosterAttacks.DartAt(0, out held1);
                Check(where + "a dart in the air holds still while the world is frozen", a0 == a1 && (held0 - held1).sqrMagnitude < 1e-8f);
            }
            step = Dt; Time.timeScale = 1f;

            // landing
            for (int n = 0; n < 600; n++) RosterAttacks.Step(Dt, FloatieBattery.Hold.Transition, ship.position, 0, rig.battery);
            Check(where + "nothing lashes while the ship lands, and no dart is left in the air", RosterAttacks.Reaches == was && RosterAttacks.LiveDarts == 0);

            // the boss dies: the outro and its slow motion
            var body = e.Actor.BodyHitbox.GetComponent<BossTarget>();
            for (int n = 0; n < 2000 && e.State == BossEncounter.Phase.Fight; n++) { body.TakeShipAttack(0, 500f, body.transform.position); tick(); }
            was = RosterAttacks.Reaches;
            int outro = 0;
            for (int n = 0; n < 600 && e.State == BossEncounter.Phase.Outro; n++) { tick(); outro++; }
            Check(where + "nothing lashes at a dying boss and no dart is left in the air (" + outro + " frames of the outro)", outro > 60 && RosterAttacks.Reaches == was && RosterAttacks.LiveDarts == 0);
        }
        catch (System.Exception ex) { Check("world " + world + ": no exception " + ex, false); }
        finally
        {
            BossConfig.HealthScaleOverride = scale;
            PauseClock.StepOverride = null;
            PauseClock.FrameOverride = null;
            ShotFeelTest.Teardown(rig);
            WorldManager.ClearReplayWorld();
            EnemyShove.Clear();
            BossSlowMo.Reset();
            BossEncounter.ResetRun();
            Time.timeScale = 1f;
        }
    }
}
