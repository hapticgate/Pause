using UnityEngine;

// WHAT EACH DRONE SHOWS (user, 2026-12-13: "make drone upgrades much easier to see during a run"; a pause / loadout screen was ruled
// out: pausing stops the action, so the build must read live). One source of truth for the three places a drone's build is drawn:
//
//   ON THE DRONE (DroneUpgradeMarks)  its core level as notches (up to DroneSquad.MaxCoreLevel) on a small arc under it, tinted by its
//                                     firing mode; small coin badges for its biggest upgrades (MarkBadges); the drone itself grows a
//                                     little per core level (GrowthScale).
//   AT THE CATCH (DroneCatchFx)       the upgrade flies into the drone that got it, the drone flashes, and a short label floats above
//                                     it: "DRONE 2 · TWIN 3→4 (+1 BULLET)" (AtomLabel / CoreLabel / JoinLabel), the effect in plain words.
//   IN THE HUD STRIP (ShotAtomHud)    one line per drone: its own picture, its core pips, its top upgrades with levels (StripChips),
//                                     plus one shared line for RAPID (every drone's).
//
// RAPID is one shared level, the same on every drone: it never takes a drone's badge or chip (it would repeat on all of them); the strip
// gives it its own line and the label says ALL DRONES.
public static class DroneUpgradeView
{
    public const int MarkBadges = 2;          // coin badges on a drone in the world (its two biggest upgrades)
    public const int StripChips = 3;          // upgrade chips on a drone's strip line (a dust level-up run: its up to 3 module chips; a legacy line: the atoms, the rest count as "+N")
    public const float GrowthPerLevel = .06f; // the drone grows by this share per core level past 1 (level 4: x1.18)

    // The drone's drawn size for a core level: 1 at level 0 / 1, then +6% a level (x1.06, x1.12, x1.18).
    public static float GrowthScale(int coreLevel)
    {
        return 1f + GrowthPerLevel * (Mathf.Clamp(coreLevel, 1, DroneSquad.MaxCoreLevel) - 1);
    }

    // DUST LEVEL-UPS (RunLevel.Active): a drone wears its BUILD's level instead, 1 .. DroneTypes.MaxLevel (5) notches, and a level-6
    // MASTERY shows all five lit in gold with a star (it used to clamp at the core's 4 and read "4 / 4").
    public const int MaxNotches = DroneTypes.MaxLevel;
    public static int NotchCount => RunLevel.Active ? DroneTypes.MaxLevel : DroneSquad.MaxCoreLevel;

    // Lit notches on drone `slot`'s arc: its core level (0 when dormant); its build level with dust level-ups on.
    public static int Notches(int slot)
    {
        if (!DroneSquad.IsActive(slot)) return 0;
        if (RunLevel.Active) return Mathf.Clamp(DroneBuild.LevelOf(slot), 1, DroneTypes.MaxLevel);
        return Mathf.Clamp(DroneSquad.CoreLevel(slot), 0, DroneSquad.MaxCoreLevel);
    }

    // A level-6 drone (dust level-ups): the gold notches and the star.
    public static bool Mastery(int slot) { return DroneSquad.IsActive(slot) && DroneLooks.IsMastery(slot); }

    // Its tint: the firing mode's colour (the dormant grey when off); with dust level-ups its type's colour (DroneLooks), gold at Mastery.
    public static Color Tint(int slot)
    {
        if (RunLevel.Active && DroneSquad.IsActive(slot)) return Mastery(slot) ? DroneLooks.MasteryGold : DroneLooks.ColourOf(DroneLooks.LookOf(slot));
        return DroneSquad.Colour(DroneSquad.Mode(slot));
    }

    // Drone `drone`'s own upgrades (TWIN .. ARC, never the shared RAPID) with a level, biggest first; equal levels keep the run's
    // first-catch order, then the atoms' own order. Writes up to `max` into the arrays and returns how many it wrote; `total` is how
    // many the drone has in all (the strip's "+N").
    public static int TopUpgrades(int drone, ShotAtom[] atoms, int[] levels, int max, out int total)
    {
        total = 0;
        int n = 0;
        max = Mathf.Min(max, Mathf.Min(atoms.Length, levels.Length));
        // (insertion into a tiny sorted list: five atoms at most, no allocation)
        for (int a = 0; a < ShotAtomTuning.PerDroneAtoms; a++)
        {
            var atom = (ShotAtom)a;
            int level = ShotAtoms.Level(drone, atom);
            if (level <= 0) continue;
            total++;
            int at = n;
            while (at > 0 && Before(atom, level, atoms[at - 1], levels[at - 1])) at--;
            if (at >= max) continue;
            int last = Mathf.Min(n, max - 1);
            for (int i = last; i > at; i--) { atoms[i] = atoms[i - 1]; levels[i] = levels[i - 1]; }
            atoms[at] = atom; levels[at] = level;
            if (n < max) n++;
        }
        return n;
    }

    public static int TopUpgrades(int drone, ShotAtom[] atoms, int[] levels, int max) { int total; return TopUpgrades(drone, atoms, levels, max, out total); }

    static bool Before(ShotAtom a, int levelA, ShotAtom b, int levelB)
    {
        if (levelA != levelB) return levelA > levelB;
        int oa = OrderOf(a), ob = OrderOf(b);
        if (oa != ob) return oa < ob;
        return (int)a < (int)b;
    }

    static int OrderOf(ShotAtom atom)
    {
        for (int i = 0; i < ShotAtoms.OrderCount; i++) if (ShotAtoms.OrderAt(i) == atom) return i;
        return int.MaxValue;
    }

    // ---- the catch label ----

    public const string Dot = " · ";
    public const string Arrow = "→";

    // "DRONE 2"
    public static string DroneName(int slot) { return "DRONE " + (slot + 1); }

    // What one more level did, in plain words: "+1 BULLET", "+1 BOUNCE", "WIDER FAN", "+25% FIRE RATE".
    public static string AtomEffect(ShotAtom atom, int before, int after)
    {
        before = Mathf.Clamp(before, 0, ShotAtomTuning.MaxLevel);
        after = Mathf.Clamp(after, 0, ShotAtomTuning.MaxLevel);
        switch (atom)
        {
            case ShotAtom.Twin:
            {
                int more = ShotAtomTuning.TwinShots[after] - ShotAtomTuning.TwinShots[before];
                return more > 0 ? Plus(more, "BULLET", "BULLETS") : "WIDER FAN";
            }
            case ShotAtom.Pierce:
                return "PIERCES " + Plus(ShotAtomTuning.PierceThrough[after] - ShotAtomTuning.PierceThrough[before], "ENEMY", "ENEMIES");
            case ShotAtom.Split:
            {
                int more = ShotAtomTuning.SplitShards[after] - ShotAtomTuning.SplitShards[before];
                if (more > 0) return Plus(more, "SHARD", "SHARDS");
                return ShotAtomTuning.SplitDamage[after] > ShotAtomTuning.SplitDamage[before] ? "STRONGER SHARDS" : "WIDER SHARDS";
            }
            case ShotAtom.Ricochet:
                return Plus(ShotAtomTuning.Bounces[after] - ShotAtomTuning.Bounces[before], "BOUNCE", "BOUNCES");
            case ShotAtom.Arc:
            {
                int more = ShotAtomTuning.ArcJumps[after] - ShotAtomTuning.ArcJumps[before];
                if (more > 0) return Plus(more, "CHAIN JUMP", "CHAIN JUMPS");
                return ShotAtomTuning.ArcDamage[after] > ShotAtomTuning.ArcDamage[before] ? "STRONGER ZAP" : "LONGER ZAP";
            }
            default:
                return "+" + Mathf.RoundToInt((ShotAtomTuning.RapidBonus[after] - ShotAtomTuning.RapidBonus[before]) * 100f) + "% FIRE RATE";
        }
    }

    static string Plus(int n, string one, string many) { return "+" + n + " " + (n == 1 ? one : many); }

    // A shot atom's catch: "DRONE 2 · TWIN 3→4 (+1 BULLET)"; a drone it woke up: "DRONE 3 ONLINE · TWIN 0→1 (+1 BULLET)";
    // RAPID: "ALL DRONES · RAPID 1→2 (+25% FIRE RATE)"; a LIMIT BREAK bonus level ends " · OVERCHARGE".
    public static string AtomLabel(int drone, ShotAtom atom, int before, int after, bool activated = false, bool overcharge = false)
    {
        string who = atom == ShotAtom.Rapid || drone < 0 ? "ALL DRONES" : DroneName(drone) + (activated ? " ONLINE" : "");
        string text = who + Dot + ShotAtoms.Name(atom) + " " + before + Arrow + after + " (" + AtomEffect(atom, before, after) + ")";
        return overcharge ? text + Dot + ShipLimitBreak.OverchargeTag : text;
    }

    // "TWIN MAXED · +2 DUST"
    public static string MaxedLabel(ShotAtom atom) { return ShotAtoms.Name(atom) + " MAXED" + Dot + "+" + ShotAtomTuning.MaxedDust.ToString("0.##") + " DUST"; }

    // A firing mode in plain words.
    public static string ModeEffect(DroneMode mode)
    {
        switch (mode)
        {
            case DroneMode.Straight: return "FIRES STRAIGHT";
            case DroneMode.Alternating: return "SWEEPS SIDE TO SIDE";
            case DroneMode.Aimed: return "AIMS AT ENEMIES";
            default: return "OFF";
        }
    }

    // A drone core's catch: woke a drone "DRONE 2 ONLINE · AIMED (AIMS AT ENEMIES)"; changed its mode "DRONE 2 · STRAIGHT→AIMED (AIMS AT
    // ENEMIES)"; levelled it "DRONE 2 · CORE 2→3 (+25% FIRE RATE)"; maxed everywhere "AIMED CORE MAXED · +2 DUST".
    public static string CoreLabel(DroneSquad.CoreCatch got)
    {
        if (got.maxed || got.slot < 0) return DroneSquad.Name(got.mode) + " CORE MAXED" + Dot + "+" + ShotAtomTuning.MaxedDust.ToString("0.##") + " DUST";
        string who = DroneName(got.slot);
        if (got.activated) return who + " ONLINE" + Dot + DroneSquad.Name(got.mode) + " (" + ModeEffect(got.mode) + ")";
        if (got.beforeMode != got.mode)
            return who + Dot + DroneSquad.Name(got.beforeMode) + Arrow + DroneSquad.Name(got.mode) + " (" + ModeEffect(got.mode) + ")";
        int more = Mathf.RoundToInt((DroneSquad.RateBonusAt(got.level) - DroneSquad.RateBonusAt(got.beforeLevel)) * 100f);
        return who + Dot + "CORE " + got.beforeLevel + Arrow + got.level + " (+" + more + "% FIRE RATE)";
    }

    // A boss's recruit: "DRONE 5 JOINED · SWEEP (SWEEPS SIDE TO SIDE)"; the squad already full: "SQUAD COMPLETE · +5 DUST".
    public static string JoinLabel(int slot, DroneMode mode)
    {
        if (slot < 0) return "SQUAD COMPLETE" + Dot + "+" + DroneRewardPickup.MaxedDust.ToString("0.##") + " DUST";
        return DroneName(slot) + " JOINED" + Dot + DroneSquad.Name(mode) + " (" + ModeEffect(mode) + ")";
    }
}
