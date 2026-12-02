# Frost v1 (wild): Frozen Ocean, "The Long Lead"

(Replaces the 448 x 896 tile repeated across and down: generic broken ice plus stamped research huts, a runway, a fish camp,
an icebreaker and a tanker. Becomes one 896 x 4096 loop, as Frost v2 did. Story and sketch v1, APPROVED 2026-11-30 ("love all of those scetches lets get it build please"); built.)

## The place
Far out on the frozen sea in midwinter. No coast is in view. The ship has come down somewhere on the pack.

## Natural logic
- **Wind:** a steady offshore wind from the WEST. The coast lies off the loop to the west.
- **Current:** it runs NORTH beneath the ice.
- **The old pack (west):** held against the unseen coast. Big floes are welded together by refrozen cracks, and low, rounded ridges are left over from old storms.
- **The drifting pack (east):** the wind is pushing it away.
- **The Long Lead:** where the two packs part, a lead has opened along the whole loop. It is a flaw lead.
  - Its middle third is young and black, steaming, with brash ice along its edges.
  - Its two ends are older, skinned over with dark-grey nilas, and each has one fresh crack down it.
  - Side leads branch off to the east. They are wide where they leave the lead, zigzag along floe edges and pinch out in the pack.
- **Floes are sized by how they broke:**
  - By the lead edge, the shear broke the ice small and angular.
  - Out east, the ice split into big floes along old weaknesses, and the water between them widens to the east.
- **Snow is aligned to the wind:** sastrugi run west to east, and every ridge and hummock has a drift tail on its east side.

## Flow, in flight order
1. The old nilas end of the lead, with seals' breathing holes.
2. The Old Floe on the west.
3. The lead opens up.
4. The polynya.
5. The young lead narrows again.
6. The Great Ridge, cut by the lead.
7. The berg and its wake.
8. Back into the nilas, where the loop closes.

## Key natural features
1. **The Long Lead and the polynya.** The flight lane. The polynya is the lead's widest point and stays open all winter.
2. **The Great Ridge.** A pressure ridge built by the last storm, then cut by the lead. Its east half has ridden about 260 px north on the current since, so the offset records the drift.
3. **The Old Floe.** A multi-year floe, thick and hummocky. Last summer's melt ponds are frozen blue on it.
4. **The berg.** A tabular iceberg frozen into the pack.
   - Its keel rides the deep current, faster than the wind-driven surface ice.
   - That ploughs a rubble bow-wave up on its north face.
   - It leaves a wake of open water and brash behind it to the south.

## The one human trace
A survey drift beacon left on the Old Floe: one tilted orange mast, half drifted over. Its light still blinks. Survey teams
pick multi-year floes because they last.

## Mood
Vast, blue-grey and white, wind-driven, quiet. Frost's own palette: navy-black water, blue-grey ice, white snow. No aurora tint.

## Placement (prop | site | reason)
| prop | site | reason |
|---|---|---|
| whales, orcas, narwhals (dealt) | the young open lead, the polynya and the berg's wake ONLY | These are the only open water. The polynya is their winter refuge. They are never dealt in the nilas or under the pack. |
| seals (designed decal) | breathing holes in the old nilas north of the lead and at the south end (2 sites) | Seals keep breathing holes in thin new ice beside open water. |
| bears (designed decal) | the west end of the Great Ridge, where it meets the lead | Bears hunt the seals' holes along the lead and travel the ridge. |
| elite launch sites | the Old Floe (2) and one big welded floe of the old pack | Only multi-year and old pack ice is thick and flat enough. Never on the small sheared floes or the nilas. |
| dealt pieces / landmarks (zones) | two areas of welded old-pack floes on the west | The only ice that bears weight. They are kept off the ridges, the drift tails and the whole drifting pack. |
| birds (alive) | over the polynya and over the berg's wake | Open water is the only feeding in the loop. |
| drift beacon (painted) | the Old Floe | Explained above under the human trace. |

Left empty on purpose: the whole drifting pack east of the lead, the nilas stretches (except the seal holes) and the berg itself.

## Alive pass
- Drifting snow streaming west to east over the ice.
- The open lead's water slowly shimmering, with brash creeping north on the current.
- Frost smoke (sea smoke) rising off the polynya.
- The beacon blinking.
- Seals bobbing at their holes, and the bear walking the ridge.
- Fulmars and ivory gulls over the polynya.
- Whales, orcas and narwhals surfacing in the lead.

## Engine and process notes
- Convert v1 to a two-column 896 x 4096 loop (FrostTuning.VariantTileZoom[1] = TileZoom), as b27b1dc1 did for v2.
- Rebuild mask.txt from the plan. Replace sites/layout.json: drop research, fishcamp, icebreaker, runway and tanker; keep only seals x2 and bears x1.


## As built (2026-11-30): alive overlays and cannon ground
Painted by Codex section by section against the plan (Art/Worlds/src~/wild_sea/paint_wild.py; style anchors Port Halvard + Forge City, same-planet references cut from the world's approved siblings), stitched and seam-vetted (wild_stitch.py), literal plan marks removed (wild_fixes.py), pixel-finished with the world's shared palette (wild_finish.py), installed with wild_install.py; the alive pass is wild_alive.py (every overlay has a keep-out disc; movers never touch them). Masks: W = the open lead, polynya and wake (v1 only), O = the cannon plots on old ice / plateau, B = under the alive discs, C = the rest (Frost cannons: on = Clearing, alt = Land). No human props are dealt on a wild set.

| alive overlay | site (tile texels) | reason |
|---|---|---|
| seals hauled out by their breathing holes in the north nilas | (451, 262) | Seals keep their breathing holes in thin ice next to open water; they haul out round them. |
| a lone bear stalking the seal holes | (510, 336) | Bears hunt seal holes along the lead and travel the ridges. |
| sea smoke steaming off the open lead, drawn east on the west wind | (560, 1150) | Open water is far warmer than the air: sea smoke steams off it and the west wind draws it east. Brash rides the northbound current along the edges. |
| sea smoke steaming off the open lead, drawn east on the west wind | (524, 2320) | Open water is far warmer than the air: sea smoke steams off it and the west wind draws it east. Brash rides the northbound current along the edges. |
| sea smoke steaming off the polynya, drawn east on the west wind | (610, 1730) | The polynya is the widest open water: it steams hardest, feeds the birds, and the walrus haul out on its floe edge. |
| ivory gulls and fulmars working the polynya | (640, 1700) | The polynya is the widest open water: it steams hardest, feeds the birds, and the walrus haul out on its floe edge. |
| walrus hauled out on the floe edge by the polynya | (712, 1890) | The polynya is the widest open water: it steams hardest, feeds the birds, and the walrus haul out on its floe edge. |
| brash ice drifting north along the lead edge | (518, 1450) | Open water is far warmer than the air: sea smoke steams off it and the west wind draws it east. Brash rides the northbound current along the edges. |
| brash ice drifting north along the lead edge | (548, 2050) | Open water is far warmer than the air: sea smoke steams off it and the west wind draws it east. Brash rides the northbound current along the edges. |
| spindrift streaming east off an old ridge | (150, 2620) | Spindrift streams east off the ridges and over the pack on the west wind. |
| spindrift off the Great Ridge | (230, 3010) | Spindrift streams east off the ridges and over the pack on the west wind. |
| spindrift over the drifting pack | (770, 760) | Spindrift streams east off the ridges and over the pack on the west wind. |
| a sow and two cubs on the Great Ridge by the lead | (364, 3046) | Bears travel the ridges and hunt the seal holes by the lead; the ridge gives the cubs a lee. |
| seals hauled out by their breathing holes in the south nilas | (417, 3160) | Seals keep their breathing holes in thin ice next to open water; they haul out round them. |
| sea smoke steaming off the berg's wake, drawn east on the west wind | (736, 3700) | The berg's keel ploughs open water behind it: the wake steams, carries brash south and feeds fulmars. |
| brash trailing south in the berg's wake | (716, 3740) | The berg's keel ploughs open water behind it: the wake steams, carries brash south and feeds fulmars. |
| fulmars over the berg's wake | (740, 3700) | The berg's keel ploughs open water behind it: the wake steams, carries brash south and feeds fulmars. |

Texture budget (Frost 13 MB, the largest variant set counts): the overlays sheet is RGBA32, so the sea smoke loops on 4 frames (250 ms), the brash on 4 (350 ms) and the spindrift on 4 (250 ms); the two lead smokes, the two lead brash streams and the three spindrift streams share one set of frames each (identical cells packed once); the polynya steams from one site. The sheet is dimmed to an alpha-weighted luminance of .62 (drawn ungraded, under the .66 atlas ceiling).

| cannon ground (Backdrop3/v1/guns.json, from guns.py) | disc (x, y, r) | reason |
|---|---|---|
| oldpack | (372, 54, r 44) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| driftpack | (630, 258, r 44) | the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas) |
| oldpack | (216, 456, r 44) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| driftpack | (540, 552, r 44) | the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas) |
| oldpack | (318, 654, r 44) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| oldfloe | (282, 936, r 40) | the Old Floe: multi-year ice metres thick, flat between its frozen melt ponds -- the thickest ice in the loop |
| driftpack | (600, 888, r 44) | the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas) |
| oldpack | (408, 1224, r 44) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| driftpack | (702, 1356, r 44) | the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas) |
| oldpack | (222, 1674, r 54) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| oldpack | (426, 1752, r 44) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| driftpack | (678, 1998, r 44) | the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas) |
| oldpack | (240, 2034, r 44) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| oldpack | (378, 2310, r 50) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| driftpack | (666, 2466, r 44) | the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas) |
| oldpack | (264, 2622, r 44) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| driftpack | (564, 2808, r 44) | the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas) |
| oldpack | (324, 2988, r 42) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| driftpack | (582, 3186, r 44) | the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas) |
| oldpack | (312, 3444, r 44) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| oldpack | (210, 3438, r 50) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| driftpack | (606, 3702, r 44) | the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas) |
| oldpack | (234, 3852, r 44) | the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges |
| driftpack | (522, 3990, r 44) | the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas) |

Written and checked with `story_sketch/gun_ground.py write / check / replay Frost 1`: every disc on firm ice (mask O/B, else C), off the water and clear of every alive keep-out; the replay places >= 3 cannons on every low pass (>= 2 seen in view while it is hostile) at every travel offset.

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Frost 1`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). The old and drifting pack discs zigzagged in two straight columns down either side of the lead; they now stand off those columns on each pack's own floes, beside the storm ridges and the Old Floe's melt ponds, and none touches an alive overlay's box or keep-out (gun_ground.py now holds Frost's overlays as hard keep-outs). Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 3 / 2, 3.68, after 3 / 2, 3.67. Held by PlacementSenseTest.
