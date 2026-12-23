using UnityEngine;
using UnityEngine.SceneManagement;

// Clears transient gameplay state whenever a non-gameplay scene loads.
//
// buttonClicks.playerDied is a static and Time.timeScale is global. moveBackGround
// parks timeScale at 0 on death, so without a reset the menu would inherit a
// frozen clock and a stale "dead" flag and come up unresponsive.
public static class GameStateReset
{
    static readonly string[] GameplayScenes = { "gameS1" };

    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    // A scene is gone (the run's, the menu's): the world art its loaders sliced is let go before the load's own
    // asset sweep, so one run's textures are not carried into the next.
    static void OnSceneUnloaded(Scene scene)
    {
        WorldArtCaches.Leave();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) { WorldArtPreload.SceneLoaded(scene.name, true); AssetSweep.Drop(); }   // the load freed the unused assets itself
        if (System.Array.IndexOf(GameplayScenes, scene.name) >= 0) return;
        Clear();
    }

    // Safe to call from anywhere; also used when leaving a run deliberately.
    public static void Clear()
    {
        // The altitude change lets go first (a pass, its speed hold, its threat, its cues): this runs before the way out's
        // scene load lands, and the timeScale / dead flag cleared below would otherwise let a dead run's pass run on.
        AltitudeChange.LeaveRun();
        Time.timeScale = 1f;
        buttonClicks.playerDied = false;
        startMenu.playerDied = false;
        ReviveOffer.Reset();   // a revive card or the wait for the resume press never outlives its run
        // The practice-run flag must not leak into a real run.
        startMenu.youAreInTutorial = false;

        // collisionDetection.lifeCounter/atomCheck/invTimer/cloakTimer are statics too,
        // and the shop's own ship1-ship3 (authored in shopS6 with the same
        // gameplay components as the player ship) read lifeCounter through
        // lifeControler. Without this, a damaged hull (scorched sprite,
        // ShipDamageFx's fire and sparks) would show in the dock, which only
        // ever shows healed, ready-to-fly ships.
        collisionDetection.lifeCounter = 0;
        HealBank.Reset();   // the banked green atoms are a run's
        collisionDetection.atomCheck = false;
        collisionDetection.invTimer = 0f;
        collisionDetection.cloakTimer = 0f;
        SpeedRamp.ResetBoost();
        PortalPressure.Reset();
        AdaptiveDifficulty.Reset();
        PlayerInvuln.Reset();
        AtomFusions.RestoreAftershock();   // a scaled shockwave radius must not outlive the run
        // A Replay pins its world after this; any other way out drops it.
        WorldManager.ClearReplayWorld();
    }
}
