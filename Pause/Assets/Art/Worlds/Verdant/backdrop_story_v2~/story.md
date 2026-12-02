# Verdant v2 (story redo): Hullhaven, the Landing Delta

(Replaces the current "Swamp Delta" texture: one motif -- a mangrove islet with a stilt platform and a boardwalk stub --
repeated a few hundred times over the whole tile, with the props stamped on top. Story and layout sketch v1 approved by the user
2026-11-30 with one change -- "just make swamps a little bigger" -- which is layout_v2.png: wider backswamps behind narrower levees, six
reed-fringed marshes of still water (each joined to a creek, the mere or the dyke's seep), a bigger Lily Mere. The old r1 tile and its prop
overlays are kept in Art/Worlds/Verdant/backdrop_v2_r1_old~/.)

## The place
The lower reach of Verdant's great river, where it leaves the jungle and crosses a flat, hot delta of mangrove, reed
and backswamp on its way to the sea (the sea lies south, off the loop). ONE river runs the whole loop, north to south,
down the page (the ship flies upriver). It is the same river that runs past the Swallowed City (v3), far upstream.

## Who is there
The last of the stilt folk of **Hullhaven**: the descendants of the colony ship's crew, who stayed in the delta when everyone
else went upriver to found the capital. (Revised 2026-11-30 with the user's mood note: "abandoned but not too abandoned, small
life living there, nature taking over, more quiet life".) Most of them have gone since: the town is mostly empty, its roofs
fallen in or furred with moss and vines, its walks broken, mangrove creeping onto the platforms. A few fishers stay: two
or three houses still kept (one or two thin cook smokes, a drying rack, a small plot), one dugout tied up, a fisher or two
out on the water, a few rice terraces still worked, the buffalo still on the commons. The fishing camp is half empty.
Outside the town and the camp there are no people: just swamp, and its egrets.

## What happened
1. **The landing.** A hundred and forty years ago the colony ship *Long Patience* came down short of its field and slid
   into the delta from the north-west, ploughing a dead-straight scar across the big island before it stopped. The
   scar filled with water: **the Furrow**, a ruler-straight lagoon, the one straight line in the delta, pointing at the hull.
2. **Hullhaven** grew on stilts round the wreck and along the Furrow's banks; the hull itself is the town's hall,
   store and water tower. Boardwalks run from it to the paddies and to jetties on both river arms.
3. **The survey post.** The colony put its radio mast on the only rock in the delta, the **karst** towers at the head of
   the delta. The mast still stands; its beacon still blinks (the set's one animated light).
4. **Last wet season the river broke the dyke.** Below the island the colony had walled off its lower rice polders with a
   straight earth dyke. The flood burst it: **the Breach**. A fan of fresh pale sand and mud (a crevasse splay) spread
   from the gap into the polders, which are drowned now: their square field banks still show under shallow water,
   the pump house stands in it. The splay's rivulets drain back into the river further down.
5. **Dry season now:** in the backswamp forest, away from the water, the peat smoulders (Verdant's wildfires burn only there).

## Terrain logic (high and low ground, flows)
- **Flow:** the river enters at the top edge, bends EAST round the karst (rock it cannot cut), splits at **the Fork**
  into a deep **West Arm** and a shallower, silting **East Arm** round **Hullhaven Island**, rejoins at **the Confluence**,
  passes the Breach, and leaves through **the Mangrove Narrows** at the bottom edge -- at the same x it entered, so the
  loop closes on one continuous river. Every creek starts at the river and ends at the river, the mere or the splay.
- **High ground:** the karst (bare grey limestone, the only rock); the **natural levees**, narrow ribbons of firmer,
  higher ground right along the banks (the tallest trees, the paddies, the boardwalks, the commons); the island's
  upstream nose is its highest point (paddies and commons sit there, above flood).
- **Low ground:** the **backswamps** behind the levees, away from the river: big and wet -- tea-dark still water in
  reed-fringed marshes (behind the karst, in the karst bend, above and below the mere, below the dyke, at the weir creek's
  source), reed beds, peat forest. The lowest of all: **the Lily Mere**, a round backswamp lake joined to the river by one creek.
- **Vegetation follows the water:** mangrove (stilt roots in the water) on every channel edge; tall levee forest just
  behind it; lower, darker peat forest in the backswamps; reeds round the mere and in the drowned polders.

## Key features and how they connect (top to bottom of the loop)
1. **The Karst and the survey post** (head of the delta): three or four limestone towers on the west bank, the river
   bending east round them; on the top the old post (hut, mast, a landing pad gone to grass).
2. **The Fork and the commons**: the river splits; the island's high nose carries the **paddies** (terraced into the
   levee's gentle rise) and **the commons**, an open grazing meadow (the herd lives here).
3. **The Furrow and the wreck of the *Long Patience*** (the landmark): the straight lagoon running south-east down the
   island to the hull, which lies at its end on the same heading, its back broken, rusted and overgrown.
4. **Hullhaven**: stilt houses packed along the Furrow's banks and round the hull, boardwalks to the paddies, jetties
   on both arms, dugouts moored.
5. **The Breach, the splay and the drowned polders** (below the Confluence, east bank): the broken straight dyke, the
   fan of pale sand, the drowned square fields, the pump house. Across the river: **the Lily Mere** (giant lily pads
   and blooms) with its creek.
6. **The Mangrove Narrows and the fishing camp**: the river runs narrow between dense mangrove; on the west bank a
   handful of stilt huts, a V-shaped fish weir across the side creek opposite.

## Palette and mood
(Revised 2026-11-30: rendered like the approved anchors, Port Halvard (Frost v2) and Forge City (Ember v2) -- crisp pixel art,
hard pixel edges, a limited muted palette, gritty micro-detail -- by the locked method: a repaint with the anchors' crops as the
rendering reference, then src~/story_sketch/pixel_finish.py.)
Muted and humid: dull olive, moss and bottle-green mangrove with dark shadow under the crowns, straw-olive reeds and rice,
muted slate-jade river (darker in the deep West Arm, paler and silty in the East Arm), tea-dark backswamp water, grey-buff sand
on the splay, grey limestone, rust on the hull, grey weathered timber on the stilts. Hazy, still, dark-to-medium values, very
quiet: the swamp taking the town back, small life only.

## Props and moving things
- Everything the story names (karst + post, paddies, wreck, Furrow, Hullhaven, dyke + breach + polders, mere, fishing
  camp, weir) is PAINTED INTO the ground and covered by keep-out discs: no wildfire, launch site, herd animal or
  anything moving stands on or passes over it.
- **Wildfires (peat fires)** stand only in the backswamp peat forest away from the river; **launch sites** in clearings
  of that same forest (one at each end of the loop, two mid-loop at the side edges); the **herd** grazes and walks
  only on the commons.
- The live overlays: the survey mast's blinking beacon, and the alive pass (added 2026-11-30 after the user asked for "proper smoke
  and things that make the env feel alive"; src~/story_sketch/alive.py, `python3 alive.py verdant2 --install`): cook smoke from eight
  Furrow houses and the hull's hall kitchen, the fishing camp's fish smoker (an ember glowing under it) and a second hut, a fisher
  paddling on the East Arm and one in the weir creek's mouth (ripples spreading), sun glints winking on the East Arm, foam running out
  of the pump's outfall and through the breach, a low haze breathing over the Lily Mere. And the egrets are LIVE props
  (the user: "have the doves for swamp be props that fly around"; VerdantBirds.cs, birds.json / birds.png): three flocks (5, 4, 3)
  in their own wetlands -- the drowned polders and the Narrows' east marsh; the west backswamps and the Lily Mere's shallows; the
  karst bend's marsh -- stand and wade, take off together, fly slow bowed arcs (wingbeats, then glides, a soft shadow below) and land
  at another roost of their flock, one often staying behind. No roost is on the town, the hull, the karst post, the paddies, the dyke,
  the camp or the weir, and none crosses the river: they keep off the flight lane. Lamps are left out (hot midday; the beacon is the one light). Every site sits on its painted thing, inside its
  keep-out disc, and the bright ones stay off the flight lane's open water.
- The flight lane (middle third) runs mostly over calm water or plain canopy: the river in the Narrows and the head,
  the Furrow lagoon mid-island; the busy town and the wreck sit to the east of centre.

- As installed (2026-11-30): painted by Codex in four overlapping sections over plan.png (prompts/), stitched, one local repaint
  (patches/: huts the painter had put in the drowned polders removed, the breach made a real gap), graded to Verdant's lane numbers,
  the shot line's knee applied, the island's nose dimmed a touch (the landmark limit). 191 keep-out discs (190 covering all but the peat
  backswamp forest and the island tail's clearing, + the commons' beasts disc); the herd walks the commons (beasts_r1~/herds.json "2");
  the beacon at texel (323, 397) (251, 437 before the canopy repaint); the tile is installed unrolled and VerdantTuning.StartV[2] = .735 opens the run over the Narrows and the head.

## What is NOT there
No repeated islet / stilt-platform motif, no stilt platform outside Hullhaven and the fishing camp, no boardwalk that
leads nowhere, no channel that starts or ends in nothing, no scattered random ponds, no second crash, no noise.

## Placements (2026-11-30): every placed thing and its story reason
The user's rule: props are placed in a sensible, story-driven way, never thrown down. Clustered where the story puts life, quiet ground left empty, no filler, no even scatter. Drawn by src~/story_sketch/placement_map.py verdant2 (it refuses a site without a reason).

| prop | site (tile texels) | story reason |
|---|---|---|
| wildfires and elite launch sites | the free ground (outside every keep-out disc) | only the low peat backswamp forest (the free ground): peat smoulders under the canopy, the invaders hide their hatches in the trackless swamp; never on the town, the hull, the river, the marshes or the farms |
| the buffalo | the beasts disc | the commons on the island's high nose: Hullhaven's grazing meadow, still used |
| egret flock 1 | (790, 3030), (800, 3500), (832, 2810) | egrets (5): the drowned polders and the Narrows' east marsh, shallow still water full of fish |
| egret flock 2 | (150, 2580), (100, 2900), (110, 3180) | egrets (4): the west backswamps and the Lily Mere's reedy shallows |
| egret flock 3 | (765, 505), (785, 630) | egrets (3): the reed marsh in the karst bend at the head of the delta |
| beacon | (323, 397) | the survey post's mast beacon on the biggest karst tower (the colony's old mark, still blinking) |
| smoke | (735, 1745) | cook smoke: Hullhaven's one kept house, by the hull's East Arm jetty |
| smoke | (600, 949) | cook smoke: the rice grower at the paddies on the island's nose (the terraces still worked) |
| smoke | (817, 2606) | cook smoke: the last polder family's house on the dyke's edge (their fields drowned, they fish now) |
| smoke | (333, 3583) | the fishing camp's fish smoker (the camp's one used hut) |
| paddler | (752, 1590) | the kept house's fisher paddling home down the East Arm |
| flow | (470, 2700) | the breach: the river still pouring through the burst dyke onto the polders |
| flow | (512, 3172) | the dead pump's sluice draining the polders back to the river by gravity |
| mist | (190, 2880) | haze over the Lily Mere, the delta's stillest water |
| ground cannons only (gun discs, 27 (36 before 2026-12-01: nine left empty for the sense rules)) | the head of the delta's levees (720,3978 / 192,204 / 234,60 / 650,250 [left empty 2026-12-01]) | the colony's old guard posts in the levee forest where the river enters |
| ground cannons only | the karst's wooded foot (696,246 / 360,750 / 252,660 / 186,870) | the survey post's guard over the river bend, under the mast (clear of the beacon) |
| ground cannons only | the east levee opposite the bend (696,822) | levee forest south of the karst-bend marsh, off the egrets' roosts |
| ground cannons only | the island's high nose (228,1050 / 546,1242) | the levee wood beside the paddies, off the terraces, the rice grower's house and the commons |
| ground cannons only | the Furrow's levees (390,1608 / 636,1458 / 360,1630 [left empty 2026-12-01]) | the island's wood west of the stilt houses and on the East Arm bank |
| ground cannons only | round the hull (474,1872 / 588,1986 / 600,2020 [left empty 2026-12-01]) | Hullhaven's guard posts in the wood behind the town, off the walks and the hull |
| ground cannons only | the island's tail (456,2262 / 490,2300 [left empty 2026-12-01]) | the island's last high ground above the Confluence |
| ground cannons only | the West Arm's west levee (192,2388 / 270,2600 [left empty 2026-12-01]) | the firm levee between the backswamp marshes |
| ground cannons only | the dyke (630,2526 / 264,2652) | the polders' guard: the levee at the dyke's head and the river-side berm below the Breach (clear of its flow) |
| ground cannons only | the Lily Mere's south rim (246,3096 / 192,3120) | the levee between the mere, the west marsh and the river |
| ground cannons only | the dyke's south crest (760,3210 [left empty 2026-12-01]) | east of the dead pump house: the polder colony's last firm ground (clear of the sluice; moved from (620,3196) when the slumped polders flooded the crest's foot) |
| ground cannons only | the Mangrove Narrows (260,3330 [left empty 2026-12-01] / 306,3354 / 216,3516 / 180,3900 / 250,4040 [left empty 2026-12-01] west; 588,3300 / 654,3408 / 606,3726 / 588,42 / 620,4060 [left empty 2026-12-01] east) | levee forest on both banks; west of the fishing camp's huts and smoker, east by the weir creek |

Audit (2026-11-30, with the repaint): dropped the seven town cook smokes and the hull hall's kitchen smoke (Hullhaven is mostly abandoned now: one kept house smokes), the second fisher (the weir creek's), the East Arm's sun glints (the light is hazy now) and the fishing camp's second smoke; the pump's outfall stays as the sluice draining by gravity (the pump is dead). Added the two chimneys the repaint shows still lived in (the rice grower on the nose, the polder family on the dyke). The karst-bend flock's roosts moved into the bend's marsh ring as painted; the polder house and the rice grower's house became bird avoid discs.
(Was a known departure: a faint polder-like grid in the west head marsh at the seam -- repainted away with the natural forms below.)

## Restyle (2026-11-30): repainted by the locked method -- what is installed now (HELD for the user's look, not pushed)
- Repainted in four sections with reference image 2 = the approved anchors' crops (style_anchor.jpg: Port Halvard and Forge City, as the
  RENDERING reference only), the muted palette and the quiet, half-abandoned mood above (prompts/; paint.py verdant2's ref2 and style_text);
  then src~/story_sketch/pixel_finish.py verdant2 (its own 72-colour palette, palettes/verdant2.png, plus the cool-grey ramp; the Highland's
  autumn palette does not fit the swamp); then install.py verdant2 (the knee and the paddies' dim). grade_result.json holds the numbers.
- One local repair (patches/patch_578_3660): the painter added rice terraces in the peat backswamp east of the Narrows, where the plan has
  only forest; covered with the same forest 420 rows lower. The first painting's patches and its polder prompt are kept in patches_try1/.
- Seam vetting (2026-11-30): every join and the wrap checked in strips; shorelines, the river, dykes and walks run on at every join. One
  tone step at row 2494 (the end of section 1's pasted band: the marsh pond and the river a shade lighter above than below) eased out
  over 60 rows each side (patch_0_2434, tone only, x 0-480; now folded into patch_0_2380 below).

## Natural forms (2026-11-30): ponds, mere and polders redrawn from geometry to land
The geometry audit (user approved the repaint): every backswamp pond and the Lily Mere were perfect ovals inside an even reed ring (painted
as ring dykes), and the drowned polders' banks a ruler grid of equal squares -- the sketch's geometry painted literally. In the plan
(sketch.py): each pond is a ragged lagoon -- a wandering shore, the reed bed wide in one bay and gone in another, peat forest reaching
into the water in tongues and islets, reed islands -- and the mere a round-ish oxbow lake with a wide reed bed on its south-west and forest
to the water on its north-east (a deterministic sum of sines per shore: no noise, no random). The polder banks are laid out from the dyke:
long banks run with it at uneven spacing, cross banks set per strip and skewed, plots of different sizes, banks slumped away in places.
References named to the painter: the backswamp lagoons and oxbow lakes of the Sundarbans and the Okavango; the old rice polders of the
Mekong delta.
- Two local repaints (prompts/geometry_ponds_polders.md, rows 2380-3724: the west ponds, the mere, the polders, the seep and weir-creek
  marshes; prompts/geometry_head_marshes.md, rows 3800-1048 across the seam: the two head marshes): the finished art as image 1, the new
  plan as image 2, only those features repainted; joined back by src~/story_sketch/geometry_compose.py only inside the changed features'
  mask (old and new outlines, dilated 14 px; the river, the dyke, the breach, the splay, the polder family's house, the pump house, the
  fishing camp and the karst cut out), colour-matched on the untouched part, feathered (patch_0_2380, patch_0_3800, opaque; neither
  covers the forest patch_578_3660). The old "faint polder-like grid" in the west head marsh at the seam is gone with it.
- The class map and the placement data follow the new plan: 234 keep-out discs (233 cover + the commons' beasts disc), mask.txt rebuilt;
  every egret roost still on plan water (.91-1.00 wet). The cover's smallest disc is 30 px now (was 34): the ragged shores need many
  small discs, and at 34 px they ate the peat round the lagoons (free ground below the mere fell from .33 to .317 and the Verdant run's
  wildfires found too little room; at 30 px every band keeps at least its old free share). Worst disc: mean luminance .315 (<= .34),
  p90 .506 (<= .60).
- As painted: Hullhaven's stilt houses stand roofless and mossy along the Furrow and round the hull (two gutted rusted hull halves); one kept
  house with its chimney smoke and a dugout at the East Arm jetty; the rice grower's house on the island's nose and a polder family's house
  on the dyke's edge smoke too; the fishing camp has its smoker and one dugout.

## Natural forms, second pass (2026-11-30): the leftovers
- The west head marsh kept one thin curved earth bank (rows ~190-300, x 30-190), a remnant of the old ring embankment that the first pass's
  repaint drew back in: repainted away, the marsh's south shore a ragged edge of reeds and peat-forest tongues (prompts/geometry_head_marsh_bank.md,
  patch_1_3700 -- x 1, not 0, so it sorts after the opaque patch_0_3800 it sits on).
- The Lily Mere kept a raised earth rim round its east side between the lily water and the river: repainted as a natural bank of reeds, low
  swamp jungle and rooted trees, 30-60 px wide (the mere stays a lake beside the river: a first attempt that let the mere run into the river
  was rejected), the one creek kept (prompts/geometry_lily_mere_rim.md, patch_160_2240). A short reed-grown trace of the rim's north arc above
  the creek is left.
- Both joined by src~/story_sketch/geometry_compose2.py as alpha patches (alpha = the feathered edit mask). The plan is unchanged (the rim and
  the bank were never in it), so class map, mask.txt and the 234 keep-outs stand; 99% of the Mere's repainted texels and every new water texel
  but a handful lie under keep-outs. Worst disc: mean luminance .315, p90 .506.

## Canopy repaint (2026-12-01): readable tree crowns
The user, after a playtest: the swamp "feels too much like a painting and low rez with the trees ... the trees are all just stuck? or all the same?"
The forest was a uniform speckle of leaf clusters (no single tree, no lit side, no cast shadow, no floor showing), the water diagonal speckle noise,
and the pixel finish over that soft painting turned the foliage to mush. A one-section test (the Mangrove Narrows) was approved ("looks much better").
- Repainted whole, in four sequential Codex sections over the CURRENT art (image 1: the layout kept -- every shore, landmark and site in place),
  the plan (image 2), the anchors' crops (image 3, style_anchor.jpg: the rendering only) and crops of the Swallowed City (v3, image 4: the
  same planet's crowns, moss and water); each section handed the finished band of the neighbour painted before it (the last one both, across
  the wrap). Prompts: prompts/canopy_s0..s3.md; scripts: ../canopy_repaint~/ (paint_map.py, build_map.py, finish2.py, validate.py).
- The forest is individual crowns now: three species (round bottle-green mangrove, spiky nipa / fan palms on the water and in the wet gaps,
  lighter lobed emergent hardwoods above the rest) and a few grey dead snags; every crown lit upper-left, shaded lower-right, casting its
  shadow down-right; gaps with peat, moss and black pools; wet dark banks, overhanging crowns and roots at every shore. The water is calm
  (long current lines with the river, dark tree reflections at the banks, a few rings; duckweed, lily pads and logs on the backswamp water).
- The karst (the big rock set piece) repainted in the anchors' hand on the same footprint: faceted fluted towers, lit upper-left ledges,
  dark lower-right faces and cracks, moss and wet streaks, ferns and trees on the ledges, a cast shadow, a damp reedy ring at its foot.
  The post's mast is now drawn on the post's east side: the beacon moved to its top, (323, 397) (was (251, 437); install.py BEACON).
- The Lily Mere's north side carries no rim trace (the section prompt forbade any ring, rim or reedy arc); the head marsh's south shore
  wanders (no straight diagonal).
- Joined by a min-error seam cut inside each 320-row overlap (no blend), the wrap included; finished by pixel_finish verdant2 with one change
  (finish2.py: a chromatic texel never snaps to the pinned cool-grey ramp -- it had put grey-white "snow" specks on the leaf highlights);
  then install.py's knee and the island nose's dim, as before. Nothing moved: class map, mask, 234 keep-outs, guns.json, the herd, the egret
  roosts and every live overlay site stand as they were (all checked on the new art); worst disc mean luminance .325 (<= .34), p90 .506.

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Verdant 2`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). Nine of the 36 emplacements are left empty (marked in the table): their discs stood in rows and clumps that no spot within their own places could untangle. Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 3 / 2, 3.68, after 3 / 2, 3.41. Held by PlacementSenseTest.
