# Ember v3 "Ash Ridges" (wild redo): The Ashfall Lee

**Recommendation: REPAINT.** The current tile is generator texture: one motif (ash swirl + lava squiggle + small cone + ash heap)
stamped hundreds of times, with a refinery, domes, a pit mine and a big volcano dropped on top. Nothing drains anywhere.

## The place
A wide plain downwind of a great volcano that stands off the map to the west. Its ash has fallen here for centuries. Nobody
lives here; the ship has come down in the volcano's lee.

## Natural logic and flows
- **Wind:** one wind, from the west. It carried the ash here and combs it into long **ash ridges** lying ACROSS its path (crests
  north-south): a long lit windward slope on the west, a short steep dark lee face on the east. Ridges run a stretch and end;
  neighbours fork and rejoin. Ash is deepest in the east (downwind), so the ridges there are tallest and closest.
- **Water:** the plain slopes gently south. Rain cuts rills down every slope; they collect in the troughs between ridges and run
  out to **the Wash** through gaps in the ridges, always joining it pointing downstream. The Wash is the lahars' road south:
  smooth pale grey mud, braided bars, one thin warm thread of water. Low, calm ground: the flight lane.
- **Fire:** one young **cinder cone** in the east, crater glowing, south-west wall breached. Its one **lava flow** has run downhill
  over the buried ridges into the Wash and steams where its front meets the wet mud. A **fumarole line** of four vents on its
  north-east flank, ringed with yellow sulphur. No other glow anywhere.
- **Old ground:** three **kipukas**, islands of old black rock the ash never buried, each with a scoured moat on its windward side
  and a long pale ash tail in its lee.

## Key features
1. The ash ridges (the whole plain). 2. The Wash. 3. The cinder cone, its flow and the steaming front. 4. The three kipukas.

## Human trace (one)
A small tracked **survey crawler** half buried in the lee of the middle kipuka, its track already drifted over.

## Mood
Grey, hushed, soft ash in the air; dark warm greys and brown-greys, black rock, the only colour the cone's orange and the
sulphur's yellow. Rendered like the anchors: crisp pixel art, hard edges, limited muted palette, gritty micro-detail.

## Alive pass
Ash streamers blown off the east ridge crests on gusts; the cone's crater glow pulsing and throwing embers; steam at the flow's
front; wisps from the fumaroles; heat haze over the flow; dust gusts along the Wash. (Ember overlay machinery as in
feat/caldera-fields-story.)

## Placement table
| prop / life / zone | site | reason |
|---|---|---|
| launch sites (4) | 3 on the Wash's broad bends, 1 on the flat lee of the west kipuka | the only flat open ground; the ridges are too steep |
| eruptions / ash palls | none dealt at random; the cone is the only fire | one source of fire, by the story |
| survey crawler (painted) | lee of the middle kipuka | it sheltered there from the wind and was buried |
| glow + embers | the cone's crater | the only open vent |
| steam | the flow front in the Wash | lava meeting wet mud |
| fumarole wisps | the four vents NE of the cone | the vents |
| heat haze | over the lava flow | the only hot ground |
| ash streamers (2) | east ridge crests | deepest ash, strongest lee: where the wind lifts it |
| dust gusts | along the Wash | the wind's open road |
| keep-outs | cone, flow, vents, kipukas, crawler | painted features; nothing lands on them |

Quiet ground left empty: the west ridges and the middle of the Wash between sites. No even scatter.
Sketch: ember_v3_wild_sketch_v1.png. Current: ember_v3_wild_current.png.

## Revisions (user, 2026-11-30)
- **"lets have a massive volcano too please flowing laval"**: the great volcano is no longer off the map. It is the loop's landmark:
  a massive cone (VC 272, 2850; about 60% of the width, ~1200 texels tall), erosion barrancos over its full radius, an old black flow
  down its south-west flank, a collapsed side vent (a steaming horseshoe scar) on its north-west flank. The Wash bends east round its
  foot. Three long LIVE flows leave the crater and reach the Wash, each front steaming on the wet mud: a braided channel, a lava tube
  with three glowing skylights that breaks out again, and an open flow. No launch site on the cone; the whole cone is keep-out.
- **"make the lava crater portion much bigger"**: the summit crater is a wide collapsed caldera (rim r 188 at 286, 2770: ~2.3x the
  first): slump terraces, a ring of spatter ramparts, a broad lava lake (r 108) with crust rafts and upwellings, three overflow
  notches where the flows spill out. The approved painting of the crater is kept as painted (section 0 composited back over the
  ridge repaint).
- **"dunes looks weird"**: the ash ridges were drawn (and so painted) as slabs. They are sinuous scalloped crests now, softer and
  lower than sand dunes, rounded and dusted grey, a broad lit windward slope fading into the plain with no edge, a darker narrow lee
  face, tapered ends and Y-joins.

## Placement table (as installed)
| what | where | reason |
|---|---|---|
| crater overlay (lake glow, ejected embers, ash plume) | the caldera; the ash column rises off the lake's central vent (texel 280,2760, checked on the smoke close-up) and leans east over the rim | the only open vent of the volcano; the west wind carries its ash east, over the ridges it built |
| lava overlays x4 (flow 1, flow 2, flow 3 open, flow 3 out) | one reach of each live flow | the flows are the volcano's only moving fire |
| skylights | the three holes in flow 3's tube roof | the tube's lava shows only there |
| steam x4 | the three flow fronts on the Wash, the cinder flow's front: each puff source on the painted lava tip (flow 3's at 607,3331) | lava meeting the Wash's wet mud |
| side-vent steam | the horseshoe scar's floor vent | the collapse left a vent breathing |
| cinder cone glow + embers, its flow | the young cone in the east and its breach | the cone is still live |
| fumarole wisps | the four sulphur vents on the cone's flank | gas leaking on its fissure line |
| heat haze | over the cinder flow where it crosses the buried ridges (source on its lava, 559,1582) | still-warm crust |
| ash streamers x2 | the tall east ridges' crests | ash is deepest downwind; the wind lifts it off the crests |
| dust gusts | the Wash at a gully gap | the wind funnels down the gap onto the open mud |
| keep-outs | the whole cone, every flow and front, the kipukas, the cinder cone, every overlay's box | painted features; nothing dealt over them |
| ground cannons, pinned pieces | the ash ridges and the Wash's bends, outside every keep-out (about three quarters of the loop, the lane included) | firm ash and dried mud: a gun stands, a pinned piece lies; never on the cone, a flow or its fronts (AltitudeChangeTest / AltitudeLowPassTest need this ground) |
| gun ground (guns.py -> overlays.json `guns`, 24 discs r 60 (29 before 2026-12-01: five emplacements left empty for the sense rules); gun_ground.py check 0 problems, replay >= 2 placed / >= 2 seen per pass) | 20 on the west ash ridges (their inner backs, down to the cone's apron), 8 on the east ash ridges past the cone (rows 2200-3400, where the volcano's body fills the west) and 1 on a Wash bend; all in the low pass's reach (x 176..660), about one per ~140 rows; each disc is a keep-out too, 90 texels wider (kind gun ground): no eruption, mountain or wreck is dealt that close to a gun | wind-packed ash on the ridge backs is the firmest ground on the plain and overlooks the Wash; the dried mud of a Wash bend holds a gun too; never on lava, the cone, its body, a kipuka or a vent |
| eruptions | only on the free ash ridges (not the cone, not a flow) | ash vents blowing through the deep ash downwind; never on the landmark |
| launch sites | the Wash's broad bends and a kipuka's flat lee | the only firm level ground; never on the cone |
Quiet ground left empty: the west ash plain north of the volcano and the ridge troughs.

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Ember 3`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). Five of the 29 emplacements are left empty: the ridge-back discs ran down straight columns that no spot within their own places could untangle. Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 2 / 2, 3.55, after 2 / 2, 3.32. Held by PlacementSenseTest.
