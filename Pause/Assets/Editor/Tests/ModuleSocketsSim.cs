using System.Collections.Generic;
using System.Text;
using UnityEngine;

// THE POWER CURVE of a run's picks, before / after module sockets (docs/dust-levelup.md): seeded runs take one card per level-up (the XP curve is
// untouched, so the n-th level-up comes at the same time) and the squad's power is read the way the game reads it for enemy scaling
// (PlayerPower.LevelsFor: active drones, their core levels, shot-atom levels + the hidden ones, the shared Rapid level). Two pilots: one who takes a
// RANDOM card and one who takes the RAREST card (a tie is random). The same file runs on the old build (modules were drones) and the new one.
//   Unity -batchmode -quit -projectPath Pause -executeMethod ModuleSocketsSim.Run
public static class ModuleSocketsSim
{
    public const int Runs = 400, Picks = 24;

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            foreach (bool rarest in new[] { false, true })
            {
                var power = new double[Picks + 1];
                var drones = new double[Picks + 1];
                var pieces = new double[Picks + 1];
                var evolved = new double[Picks + 1];
                var dust = new double[Picks + 1];
                var fire = new double[Picks + 1];
                for (int run = 0; run < Runs; run++)
                {
                    var rng = new System.Random(1000 + run);
                    System.Func<float> roll = () => (float)rng.NextDouble();
                    Begin();
                    for (int p = 1; p <= Picks; p++)
                    {
                        var cards = DronePickDeck.Deal(PickSource.LevelUp, roll);
                        int at = 0;
                        if (rarest) { for (int i = 1; i < cards.Length; i++) if (cards[i].rarity > cards[at].rarity) at = i; }
                        else at = Mathf.Min(cards.Length - 1, Mathf.FloorToInt(roll() * cards.Length));
                        var r = DronePickDeck.Apply(cards[at]);
                        if (cards[at].kind == PickKind.Dust) dust[p]++;
                        power[p] += Power();
                        drones[p] += DroneSquad.Slots;
                        pieces[p] += Pieces();
                        fire[p] += Firepower();
                        for (int s = 0; s < DroneSquad.Slots; s++) if (DroneTypes.IsEvolution(DroneBuild.TypeOf(s))) { evolved[p]++; break; }
                    }
                }
                var sb = new StringBuilder();
                sb.Append("[SIM] pilot=").Append(rarest ? "rarest" : "random").Append(" runs=").Append(Runs).Append("  pick: power (squad pieces, drones, runs with an evolution %) ");
                foreach (int p in new[] { 1, 2, 3, 4, 6, 8, 10, 12, 16, 20, 24 })
                    sb.Append(" | ").Append(p).Append(": ").Append((power[p] / Runs).ToString("0.0")).Append(" (").Append((pieces[p] / Runs).ToString("0.0")).Append(", ").Append((drones[p] / Runs).ToString("0.0")).Append(", ").Append((100.0 * evolved[p] / Runs).ToString("0")).Append("%)");
                sb.Append("  ||  FIREPOWER:");
                foreach (int p in new[] { 1, 2, 3, 4, 6, 8, 10, 12, 16, 20, 24 }) sb.Append(" | ").Append(p).Append(": ").Append((fire[p] / Runs).ToString("0.0"));
                Debug.Log(sb.ToString());
            }
        }
        finally
        {
            RunLevel.ForceForTests = false;
            ShotAtoms.BeginRun(3);
        }
        return 0;
    }

    static void Begin()
    {
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        ShotAtoms.BeginRun(3);
        ShotAtoms.OverchargeEvery = 0;
        DroneBuild.BeginRun();
        DroneSquad.LightStarterNow(ShipId.Starter);
        DroneBuild.Sync();
    }

    // The game's own power read (PlayerPower.Levels without the live-run gate).
    static float Power()
    {
        int active = 0, cores = 0, atoms = 0;
        for (int d = 0; d < DroneSquad.Slots; d++)
        {
            if (!DroneSquad.IsActive(d)) continue;
            active++;
            cores += DroneSquad.CoreLevel(d);
            for (int a = 0; a < ShotAtomTuning.PerDroneAtoms; a++) atoms += ShotAtoms.Level(d, (ShotAtom)a);
        }
        atoms += DroneBuild.HiddenPowerAtoms;
        return PlayerPower.LevelsFor(active, cores, atoms, 0, ShotAtoms.Level(ShotAtom.Rapid));
    }

    // A rough firepower of the squad (not the game's enemy-scaling read): every flying gun's shots a second x its fire rate x its volley (Twin's bullets)
    // x its crit and Amplifier damage, all x the squad's Rapid. The same read runs on both builds.
    static float Firepower()
    {
        float sum = 0f, rapid = 1f + ShotAtoms.RapidBonus();
        for (int d = 0; d < DroneSquad.Slots; d++)
        {
            if (!DroneSquad.IsActive(d) || !DroneWave2.IsGun(DroneBuild.ActiveType(d) == DroneType.None ? DroneType.Gunner : DroneBuild.ActiveType(d))) continue;
            float rate = 1f + DroneSquad.RateBonus(d);
            float bullets = Mathf.Max(1, ShotAtomTuning.TwinShots[Mathf.Clamp(ShotAtoms.Level(d, ShotAtom.Twin), 0, ShotAtomTuning.MaxLevel)]);
            float crit = 1f + (DroneTypes.CritDamage - 1f) * DroneBuild.CritChance(d);
            sum += rate * bullets * crit * DroneBuild.DamageScale(d);
        }
        return sum * rapid;
    }

    // Upgrades the squad owns, drones and modules alike (the old build: one per typed slot).
    static int Pieces()
    {
        int n = 0;
        for (int s = 0; s < DroneSquad.Slots; s++) if (DroneBuild.IsTyped(s)) n++;
        return n + ModulePieces();
    }

    static int ModulePieces()
    {
        int n = 0;
        for (int s = 0; s < DroneSquad.Slots; s++) n += DroneBuild.ModuleCount(s);   // (NEW build only: the old build has no sockets, a module is a typed slot)
        return n;
    }
}
