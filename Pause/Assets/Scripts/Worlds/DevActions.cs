using UnityEngine;
using UnityEngine.SceneManagement;

// The FEATURE FLAGS page's DEV ACTIONS (FeatureFlagsPanel; developer mode only, DeveloperUnlocks.Enabled):
//
//   JUMP TO PORTAL DANGER 10   tests the ORBIT SLINGSHOT (PlanetSkip, OrbitSling) without flying a level and waiting a
//                              hundred seconds at the portal. In a run: the level's gateway opens now (WorldManager.
//                              DevOpenGateway: no boss; a lift-off or planetfall plays as usual) and, the moment its pressure
//                              starts (PortalPressure.Open), the portal clock jumps into PORTAL DANGER 10 (DANGER 9 survived)
//                              with only SlingAfterSeconds (~5.5 s) of it left, so the slingshot fires ~5.5 s later. A portal already
//                              waiting jumps at once. From the Options page (no run): ARMED, and the next run opens its
//                              gateway ArmedLeadSeconds after its level starts, then the same.
//   START GRAVITY PULL NOW     tests the GRAVITY RUN (GravityRun): the level jumps to the altitude change's warning
//                              ("DESCENDING", the cloud build-up), so the pull begins AltitudeTuning.WarnSeconds later. A pass
//                              already over is replayed (AltitudeChange.DevRestartPass). From the Options page, or on a world
//                              with no ground (Space): ARMED, and it fires on the next world with a pass.
//
// Both are refused outside developer mode, and an armed action is dropped the moment developer mode is off. Nothing is
// saved: an arm lives until it fires or the app quits. Editor / development builds: K and G do the same in a run.
public static class DevActions
{
    public const string JumpCaption = "JUMP TO PORTAL DANGER 10";
    public const string PullCaption = "START GRAVITY PULL NOW";
    public const float ArmedLeadSeconds = 2f;   // an armed run: its level flies this long before the gateway opens
    public const float DangerMargin = .05f;     // seconds into the DANGER number the jump lands
    public const string SlingOffResult = "ORBIT SLINGSHOT FLAG IS OFF: NOTHING TO JUMP TO";
    public const float SlingAfterSeconds = 5.5f;   // user: the jump forces the slingshot ~5-6 s later (DANGER 10's level nearly flown)

    public static bool DangerArmed { get; private set; }
    public static bool PullArmed { get; private set; }

    // What happened (tests, the page's status line).
    public static int DangerJumps { get; private set; }
    public static int GatewaysOpened { get; private set; }
    public static int Pulls { get; private set; }
    public static string LastResult { get; private set; }

    // Tests: the level clock jump caught instead of made (as DescentDev.SkipOverride).
    public static System.Action<float> ClockOverride;

    // The portal clock that lands in PORTAL DANGER `danger` with DANGER danger-1 survived.
    public static float SecondsForDanger(int danger)
    {
        return PortalPressure.GraceSeconds + PortalPressure.LevelSeconds * Mathf.Max(0, danger - 1) + DangerMargin;
    }

    // The portal clock that lands inside PORTAL DANGER 10 with only SlingAfterSeconds of it left: the slingshot fires that much
    // later (never before DANGER 10 itself starts).
    public static float SecondsForSling()
    {
        float start = SecondsForDanger(PlanetSkip.SlingDanger);
        return Mathf.Max(start, start - DangerMargin + PortalPressure.LevelSeconds - SlingAfterSeconds);
    }

    // ---------------------------------------------------------------- JUMP TO PORTAL DANGER 10

    public static bool JumpToSlingDanger()
    {
        if (!DeveloperUnlocks.Enabled) { Disarm(); LastResult = "DEVELOPER MODE IS OFF"; return false; }
        // the ORBIT SLINGSHOT flag off: no slingshot would ever fire, so the jump is refused (it used to open the gateway
        // and promise "SURVIVE IT FOR THE SLINGSHOT" anyway)
        if (!PlanetSkip.Enabled) { DangerArmed = false; LastResult = SlingOffResult; return false; }
        // a portal already waiting: straight in
        if (PortalPressure.Active) return ApplyDanger();
        DangerArmed = true;
        var wm = WorldManager.Instance;
        if (wm != null && wm.DevOpenGateway()) { GatewaysOpened++; LastResult = "PORTAL OPENING: DANGER 10 NEXT"; return true; }
        LastResult = wm != null && wm.PortalIsOpen ? "ARMED: DANGER 10 WHEN THE PORTAL OPENS" : "ARMED: NEXT RUN OPENS THE PORTAL AT DANGER 10";
        return true;
    }

    // PortalPressure.Open: the gateway's pressure has just started.
    public static void OnPortalOpened()
    {
        if (!DangerArmed) return;
        if (!DeveloperUnlocks.Enabled) { Disarm(); return; }
        if (!PlanetSkip.Enabled) { DangerArmed = false; LastResult = SlingOffResult; return; }
        ApplyDanger();
    }

    static bool ApplyDanger()
    {
        DangerArmed = false;
        PortalPressure.DevJumpTo(SecondsForSling());
        DangerJumps++;
        LastResult = "PORTAL DANGER " + PortalPressure.DangerNumber + ": SURVIVE IT FOR THE SLINGSHOT";
        return true;
    }

    // An armed run (DevActionsRunner, each frame; tests call it): once its level has flown ArmedLeadSeconds, the gateway.
    public static void Step(WorldManager wm)
    {
        if (!DangerArmed || wm == null) return;
        if (!DeveloperUnlocks.Enabled) { Disarm(); return; }
        if (!PlanetSkip.Enabled) { DangerArmed = false; LastResult = SlingOffResult; return; }
        if (wm.PortalIsOpen || !wm.HasLevelClock || wm.LevelClockSeconds < ArmedLeadSeconds) return;
        if (wm.DevOpenGateway()) { GatewaysOpened++; LastResult = "PORTAL OPENING: DANGER 10 NEXT"; }
    }

    // ---------------------------------------------------------------- START GRAVITY PULL NOW

    public static bool StartGravityPull()
    {
        if (!DeveloperUnlocks.Enabled) { Disarm(); LastResult = "DEVELOPER MODE IS OFF"; return false; }
        PullArmed = true;
        LastResult = WorldManager.Instance != null ? "GRAVITY PULL: ON THE NEXT GROUND" : "ARMED: GRAVITY PULL IN THE NEXT RUN";
        return true;
    }

    // DescentDev.Tick (AltitudeChange.Step, every frame of a world with ground): an armed pull fires here.
    // True when it moved the level clock (the caller's input for this frame is then stale: AltitudeChange.Step reads it again).
    public static bool TickPull(AltitudePass pass, string world, in AltitudeInput input)
    {
        if (!PullArmed) return false;
        if (!DeveloperUnlocks.Enabled) { Disarm(); return false; }
        if (pass == null || string.IsNullOrEmpty(world)) return false;
        if (!input.live || input.blocked || input.bossNear || input.forceClimb) return false;
        var plan = AltitudeTuning.For(world);
        if (!plan.Valid) return false;   // (Space: no ground; the next world)
        var phase = pass.Phase;
        if (phase == AltitudePhase.Warn || phase == AltitudePhase.Dive) { PullArmed = false; return false; }   // already on its way
        if (phase == AltitudePhase.Done || phase == AltitudePhase.Low || phase == AltitudePhase.Climb || phase == AltitudePhase.Stall)
        {
            if (phase != AltitudePhase.Done) return false;   // a pass under way: let it finish first
            AltitudeChange.DevRestartPass();
        }
        PullArmed = false;
        Pulls++;
        SetClock(plan.diveAt - AltitudeTuning.WarnSeconds);
        LastResult = "DESCENDING: THE PULL IN " + AltitudeTuning.WarnSeconds.ToString("0") + " S";
        return true;
    }

    static void SetClock(float clock)
    {
        if (ClockOverride != null) { ClockOverride(clock); return; }
        var wm = WorldManager.Instance;
        if (wm != null) wm.DevSetLevelClock(clock);
    }

    public static void Disarm() { DangerArmed = false; PullArmed = false; }

    public static void ResetCounters() { DangerJumps = GatewaysOpened = Pulls = 0; LastResult = null; }
}

// Ticks an armed DANGER 10 jump in the run scene (and, in the editor / a development build, K and G in a run).
public class DevActionsRunner : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "gameS1" || !DeveloperUnlocks.Available) return;
        if (FindFirstObjectByType<DevActionsRunner>() != null) return;
        new GameObject("~DevActions").AddComponent<DevActionsRunner>();
    }

    void Update()
    {
        DevActions.Step(WorldManager.Instance);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Keys();
#endif
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    static void Keys()
    {
        if (!DeveloperUnlocks.Enabled) return;
        if (Input.GetKeyDown(KeyCode.K)) DevActions.JumpToSlingDanger();
        if (Input.GetKeyDown(KeyCode.G)) DevActions.StartGravityPull();
    }
#endif
}
