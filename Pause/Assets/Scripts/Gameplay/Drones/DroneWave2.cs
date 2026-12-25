using UnityEngine;

// DRONE PICKS, WAVE 2 (FeatureFlags.DroneWave2, OFF by default; docs/dust-levelup.md). The rest of the approved
// 30-upgrade plan on top of the first slice (#643): ten new FORMS (Orbit Blade, Sentry, Nova Pulse, Shield Warden,
// Missile Pod, Lance, Tesla Coil, Mine Layer, Magnet, Medic), three SHOT mods (Frost Rounds, Burn, Gravity), two squad
// PERKS (Time Shard, Echo) and eight FUSIONS.
//
// THE RULES (user, binding):
//   * NO COOLDOWN TIMERS on a drone that is not a gun. Only guns have a fire rate (Missile Pod, Sentry, Magnet, Medic and
//     every shot drone are guns). Everything else reacts to the world or to the finger: what it touches (Orbit Blade,
//     Tesla Coil, mines), where it is when a shot arrives (Shield Warden), the shots it soaks (Nova Pulse), an enemy
//     sitting in its lane (Lance), the ship's sharp turns (Mine Layer), the pauses (Sentry, Time Shard).
//   * Each drone holds exactly one type, L1..L5 and a Mastery as the sixth step (DroneBuild).
//   * Shot mods and the squad perks that work on bullets are only dealt while the squad keeps a gun (CanDeal).
//
// With the flag OFF the deck never deals any of it (DroneTypes.DealPool / ActiveCombos are the first slice) and nothing
// in this folder runs: the game behaves exactly as master.
public static class DroneWave2
{
    // The flag (the dev page, tests). Needs the dust level-ups themselves: the picks are where these types come from.
    public static bool On { get { return RunLevel.On && !ForceOffForTests; } }   // roster v3: the whole roster is live with the dust level-ups (the drone_wave2 flag no longer holds it back)
    public static bool ForceForTests, ForceOffForTests;
    // In a run: the flag on and the dust level-ups active.
    public static bool Active { get { return On && RunLevel.Active; } }

    // Does a drone of this type fire bullets on a fire rate (a GUN)? Everything else has no timer at all.
    public static bool IsGun(DroneType t)
    {
        // VANGUARD KEEPS THE PICKET'S GUN (2026-12-24: an evolution is never weaker than the drone it came from). It was a support with no
        // attack at all: a lone Picket that evolved stopped shooting. It still buffs the squad and marks the toughest enemy (RosterAttacks).
        if (t == DroneType.Vanguard || t == DroneType.Warhawk) return true;   // (WARHAWK = Deadeye + Vanguard: two guns never fuse into no gun)
        switch (t)
        {
            case DroneType.OrbitBlade: case DroneType.NovaPulse: case DroneType.Lance:
            case DroneType.TeslaCoil: case DroneType.MineLayer:
            case DroneType.BuzzsawHalo: case DroneType.StormFront:
            case DroneType.Railgun:
                return false;
        }
        // the v3 roster: a type with its own attack spec (RosterAttacks) fires nothing from the squad's guns; the passive modules are no gun either
        var row = DroneTypes.Row(t);
        if (row.spec.kind != AtKind.None) return false;
        switch (t)
        {
            case DroneType.Plating: case DroneType.Afterburner: case DroneType.PhaseCoil: case DroneType.PauseCell: case DroneType.Tractor: case DroneType.Amplifier:
                return false;
        }
        return true;
    }

    // The forms that leave the squad's flow round the ship (their drone is drawn as the blade / the plate / the turret).
    public static bool LeavesFormation(DroneType t)
    {
        return t == DroneType.OrbitBlade || t == DroneType.BuzzsawHalo;
    }

    // Types that only work on the squad's bullets: dealt only while the squad keeps a gun drone (other than the slot the
    // card would land on). The first slice is never filtered (with the flag off the deck is exactly as before).
    public static bool NeedsGun(DroneType t)
    {
        // (TIME SHARD and ECHO were here: they act on every drone that has a body / deals damage now, and the one table -- ModuleFit --
        //  decides where they may land)
        return t == DroneType.FrostRounds || t == DroneType.Burn || t == DroneType.Gravity;
    }

    public static bool CanDeal(DroneType t, int roomSlot)
    {
        if (!DroneTypes.IsWave2(t) || !NeedsGun(t)) return true;
        return SquadHasGun(roomSlot);
    }

    // A gun drone flying in the squad, `except` aside (an open Gunner counts).
    public static bool SquadHasGun(int except = -1)
    {
        for (int i = 0; i < DroneSquad.Slots; i++)
        {
            if (i == except || !DroneSquad.IsActive(i)) continue;
            if (DroneBuild.IsOpenGunner(i) || IsGun(DroneBuild.TypeOf(i))) return true;
        }
        return false;
    }
}

// The ladders, by level 0..MasteryLevel (the last = the Mastery): written for L1..L5 + the Mastery, stretched over L1..MaxLevel (DroneTypes.Spread). Distances in world units, angles in degrees, damage in whole shots (a
// plain drone bullet is 1).
public static class DroneWave2Tuning
{
    static int L(int level) { return Mathf.Clamp(level, 0, DroneTypes.MasteryLevel); }

    // EVERY LEVEL GIVES SOMETHING (2026-12-24). The ladders below were written for five levels and stretched over seven, which left six levels
    // that changed nothing at all: MISSILE POD L2, SENTRY L2 and L5, MINELAYER L5, LANCER L5, BEACON L5. Each gets one small real step here
    // (a level never gives less than the one before it), and its own card line (FilledLine).
    static DroneWave2Tuning()
    {
        PodBlast[2] = PodBlast[3] = PodBlast[4] = .6f;      // L2: a wider blast (.55 -> .60; L3 adds the fire rate, L4 the third missile)
        SentryHits[2] = 4;                                   // L2: it takes 4 hits (3 at L1, 5 at L3)
        SentryHits[5] = SentryHits[6] = 6;                   // L5: 6 hits (L6 adds the burst, L7 the second turret)
        MineBlast[5] = 1f; MineBlast[6] = 1.05f;             // L5: a wider blast (.95 -> 1.0; L6 lays two mines)
        LanceDamage[5] = 2.6f;                               // L5: a harder beam (2.5 -> 2.6; L6 is 2.67 and pierces)
        NovaRing[5] = 2.28f;                                 // L5: a wider ring (2.1 -> 2.28; L6 is 2.47)
    }
    // The card line of a level that used to copy the level before it.
    static string FilledLine(DroneType t, int level)
    {
        switch (t)
        {
            case DroneType.MissilePod: if (level == 2) return "2 MISSILES, A WIDER BLAST"; break;
            case DroneType.Sentry: if (level == 2) return "THE TURRET TAKES 4 HITS"; if (level == 5) return "THE TURRET TAKES 6 HITS"; break;
            case DroneType.MineLayer: if (level == 5) return "DRIFTING MINES, A WIDER BLAST"; break;
            case DroneType.Lance: if (level == 5) return "A HARDER BEAM"; break;
            case DroneType.NovaPulse: if (level == 5) return "BURSTS AFTER 5, A WIDER RING STILL"; break;
        }
        return null;
    }

    // ---- ORBIT BLADE: a saw on a ring round the ship. Contact: an enemy is cut once each time a blade reaches it; an
    // enemy shot it sweeps is destroyed. L5: two blades. Mastery: every FlingEveryTurns sharp turns they fling out. ----
    public static readonly int[] BladeCount = DroneTypes.SpreadInts(new[] { 0, 1, 1, 1, 1, 2, 2 });
    public static readonly float[] BladeRadius = DroneTypes.Spread(new[] { 0f, .16f, .22f, .22f, .24f, .27f, .29f });     // the blade's own hit radius
    public static readonly float[] BladeSpin = DroneTypes.Spread(new[] { 0f, 250f, 250f, 340f, 340f, 420f, 460f });       // degrees a second round the ship
    public static readonly float[] BladeRing = DroneTypes.Spread(new[] { 0f, .95f, .95f, .95f, 1.15f, 1.15f, 1.2f });     // ring radius from the hull centre
    public static readonly float[] BladeDamage = DroneTypes.Spread(new[] { 0f, .5f, .5f, .5f, .8f, .8f, 1f });
    public const int FlingEveryTurns = 3;
    public const float FlingSeconds = 1f;
    // BUZZSAW HALO (Orbit Blade + Ricochet): a blade flies out at an enemy within HaloReach, bounces between enemies and comes home.
    public const float HaloReach = 3.4f, HaloSpeed = 9f, HaloBounceReach = 2.6f;
    public static int HaloBounces(int ricochetLevel) { return Mathf.Max(1, ShotAtomTuning.Bounces[L(Mathf.Max(1, ricochetLevel))]); }

    // ---- SHIELD WARDEN: a hex plate on a ring round the ship, turning to face the nearest incoming shot. Blocks what
    // touches it. L4 reflects, L5 a second plate opposite, Mastery: blocked shots home back. ----
    public static readonly float[] PlateArc = DroneTypes.Spread(new[] { 0f, 26f, 36f, 36f, 36f, 40f, 44f });       // the plate's half width, degrees of the ring
    public static readonly float[] PlateTurn = DroneTypes.Spread(new[] { 0f, 150f, 150f, 260f, 260f, 280f, 320f });   // degrees a second
    public static readonly int[] PlateCount = DroneTypes.SpreadInts(new[] { 0, 1, 1, 1, 1, 2, 2 });
    public const float PlateRing = .88f, PlateThick = .2f;   // the plate's distance from the hull centre, and its depth
    public const float PlateSense = 5f;                       // shots this close to the ship are watched
    public static bool PlateReflects(int level) { return level >= DroneTypes.FromOld(4); }
    public static bool PlateHoming(int level) { return level >= DroneTypes.MasteryLevel; }
    public const int AegisBlocksPerQuarter = 8;               // AEGIS (Shield Warden + Medic)

    // ---- NOVA PULSE: soaks the shots that touch it, swells, and after BurstAfter bursts in a ring that clears the shots it
    // touches and stuns small enemies (L4: medium too). Mastery: the ring runs on to the screen edge. ----
    public static readonly float[] NovaSoak = DroneTypes.Spread(new[] { 0f, .42f, .62f, .62f, .62f, .66f, .72f });
    public static readonly int[] NovaBurstAfter = DroneTypes.SpreadInts(new[] { 0, 6, 6, 5, 5, 3, 3 });
    public static readonly float[] NovaRing = DroneTypes.Spread(new[] { 0f, 1.6f, 1.6f, 2.1f, 2.1f, 3.2f, 3.2f });
    public const float NovaRingSeconds = .45f, NovaStunSeconds = 1.4f, GlacierFreezeSeconds = 2.6f;
    public static bool NovaStunsMedium(int level) { return level >= DroneTypes.FromOld(4); }
    public static bool NovaToEdge(int level) { return level >= DroneTypes.MasteryLevel; }

    // ---- TESLA COIL: a crackling ring round the drone. An enemy that crosses into it is zapped, and the zap chains on. ----
    public static readonly float[] CoilRing = DroneTypes.Spread(new[] { 0f, .7f, .95f, .95f, .95f, 1.25f, 1.4f });
    public static readonly int[] CoilChains = DroneTypes.SpreadInts(new[] { 0, 1, 1, 2, 3, 4, 5 });
    public static readonly float[] CoilDamage = DroneTypes.Spread(new[] { 0f, .6f, .6f, .6f, .9f, .9f, 1f });
    public const float CoilChainReach = 2f;
    public const int StormChains = 6;                       // STORM CROWN (Tesla Coil + Arc)
    public const float StormGrowPerEnemy = .18f, StormGrowMax = 1.1f;

    // ---- LANCE: charges while an enemy sits in its lane above it; fires a piercing beam (a mini Ion Laser) on lock. ----
    public static readonly float[] LanceLock = DroneTypes.Spread(new[] { 0f, 1.2f, .9f, .9f, .9f, .6f, .4f });      // seconds of an enemy in the lane
    public static readonly float[] LanceLane = DroneTypes.Spread(new[] { 0f, .32f, .32f, .4f, .4f, .45f, .5f });     // the lane's half width
    public static readonly float[] LanceBeam = DroneTypes.Spread(new[] { 0f, .07f, .07f, .14f, .14f, .16f, .2f });   // the beam's half width
    public static readonly float[] LanceDamage = DroneTypes.Spread(new[] { 0f, 2f, 2f, 2.5f, 2.5f, 3f, 3.5f });
    public static bool LancePierces(int level) { return level >= DroneTypes.FromOld(4); }
    public static bool LanceClears(int level) { return level >= DroneTypes.FromOld(5); }
    public const float LanceBeamSeconds = .22f, RailgunLock = .45f, RailgunDamage = 4f;

    // ---- MISSILE POD (a gun): homing micro-missiles a volley. ----
    public static readonly int[] PodMissiles = DroneTypes.SpreadInts(new[] { 0, 2, 2, 3, 3, 4, 5 });
    public static readonly float[] PodBlast = DroneTypes.Spread(new[] { 0f, .55f, .55f, .55f, .88f, .88f, .95f });
    public const float MissileSpeed = 5.5f, MissileTurn = 300f, MissileLife = 3.2f, MissileDamage = 1f, MissileHit = .14f;
    public static bool PodBreaksShots(int level) { return level >= DroneTypes.FromOld(5); }
    public const int ClusterMinis = 4;                     // CLUSTER SWARM (Missile Pod + Split)
    public const float MiniDamage = .45f, MiniBlast = .32f, MiniSpeed = 6.5f, MiniLife = 1.6f;

    // ---- SENTRY (a gun): drops off where you lift to pause and fires from there. Enemy shots knock it out. ----
    public static readonly int[] SentryHits = DroneTypes.SpreadInts(new[] { 0, 3, 5, 5, 5, 6, 8 });
    public static readonly int[] SentryCount = DroneTypes.SpreadInts(new[] { 0, 1, 1, 1, 1, 2, 2 });
    public const float SentryBody = .3f, SentryBurst = 1.4f, SentryFly = 6f;
    public static bool SentryBursts(int level) { return level >= DroneTypes.FromOld(4); }

    // ---- MINE LAYER: a mine at every sharp turn of the ship; it bursts on an enemy's touch. ----
    public static readonly int[] MinesPerTurn = DroneTypes.SpreadInts(new[] { 0, 1, 1, 1, 2, 2, 3 });
    public static readonly float[] MineBlast = DroneTypes.Spread(new[] { 0f, .7f, .95f, .95f, .95f, 1.1f, 1.2f });
    public static readonly float[] MineTrigger = DroneTypes.Spread(new[] { 0f, .3f, .3f, .3f, .3f, .55f, .55f });
    public const float MineDamage = 1.5f, MineDrift = .9f, MineFall = .35f;
    public const int MaxMines = 24;   // (12 before TWIN could lay more a turn: the oldest mine was dropped to make room)
    public static bool MinesDrift(int level) { return level >= DroneTypes.FromOld(3); }
    public static bool MinesClear(int level) { return level >= DroneTypes.FromOld(5); }
    // NAPALM FIELD (Mine Layer + Burn): a burst leaves a burning pool.
    public const float PoolRadius = .85f, PoolSeconds = 4f, PoolRepel = 1.2f;

    // ---- the turn detector (Mine Layer; the Orbit Blade's Mastery) ----
    public const float TurnDegrees = 70f, TurnMinSpeed = 2.2f, TurnSpacing = .35f;

    // ---- MAGNET (a weak gun): widens the ship's own dust pull (DustReach: the reach below is added to its base radius, capped) and pulls the other pickups in from far; L4 bends near shots away; Mastery catches and throws them. ----
    public static readonly float[] MagnetReach = DroneTypes.Spread(new[] { 0f, 1.4f, 2.1f, 2.1f, 2.1f, 99f, 99f });
    public const float MagnetPullSpeed = 7f, MagnetShotDamage = .5f;
    public static bool MagnetChests(int level) { return level >= DroneTypes.FromOld(3); }
    public static bool MagnetBends(int level) { return level >= DroneTypes.FromOld(4); }
    public static bool MagnetCatches(int level) { return level >= DroneTypes.MasteryLevel; }
    public const float BendReach = 1.3f, BendPush = 2.4f, CatchReach = .9f;
    public const int CatchMax = 6;

    // ---- MEDIC (a gun): every N drone kills banks a quarter heart (four make a heart: healed, or banked at full). ----
    public static readonly int[] MedicKills = DroneTypes.SpreadInts(new[] { 0, 25, 20, 16, 12, 12, 8 });
    public static bool MedicShimmer(int level) { return level >= DroneTypes.FromOld(5); }
    public const float ShimmerSeconds = 4f;

    // ---- FROST ROUNDS: each hit slows a little, up to the cap; L5 a fully slowed small enemy freezes solid. ----
    public static readonly float[] FrostCap = DroneTypes.Spread(new[] { 0f, .25f, .30f, .40f, .45f, .50f, .60f });
    public const float FrostPerHit = .1f, FrostSeconds = 1.5f, FrostFreezeSeconds = 1.6f;
    public static bool FrostFreezes(int level) { return level >= DroneTypes.FromOld(5); }

    // ---- BURN: hits set enemies alight for BurnSeconds; L3 the fire spreads to an enemy it touches; L5 a burning kill spreads. ----
    public static readonly float[] BurnDps = DroneTypes.Spread(new[] { 0f, .3f, .45f, .45f, .6f, .6f, .75f });
    public const float BurnSeconds = 2f, BurnTick = .25f, BurnTouch = .55f, BurnSpreadReach = 1.3f;
    public static bool BurnTouchSpreads(int level) { return level >= DroneTypes.FromOld(3); }
    public static bool BurnKillSpreads(int level) { return level >= DroneTypes.FromOld(5); }

    // ---- GRAVITY: hits tug nearby small enemies inward (L4 medium too); L5 a kill leaves a small black hole. ----
    public static readonly float[] GravityReach = DroneTypes.Spread(new[] { 0f, 1f, 1.4f, 1.4f, 1.4f, 1.6f, 1.8f });
    public static readonly float[] GravityPull = DroneTypes.Spread(new[] { 0f, .35f, .35f, .55f, .55f, .6f, .7f });
    public const float TugSeconds = .3f, HoleSeconds = 1.4f, HoleRadius = .6f;
    public static bool GravityMedium(int level) { return level >= DroneTypes.FromOld(4); }
    public static bool GravityHole(int level) { return level >= DroneTypes.FromOld(5); }

    // ---- TIME SHARD: as you lift to pause the drones fire one last burst that hangs in the frozen air. ----
    public static readonly int[] ShardBullets = DroneTypes.SpreadInts(new[] { 0, 3, 4, 6, 8, 10, 12 });
    public static bool ShardFan(int level) { return level >= DroneTypes.FromOld(5); }

    // ---- ECHO: every Nth volley fires again from the ship as a ghost copy. ----
    public static readonly int[] EchoEvery = DroneTypes.SpreadInts(new[] { 0, 4, 4, 3, 3, 2, 2 });
    public static float EchoDamage(int level) { return level >= DroneTypes.FromOld(2) ? 1f : .5f; }
    public static bool EchoCarriesMods(int level) { return level >= DroneTypes.FromOld(4); }

    // ---- what each type does at a level (the card, the catch line) ----
    static readonly string[][] lines =
    {
        new[] { "ONE SAW BLADE CIRCLES THE SHIP", "A BIGGER SAW BLADE CIRCLES THE SHIP", "A BIG BLADE, SPINNING FASTER", "A WIDER RING, A HARDER CUT", "TWO BLADES, BIGGER AND FASTER", "EVERY 3 TURNS THE BLADES FLING OUT" },
        new[] { "LIFT TO PAUSE: IT DROPS OFF AS A TURRET", "THE TURRET TAKES 5 HITS", "THE TURRET FIRES FASTER", "KNOCKED OUT, IT BURSTS: SHOTS CLEARED", "TWO TURRETS: YOUR LAST TWO PAUSES", "TWO TURRETS, 8 HITS, FASTER STILL" },
        new[] { "SOAKS 6 SHOTS, THEN BURSTS IN A RING", "SOAKS SHOTS FROM A WIDER AREA", "BURSTS AFTER 5, A WIDER RING", "THE RING STUNS MEDIUM ENEMIES TOO", "BURSTS AFTER 3, TWICE THE RADIUS", "EVERY BURST SWEEPS TO THE SCREEN EDGE" },
        new[] { "A PLATE TURNS TO BLOCK INCOMING SHOTS", "A WIDER PLATE BLOCKS INCOMING SHOTS", "THE PLATE TURNS FASTER", "REFLECTS WHAT IT BLOCKS AT ENEMIES", "A SECOND PLATE ON THE OPPOSITE SIDE", "BLOCKED SHOTS HOME BACK AT ENEMIES" },
        new[] { "2 HOMING MISSILES A VOLLEY", "2 MISSILES, FIRE RATE +25%", "3 HOMING MISSILES A VOLLEY", "3 MISSILES, BLAST +60%", "4 MISSILES; BLASTS BREAK SHOTS", "5 MISSILES; BLASTS BREAK SHOTS" },
        new[] { "ENEMY IN ITS LANE: LOCKS ON, FIRES A BEAM", "LOCKS ON FASTER", "A WIDER BEAM", "THE BEAM PIERCES ITS WHOLE LANE", "2X LOCK-ON; THE BEAM CLEARS SHOTS", "3X LOCK-ON, THE WIDEST BEAM" },
        new[] { "ENEMIES CROSSING ITS RING ARE ZAPPED", "A WIDER RING; ZAPS CHAIN TO 1", "ZAPS CHAIN TO 2 MORE", "STRONGER ZAPS, CHAIN TO 3", "THE WIDEST RING, CHAINS TO 4", "THE WIDEST RING, CHAINS TO 5" },
        new[] { "A MINE AT EVERY SHARP TURN YOU MAKE", "MINES WITH A BIGGER BLAST", "MINES DRIFT TOWARD THE NEAREST ENEMY", "2 MINES AT EVERY SHARP TURN", "NEAR MISSES TRIGGER; BLASTS CLEAR SHOTS", "3 MINES A TURN; BLASTS CLEAR SHOTS" },
        new[] { "DUST PULL RANGE +" + MagnetReach[DroneTypes.FromOld(1)].ToString("0.0") + "; WEAK SHOT", "DUST PULL RANGE +" + MagnetReach[DroneTypes.FromOld(2)].ToString("0.0") + "; WEAK SHOT", "ALSO PULLS IN CHESTS AND VAULTS", "ENEMY SHOTS NEAR YOU BEND AWAY", "DUST FROM NEAR THE WHOLE SCREEN; PICKUPS TOO", "CATCHES CLOSE SHOTS, THROWS THEM ON A PAUSE" },
        new[] { "EVERY 25 DRONE KILLS: 1/4 HEART", "EVERY 20 DRONE KILLS: 1/4 HEART", "EVERY 16 DRONE KILLS: 1/4 HEART", "EVERY 12 DRONE KILLS: 1/4 HEART", "EVERY 12 KILLS; FULL HEALTH: A SHIMMER", "EVERY 8 KILLS; FULL HEALTH: A SHIMMER" },
        new[] { "HITS SLOW ENEMIES, UP TO 25%", "HITS SLOW ENEMIES, UP TO 30%", "HITS SLOW ENEMIES, UP TO 40%", "HITS SLOW ENEMIES, UP TO 45%", "UP TO 50%; SMALL ONES FREEZE SOLID", "UP TO 60%; SMALL ONES FREEZE SOLID" },
        new[] { "HITS SET ENEMIES ALIGHT FOR 2 S", "HOTTER FIRE", "THE FIRE SPREADS TO WHAT IT TOUCHES", "HOTTER STILL; THE FIRE SPREADS", "A BURNING KILL SETS ITS NEIGHBOURS ALIGHT", "THE HOTTEST FIRE; KILLS SPREAD IT" },
        new[] { "HITS TUG NEARBY SMALL ENEMIES IN", "A WIDER TUG", "A STRONGER TUG", "TUGS MEDIUM ENEMIES TOO", "A KILL LEAVES A SMALL BLACK HOLE", "A WIDER TUG, A HUNGRIER HOLE" },
        new[] { "3 SHOTS HANG IN FROZEN TIME AS YOU PAUSE", "4 SHOTS HANG IN FROZEN TIME", "6 SHOTS HANG IN FROZEN TIME", "8 SHOTS HANG IN FROZEN TIME", "10 SHOTS, RELEASED IN A FAN", "12 SHOTS, RELEASED IN A FAN" },
        new[] { "EVERY 4TH VOLLEY FIRES AGAIN AS A GHOST", "EVERY 4TH VOLLEY; ECHOES HIT FULL", "EVERY 3RD VOLLEY ECHOES", "ECHOES CARRY YOUR SHOT MODS", "EVERY 2ND VOLLEY ECHOES", "EVERY 2ND VOLLEY, MODS AND ALL" },
    };

    // the row of a type in `lines` (written in the old wave-2 order: the retired Shield Warden and Medic keep their rows)
    static int LineIndex(DroneType t)
    {
        switch (t)
        {
            case DroneType.OrbitBlade: return 0; case DroneType.Sentry: return 1; case DroneType.NovaPulse: return 2; case DroneType.MissilePod: return 4;
            case DroneType.Lance: return 5; case DroneType.TeslaCoil: return 6; case DroneType.MineLayer: return 7; case DroneType.Magnet: return 8;
            case DroneType.FrostRounds: return 10; case DroneType.Burn: return 11; case DroneType.Gravity: return 12; case DroneType.TimeShard: return 13; case DroneType.Echo: return 14;
        }
        return -1;
    }

    public static string Line(DroneType t, int level)
    {
        // (the lines were written for L1..L5 + the Mastery: a level reads the line of the old step it plays as, DroneTypes.ToOld)
        string filled = FilledLine(t, level);
        if (filled != null) return filled;
        int l = Mathf.Clamp(DroneTypes.ToOld(level), 1, DroneTypes.LegacyMax + 1) - 1;
        int i = LineIndex(t);
        if (i >= 0 && i < lines.Length) return lines[i][l];
        switch (t)
        {
            case DroneType.BuzzsawHalo: return "BLADES FLY OUT, BOUNCE, AND COME HOME";
            case DroneType.StormFront: return "CHAINS TO 6; THE RING GROWS PER ENEMY";
            case DroneType.ClusterSwarm: return "EACH MISSILE BURSTS INTO 4 SEEKERS";
            case DroneType.Railgun: return "A FULL-SCREEN BEAM PIERCES ALL, CLEARS SHOTS";
        }
        return "";
    }

    // ENEMIES GET TOUGHER WITH THE SQUAD (DroneBuild.HiddenPowerAtoms): what PlayerPower cannot already see, in shot-atom
    // levels. A form's levels are core levels (counted there); a shot mod or a squad perk is one a level, like Big Shot;
    // a fusion its hidden part's levels plus the fusion bonus.
    public static float HiddenPower(DroneType t, int level, int partA, int partB)
    {
        if (!DroneTypes.IsWave2(t)) return 0f;
        switch (DroneTypes.ClassOf(t))
        {
            case DroneClass.Shot: case DroneClass.Perk: return level;
            case DroneClass.Evolution: return level + DroneBuild.FusionPowerBonus;
            case DroneClass.Fusion: return 3 + DroneBuild.FusionPowerBonus;
        }
        return 0f;
    }
}

// ================================ PURE MODELS (no scene, a fake clock: DroneWave2Test drives them) ================================

// A sharp turn of the ship: its heading swung by at least TurnDegrees while flying at least TurnMinSpeed, and at least
// TurnSpacing travelled since the last one (in space, not time: no timer). The Mine Layer drops its mines on it; the Orbit
// Blade's Mastery counts them.
public struct TurnDetector
{
    Vector2 last, heading;
    bool started, hasHeading;
    float travel;
    public int Turns;

    public void Reset() { started = false; hasHeading = false; travel = 0f; Turns = 0; }

    // The ship is at `p` after `dt` seconds; true on a sharp turn.
    public bool Step(Vector2 p, float dt)
    {
        if (!started) { started = true; last = p; return false; }
        Vector2 d = p - last;
        last = p;
        if (dt <= 0f) return false;
        float dist = d.magnitude;
        travel += dist;
        if (dist / dt < DroneWave2Tuning.TurnMinSpeed || dist < 1e-5f) return false;
        Vector2 dir = d / dist;
        if (!hasHeading) { heading = dir; hasHeading = true; return false; }
        float swing = Vector2.Angle(heading, dir);
        // the heading follows the flight (a slow curve never adds up to a turn: it is measured against the recent heading)
        heading = Vector2.Lerp(heading, dir, .35f).normalized;
        if (swing < DroneWave2Tuning.TurnDegrees * .5f) return false;
        // a sharp swing in one step, or the heading fully reversed
        if (swing < DroneWave2Tuning.TurnDegrees && Vector2.Dot(heading, dir) > -.2f) return false;
        if (travel < DroneWave2Tuning.TurnSpacing) return false;
        travel = 0f;
        heading = dir;
        Turns++;
        return true;
    }
}

// ORBIT BLADE: the blades' angle round the ship (one shared clock, the second blade opposite).
public struct BladeRing
{
    public float Angle;      // degrees
    public float Fling;      // Mastery: 0 home .. 1 at the screen edge and back (FlingSeconds)
    public bool Flinging;
    public int TurnsSeen;

    public void Step(float dt, int level, int turnsNow)
    {
        Angle = Mathf.Repeat(Angle + DroneWave2Tuning.BladeSpin[Mathf.Clamp(level, 0, DroneTypes.MasteryLevel)] * dt, 360f);
        if (level >= DroneTypes.MasteryLevel && !Flinging && turnsNow - TurnsSeen >= DroneWave2Tuning.FlingEveryTurns)
        {
            TurnsSeen = turnsNow;
            Flinging = true;
            Fling = 0f;
        }
        if (level < DroneTypes.MasteryLevel) TurnsSeen = turnsNow;
        if (Flinging)
        {
            Fling += dt / DroneWave2Tuning.FlingSeconds;
            if (Fling >= 1f) { Fling = 0f; Flinging = false; }
        }
    }

    // How far out the blades are, x the ring (a boomerang: out to `edge` and home).
    public float Reach(float ring, float edge)
    {
        if (!Flinging) return ring;
        float k = Mathf.Sin(Fling * Mathf.PI);
        return Mathf.Lerp(ring, Mathf.Max(ring, edge), k);
    }

    public static float BladeAngle(float angle, int blade, int count) { return angle + 360f * blade / Mathf.Max(1, count); }
    public static Vector2 At(Vector2 centre, float degrees, float radius)
    {
        float r = degrees * Mathf.Deg2Rad;
        return centre + new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * radius;
    }
}

// SHIELD WARDEN: the plate's angle, turning (at its rate, never a snap) toward the nearest incoming shot.
public struct PlateTurn
{
    public float Angle;   // degrees round the ship (90 = straight up)

    public void Step(float dt, float turnRate, bool hasTarget, float targetAngle)
    {
        if (!hasTarget || dt <= 0f) return;
        Angle = Mathf.MoveTowardsAngle(Angle, targetAngle, turnRate * dt);
    }

    // Does the plate (centre angle `plate`, half width `arc`) cover a point at `pointAngle`, `dist` from the ship?
    public static bool Covers(float plate, float arc, float pointAngle, float dist, float ring, float thick)
    {
        if (Mathf.Abs(dist - ring) > thick) return false;
        return Mathf.Abs(Mathf.DeltaAngle(plate, pointAngle)) <= arc;
    }
}

// NOVA PULSE: the shots soaked toward the next burst.
public struct NovaCharge
{
    public int Soaked;
    public int Bursts;
    // One more shot soaked; true when it bursts (the count starts over).
    public bool Soak(int level)
    {
        Soaked++;
        if (Soaked < DroneWave2Tuning.NovaBurstAfter[Mathf.Clamp(level, 1, DroneTypes.MasteryLevel)]) return false;
        Soaked = 0;
        Bursts++;
        return true;
    }
    public float Fill(int level) { return Mathf.Clamp01(Soaked / (float)DroneWave2Tuning.NovaBurstAfter[Mathf.Clamp(level, 1, DroneTypes.MasteryLevel)]); }
}

// LANCE: the lock. It charges only while an enemy sits in the lane, drains when the lane is empty, fires on a full lock and
// starts over (no timer: an empty lane never fires).
public struct LanceLock
{
    public float Charge;   // seconds
    public int Fired;
    public bool Step(float dt, bool enemyInLane, float lockSeconds)
    {
        if (dt <= 0f) return false;
        Charge = enemyInLane ? Charge + dt : Mathf.Max(0f, Charge - dt * 2f);
        if (Charge < lockSeconds) return false;
        Charge = 0f;
        Fired++;
        return true;
    }
    public float Glow(float lockSeconds) { return lockSeconds > 0f ? Mathf.Clamp01(Charge / lockSeconds) : 0f; }
}

// MEDIC / AEGIS: kills (or blocks) toward the next quarter heart; four quarters a heart.
public struct QuarterBank
{
    public int Count, Quarters;
    // One more; true when it banks a quarter.
    public bool Add(int every)
    {
        if (every <= 0) return false;
        Count++;
        if (Count < every) return false;
        Count = 0;
        Quarters++;
        return true;
    }
    // A whole heart is ready (taken).
    public bool TakeHeart()
    {
        if (Quarters < 4) return false;
        Quarters -= 4;
        return true;
    }
}

// ECHO: every Nth volley of the squad fires again.
public struct EchoCount
{
    public int Volleys;
    public bool Volley(int level)
    {
        int every = DroneWave2Tuning.EchoEvery[Mathf.Clamp(level, 0, DroneTypes.MasteryLevel)];
        if (every <= 0) return false;
        Volleys++;
        if (Volleys < every) return false;
        Volleys = 0;
        return true;
    }
}

// TENTH-OF-A-SECOND-FREE ENTRY TRACKING (Tesla Coil): which bodies are inside a ring now; an entry is a body inside that
// was not inside on the step before. Fixed capacity, ids (instance ids), no allocation.
public sealed class EntryTracker
{
    readonly int[] inside, next;
    int count, nextCount;
    public EntryTracker(int capacity) { inside = new int[capacity]; next = new int[capacity]; }
    public void Begin() { nextCount = 0; }
    // `id` is inside this step; true when it just crossed in.
    public bool Mark(int id)
    {
        if (nextCount < next.Length) next[nextCount++] = id;
        for (int i = 0; i < count; i++) if (inside[i] == id) return false;
        return true;
    }
    public void End()
    {
        for (int i = 0; i < nextCount; i++) inside[i] = next[i];
        count = nextCount;
    }
    public int Inside { get { return count; } }
    public void Clear() { count = nextCount = 0; }
}

// FROST: the slow on one enemy. Each hit adds FrostPerHit up to the cap; it wears off FrostSeconds after the last hit.
public struct FrostSlow
{
    public float Slow, Left;
    public void Hit(float cap)
    {
        Slow = Mathf.Min(cap, Slow + DroneWave2Tuning.FrostPerHit);
        Left = DroneWave2Tuning.FrostSeconds;
    }
    public void Step(float dt)
    {
        if (Left <= 0f) return;
        Left -= dt;
        if (Left <= 0f) { Left = 0f; Slow = 0f; }
    }
    public bool Full(float cap) { return cap > 0f && Slow >= cap - 1e-4f; }
}

// BURN: damage over BurnSeconds, dealt in BurnTick steps (the hearts move in quarters, so it lands in chunks).
public struct BurnDot
{
    public float Dps, Left, Bank;
    public void Ignite(float dps) { Dps = Mathf.Max(Dps, dps); Left = DroneWave2Tuning.BurnSeconds; }
    // The damage due this step (whole shots); 0 most steps.
    public float Step(float dt)
    {
        if (Left <= 0f || dt <= 0f) return 0f;
        float d = Mathf.Min(dt, Left);
        Left -= d;
        Bank += Dps * d;
        if (Bank < Dps * DroneWave2Tuning.BurnTick - 1e-5f && Left > 0f) return 0f;
        float due = Bank;
        Bank = 0f;
        if (Left <= 0f) Dps = 0f;
        return due;
    }
    public bool Burning { get { return Left > 0f; } }
}

// MISSILE: one homing step (turning at most `turn` degrees a second toward the target).
public static class Homing
{
    public static Vector2 Steer(Vector2 dir, Vector2 from, Vector2 target, float turn, float dt)
    {
        Vector2 want = target - from;
        if (want.sqrMagnitude < 1e-6f) return dir;
        float a = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, b = Mathf.Atan2(want.y, want.x) * Mathf.Rad2Deg;
        float c = Mathf.MoveTowardsAngle(a, b, turn * dt) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(c), Mathf.Sin(c));
    }
}
