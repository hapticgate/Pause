using UnityEngine;

// THE GROUND CANNONS of the altitude change's low pass (docs/altitude-change.md): every knob and the 18 cannon types.
//
// Distant cannons on the ground shoot UP at the ship. A shell starts tiny at the muzzle and GROWS as it climbs toward the
// camera (CannonShells.Scale); only its full-size, near end can hit (CannonShells.Lethal) -- the far, small part of the
// flight is harmless. The cannons are scenery: the ship never targets or shoots them; they are dodged.
//
// A CANNON is a base on its emplacement pad and a TURRET drawn apart from it, turning on the base (user, playtest 2026-11-30:
// "this cannon is not really following"). EVERY turret turns after the ship -- the long guns (a tank turret, a flak gun:
// CannonDef.Tracks) and the tube batteries alike -- at TurretTurnRate, a heavy turn, in TurretSteps stepped headings (no
// pixel crawl), laid on its shot through its glint so the shells leave along the barrel it showed, from its tip (CannonDef.Muzzle).
//
// WHAT THE PILOT IS TOLD (the warnings are subtle: no swing-and-lock, no bullseye):
//   every turret looks at the ship; the cannon that fires next GLINTS at its muzzle for GlintSeconds; it flashes as each of
//   its shells leaves, aimed a slight lead ahead of the ship; each shell is seen coming (a streak behind it, .7-.9 s); and
//   a small faint landing marker shows for the last MarkerSeconds.
//
// 3 TYPES PER WORLD, each with its own shell and its own salvo SHAPE (Pattern; laid out by CannonVolley.Add, its shells
// ShotGap apart -- .1 s early in the pass, .05 s late -- and half as many again by the end of the pass):
//   Heavy    a strafing column of big shells through the ship.   Dodge: sidestep it.
//   Tracker  a longer column of small shells.                    Dodge: sidestep it.
//   Flak     a carrier that SPLITS into a fan of fragments.      Dodge: leave on the side away from the fan.
//   Volley   a row from the ship running off to one side.        Dodge: step off its near end.
//   Walk     a slanted line walking down the lane.               Dodge: step out on the side it leans away from.
//   Curtain  a wall across the whole lane with ONE gap.          Dodge: fly to the gap.
//   Ring     a ring of shells around the ship.                   Dodge: hold your ground in the middle.
// THE GRAVITY RUN'S GUNS (1.3.0; docs/altitude-change.md, "Cannon varieties"): a 4th type on every world, each with a shape
// and a TELL of its own -- all long guns (one barrel, one tube), all through the same budget:
//   Rail     a LONG glint (RailGlintSeconds), then a hard multi-tap: heavy slugs on the SAME point, RailTapGap apart.
//            Dodge: leave the spot and stay off it.
//   Cross    an X of shells round the led point, the centre first and the arms landing outward.
//            Dodge: sidestep along the ship's row (the arms lie on the diagonals, two steps out).
//   Bracket  ranging pairs either side of the ship (the second wider), then the killing shell on the led point BracketDelay later.
//            Dodge: hold until the pair has landed, then leave through either side.
public enum CannonPattern { Heavy, Flak, Volley, Walk, Curtain, Ring, Tracker, Rail, Cross, Bracket }

public sealed class CannonDef
{
    public string world;        // "Frost" ...
    public int index;           // 1..3 (the art: Altitude/<world>_cannon_<index>, _round_<index>)
    public string name;
    public CannonPattern pattern;
    public int shells;          // shells (fragments for Flak; the Curtain fills the lane)
    public float radius;        // a shell's hit radius at full size (world units)
    public float flight;        // seconds from the muzzle to arrival (first loop)
    public float stagger;       // seconds between shells (Volley, Walk)
    public float spread;        // spacing / cluster radius (world units)
    public GroundClass on;      // the ground it stands on in the world's story (a quay, a rooftop, a ledge, a ridge)
    public GroundClass alt;     // ... and where it may stand when a stretch of the loop has none of that (None: nowhere else)
    public GroundClass altNear; // ... but only right beside this ground (Verdant: a bunker in the jungle EDGE, by a clearing or the city)
    public Color glow;          // the reticle's and the flash's tint
    // A LONG GUN (a strafing column, a flak burst): one long barrel on a ball mount. The rest are TUBE BATTERIES (rows,
    // curtains, rings: patterns laid across the lane), a short block of tubes. Every turret turns after the ship either way.
    public bool Tracks => pattern == CannonPattern.Heavy || pattern == CannonPattern.Tracker || pattern == CannonPattern.Flak ||
                          pattern == CannonPattern.Rail || pattern == CannonPattern.Cross || pattern == CannonPattern.Bracket;
    // Its muzzle's glint before a salvo (the whole tell at the cannon): GlintSeconds, the Rail's long one RailGlintSeconds.
    public float Glint => pattern == CannonPattern.Rail ? GroundCannonTuning.RailGlintSeconds : GroundCannonTuning.GlintSeconds;
    // Its muzzle tip, from the turret's pivot along the barrel, in cannon widths (measured on the art: AltitudeLowPassTest).
    public float Muzzle => Tracks ? GroundCannonTuning.MuzzleOffset : GroundCannonTuning.BatteryMuzzleOffset;
    // Which way its drawing faces: a long gun's barrel runs UP its cell (+1); a battery's tubes open at the BOTTOM of theirs
    // (-1: the flared mouths, where the fire frame glows -- the block is drawn mouths toward a ship below it).
    public float ArtUp => Tracks ? 1f : -1f;
    // ITS TUBES (user, 2026-11-30: "make sure each cannon will fire like their art, 3 heards 3 shots at a time"): the mouths
    // on its drawing, each one's place across the barrel in cannon widths (as drawn upright; counted and measured on the
    // art's glint frame: AltitudeLowPassTest). Every VOLLEY is one shell from each tube at once, each from its own mouth.
    public float[] tubes = GroundCannonTuning.Single;
    public int Tubes => tubes != null && tubes.Length > 0 ? tubes.Length : 1;
    public float TubeX(int k) { return tubes != null && tubes.Length > 0 ? tubes[((k % tubes.Length) + tubes.Length) % tubes.Length] : 0f; }
    // The world whose cannon art this one wears (Spire borrows Desert's until its own): null = its own world.
    public string artWorld;
    string ArtKey => (artWorld ?? world).ToLowerInvariant();
    public string Art => "Altitude/" + ArtKey + "_cannon_" + index;
    public string BaseArt => Art + "_base";       // 128 x 128: the mount, no barrel
    public string TurretArt => Art + "_turret";   // TurretFrames x 192 (GroundCannonTuning.Frame*: idle, hum, aim, charge, glint, fire, cool, wreck); pivot at the cell's centre; a long barrel drawn pointing up (it overhangs the base), a battery's tube mouths down (ArtUp)
    public string PadArt => "Altitude/" + ArtKey + "_pad";   // 192 x 192: the emplacement footprint, soft-edged, of the ground's own material
    public string AfloatPadArt => PadArt + "_afloat";   // ... and, where the world has one (Tide), the moored floating platform a cannon on water stands on
    public string ShellArt => "Altitude/" + ArtKey + "_round_" + index;
    public string FlashArt => "Altitude/" + ArtKey + "_flash";
}

public static class GroundCannonTuning
{
    // ---- when they fire: THE BARRAGE (user, playtest 2026-11-30: "back to back the cannons shooting like crazy at you") ----
    // Salvo after salvo from every cannon in the firing band, their shells ShotGap apart across all of them combined: .1 s
    // as the pass turns hostile (10 shells a second), .05 s by its end (20 a second). Each cannon's whole tell is its muzzle
    // glint; the next cannon's glint starts while the last salvo is still leaving, so the stream does not let up -- except
    // for the elites' turn: after SalvoSeconds of fire, with an elite in the fight, the guns hold for EliteTurnSeconds.
    public const float FirstVolleySeconds = 1.2f;   // after the ship reaches low altitude
    public const float ShotGapStart = .1f, ShotGapEnd = .05f;   // seconds between shells, all cannons combined: start of the pass .. its end
    public const float RampSeconds = AltitudeTuning.ThreatSeconds;   // the pass's length: intensity 0 -> 1 over it
    public const float SalvoSecondsStart = 4f, SalvoSecondsEnd = 6f;   // a spell of fire before the elites' turn: early .. late
    public const float LullSeconds = .6f;           // the breath between spells with no elite in the fight
    public const float EliteTurnSeconds = 2.4f;     // with an elite in the fight: after a spell has landed, the cannons wait at least this long (the elites' turn)
    public const float GlintSeconds = .25f;         // the muzzle glint before a cannon's salvo: the whole warning at the cannon
    // ---- the gravity run's guns (CannonPattern.Rail / Cross / Bracket) ----
    public const float RailGlintSeconds = .6f;      // the Rail's long tell: its muzzle glints this long before the multi-tap
    public const float RailTapGap = .22f;           // ... its slugs land this far apart, all on the same point
    public const float BracketDelay = .32f;         // the Bracket's killing shell lands this long after its ranging pair
    public const float BracketSpread = 1.25f;       // ... the pair lands this far either side of the led point (x its spread)
    public const float IdleTrackSpeed = 4f;         // a turret's aim point follows the ship (u/s): the long guns look at you
    public const float LeadSeconds = .18f, LeadMaxSpeed = 4f;   // a salvo is aimed where the ship will be this much later (a slight lead)
    // THE TURRET (user: "this cannon is not really following"). It turns toward its aim point at TurretTurnRate -- heavy: a
    // quarter turn takes .64 s -- drawn in TurretSteps headings (22.5 degrees apart: a turning point-filtered sprite would crawl
    // pixel by pixel every frame; a stepped one reads as a geared mount ratcheting round). Through its glint it is drawn at
    // its exact heading, still turning; as it fires it SNAPS onto the exact led point and stays LOCKED there until its whole
    // salvo has left and the last kick has settled: every shell leaves its muzzle tip along the barrel, the turret kicked
    // back RecoilKick each time.
    public const float TurretTurnRate = 140f;       // deg/s
    public const int TurretSteps = 16;              // headings it is drawn in while it turns
    public const float RecoilKick = .07f;           // the kick back along the barrel as a shell leaves, in cannon widths (~9 px of the 128 px base) ...
    public const float RecoilSeconds = .14f;        // ... back in place this long after
    public const float MuzzleOffset = .66f;         // a long gun's muzzle tip, from the turret's pivot, in cannon widths along the barrel (84 px of a 128 px base)
    public const float BatteryMuzzleOffset = .25f;  // a tube battery's (the tubes' mouths: 32 px below the pivot on the art)
    public const float FlashSeconds = .09f;
    // THE TURRET'S ANIMATION (1.3.0; the strip's cells, one cannon family drawn on PixelLab): it HUMS at rest (a vent breathing
    // HumOn of every HumEvery s), lights its sight while it slews after the ship (AIM: turning faster than AimTurnRate),
    // winds up through its glint (CHARGE for the first ChargeShare of the type's own glint, then GLINT), FIRES (kicked, the
    // flash at its mouths, a puff of smoke off them), cools (COOL: its mouths glowing CoolSeconds after the last shell) and,
    // a wreck on it, is a charred bent WRECK for the rest of the pass.
    public const int TurretFrames = 8;
    public const int FrameIdle = 0, FrameHum = 1, FrameAim = 2, FrameCharge = 3, FrameGlint = 4, FrameFire = 5, FrameCool = 6, FrameWreck = 7;
    public const float HumEvery = 1.1f, HumOn = .28f;
    public const float AimTurnRate = 12f;           // deg/s: a turret slewing faster than this lights its sight (the AIM cell)
    public const float ChargeShare = .5f;
    public const float CoolSeconds = .45f;
    public const float FireSmokeAlpha = .55f, FireSmokeLife = .55f;   // the puff off the mouths as a shell leaves
    // The barrel's lay: through its glint the aim point IS the led point (CannonAim.Lead, every frame), so the barrel the pilot
    // sees glint is the barrel that fires -- the shell is laid along it (where its line crosses the led point's row), never a
    // snap to somewhere else. Only a barrel still more than LayMaxSlack off (an aim point that jumped) is laid onto it.
    public const float LayMaxSlack = 25f;
    public const float LayHoldMax = .5f;            // s: the longest a run-out glint holds its fire for its barrel to come back on (GroundCannons.HoldLay)
    public const float BreatherSeconds = .5f;       // after an elite's attack (or its last shot) before a cannon may fire

    public static float ShotGap(float intensity) { return Mathf.Lerp(ShotGapStart, ShotGapEnd, Mathf.Clamp01(intensity)); }
    public static float SalvoSeconds(float intensity) { return Mathf.Lerp(SalvoSecondsStart, SalvoSecondsEnd, Mathf.Clamp01(intensity)); }
    // Shells in one salvo of `d`: its own count, half as many again by the end of the pass, one more from loop 6 -- rounded
    // up to whole volleys (a multiple of its tubes: every tube fires each time). A flak's count is its fragments: its
    // volley is its carriers, one a tube (CannonVolley.Add).
    public static int SalvoShells(CannonDef d, float intensity, float loopFactor)
    {
        int n = d.shells + Mathf.FloorToInt(d.shells * .5f * Mathf.Clamp01(intensity) + .5f) + (loopFactor >= 6f ? 1 : 0);
        int t = d.Tubes;
        return d.pattern == CannonPattern.Flak || t <= 1 ? n : (n + t - 1) / t * t;
    }
    // THE RELOAD: a cannon's volleys go VolleyGap apart -- its tubes x ShotGap -- so a battery's three shells at once take
    // as long as three single shots would: the barrage's shells a second stay what they were, whatever the tubes.
    public static float VolleyGap(CannonDef d, float intensity) { return ShotGap(intensity) * (d != null ? d.Tubes : 1); }
    // The mouths, measured on the art (px from the cell's centre / 128): one long barrel, the Hail Battery's twin barrels,
    // the three-tube and four-tube batteries.
    public static readonly float[] Single = { 0f };
    public static readonly float[] Twin = { -6f / 128f, 6f / 128f };
    public static readonly float[] Three = { -23f / 128f, 0f, 23f / 128f };
    public static readonly float[] Four = { -31f / 128f, -11f / 128f, 11f / 128f, 31f / 128f };
    public const int MaxTubes = 4;
    // a shell the budget takes out of a volley still leaves its tube -- as a harmless AIRBURST this far along its way
    public const float AirburstShare = .5f;

    // ---- the shell (user: "too slow feels like a balloon ... their warnings are too obvious") ----
    // PERSPECTIVE (user: "perspective growth"): a shell's drawn size is 1 / its distance from the camera, the distance closing
    // at a steady rate from the ground (1 / StartScale away) to the play layer (1): size = 1 / (1/Start - (1/Start - 1) h).
    // Small nearly all the way (a fifth of its size half-way), and it swells fast at the end. What it may HIT is not read off
    // its drawn size: it is dangerous from HitFrom of its flight (the last 2.9 %) until LingerSeconds after arrival.
    public const float StartScale = .1f;            // its drawn size at the muzzle, x its full size
    // its full drawn size (user: "the cannons do get too big when they hit same altitude as the ship"): its hit circle's
    // width, but never more than ShellDrawMax -- a heavy shell is at most about the ship's size at its row (the hull is
    // about .98 across), a single round smaller. Its hit circle stays its radius (CannonDef.radius), whatever is drawn.
    public const float ShellDrawMax = .8f, BurstBloom = .5f;
    public static float DrawnSize(float radius) { return Mathf.Min(radius * 2f, ShellDrawMax); }
    // a depth charge (the Depth Charge Thrower's canisters) tumbles end over end; every other shell flies nose first
    public const float TumbleRate = 540f;
    public static bool Tumbles(byte index, string world) { return index == 1 && world == "Tide"; }
    public const float HitFrom = .971f;             // the share of its WAY (CannonVolley.Progress) from which it can hit
    // THE SLOW RISE (user, 2026-12-01: "maybe have them travel slower to the surface?"): a shell fired from a muzzle eases
    // out of the barrel. Over the first RiseEase of its flight it speeds up from RiseStartSpeed of its old steady speed to
    // exactly that speed, and flies the rest of its way at it -- so its arrival, its hit window, its landing marker and
    // everything the budget reads (seconds before the impact) are what they were, and only its time low over the ground grows:
    // its flight is RiseStretch x what it was (CannonVolley.Add; a flak's fragments fly on from their split unchanged).
    public const float RiseStretch = 1.12f, RiseEase = .35f;
    public static float RiseStartSpeed => (2f * (1f - RiseStretch) / RiseEase + RiseStretch) / RiseStretch;   // .39
    // THE LOW LOOK (user: "make it slightly more visible when it's lower to the ground? they are harder to see"): small and
    // far over busy ground art, a shell is drawn with a crisp dark INK outline (four flat copies, InkTexels of the ground's
    // texels out, as the cannons are outlined), a bright CORE on it and a small warm HALO under it -- dark against snow and
    // sand, bright against lava crust and night decks, so it reads on every world. All three are at full strength until
    // LowFullUntil of its way, and fade out by LowGoneAt (it is about half its full size there): the late look is unchanged.
    public const float LowFullUntil = .3f, LowGoneAt = .65f;
    public const float InkTexels = 1.5f, InkAlpha = .92f;
    public static readonly Color ShellInk = new Color(.035f, .03f, .045f, 1f);
    public static readonly Color ShellCore = new Color(1f, .98f, .9f, 1f), ShellHalo = new Color(1f, .78f, .42f, 1f);
    public const float CoreShare = .18f, CoreMinTexels = 2f, CoreAlpha = .95f;       // the core: this share of the shell's drawn frame (about its body's width), never under this many ground texels
    public const float HaloShare = 1.9f, HaloPadTexels = 6f, HaloAlpha = .5f;        // the halo: the larger of this x its size and its size + this many texels each side
    public static float InkUnits => InkTexels * PixelUnits;
    public static float LowLook(float progress) { return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LowFullUntil, LowGoneAt, progress)); }
    public static float CoreSize(float size) { return Mathf.Max(size * CoreShare, CoreMinTexels * PixelUnits); }
    public static float HaloSize(float size) { return Mathf.Max(size * HaloShare, size + 2f * HaloPadTexels * PixelUnits); }
    public const float LingerSeconds = .07f;        // it can still hit this long after arrival (the impact frame)
    public const float BurstSeconds = .16f;         // then it bursts past the camera, harmless
    public const float MinFlight = .55f;            // no shell ever arrives sooner than this after it leaves the muzzle
    public const float LoopFlightStep = .01f, MinFlightScale = .8f;   // later loops: flights x (1 - step x (factor - 1)), not under this
    public const float MarkerSeconds = .3f;         // the landing marker: small, faint, only for the last this long
    public const float MarkerAlpha = .42f;          // ... at most this opaque
    public const float FlakSplitShare = .45f;       // a Flak shell splits this far through its flight
    // FLAK AIRBURSTS (user: "flak airbursts"): some shells do not come all the way down -- they BURST in the air at the ship's
    // row: a flash, a dark smoke puff that hangs and drifts with the scroll, a small shrapnel ring. A burst hits only within
    // BurstRadius of its point (budgeted like any shell), and hits other enemies the same way (hostile fire). The bursts:
    // every flak fragment, every BurstEvery-th volley of the other guns, and (harmless, short of the ship) a shell the
    // budget takes out of a volley and a dud.
    public const float BurstRadius = .26f;
    public const int BurstEvery = 3;
    public const float PuffSeconds = 1.3f, PuffGrow = 2.4f, PuffAlpha = .55f;   // the smoke puff: it hangs this long, grows to this x the burst, this dark at first
    public const float ShrapnelSeconds = .22f, ShrapnelReach = 2.2f;            // the shrapnel ring: out to this x the burst radius in this long
    public const int Puffs = 24;                    // the pool of bursts (smoke, ring, flash) drawn at once
    // THE SHADOW (user: "a full-flight shadow"): a soft dark disc on the ground under every shell, the whole flight. Far
    // below it starts ShadowFar down-right of the shell (the light is upper-left) and faint; it closes on the shell and
    // darkens as the shell comes down onto its point.
    public const float ShadowFar = 1.1f, ShadowAlphaFar = .1f, ShadowAlphaNear = .42f, ShadowSize = .7f;
    // ELITES CRASH INTO THE CANNONS (user: "when we kill elites elites should crash down into the cannons to disable them";
    // again 2026-11-30: "when elites are shot down they shrink in size and fly down into the cannon and crash into the cannon
    // while smoking and cause cannons to disable"). EVERY elite the pilot shoots down while a live cannon is on screen --
    // in the low pass, or in the dive once the cannons are up -- falls as a burning, spinning wreck, and with
    // EliteCannonKillChance (below; it was every one until 2026-12-13) it falls onto one: the NEAREST
    // live one on screen to where it was shot down, one ahead of the ship (up the screen from it) counting WreckAhead nearer,
    // one another wreck is already falling onto only when there is no other (WreckReach covers the whole view: no cannon on
    // screen is out of reach). Over WreckSeconds it shrinks away from the camera (to WreckFarScale: perspective), spins
    // (WreckSpin), trails thick smoke with embers in it (a puff every WreckSmokeEvery, each TrailSeconds) round a flickering
    // fire, and curves in on its cannon -- out along its own momentum and bowed WreckBow to the side first, so the swing
    // onto the gun reads as steering in. On impact: a large blast, a camera kick (WreckKick) and the explosion's sound,
    // and the cannon is dead for the rest of the pass -- charred (WreckTint), knocked askew (WreckTilt; its turret slumps
    // WreckSlump), a scorch round it, smoking (a puff every SmoulderEvery); it neither turns nor fires (the shells it
    // already has in the air carry on, the ones still in its tubes never leave). No cannon on screen: it crashes on open
    // ground where it falls (WreckDrift of its momentum, WreckDrop down the screen).
    public const float WreckSeconds = 1.6f, WreckReach = 30f, WreckAhead = 1.6f, WreckDrift = .35f, WreckDrop = .7f, WreckBow = .32f;
    // THE WRECK'S ODDS (user, 2026-12-13: "killing elites on low rides gives about 30 - 50 % chance to kill a cannon on the
    // floor vs guaranteed"). A pilot's kill with a live cannon on screen rolls this chance (GroundCannons' own seeded stream,
    // GroundCannons.SeedWreckRoll): a hit goes down onto the cannon exactly as above and disables it; a miss still falls,
    // burning and smoking, but onto open ground where it would have come down on its own, and the cannon fights on.
    // Tune within .30 - .50 (AltitudeLowPassTest.WreckChance holds the band and the measured rate).
    public const float EliteCannonKillChance = .4f;
    public const float WreckFarScale = .3f, WreckSpin = 300f, WreckSmokeEvery = .03f, TrailSeconds = .85f, SmoulderEvery = .14f;
    public const float WreckKick = .05f, WreckTilt = -11f, WreckSlump = 23f, ScorchScale = 1.7f, ScorchAlpha = .72f;
    public const int Wrecks = 4;                    // wrecks falling at once (pooled)
    public const int TrailPuffs = 112;              // the wrecks' smoke trails and the dead cannons' smoke (pooled; the oldest goes)
    // charred, but still read on the darkest ground (Ember's): the art darkened toward soot, not to black
    public static readonly Color WreckTint = new Color(.46f, .38f, .33f, 1f);
    // the fire and the embers; the smoke a mid grey, so it reads on dark ground and light alike
    public static readonly Color Ember = new Color(1f, .58f, .18f, 1f), Soot = new Color(.4f, .37f, .35f, 1f);
    public const float TrailStep = .07f;            // the two streak copies behind a shell, this share of the flight (in time) apart

    // ---- fairness: the budget every salvo is checked against before it is fired (CannonShells.Budget) ----
    public const float ShipRadius = .28f;           // the pilot's circle (DodgeBot.ShipRadius)
    public const float BudgetMargin = .08f;         // extra clearance the budget demands round every shell
    public const float BudgetSpeed = 5f;            // the walker the budget flies (u/s): the ship flies 7 (DodgeBot.Speed), and its pilot can PAUSE and blink besides
    public const float SightSeconds = .45f;         // a shell's landing point can be read this long before it lands (its line of flight, then the marker)
    public const float BudgetReaction = .12f;       // ... and the walker reads it this much later than that
    public const float BudgetSight = SightSeconds - BudgetReaction;
    public const float CurtainGap = 1.5f;           // the gap a Curtain leaves (ship 0.56 + margins)
    public const float CurtainNear = .75f;          // ... its middle this far (+ up to .3) from the ship, on the open side
    public const int MaxShells = 48;                // the pool: 20 a second x (.9 s flight + burst) + the salvo being laid

    // ---- on the ground ----
    // SCALE FROM THE WORLD, not from the ship: an emplacement is a ground object of the backdrop -- about house-sized or
    // smaller, never bigger than the buildings painted around it (StructureSize, measured on each world's tiles) -- and, like
    // every prop, it is drawn GroundScale x its size: small early in the dive, full size down low, shrinking on the climb.
    // It reads by its outline, its long barrel and its muzzle flash, not by being big; the SHELLS are what grows toward you.
    // Sizes are in px of the 896 px ground tile, measured on each world's tiles (the story variants where there is one):
    // the median "house-sized" painted structure, the largest of that kind (a small warehouse, a ruin, a rig), and the cannon's
    // base -- about one house, a small warehouse at most.
    //                                   Frost  Verdant  Ember  Tide  Storm  Desert
    static readonly float[] HousePx = {  27f,   42f,     60f,   50f,  77f,   50f,  50f };
    static readonly float[] LargePx = {  45f,   62f,     118f,  75f,  95f,   73f,  73f };
    static readonly float[] BasePx =  {  27f,   35f,     44f,   40f,  44f,   40f,  40f };   // ("smaller is better": one ordinary house; the user's sizes)
    static readonly string[] SizedWorlds = { "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert", "Spire" };
    static int SizeIndex(string world) { return System.Array.IndexOf(SizedWorlds, world); }
    public const float TileGroundUnits = 7.3f;      // the 896 px ground tile's width in ground units (TileZoom .98 of a 7.44 u view)
    public const float PixelUnits = TileGroundUnits / 896f;
    public static float StructurePixels(string world) { int i = SizeIndex(world); return i >= 0 ? HousePx[i] : 0f; }
    public static float LargestPixels(string world) { int i = SizeIndex(world); return i >= 0 ? LargePx[i] : 0f; }
    public static float BasePixels(string world) { int i = SizeIndex(world); return i >= 0 ? BasePx[i] : 44f; }
    public static float StructureSize(string world) { return StructurePixels(world) * PixelUnits; }
    // A cannon's base, drawn width in ground units on `world` (x the ground scale down low): .22 (Frost) .. .36 (Ember, Storm).
    public static float SizeFor(string world) { return BasePixels(world) * PixelUnits; }
    public const float MaxSize = .37f;              // the largest base on any world (placement margins)
    public const float ShipWidth = .78f;            // the flown hull's width in play (shopingShips.ReferenceHullSize x ShipScale.Main)
    public const float MaxOfStructure = 1.05f, MinOfStructure = .5f;   // a base is between these shares of its world's median house-sized structure, and never over its largest
    // (user, 2026-12-08: "when going low make sure there are a lot more cannons present": was 2 apart, 6 alive)
    public const float MinSpacing = 1.15f;          // ground units between any two cannons: close batteries, never one footprint on another
    public const float PadScale = 1.5f;             // its emplacement pad, x the cannon's width (the pad art is 192 px to the base's 128)
    public const float Core = .75f;                 // its footprint (GroundPlanner.HalfX) as a share of Size: the pad's solid part
    // GROUNDED: a contact shadow down-right of the base (the backdrops' light is upper-left), and the whole emplacement drawn
    // at the ground's own grade -- Dim x the variant's brightness (a night variant draws darker), never brighter than painted.
    public const float ShadowAlpha = .28f, ShadowOffset = .1f;
    public const float Dim = .82f, MinDim = .45f;
    public const float MaxDrawnLuminance = .66f;    // as drawn, a cannon stays under the backdrops' set-piece ceiling (WorldBackdropTest)
    public const int Pool = 14;                     // cannons alive at once at the very most (the ground crawls: one stays in view ~30 s)
    public const float FireFromY = .08f, FireToY = .88f;   // a cannon fires only between these shares of the view's upper half
    // pad; shadow +1, outline +2 (four copies), base +3, turret outline +4 (four copies), turret +5, flash +6, beacon +7: on the ground, over every
    // backdrop layer, under the far shells, the ship's shadow and the veil
    public const int Order = AltitudeVeil.Order - 10;
    // READABLE BY CONTRAST (never by size): a crisp outline OutlineWidth wide (x the cannon's width: about 2 px on a phone)
    // round the base and the turret -- INK on the lit grounds, a RIM OF LIGHT in the world's colour on the dark ones (ink
    // on Ember's black crust or Storm's night decks would not show); the turret drawn TurretRim of the way from the ground's
    // grade to full light; a beacon in the world's colour.
    public const float OutlineWidth = .05f, OutlineInk = .04f, OutlineAlpha = .9f, RimAlpha = .8f;
    public const float TurretRim = .7f;
    static readonly string[] DarkGrounds = { "Ember", "Storm" };
    public static bool RimLit(string world) { return System.Array.IndexOf(DarkGrounds, world) >= 0; }
    public static Color OutlineColor(CannonDef d)
    {
        if (d != null && RimLit(d.world)) return new Color(.5f + .5f * d.glow.r, .5f + .5f * d.glow.g, .5f + .5f * d.glow.b, RimAlpha);
        return new Color(OutlineInk, OutlineInk, OutlineInk * 1.3f, OutlineAlpha);
    }
    public const float BeaconEvery = 1.1f, BeaconOn = .22f, BeaconScale = .42f;   // a .22 s blink every 1.1 s, x the cannon's width
    public const float GlintScale = .85f;           // the muzzle glint at its fullest, x the cannon's width
    public const int ReticleOrder = AltitudeVeil.Order + 1;   // the landing markers
    public const int ShellFarOrder = AltitudeVeil.Order - 2, ShellNearOrder = 40;
    public const float ShellNearFrom = .4f;         // from this share of its way a shell is drawn over the play layer

    static readonly Color Ice = new Color(.55f, .92f, 1f), Leaf = new Color(.62f, 1f, .42f), Fire = new Color(1f, .55f, .2f),
                          Sea = new Color(.3f, .95f, .85f), Neon = new Color(1f, .4f, .95f), Sand = new Color(1f, .82f, .4f);
    const GroundClass Land = GroundClass.Land, Water = GroundClass.Water, Clearing = GroundClass.Open | GroundClass.Built,
                      Deck = GroundClass.Built | GroundClass.Canopy,     // (Tide: its painted city, rooftops and breakwaters; v3 marks them C)
                      Dune = GroundClass.Water | GroundClass.Open | GroundClass.Built;   // (the Desert's mask: C is painted feature, never stood on)
    const GroundClass None = GroundClass.None;

    static CannonDef D(string world, int index, string name, CannonPattern p, int shells, float radius, float flight, float stagger, float spread, GroundClass on, GroundClass alt, Color glow)
    {
        return new CannonDef { world = world, index = index, name = name, pattern = p, shells = shells, radius = radius, flight = flight, stagger = stagger, spread = spread, on = on, alt = alt, glow = glow };
    }

    // The 24 (18, and the gravity run's six). Materials follow the world: ice, vines and seeds, fire, water, neon and lightning, sand and glass. WHERE each
    // stands follows the world's story: Frost on Port Halvard's quays and the headland (built or open ground, never the leads);
    // Verdant in the clearings, else an overgrown bunker in the jungle edge (never on a road, a rail or a bridge; never the river); Ember on the lava-rock crust (never the lava);
    // Tide on a rooftop, a breakwater or a quay edge -- and only where a stretch has none, afloat on a moored gun platform
    // (its own pad: pontoon, mooring lines, foam), never loose in the channel; Storm on a
    // platform or a rig deck; Desert on a dune ridge or the flats beside the ruins (never on a painted feature).
    public static readonly CannonDef[] All =
    {
        //                                                      shells radius flight      spread
        D("Frost",   1, "Icicle Lance",         CannonPattern.Heavy,   4, .42f, .85f, 0f,   .8f,   Clearing, Land,  Ice),
        D("Frost",   2, "Hail Battery",         CannonPattern.Flak,    5, .3f,  .85f, 0f,   .85f,  Clearing, Land,  Ice),
        D("Frost",   3, "Rime Mortars",         CannonPattern.Volley,  4, .36f, .75f, 0f,   .85f,  Clearing, Land,  Ice),
        D("Verdant", 1, "Seed Mortar",          CannonPattern.Tracker, 7, .32f, .7f,  0f,   .52f,  Clearing, Land,  Leaf),
        D("Verdant", 2, "Spore Burst",          CannonPattern.Flak,    6, .3f,  .85f, 0f,   .88f,  Clearing, Land,  Leaf),
        D("Verdant", 3, "Thorn Vine",           CannonPattern.Walk,    6, .32f, .7f,  0f,   .55f,  Clearing, Land,  Leaf),
        D("Ember",   1, "Magma Mortar",         CannonPattern.Heavy,   4, .44f, .9f,  0f,   .82f,  Land,     None,  Fire),
        D("Ember",   2, "Cinder Flak",          CannonPattern.Flak,    5, .3f,  .8f,  0f,   .82f,  Land,     None,  Fire),
        D("Ember",   3, "Slag Triple",          CannonPattern.Volley,  4, .36f, .75f, 0f,   .85f,  Land,     None,  Fire),
        D("Tide",    1, "Depth Charge Thrower", CannonPattern.Ring,    8, .3f,  .8f,  0f,   1.3f,  Deck,     Water, Sea),
        D("Tide",    2, "Water Spout",          CannonPattern.Heavy,   4, .42f, .85f, 0f,   .8f,   Deck,     Water, Sea),
        D("Tide",    3, "Brine Battery",        CannonPattern.Curtain, 6, .32f, .8f,  0f,   .66f,  Deck,     Water, Sea),
        D("Storm",   1, "Tesla Coil",           CannonPattern.Volley,  4, .36f, .7f,  0f,   .85f,  GroundClass.Built, Land, Neon),
        D("Storm",   2, "Ball Lightning",       CannonPattern.Tracker, 7, .32f, .7f,  0f,   .52f,  GroundClass.Built, Land, Neon),
        D("Storm",   3, "Neon Flak",            CannonPattern.Flak,    5, .3f,  .8f,  0f,   .8f,   GroundClass.Built, Land, Neon),
        D("Desert",  1, "Sand Mortar",          CannonPattern.Heavy,   4, .43f, .85f, 0f,   .8f,   Dune,     None,  Sand),
        D("Desert",  2, "Glass Flak",           CannonPattern.Flak,    6, .3f,  .85f, 0f,   .86f,  Dune,     None,  Sand),
        D("Desert",  3, "Dune Battery",         CannonPattern.Walk,    6, .32f, .7f,  0f,   .55f,  Dune,     None,  Sand),
        // the gravity run's guns (1.3.0): one more per world, each a shape and a tell of its own
        D("Frost",   4, "Glacier Rail",         CannonPattern.Rail,    4, .4f,  .8f,  0f,   .6f,   Clearing, Land,  Ice),
        D("Verdant", 4, "Bramble Cross",        CannonPattern.Cross,   9, .32f, .75f, 0f,   .72f,  Clearing, Land,  Leaf),
        D("Ember",   4, "Caldera Bracket",      CannonPattern.Bracket, 5, .38f, .8f,  0f,   .9f,   Land,     None,  Fire),
        D("Tide",    4, "Harpoon Rail",         CannonPattern.Rail,    4, .4f,  .8f,  0f,   .6f,   Deck,     Water, Sea),
        D("Storm",   4, "Arc Cross",            CannonPattern.Cross,   9, .32f, .75f, 0f,   .72f,  GroundClass.Built, Land, Neon),
        D("Desert",  4, "Dust Bracket",         CannonPattern.Bracket, 5, .38f, .8f,  0f,   .9f,   Dune,     None,  Sand),
        // Spire's roots: Desert's guns in Desert's art (artWorld) until the tower's own; the same four types
        D("Spire",   1, "Sand Mortar",          CannonPattern.Heavy,   4, .43f, .85f, 0f,   .8f,   Dune,     None,  Sand),
        D("Spire",   2, "Glass Flak",           CannonPattern.Flak,    6, .3f,  .85f, 0f,   .86f,  Dune,     None,  Sand),
        D("Spire",   3, "Dune Battery",         CannonPattern.Walk,    6, .32f, .7f,  0f,   .55f,  Dune,     None,  Sand),
        D("Spire",   4, "Dust Bracket",         CannonPattern.Bracket, 5, .38f, .8f,  0f,   .9f,   Dune,     None,  Sand),
    };

    // Verdant's mask marks roads, rails and bridges Built like its ruins, so nothing stands on Built there (never on a road):
    // a clearing (the school field, a car-park corner), else an overgrown bunker in the jungle edge.
    static GroundCannonTuning()
    {
        foreach (var d in All)
            if (d.world == "Verdant") { d.on = GroundClass.Open; d.alt = GroundClass.Canopy; d.altNear = GroundClass.Open | GroundClass.Built; }
        // the tubes on each drawing (every other type: one long barrel)
        For("Frost", 2).tubes = Twin;      // Hail Battery: twin barrels
        For("Frost", 3).tubes = Three;     // Rime Mortars
        For("Verdant", 3).tubes = Four;    // Thorn Vine
        For("Ember", 3).tubes = Three;     // Slag Triple
        For("Tide", 1).tubes = Three;      // Depth Charge Thrower
        For("Tide", 3).tubes = Four;       // Brine Battery
        For("Storm", 1).tubes = Three;     // Tesla Coil
        For("Desert", 3).tubes = Four;     // Dune Battery
        foreach (var d in All) if (d.world == "Spire") d.artWorld = "Desert";
        For("Spire", 3).tubes = Four;
    }

    public const int PerWorld = 4;
    // The order a pass places its types in: the gravity run's gun (4) second, so every pass shows it (a short pass places 3).
    static readonly int[] typeOrder = { 1, 4, 2, 3 };
    public static int TypeAt(int turn)
    {
        return typeOrder[((turn % PerWorld) + PerWorld) % PerWorld];
    }

    public static CannonDef For(string world, int index)
    {
        foreach (var d in All) if (d.world == world && d.index == index) return d;
        return null;
    }

    public static int Count(string world)
    {
        int n = 0;
        foreach (var d in All) if (d.world == world) n++;
        return n;
    }

    // Flights shorten on later loops (LoopDifficulty.Current, the boss patterns' LoopFactor), never under MinFlight.
    public static float FlightScale(float loopFactor)
    {
        return Mathf.Max(MinFlightScale, 1f - LoopFlightStep * (Mathf.Max(1f, loopFactor) - 1f));
    }

    // The ground rule a cannon is placed by: its story ground, or (alt) the ground it falls back to.
    public static PieceRule Rule(CannonDef d, bool alt = false)
    {
        return alt ? new PieceRule(d.alt, .85f, Core, d.altNear) : new PieceRule(d.on, .85f, Core);
    }

    // How a cannon is drawn on `set`'s ground: Dim x the variant's brightness share (a night variant draws darker), never over 1.
    public static float DimFor(BackdropSet set)
    {
        if (set == null) return Dim;
        float vb = set.Spec.VariantBrightness(set.Variant);
        return Mathf.Clamp(Dim * Mathf.Min(1f, vb), MinDim, 1f);
    }
}
