using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// In-game review captures of Spire's five elites (the phone camera, gameS1): each launches out of its own dock on its own band's real
// ground and runs its attack. One folder per frame size.
//
//   <key>-dock-0..5.png     the dock's six door cells as the launch plays them (closed, lamp, opening, opening, open, closing)
//   <key>-liftoff.png       the elite coming out of the bay
//   <key>-tell.png          the wind-up: the hazard's footprint dotted on the ground
//   <key>-live.png          the hazard burning
//
//   <key>-seq-0..7.png      (SPIRE_ELITE_SEQ=1) eight frames across the live hazard: 0.1 s apart from ignition (the steam's live time, then its fade)
//
//   <key>-full-000...png    (SPIRE_ELITE_FULL=1) the whole attack at 15 fps: from the first frame of the tell to .4 s after the last hazard is gone (a GIF)
//
//   SPIRE_ELITE_SIZES=1080x2520,948x1048 captures several frame sizes in one run, each into <dir>/<w>x<h>.
//
//   SPIRE_ELITE_DIR=<dir> [SPIRE_ELITE_W=1080 SPIRE_ELITE_H=2520] [SPIRE_ELITE_SEQ=1] [SPIRE_ELITE_FULL=1] [SPIRE_ELITE_ONLY=<key part>] Unity -batchmode -quit -projectPath Pause -executeMethod SpireEliteCapture.Run
public static class SpireEliteCapture
{
    const float Dt = 1f / 30f;
    static int W = 1080, H = 2520;
    static bool seq, full;

    // (elite key, ground set 1..5, dock name)
    static readonly (string key, int variant, string dock)[] Cast =
    {
        ("spire_elite_carillon", 2, "hubcradle"),
        ("spire_elite_steam_kettle", 4, "tanklid"),
        ("spire_elite_gale_vane", 3, "deckhangar"),
        ("spire_elite_arc_rigger", 5, "drumbay"),
        ("spire_elite_rivet_press", 1, "yardlift"),
    };

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("SPIRE_ELITE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/SpireElites";
        if (int.TryParse(System.Environment.GetEnvironmentVariable("SPIRE_ELITE_W"), out int w) && w > 0) W = w;
        if (int.TryParse(System.Environment.GetEnvironmentVariable("SPIRE_ELITE_H"), out int h) && h > 0) H = h;
        string only = System.Environment.GetEnvironmentVariable("SPIRE_ELITE_ONLY");
        seq = System.Environment.GetEnvironmentVariable("SPIRE_ELITE_SEQ") == "1";
        full = System.Environment.GetEnvironmentVariable("SPIRE_ELITE_FULL") == "1";
        var sizes = new List<(int w, int h, string dir)>();
        foreach (var part in (System.Environment.GetEnvironmentVariable("SPIRE_ELITE_SIZES") ?? "").Split(','))
        {
            var wh = part.Trim().Split('x');
            if (wh.Length == 2 && int.TryParse(wh[0], out int sw) && int.TryParse(wh[1], out int sh) && sw > 0 && sh > 0) sizes.Add((sw, sh, Path.Combine(dir, sw + "x" + sh)));
        }
        if (sizes.Count == 0) sizes.Add((W, H, dir));
        foreach (var s in sizes) Directory.CreateDirectory(s.dir);
        int failures = 0;
        bool was = WorldManager.SpireEnabled;
        using (new TestHarness.Sandbox())
        {
            try
            {
                WorldManager.SpireEnabled = true;
                foreach (var s in sizes)
                {
                    W = s.w; H = s.h;
                    foreach (var c in Cast)
                        if (string.IsNullOrEmpty(only) || c.key.Contains(only)) One(s.dir, c.key, c.variant, c.dock);
                }
            }
            catch (System.Exception e) { Debug.LogException(e); failures++; }
            finally
            {
                WorldManager.SpireEnabled = was;
                ClimbBands.End();
                ClimbBands.SeedOverride = -1;
                EliteSystem.PlayerOverride = null;
                EliteSystem.Clear();
                AttackPools.ClearAll();
                BossEncounter.ResetRun();
                PortalPressure.Reset();
                BossRails.Reset();
                PlayField.Reset();
                ScreenInfo.ClearOverride();
                if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
            }
        }
        Debug.Log("[SPIRE-ELITE] done " + W + "x" + H + ", failures " + failures + " -> " + dir);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    static Camera Scene()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/gameS1.unity");
        EliteSystem.Clear();
        AttackPools.ClearAll();
        BossEncounter.ResetRun(); BossRails.Reset(); PortalPressure.Reset(); RunLoop.Reset(); EnemyThreat.Reset(); RailMineLasers.Clear();
        var cam = Camera.main;
        cam.aspect = W / (float)H;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, W, H);
        PlayField.Reset();
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = false;
        score.pauseCounter = 0;
        Time.timeScale = 1f;
        moveBackGround.speed = .25f;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, 7);
        Random.InitState(7);
        var paused = SceneUtil.FindAny("paused");
        if (paused != null) paused.SetActive(false);
        WorldPainter.Apply(WorldManager.Worlds[7]);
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
        return cam;
    }

    static void One(string dir, string key, int variant, string dockName)
    {
        var cam = Scene();
        int band = variant == 1 || variant == 4 ? 0 : variant == 2 ? 1 : 2;
        int seed = 0;
        while (seed < 64 && ClimbBands.VariantFor(band, seed) != variant) seed++;
        ClimbBands.Begin(); ClimbBands.SeedOverride = seed; ClimbBands.Show(band);
        var ship = new GameObject("~PfSpawner").AddComponent<spawnShips>().Spawn(ShipId.Starter);
        ship.transform.position = new Vector3(-.4f, ShipReach.StartY, 0f);
        EliteSystem.PlayerOverride = ship.transform;
        var wb = WorldBackdrop.Create("Spire");
        wb.Show("Spire", false);
        var d = wb.Current != null ? wb.Current.Director as SpireDirector : null;
        if (d == null) { Debug.LogWarning("[SPIRE-ELITE] " + key + ": no Spire director"); return; }
        for (int i = 0; i < 30 * 6; i++) wb.Step(Dt);
        int kind = System.Array.IndexOf(SpireDockTuning.Names, dockName);
        var def = EliteCatalog.Find(key);
        var strip = d.LaunchStrip(kind);
        LandingSite site = default;
        BackdropPiece piece = null;
        var list = new List<LandingSite>();
        bool placed = false;
        for (int i = 0; i < 30 * 1500 && piece == null; i++)
        {
            wb.Step(Dt);
            if (!placed && i % 20 == 0) placed = d.SpawnSite(float.NaN, kind);
            list.Clear();
            d.LandingSites(list);
            foreach (var l in list)
                if (l.kind == SpireDockTuning.Kinds[kind])
                    foreach (var p in d.Sites.items) if (p.active && p.root == l.anchor) { site = l; piece = p; }
        }
        if (piece == null) { Debug.LogWarning("[SPIRE-ELITE] " + key + ": its dock never came into view on v" + variant); return; }
        // keep the dock a little below the top of the view while it opens: wait until it has scrolled into the upper-middle of the frame
        for (int i = 0; i < 30 * 60 && cam.WorldToViewportPoint(piece.root.position).y > .72f; i++) { wb.Step(Dt); EliteSystem.Step(Dt); }
        var e = EliteShip.Create(def, site, 3.2f, EliteDirector.JoinPoint(def, EliteBrains.Create(def.brain).JoinFrom, site.Position));
        e.AttackCooldown = 99f;
        e.EngageLeft = 999f;
        var seen = new HashSet<int>();
        bool lifted = false;
        for (int i = 0; i < 30 * 14; i++)
        {
            wb.Step(Dt);
            EliteSystem.Step(Dt);
            if (e == null) break;
            int cell = System.Array.IndexOf(strip, piece.sr.sprite);
            if (cell >= 0 && seen.Add(cell)) Capture(cam, Path.Combine(dir, key + "-dock-" + cell + ".png"));
            if (!lifted && e.State == EliteState.LiftOff && e.StateTime > .5f) { Capture(cam, Path.Combine(dir, key + "-liftoff.png")); lifted = true; }
            if (e.State == EliteState.Follow || e.State == EliteState.Attack) break;
        }
        if (e == null) return;
        // let it settle on its station, then cast
        for (int i = 0; i < 30 * 4; i++) { wb.Step(Dt); EliteSystem.Step(Dt); e.AttackCooldown = 99f; }
        e.SetSeen(ship.transform.position);
        e.ForceAttack();
        bool tellShot = false, liveShot = false;
        if (full)
        {
            // the whole attack, every second step (15 fps): the tell, the live hazard, its fade, then .4 s of clear board
            int shot = 0, quiet = 0;
            bool began = false;
            for (int i = 0; i < 30 * 8 && e != null && quiet < 12; i++)
            {
                wb.Step(Dt);
                EliteSystem.Step(Dt);
                if (e == null) break;
                e.AttackCooldown = 99f;
                bool busy = AttackJet.Pool.ActiveCount > 0 || AttackHazard.LiveThreat > 0 || e.Telling;
                began |= busy;
                quiet = began && !busy ? quiet + 1 : 0;
                if (i % 2 == 0) Capture(cam, Path.Combine(dir, key + "-full-" + (shot++).ToString("000") + ".png"));
            }
            Debug.Log("[SPIRE-ELITE] " + key + " v" + variant + ": full attack, " + shot + " frames at 15 fps");
            EliteSystem.Clear();
            Object.DestroyImmediate(wb.gameObject);
            return;
        }
        for (int i = 0; i < 30 * 8 && e != null; i++)
        {
            wb.Step(Dt);
            EliteSystem.Step(Dt);
            if (e == null) break;
            if (!tellShot && e.Telling && e.AttackClock > .55f * e.Attack.TellSeconds) { Capture(cam, Path.Combine(dir, key + "-tell.png")); tellShot = true; }
            if (tellShot && !liveShot && seq && AttackHazard.LiveThreat > 0 && e.AttackClock > 0f)
            {
                for (int k = 0; k < 8; k++)
                {
                    Capture(cam, Path.Combine(dir, key + "-seq-" + k + ".png"));
                    for (int s = 0; s < 3; s++) { wb.Step(Dt); EliteSystem.Step(Dt); }
                }
                liveShot = true;
                break;
            }
            if (tellShot && !liveShot && AttackHazard.LiveThreat > 0 && e.AttackClock > 0f) { for (int k = 0; k < 6; k++) { wb.Step(Dt); EliteSystem.Step(Dt); } Capture(cam, Path.Combine(dir, key + "-live.png")); liveShot = true; break; }
            e.AttackCooldown = 99f;
        }
        Debug.Log("[SPIRE-ELITE] " + key + " v" + variant + ": door cells " + string.Join(",", seen) + ", liftoff " + lifted + ", tell " + tellShot + ", live " + liveShot);
        EliteSystem.Clear();
        Object.DestroyImmediate(wb.gameObject);
    }

    static void Capture(Camera cam, string file)
    {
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
    }
}
