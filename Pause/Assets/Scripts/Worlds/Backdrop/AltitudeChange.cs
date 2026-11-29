using UnityEngine;

// ALTITUDE CHANGE, the run's side (docs/altitude-change.md; the knobs: AltitudeTuning; the state machine: AltitudePass).
//
// Stepped by WorldBackdrop every frame with its SCALED dt (0 while the world is frozen by PAUSE, a death or a cinematic), before
// the backdrop scrolls. It reads where the level is (WorldManager's level clock, the seconds to the boss), steps the pass and
// draws its result:
//   * the GROUND PLANE of the live backdrop set scaled by the pass's Scale about the view's centre (BackdropSet.SetGroundScale:
//     tiles, pinned pieces, sites, far layers, shadows, lights -- one factor for all, so nothing slides and every keep-out holds);
//   * the decorative landforms (CoverBoulder) drawn on that same scaled ground (GroundScale);
//   * the cloud veil and speed lines (AltitudeVeil);
//   * "DESCENDING" when the warning comes up (WorldBanner).
// The gameplay reads it back: PickupRules.StarDustRate (DustRate), EliteDirector (EliteGapRate, ConsumeEliteCall),
// WorldHazards (no weather event starts while Transitioning), LandingSites (sites off the zoomed view are not offered).
//
// Only a run's planet level dives (Application.isPlaying, a WorldManager with a level clock, not the tutorial, not Space, not
// the space leg, AltitudeTuning.Enabled): menus, the codex viewer, the cold open and every edit-mode backdrop test keep the
// ground exactly as it was.
public static class AltitudeChange
{
    static readonly AltitudePass pass = new AltitudePass();
    static BackdropSet set;
    static AltitudeVeil veil;
    static bool eliteCalled;

    // Tests: the situation instead of the game's (live run, level clock, boss), and the banner caught instead of shown.
    public static System.Func<AltitudeInput> InputOverride;
    public static System.Action<string> BannerOverride;
    public static int BannersShown;

    public static AltitudePass Pass => pass;
    public static AltitudeVeil Veil => veil;
    public static AltitudePhase Phase => pass.Phase;

    // How much larger the live ground is drawn than at cruise (1 at cruise, in menus, in Space, with the switch off).
    public static float GroundScale => set != null && set.Root != null ? pass.Scale : 1f;
    public static bool Low => pass.Phase == AltitudePhase.Low;
    public static bool Transitioning => pass.Moving;
    public static float Depth => set != null ? pass.Depth : 0f;

    // Star dust is released this many times as fast (PickupRules.StarDustRate): LowDustRate down low, eased in with the depth.
    public static float DustRate => Mathf.Lerp(1f, AltitudeTuning.LowDustRate, Depth);
    // The elite gap runs this many times as fast (EliteDirector): 1 / LowEliteGapScale down low.
    public static float EliteGapRate => 1f / Mathf.Lerp(1f, AltitudeTuning.LowEliteGapScale, Depth);

    // Once per pass, on reaching low altitude: true when the elite director should bring the next elite in now, off a site
    // right under the ship (it then cuts its countdown to LowEliteLeadSeconds). Called only while no elite is alive.
    public static bool ConsumeEliteCall()
    {
        if (pass.Phase != AltitudePhase.Low || eliteCalled) return false;
        eliteCalled = true;
        return true;
    }

    // One frame (WorldBackdrop.Step), dt already scaled.
    public static void Step(WorldBackdrop wb, float dt)
    {
        var current = wb != null ? wb.Current : null;
        if (current != set)
        {
            // a new set: a world change, the run's first, a scene: start this visit at cruise
            Reset();
            set = current;
            pass.Begin(current != null ? current.Spec.world : null);
        }
        if (set == null) return;
        var input = InputOverride != null ? InputOverride() : Read(set.Spec.world);
        if (!AltitudeTuning.Enabled) input.live = false;   // the switch wins over everything (a pass under way climbs back out)
        if (pass.Step(dt, input))
        {
            BannersShown++;
            if (BannerOverride != null) BannerOverride(AltitudeTuning.WarnBanner);
            else if (Application.isPlaying) WorldBanner.Show(AltitudeTuning.WarnBanner, AltitudeTuning.BannerSeconds);
            if (veil == null) veil = AltitudeVeil.For(set.Spec.world);
            if (veil != null) veil.Prepare();
        }
        set.SetGroundScale(pass.Scale);
        if (veil != null)
        {
            veil.Step(dt, pass, wb.transform.position, set.HalfWidth, set.HalfHeight);
            if (pass.Phase == AltitudePhase.Done) { veil.Release(); veil = null; }
        }
    }

    // What the game says right now.
    public static AltitudeInput Read(string world)
    {
        var i = new AltitudeInput { secondsLeft = float.PositiveInfinity };
        if (!AltitudeTuning.Enabled || !Application.isPlaying || startMenu.youAreInTutorial || string.IsNullOrEmpty(world)) return i;
        var wm = WorldManager.Instance;
        if (wm == null || !wm.HasLevelClock || WorldManager.InSpaceLeg || WorldManager.Current.displayName != world) return i;
        i.live = true;
        i.levelClock = wm.LevelClockSeconds;
        i.secondsLeft = wm.DistanceLeft > 0f ? wm.SecondsLeftInWorld : 0f;
        // low altitude ends (quickly) for the boss -- its warning or the fight -- the portal and every way out of the world
        i.forceClimb = BossEncounter.Running || BossWarning.Active || wm.PortalIsOpen || wm.DistanceLeft <= 0f ||
                       Planetfall.Live != null || Liftoff.Live != null || PortalArrival.Active;
        // nothing STARTS through an entry, a transition, a death or a cinematic (a running move just carries on, frozen if the world is)
        i.blocked = WorldEntry.Active || WorldTransition.InProgress || buttonClicks.playerDied || DeathCrash.Running ||
                    ShipPowerController.CinematicClearActive;
        return i;
    }

    // Back to cruise at once and everything let go (a new set, a scene change, tests).
    public static void Reset()
    {
        if (set != null && set.Root != null) set.SetGroundScale(1f);
        if (veil != null) veil.Release();
        veil = null;
        set = null;
        eliteCalled = false;
        pass.Begin(null);
    }
}
