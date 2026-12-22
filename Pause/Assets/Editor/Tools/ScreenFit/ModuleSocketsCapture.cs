using System.IO;
using UnityEngine;

// Review frames for module sockets (feat/module-sockets), real in-game on the phone and the Flip 7 cover:
//   pick-cards   the pick popup with a NEW module (goes to a RANDOM DRONE), a module level-up (ON DRONE 2) and a new drone
//   land         a module has just landed: the drone's flash and its chip popping onto it
//   MODSOCK_DIR      output folder (default /private/tmp/pause-module-sockets)
//   MODSOCK_DEVICES  comma list of FitDevice ids (default flip7-1080x2520,flip7-cover-948x1048)
//   scripts/unity-batch.sh -executeMethod ModuleSocketsCapture.Run
// (the pause panel with drones + chips and the HUD strip are PauseDronePanelCapture's paused / flying frames)
public static class ModuleSocketsCapture
{
    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("MODSOCK_DIR") ?? "/private/tmp/pause-module-sockets";
        string ids = System.Environment.GetEnvironmentVariable("MODSOCK_DEVICES") ?? "flip7-1080x2520,flip7-cover-948x1048";
        Directory.CreateDirectory(dir);
        try
        {
            foreach (string id in ids.Split(','))
            {
                var device = FitDevice.Find(id);
                using (var sandbox = new TestHarness.Sandbox())
                {
                    var r = ScreenFitRunner.Run(PickCards(), device, Path.Combine(dir, id + "_pick-cards.png"), 1600);
                    if (r.error != null) throw new System.Exception(r.error);
                }
                using (var sandbox = new TestHarness.Sandbox())
                {
                    var r = ScreenFitRunner.Run(Bolts(), device, Path.Combine(dir, id + "_bolts.png"), 0);
                    if (r.error != null) throw new System.Exception(r.error);
                }
                using (var sandbox = new TestHarness.Sandbox())
                {
                    var r = ScreenFitRunner.Run(Land(), device, Path.Combine(dir, id + "_land.png"), 0);
                    if (r.error != null) throw new System.Exception(r.error);
                }
            }
        }
        finally { RunLevel.ForceForTests = false; ShotAtoms.BeginRun(3); TouchInput.PressedOverride = null; }
        UnityEditor.EditorApplication.Exit(0);
    }

    static FitScreen PickCards()
    {
        var paused = ScreenFitScreens.Find("game-paused");
        return new FitScreen
        {
            id = "module-pick", scene = paused.scene, title = "module pick", gameplayView = true, fullBleed = true,
            stage = rig =>
            {
                paused.stage(rig);
                var mark = SceneUtil.FindAny("paused");
                if (mark != null) mark.SetActive(false);
                Canvas.ForceUpdateCanvases();
                PauseDronePanelTest.StageSquad();
                var view = DronePickView.Build();
                rig.Sync();
                score.pauseCounter = 3;
                var cards = new[]
                {
                    new PickCard { rarity = PickRarity.Rare, kind = PickKind.NewType, type = DroneType.Split, slot = -1, from = 0, to = 1 },
                    new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 1, from = 3, to = 4 },
                    new PickCard { rarity = PickRarity.Epic, kind = PickKind.NewType, type = DroneType.Corona, slot = 0, from = 0, to = 1 },
                };
                view.Show(cards, PickSource.LevelUp, 0, 0, 5, 1, true, 15, 120f, 3);
                view.Snap();
                rig.Sync(); view.Layout(); rig.Sync();
            },
        };
    }

    // Flying: two drones fire bolts that wear their modules' looks (a Gunner with PIERCE, a Hunter with BIG SHOT + CRIT) beside a plain Sweeper's.
    static FitScreen Bolts()
    {
        return new FitScreen
        {
            id = "module-bolts", scene = "gameS1", gameplayView = true,
            stage = rig =>
            {
                ScreenFitScreens.WorldBase(rig, 0, false);
                var ship = new GameObject("ship1", typeof(SpriteRenderer));
                spawnShips.ApplyHull(ship, 1);
                var power = ship.AddComponent<ShipPowerController>();
                power.SendMessage("Awake"); power.SendMessage("Start");
                var gun = ship.GetComponentInChildren<UltimateGun>();
                if (gun != null) gun.SendMessage("Awake");
                var battery = ship.GetComponent<FloatieBattery>();
                ship.transform.position = new Vector3(0f, -2.5f, 0f);
                RunLevel.ForceForTests = true;
                ShotAtoms.BeginRun(3);
                ShotAtoms.OverchargeEvery = 0;
                DroneBuild.BeginRun();
                for (int i = 0; i < 3; i++) DroneSquad.CollectCore(DroneMode.Straight);
                DroneBuild.Sync();
                DroneBuild.SetType(0, DroneType.Gunner, 4); DroneBuild.AddModule(0, DroneType.Pierce, 5);
                DroneBuild.SetType(1, DroneType.Sweeper, 1);
                DroneBuild.SetType(2, DroneType.Hunter, 4); DroneBuild.AddModule(2, DroneType.BigShot, 5); DroneBuild.AddModule(2, DroneType.Split, 2);
                battery.SetLevel(0);
                battery.Refresh();
                for (int t = 0; t < 20; t++) battery.Step(1f / 60f);
                for (int volley = 0; volley < 5; volley++)
                {
                    for (int d = 0; d < 3; d++) battery.Fire(d);
                    for (int t = 0; t < 8; t++) battery.Step(1f / 60f);
                }
                battery.SendMessage("LateUpdate");
                var hud = new GameObject(ShotAtomHud.HostName).AddComponent<ShotAtomHud>();
                hud.SendMessage("OnEnable"); hud.SendMessage("Update"); hud.SendMessage("Update");
                score.RunHasStarted = true; score.pauseCounter = 3;
                Debug.Log("[MODSOCKCAP] bolts: " + DroneLooks.BoltLookOf(0) + " / " + DroneLooks.BoltLookOf(1) + " / " + DroneLooks.BoltLookOf(2));
                rig.Sync();
            },
        };
    }

    static FitScreen Land()
    {
        return new FitScreen
        {
            id = "module-land", scene = "gameS1", gameplayView = true,
            stage = rig =>
            {
                ScreenFitScreens.WorldBase(rig, 0, false);
                var ship = new GameObject("ship1", typeof(SpriteRenderer));
                spawnShips.ApplyHull(ship, 1);
                var power = ship.AddComponent<ShipPowerController>();
                power.SendMessage("Awake"); power.SendMessage("Start");
                var gun = ship.GetComponentInChildren<UltimateGun>();
                if (gun != null) gun.SendMessage("Awake");
                var battery = ship.GetComponent<FloatieBattery>();
                ship.transform.position = new Vector3(0f, -2f, 0f);
                PauseDronePanelTest.StageSquad();
                battery.SetLevel(0);
                battery.Refresh();
                var looks = DroneModuleLooks.Attach(battery);
                for (int t = 0; t < 20; t++)
                {
                    battery.Step(1f / 60f);
                    for (int i = 0; i < battery.Count - 1; i++) if (battery.Extra(i) != null) battery.Extra(i).SendMessage("LateUpdate");
                }
                // a NEW module card is taken: it lands on a random flying drone, which flashes, and its chip pops onto it
                var landed = DronePickDeck.Apply(new PickCard { rarity = PickRarity.Rare, kind = PickKind.NewType, type = DroneType.Split, slot = -1, from = 0, to = 1 });
                battery.Refresh();
                battery.NotifyUpgrade(landed.slot);
                for (int t = 0; t < 12; t++) battery.Step(1f / 60f);
                if (looks != null) { looks.PopChip(landed.slot, DroneType.Split, Time.unscaledTime - .3f); looks.Step(.016f); }
                battery.SendMessage("LateUpdate");
                var hud = new GameObject(ShotAtomHud.HostName).AddComponent<ShotAtomHud>();
                hud.SendMessage("OnEnable"); hud.SendMessage("Update"); hud.SendMessage("Update");
                score.RunHasStarted = true; score.pauseCounter = 3;
                Debug.Log("[MODSOCKCAP] Split landed on drone " + (landed.slot + 1) + ", looks " + (looks != null) + ", pop active " + (looks != null && looks.PopActive(landed.slot)) + ", drone renderer " + (battery.DroneRenderer(landed.slot) != null && battery.DroneRenderer(landed.slot).enabled));
                rig.Sync();
            },
        };
    }
}
