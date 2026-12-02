# Desert v1 "Day Dunes" (wild redo): The Erg Edge   (shared terrain with v4 "Night Dunes")

## Audit against the anchors
Not keepable as is. The dunes are soft and airbrushed (hard-edge share .014 against the anchors' .047 / .079), the dune shapes
face no one wind, and the tile is littered with repeated stamps: the same ribcage (8x), dome hut, shed and debris clusters
dozens of times. **Recommendation: REPAINT** (crisp, one wind, no stamps). A finish-only pass would sharpen the stamps too.

## The place
The west edge of a sand sea. Nobody lives here; caravans pass along its edge.

## Natural logic and flows
- **One wind, from the west.** Every dune faces it the same way: a long lit windward slope on the west, a short steep shaded
  slip face on the east, horns pointing downwind.
- **Sand supply:** thin upwind, deep downwind. On the west the **serir**, a bare pebble plain the wind has stripped; on it a
  **train of barchans** marching downwind of the one rock knoll and growing until they join the sand sea. In the **erg** the ridges lie
  across the wind (crests north-south), chains of crescents near the edge, bigger, straighter and further apart deeper east. Ridges
  end and their neighbours take over (Y-joins), never parallel stripes.
- **The Black Knoll:** a low black rock out on the serir: an echo dune on its windward side, a long sand shadow in its lee.
- **The wadi:** a dry stream bed off hills to the west, crossing the serir until the first dune dammed it; its last floods ponded
  and dried into a small **clay pan** in an interdune hollow.
- **The carcass:** a giant sand-worm that died in a corridor between two ridges: a long arc of ribs half buried. (Natural, the
  world's own life.)

## Key features
1. The serir and the Black Knoll. 2. The barchan train. 3. The dune ridges. 4. The wadi and its clay pan. 5. The carcass.

## Human trace (one)
The **cairn way**: an old caravan route along the hard serir at the sand sea's edge, marked with small stone cairns, and one
caravan's **camp** in the Black Knoll's lee (the only shelter from the wind), its camels on the way beside it.

## Mood
Hot, bright, empty and still between gusts: warm khaki sand, dark pebble plain, black rock. Crisp pixel art like the anchors.

## Alive pass
Sand streamers blowing off the deep-erg crests eastward; dust devils walking the serir; mirage shimmer over the clay pan;
vultures circling the carcass; the camp's cook smoke. Worms swim the erg. (Desert alive machinery from ws-canyon DesertAlive.cs.)

## Placement table
| prop / life / zone | site | reason |
|---|---|---|
| launch sites (4) | 3 on the serir, 1 on the clay pan | hard flat ground; the dunes are soft and steep |
| camp (dealt kind "camp", 1) | the Black Knoll's lee | the only shelter from the wind on the cairn way |
| caravan (dealt kind "caravan", 1) | on the serir beside the camp, west of the tents under the knoll's south foot (118 texels: keep-outs clear, both in view together) | caravans travel the hard ground; it belongs to the camp |
| all other dealt kinds | none | wild ground: no rigs, stations, oases, wind farms |
| worm range | the open sand of the erg (three zones) | worms swim soft sand only; never the serir, knoll, clay pan or carcass |
| vultures | over the carcass | the dead thing |
| dust devils (2) | the serir | hot bare dark ground under the sun |
| mirage | the clay pan | flat pale hard ground shimmering |
| sand streamers (2) | the deep-erg crests | the tallest crests in the strongest wind |
| keep-outs | knoll, clay pan, carcass, camp | painted features and the camp |
| ground cannons, pinned pieces | the serir, the clay pan and the erg's interdune corridors (the mask's free ground: W / O / B) | hard gravel and firm sand hold a gun; never the knoll, the carcass or a cairn (AltitudeChangeTest / AltitudeLowPassTest need this ground) |
| gun ground (guns.py -> guns.json on v1 and v4, 16 discs r 50 since 2026-12-01; gun_ground.py check 0 problems, replay >= 3 placed / >= 3 seen per pass; one row per disc below) | 16 in the GASSI (the gravel-floored corridors between the seif ridges, plan colour 206,166,114) and 1 on the cairn way's serir, one per ~170-260 rows in the low pass's reach, alternating corridors | the cairn way's guards dig in on hard ground only; never on a ridge's soft lit or shaded sand (the worms swim there), the Black Knoll, the carcass, the clay pan, a cairn, the camp or the caravan |
| gun ground: gassi | 348,234 r50 | the first gassi off the erg's edge, dug into the foot of its west seif: the cairn way's northmost post |
| gun ground: gassi | 276,480 r50 | the same corridor's mouth where it opens onto the serir, a pit facing the cairns |
| gun ground: gassi | 528,546 r50 | the third corridor east, in the lee of its seif's Y-junction: the post that watches the deep erg |
| gun ground: gassi | 528,798 r50 | the same corridor below the junction, in the lee of the ridge's west flank |
| gun ground: serir edge | 186,1188 r50 | on the serir's gravel where the first seif runs out onto it, west of the glass pad's clay pan |
| gun ground: gassi | 336,1308 r50 | the first corridor south of the clay pan, against the seif that walls the pan's east side |
| gun ground: serir edge | 180,1650 r50 | on the serir at the foot of the erg's edge, below the clay pan's south tail: the cairn way's middle post |
| gun ground: gassi | 348,2130 r50 | the first corridor where it bends east round the seif's tip, north of the buried bunker |
| gun ground: gassi | 312,2382 r50 | the corridor's south end at the erg's edge, east of the buried bunker |
| gun ground: serir edge | 204,2418 r50 | on the serir beside the buried bunker, a pit on hard pebble ground facing the dunes |
| gun ground: gassi | 480,2670 r50 | the second corridor's mouth above the barchan train, where the seifs open out |
| gun ground: barchan lee | 500,2844 r50 | in the lee of the barchan train's lead dune where it meets the first seif: the camp's own gun, covering it from the sand side |
| gun ground: gassi | 390,3360 r50 | the first corridor south of the cairn way's last cairn, in its seif's lee |
| gun ground: cairn way | 228,3426 r50 | on the cairn way's serir by the last cairn, west of the mirror silo: the way's southern guard |
| gun ground: gassi | 270,3780 r50 | the corridor mouth at the erg's edge south of the mirror silo, under the seif's west flank |
| gun ground: serir edge | 180,3852 r50 | on the serir by the seif's tip, the cairn way's southmost post before the loop turns |

Quiet ground left empty: the barchan train, the ridges near the sea's edge.
Sketch: desert_v1_wild_sketch_v1.png. Current: desert_v1_wild_current.png.

## As installed (2026-11-30, repainted over plan v2)
The first paint followed the sketch too literally (ruled zig-zag chevron crests, a ruler-straight serir edge) and was rejected. Plan v2
(layout_v2.png, sketch.py, data.py's erg edge with three harmonics) draws natural sinuous seif ridges with Y-junctions and a ragged,
lobed serir edge; the four sections were repainted over it with an aerial view of the Namib Sand Sea named as the reference, the two
anchors (Port Halvard, Forge City) as the only rendering reference and Ammar crops as the material reference (the same planet).
Stitched with every overlap vetted on seam crops (the joins and the loop wrap). Two strips across the s2 -> s3 join (rows 1290 - 1430 and
1580 - 1710) broke the ridges or carried a straight texture line, so both were repainted by Codex with both sides as finished art and
joined by the multi-band seam (wild_seamfix.py); the dune sand below them was tone-ramped back onto its neighbours (sand texels only).
Pixel-finished with Desert's shared `desert` palette (Ammar's). v4 Night Dunes is the same painting graded darker on the same palette
(install.py night(): mean luminance .16 against the day's .36, chroma kept at .07 -- the same sand in shadow, not a grey moon).
Alive: sand streamers (3, deep-erg crests), shimmer and a mirage glint on the clay pan, shimmer on the serir; vultures (3) circling the
carcass; the camp's cook smoke rises off the camp sprite's fire (within 4 px on the close-up) and leans east with the one west wind.
Props: the camp in the Black Knoll's south-east lee, the caravan couched on the serir beside it, west of the tents under the knoll's south foot (moved off the barchan
train the repaint put at the knoll's rows; level with the camp and a keep-out clear of it, 118 texels, so both stand and come into view together). Launch sites: crawler bay, buried bunker and mirror silo on the serir, the glass pad on the
clay pan. Gun ground: guns.py (16 discs since 2026-12-01) in the gassi and on the cairn way, see the placement table.

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Desert 1`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). The gun pits zigzagged down the corridors in ruler columns, three of them in line with the camp and the caravan; each now stands at a seif's foot or the serir's edge (never a corridor's open middle), one per place in the table above; the 17th, a twin a disc-width from the pit at 180,1650, is left empty. v4 Night Dunes stands on the same discs (same guns.py). Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 3 / 3, 4.15, after 3 / 3, 3.71. Held by PlacementSenseTest.
