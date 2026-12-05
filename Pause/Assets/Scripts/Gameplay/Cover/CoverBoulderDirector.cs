using UnityEngine;
using UnityEngine.SceneManagement;

// When a decorative boulder turns up (gameS1 only), and the one place the boulders are stepped from: docs/cover-boulders.md section 5.
//
// RULES (Blocked says which one stops a spawn):
//   * only at an AUTHORED SITE of the live backdrop layout (LandformSites), as its spot of the ground comes into view; at most one up
//   * none in the first FirstSeconds of a world (inside it: the 8 s calm start), none before the world's art is wired
//   * none during a boss (BossEncounter.Running), in its run-up (BossLeadSeconds), a planetfall / lift-off / portal arrival /
//     world entry, while a portal or planet waits, in the tutorial, after a death, in a cinematic ultimate
//   * a world change, a death, a boss or the scene ending fades the boulder out
//
// Stepped on running frames only (the same "flying" rule every hazard mover uses), so a frozen world freezes boulders.
public class CoverBoulderDirector : MonoBehaviour
{
    public static CoverBoulderDirector Instance { get; private set; }

    float worldSeconds;
    int world = -1;

    public float WorldSeconds => worldSeconds;

    void Awake() { Begin(); }

    // (edit-mode AddComponent skips Awake: tests call this)
    public void Begin()
    {
        Instance = this;
        CoverBoulders.Prewarm();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        CoverBoulders.Dispose();
    }

    static bool Flying => !buttonClicks.playerDied && (TouchInput.IsPressed || score.pauseCounter <= 0);

    void Update()
    {
        if (buttonClicks.playerDied && CoverBoulders.AliveAny > 0) CoverBoulders.DismissAll();
        if (!Flying || WorldEntry.Active) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Tick(dt);
        CoverBoulders.Step(dt);
    }

    // The backdrop variant (1..4) the boulders must blend into: tests set BackdropVariantOverride (> 0); in play it is the live
    // backdrop set's own variant, and only while that set is this world's (a cross-fade in progress counts as no match: 0).
    public static int BackdropVariantOverride = -1;
    public static int BackdropVariant(int worldIndex)
    {
        if (BackdropVariantOverride >= 0) return BackdropVariantOverride;
        var wb = WorldBackdrop.Instance;
        if (wb == null || wb.Current == null || worldIndex < 0 || worldIndex >= WorldManager.Worlds.Length) return 0;
        return wb.Current.Spec.world == WorldManager.Worlds[worldIndex].displayName ? wb.Current.Variant : 0;
    }

    public static int WorldOverride = -1;   // tests: the world the director believes it is in (>= 0)
    public static int CurrentWorld => WorldOverride >= 0 ? WorldOverride : WorldManager.Instance != null ? WorldManager.SpawnWorld : -1;

    // Why no boulder may spawn right now, or null.
    public static string Blocked(int worldIndex, float secondsInWorld)
    {
        if (CoverBoulders.Disabled) return "disabled";
        if (startMenu.youAreInTutorial) return "tutorial";
        if (worldIndex < 0) return "no world";
        if (buttonClicks.playerDied) return "dead";
        if (!CoverBoulderTable.Enabled(worldIndex) && !CoverBoulders.TestAnyWorld) return "no art";
        if (CoverBoulderTable.For(worldIndex).Mask(BackdropVariant(worldIndex)) == 0) return "backdrop";   // nothing blends into this backdrop
        if (CoverBoulders.AliveAny >= CoverBoulders.MaxAlive) return "alive";   // (one at a time)
        if (BossEncounter.Running) return "boss";
        if (Planetfall.SuspendsSpawning || Liftoff.SuspendsSpawning || PortalArrival.SuspendsSpawning || OrbitSling.SuspendsSpawning || WorldEntry.Active) return "transition";
        var wm = WorldManager.Instance;
        if (wm != null && wm.DistanceLeft > 0f && wm.SecondsLeftInWorld < CoverBoulders.BossLeadSeconds) return "boss soon";
        if (wm != null && wm.PortalIsOpen) return "portal";
        if (ShipPowerController.CinematicClearActive) return "cinematic";
        if (secondsInWorld < CoverBoulders.FirstSeconds) return "too early";
        return null;
    }

    // One running frame of scheduling (dt explicit for tests). STORY-DRIVEN: a landform only ever comes at an AUTHORED SITE of the
    // live backdrop layout (LandformSites, Backdrop3/v<n>/landforms.json), as that site's spot of the ground comes into view -- never
    // at a random time or a random place, and on every pass of the loop at the same spot. (It used to come every 45-90 s, at a random
    // x, whatever ground was under it: half over a river, across a road, over a painted prop's keep-out.)
    public void Tick(float dt)
    {
        int w = CurrentWorld;
        if (w != world)
        {
            // a new world: nothing of the old one stays
            world = w; worldSeconds = 0f;
            CoverBoulders.DismissAll();
        }
        worldSeconds += dt;
        if (BossEncounter.Running || Planetfall.SuspendsSpawning || Liftoff.SuspendsSpawning || PortalArrival.SuspendsSpawning || OrbitSling.SuspendsSpawning)
        {
            // a boss: OnBossBegin has faded it; a transition: it fades here
            if (!BossEncounter.Running && CoverBoulders.AliveAny > 0) CoverBoulders.DismissAll();
            return;
        }
        string why = Blocked(world, worldSeconds);
        if (why != null && why != "alive") return;   // (one up: SpawnAtSites still marks the sites it passes over)
        CoverBoulders.SpawnAtSites(world);
    }

    // The landform of an authored site (tests, previews): site `i` of the live layout at its next copy ahead of the view. Null: none.
    public CoverBoulder SpawnOne(int worldIndex)
    {
        return CoverBoulders.SpawnAtSites(worldIndex) > 0 ? CoverBoulders.First : null;
    }
}

public static class CoverBoulderDirectorBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "gameS1") return;
        if (CoverBoulderDirector.Instance != null) return;
        CoverBoulders.Dispose();   // (a stale pool of the last run)
        new GameObject("~CoverBoulderDirector").AddComponent<CoverBoulderDirector>();
    }
}
