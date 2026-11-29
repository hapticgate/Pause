using UnityEngine;

// ALTITUDE CHANGE (docs/altitude-change.md; 10037): once per planet visit, around the middle of the level, the ship dives from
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
// screen (closer ground rushes by); the near air (mist, wisps, ceiling, weather) is not scaled. Star dust is released faster
// (LowDustRate), an elite is called up off a site right under the ship (LowEliteLeadSeconds) and the next ones come sooner
// (LowEliteGapScale). Weather hazards never start during a dive or a climb.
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
    public const float ClimbLeadSeconds = 36f;
    public const float MinLowSeconds = 12f;
    public static float MinSecondsLeftToDive => ClimbLeadSeconds + MinLowSeconds + WarnSeconds + DiveSeconds;

    // ---- art quality ----
    public const float CruiseZoom = .49f;           // every world's GroundZoom (user-set 2026-11-28)
    public const float MaxScale = 1.5f;             // low zoom / cruise zoom, at most (= GroundZoom .735)

    // ---- gameplay down low ----
    public const float LowDustRate = 1.5f;          // star dust released x this (PickupRules.StarDustRate)
    public const float LowEliteGapScale = .65f;     // elite gaps x this (they run 1 / .65 as fast)
    public const float LowEliteLeadSeconds = 3f;    // once per pass, on reaching low altitude: the next elite is at most this far off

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

    // The level clock runs 0..160 (WorldManager.BaselineWorldSeconds) for every ship; the boss warning comes at ~130 on the
    // stock ship. Every dive starts between 37% and 44% of the level and every climb ends by ~67%, a clear 20+ s of cruise
    // before the warning.
    public static readonly Plan[] Plans =
    {
        new Plan { world = "Frost",   lowZoom = .70f, diveAt = 60f, climbAt = 96f,
                   story = "drops under the ice cloud ceiling to skim the leads and the drowned rigs" },
        new Plan { world = "Verdant", lowZoom = .72f, diveAt = 64f, climbAt = 100f,
                   story = "dives into the canopy gap over the river and the ruined city" },
        new Plan { world = "Ember",   lowZoom = .70f, diveAt = 66f, climbAt = 98f,
                   story = "drops through the ash deck over the lava fields: a short, hot pass" },
        new Plan { world = "Tide",    lowZoom = .72f, diveAt = 62f, climbAt = 100f,
                   story = "comes down under the storm clouds to wave-top height over the rigs" },
        new Plan { world = "Storm",   lowZoom = .68f, diveAt = 70f, climbAt = 100f,
                   story = "sinks beneath the thunderhead deck: the shortest and shallowest pass (turbulence)" },
        new Plan { world = "Desert",  lowZoom = .72f, diveAt = 64f, climbAt = 104f,
                   story = "drops out of the dust haze to skim the dunes and the strip mines" },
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
