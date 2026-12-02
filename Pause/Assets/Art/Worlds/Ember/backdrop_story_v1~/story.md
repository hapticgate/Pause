# Ember v1 (story redo): Caldera Fields -- Hearthwell, the drowned concession

(Replaces the r1 / placement r4 "Caldera Fields" tile, a repaint of generated terrain: lava cracks, pools and crags scattered
evenly over the whole loop, with the props dropped onto it. The user: "too random ... looks so random and AI generated".
Story v1 and layout sketch v1 approved by the user 2026-11-30: "ember v1 sketch approved nicely done". Painted by four Codex sections
over the plan (src~/story_sketch/paint.py "ember"; s2 / s3 repainted once: their first try drew the slow river as a walled flume and the
lake's rafts as oval rings), stitched, graded to the old v1 tile's lane (finish.py, ember_grade.py) and installed in Backdrop3/v1 (install.py);
the old tile and its data are kept in old_v1/.)

## The place
The floor of an old volcanic basin on the forge planet, under an ash sky. At its north end stands **the Cauldron**, a
collapsed volcano: a ring wall of black basalt round a lake of molten rock. South of it a basalt bench runs the length
of the basin, and at the bottom of everything lies **Cinder Lake**. Ninety years ago the colony ship *Hearthwell* came
down here, hard, on what was then a cold plain of cinders. Its crew lived in the wreck, then in domes beside it, and found
ore in the bench and black glass in the ridge: the Hearthwell Concession. It dug, smelted, and drew its power from the
Cauldron's heat.

## Who is there
A skeleton crew. The geothermal plant on the Cauldron's flank runs on automatic; the foundry on the bench keeps one
furnace lit; a few lamps burn at the railhead in the glass pit. The old town is empty. Nobody lives below the bench any
more.

## What happened
The plant bored too deep. The Cauldron's lake rose in its cracked bowl, and forty years ago it broke out through the low
south-east rim, **the Notch**. The lava ran down the old valley beside the bench (**the Spillway**) as it still runs
today. It reached the Ore Line while a loaded train was on the long trestle: the trestle stands, sagging, and the train
is still on it. The Spillway pooled at the bottom of the basin: the cinder plain became **Cinder Lake**, which rose
until it drowned the first town's domes to their roofs and took half of the *Hearthwell*'s wreck. A salvage crawler
that went in after the domes is still out there, sinking. The concession pulled back to the high ground.

## Terrain logic
- **HIGH:** the Cauldron's ring wall (the highest ground, a sharp crest, scree on both faces); the **Basalt Bench**, a
  long raised table of dark basalt with a clean scarp on its valley side; the glass ridge round the pit.
- **LOW:** the Spillway's valley and Cinder Lake. Lava only ever runs DOWNHILL: Cauldron -> Notch -> Spillway -> Cinder
  Lake. Nothing else glows except where people burn something (furnace, slag, lamps) or where the ground is still
  splitting (the Fissure Field).
- **Open ground:** grey ash flats where nothing was built: the Ash Flats by the old landing field, the Bench Flats
  between the Cauldron's foot and the Spillway, and the Fissure Field below the bench.
- **Flows:** one river of fire, one direction, one lake. The Spillway is bright where it runs fast (out of the Notch,
  under the trestle) and skins over with dark crust as it slows; Cinder Lake is almost all crust (black plates, thin
  orange seams) with open glowing water only at the river mouth. The Cauldron's lake is crusted too, with one boil.
- **The loop:** Cinder Lake lies across the loop's seam (its south shore at the bottom, its north shore at the top), so
  the loop closes on the same lake. The Ore Line runs the length of the basin: from the railhead in the glass pit, along
  the bench, over the trestle, round the Cauldron's west foot, through the old town and on under the lake.

## Key features and how they connect (the river's way, downhill; the ship flies the other way, upstream)
1. **The Cauldron and the Lake Station.** The ring wall, the crusted lava lake with its one boil, and on stilts in the
   lake the concession's old research station, a catwalk out to it from the north rim. **The Notch** is the one gap in
   the wall (south-east), where the lava pours out. **The Rimside Plant** stands outside the east wall: turbine halls,
   two cooling towers with steam, pipes climbing the wall to the bores at the lake's edge.
2. **The Spillway.** From the Notch down the east side of the valley, bright and fast; one long bend west where the
   ground drops, then down the west side, slowing and crusting, to its mouth in Cinder Lake. It crosses the flight lane
   ONCE, at the trestle.
3. **The Ore Line and the High Trestle.** One railway, one line, end to end. Where it crosses the Spillway on the long
   steel trestle the middle spans sag over the lava and the ore train stands on them, locomotive and twelve wagons.
   The crew's blast **Shelter** (bunker) sits at the trestle's east end.
4. **The Bench Foundry.** On the Basalt Bench east of the river: furnace sheds, a casting hall, the one lit furnace, and
   the **slag tip**: glowing slag poured over the bench's scarp, the only fire on the high ground. South of it the
   **Glass Pit**: a terraced black-obsidian quarry, the mining rig on its rim, the railhead and its lamps.
5. **The Fissure Field.** Open ash below the bench where the basin floor is still splitting: a line of fresh cracks
   running from the Spillway's bank towards the pit. This is where the ground erupts (the game's lava fountains, scars
   and coal beds stand here and nowhere else in the middle of the loop).
6. **Cinder Lake, Old Hearthwell and the wreck.** The crusted lake across the seam. On its north shore, the first town:
   eight domes, the lower ones drowned to the roof in black crust, the line running in among them; the sinking
   **salvage crawler** offshore; up the slope the **Steam Terraces** (pale mineral steps where groundwater meets the
   Cauldron's heat) and the **Ash Flats** with the old landing pad. On its south shore, half in the lake, **the
   *Hearthwell***, the colony ship, broken-backed, with the furrow it ploughed when it landed still running inland.

## Palette and mood
Ember's own: black and charcoal basalt, warm grey ash, rust and soot on the buildings, orange-to-yellow lava as the one
bright accent, small warm sodium lamps at the plant, the foundry and the railhead, pale ochre mineral terraces. Quiet,
hot, abandoned, still working. No neon, no pink, no purple, no blue except the cooling-tower steam's grey.

## Props and moving things
Everything the story names (Cauldron, station, plant, trestle and train, shelter, foundry and slag tip, pit and rig,
domes, crawler, terraces, the wreck) is painted INTO the ground; only their animated pixels ride on top as live overlays at
the painted spots (20 overlays, sites.json; alive pass 2026-11-30; effects on one spot share one overlay; the placement table below): lava shimmer on the boil, the Notch, the trestle reach, the Spillway's
middle and its last open channel, the slag tip, the river mouth and round the sinking crawler; heat
haze over the boil; the crawler's lava bubbles; ember sparks thrown off the slag tip; the foundry stack's smoke and its lit
furnace mouth's flicker; the wreck's last smoke; steam off both cooling towers and the spring terraces; lamp pulses at the plant,
the lake station, the foundry and the bunker; the quarry railhead's blinking signal lamps and the plant's red roof beacon.
Smoke leans east with Ember's one wind. Keep-out discs cover every one of them, the whole
Spillway, the Cauldron's rim and the rail line. What the game deals on top stands only on the three open grounds:
- **eruptions** (fountains, scars, coal beds, flare stacks, pools) and their ash palls: the Fissure Field, and the
  Bench Flats' open middle;
- **elite launch sites**: the Ash Flats (by the old landing pad), the Bench Flats and the Fissure Field (the Fissure Field too, so an
  elite never waits more than the trestle-and-foundry stretch for a pad; EmberTuning.HomeAhead).
The open flats are the mask's O cells; 86 keep-out discs (data.py) cover everything else, every named feature with its own disc, and 4
`nofire` discs keep eruptions off the Ash Flats (EmberBaked: an eruption's Put refuses them).
No eruption, pall, site or drifting thing is placed on or over a painted feature (keep-out discs, measured with the
tile's wrap both ways; the story-loop test checks it on seeded runs). Ember has no worms, whales or vortices; its
movers are the eruptions' palls, the ash gusts and the drifting embers, all weather above the ground.

## What is NOT there
No lava cracks sprinkled evenly over everything, no repeated crag or pool stamp, no glowing ground without a reason,
no lava running uphill or out of nowhere, no second river, no grid, no random building, no pink.

## Pixel finish (2026-11-30)
The style lock (anchors Frost v2 Port Halvard and Ember v2 Forge City: crisp, muted, hard-edged pixel art): the graded loop gets
src~/story_sketch/pixel_finish.py's `ember` finish (mute to Forge City's value and chroma, sharpen, Ember's limited palette of 116
colours with its own molten ramp and a warm stone ramp, a fixed Bayer dither, despeckle), then the spring terraces are toned back
into their ground (pixel_finish_v1.py). The overlays are cut again from the finished tile. The pre-finish tile is the v1 mid.png
of the alive-pass commit.

## Placement (prop | site | story reason)
Every live overlay (numbers as on the placement map), every keep-out, eruption and launch zone. Nothing is dealt that the story does not name;
the director deals no loose props on a baked story loop (EmberBakedTest).

| # | prop | site (tile texels) | story reason |
|---|---|---|---|
| 0 | lava + heat (cauldron) | 296, 968 | the Cauldron's one boil: the lava lake's only open, moving heart, with its heat haze rising |
| 1 | lava (notch) | 528, 1205 | the Notch: the breach in the south-east rim where the lake pours out, the fastest lava on the loop |
| 2 | lava (trestle) | 450, 2022 | the Spillway running fast under the sagging High Trestle (the one place it crosses the lane) |
| 3 | lava + sparks (slag) | 462, 2630 | the slag tip: slag poured over the bench scarp from the one lit furnace, throwing sparks |
| 4 | lava (mouth) | 205, 3660 | the Spillway's mouth: the only open glowing water of Cinder Lake |
| 5 | lava + pops (crawler) | 322, 232 | the salvage crawler sinking offshore: the crust breaking round its hull |
| 6 | lamp + steam (geoplant) | 790, 1038 | the Rimside Plant's lit windows and its second cooling tower's steam (it runs on automatic) |
| 7 | lamp (stilts) | 462, 1040 | the Lake Station on its stilts: the skeleton crew's lamps |
| 8 | lamp (foundry) | 700, 2500 | the Bench Foundry's lit sheds: the furnace crew |
| 9 | lamp (bunker) | 560, 2230 | the blast Shelter at the trestle's east end, its door lamp |
| 10 | blink (quarry) | 690, 3135 | the railhead in the Glass Pit: its signal lamps ("a few lamps burn at the railhead") |
| 11 | steam (geoplant) | 790, 885 | the plant's first cooling tower |
| 12 | steam (springs) | 285, 675 | the Steam Terraces: groundwater meeting the Cauldron's heat |
| 13 | smoke (foundry) | 794, 2414 | the foundry stack over the one lit furnace |
| 14 | flicker (foundry) | 708, 2632 | the one lit furnace's mouth |
| 15 | lamp (foundry) | 770, 2683 | the Bench Foundry's lit sheds: the furnace crew |
| 16 | beacon (geoplant) | 750, 937 | the plant's roof beacon (a tall stack on an automatic plant) |
| 17 | wreck (starship) | 732, 3781 | the Hearthwell, half in the lake: the hull smouldering where the lake's crust touches it |
| 18 | lava (spillway) | 692, 1570 | the Spillway where it still runs bright: below the Notch on the east side, and its last open channel before the mouth |
| 19 | lava (spillway) | 182, 3300 | the Spillway where it still runs bright: below the Notch on the east side, and its last open channel before the mouth |

| zone | where | story reason |
|---|---|---|
| keep-out discs (86) | everything painted | every named feature, the whole Spillway, the Cauldron's rim and the rail line: nothing dealt or moving touches them |
| eruptions + launch sites | the Bench Flats (rows ~1340-1880) | open ash between the Cauldron's foot and the Spillway: the basin floor |
| eruptions + launch sites | the Fissure Field (rows ~2950-3420) | "where the basin floor is still splitting": the story's eruption ground |
| launch sites only (nofire) | the Ash Flats (rows ~370-720) | the old landing field by the drowned town: flat, cold, a pad, never erupting |
| ground cannons (low pass) | the Ash Flats, the Bench Flats, the Fissure Field (open) | the concession's guns on its open ash; nofire keeps eruptions off the Ash Flats, not guns |
| ground cannons only (gun discs, 16) | the Ash Flats' lake edge and middle (600,396 / 348,402 / 468,738) | the old landing field: the guns that once covered the colony's pad |
| ground cannons only | the Rimside Plant's yard (648,930) | the plant's own battery in its yard west of the turbine hall, outside the ring wall |
| ground cannons only | the Bench Flats (426,1386 / 564,1752 / 204,1788) | open ash between the Cauldron's foot and the Spillway |
| ground cannons only | the Spillway's valley floor (318,1854 / 420,2148 / 258,2322 / 408,2472 / 264,2814) | the ash bank under the Bench scarp, covering the trestle and the foundry: never the slag tongue or the river |
| ground cannons only | the Fissure Field (372,3174) | the eruption ground, its guns between the fountains |
| ground cannons only | the Hearthwell's furrow (276,3522 / 720,3630) | the ash plain the colony ship ploughed coming down, up to its bow |
| ground cannons only | the Hearthwell's deck turret (630,3696) | the colony ship's point-defence mount on its broken back, re-armed: the one gun across Cinder Lake |
| ash palls | over the eruptions | each eruption's own smoke, its core kept off every disc |
| drifting embers, ash gusts | weather above the ground | not placed on the ground |

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Ember 1`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). No disc lies over an alive overlay's drawing any more (gun_ground.py now holds Ember's overlay boxes as hard keep-outs). Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 2 / 1, 3.14, after 2 / 1, 3.10. Held by PlacementSenseTest.
