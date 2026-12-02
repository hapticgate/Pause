# Frost v2 (story redo): Port Halvard, the ice-bound coast

(Replaces "coast + harbour": one 448 x 896 tile of quays, cliffs and floes that wraps on all four sides, repeated twice
across the screen. Story, layout sketch and
painted loop approved by the user 2026-11-29.)

## The place
A working port on a frozen coast. Land to the west, sea to the east, one continuous shoreline the ship follows north.
Whalers camped on the south beach first (their try-pots and bones are still there). Then ore was found inland
(the tundra works of Frost v3) and the company built Port Halvard: two moles round a basin, an ore quay at the end of a
railway, a cargo quay, a fish quay and cannery, a fuel depot out on the north point, and a town of painted houses up
the slope behind.

## What happened
The sea used to open four months a year. It stopped. Now one icebreaker keeps a channel cut along the coast and into
the basin, and the last convoy that did not get out in time is frozen in at the quays. Half the town left over the
pass: the upper rows of houses are dark, the lower rows still lit. North of the fjord the glacier has come down over
the coast road and pushes an ice shelf into the sea.

## Terrain logic
- The LAND rises westward: snow slope, then high ground. Where it is steep it is rock: the south headland, the
  fjord's walls. Where it is gentle there are shingle beaches.
- The SEA has three kinds of surface: FAST ICE (smooth, shore-bound, pressure ridges) from the shore out to the ship
  channel; the CHANNEL itself (black water, brash ice at its edges); PACK ICE (floes and leads) to seaward.
- The harbour sits in the one sheltered bay, behind the headland. Industry is where it would be: ore where the rail
  arrives, fuel away from the houses on the far point, fish next to the town.

## Key features and how they connect (in flight order, south to north)
1. **The whaling station** on the south beach. 2. **The south headland**: cliffs, the lighthouse, the radar post.
3. **The harbour**: south mole (red light) and north mole (green light), the entrance between them, the basin.
   Along the quay line from the south: **ore quay** (railway, balloon loop, stockpiles, loader, a bulk carrier),
   **cargo quay** (three gantry cranes, containers, a freighter), the slip, **fish quay and cannery** (finger piers,
   trawlers), and on the north point **the fuel depot** with its pipeline to the tanker jetty.
4. **The town** climbing the slope in rows along the contours; the church on its knoll; the pass road; the station.
5. **The ship channel** with **the icebreaker** stopped in it off the entrance.
6. **The fjord**: cliffs, the coast road's bridge over the narrows, a fish camp on the ice.
7. **The old hamlet** on the north beach and **the ice road** from it over the fast ice to the harbour.
8. **The ice shelf**: the glacier's tongue over the road, tabular bergs frozen in off its front.

## Palette and mood
The GROUND keeps Frost's original palette: navy-black water, blue-grey ice, white snow, dark rock. No pink or green
ice. Colour comes only from the props: hulls and roofs in real liveries (oxide red, mustard, teal, blue, white), red and
green mole lights, the lighthouse, amber windows. Cold, still, stubborn: a place that has not given up.

## Props and moving things (as installed)
Every ship is painted moored, frozen in or stopped in the ice. The mask marks the ship channel and the basin as water (a cell with a
painted ship or ice plate in it is not), the clear fast ice between shore and channel as the flat plots, the port as built. Dealt
landmarks (a relay mast, a convoy, a lone platform or depot) and launch pads stand only on the fast-ice plots; whales, orcas and
narwhals only in the channel and the basin; three designed sites (seals by a breathing hole, bears on the pack, a fish camp on the
fast ice) are decals on the ice. Nothing dealt touches a painted cell (FrostBackdropTest, FrostSitesTest, BackdropStoryLoopTest).
The floe strip is blank on this set (the floes are painted where the sea is). 47 ground lamps: windows, quay lamps, the two mole
lights, the lighthouse. The ALIVE pass (2026-11-30, alive.py beside this file; 25 live overlays in one 512 x 440 atlas, FrostAlive.cs) adds
what the cold still air shows: chimney smoke up the town's slope and over the old hamlet, the fish camp's stoves and steam off its fishing
holes, the cannery's steam, two trawlers idling at the fish quay and a truck on the coast road, the icebreaker's funnel and the brash ice
moving in the channel, the cranes', the fuel depot's and the radar post's red lamps, the lighthouse's turning beam, gulls over the fish quay.

## Engine note
Frost v2 is one two-column 896 x 4096 loop drawn at FrostTuning.TileZoom (.98 = 2 x GroundZoom; BackdropCatalog.Spec.variantTileZoom);
v1 / v3 / v4 stay 448 x 896 repeated. Same texel size on screen; everything on the ground stays keyed to GroundZoom .49.

## Placement (story audit, 2026-11-30)
Every placement has its reason in the story; activity clusters where the story has people (the ice road, the port, the harbour
approach), the quiet coast stays empty. The audit dropped the dealt plots (mask O) off the glacier north of the hamlet and off the dead whaling
beach and the ice shelf south of the headland (2436 -> 1209 cells; data.py `story`). Map: src~/story_sketch/story_placement.py frost.

SMOKE AUDIT (2026-11-30, the user: the smokes placed correctly): every smoke, steam and exhaust column starts at its painted chimney, stack, stove pipe, fire or hole (checked texel by texel on the current painting) and they all lean east with one wind (.18 texels sideways a texel risen). Close-ups: src~/story_sketch alive kit, <world>_smoke_check.png.

| prop | site (tile texels x, y) | story reason |
|---|---|---|
| dealt -- relay masts, the convoy, a depot or lone platform; launch pads | mask O outside every disc | the fast ice where the story has people at work: along the ICE ROAD from the old hamlet to the harbour's north point, and the harbour approach outside the south mole (the town's ice-fishing ground); the coast off the glacier and off the dead whaling beach stays empty |
| dealt -- whales, orcas, narwhals | mask W outside every disc | the only open water: the channel the icebreaker keeps cut and the basin |
| hamlet chimney smoke (2) | 146,601, 191,752 | the old hamlet on the north beach is still lived in: its stoves burn |
| a truck idling on the coast road (1) | 276,873 | the coast road is the port's one road out, still driven |
| fish camp stove smoke (2) | 322,1229, 350,1259 | the fish camp on the fjord ice: its huts are heated |
| steam off the fishing holes (1) | 343,1304 | the fish camp keeps its holes open in the fjord ice |
| the fuel depot's warning lamp (1) | 380,1742 | the fuel depot on the north point, kept away from the houses, is lit as a hazard |
| the cannery's steam (1) | 234,1987 | the cannery beside the fish quay still works the catch |
| a trawler idling (2) | 320,2005, 317,2097 | the trawlers at the fish quay keep their engines warm in the ice |
| gulls over the fish quay (1) | 300,2060 | fish next to the town: the gulls follow the catch |
| town chimney smoke (5) | 98,2165, 136,2254, 57,2322, 155,2401, 94,2475 | the lower rows of the town are still lived in (the upper rows are dark) |
| crane top lamp (3) | 300,2322, 300,2406, 296,2486 | the cargo quay's gantry cranes stand lit over the frozen-in convoy |
| the icebreaker's funnel (1) | 675,2067 | the one icebreaker, stopped in the channel off the entrance, keeps steam up |
| brash ice moving in the channel (3) | 672,2150, 652,1350, 668,3250 | the channel the icebreaker cuts fills with brash ice that drifts along it |
| the radar post's lamp (1) | 330,2952 | the radar post on the south headland |
| the lighthouse's turning beam (1) | 460,3007 | the lighthouse on the south headland still turns |
| seals (designed site, decal) (1) | 621,3290 | seals by a breathing hole off the old whaling beach -- the whalers' old hunting ground, quiet now |
| bears (designed site, decal) (1) | 756,330 | a bear and cubs on the pack ice off the glacier, the emptiest coast, far from the town |
| fishcamp (designed site, decal) (1) | 548,2960 | the town's ice-fishers' huts on the fast ice just outside the south mole (fish next to the town) |
| whale (marine life spawn) (1) | 624,900 | a whale surfacing in the channel the icebreaker keeps open |
| orca (marine life spawn) (1) | 450,2330 | orcas in the harbour basin's open water |
| narwhal (marine life spawn) (1) | 667,3620 | narwhals in the channel off the headland |

## What is NOT there
No islands of quay in open water, no basin that opens to nothing, no tile repeated across the view, no aurora-tinted ice.

## Placement table: ground cannons (low pass)
The low pass's ground cannons (GroundCannons) stand ONLY on these discs: Frost v2's gun ground (guns.json, from guns.py). Every disc
is on firm ground, a mole or the fast ice frozen onto the shore or a mole (never the ship channel or the basin), clear of every painted
roof, crane, vehicle, hull and of the decal sites (seals, bears, fish camp). The port's quays are covered in painted cranes,
containers, trucks and ships, so the port's guns stand on the moles and their ice.

| what | site (tile texels) | story reason |
|---|---|---|
| ground cannons only (gun discs, 25 sites, 20 armed since 2026-12-01) | the ice shelf (390,192 / 276,3648 / 228,3930 / 390,4014) | the company dug guns into the glacier's tongue where it buried the coast road: the last line north and south of the port |
| ground cannons only | above the coast road (186,300 / 288,366) | the road's guard: a snow bench among the rocks above it, and the shore ice where it comes off the glacier |
| ground cannons only | the old hamlet's landing (360,654) | the head of the ice road on the fast ice, the hamlet's one way to the harbour |
| ground cannons only | behind the railway (210,924) | open snow south of the hamlet's last fence, between the trees and the line |
| ground cannons only | the fjord mouth (546,978) | fast ice where the ice road passes under the fjord's cliffs |
| ground cannons only | the fjord narrows (210,1254 / 270,1272) | the frozen narrows by the bridge's east pier and the south shore below it: guns holding the coast road's bridge |
| ground cannons only | the fuel depot (396,1632 / 270,1644) | the depot's gate (the snow yard north of the tank farm) and its point (shore ice under the seaward fence): fuel is worth guarding |
| ground cannons only | the north mole (612,1926 / 597,2080 [left empty 2026-12-01] / 588,2166) | its root by the pipeline, its seaward ice facing the icebreaker, and the ice plate frozen to its head by the green light |
| ground cannons only | the south mole (610,2470 [left empty 2026-12-01] / 600,2565 [left empty 2026-12-01] / 600,2676 / 354,2910) | its head by the red light, its seaward ice, its middle over the entrance and its root at the headland: the harbour mouth's battery |
| ground cannons only | the south headland (475,3110 [left empty 2026-12-01] / 396,3120) | the rocks at the lighthouse's foot and the shore ice under the headland at the road's bend |
| ground cannons only | the whaling station's beach (240,3126 / 350,3445 [left empty 2026-12-01]) | the shingle beach north and south of the old whalers' stone jetty |
| ground cannons only | the coast road under the shelf (510,3702) | shore ice by the road where it runs south under the ice shelf's front |

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Frost 2`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). The harbour's discs ran in a column down the two moles and the headland; five are left empty (marked in the table: the north mole's seaward ice, two on the south mole, the lighthouse rocks and the whaling station's south beach) and the rest stand within their own places. Placed drops from 3 to 2 at the worst offset (seen in view holds at 2). Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 3 / 2, 3.64, after 2 / 2, 3.34. Held by PlacementSenseTest.
