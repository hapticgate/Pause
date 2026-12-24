using UnityEngine;

// THE WORDS of the v3 roster (the card line, the ATLAS LOG effect): one line a level for the four new drones, the six new modules,
// the evolutions and the fusions. Everything else falls to DroneWave2Tuning.Line (the drones that were already in the game).
public static class RosterTexts
{
    static string Pct(float f) { return Mathf.RoundToInt(f * 100f).ToString(); }

    public static string Line(DroneType t, int level)
    {
        int l = Mathf.Clamp(level, 0, DroneTypes.MasteryLevel);
        switch (t)
        {
            case DroneType.Corona: return "A HEAT RING, RADIUS " + RosterAttacks.Radius(t, l).ToString("0.0") + (l >= DroneTypes.FromOld(3) ? ", KILLS SHOTS" : "");
            case DroneType.PrismRing: return RosterAttacks.Count(t, l) + (RosterAttacks.Count(t, l) == 1 ? " LASER TURNS" : " LASERS TURN") + " ROUND THE SHIP";
            case DroneType.Pinball: return RosterAttacks.Count(t, l) + (RosterAttacks.Count(t, l) == 1 ? " BALL BOUNCES" : " BALLS BOUNCE") + " OFF THE SCREEN EDGES";
            // (its line said "N PLASMA SWIPES A BEAT, REACH r": no code ever read either number. It is one saw line under the ship, as wide as its reach.)
            case DroneType.ArcWelder: return "A PLASMA SAW SWEEPS UNDER, WIDTH " + (RosterAttacks.Radius(t, l) * 2f).ToString("0.0");
            case DroneType.Plating: return "+" + Pct(Plating(l)) + "% CHANCE TO SHRUG OFF A HIT";
            case DroneType.Afterburner: return "+" + Pct(Afterburner(l)) + "% SPEED NOW, AND EACH WORLD START";
            case DroneType.PhaseCoil: return "+" + PhaseSeconds(l).ToString("0.0") + " S SAFE AFTER A HIT OR A PAUSE";
            case DroneType.PauseCell: return "PAUSE ATTACK HITS ELITES, BOSSES +" + Pct(PauseCell(l)) + "%";
            case DroneType.Tractor: return "DUST, PICKUPS DRAWN IN +" + TractorReach(l).ToString("0.0") + " FARTHER";
            case DroneType.Amplifier: return "ALL DRONES HIT +" + Pct(Amplifier(l)) + "% HARDER";
        }
        var row = DroneTypes.Row(t);
        if (row.cls == DroneClass.Evolution) return EvolutionLine(t, level);
        if (row.cls == DroneClass.Fusion) return row.effect;
        return DroneWave2Tuning.Line(t, l);
    }

    // ---- the six new modules' ladders (L1..L7) ----
    public static float Plating(int level) { return Mathf.Min(.5f, .06f * Mathf.Clamp(level, 0, 7)); }
    public static float Afterburner(int level) { return .05f * Mathf.Clamp(level, 0, 7); }
    public static float PhaseSeconds(int level) { return .12f * Mathf.Clamp(level, 0, 7); }
    public static float PauseCell(int level) { return .12f * Mathf.Clamp(level, 0, 7); }
    public static float TractorReach(int level) { return .35f * Mathf.Clamp(level, 0, 7); }
    // AMPLIFIER: +10% damage per level to every drone.
    public static float Amplifier(int level) { return .10f * Mathf.Clamp(level, 0, 7); }

    // AN EVOLUTION'S E2 AND E3 CARDS SAY WHAT THE LEVEL GIVES (they all read the E1 line before, whatever the level): against E1, the objects it
    // has now, its damage and its rate, straight from the ladder the attack runs on.
    public static string EvolutionLine(DroneType t, int level)
    {
        int e = Mathf.Clamp(level, 1, DroneTypes.EvoMaxLevel);
        if (e <= 1) return EvolutionLine(t);
        var spec = DroneTypes.Row(t).spec;
        if (t == DroneType.Deadeye) return "ITS BULLETS HIT +" + Pct(DroneBuild.DeadeyeEvoStep * (e - 1)) + "% HARDER";
        if (spec.kind == AtKind.None) return "HITS +" + Pct(DroneBuild.LegacyEvoStep * (e - 1)) + "% HARDER THAN AT E1";
        if (spec.kind == AtKind.Support) return "ALL DRONES HIT +" + Pct(spec.dmg * (1f + .35f * (e - 1))) + "% HARDER";
        var one = RosterAttacks.Scaled(t, 1); var now = RosterAttacks.Scaled(t, e);
        string s = "";
        // (a patrol saw and the one giant scythe are one blade whatever their count: no count on their card)
        if (now.count != one.count && !(spec.kind == AtKind.Blade && (spec.pattern == 2 || spec.pattern == 4)))
        {
            int n = spec.kind == AtKind.Blade && spec.pattern == 3 ? now.count * 3 : now.count;
            s = n + " " + ModuleFit.Noun(ModuleFit.ShapeOf(t), n != 1) + ", ";
        }
        int dmg = Mathf.RoundToInt((now.dmg / Mathf.Max(.0001f, one.dmg) - 1f) * 100f);
        int rate = Mathf.RoundToInt((one.every / Mathf.Max(.0001f, now.every) - 1f) * 100f);
        if (dmg > 0) s += "DAMAGE +" + dmg + "%, ";
        return s + "RATE +" + rate + "%";
    }

    public static string EvolutionLine(DroneType t)
    {
        switch (t)
        {
            case DroneType.BuzzsawHalo: return "BLADES FLY OUT, BOUNCE, COME HOME";
            case DroneType.Spectrum: return "4 PRISMS FAN OUT TURNING BEAMS";
            case DroneType.PlasmaMantle: return "A PLASMA SHELL THAT ARCS";
            case DroneType.StormFront: return "A STORM FRONT CHAINS LIGHTNING";
            case DroneType.Hyperball: return "3 BALLS SPEED UP, SHOCK EVERY BOUNCE";
            case DroneType.PlasmaScythe: return "ONE GIANT PLASMA SCYTHE";
            case DroneType.GatlingWing: return "BOTH WINGS BECOME GATLINGS";
            case DroneType.Deadeye: return "FIRST SHOT AT EACH NEW TARGET CRITS";
            case DroneType.Railgun: return "A FULL-SCREEN PIERCING BEAM";
            case DroneType.ClusterSwarm: return "MISSILES BURST INTO SEEKERS";
            case DroneType.SolarFlare: return "A HUGE FIREBALL, A 6 S POOL";
            case DroneType.AbsoluteZero: return "A WAVE OF COLD FREEZES THE SCREEN";
            case DroneType.EventHorizon: return "A BLACK HOLE THAT PAYS STAR DUST";
            case DroneType.DemolitionField: return "A DENSE FIELD OF MINES AHEAD";
            case DroneType.FlakCurtain: return "A WALL OF FLAK BEHIND THE SHIP";
            case DroneType.Fortress: return "A BASTION TURRET WHERE YOU PAUSE";
            case DroneType.SalvageFleet: return "FETCH, THROW, PAY DUST; NEAR-SCREEN PULL";
            case DroneType.Vanguard: return "ALL DRONES HIT HARDER, MARK TARGETS";
            case DroneType.Warhead: return "ONE HUGE WARHEAD, A HUGE BLAST";
            case DroneType.Pulsar: return "RINGS OF LIGHT TO THE SCREEN EDGE";
        }
        return "";
    }
}
