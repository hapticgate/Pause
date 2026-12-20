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
        E("NeonComet", "picket", "PICKET", DroneType.Gunner, DroneType.Gunner, "STRAIGHT SHOTS", "STRAIGHT SHOTS"),
        E("VoltViper", "thunderhead", "THUNDERHEAD", DroneType.TeslaCoil, DroneType.TeslaCoil, "ZAPS THE CROWD", "ZAPS THE CROWD"),
        E("SolarFang", "solarmortar", "SOLAR MORTAR", DroneType.Burn, DroneType.Burn, "FIREBALL LOBS", "FIREBALL LOBS"),
        E("CrimsonHalo", "corona", "CORONA", DroneType.Corona, DroneType.Corona, "HEAT RING ROUND THE SHIP", "HEAT RING ROUND THE SHIP"),
        E("IonLancer", "lancer", "LANCER", DroneType.Lance, DroneType.Lance, "LOCKS, THEN BEAMS", "LOCKS, THEN BEAMS"),
        E("JadePhantom", "cryocaster", "CRYO CASTER", DroneType.FrostRounds, DroneType.FrostRounds, "ICE SHARDS", "ICE SHARDS"),
        E("GoldWarden", "sentry", "SENTRY", DroneType.Sentry, DroneType.Sentry, "AIMED GUARD FIRE", "AIMED GUARD FIRE"),
        E("Lightning", "falcon", "FALCON", DroneType.Hunter, DroneType.Hunter, "HUNTS THE NEAREST", "HUNTS THE NEAREST"),
        E("Ligher", "beacon", "BEACON", DroneType.NovaPulse, DroneType.NovaPulse, "SOAKS SHOTS, BURSTS", "SOAKS SHOTS, BURSTS"),
        E("Paranoid", "singularity", "SINGULARITY", DroneType.Gravity, DroneType.Gravity, "PULLS FOES IN", "PULLS FOES IN"),
        E("Ninja", "sawmoon", "SAW MOON", DroneType.OrbitBlade, DroneType.OrbitBlade, "ORBITING SAW", "ORBITING SAW"),
        E("Saboteur", "minelayer", "MINELAYER", DroneType.MineLayer, DroneType.MineLayer, "MINES ON TURNS", "MINES ON TURNS"),
        E("UFO", "scavenger", "SCAVENGER", DroneType.Magnet, DroneType.Magnet, "PULLS PICKUPS", "PULLS PICKUPS"),
        E("Dove", "tailgunner", "TAILGUNNER", DroneType.Sweeper, DroneType.Sweeper, "WIDE REAR FAN", "WIDE REAR FAN"),
        E("Turtle", "pinball", "PINBALL", DroneType.Pinball, DroneType.Pinball, "BOUNCES OFF THE EDGES", "BOUNCES OFF THE EDGES"),
        E("Paragon", "missilepod", "MISSILE POD", DroneType.MissilePod, DroneType.MissilePod, "HOMING MISSILES", "HOMING MISSILES"),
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
        return e.type;   // roster v3: every signature drone is live (nothing sits behind the drone_wave2 flag any more)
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
    public static Sprite Icon(int shipId) { return Resources.Load<Sprite>(DroneTypes.OwnArtRoot + DroneTypes.ArtKey(For(shipId).type) + "_L1"); }
}
