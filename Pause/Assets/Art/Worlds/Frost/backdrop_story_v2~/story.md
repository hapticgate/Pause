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
lights, the lighthouse.

## Engine note
Frost v2 is one two-column 896 x 4096 loop drawn at FrostTuning.TileZoom (.98 = 2 x GroundZoom; BackdropCatalog.Spec.variantTileZoom);
v1 / v3 / v4 stay 448 x 896 repeated. Same texel size on screen; everything on the ground stays keyed to GroundZoom .49.

## What is NOT there
No islands of quay in open water, no basin that opens to nothing, no tile repeated across the view, no aurora-tinted ice.

## Placement table: ground cannons (low pass)
The low pass's ground cannons (GroundCannons) stand ONLY on these discs: Frost v2's gun ground (guns.json, from guns.py). Every disc
is on firm ground, a mole or the fast ice frozen onto the shore or a mole (never the ship channel or the basin), clear of every painted
roof, crane, vehicle, hull and of the decal sites (seals, bears, fish camp). The port's quays are covered in painted cranes,
containers, trucks and ships, so the port's guns stand on the moles and their ice.

| what | site (tile texels) | story reason |
|---|---|---|
| ground cannons only (gun discs, 25) | the ice shelf (300,110 / 330,3720 / 290,3900 / 320,4060) | the company dug guns into the glacier's tongue where it buried the coast road: the last line north and south of the port |
| ground cannons only | above the coast road (235,310 / 300,470) | the road's guard: a snow bench among the rocks above it, and the shore ice where it comes off the glacier |
| ground cannons only | the old hamlet's landing (370,660) | the head of the ice road on the fast ice, the hamlet's one way to the harbour |
| ground cannons only | behind the railway (222,940) | open snow south of the hamlet's last fence, between the trees and the line |
| ground cannons only | the fjord mouth (420,1090) | fast ice where the ice road passes under the fjord's cliffs |
| ground cannons only | the fjord narrows (258,1228 / 330,1370) | the frozen narrows by the bridge's east pier and the south shore below it: guns holding the coast road's bridge |
| ground cannons only | the fuel depot (450,1620 / 515,1775) | the depot's gate (the snow yard north of the tank farm) and its point (shore ice under the seaward fence): fuel is worth guarding |
| ground cannons only | the north mole (548,1910 / 597,2080 / 608,2210) | its root by the pipeline, its seaward ice facing the icebreaker, and the ice plate frozen to its head by the green light |
| ground cannons only | the south mole (610,2470 / 600,2565 / 560,2650 / 498,2830) | its head by the red light, its seaward ice, its middle over the entrance and its root at the headland: the harbour mouth's battery |
| ground cannons only | the south headland (475,3110 / 455,3160) | the rocks at the lighthouse's foot and the shore ice under the headland at the road's bend |
| ground cannons only | the whaling station's beach (315,3275 / 350,3445) | the shingle beach north and south of the old whalers' stone jetty |
| ground cannons only | the coast road under the shelf (415,3560) | shore ice by the road where it runs south under the ice shelf's front |
