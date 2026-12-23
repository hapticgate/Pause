using System.IO;
using UnityEditor;
using UnityEngine;

// Drone halo check: six drones of mixed types as a run shows them (RunLevel + wave 2 on), one still at the phone's size.
//   DRONEHALO_OUT=<png> DRONEHALO_LEVEL=<1|5> scripts/unity-batch.sh -executeMethod DroneHaloCapture.Export
public static class DroneHaloCapture
{
    static int level = 1;

    public static void Export()
    {
        using var sandbox = new TestHarness.Sandbox();
        string path = System.Environment.GetEnvironmentVariable("DRONEHALO_OUT") ?? "/private/tmp/pause-drone-halo/halo.png";
        int.TryParse(System.Environment.GetEnvironmentVariable("DRONEHALO_LEVEL"), out level);
        if (level < 1) level = 1;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var device = FitDevice.Find("flip7-1080x2520");
        var screen = new FitScreen { id = "drone-halo", scene = "gameS1", gameplayView = true, stage = Stage };
        try
        {
            var result = ScreenFitRunner.Run(screen, device, path, 2520);
            if (result.error != null) throw new System.Exception(result.error);
        }
        finally { RunLevel.ForceForTests = false; DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false; }
        Debug.Log("[DRONE-HALO] exported " + path);
        EditorApplication.Exit(0);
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
        for (int i = 0; i < types.Length; i++) DroneBuild.SetType(i, types[i], level);
        DroneBuild.AddModule(0, DroneType.Ricochet, level); DroneBuild.AddModule(1, DroneType.Split, level);   // (modules ride on drones)
        battery.Refresh();
        for (int t = 0; t < 30; t++)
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
