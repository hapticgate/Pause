using System.Collections.Generic;
using UnityEngine;

// STILLS FOR THE v3 ROSTER REVIEW (batch: -executeMethod RosterV3Previews.Run, PAUSE_ROSTERV3_STILLS=<dir>): the PAUSED! popup with the offer
// hints, an evolution (TAKE / SKIP) and its banner, a fusion unlock with its banner, and the ATLAS LOG's drones page with fusions found,
// on a phone and on the foldable cover.
public static class RosterV3Previews
{
    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("PAUSE_ROSTERV3_STILLS");
        if (string.IsNullOrEmpty(dir)) dir = "/tmp/pause-rosterv3-stills";
        using var sandbox = new TestHarness.Sandbox();
        try { Stills(dir); }
        finally { RunLevel.ForceForTests = false; DronePicks.FortuneMax = 0; DronePicks.FortunePips = 0; DroneDiscoveryStore.Clear(); }
        TestHarness.Exit(0);
    }

    static FitScreen Still(string id, System.Action<DronePickView, ScreenFitRig> act)
    {
        var paused = ScreenFitScreens.Find("game-paused");
        return new FitScreen
        {
            id = id, scene = paused.scene, title = id, gameplayView = true, fullBleed = true,
            stage = rig =>
            {
                paused.stage(rig);
                var mark = SceneUtil.FindAny("paused");
                if (mark != null) mark.SetActive(false);
                Canvas.ForceUpdateCanvases();
                var view = DronePickView.Build();
                rig.Sync();
                score.pauseCounter = 3;
                act(view, rig);
                rig.Sync(); view.Layout(); rig.Sync();
            },
        };
    }

    static void Stills(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        var devices = new List<FitDevice>();
        foreach (var d in FitDevice.All) if (d.w == 1080 && d.h == 2400) { devices.Add(d); break; }
        if (devices.Count == 0) devices.Add(FitDevice.Find("pixel-8") ?? FitDevice.All[0]);
        foreach (var d in ResponsiveLayoutTest.Devices) if (d.id == "r-cover-948x1048") devices.Add(d);
        RunLevel.ForceForTests = true;
        // the squad of the shots: a Picket and a Rapid chip flying (so the hints say YOU OWN IT)
        ShotAtoms.BeginRun(5);
        DroneBuild.BeginRun();
        for (int i = 0; i < 5; i++) DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        DroneBuild.SetType(0, DroneType.Gunner, 4); DroneBuild.AddModule(1, DroneType.Rapid, 2);
        var hintCards = new[]
        {
            new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Gunner, slot = 0, from = 4, to = 5 },
            new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Rapid, slot = 1, from = 2, to = 3 },
            new PickCard { rarity = PickRarity.Epic, kind = PickKind.NewType, type = DroneType.Corona, slot = 2, from = 0, to = 1 },
        };
        // an evolution and a fusion pair, both evolutions at E3
        var pair = DroneTypes.Fusions[0];
        DroneTypes.Combo ea = default(DroneTypes.Combo), eb = default(DroneTypes.Combo);
        foreach (var e in DroneTypes.Evolutions) { if (e.type == pair.a) ea = e; if (e.type == pair.b) eb = e; }
        string tag = "";
        foreach (var device in devices)
        {
            tag = device.id.Contains("cover") ? "cover" : "phone";
            ScreenFitRunner.Run(Still("hints", (v, rig) => { v.Show(hintCards, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 120f, 3); v.Snap(); }), device, System.IO.Path.Combine(dir, "1-paused-popup-hints-" + tag + ".png"), 1600);
            var evo = new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = ea.type, slot = 0, otherSlot = 1, partA = ea.a, partB = ea.b, to = 1 };
            ScreenFitRunner.Run(Still("evo", (v, rig) =>
            {
                v.SetGift(false, 1, true, false); v.Show(new[] { evo }, PickSource.BossVault, 2, 4, 4, 1, false, 15, 0f, 3); v.Snap();
            }), device, System.IO.Path.Combine(dir, "2-evolution-moment-offer-" + tag + ".png"), 1600);
            ScreenFitRunner.Run(Still("evo-banner", (v, rig) => { WorldBanner.Show(RosterMoments.Banner(evo), 5f, WorldBanner.Style.Classic, TagPalette.Role.Info); }), device,
                System.IO.Path.Combine(dir, "2b-evolution-banner-" + tag + ".png"), 1600);
            var fusion = new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Fusion, type = pair.type, slot = -1, otherSlot = -1, partA = pair.a, partB = pair.b, to = 1 };
            ScreenFitRunner.Run(Still("fusion", (v, rig) =>
            {
                v.SetGift(false, 1, true, false); v.Show(new[] { fusion }, PickSource.BossVault, 2, 4, 4, 2, false, 15, 0f, 3); v.Snap();
            }), device, System.IO.Path.Combine(dir, "3-fusion-unlock-offer-" + tag + ".png"), 1600);
            ScreenFitRunner.Run(Still("fusion-banner", (v, rig) => { WorldBanner.Show(RosterMoments.Banner(fusion), 5f, WorldBanner.Style.Alarm, TagPalette.Role.Reward); }), device,
                System.IO.Path.Combine(dir, "3b-fusion-banner-" + tag + ".png"), 1600);
            // the ATLAS LOG: three fusions found, the rest still ???
            for (int k = 0; k < 3; k++) DroneDiscoveryStore.Note(DroneTypes.Key(DroneTypes.Fusions[k].type), 1);
            ScreenFitRunner.Run(ScreenFitScreens.Find("codex-drones"), device, System.IO.Path.Combine(dir, "4-atlas-log-fusions-" + tag + ".png"), 1600);
            DroneDiscoveryStore.Clear();
        }
        Debug.Log("[ROSTERV3] stills written to " + dir);
    }
}
