using UnityEngine;

// Every number the run score is made of, in one table. RunScore applies them; nothing else hard-codes a point value.
//
// A run's score accumulates across every world and boss:
//
//   distance    DistancePerSpeedSecond x HUD speed per second of flight on the world's (scaled) clock (a frozen world earns
//               nothing), times the speed multiplier
//   kills       by role (below), times the kill-chain and speed multipliers (together capped at MaxTotalMultiplier);
//               a teleport kill adds TeleportKillBonus before multiplying
//   star dust   per pickup
//   atoms       per pickup (heal / shield / pause-refill)
//   teleports   per blink, scaled by distance, capped per world
//   bosses      destroyed or survived, plus a time bonus under HitPoints
//   worlds      WorldClearedPerWorld x the number of the world just left (Space = 1)
//   loops       boss and world bonuses x LoopRules.BonusScale(loop), flight and kill points x LoopRules.ScoreScale(loop)
//   waiting     only boss and world bonuses are earned while a portal is kept waiting past its grace
//               (PortalPressure.EarningsClosed)
//
// The tutorial scores nothing (as score.PaysRealDust). Developer runs score but never save a best or reach a leaderboard.
// Numbers are kept small on purpose (tens, not thousands): a 3-minute Space level plus its boss lands around 1,200-1,500, a
// first pass Space -> Ember ~6,600, a second loop ~8,100 (LoopTest.SimulatedRun logs the breakdown).
public static class ScoreRules
{
    // ---- distance ----
    // Points per second per point of HUD speed (round(speed * 100)), i.e.
    // HUD speed / 20 a second, accumulated as a fraction and shown as an
    // integer. At the cap (35) that is 1.75 a second before the multiplier.
    public static float DistancePerSpeedSecond = .05f;

    // ---- the dust economy dial ----
    // Every star dust reward that is NOT the collectible itself (flight trickle, a kill's crumb, an elite going down, the
    // end-of-run score bonus: all the "base" numbers here) is paid at this fraction of its base value (0.60 = "about 40% less").
    // Pickups the pilot flies into (small star 0.5, large star 1, the blue atom's 2) are NOT scaled. Dust is a float, so nothing
    // is rounded per award; only the score bonus is tidied to 0.01 after scaling. Shop prices and saved balances are untouched.
    public static float DustRewardScale = 0.60f;

    // FRIENDLY FIRE pays star dust, but only this share of what the same kill pays the pilot (a hostile weapon, a crash or a
    // mine blast killed it, not the pilot / a drone / a power). Score, kill chain, achievements, atlas log and the death combo
    // stay unpaid for it; an elite's fixed score stays whole. Halves are rounded UP to the next quarter of a dust (the
    // smallest piece there is), so a kill that would drop one 0.25 still drops one 0.25.
    public const float FriendlyFireDustShare = 0.5f;

    public static float RewardDust(float baseAmount)
    {
        return baseAmount > 0f ? baseAmount * DustRewardScale : 0f;
    }

    // ---- star dust for flying ----
    // The flight trickle: star dust per unit of distance flown
    // (moveBackGround.speed x seconds): 0.029 dust a second at the cap,
    // about 1.9 dust for a stock level.
    public static float DustPerDistance = 1f / 12f;

    public static float FlightDust(float speed, float dt)
    {
        if (dt <= 0f || speed <= 0f) return 0f;
        return RewardDust(DustPerDistance * speed * dt);
    }

    // ---- kills (before the chain multiplier) ----
    public static int Rock = 5;             // EnemyRole.Rock (asteroids, ground chunks)
    public static int FighterPerTier = 5;   // EnemyRole.Fighter: 5 x tier (1-4; the helicopters are tiers 5-6)
    public static int Chaser = 20;          // EnemyRole.Chaser
    public static int Alien = 15;           // EnemyRole.Alien
    public static int Heavy = 40;           // EnemyRole.Big
    public static int Mine = 10;            // EnemyRole.Mine
    // An enemy with no roster identity (legacy prefabs): tag Astr scores as
    // a rock, "alien1"/"mine" by name, anything else as a tier-1 fighter.
    public static int UnknownEnemy = 5;
    // A boss projectile shot down or absorbed. Never chained, and the boss's
    // own body hitbox (which respawns) and lane beams score nothing, so a
    // shielded ship can't farm the boss.
    public static int BossShot = 1;
    // A hostile projectile (roster enemy's, elite's, boss's shot, or a landed resin pool) absorbed by the blue-atom shield: flat, no
    // chain or speed multiplier, an "ABSORB" popup. Only the first ShieldedShotsPerShield of each shield pay (at most
    // ShieldedShot x that, 60, per blue atom), a bonus for flying through fire, not something to farm. Past the cap a boss shot
    // pays its usual BossShot, the others nothing. Cloak, Hard Shell, post-hit invulnerability, lasers and the boss's body never pay.
    public static int ShieldedShot = 5;
    public static int ShieldedShotsPerShield = 12;
    // A kill made by blinking onto it with the pause-teleport (TeleportFx):
    // added to the enemy's own points before the chain and speed multipliers,
    // a small reward for using a pause offensively. Not on boss parts, and
    // not on elites: a blink on an elite is "PAUSE BLOCKED" (one heart).
    public static int TeleportKillBonus = 5;
    // An elite ship (EliteShip) brought down by any means: weapons, the ultimate, a shielded ram, a blink on its last heart (a
    // blink only ever costs an elite ONE heart: "PAUSE BLOCKED"), or baiting it into a rock, mine, rail or another elite.
    // EliteDown points times the running kill chain's multiplier (EliteMultiplier: x2 / x3 / x4; no speed multiplier), an
    // "ELITE DOWN" popup, plus EliteDownDust star dust (never multiplied). Friendly-fire kills of other hazards pay only FriendlyFireDustShare of the dust (no score).
    public static int EliteDown = 100;
    public static float EliteDownDust = 15f;

    // An elite's reward multiplier for a running kill chain of `chain` kills:
    // the roster kills' chain multiplier (MultiplierFor), never the speed
    // multiplier, within MaxTotalMultiplier.
    public static int EliteMultiplier(int chain)
    {
        return Mathf.Max(1, Mathf.Min(MultiplierFor(chain), Mathf.FloorToInt(MaxTotalMultiplier)));
    }

    // ---- death combo (DeathCrash's domino) ----
    // The wreckage of the pilot's death destroys what it hits, and what that breaks can hit more. The n-th kill of that chain
    // earns its kill points x n (DOMINO x2, x3 ...), capped at DominoMaxMultiplier; no speed multiplier and it never touches the
    // in-run kill chain. An elite counts DominoEliteBase (its EliteDown reward is paid as well, at x1). A MEGA DOMINO (the death
    // takes the whole screen) adds MegaDominoBonus. The chain's total is added once, as RunScore's deathCombo.
    public static int DominoMaxMultiplier = 5;
    public static int DominoEliteBase = 40;
    public static int MegaDominoBonus = 100;

    public static int DominoMultiplier(int killIndex)
    {
        return Mathf.Clamp(killIndex, 1, Mathf.Max(1, DominoMaxMultiplier));
    }

    // ---- pickups ----
    public static int SmallDust = 1;     // small / medium / Bright Star = 1 / 3 / 5
    public static int MediumDust = 3;
    public static int LargeDust = 5;
    public static int HealAtom = 10;
    public static int ShieldAtom = 10;
    public static int PauseAtom = 10;
    public static int CooldownAtom = 10;    // violet capacitor: an atom like the rest
    public static int MagnetAtom = 10;      // magnetic atom: an atom like the rest

    // ---- teleport ----
    // A blink earns Teleport x (distance / TeleportFullDistance), capped at
    // Teleport. Shorter than TeleportMinDistance earns nothing (a re-press in
    // place is not a reposition), and only the first TeleportsScoredPerWorld
    // blinks in each world count -- out of pauses, blinks are free once a
    // second, and must not out-earn actually flying.
    public static int Teleport = 3;
    public static float TeleportMinDistance = .75f;
    public static float TeleportFullDistance = 2f;
    public static int TeleportsScoredPerWorld = 12;

    // ---- bosses ----
    // A destroyed boss pays BossDestroyed x its number in the run: the first boss defeated is worth 1000, the
    // second 2000, the third 3000 ... whichever world the run started in and however many loops it has flown.
    public static int BossDestroyed = 1000;
    public static int BossEscapePenalty = 10000; // flat loss, floored at zero
    public const int EliteEscapePenalty = 1000; // flat loss, including retreats caused by boss arrival
    // HitPoints rule only: seconds left on the fight clock when it blew up.
    public static int BossTimeBonusPerSecond = 5;

    // ---- worlds ----
    public static int WorldClearedPerWorld = 50;

    // ---- portal danger (the escape) ----
    // Every PORTAL DANGER level survived while the portal waits (PortalPressure.DangerSurvived) pays
    // DangerSurvivedBase x the level: 25, 50, 75 ... 250 at level 10, 375 at level 15. Linear on purpose: it
    // climbs with the danger but never outruns the flight it replaces (earnings are closed during the pressure),
    // and the first ten levels together (1,375) stay near a fifth of a whole first pass (~6,600).
    public static int DangerSurvivedBase = 25;

    // ---- kill chain ----
    // Kills inside ComboWindowSeconds of each other build a chain; the chain
    // length picks the multiplier on kill points (x1 -> x4). The window runs
    // on the world's clock, so a pause neither drops nor extends a chain.
    public static float ComboWindowSeconds = 2f;
    // Chain length needed for x2, x3, x4. (The elite multiplier follows it: EliteMultiplier reads MultiplierFor.)
    public static readonly int[] ComboThresholds = { 3, 6, 25 };

    public static int MultiplierFor(int chain)
    {
        int m = 1;
        for (int i = 0; i < ComboThresholds.Length; i++)
            if (chain >= ComboThresholds[i]) m = i + 2;
        return m;
    }

    // ---- speed multiplier ----
    // "The faster they go, the higher the multiplier." Tiered by HUD speed (round(speed * 100)) at the moment points are earned:
    //
    //   below 20  x1.0    20+ x1.25    30+ x1.5    35 (the cap) x2.0
    //   LIMIT BREAK (above the cap, on the boost shield)  x2.5
    //
    // Speed is capped at 35 in every world and loop (SpeedRamp.Cap), so x2 is the final speed itself and x2.5 is the few seconds
    // of a limit break. A stock ship reaches 35 only late in the later worlds or on a loop; a fast-start ship holds it most of
    // every level.
    //
    // It multiplies flight (distance) and kills only. Boss and world bonuses are fixed rewards (they scale with the loop,
    // LoopRules.BonusScale) and pickups stay flat. On kills it stacks with the chain multiplier, capped at MaxTotalMultiplier
    // (x4 chain at x2.5 speed = x10, so the 8 cap bites). Flight and kill points are then worth LoopRules.ScoreScale(loop) more
    // on each loop (applied after the cap: the loop's reward, not a multiplier to chain).
    public static readonly int[] SpeedTierHud = { 20, 30, 35 };
    public static readonly float[] SpeedTierMultiplier = { 1.25f, 1.5f, 2f };
    // Any HUD speed above the cap's: only a boost gets there.
    public static float LimitBreakMultiplier = 2.5f;
    public static float MaxTotalMultiplier = 8f;

    public static int HudSpeed(float speed) { return Mathf.RoundToInt(speed * 100f); }

    public static bool IsLimitBreak(float speed) { return HudSpeed(speed) > SpeedRamp.CapHud; }

    public static float SpeedMultiplierFor(float speed)
    {
        int hud = HudSpeed(speed);
        if (hud > SpeedRamp.CapHud) return LimitBreakMultiplier;
        float m = 1f;
        for (int i = 0; i < SpeedTierHud.Length; i++)
            if (hud >= SpeedTierHud[i]) m = SpeedTierMultiplier[i];
        return m;
    }

    // Chain x speed, within the overall cap.
    public static float Combined(int chainMultiplier, float speedMultiplier)
    {
        return Mathf.Min(MaxTotalMultiplier, Mathf.Max(1, chainMultiplier) * Mathf.Max(1f, speedMultiplier));
    }

    // "x1.25", "x1.5", "x2": the HUD badge and the death panel.
    public static string MultiplierLabel(float m)
    {
        return "x" + m.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    // ---- star dust for the score ----
    // At the end of a run the score tops up the star dust it earned:
    //
    //   bonus = min(ScoreDustCap, ScoreDustPerSqrtPoint x sqrt(score)), to 0.01
    //
    // sqrt so it keeps rising ever more slowly, and a hard cap so even a huge loop run is a small top-up, never an income.
    //
    //   score     200    400    600   1,500  3,000  5,625+
    //   bonus    0.28   0.40   0.49   0.77   1.10   1.50 (cap)
    //
    // (Base table; the amount paid is DustRewardScale x it, 0.60: 0.17 / 0.24 / 0.29 / 0.46 / 0.66 / 0.90 cap.)
    // Paid once, through the run's ledger commit (score.Settle); none in the tutorial or developer mode.
    public static float ScoreDustPerSqrtPoint = .02f;
    public static float ScoreDustCap = 1.5f;

    public static float ScoreDustBonus(long score)
    {
        if (score <= 0) return 0f;
        float raw = RewardDust(Mathf.Min(ScoreDustCap, ScoreDustPerSqrtPoint * Mathf.Sqrt(score)));
        return Mathf.Round(raw * 100f) / 100f;
    }

    // ---- HUD ----
    // A gain of at least this much at once punches the HUD's SCORE figure.
    // ("+N" popups show for every kill, pickup, boss and world clear.)
    public static int PopupMinPoints = 10;

    // ---- per-event points ----

    public static int KillPoints(EnemyRole role, int tier)
    {
        switch (role)
        {
            case EnemyRole.Rock: return Rock;
            case EnemyRole.Big: return Heavy;
            case EnemyRole.Fighter: return FighterPerTier * Mathf.Clamp(tier, 1, 6);
            case EnemyRole.Chaser: return Chaser;
            case EnemyRole.Alien: return Alien;
            case EnemyRole.Mine: return Mine;
        }
        return UnknownEnemy;
    }

    public static int TeleportPoints(float distance)
    {
        if (distance < TeleportMinDistance) return 0;
        float k = TeleportFullDistance <= 0f ? 1f : Mathf.Clamp01(distance / TeleportFullDistance);
        return Mathf.RoundToInt(Teleport * k);
    }

    // `worldIndex` is the world just cleared (0 = Space); `loop` the run's
    // RunLoop.Index (LoopRules.BonusScale: x1, x1.5, x2 ...).
    public static int WorldClearedPoints(int worldIndex, int loop = 0)
    {
        return Mathf.RoundToInt(WorldClearedPerWorld * (worldIndex + 1) * LoopRules.BonusScale(loop));
    }

    // `level` is the PORTAL DANGER number just survived (1 = the first); `loop` the run's RunLoop.Index
    // (LoopRules.BonusScale, like the world bonus). 0 for no level.
    public static int DangerSurvivedPoints(int level, int loop = 0)
    {
        if (level <= 0) return 0;
        return Mathf.RoundToInt(DangerSurvivedBase * level * LoopRules.BonusScale(loop));
    }

    // `bossNumber`: 1 for the first boss defeated this run, 2 for the second ... (RunScore.OnBoss). `loop` no
    // longer scales it: the ladder itself grows by BossDestroyed per boss.
    public static int BossPoints(bool destroyed, float secondsLeft, bool hitPointsRule, int loop = 0, int bossNumber = 1)
    {
        int points;
        if (!destroyed) points = 0;   // (an escape is a loss, RunScore.OnBossEscaped, not a gain)
        else
        {
            int bonus = hitPointsRule ? Mathf.RoundToInt(Mathf.Max(0f, secondsLeft) * BossTimeBonusPerSecond) : 0;
            points = BossDestroyed * Mathf.Max(1, bossNumber) + bonus;
        }
        return points;
    }

    public static float DistancePoints(float speed, float dt)
    {
        if (dt <= 0f || speed <= 0f) return 0f;
        return DistancePerSpeedSecond * speed * 100f * dt;
    }
}
