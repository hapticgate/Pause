using System.IO;
using UnityEditor;
using UnityEngine;

// WHO IS SHOOTING WHOM: stills and a frame strip of a boss fight with four close-range drones (CORONA, SAW MOON, THUNDERHEAD,
// MINELAYER) reaching for the boss (RosterAttacks.BossReach), over the world's own backdrop at 1080x2520: Space, Frost, Desert.
//   <tag>-<world>-f<NN>.png      the frames after a reach begins (NN: frames since)
//   <tag>-<world>-strip.png      the lane between ship and boss, six of those frames side by side, half size
//   <tag>-<world>_frames/        every frame of half a second (the CI preview job makes a GIF of each such folder)
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod DroneReachStills.Run
//   (writes to $SHOWCASE_DIR, else Builds/DroneReachStills; <tag> is $DRONE_REACH_TAG, else "reach")
public static class DroneReachStills
{
    const int Width = 1080, Height = 2520;
    const float Dt = 1f / 60f;
    static readonly DroneType[] Squad = { DroneType.Gunner, DroneType.Corona, DroneType.OrbitBlade, DroneType.TeslaCoil, DroneType.MineLayer };
    static readonly int[] Stills = { 0, 2, 4, 6, 9, 12, 16, 22 };
    static readonly int[] Strip = { 0, 2, 4, 6, 9, 12 };

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/DroneReachStills";
        Directory.CreateDirectory(dir);
        string tag = System.Environment.GetEnvironmentVariable("DRONE_REACH_TAG");
        if (string.IsNullOrEmpty(tag)) tag = Tag;
        bool run = RunLevel.ForceForTests, wave = DroneWave2.ForceForTests;
        using (new TestHarness.Sandbox())
        {
            try
            {
                RunLevel.ForceForTests = true; DroneWave2.ForceForTests = true;
                WorldManager.SpireEnabled = true;
                World(dir, tag, 0, "Space");
                World(dir, tag, 1, "Frost");
                World(dir, tag, 6, "Desert");
            }
            catch (System.Exception ex) { Debug.Log("[REACHSTILLS] EXCEPTION " + ex); }
            finally
            {
                RunLevel.ForceForTests = run; DroneWave2.ForceForTests = wave;
                PauseClock.StepOverride = null; PauseClock.FrameOverride = null;
                BossEncounter.ResetRun();
            }
        }
        EditorApplication.Exit(0);
    }
    public const string Tag = "before";

    static void World(string dir, string tag, int world, string name)
    {
        ShotFeelTest.FreshScene();
        var cam = Camera.main;
        cam.aspect = Width / (float)Height;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, Width, Height);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        ShotAtoms.BeginRun();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        PlayerPrefs.SetInt("spawnShip", 0);
        WorldManager.PinStartWorld(0);
        DroneBuild.BeginRun();
        DroneSquad.BeginRun(Squad.Length);
        for (int k = 0; k < 6 && DroneSquad.ActiveCount < Squad.Length; k++) DroneBuild.Recruit();
        for (int i = 0; i < Squad.Length; i++) DroneBuild.SetType(i, Squad[i], 4);
        ShotAtoms.SetDroneCount(DroneSquad.ActiveCount);
        startMenu.youAreInTutorial = false;
        HeartTierRun.BeginRun(true);
        PlayerPower.Override = -1f;

        var backdrop = new GameObject("~Backdrop").AddComponent<WorldBackdrop>();
        backdrop.Show(name, false);
        for (int i = 0; i < 600; i++) backdrop.Step(Dt);

        var rig = new ShotFeelTest.Rig();
        rig.ship = new GameObject("ship", typeof(SpriteRenderer));
        float row = -.6f * cam.orthographicSize;
        rig.ship.transform.position = new Vector3(0f, row, 0f);
        rig.ship.GetComponent<SpriteRenderer>().sprite = ShipHullArt.StockRest(0);
        rig.ship.GetComponent<SpriteRenderer>().sortingOrder = 60;
        rig.power = rig.ship.AddComponent<ShipPowerController>();
        rig.power.SendMessage("Awake");
        rig.power.SendMessage("Start");
        rig.gun = rig.ship.GetComponentInChildren<UltimateGun>();
        if (rig.gun != null) rig.gun.SendMessage("Awake");
        rig.battery = rig.ship.GetComponent<FloatieBattery>();
        rig.battery.SetLevel(2);
        rig.power.Arm(1e6f);
        int frame = 0;
        PauseClock.Reset();
        PauseClock.StepOverride = () => Dt;
        PauseClock.FrameOverride = () => frame;
        float? scale = BossConfig.HealthScaleOverride;
        try
        {
            BossConfig.HealthScaleOverride = 60f;
            BossEncounter.Begin(world, null);
            var e = BossEncounter.Instance;
            e.Step(.1f, 1f);
            for (int i = 0; i < 400 && e.State == BossEncounter.Phase.Intro; i++) e.Step(.1f, 1f);
            RosterAttacks.Reaches = 0;
            var ship = rig.ship.transform;
            System.Action tick = () =>
            {
                frame++; Time.timeScale = 1f;
                ship.position = new Vector3(Mathf.Sin(frame * .02f) * .9f, row, 0f);
                rig.battery.Step(Dt); e.Step(Dt, 1f); backdrop.Step(Dt);
            };
            for (int n = 0; n < 60 * 4; n++) tick();
            // the next reach
            int was = RosterAttacks.Reaches;
            for (int n = 0; n < 240 && RosterAttacks.Reaches == was; n++) tick();
            string stem = Path.Combine(dir, tag + "-" + name.ToLowerInvariant());
            Directory.CreateDirectory(stem + "_frames");
            var strip = new Texture2D[Strip.Length];
            for (int f = 0; f <= 30; f++)
            {
                var tex = PreviewCapture.Render(cam, Width, Height);
                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(stem + "_frames", "f" + f.ToString("00") + ".png"), png);
                if (System.Array.IndexOf(Stills, f) >= 0) File.WriteAllBytes(stem + "-f" + f.ToString("00") + ".png", png);
                int at = System.Array.IndexOf(Strip, f);
                if (at >= 0) strip[at] = tex; else Object.DestroyImmediate(tex);
                tick();
            }
            // the lane between ship and boss: the middle 720 px, half size, the frames side by side
            const int Lane = 720, Half = 2;
            int w = Lane / Half, h = Height / Half;
            var sheet = new Texture2D(w * Strip.Length, h, TextureFormat.RGB24, false);
            for (int k = 0; k < Strip.Length; k++)
            {
                if (strip[k] == null) continue;
                var px = strip[k].GetPixels((Width - Lane) / 2, 0, Lane, Height);
                var small = new Color[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) small[y * w + x] = px[y * Half * Lane + x * Half];
                sheet.SetPixels(k * w, 0, w, h, small);
                Object.DestroyImmediate(strip[k]);
            }
            sheet.Apply();
            File.WriteAllBytes(stem + "-strip.png", sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            Debug.Log("[REACHSTILLS] " + stem + " (" + RosterAttacks.Reaches + " reaches)");
        }
        finally
        {
            BossConfig.HealthScaleOverride = scale;
            PauseClock.StepOverride = null; PauseClock.FrameOverride = null;
            ShotFeelTest.Teardown(rig);
            BossEncounter.ResetRun();
        }
    }
}
