using System;
using UnityEditor;
using UnityEngine;

// LIMIT BREAK review stills (ShipLimitBreak): the Space Dock card of a limit-broken Lightning with the LIMIT row and a heart step
// previewed (its berth mid-pulse), the same ship in flight mid-pulse with an OVERCHARGE upgrade card, and the purchase SMASH
// (LimitBreakSmash) on its first break, a few frames after the hit-stop: shockwave rings, sparks, the LIMIT row's shards, the
// hearts badge slamming in, the camera mid-rattle, the PixelLab electric burst + confetti over the ship (two moments). The
// in-run PixelLab storm swirl three ways: idle (breathing), at a thunder flash's peak, and in its flicker dip. Seven PNGs on a
// 480x854 phone (limitbreak-<n>.png: 0 dock, 1-3 flight idle / flash / dip, 4-5 smash early / late); scripts compose a sheet.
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
        for (int scene = 0; scene < 6; scene++)
        {
            int state = scene;
            bool flight = state >= 1 && state <= 3;
            var screen = new FitScreen { id = "limitbreak-" + state, scene = flight ? "gameS1" : "shopS6", gameplayView = flight,
                stage = rig => { if (state == 0) Dock(rig); else if (flight) Flight(rig, state); else Smash(rig, state == 4 ? .06f : .3f); } };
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

    static void Smash(ScreenFitRig rig, float after)
    {
        ScreenFitScreens.Dock(rig, 0, false);
        Broken();
        ShipLimitBreak.SetStored(Ship, 0, 0);   // the first break: the biggest smash
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 24000f);
        var dock = SpaceDock.Instance;
        dock.RefreshStatuses(); dock.Relayout();
        dock.Select(Ship);
        dock.popup.SkipAppear();
        dock.popup.TapLimit(ShipLimitBreak.Kind.Heart);
        dock.SendMessage("LateUpdate");
        dock.popup.Press();
        var smash = dock.smash;
        float at = LimitBreakSmash.BlockSeconds(smash.Current, smash.Calm) + after;
        for (float left = at; left > 1e-6f; left -= 1f / 60f) smash.Step(Mathf.Min(1f / 60f, left));
        Debug.Log("[LIMITBREAK-PREVIEW] smash " + smash.Current + " at " + smash.Elapsed.ToString("F2") + " s: badge x" + smash.BadgeScale.ToString("F2") +
                  ", flash " + smash.FlashNow.ToString("F2") + ", shake " + smash.ShakeOffset);
        rig.Sync();
    }

    // look: 1 idle (no pulse, breathing), 2 a thunder flash's peak, 3 the flash's flicker dip
    static void Flight(ScreenFitRig rig, int look)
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
        pulse.Step(.7f);
        if (look == 2) { pulse.StartPulse(); pulse.Step(.02f); }
        else if (look == 3) { pulse.StartPulse(); pulse.Step(LimitBreakPulse.FlickerEvery * 1.2f); }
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
