# Tide v1 (wild): Open Sea, "The Hollin Bank"

(Replaces the current loop: noisy diagonal foam blotches and jade reef patches as generator texture, with rigs, a container
ship, fish farms, sea stacks, a lighthouse, docks and turbines stamped over it. Story and sketch v1, APPROVED 2026-11-30 ("love all of those scetches lets get it build please"); built.)

## The place
Open sea over the edge of a continental shelf. No land in view.

## Natural logic
- **Swell:** ONE long swell rolls in from the south-south-west. Its crests are about 93 px apart in deep water, all parallel.
  - Over the shelf the crests slow and lag. They bend back and crowd together.
  - They wrap round the Hollin Bank and re-form as arcs in the reef's lee.
- **Foam:** only where the swell breaks: on the reef and on the Sandbank, on their swell-facing (south) faces, in sets. No foam anywhere else.
- **Depth:** four depths, each with its own colour.
  - The shelf on the west: jade, with sand in the shallows.
  - The drop-off band.
  - The deep on the east: green-black, empty and regular.
- **Current:** a slope current runs NORTH along the shelf edge.
  - Its seam with the shelf water is a wavering line of foam, weed and slick.
  - Where it swings round the bank tip it stands up in a tide rip of short, steep chop.
- **The canyon:** an old river canyon notches the shelf edge. Deep water wells up at its head.

## Flow, in flight order
1. The canyon, with seabirds over its head.
2. The shelf narrows, and the Hollin Bank reaches out east.
3. The reef breaks.
4. The lagoon and the buoy.
5. The tide rip.
6. The long current seam.
7. The Sandbank breaking on the shelf.
8. Back to the canyon, where the loop closes.

## Key natural features
1. **The shelf edge and the current seam.**
2. **The Hollin Bank and its reef.** The one big break, with a calm lagoon and kelp in its lee.
3. **The tide rip.**
4. **The Sandbank.** Sand waves on its back, breakers on its south face.
5. **The canyon.**

## The one human trace
A black-and-red isolated-danger buoy on the reef: two black balls, and a white light flashing in groups of two. It marks the
only hazard in the loop.

## The gun stacks (added 2026-12-01)
The loop is open sea except for the Sandbank, so a low pass had nowhere to stand its cannons. A broken line of lone sea stacks now
breaks the surface along the shelf, west of the current seam: fifteen pinnacles of the old headland that drowned when the sea rose.
Some stand on the inshore shelf and some on the lip of the shelf break. Each has a ragged ring of surf, heaviest on its swell side.
An old war-time gun emplacement was cast on each flat top: a cracked concrete pad with an empty round gun pit, rust-stained and
streaked by birds. The buoy is still the one working human trace. The emplacements are long-abandoned relics, and the low pass's
cannons stand in their pits. Each stack's flat top is mask C, and each stack has a 'rock' keep-out, so nothing dealt lands on it.
There are fifteen stacks because six could not give the 2+ cannons per pass and the opening of 2 s or less at every travel offset
(story_sketch/gun_ground.py replay). The Sandbank's dry crest carries the other three cannon discs.

## Mood
Big, open and quiet. The swell rolls under the ship. Tide's own green-black sea and jade shallows, with white only where waves break.

## Placement (prop | site | reason)
| prop | site | reason |
|---|---|---|
| whales (dealt) | deep water along the shelf break, from the canyon north (zone) | Upwelling at the canyon and the shelf break brings the krill. Never over the shelf or in foam. |
| mantas (dealt) | the seam water south of the bank (zone) | Plankton gathers in the convergence at the seam, and mantas feed on it. |
| elite launch sites (floating) | the lee of the reef (north of the lagoon), the lee of the Sandbank (north of it), and the calm water north of the bank's base | Only where the bank breaks the swell is the water calm enough. Never in the deep or on the breakers. |
| dealt pieces (zones) | two patches of quiet mid-depth shelf water, away from the bank and the Sandbank | Anchored things sit on the shallow shelf, not in the deep or the surf. |
| seabirds, gannets (alive) | over the canyon head (2 flocks) and over the tide rip | Upwelling and rips push bait fish to the surface. |
| seals hauled out (alive) | the dry crest of the Sandbank | The only sand above water in the loop. |
| isolated-danger buoy (painted) | on the reef | It marks the hazard. |

Left empty on purpose: the open deep (the flight lane) and most of the shelf.

## Alive pass
- Swell crests rolling north-north-east across the whole loop.
- Breakers peeling along the reef and the Sandbank in sets, about every 8 s.
- Foam and weed creeping north along the seam, and the rip's chop flickering.
- The buoy flashing (Fl(2)).
- Gannets diving at the canyon and the rip, seals on the Sandbank, and whales and mantas surfacing in their zones.
- Today's overlays (rig lamps, farm lights) all go. That frees overlay texture.


## As built (2026-11-30): alive overlays and cannon ground
Painted by Codex section by section against the plan (Art/Worlds/src~/wild_sea/paint_wild.py; style anchors Port Halvard + Forge City, same-planet references cut from the world's approved siblings), stitched and seam-vetted (wild_stitch.py), literal plan marks removed (wild_fixes.py), pixel-finished with the world's shared palette (wild_finish.py), installed with wild_install.py; the alive pass is wild_alive.py (every overlay has a keep-out disc; movers never touch them). Masks: water (W) everywhere except the gun stacks' flat tops and the Sandbank's dry crest (C). Cannons stand only on the guns.json discs (see "The gun stacks"); the pinned pieces are the baked overlays. No human props are dealt on a wild set.

| alive overlay | site (tile texels) | reason |
|---|---|---|
| breakers peeling along the reef crest | (470, 2052) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| breakers peeling along the reef crest | (545, 2008) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| breakers peeling along the reef crest | (615, 1962) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| the isolated-danger buoy's white flash | (570, 1945) | The buoy marks the reef (the one human trace); foam and weed ride the current seam north. |
| terns working the reef's break | (474, 1994) | Terns work the reef's break, where the surf stuns bait fish. |
| the tide rip off the bank's tip | (715, 1790) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| foam and weed riding the current seam north | (392, 600) | The buoy marks the reef (the one human trace); foam and weed ride the current seam north. |
| foam and weed riding the current seam north | (396, 1300) | The buoy marks the reef (the one human trace); foam and weed ride the current seam north. |
| foam and weed riding the current seam north | (391, 2700) | The buoy marks the reef (the one human trace); foam and weed ride the current seam north. |
| foam and weed riding the current seam north | (397, 3420) | The buoy marks the reef (the one human trace); foam and weed ride the current seam north. |
| gannets plunge-diving on the bait ball over the canyon head | (240, 800) | Upwelling at the canyon head and the rip pushes bait fish to the surface: the gannets dive there. |
| gannets plunge-diving on the bait ball over the canyon head | (290, 770) | Upwelling at the canyon head and the rip pushes bait fish to the surface: the gannets dive there. |
| gannets plunge-diving on the bait ball over the canyon head | (330, 820) | Upwelling at the canyon head and the rip pushes bait fish to the surface: the gannets dive there. |
| gannets wheeling over the bait ball | (286, 720) | Upwelling at the canyon head and the rip pushes bait fish to the surface: the gannets dive there. |
| a gannet working the tide rip | (706, 1730) | Upwelling at the canyon head and the rip pushes bait fish to the surface: the gannets dive there. |
| surf breaking on the Sandbank's south face | (150, 3548) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| surf breaking on the Sandbank's south face | (232, 3530) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| grey seals hauled out on the Sandbank | (190, 3260) | The dry crest of the Sandbank is the only sand above water in the loop. |

| cannon ground | site | reason |
|---|---|---|
| cannon (gun stack) | (174, 12), on the inshore shelf south of the canyon head | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (222, 294), on the shelf south of the canyon head | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (174, 492), on the inshore shelf north of the canyon head | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (198, 1026), on the shelf where it narrows towards the Hollin Bank | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (324, 1152), on the lip of the shelf break where the shelf narrows | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (170, 1356), on the inshore shelf where it narrows towards the Hollin Bank | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (258, 1614), on the shelf inshore of the Hollin Bank | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (174, 1758), on the inshore shelf beside the Hollin Bank | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (170, 1932) [left empty 2026-12-01], on the inshore shelf in the lee of the Hollin Bank | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (236, 2170), on the shelf in the lee of the Hollin Bank | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (324, 2328), on the lip of the shelf break below the Hollin Bank | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (216, 2736), on the shelf inshore of the long current seam | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (270, 2884) [left empty 2026-12-01], on the lip of the shelf break by the long current seam | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (342, 3660), on the lip of the shelf break south of the Sandbank | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (gun stack) | (216, 3864), on the shelf south of the Sandbank | A lone sea stack of the drowned headland; the cannon stands in the empty gun pit of the old concrete emplacement on its flat top. |
| cannon (sand) | (270, 2904), the Sandbank's dry crest | The only sand above water in the loop; the cannon stands on it, clear of the seals' haul-out (their keep-out). |
| cannon (sand) | (204, 3162), the Sandbank's dry crest | The only sand above water in the loop; the cannon stands on it, clear of the seals' haul-out (their keep-out). |
| cannon (sand) | (150, 3174), the Sandbank's dry crest | The only sand above water in the loop; the cannon stands on it, clear of the seals' haul-out (their keep-out). |

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Tide 1`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). The gun stacks stand in a column along the shelf edge (painted: nothing moves them), so two of the 18 emplacements are left empty (marked in the table) -- old concrete pits the crews never re-armed -- and no three armed stacks line up within one view. Sixteen stay armed: the low pass's cannon density holds (mean seen 3.11 against 3.20; AltitudeLowPassTest's wreck check needs the others in reach). Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 2 / 2, 3.20, after 2 / 2, 3.11. Held by PlacementSenseTest.
