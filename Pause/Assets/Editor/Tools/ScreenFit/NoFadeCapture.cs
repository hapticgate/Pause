using System;
using System.IO;
using UnityEngine;

// Review frames for "drones never fade, and the dock card has no X" (before / after sets use the same tool on master and on the branch).
//   NOFADE_DIR  output folder   NOFADE_TAG  file tag (before | after)
//   DockCard: the open ship card (dock-popup-owned) on the four review sizes
//   Drones:   six drones round the hull on the Flip 7, a lap of the orbit in steps (one PNG per step)
//   scripts/unity-batch.sh -executeMethod NoFadeCapture.DockCard   (needs a GPU: no -nographics)
public static class NoFadeCapture
{
    static int steps = 30;
    static string Dir { get { var d = Environment.GetEnvironmentVariable("NOFADE_DIR"); return string.IsNullOrEmpty(d) ? "Builds/NoFade" : d; } }
    static string Tag { get { var d = Environment.GetEnvironmentVariable("NOFADE_TAG"); return string.IsNullOrEmpty(d) ? "after" : d; } }

    public static void DockCard()
    {
        Directory.CreateDirectory(Dir);
        foreach (string id in new[] { "flip7-cover-948x1048", "flip7-1080x2520", "and-1080x1920", "desk-2560x1080" })
        {
            var device = FitDevice.Find(id);
            if (device == null) { Debug.Log("[NOFADE] no device " + id); continue; }
            using (new TestHarness.Sandbox())
            {
                var shot = ScreenFitRunner.Run(ScreenFitScreens.Find("dock-popup-owned"), device, Path.Combine(Dir, "dock-" + id + "-" + Tag + ".png"), 0);
                Debug.Log("[NOFADE] " + id + " err=" + shot.error + " failures=" + shot.failures);
            }
        }
        UnityEditor.EditorApplication.Exit(0);
    }

    public static void Drones()
    {
        Directory.CreateDirectory(Dir);
        var device = FitDevice.Find("flip7-1080x2520");
        var screen = new FitScreen { id = "nofade-drones", scene = "gameS1", gameplayView = true, stage = Stage };
        try
        {
            foreach (int s in new[] { 20, 50, 80, 110, 140, 170, 200, 230 })
            {
                steps = s;
                using (new TestHarness.Sandbox())
                {
                    var shot = ScreenFitRunner.Run(screen, device, Path.Combine(Dir, "drones-" + Tag + "-s" + s.ToString("D3") + ".png"), 0);
                    Debug.Log("[NOFADE] drones step " + s + " err=" + shot.error);
                }
            }
        }
        finally { RunLevel.ForceForTests = false; DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false; }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Stage(ScreenFitRig rig)
    {
        RunLevel.ForceForTests = true;
        DroneWave2.ForceForTests = true;
        DroneWave2.ForceOffForTests = false;
        ShotAtoms.BeginRun(6);
        ScreenFitScreens.WorldBase(rig, 0, false);
        TouchInput.PressedOverride = () => true;
        var ship = new GameObject("ship1", typeof(SpriteRenderer));
        spawnShips.ApplyHull(ship, 1);
        var power = ship.AddComponent<ShipPowerController>();
        power.SendMessage("Awake"); power.SendMessage("Start");
        var gun = ship.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        var battery = ship.GetComponent<FloatieBattery>();
        battery.SetLevel(0);
        ship.transform.position = new Vector3(0f, -2f, 0f);
        DroneSquad.CollectCore(DroneMode.Straight);
        DroneSquad.CollectCore(DroneMode.Alternating);
        DroneSquad.CollectCore(DroneMode.Aimed);
        while (DroneSquad.AddBossDrone() >= 0) { }
        DroneBuild.Sync();
        var types = new[] { DroneType.Gunner, DroneType.Sweeper, DroneType.Burn, DroneType.Gravity, DroneType.Hunter, DroneType.Sentry };
        for (int i = 0; i < types.Length; i++) DroneBuild.SetType(i, types[i], 1);
        DroneBuild.AddModule(0, DroneType.Ricochet, 1); DroneBuild.AddModule(1, DroneType.Split, 1);   // (modules ride on drones)
        battery.Refresh();
        for (int t = 0; t < steps; t++)
        {
            battery.Step(1f / 60f);
            for (int i = 0; i < battery.Count - 1; i++) if (battery.Extra(i) != null) battery.Extra(i).SendMessage("LateUpdate");
        }
        battery.SendMessage("LateUpdate");
        var marks = battery.GetComponent<DroneUpgradeMarks>();
        if (marks != null) marks.Step(.12f);
        rig.Sync();
        TouchInput.PressedOverride = null;
    }
}
