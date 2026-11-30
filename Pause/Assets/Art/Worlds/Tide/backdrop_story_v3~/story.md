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

## Props and moving things
Everything the story names is painted into the ground (boats moored at the Crescent quay, the dock quays, the market). What the game
deals on top -- vessels at anchor, wrecks, vents, buoys, the floating launch sites, the whales and mantas -- lies only on the mask's
open water: the bay / lagoon, the Crescent's bay, the dock basin. 234 keep-out discs (measured with the tile's wrap across as well as down) cover the whole drowned city, so no piece, crest,
smoke pall or creature is ever over a roof (TideBakedTest, BackdropStoryLoopTest). The current-streak strip is blank on this set.
Nothing under way, nothing flying.

## What is NOT there
No single lattice, no building-per-cell, no repeated block stamp, no straight ruler channel, no dry land, no pink.

## Placement table: ground cannons (low pass)
The low pass's ground cannons stand ONLY on the story's gun ground (Backdrop3/v3/guns.json, from backdrop_story_v3~/guns.py;
checked and replayed by src~/story_sketch/gun_ground.py). The scavenger crews mount their guns on what still breaks the
surface: every footprint is on the painted deck (mask C: a flat roof, the old town's roofs, the Crescent's quay houses, a
mudbank), never on water; the domed hall, its flooded plaza, the rooftop market, the stadium's fish pens and the toppled
tower are left alone. The bay and lagoon (the moles, the harbour light and the open sea) carry no deck a gun fits on.

| what | site (tile texels) | story reason |
|---|---|---|
| ground cannons only (gun discs, 25) | the delta's west mudbank (250,430 / 255,610) | the stilt village's own guns on its mudbank, facing the lagoon |
| ground cannons only | the delta's east mudbank (658,430 / 658,640) | gun posts in the reeds on the mudbank opposite the stilt village |
| ground cannons only | the Towers' roofs (638,900 / 654,1008 / 650,1152 / 699,1259) | the crews that keep lamps in the towers keep guns on their flat roofs |
| ground cannons only | New Quarter roofs by the stadium (625,1470 / 716,1512) | flat roofs on the quay side of the grid, off the stadium's fish pens |
| ground cannons only | the old town's roof rings (260,1740 / 220,2150) | the old town drowned last: its north and south roof rings, off the domed hall, the plaza and the market |
| ground cannons only | New Quarter roofs on the Grand Canal (592,1805 / 599,1923) | flat roofs on the channel side of the grid, north of the Breach |
| ground cannons only | New Quarter roofs south of the bridge (656,2400 / 598,2528 / 711,2571 / 598,2664) | flat roofs beside the east stub of the snapped bridge and the sunken tram line |
| ground cannons only | the bridgehead house (202,2528) | a roof by the west abutment, covering the bridge's standing span |
| ground cannons only | the Crescent's quay houses (404,2662 / 334,2705 / 286,2776 / 246,2832 / 202,3184 / 230,3240) | the fishing quay's roofs: guns over the boats moored to the Crescent and the channel to the moles |
