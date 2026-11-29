using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The Tide and Desert levels as the phone camera sees them (gameS1, 1080x2400), every ground set, for the backdrop review:
//
//   tide-vN.png / desert-vN.png        each ground set mid-level, past the cloud ceiling, with the player ship
//   tide-v3-b / -c, desert-v4-b / -c   the same set a third and two thirds of a tile period further on (the whole tile is seen)
//
//   SHOWCASE_DIR=<dir> Unity -batchmode -quit -projectPath Pause -executeMethod BackdropRedoShowcase.Run
public static class BackdropRedoShowcase
{
    const float Dt = 1f / 60f;
    const int W = 1080, H = 2400;
    const float WarmSeconds = 22f;  // the cloud ceiling has cleared

    static string dir;
    static Camera cam;
    static WorldBackdrop wb;
    static GameObject ship;

    public static void Run()
    {
        dir = System.Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/Showcase";
        Directory.CreateDirectory(dir);
        int failures = 0;
        using (new TestHarness.Sandbox())
        {
            try
            {
                failures += Section("tide", () => World("Tide", 4, 3));
                failures += Section("desert", () => World("Desert", 6, 4));
            }
            finally
            {
                BackdropVariants.For("Tide").Reset();
                BackdropVariants.For("Desert").Reset();
                EliteSystem.PlayerOverride = null;
                EliteSystem.Clear();
                BossEncounter.ResetRun();
                PortalPressure.Reset();
                BossRails.Reset();
                PlayField.Reset();
                ScreenInfo.ClearOverride();
                buttonClicks.playerDied = false;
                moveBackGround.speed = .25f;
            }
        }
        Debug.Log("[SHOWCASE] done, " + failures + " section(s) failed -> " + dir);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    static int Section(string name, System.Action body)
    {
        try { body(); Debug.Log("[SHOWCASE] " + name + " ok"); return 0; }
        catch (System.Exception e) { Debug.LogError("[SHOWCASE] " + name + " failed"); Debug.LogException(e); return 1; }
    }

    static GroundPlanner Planner()
    {
        var t = wb.Current.Director as TideDirector;
        if (t != null) return t.Planner;
        var d = wb.Current.Director as DesertDirector;
        return d != null ? d.Planner : null;
    }

    static void World(string world, int index, int redo)
    {
        string tag = world.ToLowerInvariant();
        for (int v = 1; v <= BackdropVariants.MaxVariants; v++)
        {
            Scene(world, index, v);
            Steps(.5f);
            Capture(tag + "-v" + v + ".png");
            if (v != redo) continue;
            var planner = Planner();
            if (planner == null || planner.Tile == null) throw new System.Exception(world + " has no ground planner");
            foreach (string part in new[] { "b", "c" })
            {
                // a third of the tile period on: jump to one view short of it, then fly the last view so the director deals that ground
                float view = cam.orthographicSize * 2f;
                double target = planner.Tile.travel + planner.Tile.TileHeight / 3.0;
                planner.Tile.travel = target - view * 1.3f;
                wb.Current.Tick(0f, 0f);
                moveBackGround.speed = 8f;
                for (int i = 0; i < 60 * 240 && planner.Tile.travel < target; i++) Step(Dt);
                moveBackGround.speed = .25f;
                Steps(.5f);
                Capture(tag + "-v" + v + "-" + part + ".png");
            }
        }
    }

    static void Scene(string world, int index, int variant)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/gameS1.unity");
        EliteSystem.Clear();
        BossEncounter.ResetRun();
        BossRails.Reset();
        PortalPressure.Reset();
        RunLoop.Reset();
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
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, index);
        Random.InitState(7);
        var paused = SceneUtil.FindAny("paused");
        if (paused != null) paused.SetActive(false);
        WorldPainter.Apply(WorldManager.Worlds[index]);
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
        ship = new GameObject("~PfSpawner").AddComponent<spawnShips>().Spawn(ShipId.Starter);
        ship.transform.position = new Vector3(-.6f, ShipReach.StartY, 0f);
        EliteSystem.PlayerOverride = ship.transform;

        BackdropVariants.For(world).Reset();
        BackdropVariants.For(world).Force = variant;
        wb = WorldBackdrop.Create(world);
        wb.Show("Space", false);
        wb.Show(world, false);
        if (wb.Current == null || wb.Current.Director == null) throw new System.Exception(world + " backdrop has no director");
        for (float t = 0f; t < WarmSeconds; t += Dt) wb.Step(Dt);
    }

    static void Step(float dt)
    {
        wb.Step(dt);
        if (ship != null) foreach (var f in ship.GetComponentsInChildren<ShipFlameFlipbook>(true)) f.Step(dt);
    }

    static void Steps(float seconds) { for (float t = 0f; t < seconds - 1e-4f; t += Dt) Step(Dt); }

    static void Capture(string name)
    {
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
        Debug.Log("[SHOWCASE] wrote " + file);
    }
}
