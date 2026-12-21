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
            case DroneType.Corona: return "A HEAT RING ROUND THE SHIP, RADIUS " + RosterAttacks.Radius(t, l).ToString("0.0") + (l >= DroneTypes.FromOld(3) ? ", DESTROYS SHOTS IN THE RING" : "");
            case DroneType.PrismRing: return RosterAttacks.Count(t, l) + (RosterAttacks.Count(t, l) == 1 ? " LASER TURNS" : " LASERS TURN") + " ROUND THE SHIP";
            case DroneType.Pinball: return RosterAttacks.Count(t, l) + (RosterAttacks.Count(t, l) == 1 ? " BALL BOUNCES" : " BALLS BOUNCE") + " OFF THE SCREEN EDGES";
            case DroneType.ArcWelder: return RosterAttacks.Count(t, l) + (RosterAttacks.Count(t, l) == 1 ? " PLASMA SWIPE" : " PLASMA SWIPES") + " A BEAT, REACH " + RosterAttacks.Radius(t, l).ToString("0.0");
            case DroneType.Plating: return "+" + Pct(Plating(l)) + "% CHANCE TO SHRUG OFF A HIT";
            case DroneType.Afterburner: return "THE SHIP'S STARTING SPEED IS +" + Pct(Afterburner(l)) + "% HIGHER";
            case DroneType.PhaseCoil: return "+" + PhaseSeconds(l).ToString("0.0") + " S INVULNERABLE AFTER A HIT OR A PAUSE";
            case DroneType.PauseCell: return "THE PAUSE ATTACK HITS ELITES AND BOSSES +" + Pct(PauseCell(l)) + "% HARDER";
            case DroneType.Tractor: return "PICKUPS ARE PULLED IN FROM +" + TractorReach(l).ToString("0.0") + " FARTHER";
            case DroneType.Amplifier: return "ALL DRONES HIT +" + Pct(Amplifier(l)) + "% HARDER";
        }
        var row = DroneTypes.Row(t);
        if (row.cls == DroneClass.Evolution) return EvolutionLine(t);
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
            case DroneType.SalvageFleet: return "3 SCAVENGERS FETCH, THROW, PAY DUST";
            case DroneType.Vanguard: return "ALL DRONES HIT HARDER, MARK TARGETS";
            case DroneType.Warhead: return "ONE HUGE WARHEAD, A HUGE BLAST";
            case DroneType.Pulsar: return "RINGS OF LIGHT TO THE SCREEN EDGE";
        }
        return "";
    }
}
