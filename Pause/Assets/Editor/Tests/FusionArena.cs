using System.Collections.Generic;
using UnityEngine;

// THE FUSION ARENA: the real attack code (the ship's battery, DroneForms, RosterAttacks, the guns), flown the same way for every drone, so
// what a drone, an evolution and a fusion land can be set side by side (FusionPower, FusionCalibData). Two arenas, Seconds each at 60 fps:
//   DUEL    one big sturdy target above the ship (a boss in front of it)
//   CROWD   eight ordinary enemies round the ship: two close in, three ahead, three behind
// A dead enemy is back at once and every enemy is put back on its spot once a second (a tug or a freeze must not pile them up), so the
// arena is the same for the whole flight. The measure is RosterAttacks.DealtBy: damage landed, whatever was left of the enemy.
public static class FusionArena
{
    public const float Seconds = 30f, Dt = 1f / 60f, DuelRadius = 1.8f, CrowdRadius = .3f;
    // (a boss-sized target: wider than the squad flies, so a drone on the wing lands what one on the nose does; its near edge 1.4
    //  above the ship, where a pilot keeps a boss)
    public static readonly Vector2[] Duel = { new Vector2(0f, 3.2f) };
    // two close in (one on the spot a pause point defaults to, just above the ship), one ahead, two at the top of the ship's lane (where
    // enemies come in, and where a lane-top field or mine stands: their y is set from the view), three behind, under the whole squad
    public static readonly Vector2[] Crowd =
    {
        new Vector2(0f, 1.25f), new Vector2(1.1f, .5f), new Vector2(0f, 2.5f),
        new Vector2(.35f, TopOfLane), new Vector2(-.35f, TopOfLane), new Vector2(-.9f, -1.1f), new Vector2(0f, -1.5f), new Vector2(.9f, -1.1f),
    };
    const float TopOfLane = 99f, TopInset = .35f;
    public const int DummyHearts = 1000000;   // nothing in the arena dies: a kill and a fresh enemy inside a ring would be hit again every frame

    static void On(int slots)
    {
        RunLevel.ForceForTests = true;
        DroneWave2.ForceForTests = true; DroneWave2.ForceOffForTests = false;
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

    public static void Off()
    {
        RunLevel.ForceForTests = false;
        DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
        DroneMissiles.ReleaseAll(); DroneMines.ReleaseAll(); DroneAfflictions.ReleaseAll();
        RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
    }

    static bool Alive(GameObject go)
    {
        if (go == null) return false;
        var t = go.GetComponent<ClearTarget>();
        return t != null && t.enabled && go.activeInHierarchy;
    }

    // A ship with this many drones (open Pickets) is built, arm dresses the squad (DroneBuild calls; it may add a slot by fusing), and
    // the flight's damage a second by slot is written to perSecond.
    public static void Fly(int slots, System.Action arm, bool crowd, float[] perSecond, float seconds = Seconds)
    {
        ShotFeelTest.FreshScene();
        On(slots);
        var r = ShotFeelTest.MakeShip(1, 0, slots, true);
        var spots = crowd ? Crowd : Duel;
        var live = new GameObject[spots.Length];
        try
        {
            DroneBuild.Sync();
            arm();
            r.battery.Refresh();
            r.battery.Step(Dt);
            RosterAttacks.ResetCounters();
            Random.InitState(1225);
            Vector2 c = r.ship.transform.position;
            float top = ShipTargets.View(0f).yMax;
            if (top > 1e3f || top < c.y + 2f) top = c.y + 5f;
            int frames = Mathf.RoundToInt(seconds / Dt);
            for (int f = 0; f < frames; f++)
            {
                for (int e = 0; e < spots.Length; e++)
                {
                    if (!Alive(live[e]))
                    {
                        if (live[e] != null) Object.DestroyImmediate(live[e]);
                        live[e] = new GameObject("~arenaEnemy") { tag = "Enimey" };
                        live[e].transform.position = Spot(c, spots[e], top);
                        ClearTarget.Ensure(live[e]).SetRadius(crowd ? CrowdRadius : DuelRadius);
                        live[e].AddComponent<EnemyHearts>().Init(DummyHearts);
                    }
                    // once a second it is put back on its spot; every third second it is away for one frame and "arrives" again, so a drone
                    // that strikes what ENTERS its reach (a coil's ring) is measured too
                    else if ((f + e * 20) % 180 == 0) live[e].transform.position = new Vector3(60f, 60f, 0f);
                    else if ((f + e * 20) % 60 <= 1) live[e].transform.position = Spot(c, spots[e], top);
                }
                r.battery.Step(Dt);
            }
            for (int s = 0; s < perSecond.Length; s++) perSecond[s] = RosterAttacks.DealtBy(s) / seconds;
        }
        finally
        {
            foreach (var g in live) if (g != null) Object.DestroyImmediate(g);
            ShotFeelTest.Teardown(r);
            Off();
        }
    }

    // A REAL ELITE parked 3.2 above the ship (it neither flies nor fights back) and the squad's fire: seconds until it is dead, or cap.
    public static float EliteSeconds(int slots, System.Action arm, EliteDef def, float cap, out int startQuarters, out int leftQuarters)
    {
        ShotFeelTest.FreshScene();
        On(slots);
        var r = ShotFeelTest.MakeShip(1, 0, slots, true);
        startQuarters = 0; leftQuarters = 0;
        try
        {
            DroneBuild.Sync();
            arm();
            r.battery.Refresh();
            r.battery.Step(Dt);
            RosterAttacks.ResetCounters();
            Random.InitState(1225);
            EliteSystem.PlayerOverride = r.ship.transform;
            Vector2 c = r.ship.transform.position;
            var e = EliteShip.CreateInPlay(def, c + new Vector2(0f, 3.2f));
            e.AttackCooldown = 999f;
            e.JoinDogfight();
            EliteSystem.Step(Dt);
            Vector3 park = c + new Vector2(0f, 3.2f);
            startQuarters = e.TotalQuarters;
            int frames = Mathf.RoundToInt(cap / Dt);
            for (int f = 0; f < frames; f++)
            {
                if (e == null || e.State == EliteState.Dead || e.TotalQuarters <= 0) return f * Dt;
                e.transform.position = park;
                r.battery.Step(Dt);
            }
            leftQuarters = e != null ? e.TotalQuarters : 0;
            return cap;
        }
        finally
        {
            EliteSystem.Clear();
            EliteSystem.PlayerOverride = null;
            EliteFight.Reset();
            ShotFeelTest.Teardown(r);
            Off();
        }
    }

    static Vector3 Spot(Vector2 ship, Vector2 offset, float top)
    {
        return offset.y >= TopOfLane ? new Vector3(ship.x + offset.x, top - TopInset, 0f) : new Vector3(ship.x + offset.x, ship.y + offset.y, 0f);
    }

    // A FUSION MADE BY THE REAL MERGE FROM ITS TWO E3 EVOLUTIONS, AND FLOWN: the parents alone first (as they stood: a fusion that marks the
    // target or buffs the squad lifts them too once it flies, and that is its gain, not theirs), then the three together. full: TWIN and
    // CRIT at L7 on both parents where they fit. On the arena of the fusion's job, or the other one when nothing lands there.
    // Returns the fusion's damage over its stronger parent's (0: no parent landed anything).
    public static float MergeRatio(DroneTypes.Combo f, bool full, out float fusion, out float parent, out bool raised)
    {
        int fusionSlot = -1; bool wasRaised = false;
        System.Action parents = () =>
        {
            DroneBuild.SetType(0, f.a, DroneTypes.EvoMaxLevel); DroneBuild.SetType(1, f.b, DroneTypes.EvoMaxLevel);
            if (full) for (int s = 0; s < 2; s++) { if (DroneBuild.Fits(s, DroneType.Twin)) DroneBuild.AddModule(s, DroneType.Twin, 7); if (DroneBuild.Fits(s, DroneType.Crit)) DroneBuild.AddModule(s, DroneType.Crit, 7); }
        };
        System.Action merged = () => { parents(); DroneBuild.FuseLegendary(f, out fusionSlot); wasRaised = DroneBuild.Raised(fusionSlot); };
        bool crowd = FusionPower.CrowdJob(f.type);
        fusion = 0f; parent = 0f;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            Fly(3, parents, crowd, many);
            parent = Mathf.Max(many[0], many[1]);
            Fly(3, merged, crowd, many);
            fusion = fusionSlot >= 0 ? many[fusionSlot] : 0f;
            if (parent > .05f && fusion > .05f) break;
            crowd = !crowd;
        }
        raised = wasRaised;
        return parent > .05f ? fusion / parent : 0f;
    }

    // A GUN WITH ITS EVOLUTION MODULE AND TWIN (both L7, or TWIN at twin) THAT EVOLVES: what the evolution lands over what the gun landed,
    // on the big target when both land there, else in the crowd.
    public static float EvolveRatio(DroneTypes.Combo evo, int twin, out float gun, out float evolved, out bool raised)
    {
        bool wasRaised = false;
        System.Action before = () => { DroneBuild.SetType(1, evo.a, 7); DroneBuild.AddModule(1, evo.b, 7); if (evo.b != DroneType.Twin) DroneBuild.AddModule(1, DroneType.Twin, twin); };
        System.Action after = () => { before(); int a, b; DroneBuild.Fuse(evo, out a, out b); wasRaised = DroneBuild.Raised(1); };
        Fly(2, before, false, many); float gunDuel = many[1];
        Fly(2, after, false, many); float evoDuel = many[1];
        gun = gunDuel; evolved = evoDuel;
        if (!(gunDuel > .05f && evoDuel > .05f))
        {
            Fly(2, before, true, many); gun = many[1];
            Fly(2, after, true, many); evolved = many[1];
        }
        raised = wasRaised;
        return gun > .05f ? evolved / gun : 0f;
    }
    static readonly float[] many = new float[DroneSquad.Capacity];

    static readonly float[] one = new float[DroneSquad.Capacity];

    // What one drone of this type lands a second at this level with no module (beside an open Picket, which is not counted).
    // (berth 0 is the drone on the ship's nose, berth 1 one on its wing: what a drone lands depends on where it flies, so both are flown)
    public static float Measure(DroneType t, int level, bool crowd, int berth = 1)
    {
        Fly(2, () => DroneBuild.SetType(berth, t, level), crowd, one);
        return one[berth];
    }
    public static void Measure(DroneType t, int level, bool crowd, out float high, out float low)
    {
        float nose = Measure(t, level, crowd, 0), wing = Measure(t, level, crowd, 1);
        high = Mathf.Max(nose, wing); low = Mathf.Min(nose, wing);
    }
}
