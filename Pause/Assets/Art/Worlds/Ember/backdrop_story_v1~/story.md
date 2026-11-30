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
the painted spots (21 overlays, sites.json; alive pass 2026-11-30; effects on one spot share one overlay): lava shimmer on the boil, the Notch, the trestle reach, the Spillway's
middle and its fall into Cinder Lake, the lake's open seams, the slag tip, the river mouth and round the sinking crawler; heat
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
