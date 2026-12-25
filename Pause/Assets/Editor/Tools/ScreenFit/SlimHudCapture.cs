using System;
using System.IO;
using UnityEngine;

// Review stills of the run HUD (docs/screen-fit.md): flying, paused and under the REVIVE card, on Space and Frost.
//   SLIMHUD_DIR = output folder, SLIMHUD_TAG = file prefix (before / after)
//   scripts/unity-batch.sh -projectPath Pause -executeMethod SlimHudCapture.Run   (needs a GPU)
public static class SlimHudCapture
{
    enum Mode { Flying, Paused, Open, Revive }
    static Mode mode;
    static int world;

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("SLIMHUD_DIR") ?? "Builds/SlimHud";
        string tag = Environment.GetEnvironmentVariable("SLIMHUD_TAG") ?? "after";
        Directory.CreateDirectory(dir);
        var flyingWas = ScoreHud.FlyingSource;
        var blockedWas = ScoreHud.FadeBlocked;
        try
        {
            foreach (var id in new[] { "flip7-1080x2520", "flip7-cover-948x1048", "and-480x854", "tab-1600x2560", "desk-1100x800" })
            foreach (int w in new[] { 0, 1 })
            foreach (Mode m in new[] { Mode.Flying, Mode.Paused, Mode.Open, Mode.Revive })
                using (new TestHarness.Sandbox())
                {
                    mode = m; world = w;
                    var screen = new FitScreen { id = "slim-hud", scene = "gameS1", gameplayView = true, fullBleed = true, stage = Stage };
                    string name = tag + "_" + (w == 0 ? "space" : "frost") + "_" + m.ToString().ToLowerInvariant() + "_" + id + ".png";
                    try
                    {
                        var shot = ScreenFitRunner.Run(screen, FitDevice.Find(id), Path.Combine(dir, name), 0);
                        Debug.Log("[SLIMHUD] " + name + " err=" + shot.error);
                    }
                    finally
                    {
                        TouchInput.PressedOverride = null;
                        ReviveOffer.Reset();
                        RezPurchase.ResetSession();
                        ScoreHud.FlyingSource = flyingWas; ScoreHud.FadeBlocked = blockedWas;
                        ScoreHud.LampShownSource = null; ScoreHud.LampReadySource = null;
                    }
                }
        }
        finally { ScoreHud.FlyingSource = flyingWas; ScoreHud.FadeBlocked = blockedWas; }
        Placements(Path.Combine(Path.GetTempPath(), "slimhud-placements.png"));
        UnityEditor.EditorApplication.Exit(0);
    }

    // Where the DRONES button lands on every ScreenFit device (logged).
    static void Placements(string scratch)
    {
        var all = new System.Collections.Generic.List<FitDevice>(FitDevice.All);
        all.AddRange(FitDevice.Desktops);
        foreach (var d in all)
            using (new TestHarness.Sandbox())
            {
                var screen = new FitScreen { id = "slim-hud-where", scene = "gameS1", gameplayView = true, fullBleed = true, stage = rig =>
                {
                    ScreenFitScreens.WorldBase(rig, 0, true);
                    var size = new Vector2(rig.W, rig.H);
                    var band = TopBand.FrameFor(rig.device.Safe, size, BossRails.InnerEdge, rig.device.Cutouts);
                    Debug.Log("[DRONES] " + rig.device.id + " beside " + HudStyler.DronesBeside(band, size) + " fit " + HudStyler.DronesFit(band, size).ToString("0.000") +
                              " column " + PauseQuickActions.Vertical(band, size) + " board fit " + HudStyler.ReadoutFitFor(band, size).ToString("0.000"));
                } };
                var shot = ScreenFitRunner.Run(screen, d, scratch, 0);
                foreach (var f in shot.findings)
                    Debug.Log("[FINDING] " + d.id + " " + JsonUtility.ToJson(f));
            }
    }

    static void Stage(ScreenFitRig rig)
    {
        bool fly = mode == Mode.Flying;
        ShotAtoms.BeginRun(3);
        ScreenFitScreens.WorldBase(rig, world, mode == Mode.Paused || mode == Mode.Open);
        score.pauseCounter = 3;
        score.RunHasStarted = true;
        TouchInput.PressedOverride = () => fly;
        var ship = new GameObject("ship1", typeof(SpriteRenderer));
        spawnShips.ApplyHull(ship, 1);
        ship.transform.position = new Vector3(0f, -2f, 0f);
        UltimateSettings.Choose(UltimateMode.PullBack);
        var power = ship.AddComponent<ShipPowerController>();
        power.SendMessage("Awake"); power.SendMessage("Start");
        var gun = ship.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        var battery = ship.GetComponent<FloatieBattery>();
        battery.SetLevel(0);
        power.SetBanked(1);
        ScoreHud.LampShownSource = () => true;
        ScoreHud.LampReadySource = () => true;
        DroneSquad.CollectCore(DroneMode.Straight);
        DroneSquad.CollectCore(DroneMode.Alternating);
        DroneSquad.CollectCore(DroneMode.Aimed);
        ShotAtoms.SetLevel(0, ShotAtom.Pierce, 3); ShotAtoms.SetLevel(1, ShotAtom.Twin, 2);
        battery.Refresh();
        for (int t = 0; t < 20; t++)
        {
            battery.Step(1f / 60f);
            for (int i = 0; i < battery.Count - 1; i++) if (battery.Extra(i) != null) battery.Extra(i).SendMessage("LateUpdate");
        }
        battery.SendMessage("LateUpdate");

        var strip = new GameObject(ShotAtomHud.HostName).AddComponent<ShotAtomHud>();
        strip.SendMessage("OnEnable"); strip.SendMessage("Update");

        var card = mode == Mode.Revive;
        if (card)
        {
            var canvas = SceneUtil.FindAny("PopUpCanvas");
            canvas.SetActive(true);
            var legacy = SceneUtil.FindAny("Model Dialauge");
            if (legacy != null) legacy.SetActive(false);
            RezPurchase.ResetSession();
            RezPurchase.SetPrice("$2.99");
            var options = new ReviveOffer.Options { ad = true, rez = true, held = 2, buyable = true };
            var shown = ReviveOfferCard.Show(canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), options, k => { });
            shown.SendMessage("Apply", 1f);
            typeof(ReviveOffer).GetProperty("IsOpen").GetSetMethod(true).Invoke(null, new object[] { true });
        }

        var board = UnityEngine.Object.FindFirstObjectByType<ScoreHud>();
        if (board != null)
        {
            board.TickStatus(500f);
            float t = 500f;
            for (int i = 0; i < 20; i++) { t += .05f; board.TickStatus(t); board.TickBoardFade(t, .05f); }
            board.TickStatus(t + 2f);
            Debug.Log("[SLIMHUD] " + mode + " " + rig.W + "x" + rig.H + " board alpha " + board.BoardGroup.alpha + " line " + board.LineAmount);
        }
        strip.ClearPulsesForTest();
        strip.ApplyFadeForTest();
        if (mode != Mode.Flying)
        {
            var panel = new GameObject("~PauseDronePanel").AddComponent<PauseDronePanel>();
            panel.SendMessage("OnEnable"); panel.SendMessage("Start");
            panel.StepForTest(PauseDronePanel.ShowNow() && mode != Mode.Paused, new Vector2(rig.W * .5f, rig.H * .25f), 1f);
            var actions = UnityEngine.Object.FindFirstObjectByType<PauseQuickActions>();
            if (mode == Mode.Open && actions != null)
            {
                const System.Reflection.BindingFlags inst = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                typeof(PauseQuickActions).GetField("selected", inst).SetValue(actions, true);
                typeof(PauseQuickActions).GetMethod("ShowSelected", inst).Invoke(actions, null);
            }
        }
        Canvas.ForceUpdateCanvases();
        rig.Sync();
    }
}
