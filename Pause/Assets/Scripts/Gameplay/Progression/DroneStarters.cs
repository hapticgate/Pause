using UnityEngine;

// EVERY SHIP STARTS WITH ITS OWN SIGNATURE DRONE (user, 2026-12-20: "the starter drone for each ship has a different attack, like
// Vampire Survivors characters each start with their own weapon"). The run's first drone is lit the moment the run is flying
// (DroneSquad.LightStarter): no starter core to catch, no plain Gunner to replace. It starts at LEVEL 1 and levels up through the
// normal picks. The extra dock drones a ship's colours buy (and a limit break adds) start as before: empty berths that the
// first picks fill with new types.
//
// ONE TABLE, ONE PLACE TO RE-MAP: Table maps a ship (its ShipId key) to
//   type      the drone type that flies TODAY (the closest drone the game has now)
//   fallback  the wave-1 type that flies instead while a wave-2 'type' is behind its flag (FeatureFlags.DroneWave2, DroneWave2.On)
//   v3Key     the planned v3 roster key (docs/drone-v3-design.md): names the dock art (Resources/StarterDrones/<v3Key>) and is
//             what 'type' becomes when v3 lands (change 'type', nothing else)
//   fallbackLine  the short line the dock shows while the fallback flies
//   v3Name    the name the dock card shows
//   line      the short flavour the dock card shows after the name (one 11-unit line: keep NAME + LINE under ~30 characters)
public static class DroneStarters
{
    public struct Entry
    {
        public string ship, v3Key, v3Name, line, fallbackLine;
        public DroneType type, fallback;
    }

    static Entry E(string ship, string v3Key, string v3Name, DroneType type, DroneType fallback, string line, string fallbackLine)
    {
        return new Entry { ship = ship, v3Key = v3Key, v3Name = v3Name, type = type, fallback = fallback, line = line, fallbackLine = fallbackLine };
    }

    public static readonly Entry[] Table =
    {
        E("NeonComet",  "picket",      "PICKET",       DroneType.Gunner,     DroneType.Gunner,   "STRAIGHT SHOTS", "STRAIGHT SHOTS"),
        E("VoltViper",  "thunderhead", "THUNDERHEAD",  DroneType.TeslaCoil,  DroneType.Arc,      "ZAPS THE CROWD", "CHAINS TO NEARBY FOES"),
        E("SolarFang",  "solarmortar", "SOLAR MORTAR", DroneType.Burn,       DroneType.BigShot,  "FIREBALL LOBS", "HARDER HITTING SHOTS"),
        E("CrimsonHalo","lancer",      "LANCER",       DroneType.Lance,      DroneType.Pierce,   "LOCKS, THEN BEAMS", "SHOTS PIERCE FOES"),
        E("IonLancer",  "prismring",   "PRISM RING",   DroneType.Lance,      DroneType.Pierce,   "LIGHT BEAM", "SHOTS PIERCE FOES"),
        E("JadePhantom","cryocaster",  "CRYO CASTER",  DroneType.FrostRounds,DroneType.Twin,     "ICE SHARDS", "TWO BULLETS A VOLLEY"),
        E("GoldWarden", "sentry",      "SENTRY",       DroneType.Sentry,     DroneType.Hunter,   "AIMED GUARD FIRE", "AIMS AT NEAREST FOE"),
        E("Lightning",  "falcon",      "FALCON",       DroneType.Hunter,     DroneType.Hunter,   "HUNTS THE NEAREST", "AIMS AT NEAREST FOE"),
        E("Ligher",     "corona",      "CORONA",       DroneType.NovaPulse,  DroneType.Arc,      "SOAKS SHOTS, BURSTS", "CHAINS TO NEARBY FOES"),
        E("Paranoid",   "singularity", "SINGULARITY",  DroneType.Gravity,    DroneType.Hunter,   "PULLS FOES IN", "AIMS AT NEAREST FOE"),
        E("Ninja",      "sawmoon",     "SAW MOON",     DroneType.OrbitBlade, DroneType.Sweeper,  "ORBITING SAW", "FANS SHOTS WIDE"),
        E("Saboteur",   "minelayer",   "MINELAYER",    DroneType.MineLayer,  DroneType.Crit,     "MINES ON TURNS", "CRITS DO TRIPLE DAMAGE"),
        E("UFO",        "scavenger",   "SCAVENGER",    DroneType.Magnet,     DroneType.Gunner,   "PULLS PICKUPS", "STRAIGHT SHOTS"),
        E("Dove",       "tailgunner",  "TAILGUNNER",   DroneType.Sweeper,    DroneType.Sweeper,  "WIDE REAR FAN", "FANS SHOTS WIDE"),
        E("Turtle",     "pinball",     "PINBALL",      DroneType.Ricochet,   DroneType.Ricochet, "BOUNCING SHOTS", "SHOTS BOUNCE"),
        E("Paragon",    "missilepod",  "MISSILE POD",  DroneType.MissilePod, DroneType.Split,    "HOMING MISSILES", "HITS BURST INTO SHARDS"),
    };

    // The table's row for a ship (Neon Comet's for an unknown id).
    public static Entry For(int shipId)
    {
        string key = ShipId.KeyOf(shipId);
        for (int i = 0; i < Table.Length; i++) if (Table[i].ship == key) return Table[i];
        return Table[0];
    }

    // What actually flies: the mapped type, or its wave-1 fallback while a wave-2 type is behind the flag.
    public static DroneType Resolve(Entry e)
    {
        return DroneTypes.IsWave2(e.type) && !DroneWave2.On ? e.fallback : e.type;
    }

    public static DroneType TypeFor(int shipId) { return Resolve(For(shipId)); }

    public static string NameFor(int shipId) { return For(shipId).v3Name; }
    public static string LineFor(int shipId) { return For(shipId).line; }

    // WHAT THE DOCK CARD SHOWS: the drone that will really fly (never one the run will not have). The v3 drone, its art and
    // line while its mapped type flies; the wave-1 fallback's own name, icon and line while a wave-2 type is behind its flag;
    // the plain gun in a run without the dust level-ups.
    public struct Shown { public string name, line; public Sprite icon; }
    public static Shown Display(int shipId)
    {
        var e = For(shipId);
        if (!RunLevel.On) return new Shown { name = DroneTypes.Name(DroneType.Gunner), line = "STRAIGHT SHOTS", icon = DroneTypes.Icon(DroneType.Gunner) };
        var type = Resolve(e);
        if (type == e.type) return new Shown { name = e.v3Name, line = e.line, icon = Icon(shipId) };
        return new Shown { name = DroneTypes.Name(type), line = e.fallbackLine, icon = DroneTypes.Icon(type) };
    }

    // The dock art: Resources/StarterDrones/<v3Key>; null when a ship has none (the dock draws its plain drone mark instead).
    public const string IconRoot = "StarterDrones/";
    public static Sprite Icon(int shipId) { return Resources.Load<Sprite>(IconRoot + For(shipId).v3Key); }
}
