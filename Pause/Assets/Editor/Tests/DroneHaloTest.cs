using UnityEngine;

// NO HALO ROUND A DRONE (user: "why does all the drones have a halo around them?").
//
// Before: DroneUpgradeMarks drew a soft coloured disc ("Aura", drone_aura) behind EVERY drone of a dust level-up run, and DroneForms drew a
// bright type-coloured ring ("aura", the wave-2 Halo sprite) round every wave-2 drone. Both are gone: a drone is its own drawing, with the
// small notch arc under it and the chin badge. This pins it for the drones as a run flies them: no sprite renderer named or drawn like an
// aura / halo exists under the drone marks or the drone forms, whatever the type, level or mastery.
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
        var types = new[] { DroneType.Ricochet, DroneType.Split, DroneType.Burn, DroneType.Gravity, DroneType.Hunter, DroneType.Sentry };
        foreach (int level in new[] { 1, DroneTypes.MaxLevel })
        {
            for (int i = 0; i < types.Length; i++) DroneBuild.SetType(i, types[i], level);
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
        var m = r.battery.GetComponent<DroneUpgradeMarks>();
        Check("the marks still draw (notch arc + badge kept): a holder exists", m != null && GameObject.Find(DroneUpgradeMarks.HolderName) != null);
        Check("the aura sprite and the wave-2 halo sprite are gone from the code", typeof(DroneUpgradeMarks).GetMethod("AuraSprite") == null && typeof(DroneWave2Art).GetProperty("Halo") == null);
    }
}
