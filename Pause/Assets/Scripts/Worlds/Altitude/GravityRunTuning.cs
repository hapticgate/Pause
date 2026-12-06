using UnityEngine;

// THE GRAVITY RUN's knobs (docs/altitude-change.md, "The gravity run"), all in one place. The gravity run is the low section
// of the altitude change from the PULL (the dive) until the BOSS APPROACH (the wind-down's "ASCENDING"; on a low boss world
// the denied climb's "ASCENDING"): an adrenaline rush. GravityRun reads these; nothing else holds a number for it.
public static class GravityRunTuning
{
    // ---- the clouds come in first (AltitudeClouds; user, 1.3.0: "the board is swallowed and clouds appear on the dive's
    // first frame -- jarring") ----
    // Over the last CloudBuildSeconds of "DESCENDING" the cover builds up under the ship: wisps first, then the banks
    // condensing through their dissolve steps (thin -> thick) while their alpha rises. Only once it is full does the pull
    // start (the dive's first frame) and the board sink into it (AltitudeSwallow). Never longer than the warning itself.
    public const float CloudBuildSeconds = 1.6f;
    public const float CloudWispShare = .4f;          // the first share of the build-up is wisps only ...
    public static float CloudWispPeak => FeatureFlags.On(FeatureFlags.CloudBuildUp) ? .55f : 0f;   // ... up to this alpha (they hold it until the dive lets them go; FEATURE FLAGS)
    public const float CloudBankFrom = .25f;          // the banks start condensing from this share of the build-up
    public const float CloudWispHold = .12f;          // the build-up's wisps hold this share of the dive, then thin out ...
    public const float CloudWispFade = .2f;           // ... over this share

    // ---- the rewards: on exactly while the gravity run is on ----
    public const float DustMultiplier = 3f;           // star dust released x this (PickupRules.StarDustRate)
    public const float AtomMultiplier = 2f;           // every atom kind: its clock runs x this, the spacing gap is x 1/this,
                                                      // and a run's atoms cost 1/this of the planet's allowance
    public const float FireRateMultiplier = 1.5f;     // the drone guns fire this much faster (FloatieTuning.Cooldown)

    // ---- the elites: ALWAYS ENGAGEABLE down low (EliteDogfight, EliteShip) ----
    // Down low a dogfight elite holds the board: no break-off passes, no last-heart hide, no timed retreat, no roaming off the
    // view, and it never holds higher than ReachTop of the view (the guns' reach, under the HUD band).
    public const float ReachTop = .72f;               // of the view's height, from its bottom
    // The guns hit a rush elite this much harder: a stock squad wears down the biggest of them in well under KillSeconds.
    public const float GunEliteDamage = 2f;
    public const float KillSeconds = 15f;             // the design bound: on the board -> dead to a stock squad's guns
    // Its armour does not soak gun fire down here: a shield link or a plate (EliteAttack.Absorbs) still turns a ram or a
    // pause jump, never the guns.
    public const bool GunsPierceShields = true;
    // THE DRIP (1.3.0, user: "elites stop coming once they are dead during the gravity pull ... slow drip them in is fine"). The
    // dogfight's own allowance (EliteDogfight.MaxPerPass) is spent fast down here (the guns hit x GunEliteDamage), and the rest
    // of the run had no elite. Past it, while the elites are held (after the pull, before the boss approach), a new one comes
    // in EliteDripSeconds (a roll between the two) after the last one is shot down or gone, never more than EliteDripOnScreen on
    // the board. Each is an ordinary dogfight elite of the world (shadow first, the run's held / x3 dust / x2 atoms rules).
    public static readonly Vector2 EliteDripSeconds = new Vector2(8f, 12f);
    public const int EliteDripOnScreen = 1;
    public static bool EliteDrip => FeatureFlags.On(FeatureFlags.GravityEliteDrip);   // (developer FEATURE FLAGS)

    // ---- the feel ----
    public const float FeelIn = .6f, FeelOut = .8f;   // seconds the rush's feel takes to come up after the pull / to go
    public const float TintAlpha = .2f;               // the warm edge vignette, at its beat low ...
    public const float TintPulse = .1f;               // ... plus this on each beat of the song
    public static readonly Color TintColor = new Color(1f, .42f, .1f, 1f);   // adrenaline amber-red (not the hit's red)
    public const float MusicPitch = 1.05f;            // the level song driven a touch faster ...
    public const int HeartbeatBeats = 2;              // a light heartbeat haptic every this many beats (OPTIONS > VIBRATION)
    public const float StreakAlpha = .22f;            // the speed lines held down low (AltitudeTuning.StreakLowAlpha .1 without)

    // ---- the rush guns (RushGuns; new pickups, only down low) ----
    public const float GunFirstSeconds = 2.5f;        // the first rush gun pickup comes in this long after the pull ends
    public const float GunEverySeconds = 8f;          // then one every this long
    public const float GunHoldSeconds = 12f;          // a collected rush gun arms the squad this long (a new one replaces it)
    public const float GunDropChance = 1f;            // an elite shot down in the rush drops one where it fell
}
