using UnityEngine;

// FRIENDLY FIRE DUST: a hazard / enemy a hostile weapon, crash or blast destroys drops HALF the star dust the same kill drops
// when the pilot makes it (ScoreRules.FriendlyFireDustShare), and nothing else changes for it (no score, no atlas credit).
//   1  the pilot's kill (AwardDestroyedTarget) and a drone's kill (DroneScoring.InProgress) both drop the full cluster
//   2  a friendly-fire kill (EliteShip.FriendlyKill, FriendlyFire.Hit) drops half of it, in quarters rounded UP, for an
//      ordinary enemy, a rock and a mine, over many seeded rolls
//   3  the pilot's score is untouched by a friendly-fire kill; an elite's own friendly-fire reward is covered in EliteTest
//   3b an elite lured into a crash / rail pays the full dust; hostile fire (FriendlyFire) pays half
//   4  an elite scuttling its own props (FriendlyKill(go, false)) pays no dust at all
public static class FriendlyFireDustTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[FFDUST] PASS  " : "[FFDUST] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static System.Func<float> Seeded(int seed)
    {
        var rng = new System.Random(seed);
        return () => (float)rng.NextDouble();
    }

    static GameObject Thing(string name, string tag)
    {
        var go = new GameObject(name);
        go.tag = tag;
        return go;
    }

    // the half the game pays: quarters rounded up (DustDrops.Scale on a cluster of that worth)
    static int HalfOf(int quarters) { return DustDrops.Scale(new DustDrops.Cluster { q1 = quarters }, ScoreRules.FriendlyFireDustShare).Quarters; }

    enum How { Pilot, Drone, FriendlyKill, FriendlyHit, Scuttle }

    // One kill of `go` with the roll seeded the same way each time; returns the quarters of dust it dropped.
    static int Kill(GameObject go, How how, int seed)
    {
        DustDrops.Roll = Seeded(seed);
        DustDrops.BeginRun();
        switch (how)
        {
            case How.Pilot: collisionDetection.AwardDestroyedTarget(go); break;
            case How.Drone:
                DroneScoring.InProgress = true;
                try { collisionDetection.AwardDestroyedTarget(go); } finally { DroneScoring.InProgress = false; }
                break;
            case How.FriendlyKill: EliteShip.FriendlyKill(go); break;
            case How.FriendlyHit: FriendlyFire.Hit(go, go.transform.position); break;
            default: EliteShip.FriendlyKill(go, false); break;
        }
        return DustDrops.Clusters == 0 ? 0 : DustDrops.Last.Quarters;
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            ShotFeelTest.FreshScene();
            RunLevel.ForceForTests = true;
            startMenu.youAreInTutorial = false;
            buttonClicks.playerDied = false;
            PlayerPrefs.SetString("HasDoneTut", "true");
            ShotAtoms.BeginRun(3);
            DustDrops.SpawnOverride = (s, p) => { };

            Check("the share is one half", Mathf.Approximately(ScoreRules.FriendlyFireDustShare, .5f));
            var c = new DustDrops.Cluster { ones = 1, q1 = 1 };   // 5 quarters
            var half = DustDrops.Scale(c, .5f);
            Check("a 5-quarter cluster halves to 3 quarters (rounded up to the next quarter), a lone quarter stays a quarter, 1 dust halves to 2 quarters, share 1 is unchanged",
                  half.Quarters == 3 && DustDrops.Scale(new DustDrops.Cluster { q1 = 1 }, .5f).Quarters == 1 &&
                  DustDrops.Scale(new DustDrops.Cluster { ones = 1 }, .5f).Quarters == 2 && DustDrops.Scale(c, 1f).Quarters == 5);

            var fr = DustDrops.Scale(new DustDrops.Cluster { q1 = 6, q2 = 6 }, .5f);   // 18 quarters of fractions -> 9, still only fractions
            Check("a cluster of fractions halves into fractions, never whole stars (" + fr.q1 + "/" + fr.q2 + "/" + fr.q3 + ")", fr.Quarters == 9 && fr.ones + fr.twos + fr.threes + fr.fours + fr.fives == 0);

            // an ELITE: baited into a crash or a rail (its own body met the hazard) pays the full dust cluster; hostile fire pays half
            int eliteFull = -1, eliteFf = -1, eliteRail = -1;
            foreach (var cause in new[] { EliteDamage.Crash, EliteDamage.Rail, EliteDamage.FriendlyFire })
            {
                EliteSystem.Clear();
                DustDrops.Roll = Seeded(7); DustDrops.BeginRun();
                var el = EliteShip.CreateInPlay(BaseEliteDefs.For("gunship"), new Vector2(0f, 1f));
                el.ForceDie(cause);
                int got = DustDrops.Clusters == 0 ? 0 : DustDrops.Last.Quarters;
                if (cause == EliteDamage.Crash) eliteFull = got; else if (cause == EliteDamage.Rail) eliteRail = got; else eliteFf = got;
            }
            Check("an elite lured into a crash or a rail pays the full dust (" + eliteFull + " / " + eliteRail + " quarters); hostile fire pays half of it (" + eliteFf + ")",
                  eliteFull > 0 && eliteRail == eliteFull && eliteFf == HalfOf(eliteFull));
            EliteSystem.Clear();

            foreach (var kind in new[] { ("enemyShip", "Enimey"), ("rock", "Astr"), ("mine", "Enimey") })
            {
                long fullSum = 0, halfSum = 0, droneSum = 0; int exact = 0, seeds = 0, hitSame = 0, scuttle = 0;
                long scoreMoved = 0;
                for (int seed = 1; seed <= 80; seed++)
                {
                    var a = Thing(kind.Item1, kind.Item2); int full = Kill(a, How.Pilot, seed); Object.DestroyImmediate(a);
                    var b = Thing(kind.Item1, kind.Item2); int drone = Kill(b, How.Drone, seed); Object.DestroyImmediate(b);
                    long before = RunScore.Total;
                    var d = Thing(kind.Item1, kind.Item2); int ff = Kill(d, How.FriendlyKill, seed); Object.DestroyImmediate(d);
                    var e = Thing(kind.Item1, kind.Item2); int ff2 = Kill(e, How.FriendlyHit, seed); Object.DestroyImmediate(e);
                    scoreMoved += RunScore.Total - before;
                    var f = Thing(kind.Item1, kind.Item2); scuttle += Kill(f, How.Scuttle, seed); Object.DestroyImmediate(f);
                    fullSum += full; droneSum += drone; halfSum += ff;
                    seeds++;
                    if (ff == (full + 1) / 2 && (full == 0) == (ff == 0)) exact++;
                    if (ff2 == ff) hitSame++;
                }
                Check(kind.Item1 + ": the pilot's kill drops the full cluster (" + fullSum + " quarters over " + seeds + " rolls) and a drone's kill the same (" + droneSum + ")",
                      fullSum > 0 && droneSum == fullSum);
                Check(kind.Item1 + ": a friendly-fire kill drops half of the same roll, every roll (" + exact + "/" + seeds + "; " + halfSum + " vs " + fullSum + " quarters), through FriendlyKill and FriendlyFire.Hit alike (" + hitSame + ")",
                      exact == seeds && hitSame == seeds && halfSum * 2 >= fullSum && halfSum * 2 <= fullSum + seeds);
                Check(kind.Item1 + ": a friendly-fire kill pays no score (" + scoreMoved + ") and a scuttled prop pays no dust (" + scuttle + ")", scoreMoved == 0 && scuttle == 0);
            }
        }
        finally
        {
            DustDrops.SpawnOverride = null; DustDrops.Roll = null; DroneScoring.InProgress = false; RunLevel.ForceForTests = false;
        }
        if (fails > 0) Debug.Log("[FFDUST] " + fails + " FAILED");
        return fails;
    }
}
