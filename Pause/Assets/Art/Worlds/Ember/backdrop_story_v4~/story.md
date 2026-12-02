# Ember v4 "Cracked Crust" (wild redo): The Spreading Lake

**Recommendation: REPAINT** (and as a full 896 x 4096 loop; today it is a short 896 x 1792 tile). The current tile is the
"too random / AI generated" one: plates and spikes at random, a lava whirl, derricks and pipes everywhere.

## The place
A basin flooded by a lava lake that is cooling from the top. It is a small, slow copy of a spreading sea floor: one wild,
logical crust.

## Natural logic and flows
- **One rift** runs the whole loop. Lava wells up into it and freezes into new crust, so the crust **spreads away from the rift on
  both sides** like a conveyor, and every step away from it is older: narrow bright strips by the rift, then wider plates with
  dimming red seams, then big black plates whose seams have gone cold and whose surface has shrunk into a **polygon net of cooling
  joints**. Cross-cracks break each age band into plates, staggered like brickwork, longer as they age. One age gradient, one
  direction of spreading: nothing glows that is not young or on a fault.
- **Two transform faults** (straight, east-west) offset the rift sideways. Between the rift ends they glow and grind; beyond them
  they are dead **fossil scars** straight across the old crust, and the age bands on either side do not line up.
- Where the old crust is pushed against the **shores** it crumples into **pressure ridges** parallel to them. The west shore is a
  bench of old solid rock striped by **high-lava marks** (the lake's former levels as it drained down).
- **Tumuli:** a few domes pushed up by lava under the old crust, each split along its crest. Only on old crust.
- **Spatter cones:** two small cones built on the rift where gas pushes up hardest; they fountain now and then.

## Key features
1. The Rift. 2. The two transform faults and their scars. 3. The age bands (young red to old black). 4. The west bench, its
high-lava marks and pressure ridges.

## Human trace (one)
A **seismic probe** on a tripod on the west bench, its red beacon blinking. Nothing else: no pipes, derricks or domes.

## Mood
Dark, hot and slow: black-grey crust, dull red seams, one yellow-white line of fire. Wild but ordered. Crisp pixel art, hard
edges, limited muted palette, gritty micro-detail; plate edges ragged and natural, never a ruled grid.

## Alive pass
A glow pulse travelling along the rift and gas wisps over it; lava fountains at the two spatter cones (embers drifting east);
heat haze and sparks over the two active fault segments; seams on the youngest plates flickering; the probe's beacon.

## Placement table
| prop / life / zone | site | reason |
|---|---|---|
| launch sites (4) | broad old plates in the west half (lane) | old crust is thick, cold and flat; the young crust would not hold |
| fountains (2) | the spatter cones on each rift segment | where gas pushes up hardest |
| glow pulse + gas (2) | along each rift segment | the only open lava |
| haze + sparks (2) | the active fault segments between the rift ends | crust grinding past crust |
| beacon | the seismic probe on the west bench | the one instrument, set on solid rock off the moving crust |
| eruption overlays | none at random | the lake's only fire is the rift |
| keep-outs | rift, cones, faults' active parts, tumuli, probe | painted features |
| ground cannons, pinned pieces | the old cooled plates of the lake's crust and the west bench, outside every keep-out (most of the loop) | old crust holds a gun; never the rift, a fountain, a fault's live part or a tumulus (AltitudeChangeTest / AltitudeLowPassTest need this ground) |
| gun ground (guns.py -> overlays.json `guns`, 30 discs r 60; gun_ground.py check 0 problems, replay >= 3 placed / >= 2 seen per pass) | 13 on the cooled west plate, 17 on the cooled east plate, all in the low pass's reach (x 176..650), each clear of the rift, the faults, the cones and every overlay; each disc is a keep-out too, 90 texels wider (kind gun ground): nothing is dealt that close to a gun | the old crust either side of the rift has cooled hard enough to hold a gun; never on the glowing seams or the rift |

Quiet ground left empty: the old plates of the far west and east. No even scatter.
Sketch: ember_v4_wild_sketch_v1.png. Current: ember_v4_wild_current.png.

## As installed (2026-11-30)
- Painted as one 896 x 4096 loop (the old v4 was the 896 x 1792 original painting; tileH is dropped: 4096).
- Overlays: two spatter-cone fountains (glow + embers), two rift stretches breathing (glow + gas), the two active fault segments (heat
  haze + sparks), the probe's red beacon. Keep-outs: the rift's young strips, the cones, the active fault segments, the tumuli, the probe,
  every overlay's box. Eruptions are dealt only on the old plates (thick cold crust breaking out), never on the rift.

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Ember 4`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 3 / 2, 3.80, after 3 / 2, 3.74. Held by PlacementSenseTest.
