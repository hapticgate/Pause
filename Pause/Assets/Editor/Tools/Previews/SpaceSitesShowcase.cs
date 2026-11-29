using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Space's story sites in game (SpaceSites.cs), as the phone camera sees them (gameS1, 1080x2400), for review:
//
//   space-sites-vN.png        each sky (v1..v4) with its site centred in view: the floating parts, tethers and lamps, the
//                             director's planets / stations / docks / rocks about, the player ship
//   space_sites_vN_frames/    8 s of it at 15 fps, real time (540 x 1200; CI turns each *_frames folder into <name>.gif)
//
//   SHOWCASE_DIR=<dir> Unity -batchmode -quit -projectPath Pause -executeMethod SpaceSitesShowcase.Run
public static class SpaceSitesShowcase
{
    const float Dt = 1f / 60f;
    const int W = 1080, H = 2400;

    static string dir;
    static Camera cam;
    static WorldBackdrop wb;
    static SpaceDirector director;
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
                for (int v = 1; v <= SpaceDirector.StoryLayouts; v++)
                {
                    int layout = v;
                    failures += Section("v" + v, () => Layout(layout));
                }
            }
            finally
            {
                EliteSystem.PlayerOverride = null;
                EliteSystem.Clear();
                BossEncounter.ResetRun();
                PortalPressure.Reset();
                BossRails.Reset();
                PlayField.Reset();
                buttonClicks.playerDied = false;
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

    static void Scene(int variant)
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
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, 0);
        Random.InitState(7 + variant);
        var paused = SceneUtil.FindAny("paused");
        if (paused != null) paused.SetActive(false);
        WorldPainter.Apply(WorldManager.Worlds[0]);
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

        SpaceSkySelection.Force(variant, false);
        wb = WorldBackdrop.Create("Space");
        wb.Show("Space", false);
        director = wb.Current.Director as SpaceDirector;
        if (director == null || director.StoryLayout != variant) throw new System.Exception("Space backdrop is not flying sky_0" + variant + "'s site");
        // centre the site: scroll the sky so the middle of the site's parts sits mid-view
        float lo = 1e9f, hi = -1e9f;
        foreach (var p in SpaceDirector.StoryParts)
            if (p.layout == variant) { lo = Mathf.Min(lo, p.y - p.h * .5f); hi = Mathf.Max(hi, p.y + p.h * .5f); }
        BackdropTile sky = null;
        foreach (var t in wb.Current.Tiles) if (t.layer.name == "sky") sky = t;
        Vector2 mid = director.StoryWorld(224f, (lo + hi) * .5f, 0);
        if (sky != null) sky.travel += mid.y + sky.TileHeight * 4f;
        Steps(6f);
    }

    static void Step(float dt)
    {
        wb.Step(dt);
        if (ship != null) foreach (var f in ship.GetComponentsInChildren<ShipFlameFlipbook>(true)) f.Step(dt);
    }

    static void Steps(float seconds) { for (float t = 0f; t < seconds - 1e-4f; t += Dt) Step(Dt); }

    static void Layout(int v)
    {
        Scene(v);
        Capture("space-sites-v" + v + ".png", W, H);
        Log("v" + v);
        string frames = Path.Combine(dir, "space_sites_v" + v + "_frames");
        if (Directory.Exists(frames)) Directory.Delete(frames, true);
        Directory.CreateDirectory(frames);
        for (int f = 0; f < 120; f++)
        {
            if (f > 0) for (int s = 0; s < 4; s++) Step(Dt);
            Capture(Path.Combine("space_sites_v" + v + "_frames", f.ToString("000") + ".png"), W / 2, H / 2);
        }
    }

    static void Log(string what)
    {
        float ppu = H / (2f * cam.orthographicSize);
        var pool = director.StoryPieces;
        for (int i = 0; i < pool.items.Count; i++)
        {
            var p = pool.items[i];
            if (!p.active || p.sr.sprite == null) continue;
            Vector3 rel = p.root.position - cam.transform.position;
            Debug.Log("[SHOWCASE] " + what + ": " + p.sr.sprite.name + " pivot at px " + Mathf.RoundToInt(W * .5f + rel.x * ppu) + "," +
                      Mathf.RoundToInt(H * .5f - rel.y * ppu) + " width " + Mathf.RoundToInt(p.size * ppu) + " px");
        }
    }

    static void Capture(string name, int w, int h)
    {
        string file = Path.Combine(dir, name);
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        var png = new Texture2D(w, h, TextureFormat.RGB24, false);
        png.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        png.Apply();
        File.WriteAllBytes(file, png.EncodeToPNG());
        RenderTexture.active = old;
        cam.targetTexture = previous;
        Object.DestroyImmediate(png);
        Object.DestroyImmediate(rt);
    }
}
