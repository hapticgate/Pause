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
The stilt folk of **Hullhaven**: the descendants of the colony ship's crew, who stayed in the delta when everyone else
went upriver to found the capital. Fishers and rice growers. A small, lived-in place: plank walkways, moored dugouts,
fish-drying racks, rice paddies on the levee, a buffalo herd on the commons. Nothing about it is abandoned; it is just
quiet in the midday heat. Outside the town and its fishing camp there are no people: just swamp.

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
Verdant's own, lit and lush (day-side value p90 about .5): emerald and deep green mangrove, lime-gold reeds and rice,
jade-teal river (darker in the deep West Arm, paler and silty in the East Arm), tea-dark backswamp water, pale sand on
the splay, grey limestone, rust on the hull, weathered timber on the stilts. Hot, still midday, a little haze, very quiet.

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
  the beacon at texel (251, 437); the tile is installed unrolled and VerdantTuning.StartV[2] = .735 opens the run over the Narrows and the head.

## What is NOT there
No repeated islet / stilt-platform motif, no stilt platform outside Hullhaven and the fishing camp, no boardwalk that
leads nowhere, no channel that starts or ends in nothing, no scattered random ponds, no second crash, no noise.
