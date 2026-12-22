using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// The ship's own dust pull (DustReach, MagnetPull.AmbientStep): star dust inside the base radius flies in and is caught,
// dust outside is left alone, the Scavenger / Tractor / Salvage Fleet widen the same radius additively under one cap, and
// nothing but star dust is drawn in.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod DustReachTest.Run
public static class DustReachTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DR] PASS  " : "[DR] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Rules();
            Pull();
            DustOnly();
            Wiring();
        }
        finally { ClearTarget.Live.Clear(); }
        Debug.Log("[DR] failures: " + fails);
        return fails;
    }

    static void Rules()
    {
        float b = DustReach.BaseRadius, cap = DustReach.MaxRadius;
        Check("the base radius is 1.2 u, in world units (about 1.5 hulls of the 0.78 u flown hull), the cap 6 u",
              Mathf.Approximately(b, 1.2f) && Mathf.Approximately(cap, 6f) && b > ShipHitbox.PickupRadius * ShipScale.Main * 2f && b < cap);
        Check("no source: the base radius", Mathf.Approximately(DustReach.RadiusFor(0f, 0f, 0f), b) && Mathf.Approximately(DustReach.Radius, b));
        Check("sources ADD to the base: Scavenger L1 (+1.4) and a Tractor (+0.7) stack to 3.3",
              Mathf.Approximately(DustReach.RadiusFor(1.4f, 0f, 0f), b + 1.4f) &&
              Mathf.Approximately(DustReach.RadiusFor(1.4f, .7f, 0f), b + 1.4f + .7f) &&
              Mathf.Approximately(DustReach.RadiusFor(0f, 0f, DustReach.FleetBonus), b + DustReach.FleetBonus));
        Check("the cap holds however much stacks (a screen-wide Scavenger, a full Tractor, a Fleet)",
              Mathf.Approximately(DustReach.RadiusFor(99f, 2.45f, 3f), cap) && Mathf.Approximately(DustReach.RadiusFor(DustReach.ScavengerBonus(DroneTypes.MasteryLevel), 2.45f, 3f), cap) &&
              Mathf.Approximately(DustReach.RadiusFor(0f, 0f, 99f), cap));
        Check("a negative bonus never shrinks the base", Mathf.Approximately(DustReach.RadiusFor(-3f, -1f, -2f), b));
        Check("the Scavenger's bonus is its reach ladder: 0 when not flying, +1.4 at L1, never above the cap",
              DustReach.ScavengerBonus(0) == 0f && Mathf.Approximately(DustReach.ScavengerBonus(1), DroneWave2Tuning.MagnetReach[1]) &&
              DustReach.ScavengerBonus(DroneTypes.MasteryLevel) <= DustReach.MaxRadius);
        Check("the Scavenger stays meaningful: even L1 more than doubles the base reach",
              DustReach.RadiusFor(DustReach.ScavengerBonus(1), 0f, 0f) > b * 2f);
        Check("the Tractor's text and bonus agree: +0.35 u a level",
              Mathf.Approximately(RosterTexts.TractorReach(2), .7f) && RosterTexts.TractorReach(7) <= 2.45f + 1e-4f);
        NearScreen();
        float rim = DustReach.PullSpeed(b, b), mid = DustReach.PullSpeed(b * .5f, b), hull = DustReach.PullSpeed(0f, b);
        Check("the pull accelerates as the piece falls in: rim " + rim.ToString("0.0") + " < mid " + mid.ToString("0.0") + " < hull " + hull.ToString("0.0") + " u/s",
              rim < mid && mid < hull && Mathf.Approximately(rim, DustReach.EdgeSpeed) && Mathf.Approximately(hull, MagnetPull.DustSpeedEnd));
    }

    // Scavenger L5+ and Salvage Fleet: 85% of the view height, view-relative; everything else keeps the 6 u cap.
    static void NearScreen()
    {
        float h25 = 17.4f, h19 = 13.2f, h10 = 10f;   // the camera's view height at 1080x2520, 1080x1920, 948x1048 / wide
        Check("near-screen radius = 85% of the view height: 1080x2520 " + DustReach.NearScreenRadius(h25).ToString("0.0") + " u, 1080x1920 " + DustReach.NearScreenRadius(h19).ToString("0.0") +
              " u, 948x1048 and wide " + DustReach.NearScreenRadius(h10).ToString("0.0") + " u",
              Mathf.Abs(DustReach.NearScreenRadius(h25) - 14.79f) < .05f && Mathf.Abs(DustReach.NearScreenRadius(h19) - 11.22f) < .05f && Mathf.Approximately(DustReach.NearScreenRadius(h10), 8.5f));
        Check("a no-camera view (huge) is clamped to the 20 u view: never an unbounded pull",
              Mathf.Approximately(DustReach.NearScreenRadius(1000f), .85f * MagnetCombo.MaxViewHeight) && Mathf.Approximately(DustReach.NearScreenRadius(0f), .85f * MagnetCombo.MinViewHeight));
        Check("a top-tier source lifts the cap to the near-screen radius; without one, even a full stack stays at the 6 u cap",
              Mathf.Approximately(DustReach.RadiusFor(99f, 2.45f, 3f, false, h25), DustReach.MaxRadius) &&
              Mathf.Approximately(DustReach.RadiusFor(99f, 0f, 0f, true, h25), DustReach.NearScreenRadius(h25)) &&
              Mathf.Approximately(DustReach.RadiusFor(0f, 0f, DustReach.FleetBonus, true, h19), DustReach.NearScreenRadius(h19)));
        Check("a top tier never shrinks below what the bonuses give (a short view)",
              DustReach.RadiusFor(0f, 0f, 0f, true, 0f) >= DustReach.BaseRadius);
        Check("only the Scavenger's whole-screen tiers (L5 and up) count as a top tier",
              !DustReach.WholeScreenTier(0) && !DustReach.WholeScreenTier(1) && !DustReach.WholeScreenTier(DroneTypes.FromOld(4)) &&
              DustReach.WholeScreenTier(DroneTypes.FromOld(5)) && DustReach.WholeScreenTier(DroneTypes.MasteryLevel) && !DustReach.TopTier);
        // the pull itself: dust 10 u out is not touched at the 6 u cap, is drawn in at the near-screen radius
        var ship = NewShip();
        var pull = MagnetPull.Ensure(ship);
        var far = Pickup("smStar1", ship.transform.position + new Vector3(0f, 10f, 0f));
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        ShotAtoms.BeginRun(3);
        DroneBuild.BeginRun();
        for (int i = 0; i < 3; i++) DroneSquad.CollectCore(DroneMode.Straight);
        pull.AmbientStep(.05f);
        Check("without a top tier a piece 10 u away stays put", pull.AmbientLast == 0 && Mathf.Approximately(DustReach.Radius, DustReach.BaseRadius));
        DroneBuild.SetType(0, DroneType.Magnet, DroneTypes.MasteryLevel);
        float y0 = far.transform.position.y;
        pull.AmbientStep(.05f);
        Check("with a Scavenger at the top tier flying, the real pull draws that piece in (radius " + DustReach.Radius.ToString("0.0") + " u)",
              DustReach.TopTier && pull.AmbientLast == 1 && far.transform.position.y < y0 - .2f);
        DroneBuild.BeginRun();
        for (int i = 0; i < 3; i++) DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.SetType(0, DroneType.SalvageFleet, 1);
        far.transform.position = ship.transform.position + new Vector3(0f, 10f, 0f);
        pull.AmbientStep(.05f);
        Check("so does a Salvage Fleet", DroneBuild.ActiveLevel(DroneType.SalvageFleet) > 0 && DustReach.TopTier && pull.AmbientLast == 1);
        Check("the Scavenger's reach table has a row for every level the top-tier test reads", DroneTypes.MasteryLevel < DroneWave2Tuning.MagnetReach.Length);
        DroneBuild.BeginRun();   // (leave no squad behind for the tests after this one)
        RunLevel.ForceForTests = false;
        Object.DestroyImmediate(ship);
        ClearTarget.Live.Clear();
    }

    static GameObject NewShip()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ClearTarget.Live.Clear();
        buttonClicks.playerDied = false;
        var ship = new GameObject("~dustShip");
        ship.transform.position = new Vector3(0f, -3f, 0f);
        return ship;
    }

    static GameObject Pickup(string name, Vector3 at)
    {
        var go = new GameObject(name);
        go.tag = "pickUp";
        go.transform.position = at;
        var ct = ClearTarget.Ensure(go);
        if (!ClearTarget.Live.Contains(ct)) ClearTarget.Live.Add(ct);
        return go;
    }

    static float Dist(GameObject a, GameObject b) { return ((Vector2)(a.transform.position - b.transform.position)).magnitude; }

    static void Pull()
    {
        var ship = NewShip();
        var pull = MagnetPull.Ensure(ship);
        Check("an idle pull is added without starting one (not running, no magnet active)", !pull.Running && !MagnetPull.MagnetRunning && MagnetPull.Active != pull);
        var inside = Pickup("smStar1", ship.transform.position + new Vector3(1.0f, 0f, 0f));
        var outside = Pickup("smStar1", ship.transform.position + new Vector3(1.5f, 0f, 0f));
        var edgeBig = Pickup("LargeStar1", ship.transform.position + new Vector3(0f, 1.1f, 0f));
        float d0 = Dist(inside, ship), o0 = Dist(outside, ship), e0 = Dist(edgeBig, ship);
        pull.AmbientStep(.05f);
        Check("dust inside the base radius moves toward the hull, dust outside does not",
              Dist(inside, ship) < d0 - .1f && Dist(outside, ship) == o0 && Dist(edgeBig, ship) < e0 - .1f && pull.AmbientLast == 2);
        float last = Dist(inside, ship), gain1 = d0 - last;
        pull.AmbientStep(.05f);
        float gain2 = last - Dist(inside, ship);
        Check("it speeds up as it nears (" + gain1.ToString("0.00") + " then " + gain2.ToString("0.00") + " u in the same time)", gain2 > gain1);
        for (int i = 0; i < 40; i++) pull.AmbientStep(.05f);
        Check("it reaches the hull (inside the catch reach) and the outside piece is still where it was",
              Dist(inside, ship) < ShipHitbox.PickupRadius * ShipScale.Main && Dist(outside, ship) == o0);
        // a piece that was outside comes in once it drifts inside
        outside.transform.position = ship.transform.position + new Vector3(1.1f, 0f, 0f);
        float before = Dist(outside, ship);
        pull.AmbientStep(.05f);
        Check("a piece that drifts across the rim is drawn in", Dist(outside, ship) < before - .1f);
        // a running pull takes over and the ambient stands down
        var far = Pickup("smStar1", ship.transform.position + new Vector3(2f, 3f, 0f));
        MagnetPull.Begin(ship);
        pull.AmbientStep(.05f);
        Check("while a magnet atom runs, the ambient pull stands down (the atom hauls everything itself)", pull.AmbientLast == 0 && Dist(far, ship) > 3f);
        Object.DestroyImmediate(ship);
        ClearTarget.Live.Clear();
    }

    static void DustOnly()
    {
        var ship = NewShip();
        var pull = MagnetPull.Ensure(ship);
        var atom = Pickup("atom3a", ship.transform.position + new Vector3(.6f, 0f, 0f));
        var heart = Pickup("heartPickup", ship.transform.position + new Vector3(0f, .8f, 0f));
        var enemy = new GameObject("enemy"); enemy.tag = "Enimey"; enemy.transform.position = ship.transform.position + new Vector3(-.7f, 0f, 0f);
        ClearTarget.Ensure(enemy);
        var a0 = atom.transform.position; var h0 = heart.transform.position; var e0 = enemy.transform.position;
        for (int i = 0; i < 10; i++) pull.AmbientStep(.05f);
        Check("atoms, other pickups and enemies are not drawn in by the ship's own pull",
              atom.transform.position == a0 && heart.transform.position == h0 && enemy.transform.position == e0 && pull.AmbientLast == 0);
        var bit = Pickup("smStar1", ship.transform.position + new Vector3(.9f, 0f, 0f));
        pull.AmbientStep(.05f);
        Check("star dust is", pull.AmbientLast == 1);
        buttonClicks.playerDied = true;
        var b1 = bit.transform.position;
        pull.AmbientStep(.05f);
        buttonClicks.playerDied = false;
        Check("nothing is pulled once the ship is dead", bit.transform.position == b1);
        Object.DestroyImmediate(ship);
        ClearTarget.Live.Clear();
    }

    static void Wiring()
    {
        string hb = File.ReadAllText("Assets/Scripts/Ship/ShipHitbox.cs");
        string drone = File.ReadAllText("Assets/Scripts/Gameplay/Drones/DroneForms.cs");
        string tractor = File.ReadAllText("Assets/Scripts/Gameplay/Roster/RosterAttacks.cs");
        Check("the flown ship gets the pull component (ShipHitbox), and the Scavenger and Tractor loops leave star dust to it",
              hb.Contains("MagnetPull.Ensure(gameObject)") && drone.Contains("MagnetPull.IsDustTarget(t)") && tractor.Contains("MagnetPull.IsDustTarget(t)"));
        Check("the Scavenger's L1 and L5 lines and the Tractor's line read the dust pull",
              DroneWave2Tuning.Line(DroneType.Magnet, 1).Contains("DUST PULL") && DroneWave2Tuning.Line(DroneType.Magnet, DroneTypes.FromOld(5)).Contains("NEAR THE WHOLE SCREEN") &&
              !DroneWave2Tuning.Line(DroneType.Magnet, DroneTypes.FromOld(5)).Contains("HALF-SCREEN") &&
              RosterTexts.Line(DroneType.Tractor, 3).Contains("DUST") && RosterTexts.Line(DroneType.SalvageFleet, 1).Contains("NEAR-SCREEN"));
        AtlasLogEntry entry = null;
        foreach (var e in AtlasLogCatalogue.All) if (e.id == "atom_stardust") entry = e;
        Check("the Atlas Log's Star Dust entry explains the pull", entry != null && entry.lore.Contains("drawn in on its own") && entry.lore.Contains("Scavenger"));
    }
}
