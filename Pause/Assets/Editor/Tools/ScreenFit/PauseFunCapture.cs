using System;
using System.IO;
using UnityEngine;

// Review stills of the pause features (ScreenFit rig; needs a GPU):
//   x2_*        the KILLS x2 plate on the slim flying line, five screens
//   soclose_*   the death panel with its SO CLOSE line, two worlds, three screens
//   perfect_*   the PERFECT!! slam
//   line_*      the pause line's slash and its word
//   exhale_*    the squad idle and wound up
//   roll_*      a shielded ship through the barrel roll (the PERFECT PAUSE's: the dive's and the climb's are the same drawing
//               with the pass's pitch), seven frames each, three hulls
//   PAUSEFUN_DIR = output folder
//   scripts/unity-batch.sh -projectPath Pause -executeMethod PauseFunCapture.Run
public static class PauseFunCapture
{
    static readonly string[] Five = { "and-480x854", "and-720x1280", "flip7-1080x2520", "flip7-cover-948x1048", "desk-1100x800" };
    static readonly string[] Three = { "and-480x854", "flip7-1080x2520", "flip7-cover-948x1048" };
    static string dir;
    static int rollShip;
    static float rollAt;
    static float charge;

    public static void Run()
    {
        dir = Environment.GetEnvironmentVariable("PAUSEFUN_DIR") ?? "Builds/PauseFun";
        Directory.CreateDirectory(dir);
        var flyingWas = ScoreHud.FlyingSource; var blockedWas = ScoreHud.FadeBlocked;
        try
        {
            if (Environment.GetEnvironmentVariable("PAUSEFUN_ONLY") == "perfect")
            {
                foreach (var id in Three) Shoot("perfect_" + id, id, StagePerfect);
                UnityEditor.EditorApplication.Exit(0);
                return;
            }
            foreach (var id in Five) Shoot("x2_" + id, id, rig => PauseWindowCueTest.Stage(rig, FitDevice.Find(id)));
            foreach (var id in Three)
                foreach (int w in new[] { 0, 1 })
                {
                    DeathPanelView.SoCloseForCapture = w == 0 ? "BOSS HAD 12% LEFT" : "1 CARD FROM ??? FUSION";
                    using (new TestHarness.Sandbox())
                    {
                        var shot = ScreenFitRunner.Run(ScreenFitScreens.DeathOn(w), FitDevice.Find(id), Path.Combine(dir, "soclose_" + (w == 0 ? "space" : "frost") + "_" + id + ".png"), 0);
                        Debug.Log("[PAUSEFUN] soclose " + w + " " + id + " err=" + shot.error);
                    }
                    DeathPanelView.SoCloseForCapture = null;
                }
            foreach (var id in Three) Shoot("perfect_" + id, id, StagePerfect);
            foreach (var id in Three) Shoot("line_" + id, id, StageLine);
            foreach (float c in new[] { 0f, 1f }) { charge = c; Shoot("exhale_" + (c > 0f ? "wound" : "idle") + "_flip7-1080x2520", "flip7-1080x2520", StageExhale); }
            foreach (int ship in new[] { 1, 13, 15 })
                for (int k = 0; k < 7; k++)
                {
                    rollShip = ship; rollAt = k / 6f * .92f + .04f;
                    Shoot("roll_" + ShipId.KeyOf(ship) + "_" + k, "and-720x1280", StageRoll);
                }
        }
        finally
        {
            ScoreHud.FlyingSource = flyingWas; ScoreHud.FadeBlocked = blockedWas;
            ScoreHud.LampShownSource = null; ScoreHud.LampReadySource = null; ScoreHud.WindowLeftSource = null;
            DeathPanelView.SoCloseForCapture = null;
        }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Shoot(string name, string deviceId, Action<ScreenFitRig> stage)
    {
        using (new TestHarness.Sandbox())
        {
            var screen = new FitScreen { id = "pause-fun", scene = "gameS1", gameplayView = true, fullBleed = true, stage = stage };
            try
            {
                var shot = ScreenFitRunner.Run(screen, FitDevice.Find(deviceId), Path.Combine(dir, name + ".png"), 0);
                Debug.Log("[PAUSEFUN] " + name + " err=" + shot.error);
            }
            catch (Exception e) { Debug.Log("[PAUSEFUN] " + name + " FAILED " + e); }
            finally
            {
                TouchInput.PressedOverride = null;
                PerfectPause.FrameOverride = null; PerfectPause.ClockOverride = null; PerfectPause.VulnerableOverride = null;
                PauseBlink.GameFreeOverride = null;
                PerfectPause.BeginRun();
                AltitudeShipFx.ShipOverride = null;
                AltitudeShipFx.Reset();
                PauseLine.Reset();
                Exhale.DeltaOverride = null;
                ScoreHud.LampShownSource = null; ScoreHud.LampReadySource = null; ScoreHud.WindowLeftSource = null;
                collisionDetection.atomCheck = false;
            }
        }
    }

    // A ship with three drones in world `world`, flying (finger down) or paused.
    static GameObject StageShip(ScreenFitRig rig, int world, bool flying, int id)
    {
        ShotAtoms.BeginRun(3);
        ScreenFitScreens.WorldBase(rig, world, !flying);
        score.pauseCounter = 3;
        score.RunHasStarted = true;
        TouchInput.PressedOverride = () => flying;
        var ship = new GameObject("ship" + id, typeof(SpriteRenderer));
        spawnShips.ApplyHull(ship, id);
        ship.transform.position = new Vector3(0f, -2f, 0f);
        UltimateSettings.Choose(UltimateMode.PullBack);
        var power = ship.AddComponent<ShipPowerController>();
        power.SendMessage("Awake"); power.SendMessage("Start");
        var gun = ship.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        var battery = ship.GetComponent<FloatieBattery>();
        battery.SetLevel(0);
        DroneSquad.CollectCore(DroneMode.Straight);
        DroneSquad.CollectCore(DroneMode.Alternating);
        DroneSquad.CollectCore(DroneMode.Aimed);
        battery.Refresh();
        for (int t = 0; t < 20; t++)
        {
            battery.Step(1f / 60f);
            for (int i = 0; i < battery.Count - 1; i++) if (battery.Extra(i) != null) battery.Extra(i).SendMessage("LateUpdate");
        }
        battery.SendMessage("LateUpdate");
        ScoreHud.FlyingSource = () => flying;
        ScoreHud.FadeBlocked = () => false;
        var board = UnityEngine.Object.FindFirstObjectByType<ScoreHud>();
        if (board != null)
        {
            float t = 500f;
            for (int i = 0; i < 20; i++) { t += .05f; board.TickStatus(t); board.TickBoardFade(t, .05f); board.TickPauseWindow(); }
        }
        Canvas.ForceUpdateCanvases();
        rig.Sync();
        return ship;
    }

    static void StagePerfect(ScreenFitRig rig)
    {
        var ship = StageShip(rig, 0, false, 1);
        int frame = 10; float clock = 10f;
        PerfectPause.FrameOverride = () => frame;
        PerfectPause.ClockOverride = () => clock;
        PerfectPause.VulnerableOverride = () => true;
        PauseBlink.GameFreeOverride = () => false;   // (the staged scene is mid-entry)
        PerfectPause.BeginRun();
        AltitudeShipFx.ShipOverride = ship;
        Vector2 at = ship.transform.position;
        var threat = EnemyFactory.Create(EnemyRoster.One(0, EnemyRole.Alien), at + new Vector2(.2f, .95f), Quaternion.identity, 1f, true);
        ClearTarget.Ensure(threat);
        threat.transform.position = at + new Vector2(.2f, 1.05f);
        frame++; PerfectPause.Track(at, 1f / 60f);
        threat.transform.position = at + new Vector2(.2f, .95f);
        frame++; PerfectPause.Track(at, 1f / 60f);
        Debug.Log("[PAUSEFUN] perfect: tracked " + PerfectPause.Tracked + " on course " + PerfectPause.ThreatOnCourse() + " hints " + FirstTimeHints.FreePress + " started " + score.RunHasStarted + " killcam " + KillCam.Playing);
        PauseSlam.OnPaused(null);
        PauseSlam.Advance(.3f);
        for (int i = 0; i < 4; i++) AltitudeShipFx.StepCosmetic(.04f);
        Debug.Log("[PAUSEFUN] perfect: armed " + PerfectPause.Armed + " caption " + PauseSlam.ShownCaption + " roll " + AltitudeShipFx.RollDegrees);
        Canvas.ForceUpdateCanvases();
        rig.Sync();
    }

    static void StageLine(ScreenFitRig rig)
    {
        var ship = StageShip(rig, 0, true, 1);
        Vector3 from = new Vector3(-1.6f, -3f, 0f), to = new Vector3(1.4f, 2.2f, 0f);
        foreach (float u in new[] { .3f, .5f, .7f })
        {
            var e = EnemyFactory.Create(EnemyRoster.One(0, EnemyRole.Alien), Vector3.Lerp(from, to, u), Quaternion.identity, 1f, true);
            ClearTarget.Ensure(e);
        }
        ship.transform.position = to;
        while (!PauseLine.Prewarm()) { }
        int cut = PauseLine.Cut(from, to, false);
        if (PauseLine.Slash != null) PauseLine.Slash.gameObject.hideFlags = HideFlags.None;
        var hud = UnityEngine.Object.FindFirstObjectByType<ScoreHud>();
        if (hud != null) hud.ShowWord(BlinkWords.For(cut), to + Vector3.up * BlinkWords.Above, BlinkWords.Colour(0), BlinkWords.Size, BlinkWords.Seconds, BlinkWords.Rise);
        Debug.Log("[PAUSEFUN] line: cut " + cut + " slash " + PauseLine.SlashShowing);
        Canvas.ForceUpdateCanvases();
        rig.Sync();
    }

    static void StageExhale(ScreenFitRig rig)
    {
        var ship = StageShip(rig, 0, false, 1);
        var battery = ship.GetComponent<FloatieBattery>();
        battery.ResetTimers();
        if (charge > 0f) { battery.WindUp(charge); RosterAttacks.WindUp(charge); }
        battery.Step(0f);
        for (int i = 0; i < battery.Count - 1; i++) if (battery.Extra(i) != null) battery.Extra(i).SendMessage("LateUpdate");
        battery.SendMessage("LateUpdate");
        Canvas.ForceUpdateCanvases();
        rig.Sync();
    }

    static void StageRoll(ScreenFitRig rig)
    {
        var ship = StageShip(rig, 0, true, rollShip);
        collisionDetection.atomCheck = true;
        var shield = ShipShield.For(ship);
        shield.remainingOverride = 5f;
        shield.Show();
        shield.Tick(ShipShield.AnticipationTime + ShipShield.ZipTime + .3f);
        AltitudeShipFx.ShipOverride = ship;
        AltitudeShipFx.BeginPerfectRoll(1);
        float left = rollAt * AltitudeShipFx.PerfectRollSeconds;
        while (left > 1e-5f) { float d = Mathf.Min(left, .05f); AltitudeShipFx.StepCosmetic(d); left -= d; }
        shield.FollowRoll();
        var thruster = ship.GetComponent<ShipThruster>();
        if (thruster != null) thruster.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
        Debug.Log("[PAUSEFUN] roll " + rollShip + " at " + rollAt.ToString("0.00") + ": " + AltitudeShipFx.RollDegrees.ToString("0") + " deg, shield x " + shield.Visual.transform.localScale.x.ToString("0.00"));
        rig.Sync();
    }
}
