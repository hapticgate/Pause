using System.Text;
using UnityEngine;

// The survivability audit (ShipBalance): every ship's protective windows, simulated from its data in a typical mid-run and a
// high-power run. No ship may reach the uptime cap, chain its protection back to back, out-heal a realistic damage intake, or lose
// its ultimate and secret power. Pure data: no scene.
public static class ShipBalanceTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SB] PASS  " : "[SB] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    // mid-run: 2 drones, moderate kills (0.5 own kills/s x 5 + 0.8 dust/s x ~3.6) and ~5 threats a minute;
    // high power: run power 1, later loop, faster income (1 kill/s, 1.5 dust/s) and ~10 threats a minute.
    const float MidMeter = 5.4f, HighMeter = 10.4f, MidThreats = 5f, HighThreats = 10f;
    const float HighPower = 1f, HighRecover = .5f;   // loop index ~2 (D = 2)

    public static int Execute()
    {
        fails = 0;
        var table = new StringBuilder("\n[SB] ship | hearts | power | uptime mid/high % | absorbs/min mid/high | heals/min mid/high | flagged\n");
        for (int id = 1; id <= 16; id++)
        {
            int tiers = PremiumShips.IsPremium(id) ? PremiumShips.TierCount(id) : 1;
            for (int tier = 0; tier < tiers; tier++)
            {
                var mid = ShipBalance.Model(id, tier, MidMeter, MidThreats, .4f, 1f);
                var high = ShipBalance.Model(id, tier, HighMeter, HighThreats, HighPower, HighRecover);
                // the worst case for the caps: the fastest the game can ever refill (power 0, first loop, huge income, lots of threats)
                var fast = ShipBalance.Model(id, tier, 60f, 60f, 0f, 1f);
                string n = id + (tiers > 1 ? "/t" + tier : "") + " " + ShipId.NameOf(id);
                table.AppendLine("[SB] " + n + " | " + mid.hearts + " | " + mid.power + " | " + (mid.protectedUptime * 100f).ToString("0") + "/" +
                                 (high.protectedUptime * 100f).ToString("0") + " | " + mid.absorbsPerMinute.ToString("0.0") + "/" + high.absorbsPerMinute.ToString("0.0") +
                                 " | " + mid.healsPerMinute.ToString("0.0") + "/" + high.healsPerMinute.ToString("0.0") + " | " + (fast.flagged ? "Y" : "n"));
                Check(n + ": protected uptime under the cap even at the fastest refill (" + (fast.protectedUptime * 100f).ToString("0.0") + "%)",
                      fast.protectedUptime <= ShipBalance.MaxProtectedUptime + .0001f);
                Check(n + ": cannot chain protection back to back (period " + fast.period.ToString("0.0") + " s vs window " + fast.window.ToString("0.0") + " s)",
                      !fast.chains && (fast.window <= 0f || fast.period >= fast.window * ShipBalance.MinPeriodFactor - .001f));
                Check(n + ": heals per minute under the cap (" + fast.healsPerMinute.ToString("0.0") + ")", fast.healsPerMinute <= ShipBalance.MaxHealsPerMinute + .001f);
            }
        }
        Debug.Log(table.ToString());

        for (int id = 1; id <= 16; id++)
        {
            var l = ShipLoadoutTable.For(id);
            Check(id + " keeps its ultimate and its secret power (" + l.attack + " + " + l.power + ")",
                  l.shipId == id && l.attackName != null && l.attackName.Length > 0 && l.powerName != null && l.powerName.Length > 0 &&
                  System.Enum.IsDefined(typeof(ShipAttack), l.attack) && System.Enum.IsDefined(typeof(SecretPower), l.power));
        }

        // the scale only ever slows things down
        Check("Scale is 1 at no power, first loop", Mathf.Approximately(ShipBalance.Scale(0f, 1f), 1f));
        Check("Scale grows with power and with the loop, capped", ShipBalance.Scale(1f, 1f) > 1f && ShipBalance.Scale(0f, .5f) > 1f &&
              ShipBalance.Scale(1f, .01f) <= (1f + ShipBalance.PowerSlowMax) * ShipBalance.LoopSlowCap + .001f);

        // Paragon's tiers: the shield table obeys the same rule
        for (int t = 0; t < PremiumShips.TierCount(PremiumShips.Paragon); t++)
        {
            var tr = PremiumShips.Tier(PremiumShips.Paragon, t);
            Check("Paragon tier " + t + " shield " + tr.shieldSeconds + " s every " + tr.shieldEvery + " s stays under the cap",
                  tr.shieldSeconds / tr.shieldEvery <= ShipBalance.MaxProtectedUptime && tr.shieldEvery >= tr.shieldSeconds * ShipBalance.MinPeriodFactor);
        }
        UltimateRanking();
        return fails;
    }

    // The ultimate audit (UltimateAudit): the Gold Warden is the best ship overall -- #1 on the combined boss + clear score of every
    // ship but Ligher, by at least WardenLeadMin -- without becoming a boss-melter (a top-level deployment takes at most
    // WardenBossHeartsMax, about 2 hearts: user, 2026-11-30). Ligher is left out of the ranking: its Blowtorch's uncapped boss damage
    // is intentional (user, 2026-11-30: "leave Ligher's alone that can be secretly op on bosses i like that"), so do not cap it to
    // make room here. A retune of any other ship that drops the Warden from the top, or pushes it over the line, fails here.
    static void UltimateRanking()
    {
        var table = new StringBuilder("\n[SB] ultimate audit (top level, mid cooldown) | boss hearts/firing | cooldown s | boss hearts/min | clear/firing | clear/min | score | rank\n");
        foreach (int id in ShipId.All)
            table.AppendLine("[SB] " + id + " " + ShipId.NameOf(id) + " | " + UltimateAudit.BossHeartsPerFiring(id).ToString("0.00") + " | " +
                             UltimateAudit.CooldownSeconds(id).ToString("0.0") + " | " + UltimateAudit.BossHeartsPerMinute(id).ToString("0.00") + " | " +
                             UltimateAudit.ClearPerFiring(id).ToString("0.0") + " | " + UltimateAudit.ClearPerMinute(id).ToString("0.0") + " | " +
                             UltimateAudit.Score(id).ToString("0.000") + " | " + UltimateAudit.Rank(id));
        Debug.Log(table.ToString());
        const int warden = 7;
        int next;
        float other = UltimateAudit.BestOther(warden, out next, UltimateAudit.Excluded);
        float lead = UltimateAudit.Score(warden) / Mathf.Max(1e-4f, other);
        Debug.Log("[SB] Gold Warden: rank " + UltimateAudit.Rank(warden) + " of all ships, " + UltimateAudit.RankWithout(warden, UltimateAudit.Excluded) +
                  " without " + ShipId.NameOf(UltimateAudit.Excluded) + " (score " + UltimateAudit.Score(warden).ToString("0.000") + " vs " +
                  UltimateAudit.Score(UltimateAudit.Excluded).ToString("0.000") + ")");
        Check("the Gold Warden is #1 on the ultimate audit, Ligher aside (score " + UltimateAudit.Score(warden).ToString("0.000") + ", next " +
              ShipId.NameOf(next) + " " + other.ToString("0.000") + ")", UltimateAudit.RankWithout(warden, UltimateAudit.Excluded) == 1);
        Check("...by a clear margin (" + ((lead - 1f) * 100f).ToString("0") + "%, at least " + ((UltimateAudit.WardenLeadMin - 1f) * 100f).ToString("0") + "%)",
              lead >= UltimateAudit.WardenLeadMin);
        Check("...but a top-level Crown firing takes at most " + UltimateAudit.WardenBossHeartsMax + " boss hearts (" +
              UltimateAudit.BossHeartsPerFiring(warden).ToString("0.00") + ")",
              UltimateAudit.BossHeartsPerFiring(warden) <= UltimateAudit.WardenBossHeartsMax + 1e-4f);

        // CROWN OF WARDENS (user, 2026-12-20): a chain of n takes CrownLead(n) x the best single ultimate off a boss and clears the same
        // lead: 1.15x with 2 ultimates, 1.6x with the full 5; every lender's guest scale is inside its clamp and puts ANY set of n on the
        // same total.
        Check("the crown's lead is 1.15x with 2 ultimates and 1.6x with 5 (1.1 - 1.3x at the base, a big payoff at full)",
              Mathf.Abs(UltimateAudit.CrownLead(2) - 1.15f) < 1e-3f && Mathf.Abs(UltimateAudit.CrownLead(5) - 1.6f) < 1e-3f &&
              UltimateAudit.CrownLead(3) > UltimateAudit.CrownLead(2) && UltimateAudit.CrownLead(4) > UltimateAudit.CrownLead(3));
        float bestBoss = UltimateAudit.BestSingleBossPerMinute, crownBoss = UltimateAudit.BossHeartsPerMinute(warden);
        float bestClear = UltimateAudit.BestSingleClearPerMinute, crownClear = UltimateAudit.ClearPerMinute(warden);
        Debug.Log("[SB] Crown (5 ultimates): " + crownBoss.ToString("0.00") + " boss hearts/min vs best single " + bestBoss.ToString("0.00") + " (" + (crownBoss / bestBoss).ToString("0.00") +
                  "x), clear " + crownClear.ToString("0.0") + " vs " + bestClear.ToString("0.0") + ", chain " + UltimateAudit.CrownBossHearts(5).ToString("0.00") + " hearts a firing");
        Check("at full upgrade the chain takes ~1.6x the best single ultimate off a boss (" + (crownBoss / bestBoss).ToString("0.00") + "x)",
              Mathf.Abs(crownBoss / bestBoss - 1.6f) < .05f);
        Check("...and clears ~1.6x the best single (" + (crownClear / bestClear).ToString("0.00") + "x)", Mathf.Abs(crownClear / bestClear - 1.6f) < .05f);
        bool scales = true, sums = true;
        foreach (int count in new[] { 2, 3, 4, 5 })
            foreach (int id in ShipId.All)
            {
                if (id == warden) continue;
                float s = UltimateAudit.CrownGuestScale(id, count);
                scales &= s >= UltimateAudit.CrownScaleMin - 1e-4f && s <= UltimateAudit.CrownScaleMax + 1e-4f;
                bool clamped = s <= UltimateAudit.CrownScaleMin + 1e-4f || s >= UltimateAudit.CrownScaleMax - 1e-4f;
                if (!clamped) sums &= Mathf.Abs(s * UltimateAudit.BossHeartsPerFiring(id) * count - UltimateAudit.CrownBossHearts(count)) < 1e-3f;
            }
        Check("every guest's boss scale sits inside its clamp, at every chain length", scales);
        Check("every unclamped guest lands 1/n of the chain's boss hearts, so any set of n totals the same", sums);
        Check("the Dove's gust is held to its cap (" + UltimateAudit.BossHeartsPerFiring(14).ToString("0.00") + " hearts)",
              UltimateAudit.BossHeartsPerFiring(14) <= ShipAttackRunner.ReturnBossHeartsPerGust + 1e-4f);

        // THE BOSS FLOOR (user, 2026-12-02: "fix it for all the ships that are lacking like that"): every ultimate wears a boss down
        // at least BossFloorPerMinute (~4 hearts a minute, Halo / Warden level), and none but Ligher's goes past BossMelterPerMinute.
        foreach (int id in ShipId.All)
        {
            float perMinute = UltimateAudit.BossHeartsPerMinute(id);
            Check(id + " " + ShipId.NameOf(id) + ": its ultimate takes at least " + UltimateAudit.BossFloorPerMinute + " boss hearts a minute (" +
                  perMinute.ToString("0.00") + ")", perMinute >= UltimateAudit.BossFloorPerMinute - 1e-3f);
            if (id != UltimateAudit.Excluded && id != warden)   // (the Gold Warden's chain is held to its own 1.15x - 1.6x lead instead)
                Check(id + " " + ShipId.NameOf(id) + ": ...and is no boss-melter (at most " + UltimateAudit.BossMelterPerMinute + " a minute)",
                      perMinute <= UltimateAudit.BossMelterPerMinute + 1e-3f);
        }
        Check("the UFO's cast takes about 2.25 boss hearts, its volley of grabbed shots (or beam hit plus hurl) (" + UltimateAudit.BossHeartsPerFiring(13).ToString("0.00") + ")",
              Mathf.Abs(UltimateAudit.BossHeartsPerFiring(13) - 2.25f) < .01f);
        Check("the UFO's volley is held to its per-firing cap (" + ShipAttackRunner.UfoBossHeartsPerFiring.ToString("0.00") + " hearts)",
              UltimateAudit.BossHeartsPerFiring(13) <= ShipAttackRunner.UfoBossHeartsPerFiring + 1e-4f &&
              Mathf.Abs(ShipAttackRunner.UfoBossHeartsPerFiring - 2.25f) < .01f);
    }
}
