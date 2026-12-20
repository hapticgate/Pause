using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Review stills for the planet rotation audit and Space's teasers (SpaceTeasers), drawn by the game's own code:
//
//   rotation/<world>/f00..f23.png   the world's planet as PlanetSpin draws it, 24 steps over one whole turn (+ f24 = the loop
//                                   closing: the same picture as f00)
//   space/space_02s.png, _30s, _90s the real Space level's backdrop (the phone camera, 1080 x 2400) after 2 / 30 / 90 s
//
//   PREVIEW_DIR=<dir> Unity -projectPath Pause -executeMethod PlanetTeaserPreview.Run      (graphics: no -nographics)
public static class PlanetTeaserPreview
{
    const int W = 1080, H = 2400;
    static string dir;
    static Camera cam;

    public static void Run()
    {
        dir = System.Environment.GetEnvironmentVariable("PREVIEW_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/PlanetTeasers";
        Directory.CreateDirectory(dir);
        int failures = 0;
        using (new TestHarness.Sandbox())
        {
            try
            {
                failures += Section("rotation", Rotation);
                failures += Section("space", Space);
            }
            finally
            {
                PlanetFlipbooks.ResetForTests();
                SpaceDirector.RunOnOverride = false;
                SpaceDirector.ForcedWorldOverride = -2;
                PlayField.Reset();
            }
        }
        Debug.Log("[PLANETPREVIEW] done, " + failures + " failed -> " + dir);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    static int Section(string name, System.Action body)
    {
        try { body(); Debug.Log("[PLANETPREVIEW] " + name + " ok"); return 0; }
        catch (System.Exception e) { Debug.LogError("[PLANETPREVIEW] " + name + " failed"); Debug.LogException(e); return 1; }
    }

    static void Rotation()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = .6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.03f, .04f, .09f, 1f);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        for (int w = 1; w < PlanetFlipbooks.PlanetWorldCount; w++)
        {
            if (PlanetFlipbooks.PathOf(w) == null) continue;
            var frames = PlanetFlipbooks.Acquire(w);
            if (frames == null) throw new System.Exception("no sheet for world " + w);
            var go = new GameObject("planet");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            var block = new MaterialPropertyBlock();
            string stem = frames[0].name.Substring(0, frames[0].name.IndexOf('_'));
            string sub = Path.Combine(dir, "rotation", stem);
            Directory.CreateDirectory(sub);
            const int steps = 24;
            for (int i = 0; i <= steps; i++)
            {
                PlanetSpin.Apply(sr, block, i / (float)steps * PlanetFlipbooks.TurnSeconds);
                Capture(Path.Combine(sub, "f" + i.ToString("00") + ".png"), 384, 384);
            }
            Object.DestroyImmediate(go);
            PlanetFlipbooks.Release(w);
        }
    }

    static void Space()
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
        moveBackGround.speed = 10f;   // a run's mid speed (HUD ~10)
        Random.InitState(21);
        var paused = SceneUtil.FindAny("paused");
        if (paused != null) paused.SetActive(false);
        SpaceDirector.RunOnOverride = true;
        SpaceDirector.ForcedWorldOverride = -2;
        var wb = WorldBackdrop.Create("Space");
        wb.Show("Space", false);
        float t = 0f;
        foreach (float at in new[] { 2f, 30f, 90f, 150f, 210f })
        {
            for (; t < at - 1e-4f; t += 1f / 30f) { wb.Step(1f / 30f); }
            Capture(Path.Combine(dir, "space_" + ((int)at).ToString("00") + "s.png"), W, H);
            // ... and the next moment a far-world teaser is in the middle of the view (a 2nd still, up to 25 s on)
            var d3 = wb.Current.Director as SpaceDirector;
            for (float k = 0f; d3 != null && k < 25f; k += 1f / 30f)
            {
                bool seen = false;
                foreach (var pool in d3.Bodies)
                    foreach (var pc in pool.items)
                        if (pc.active && pc.worldSpin && pc.parent == null && pc.tier < SpaceTeasers.NearTier && Mathf.Abs(pc.y) < 3.5f) seen = true;
                if (seen) { Capture(Path.Combine(dir, "space_" + ((int)at).ToString("00") + "s_far.png"), W, H); break; }
                wb.Step(1f / 30f); t += 1f / 30f;
            }
            Debug.Log("[PLANETPREVIEW] space at " + at + " s: hi-res " + PlanetFlipbooks.LoadedCount + ", far " + PlanetFlipbooks.FarLoadedCount);
            var dir2 = wb.Current.Director as SpaceDirector;
            if (dir2 != null)
            {
                string spawned = "";
                for (int w = 1; w < dir2.TeaserSpawned.Length; w++) spawned += w + ":" + dir2.TeaserSpawned[w] + " ";
                Debug.Log("[PLANETPREVIEW] teasers spawned " + spawned + "far events " + dir2.FarTeaserCount + " last at " + dir2.LastFarTeaserTime.ToString("0") + " s");
                foreach (var pool in dir2.Bodies)
                    foreach (var piece in pool.items)
                        if (piece.active && piece.kind == SpaceDirector.Planet && piece.parent == null)
                            Debug.Log("[PLANETPREVIEW]   planet " + piece.sr.sprite.name + " tier " + piece.tier + " spin " + piece.worldSpin + " at " + piece.x.ToString("0.0") + "," + piece.y.ToString("0.0"));
            }
        }
    }

    static void Capture(string file, int w, int h)
    {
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
