using UnityEngine;

// A WORLD STARTS AT THE SPEED THE LAST ONE ENDED AT (unless the ship's start speed, with AFTERBURNER, is higher), never past the cap; the
// boss's forced 20 is not the speed that carries over. A new run starts at the ship's start speed. Also measures how long each world's
// distance takes at a 35 start (the log lines [SPEEDCARRY] SECONDS).
//   Unity -batchmode -quit -projectPath Pause -executeMethod SpeedCarryTest.Run
public static class SpeedCarryTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SPEEDCARRY] PASS  " : "[SPEEDCARRY] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        SpeedRamp.ClearCarried();
        Check("nothing carried: the old rule (the ship's start speed)", Mathf.Approximately(SpeedRamp.StartWithCarry(.15f), .15f));
        SpeedRamp.Carry(.35f);
        Check("a world that ended at 35 starts at 35 (start speed 15)", SpeedRamp.CarryPending && Mathf.Approximately(SpeedRamp.StartWithCarry(.15f), .35f) && !SpeedRamp.CarryPending);
        SpeedRamp.Carry(.28f);
        Check("ended at 28, ship start 30: the higher one, the ship's start", Mathf.Approximately(SpeedRamp.StartWithCarry(.30f), .30f));
        SpeedRamp.Carry(.28f);
        SpeedRamp.Carry(.20f);   // (a second boss intro, the twin: the first reading stays)
        Check("a second boss intro does not overwrite the carried speed with 20", Mathf.Approximately(SpeedRamp.Carried, .28f));
        SpeedRamp.ClearCarried();
        SpeedRamp.Carry(.50f);
        Check("a limit-break speed carries only up to the cap", Mathf.Approximately(SpeedRamp.StartWithCarry(0f), SpeedRamp.Cap));
        SpeedRamp.Carry(.35f);
        RunScore.BeginRun(true, true);
        Check("a new run clears it: it starts at the ship's normal start speed", !SpeedRamp.CarryPending);

        // an Afterburner step picked while the boss held the speed still lands on top of the carried speed
        SpeedRamp.AfterburnerReset();
        SpeedRamp.AfterburnerStep(.2f, 1f / 60f, 0f, 35f, true, SpeedRamp.Cap);
        SpeedRamp.AfterburnerStep(.2f, 1f / 60f, RosterTexts.Afterburner(2), 35f, true, SpeedRamp.Cap);
        SpeedRamp.Carry(.25f);
        float landed = SpeedRamp.StartWithCarry(.10f);
        Check("a step picked during the boss is added to the carried speed (" + landed.ToString("F3") + ")", Mathf.Abs(landed - (.25f + .35f * RosterTexts.Afterburner(2))) < 1e-4f);
        SpeedRamp.AfterburnerReset();

        // the boss records the speed the pilot had BEFORE it forces 20 (source order), and the arrival uses it
        string boss = System.IO.File.ReadAllText("Assets/Scripts/Bosses/BossEncounter.cs");
        Check("the boss intro remembers the speed before it cancels the boost and forces 20",
              boss.IndexOf("SpeedRamp.Carry(") > 0 && boss.IndexOf("SpeedRamp.Carry(") < boss.IndexOf("SpeedRamp.CancelBoost();   // the boss holds"));
        string world = System.IO.File.ReadAllText("Assets/Scripts/Worlds/WorldManager.cs");
        Check("every world arrival (loop wrap included) goes through StartWithCarry", world.Contains("SpeedRamp.SetNatural(SpeedRamp.StartWithCarry(ArrivalSpeed(RunLoop.Index)))"));

        // the x2 streak freezes from the boss until the next world
        ScoreMultiplier.Reset();
        SpeedRamp.Carry(.35f);
        for (int i = 0; i < 20 * 60; i++) { ScoreMultiplier.Hold(1f / 60f); }
        Check("a pending carry freezes the streak (Hold neither builds nor breaks)", !ScoreMultiplier.Active && ScoreMultiplier.Streak == 0f);
        SpeedRamp.ClearCarried();

        // how long a world's distance takes at a start of 35 vs the stock start (log only: worlds are distance-based)
        for (int w = 0; w < WorldManager.Worlds.Length; w++)
        {
            var theme = WorldManager.Worlds[w];
            float stock = SpeedRamp.SecondsToCover(ShipStartSpeed.StockHud / 100f, theme.speedRampPerSecond, SpeedRamp.Cap, WorldManager.WorldDistanceFor(w));
            float s20 = SpeedRamp.SecondsToCover(.20f, theme.speedRampPerSecond, SpeedRamp.Cap, WorldManager.WorldDistanceFor(w));
            float s35 = SpeedRamp.SecondsToCover(.35f, theme.speedRampPerSecond, SpeedRamp.Cap, WorldManager.WorldDistanceFor(w));
            Debug.Log("[SPEEDCARRY] SECONDS " + theme.displayName + ": stock start " + stock.ToString("F0") + " s, start 20 " + s20.ToString("F0") + " s, start 35 " + s35.ToString("F0") + " s (distance " + WorldManager.WorldDistanceFor(w).ToString("F0") + ")");
        }
        Debug.Log("[SPEEDCARRY] failures: " + fails);
        return fails;
    }
}
