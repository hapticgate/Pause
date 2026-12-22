using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Spire's three altitude bands and the two climb punches as the phone camera sees them (gameS1, 1080x2400), for review:
//
//   roots-02s.png, roots-10s.png, roots-40s.png                  seconds after the level opens
//   cloudcity-02s / -10s / -40s.png, crown-02s / -10s / -40s.png seconds after each band's punch ends
//   climb1-NN.png, climb2-NN.png                                  the two punches (0 = the warning's first frame .. 8 = settled)
//
//   The four climbs (ClimbBands: ground A or B, the Tether Ring, high A or B) each get a folder: groundA-highA, groundA-highB,
//   groundB-highA, groundB-highB.
//   SPIRE_FRAMES_DIR=<dir> Unity -batchmode -projectPath Pause -executeMethod SpireBandFrames.Run
public static class SpireBandFrames
{
    const float Dt = 1f / 30f;
    const int SpireWorld = 7;
    // The frame width: 1080 (the phone) by default; SPIRE_FRAMES_W=948 with SPIRE_FRAMES_H=1048 is the Galaxy Z Flip 7 cover screen.
    static readonly int W = int.TryParse(System.Environment.GetEnvironmentVariable("SPIRE_FRAMES_W"), out int envW) && envW > 0 ? envW : 1080;
    // SPIRE_FRAMES_BURST=1: after each 10 s and 40 s still, a 2 s burst (20 frames, 10 a second: burst-<band>-<10s|40s>-NN.png) for the GIFs of the alive loops.
    static readonly bool Burst = System.Environment.GetEnvironmentVariable("SPIRE_FRAMES_BURST") == "1";
    // The frame height: the phone camera (gameS1) at 1080 x 2400 by default; SPIRE_FRAMES_H=2520 is the Galaxy Z Flip 7 main screen.
    static readonly int H = int.TryParse(System.Environment.GetEnvironmentVariable("SPIRE_FRAMES_H"), out int envH) && envH > 0 ? envH : 2400;
    static string dir;
    static List<string> trace;   // (tests) when set, Capture records instead of rendering
    public static readonly Dictionary<string, float[]> TracePixels = new Dictionary<string, float[]>();   // (tests) name -> a 54 x 120 luminance thumbnail of each frame
    public static readonly Dictionary<string, Vector3> TraceColours = new Dictionary<string, Vector3>();   // (tests) name -> the frame's mean colour
    static Camera cam;
    static WorldBackdrop wb;
    static float clock;

    public static void Run()
    {
        dir = System.Environment.GetEnvironmentVariable("SPIRE_FRAMES_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/SpireFrames";
        Debug.Log("[SPIREFRAMES] frame size " + W + " x " + H + " (SPIRE_FRAMES_H=" + System.Environment.GetEnvironmentVariable("SPIRE_FRAMES_H") + ")");
        Directory.CreateDirectory(dir);
        int failures = 0;
        string baseDir = dir;
        // the four climbs: seed 5 = ground A + high A, 1 = ground A + high B, 0 = ground B + high A, 3 = ground B + high B
        var combos = new[] { (5, "groundA-highA"), (1, "groundA-highB"), (0, "groundB-highA"), (3, "groundB-highB") };
        using (new TestHarness.Sandbox())
        {
            try
            {
                foreach (var (seed, name) in combos)
                {
                    ClimbBands.SeedOverride = seed;
                    dir = Path.Combine(baseDir, name);
                    Directory.CreateDirectory(dir);
                    Walk();
                    if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
                }
            }
            catch (System.Exception e) { Debug.LogException(e); failures++; }
            finally
            {
                ClimbBands.SeedOverride = -1;
                AltitudeChange.InputOverride = null;
                AltitudeChange.BannerOverride = null;
                AltitudeChange.PlayOverride = false;
                AltitudeChange.Reset();
                EliteSystem.PlayerOverride = null;
                EliteSystem.Clear();
                BossEncounter.ResetRun();
                PortalPressure.Reset();
                BossRails.Reset();
                PlayField.Reset();
                ScreenInfo.ClearOverride();
                buttonClicks.playerDied = false;
                if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
            }
        }
        Debug.Log("[SPIREFRAMES] done, failures " + failures + " -> " + dir);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    static void Setup()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/gameS1.unity");
        EliteSystem.Clear();
        BossEncounter.ResetRun();
        BossRails.Reset();
        PortalPressure.Reset();
        RunLoop.Reset();
        AltitudeChange.Reset();
        cam = Camera.main;
        cam.aspect = W / (float)H;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, W, H);
        PlayField.Reset();
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = false;
        score.pauseCounter = 0;
        Time.timeScale = 1f;
        moveBackGround.speed = .25f;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, SpireWorld);
        Random.InitState(7);
        var paused = SceneUtil.FindAny("paused");
        if (paused != null) paused.SetActive(false);
        WorldPainter.Apply(WorldManager.Worlds[SpireWorld]);
        foreach (var name in new[] { "leftPipe", "rightPipe" })
        {
            var wall = GameObject.Find(name);
            if (wall == null) continue;
            var s = wall.transform.localScale;
            s.y = cam.orthographicSize * 2f * 1.085f / wall.GetComponent<MeshFilter>().sharedMesh.bounds.size.y;
            wall.transform.localScale = s;
            RailFit.RefreshTextureTiling(wall);
        }
        BossRails.Measure();
        var ship = new GameObject("~PfSpawner").AddComponent<spawnShips>().Spawn(ShipId.Starter);
        ship.transform.position = new Vector3(-.6f, ShipReach.StartY, 0f);
        EliteSystem.PlayerOverride = ship.transform;
        clock = 0f;
        AltitudeTuning.Enabled = true;
        AltitudeChange.PlayOverride = true;
        AltitudeChange.BannerOverride = s => { };
        AltitudeChange.InputOverride = () => new AltitudeInput { live = true, levelClock = clock, secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock) };
        wb = WorldBackdrop.Create("Spire");
        wb.Show("Space", false);
        wb.Show("Spire", false);
    }

    static void Step(float seconds)
    {
        for (float t = 0f; t < seconds - 1e-4f; t += Dt) { wb.Step(Dt); clock += Dt; }
    }

    static void Walk()
    {
        Setup();
        // the roots: 2 s, 10 s, 40 s in
        Step(2f); Capture("roots-02s.png");
        Step(8f); Capture("roots-10s.png"); BurstOf("roots-10s");
        Step(30f - BurstSpent); Capture("roots-40s.png"); BurstOf("roots-40s");
        // gate 1
        Step(ClimbTuning.Gate1At - ClimbTuning.WarnSeconds - clock);
        Punch("climb1");
        Step(2f); Capture("cloudcity-02s.png");
        Step(8f); Capture("cloudcity-10s.png"); BurstOf("cloudcity-10s");
        Step(30f - BurstSpent); Capture("cloudcity-40s.png"); BurstOf("cloudcity-40s");
        // gate 2
        Step(ClimbTuning.Gate2At - ClimbTuning.WarnSeconds - clock);
        Punch("climb2");
        Step(2f); Capture("crown-02s.png");
        Step(8f); Capture("crown-10s.png"); BurstOf("crown-10s");
        Step(30f - BurstSpent); Capture("crown-40s.png"); BurstOf("crown-40s");
    }

    // The loops of the band's director on screen right now (pinned loops + movers), logged beside each burst so the review can pick the busiest.
    static float BurstSpent;   // (seconds a burst took: the next still is still 40 s after its band opened)
    static void BurstOf(string name)
    {
        if (!Burst || trace != null) return;
        BurstSpent = name.EndsWith("10s") ? 2f : 0f;
        var d = wb.Current != null ? wb.Current.Director as SpireDirector : null;
        int live = 0;
        if (d != null && d.AliveSpots != null) foreach (var p in d.AliveSpots.items) if (p.active) live++;
        if (d != null && d.AliveMovers != null) foreach (var p in d.AliveMovers.items) if (p.active) live++;
        Debug.Log("[SPIREFRAMES] " + name + ": " + live + " alive loops on screen, set v" + (wb.Current != null ? wb.Current.Variant : -1));
        for (int i = 0; i < 20; i++) { Capture("burst-" + name + "-" + i.ToString("00") + ".png"); Step(.1f); }
    }

    // the warning, the punch (nine frames across it) and the settle
    static void Punch(string name)
    {
        Capture(name + "-00.png");
        if (System.Environment.GetEnvironmentVariable("SPIRE_WARN_PROBE") == "1")
        {
            // (review) the mean colour every twelfth of the warning: is the grade change at the warn a fade or a pop?
            for (int i = 1; i <= 12; i++)
            {
                Step(ClimbTuning.WarnSeconds / 12f);
                Thumb();
                Debug.Log("[WARNPROBE] " + name + " t=" + (i * ClimbTuning.WarnSeconds / 12f).ToString("0.00") + " s mean RGB " + lastMean.x.ToString("0.0") + "," + lastMean.y.ToString("0.0") + "," + lastMean.z.ToString("0.0"));
            }
            return;
        }
        Step(ClimbTuning.WarnSeconds);
        float punch = ClimbTuning.PunchSeconds;
        for (int i = 1; i <= 8; i++) { Step(punch / 8f); Capture(name + "-" + i.ToString("00") + ".png"); }
    }

    // THE CLIMB'S ORDER, headless (SpireClimbOrderTest): one record per frame the tool would capture, "<name> band=<n> set=<variant>[ out=<variant>]".
    public static List<string> Trace(int seed)
    {
        trace = new List<string>();
        TracePixels.Clear();
        TraceColours.Clear();
        ClimbBands.SeedOverride = seed;
        try { Walk(); }
        finally
        {
            ClimbBands.SeedOverride = -1;
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            AltitudeChange.PlayOverride = false;
            AltitudeChange.Reset();
            EliteSystem.PlayerOverride = null;
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        var result = trace;
        trace = null;
        return result;
    }

    static Vector3 lastMean;
    static float[] Thumb()
    {
        const int tw = 54, th = 120;
        var rt = new RenderTexture(tw, th, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = cam.targetTexture;
        float aspect = cam.aspect;
        cam.targetTexture = rt;
        cam.Render();
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(tw, th, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, tw, th), 0, 0);
        var px = tex.GetPixels32();
        RenderTexture.active = old;
        cam.targetTexture = previous;
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(rt);
        var l = new float[px.Length];
        double mr = 0, mg = 0, mb = 0;
        for (int i = 0; i < px.Length; i++) { l[i] = .299f * px[i].r + .587f * px[i].g + .114f * px[i].b; mr += px[i].r; mg += px[i].g; mb += px[i].b; }
        lastMean = new Vector3((float)(mr / px.Length), (float)(mg / px.Length), (float)(mb / px.Length));
        return l;
    }

    static void Capture(string name)
    {
        if (trace != null)
        {
            TracePixels[name] = Thumb();
            TraceColours[name] = lastMean;
            trace.Add(name + " band=" + ClimbBands.Band + " set=" + (wb.Current != null ? wb.Current.Variant : -1) + (wb.OutgoingSet != null ? " out=" + wb.OutgoingSet.Variant : ""));
            return;
        }
        string file = Path.Combine(dir, name);
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        var png = new Texture2D(W, H, TextureFormat.RGB24, false);
        png.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        png.Apply();
        File.WriteAllBytes(file, png.EncodeToPNG());
        RenderTexture.active = old;
        cam.targetTexture = previous;
        Object.DestroyImmediate(png);
        Object.DestroyImmediate(rt);
        Debug.Log("[SPIREFRAMES] wrote " + file + " | seed " + ClimbBands.Seed + " climbBand " + ClimbBands.Band + " mapsTo v" + ClimbBands.Variant + " | set v" + (wb.Current != null ? wb.Current.Variant : -1) +
                  (wb.OutgoingSet != null ? " (fading out v" + wb.OutgoingSet.Variant + ")" : "") + (wb.StagedSet != null ? " staged v" + wb.StagedSet.ForcedVariant + " built " + wb.StagedSet.Built + " root " + wb.StagedSet.Root.gameObject.activeSelf : ""));
    }
}
