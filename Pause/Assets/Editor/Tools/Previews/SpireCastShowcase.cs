using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Spire's new cast (Barrage Balloon, Lamp Moth, Girder Crab, Pneumatic Courier) as the game builds them (EnemyFactory, the real size and
// flipbook), on each of Spire's five ground sets with the player's ship for scale, at the Flip 7 main screen (1080 x 2520) and its cover
// screen (948 x 1048), for review:
//
//   spire-cast-v<N>-<WxH>.png
//
//   SHOWCASE_DIR=<dir> Unity -batchmode -quit -projectPath Pause -executeMethod SpireCastShowcase.Run
public static class SpireCastShowcase
{
    const float Dt = 1f / 60f;
    const int Spire = 7;
    const float WarmSeconds = 20f;
    static readonly int[][] Sizes = { new[] { 1080, 2520 }, new[] { 948, 1048 } };
    static string dir;
    static Camera cam;
    static WorldBackdrop wb;
    static GameObject ship;
    static int W, H;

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
                foreach (var size in Sizes)
                    for (int v = 1; v <= BackdropVariants.MaxVariants; v++)
                    {
                        W = size[0]; H = size[1];
                        try { Frame(v); }
                        catch (System.Exception e) { Debug.LogError("[SHOWCASE] v" + v + " " + W + "x" + H + " failed"); Debug.LogException(e); failures++; }
                    }
            }
            finally
            {
                BackdropVariants.For("Spire").Reset();
                EliteSystem.PlayerOverride = null;
                EliteSystem.Clear();
                BossEncounter.ResetRun();
                PortalPressure.Reset();
                BossRails.Reset();
                PlayField.Reset();
                ScreenInfo.ClearOverride();
                buttonClicks.playerDied = false;
            }
        }
        Debug.Log("[SHOWCASE] done, " + failures + " frame(s) failed -> " + dir);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    static void Frame(int variant)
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
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, Spire);
        Random.InitState(7);
        var paused = SceneUtil.FindAny("paused");
        if (paused != null) paused.SetActive(false);
        WorldPainter.Apply(WorldManager.Worlds[Spire]);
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
        ship = new GameObject("~SpireCast").AddComponent<spawnShips>().Spawn(ShipId.Starter);
        ship.transform.position = new Vector3(0f, ShipReach.StartY, 0f);
        EliteSystem.PlayerOverride = ship.transform;

        BackdropVariants.For("Spire").Reset();
        BackdropVariants.For("Spire").Force = variant;
        wb = WorldBackdrop.Create("Spire");
        wb.Show("Space", false);
        wb.Show("Spire", false);
        var director = wb.Current.Director;
        for (int i = 0; i < (int)(WarmSeconds / Dt); i++) wb.Step(Dt);
        float top = cam.orthographicSize;
        string[] keys = { "spire_big", "spire_fighter_5", "spire_fighter_6", "spire_fighter_7" };
        float[] xs = { -.6f, 1.15f, -1.1f, .9f };
        float[] ys = { top * .62f, top * .42f, top * .12f, -top * .12f };
        var made = new System.Collections.Generic.List<GameObject>();
        for (int i = 0; i < keys.Length; i++)
        {
            var def = EnemyRoster.Find(keys[i]);
            var go = EnemyFactory.Create(def, new Vector3(xs[i], ys[i], 0f), Quaternion.identity, 1f, true, false);
            if (go != null) made.Add(go);
        }
        for (int i = 0; i < 30; i++) wb.Step(Dt);
        string file = Path.Combine(dir, "spire-cast-v" + variant + "-" + W + "x" + H + ".png");
        PreviewCapture.SavePng(cam, W, H, file, true);
        Debug.Log("[SHOWCASE] wrote " + file + " (" + made.Count + " units)");
        foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
    }
}
