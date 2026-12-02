# Desert v2 (story redo): The Gorge of Ammar

(Replaces "Canyon and Ruins" as it stood: a lilac salt-pan tile, near white and featureless, with mine heads and pools
dropped on it and no canyon or ruin in it at all. Story and layout sketch approved by the user 2026-11-30.)

## The place
A red sandstone plateau, cut through by one deep gorge. A river ran south down the gorge for a million years and dug it.
The gorge gave the first people everything they needed: water all year, shade under the walls, soft stone to carve and
hard stone to build with, and a cataract where a dark basalt dyke crosses the gorge and drops the river over a step.
At that step they built **Ammar**: a temple city on the gorge floor, houses on the benches, homes cut into the cliffs,
a temple on a rock island in an old bend of the river, a dam upstream to hold the floods, and an aqueduct along the wall.

## What happened
The planet dried. The river came less often, then only as floods. Ammar built its dam higher to keep the last of the water,
and the reservoir behind it slowly filled with silt and salt. Then one flood was too big: it broke the dam in the
middle, tore away the east half of the lower town and the middle of the causeway to the temple, and was the last water
the gorge ever carried. Ammar emptied. With no river to sweep it out, the west wind started pouring the plateau's dunes
into the gorge through a low gap in the rim, and the sand buried the south of the city. The giant worms came in with the
sand: they swim the soft floor of the dry riverbed and the dune-choked reach, and never the rock.

## Who is there now
- **A nomad clan** camps below the cataract, where one spring still seeps out of the west wall (the Weeping Wall): a
  pool, a few palms, tents. Caravans come down the gorge floor to trade with them.
- **The mining company** that strip-mines this planet is digging the city's necropolis for relics: tombs in the west
  wall, mounds on the rim. Its mine works the seam at the foot of the east cliff, at the Quarries' mouth, beside its
  crawler hangar's black door; its housing is perched on the east rim above the flood line, where its haul road reaches the top.
- Nobody lives in Ammar itself.

## Terrain logic
- **HIGH**: the plateau on both sides, capped by a pale hard caprock band at the rim. Under it the cliff steps down in
  red layers to a talus slope at the foot. The **west** plateau is a dune sea (the wind blows west to east, so the sand
  piles up on the windward side); the **east** plateau is bare caprock scoured into yardangs, long ridges lined up with the
  wind. The basalt dyke stands proud across both plateaus as a dark ridge and crosses the gorge as the cataract's lip.
- **LOW**: the dry riverbed (the wash) on the gorge floor: pale sand with the braided lines of its last flows. It is the
  lowest, smoothest, calmest ground, and it is the flight lane. Benches (old river terraces) lie either side of it; the
  city stands on them.
- **Flow**: the river ran south (down the page; the ship flies north, upstream). Side canyons join pointing downstream.
  Below the broken dam the flood's gravel fans out over where the east of the town was.
- **Wind and erosion**: wind from the west. Sand ramps spill over the west rim through the Sand Gap and buries the south
  reach in dunes whose crests run north to south. The east rim is wind-polished bare rock. The reservoir floor is a dry
  crust of silt and salt, with "bathtub rings" of old water levels on the walls round it.
- **Light**: one sun from the upper left. The west wall faces east, away from it, and lies in shadow; the east wall faces the sun and is lit.

## Key features and how they connect (in flight order, south to north)
1. **The Narrows**: the gorge at its tightest, wash and walls only. The loop joins here, so it closes unseen.
2. **The Sand Reach and the Sand Gap**: the gorge widens and the west rim breaks; the plateau's dunes pour in down a
   sand ramp and bury the floor in dunes. This is the worms' country.
3. **The South Gate and the fallen colossi**: the city's outer wall across the gorge, its gateway on the wash, two giant
   statues that once flanked it lying half buried in the sand.
4. **The Necropolis and the company dig**: tombs cut in the west wall and mounds on the rim above; the company's trench
   grid and haul road. Across the gorge, **the Quarries**: an east side canyon whose walls are cut in steps where
   Ammar's building stone came from, cut blocks still lying on the ramp.
5. **The Weeping Wall**: the spring at the foot of the west wall below the cataract: green seep, pool, palms, the nomad camp.
6. **The Cataract**: the black basalt dyke across the gorge, the dry falls lip with the notch the river cut, plunge pools below.
7. **The Lower Town of Ammar** on the west bench: streets that follow the contour of the wall, not a grid; houses of pale
   stone, a plaza and its cistern. **The cliff dwellings** in the west wall above it, two tiers of doorways, and **the Thousand Steps**
   zigzagging up to the rim. Its east half is gone, washed into a gravel bar by the flood.
8. **The Island and the High Temple**: the river once looped east round a rock spur; it cut through the neck, leaving the
   spur as an island mesa in its dry old bend. On top stands the stepped temple. **The Processional Causeway** crosses the
   wash from the town plaza to the island's ramp, broken in the middle by the flood.
9. **The Aqueduct**: a channel cut along a ledge of the west wall, from the dam's intake tower down to the town cistern.
10. **The Broken Dam**: a curved stone wall across the gorge's throat, breached in the middle where the wash runs through,
    with the flood's rubble fan below it.
11. **The Old Reservoir**: the gorge opens into a wide basin floored with pale silt and salt crust, cut through by the wash,
    with bathtub rings on the walls and the intake tower at the dam's west end. North of it the gorge narrows again (back to 1).

## Palette and mood
A RED ROCK canyon, its own set and unlike Desert's khaki (v1), amber (v3) and night (v4) sets: rust and terracotta
walls, pale cream caprock and ruins, warm sand in the wash, deep umber-brown shadows (no purple, no lilac). Colour accents
are few and small: the spring's green and palms, the nomads' dyed tents, the company's orange machines and the
reservoir's pale salt. Hot, silent, monumental: a great place long dead, with two small groups of people at its edge.

## Props and moving things
- **Painted**: the city, temple, dam, aqueduct, tombs, quarries and the spring are all painted into the ground once,
  where the story puts them. The mask blocks every painted feature, every cliff and the island (C).
- **Live props (placed, not dealt)**: only story kinds, each put where its people are (data.py PROPS -> alive.json "props";
  user, 2026-11-30: "make sure to place these in sensible locations"; 2026-12-01: "frankly get rid of the balloons, the mines
  can be on the right side, the houses can be on the cliff and the black door where it is is fine"). Drawn a size down (.8)
  so each whole footprint fits its ground. Going up the gorge (south to north): the company's housing (the **field station**)
  perched on the flat caprock of the east rim (the rim ledge, data.py RIM: free ground in the mask there, nowhere else on the
  plateau), with a crisp contact shadow painted under it; the company's mine (the **dig**) on the east floor at the foot of
  the east cliff, the Quarries' mouth, north of the crawler hangar's black door; then the nomads' **camp** and their couched
  **caravan** by the Weeping Wall's pool on the west, peaceful. No balloons (DesertPropsTuning.StoryKinds; v2's atlas has
  none). Each footprint clears the next by 24 texels or more, no two keep-outs overlap (BackdropStoryLoopTest.DesertPlaced),
  and no three of the props and launch sites within a view stand in a near-straight line: every such triangle is 40+ texels
  high (BackdropStoryLoopTest.DesertSpread, DesertPropsTest.Spread; user, 2026-12-01: "all 4 props are next to each other in
  a line doesnt make sense" -- the first placing stacked all five down one column of the west bench). Nothing else (no
  balloons, oil rigs, wind farms, zeppelins, spaceports, mountains or wrecks): v2's props atlas carries only these four
  kinds (DesertPropsTuning.StoryKinds).
- **Elite launch sites (placed, not dealt)**: six spots the story gives them (alive.py SITES -> alive.json "sites",
  DesertDirector.StorySite); a site goes up only when its own spot scrolls in, and an elite asking for a dock gets the
  next spot ahead (of its kind if the story has one). Never on the ruins, the walls or a prop (BackdropStoryLoopTest.DesertPlaced).
- **Worms** swim only the soft sand: the wash and the Sand Reach (mask W). They never cross the reservoir crust (O),
  the benches (B), the ruins or the rock (C): their whole planned path is checked against the mask, they head up the gorge
  (DesertTuning.SandOnly), and they never touch a prop's or a site's keep-out (BackdropStoryLoopTest, DesertPropsTest).
- **Wanderers**: dust devils over the sand, mirage glints over the reservoir crust. The blowing-sand streak strip stays
  on, as the wind is part of this story.

## Placement table (user, 2026-11-30: "make sure the props are placed in a sensable story driven way not just all thrown down")
Every live thing on Ammar's ground is put where its people or its story put it (texel x, y on the 896 x 4096 tile). Nothing is dealt.

| Prop / site | Site (x, y) | Story reason |
|---|---|---|
| caravan (couched camels) | 372, 2440 | the nomads' camels couched beside the Weeping Wall's pool, the only water in the gorge, between it and the plunge pools |
| camp (nomad tents) | 338, 2580 | the clan's tents on the level bench just south of the pool, in the tomb wall's shade, out of the wash's flood line; peaceful (no gun near) |
| dig (the company's mine) | 550, 2620 | the mine works the cliff-foot seam: its trench grid at the foot of the east cliff, the Quarries' mouth, north of the crawler hangar's door |
| station (the company's housing) | 830, 2975 | the company housing is perched on the rim, above the flood line: the flat caprock of the east plateau by its haul road's top (the rim ledge) |
| balloons | none | no balloons on this layout (user, 2026-12-01: "frankly get rid of the balloons") |
| mirror-array silo (elite site) | 600, 700 | the company's mirror silo on the east salt crust: the flattest, brightest ground in the gorge |
| glass pad (elite site) | 280, 820 | a launch pad on the west salt crust, the silt fused to glass by the rockets; nothing else stands on the dead reservoir |
| canyon dock (elite site) | 505, 1900 | dug into the wash floor just downstream of the island mesa, opposite the lower town, where the last flood scoured it flat |
| crawler hangar (elite site) | 538, 2800 | the company's crawler hangar (the black door) on the east bench at the Quarries' mouth, at the foot of the haul road its crawlers bring the cut stone down; the mine just north of it |
| buried silo (elite site) | 330, 3500 | an old silo half buried as the Sand Gap's dunes poured in |
| worm burrow (elite site) | 540, 3720 | in the soft dunes of the Sand Reach, the worms' own country |
| vultures, 3 circling | over 230, 2890 | riding the thermals off the sunlit floor over the necropolis and the dig |
| vultures, 2 circling | over 690, 1640 | over the island's high temple, the highest ground in the gorge |
| cook smoke / dig dust | on the camp / the dig | ride each live camp and dig |
| sand spills x3 | 112-150, 3262-3418 | the dunes pouring over the broken west rim at the Sand Gap |
| heat shimmer x3 | 330-560, 640-960 | over the pale reservoir crust |
| spring glint | 255, 2457 | on the Weeping Wall's pool |
| dam grit | 452, 1090 | blowing through the dam's breach |
| worms, dust devils, gusts | the wash and the Sand Reach (mask W) | the soft sand only, never through a prop's, site's or loop's keep-out |
| ground cannons only (gun discs, 27 sites, 14 armed since 2026-12-01) | the Narrows' floor (468,96 / 448,3940 [left empty 2026-12-01] / 448,4040 [left empty 2026-12-01]) | the only open ground between the walls where the loop closes; nobody lives here, the guns hold the one way through |
| ground cannons only | the north throat (448,180 [left empty 2026-12-01] / 438,342) | the wash between the upper ruins where it leaves the reservoir: the only clear floor |
| ground cannons only | the reservoir crust (492,582 / 460,750 [left empty 2026-12-01]) | the company's battery on the dead reservoir between its glass pad and mirror silo, off the heat shimmer |
| ground cannons only | the mirror silo's crust (595,945 [left empty 2026-12-01]) | the silo's own guard gun on the east crust, south of the array |
| ground cannons only | above the dam (474,1008) | the last crust before the dam: it covers the breach, clear of the dam grit |
| ground cannons only | the island terrace (540,1368 / 470,1440 [left empty 2026-12-01] / 490,1540 [left empty 2026-12-01]) | the east bench and wash between the Lower Town and the island mesa, below the rubble fan |
| ground cannons only | under the island (474,1668) | the wash south of the broken causeway, under the island's west face |
| ground cannons only | round the canyon dock (396,1740 / 440,2005 [left empty 2026-12-01] / 480,2060 [left empty 2026-12-01]) | the dock's guard guns on the flood-scoured floor either side of its pad |
| ground cannons only | below the Lower Town (460,2140 [left empty 2026-12-01]) | the wash below the town's south end, short of the cataract |
| ground cannons only | the cataract's lip (450,2225 [left empty 2026-12-01]) | the basalt step above the falls, firm rock floor |
| ground cannons only | the open east floor under the cataract (516,2280) | the company's forward gun north of its mine, up the gorge; the nomads at the spring are peaceful (no gun at the spring or the plunge pools) |
| ground cannons only | short of the South Gate (324,3144) | the company's picket on the open floor on the way in to its mine |
| ground cannons only | under the tomb doors (384,2676) | the company's battery on the west floor over the necropolis it digs |
| ground cannons only | under the rim housing (535,3100 [left empty 2026-12-01]) | the housing's guns on the east bench below it, where its haul road comes down |
| ground cannons only | outside the South Gate (558,3348) | the company's picket on the sand outside the gate, between the fallen colossi's shadows |
| ground cannons only | the Sand Reach (648,3546 / 470,3560 [left empty 2026-12-01] / 246,3702 / 366,3846) | the buried silo's guards, dug into the dune troughs round it (the only ground in the Reach; soft sand the worms and dust devils also wander) |

Dealt zones: none. v2's props atlas carries only the four story kinds (no balloons) and all four are placed (StoryProps); no oil rig, wind farm,
zeppelin, spaceport, mountain or wreck is ever dealt on this layout. The low pass's ground cannons stand only on the gun discs above
(guns.py -> Backdrop3/v2/guns.json; `gun_ground.py check / replay Desert 2`): each wholly on the gorge floor (mask W/O/B), never on the
pool, a ruin or a cliff, and clear of every prop, site and alive-spot keep-out.

## The life of the gorge (the alive pass, alive.py -> Backdrop3/v2/alive.json, DesertAlive.cs)
The gorge is dead, but it is not still. Each of these sits where the story says it happens:
- **The Sand Gap**: the dune sea keeps pouring over the broken west rim. Three sand spills hang along the lip (the shared
  sand-plume loop, recoloured into the plateau's own sand).
- **The Old Reservoir**: heat shimmer hangs over the pale crust (three patches), and mirage glints wander it.
- **The Weeping Wall**: the spring pool glints.
- **The Broken Dam**: grit still blows through the breach.
- **The nomad camp**: its cook smoke rises (it rides each live camp). The camp's own strip flickers its fire.
- **The company dig**: its machines throw up dust (it rides each live dig).
- **Vultures**: three circle the thermals over the necropolis and the dig, and two circle the island's high temple.
- **Dust devils** walk the soft sand, and **grit gusts** cross the floor (the Desert wanderers, on the mask).
Every pinned loop has a keep-out. No worm path, dust devil or other wanderer is ever placed through one
(DesertDirector.TouchesProp / PathClear).

## What is NOT there
No random scatter of rocks or ruins, no generator noise, no stamped houses, no grid city, no repeated mesa, no lilac salt
pan, no water except the one spring pool, no purple.

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Desert 2`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). The canyon's discs ran down the middle of the wash in one column (the floor is the only open ground between the walls), most of them three in a line within any view and with the dock, the camp and the dig. Now 14 of the 27 places are armed, alternating wall feet down the canyon (the cataract's foot and the floor under the tomb doors keep the stretch between the dock and the mine covered); the 13 left empty are marked in the table. Seen in view drops from 3 to 2 per pass at the worst offset: a narrow canyon holds no third gun off the line of two. The elite launch sites (pads, silos, the hangar door) are painted structures the elites take off from: exempt from the open-field rule and from lines with gun discs (they keep the line rule with the props). Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 3 / 3, 4.11, after 3 / 2, 4.03. Held by PlacementSenseTest.
