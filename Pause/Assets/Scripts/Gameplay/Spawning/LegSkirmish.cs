using UnityEngine;

// The skirmish on the flight between planets (user-approved 2026-11-30, space_leg_flight_timeline_v3): while the ship flies
// toward the next planet after a lift-off (LiftoffTimeline: SkirmishFrom .. ClearAt), three light waves of the DESTINATION
// world's regulars come in -- a taste of what's next -- building as the planet grows:
//
//   wave 1  7.6                   a tier-1 scout wing (a tier-1 pilot comes as a wing of 2+, enmiesOnBoard)
//   wave 2  9.8, 10.1             a tier-2 fighter, then another scout wing
//   wave 3  12.0, 12.4, 12.8      two tier-2 fighters and the world's alien
//
// About eight ships in all: light, a taste.
//
// No elites, no boss, no rails or rail mines, no rocks, no new hazard types: only these, through the spawner's own placement
// (enmiesOnBoard.SpawnLeg: density, lane, pilots' airspace), so they fly, shoot, die, score and drop exactly as in a level.
// Every other spawner stays suspended for the whole leg (Liftoff.SuspendsSpawning); pilots are admitted only inside the window
// (PilotAirspace.MustClear). They come in on the half AWAY from the leg landmark's edge (SpaceDirector.LandmarkSide), around the
// planet. From ClearAt nothing new comes and stragglers carry on out, so the gateway's choice (ArriveAt) is never blocked.
//
// Stepped by Liftoff through its interlude; it allocates only when a wave spawns.
public static class LegSkirmish
{
    // ---- the waves (the lift-off's clock: seconds after the boss is over) ----
    public static readonly float[] SpawnAt = { 7.6f, 9.8f, 10.1f, 12.0f, 12.4f, 12.8f };
    // Per spawn: the fighter tier (0: the world's alien).
    public static readonly int[] Tier = { 1, 2, 1, 2, 2, 0 };
    // Per spawn: where across its half of the lane (0 the centre line .. 1 the lane's edge).
    public static readonly float[] Across = { .5f, .3f, .8f, .2f, .9f, .55f };
    // The lane half-width the spawns spread over (enmiesOnBoard.TrySpawnExtra's).
    public const float LaneReach = 2.2f;

    public static int Destination { get; private set; } = -1;
    public static int Spawned { get; private set; }
    public static int Asked { get; private set; }
    // The x the last wave member was asked at, and the landmark side it kept away from (tests).
    public static float LastX { get; private set; }
    public static float LastAwayFrom { get; private set; }
    static int next = int.MaxValue, warmed = int.MaxValue;
    static enmiesOnBoard spawner;
    static EnemyDef[] defs;

    // Spawns are let in now (a lift-off in its interlude, inside the window): pilots may enter the airspace.
    public static bool Admitting
    {
        get
        {
            var l = Liftoff.Live;
            return Destination >= 0 && l != null && l.State == Liftoff.Stage.Interlude && LiftoffTimeline.InSkirmish(l.Seconds);
        }
    }

    // Liftoff.Spawn: the leg toward `destination` (its roster) begins.
    public static void Begin(int destination)
    {
        Destination = destination;
        Spawned = Asked = 0;
        next = 0;
        warmed = 0;
        LastX = float.NaN;
        LastAwayFrom = 0f;
        spawner = Object.FindFirstObjectByType<enmiesOnBoard>();
        defs = new EnemyDef[SpawnAt.Length];
        for (int i = 0; i < defs.Length; i++)
            defs[i] = Tier[i] > 0 ? EnemyRoster.Fighter(destination, Tier[i]) : EnemyRoster.One(destination, EnemyRole.Alien);
    }

    public static void End()
    {
        Destination = -1;
        next = warmed = int.MaxValue;
        spawner = null;
        defs = null;
    }

    // Under the climb's clouds: the strips are sliced one a frame, so no wave stalls a frame.
    public static void WarmStep()
    {
        if (defs == null || warmed >= defs.Length) return;
        var d = defs[warmed++];
        if (d != null) EnemyArt.Frames(d);
    }

    // One interlude frame at the lift-off's clock `t`.
    public static void Step(float t)
    {
        if (defs == null) return;
        while (next < SpawnAt.Length && t >= SpawnAt[next])
        {
            int i = next++;
            if (!LiftoffTimeline.InSkirmish(t)) continue;      // (a long hitch past the window: that one is skipped)
            SpawnOne(i);
        }
    }

    static void SpawnOne(int i)
    {
        var def = defs[i];
        if (def == null) return;
        float away = LandmarkSideNow();
        float x = -away * Across[i] * RailInset.Lane(LaneReach);
        LastX = x;
        LastAwayFrom = away;
        Asked++;
        if (spawner != null && spawner.SpawnLeg(def, x)) Spawned++;
    }

    // The edge the leg landmark is on (or will take: the one opposite the sun).
    public static float LandmarkSideNow()
    {
        var wb = WorldBackdrop.Instance;
        var sd = wb != null && wb.Current != null ? wb.Current.Director as SpaceDirector : null;
        if (sd != null && sd.LandmarkShown != SpaceDirector.Landmark.None) return sd.LandmarkSide;
        return SpaceDirector.LandmarkSideFor(SpaceSunPick.Side);
    }
}
