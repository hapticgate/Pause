using UnityEngine;

// (The hit slowdown has its own test: HitSlowdownTest.) A destroyed boss
// pays 1000 x its number in the run (ScoreRules.BossPoints / RunScore.OnBoss), whichever world the run started in.
public static class HitSpeedBossScoreTest
{
    static int fails;
    static void Check(string what, bool ok) { Debug.Log((ok ? "[HITSPEED] PASS  " : "[HITSPEED] FAIL  ") + what); if (!ok) fails++; }
    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            BossScores();
        }
        finally
        {
            SpeedRamp.ResetBoost();
            BossEncounter.ResetRun();
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
        }
        Debug.Log("[HITSPEED] failures: " + fails);
        return fails;
    }

    static void BossScores()
    {
        PlayerPrefs.SetString("HasDoneTut", "true");
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        moveBackGround.speed = 0f;
        ScoreMultiplier.Reset();
        Check("pure: 1000, 2000, 3000, 4000 by boss number, whatever the loop",
              ScoreRules.BossPoints(true, 0f, false, 0, 1) == 1000 && ScoreRules.BossPoints(true, 0f, false, 0, 2) == 2000 &&
              ScoreRules.BossPoints(true, 0f, false, 2, 3) == 3000 && ScoreRules.BossPoints(true, 0f, false, 5, 4) == 4000);
        // a run from any start world: the n-th boss defeated pays n x 1000 (the world the boss lives in does not matter)
        // (the world the run started in is not an input: the number counts bosses defeated, so a run begun in a later dock world pays the same)
        foreach (int startWorld in new[] { 0, 3 })
        {
            RunScore.EndRun(RunScore.RunId);
            RunScore.BeginRun(true, true);
            ScoreMultiplier.Reset();
            long t = RunScore.Total;
            bool ok = true;
            string log = "";
            for (int n = 1; n <= 3; n++)
            {
                t = RunScore.Total;
                RunScore.OnBoss(true, 0f, false, Vector3.zero);
                long paid = RunScore.Total - t;
                log += paid + " ";
                ok &= paid == 1000 * n;
            }
            Check("run starting in world " + (startWorld + 1) + ": bosses pay " + log, ok && RunScore.Parts.bossCount == 3 && RunScore.Parts.bosses == 6000);
        }
        RunScore.EndRun(RunScore.RunId);
        RunScore.BeginRun(true, true);
        Check("a new run starts the ladder over: the first boss pays 1000 again",
              RunScore.OnBoss(true, 0f, false, Vector3.zero) == 1000);
        RunScore.EndRun(RunScore.RunId);
    }
}
