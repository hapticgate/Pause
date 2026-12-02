# Storm: the alive pass stories (2026-11-30)

One gas giant, four regions of it. Each layout is a story, and everything alive in it is placed by that story (`StormAlive.cs`, the data in `Backdrop3/v<n>/alive.json`, built by `alive_storm.py`).

## Rules for every layout

- **Same planet, same artist.** All four decks were repainted by Codex (`paint_storm.py`) with the anchors (Frost v2 Port Halvard, Ember v2 Forge City) as the only rendering reference. v2, v3 and v4 also used the finished v1 as the material reference, so they share one cloud palette, one cloud material, light from the upper left and one texture scale. They were finished through one shared palette (`finish_storm.py`, `story_sketch/palettes/storm.png`). v3 is the same palette graded darker.
- **Pure-draft sections (v3, v4 s1..s3).** With a finished neighbour band pasted into the guide, v4 s1 came back three times with a hard cut or patch blocks at the band (rejected, kept in the work folder). So v4 s1..s3 and all of v3 were painted from the draft alone (`STORM_NOBAND=1`) and joined only by `stitch_storm.py`'s min-difference seams. Every seam and wrap was vetted at 1:1 (`edges.py`: no straight cut anywhere in any tile).
- **The six painted sites** stay at their exact texels. Their pixels are pasted back from the r3 tile under the `sites.py` masks, so the baked overlays, keep-outs and the r1 placement still hold.
- **One wind** blows toward the lower right, for the whole planet. Every plume starts at its source pixel on a painted prop and trails toward the lower right. Every loop was painted that way, and each spot's measured drift is held to it (`StormAliveTest`). It is the same wind the wisps, mist, gusts and rain already use (`StormTuning.Wind = +1`).
- **Cluster where the story is.** Leave the quiet stretches empty.
- **Movers never touch props.** Every spot, nest, haunt and story prop has a keep-out disc in `GroundPlanner.KeepOut`, so nothing is placed on it. The creature haunts are also kept clear in `ClearOfPinned` and `StretchClear`, which fork bolts, debris and the aloft slide all use.
- **Lightning nests light only on `StormLightning` pulses**, so the photosensitivity limits hold.
- **Gun ground.** The altitude's ground cannons stand ONLY on each layout's gun discs (`Backdrop3/v<n>/guns.json`, written from `guns_v<n>.py` with `src~/story_sketch/gun_ground.py write`; `GunGround`, `BackdropDirector.GunGroundOnly`). The deck's people arm their own works: a gun platform rides the dense anvil banks (mask O, the only cloud thick enough to hold its lift cells; the thinner deck, mask C, only where no bank is in reach) beside each work it guards, and a few pickets hold the banks along the haulers' route between them. No disc touches a work's frame, a plume, a nest, a creature circle, the vortex or the cell, a launch strip or a quiet stretch (`gun_ground.py check`), and every low pass places at least 2 cannons and shows at least 1 (`gun_ground.py replay`, every travel offset, 1080 x 1920 and 1080 x 2400).
- **Landmarks** (gantry, turbine raft, relay dish) stand only inside their story's land zones.
- **Launch strips** are put at the story's sites. An elite's call for a kind that no story site offers within reach still gets the regular placement.

Placement maps: `placement_map.py <v> <out.png>` renders each layout as built.

## v1: The Halyard Concession (the Banded Deck)

A wind belt where the jet stream shears the deck into long slate bands running upper-left to lower-right. The bright bands are stable updraft tops; the dark lanes between them are downdrafts where gas pools. The Halyard gas concession anchored its last refinery on the widest stable band (row ~3157). Its rods platform drains the big lit tower above it (N4). A relay mast (1757) links the works to the moorings (637), where a tug waits for a skimmer that is not coming back. That skimmer is moored in a dark lane (1162), its intake still drawing gas. An old airship wreck (2401) burned out long ago and is fully dead. A gunship (top of the loop) came down recently; its rotor root still smokes.
Abandoned but not too abandoned: the flare, the tug's warm engines and the relay's lamps are the signs of life. The open deck between the moorings and the mast and the dead lane south of the works are left empty.

### Placement table

| id | item | type | site (tile texels) | reason |
|---|---|---|---|---|
| P1 | refinery flare smoke | plume | (414, 3099) | the concession still burns off its waste gas: the one plume that says someone is aboard |
| P2 | tug idle exhaust | plume | (495, 567) | the tug waits on its mooring for a skimmer that is not coming back; it keeps its engines warm |
| P3 | skimmer intake vapour | plume | (52, 1197) | the skimmer is moored in the dark lane, its intake still drawing gas, venting a thin cold vapour |
| P4 | gunship smoulder | plume | (590, 132) | the gunship came down recently; its torn rotor root still smokes |
| N1 | lightning nest | nest | (767, 866), keep-out r 60 | brightest violet canyon in the upper band: a charge cell sits where the bands converge |
| N2 | lightning nest (wraps) | nest | (880, 1365), keep-out r 40 | violet canyon on the right edge of the band, drawn across the wrap |
| N3 | lightning nest | nest | (736, 2024), keep-out r 55 | band edge cell, well clear of the mast |
| N4 | lightning nest | nest | (582, 2522), keep-out r 60 | the big lit tower above the concession: the cell the rods were built to drain |
| L1 | manta rays ride the band edge | life | (760, 2660), keep-out r 80 | rays ride the shear line between bright band and dark lane in the quiet stretch, far from the works |
| L2 | sky-jelly shoal | life | (228, 700), keep-out r 70 | jellies graze the static round the small violet cell west of the mooring (keep-out from the mooring box) |
| R1 | rain shaft | rain | (788, 2847), keep-out r 80 | under the darkest cell in the right half, downwind of the lit tower N4 |
| X1 | vortex (story-placed) | vortex | (210, 3560), keep-out r 150 | the dead dark lane south of the concession: nothing works there, the storm turns in the open |
| X2 | lightning cell (story-placed) | cell | (326, 174) | the bright tower beside the gunship's crash: the cell that brought it down |
| S1 | launch zone: refinery bay + rod silo | site | (250, 3350) | the concession's own pads beside the platform |
| S2 | launch zone: airship dock | site | (300, 1000) | beside the moorings where hulls come and go |
| Q1 | quiet: 1350-1650 | quiet | (450, 1450) | open deck between moorings and mast: no life, no props |
| Q2 | quiet: 3700-3950 | quiet | (600, 3900) | the dead lane: only the vortex |

### As built (alive.json)

The texels the game uses (the concept coordinates above were moved where a keep-out or a painted site asked for it).

| piece | kind | texel |
|---|---|---|
| spot 0 | smoke | source (415, 3100), keep-out (443, 3131) r44 |
| spot 1 | exhaust | source (502, 591), keep-out (530, 619) r30 |
| spot 2 | vapour | source (50, 1190), keep-out (78, 1211) r30 |
| spot 3 | smolder | source (692, 94), keep-out (734, 124) r46 |
| spot 4 | rain | source (788, 2847), keep-out (789, 2848) r103 |
| nest 0 | lightning nest | (765, 864) r60 |
| nest 1 | lightning nest | (880, 1363) r40 |
| nest 2 | lightning nest | (734, 2020) r55 |
| nest 3 | lightning nest | (580, 2525) r60 |
| circle | 3 rays | (760, 2660) r38 |
| circle | 4 jelly | (228, 700) r30 |
| story prop | vortex | (210, 3560) |
| story prop | cell | (326, 174) |
| launch strip | refinerybay | (180, 3260) |
| launch strip | rodsilo | (700, 3450) |
| launch strip | airshipdock | (330, 880) |
| land zone | landmarks | (440, 3160) r330 |
| land zone | landmarks | (540, 640) r300 |

### Ground cannons (low pass)

The gun discs (`guns_v1.py`, r in texels). Every disc is on the dense bank and clear of every keep-out.

| id | item | site | reason |
|---|---|---|---|
| G1 | gun disc #0 picket | (402, 114) r50 | a picket platform on the dense bank where the haulers' route runs between the refinery and the gunship: no stretch of it goes unguarded |
| G2 | gun disc #1 gunship | (570, 366) r64 | the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it |
| G3 | gun disc #2 tug | (186, 612) r55 | covers the moorings where the tug waits for a skimmer that is not coming back |
| G4 | gun disc #3 skimmer | (468, 960) r64 | covers the moored skimmer, its intake still drawing gas, from the lane's scavengers |
| G5 | gun disc #4 mast | (714, 1734) r64 | the relay mast's guard post on the bank at its foot: it links the works to the moorings |
| G6 | gun disc #5 picket | (582, 2064) r64 | a picket platform on the dense bank where the haulers' route runs between the mast and the wreck: no stretch of it goes unguarded |
| G7 | gun disc #6 wreck | (228, 2370) r48 | the long-dead airship wreck: salvagers strip it under a gun on the bank beside it |
| G8 | gun disc #7 wreck | (714, 2472) r64 | the long-dead airship wreck: salvagers strip it under a gun on the bank beside it |
| G9 | gun disc #8 refinery | (456, 2724) r64 | the Halyard concession guards its last refinery and the rods platform: its own battery on the bank beside them |
| G10 | gun disc #9 refinery | (696, 3210) r64 | the Halyard concession guards its last refinery and the rods platform: its own battery on the bank beside them |
| G11 | gun disc #10 picket | (210, 42) r64 | a picket platform on the dense bank where the haulers' route runs between the refinery and the gunship: no stretch of it goes unguarded |

## v2: The Anvil Field (the Thunderhead Field)

The thunderhead field: towering cumulonimbus tops with lightning living in the canyons between them. It is too violent for industry. The platform (1883) is a weather station that drains the towers through its rods, so its rods vent steam after each strike. The tug (637, west edge) waits out the storm in the field's calmest corner. The skimmer (1162) tried to skim a tower's updraft and is moored, waiting for calm, with lightning in the canyon just downwind (N4). A tower tore the wreck (2415) open recently, and it still burns. The gunship was brought down by the tower west of its crash (N5). Manta rays ride a tower's updraft (L1). Rain falls in the dark gaps between towers.
The field's south tower tops have no history and are left to the weather.

### Placement table

| id | item | type | site (tile texels) | reason |
|---|---|---|---|---|
| P1 | rods steam vent | plume | (626, 1835) | the weather station drains the towers through its rods; the rods vent steam after each strike |
| P2 | wreck smoulder | plume | (676, 2420) | a tower tore this hull open recently; it still burns |
| P3 | tug idle exhaust | plume | (75, 567) | the tug sits out the storm on the field's quiet west edge, engines idling |
| N1 | lightning nest | nest | (112, 2916), keep-out r 60 | the tallest lit tower in the field (also its cell X2) |
| N2 | lightning nest | nest | (257, 1657), keep-out r 60 | tower canyon north of the station |
| N3 | lightning nest | nest | (613, 3149), keep-out r 55 | canyon between the towers above the mast |
| N4 | lightning nest | nest | (697, 1398), keep-out r 55 | canyon downwind of the skimmer: why it waits |
| N5 | lightning nest | nest | (355, 4025), keep-out r 55 | the tower west of the gunship's crash: the cell that brought it down |
| L1 | manta rays circle an updraft | life | (729, 3000), keep-out r 90 | rays ride the updraft on a tower's flank (tower at 729,3115), clear of the mast |
| R1 | rain shaft | rain | (277, 1379), keep-out r 80 | the dark gap between towers west of the skimmer |
| R2 | rain shaft | rain | (500, 2620), keep-out r 100 | the dark gap under the east towers (moved off the rays' updraft at L1, so rain and rays never share a place) |
| X1 | vortex (story-placed) | vortex | (150, 3974), keep-out r 150 | the darkest gap, by the field's south end, away from the station |
| X2 | lightning cell (story-placed) | cell | (112, 2916) | the tallest tower: the field's main cell |
| S1 | launch zone: rod silo + refinery bay | site | (330, 2050) | the station's pads under its rods |
| Q1 | quiet: 3500-3800 | quiet | (450, 3650) | tower tops with no history: only weather |

### As built (alive.json)

The texels the game uses (the concept coordinates above were moved where a keep-out or a painted site asked for it).

| piece | kind | texel |
|---|---|---|
| spot 0 | steam | source (631, 1845), keep-out (664, 1868) r34 |
| spot 1 | smolder | source (680, 2423), keep-out (722, 2453) r46 |
| spot 2 | exhaust | source (82, 591), keep-out (110, 619) r30 |
| spot 3 | rain | source (277, 1379), keep-out (278, 1380) r103 |
| spot 4 | rain | source (500, 2620), keep-out (501, 2621) r103 |
| nest 0 | lightning nest | (112, 2915) r60 |
| nest 1 | lightning nest | (254, 1647) r60 |
| nest 2 | lightning nest | (618, 3149) r55 |
| nest 3 | lightning nest | (699, 1402) r55 |
| nest 4 | lightning nest | (359, 4029) r55 |
| circle | 3 rays | (729, 3000) r42 |
| story prop | vortex | (150, 3974) |
| story prop | cell | (112, 2916) |
| launch strip | rodsilo | (330, 2120) |
| launch strip | refinerybay | (730, 1670) |
| land zone | landmarks | (570, 1890) r320 |

### Ground cannons (low pass)

The gun discs (`guns_v2.py`, r in texels). Every disc is on the dense bank and clear of every keep-out.

| id | item | site | reason |
|---|---|---|---|
| G1 | gun disc #0 tug | (192, 270) r64 | the tug waiting out the storm in the calm corner keeps a gun on the bank beside it |
| G2 | gun disc #1 gunship | (594, 336) r64 | the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it |
| G3 | gun disc #2 skimmer | (720, 870) r64 | covers the skimmer moored to wait for calm below the canyon's lightning |
| G4 | gun disc #3 skimmer | (570, 858) r64 | covers the skimmer moored to wait for calm below the canyon's lightning |
| G5 | gun disc #4 skimmer | (528, 1422) r64 | covers the skimmer moored to wait for calm below the canyon's lightning |
| G6 | gun disc #5 refinery | (624, 1692) r45 | the weather station's battery on the bank beside its rods: someone still staffs it |
| G7 | gun disc #6 wreck | (498, 2166) r64 | the wreck a tower tore open still burns: a gun on the bank beside it holds scavengers off until the fire dies |
| G8 | gun disc #7 picket | (288, 2352) r64 | a picket platform on the dense bank where the haulers' route runs between the refinery and the wreck: no stretch of it goes unguarded |
| G9 | gun disc #8 picket | (696, 2766) r64 | a picket platform on the dense bank where the haulers' route runs between the wreck and the mast: no stretch of it goes unguarded |
| G10 | gun disc #9 mast | (318, 3216) r49 | the relay mast's guard post on the bank at its foot |
| G11 | gun disc #10 mast | (696, 3228) r54 | the relay mast's guard post on the bank at its foot |
| G12 | gun disc #11 picket | (516, 3804) r64 | a picket platform on the dense bank where the haulers' route runs between the mast and the gunship: no stretch of it goes unguarded |
| G13 | gun disc #12 gunship | (624, 3894) r64 | the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it |

## v3: The Last Lamp (the Night Side)

The night side. The only light is the lightning in the cells, the painted lamps and one staffed platform. The refinery (2247) is the last lamp: its flare is the only warm light for a long way, and the tug at the mooring (637) keeps it supplied. The skimmer (1218) is dark and abandoned: no plume, no new light. The wreck (3451) still glows with embers. On the night side the gas giant's aurora hangs over the empty dark stretches (1400-1900 and the far south), the only thing there. Jellies glow here and gather by the cell above the mooring.

### Placement table

| id | item | type | site (tile texels) | reason |
|---|---|---|---|---|
| P1 | refinery flare (lit) | plume | (400, 2189) | the night side's one staffed platform: its flare is the only warm light for a long way |
| P2 | tug exhaust in its own lamplight | plume | (397, 567) | the tug keeps the platform supplied; it idles at the mooring |
| P3 | wreck embers | plume | (466, 3456) | embers still glow in the dark hull |
| N1 | lightning nest (wraps) | nest | (888, 2026), keep-out r 60 | the brightest night cell, across the wrap, just south of the platform |
| N2 | lightning nest | nest | (146, 2669), keep-out r 60 | cell west of the mast |
| N3 | lightning nest | nest | (872, 340), keep-out r 55 | cell above the mooring |
| N4 | lightning nest | nest | (343, 924), keep-out r 55 | cell between the mooring and the dark skimmer |
| A1 | aurora curtain | aurora | (450, 1650) | the empty dark stretch 1400-1900: on the night side the sky's light is the only life there |
| A2 | aurora curtain (faint) | aurora | (450, 3850) | the dark south stretch past the wreck |
| L1 | glowing jelly shoal | life | (803, 780), keep-out r 80 | jellies glow on the night side; they gather by the cell at N3, clear of the mooring |
| X1 | vortex (story-placed) | vortex | (722, 1475), keep-out r 150 | the darkest lane, under the aurora, nothing near |
| S1 | launch zone: refinery bay | site | (300, 2450) | the staffed platform launches its own |
| Q1 | the skimmer stays dark | quiet | (450, 1250) | abandoned: no plume, no lamp beyond what is painted |

### As built (alive.json)

The texels the game uses (the concept coordinates above were moved where a keep-out or a painted site asked for it).

| piece | kind | texel |
|---|---|---|
| spot 0 | smoke | source (401, 2190), keep-out (429, 2221) r44 |
| spot 1 | exhaust | source (404, 591), keep-out (432, 619) r30 |
| spot 2 | smolder | source (470, 3459), keep-out (512, 3489) r46 |
| spot 3 | aurora | source (450, 1650), keep-out (459, 1668) r190 |
| spot 4 | aurora | source (450, 3850), keep-out (459, 3868) r190 |
| nest 0 | lightning nest | (892, 2024) r60 |
| nest 1 | lightning nest | (153, 2668) r60 |
| nest 2 | lightning nest | (875, 339) r55 |
| nest 3 | lightning nest | (345, 925) r55 |
| circle | 4 jelly | (803, 780) r34 |
| story prop | vortex | (722, 1475) |
| launch strip | refinerybay | (250, 2470) |
| launch strip | airshipdock | (180, 860) |
| land zone | landmarks | (458, 2250) r320 |

### Ground cannons (low pass)

The gun discs (`guns_v3.py`, r in texels). Every disc is on the dense bank and clear of every keep-out.

| id | item | site | reason |
|---|---|---|---|
| G1 | gun disc #0 gunship | (240, 4086) r64 | the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it |
| G2 | gun disc #1 gunship | (510, 336) r64 | the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it |
| G3 | gun disc #2 tug | (672, 744) r64 | covers the mooring whose tug keeps the last lamp supplied |
| G4 | gun disc #3 tug | (234, 582) r49 | covers the mooring whose tug keeps the last lamp supplied |
| G5 | gun disc #4 skimmer | (564, 1206) r64 | the abandoned skimmer's old gun, still on the bank beside the dark hull |
| G6 | gun disc #5 picket | (648, 1842) r64 | a picket platform on the dense bank where the haulers' route runs between the skimmer and the refinery: no stretch of it goes unguarded |
| G7 | gun disc #6 picket | (546, 1896) r52 | a picket platform on the dense bank where the haulers' route runs between the skimmer and the refinery: no stretch of it goes unguarded |
| G8 | gun disc #7 refinery | (654, 2292) r59 | the last lamp guards itself: the staffed refinery's battery on the bank beside its flare |
| G9 | gun disc #8 mast | (570, 2694) r64 | the relay mast's guard post on the bank at its foot |
| G10 | gun disc #9 mast | (516, 3222) r64 | the relay mast's guard post on the bank at its foot |
| G11 | gun disc #10 wreck | (570, 3342) r45 | the wreck still glows with embers: salvagers work it under a gun on the bank beside it |
| G12 | gun disc #11 wreck | (228, 3510) r64 | the wreck still glows with embers: salvagers work it under a gun on the bank beside it |

## v4: The Shelf Line (the Gust-Front Shelf Arcs)

A gust front. The shelf cloud's arcs are where cold outflow undercuts the warm deck. Rain falls behind each arc (downwind), torn scud peels off the leading edges, and lightning lives only in the leading-edge cells. The platform (1323) sits in the calm behind the shelf and still works (its flare). The relay mast (665) on the leading edge warns of the front with its painted beacon. The tug (1925, across the wrap) holds its mooring against the gusts. The skimmer (2632) works the outflow under the shelf. The wreck (3157) was caught by the front and is dead. Manta rays surf the lift ahead of the leading edge. An eddy spun off the south arc turns in the dark trough behind it (the vortex).

### Placement table

| id | item | type | site (tile texels) | reason |
|---|---|---|---|---|
| P1 | refinery flare | plume | (358, 1265) | the platform sits in the calm behind the shelf and still works |
| P2 | skimmer intake vapour | plume | (52, 2667) | the skimmer works the outflow under the shelf |
| P3 | tug idle exhaust | plume | (75, 1855) | the tug holds its mooring against the gusts |
| R1 | rain shaft | rain | (163, 586), keep-out r 80 | behind (downwind of) the shelf arc at the mast: rain falls behind a gust front |
| R2 | rain shaft | rain | (595, 2021), keep-out r 80 | behind the arc above the mooring |
| R3 | rain shaft | rain | (476, 3518), keep-out r 80 | behind the south arc |
| W1 | scud peeling off the arc edge | scud | (724, 726) | torn cloud lifting off the shelf's leading edge, drifting with the wind |
| W2 | scud peeling off the arc edge | scud | (57, 1181) | leading edge west of the platform |
| W3 | scud peeling off the arc edge | scud | (788, 2517) | leading edge east of the skimmer |
| N1 | lightning nest | nest | (802, 214), keep-out r 55 | lightning only in the leading-edge cells |
| N2 | lightning nest | nest | (787, 2448), keep-out r 55 | leading-edge cell |
| N3 | lightning nest | nest | (258, 3551), keep-out r 55 | leading-edge cell |
| L1 | manta rays surf the front | life | (600, 2330), keep-out r 90 | rays surf the lift ahead of the leading edge at W3, clear of the skimmer |
| X1 | vortex (story-placed) | vortex | (799, 3754), keep-out r 150 | an eddy spun off the south arc into the dark trough behind it, nothing built near |
| S1 | launch zone: refinery bay + skyhook cradle | site | (200, 1450) | in the calm behind the shelf beside the platform |

### As built (alive.json)

The texels the game uses (the concept coordinates above were moved where a keep-out or a painted site asked for it).

| piece | kind | texel |
|---|---|---|
| spot 0 | smoke | source (359, 1266), keep-out (387, 1297) r44 |
| spot 1 | vapour | source (50, 2660), keep-out (78, 2681) r30 |
| spot 2 | exhaust | source (82, 1879), keep-out (110, 1907) r30 |
| spot 3 | rain | source (163, 586), keep-out (164, 587) r103 |
| spot 4 | rain | source (595, 2021), keep-out (596, 2022) r103 |
| spot 5 | rain | source (476, 3518), keep-out (477, 3519) r103 |
| spot 6 | scud | source (724, 726), keep-out (700, 704) r87 |
| spot 7 | scud | source (57, 1181), keep-out (33, 1159) r87 |
| spot 8 | scud | source (788, 2517), keep-out (764, 2495) r87 |
| nest 0 | lightning nest | (794, 224) r55 |
| nest 1 | lightning nest | (787, 2451) r55 |
| nest 2 | lightning nest | (254, 3551) r55 |
| circle | 3 rays | (600, 2330) r42 |
| story prop | vortex | (799, 3754) |
| launch strip | refinerybay | (200, 1450) |
| launch strip | skyhookcradle | (640, 1560) |
| land zone | landmarks | (416, 1323) r320 |
| land zone | landmarks | (142, 1925) r280 |

### Ground cannons (low pass)

The gun discs (`guns_v4.py`, r in texels). Every disc is on the dense bank and clear of every keep-out.

| id | item | site | reason |
|---|---|---|---|
| G1 | gun disc #0 gunship | (714, 480) r64 | the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it |
| G2 | gun disc #1 mast | (390, 798) r52 | the warning mast on the leading edge: its guard post on the bank at its foot |
| G3 | gun disc #2 mast | (690, 882) r64 | the warning mast on the leading edge: its guard post on the bank at its foot |
| G4 | gun disc #3 refinery | (192, 1242) r64 | the platform still working in the calm behind the shelf keeps its battery on the bank beside it |
| G5 | gun disc #4 tug | (402, 1656) r64 | covers the tug holding its mooring against the gusts |
| G6 | gun disc #5 tug | (702, 1764) r64 | covers the tug holding its mooring against the gusts |
| G7 | gun disc #6 tug | (396, 1860) r64 | covers the tug holding its mooring against the gusts |
| G8 | gun disc #7 skimmer | (180, 2346) r64 | covers the skimmer working the outflow under the shelf |
| G9 | gun disc #8 skimmer | (528, 2742) r64 | covers the skimmer working the outflow under the shelf |
| G10 | gun disc #9 wreck | (198, 3228) r64 | the wreck the front caught is dead: salvagers strip it under a gun on the bank beside it |
| G11 | gun disc #10 wreck | (330, 3474) r49 | the wreck the front caught is dead: salvagers strip it under a gun on the bank beside it |
| G12 | gun disc #11 picket | (180, 3720) r64 | a picket platform on the dense bank where the haulers' route runs between the wreck and the gunship: no stretch of it goes unguarded |
| G13 | gun disc #12 picket | (258, 3954) r64 | a picket platform on the dense bank where the haulers' route runs between the wreck and the gunship: no stretch of it goes unguarded |
| G14 | gun disc #13 gunship | (426, 3996) r64 | the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it |


## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly". Every layout's gun discs were audited (`src~/story_sketch/placement_sense.py audit Storm`)
and re-placed (`placement_sense.py place`): each platform slid within its own story place (never off to another work's) to the dense
bank beside the thing it guards or the lane edge it pickets, so no three discs or story sites stand in a straight line within one view
(the old v1 pickets and the gunship / tug / skimmer guns ran down one diagonal, v2's and v4's down a column) and none clumps. Every
reason in the tables above is unchanged: same work, same post, a better-placed platform. gun_ground.py check: 0 problems on v1 - v4;
replay (cannons placed / seen in view per low pass, the minimum over every travel offset): v1 2 / 1 (was 2 / 1), v2 2 / 1 (2 / 1),
v3 2 / 1 (2 / 1), v4 2 / 1 (2 / 1). Held by PlacementSenseTest.
