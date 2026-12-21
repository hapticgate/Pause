using System.IO;
using UnityEditor;
using UnityEngine;

// One still of the drone upgrades as a run shows them (DroneUpgradeMarks on the drones, DroneCatchFx's catch line, the ShotAtomHud strip
// under the score panel): six drones of mixed modes, core levels and upgrades, RAPID x3, a TWIN catch just landed.
//   scripts/unity-batch.sh -executeMethod DroneUpgradePreview.Export   ->  /private/tmp/pause-drone-upgrades/<device>.png
public static class DroneUpgradePreview
{
    public const string DirectoryPath = "/private/tmp/pause-drone-upgrades";

    public static void Export()
    {
        using var sandbox = new TestHarness.Sandbox();
        Directory.CreateDirectory(DirectoryPath);
        var device = FitDevice.Find("and-1080x2340-notch");
        var screen = new FitScreen { id = "drone-upgrades", scene = "gameS1", gameplayView = true, stage = Stage };
        var result = ScreenFitRunner.Run(screen, device, Path.Combine(DirectoryPath, device.id + ".png"), 900);
        if (result.error != null) throw new System.Exception(result.error);
        Debug.Log("[DRONE-UPGRADES] exported " + DirectoryPath);
        EditorApplication.Exit(0);
    }

    public static void Stage(ScreenFitRig rig)
    {
        ShotAtoms.BeginRun(3);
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
        // a few more cores: mixed core levels across the squad
        DroneSquad.CollectCore(DroneMode.Straight); DroneSquad.CollectCore(DroneMode.Straight); DroneSquad.CollectCore(DroneMode.Straight);
        DroneSquad.CollectCore(DroneMode.Alternating);
        ShotAtoms.SetLevel(0, ShotAtom.Pierce, 5); ShotAtoms.SetLevel(0, ShotAtom.Arc, 2);
        ShotAtoms.SetLevel(1, ShotAtom.Twin, 3); ShotAtoms.SetLevel(1, ShotAtom.Ricochet, 4); ShotAtoms.SetLevel(1, ShotAtom.Split, 1); ShotAtoms.SetLevel(1, ShotAtom.Arc, 1);
        ShotAtoms.SetLevel(2, ShotAtom.Split, 2);
        ShotAtoms.SetLevel(4, ShotAtom.Arc, 6); ShotAtoms.SetLevel(4, ShotAtom.Twin, 1);
        ShotAtoms.SetLevel(ShotAtom.Rapid, 3);
        battery.Refresh();
        for (int t = 0; t < 20; t++)
        {
            battery.Step(1f / 60f);
            for (int i = 0; i < battery.Count - 1; i++) if (battery.Extra(i) != null) battery.Extra(i).SendMessage("LateUpdate");
        }
        battery.SendMessage("LateUpdate");

        var hud = new GameObject(ShotAtomHud.HostName).AddComponent<ShotAtomHud>();
        hud.SendMessage("OnEnable"); hud.SendMessage("Update");
        var got = ShotAtoms.Collect(ShotAtom.Twin, 0f);
        battery.Refresh(); battery.NotifyUpgrade(got.drone);
        hud.SendMessage("Update");
        var fx = DroneCatchFx.Ensure(); fx.Clear();
        DroneCatchFx.Atom(got, ship.transform.position + new Vector3(1.2f, 3.5f, 0f));
        fx.Step(DroneCatchFx.FlySeconds + .15f);
        var marks = battery.GetComponent<DroneUpgradeMarks>();
        battery.SendMessage("LateUpdate");
        if (marks != null) marks.Step(.12f);
        fx.Step(0f);
        rig.Sync();
        TouchInput.PressedOverride = null;
    }
}
