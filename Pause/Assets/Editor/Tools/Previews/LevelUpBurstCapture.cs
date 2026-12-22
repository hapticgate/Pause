using System.Collections.Generic;
using System.IO;
using UnityEngine;

// REVIEW FRAMES for the level-up resume (LevelUpBurst): enemies and hostile shots close to the ship, the world frozen for a few frames
// (the pick just closed), then the press that flies on: the shield ring grows, the bodies inside it are thrown outward, the shots
// inside it pop, the bodies outside it carry on. One PNG per frame on the Flip 7 (1080x2520); the gif is encoded from them.
//   LUBURST_DIR  output folder (default /tmp/pause-levelup-burst-frames)
//   scripts/unity-batch.sh -executeMethod LevelUpBurstCapture.Run     (needs a GPU: no -nographics)
public static class LevelUpBurstCapture
{
    const int Frames = 30, Hold = 6;           // frames in the clip, of them frozen before the press
    const float FrameDt = 1f / 30f;            // one clip frame
    const float Step = 1f / 60f;               // simulation step (two per frame)
    static int frame;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("LUBURST_DIR") ?? "/tmp/pause-levelup-burst-frames";
        Directory.CreateDirectory(dir);
        var device = FitDevice.Find("flip7-1080x2520");
        for (frame = 0; frame < Frames; frame++)
        {
            using var sandbox = new TestHarness.Sandbox();
            var screen = new FitScreen { id = "levelup-burst", scene = "gameS1", gameplayView = true, fullBleed = true, stage = Stage };
            var r = ScreenFitRunner.Run(screen, device, Path.Combine(dir, "f" + frame.ToString("D3") + ".png"), 0);
            if (r.error != null) Debug.Log("[LUBCAP] frame " + frame + " error " + r.error);
        }
        Debug.Log("[LUBCAP] wrote " + Frames + " frames to " + dir);
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Stage(ScreenFitRig rig)
    {
        ScreenFitScreens.WorldBase(rig, 0, false);
        TouchInput.PressedOverride = () => true;
        EnemyShove.Clear();
        EliteSystem.Clear();
        PlayerInvuln.Reset();
        HostileShots.ResetCounters();
        score.pauseCounter = 0;
        SpawnSpace.ClockOverride = 100f;
        var ship = new GameObject("ship1", typeof(SpriteRenderer));
        spawnShips.ApplyHull(ship, 1);
        ship.transform.position = new Vector3(0f, -2.4f, 0f);
        EliteSystem.PlayerOverride = ship.transform;
        Vector2 at = ship.transform.position;

        // enemies: some inside the 2.8 u ring, some just outside it
        var spots = new[] { new Vector2(-.9f, .9f), new Vector2(1.0f, 1.2f), new Vector2(-1.7f, -.3f), new Vector2(1.6f, -.5f),
                            new Vector2(-1.3f, 3.6f), new Vector2(1.5f, 3.9f), new Vector2(0f, 4.6f) };
        int made = 0;
        foreach (var def in EnemyRoster.All)
        {
            if (made >= spots.Length) break;
            if (def.role == EnemyRole.Chaser || def.role == EnemyRole.Mine) continue;
            var go = EnemyFactory.Create(def, at + spots[made], Quaternion.identity);
            var brain = go.GetComponent<EnemyBrain>();
            if (brain != null) brain.TargetOverride = ship.transform;
            made++;
        }

        // hostile shots flying at the ship: three inside the ring, two outside
        var shot = new EliteDef { key = "burst_cap", world = "frost", shotSize = .26f, shotColor = "#FFB347", shotCore = "#FFFFFF",
                                  lobSeconds = .8f, poolSeconds = 2.5f, hazardCount = 6, hazardSpeed = 1.5f };
        shot.Resolve();
        var from = new[] { new Vector2(.6f, 1.6f), new Vector2(-.7f, 1.9f), new Vector2(1.9f, .2f), new Vector2(-.4f, 3.7f), new Vector2(.9f, 4.3f) };
        foreach (var p in from)
        {
            Vector2 v = (at - (at + p)).normalized * 1.6f;
            EliteSystem.Shots.Fire(null, shot, EliteShots.Kind.Bolt, at + p, v);
        }

        // play to this frame: frozen for Hold frames, then the press (burst + window) and the running world
        int sims = 0;
        for (int f = 0; f < frame; f++)
        {
            if (f == Hold) { LevelUpBurst.Fire(ship.transform); }
            if (f < Hold) continue;
            var fx = ShieldShockwaveFx.Instance;
            for (int s = 0; s < 2; s++) { if (fx != null) fx.Tick(Step); else EnemyShove.Step(Step); EliteSystem.Step(Step); sims++; }
        }
        if (frame == Hold) LevelUpBurst.Fire(ship.transform);
        Debug.Log("[LUBCAP] frame " + frame + " cleared " + LevelUpBurst.LastCleared + " moved " + LevelUpBurst.LastMoved + " safe " + PlayerInvuln.LevelUpSafeRemaining.ToString("F2"));
        rig.Sync();
    }
}
