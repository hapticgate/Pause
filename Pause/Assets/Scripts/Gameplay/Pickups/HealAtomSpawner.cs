using UnityEngine;
using UnityEngine.SceneManagement;

// Releases the green healing atom -- rarely, and only a couple of times per
// planet, so repairing is a lucky break rather than something to farm.
//
// EARLY HELP (user: "in early game drop more healing atom when player needs it"): in the run's first EarlyHelpWorlds worlds (counted
// from the world the run started in, on the first loop) a pilot who has lost a heart gets a NEED path instead of the lucky one: a heal
// atom comes NeedFirstSeconds after the loss (NeedLastHeartSeconds on the last heart), then every NeedGapSeconds while still damaged,
// always (NeedChance), up to NeedMaxPerWorld a world instead of two. HealScaling's thinning is not applied (the run is weak there anyway);
// AtomSpacing and the spawn-space rules and the boss fight's cap still hold. A full-health pilot, and every world after the early ones,
// get exactly the old rules.
public class HealAtomSpawner : MonoBehaviour
{
    // ---- early help (every number lives here) ----
    public const int EarlyHelpWorlds = 2;                       // the run's first two worlds (the one it starts in, and the next)
    public static readonly Vector2 NeedFirstSeconds = new Vector2(20f, 30f);        // after a heart is lost
    public static readonly Vector2 NeedLastHeartSeconds = new Vector2(12f, 18f);    // ... when only one heart is left
    public static readonly Vector2 NeedGapSeconds = new Vector2(35f, 55f);          // between atoms while still damaged
    public const float NeedChance = 1f;
    public const int NeedMaxPerWorld = 4;

    [Tooltip("Most heal atoms a single planet will ever release.")]
    public int maxPerWorld = 2;

    [Tooltip("Earliest it can appear, in seconds of active flight.")]
    public float firstChanceAfter = 60f;

    [Tooltip("Random gap between release attempts.")]
    public Vector2 gapSeconds = new Vector2(70f, 130f);

    [Tooltip("Chance an attempt actually spawns one. Keeps it from becoming " +
             "predictable even once the timer is up.")]
    [Range(0f, 1f)] public float chance = 0.6f;

    // Same clearance as the shared spawn point (SpawnAboveCamera).
    const float SpawnAboveTop = .5f;

    int spawnedThisWorld;
    int lastWorld = -1;
    float timer;
    int worldsThisRun = 1;        // worlds flown since the run began, this one included
    int lastLost;                 // hearts lost at the last look (collisionDetection.lifeCounter)
    float needTimer = float.PositiveInfinity;   // seconds of flight until the need path's next atom (infinity: not armed)

    public int WorldsThisRun { get { return worldsThisRun; } set { worldsThisRun = value; } }
    public bool EarlyHelp { get { return worldsThisRun <= EarlyHelpWorlds && RunLoop.Index == 0; } }

    void Start()
    {
        timer = firstChanceAfter;
        lastWorld = CurrentWorld();
        worldsThisRun = 1;
        lastLost = collisionDetection.lifeCounter;
        needTimer = float.PositiveInfinity;
    }

    static int CurrentWorld()
    {
        return WorldManager.Instance != null ? WorldManager.CurrentIndex : 0;
    }

    void Update() { Step(Time.deltaTime); }

    // One frame; dt explicit so a headless test can step a run (Time.deltaTime
    // is 0 outside Play mode; AtomSpacingTest drives it).
    public void Step(float dt)
    {
        // A new planet gets a fresh allowance.
        int world = CurrentWorld();
        if (world != lastWorld)
        {
            lastWorld = world;
            worldsThisRun++;
            spawnedThisWorld = 0;
            timer = firstChanceAfter;
            needTimer = float.PositiveInfinity;   // a new world re-arms the need path from scratch
        }

        if (FusionTestMode.Active) return;   // dev fusion test: spawnGoodStuff releases the combo's atoms itself
        if (buttonClicks.playerDied) return;

        // Count only while the world is actually moving, like every other timer.
        bool running = TouchInput.IsPressed || score.pauseCounter <= 0;
        if (!running) return;

        // EARLY HELP: a damaged pilot in the first worlds is on the need path (the lucky path below is for everyone else).
        int lost = collisionDetection.lifeCounter;
        if (EarlyHelp && lost > 0)
        {
            ArmNeed(lost);
            lastLost = lost;
            if (spawnedThisWorld >= NeedMaxPerWorld) return;
            needTimer -= dt * GravityRun.AtomRate * AdaptiveDifficulty.RecoveryScale;
            if (needTimer > 0f || !AtomSpacing.Ready) return;
            if (!BossEncounter.TryReserveHealAtom()) return;
            Release();
            needTimer = Random.Range(NeedGapSeconds.x, NeedGapSeconds.y);
            return;
        }
        lastLost = lost;
        if (!float.IsPositiveInfinity(needTimer)) timer = firstChanceAfter;   // leaving the need path (healed, or past the early worlds): the lucky timer starts fresh
        needTimer = float.PositiveInfinity;   // ... and the need path starts over at the next loss

        if (spawnedThisWorld >= maxPerWorld) return;

        timer -= dt * GravityRun.AtomRate * AdaptiveDifficulty.RecoveryScale * HealScaling.Rate;   // (x2 through the gravity run)   // rarer as the run's power rises (HealScaling)   // a struggling pilot gets it a bit sooner; the per-world cap is unchanged
        if (timer > 0f) return;
        // Another atom just went out (AtomSpacing): this one waits its turn
        // with its timer run out, then rolls as usual.
        if (!AtomSpacing.Ready) return;

        timer = Random.Range(gapSeconds.x, gapSeconds.y);

        // Damaged players need it; an undamaged one only gets one while the healing drone has room to bank it.
        if (collisionDetection.lifeCounter <= 0 && HealBank.Count >= HealBank.Max) return;
        if (Random.value > chance * HealScaling.Rate) return;
        // boss fight: at most BossEncounter.MaxHealAtomsPerFight in total
        if (!BossEncounter.TryReserveHealAtom()) return;

        Release();
    }

    // A heart was lost since the last look: the next need atom is due within NeedFirstSeconds (sooner on the last heart); an earlier
    // due time is never pushed back.
    void ArmNeed(int lost)
    {
        bool newLoss = lost > lastLost || float.IsPositiveInfinity(needTimer);
        if (!newLoss) return;
        bool lastHeart = ShipLives.Left <= 1;
        var range = lastHeart ? NeedLastHeartSeconds : NeedFirstSeconds;
        needTimer = Mathf.Min(needTimer, Random.Range(range.x, range.y));
    }

    // Releases one green atom just above the visible top on any screen (a fixed y 7 popped in already visible on 9:22+ phones),
    // clear of the enemies' footprints when there's room (SpawnSpace).
    void Release()
    {
        Vector2 half = Vector2.one * HealAtom.TargetDiameter * .5f;
        Vector3 at = SpawnSpace.PickupSpot(new Vector3(Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf), CameraFit.ViewTop + SpawnAboveTop, 0f), half, -RailInset.PickupLaneHalf, RailInset.PickupLaneHalf);
        SpawnFootprint.Attach(HealAtom.SpawnPooled(at), half, SpawnLayer.Pickup);
        spawnedThisWorld += GravityRun.ChargeAtom(AtomKind.Heal);
        AtomSpacing.Released();
        AtomSpawnBias.Released(AtomKind.Heal);   // (only marks the last kind: the green atom's own rate is untouched)
    }
}

public static class HealAtomBootstrap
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
        if (Object.FindFirstObjectByType<HealAtomSpawner>() != null) return;
        new GameObject("~HealAtomSpawner").AddComponent<HealAtomSpawner>();
    }
}
