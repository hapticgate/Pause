# Ember v2 (story redo): Forge City -- Anvil, the company town on the Main Run

(Replaces the r1 / placement r4 "Forge City" tile: one circuit-board pattern of lava pipes and glowing junctions stamped over the
whole loop, with no layout. Story v1 and layout sketch v1 written 2026-11-30, awaiting approval.)

## The place
A long fault valley on the forge planet, with a high basalt scarp on either side. Down its floor, against the west scarp, runs the
**Main Run**: a river of lava that rises in the planet's great rift far to the north. The company walled it in stone and built
**Anvil** beside it. The city taps the river for heat and metal, smelts the ore the trains bring in, and tips its slag down the
valley. North is the top of the loop. The valley falls to the south, so everything molten flows south (down the page). The ship
flies north (up the page), upstream.

## Who is there
The company and its workers, fewer than there were. The Mother Furnace burns day and night. Company Hill keeps its lights on. Half
the windows in Cinder Row are dark. The Marshalling Yard is full of idle ore wagons: the trains from the Hearthwell Concession
stopped when Cinder Lake drowned its railway (Ember v1).

## What happened
Anvil grew from south to north. The first works, the **Old Forge**, stood by the river in the south of the town. Thirty years ago
the Main Run broke its east bank just below it (**the Breakout**) and laid a fan of lava over the old south quarter. That
ground has cooled to a black flat, but it still vents. The Old Forge went cold, and the company rebuilt upstream at the
**Headgate**, where it could take the lava under control: the Great Works and its Mother Furnace. The workers' town climbed the
east slope, and the company moved up onto the hill above it.

## Terrain logic
- **HIGH:** the west scarp (a dark cliff right beside the river, almost all of it under the left side rail) and **Company Hill**,
  the east scarp's broad shoulder, with its cliff edge facing the valley.
- **LOW:** the valley floor, falling south. The Main Run is its lowest line. Lava runs DOWNHILL only: the Main Run flows north to
  south through the whole loop (it comes in at the top and leaves at the bottom, at the same place, so the loop closes on it).
  At the Headgate three short tap channels lead from the river east to the furnaces. Two stone **slag runs** carry the furnaces'
  slag south to the **Slag Terraces**. Nothing else glows except furnaces, slag tips, lamps and the Breakout's vents.
- **Open ground** (cinder flats where nothing stands): the **Dead Sidings** east of the yard, the **Parade** on Company Hill,
  **Forge Square** in the Old Forge Quarter, and the **Breakout Flats**.
- **The rail:** one **Main Line** runs the whole valley (north to south, along the foot of Company Hill), continuous across the
  loop's seam. It fans out into the Marshalling Yard and sends spurs to the furnaces and the slag terraces.

## Key features and how they connect (south to north: the ship's way)
1. **The Marshalling Yard and the Dead Sidings** (across the loop's seam). Eight parallel tracks full of idle ore wagons, signal
   gantries, and a roundhouse with its turntable. East of it, the Dead Sidings: track beds stripped of rails, open cinder.
2. **The Headgate and the Great Works.** A stone weir across the Main Run with sluice gates. Below it, three tap channels run
   east to the three blast furnaces of the **Mother Furnace**, with the casting house, the hot-blast stoves and the ladle tracks
   beside them. The furnaces are the brightest made things in the city.
3. **The slag runs and the Slag Terraces.** Two stone channels of glowing slag run south from the furnaces to stepped terraces of
   black slag. Fresh slag glows only at the tipping edges (two or three tongues). Below that it is old, cold and black.
4. **Company Hill.** On the high east shoulder: the company's headquarters round a courtyard, the power station with two steaming
   cooling towers, an incline railway down to the works, and the **Parade**, an open square at the hill's south end.
5. **Cinder Row.** The workers' town on the east slope: rows of small joined houses that follow the slope's contours in arcs,
   narrow lanes, a market square with a bell tower, and amber windows, half of them dark. One avenue runs from the square
   down to the river quay.
6. **The Old Forge Quarter and the Breakout.** The cold first works: roofless halls, one dead chimney, and **Forge Square** in
   front of them. South of it the river's broken east bank, with the Breakout's black lava fan spread over the old quarter
   (**the Breakout Flats**) and a line of small vents along its crack. On the east side, along the Main Line, a row of ore
   **kilns** with thin smoke.

## Palette and mood
Ember's own: black basalt, soot-dark brick and iron roofs, rust and dull steel, warm grey cinder. Lava orange-to-yellow is the one
bright accent: the Main Run, the taps, the furnace mouths, the slag tips and the vents. Small warm sodium-amber windows and lamps.
Grey steam over the cooling towers. A working company town at dusk, tired but alive. No neon, no pink, no purple, no blue.

## Props and moving things
Everything the story names is painted INTO the ground. Only its animated pixels ride on top as live overlays at the painted spots:
lava shimmer on the Main Run, the taps and the slag tips, the furnace mouths' flicker, lamp pulses at Company Hill and Cinder
Row, steam over the cooling towers, kiln smoke. Keep-out discs cover all of it.
As installed (72 overlays, sites.json, 2026-11-30; effects on one spot share one overlay): shimmer on the Main Run below the Headgate, through town and at the breach;
the three taps; the three furnace mouths flickering; the slag tongues and sparks off the two upper tips; smoke from the casting
house's three stacks and all six kilns; steam off both cooling towers; warm heat haze over the Breakout's three vents; lamp pulses
in the casting house and shed windows and the Old Forge's lamps; the Parade's four corner lamps blinking; a red beacon on the plant.
Painting notes: four Codex sections over the plan, graded to the old v2 lane (shot-line p99 .110); the sections' own painted
smoke and lamps stay under the overlays. 39 of Cinder Row's and Company Hill's lit windows are live too: each steady most of the loop with one of five fixed dip /
flare sequences (a lamp carried past, a stove flaring, a lamp turned down), picked by the window itself so neighbours differ. What the game deals on top stands only on the
four open grounds:
- **eruptions** (fountains, scars, coal beds, flare stacks) and their ash palls: the **Breakout Flats** only (the ground that
  still vents);
- **elite launch sites**: the Dead Sidings, the Parade, Forge Square and the Breakout Flats.
No eruption, pall, site or drifting thing is placed on or over a painted feature (keep-out discs, plus `nofire` discs over the
three squares). Ember has no worms, whales or vortices; its movers are the palls, the ash gusts and the drifting embers.

## What is NOT there
No circuit-board lava pipes, no glowing junctions stamped everywhere, no lava that comes from nowhere or goes nowhere, no second
river, no repeated block, no random building, no pink.

## Placement (prop | site | story reason)
Every live overlay (numbers as on the placement map), every keep-out, eruption and launch zone. Nothing is dealt that the story does not name;
the director deals no loose props on a baked story loop (EmberBakedTest).

| # | prop | site (tile texels) | story reason |
|---|---|---|---|
| 0 | lava (mainrun) | 220, 430 | the Main Run, the walled lava river the city is built on: below the Headgate (with the first tap) and through town |
| 1 | lava (mainrun) | 186, 1900 | the Main Run, the walled lava river the city is built on: below the Headgate (with the first tap) and through town |
| 2 | lava (breach) | 200, 3290 | the Breakout: where the Main Run broke its east bank and spilled over the old quarter |
| 3 | lava (foundry) | 250, 655 | a tap channel carrying lava from the Main Run to its blast furnace |
| 4 | lava (foundry) | 250, 815 | a tap channel carrying lava from the Main Run to its blast furnace |
| 5 | flicker (foundry) | 325, 482 | a blast furnace's mouth: the brightest made thing in the city |
| 6 | flicker (foundry) | 325, 637 | a blast furnace's mouth: the brightest made thing in the city |
| 7 | flicker (foundry) | 325, 790 | a blast furnace's mouth: the brightest made thing in the city |
| 8 | lava + sparks (slag) | 317, 1218 | a slag run's tipping edge on the Slag Terraces: fresh slag glowing and spitting |
| 9 | lava + sparks (slag) | 445, 1218 | a slag run's tipping edge on the Slag Terraces: fresh slag glowing and spitting |
| 10 | lava (slag) | 555, 1570 | the third slag tongue, lower down the terraces |
| 11 | smoke (foundry) | 495, 370 | a casting-house stack over the working furnaces |
| 12 | smoke (foundry) | 495, 487 | a casting-house stack over the working furnaces |
| 13 | smoke (foundry) | 495, 645 | a casting-house stack over the working furnaces |
| 14 | smoke (kilns) | 723, 2643 | an ore kiln along the Main Line ("a row of ore kilns with thin smoke") |
| 15 | smoke (kilns) | 720, 2728 | an ore kiln along the Main Line ("a row of ore kilns with thin smoke") |
| 16 | smoke (kilns) | 723, 2816 | an ore kiln along the Main Line ("a row of ore kilns with thin smoke") |
| 17 | smoke (kilns) | 720, 2909 | an ore kiln along the Main Line ("a row of ore kilns with thin smoke") |
| 18 | smoke (kilns) | 723, 2999 | an ore kiln along the Main Line ("a row of ore kilns with thin smoke") |
| 19 | smoke (kilns) | 721, 3090 | an ore kiln along the Main Line ("a row of ore kilns with thin smoke") |
| 20 | steam (geoplant) | 717, 1077 | a cooling tower of the power station on Company Hill |
| 21 | steam (geoplant) | 815, 1087 | a cooling tower of the power station on Company Hill |
| 22 | heat (breach) | 325, 3340 | a vent along the Breakout's crack: the ground that still vents |
| 23 | heat (breach) | 413, 3374 | a vent along the Breakout's crack: the ground that still vents |
| 24 | heat (breach) | 500, 3431 | a vent along the Breakout's crack: the ground that still vents |
| 25 | lamp (foundry) | 470, 868 | the casting house's and the stove shed's lit windows (the night shift) |
| 26 | lamp (foundry) | 562, 882 | the casting house's and the stove shed's lit windows (the night shift) |
| 27 | blink (parade) | 665, 1310 | a corner lamp of the Parade, blinking as a landing light (the Parade is a launch pad) |
| 28 | blink (parade) | 855, 1300 | a corner lamp of the Parade, blinking as a landing light (the Parade is a launch pad) |
| 29 | blink (parade) | 673, 1495 | a corner lamp of the Parade, blinking as a landing light (the Parade is a launch pad) |
| 30 | blink (parade) | 868, 1488 | a corner lamp of the Parade, blinking as a landing light (the Parade is a launch pad) |
| 31 | lamp (oldforge) | 428, 2945 | the lamps of Forge Square in front of the cold Old Forge (a launch pad) |
| 32 | beacon (geoplant) | 760, 1000 | the power station's roof beacon |
| 33 | window (town) | 544, 1718 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 34 | window (town) | 555, 1834 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 35 | window (town) | 598, 1882 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 36 | window (town) | 747, 1893 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 37 | window (town) | 773, 1958 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 38 | window (town) | 481, 1983 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 39 | window (town) | 680, 1989 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 40 | window (town) | 817, 2001 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 41 | window (town) | 536, 2017 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 42 | window (town) | 723, 2045 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 43 | window (town) | 560, 2083 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 44 | window (town) | 640, 2083 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 45 | window (town) | 830, 2117 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 46 | window (town) | 543, 2136 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 47 | window (town) | 698, 2141 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 48 | window (town) | 446, 2144 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 49 | window (town) | 602, 2151 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 50 | window (town) | 510, 2164 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 51 | window (town) | 566, 2192 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 52 | window (town) | 763, 2240 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 53 | window (town) | 829, 2251 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 54 | window (town) | 459, 2309 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 55 | window (town) | 523, 2311 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 56 | window (town) | 854, 2314 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 57 | window (town) | 658, 2329 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 58 | window (town) | 594, 2336 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 59 | window (town) | 728, 2338 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 60 | window (town) | 831, 2393 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 61 | window (town) | 777, 2424 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 62 | window (town) | 575, 2451 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 63 | window (town) | 650, 2457 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 64 | window (town) | 512, 2465 | a lived-in window in Cinder Row ("amber windows, half of them dark") |
| 65 | window (hill) | 684, 365 | a lit window on Company Hill (headquarters and the hill's houses) |
| 66 | window (hill) | 782, 548 | a lit window on Company Hill (headquarters and the hill's houses) |
| 67 | window (hill) | 721, 601 | a lit window on Company Hill (headquarters and the hill's houses) |
| 68 | window (hill) | 755, 608 | a lit window on Company Hill (headquarters and the hill's houses) |
| 69 | window (hill) | 669, 643 | a lit window on Company Hill (headquarters and the hill's houses) |
| 70 | window (hill) | 841, 702 | a lit window on Company Hill (headquarters and the hill's houses) |
| 71 | window (hill) | 790, 704 | a lit window on Company Hill (headquarters and the hill's houses) |

| zone | where | story reason |
|---|---|---|
| keep-out discs (82) | everything painted | the Main Run, the works, terraces, the town, the yard and every building: nothing dealt or moving touches them |
| eruptions + launch sites | the Breakout Flats (rows ~3200-3550) | the black lava fan over the old quarter, "the ground that still vents": the story's only eruption ground |
| launch sites only (nofire) | the Dead Sidings (rows ~3770-4050, 35-160) | track beds stripped of rails, open cinder by the yard |
| launch sites only (nofire) | the Parade (rows ~1350-1490) | the company's open square at the south end of Company Hill |
| launch sites only (nofire) | Forge Square (rows ~2710-2920) | the square in front of the Old Forge |
| ground cannons (low pass) | the Breakout Flats, Forge Square, the Dead Sidings' west edge (open) | the company's guns on its open ground (the Parade lies outside the guns' reach of the lane) |
| ground cannons only (gun discs, 16 (19 before 2026-12-01: three left empty for the sense rules)) | the yard's west apron (294,180 / 290,260 [left empty 2026-12-01]) | the cinder strip between the river wall and track one: the yard's guard battery |
| ground cannons only | the yard throat (312,240) | open cinder between the yard's signal gantry and the works' gantry, west of the casting-house smoke |
| ground cannons only | the Works' Apron (510,1134 / 582,1146 / 420,948) | cinder floor between the east slag run and the Main Line: the works' own battery |
| ground cannons only | the Slag Terraces' benches (258,1404 / 330,1404 / 522,1668 / 252,1674 / 460,1485 [left empty 2026-12-01] / 360,1572 [left empty 2026-12-01]) | guns dug into the cold black terraces, off the glowing tips |
| ground cannons only | the Quay Flats (342,1758 / 288,2160 / 486,2220 / 432,2508) | the valley floor between the Main Run's quay and Cinder Row: river guns over the quay |
| ground cannons only | the Old Forge Quarter's lane (396,3078) | the lane between the roofless halls, north of the Breakout |
| ground cannons only | the Dead Sidings' west edge (582,3900 / 678,42) | stripped track beds by the yard |
| keep-out #75 | the Old Forge halls (440, 2590) | was on Forge Square (440, 2810) by mistake: the square is painted empty and is a launch ground |
| ash palls | over the eruptions | each eruption's own smoke, its core kept off every disc (rare here: the vent discs crowd the Breakout) |
| drifting embers, ash gusts | weather above the ground | not placed on the ground |

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Ember 2`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). Three of the 19 emplacements are left empty (marked in the table): their discs stood in rows and a clump that no spot within their own places could untangle. Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 1 / 1, 2.63, after 1 / 1, 2.68. Held by PlacementSenseTest.
