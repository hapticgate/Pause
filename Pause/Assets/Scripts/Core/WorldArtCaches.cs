using UnityEngine;

// Lets go of one world's lazily made art when the run moves to another world, and of all of it when the run's scene goes.
//
// The lazy loaders keep what they slice in static tables (boss atlases and shot rims, enemy and elite strips, break
// pieces). They are emptied when the world changes (ArtWarm.Begin) and when a scene unloads; the engine's own sweep
// (AssetSweep, or the scene load) then frees whatever no live object still shows. Nothing in use is destroyed, and a
// loader asked again simply slices again. Only the boss's generated shot rims (HideAndDontSave, invisible to the
// sweep) are destroyed outright, once that boss is gone.
//
// Not released: art a whole session shares (ship sheets, pickups, explosions, hostile shot outlines and attack
// atlases, procedural shapes): a few small textures per world, made once.
public static class WorldArtCaches
{
    // The world whose art the tables hold now (-1: none, the next Enter releases nothing twice).
    public static int World { get; private set; } = -1;
    public static int Releases { get; private set; }

    // World `world` begins (the run's start, or a world change). Returns true when the tables were emptied.
    public static bool Enter(int world)
    {
        if (world == World) return false;
        bool had = World >= 0;
        World = world;
        if (!had) return false;   // the first world of a scene: Leave already emptied them
        Release();
        AssetSweep.Defer();       // freed at the next moment the view is covered
        return true;
    }

    // The run's scene is going: everything world-specific goes with it (the scene load sweeps).
    public static void Leave()
    {
        World = -1;
        Release();
    }

    public static void Release()
    {
        Releases++;
        DeathCrash.ForgetTargetFragments();
        BossArt.Release();
        FirstUseWarm.Release("boss:");
        EnemyArt.Release();
        EnemyDeathFlipbook.ReleaseCache();
        EliteArt.Release();
        LowBossEmergence.ReleaseFrames();   // a low boss's emergence flipbook
        GroundCannons.ReleaseArt();         // the altitude change's cannon sprites
    }

    // Tests.
    public static void Reset() { World = -1; Releases = 0; }
}
