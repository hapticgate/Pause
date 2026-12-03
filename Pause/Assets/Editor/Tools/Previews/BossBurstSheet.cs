using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// A still of each boss's pause-check burst (BossPauseCheck: its 2-3 sealed rows, two of them on screen) next to one of its
// geometric waves (BossGeometryPatterns), from the real BossEncounter on the timed rotation. One PNG per frame plus a CSV
// (boss, what, file), for a contact sheet.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod BossBurstSheet.Run
//   (writes to $BOSSBURST_DIR, else Builds/BossBurstSheet)
public static class BossBurstSheet
{
    const int Width = 300, Height = 650;
    const float Dt = 1f / 30f;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("BOSSBURST_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/BossBurstSheet";
        Directory.CreateDirectory(dir);
        var csv = new System.Text.StringBuilder("world,boss,what,file\n");
        using (new TestHarness.Sandbox())
        {
            try
            {
                for (int w = 0; w < BossCatalog.All.Length && w < 7; w++)
                {
                    var boss = BossCatalog.ForWorld(w);
                    var burst = BossHell.PauseCheckFor(boss, w);
                    var st = burst.pattern.streams;
                    // the second row formed, the first one on its way through the ship's rows
                    float at = burst.tellSeconds + st[1].start + .75f;
                    Shoot(dir, w, burst, at, "burst", csv, boss.name + " -- " + burst.name + " (" + st.Length + " rows)");
                    BossAttack geo = null;
                    foreach (var a in boss.signatures)
                        if (geo == null && a.pattern != null && BossPatternRunner.IsGeometry(a.pattern.streams[0].kind)) geo = a;
                    if (geo != null) Shoot(dir, w, geo, geo.tellSeconds + 2.2f, "geometry", csv, boss.name + " -- " + geo.name + " (" + geo.pattern.streams[0].kind + ")");
                }
            }
            finally { BossEncounter.ResetRun(); }
        }
        File.WriteAllText(Path.Combine(dir, "sheet.csv"), csv.ToString());
        EditorApplication.Exit(0);
    }

    static Camera Scene(int world)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.aspect = Width / (float)Height;
        cam.orthographicSize = CameraFit.ComputeSize(5f, 2.85f, Width, Height);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.05f, .05f, .1f);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .37f;
        Time.timeScale = 1f;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        var white = Texture2D.whiteTexture;
        var sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(.5f, .5f), white.width);
        foreach (float side in new[] { -1f, 1f })
        {
            var wall = new GameObject(side < 0 ? "leftPipe" : "rightPipe");
            var sr = wall.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.color = new Color(.16f, .17f, .26f); sr.sortingOrder = -10;
            wall.transform.position = new Vector3(side * 3.15f, 0f, 1f);
            wall.transform.localScale = new Vector3(1.43f, 30f, 1f);
        }
        var ship = new GameObject("ship");
        var s = ship.AddComponent<SpriteRenderer>();
        s.sprite = sprite; s.color = new Color(.9f, .95f, 1f, .5f); s.sortingOrder = -8;
        ship.transform.position = new Vector3(0f, -3.2f, 0f);
        ship.transform.localScale = new Vector3(.45f, .45f, 1f);
        ship.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
        return cam;
    }

    static void Shoot(string dir, int world, BossAttack attack, float seconds, string what, System.Text.StringBuilder csv, string label)
    {
        var cam = Scene(world);
        BossEncounter.Begin(world, null);
        var e = BossEncounter.Instance;
        e.Step(.1f, 1f);
        for (int i = 0; i < 400 && e.State == BossEncounter.Phase.Intro; i++) e.Step(.1f, 1f);
        // clear whatever the rotation started, then the attack comes next
        for (int i = 0; i < 600 && e.Actor.CurrentAttack != null; i++) e.Step(Dt, 1f);
        e.Pool.RecycleAll();
        e.Actor.ForcedSpecial = attack;
        int start = e.Actor.AttacksStarted;
        for (int i = 0; i < 600 && e.Actor.AttacksStarted == start; i++) e.Step(Dt, 1f);
        for (float t = 0f; t < seconds && e.State == BossEncounter.Phase.Fight; t += Dt) e.Step(Dt, 1f);
        var rt = new RenderTexture(Width, Height, 24);
        cam.targetTexture = rt;
        cam.Render();
        var png = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        png.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        png.Apply();
        RenderTexture.active = old;
        string file = "w" + world + "-" + what + ".png";
        File.WriteAllBytes(Path.Combine(dir, file), png.EncodeToPNG());
        csv.Append(world).Append(',').Append(label.Replace(",", " ")).Append(',').Append(what).Append(',').Append(file).Append('\n');
        cam.targetTexture = null;
        Object.DestroyImmediate(png);
        Object.DestroyImmediate(rt);
        Debug.Log("[BOSSBURST] " + file + " " + label);
    }
}
