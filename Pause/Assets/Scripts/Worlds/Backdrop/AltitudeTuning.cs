using UnityEngine;

// ALTITUDE CHANGE (docs/altitude-change.md): once per planet visit, right before the boss, the ship dives from
// its cruise altitude (GroundZoom .49, the user-approved height every world flies at) down toward the ground, holds there for
// a stretch, then climbs back to cruise well before the boss. Every knob is here.
//
//   Enabled         the global switch: false ships the feature dark (nothing dives, nothing changes, every hook reads 1).
//   Plan(world)     per world: the low altitude (LowZoom, the GroundZoom the ground is drawn at down there) and when, on the
//                   level clock (WorldManager.LevelClockSeconds: 0 on arrival, 160 at the boss for every ship), the dive
//                   starts and the climb starts. Space has no ground: no plan (no dive).
//   MaxScale        ART QUALITY: the dive never draws the ground more than this many times larger than at cruise. The ground
//                   tiles are 896 px for two columns; at cruise a texel is ~1.2 phone pixels, at 1.5x ~1.8, still under the
//                   ~2.1 of the old full-width 512 px view the user found "chunky / low-res" (AltitudeChangeTest holds it).
//
// What low altitude does (AltitudeChange): the ground plane (tiles, everything pinned to it, the far layers, cloud shadows,
// ground lights, cover landforms) is drawn LowScale x larger about the view's centre, so it also scrolls LowScale x faster on
// screen (closer ground rushes by); the near air (mist, wisps, ceiling, weather) is not scaled. The pass is a SURVIVAL AND
// STAR DUST RUN right before the boss: ordinary spawns stop, ground cannons shoot up at the ship (GroundCannons) and a few
// elites dogfight (EliteDogfight), while star dust showers (LowDustRate) and everything earned counts x1.5.
public static class AltitudeTuning
{
    // ---- the switch ----
    public static bool Enabled = true;

    // ---- the cue and the moves ----
    public const float WarnSeconds = 2f;            // "DESCENDING" up, this long before the dive starts
    public const string WarnBanner = "DESCENDING";
    public const float BannerSeconds = 1.6f;
    public const float DiveSeconds = 2.4f;          // cruise -> low, eased (a smootherstep in log-zoom)
    public const float ClimbSeconds = 2.6f;         // low -> cruise
    public const float ForcedClimbSeconds = 1.4f;   // the boss (or a portal, or a dev skip) came early: up faster

    // ---- guards against the boss (WorldManager.SecondsLeftInWorld: real seconds of flight to the boss) ----
    // The climb starts at the latest this many seconds before the boss, so cruise altitude is back before the boss warning
    // (BossWarningConfig.LeadSeconds 30) comes up; a dive is not started unless a real stretch still fits before that.
    public const float BossWarnSeconds = 30f;       // BossWarningConfig.LeadSeconds (AltitudeChangeTest holds the two together)
    public const float TallySeconds = 1.3f;         // the "LOW PASS +N" banner as the ship levels out: gone before the warning's text
    // the climb ends, the tally shows, the boss warning comes up: "we raise up and see the boss incoming"
    public const float ClimbLeadSeconds = BossWarnSeconds + ClimbSeconds + TallySeconds + .1f;   // 34
    public const float WindDownSeconds = 2f;        // before the climb: "ASCENDING", the cannons stop, the elites break off
    public const string AscendBanner = "ASCENDING";
    public const float MinLowSeconds = 10f;
    public static float MinSecondsLeftToDive => ClimbLeadSeconds + MinLowSeconds + WarnSeconds + DiveSeconds;

    // ---- art quality ----
    public const float CruiseZoom = .49f;           // every world's GroundZoom (user-set 2026-11-28)
    public const float MaxScale = 1.5f;             // low zoom / cruise zoom, at most (= GroundZoom .735)

    // ---- gameplay down low ----
    // THE STAR DUST SHOWER: star dust is released x this while the low pass runs (PickupRules.StarDustRate). A boss already
    // releases x3 (PickupRules.BossStarDustMultiplier) for a whole fight; the pass is ~24 s against a ~160 s level, so x4 is
    // 96 "dust seconds" where 24 would have fallen: +72 on a world worth ~310 (160 of level + ~50 s of boss at x3), about +23%
    // star dust a planet. Clearly a shower on screen (four clusters where one fell), a bounded bump to the economy.
    public const float LowDustRate = 4f;
    // THE SCORE: every point scored while the low pass runs counts x this (RunScore's low bonus; the HUD shows LowScoreTag).
    public const float LowScoreMultiplier = 1.5f;
    public const string LowScoreTag = "\u00d71.5 LOW";

    // ---- the feel (AltitudeFeel) ----
    public const float RollSeconds = .9f;           // the ship's barrel roll on the dive and on the climb (one full turn)
    public const float RumbleDive = .7f, RumbleClimb = .55f;      // haptic strength (0..1) of the two moves
    public const float SweepLowCutoff = 900f;       // the music's low-pass at the bottom of the sweep (Hz); open is 22000
    public const float SweepBeats = 4f;             // the sweep closes over this many beats of the level song and opens over as many
    public const float ShadowCruise = .34f, ShadowLow = .8f;      // the ship's own ground shadow: size (x the ship) at cruise / low
    public const float ShadowAlphaCruise = 0f, ShadowAlphaLow = .5f;
    public const float ShadowOffsetCruise = 1.5f, ShadowOffsetLow = .42f;   // how far down-right of the ship it falls (units)

    // ---- shadows as warnings (EntryShadows): an air enemy about to enter casts its ground shadow this many beats early ----
    public const float ShadowLeadBeats = 1f;
    public const float FallbackBeatSeconds = .5f;   // a beat when no song clock runs (120 BPM)

    // ---- LOW BOSSES: these worlds' bosses come out of the ground, so the climb is cancelled and the fight is flown low ----
    public static readonly string[] LowBossWorlds = { "Desert", "Tide" };   // the Dune-Eater, the Iron Kraken
    // THE DENIED CLIMB (low boss worlds): the pull-up gets StallDepth of the way up in StallRiseSeconds, locks, and the ship is
    // dropped back in StallDropSeconds: 1.2 s in all, ending .3 s before these worlds' 15 s boss warning comes up.
    public const float StallRiseSeconds = .8f, StallDropSeconds = .4f, StallDepth = .3f;
    public const float LowBossWarnSeconds = 15f;    // the boss warning on a low boss world (BossWarningConfig.Lead; 30 elsewhere)
    public const float LowBossAttemptLead = LowBossWarnSeconds + StallRiseSeconds + StallDropSeconds + .3f;   // 16.5 s before the boss
    public const string RestoredBanner = "ALTITUDE RESTORED";
    // A low boss world dives LATER, so its pass before the denied climb is as long as everyone's (21.5 s of threat), and the
    // 15 s of warning down low come on top: 118 the dive, 120.4 low, 141.5 "ASCENDING", 143.5-144.7 the denied climb,
    // 145 the warning, 160 the boss.
    public const float LowBossDiveAt = 160f - LowBossAttemptLead - WindDownSeconds - 21.5f - DiveSeconds;   // 117.6
    public static string LockBanner(string world)
    {
        return world == "Desert" ? "ASCENT DENIED: THE SAND HAS US" : world == "Tide" ? "ASCENT DENIED: HULL SNAGGED" : "ALTITUDE LOCKED";
    }
    public static bool LowBoss(string world)
    {
        if (string.IsNullOrEmpty(world)) return false;
        foreach (var w in LowBossWorlds) if (w == world) return true;
        return false;
    }

    // ---- the cloud veil the dive punches through (AltitudeVeil: the world's planetfall cloud decks and speed lines) ----
    public const float VeilDivePeak = .55f, VeilClimbPeak = .45f;   // deck alpha at the middle of the move
    public const float VeilZoomThrough = 3f;        // the deck's art grows this much over a dive (clouds rushing past)
    public const float StreakMovePeak = .6f, StreakLowAlpha = .1f;  // speed lines: during a move, and held down low

    public struct Plan
    {
        public string world;
        public float lowZoom;     // the GroundZoom at low altitude (cruise .49)
        public float diveAt;      // level clock second the dive starts (the warning comes WarnSeconds of flight before)
        public float climbAt;     // level clock second the climb starts
        public string story;      // what the pass is, in the world's story (docs/altitude-change.md)
        public bool Valid => lowZoom > 0f && climbAt > diveAt;
    }

    // The level clock runs 0..160 (WorldManager.BaselineWorldSeconds) for every ship; the boss warning comes up 30 s before the
    // boss, at 130. THE PASS IS THE LAST STRETCH BEFORE THE BOSS (user, 2026-11-29: "just fly over and survive and get a bunch
    // of star dust, a short period before the boss" ... "we raise up and see the boss incoming"):
    //     98.0  "DESCENDING"            100.0  the dive (2.4 s, barrel roll)       102.4  low: cannons, elites, the shower, x1.5
    //    124.0  wind-down, "ASCENDING"  126.0  the climb (2.6 s, barrel roll, the dust vacuum)
    //    128.6  cruise: the tally (1.3 s); the boss warning comes up at 130
    // 21.6 s of threat down low (23.6 with the wind-down), 28.6 s from the dive to cruise: inside the 20-30 s asked for.
    // Long enough for five cannon volleys, two or three elite passes and a real shower; short enough to stay one beat of the
    // level. The same on every world, so the shower and the x1.5 are worth the same everywhere; only the height differs.
    public const float PassDiveAt = 100f;
    public const float PassClimbAt = 160f - ClimbLeadSeconds;   // 126
    public static readonly Plan[] Plans =
    {
        new Plan { world = "Frost",   lowZoom = .70f, diveAt = PassDiveAt, climbAt = PassClimbAt,
                   story = "drops under the ice cloud ceiling to skim the harbour before the boss" },
        new Plan { world = "Verdant", lowZoom = .72f, diveAt = PassDiveAt, climbAt = PassClimbAt,
                   story = "dives into the canopy gap over the river and the swallowed city" },
        new Plan { world = "Ember",   lowZoom = .70f, diveAt = PassDiveAt, climbAt = PassClimbAt,
                   story = "drops through the ash deck over the lava fields" },
        new Plan { world = "Tide",    lowZoom = .72f, diveAt = LowBossDiveAt, climbAt = 160f - LowBossAttemptLead,
                   story = "comes down to wave-top height over the drowned city, and stays there: the Iron Kraken rises from the sea" },
        new Plan { world = "Storm",   lowZoom = .68f, diveAt = PassDiveAt, climbAt = PassClimbAt,
                   story = "sinks beneath the thunderhead deck: the shallowest pass (turbulence)" },
        new Plan { world = "Desert",  lowZoom = .72f, diveAt = LowBossDiveAt, climbAt = 160f - LowBossAttemptLead,
                   story = "drops out of the dust haze to skim the dunes, and stays there: the Dune-Eater erupts from the sand" },
    };

    // The plan for a world (by display name); Valid false for Space or an unknown world.
    public static Plan For(string world)
    {
        foreach (var p in Plans) if (p.world == world) return p;
        return new Plan { world = world };
    }

    // How much larger the ground is drawn down low: lowZoom over the world's cruise ground zoom (its Spec.PieceZoom), never
    // under 1 and never past MaxScale. 1 for Space.
    public static float LowScale(string world)
    {
        var plan = For(world);
        if (!plan.Valid) return 1f;
        float cruise = CruiseOf(world);
        return Mathf.Clamp(plan.lowZoom / Mathf.Max(.01f, cruise), 1f, MaxScale);
    }

    public static float CruiseOf(string world)
    {
        var spec = BackdropCatalog.For(world);
        return spec != null && spec.world == world && spec.PieceZoom > 0f && spec.PieceZoom < 1f ? spec.PieceZoom : CruiseZoom;
    }
}
