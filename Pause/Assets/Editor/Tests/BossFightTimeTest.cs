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
        public float seconds, ult, drones, other, left;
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
        using (new TestHarness.Sandbox())
        {
            try
            {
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
                BossConfig.FightSeconds = BossConfig.EscapeSeconds;
                EnemyHp.PowerOverride = powerWas;
                level = MidLevel;
                squad = null;
            }
        }
        Debug.Log(table.ToString());
        TestHarness.Exit(0);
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
            Random.InitState(7000 + id * 31 + world);
            float charge = UltimateAudit.MidCooldownSeconds * ShipWeaponUpgrades.CooldownScaleAt(id, level);
            rig.power.Arm(mode == Mode.DronesOnly ? 1e6f : .5f * charge);
            if (rig.battery != null) rig.battery.ResetTimers();
            int freeNext = 0, firedSeen = 0;
            var per = new StringBuilder();
            float sinceFire = 0f;
            var ship = rig.ship.transform;
            for (int n = 0; n < Mathf.CeilToInt(Mathf.Max(200f, BossConfig.FightSeconds) * 60) && e.State == BossEncounter.Phase.Fight; n++)
            {
                frame++;
                Time.timeScale = 1f;
                // (the top tier's cinematic state ends through a coroutine, which edit mode never runs: end it with its attack)
                if (ShipPowerController.CinematicClearActive && !rig.power.Runner.CinematicHold) FinishCinematic(rig.power);
                if (e.Actor != null)
                {
                    // under the boss; up close while its ultimate is coming or running, back on the row after
                    Vector3 p = ship.position, b = e.Actor.transform.position;
                    bool engage = mode != Mode.DronesOnly && (rig.power.SecondsLeft <= EngageLead || rig.power.Runner.ActiveRuns > 0 || rig.power.PendingFreeShots > 0);
                    float y = engage ? Mathf.Max(PilotRow * half, b.y - EngageGap) : PilotRow * half;
                    p.x = Mathf.Clamp(Mathf.MoveTowards(p.x, b.x, PilotSpeed * Dt), -halfW + .4f, halfW - .4f);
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
