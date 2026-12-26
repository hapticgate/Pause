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
        box.Apply(ChestMonster.PopBeat);
        Vector3 at = go.transform.position;
        Object.DestroyImmediate(go);
        var o = DroneChestOpening.Play(PickSource.BossVault, at, DroneChestPickup.VaultUnits, null, BoxTier.Rare);
        if (o == null) throw new System.Exception("no opening built");
        o.Step(t);
        rig.Sync();
    }

    // SOMETHING INSIDE THE BOX, frame strips: the pull, the knocks and the break (elite and vault), the in-flight break under RANDOM
    // UPGRADES, and six vault items in one line. CHESTOPEN_DIR, CHESTOPEN_DEVICES (the first: the strips; all: the six-item line).
    //   scripts/unity-batch.sh -executeMethod ChestOpenCapture.RunMonster
    public static void RunMonster()
    {
        string dir = System.Environment.GetEnvironmentVariable("CHESTOPEN_DIR") ?? "/private/tmp/pause-chest-open";
        string[] ids = (System.Environment.GetEnvironmentVariable("CHESTOPEN_DEVICES") ?? "flip7-1080x2520,flip7-cover-948x1048").Split(',');
        RunLevel.ForceForTests = true;
        try
        {
            float[] pull = { .1f, .3f, .5f, .65f, .76f, .84f };
            float[] elite = { .09f, .2f, .35f, .44f, .63f, .7f, .86f, .93f, 1.02f, 1.1f, 1.22f, 1.4f, 1.7f };
            float[] vault = { .11f, .33f, .55f, .65f, .85f, .95f, 1.12f, 1.2f, 1.28f, 1.38f, 1.5f, 1.7f, 2.05f };
            Strip(dir, "pull-elite", ids[0], pull, (rig, t) => Pull(rig, PickSource.EliteChest, t, 0));
            Strip(dir, "pull-elite-frost", ids[0], pull, (rig, t) => Pull(rig, PickSource.EliteChest, t, 1));
            Strip(dir, "pull-elite-ember", ids[0], pull, (rig, t) => Pull(rig, PickSource.EliteChest, t, 3));
            Strip(dir, "shake-elite", ids[0], elite, (rig, t) => Open(rig, PickSource.EliteChest, t, false, 0));
            Strip(dir, "shake-vault", ids[0], vault, (rig, t) => Open(rig, PickSource.BossVault, t, false, 0));
            Strip(dir, "inflight-elite", ids[0], elite, (rig, t) => Open(rig, PickSource.EliteChest, t, true, 3));
            if (ids.Length > 1) Strip(dir, "shake-elite-cover", ids[1], elite, (rig, t) => Open(rig, PickSource.EliteChest, t, false, 3));
            var combo = DroneTypes.ActiveCombos[0];
            var six = new[]
            {
                new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Gunner, slot = 0, from = 1, to = 2 },
                new PickCard { rarity = PickRarity.Rare, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 1, from = 1, to = 2 },
                new PickCard { rarity = PickRarity.Epic, kind = PickKind.NewType, type = DroneType.Hunter, slot = 2, to = 1 },
                new PickCard { rarity = PickRarity.Legendary, kind = PickKind.LevelUp, type = DroneType.Siphon, slot = 3, from = 3, to = 4 },
                new PickCard { rarity = PickRarity.Common, kind = PickKind.Dust, slot = -1, dust = 12f },
                new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = combo.type, slot = 0, otherSlot = 1, partA = combo.a, partB = combo.b, to = DroneTypes.MaxLevel },
            };
            foreach (string id in new[] { "flip7-cover-948x1048", "flip7-1080x2520", "and-480x854", "and-720x1280", "desk-1100x800" })
                Strip(dir, "vault6-" + id, id, new[] { 9f }, (rig, t) =>
                {
                    ScreenFitScreens.GameInWorld(rig, 0);
                    foreach (var n in new[] { "paused", "goText" }) { var g = SceneUtil.FindAny(n); if (g != null) g.SetActive(false); }
                    Canvas.ForceUpdateCanvases();
                    var view = DroneVaultLineView.Build();
                    rig.Sync();
                    view.Show(six, BoxTier.Legendary, 1); view.Snap(); rig.Sync(); view.Layout(); view.Snap(); rig.Sync();
                });
        }
        finally { RunLevel.ForceForTests = false; DroneChestOpening.ResetForRun(); DroneChestPickup.ClearLive(); ChestMonster.ShipForTests = null; }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Strip(string dir, string name, string id, float[] times, System.Action<ScreenFitRig, float> stage)
    {
        string sub = Path.Combine(dir, name); Directory.CreateDirectory(sub);
        var device = FitDevice.Find(id);
        if (device == null) foreach (var d in FitDevice.Desktops) if (d.id == id) device = d;
        for (int i = 0; i < times.Length; i++)
        {
            float t = times[i];
            using var sandbox = new TestHarness.Sandbox();
            var screen = new FitScreen { id = "chest-" + name, scene = "gameS1", gameplayView = true, fullBleed = true, stage = rig => stage(rig, t) };
            var result = ScreenFitRunner.Run(screen, device, Path.Combine(sub, "f_" + i.ToString("00") + ".png"), 0);
            if (result.error != null) throw new System.Exception(result.error);
        }
        Debug.Log("[CHESTOPEN] wrote " + sub);
    }

    static void Flight(ScreenFitRig rig, int world)
    {
        ScreenFitScreens.GameInWorld(rig, world);
        foreach (var n in new[] { "paused", "goText", "placeFingerHereText" }) { var g = SceneUtil.FindAny(n); if (g != null) g.SetActive(false); }
        foreach (var stale in Resources.FindObjectsOfTypeAll<MeshRenderer>()) if (stale != null && stale.name == "chestPiece") Object.DestroyImmediate(stale.gameObject);   // (the last frame's pieces)
        var ship = GameObject.Find("~FitShip");
        if (ship == null) throw new System.Exception("no ship");
        var art = ShipHullArt.Rest(10);
        if (art == null) throw new System.Exception("no hull art");
        var hull = ship.GetComponent<SpriteRenderer>();
        hull.sprite = art; hull.sortingOrder = 0;
        ship.transform.localScale = Vector3.one * (.9f / art.bounds.size.x);   // (about the drawn width in flight)
        ship.transform.position = new Vector3(0f, rig.WorldView.yMin + rig.WorldView.height * .22f, 0f);
        ChestMonster.ShipForTests = ship.transform;
        foreach (var stale in Resources.FindObjectsOfTypeAll<SpriteRenderer>()) if (stale != null && (stale.name == "bit" || stale.name == "chestBit")) Object.DestroyImmediate(stale.gameObject);
        DroneChestPickup.ClearLive(); DroneChestOpening.ResetForRun(); DronePicks.BeginRun();
    }

    static void Pull(ScreenFitRig rig, PickSource source, float t, int world)
    {
        Flight(rig, world);
        Rect view = rig.WorldView;
        var go = DroneChestPickup.Spawn(source, new Vector3(view.xMin + view.width * .2f, view.yMax - 2f, 0f));
        var box = go.GetComponent<DroneChestPickup>();
        for (float at = 0f; at < t && go != null; at += 1f / 60f) box.Step(1f / 60f);
        rig.Sync();
    }

    static void Open(ScreenFitRig rig, PickSource source, float t, bool flight, int world)
    {
        Flight(rig, world);
        var o = DroneChestOpening.Play(source, ChestMonster.ShipForTests.position + Vector3.up * 2f, flight ? DroneChestPickup.CarriedUnits(source) : source == PickSource.BossVault ? DroneChestPickup.VaultUnits : DroneChestPickup.ChestUnits, null, BoxTier.Normal, flight);
        if (o == null) throw new System.Exception("no opening built");
        o.Step(t);
        // the order (user): PAUSED! and the cards only once the box is done -- the frame past its end shows them
        if (!flight && t >= o.Timing.Total)
        {
            Object.DestroyImmediate(o.gameObject);
            foreach (var bit in Resources.FindObjectsOfTypeAll<SpriteRenderer>()) if (bit != null && bit.name == "chestBit") bit.enabled = false;
            var cards = new[]
            {
                new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Gunner, slot = 0, from = 2, to = 3 },
                new PickCard { rarity = PickRarity.Rare, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 1, from = 1, to = 2 },
            };
            var page = DroneVaultLineView.Build(); rig.Sync();
            page.Show(cards, BoxTier.Normal, 1); page.Snap(); rig.Sync(); page.Layout(); page.Snap();
        }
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
