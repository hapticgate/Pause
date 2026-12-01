# Verdant v4 "Night Forest" (wild redo): The Sinkhole Forest

**Recommendation: REPAINT as a separate wild place (option B below).** The current v4 tile is nearly the old v1 tile (the
same stream/waterfall/ruined-tower motif stamped all over, the same mesa, starship, karst and outposts), only darker.

### The two options
- **A. Night of "The Highland Edge"** (v1's approved story, same terrain, night grade, fireflies, the hermit's lit window, glowing
  fungus). Cheapest (a grade and new overlays on ws-swamp's painting; it waits for ws-swamp to land), but two of Verdant's four
  sets would be the same place, and the game's premise is a random landing on the planet. All three other Verdant sets are
  already on the same river.
- **B. The Sinkhole Forest (recommended):** a different, wild place with its own natural logic, at night. Full Codex repaint.

## The place (B)
Old-growth forest on a limestone plateau, far from the great river. At night, under a moon from the upper left.

## Natural logic and flows
- On limestone the water goes **underground**. One **hidden river** runs south under the forest. Its course shows only where the
  cave roof has fallen in: a **chain of cenotes** (sheer round shafts, mossy rims, dark water far below), the **Great Cenote** the
  biggest, an **uvala** where two have run together, and one **karst window** where the river runs in the open for a stretch, out of
  a cave mouth and down into a swallow hole. Every hole of water lies on that one line.
- **Dells:** shallow sinks lined up along the rock's straight joints (three lines); the canopy dips into each.
- **The glade:** an old sinkhole that filled with soil long ago, the forest's one meadow.
- **The Stone Forest:** a patch of bare pale limestone pinnacles where the soil has washed into the caves.
- **The blowdowns:** two clearings where a storm from the west laid trees down in rows.
- **The Old Mother:** one emergent giant tree on the Great Cenote's rim, its roots drinking from the shaft.

## Key features
1. The Great Cenote and the cenote chain. 2. The karst window. 3. The glade. 4. The Stone Forest.

## Human trace (one)
A cave **explorers' camp** on the Great Cenote's west rim: a small tent, a lit lantern, a rope ladder down the wall. Someone is
down in the caves.

## Mood
Quiet, cool and deep: blue-green crowns under the moon, pale limestone, black water with moon glints. The only warm light is
the lantern; the cold lights are fireflies and fungus (cyan-green, no purple or pink). Crisp pixel art as the anchors.

## Alive pass
Fireflies over the glade and the karst window's banks; mist rising out of the cenotes and the window (water warmer than the night
air); bats streaming out of the Great Cenote's cave and looping over the canopy (VerdantBirds-style flock, night variant); glow
fungus pulsing on the shaded cenote walls; moon glints on the water; the lantern's flicker; the herd grazing in the glade.

## Placement table
| prop / life / zone | site | reason |
|---|---|---|
| launch sites (2) | the two blowdowns | the only open flat ground in a closed forest |
| herd | the glade only | the forest's one meadow |
| wildfire range (3) | unbroken canopy away from every sinkhole, the glade and the camp | fire needs continuous canopy; the cenotes and meadow break it |
| fireflies (2) | the glade; the karst window's banks | open ground over damp soil / running water |
| mist (2) | the Great Cenote; the uvala (and faintly the window) | warm cave water meeting the night air |
| bats | out of the Great Cenote's cave mouth | their roost is the cave |
| fungus glow | shaded inner walls of the cenotes | damp limestone out of the moon |
| lantern | the explorers' camp on the Great Cenote rim | the rope ladder starts there |
| keep-outs | every cenote, window, uvala, Stone Forest, Old Mother, camp, glade (beasts disc) | painted features |
| ground cannons, pinned pieces | the glade's long grass and the blowdowns (Open), else an overgrown gun nest at the forest's edge (Canopy beside them) | the only open ground under the night canopy; never a cenote, the karst window or the Stone Forest (AltitudeChangeTest / AltitudeLowPassTest need this ground) |
| gun ground (guns.py -> Backdrop3/v4/guns.json, 19 discs r 60; gun_ground.py check 0 problems, replay >= 3 placed / >= 2 seen per pass) | overgrown gun nests under the closed canopy, one every ~160-220 rows in the low pass's reach, alternating sides of the hidden river's line (x 258..642) | nobody lives here and the forest has almost no open ground (the glade is the herd's, the blowdowns the launch sites'): the guns are dug into the firm plateau between the sinkholes; never in a cenote, the uvala, the karst window, the Stone Forest, the Old Mother or the camp |

Quiet ground left empty: the east canopy and most of the west canopy. No even scatter.
Sketch: verdant_v4_wild_sketch_v1.png. Current: verdant_v4_wild_current.png.

## As installed (2026-11-30): option B, the Sinkhole Forest
- Overlays (ov_6 .. ov_11): the explorers' lantern breathing; the glow fungus on the north cenote's shaded wall; mist breathing out of
  the Great Cenote with bats leaving it; mist over the uvala's pools; fireflies over the glade's grass and over the karst window's water.
- The herd walks the glade (beasts.json walk: an oval inside the meadow; keep-out kind "beasts").
- Keep-outs: every cenote, the karst window, the Old Mother, the camp, the Stone Forest, every overlay's box. Wildfires burn only on the
  closed canopy outside them; the launch sites stand in the two blowdowns (the only open ground the storm left).
- The same planet (the user's rule): painted in four Codex sections with the two anchors as the rendering reference and crops of the
  Highland Edge / Swamp Delta as the material reference, then histogram-matched channel by channel to the Swamp Delta's tile and finished
  on Verdant's shared palette (`verdant2`), so its crowns, moss and water are Verdant's. It stays the NIGHT side: the tile is drawn at the
  Swamp Delta's values and the runtime's night grade (VerdantTuning.Night[4]) darkens it, as before.
- Seams: every join and the wrap vetted on seam crops. Two strips Codex broke (a cenote cut in half at rows 800..980, a pool ring at
  180..320) repainted whole by wild_seamfix (art mode) and joined with stitch's multi-band join; a 6-row smear at 892..900 refilled.
- Gun ground (guns.py -> guns.json, 19 discs): overgrown gun nests under the canopy between the sinkholes, see the placement table.

## Canopy repaint (2026-12-01): readable tree crowns
The user, after a playtest, of the Verdant forests ("maybe Sinkhole Forest" too): "the trees are all just stuck? or all the same?". Repainted by the
method approved on the Swamp Delta (backdrop_story_v2~/story.md, Canopy repaint): four sequential Codex sections over the CURRENT art (layout
kept), the plan, the anchors' crops (rendering only) and crops of the Swallowed City (the same planet); prompts/canopy_s0..s3.md; scripts
../canopy_repaint~/.
- Individual crowns: huge old-growth broadleaf crowns (the biggest of any Verdant map), darker lumpier strangler figs and mid-storey, tree
  ferns and palms in the dells and on the cenote rims, a few grey snags; each lit upper-left with its cast shadow; the cenotes' sheer walls,
  the karst window and the Stone Forest re-rendered as crisp faceted rock; the old seam band at row ~900 is gone.
- As before: histogram-matched channel by channel to the (new) Swamp Delta tile, finished on verdant2 (finish2.py: no grey ramp on leaves),
  drawn at day values (VerdantTuning.Night darkens it); seam-cut joins, wrap included. The live overlays re-cut from the new tile
  (overlays.py: the lantern, the fungus); keep-outs, mask, guns.json and the glade's herd unchanged, every site checked on the new art.
  Worst disc mean luminance .325 (<= .34), p90 .549.

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Verdant 4`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 3 / 2, 3.64, after 3 / 2, 3.51. Held by PlacementSenseTest.
