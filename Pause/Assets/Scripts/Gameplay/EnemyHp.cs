using UnityEngine;

// ENEMY HEALTH BARS AND THE ONE HP CURVE (docs/enemy-hp-bars.md, docs/drone-v3-design.md section 6).
//
// Enemies, elites and bosses show a thin health BAR instead of orbiting hearts (the player keeps hearts). The unit is 100 HP per
// legacy heart, so a quarter of a heart is 25 HP. Two feature flags, both PULL (FeatureFlags):
//
//   enemy_hp_bars   STAGE A. The bars replace the enemy hearts; damage is exact (no rounding up to a quarter: the remainder is carried), the
//                   legacy totals are unchanged (hearts x 100, crystal > blue > red overflow kept as armour segments), and the new PAUSE
//                   ATTACK rules below apply. OFF = the game is exactly master (hearts, rounding, the old pause blink).
//   enemy_hp_curve  STAGE B (needs stage A). Spawn HP follows the single growth curve below and REPLACES the loop heart multiplier and the
//                   power / run-growth shell (LoopDifficulty.EnemyHearts, HeartTierRun.Plan) rather than stacking on them.
//
// SPAWN HP, decided once at spawn (a pickup never heals or hardens an enemy already being fought):
//   ordinary  100 x hearts(def) x 1.12^(w + p) x (1 + 0.15 q)       hearts(def) = 2 (3 veteran, 4 armoured: ToughEnemies.HeartsFor)
//   elite     100 x EliteDef.MaxHearts x (1 + min(0.50, 0.06 w + 0.10 q))
//   boss      100 x BossConfig.HeartsForWorld(world) x (1 + 0.15 q)
//   w = worlds cleared since the run started (HeartTierTuning.RunStage: a later loop is just more worlds), p = the current world's flight
//   progress 0..1, q = combat power 0..1 (RunPower.Score01, the squad's strength, sampled at spawn). Whatever lies above the base hearts is the
//   enemy's armour: blue first (up to the base), then crystal, exactly the old layers, so HeartShell tiers (and the crystal extra shot) still read it.
public static class EnemyHp
{
    public const float PerHeart = 100f;
    public const float PerQuarter = PerHeart / HeartDamage.PerHeart;   // 25

    // ---- the curve (tunable) ----
    public const float WorldGrowth = 1.12f;          // ordinary: per world cleared (and per unit of the current world's progress)
    public const float OrdinaryPowerBonus = .15f;    // ordinary: x (1 + this x q)
    public const float EliteWorldStep = .06f, ElitePowerStep = .10f, EliteBonusCap = .50f;
    public const float BossPowerBonus = .15f;

    // ---- the flags ----
    public static bool Bars { get { return FeatureFlags.On(FeatureFlags.EnemyHpBars); } }
    public static bool Curve { get { return Bars && FeatureFlags.On(FeatureFlags.EnemyHpCurve); } }

    // ---- tests: stand in for the run's w, p and q (negative: read the run) ----
    public static int StageOverride = -1;
    public static float ProgressOverride = -1f, PowerOverride = -1f;

    public static int Stage { get { return StageOverride >= 0 ? StageOverride : HeartTierTuning.RunStage; } }

    public static float Progress
    {
        get
        {
            if (ProgressOverride >= 0f) return Mathf.Clamp01(ProgressOverride);
            var world = WorldManager.Instance;
            return world != null && world.HasLevelClock ? Mathf.Clamp01(world.Progress01) : 0f;
        }
    }

    public static float Power { get { return PowerOverride >= 0f ? Mathf.Clamp01(PowerOverride) : RunPower.Score01; } }

    // ---- pure curve (tests) ----
    public static float OrdinaryHp(int baseHearts, float w, float p, float q)
    {
        return PerHeart * Mathf.Max(1, baseHearts) * Mathf.Pow(WorldGrowth, Mathf.Max(0f, w) + Mathf.Clamp01(p)) * (1f + OrdinaryPowerBonus * Mathf.Clamp01(q));
    }

    public static float EliteHp(int maxHearts, float w, float q)
    {
        return PerHeart * Mathf.Max(1, maxHearts) * (1f + Mathf.Min(EliteBonusCap, EliteWorldStep * Mathf.Max(0f, w) + ElitePowerStep * Mathf.Clamp01(q)));
    }

    public static float BossHp(int hearts, float q)
    {
        return PerHeart * Mathf.Max(1, hearts) * (1f + BossPowerBonus * Mathf.Clamp01(q));
    }

    // ---- the run's values ----
    public static float OrdinaryHpNow(int baseHearts) { return OrdinaryHp(baseHearts, Stage, Progress, Power); }
    public static float EliteHpNow(int maxHearts) { return EliteHp(maxHearts, Stage, Power); }
    public static float BossHpNow(int hearts) { return BossHp(hearts, Power); }

    // The armour above `redHearts` base hearts as a HeartShell: blue up to the base, crystal beyond (quarter units, 25 HP each).
    public static HeartShell ShellFor(int redHearts, float totalHp)
    {
        redHearts = Mathf.Max(1, redHearts);
        int redQ = redHearts * HeartDamage.PerHeart;
        int extra = Mathf.Max(0, Mathf.RoundToInt(totalHp / PerQuarter) - redQ);
        int blueQ = Mathf.Min(extra, redQ);
        int crystalQ = extra - blueQ;
        var s = new HeartShell { crystalPip = 1 };
        s.blueQ = blueQ;
        s.crystalQ = crystalQ;
        s.blueMax = (blueQ + HeartDamage.PerHeart - 1) / HeartDamage.PerHeart;
        s.crystalMax = (crystalQ + HeartDamage.PerHeart - 1) / HeartDamage.PerHeart;
        s.crystalPip = s.crystalMax > redHearts ? Mathf.CeilToInt(s.crystalMax / (float)redHearts) : 1;
        return s;
    }

    // Quarter units a hit of `hp` HP removes now, carrying the fraction in `bank` (a 15 HP tick is a tick, not a rounded-up quarter).
    public static int Spend(float hp, ref float bank)
    {
        if (hp <= 0f) return 0;
        bank += hp;
        int units = Mathf.FloorToInt(bank / PerQuarter + 1e-4f);
        bank -= units * PerQuarter;
        if (bank < 0f) bank = 0f;
        return units;
    }

    // The bar's numbers from an owner's quarter pools: HP left in each layer (the carried fraction comes off the outermost standing one).
    public static void Read(int redQ, HeartShell shell, float bank, int maxQuarters, out float red, out float blue, out float crystal, out float max)
    {
        red = redQ * PerQuarter; blue = shell.blueQ * PerQuarter; crystal = shell.crystalQ * PerQuarter;
        if (crystal > 0f) crystal = Mathf.Max(0f, crystal - bank);
        else if (blue > 0f) blue = Mathf.Max(0f, blue - bank);
        else red = Mathf.Max(0f, red - bank);
        max = maxQuarters * PerQuarter;
    }
}

// THE PAUSE ATTACK (the blink a finger-lift pause and re-touch makes: TeleportFx). One tunable place for the rules (flag enemy_hp_bars):
//   ordinary enemies  ALWAYS die: the blink's damage is at least the enemy's current max HP, at any world and any loop (OrdinaryDamage).
//   elites            a big fixed chunk: EliteShare (30 %) of the elite's max HP per hit (its BlinkGuardSeconds still stops a second hit in one jump).
//   bosses            BossShare (8 %) of the boss's max HP per hit (BossConfig.HitInvulnerableSeconds stays 0: no boss i-frames).
//   the pilot         INVULNERABLE for SafeSeconds (0.25 s of unscaled game time after the resume: the frozen pause does not spend it),
//                     with a faint ship flicker (PlayerInvuln.PauseSafeAlpha), so the ship can get back in position.
// The ultimates keep their own rules (-25 % on bosses: ShipAttackHits.BossScale) and are not part of this.
public static class PauseAttackTuning
{
    public const float EliteShare = .30f;
    public const float BossShare = .08f;
    public const float SafeSeconds = .25f;
    public const float FlickerHz = 22f, FlickerLow = .62f;   // the ship's alpha dips to FlickerLow in a fast flicker

    public static bool Active { get { return EnemyHp.Bars; } }

    public static float OrdinaryDamage(float currentMaxHp) { return Mathf.Max(currentMaxHp, 1f); }
    public static float EliteHpDamage(float maxHp) { return maxHp * EliteShare; }
    public static float BossHpDamage(float maxHp) { return maxHp * BossShare; }
}
