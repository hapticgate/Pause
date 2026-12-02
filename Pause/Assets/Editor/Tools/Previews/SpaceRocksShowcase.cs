using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Space's background rocks colliding, and the belt clump that replaces the lone cover boulder (SpaceAsteroidDrift,
// SpaceBeltClump), as the phone camera sees them (gameS1, 1080 x 2400 drawn at half size), for review stills:
//
//   rocks_before.png      the retired Space cover boulder (one huge lone asteroid) in view
//   rocks_after.png       the belt clump in the same spot: the rock, its pebble ring and dust, the amber claim beacon
//   rocks_hit_0..2.png    a big rock and a small one meeting: closing in, the shatter, the fragments drifting off
//
//   SHOWCASE_DIR=<dir> Unity -batchmode -quit -projectPath Pause -executeMethod SpaceRocksShowcase.Run
public static class SpaceRocksShowcase
{
    const float Dt = 1f / 60f;
    const int W = 1080, H = 2400;

    static string dir;
    static Camera cam;
    static WorldBackdrop wb;
    static SpaceDirector director;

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
                failures += Section("boulder vs clump", BeforeAfter);
                failures += Section("collision", Collision);
            }
            finally
            {
                CoverBoulders.TestAnyWorld = false;
                CoverBoulders.Dispose();
                SpaceDirector.RunOnOverride = false;
                SpaceDirector.ClumpDisabled = false;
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
        cam = Camera.main;
        cam.aspect = W / (float)H;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, W, H);
        PlayField.Reset();
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = false;
        score.pauseCounter = 0;
        Time.timeScale = 1f;
        moveBackGround.speed = .25f;
        Random.InitState(11 + variant);
        var paused = SceneUtil.FindAny("paused");
        if (paused != null) paused.SetActive(false);
        SpaceDirector.RunOnOverride = true;
        SpaceDirector.ClumpDisabled = true;          // (placed by hand here)
        SpaceDirector.AsteroidSeedOverride = 300 + variant;
        SpaceSkySelection.Force(variant, false);
        wb = WorldBackdrop.Create("Space");
        wb.Show("Space", false);
        director = wb.Current.Director as SpaceDirector;
        if (director == null || director.AsteroidDrift == null || !director.AsteroidDrift.Ready) throw new System.Exception("no Space drift field");
        Steps(3f);
    }

    static void Steps(float seconds) { for (float t = 0f; t < seconds - 1e-4f; t += Dt) wb.Step(Dt); }

    static void BeforeAfter()
    {
        Scene(3);
        var drift = director.AsteroidDrift;
        // keep the rocks out of the frame centre for the comparison
        foreach (var r in drift.Rocks) if (r.active && Mathf.Abs(r.piece.y - 1.2f) < 2f) { r.baseY = -3.5f; r.piece.y = -3.5f; }
        CoverBoulders.TestAnyWorld = true;
        CoverBoulders.Prewarm();
        var b = CoverBoulders.Spawn(0, 1);
        if (b == null) throw new System.Exception("the Space boulder did not spawn");
        b.Hold(new Vector2(0.2f, 1.6f));
        Capture("rocks_before.png", W / 2, H / 2);
        CoverBoulders.Clear();
        drift.Clump.Place(0.2f, 1.6f, 1);
        Steps(2f);
        // the beacon lit for the still
        for (int i = 0; i < 400 && drift.Clump.Beacon.color.a < 0.9f; i++) wb.Step(Dt);
        Capture("rocks_after.png", W / 2, H / 2);
        drift.Clump.Hide();
    }

    static void Collision()
    {
        Scene(2);
        var drift = director.AsteroidDrift;
        SpaceAsteroidDrift.Rock small = null, big = null;
        for (int i = 0; i < 900 && drift.ActiveCount < 3; i++) wb.Step(Dt);
        foreach (var r in drift.Rocks)
        {
            if (!r.active) continue;
            if (small == null || r.piece.size < small.piece.size) small = r;
            if (big == null || r.piece.size > big.piece.size) big = r;
        }
        if (big == null || small == big) throw new System.Exception("no two rocks");
        // everything else out of the way
        foreach (var r in drift.Rocks) if (r.active && r != small && r != big) { r.baseY = 4.5f; r.piece.y = 4.5f; }
        small.sizeT = 0.1f; big.sizeT = 0.85f;
        small.piece.tier = big.piece.tier = 3;
        big.fate = SpaceAsteroidDrift.FateNone;
        small.fate = SpaceAsteroidDrift.FateRock; small.aimRock = big; small.aimId = big.id;     // (no dodge: a meeting course)
        float contact = (SpaceAsteroidDrift.Reach(small) + SpaceAsteroidDrift.Reach(big)) * SpaceDirector.CollideShare;
        const float vs = 0.4f, vb = -0.12f;
        small.baseX = small.piece.x = 0.6f - contact - (vs - vb) * 0.7f;
        big.baseX = big.piece.x = 0.6f;
        small.baseY = big.baseY = small.piece.y = big.piece.y = -0.4f;
        small.piece.vx = vs; small.speed = vs; small.heading = 0f;
        big.piece.vx = vb; big.speed = -vb; big.heading = 180f;
        small.swayAmp = big.swayAmp = 0f;
        for (int i = 0; i < 20; i++) wb.Step(Dt);
        Capture("rocks_hit_0.png", W / 2, H / 2);
        int shatters = drift.Shatters;
        for (int i = 0; i < 240 && drift.Shatters == shatters; i++) wb.Step(Dt);
        Debug.Log("[SHOWCASE] shatter " + (drift.Shatters > shatters) + ", fragments " + drift.LiveFrags);
        for (int i = 0; i < 4; i++) wb.Step(Dt);
        Capture("rocks_hit_1.png", W / 2, H / 2);
        Steps(0.8f);
        Capture("rocks_hit_2.png", W / 2, H / 2);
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
