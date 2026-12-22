using System.IO;
using UnityEngine;

// A REAL in-game render of the chest / vault opening: the run's flight view (HUD, ship, backdrop) in Space and a non-Space world, the real
// DroneChestOpening (the same Play call DroneChestPickup.Open makes) stepped to each moment, and the pick's PAUSED stamp over it.
//   CHESTOPEN_DIR      output folder (default /private/tmp/pause-chest-open)
//   CHESTOPEN_DEVICES  comma list of FitDevice ids (default flip7-1080x2520,flip7-cover-948x1048)
//   CHESTOPEN_WORLDS   comma list of world indexes (default 0,3)
//   scripts/unity-batch.sh -executeMethod ChestOpenCapture.Run
public static class ChestOpenCapture
{
    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("CHESTOPEN_DIR") ?? "/private/tmp/pause-chest-open";
        string ids = System.Environment.GetEnvironmentVariable("CHESTOPEN_DEVICES") ?? "flip7-1080x2520,flip7-cover-948x1048";
        string worlds = System.Environment.GetEnvironmentVariable("CHESTOPEN_WORLDS") ?? "0,3";
        float[] times = { 0f, .1f, .2f, .3f, .4f, .5f, .6f, .7f, .8f, .9f, 1.0f, 1.1f, 1.2f, 1.3f, 1.4f };
        RunLevel.ForceForTests = true;
        try
        {
            foreach (string id in ids.Split(','))
                foreach (string ws in worlds.Split(','))
                {
                    int world = int.Parse(ws);
                    foreach (int variant in new[] { 0, 1, 2 })   // elite chest, boss vault, rare elite chest
                    {
                        bool vault = variant == 1; rare = variant == 2;
                        string sub = Path.Combine(dir, id + "_w" + world + (vault ? "_vault" : rare ? "_chest-rare" : "_chest"));
                        Directory.CreateDirectory(sub);
                        for (int i = 0; i < times.Length; i++)
                        {
                            float t = times[i];
                            using var sandbox = new TestHarness.Sandbox();
                            var device = FitDevice.Find(id);
                            var screen = new FitScreen { id = "chest-open", scene = "gameS1", gameplayView = true, fullBleed = true, stage = rig => Stage(rig, world, vault, t, sub) };
                            var result = ScreenFitRunner.Run(screen, device, Path.Combine(sub, "f_" + i.ToString("00") + ".png"), 0);
                            if (result.error != null) throw new System.Exception(result.error);
                        }
                        Debug.Log("[CHESTOPEN] wrote " + sub);
                    }
                }
        }
        finally { RunLevel.ForceForTests = false; DroneChestOpening.ResetForRun(); }
        UnityEditor.EditorApplication.Exit(0);
    }

    // Boss kill -> vault drop -> hover -> caught -> opening (a rare one), at 1080x2520 (CHESTOPEN_DEVICES): one frame per moment.
    //   scripts/unity-batch.sh -executeMethod ChestOpenCapture.RunBossKill
    public static void RunBossKill()
    {
        string dir = System.Environment.GetEnvironmentVariable("CHESTOPEN_DIR") ?? "/private/tmp/pause-chest-open";
        string id = (System.Environment.GetEnvironmentVariable("CHESTOPEN_DEVICES") ?? "flip7-1080x2520").Split(',')[0];
        // (age since the drop, or -t: seconds into the opening)
        float[] moments = { 0f, .1f, .25f, .5f, 1.5f, 4f, -.0f, -.3f, -.55f, -.75f, -.95f, -1.2f, -1.5f };
        string sub = Path.Combine(dir, "bosskill_" + id); Directory.CreateDirectory(sub);
        RunLevel.ForceForTests = true;
        try
        {
            for (int i = 0; i < moments.Length; i++)
            {
                float m = moments[i]; bool opening = i >= 6;
                using var sandbox = new TestHarness.Sandbox();
                var screen = new FitScreen { id = "chest-bosskill", scene = "gameS1", gameplayView = true, fullBleed = true, stage = rig => StageKill(rig, opening ? -m : m, opening) };
                var result = ScreenFitRunner.Run(screen, FitDevice.Find(id), Path.Combine(sub, "f_" + i.ToString("00") + ".png"), 0);
                if (result.error != null) throw new System.Exception(result.error);
            }
            Debug.Log("[CHESTOPEN] wrote " + sub);
        }
        finally { RunLevel.ForceForTests = false; DroneChestOpening.ResetForRun(); DroneChestPickup.ClearLive(); }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void StageKill(ScreenFitRig rig, float t, bool opening)
    {
        ScreenFitScreens.GameInWorld(rig, 0);
        foreach (var n in new[] { "paused", "goText" }) { var g = SceneUtil.FindAny(n); if (g != null) g.SetActive(false); }
        var ship = GameObject.Find("~FitShip");
        Rect view = rig.WorldView;
        var bossAt = new Vector3(0f, view.yMax - 1.9f, 0f);   // where the boss died
        DroneChestPickup.ClearLive(); DroneChestOpening.ResetForRun();
        var go = DroneChestPickup.Spawn(PickSource.BossVault, bossAt);
        var box = go.GetComponent<DroneChestPickup>();
        if (!opening) { box.Apply(t); rig.Sync(); return; }
        box.Apply(DroneChestPickup.ArriveSeconds + 2f);
        Vector3 at = go.transform.position;
        Object.DestroyImmediate(go);
        var o = DroneChestOpening.Play(PickSource.BossVault, at, DroneChestPickup.VaultUnits, null, BoxTier.Rare);
        if (o == null) throw new System.Exception("no opening built");
        o.Step(t);
        var pv = DronePickView.Build(); pv.ShowStamp(t);
        Canvas.ForceUpdateCanvases();
        rig.Sync();
    }

    static bool rare;
    static void Stage(ScreenFitRig rig, int world, bool vault, float t, string sub)
    {
        ScreenFitScreens.GameInWorld(rig, world);
        foreach (var n in new[] { "paused", "goText" }) { var g = SceneUtil.FindAny(n); if (g != null) g.SetActive(false); }
        var ship = GameObject.Find("~FitShip");
        // caught just above the ship, as a chest is
        Vector3 at = ship != null ? ship.transform.position + new Vector3(0f, vault ? 2.2f : 1.7f, 0f) : Vector3.zero;
        foreach (var stale in Resources.FindObjectsOfTypeAll<SpriteRenderer>()) if (stale != null && stale.name == "bit") Object.DestroyImmediate(stale.gameObject);   // (the pooled bits of an earlier frame)
        DroneChestOpening.ResetForRun();
        var source = vault ? PickSource.BossVault : PickSource.EliteChest;
        var o = DroneChestOpening.Play(source, at, vault ? DroneChestPickup.VaultUnits : DroneChestPickup.ChestUnits, null, rare ? BoxTier.Rare : BoxTier.Normal);
        if (o == null) throw new System.Exception("no opening built");
        o.Step(t);
        Canvas.ForceUpdateCanvases();
        var cam = Camera.main;
        if (o.PlaysFrames && cam != null)
        {
            float w = cam.orthographicSize * 2f * cam.aspect;
            var sr = o.GetComponent<SpriteRenderer>();
            Debug.Log("[CHESTOPEN] " + (vault ? "vault" : "chest") + " world " + world + " t " + t.ToString("0.00") + " box width " + sr.bounds.size.x.ToString("0.000") + " of view " + w.ToString("0.000") + " = " + (sr.bounds.size.x / w * 100f).ToString("0.0") + "%");
        }
        rig.Sync();
    }
}
