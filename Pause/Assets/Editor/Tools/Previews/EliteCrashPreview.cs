using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ELITES CRASH INTO THE CANNONS, rendered by the real engine (GroundCannons.Wrecks): on Ember v2 and Tide v3 the pass comes
// (warning, dive, low), then three of the world's own elites fly in, take the pilot's hits and go down -- each one a burning,
// spinning, shrinking, smoking wreck curving in onto a cannon on screen, a large blast, and the cannon charred, askew and
// smoking for the rest of the pass. The guns hold their fire (the shells would only cover the crashes).
//
//   <dir>/elite_crash_<world>_v<n>_frames/fNNN.png   the whole run at 30 fps, 432 x 960 (a 1080 x 2400 phone, scaled)
//
//   SHOWCASE_DIR=<dir> Unity -batchmode -quit -projectPath Pause -executeMethod EliteCrashPreview.Run
//   (CI: unity-tests.yml, workflow_dispatch with preview=EliteCrashPreview.Run: the frames and a GIF in the showcase artifact)
public static class EliteCrashPreview
{
    const float Dt = 1f / 60f;
    const int PhoneW = 1080, PhoneH = 2400, W = 432, H = 960;
    static readonly (string world, int variant)[] Shots = { ("Ember", 2), ("Tide", 3) };

    static float clock, secondsLeft;
    static bool live;
    static Camera cam;
    static RenderTexture rt;
    static Texture2D png;
    static int shot, frame;
    static string frames;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = System.Environment.GetEnvironmentVariable("ELITE_CRASH_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/EliteCrashPreview";
        int failures = 0;
        using (new TestHarness.Sandbox())
        {
            bool savedEnabled = AltitudeTuning.Enabled;
            float savedSpeed = moveBackGround.speed;
            try
            {
                AltitudeTuning.Enabled = true;
                AltitudeSpeed.Enabled = false;
                AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft };
                AltitudeChange.BannerOverride = s => { };
                GroundCannons.PreviewFx = true;
                GroundCannons.CannonKillChanceOverride = () => 1f;   // (every kill goes onto a gun: the crash is the subject, not the odds)
                foreach (var s in Shots) failures += Render(dir, s.world, s.variant);
            }
            catch (System.Exception e) { Debug.LogException(e); failures++; }
            finally
            {
                GroundCannons.PreviewFx = false;
                GroundCannons.CannonKillChanceOverride = null;
                GroundCannons.AllowOverride = null;
                AltitudeChange.InputOverride = null;
                AltitudeChange.BannerOverride = null;
                AltitudeSpeed.Enabled = true;
                AltitudeShipFx.ShipOverride = null;
                EliteSystem.PlayerOverride = null;
                AltitudeChange.Reset();
                EliteSystem.Clear();
                AltitudeTuning.Enabled = savedEnabled;
                moveBackGround.speed = savedSpeed;
                Time.timeScale = 1f;
                foreach (var s in Shots) BackdropVariants.For(s.world).Reset();
                if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); rt = null; }
                if (png != null) { Object.DestroyImmediate(png); png = null; }
            }
        }
        Debug.Log("[ELITE-CRASH-PREVIEW] done -> " + dir + " (" + failures + " failures)");
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    static int Render(string dir, string world, int variant)
    {
        EliteSystem.Clear();
        AltitudeChange.Reset();
        live = false;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .6f;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        var vars = BackdropVariants.For(world);
        vars.Reset();
        vars.Seed(23);
        if (!vars.Installed(variant)) { Debug.LogWarning("[ELITE-CRASH-PREVIEW] " + world + " v" + variant + " is not installed: v1"); variant = 1; }
        vars.Force = variant;
        string name = "elite_crash_" + world.ToLowerInvariant() + "_v" + variant;
        frames = Path.Combine(dir, name + "_frames");
        Directory.CreateDirectory(frames);
        shot = 0; frame = 0;

        cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = PhoneW / (float)PhoneH;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, PhoneW, PhoneH);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;

        // the pilot: the starter hull at its row
        var ship = new GameObject("~Ship", typeof(SpriteRenderer));
        ship.transform.position = new Vector3(0f, -3.2f, 0f);
        var hull = ship.GetComponent<SpriteRenderer>();
        hull.sprite = ShipHullArt.Rest(ShipId.Starter, 0);
        float hs = hull.sprite != null ? shopingShips.NormalizedHullScale(hull.sprite) : 1f;
        ship.transform.localScale = new Vector3(hs, hs, 1f);
        hull.sortingOrder = 10;
        EliteSystem.PlayerOverride = ship.transform;
        AltitudeShipFx.ShipOverride = ship;

        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        GroundCannons.ResetCounters();
        GroundCannons.AllowOverride = () => false;   // (the guns hold: the crashes are the subject)
        var plan = AltitudeTuning.For(world);
        clock = plan.diveAt - AltitudeTuning.WarnSeconds - .1f;
        secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
        live = true;
        // the pass: down to low altitude, the cannons in (not captured)
        for (float t = 0f; t < AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 2.2f; t += Dt) Step(wb, false);
        for (int i = 0; i < 30; i++) Step(wb, true);

        int roster = System.Array.IndexOf(EnemyRoster.WorldKeys, world.ToLowerInvariant());
        var defs = new List<EliteDef>();
        EliteCatalog.ForWorld(roster, defs);
        if (defs.Count == 0) defs.Add(BaseEliteDefs.For("gunship"));
        int failures = 0;
        float top = cam.transform.position.y + cam.orthographicSize;
        for (int k = 0; k < 3; k++)
        {
            int c = OnScreenCannon();
            if (c < 0) { Debug.LogWarning("[ELITE-CRASH-PREVIEW] " + world + ": no live cannon on screen for kill " + (k + 1)); failures++; break; }
            // shot down well away from the guns (2.5 - 4 u from the nearest live one), so the fall onto one travels and curves
            Vector2 row = Vector2.zero; float bestGap = -999f;
            for (float x = -1.8f; x <= 1.81f; x += .45f)
                for (float y = top - 1.4f; y >= top - 4.2f; y -= .35f)
                {
                    float gap = 99f;
                    for (int i = 0; i < GroundCannonTuning.Pool; i++)
                        if (GroundCannons.ShotsOf(i) >= 0 && !GroundCannons.IsWrecked(i)) gap = Mathf.Min(gap, Vector2.Distance(GroundCannons.CannonPoint(i), new Vector2(x, y)));
                    float score = -Mathf.Abs(gap - 3.2f) - .15f * k * Mathf.Abs(y - (top - 2f));
                    if (score > bestGap) { bestGap = score; row = new Vector2(x, y); }
                }
            float side = row.x >= 0f ? 1f : -1f;
            row.x += side * .6f;   // (the strafe carries it back .6 toward the middle before the kill)
            Vector2 entry = new Vector2(row.x, top + 1.2f);
            var e = EliteShip.CreateInPlay(defs[k % defs.Count], entry);
            e.AttackCooldown = 99f;
            const float In = .7f, Strafe = .7f;
            Vector2 pos = entry, vel = Vector2.zero;
            for (float t = 0f; t < In + Strafe && e != null && e.State != EliteState.Dead; t += Dt)
            {
                Vector2 was = pos;
                if (t < In) { float u = t / In; u = 1f - (1f - u) * (1f - u); pos = Vector2.Lerp(entry, row, u); }
                else pos = row + new Vector2(-side * .85f * (t - In), 0f);
                vel = (pos - was) / Dt;
                EliteSystem.Step(Dt);
                if (e == null) break;
                e.transform.position = pos;
                e.Velocity = vel;
                // the pilot's hits through the strafe (each a small blast on it), the last one only at the end
                if (t >= In && Mathf.Repeat(t - In, .22f) < Dt && e.Hearts > 1) e.TakeShipAttack(ShipId.Starter, 1f, pos + new Vector2(0f, -.2f));
                Step(wb, true);
            }
            if (e != null && e.State != EliteState.Dead)
            {
                e.transform.position = pos;
                e.Velocity = vel;
                e.ForceDie(EliteDamage.PlayerWeapon);
            }
            int target = GroundCannons.LastWreckTarget, before = GroundCannons.CannonsWrecked;
            for (float t = 0f; t < GroundCannonTuning.WreckSeconds + .9f; t += Dt) { EliteSystem.Step(Dt); Step(wb, true); }
            bool landed = target >= 0 && GroundCannons.IsWrecked(target) && GroundCannons.CannonsWrecked == before + 1;
            Debug.Log("[ELITE-CRASH-PREVIEW] " + world + " v" + variant + " kill " + (k + 1) + " (" + defs[k % defs.Count].key + "): onto cannon " + target + ", landed and disabled it: " + landed);
            if (!landed) failures++;
        }
        for (int i = 0; i < 45; i++) Step(wb, true);
        Debug.Log("[ELITE-CRASH-PREVIEW] " + world + " v" + variant + ": " + shot + " frames -> " + frames + "; " + GroundCannons.CannonsWrecked + " cannons wrecked, " + GroundCannons.WreckGroundCrashes + " ground crashes");
        EliteSystem.Clear();
        return failures;
    }

    static int OnScreenCannon()
    {
        float halfH = cam.orthographicSize - .5f, halfW = cam.orthographicSize * cam.aspect - .4f;
        Vector2 c0 = cam.transform.position;
        for (int i = 0; i < GroundCannonTuning.Pool; i++)
        {
            if (GroundCannons.ShotsOf(i) < 0 || GroundCannons.IsWrecked(i)) continue;
            Vector2 p = GroundCannons.CannonPoint(i) - c0;
            if (Mathf.Abs(p.x) < halfW && Mathf.Abs(p.y) < halfH) return i;
        }
        return -1;
    }

    // One frame: the level clock, the backdrop (and with it the pass and the cannons), the blasts' flipbooks; every other
    // frame captured (30 fps).
    static void Step(WorldBackdrop wb, bool capture)
    {
        wb.Step(Dt);
        clock += Dt;
        secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
        foreach (var fx in Object.FindObjectsByType<FlipbookFx>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) fx.Tick(Dt);
        foreach (var fx in Object.FindObjectsByType<LegacyExplosionFx>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) fx.Tick(Dt);
        if (capture && frame++ % 2 == 0) Capture(Path.Combine(frames, "f" + (shot++).ToString("000") + ".png"));
    }

    static void Capture(string file)
    {
        if (rt == null) rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        if (png == null) png = new Texture2D(W, H, TextureFormat.RGB24, false);
        var previous = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        png.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        png.Apply();
        File.WriteAllBytes(file, png.EncodeToPNG());
        RenderTexture.active = old;
        cam.targetTexture = previous;
    }
}
