# Desert v3 "Salt Flat" (wild redo): The Dry Lake

## Audit against the anchors
Not a salt flat at all: amber sand with a scatter of stamped rock stacks and mesas, the same oasis twice and the same solar
outpost twice, soft rendering. **Recommendation: REPAINT** with a real dry lake.

## The place
A closed basin far from anywhere. A lake once filled it; it has dried to its floor.

## Natural logic and flows
- **Water ran in and never out.** Gravel **fans** come down from hills off the west edge (three apexes), braided dry channels spreading
  east; two of them reached the old shore and spread small **mud deltas** onto it. Everything drained to the basin's lowest point.
- **The shrinking lake** left **concentric shorelines**: three beach ridges ringing the playa, the highest outermost.
- **The playa**: a floor of mud-cracked tan clay; inside it the **salt crust**, the lowest ground, where the last water dried: white
  salt pushed up into a **polygon net of pressure ridges**, the cells getting smaller toward the **brine pool**, the lake's last
  shallow grey-green water at the lowest point, white evaporation rings round it.
- **One wind, from the west**, lifts the playa's dust and sand and heaps it on the east (downwind) shore as **lunette dunes**,
  concave to the lake. The only soft sand in the basin.
- **The racetrack:** a small dark dolerite islet at the playa's north end; on wet winter mud the wind drives stones from its foot
  east across the clay, each leaving a long track.
- **The sill:** at the loop's seam the fans and the dunes meet on the basin's gravel rim, so each loop is one whole basin.

## Key features
1. The salt crust and the brine pool. 2. The shorelines. 3. The fans and deltas. 4. The lunettes. 5. The racetrack.

## Human trace (one)
An old straight pair of **tyre ruts** across the basin from the fans to the dunes, fading.

## Mood
Wide, white-hot and silent: off-white salt (graded to a mid value, not glare), tan clay, grey-brown gravel, warm sand, the brine's
grey-green. No pink or purple. Crisp pixel art like the anchors.

## Alive pass
Mirage shimmer over the salt crust; heat haze; dust devils walking the fans; sand streamers off the lunette crests; a small flock
of grey waders at the brine pool (lifting and settling); glints on the brine.

## Placement table
| prop / life / zone | site | reason |
|---|---|---|
| launch sites (3) | hard clay at the playa's north end, its west clay between the southern fans, the east clay flat in the south; spread down the loop (one dock at a time) | hard flat ground; never on the crust (it breaks) |
| dealt props | none | wild basin: no oasis, no outposts |
| worm range | the lunette sand only | the only soft sand |
| mirage (2) | over the salt crust | the hottest, flattest, palest ground |
| waders | the brine pool | the only water |
| dust devils (2) | the fans (bajada) | hot bare gravel slopes |
| sand streamers (2) | the lunette crests | the dunes the wind built |
| keep-outs | brine pool, islet and its tracks, deltas | painted features |
| ground cannons, pinned pieces | the playa's clay ends, the fans, the shorelines and the lunettes (W / O / B) | hard ground round the basin; never the brine pool, the islet and its tracks or a delta (AltitudeChangeTest / AltitudeLowPassTest need this ground) |
| gun ground (guns.py -> guns.json, 21 discs r 50, one row per disc below; gun_ground.py check 0 problems, replay >= 4 placed / >= 3 seen per pass) | 15 on the playa's hard floor (cracked clay, shorelines, gravel fans) and 6 on the dry salt crust, one per ~160-240 rows in the low pass's reach, alternating sides of the crust, all west of x 580 | the basin's floor is the firmest open ground in the picture and the crust bears a vehicle (the tyre ruts cross it); never on the lunettes' soft sand or their ragged sand margin (the worms swim the sand), the brine pool, the islet and its tracks, a delta or a launch site |
| gun ground: playa | 234,174 r50 | the north playa's cracked clay at the gravel fan's toe, west of the old shoreline rings |
| gun ground: playa | 534,228 r50 | the clay inside the shoreline rings' east arm, short of the lunette margin |
| gun ground: playa | 282,432 r50 | the clay at the rings' west arm, north of the glass pad |
| gun ground: playa | 222,708 r50 | the clay at the fan's toe, west of the sailing stone's track |
| gun ground: playa | 558,882 r50 | the clay below the stone's track, above the salt crust's north tip |
| gun ground: salt crust | 396,1044 r50 | the salt crust's north tip, where the tyre ruts come onto it |
| gun ground: salt crust | 390,1362 r50 | the crust's west half mid-basin, beside the ruts |
| gun ground: shoreline | 252,1404 r50 | the west shoreline's gravel beside the ruts, across from the crust pit |
| gun ground: playa | 660,1656 r50 | the clay strip between the crust's east edge and the lunette margin |
| gun ground: salt crust | 354,1968 r50 | the crust's west edge by the boulder |
| gun ground: shoreline | 246,1956 r50 | the west shoreline gravel at the crust's edge, a pit's width from the boulder pit |
| gun ground: salt crust | 468,2196 r42 | the crust north of the brine pool, off its keep-out |
| gun ground: salt crust | 336,2430 r50 | the crust west of the brine pool, between the pool and the shoreline track |
| gun ground: salt crust | 492,2634 r50 | the crust south of the brine pool and its islet's stones |
| gun ground: playa | 276,2880 r50 | the west clay below the dark fan where the old track crosses |
| gun ground: playa | 606,3000 r50 | the clay at the crust's south tail, inside the lunette margin |
| gun ground: playa | 318,3258 r50 | the clay round the south salt lobe's west edge |
| gun ground: playa | 524,3300 r50 | the east clay flat north of the crawler bay: the bay's own guard pit (moved off the lunette sand at 720,3486) |
| gun ground: playa | 204,3570 r50 | the west clay at the southern fans' foot |
| gun ground: playa | 462,3810 r50 | the southern fan's toe on hard clay |
| gun ground: shoreline | 312,3870 r50 | the south end's shoreline gravel, before the loop turns |

Quiet ground left empty: the clay rings between the shorelines, the middle of the crust.
Sketch: desert_v3_wild_sketch_v1.png. Current: desert_v3_wild_current.png.


## As installed (2026-11-30)
Painted in four Codex sections over the plan (the two anchors as the only rendering reference, Ammar crops as the material reference),
the prompts saying plainly there is no water anywhere but the brine pool (the first paint put water in a fan and on the crust: rejected)
and that the shorelines are wavering, broken beach ridges like Lake Bonneville's from the air (a second paint drew them as nested
parabolas: rejected). Stitched with every join and the wrap vetted on seam crops; two strips repainted with both sides as finished art
(wild_seamfix: the crust's tip at rows 2980 - 3100, the basin's south end and the gravel sill at 3700 - 3900). The lunette dune field
met the playa on a ruler-straight line taken from the plan: its margin was repainted window by window down the whole tile
(wild_edgefix.py, x 590 - 800) into a ragged sand edge with lobes, bays and sand streaks. That first edge sent its sand tongues WEST
onto the clay, upwind of the one west wind; it was repainted again (2026-12-01, the same windows, the four saw-toothed ones twice) so
the sand's west foot is a blunt run of scalloped lobes with the clay in the bays and every streak and pebble shadow trailing EAST,
into the dunes; the last small west tips (rows 1680 - 2912) went in a third pass (the two windows there repainted, feathered in over
40 rows). The mask's sand line (lun) still holds: no gun disc or launch site touches the new sand. Pixel-finished on Desert's shared `desert`
palette (the same planet as Ammar and the Erg Edge). The crawler bay moved to the clay flat at (550, 3460), the only stretch between the
crust and the sand margin wide enough for its pad. No props (the basin is empty), no animals but the worms in the lunettes.

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Desert 3`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). The playa and crust discs alternated sides down straight columns; they now stand on the old shorelines, the fan toes and the crust's edges, one row per disc in the table (the crawler bay's guard pit moved off the lunette sand, 720,3486, to the east clay at 524,3300). Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 4 / 3, 4.38, after 4 / 3, 4.60. Held by PlacementSenseTest.
