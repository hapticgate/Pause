using System;
using UnityEditor;
using UnityEngine;

// LIMIT BREAK review stills (ShipLimitBreak): the Space Dock card of a limit-broken Lightning with the LIMIT row and a heart step
// previewed (its berth mid-pulse), and the same ship in flight mid-pulse with an OVERCHARGE upgrade card. Two PNGs on a 480x854
// phone; scripts compose them into one sheet.
//
//   scripts/unity-batch.sh -executeMethod LimitBreakPreview.Export      (out: /private/tmp/pause-limitbreak-review)
public static class LimitBreakPreview
{
    public const string Folder = "/private/tmp/pause-limitbreak-review";
    const int Ship = 8;   // Lightning: a cheap row-1 hull, the break's point (cap 4 -> 10)

    public static void Export()
    {
        using var sandbox = new TestHarness.Sandbox();
        System.IO.Directory.CreateDirectory(Folder);
        var device = Array.Find(FitDevice.All, d => d.id == "and-480x854");
        for (int scene = 0; scene < 2; scene++)
        {
            int state = scene;
            var screen = new FitScreen { id = "limitbreak-" + state, scene = state == 0 ? "shopS6" : "gameS1", gameplayView = state == 1,
                stage = rig => { if (state == 0) Dock(rig); else Flight(rig); } };
            var shot = ScreenFitRunner.Run(screen, device, Folder + "/limitbreak-" + state + ".png", 854);
            if (shot.error != null) Debug.LogError("[LIMITBREAK-PREVIEW] " + shot.error);
        }
        Debug.Log("[LIMITBREAK-PREVIEW] exported " + Folder);
        EditorApplication.Exit(0);
    }

    static void Broken()
    {
        PlayerPrefs.SetString(ShipId.OwnedKey(Ship), "True");
        for (int skin = 1; skin < ShipSkins.CountFor(Ship); skin++) PlayerPrefs.SetInt(ShipSkins.OwnedKey(Ship, skin), 1);
        ShipLimitBreak.SetStored(Ship, 2, 1);
        PlayerPrefs.SetInt(ShipId.SelectedKey, Ship);
    }

    static void Dock(ScreenFitRig rig)
    {
        ScreenFitScreens.Dock(rig, 0, false);
        Broken();
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 24000f);
        var dock = SpaceDock.Instance;
        dock.RefreshStatuses(); dock.Relayout();
        dock.Select(Ship);
        dock.popup.SkipAppear();
        dock.popup.TapLimit(ShipLimitBreak.Kind.Heart);
        dock.SendMessage("LateUpdate");
        foreach (var bay in UnityEngine.Object.FindObjectsByType<DockBay>(FindObjectsSortMode.None))
        {
            var pulse = bay.ship.GetComponent<LimitBreakPulse>();
            if (pulse == null) continue;
            pulse.StartPulse(); pulse.Step(.12f);
        }
        rig.Sync();
    }

    static void Flight(ScreenFitRig rig)
    {
        ScreenFitScreens.WorldBase(rig, 0, false);
        Broken();
        ShotAtoms.BeginRun();
        var ship = new GameObject("ship" + Ship, typeof(SpriteRenderer)); spawnShips.ApplyHull(ship, Ship);
        ship.transform.position = new Vector3(0f, -2f, 0f);
        var power = ship.AddComponent<ShipPowerController>(); power.SendMessage("Awake"); power.SendMessage("Start");
        DroneSquad.CollectCore(DroneMode.Aimed);
        ShotAtoms.OverchargeEvery = 3;
        ShotAtoms.Collect(ShotAtom.Twin); ShotAtoms.Collect(ShotAtom.Twin);
        var got = ShotAtoms.Collect(ShotAtom.Twin);
        var battery = ship.GetComponent<FloatieBattery>(); battery.Refresh();
        battery.SendMessage("LateUpdate");
        var pulse = LimitBreakPulse.Attach(ship, Ship);
        pulse.StartPulse(); pulse.Step(.12f);
        TouchInput.PressedOverride = () => true;
        rig.Sync();
        var hud = UnityEngine.Object.FindFirstObjectByType<ScoreHud>();
        if (hud != null && got.overcharged)
        {
            if (!ShotAtomHud.PopupAnchor(out Vector2 at)) at = new Vector2(float.NaN, float.NaN);
            hud.ShowAtomUpgrade(ShipLimitBreak.OverchargePrefix + ShotAtoms.UpgradeTitle(got.atom, got.bonusDrone, "DRONE " + (got.bonusDrone + 1) + " ONLINE"),
                                ShotAtoms.BenefitChange(got.atom, got.bonusBefore, got.bonusLevel), ShipLimitBreak.Electric, at, ShotAtoms.UpgradeLevel(got.bonusLevel));
            hud.StepPopups(.2f);
        }
        rig.Sync();
    }
}
