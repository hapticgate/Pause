# Tide v3 (story redo): The Drowned Harbour City

(Replaces the first redo, whose canals "follow one grid": it read as a grid map with one stamped building per cell.
Story, layout sketch and painted loop approved by the user 2026-11-29.)

## The place
A port at a river mouth, eight hundred years old when the sea took it. It was never built at once: a fishing bay first,
then a walled town on the hill above it, then docks, then a planned quarter on land won from the river, then towers.
The water rose in one bad century and stands at the fourth floor. Scavenger crews live on what still breaks the
surface: they keep a market on the roofs round the old hall, fish pens in the stadium, lamps in the towers.

## What happened
The reclaimed land went first: it had always been below the tide, and when the pumps stopped it sank and part of it
slid into the channel (the Breach). The storm that finished the docks carried a freighter into a warehouse and broke
the bridge's middle span. One tower of the business quarter went down its slope; another fell across the Grand Canal.
The old town, on its hill, drowned last and least. The river still runs to the sea through the middle of it all.

## Terrain logic
- LOW and DEEP: the river's dredged SHIPPING CHANNEL. It bends (round the old hill, past the docks) and is the deepest,
  darkest, emptiest water: the flight lane. The dock basin and the Breach open off it.
- The east bank is flat reclaimed land: sunk deepest. Its street plan only shows as pale lines under dark water.
- The west bank is the old shore and two hills: shallow jade water, crowded roofs.
- Upstream the river splits into a delta of mudbanks and reeds and widens into a lagoon; downstream, past the two
  moles, is the open bay. Lagoon and bay are the same open water, so the loop closes without a seam.
- Four depths of drowning, each its own colour: mudbank / high shallows / awash / sunk.

## Key features and how they connect (in flight order, bay to lagoon)
1. **The outer moles and the harbour light**: two curved breakwaters; the channel passes between their heads.
2. **The Crescent** (west): the oldest shoreline, a curved fishing quay with two rows of houses bending along it,
   boats moored to it. **Docklands** (east): the dock basin, quays awash, two gantry cranes, sheds, containers,
   and **the beached freighter** lying bow-first in a warehouse.
3. **The snapped bridge**: west abutment and first span stand, the middle span lies on the channel bed, the east stub
   faces it. **The sunken tram line** runs on from it under the water, along the boulevard to the stadium.
4. **Old Town** (west, on its hill, an island inside its moat): no grid. Lanes wind out from **the domed hall** on its
   flooded plaza and round it in irregular rings. **The rooftop market**: lamps and rope bridges on the roofs between
   the hall and the channel quay.
5. **The New Quarter** (east): the one gridded district, turned to the quay, broken by **the Breach**, by
   **the toppled tower** across the Grand Canal and by the delta at its north end. **The flooded stadium** holds fish pens.
6. **The Towers** (east ridge) and **the Terraces** (west hillside, rows following the contours, a church).
7. **The Delta**: three channels round mudbanks, a stilt village, fish weirs; then the lagoon.

## Palette and mood
Tide's own green-black sea and jade shallows; rust, wet concrete, slate, copper green; small warm amber windows and
lanterns. Quiet, sunk, lived-in. No neon.

STYLE REPAINT (2026-11-30): the first painting had drifted painterly (soft foam, bright white crests), so the loop was painted again
(repaint.py: the same plan as image 1, four crops of ONLY the two style anchors -- Port Halvard, Forge City -- as image 2, four Codex
sections, stitched) and given a GENTLE pixel finish (pixel.py: light sharpen and local contrast, x.2 over the
water so no white speckle rides the waves; its own 123-colour palette, palette_px.png). The painter's red / green channel buoys in the
roadstead were stamped out (that water is the dealt pieces'). Mood: quiet, the city slowly taken back -- moss and weeds on roofs, kelp
in the shallows, a handful of lit windows. The repaint is darker, so TideTuning.VariantBrightness[3] went .5 -> .7 (the lane as drawn
keeps the old painting's median value, ~.11).
WATER LANES (2026-11-30 backdrop audit): the painter took the plan's dredged-channel band as a straight dark strip with ruled edges
(hard-edged dark rectangles in the water lanes) and the four sections came in at slightly different sea tones (vertical steps).
`repaint.py water` evens it before the finish: over the water away from every quay, mole and boat, the ruled 1-2 texel lines take a
9-wide row median (the wave strokes survive it), and each lane's broad tone (a 15-texel median, so a hard step is caught hard) is
swapped for a wide normalised blur of the water round it -- the waves stay, the rectangles and steps go, the channel keeps a soft
deepening. Same palette; the overlays were re-rendered off the new tile (atlas now 512 x 800).

## Props and moving things
Everything the story names is painted into the ground (boats moored at the Crescent quay, the dock quays, the market). What the game
deals on top -- vessels at anchor, buoys, a hulk's slick, the river-mouth eddy, the floating launch sites, the whales and mantas -- lies
only on the mask's open water: the bay / lagoon, the Crescent's bay, the dock basin and the channel through the city (the harbour's
road: craft lie moored along it, and in the Altitude low pass the gun platforms float in it). Only the sea cluster is dealt
(TideTuning.ClusterWeights v3 = sea only): nothing in this story vents or burns, so no vent fields, flare stacks or rigs. 234 keep-out discs (measured with the tile's wrap across as well as down) cover the whole drowned city, so no piece, crest,
smoke pall or creature is ever over a roof (TideBakedTest, BackdropStoryLoopTest). The current-streak strip is blank on this set.
Nothing under way. The ALIVE pass (2026-11-30, alive.py beside this file; 48 live overlays in one 512 x 800 atlas, TideBaked) rides the painted
spots: cook smoke from two of the delta's stilt huts, an Old Town chimney, a market stall's fire and three Crescent chimneys; steam off a
tower's roof plant; the lit windows and lamps (found on the tile: the stilt village, the towers, the hall's clock, the rooftop market, the
Crescent, the dock sheds) flickering on fixed sequences; the helipad's light, a tower's red roof beacon and the crane jibs' red lamps; the
harbour light's flash; fish rising in the stadium pens; gulls hovering over the Crescent's boats (the one thing aloft); the river running
past the delta's fish weirs, the snapped bridge's fallen span and the Breach's rubble; surf on the mole heads and at the beached freighter's
stern. Smoke leans east.

## Placement (story audit, 2026-11-30)
Every placement has its reason in the story; props cluster where the story has people (the stilt village, the Towers, Old Town, the
Crescent, the Docklands) and the quiet water stays empty. The audit dropped the vent / flare clusters from the water (only vessels, buoys, a slick and an eddy are dealt) and re-anchored every live overlay on the repainted tile. Map: src~/story_sketch/story_placement.py tide.

SMOKE AUDIT (2026-11-30, the user: the smokes placed correctly): every smoke, steam and exhaust column starts at its painted chimney, stack, stove pipe, fire or hole (checked texel by texel on the current painting) and they all lean east with one wind (.22 texels sideways a texel risen). Close-ups: src~/story_sketch alive kit, <world>_smoke_check.png.

| prop | site (tile texels x, y) | story reason |
|---|---|---|
| dealt -- vessels at anchor, mooring buoys, a hulk's slick, the river-mouth eddy; the floating launch docks; whales and mantas | mask W outside every disc | the anchorages of a port: the roadstead (bay / lagoon), the Crescent's bay where the fishing fleet lay, the dock basin, and the channel through the city, the harbour's road, where craft lie moored and the low pass's gun platforms float; the drowned city is under the discs |
| stilt hut cook smoke (2) | 266,444, 219,580 | the stilt village on the delta's islet: scavengers cook on its huts |
| river past the fish weirs (3) | 431,468, 516,550, 455,646 | the river runs to the sea through the delta's fish weirs |
| helipad light (1) | 845,843 | a helipad on a tower roof in the Towers |
| roof warning beacon (1) | 792,942 | the tallest tower's red warning beacon |
| roof plant steam (1) | 662,983 | the Towers: the crews run a roof plant on one tower |
| fish rising in the stadium pens (1) | 695,1645 | the flooded stadium holds the crews' fish pens |
| Old Town chimney smoke (1) | 131,1911 | Old Town on its hill drowned last and least: people still live under its roofs |
| a market stall's cook fire (1) | 329,1914 | the rooftop market the scavengers keep round the domed hall |
| the river running past the snapped span (1) | 520,2470 | the bridge's middle span lies on the channel bed |
| the river pulling past the Breach's rubble (1) | 530,2205 | the reclaimed land slid into the channel at the Breach |
| Crescent chimney smoke (3) | 142,2792, 137,2970, 130,3190 | the Crescent, the oldest shoreline, still lived in along its quay |
| gulls over the Crescent's boats (1) | 248,2975 | the fishing boats moored to the Crescent's quay |
| crane jib lamp (2) | 631,2855, 731,2852 | the Docklands' two gantry cranes |
| the sea at the beached freighter's stern (1) | 745,2955 | the storm drove a freighter bow-first into a warehouse |
| surf on the west mole head (1) | 318,3595 | the outer moles break the open bay's swell |
| surf on the east mole head (1) | 512,3556 | the outer moles break the open bay's swell |
| the harbour light (1) | 344,3551 | the harbour light on the west mole head |
| stilt village lamps (5) | 262,467, 192,414, 327,579, 216,438, 240,503 | the stilt village is lived in |
| tower windows (6) | 743,894, 735,1047, 801,1222, 772,1204, 698,844, 794,1195 | the scavengers keep lamps in the towers |
| the domed hall's lit clock (1) | 262,1987 | the domed hall's clock on the flooded plaza, still lit |
| rooftop market lanterns (4) | 296,1892, 294,1949, 306,1964, 292,1934 | the rooftop market's lamps between the hall and the channel quay |
| Crescent windows (6) | 225,3121, 103,3084, 156,2816, 90,3184, 82,3170, 234,2870 | the Crescent's houses along the fishing quay |
| dock sheds' windows (3) | 810,2813, 754,2819, 653,2799 | Docklands: crews salvage the warehouse sheds |

## What is NOT there
No single lattice, no building-per-cell, no repeated block stamp, no straight ruler channel, no dry land, no pink.

## Placement table: ground cannons (low pass)
The low pass's ground cannons stand ONLY on the story's gun ground (Backdrop3/v3/guns.json, from backdrop_story_v3~/guns.py;
checked and replayed by src~/story_sketch/gun_ground.py). The scavenger crews mount their guns on what still breaks the
surface: every footprint is on the painted deck (mask C: a flat roof, the old town's roofs, the Crescent's quay houses, a
mudbank), never on water; the domed hall, its flooded plaza, the rooftop market, the stadium's fish pens and the toppled
tower are left alone. The bay and lagoon (the moles, the harbour light and the open sea) carried no deck a gun fits on, so a low pass
opening over the open water could go ~26 s with no cannon in view; so (2026-11-30, user-approved) the crews MOOR GUN BARGES out there:
rusty flat steel barges with a gun platform (an empty sandbagged ring: the low pass's cannon stands in it) and crates on deck, tied to
the east breakwater and to old pilings in the roadstead, alternating sides of the shipping channel (kept clear: it is the harbour's
road). Five (barges.py: painted into the tile by Codex, one crop each, with their contact shadows and lapping rings; each deck is mask C
and a 'barge' keep-out disc, so nothing dealt lands on one). gun_ground.py replay: every travel offset now opens with a cannon in view
(0 of 3072 passes over 2 s; before: 543, worst ~45 s).

| what | site (tile texels) | story reason |
|---|---|---|
| ground cannons only (gun discs, 16; 2026-12-01 placement sense) | the delta's west mudbank (288,510 / 252,648) | the stilt village's own guns on its mudbank, facing the lagoon, one at each end of the stilts |
| ground cannons only | the delta's east mudbank (666,492) | a gun post in the reeds on the mudbank opposite the stilt village (its southern twin left empty: it lined up with the west pair) |
| ground cannons only | the Towers' roofs (636,714 / 696,1248) | the crews that keep lamps in the towers keep guns on the flat roofs of the north and south towers; the middle two roofs left empty (they stood in a column) |
| ground cannons only | New Quarter roof by the stadium (702,1518) | a flat roof on the quay side of the grid, off the stadium's fish pens |
| ground cannons only | the old town's roof rings (240,1818 / 216,2022) | the old town drowned last: its north roof ring and the roofs above the market, off the domed hall and the plaza |
| ground cannons only | New Quarter roof on the Grand Canal (588,1800) | a flat roof on the channel side of the grid, north of the Breach |
| ground cannons only | New Quarter roofs south of the bridge (666,2394 / 702,2580) | flat roofs beside the east stub of the snapped bridge and the sunken tram line |
| ground cannons only | the Crescent's north quay house (396,2652) | the fishing quay's one armed roof, over the boats moored to the Crescent; the bridgehead house and the Crescent's other five roofs are left empty (they ran down the quay in one curve, and the southmost sat in the stilt village's keep-out) |
| ground cannons only | the barge inside the east breakwater (582,3426) | moored on the docklands shallows in the breakwater's lee: covers the harbour mouth |
| ground cannons only | the barge off the west mole head (228,3744) | tied off the west mole, west of the channel: the first gun a ship meets coming in |
| ground cannons only | the barge at the east pilings (618,3930) | moored to old pilings in the roadstead, east of the channel |
| ground cannons only | the lagoon barge (594,198) | moored to pilings in the lagoon off the delta, east of the channel: covers the river mouth (the west-pilings barge is painted but unarmed: it made a line with these two) |

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Tide 3`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). The roof guns ran in a column down the Towers and in a curve down the Crescent's quay; the discs kept are one per story place, and 12 of the 28 are left empty (named in the table). Placed and seen in view drop from 3 to 2 per pass at the worst offset: no third armed place stands off the line of the other two in every view, so two is what the story carries. Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 3 / 3, 4.32, after 2 / 2, 3.68. Held by PlacementSenseTest.
