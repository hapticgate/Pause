// The Crown Warden's rotation (Spire, world 8). It starts from the Dune-Eater's rows (the Spire boss borrowed that boss's
// patterns until now: BossEmitters.SpireAlias maps their muzzle names onto the Crown Warden's parts) and is its own copy,
// so Spire's tuning can move without touching the Desert. The fight itself is the continuous director on Regal Glitch
// (BossMusicDirector); this table only feeds its signature specials and the timed fallback.
public static partial class BossPatternTables
{
    static PatternSlot[] Spire() { return Desert(); }
}
