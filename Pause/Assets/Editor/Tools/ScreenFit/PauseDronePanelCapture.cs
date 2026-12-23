using System.IO;
using UnityEngine;

// Review frames for the pause panel and the two HUD fixes (PR feat/pause-drone-info):
//   paused     PAUSED with five drones and modules (a Gunner, a Hunter L5, a Twin module L3, an evolution E2, a fusion): the panel
//   flying     finger down: the board see-through, the drone strip at full opacity, no panel
//   nopauses   0 pauses left, finger lifted (the world keeps running): the score board back at full opacity
//   PANEL_DIR      output folder (default /private/tmp/pause-drone-info)
//   PANEL_DEVICES  comma list of FitDevice ids (default flip7-1080x2520,flip7-cover-948x1048)
//   PANEL_WORLDS   comma list of world indexes 0..7 (default 0); PANEL_MODES comma list of paused,flying,nopauses (default all three)
//   scripts/unity-batch.sh -executeMethod PauseDronePanelCapture.Run
public static class PauseDronePanelCapture
{
    static string mode;
    static int world;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("PANEL_DIR") ?? "/private/tmp/pause-drone-info";
        string ids = System.Environment.GetEnvironmentVariable("PANEL_DEVICES") ?? "flip7-1080x2520,flip7-cover-948x1048";
        Directory.CreateDirectory(dir);
        bool startedWas = score.RunHasStarted; int pausesWas = score.pauseCounter;
        bool spireWas = WorldManager.SpireEnabled; WorldManager.SpireEnabled = true;   // (the editor default is off: Spire's frame needs the chain live)
        var flyingWas = ScoreHud.FlyingSource;
        var blockedWas = ScoreHud.FadeBlocked;
        try
        {
            string[] worlds = (System.Environment.GetEnvironmentVariable("PANEL_WORLDS") ?? "0").Split(',');
            string[] modes = (System.Environment.GetEnvironmentVariable("PANEL_MODES") ?? "paused,flying,nopauses").Split(',');
            foreach (string id in ids.Split(','))
                foreach (string w in worlds)
                foreach (string m in modes)
                {
                    mode = m; world = int.Parse(w);
                    using var sandbox = new TestHarness.Sandbox();
                    var device = FitDevice.Find(id);
                    var screen = new FitScreen { id = "pause-drone-panel", scene = "gameS1", gameplayView = true, stage = Stage };
                    string name = id + "_w" + world + "_" + m + ".png";
                    var result = ScreenFitRunner.Run(screen, device, Path.Combine(dir, name), 0);
                    if (result.error != null) throw new System.Exception(result.error);
                    Debug.Log("[PANELCAP] wrote " + name);
                    TouchInput.PressedOverride = null;
                }
        }
        finally { WorldManager.SpireEnabled = spireWas; score.RunHasStarted = startedWas; score.pauseCounter = pausesWas; ShotAtoms.BeginRun(3); ScoreHud.FlyingSource = flyingWas; ScoreHud.FadeBlocked = blockedWas; RunLevel.ForceForTests = false; TouchInput.PressedOverride = null; }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Stage(ScreenFitRig rig)
    {
        ScreenFitScreens.WorldBase(rig, world, false);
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
        for (int t = 0; t < 20; t++)
        {
            battery.Step(1f / 60f);
            for (int i = 0; i < battery.Count - 1; i++) if (battery.Extra(i) != null) battery.Extra(i).SendMessage("LateUpdate");
        }
        battery.SendMessage("LateUpdate");

        var hud = new GameObject(ShotAtomHud.HostName).AddComponent<ShotAtomHud>();
        hud.SendMessage("OnEnable"); hud.SendMessage("Update"); hud.SendMessage("Update");

        bool paused = mode == "paused", flying = mode == "flying";
        score.RunHasStarted = true;
        score.pauseCounter = mode == "nopauses" ? 0 : 3;
        TouchInput.PressedOverride = () => flying;
        ScoreHud.FlyingSource = () => ScoreHud.FingerDown;   // the game's own rule
        ScoreHud.FadeBlocked = () => false;
        var board = ScoreHud.Current != null ? ScoreHud.Current : Object.FindFirstObjectByType<ScoreHud>();
        if (board != null)
        {
            float t = 500f;
            for (int i = 0; i < 20; i++) { t += .05f; board.TickBoardFade(t, .05f, ShipLives.Left, false); }
        }
        var strip = ShotAtomHud.Instance;
        if (strip != null) { strip.ClearPulsesForTest(); strip.SendMessage("Update"); }
        if (paused)
        {
            var panel = new GameObject(PauseDronePanel.HostName).AddComponent<PauseDronePanel>();
            panel.SendMessage("OnEnable");
            var cam = Camera.main;
            Vector3 p = cam != null ? cam.WorldToScreenPoint(ship.transform.position) : new Vector3(ScreenInfo.Width * .5f, ScreenInfo.Height * .3f);
            panel.StepForTest(true, new Vector2(p.x, p.y), .3f, ScreenInfo.Height * .5f);   // (the PAUSED icon rides mid-screen)
        }
        Debug.Log("[PANELCAP] " + mode + ": board alpha " + (board != null && board.BoardGroup != null ? board.BoardGroup.alpha.ToString("0.00") : "n/a") +
                  ", strip alpha " + (strip != null ? strip.GroupAlpha.ToString("0.00") : "n/a"));
        rig.Sync();
    }
}
