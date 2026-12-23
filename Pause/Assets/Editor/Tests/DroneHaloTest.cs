using UnityEngine;

// NO HALO ROUND A DRONE (user: "why does all the drones have a halo around them?").
//
// Before: DroneUpgradeMarks drew a soft coloured disc ("Aura", drone_aura) behind EVERY drone of a dust level-up run, and DroneForms drew a
// bright type-coloured ring ("aura", the wave-2 Halo sprite) round every wave-2 drone. Both are gone: a drone is its own drawing, with the
// small notch arc under it and the chin badge. This pins it for the drones as a run flies them: no sprite renderer named or drawn like an
// aura / halo exists under the drone marks or the drone forms, whatever the type, level or mastery.
// NEVER FADED OR DIMMED (user: "drones shouldn't fade or have halos, they just look like a disk"): every drone body draws at full alpha at every
// angle of its orbit, and the orbit has no dim-the-back rule (DroneOrbit.DimBack / Lit are gone).
public static class DroneHaloTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DRONEHALO] PASS  " : "[DRONEHALO] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    static bool HaloLike(string s) { return !string.IsNullOrEmpty(s) && (s.ToLowerInvariant().Contains("aura") || s.ToLowerInvariant().Contains("halo")); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try { Flight(); }
        finally
        {
            RunLevel.ForceForTests = false; DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
            DroneMissiles.ReleaseAll(); DroneMines.ReleaseAll(); DroneAfflictions.ReleaseAll();
            FloatieBullets.ReleaseAll();
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[DRONEHALO] failures: " + fails);
        return fails;
    }

    static void Flight()
    {
        ShotFeelTest.FreshScene();
        RunLevel.ForceForTests = true;
        DroneWave2.ForceForTests = true;
        DroneWave2.ForceOffForTests = false;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        ShotAtoms.BeginRun(6);
        var r = ShotFeelTest.MakeShip(1, 0, 6, true);
        DroneBuild.Sync();
        var types = new[] { DroneType.Gunner, DroneType.Sweeper, DroneType.Burn, DroneType.Gravity, DroneType.Hunter, DroneType.Sentry };
        foreach (int level in new[] { 1, DroneTypes.MaxLevel })
        {
            for (int i = 0; i < types.Length; i++) DroneBuild.SetType(i, types[i], level);
            DroneBuild.AddModule(0, DroneType.Ricochet, level); DroneBuild.AddModule(1, DroneType.Split, level);   // (modules ride on drones)
            r.battery.Refresh();
            for (int t = 0; t < 30; t++) r.battery.Step(1f / 60f);
            var marks = r.battery.GetComponent<DroneUpgradeMarks>();
            if (marks != null) marks.Step(.12f);

            int bad = 0;
            foreach (var sr in Object.FindObjectsOfType<SpriteRenderer>())
            {
                if (!sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                string sprite = sr.sprite != null ? sr.sprite.name : null, parent = sr.transform.parent != null ? sr.transform.parent.name : null;
                bool underDrone = parent == DroneUpgradeMarks.HolderName || (sr.transform.parent != null && sr.transform.parent.parent != null && sr.transform.parent.parent.name == DroneUpgradeMarks.HolderName);
                if (HaloLike(sr.name) || sr.name == "Notches" || (sprite != null && sprite.Contains("ring") && underDrone) || ((underDrone || sr.GetComponentInParent<DroneForms>() != null) && HaloLike(sprite))) { bad++; Debug.Log("[DRONEHALO] halo-like renderer: " + sr.name + " / " + sprite); }
            }
            Check("level " + level + ": no aura / halo renderer round the flying drones (" + bad + " found)", bad == 0);
        }
        // a lap of the orbit: every flying drone's body keeps alpha 1, front or back
        int sampled = 0, faded = 0, backSeen = 0;
        for (int t = 0; t < 360; t++)
        {
            r.battery.Step(1f / 60f);
            for (int i = 0; i < 6; i++)
            {
                var body = r.battery.DroneRenderer(i);
                if (body == null || !body.enabled || !body.gameObject.activeInHierarchy) continue;
                sampled++;
                if (DroneOrbit.Depth(i) < -.3f) backSeen++;
                if (body.color.a < .999f) faded++;
            }
        }
        Check("a lap of the orbit (" + sampled + " drone samples, " + backSeen + " round the back): no drone body is see-through (" + faded + " faded)", sampled > 0 && faded == 0);
        Check("the orbit has no dim-the-back rule left", typeof(DroneOrbit).GetField("DimBack") == null && typeof(DroneOrbit).GetMethod("Lit") == null);
        // Nova Pulse's code-drawn orb: a crisp disk, every pixel fully opaque or empty (no dithered halo)
        var orbPx = DroneWave2Art.OrbPixels();
        int soft = 0; foreach (var p in orbPx) if (p.a != 0 && p.a != 255) soft++;
        Check("Nova Pulse's orb has no see-through halo pixels (" + soft + ")", soft == 0);
        // no disc-like renderer under any drone: every sprite under a flying drone is the drone's own body or its marks
        int discs = 0;
        foreach (var sr in Object.FindObjectsOfType<SpriteRenderer>())
        {
            if (!sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null) continue;
            string n = (sr.name + " " + sr.sprite.name).ToLowerInvariant();
            if ((n.Contains("disc") || n.Contains("disk") || n.Contains("glow") || n.Contains("aura") || n.Contains("halo")) && sr.GetComponentInParent<FloatieBattery>() != null) { discs++; Debug.Log("[DRONEHALO] disc-like renderer: " + sr.name + " / " + sr.sprite.name); }
        }
        Check("no disc / glow / halo renderer under the ship's drones (" + discs + ")", discs == 0);
        var m = r.battery.GetComponent<DroneUpgradeMarks>();
        Check("the marks still draw (notch arc + badge kept): a holder exists", m != null && GameObject.Find(DroneUpgradeMarks.HolderName) != null);
        Check("the aura sprite and the wave-2 halo sprite are gone from the code", typeof(DroneUpgradeMarks).GetMethod("AuraSprite") == null && typeof(DroneWave2Art).GetProperty("Halo") == null);
    }
}
