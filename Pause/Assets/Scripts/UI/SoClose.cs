using UnityEngine;

// SO CLOSE: one TRUE line on the death panel, the nearest miss of the run that just ended, so a death ends on a reason
// to fly again. It is read off the run's own state at the moment of death; nothing is invented, rounded in the pilot's
// favour or shown when nothing was close. The most painful true one wins:
//
//   1  BOSS HAD 12% LEFT        died in a boss fight with BossShare (25 %) of its health or less to go (rounded UP: never "0%")
//   2  1 CARD FROM ??? FUSION   a fusion was ready to be made (two E3 evolutions of a kept pair): its NAME only once it has
//                               been found (the Atlas Log), else "??? FUSION" exactly as the cards say
//   3  1 CARD FROM RAILGUN      an evolution was ready (a drone at L7 with its module flying)
//   4  340 FROM YOUR BEST       a ranked run that ended within ScoreShare (10 %) under the best it started with
//   5  410 DUST FROM NEXT UPGRADE   the wallet after this run is within DustShare (10 %) short of the flown ship's next upgrade
//
// Short enough for the BREAKDOWN card's title row (its right half is free): MaxChars. A practice run shows nothing.
public static class SoClose
{
    public const float BossShare = .25f, ScoreShare = .10f, DustShare = .10f;
    public const int MaxChars = 28;

    public struct Facts
    {
        public bool practice, ranked, newBest;
        public long score, bestAtStart;
        public bool bossFight;         // the run ended inside a boss fight
        public float bossLeft01;       // the share of the boss's health still there
        public bool fusionReady, fusionFound;
        public string fusionName;
        public bool evolutionReady;
        public string evolutionName;
        public int unopenedChests;     // boxes still shut in the upgrade queue
        public bool hasNextPrice;
        public float wallet, nextPrice;
    }

    // The boss's health left as the percent the line names: rounded UP, 1..100 (a boss with anything left never reads 0 %).
    public static int BossPercent(float left01) { return Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp01(left01) * 100f - 1e-4f), 1, 100); }

    // The line, or null when nothing was close (pure).
    public static string Pick(Facts f)
    {
        if (f.practice) return null;
        if (f.bossFight && f.bossLeft01 > 0f && f.bossLeft01 <= BossShare) return Fit("BOSS HAD " + BossPercent(f.bossLeft01) + "% LEFT");
        if (f.fusionReady)
        {
            string line = f.fusionFound && !string.IsNullOrEmpty(f.fusionName) ? Fit("1 CARD FROM " + f.fusionName.ToUpperInvariant()) : null;
            return line ?? "1 CARD FROM " + RosterHints.FusionUnknown;
        }
        if (f.evolutionReady && !string.IsNullOrEmpty(f.evolutionName))
        {
            string line = Fit("1 CARD FROM " + f.evolutionName.ToUpperInvariant());
            if (line != null) return line;
        }
        if (f.unopenedChests > 0) return f.unopenedChests == 1 ? "1 CHEST UNOPENED" : f.unopenedChests + " CHESTS UNOPENED";
        if (f.ranked && !f.newBest && f.bestAtStart > 0 && f.score < f.bestAtStart)
        {
            long gap = f.bestAtStart - f.score;
            if (gap <= (long)(f.bestAtStart * ScoreShare)) return Fit(RunScore.Format(gap) + " FROM YOUR BEST");
        }
        if (f.hasNextPrice && f.nextPrice > 0f && f.wallet < f.nextPrice)
        {
            float gap = f.nextPrice - f.wallet;
            if (gap <= f.nextPrice * DustShare) return Fit(Mathf.CeilToInt(gap) + " DUST FROM NEXT UPGRADE");
        }
        return null;
    }

    // A line that would not fit its row is not shown cut off (the next true one is tried instead).
    static string Fit(string line) { return line != null && line.Length <= MaxChars ? line : null; }

    // The live run's facts, read at the death panel (the boss encounter is still there, aborted; the build is untouched).
    public static Facts Read(bool practice, bool ranked, bool newBest, long runScore, long bestAtStart, float walletNow)
    {
        var f = new Facts { practice = practice, ranked = ranked, newBest = newBest, score = runScore, bestAtStart = bestAtStart, wallet = walletNow };
        var boss = BossEncounter.Instance;
        if (boss != null && boss.State == BossEncounter.Phase.Aborted && boss.MaxHp > 0f)
        {
            f.bossFight = true;
            f.bossLeft01 = boss.HpLeft / boss.MaxHp;
        }
        if (UpgradeQueue.Banking) f.unopenedChests = UpgradeQueue.Boxes;
        if (RunLevel.Active)
        {
            PickCard card;
            if (DronePickDeck.ReadyFusion(out card))
            {
                f.fusionReady = true;
                f.fusionFound = DroneDiscoveryStore.Level(card.type) > 0;
                f.fusionName = DroneTypes.Name(card.type);
            }
            ulong ready = DronePickDeck.ReadyEvolutions();
            if (ready != 0UL)
            {
                int bit = 0;
                while ((ready & (1UL << bit)) == 0UL) bit++;
                f.evolutionReady = true;
                f.evolutionName = DroneTypes.Name(DronePickDeck.EvolutionCard(bit).type);
            }
        }
        int price;
        if (ShipLimitBreak.TryNextUpgradePrice(ShipId.Equipped(), out price)) { f.hasNextPrice = true; f.nextPrice = price; }
        return f;
    }

    public static string ForThisRun(bool practice, bool ranked, bool newBest, long runScore, long bestAtStart, float walletNow)
    {
        try { return Pick(Read(practice, ranked, newBest, runScore, bestAtStart, walletNow)); }
        catch (System.Exception) { return null; }   // a line is never worth a broken death panel
    }
}
