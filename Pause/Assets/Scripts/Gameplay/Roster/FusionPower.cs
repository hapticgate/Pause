using UnityEngine;

// A FUSION IS STRONGER THAN THE DRONES IT WAS MADE FROM, AND AN EVOLUTION THAN THE DRONE IT CAME FROM WITH ITS MODULES
// (user, 2026-12-25: "fusions should not be weaker, they should feel more powerful than the drone standalone").
//
// THE MEASURE. Every drone, evolution and fusion was FLOWN on the real attack code in two arenas (FusionArena, an editor tool: 20 s
// against one big target above the ship, and 20 s in a crowd of eight) and the damage a second it landed is the table FusionCalibData.
// The audit's paper model said 93 of 100 fusions were under their stronger parent; it ignored area, aim and what a hit gate does, so
// the table replaces it. What a drone's MODULES add on top is a small model (ModMul: TWIN's objects, CRIT, the on-hit extras).
//
// AT THE MERGE (DroneBuild.FuseLegendary) the fusion gets one BOOST, fixed for the run:
//   * on the job it is built for (CrowdJob: single target or a crowd) it lands Target (x1.4 on the table; about x1.25 and never under x1.15 as flown) what its STRONGER parent landed as that
//     parent stood, with its level and its modules; a fusion that was already above that keeps what it has (a boost never weakens one). Nothing is RAISED
//     past Top (x1.6): no fusion is the only sensible pick, and fusing also frees a berth, so it is never the sum of both parents
//   * on the other job it does not lose to that parent, where that fits under Top
// and from there it GROWS WITH ITS OWN LEVELS, F1..F3 (LevelDamage, LevelBeat a level).
// WHEN A DRONE EVOLVES (DroneBuild.Fuse) the evolution is held to EvolutionFloor (x1.15) of what the drone landed with its modules: a
// gun with TWIN L4+ used to lose damage on becoming a non-gun. The floor is a floor: it fades as the evolution's own levels pass it.
//
// HOW A BOOST SHOWS (RosterAttacks.LiveFor): for an attack on a beat (a volley, a beam, a ring, lightning, pods, a turret) first as FASTER
// BEATS, up to BeatCap, the rest as harder hits; a big rest also as bigger shots and balls. No object is added, so no pool grows.
public static class FusionPower
{
    // (Target and EvolutionTarget are what the boost AIMS at on the table; flown, a merged drone lands a little either side of it -- a slow
    //  beat fits a whole number of times into a flight, TWIN's extra shots do not all find the target -- so both sit above the floors they keep)
    public const float Target = 1.4f, Floor = 1.15f, Top = 1.6f, EvolutionTarget = 1.4f, EvolutionFloor = 1.15f;
    public const float BeatCap = 1.5f, SizeCap = 1.15f, ModuleMargin = 1.15f;
    // PER FUSION, NOT ONE SHARED BOOST: after the table sets the boost, each fusion is FLOWN merged from its two E3 parents, with empty and
    // with full sockets, and trimmed until it lands Aim x its stronger parent (FusionTrimData, written by the same calibrator). A fusion
    // that is above the aim by itself keeps what it has, up to NaturalTop (THUNDERBLADE was x2.6). An evolution of a gun is trimmed the
    // same way to EvolutionAim x the gun with its Twin.
    public const float Aim = 1.4f, NaturalTop = 2f, EvolutionAim = 1.5f, TrimLow = .1f, TrimHigh = 8f;

    // Full sockets as the calibrator and the tests fly them: TWIN and CRIT at L7, each where it acts.
    public static ModuleFit.Mods FullMods(DroneType t)
    {
        var shape = ModuleFit.ShapeOf(t);
        var m = new ModuleFit.Mods { shape = shape, size = 1f };
        if (ModuleFit.Acts(shape, DroneType.Twin)) { m.twin = DroneTypes.MaxLevel; if (shape != FitShape.Gun) { m.extra = ModuleFit.Extras(m.twin); m.share = ModuleFit.ExtraShare(m.twin); } }
        if (ModuleFit.Acts(shape, DroneType.Crit)) { m.crit = DroneTypes.MaxLevel; m.critChance = DroneTypes.CritChance[DroneTypes.MaxLevel]; }
        return m;
    }

    // The trim of a fusion whose stronger parent's modules multiply its damage by parentMods (1: empty sockets; the full-socket value: full).
    public static float Trim(DroneType fusion, DroneType parent, int parentLevel, float parentMods, bool crowd)
    {
        int i = (int)fusion;
        if (i <= 0 || i >= FusionTrimData.Plain.Length) return 1f;
        float full = ModMul(parent, parentLevel, FullMods(parent), crowd);
        float w = full > 1.001f ? Mathf.Clamp01((parentMods - 1f) / (full - 1f)) : 0f;
        float trim = Mathf.Lerp(FusionTrimData.Plain[i], FusionTrimData.Full[i], w);
        return trim > 0f ? trim : 1f;
    }
    // ON A BOSS EVERY DRONE HAS ITS OWN TRIM (2026-12-25). A roster attack takes RosterAttacks.BossWeight on a boss, but what one drone lands
    // there is anything from nothing to a hundred times another's: a ring round the ship reaches a boss only up close, a volley up the
    // lane always. So each is FLOWN alone against the world-1 boss (BossFightTimeTest.SoloRate: the pilot up close, weaving) and its
    // boss hits are trimmed so it is worth BossGuns plain guns there (a gun takes a heart off a boss every 5 s):
    //   a drone        L1 x1.0   L4 x1.3   L7 x1.6      (the levels between: a straight line; a gun below L7 is half an L7 gun there)
    //   an evolution   E1 x1.7   E2 x1.85  E3 x2.0
    //   a fusion       BossAim x its stronger E3 parent, never under BossFloor x it, at most BossTop guns
    // Growth with level is there, and gentler than off a boss (where an E3 lands 2 to 4 times its E1). Only the roster part is trimmed:
    // a drone that is a gun keeps its bullets as they are. FusionTrimData.BossLow / BossMid / BossHigh / Boss, written by
    // FusionCalibrate.Boss; BossFightTimeTest holds the ladder.
    public static readonly float[] BossDroneGuns = { 1f, 1.3f, 1.6f }, BossEvolutionGuns = { 1.7f, 1.85f, 2f };
    // A CLOSE-RANGE DRONE'S LASH AT A BOSS (RosterAttacks.BossReach) has its own trim, so that from the pilot's usual row it lands BossRowShare
    // of its rung and up close (the lash is x RosterAttacks.ReachClose there, and its own ring or blade lands too) the whole rung.
    public const float BossRowShare = .65f;
    public static float BossReachTrim(DroneType t, int level)
    {
        int i = (int)t;
        if (i <= 0 || i >= FusionTrimData.ReachLow.Length || DroneTypes.IsFusion(t)) return 1f;
        return Rung(FusionTrimData.ReachLow[i], FusionTrimData.ReachMid[i], FusionTrimData.ReachHigh[i], t, level);
    }
    static float Rung(float low, float mid, float high, DroneType t, int level)
    {
        float trim;
        if (DroneTypes.IsEvolution(t)) trim = level <= 1 ? low : level == 2 ? mid : high;
        else if (level <= BossMidLevel) trim = Mathf.Lerp(low, mid, Mathf.InverseLerp(1f, BossMidLevel, level));
        else trim = Mathf.Lerp(mid, high, Mathf.InverseLerp(BossMidLevel, DroneTypes.MaxLevel, level));
        return trim > 0f ? trim : 1f;
    }
    public const float BossAim = 1.25f, BossLow = 1.2f, BossHigh = 1.8f, BossTop = 2.5f, BossFloor = 1.1f, BossTrimLow = .002f, BossTrimHigh = 200f;
    public const int BossMidLevel = 4;
    public static float BossTrim(DroneType t, int level)
    {
        int i = (int)t;
        if (i <= 0 || i >= FusionTrimData.Boss.Length) return 1f;
        if (DroneTypes.IsFusion(t)) return FusionTrimData.Boss[i] > 0f ? FusionTrimData.Boss[i] : 1f;
        return Rung(FusionTrimData.BossLow[i], FusionTrimData.BossMid[i], FusionTrimData.BossHigh[i], t, level);
    }
    // the trim that brings a drone to `guns` plain guns: its bullets (gunRate) stay, its roster hits (rosterRate, flown untrimmed) are scaled
    public static float BossTrimFor(float guns, float gun, float gunRate, float rosterRate)
    {
        if (rosterRate <= 1e-5f) return 1f;
        return Mathf.Clamp((guns * gun - gunRate) / rosterRate, BossTrimLow, BossTrimHigh);
    }
    // what a fusion should land on a boss, from what it lands (rate), what its stronger parent lands alone (parent) and what a gun does
    public static float BossWant(float rate, float parent, float gun)
    {
        float want = parent > 0f ? BossAim * parent : rate;
        // (never under its parent: a fusion of DEADEYE, a gun that crits and lands 2.8 plain guns' worth on a boss, is above BossTop)
        return Mathf.Max(Mathf.Min(want, BossTop * gun), parent > 0f ? BossFloor * parent : 0f);
    }

    public static float EvolutionTrim(DroneType evolution)
    {
        int i = (int)evolution;
        return i > 0 && i < FusionTrimData.Evolution.Length && FusionTrimData.Evolution[i] > 0f ? FusionTrimData.Evolution[i] : 1f;
    }
    public const int MaxLevel = 3;                       // a fusion levels F1..F3
    public const float LevelDamage = .12f, LevelBeat = .06f;
    // SUPPORT AND CONTROL FUSIONS ARE STRONGER IN WHAT THEY DO: a support fusion's squad bonus is at least this x the bonus of the support
    // it was made from; a fusion's freeze lasts this x as long and its burn and tug are one step stronger; a fusion made from a PULSAR keeps
    // the Pulsar's shield (a ring from the ship that clears enemy shots), this x as wide.
    public const float SupportGain = 1.25f, ControlGain = 1.25f, ShieldEvery = 2.3f, ShieldRadius = 2.2f;

    // x a fusion's damage and beat at its level (F1 = 1).
    public static float LevelMul(int level)
    {
        int f = Mathf.Clamp(level, 1, MaxLevel) - 1;
        return (1f + LevelDamage * f) / (1f - LevelBeat * f);
    }

    // Is the type built for a crowd (true) or for one target (false)?
    public static bool CrowdJob(DroneType t)
    {
        switch (ModuleFit.ShapeOf(t))
        {
            case FitShape.Gun: case FitShape.Lance: case FitShape.Shot: case FitShape.Homing: case FitShape.Summon: case FitShape.Turret: case FitShape.Beam: case FitShape.Beat: case FitShape.Mark:
                return false;
        }
        return true;
    }

    // THE MEASURED TABLE: damage a second a drone of this type lands at this level with no module, on one big target or in a crowd of eight.
    // A drone is measured at L7 (it evolves there), an evolution at E1 and E3 (E2 is between), a fusion at F1.
    // WHERE A DRONE FLIES CHANGES WHAT IT LANDS (a gatling on the nose puts every shot up the lane, one on the wing does not), so each was
    // flown on both: a PARENT is taken at the better of the two (low false: what it could be landing), a merged drone's OWN measure at
    // the worse (low true), so the boost holds wherever the two end up.
    public static float Base(DroneType t, int level, bool crowd, bool low = false)
    {
        int i = (int)t;
        if (i <= 0 || i >= FusionCalibData.Single.Length) return 0f;
        float top = low ? (crowd ? FusionCalibData.CrowdLow[i] : FusionCalibData.SingleLow[i]) : (crowd ? FusionCalibData.Crowd[i] : FusionCalibData.Single[i]);
        switch (DroneTypes.ClassOf(t))
        {
            case DroneClass.Evolution:
            {
                float first = low ? (crowd ? FusionCalibData.CrowdE1Low[i] : FusionCalibData.SingleE1Low[i]) : (crowd ? FusionCalibData.CrowdE1[i] : FusionCalibData.SingleE1[i]);
                int e = Mathf.Clamp(level, 1, DroneTypes.EvoMaxLevel);
                return e >= DroneTypes.EvoMaxLevel ? top : e <= 1 ? first : Mathf.Sqrt(Mathf.Max(0f, first * top));
            }
            case DroneClass.Fusion: return top * LevelMul(level);
        }
        return top;
    }

    // How many objects a drone's beat has (what TWIN's extras are added to).
    public static int Objects(DroneType t, int level)
    {
        switch (ModuleFit.ShapeOf(t))
        {
            case FitShape.Pod: return DroneWave2Tuning.PodMissiles[DroneTypes.MaxLevel];
            case FitShape.Saw: return DroneWave2Tuning.BladeCount[DroneTypes.MaxLevel];
            case FitShape.Halo: return 2;
            case FitShape.Mines: return DroneWave2Tuning.MinesPerTurn[DroneTypes.MaxLevel];
            case FitShape.Ball: case FitShape.Shot: case FitShape.Homing: case FitShape.Lob: case FitShape.Summon: case FitShape.Turret:
            {
                var L = RosterAttacks.Scaled(t, level);
                return Mathf.Max(1, L.s.kind == AtKind.Volley && L.s.pattern == 4 ? L.count * 3 : L.count);
            }
            case FitShape.Arms:
            {
                var L = RosterAttacks.Scaled(t, level);
                return Mathf.Max(1, L.s.pattern == 3 ? L.count * 3 : L.s.pattern == 4 ? 1 : L.count);
            }
        }
        return 1;
    }

    // WHAT A DRONE'S OWN MODULES MULTIPLY ITS DAMAGE BY (the squad's modules -- RAPID, OVERCLOCK, AMPLIFIER, ECHO -- lift parent and
    // child alike and are left out). A model, on top of the measured table: TWIN's objects, CRIT's share of triple hits, and in a crowd
    // the on-hit extras, a shot that passes through, a bigger blast.
    public static float ModMul(DroneType t, int level, ModuleFit.Mods m, bool crowd)
    {
        var shape = ModuleFit.ShapeOf(t);
        float mul = 1f;
        if (shape == FitShape.Gun)
        {
            int tw = Mathf.Clamp(m.twin, 0, DroneTypes.MaxLevel);
            mul *= ShotAtomTuning.TwinShots[tw] * ShotAtomTuning.TwinDamage[tw];
            if (crowd)
            {
                int sp = Mathf.Clamp(m.split, 0, DroneTypes.MaxLevel), ar = Mathf.Clamp(m.arc, 0, DroneTypes.MaxLevel);
                mul *= 1f + .5f * ShotAtomTuning.SplitShards[sp] * ShotAtomTuning.SplitDamage[sp];
                mul *= 1f + .5f * ShotAtomTuning.ArcJumps[ar] * ShotAtomTuning.ArcDamage[ar];
                mul *= 1f + .2f * Mathf.Min(m.pierce, 5);
            }
        }
        else
        {
            int n = Objects(t, level);
            mul *= (n + ModuleFit.Extras(m.twin) * ModuleFit.ExtraShare(m.twin)) / n;
            if (crowd)
            {
                mul *= 1f + .5f * ModuleFit.SplitShards(m.split) * ModuleFit.SplitShare(m.split);
                if (shape != FitShape.Coil) mul *= 1f + .5f * ModuleFit.ArcJumps(m.arc) * ModuleFit.ArcShare(m.arc);
                else mul *= 1f + .1f * ModuleFit.ArcJumps(m.arc);
                mul *= 1f + .2f * Mathf.Min(m.pierce, 5);
                if (shape == FitShape.Saw) mul *= 1f + .5f * ModuleFit.Extras(m.ricochet) * ModuleFit.ExtraShare(m.ricochet);
                mul *= Mathf.Max(1f, m.size);
            }
        }
        if (m.critChance > 0f) mul *= 1f + (DroneTypes.CritDamage - 1f) * m.critChance;
        return mul;
    }

    // THE FUSION'S BOOST: its own power (fusion*) against its stronger parent's (parent*), each on one target and in a crowd.
    public static float FusionBoost(bool crowdJob, float fusionSingle, float fusionCrowd, float parentSingle, float parentCrowd)
    {
        float job = crowdJob ? fusionCrowd : fusionSingle, parentJob = crowdJob ? parentCrowd : parentSingle;
        float other = crowdJob ? fusionSingle : fusionCrowd, parentOther = crowdJob ? parentSingle : parentCrowd;
        // (a job the fusion cannot do in the arena -- a wall of flak behind the ship has no single target above it -- is judged on the other)
        if (job <= 1e-4f || parentJob <= 1e-4f) { job = other; parentJob = parentOther; other = 0f; parentOther = 0f; }
        if (job <= 1e-4f || parentJob <= 1e-4f) return 1f;
        float low = Target * parentJob / job, high = Top * parentJob / job;
        float boost = Mathf.Max(1f, low);                              // at least the target; what it already has, it keeps (a boost never weakens) ...
        if (other > 1e-4f && parentOther > 1e-4f) boost = Mathf.Max(boost, Mathf.Min(parentOther / other, high));   // ... and no loss on the other job, as far as the top allows
        return boost;
    }

    // THE EVOLUTION'S FLOOR, as a boost at its level: target is EvolutionFloor x what the drone landed; power is what the evolution lands
    // at this level with the modules it kept. Never under 1: once its own levels pass the floor, the floor is gone.
    public static float EvolutionBoost(float target, float power) { return power > 1e-4f && target > 1e-4f ? Mathf.Max(1f, target / power) : 1f; }

    // How a boost is split: x the beat (faster), x the damage (harder), x the size (bigger).
    // (beats: whether this attack's damage follows its beat. A spiral or ring volley aims by its beat count, a mine field is capped by the
    //  mines standing, a patrol saw and a support's strike have their own pace: those take the whole boost as harder hits.)
    public static void Split(float boost, float every, bool beats, out float faster, out float harder, out float bigger)
    {
        faster = 1f; harder = boost; bigger = 1f;
        if (boost <= 1f) return;
        if (beats)
        {
            faster = Mathf.Min(boost, BeatCap);
            if (every > 0f) faster = Mathf.Min(faster, Mathf.Max(1f, every / ModuleFit.MinPeriod));
        }
        harder = boost / faster;
        bigger = Mathf.Clamp(Mathf.Pow(harder, .1f), 1f, SizeCap);
    }
    public static bool BeatsCount(AtSpec s)
    {
        switch (s.kind)
        {
            case AtKind.Aura: case AtKind.Pulse: case AtKind.Chain: case AtKind.Summon: case AtKind.Turret: return true;
            case AtKind.Volley: return s.pattern != 4 && s.pattern != 5;
            case AtKind.Beam: return s.pattern != 2;
        }
        return false;   // (a ball, a blade, a field, a lattice, a mine, a support's strike: the whole boost is harder hits)
    }
    // Does a big boost also show as a bigger object? Shots and balls: yes. A field, a ring or a blade that grew would reach enemies it
    // did not reach before, which is more than the boost says.
    public static bool Grows(AtSpec s) { return s.kind == AtKind.Volley || s.kind == AtKind.Summon || s.kind == AtKind.Turret || s.kind == AtKind.Ball; }

    // The line of a fusion card: what the pilot gains, in the fusion's own measure. ratio: x its stronger parent as it stands now.
    public static string Gain(float ratio, DroneType parent)
    {
        return "HITS x" + ratio.ToString("0.0#") + " YOUR " + DroneTypes.Name(parent);
    }
}
