using UnityEngine;

// The boss fight's free-shot atoms: during every boss fight exactly Count (2) red (pause) atoms arrive, at about 30% and
// 65% of the fight (jittered), both before the boss escapes (BossConfig.FightSeconds). Each hands the player a CHARGED
// free main-weapon shot (ShipPowerController.FreeShot; hit budget ChargedBudget, see ShipAttackRunner.FireFree). The boss
// has no per-firing cap (BossTarget is uncapped), so the budget only matters to capped targets.
//
// Count is also the hard cap on red atoms per encounter (BossEncounter.TryReserveRedAtom, MaxRedAtomsPerFight): the plan
// and every other red-atom source go through that one reservation.
//
// BossEncounter rolls the plan when the fight begins (Roll) and spawnGoodStuff asks each running frame whether one is due
// (BossEncounter.TakeDueFreeAtom). Times are on the fight clock (a pause or frozen world holds them), drawn from
// UnityEngine.Random inside [StartMargin, FightSeconds - EndMargin] and at least MinSpacing apart; an atom due while
// another's AtomSpacing gap is running waits, so EndMargin must stay >= AtomSpacing.Gap. Nothing is released once the boss
// is destroyed or out of clock. The normal red atoms are held back for the fight so the count stays exactly Count.
public static class BossFreeShotAtoms
{
    // ---- tuning ----
    public const int Count = 2;              // at most BossEncounter.MaxRedAtomsPerFight
    public static readonly float[] Shares = { .30f, .65f };   // of the fight, where each lands
    public const float ShareJitter = .04f;   // +-, of the fight
    // Hit budget of one of these shots against capped targets (a normal firing: 1). With only 2 atoms per fight, each
    // carries 1.5, so the pair is worth 3 full hits.
    public const float ChargedBudget = 1.5f;
    public const float StartMargin = 3f;     // none in the fight's first seconds
    public const float EndMargin = 5f;       // ... nor in the last (>= AtomSpacing.Gap; time to catch it too)
    public const float MinSpacing = 6f;      // between two of these (>= AtomSpacing.Gap)

    // Fills `times` (ascending, fight-clock seconds) and returns how many fit.
    public static int Roll(float fightSeconds, float[] times)
    {
        float lo = StartMargin, hi = fightSeconds - EndMargin;
        if (hi < lo) return 0;
        int n = 0;
        for (int i = 0; i < Count && i < times.Length; i++)
        {
            float t = fightSeconds * (Shares[i] + (Random.value - .5f) * 2f * ShareJitter);
            t = Mathf.Clamp(t, lo, hi);
            if (n > 0 && t < times[n - 1] + MinSpacing) t = times[n - 1] + MinSpacing;
            if (t > hi) break;
            times[n++] = t;
        }
        return n;
    }

    // ---- the rest of the fight's help: a mix of the other atoms ----
    // Besides the free shots, the fight guarantees one of each of these, at
    // fixed shares of its length (jittered a little): capacitors (shave the
    // ultimate's charge) early and late, a shield mid-fight, a heal in the
    // second half. They come on top of the level's own blue / violet / green
    // budgets (which keep running), like the free shots do. Only for a fight
    // long enough to carry them.
    public enum Kind { Free, Shield, Capacitor, Heal }
    public static readonly Kind[] OtherKinds = { Kind.Capacitor, Kind.Shield, Kind.Heal, Kind.Capacitor };
    public static readonly float[] OtherShares = { .22f, .42f, .62f, .80f };
    public const float OthersNeedSeconds = 60f;
    public const float OtherJitterShare = .04f;
    public const int PlanMax = Count + 4;

    // The whole plan, ascending: `times` and `kinds` need PlanMax entries.
    // Returns how many.
    public static int RollPlan(float fightSeconds, float[] times, Kind[] kinds)
    {
        float[] free = new float[Count];
        int n = Roll(fightSeconds, free);
        int total = 0;
        for (int i = 0; i < n; i++) { times[total] = free[i]; kinds[total++] = Kind.Free; }
        if (fightSeconds >= OthersNeedSeconds)
            for (int i = 0; i < OtherKinds.Length; i++)
            {
                float t = fightSeconds * (OtherShares[i] + (Random.value - .5f) * 2f * OtherJitterShare);
                times[total] = t; kinds[total++] = OtherKinds[i];
            }
        // insertion sort by time
        for (int i = 1; i < total; i++)
        {
            float t = times[i]; var k = kinds[i]; int j = i - 1;
            while (j >= 0 && times[j] > t) { times[j + 1] = times[j]; kinds[j + 1] = kinds[j]; j--; }
            times[j + 1] = t; kinds[j + 1] = k;
        }
        return total;
    }
}
