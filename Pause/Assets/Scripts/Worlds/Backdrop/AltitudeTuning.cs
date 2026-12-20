using UnityEngine;

// ALTITUDE CHANGE (docs/altitude-change.md): once per planet visit, right before the boss, the ship dives from
// its cruise altitude (GroundZoom .49, the user-approved height every world flies at) down toward the ground, holds there for
// a stretch, then climbs back to cruise well before the boss. Every knob is here.
//
//   Enabled         the global switch: false ships the feature dark (nothing dives, nothing changes, every hook reads 1).
//   Plan(world)     per world: the low altitude (LowZoom, the GroundZoom the ground is drawn at down there) and when, on the
//                   level clock (WorldManager.LevelClockSeconds: 0 on arrival, 190 at the boss for every ship), the dive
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
    // THE STAR DUST SHOWER: star dust is released x this while the low pass runs (PickupRules.StarDustRate). A light bonus
    // (user, playtest 2026-11-30: x4 was "too much"): 40 s at x1.71 is 28 extra "dust seconds" on a world worth ~310 (190 s of
    // level + ~40 s of boss at x3), about +9% star dust a planet; +13% on a low boss world, whose 15 s of warning down low
    // count too. A visible lift, not a windfall. (x1.65 over the first cut's 45 s: the same dust in the shorter pass.)
    public const float LowDustRate = 1.71f;
    // THE DENIED CLIMB AS A HIT (AltitudeDenied; user, playtest 2026-11-30: "doesnt feel as scary as it should"). Seconds
    // are on the world's clock from the instant the lock slams shut.
    public const float DeniedSeconds = 1.1f;            // the whole beat
    public const float DeniedRumble = .07f;             // the camera's rumble once the hit's own jolt (HitFeedback: .14 for .26 s) has rung out, world units ...
    public const float DeniedRumbleSeconds = 1f;        // ... dying away over this long
    public const float DeniedShakeCap = .07f;           // ... and never over this (CameraKick.MaxAmplitude: the board stays readable)
    public const int DeniedPulses = 3;                  // red alarm pulses on the screen's edges ...
    public const float DeniedPulseEvery = .42f;         // ... this far apart (each fades in .38 s: three separate pulses)
    public const float DeniedFlash = 1f;                // ... each this strong (x HitFeedback.FlashAlpha)
    public const float DeniedHapticSeconds = .9f;       // the haptic pattern: the impact, then a rumble this long ...
    public const float DeniedHapticStep = .09f;         // ... a pulse this often (firm, then medium, then light)
    public const float DeniedDuckSeconds = .55f;        // the music is cut for this long ...
    public const float DeniedDuckCutoff = 240f;         // ... (its low-pass shut down to this, Hz) ...
    public const float DeniedSlamWait = .5f;            // ... then slams back on the next beat, this long later at the most
    public const float DeniedSlamKick = .06f;           // the kick as it slams back in
    public const float StallLift = .16f;                // the ship noses up this far (world units) in the pull-up ...
    public const float DeniedDrag = .34f;               // ... and is dragged this far down at the lock, before it settles
    public const float StallSputterHz = 17f;            // the thrusters sputter this fast through the struggle
    public const float StallJudder = .035f;             // the hull's side-to-side judder at the top of the pull-up (world units)

    // THE GUNS' WEIGHT. A cannon's flash is seen at once; its BOOM and the camera kick that comes with it arrive BoomDelay
    // later -- BoomDelayMin for a cannon right by the ship, BoomDelayMax for one BoomFarDistance (or more) away -- quieter,
    // duller and with a longer tail the farther it is (AltitudeSfx.Boom's `far`). Stylised, not the speed of sound.
    public const float BoomDelayMin = .12f, BoomDelayMax = .35f, BoomFarDistance = 8f;
    public static float BoomFar(float distance) { return Mathf.Clamp01(distance / BoomFarDistance); }
    public static float BoomDelay(float far) { return Mathf.Lerp(BoomDelayMin, BoomDelayMax, Mathf.Clamp01(far)); }
    public const float BoomKick = .028f;            // the camera kick of a boom right by the ship (CameraKick: .07 is its ceiling) ...
    public const float BoomKickFalloff = .7f;       // ... less this share at BoomFarDistance
    public const float ImpactKick = .05f;           // a shell landing on the ship's spot ...
    public const float KickReach = 3f;              // ... nothing from this far away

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

    // How the danger card (DangerCard) words the altitude calls (user, 2026-12-01). The banner events keep their own names
    // above (AltitudeChange.LastBanner, the tests); these are what the card shows for them. ALTITUDE RESTORED and the LOW
    // PASS tally stay WorldBanner plates (info / reward).
    public static readonly string DescentKicker = DangerCard.Kicker("WARNING", "GRAVITY WELL");
    public const string DescentTitle = "GRAVITY PULLING...";          // typed on, jittering (DangerCard.Effect.TypeOn)
    public static readonly string ClimbKicker = DangerCard.Kicker("ALTITUDE", "CLIMB");
    public static readonly string LockKicker = DangerCard.Kicker("WARNING", "ALTITUDE LOCKED");
    public static string LockKickerFor(string lockLine)
    {
        return lockLine != null && lockLine.StartsWith("ASCENT DENIED") ? LockKicker : DangerCard.Kicker("WARNING", "ALTITUDE");
    }
    // A low boss world dives LATER, so its pass before the denied climb is as long as everyone's (40 s of threat), and the
    // 15 s of warning down low come on top: 129.1 the dive, 131.5 low, 171.5 "ASCENDING", 173.5-174.7 the denied climb,
    // 175 the warning, 190 the boss. (Anchored to the boss: a longer level adds its time before the dive.)
    public const float LowBossDiveAt = WorldManager.BaselineWorldSeconds - LowBossAttemptLead - WindDownSeconds - ThreatSeconds - DiveSeconds;   // 129.1
    // Two lines (WorldBanner sets the second smaller), shown in WorldBanner.Style.Alarm.
    public static string LockBanner(string world)
    {
        return world == "Desert" ? "ASCENT DENIED\nTHE SAND HAS US" : world == "Tide" ? "ASCENT DENIED\nHULL SNAGGED" : "ALTITUDE LOCKED";
    }
    public static bool IsLockBanner(string text)
    {
        return text != null && (text == LockBanner("Desert") || text == LockBanner("Tide") || text == LockBanner(null));
    }
    public static bool LowBoss(string world)
    {
        if (string.IsNullOrEmpty(world)) return false;
        foreach (var w in LowBossWorlds) if (w == world) return true;
        return false;
    }

    // ---- the cloud the dive punches through: AltitudeClouds (three layers of the world's soft painted banks, the whiteout, the
    // crisp streaks after the punch) ----
    // ---- and AltitudeVeil (the planetfall speed lines; its painted decks only brush a denied climb) ----
    public const float VeilStallPeak = .45f;        // deck alpha at the middle of a denied climb (x .45: a brush)
    public const float VeilZoomThrough = 3f;        // the deck's art grows this much over a move
    public const float StreakMovePeak = .6f, StreakLowAlpha = .1f;  // speed lines: during a move, and held down low

    // ---- clouds at the ship's own altitude (AltitudeClouds' air banks; user, 2026-12-01: "since we are so high have the ship
    // pass clouds on the same plane sometimes ... when we rise up above the clouds from ascending, have the clouds stay and drift
    // away slowly vs just disappear ... and sometimes just in general have the clouds be there") ----
    // Not the cloud SHADOWS (CloudShadowLayer: clouds far above, seen only as shadows on the ground): these are the world's own
    // soft painted banks (its ceiling and wisps; user, 1.3.0: "i like these clouds"), out at the ship's height. Both layers together never cover more than AirCoverCap of the view, and a bank never
    // sits on the ship while a cloud shadow is on it too.
    // THE LINGER: the banks the climb came up through stay below the ship at the top, drift and thin out.
    public const float LingerSeconds = 8f;          // the last (far) layer is gone this long after the climb; the near one sooner
    public const float LingerNearShare = .7f;       // ... the near layer thins out over this share of it
    public const float LingerFall = .06f;           // the slow scroll down with the world, view heights / s (the far layer) ...
    public static readonly float[] LingerParallax = { 1f, 1.4f, 1.9f };   // ... x this by layer (far, mid, near)
    public const float LingerDrift = .035f;         // the lateral drift, view widths / s (each bank its own way and pace)
    public const float LingerHurrySeconds = .6f;    // a boss coming out or the run ending: what is left thins out this fast
    // THE CRUISE BANKS: now and then, at cruise, a few world-tinted banks drift past at the ship's height.
    public const float CruiseEveryMin = 25f, CruiseEveryMax = 45f;    // seconds of calm cruise from one bank group to the next
    public const float CruiseFirstMin = 10f, CruiseFirstMax = 30f;    // the first group of a visit (never on arrival)
    public const float CruiseGroupSeconds = 12f;    // a group's room: none starts this close to the warning, the boss warning or a card
    public const float CruiseUnderCross = 9f;       // seconds a bank under the ship takes to cross the view (it is farther: slower)
    public const float CruiseWispCross = 6.5f;      // ... a wisp at the ship's height
    public const float CruiseNearCross = 4.8f;      // ... the near bank the ship flies through (nearest: fastest)
    public const float CruiseNearChance = .4f;      // share of groups with a near bank
    public const float CruiseUnderAlpha = .7f;      // the banks under the ship (soft: the ground still reads through them)
    public const float CruiseWispAlpha = .3f, CruiseNearAlpha = .34f;   // at the ship's height: see-through
    public const float ShipPlaneAlphaCap = .35f;    // nothing at the ship's height is ever drawn more opaque than this
    // THE RUSH GROUPS (the gravity run down low; user, 1.3.0: "use the first clouds ... for gravity rush"): lighter and faster
    // than a cruise group -- the speed of the run under the fight, never a wall over it.
    public const float RushFirstMin = 3f, RushFirstMax = 5f;          // seconds into the run (after the pull) to the first
    public const float RushEveryMin = 7f, RushEveryMax = 11f;         // ... then from one to the next, start to start
    public const float RushRoom = 5f;               // none starts this close to the wind-down or the boss warning
    public const float RushUnderCross = 3.4f;       // seconds a bank under the ship takes to cross the view (down low: fast)
    public const float RushWispCross = 2.4f;        // ... a wisp at the ship's height
    public const float RushUnderAlpha = .5f, RushWispAlpha = .22f;    // lighter than at cruise: the fight reads through them
    public const float RushWispChance = .5f;        // share of rush groups with a wisp at the ship's height
    public const float CruiseOutSeconds = .5f;      // a card, the boss or the warning comes: the group thins out this fast
    public const float AirCoverCap = .65f;          // the air banks and the cloud shadows together cover at most this of the view ...
    public const float AirCoverResume = .58f;       // ... and the banks come back once there is this much room again
    public const float AirYieldPerSecond = 3f;      // how fast a bank fades out of the way (the cap, or a shadow on the ship)
    public const float AirShipMargin = 1.1f;        // world units: a bank this close to the ship counts as on it

    public struct Plan
    {
        public string world;
        public float lowZoom;     // the GroundZoom at low altitude (cruise .49)
        public float diveAt;      // level clock second the dive starts (the warning comes WarnSeconds of flight before)
        public float climbAt;     // level clock second the climb starts
        public string story;      // what the pass is, in the world's story (docs/altitude-change.md)
        public bool Valid => lowZoom > 0f && climbAt > diveAt;
    }

    // The level clock runs 0..190 (WorldManager.BaselineWorldSeconds) for every ship; the boss warning comes up 30 s before the
    // boss, at 160. The pass is anchored to the boss, so a longer level (160 -> 190, user 2026-12-13) adds cruise before the dive.
    // THE PASS IS THE LAST STRETCH BEFORE THE BOSS: 40 s of threat (user, 2026-11-30: first "about 1min long",
    // then "dont make level longer instead make the 1 min decent to last about 45 seconds" with the ship slowed to 20, which
    // makes it feel longer: AltitudeSpeed; then "maybe going down 40 seconds instad of 45 is good"). Its end is where it
    // always was -- "we raise up and see the boss incoming":
    //    109.6  "DESCENDING"            111.6  the dive (2.4 s, barrel roll; the speed eases down to 20)
    //    114.0  low: cannons, elites, the shower, x1.5
    //    154.0  wind-down, "ASCENDING"  156.0  the climb (2.6 s, barrel roll, the dust vacuum; the speed eases back)
    //    158.6  cruise: the tally (1.3 s); the boss warning comes up at 160
    // 40 s of threat down low (42 with the wind-down), 47 s from the dive to cruise. The same on every world, so the shower
    // and the x1.5 are worth the same everywhere; only the height differs.
    public const float ThreatSeconds = 40f;
    // THE PASS FLIES SLOW (AltitudeSpeed): the ship's speed is brought down to this over the dive (HUD 20, a boss fight's 20),
    // held there, and brought back to exactly what it was on the climb.
    public const float LowSpeed = .20f;
    public const float PassClimbAt = WorldManager.BaselineWorldSeconds - ClimbLeadSeconds;   // 156
    public const float PassDiveAt = PassClimbAt - WindDownSeconds - ThreatSeconds - DiveSeconds;   // 111.6
    public static readonly Plan[] Plans =
    {
        new Plan { world = "Frost",   lowZoom = .70f, diveAt = PassDiveAt, climbAt = PassClimbAt,
                   story = "drops under the ice cloud ceiling to skim the harbour before the boss" },
        new Plan { world = "Verdant", lowZoom = .72f, diveAt = PassDiveAt, climbAt = PassClimbAt,
                   story = "dives into the canopy gap over the river and the swallowed city" },
        new Plan { world = "Ember",   lowZoom = .70f, diveAt = PassDiveAt, climbAt = PassClimbAt,
                   story = "drops through the ash deck over the lava fields" },
        new Plan { world = "Tide",    lowZoom = .72f, diveAt = LowBossDiveAt, climbAt = WorldManager.BaselineWorldSeconds - LowBossAttemptLead,
                   story = "comes down to wave-top height over the drowned city, and stays there: the Iron Kraken rises from the sea" },
        new Plan { world = "Storm",   lowZoom = .68f, diveAt = PassDiveAt, climbAt = PassClimbAt,
                   story = "sinks beneath the thunderhead deck: the shallowest pass (turbulence)" },
        new Plan { world = "Desert",  lowZoom = .72f, diveAt = LowBossDiveAt, climbAt = WorldManager.BaselineWorldSeconds - LowBossAttemptLead,
                   story = "drops out of the dust haze to skim the dunes, and stays there: the Dune-Eater erupts from the sand" },
        // A CLIMB world (ClimbPass; there is no dive): the level starts at this height, the roots, and climbs out at the first gate.
        new Plan { world = "Spire",   lowZoom = .72f, diveAt = 0f, climbAt = ClimbTuning.Gate1At,
                   story = "starts low among the tower's roots and climbs through the smog deck and the cloud sea to the crown" },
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
