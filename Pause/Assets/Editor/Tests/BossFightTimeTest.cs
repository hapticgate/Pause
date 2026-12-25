using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

// "Can each ship kill a boss before it runs away?". A WHOLE boss fight per ship, against the REAL
// BossEncounter (its hearts, shell, hit rules and 105 s escape clock, BossConfig.EscapeSeconds), stepped frame by frame
// in edit mode, with a realistic mid-game loadout:
//   * weapon level MidLevel (two hull colours bought), so the ultimate's shape and charge time are that level's;
//   * the ultimate on its REAL charge (ShipPowerController: a 30-60 s roll x the ship's cooldown scale), starting half
//     charged (the charge carries in from the world before), plus the fight's two free-shot atoms (BossFreeShotAtoms,
//     ~30% and ~65% of the fight) caught;
//   * the drone squad that level unlocks (DroneSquad.UnlockedAtLevel), its starting slot armed with the starter's
//     AIMED core and no shot atoms (plain bullets): the shared gun every ship has;
//   * the pilot keeps under the boss (follows its x at PilotSpeed) on the usual row, and climbs to EngageGap under it
//     while its ultimate is coming (EngageLead), running or a free shot is waiting: a short-reach ultimate (Blowtorch,
//     Ion Laser) is used ON the boss, as a player would.
// Not modelled (so the numbers are a floor): secret powers, rams, capacitor / dust cuts to the charge, recruited
// drones and shot atoms, ordinary enemies to lift or bounce off.
//
// Each fight's boss damage is split by source (the ultimate and its free shots, the drones, anything else such as
// friendly fire) by stepping each system on its own and reading ShipAttackHits.BossDamageDealt.
//
// What it found : the drones are the same for every ship (one aimed drone lands ~3 of its ~21 shots on the
// boss; the rest go at the boss's shots), so the ultimate decides the fight, and on this loadout most ships do NOT
// kill the world-1 boss in time (shared damage alone leaves it ~10 of 13 hearts). The kill is therefore reported, not
// held. Held (gate): every fight runs, and every ultimate takes at least UltimateFloorHearts off the world-1 boss in
// the fight, except the two the fight shows light at this level that the boss floor (UltimateAudit.BossFloorPerMinute,
// audited at the top level) does not cover: FightGaps. The slow section adds a later world's boss and the
// ultimate-only / drones-only fights, prints the table, and holds the drones identical for every ship.
public static class BossFightTimeTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BFT] PASS  " : "[BFT] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    public const int MidLevel = 2;
    // Report() only: the weapon level and the squad a fight is flown with (null squad: the MidLevel one below).
    static int level = MidLevel;
    static System.Action squad;
    static float capSeconds;   // (the solo measures: a fight stops here; 0: the usual 200 s or the fight's own length)
    static bool hug;           // (the solo measures: the pilot stays up close under the boss, where a ring, a blade or a field round the ship reaches it)
    public const float HugGap = 1.7f, HugWeave = 1.3f;   // ... this far under its centre (its body reaches 1.05 from it), weaving this far to each side
    public const float PilotSpeed = 5f;          // world units a second the pilot slides to stay under the boss
    public const float PilotRow = -.6f;          // share of the view's half height (the usual row)
    public const float EngageGap = 3.5f;         // ... and how far under the boss it climbs to use its ultimate (world units)
    public const float EngageLead = 2.5f;        // seconds of charge left when it starts the climb
    public static readonly float[] FreeShotAt = { .30f, .65f };   // BossFreeShotAtoms.Shares, caught
    // The ultimate's own share of a 105 s world-1 fight, at least (hearts), at MidLevel: the boss floor (~4 a minute at the top
    // level) leaves every raised ship well over it.
    public const float UltimateFloorHearts = 2.5f;
    // Light in the fight at MidLevel but above the audited floor: the Gold Warden (its sentries
    // spend their bolts on the boss's shots; it is never to be nerfed or loosened) and the Turtle
    // (its disc's bounces rarely come back to the boss). They must still land something.
    public static readonly int[] FightGaps = { 7, 15 };

    public enum Mode { Full, UltimateOnly, DronesOnly }

    public struct Result
    {
        public int ship, world, hearts, firings;
        public bool killed;
        public float seconds, ult, drones, other, left, pool;
        public string perFiring;
        public int droneShots;
    }

    public static int Execute()
    {
        fails = 0;
        int kills = 0;
        using var sandbox = new TestHarness.Sandbox();
        var sb = new StringBuilder("\n[BFT] ship | world-1 boss (" + BossConfig.HeartsAt(0, 0) + " hearts): kill time or hearts left | ult / drones / other hearts | ult firings\n");
        try
        {
            foreach (int id in ShipId.All)
            {
                var r = Fight(id, 0, Mode.Full);
                sb.AppendLine("[BFT] " + Row(r));
                if (r.killed) kills++;
                if (System.Array.IndexOf(FightGaps, id) >= 0)
                    Check(id + " " + ShipId.NameOf(id) + ": its ultimate lands on the boss in the fight (" + r.ult.ToString("0.00") + " hearts; a known gap, FightGaps)", r.ult > 0f);
                else
                    Check(id + " " + ShipId.NameOf(id) + ": its ultimate pulls its weight in the fight (" + r.ult.ToString("0.00") + " hearts, at least " +
                          UltimateFloorHearts + ")", r.ult >= UltimateFloorHearts - 1e-3f);
            }
            Debug.Log(sb.ToString());
            Debug.Log("[BFT] " + kills + " of 16 ships kill the world-1 boss before it escapes on this loadout (reported, not held)");
            RosterGuard();
            if (TestHarness.Slow("BossFightTimeTest: later world, ultimate-only and drones-only fights")) Matrix();
        }
        finally
        {
            PauseClock.StepOverride = null;
            PauseClock.FrameOverride = null;
            PauseClock.Reset();
            BossEncounter.ResetRun();
            AttackPool.StopAll();
            FloatieBullets.ReleaseAll();
            EnemyShove.Clear();
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
            Time.timeScale = 1f;
        }
        Debug.Log("[BFT] failures: " + fails);
        return fails;
    }

    static string Outcome(Result r)
    {
        return r.killed ? "killed in " + r.seconds.ToString("0.0") + " s" : "escaped with " + r.left.ToString("0.00") + " of " + r.hearts + " hearts left";
    }

    static string Row(Result r)
    {
        return r.ship + " " + ShipId.NameOf(r.ship) + " | " + Outcome(r) + " | " + r.ult.ToString("0.00") + " / " + r.drones.ToString("0.00") + " / " +
               r.other.ToString("0.00") + " | " + r.firings + " (" + r.perFiring + ")";
    }

    // Every ship, the world-1 and the last world's boss, full / ultimate only / drones only.
    static void Matrix()
    {
        int late = WorldManager.LastLiveWorld;
        var sb = new StringBuilder("\n[BFT] matrix | world | full: outcome (ult / drones / other) | ultimate only: outcome (ult) | drones only: outcome (drones)\n");
        float droneMin = float.MaxValue, droneMax = 0f;
        foreach (int w in new[] { 0, late })
            foreach (int id in ShipId.All)
            {
                var full = Fight(id, w, Mode.Full);
                var ult = Fight(id, w, Mode.UltimateOnly);
                var dr = Fight(id, w, Mode.DronesOnly);
                if (w == 0) { droneMin = Mathf.Min(droneMin, dr.drones); droneMax = Mathf.Max(droneMax, dr.drones); }
                sb.AppendLine("[BFT] " + id + " " + ShipId.NameOf(id) + " | " + w + " (" + full.hearts + ") | " + Outcome(full) + " (" + full.ult.ToString("0.00") + " / " +
                              full.drones.ToString("0.00") + " / " + full.other.ToString("0.00") + ") | " + Outcome(ult) + " (" + ult.ult.ToString("0.00") + ", " +
                              ult.firings + " firings) | " + Outcome(dr) + " (" + dr.drones.ToString("0.00") + " from " + dr.droneShots + " shots)");
            }
        Debug.Log(sb.ToString());
        Check("the drones are the same for every ship: alone they take " + droneMin.ToString("0.00") + " .. " + droneMax.ToString("0.00") +
              " hearts off the world-1 boss", droneMax - droneMin < .01f);
    }

    // ---- time to kill, every world (a report, not a test) ----------------------
    //   scripts/unity-batch.sh -projectPath <repo>/Pause -executeMethod BossFightTimeTest.Report     (lines tagged [BFTR] in the log)
    // Time each boss takes to die with the escape clock out of the way (ReportCap s), at a flat x2 (before Dec 24) and at
    // BossConfig.WorldHealthScale: median of six ships, and how many of the six would have killed it before it escapes.
    // THE SQUADS are built by the game's own cards (Upgrades), as many upgrades as a run of that quality has had by the boss of world w
    // (0 based): about 2.4 level-up picks, 1.5 elite chest gifts and 3.4 vault items a world, the vault of a boss paid after its fight.
    //   weak      1 + 3.5 w upgrades, each card at random, weapon level 0
    //   average   4 + 7 w,           each card at random, weapon level MidLevel
    //   strong    6 + 9 w,           fusions, evolutions and recruits first, weapon level max
    // Modules, evolutions and fusions therefore count as dealt. Not modelled (the times are a floor for a real player): the pause
    // blink's share of the boss (PauseAttackTuning.BossShare), secret powers, Exhale (at most one early shot per drone per pause,
    // under 2% of a squad's fire), rams and shot-atom pickups.
    public const float ReportCap = 600f;
    static readonly float[] UpgradeBase = { 1f, 4f, 6f }, UpgradePerWorld = { 3.5f, 7f, 9f };
    public static int UpgradesAt(int quality, int world) { return Mathf.RoundToInt(UpgradeBase[quality] + UpgradePerWorld[quality] * world); }

    public static void Report()
    {
        int[] ships = { 0, 3, 6, 9, 12, 15 };
        string[] names = { "weak", "average", "strong" };
        int[] weapon = { 0, MidLevel, ShipWeaponUpgrades.MaxLevel };
        var table = new StringBuilder("\n[BFTR] world squad | x2: median s (of 6 killed before " + BossConfig.EscapeSeconds + " s) | WorldHealthScale: the same\n");
        float powerWas = EnemyHp.PowerOverride;
        bool runLevelWas = RunLevel.ForceForTests, wave2Was = DroneWave2.ForceForTests;
        using (new TestHarness.Sandbox())
        {
            try
            {
                // THE ROSTER IS LIVE (2026-12-25): the sandbox pins the dust level-ups off, and with them every typed drone, evolution and
                // fusion; this report then measured plain guns and the ultimate only, whatever the cards had dealt.
                RunLevel.ForceForTests = true; DroneWave2.ForceForTests = true;
                WorldManager.SpireEnabled = true;
                BossConfig.FightSeconds = ReportCap;
                for (int w = 0; w < WorldManager.LiveWorldCount; w++)
                for (int q = 0; q < names.Length; q++)
                {
                    var line = new StringBuilder("[BFTR] " + w + " " + WorldManager.Worlds[w].displayName + " " + names[q]);
                    foreach (float? scale in new float?[] { 2f, null })
                    {
                        var times = new float[ships.Length];
                        int inTime = 0, hearts = 0;
                        for (int i = 0; i < ships.Length; i++)
                        {
                            BossConfig.HealthScaleOverride = scale;
                            EnemyHp.PowerOverride = -1f;   // (the boss reads the squad actually flown)
                            level = weapon[q];
                            int ship = ships[i], upgrades = UpgradesAt(q, w), seed = 100 * w + ship, quality = q;
                            squad = () => Upgrades(ship, upgrades, seed, quality == 2);
                            var r = Fight(ships[i], w, Mode.Full);
                            times[i] = r.killed ? r.seconds : ReportCap;
                            if (times[i] <= BossConfig.EscapeSeconds) inTime++;
                            hearts = r.hearts;
                        }
                        System.Array.Sort(times);
                        float median = (times[2] + times[3]) * .5f;
                        line.Append(" | " + (scale ?? BossConfig.HealthScale(w)) + "x " + hearts + " hearts: " + median.ToString("0") + (median >= ReportCap ? "+" : "") + " s (" + inTime + "/6)");
                    }
                    Debug.Log(line.ToString());
                    table.AppendLine(line.ToString());
                }
            }
            finally
            {
                RunLevel.ForceForTests = runLevelWas; DroneWave2.ForceForTests = wave2Was;
                BossConfig.FightSeconds = BossConfig.EscapeSeconds;
                EnemyHp.PowerOverride = powerWas;
                level = MidLevel;
                squad = null;
            }
        }
        Debug.Log(table.ToString());
        TestHarness.Exit(0);
    }

    // ---- one drone against a real boss ----------------------------------------
    // What ONE drone takes off the world-1 boss a second, drones only (no ultimate), the roster live: the drone alone on the ship's own
    // berth; a fusion made by the real merge from its two E3 evolutions (they stay beside it: its own slot's damage is read from the
    // drones' meter). pool: the boss's whole health, in the same units.
    public const float SoloSeconds = 30f;
    // (the measure's boss cannot die: it has MeasureScale times its health, so every drone is measured over the same SoloSeconds and what it
    //  lands is exactly proportional to its weight; pool is given back at the world's own scale)
    public const float MeasureScale = 60f;
    public static float SoloPool;
    static bool live0, live1;
    public static void RosterLive(bool on) { if (on) RosterOn(); else RosterBack(); }
    static void RosterOn() { live0 = RunLevel.ForceForTests; live1 = DroneWave2.ForceForTests; RunLevel.ForceForTests = true; DroneWave2.ForceForTests = true; }
    static void RosterBack() { RunLevel.ForceForTests = live0; DroneWave2.ForceForTests = live1; }

    static void Squad(System.Action arm)
    {
        PlayerPrefs.SetInt("spawnShip", 0);
        DroneBuild.BeginRun();
        DroneSquad.BeginRun(DroneSquad.BaseStartingSlots);
        arm();
        ShotAtoms.SetDroneCount(DroneSquad.ActiveCount);
        startMenu.youAreInTutorial = false;
        HeartTierRun.BeginRun(true);   // (the boss's health reads the squad flown, as in a run)
        PlayerPower.Override = -1f;
    }

    public static float SoloReach;       // (of the last SoloRate: the part its lash at the boss landed, RosterAttacks.BossReach)
    public static bool SoloFromTheRow;   // (the next SoloRate is flown from the pilot's usual row, not up close)
    public static float SoloRate(DroneType t, int lv) { float roster; return SoloRate(t, lv, out roster); }
    // (roster: the part of it that roster attacks landed -- the part a boss trim scales; the rest is gun bullets)
    public static float SoloRate(DroneType t, int lv, out float roster)
    {
        roster = 0f;
        capSeconds = SoloSeconds; level = MidLevel; hug = !SoloFromTheRow;
        float powerWas = EnemyHp.PowerOverride;
        float? scaleWas = BossConfig.HealthScaleOverride;
        EnemyHp.PowerOverride = -1f; BossConfig.HealthScaleOverride = MeasureScale;
        squad = () => Squad(() => DroneBuild.SetType(0, t, lv));
        try
        {
            RosterAttacks.ResetCounters();
            var r = Fight(0, 0, Mode.DronesOnly);
            SoloPool = r.pool / MeasureScale * BossConfig.WorldHealthScale[0];
            float seconds = Mathf.Max(.1f, r.killed ? r.seconds : SoloSeconds);
            roster = RosterAttacks.BossRosterDealtBy(0) / seconds;
            SoloReach = RosterAttacks.BossReachDealtBy(0) / seconds;
            return (r.drones + r.other) / seconds;
        }
        finally { capSeconds = 0f; squad = null; hug = false; EnemyHp.PowerOverride = powerWas; BossConfig.HealthScaleOverride = scaleWas; }
    }

    // (the ship's own PICKET at L1 on the nose, the two evolutions at E3 on the wings, the fusion on the berth the merge gives it)
    public static float FusedRate(DroneTypes.Combo f) { float roster; return FusedRate(f, out roster); }
    public static float FusedRate(DroneTypes.Combo f, out float roster)
    {
        roster = 0f;
        capSeconds = SoloSeconds; level = MidLevel; hug = true;
        float powerWas = EnemyHp.PowerOverride;
        float? scaleWas = BossConfig.HealthScaleOverride;
        EnemyHp.PowerOverride = -1f; BossConfig.HealthScaleOverride = MeasureScale;
        int slot = -1;
        squad = () => Squad(() =>
        {
            DroneBuild.SetType(0, DroneType.Gunner, 1);
            DroneBuild.SetType(1, f.a, DroneTypes.EvoMaxLevel); DroneBuild.SetType(2, f.b, DroneTypes.EvoMaxLevel);
            if (!DroneBuild.FuseLegendary(f, out slot)) slot = -1;
        });
        try
        {
            RosterAttacks.ResetCounters();
            var r = Fight(0, 0, Mode.DronesOnly);
            SoloPool = r.pool / MeasureScale * BossConfig.WorldHealthScale[0];
            float seconds = Mathf.Max(.1f, r.killed ? r.seconds : SoloSeconds);
            roster = RosterAttacks.BossRosterDealtBy(slot) / seconds;
            return slot >= 0 ? RosterAttacks.BossDealtBy(slot) / seconds : -1f;
        }
        finally { capSeconds = 0f; squad = null; hug = false; EnemyHp.PowerOverride = powerWas; BossConfig.HealthScaleOverride = scaleWas; }
    }

    // THE GUARD (2026-12-25): no evolution and no fusion, alone, does nothing to a real boss or kills one in under GuardSeconds; a
    // fusion lands more on a boss than its stronger parent; nothing that is not a gun is worth more than GuardGuns plain guns there;
    // and a drone grows on a boss with its level (L4, L7, its evolution at E1, at E3), each step clear.
    // Before RosterAttacks.BossWeight a GATLING WING or a SOLAR MORTAR took 5 to 35 hearts a second off a boss (a gun: one every 5 s)
    // and this suite could not see it: it flew with the roster off.
    public const float GuardSeconds = 25f, GuardGuns = 3f, GuardStep = 1.05f;

    static void RosterGuard()
    {
        RosterOn();
        try
        {
            float gun = SoloRate(DroneType.Gunner, DroneTypes.MaxLevel);
            var solo = new Dictionary<DroneType, float>();
            var zero = new List<string>(); var fast = new List<string>(); var weak = new List<string>(); var heavy = new List<string>(); var flat = new List<string>();
            float top = 0f, least = 99f; string topName = "", leastName = "", ladder = "";
            foreach (var e in DroneTypes.Evolutions)
            {
                float roster1, roster3, roster4, roster7;
                float e1 = SoloRate(e.type, 1, out roster1), rate = SoloRate(e.type, DroneTypes.EvoMaxLevel, out roster3);
                float l4 = SoloRate(e.a, FusionPower.BossMidLevel, out roster4), l7 = SoloRate(e.a, DroneTypes.MaxLevel, out roster7);
                solo[e.type] = rate;
                string id = DroneTypes.Name(e.type);
                if (rate <= 0f) zero.Add(id);
                else if (SoloPool / rate < GuardSeconds) fast.Add(id + " " + (SoloPool / rate).ToString("0") + " s");
                if (!DroneWave2.IsGun(e.type) && rate > GuardGuns * gun) heavy.Add(id + " " + (rate / gun).ToString("0.0") + " guns");
                // the ladder, where its roster attack reaches a boss at all (a gun's bullets are not trimmed; a coil that strikes what
                // ENTERS its ring lands a stray spark on a boss and its trim is at the top: there is nothing to scale)
                bool reachesDrone = FusionPower.BossTrim(e.a, FusionPower.BossMidLevel) < 50f && FusionPower.BossTrim(e.a, DroneTypes.MaxLevel) < 50f;
                if (!reachesDrone) roster4 = roster7 = 0f;
                if (FusionPower.BossTrim(e.type, 1) >= 50f) roster1 = roster3 = 0f;
                if (roster1 > 0f && roster3 > 0f && rate < e1 * GuardStep) flat.Add(id + " E3 " + rate.ToString("0.00") + " against E1 " + e1.ToString("0.00"));
                if (roster7 > 0f && roster1 > 0f && e1 < l7 * GuardStep) flat.Add(id + " E1 " + e1.ToString("0.00") + " against " + DroneTypes.Name(e.a) + " L7 " + l7.ToString("0.00"));
                if (roster4 > 0f && roster7 > 0f && l7 < l4 * GuardStep) flat.Add(DroneTypes.Name(e.a) + " L7 " + l7.ToString("0.00") + " against L4 " + l4.ToString("0.00"));
                ladder += DroneTypes.Name(e.a) + " L4 " + (l4 / gun).ToString("0.00") + " L7 " + (l7 / gun).ToString("0.00") + " > " + id + " E1 " + (e1 / gun).ToString("0.00") + " E3 " + (rate / gun).ToString("0.00") + "; ";
            }
            Debug.Log("[BFT] on a boss, in plain guns (" + gun.ToString("0.000") + " a second each): " + ladder);
            foreach (var f in DroneTypes.Fusions)
            {
                float rate = FusedRate(f), a, b;
                solo.TryGetValue(f.a, out a); solo.TryGetValue(f.b, out b);
                float parent = Mathf.Max(a, b);
                string id = DroneTypes.Name(f.type);
                if (rate <= 0f) { zero.Add(id); continue; }
                if (SoloPool / rate < GuardSeconds) fast.Add(id + " " + (SoloPool / rate).ToString("0") + " s");
                if (parent > 0f && rate < parent * 1.08f) weak.Add(id + " x" + (rate / parent).ToString("0.00"));
                if (rate > Mathf.Max(GuardGuns * gun, 1.25f * parent)) heavy.Add(id + " " + (rate / gun).ToString("0.0") + " guns");
                if (parent > 0f) { float x = rate / parent; if (x < least) { least = x; leastName = id; } }
                if (rate > top) { top = rate; topName = id; }
            }
            Check("a plain gun takes a heart off a boss every " + FloatieTuning.BossCooldown + " s or so (PICKET L7 alone, up close: " + gun.ToString("0.000") + " a second)", gun > .1f && gun < .5f);
            Check("every one of the 20 evolutions (E3) and 100 fusions does something to a real boss, alone" + (zero.Count > 0 ? " -- NOTHING: " + string.Join("; ", zero.ToArray()) : ""), zero.Count == 0);
            Check("... and none kills the world-1 boss alone in under " + GuardSeconds + " s (the strongest fusion, " + topName + ", takes " + top.ToString("0.00") + " a second off its " + SoloPool.ToString("0") + ")" +
                  (fast.Count > 0 ? " -- " + string.Join("; ", fast.ToArray()) : ""), fast.Count == 0);
            Check("a fusion lands more on a boss than its stronger E3 parent does alone (all 100; the least, " + leastName + ": x" + least.ToString("0.00") + ")" +
                  (weak.Count > 0 ? " -- " + string.Join("; ", weak.ToArray()) : ""), weak.Count == 0);
            Check("nothing that is not a gun is worth more than " + GuardGuns + " plain guns on a boss (a fusion of a parent that is above that: no more than x1.25 that parent)" +
                  (heavy.Count > 0 ? " -- " + string.Join("; ", heavy.ToArray()) : ""), heavy.Count == 0);
            // REACH: a close-range drone lands something on a boss from the pilot's usual row, and clearly more up close
            var far = new List<string>(); string reach = "";
            foreach (var type in new[] { DroneType.Corona, DroneType.OrbitBlade, DroneType.TeslaCoil, DroneType.MineLayer, DroneType.ArcWelder, DroneType.PrismRing, DroneType.PlasmaMantle, DroneType.StormFront, DroneType.Pulsar, DroneType.PlasmaScythe })
            {
                int lv = DroneTypes.IsEvolution(type) ? 2 : FusionPower.BossMidLevel;
                float close = SoloRate(type, lv);
                SoloFromTheRow = true;
                float row;
                try { row = SoloRate(type, lv); } finally { SoloFromTheRow = false; }
                reach += DroneTypes.Name(type) + " " + (row / gun).ToString("0.00") + " from the row, " + (close / gun).ToString("0.00") + " up close; ";
                if (row < .15f * gun || close < row * 1.25f) far.Add(DroneTypes.Name(type) + " " + (row / gun).ToString("0.00") + " / " + (close / gun).ToString("0.00"));
            }
            Debug.Log("[BFT] close-range drones on a boss, in plain guns: " + reach);
            Check("a close-range drone or evolution reaches a boss from the pilot's usual row (at least .15 of a gun), and up close it lands at least x1.25 that" +
                  (far.Count > 0 ? " -- " + string.Join("; ", far.ToArray()) : ""), far.Count == 0);
            Check("a drone grows on a boss with its level: L7 beats L4, its evolution at E1 beats L7 and E3 beats E1, each by x" + GuardStep + " at least (where its attack reaches a boss)" +
                  (flat.Count > 0 ? " -- " + string.Join("; ", flat.ToArray()) : ""), flat.Count == 0);
        }
        finally { RosterBack(); capSeconds = 0f; squad = null; level = MidLevel; hug = false; }
    }

    // THE WHOLE ROSTER AGAINST A BOSS AND AN ELITE (a report): every drone at L7, every evolution at E1 and E3 and every fusion, each
    // alone on the world-1 boss; the shot squads against an elite parked in front of the ship, as it was and now; then ReportFusions.
    //   scripts/unity-batch.sh -executeMethod BossFightTimeTest.ReportRoster     (lines tagged [BFTS], [BFTE], [BFTF])
    public static void ReportRoster()
    {
        using (new TestHarness.Sandbox())
        {
            RosterOn();
            try
            {
                float gun = SoloRate(DroneType.Gunner, DroneTypes.MaxLevel);
                Debug.Log("[BFTS] the boss weight of a roster hit is x" + RosterAttacks.BossWeight + "; a gun (PICKET L7) alone takes " + gun.ToString("0.000") + " a second off the world-1 boss (" + SoloPool.ToString("0.0") + " to take)");
                var solo = new Dictionary<DroneType, float>();
                for (int i = 1; i < RosterV3Data.Count; i++)
                {
                    var type = (DroneType)i;
                    var cls = DroneTypes.ClassOf(type);
                    if (cls == DroneClass.Form)
                    {
                        float r7 = SoloRate(type, DroneTypes.MaxLevel);
                        Debug.Log("[BFTS] drone " + DroneTypes.Name(type) + " L7 " + r7.ToString("0.000") + " (" + (r7 / Mathf.Max(.001f, gun)).ToString("0.0") + " guns) " + DroneTypes.Row(type).spec.kind + "/" + DroneTypes.Row(type).spec.aim);
                    }
                    else if (cls == DroneClass.Evolution)
                    {
                        float e1 = SoloRate(type, 1), e3 = SoloRate(type, DroneTypes.EvoMaxLevel);
                        solo[type] = e3;
                        Debug.Log("[BFTS] evolution " + DroneTypes.Name(type) + " E1 " + e1.ToString("0.000") + " E3 " + e3.ToString("0.000") + " (" + (e3 / Mathf.Max(.001f, gun)).ToString("0.0") + " guns; alone the boss lasts " +
                                  (e3 > 0f ? (SoloPool / e3).ToString("0") + " s" : "for ever") + ") " + DroneTypes.Row(type).spec.kind + "/" + DroneTypes.Row(type).spec.aim);
                    }
                }
                foreach (var f in DroneTypes.Fusions)
                {
                    float rate = FusedRate(f), a, b;
                    solo.TryGetValue(f.a, out a); solo.TryGetValue(f.b, out b);
                    float parent = Mathf.Max(a, b);
                    Debug.Log("[BFTS] fusion " + DroneTypes.Name(f.type) + " #" + (int)f.type + " " + rate.ToString("0.0000") + " (" + (rate / Mathf.Max(.001f, gun)).ToString("0.0") + " guns; x" + (parent > 0f ? (rate / parent).ToString("0.00") : "-") + " its stronger parent " +
                              parent.ToString("0.0000") + "; alone the boss lasts " + (rate > 0f ? (SoloPool / rate).ToString("0") + " s" : "for ever") + ") " + DroneTypes.Row(f.type).spec.kind + "/" + DroneTypes.Row(f.type).spec.aim);
                }
                Elites();
            }
            catch (System.Exception ex) { Debug.Log("[BFTS] EXCEPTION " + ex); }
            finally { RosterBack(); capSeconds = 0f; squad = null; level = MidLevel; hug = false; RosterAttacks.OldShotLandingForTests = false; }
        }
        ReportFusions();
    }

    // The shot squads against a real elite parked in front of the ship (it does not fly or fight back: the time is a floor), as the
    // shots were (looking their enemy up by its centre) and as they are. An elite takes a roster hit as it is: no boss weight.
    static void Elites()
    {
        EliteCatalog.Reload();
        EliteDef plain = null, armored = null, big = null;
        foreach (var d in EliteCatalog.All) { if (d.armored) { if (armored == null) armored = d; } else if (plain == null) plain = d; if (big == null || d.hullRadius > big.hullRadius) big = d; }
        string[] kinds = { "three guns (PICKET L4)", "v3 shots at E1 (GATLING WING, FORTRESS, SALVAGE FLEET)", "GATLING WING and FORTRESS at E3 and BASTION WING" };
        foreach (var def in new[] { plain, armored, big })
        {
            if (def == null) continue;
            for (int k = 0; k < kinds.Length; k++)
            {
                var line = new StringBuilder("[BFTE] " + def.displayName + " (" + def.world + ")" + (def.armored ? " (armored)" : "") + " radius " + def.hullRadius + " | " + kinds[k]);
                for (int now = 0; now < 2; now++)
                {
                    RosterAttacks.OldShotLandingForTests = now == 0; RosterAttacks.AsOnMasterForTests = now == 0; DroneBuild.NoBoostForTests = now == 0;
                    int which = k, quarters, left;
                    float s = FusionArena.EliteSeconds(4, () =>
                    {
                        if (which == 0) for (int g = 0; g < 3; g++) DroneBuild.SetType(g, DroneType.Gunner, 4);
                        else if (which == 1) { DroneBuild.SetType(0, DroneType.GatlingWing, 1); DroneBuild.SetType(1, DroneType.Fortress, 1); DroneBuild.SetType(2, DroneType.SalvageFleet, 1); }
                        else { int slot; DroneBuild.SetType(0, DroneType.GatlingWing, DroneTypes.EvoMaxLevel); DroneBuild.SetType(1, DroneType.Fortress, DroneTypes.EvoMaxLevel); DroneBuild.FuseLegendary(FusionOf(DroneType.BastionWing), out slot); }
                    }, def, 60f, out quarters, out left);
                    line.Append(" | " + (now == 0 ? "master " : "now ") + (left > 0 ? "alive at 60 s (" + (left * .25f).ToString("0.##") + " of " : s.ToString("0.00") + " s (") + (quarters * .25f).ToString("0.##") + " hearts)");
                }
                RosterAttacks.OldShotLandingForTests = false; RosterAttacks.AsOnMasterForTests = false; DroneBuild.NoBoostForTests = false;
                Debug.Log(line.ToString());
            }
        }
    }

    // WHAT THE FUSION WORK DOES TO A BOSS FIGHT (2026-12-25): the standard report's squads are dealt at random and (see the census it
    // prints) hold almost no evolution and no fusion, so it cannot see a change to them. This one flies squads that do, each BEFORE
    // (no merge boost, and a shot of the v3 primitives looking its enemy up by its centre again, as it did) and AFTER, at the live
    // BossConfig.WorldHealthScale, median of six ships:
    //   one fusion     the ship's drone at L4, GATLING WING and FORTRESS at E3, and BASTION WING merged from them (they stay)
    //   two fusions    ... then PLASMA MANTLE and RAILGUN at E3 and THERMAL LANCE merged from them at six drones (in place)
    //   v3 shots       the ship's drone at L4 with GATLING WING, FORTRESS and SALVAGE FLEET at E1: the shots that did nothing to a big body
    //   average dealt  the standard report's average squad (the same deals)
    // THE ROSTER IS LIVE HERE (RunLevel.ForceForTests): the test sandbox pins the dust level-ups off, and with them DroneWave2.On, so in
    // Report() and Execute() every typed drone, evolution and fusion sits idle and only plain guns and the ultimate fight the boss.
    //   scripts/unity-batch.sh -executeMethod BossFightTimeTest.ReportFusions     (lines tagged [BFTF])
    public static void ReportFusions()
    {
        int[] ships = { 0, 3, 6, 9, 12, 15 };
        // (weak / average / strong: the standard report's squads, dealt by the cards, with its weapon levels)
        string[] kinds = { "one fusion", "two fusions", "v3 shots", "average dealt", "weak dealt", "strong dealt", "average up close" };
        int[] weapon = { 0, MidLevel, ShipWeaponUpgrades.MaxLevel };
        float powerWas = EnemyHp.PowerOverride;
        bool runLevelWas = RunLevel.ForceForTests, wave2Was = DroneWave2.ForceForTests;
        var table = new StringBuilder("\n[BFTF] world squad | as it was: median s (of 6 killed before " + BossConfig.EscapeSeconds + " s) | the shot fix alone | the fix and the merge boost\n");
        using (new TestHarness.Sandbox())
        {
            try
            {
                WorldManager.SpireEnabled = true;
                BossConfig.FightSeconds = ReportCap;
                string flags = "[BFTF] in the standard report the roster is " + (DroneWave2.On ? "LIVE" : "OFF (the sandbox pins the dust level-ups off: typed drones, evolutions and fusions sit idle)") + "; here it is live";
                Debug.Log(flags); table.AppendLine(flags);
                RunLevel.ForceForTests = true; DroneWave2.ForceForTests = true;
                // the census of the standard report's squads
                for (int q = 0; q < 3; q++)
                {
                    int evolutions = 0, fusions = 0, shots = 0, squads = 0;
                    for (int w = 0; w < WorldManager.LiveWorldCount; w++)
                        foreach (int ship in ships)
                        {
                            Upgrades(ship, UpgradesAt(q, w), 100 * w + ship, q == 2);
                            squads++;
                            for (int s = 0; s < DroneSquad.Slots; s++)
                            {
                                var type = DroneBuild.TypeOf(s);
                                if (!DroneBuild.IsTyped(s)) continue;
                                if (DroneTypes.IsEvolution(type)) evolutions++;
                                if (DroneTypes.IsFusion(type)) fusions++;
                                var kind = DroneTypes.Row(type).spec.kind;
                                if (kind == AtKind.Volley || kind == AtKind.Summon || kind == AtKind.Turret) shots++;
                            }
                        }
                    string census = "[BFTF] census: the " + squads + " " + new[] { "weak", "average", "strong" }[q] + " squads of the standard report hold " + evolutions + " evolutions, " + fusions + " fusions and " + shots + " drones on v3 shots";
                    Debug.Log(census); table.AppendLine(census);
                }
                string body = "[BFTF] a boss's body is a hit circle of radius " + (Mathf.Max(BossConfig.BodyHitbox.x, BossConfig.BodyHitbox.y) * .5f).ToString("0.00") + " (an ordinary enemy about .3): a shot touches it more than .5 from its centre";
                Debug.Log(body); table.AppendLine(body);
                for (int w = 0; w < WorldManager.LiveWorldCount; w++)
                for (int k = 0; k < kinds.Length; k++)
                {
                    var line = new StringBuilder("[BFTF] " + w + " " + WorldManager.Worlds[w].displayName + " " + kinds[k]);
                    // three states: as it was (a shot looks its enemy up by its centre, no merge boost) | the shot fix alone | the fix and the boost
                    // (state 0, as it was, and state 1, the shot fix alone, were flown on 2026-12-25 and do not change: see docs/dust-levelup.md)
                    // (the dealt weak and strong squads are also flown as on master: no boss weight, the shots as they were, no merge boost)
                    for (int after = k == 4 || k == 5 ? 0 : 2; after < 3; after += 2)
                    {
                        var times = new float[ships.Length];
                        int inTime = 0;
                        float dronesShare = 0f;
                        for (int i = 0; i < ships.Length; i++)
                        {
                            BossConfig.HealthScaleOverride = null;
                            EnemyHp.PowerOverride = -1f;
                            int quality = k == 3 || k == 6 ? 1 : k == 4 ? 0 : 2;
                            hug = k == 6;   // (the same average squads with the pilot up close under the boss, weaving: where a ring, a blade or a saw reaches it)
                            level = k >= 3 ? weapon[quality] : MidLevel;
                            DroneBuild.NoBoostForTests = after < 2; RosterAttacks.OldShotLandingForTests = after == 0; RosterAttacks.AsOnMasterForTests = after == 0;
                            RosterAttacks.ResetCounters();
                            int ship = ships[i], which = k, world = w;
                            if (k >= 3) squad = () => Upgrades(ship, UpgradesAt(quality, world), 100 * world + ship, quality == 2);
                            else squad = () => MergedSquad(ship, which);
                            var r = Fight(ships[i], w, Mode.Full);
                            times[i] = r.killed ? r.seconds : ReportCap;
                            if (times[i] <= BossConfig.EscapeSeconds) inTime++;
                            dronesShare += r.drones / Mathf.Max(.01f, r.drones + r.ult + r.other) / ships.Length;
                            if (i == 0)
                            {
                                // one fight in detail: the boss's health, and what each drone landed a second (the drones' own meter)
                                var who = new StringBuilder();
                                for (int s = 0; s < DroneSquad.Slots; s++)
                                    if (DroneBuild.IsTyped(s)) who.Append(DroneTypes.Name(DroneBuild.TypeOf(s)) + " " + (RosterAttacks.DealtBy(s) / Mathf.Max(.1f, times[i])).ToString("0.00") + "/s; ");
                                Debug.Log("[BFTD] " + WorldManager.Worlds[w].displayName + " " + kinds[k] + " " + new[] { "master", "shot fix", "now" }[after] + " ship " + ships[i] + ": " + times[i].ToString("0.0") + " s, boss " + r.hearts + " hearts, took " +
                                          (r.drones + r.ult + r.other).ToString("0.0") + " (drones " + r.drones.ToString("0.0") + ", ultimate " + r.ult.ToString("0.0") + ", other " + r.other.ToString("0.0") + "); " + who);
                            }
                        }
                        System.Array.Sort(times);
                        float median = (times[2] + times[3]) * .5f;
                        line.Append(" | " + new[] { "master ", "shot fix ", "now " }[after] + median.ToString("0") + (median >= ReportCap ? "+" : "") + " s (" + inTime + "/6, drones " + Mathf.RoundToInt(dronesShare * 100f) + "% of the damage)");
                    }
                    Debug.Log(line.ToString());
                    table.AppendLine(line.ToString());
                }
            }
            finally
            {
                DroneBuild.NoBoostForTests = false; RosterAttacks.OldShotLandingForTests = false; RosterAttacks.AsOnMasterForTests = false; hug = false;
                RunLevel.ForceForTests = runLevelWas; DroneWave2.ForceForTests = wave2Was;
                BossConfig.FightSeconds = BossConfig.EscapeSeconds;
                EnemyHp.PowerOverride = powerWas;
                level = MidLevel;
                squad = null;
            }
        }
        Debug.Log(table.ToString());
        TestHarness.Exit(0);
    }

    static DroneTypes.Combo FusionOf(DroneType t)
    {
        foreach (var f in DroneTypes.Fusions) if (f.type == t) return f;
        return default(DroneTypes.Combo);
    }

    static void MergedSquad(int ship, int kind)
    {
        PlayerPrefs.SetInt("spawnShip", ship);
        DroneBuild.BeginRun();
        DroneSquad.BeginRun(DroneSquad.BaseStartingSlots);
        DroneBuild.SetType(0, DroneStarters.TypeFor(ship), 4);
        if (kind == 2)
        {
            DroneBuild.SetType(1, DroneType.GatlingWing, 1); DroneBuild.SetType(2, DroneType.Fortress, 1);
            int more = DroneBuild.Recruit();
            if (more >= 0) DroneBuild.SetType(more, DroneType.SalvageFleet, 1);
        }
        else
        {
            int slot;
            DroneBuild.SetType(1, DroneType.GatlingWing, DroneTypes.EvoMaxLevel); DroneBuild.SetType(2, DroneType.Fortress, DroneTypes.EvoMaxLevel);
            DroneBuild.FuseLegendary(FusionOf(DroneType.BastionWing), out slot);
            if (kind == 1)
            {
                int a = DroneBuild.Recruit(), b = DroneBuild.Recruit();
                if (a >= 0 && b >= 0)
                {
                    DroneBuild.SetType(a, DroneType.PlasmaMantle, DroneTypes.EvoMaxLevel); DroneBuild.SetType(b, DroneType.Railgun, DroneTypes.EvoMaxLevel);
                    DroneBuild.FuseLegendary(FusionOf(DroneType.ThermalLance), out slot);
                }
            }
        }
        ShotAtoms.SetDroneCount(DroneSquad.ActiveCount);
        startMenu.youAreInTutorial = false;
        HeartTierRun.BeginRun(true);
        PlayerPower.Override = -1f;
    }

    // The squad after `upgrades` cards: the run's three berths and the ship's own drone, then each upgrade is a level-up's three cards
    // with one taken (at random; `best`: a fusion, evolution or recruit first), and a ready evolution or fusion merges at once as a
    // vault does. The same seed gives the same squad at every scale.
    static void Upgrades(int ship, int upgrades, int seed, bool best)
    {
        PlayerPrefs.SetInt("spawnShip", ship);
        DroneBuild.BeginRun();
        DroneSquad.BeginRun(DroneSquad.BaseStartingSlots);
        DroneBuild.SetType(0, DroneStarters.TypeFor(ship), 1);
        var random = new System.Random(seed);
        System.Func<float> roll = () => (float)random.NextDouble();
        for (int i = 0; i < upgrades; i++)
        {
            var cards = DronePickDeck.Deal(PickSource.LevelUp, roll);
            int take = random.Next(cards.Length);
            if (best)
                for (int c = cards.Length - 1; c >= 0; c--)
                    if (cards[c].kind == PickKind.Fusion || cards[c].kind == PickKind.Combo || cards[c].kind == PickKind.Recruit) take = c;
            DronePickDeck.Apply(cards[take]);
            PickCard ready;
            for (int k = 0; k < 4 && DronePickDeck.ReadyCard(out ready); k++) if (!DronePickDeck.Apply(ready).ok) break;
        }
        ShotAtoms.SetDroneCount(DroneSquad.ActiveCount);
        // the boss's health grows with the pilot's run power: a live run, and not the test sandbox's pinned 0
        startMenu.youAreInTutorial = false;
        HeartTierRun.BeginRun(true);
        PlayerPower.Override = -1f;
    }

    // ---- one fight ----------------------------------------------------------

    static readonly MethodInfo finishCinematic = typeof(ShipPowerController).GetMethod("FinishCinematic", BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
    static void FinishCinematic(ShipPowerController c)
    {
        if (ShipPowerController.CinematicClearActive && finishCinematic != null) finishCinematic.Invoke(finishCinematic.IsStatic ? null : c, null);
    }

    public static Result Fight(int id, int world, Mode mode)
    {
        var r = new Result { ship = id, world = world };
        ShotFeelTest.FreshScene();
        ShotAtoms.BeginRun();
        // the weapon level: the first MidLevel colours owned, developer mode off
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        for (int skin = 1; skin < ShipSkins.PerShip; skin++) PlayerPrefs.SetInt(ShipSkins.OwnedKey(id, skin), skin <= level ? 1 : 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        WorldManager.PinStartWorld(0);   // the run started on world 1: its boss has BossConfig.HeartsAt(0, 0) hearts, later ones more
        if (squad != null) squad();
        else
        {
            int slots = DroneSquad.UnlockedAtLevel(MidLevel);
            DroneSquad.BeginRun(slots);
            ShotAtoms.SetDroneCount(slots);
            if (mode != Mode.UltimateOnly) DroneSquad.CollectCore(DroneSquad.StarterMode);   // the starter core every run is offered
        }

        PlayerPrefs.SetInt("spawnShip", id);
        var rig = new ShotFeelTest.Rig();
        float half = CameraFit.Main != null ? CameraFit.Main.orthographicSize : 5f;
        float halfW = half * (CameraFit.Main != null ? CameraFit.Main.aspect : .5625f);
        rig.ship = new GameObject("ship" + id, typeof(SpriteRenderer));
        rig.ship.transform.position = new Vector3(0f, PilotRow * half, 0f);
        rig.power = rig.ship.AddComponent<ShipPowerController>();
        rig.power.SendMessage("Awake");
        rig.power.SendMessage("Start");
        rig.gun = rig.ship.GetComponentInChildren<UltimateGun>();
        if (rig.gun != null) rig.gun.SendMessage("Awake");
        rig.battery = rig.ship.GetComponent<FloatieBattery>();
        if (rig.battery != null) rig.battery.SetLevel(level);

        int frame = 0;
        PauseClock.Reset();
        PauseClock.StepOverride = () => Dt;
        PauseClock.FrameOverride = () => frame;
        try
        {
            BossEncounter.Begin(world, null);
            var e = BossEncounter.Instance;
            e.Step(.1f, 1f);
            for (int i = 0; i < 400 && e.State == BossEncounter.Phase.Intro; i++) e.Step(.1f, 1f);
            if (e.State != BossEncounter.Phase.Fight) { Check("(ship " + id + ", world " + world + ": the boss fight is on)", false); return r; }
            r.hearts = e.MaxHearts;
            int startQ = e.TotalQuarters;
            r.pool = startQ * HeartDamage.Quarter * BossConfig.HealthScale(world);
            Random.InitState(7000 + id * 31 + world);
            float charge = UltimateAudit.MidCooldownSeconds * ShipWeaponUpgrades.CooldownScaleAt(id, level);
            rig.power.Arm(mode == Mode.DronesOnly ? 1e6f : .5f * charge);
            if (rig.battery != null) rig.battery.ResetTimers();
            int freeNext = 0, firedSeen = 0;
            var per = new StringBuilder();
            float sinceFire = 0f;
            var ship = rig.ship.transform;
            for (int n = 0; n < Mathf.CeilToInt((capSeconds > 0f ? capSeconds : Mathf.Max(200f, BossConfig.FightSeconds)) * 60) && e.State == BossEncounter.Phase.Fight; n++)
            {
                frame++;
                Time.timeScale = 1f;
                // (the top tier's cinematic state ends through a coroutine, which edit mode never runs: end it with its attack)
                if (ShipPowerController.CinematicClearActive && !rig.power.Runner.CinematicHold) FinishCinematic(rig.power);
                if (e.Actor != null)
                {
                    // under the boss; up close while its ultimate is coming or running, back on the row after
                    Vector3 p = ship.position, b = e.Actor.transform.position;
                    bool engage = hug || mode != Mode.DronesOnly && (rig.power.SecondsLeft <= EngageLead || rig.power.Runner.ActiveRuns > 0 || rig.power.PendingFreeShots > 0);
                    float y = engage ? Mathf.Max(PilotRow * half, b.y - (hug ? HugGap : EngageGap)) : PilotRow * half;
                    // (up close the pilot weaves under it, so a thin beam up a wing berth's lane crosses the boss as a nose berth's does)
                    float wantX = hug ? b.x + Mathf.Sin(e.FightClock * 1.1f) * HugWeave : b.x;
                    p.x = Mathf.Clamp(Mathf.MoveTowards(p.x, wantX, PilotSpeed * Dt), -halfW + .4f, halfW - .4f);
                    p.y = Mathf.MoveTowards(p.y, y, PilotSpeed * Dt);
                    ship.position = p;
                }
                float d0 = ShipAttackHits.BossDamageDealt;
                if (mode != Mode.DronesOnly && freeNext < FreeShotAt.Length && e.FightClock >= FreeShotAt[freeNext] * BossConfig.EscapeSeconds)
                {
                    freeNext++;
                    rig.power.FreeShot();   // (an instant ultimate lands right here: counted with the ultimate)
                }
                rig.power.Step(Dt);
                rig.power.Runner.Step(Dt);
                EnemyShove.Step(Dt);
                float d1 = ShipAttackHits.BossDamageDealt;
                if (rig.battery != null) rig.battery.Step(Dt);
                float d2 = ShipAttackHits.BossDamageDealt;
                int firedNow = rig.power.UltimatesFired + rig.power.FreeShotsFired;
                if (firedNow != firedSeen)
                {
                    if (firedSeen > 0) per.Append(sinceFire.ToString("0.00")).Append(' ');
                    firedSeen = firedNow;
                    sinceFire = 0f;
                }
                sinceFire += d1 - d0;
                r.ult += d1 - d0;
                r.drones += d2 - d1;
                e.Step(Dt, 1f);
                if (e.Destroyed && !r.killed) { r.killed = true; r.seconds = e.FightClock; }
            }
            r.killed = e.Destroyed;
            if (firedSeen > 0) per.Append(sinceFire.ToString("0.00"));
            r.perFiring = per.ToString();
            float total = (startQ - e.TotalQuarters) * HeartDamage.Quarter * BossConfig.HealthScale(world);   // (BossDamageDealt counts hits at full size: the boss takes 1 / its scale of each)
            r.other = Mathf.Max(0f, total - r.ult - r.drones);
            r.left = e.TotalQuarters * HeartDamage.Quarter;
            r.firings = rig.power.UltimatesFired + rig.power.FreeShotsFired;
            if (rig.battery != null) for (int i = 0; i < rig.battery.Shots.Length; i++) r.droneShots += rig.battery.Shots[i];
        }
        catch (System.Exception ex) { Check("(ship " + id + ", world " + world + ", " + mode + ": no exception) " + ex, false); }
        finally
        {
            FinishCinematic(rig.power);
            PauseClock.StepOverride = null;
            PauseClock.FrameOverride = null;
            ShotFeelTest.Teardown(rig);
            WorldManager.ClearReplayWorld();
            EnemyShove.Clear();
            BossEncounter.ResetRun();
            Time.timeScale = 1f;
        }
        return r;
    }
}
