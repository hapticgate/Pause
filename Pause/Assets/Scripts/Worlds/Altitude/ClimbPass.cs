using UnityEngine;

// THE CLIMB (World 8, Spire; .claude/spire/brief.md): every other world dives LOW right before its boss (AltitudePass); Spire is
// the reverse. The level STARTS low -- ship's shadow on the ground, ground cannons live as in the low pass -- at the tower's
// roots, and RISES through two ascending gates:
//
//   ROOTS       0 .. Gate1At       ground level; speed held to 20, dense cover, ground cannons, the low pass's dust shower, x1.5
//   GATE 1      Gate1At            "ASCENDING" (WarnSeconds ahead), then the PUNCH up through the smog deck (AltitudeClouds'
//                                  climb), barrel roll, SAFE (nothing hits the ship, nothing spawns for the punch)
//   CLOUD CITY  Gate1At .. Gate2At tethered floating islands: mid altitude, speed held to the city's cap, clouds at ship height
//   GATE 2      Gate2At            the same punch, through the cloud sea
//   THE CROWN   Gate2At .. boss    cruise altitude, the fastest and cleanest lanes (no cap: the ramp runs free)
//
// Each band is its own backdrop set (ClimbBands: Backdrop3/v<band + 1>), swapped UNDER the cloud of its punch
// (WorldBackdrop.SwapBand cross-fades at SwapAt, whiteout peak at .5), and the roster mix changes with it (ClimbRoster).
// Spire skips the ordinary pre-boss low pass: the climb is its altitude story.
//
// Gate times are on the LEVEL clock (WorldManager.LevelClockSeconds: 0 on arrival, BaselineWorldSeconds = 190 at the boss, 160
// at the boss warning), so a fast ship reaches them sooner. The brief's 60 / 120 s are scaled to the 190 s level: roots 0-65,
// the city 65-125, the crown 125-190.
//
// ClimbPass is the pure state machine (stepped by AltitudeChange; tests step it by hand). AltitudePass.DriveClimb mirrors it
// into the ordinary AltitudePass so everything that reads the pass works unchanged.
public static class ClimbTuning
{
    public const string World = "Spire";
    public const int Bands = 3;
    public const int Roots = 0, CloudCity = 1, Crown = 2;
    // each band's backdrop folder name under Backdrop3/ is v<band + 1> (v1 roots, v2 cloudcity, v3 crown); the names are what the art
    // pipeline calls the three sets (.claude/spire/brief.md)
    public static readonly string[] BandNames = { "roots", "cloudcity", "crown" };

    public const float Gate1At = 65f, Gate2At = 125f;
    public static readonly float[] GateAt = { Gate1At, Gate2At };

    public const float WarnSeconds = AltitudeTuning.WindDownSeconds;          // "ASCENDING" is up this long before the punch
    public const float PunchSeconds = AltitudeTuning.ClimbSeconds;            // the climb through the cloud (2.6 s)
    public const float ForcedPunchSeconds = AltitudeTuning.ForcedClimbSeconds; // the boss (or a way out) came early: straight to the crown
    // The backdrop band is swapped (cross-faded) this far through the punch: the cloud banks are down over the view and the whiteout
    // (AltitudeClouds.PunchAt .5, a gaussian .075 wide) peaks right after; the cross-fade (WorldBackdrop.CrossfadeSeconds 1.1 s) is done
    // before the punch's end.
    public const float SwapAt = .3f;
    // A gate is not started with less than this left before the boss (the warning's 30 s, the warn and the punch, and a second).
    public const float MinSecondsLeft = AltitudeTuning.BossWarnSeconds + WarnSeconds + PunchSeconds + 1f;

    // The ground is drawn this much of the way from cruise (1) to the roots' low scale in the cloud city.
    public const float CityGroundShare = .4f;
    // The speed each band holds the ship to (moveBackGround.speed; the natural ramp runs on underneath: AltitudeSpeed): the roots fly at
    // the low pass's 20, the city at 28, the crown is free (the number is past the cap).
    public static readonly float[] SpeedCap = { AltitudeTuning.LowSpeed, .28f, 10f };

    public static bool IsClimbWorld(string world) { return world == World; }

    public static float ScaleOf(int band, float lowScale)
    {
        if (band <= Roots) return lowScale;
        if (band == CloudCity) return Mathf.Lerp(1f, lowScale, CityGroundShare);
        return 1f;
    }

    public static float SpeedCapOf(int band) { return SpeedCap[Mathf.Clamp(band, 0, Bands - 1)]; }
    // The backdrop's variant set for a band (BackdropSet: Backdrop3/v1 .. v3).
    // The backdrop set of a band: Backdrop3/v<n>. Five sets, four climbs: the ground is Anchor Ward (v1) or Ballast Basin (v4), the
    // middle always the Tether Ring (v2), the top the Listening Deck (v3) or the Conductor Gallery (v5); a run picks both at random,
    // deterministically per run (ClimbBands.Choose).
    public const int Variants = 5;
    public static int VariantOf(int band) { return ClimbBands.VariantFor(band); }
}

// The band the live Spire backdrop is on (the set the player SEES), read by BackdropSet when it builds the world's tiles and by the
// roster mix. Active while a Spire visit runs its climb (AltitudeChange); reset with every visit.
public static class ClimbBands
{
    public static bool Active { get; private set; }
    public static int Band { get; private set; }
    public static int Variant => VariantFor(Band);

    public static void Begin() { Active = true; Band = 0; }
    public static void Show(int band) { Band = Mathf.Clamp(band, 0, ClimbTuning.Bands - 1); }
    public static void End() { Active = false; Band = 0; }

    // THE FOUR CLIMBS: ground A (Anchor Ward) or B (Ballast Basin), then the Tether Ring, then high A (the Listening Deck) or
    // high B (the Conductor Gallery). Each is a pure function of the run and its loop, so a restart of the same level (or a
    // fork of the staged set) never disagrees with the set already on screen; the next loop of the same run draws again.
    public static int SeedOverride = -1;   // tests: stands in for the run's seed
    public static int Seed => SeedOverride >= 0 ? SeedOverride : RunScore.RunId * 8 + Mathf.Max(0, RunLoop.Index);
    public static int GroundOf(int seed) { return (int)(Hash(seed) & 1u); }
    public static int HighOf(int seed) { return (int)((Hash(seed) >> 9) & 1u); }
    public static int Ground => GroundOf(Seed);
    public static int High => HighOf(Seed);
    static uint Hash(int seed)
    {
        uint h = (uint)seed * 2654435761u + 0x9E3779B9u;
        h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
        return h;
    }
    public static int VariantFor(int band, int seed)
    {
        band = Mathf.Clamp(band, 0, ClimbTuning.Bands - 1);
        if (band == 0) return GroundOf(seed) == 0 ? 1 : 4;
        if (band == 1) return 2;
        return HighOf(seed) == 0 ? 3 : 5;
    }
    public static int VariantFor(int band) { return VariantFor(band, Seed); }

    // THE TETHER RING reads the climb it belongs to (its cloud gaps look down on the ground the run started on, and its sky
    // darkens toward the storm when the Conductor Gallery is next): a tint on the band's haze / weather veils (grade.json is
    // the base), never a repaint.
    public static Color TetherGround(int ground) { return ground == 0 ? new Color(1.12f, .96f, .80f, 1f) : new Color(.84f, .94f, 1.14f, 1f); }
    public const float StormExposure = .84f;   // the Conductor climb's Tether Ring: its air is this much darker (cooler)
    public static Color ShadeTether(Color baseColour)
    {
        if (!Active) return baseColour;
        var g = TetherGround(Ground);
        var c = new Color(Mathf.Clamp01(baseColour.r * g.r), Mathf.Clamp01(baseColour.g * g.g), Mathf.Clamp01(baseColour.b * g.b), 1f);
        if (High == 1)
        {
            c = new Color(c.r * StormExposure * .92f, c.g * StormExposure * .96f, c.b * StormExposure, 1f);
        }
        return c;
    }
}

// What the world says to the climb each frame (AltitudeChange fills it from the AltitudeInput).
public struct ClimbInput
{
    public bool live;          // a run's Spire level with the feature on
    public float levelClock;   // WorldManager.LevelClockSeconds (0..190)
    public float secondsLeft;  // WorldManager.SecondsLeftInWorld (+inf when unknown)
    public bool blocked;       // nothing may START now (an entry, a transition, a death, a cinematic)
    public bool forceUp;       // the boss (or its warning), a portal or a way out: the crown now
}

public class ClimbPass
{
    // The band the ship flies in (its altitude): settles when a punch ends.
    public int Band { get; private set; }
    // The backdrop band on screen: switches INSIDE the punch (SwapAt), under the cloud.
    public int ShownBand { get; private set; }
    // The band a running warn / punch is going to (== Band when settled).
    public int Target { get; private set; }
    public bool Warning { get; private set; }     // "ASCENDING" is up, the cannons stand down, the next band's set is being built
    public bool Punching { get; private set; }    // the climb through the cloud
    public bool Forced { get; private set; }      // the running punch was forced (shorter, straight to the crown)
    public float WarnTime { get; private set; }
    public float PunchTime { get; private set; }
    public float PunchDuration => Forced ? ClimbTuning.ForcedPunchSeconds : ClimbTuning.PunchSeconds;
    public float Progress => Punching ? Mathf.Clamp01(PunchTime / PunchDuration) : 0f;
    public float Scale { get; private set; } = 1f;       // the ground's size (AltitudePass.Scale)
    public float SpeedCap { get; private set; } = ClimbTuning.SpeedCap[0];
    public int Warnings { get; private set; }            // warns begun (the "ASCENDING" cue each)
    public int Punches { get; private set; }             // punches begun
    public int Swaps { get; private set; }               // backdrop swaps made (one a punch, two with a forced retarget)
    public float SwapProgress { get; private set; } = -1f;   // how far through its punch the last swap came
    public float LowScale { get; private set; } = 1f;

    bool swapped;
    float fromScale, toScale, fromCap, toCap;

    // The next band's set must be built and ready: from the warn to the swap.
    public bool Staging => Warning || (Punching && !swapped);
    // The ship cannot be hit and nothing spawns: the length of the punch.
    public bool Safe => Punching;
    // The roots' cannons and spawns are live: settled low, not warned, not climbing.
    public bool Hostile => Band == ClimbTuning.Roots && !Warning && !Punching;
    public bool AtCrown => Band >= ClimbTuning.Crown && !Punching;

    public void Begin(float lowScale)
    {
        LowScale = Mathf.Max(1f, lowScale);
        Band = ShownBand = Target = ClimbTuning.Roots;
        Warning = Punching = Forced = swapped = false;
        WarnTime = PunchTime = 0f;
        Warnings = Punches = Swaps = 0;
        SwapProgress = -1f;
        Scale = ClimbTuning.ScaleOf(Band, LowScale);
        SpeedCap = ClimbTuning.SpeedCapOf(Band);
    }

    public void Step(float dt, in ClimbInput i)
    {
        dt = Mathf.Max(0f, dt);
        if (Punching)
        {
            // the boss (or a way out) came while climbing to the city: straight on to the crown, faster
            if (i.forceUp && !Forced && Target < ClimbTuning.Crown) Retarget();
            PunchTime += dt;
            float p = Progress;
            if (!swapped && p >= ClimbTuning.SwapAt) { swapped = true; ShownBand = Target; Swaps++; SwapProgress = p; }
            float e = AltitudePass.Ease(p);
            Scale = AltitudePass.Blend(fromScale, toScale, e);
            SpeedCap = Mathf.Lerp(fromCap, toCap, e);
            if (PunchTime >= PunchDuration)
            {
                if (!swapped) { swapped = true; ShownBand = Target; Swaps++; SwapProgress = 1f; }
                Band = Target;
                Punching = false;
                Scale = toScale;
                SpeedCap = toCap;
            }
            return;
        }
        if (Band >= ClimbTuning.Crown) { Scale = ClimbTuning.ScaleOf(Band, LowScale); SpeedCap = ClimbTuning.SpeedCapOf(Band); return; }
        if (Warning)
        {
            WarnTime += dt;
            if (i.forceUp) StartPunch(ClimbTuning.Crown, true);
            else if (WarnTime >= ClimbTuning.WarnSeconds) StartPunch(Band + 1, false);
            return;
        }
        if (!i.live || i.blocked) return;
        if (i.forceUp) { StartPunch(ClimbTuning.Crown, true); return; }
        // the gate's warning comes WarnSeconds of level clock ahead of it (a late arrival catches up gate by gate)
        if (i.levelClock >= ClimbTuning.GateAt[Band] - ClimbTuning.WarnSeconds && i.secondsLeft > ClimbTuning.MinSecondsLeft)
        {
            Warning = true;
            WarnTime = 0f;
            Target = Band + 1;
            Warnings++;
        }
    }

    void StartPunch(int target, bool forced)
    {
        Warning = false;
        Punching = true;
        Forced = forced;
        Target = target;
        PunchTime = 0f;
        swapped = false;
        Punches++;
        fromScale = Scale; toScale = ClimbTuning.ScaleOf(target, LowScale);
        fromCap = SpeedCap; toCap = ClimbTuning.SpeedCapOf(target);
    }

    void Retarget()
    {
        Forced = true;
        Target = ClimbTuning.Crown;
        PunchTime = 0f;
        swapped = ShownBand == Target;
        fromScale = Scale; toScale = ClimbTuning.ScaleOf(Target, LowScale);
        fromCap = SpeedCap; toCap = ClimbTuning.SpeedCapOf(Target);
    }
}
