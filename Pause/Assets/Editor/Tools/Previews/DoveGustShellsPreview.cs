using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

// A review clip of Dove's Gale Wings bursting the low pass's ground-cannon shells (GroundCannons.GustSweep): the Tide low
// pass with its cannons firing at a weaving Dove, the gust going out every few seconds and the shells caught in it bursting
// in the air. Nothing here is gameplay.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod DoveGustShellsPreview.Run
//   (writes $DOVE_GUST_OUT, else Builds/DoveGustShellsPreview/dove-gust-shells.mp4; $DOVE_GUST_WORLD picks the world,
//    default Tide. The frames are piped to ffmpeg's stdin as raw RGB: no frame files. $FFMPEG overrides ffmpeg's path.)
public static class DoveGustShellsPreview
{
    const int Width = 720, Height = 1280, Fps = 30;
    const float Dt = 1f / 60f;            // two simulation steps a frame
    const float Seconds = 14f, GustEvery = 2.6f;

    static float clock, secondsLeft;

    public static void Run()
    {
        string outPath = System.Environment.GetEnvironmentVariable("DOVE_GUST_OUT");
        if (string.IsNullOrEmpty(outPath)) outPath = "Builds/DoveGustShellsPreview/dove-gust-shells.mp4";
        string world = System.Environment.GetEnvironmentVariable("DOVE_GUST_WORLD");
        if (string.IsNullOrEmpty(world)) world = "Tide";
        string ffmpeg = System.Environment.GetEnvironmentVariable("FFMPEG");
        if (string.IsNullOrEmpty(ffmpeg)) ffmpeg = File.Exists("/opt/homebrew/bin/ffmpeg") ? "/opt/homebrew/bin/ffmpeg" : "ffmpeg";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
        int code = 1;
        using (new TestHarness.Sandbox())
        {
            try { code = Record(world, Path.GetFullPath(outPath), ffmpeg); }
            catch (System.Exception e) { Debug.LogException(e); }
            finally
            {
                AltitudeChange.InputOverride = null;
                AltitudeChange.PlayOverride = false;
                AltitudeChange.BannerOverride = null;
                GroundCannons.ShipOverride = null; GroundCannons.AllowOverride = null;
                EliteDogfight.EligibleOverride = null;
                EliteSystem.PlayerOverride = null;
                AltitudeShipFx.ShipOverride = null;
                AltitudeChange.Reset();
                EliteSystem.Clear();
                AttackPool.StopAll();
                EnemyShove.Clear();
                GroundCannons.Volley.Clear();
                Time.timeScale = 1f;
            }
        }
        EditorApplication.Exit(code);
    }

    static int Record(string world, string outPath, string ffmpeg)
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .6f;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        collisionDetection.cloakTimer = 0f;
        collisionDetection.lifeCounter = 0;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = Width / (float)Height;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, Width, Height);
        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        cam.targetTexture = rt;

        // the Dove, level 0 (no twins), its hull drawn
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt("spawnShip", 14);
        for (int n = 1; n < ShipSkins.PerShip; n++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(14, n));
        var go = new GameObject("~Dove", typeof(SpriteRenderer));
        var hull = go.GetComponent<SpriteRenderer>();
        hull.sprite = ShipHullArt.Get(14, 0, 0, 0);
        hull.sortingOrder = 40;
        if (hull.sprite != null) go.transform.localScale = Vector3.one * (1.05f / hull.sprite.bounds.size.x);
        Vector2 home = new Vector2(0f, -3.2f);
        go.transform.position = home;
        var dove = go.AddComponent<ShipPowerController>();
        dove.SendMessage("Awake");
        dove.SendMessage("Start");
        var gun = go.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        EliteSystem.PlayerOverride = go.transform;
        GroundCannons.ShipOverride = () => go.transform.position;
        GroundCannons.AllowOverride = () => true;
        EliteDogfight.EligibleOverride = w => false;   // (the cannons only: no elite in the clip)
        AltitudeShipFx.ShipOverride = go;

        // the low pass: the level clock just before the warning, then flown until the cannons are firing
        AltitudeChange.BannerOverride = s => { };
        AltitudeChange.InputOverride = () => new AltitudeInput { live = true, levelClock = clock, secondsLeft = secondsLeft };
        AltitudeChange.PlayOverride = true;
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        var plan = AltitudeTuning.For(world);
        clock = plan.diveAt - AltitudeTuning.WarnSeconds - .2f;
        GroundCannons.ResetCounters();
        float t = 0f;
        for (; t < 40f && (GroundCannons.ShellsFired < 6 || AltitudeChange.Phase != AltitudePhase.Low); t += Dt) Sim(wb, dove, t, false);
        Debug.Log("[DOVEGUST-PREVIEW] in the low pass after " + t.ToString("0.0") + " s: phase " + AltitudeChange.Phase + ", cannons " + GroundCannons.ActiveCannons + ", shells fired " + GroundCannons.ShellsFired);

        var psi = new ProcessStartInfo(ffmpeg,
            "-y -loglevel error -f rawvideo -pix_fmt rgb24 -s " + Width + "x" + Height + " -r " + Fps + " -i - -vf vflip -c:v libx264 -pix_fmt yuv420p -crf 18 -movflags +faststart \"" + outPath + "\"")
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, CreateNoWindow = true
        };
        int gusted0 = CannonVolley.TotalGusted, gusts = 0;
        using (var p = Process.Start(psi))
        {
            var stdin = p.StandardInput.BaseStream;
            float start = t, nextGust = .8f;
            int frames = Mathf.RoundToInt(Seconds * Fps);
            for (int f = 0; f < frames; f++)
            {
                for (int s = 0; s < 2; s++)
                {
                    float local = t - start;
                    if (local >= nextGust) { dove.Runner.Fire(); gusts++; nextGust += GustEvery; }
                    Sim(wb, dove, t, true);
                    t += Dt;
                }
                cam.Render();
                var old = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply(false);
                RenderTexture.active = old;
                var raw = tex.GetRawTextureData<byte>();
                stdin.Write(raw.ToArray(), 0, raw.Length);
            }
            stdin.Close();
            string err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (!string.IsNullOrEmpty(err)) Debug.LogWarning("[DOVEGUST-PREVIEW] ffmpeg: " + err);
            Debug.Log("[DOVEGUST-PREVIEW] " + outPath + ": " + frames + " frames, " + gusts + " gusts, " + (CannonVolley.TotalGusted - gusted0) + " shells burst by the gust, " +
                      GroundCannons.PlayerHits + " hits on the Dove; ffmpeg exit " + p.ExitCode);
            return p.ExitCode == 0 && File.Exists(outPath) ? 0 : 1;
        }
    }

    // One simulation step: the level clock, the Dove weaving across the lane, its attack run, and the world (with it the
    // altitude change and the cannons).
    static void Sim(WorldBackdrop wb, ShipPowerController dove, float t, bool weave)
    {
        clock += Dt;
        secondsLeft = Mathf.Max(30f, WorldManager.BaselineWorldSeconds - clock);
        if (weave) dove.transform.position = new Vector3(Mathf.Sin(t * .7f) * 1.3f, -3.2f, 0f);
        collisionDetection.lifeCounter = 0;
        buttonClicks.playerDied = false;
        dove.Runner.Step(Dt);
        EnemyShove.Step(Dt);
        foreach (var a in Object.FindObjectsByType<AttackSprite>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) a.Tick(Dt);
        foreach (var fx in Object.FindObjectsByType<FlipbookFx>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) fx.Tick(Dt);
        wb.Step(Dt);
    }
}
