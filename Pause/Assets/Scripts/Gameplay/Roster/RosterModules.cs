using UnityEngine;

// THE SIX NEW MODULES' EFFECTS (docs/roster-v3.md), read by the systems they touch. A module counts while its chip is flying in the squad.
//   PLATING      a hit is shrugged off with a chance (the heart is kept, a short breath of i-frames follows)
//   AFTERBURNER  the speed is higher at once (SpeedRamp.AfterburnerStep eases the step in) and every world starts higher
//   PHASE COIL   longer i-frames after a lost heart and after a pause jump
//   PAUSE CELL   the pause attack (the blink) hits elites and bosses harder (it has no recharge in the game: the cell strengthens it)
//   TRACTOR      pickups near the ship are drawn in (RosterAttacks)
//   AMPLIFIER    every drone hits +10% a level (DroneBuild.DamageScale)
public static class RosterModules
{
    static int Lv(DroneType m) { return RunLevel.Active ? DroneBuild.ActiveLevel(m) : 0; }

    public static float PlatingChance { get { return RosterTexts.Plating(Lv(DroneType.Plating)); } }
    public static float AfterburnerBonus { get { return RosterTexts.Afterburner(Lv(DroneType.Afterburner)); } }
    public static float PhaseSeconds { get { return RosterTexts.PhaseSeconds(Lv(DroneType.PhaseCoil)); } }
    public static float PauseCellBonus { get { return RosterTexts.PauseCell(Lv(DroneType.PauseCell)); } }
    public static float TractorReach { get { return RosterTexts.TractorReach(Lv(DroneType.Tractor)); } }

    // the chip's roll: true = this hit is shrugged off
    public static bool PlatingShrugs()
    {
        float p = PlatingChance;
        return p > 0f && Random.value < p;
    }
}
