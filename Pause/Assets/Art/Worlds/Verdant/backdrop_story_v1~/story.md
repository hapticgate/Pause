# Verdant v1 (story redo): The Highland Edge

(Replaces the current "Autumn Canopy" texture: one motif -- a teal stream with a little waterfall, a ruined tower and an
aqueduct stub -- repeated a few hundred times over the whole tile, with a mesa, a karst, a crashed starship, outposts and
a flower patch stamped on top. Story and layout sketch v1 approved by the user 2026-11-30 with one change -- "make the
mountain ranges bigger" -- which is layout_v2.png: a taller Edge (a broad cliff band, big talus fans, its shadow on the
valley), the West Ridge along the plateau's west side and the Crown, the highest peaks. The old props are dropped and the
gauge's beacon added, approved with the story. The old r1 tile and its overlays are kept in Art/Worlds/Verdant/backdrop_v1_r1_old~/.)

## The place
The highlands where Verdant's great river is young: the edge of the high PLATEAU, where it ends in one long cliff --
**the Edge** -- above the LOW VALLEY. It is the same river that later runs past the Swallowed City (v3) and crosses the
delta at Hullhaven (v2), far downstream. Autumn up here: the broadleaf canopy has turned copper, amber, ochre and gold,
with dark evergreens on the plateau's poorer ground. The Edge runs the whole loop top to bottom down the EAST side of
the picture: the plateau (high) on the west and in the middle, the valley (low) on the east.

## Who is there
Almost nobody. Long before the colony, a people we know only as **the Old Ones** lived on the plateau: they cut a stone
stair down the Edge beside the great fall, built a shrine on its top, carried water to their field terraces in a stone
aqueduct, and left. Their stonework stands, grown over. The colony's only mark is a small stream gauge on the lip of the
Great Fall, its beacon still blinking (the set's one live light). One person stayed: a **hermit** keeps a lone stone-and-timber
hut with a turf roof on the Tarn's north shore -- a thin line of chimney smoke, a fenced kitchen garden, a woodpile, a path
to the water. Otherwise small, quiet life only: a herd of deer and tapirs grazes the Old Ones' terraces (an open autumn
meadow now), egrets wade the Lower River's gravel bars.

## What happened
1. **The Old Ones' waterworks.** They took water from the Upper River at a stone weir (the **intake**) and led it along
   the plateau in a cut channel, across the **Ravine** on a tall arched **aqueduct**, to their **terraces** on a spur of
   the plateau above the Edge.
2. **The Stair and the Shrine.** Beside the Great Fall they cut a stairway down the cliff face, with a shrine of three
   towers at its top and a gatehouse at its foot in the valley. The towers are roofless now, a tree in each.
3. **They left; the forest came back** over everything but the stone, the water and the open terraces.

## Terrain logic (high and low ground, flows)
- **The Edge:** one long, TALL cliff (a broad band of grey-gold rock face, lit at its lip, dark at its foot; big talus
  fans and fallen blocks below it; its shadow lying on the valley floor -- the light is from the upper left), wavy, running
  the whole loop down the east side; it bulges east under the terraces' spur and is notched where the Great Fall has cut
  it back. The drop from the plateau to the valley is the biggest thing in the picture.
- **The mountains:** the **West Ridge**, a rocky ridgeline with a row of bare peaks, runs the whole loop along the
  plateau's west side; the **Crown**, the highest peaks (five bare rock summits), rises on the Edge's lip just south of the
  Great Fall. Between the West Ridge and the Edge lies the plateau's trough, where the Upper River runs.
- **High ground:** the plateau, west of the Edge: rolling, drier, mixed autumn broadleaf and dark evergreens, rising to
  the West Ridge and the Crown.
- **Low ground:** the valley, east of the Edge: broad, wetter, the tallest and most golden broadleaf canopy.
- **Flows (all downhill, one river system):** the **Upper River** rises in **the Tarn**, a highland lake ringed with
  golden larches in the lower half of the loop, flows south out of it, through the loop's seam, and meanders down the
  WEST of the plateau; then it swings east and plunges over the Edge as **the Great Fall** into a round plunge pool
  (mist, white water) and joins the **Lower River**, which runs down the valley the whole loop (gravel bars, one
  **oxbow lake** it left behind). A **brook** rising in springs on the plateau runs east down its own steep **Ravine**
  and drops off the Edge as **the Twin Falls** (two ribbons) into the Lower River. Every waterfall is exactly where
  water reaches the Edge; nowhere else does water fall.

## Key features and how they connect
1. **The Edge, the West Ridge and the Crown** -- the escarpment, the spine of the place, and the mountains above it.
2. **The Great Fall** -- the Upper River over the Edge, plunge pool, mist; the colony's gauge and its beacon on the lip.
3. **The Stair and the Shrine** -- the Old Ones' stair down the cliff beside the fall, shrine towers on top, gatehouse
   at the foot.
4. **The intake, the aqueduct and the Ravine** -- the weir on the Upper River, the channel, the arches over the Ravine,
   the brook below them running to **the Twin Falls**.
5. **The Terraces** -- the curved field terraces on the plateau spur above the Edge, an open autumn meadow: the herd's ground.
6. **The Tarn and the valley** -- the larch-ringed lake where the Upper River rises; the Lower River in the valley
   with its gravel bars and the oxbow lake.

## Palette and mood
(Revised 2026-11-30 after the user's style note -- the first paintings drifted "more paintier" than the approved Port
Halvard (Frost v2) and Forge City (Ember v2) -- and the mood note: "abandoned but not too abandoned, small life living
there, nature taking over, more quiet life".)
Muted, worn late autumn: rust, dull ochre, olive and dull-gold crowns with dark green-black evergreens; dark slate-teal
water, white only where it falls; grey and brown-grey stone. Overcast-bright light from the upper left, dark to medium
values, deep shadows. A quiet, half-wild place where nature is taking the Old Ones' stone back: moss, roots and saplings
in every crack, fallen blocks; small quiet life only (the hermit's hut and its smoke, the herd, the egrets), nothing
busy, nothing new. Rendered like the anchors: crisp pixel art, hard pixel edges, a limited palette, gritty micro-detail.
No pink, magenta or purple; the reds are dull rust, not crimson.

## Props and moving things
- Everything the story names (the Edge and its talus, the West Ridge, the Crown, the falls and pools, the stair, shrine and gatehouse, the intake,
  channel, aqueduct and Ravine, the terraces, the Tarn, the rivers and the oxbow) is PAINTED INTO the ground and covered
  by keep-out discs: no wildfire, launch site, herd animal or anything moving stands on or passes over it.
- **Wildfires** (autumn forest fires) and **launch sites** stand only in the unbroken forest of the plateau and the
  valley, clear of every disc; the **herd** grazes and walks only on the terraces' meadow.
- Live: the gauge's blinking beacon on the Great Fall's lip, and the alive pass (src~/story_sketch/alive.py verdant1): the Great Fall's
  water running down its face and its spray drifting up from the foot, the Old Ones' channel spilling over the Edge into the Lower
  River (foam and a little spray), autumn leaves drifting down onto the Lower River from its gold banks, sun glints on the Tarn's
  open water, the hermit's chimney smoke by the Tarn, and two live flocks of egrets (VerdantBirds.cs) wading at the Lower River's gravel bars and flying the valley below
  the Edge, never near the falls, the stair and shrine, the Crown, the terraces, the intake or the hut.
- The flight lane (the middle third) runs over the plateau's forest, the Ravine, the terraces' west end and the Tarn's
  shore: calm ground; the Edge and the falls sit in the east third.

## What is NOT there
No repeated stream / waterfall / ruined-tower motif, no waterfall that is not on the Edge, no stream that starts or ends
in nothing, no aqueduct stub, no scattered towers (the Old Ones' stone is only at the intake, the aqueduct, the terraces
and the stair), no crashed starship, no karst, no outposts, nothing random.

## As installed (2026-11-30)
- Painted by Codex in four overlapping sections (prompts/) over plan.png. TRY 1 was rejected before review: the Edge read as a
  narrow stone wall, the valley as farm fields, the Crown as pyramids, and the painter invented a second terraces-and-shrine,
  a lake in an evergreen stand and a waterfall in the Lower River. The plan was then redrawn on the approved v2 layout (the Edge
  as a broad face shading from the lit lip to the dark foot, ribbed by gullies, a wider talus apron and cast shadow; the Crown as
  one faceted massif; the valley and the evergreen stands drawn as tree crowns) and all four sections repainted (TRY 2).
- One local repair (patches/patch_575_3030.png, no repaint): an unplanned thin waterfall on the Edge beside the Tarn, covered
  with the same cliff 245 rows up.
- Known departures from the sketch, as painted: the Ravine and the Twin Falls came out as the aqueduct's channel running on
  across the Edge and spilling into the Lower River (the alive pass makes that spill live); the plunge pool came out as a round
  mossy stone platform beside the fall, the fall dropping into its spray at the cliff foot.
- Graded to Verdant's lane numbers with the shot line's knee (grade_result.json); 319 keep-out discs (318 cover + the
  terraces' beasts disc), water share .18; StartV[1] .902. The old r1 tile and its overlays are in backdrop_v1_r1_old~.

## Restyle (2026-11-30): TRY 3, pixel-finished -- what is installed now
- The user chose "repaint with the style anchors + the pixel finish" over finishing TRY 2 ("the pixel finish is so much better").
  The method, now the one for every story backdrop: (1) Codex repaints all four sections with reference image 2 = crops of the
  approved anchors (style_anchor.jpg: Port Halvard 0,1600-448,2272 and 0,3250-448,3922; Forge City 0,2400-448,3072 and
  448,400-896,1072) as the RENDERING reference only, the muted palette and the mood above (prompts/; paint.py's ref2 and
  style_text); (2) src~/story_sketch/pixel_finish.py verdant (muting to the anchors' values, sharpen, palette quantize to 72
  k-means colours from palettes/verdant.png plus a pinned cool-grey ramp for foam, spray and smoke, Bayer dither, despeckle);
  (3) install.py verdant1 (the shot line's knee). grade_result.json holds the numbers (painted med .208, chroma .115;
  finished 78 colours). style_compare.py draws the result beside the anchors at in-game scale.
- The hermit's hut (layout item 15) was added to the plan for this repaint; it sits on the Tarn's north shore at about (276, 2975).
- Local repairs (patches/): an unplanned waterfall on the Edge beside the Tarn, covered with the same cliff 290 rows lower
  (patch_535_3400), and the Lower River's water cross-faded over 130 rows below the section 0/1 join at row 2884, where the cliff's
  shadow on the water ended in a hard edge (patch_660_2884).
- Seam vetting (2026-11-30): every join and the wrap checked in strips (cuts at both ends of each overlap). Section 3 had been painted
  with its neighbours' bands pasted in at both ends, and its new middle did not line up with either band: at row 898 (s2 band) and
  row 1550 (s0 band) the Edge's cliff wall, the stair, the terraces, the river bank and the cliff's shadow on the Lower River jumped
  sideways in a hard horizontal cut. Both are repainted as bridges (prompts/bridge_898.md, bridge_1550.md: the finished art around the
  cut with a 112-row strip masked out, the painter filling the strip so everything runs on through it), joined back on
  minimum-difference seams with the stitch's multi-band blend, their strip edges eased in tone (patch_0_668, patch_0_1320; the old
  one-row patch_0_1549 is inside the second and was dropped; both are now folded into patch_0_560 below). The aqueduct's two spouts
  at rows 764-800 are kept as painted.

## Natural forms (2026-11-30): the terraces redrawn from a target to contours
The geometry audit (user approved the repaint): the Terraces' five walls were even concentric arcs and the meadow a perfect circle -- the
sketch's geometry painted literally. In the plan (sketch.py) the meadow's edge now wanders where the forest takes it back, and the walls
follow the spur's contours: they bulge where the spur noses out and pull in at its gullies, the steps are uneven, every wall is broken where
it slumped and tapers into the slope at its ends (a deterministic sum of sines per wall: no noise, no random). Reference named to the
painter: the abandoned dry-stone terraces at Pisac and the old terraced hillsides of Liguria.
- One local repaint (prompts/geometry_terraces.md): the finished art of rows 560-1904 as image 1, the new plan as image 2, only the
  terraces and the meadow's edge repainted; joined back by src~/story_sketch/geometry_compose.py only inside the changed features'
  mask (old and new outlines, dilated 14 px; the aqueduct, the channel, the Edge, its stair road and the river cut out), colour-matched on
  the untouched part, feathered (patch_0_560, opaque: the two bridge strips are inside it). Then pixel_finish.py verdant and the tile's
  install as before.
- The class map and the placement data follow the new plan: 319 keep-out discs (318 cover + the beasts disc), mask.txt rebuilt;
  every egret roost still on plan water. Worst disc: mean luminance .308 (<= .34), p90 .541 (<= .60).
- As painted in TRY 3: the Upper River's channel ends at the gauge house and drops into a round stone cistern (the plunge pool)
  on the Edge's lip, which spouts into the Lower River; the Old Ones' channel crosses the Edge on the aqueduct and spills into
  the Lower River in two spouts (no separate Ravine or Twin Falls, as in TRY 2). The alive pass, the beacon (530, 1940) and the
  egret roosts were re-anchored to this painting (a third roost on the gravel bar at (758, 3305) keeps the southern flock's hops short:
  VerdantBirdsTest wants every bird to fly at least three times in ten minutes).
- 320 keep-out discs (319 cover, the hut among them, + the terraces' beasts disc). The superseded TRY 2 notes above stay as history.

## Natural forms, second pass (2026-11-30): the Tarn and the Edge's ledges
The leftovers of the geometry audit (user approved): the Tarn was still a perfect oval in an even larch ring and an even ring of
boulders, and the Edge's talus fans (ovals half under the face) were painted as round flat ledges bitten out of the cliff (rows ~3940,
90-250, 370-460, 500-630).
- The Tarn is a glacial cirque tarn: a broad head under the West Ridge's scree, a shore wandering in coves and points, boulders piled on
  the scree shore and sparse on the sheltered east shore, a rock bar at the south outlet; the larches thick in places, thin in others
  (sketch.py TARN / TARN_RING, a deterministic jag of sines). Reference: the cirque tarns of the Tatras and of Lochnagar. The hermit's
  hut, its garden, smoke and path are unchanged (cut out of the repaint).
- The talus fans are cones: narrow in a gully at the cliff's foot, spreading downslope in a lobed, one-sided toe (sketch.py cone()); the
  painted ledges are repainted as a ragged scarp with talus cones. Reference: the Dolomites' scree cones, the Peak District's edges.
- Two local repaints (prompts/geometry_tarn.md, prompts/geometry_scarp.md), joined by src~/story_sketch/geometry_compose2.py as alpha
  PATCHES (patch_40_2600, patch_520_3700: alpha = the feathered edit mask, so they compose with the other patches in any order).
- Class map, mask.txt and keep-outs rebuilt: 323 discs (322 cover + the beasts disc). Worst disc: mean luminance .306, p90 .541.

## Placements (2026-11-30): every placed thing and its story reason
The user's rule: props are placed in a sensible, story-driven way, never thrown down. Clustered where the story puts life, quiet ground left empty, no filler, no even scatter. Drawn by src~/story_sketch/placement_map.py verdant1 (it refuses a site without a reason).

| prop | site (tile texels) | story reason |
|---|---|---|
| wildfires and elite launch sites | the free ground (outside every keep-out disc) | only the unbroken autumn forest of the plateau and the valley (the free ground): fires take the dry canopy, the invaders dig their hatches and pods in under it; never on the Old Ones' stone, the water, the hut or the terraces |
| the deer and tapirs | the beasts disc | the Old Ones' terraces: the one open meadow on the plateau, their grazing |
| egret flock 1 | (762, 618), (746, 1238) | egrets (4): the Lower River's gravel bars below the Edge, the only shallow wading water in the valley |
| egret flock 2 | (756, 2480), (758, 3305), (704, 3648) | egrets (3): the gravel bars further down the Lower River and the oxbow's bar; a middle bar keeps their hops short |
| beacon | (530, 1940) | the colony stream gauge's beacon on the Great Fall's lip (the set's one live light) |
| flow | (574, 1975) | the Great Fall: the Upper River pouring off the channel ledge into the cistern |
| mist | (640, 1985) | its steam rising over the cistern |
| flow | (688, 2032) | the cistern's outlet spouting into the Lower River |
| flow | (686, 764) | the Old Ones' channel spilling over the Edge (north spout) |
| flow | (686, 800) | the Old Ones' channel spilling over the Edge (south spout) |
| mist | (714, 784) | spray where the two spouts hit the river |
| smoke | (275, 2931) | the hermit's chimney: the one lived-in place, on the Tarn's north shore |
| leaves | (748, 380) | leaves falling where the valley's tallest gold canopy overhangs the river (north stretch) |
| leaves | (760, 2650) | leaves falling where the gold canopy overhangs the river (south stretch) |
| glints | (240, 3090) | sun glints on the Tarn's open water, the plateau's one big still water |
| ground cannons only (gun discs, 28) | the forest on the Edge's lip (516,114 / 288,474 / 474,486 / 462,1506 / 516,1848 / 492,3510 / 456,3888) | the invaders' batteries dug in under the canopy where the plateau looks down over the valley; clear of the aqueduct's arches and the stair |
| ground cannons only | the Upper River's banks (408,138 / 180,1710 / 204,1938 / 522,2280 / 354,3732 / 276,4044) | the forest edge along the river's banks, guns covering its open water |
| ground cannons only | south of the Old Ones' channel (330,858) | the wood between the aqueduct and the terraces, off the stone |
| ground cannons only | the terraces' forest rims (432,828 / 246,1164 / 264,1404 / 558,1332) | the wood ringing the open meadow; the meadow itself is the herd's |
| ground cannons only | behind the colony's stream gauge (414,1980) | the gauge house's old cleared track, overgrown; clear of the beacon and the fall |
| ground cannons only | the saddle between the West Ridge and the Crown (408,2304 / 264,2460 / 294,2676 / 186,2742) | the one wooded pass west of the peaks |
| ground cannons only | the Crown's south foot (552,2808) | the wood where the peaks come down to the plateau |
| ground cannons only | the Tarn's eastern larches (432,2844 / 522,3186 / 414,3264 / 336,3486) | the wood between the lake and the Edge, east of the hermit's hut and clear of its smoke and the glints |

Audit (2026-11-30): two of the four leaf-fall sites were dropped (they were spaced evenly down the river, filler); the two kept are where the gold canopy overhangs the water. The egrets' third roost (758, 3305) is a real gravel bar between the other two. Everything else had its reason.

## Canopy repaint (2026-12-01): readable tree crowns
The user, after a playtest: the Autumn Canopy, like the Swamp Delta, "feels too much like a painting and low rez with the trees ... the trees are
all just stuck? or all the same?". Repainted by the method approved on the Swamp Delta (see backdrop_story_v2~/story.md, Canopy repaint):
four sequential Codex sections over the CURRENT art (layout kept), the plan, the anchors' crops (rendering only) and crops of the Swallowed
City (the same planet's crowns); prompts/canopy_s0..s3.md; scripts ../canopy_repaint~/.
- Individual crowns: autumn broadleaf (each crown one dull rust, ochre, olive or gold, neighbours different), small dark star-shaped conifers in
  groups on the plateau and the ridges, golden larches round the Tarn, a few grey snags; each lit upper-left with a cast shadow down-right; leaf
  litter, moss and rock showing in the gaps. The Edge, the West Ridge, the Crown and the Old Ones' stonework re-rendered as crisp faceted rock.
- The painter kept image 1's diagonal hatching on the rivers: calmed before the finish (build_map.calm_water: the plan's water where the
  painting shows teal water, white water excluded, smoothed at sigma 2.4 inside the mask) -- the finish's dither gives it its grain back.
- Seam-cut joins (wrap included), pixel_finish verdant (the Highland's palette) via finish2.py (no grey ramp on leaves), install.py's knee.
  Nothing moved: class map, mask, 323 keep-outs, guns.json, the herd, the egret roosts (still on the gravel bars) and every live overlay
  site (the beacon on the gauge, the falls' flows and mists, the spouts, the hermit's chimney, the leaves, the Tarn's glints) checked on the
  new art. Worst disc mean luminance .288 (<= .34), p90 .541.

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Verdant 1`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 3 / 2, 3.69, after 3 / 2, 3.63. Held by PlacementSenseTest.
