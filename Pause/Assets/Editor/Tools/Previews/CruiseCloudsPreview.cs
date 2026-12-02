using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Review stills of the clouds at the ship's height (AltitudeClouds' air banks; docs/altitude-change.md): the banks lingering
// after a climb at +0, +3 and +7 s (Verdant), and a cruise bank group drifting past the ship on Desert, Ember and Storm. Six
// PNGs, assembled into one strip outside Unity. Nothing here is gameplay.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod CruiseCloudsPreview.Run
//   (writes $SHOWCASE_DIR, else Builds/CruiseCloudsPreview/)
public static class CruiseCloudsPreview
{
    const int Width = 540, Height = 1200;
    const float Dt = 1f / 30f;
    static float clock, secondsLeft;
    static bool forceClimb;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/CruiseCloudsPreview";
        dir = Path.GetFullPath(dir);
        Directory.CreateDirectory(dir);
        int code = 1;
        using (new TestHarness.Sandbox())
        {
            try
            {
                AltitudeChange.BannerOverride = s => { };
                AltitudeChange.InputOverride = () => new AltitudeInput { live = true, levelClock = clock, secondsLeft = secondsLeft, forceClimb = forceClimb };
                AltitudeChange.CardUpOverride = () => false;
                AltitudeSpeed.Enabled = false;
                int shots = Linger("Verdant", dir);
                foreach (var w in new[] { "Desert", "Ember", "Storm" }) shots += Cruise(w, dir);
                Debug.Log("[CRUISE-CLOUDS] " + shots + " stills in " + dir);
                code = shots == 6 ? 0 : 1;
            }
            catch (System.Exception e) { Debug.LogException(e); }
            finally
            {
                AltitudeSpeed.Enabled = true;
                AltitudeChange.InputOverride = null;
                AltitudeChange.BannerOverride = null;
                AltitudeChange.CardUpOverride = null;
                AltitudeShipFx.ShipOverride = null;
                AltitudeChange.Reset();
                Time.timeScale = 1f;
            }
        }
        EditorApplication.Exit(code);
    }

    static Camera Scene(string world, out WorldBackdrop wb, out GameObject ship)
    {
        AltitudeChange.Reset();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .6f;
        forceClimb = false;
        clock = 10f; secondsLeft = 150f;   // (the level's opening: never the last world's clock, which could start its descent)
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = Width / (float)Height;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, Width, Height);
        ship = new GameObject("~Ship", typeof(SpriteRenderer));
        var hull = ship.GetComponent<SpriteRenderer>();
        hull.sprite = ShipHullArt.Get(14, 0, 0, 0);
        hull.sortingOrder = 0;   // (the in-game hull's order: the air banks stay under it)
        if (hull.sprite != null) ship.transform.localScale = Vector3.one * (1.05f / hull.sprite.bounds.size.x);
        ship.transform.position = new Vector3(0f, -3f, 0f);
        AltitudeShipFx.ShipOverride = ship;
        wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        return cam;
    }

    static void Fly(WorldBackdrop wb, float seconds, bool advance = true)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            wb.Step(Dt);
            if (advance) clock += Dt;
            secondsLeft = Mathf.Max(0f, 160f - clock);
        }
    }

    static int Linger(string world, string dir)
    {
        WorldBackdrop wb; GameObject ship;
        var cam = Scene(world, out wb, out ship);
        var plan = AltitudeTuning.For(world);
        clock = plan.diveAt - AltitudeTuning.WarnSeconds - .1f;
        Fly(wb, AltitudeTuning.WarnSeconds + .1f + AltitudeTuning.DiveSeconds + 1f);
        clock = plan.climbAt;
        for (float t = 0f; t < 6f && AltitudeChange.Phase != AltitudePhase.Done; t += Dt) Fly(wb, Dt);
        var cl = AltitudeChange.Clouds;
        int n = 0;
        float at = 0f;
        foreach (float s in new[] { 0f, 3f, 7f })
        {
            Fly(wb, s - at);
            at = s;
            Debug.Log("[CRUISE-CLOUDS] " + world + " linger +" + s + " s: " + (cl != null ? cl.LingerBanks : -1) + " banks");
            PreviewCapture.SavePng(cam, Width, Height, Path.Combine(dir, "1_linger_" + world.ToLower() + "_t" + s + ".png"), true);
            n++;
        }
        Object.DestroyImmediate(ship);
        return n;
    }

    // A group under way on the world: held at the level's opening (no descent comes) until one has three banks on the view,
    // at least one of them at the ship's height.
    static int Cruise(string world, string dir)
    {
        WorldBackdrop wb; GameObject ship;
        var cam = Scene(world, out wb, out ship);
        clock = 10f;
        AltitudeClouds cl = null;
        bool ok = false;
        for (float t = 0f; t < 240f && !ok; t += Dt)
        {
            Fly(wb, Dt, false);
            cl = AltitudeChange.Clouds;
            // (a group with its banks well into the view, one of them at the ship's height)
            ok = cl != null && cl.CruiseBanks >= 3 && cl.ShipPlaneBanks >= 1;
        }
        Debug.Log("[CRUISE-CLOUDS] " + world + " cruise: " + (cl != null ? cl.Groups + " groups, " + cl.CruiseBanks + " banks, " + cl.ShipPlaneBanks + " at the ship's height, alpha " +
                  cl.ShipPlaneAlpha.ToString("0.00") + ", cover " + cl.AirCover.ToString("0.00") + ", next in " + cl.CruiseWait.ToString("0.0") + " s, phase " + AltitudeChange.Phase : "none"));
        PreviewCapture.SavePng(cam, Width, Height, Path.Combine(dir, "2_cruise_" + world.ToLower() + ".png"), true);
        Object.DestroyImmediate(ship);
        return ok ? 1 : 0;
    }
}
