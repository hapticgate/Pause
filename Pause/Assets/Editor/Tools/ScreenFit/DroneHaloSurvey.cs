using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// HALO SURVEY: every drone form (L1 + max), evolution (E1 + E3) and fusion, one at a time on the ship, over a dark backdrop (Space) and a bright one
// (Desert). Writes one PNG per frame and logs where the subject is: [SURVEY] <file> <name> <x> <y> <size px>.
//   NOFADE_DIR  output folder   SURVEY_WORLD  0 (dark) | desert (bright)   SURVEY_KIND  form | evo | fusion
public static class DroneHaloSurvey
{
    static DroneType subject; static int level; static DroneTypes.Combo combo; static string kind; static string name; static int slotOut; static float sx, sy, ss;

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("NOFADE_DIR") ?? "Builds/NoFade";
        string worldName = Environment.GetEnvironmentVariable("SURVEY_WORLD") ?? "Space";
        string only = Environment.GetEnvironmentVariable("SURVEY_KIND") ?? "form";
        Directory.CreateDirectory(dir);
        int world = 0;
        for (int i = 0; i < WorldManager.Worlds.Length; i++) if (WorldManager.Worlds[i].displayName == worldName) world = i;
        var device = FitDevice.Find("flip7-1080x2520");
        var jobs = new List<Action>();
        var log = new System.Text.StringBuilder();
        Action<string, DroneType, int, DroneTypes.Combo> add = (k, t, l, c) => jobs.Add(() =>
        {
            kind = k; subject = t; level = l; combo = c; name = t + "_" + (k == "form" ? "L" : k == "evo" ? "E" : "F") + l;
            string file = Path.Combine(dir, "sv-" + worldName + "-" + name + ".png");
            var screen = new FitScreen { id = "survey", scene = "gameS1", gameplayView = true, stage = r => Stage(r, world) };
            sx = sy = ss = -1;
            using (new TestHarness.Sandbox())
            {
                try { var shot = ScreenFitRunner.Run(screen, device, file, 0); if (shot.error != null) log.AppendLine("ERR " + name + " " + shot.error); }
                catch (Exception e) { log.AppendLine("EXC " + name + " " + e.Message); }
            }
            log.AppendLine("[SURVEY] " + Path.GetFileName(file) + " " + name + " " + sx.ToString("F0") + " " + sy.ToString("F0") + " " + ss.ToString("F0"));
        });
        if (only == "form") foreach (var t in DroneTypes.Pool) if (DroneTypes.ClassOf(t) == DroneClass.Form) { add("form", t, 1, default(DroneTypes.Combo)); add("form", t, DroneTypes.MaxLevel, default(DroneTypes.Combo)); }
        if (only == "evo") foreach (var c in DroneTypes.Evolutions) { add("evo", c.type, 1, c); add("evo", c.type, DroneTypes.EvoMaxLevel, c); }
        if (only == "fusion") foreach (var f in DroneTypes.Fusions) add("fusion", f.type, 1, f);
        try { foreach (var j in jobs) j(); }
        finally { RunLevel.ForceForTests = false; DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false; }
        File.AppendAllText(Path.Combine(dir, "survey-log-" + worldName + "-" + only + ".txt"), log.ToString());
        UnityEditor.EditorApplication.Exit(0);
    }

    static DroneTypes.Combo Evo(DroneType t) { foreach (var c in DroneTypes.Evolutions) if (c.type == t) return c; return default(DroneTypes.Combo); }

    static void Stage(ScreenFitRig rig, int world)
    {
        RunLevel.ForceForTests = true;
        DroneWave2.ForceForTests = true;
        DroneWave2.ForceOffForTests = false;
        ShotAtoms.BeginRun(6);
        ScreenFitScreens.WorldBase(rig, world, false);
        TouchInput.PressedOverride = () => true;
        var ship = new GameObject("ship1", typeof(SpriteRenderer));
        spawnShips.ApplyHull(ship, 1);
        var power = ship.AddComponent<ShipPowerController>();
        power.SendMessage("Awake"); power.SendMessage("Start");
        var gun = ship.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        var battery = ship.GetComponent<FloatieBattery>();
        battery.SetLevel(0);
        ship.transform.position = new Vector3(0f, -2f, 0f);
        DroneBuild.BeginRun();
        for (int i = 0; i < (kind == "form" ? 1 : kind == "evo" ? 2 : 3); i++) DroneSquad.CollectCore(DroneMode.Straight);
        if (kind == "fusion") while (DroneSquad.AddBossDrone() >= 0) { }
        DroneBuild.Sync();
        int slot = 0;
        if (kind == "form") DroneBuild.SetType(0, subject, level);
        else if (kind == "evo")
        {
            DroneBuild.SetType(0, combo.a, DroneTypes.MaxLevel); DroneBuild.AddModule(0, combo.b, DroneTypes.MaxLevel);
            int a, b; DroneBuild.Fuse(combo, out a, out b); slot = a;
            if (level > 1) DroneBuild.SetLevel(a, level);
        }
        else
        {
            var ea = Evo(combo.a); var eb = Evo(combo.b);
            DroneBuild.SetType(0, ea.a, DroneTypes.MaxLevel); DroneBuild.AddModule(0, ea.b, DroneTypes.MaxLevel); DroneBuild.SetType(2, eb.a, DroneTypes.MaxLevel); DroneBuild.AddModule(2, eb.b, DroneTypes.MaxLevel);
            int x, y; DroneBuild.Fuse(ea, out x, out y); DroneBuild.Fuse(eb, out x, out y);
            DroneBuild.SetLevel(DroneBuild.SlotOf(ea.type), DroneTypes.EvoMaxLevel); DroneBuild.SetLevel(DroneBuild.SlotOf(eb.type), DroneTypes.EvoMaxLevel);
            DroneBuild.FuseLegendary(combo, out slot);
        }
        battery.Refresh();
        for (int t = 0; t < 40; t++)
        {
            battery.Step(1f / 60f);
            for (int i = 0; i < battery.Count - 1; i++) if (battery.Extra(i) != null) battery.Extra(i).SendMessage("LateUpdate");
        }
        battery.SendMessage("LateUpdate");
        var marks = battery.GetComponent<DroneUpgradeMarks>();
        if (marks != null) marks.Step(.12f);
        rig.Sync();
        var sr = battery.DroneRenderer(slot);
        var cam = Camera.main;
        if (sr != null && cam != null)
        {
            var p = cam.WorldToScreenPoint(sr.bounds.center);
            var e = cam.WorldToScreenPoint(sr.bounds.max) - cam.WorldToScreenPoint(sr.bounds.min);
            sx = p.x; sy = Screen.height - p.y; ss = Mathf.Abs(e.x);
            // the sprite renderers under this drone (code-drawn extras)
            var sb = new System.Text.StringBuilder();
            foreach (var r in sr.GetComponentsInChildren<SpriteRenderer>(true)) if (r.enabled) sb.Append(r.name).Append('/').Append(r.sprite != null ? r.sprite.name : "-").Append('/').Append(r.color.a.ToString("F2")).Append(' ');
            Debug.Log("[SURVEYRENDERERS] " + subject + " " + level + ": " + sb);
        }
        TouchInput.PressedOverride = null;
    }
}
