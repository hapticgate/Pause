using UnityEngine;

// SHIP SURVIVABILITY BALANCE: the one place the "how invincible can a ship get" numbers live (user, 2026-11-27: "some ships are
// practically invincible now"). Every protective secret power has a WINDOW (seconds it protects the hull per activation); after it
// fires the power is locked for a PERIOD (fire to ready again) of at least window x MinPeriodFactor, and no dust or kill refills the
// meter while the window runs. So no ship can chain its protection back to back, a kill -> charge -> invulnerable -> kill loop cannot
// close, and the protected share of the time stays under MaxProtectedUptime however fast the meter fills.
//
// The period grows with the run (Scale: RunPower and the loop count), the same way heals and shield atoms thin out (HeartTiers).
// The player's own kills and dust still fill the meter as before, outside the window.
//
// The pure functions take every input as a parameter so ShipBalanceTest can simulate a ship from its data.
public static class ShipBalance
{
    // ---- caps ----
    public const float MaxProtectedUptime = .35f;   // invulnerable / shielded share of the time a ship may ever reach
    public const float MinPeriodFactor = 3f;        // fire -> ready again is at least this x the window (uptime <= 1/3, i.e. a 2x window gap after it ends)
    public const float PowerSlowMax = .5f;          // at full RunPower every period is 1.5x longer
    public const float LoopSlowCap = 2f;            // ...and a later loop stretches it up to 2x (1 / LoopDifficulty.RecoverScale)

    // ---- the windows (what each power protects the hull for, per activation) ----
    public const float PulseSeconds = 1.2f;         // Shield Pulse
    public const float CloakSeconds = 4f;           // Phase Cloak
    public const float DashSeconds = .6f;           // Blink Dash
    public const float BubbleSeconds = 2.5f;        // Time Bubble (dome blocks shots, shoves hazards)
    public const float ShellWindowSeconds = PlayerInvuln.PostHitInvulnSeconds;   // Hard Shell eats one hit and the post-hit blink follows
    // Aegis Shield (Paragon): window and period come from PremiumShips tiers.

    // ---- heals ----
    public const float MendGapSeconds = 30f;        // Mending: at most one heart per this long (before Scale): 2 a minute
    public const float MaxHealsPerMinute = 2f;      // the cap the test holds every ship to (ship powers only; green atoms have their own spawn clocks)

    // How much longer every lockout is at this run power and loop (>= 1). `recoverScale` = LoopDifficulty.RecoverScale.
    public static float Scale(float power01, float recoverScale)
    {
        float loop = Mathf.Min(LoopSlowCap, 1f / Mathf.Max(.05f, recoverScale));
        return (1f + PowerSlowMax * Mathf.Clamp01(power01)) * Mathf.Max(1f, loop);
    }

    public static float ScaleNow { get { return Scale(RunPower.Score01, LoopDifficulty.RecoverScale); } }

    // Seconds one activation protects the hull (0: the power does not protect it).
    public static float Window(SecretPower power, int ship, int tier)
    {
        switch (power)
        {
            case SecretPower.ShieldPulse: return PulseSeconds;
            case SecretPower.PhaseCloak: return CloakSeconds;
            case SecretPower.BlinkDash: return DashSeconds;
            case SecretPower.TimeBubble: return BubbleSeconds;
            case SecretPower.HardShell: return ShellWindowSeconds;
            case SecretPower.AegisShield: return PremiumShips.Tier(ship, tier).shieldSeconds;
        }
        return 0f;
    }

    // Shortest seconds from one activation to the next (the meter cannot be ready before this). Aegis Shield is a timer: its tier's
    // shieldEvery, stretched by Scale (the premium table is held to MinPeriodFactor by the test).
    public static float Period(SecretPower power, int ship, int tier, float power01, float recoverScale)
    {
        float s = Scale(power01, recoverScale);
        if (power == SecretPower.AegisShield) return PremiumShips.Tier(ship, tier).shieldEvery * s;
        if (power == SecretPower.Mending) return MendGapSeconds * s;
        return Window(power, ship, tier) * MinPeriodFactor * s;
    }

    // Heart restored by the power per activation (ship powers only).
    public static int HeartsPerActivation(SecretPower power) { return power == SecretPower.Mending ? 1 : 0; }

    // ------------------------------------------------------------------ the audit model (tests, tools)

    public struct Profile
    {
        public int ship;
        public int hearts;
        public SecretPower power;
        public float window, period;          // seconds
        public float fillSeconds;             // meter fill time at the modelled rate
        public float cycle;                   // seconds between two activations (max of period, window + fill)
        public float protectedUptime;         // 0..1: share of the time the hull is protected by the power / shield
        public float absorbsPerMinute;        // activations that save a heart (hit-answering powers) or shield-window hits taken
        public float healsPerMinute;
        public bool chains;                   // can activate again before the window ends
        public bool flagged;
    }

    // One ship's profile. `metersPerSecond`: the secret meter's income from the pilot's own kills and dust. `threatsPerMinute`: hazards
    // that would hit (a hit-answering power fires on one). `tier`: premium skin tier (ignored by standard ships).
    public static Profile Model(int ship, int tier, float metersPerSecond, float threatsPerMinute, float power01, float recoverScale)
    {
        var l = ShipLoadoutTable.For(ship);
        var p = new Profile { ship = ship, power = l.power };
        p.hearts = ShipLives.Base(ship);
        p.window = Window(l.power, ship, tier);
        p.period = Period(l.power, ship, tier, power01, recoverScale);
        bool timer = l.power == SecretPower.AegisShield;
        // the meter only fills outside the window; a timer ignores the income
        p.fillSeconds = timer ? p.period : (metersPerSecond > 0f ? SecretPowerController.Full / metersPerSecond : 9999f);
        float afterWindow = timer ? p.period : p.window + p.fillSeconds;
        p.cycle = Mathf.Max(p.period, afterWindow);
        // hit-answering and lane-triggered powers also wait for a threat
        bool waitsForThreat = l.trigger == PowerTrigger.ImminentHit || l.trigger == PowerTrigger.ThreatClose || l.trigger == PowerTrigger.HazardInLane;
        if (waitsForThreat && threatsPerMinute > 0f) p.cycle = Mathf.Max(p.cycle, 60f / threatsPerMinute);
        if (l.power == SecretPower.Mending) p.cycle = Mathf.Max(p.cycle, 60f / Mathf.Max(.1f, threatsPerMinute));   // needs a damaged hull
        p.protectedUptime = p.window > 0f ? Mathf.Min(1f, p.window / p.cycle) : 0f;
        float perMinute = 60f / p.cycle;
        bool answers = l.trigger == PowerTrigger.ImminentHit || l.trigger == PowerTrigger.ThreatClose || l.power == SecretPower.HardShell;
        p.absorbsPerMinute = answers ? Mathf.Min(perMinute, threatsPerMinute) : (timer ? threatsPerMinute * p.protectedUptime : 0f);
        p.healsPerMinute = perMinute * HeartsPerActivation(l.power);
        p.chains = p.window > 0f && p.period < p.window * MinPeriodFactor - .001f;
        p.flagged = p.protectedUptime > MaxProtectedUptime || p.chains || p.healsPerMinute > MaxHealsPerMinute + .001f;
        return p;
    }
}

// ULTIMATE AUDIT (2026-11-30): how much each ship's ultimate does, as one comparable number, so tuning cannot silently
// knock the Gold Warden off the top (user: "we do still want it to be the best ship overall"; UltimateAuditTest holds
// it #1 of every ship but Ligher by at least UltimateAudit.WardenLeadMin, at most WardenBossHeartsMax a deployment).
//
// Every ship is measured at its top weapon level and a mid cooldown (45 s, the middle of ShipPowerController's 30-60 s,
// times ShipWeaponUpgrades.CooldownScaleAt):
//   * BOSS: hearts one firing takes off a boss at worst (after ShipAttackHits.UltimateBossDamageScale), read from each
//     attack's own constants wherever the code fixes it (BossHeartsPerFiring), per minute.
//   * CLEAR: ordinary enemies one firing kills on the audit screen (AuditScreenEnemies in view, plus
//     ArrivalsPerSecond more for every second the attack stays out), per minute. These are estimates from each
//     attack's reach (ClearPerFiring); the Warden's comes from its live numbers (sentries x bolts x pierce).
//   * SCORE: half the boss rate over the field's best boss rate, plus half the clear rate over the field's best.
// The Gold Warden's two numbers are computed from ShipLoadoutTable / ShipAttackRunner, so retuning it moves its score.
// Ligher's Blowtorch has no boss cap on purpose (user, 2026-11-30: it may be "secretly op on bosses"), which makes it the
// field's best boss rate; the ranking that holds the Warden on top leaves Ligher out (UltimateAudit.Excluded).
public static class UltimateAudit
{
    public const float MidCooldownSeconds = 45f;
    public const float AuditScreenEnemies = 8f, ArrivalsPerSecond = 1f;
    public const float WardenLeadMin = 1.10f;   // the Warden's score over the next ship's (Ligher aside): at least 10%
    public const float WardenBossHeartsMax = 5.2f;   // boss hearts one top-level Crown firing (5 ultimates) may take: 1.6x the best single (3.0)
    public const int Excluded = 9;   // Ligher: strong on bosses on purpose, left out of the Warden's ranking
    public const float PerFiringBossHeartsLine = 3f;   // the per-firing boss line the caps are proposed at (Dove's gust cap)
    // The boss-damage band every ultimate sits in (user, 2026-12-02: raise the ones "lacking", about Halo / Warden level, ~4 hearts
    // a minute; nothing new may melt a boss). Ligher's Blowtorch is above it on purpose (Excluded); every other ship is held inside.
    public const float BossFloorPerMinute = 4f;
    public const float BossMelterPerMinute = 6.25f;

    static float S => ShipAttackHits.UltimateBossDamageScale;
    static int Top => ShipWeaponUpgrades.MaxLevel;

    public static ShipLoadout Loadout(int ship) { return ShipWeaponUpgrades.LoadoutAt(ship, Top); }

    public static float CooldownSeconds(int ship) { return MidCooldownSeconds * ShipWeaponUpgrades.CooldownScaleAt(ship, Top); }

    // GOLD WARDEN, CROWN OF WARDENS (user, 2026-12-20: it chains 2 to 5 random ultimates of the ships the pilot owns and is still "the best
    // ship overall"): a firing of n ultimates takes CrownLead(n) x the best single ultimate off a boss (Ligher's uncapped blowtorch
    // aside, as ever) -- 1.15x with 2, rising 0.15 an ultimate to 1.6x with the full 5 (the user's "a big payoff" at full upgrade). The n
    // borrowed ultimates split that between them: each guest's boss hits are scaled by CrownGuestScale(ship, n) (ShipAttackHits.GuestBoost)
    // so that ANY set of n lands on the same total, whatever the lenders' own strength. Ordinary enemies die to any ultimate hit, so only
    // boss damage is scaled; the clear model below takes the same lead.
    public const float CrownLeadBase = 1.15f, CrownLeadPerUltimate = .15f;   // n = 2: 1.15 ... n = 5: 1.6
    public const float CrownScaleMin = .1f, CrownScaleMax = 2.5f;            // a guest never fades to nothing nor melts a boss alone

    public static float CrownLead(int count)
    {
        return CrownLeadBase + CrownLeadPerUltimate * (Mathf.Clamp(count, ShipAttackRunner.CrownMinCount, ShipAttackRunner.CrownMaxCount) - ShipAttackRunner.CrownMinCount);
    }
    public static int CrownTopCount => ShipAttackRunner.CrownCountAtLevel(Top);

    // The best single ultimate of any ship but the Warden (and Ligher for bosses): boss hearts a FIRING (what the chain is measured
    // against: the Warden's own cooldown follows its colours like every ship's), enemies cleared a minute.
    public static float BestSingleBossHeartsPerFiring
    {
        get
        {
            float best = 0f;
            foreach (int s in ShipId.All) if (s != 7 && s != Excluded) best = Mathf.Max(best, BossHeartsPerFiring(s));
            return best;
        }
    }
    public static float BestSingleBossPerMinute
    {
        get
        {
            float best = 0f;
            foreach (int s in ShipId.All) if (s != 7 && s != Excluded) best = Mathf.Max(best, BossHeartsPerMinute(s));
            return best;
        }
    }
    public static float BestSingleClearPerMinute
    {
        get
        {
            float best = 0f;
            foreach (int s in ShipId.All) if (s != 7) best = Mathf.Max(best, ClearPerMinute(s));
            return best;
        }
    }

    // Boss hearts a whole chain of `count` takes a firing. (Past BossMelterPerMinute by design at the top: the best single, Dove's
    // capped gust, already sits at 6.15 of that 6.25.)
    public static float CrownBossHearts(int count) { return CrownLead(count) * BestSingleBossHeartsPerFiring; }

    static readonly float[][] guestScales = new float[ShipAttackRunner.CrownMaxCount + 1][];
    // The share of its own boss damage the guest `ship` deals in a chain of `count`: 1/count of the chain's hearts over what it takes alone.
    public static float CrownGuestScale(int ship, int count)
    {
        count = Mathf.Clamp(count, ShipAttackRunner.CrownMinCount, ShipAttackRunner.CrownMaxCount);
        var scales = guestScales[count];
        if (scales == null)
        {
            scales = new float[ShipId.Last + 1];
            float share = CrownBossHearts(count) / count;
            foreach (int s in ShipId.All)
            {
                if (s == 7) { scales[s] = 1f; continue; }
                float own = Mathf.Max(1e-3f, BossHeartsPerFiring(s));
                scales[s] = Mathf.Clamp(share / own, CrownScaleMin, CrownScaleMax);
            }
            guestScales[count] = scales;
        }
        return ship >= 1 && ship < scales.Length ? scales[ship] : 1f;
    }
    public static void ResetCrownScales() { for (int i = 0; i < guestScales.Length; i++) guestScales[i] = null; }

    // Worst-case boss hearts per firing at the top level (see the audit table in the PR for how each was read).
    // (Each ship's hits also carry its ShipAttackHits.UltimateBossBoost: the boss floor's multiplier, 1 for most.)
    public static float BossHeartsPerFiring(int ship)
    {
        return ShipAttackHits.UltimateBossBoost(ship) * BossHeartsPerFiringBase(ship);
    }

    static float BossHeartsPerFiringBase(int ship)
    {
        var l = Loadout(ship);
        switch (ship)
        {
            case 1: return S;                                                            // streaks split one hit
            case 2: return S;                                                            // the chain hits the boss once
            case 3: return ShipWeaponUpgrades.SolarWaveBossHearts[Top] * S;              // its waves' boss hearts
            case 4: return 2f * S;                                                       // main + one side rail reach a 2.1-wide boss
            case 5: return S;                                                            // once per pass, 1 / passes each
            case 6: return S;                                                            // the ring: one hit
            case 7: return CrownBossHearts(CrownTopCount);                              // the top level's whole chain, scaled by CrownGuestScale
            case 8: return 3f * SkyJavelinLanes.WeightPerJavelin * S;                    // three lanes span the boss
            case 9: return l.duration * S;                                               // .2 a hit every .2 s while in the cone
            case 10: return (1f + (l.shots - 1) * ShipAttackRunner.EyeSplash) / Mathf.Max(1, l.shots) * S;   // its mark + earlier splashes
            case 11: return 3f * 2f * .5f * S;                                           // three front stars, out and back
            case 12: return ShipAttackRunner.MineBossTotal * S;                          // the limpets share one hit
            case 13: return Mathf.Min(ShipAttackRunner.UfoVolleyBossWeight * S, ShipAttackRunner.UfoBossHeartsPerFiring);   // the grabbed shots' volley (capped), or the beam's touch + one hurl, or the beam alone: the same 2.25
            case 14: return Mathf.Min(AttackV3.ReturnMax * ShipAttackRunner.ReturnBossWeight * S, ShipAttackRunner.ReturnBossHeartsPerGust);
            case 15: return (l.maxHits + ShipSignaturesG3.DiscExtraBounces(Top)) * .25f * S;   // a quarter hit a bounce
            case 16: return ShipSignaturesG3.NukeBossDamage * S;
        }
        return 0f;
    }

    // Ordinary enemies one firing kills on the audit screen (estimates; the Warden's is computed).
    public static float ClearPerFiring(int ship)
    {
        var l = Loadout(ship);
        switch (ship)
        {
            case 7: return CrownLead(CrownTopCount) * BestSingleClearPerMinute * CooldownSeconds(7) / 60f;   // the chain: the same lead over the best single
            case 1: return 5f;    // four streaks, the later ones piercing
            case 2: return 6f;    // nine hops, limited by reach
            case 3: return 9f;    // two screen-wide waves
            case 4: return 4f;    // three rail lanes
            case 5: return 10f;   // two sweeps of the screen plus the cross beam
            case 6: return 9f;    // a screen-wide ring and its chains
            case 8: return 6f;    // five javelin columns
            case 9: return 5f;    // a short cone, held 7.5 s
            case 10: return 8f;   // six marks and their blasts
            case 11: return 7f;   // six stars on their ellipses
            case 12: return 6f;   // six mines, chained
            case 13: return 6f;   // two hurls, piercing, with the blast
            case 14: return 5f;   // shoves into each other and the top, and the returns
            case 15: return 9f;   // fourteen ricochets
            case 16: return 9f;   // a screen-wide shockwave, twice
        }
        return 0f;
    }

    public static float BossHeartsPerMinute(int ship) { return BossHeartsPerFiring(ship) * 60f / CooldownSeconds(ship); }
    public static float ClearPerMinute(int ship) { return ClearPerFiring(ship) * 60f / CooldownSeconds(ship); }

    public static float Score(int ship)
    {
        float bestBoss = 1e-4f, bestClear = 1e-4f;
        foreach (int s in ShipId.All)
        {
            bestBoss = Mathf.Max(bestBoss, BossHeartsPerMinute(s));
            bestClear = Mathf.Max(bestClear, ClearPerMinute(s));
        }
        return .5f * BossHeartsPerMinute(ship) / bestBoss + .5f * ClearPerMinute(ship) / bestClear;
    }

    // 1 = the best.
    public static int Rank(int ship)
    {
        float mine = Score(ship);
        int rank = 1;
        foreach (int s in ShipId.All) if (s != ship && Score(s) > mine) rank++;
        return rank;
    }

    // Rank among every ship but `leaveOut` (1 = the best).
    public static int RankWithout(int ship, int leaveOut)
    {
        float mine = Score(ship);
        int rank = 1;
        foreach (int s in ShipId.All) if (s != ship && s != leaveOut && Score(s) > mine) rank++;
        return rank;
    }

    // The best score of every ship but `ship` (and `leaveOut`, when given).
    public static float BestOther(int ship, out int who, int leaveOut = 0)
    {
        float best = -1f; who = 0;
        foreach (int s in ShipId.All) if (s != ship && s != leaveOut && Score(s) > best) { best = Score(s); who = s; }
        return best;
    }
}
