using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;

// LEAVING A WORLD (player report: two landings after the first boss, chest rewards only on the next world, the old
// world's mines and dust still on screen on the way down):
//
//   1  one gateway per level end: a vault taken after a boss holds the gateway until its rewards are done, then it
//      opens once; flying on into the next world never opens a second planetfall or lift-off
//   2  a hold is called off by a world change
//   3  a box's reward opens on the first frame after its opening, inside the first run's gap, on the planet's approach
//      and ahead of a banked level-up; a level-up alone still waits
//   4  a box still uncollected when the ship reaches the planet is opened and shown before the descent
//   5  at the commit and the switch the board is empty: dust credited once, one-off rewards granted, the rest gone
public static class LandingCleanTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[LANDING] PASS  " : "[LANDING] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
    const BindingFlags Stat = BindingFlags.NonPublic | BindingFlags.Static;
    const float Dt = 1f / 60f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        RandomUpgrades.Enabled = false;   // these are the card flow's tests (RandomUpgradesTest has the random one)
        try
        {
            OneGateway();
            StaleHold();
            RewardsAtOnce();
            BoxBeforeTheDescent();
            CleanBoard();
        }
        finally
        {
            Gone();
            WorldManager.HoldInEditModeForTests = false;
            LiftoffCatalog.Enabled = true;
            PortalPressure.Reset();
            DronePicks.BeginRun();
            DroneChestPickup.ClearLive();
            BossEncounter.ResetRun();
            RunLoop.Reset();
            buttonClicks.playerDied = false;
        }
        Debug.Log("[LANDING] failures: " + fails);
        return fails;
    }

    // ---- fixtures ------------------------------------------------------------

    static ShotAtomsTest.Rig2 Scene()
    {
        Gone();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        RunLoop.Reset();
        PortalPressure.Reset();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.aspect = 1080f / 2340f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2340);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        Time.timeScale = 1f;
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = false;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        foreach (var h in FirstTimeHints.Table) FirstTimeHints.MarkSeen(h.id);
        FirstFlightRamp.Reset();
        RunLevel.ForceForTests = true;
        DroneChestPickup.BoxesGift = false;   // (the pick path: one Choose per card screen)
        ShotAtoms.BeginRun(3);
        DronePicks.BeginRun();
        DroneChestPickup.ClearLive();
        DustDrops.BeginRun();
        score.RunHasStarted = true;
        score.paysRealDust = false;
        LiftoffCatalog.Enabled = false;   // (the gateway is the planetfall itself)
        WorldManager.HoldInEditModeForTests = true;
        var rig = ShotAtomsTest.SpawnShip();
        rig.ship.transform.position = new Vector3(0f, -3f, 0f);
        rig.ship.AddComponent<movePlayer>();
        return rig;
    }

    static WorldManager World()
    {
        var wm = new GameObject("~WorldManager").AddComponent<WorldManager>();
        wm.SendMessage("Awake");
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(wm, wm.WorldDistance);
        typeof(WorldManager).GetField("levelBegun", Inst).SetValue(wm, true);
        return wm;
    }

    // The level flown and the boss dealt with: the real EndLevel path.
    static void FinishLevel(WorldManager wm)
    {
        typeof(BossEncounter).GetField("doneWorld", Stat).SetValue(null, WorldManager.CurrentIndex);
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(wm, 0f);
        wm.EndLevel();
    }

    static void Gone()
    {
        if (Planetfall.Live != null) Object.DestroyImmediate(Planetfall.Live.gameObject);
        if (Liftoff.Live != null) Object.DestroyImmediate(Liftoff.Live.gameObject);
        foreach (var p in Object.FindObjectsByType<Portal>(FindObjectsSortMode.None)) Object.DestroyImmediate(p.gameObject);
    }

    static int Planetfalls() { return Object.FindObjectsByType<Planetfall>(FindObjectsSortMode.None).Length; }

    // The pilot takes every card on offer and presses to fly on.
    static void TakeRewards()
    {
        for (int i = 0; i < 40 && (DronePicks.IsOpen || DronePicks.BoxPending); i++)
        {
            if (!DronePicks.IsOpen) DronePicks.TryOpen();
            if (DronePicks.IsOpen) DronePicks.Choose(0);
        }
        DronePicks.TickFinger(false);
        DronePicks.TickFinger(true);
        DronePicks.TickFinger(false);
    }

    static void Descend(Planetfall p)
    {
        for (int i = 0; i < (int)(12f / Dt) && p != null && p.State != Planetfall.Stage.Done; i++) p.Step(Dt);
    }

    // ---- 1 --------------------------------------------------------------------

    static void OneGateway()
    {
        var rig = Scene();
        var wm = World();
        var vault = DroneChestPickup.Spawn(PickSource.BossVault, new Vector3(0f, 1f, 0f));
        FinishLevel(wm);
        Check("a vault is up at the level's end: the gateway holds", wm.HoldingForRewards && !wm.PortalIsOpen && Planetfalls() == 0);
        for (int i = 0; i < 120; i++) wm.Tick(Dt);
        Check("... and flying on asks for no other", !wm.PortalIsOpen && Planetfalls() == 0);
        vault.GetComponent<DroneChestPickup>().Open();
        wm.StepHold(Dt);
        wm.EndLevel();
        Check("the box is opened but its reward not yet shown: still holding", wm.HoldingForRewards && !wm.PortalIsOpen && Planetfalls() == 0);
        Check("the reward opens at once", DronePicks.TryOpen() && DronePicks.IsOpen);
        wm.StepHold(Dt);
        Check("... a reward on screen holds the gateway", !wm.PortalIsOpen);
        TakeRewards();
        bool released = wm.StepHold(Dt);
        var first = Planetfall.Live;
        Check("rewards taken: the gateway opens, once", released && wm.PortalIsOpen && first != null && Planetfalls() == 1);
        wm.EndLevel();
        wm.StepHold(1f);
        Check("asking again changes nothing", Planetfall.Live == first && Planetfalls() == 1 && Liftoff.Live == null);
        Check("the ship goes down", first.Commit(rig.ship.transform));
        Descend(first);
        for (int i = 0; i < 300; i++) wm.Tick(Dt);
        wm.StepHold(DroneChestPickup.MaxHoldSeconds + 1f);
        Check("on the next world there is no second landing", WorldManager.CurrentIndex == 1 && !wm.PortalIsOpen && !wm.HoldingForRewards &&
              Planetfall.Live == null && Planetfalls() == 0 && Liftoff.Live == null);
    }

    // ---- 2 --------------------------------------------------------------------

    static void StaleHold()
    {
        Scene();
        var wm = World();
        DroneChestPickup.Spawn(PickSource.BossVault, new Vector3(0f, 1f, 0f));
        FinishLevel(wm);
        bool holding = wm.HoldingForRewards;
        wm.Advance(false);
        wm.StepHold(DroneChestPickup.MaxHoldSeconds + 1f);
        Check("a world change calls the hold off: it cannot open a gateway on the new world",
              holding && !wm.HoldingForRewards && !wm.PortalIsOpen && Planetfalls() == 0);
    }

    // ---- 3 --------------------------------------------------------------------

    static void RewardsAtOnce()
    {
        Scene();
        var wm = World();
        FinishLevel(wm);
        Check("the planet's approach is a transition", Planetfall.Live != null && WorldTransition.InProgress);
        RunLevel.AddXp(RunLevel.Need(1));
        Check("a level-up alone still waits out the approach", !DronePicks.TryOpen() && DronePicks.PendingCount == 1);
        DroneChestPickup.Spawn(PickSource.EliteChest, new Vector3(0f, 1f, 0f)).GetComponent<DroneChestPickup>().Open();
        Check("a chest caught on the approach pays at once, ahead of the banked level-up",
              DronePicks.TryOpen() && DronePicks.IsOpen && DronePicks.Source == PickSource.EliteChest && DronePicks.HoldsWorld);
        TakeRewards();
        Check("... and the level-up stays banked", DronePicks.PendingCount == 1 && !DronePicks.IsOpen);

        Scene();
        FirstFlightRamp.Arm();
        FirstFlightRamp.BeginRun(true);
        float ramp = 20f;
        FirstFlightRamp.SecondsOverride = () => ramp;
        RunLevel.AddXp(RunLevel.Need(1));
        Check("the eased first flight holds a level-up", DronePicks.HeldForOnboarding && !DronePicks.TryOpen());
        DroneChestPickup.Spawn(PickSource.BossVault, new Vector3(0f, 1f, 0f)).GetComponent<DroneChestPickup>().Open();
        Check("... but not a vault's reward", DronePicks.TryOpen() && DronePicks.Source == PickSource.BossVault);
        TakeRewards();
        FirstFlightRamp.Reset();
    }

    // ---- 4 --------------------------------------------------------------------

    static void BoxBeforeTheDescent()
    {
        var rig = Scene();
        var wm = World();
        FinishLevel(wm);
        var p = Planetfall.Live;
        var box = DroneChestPickup.Spawn(PickSource.EliteChest, new Vector3(1f, 2f, 0f)).GetComponent<DroneChestPickup>();
        ChestMonster.ShipForTests = rig.ship.transform;   // (edit mode finds no ship by itself)
        bool wait = !p.Commit(rig.ship.transform) && p.State == Planetfall.Stage.Approach && DroneChestPickup.Alive == 1;
        for (int i = 0; i < 180 && box != null; i++) box.Step(1f / 60f);
        ChestMonster.ShipForTests = null;
        Check("a box still up when the ship reaches the planet: no descent yet, it flies to the ship and opens",
              wait && !p.Commit(rig.ship.transform) && DroneChestPickup.Alive == 0 && DronePicks.BoxPending);
        Check("... its reward shows", DronePicks.TryOpen() && DronePicks.IsOpen);
        Check("... and nothing commits while it is up", !p.Commit(rig.ship.transform));
        TakeRewards();
        Check("rewards taken: down it goes", p.Commit(rig.ship.transform) && p.State == Planetfall.Stage.Descent);
    }

    // ---- 5 --------------------------------------------------------------------

    static GameObject Star(Vector3 at)
    {
        var go = new GameObject("smStar1(Clone)", typeof(CircleCollider2D));
        go.tag = "pickUp";
        go.transform.position = at;
        ClearTarget.Ensure(go);   // (in play the mover's Awake does this)
        return go;
    }

    static int LeftOver()
    {
        int n = 0;
        foreach (var t in ClearTarget.Live)
            if (t != null && t.isActiveAndEnabled && (t.CompareTag("pickUp") && !t.GatherLatched || t.CompareTag("Enimey"))) n++;
        return n;
    }

    static void CleanBoard()
    {
        var rig = Scene();
        var wm = World();
        FinishLevel(wm);
        var p = Planetfall.Live;
        Star(new Vector3(1f, 1f, 0f));
        Star(new Vector3(-1f, 2f, 0f));
        var heal = HealAtom.Spawn(new Vector3(.5f, 0f, 0f));
        ClearTarget.Ensure(heal);
        var recruit = DroneRewardPickup.Spawn(new Vector3(-.5f, 0f, 0f));
        ClearTarget.Ensure(recruit);
        DroneMines.NoteShip(new Vector2(0f, -3f));
        DroneMines.Layer(0, 1, false, 0);
        DroneMines.Layer(0, 1, false, 1);
        int mines = DroneMines.Live, quarters = RunLevel.TotalQuarters, paid = score.dustPickups;
        Check("the board is busy before the commit", mines > 0 && LeftOver() >= 4);
        Check("the ship goes down", p.Commit(rig.ship.transform));
        Check("at the commit no atom, reward or mine is left (" + LeftOver() + " left, " + DroneMines.Live + " mines)",
              LeftOver() == 0 && DroneMines.Live == 0 && heal == null);
        // (with dust level-ups on a boss's drone recruits nobody: the catch pays its dust instead, DroneSquad.AddBossDrone)
        Check("... the boss's drone was collected (its dust paid), not deleted", recruit == null && score.dustPickups == paid + 1);
        Descend(p);
        Check("by the next world nothing of the old one is left", WorldManager.CurrentIndex == 1 && LeftOver() == 0);
        Check("... and the dust was credited exactly once (" + (RunLevel.TotalQuarters - quarters) + " quarters)", RunLevel.TotalQuarters - quarters == 8);
        BoardSweep.StepGhosts(BoardSweep.FadeSeconds + .1f);
        Check("the fading drawings are gone a quarter second on", BoardSweep.Ghosts == 0);
    }
}
