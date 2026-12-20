using UnityEngine;

// A shielded (or Cloaked) ship flying into a boss's body (collisionDetection).
//
// The player's zone reaches the HUD, where the boss rests, so a ship with a blue-atom shield can fly up and ram it:
//   * a ram is one discrete hit of RamWeight on the boss -- the same path as the ship's weapons (BossTarget.Strike);
//     10 hit points and 10 hearts (a heart is one full hit), so RamWeight 1 is one heart a ram;
//   * a landed ram starts a ram-only cooldown of RamCooldownSeconds on THAT boss (BossEncounter.RamCooldownLeft, shared
//     by every part of the boss, on the fight's game time so a pause freezes it). Weapons, drones and ultimates are
//     not affected (they never pass through here);
//   * a landed ram costs the shield RamShieldCost seconds of its timer, so one blue atom (5.8 s) buys at most 4 rams, a
//     4 s Cloak clock at most 3 and a Paragon Aegis shield (2.5 s) at most 2;
//   * the body hitbox stays (nothing is destroyed, nothing paid as a kill);
//   * a contact the cooldown blocks costs nothing (no heart, no shield time): the shield shrugs it off with the usual
//     absorb flash and a small blocked spark (BossTarget.ShowBlocked).
// An elite (a mini-boss) has its own path (EliteShip.ShieldRam) and per-elite contact cooldown, EliteRamBlockSeconds.
// An unshielded touch: a heart, and the hitbox is knocked out for BodyRespawnSeconds.
public static class BossRam
{
    // ---- tunables ----
    // Share of one full ultimate hit a ram deals: a whole hit (one heart).
    public static float RamWeight = 1f;
    // Seconds of shield (blue atom timer / Cloak) a landed ram on a boss uses up. A ram the cooldown blocks costs none.
    public static float RamShieldCost = .75f;
    // Game seconds after a landed ram before another ram can land on the same boss.
    public static float RamCooldownSeconds = .75f;
    // Seconds of shield a landed ram on an ELITE uses up: none (combat rework: elites carry double hearts, so the ram costs the elite 1 heart and
    // the shield nothing). The boss keeps RamShieldCost.
    public static float EliteRamShieldCost = 0f;
    // The contact cooldown after a landed ram on an ELITE (a boss uses its own hit window instead).
    public static float EliteRamBlockSeconds = .5f;

    // The hit window a landed ram opens (an elite borrows it: EliteShip.ShieldRam).
    public static float RamBlockSeconds => BossConfig.HitInvulnerableSeconds;

    public static int Rams;           // tests: landed rams
    public static int Shrugged;       // tests: rams the cooldown blocked

    public static void Reset() { Rams = 0; Shrugged = 0; }

    // True when `body` is a boss's body hitbox: the contact is handled here
    // (damage or a shrugged-off touch) and the caller leaves it alone.
    public static bool Ram(GameObject body, int ship, Vector3 at)
    {
        if (body == null || !body.TryGetComponent(out BossTarget target)) return false;
        var enc = BossEncounter.Instance;
        if (enc == null || enc.State != BossEncounter.Phase.Fight) return true;
        if (!enc.RamReady)
        {
            Shrugged++;
            target.ShowBlocked(ship, at);
            return true;
        }
        if (!target.Strike(ship, RamWeight, at, discrete: true)) return true;
        enc.StartRamCooldown(RamCooldownSeconds);
        Rams++;
        SpendShield(RamShieldCost);
        return true;
    }

    public static void SpendShield(float seconds)
    {
        if (collisionDetection.atomCheck) collisionDetection.invTimer -= seconds;
        else if (collisionDetection.Cloaked) collisionDetection.cloakTimer = Mathf.Max(0f, collisionDetection.cloakTimer - seconds);
    }
}
