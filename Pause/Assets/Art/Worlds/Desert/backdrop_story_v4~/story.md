# Desert v4 "Night Dunes" (wild redo): The Erg Edge at Night   (shares v1's terrain)

## Audit
Not keepable: today it is a night-graded blend of the old v1 dunes and the old v3 rock field, with the oasis and the solar
outpost each stamped twice, soft like v1. **Recommendation: no separate Codex painting. Take v1's new painting** and make it night in
the finish step (pixel_finish with a moonlit palette: cold blue-grey sand, deep blue-black slip faces, the same upper-left light
as a moon). If the graded result reads as "dark day" rather than night, one Codex relight pass with v1's finished tile as image 1.

## Same place, same story, at night
Everything in desert_v1_wild_story_v1.md. The difference is life:
- the caravan's **camp fire** is lit in the Black Knoll's lee (the set's one warm light) with its smoke; the camels are couched;
- sand streamers still blow off the deep-erg crests, silver in the moonlight;
- no dust devils, no mirage (they need the sun); no vultures (they roost at night);
- a few moon glints on the clay pan's crust.

## Placement table
| prop / life / zone | site | reason |
|---|---|---|
| launch sites (4) | as v1: serir x3, clay pan x1 | hard flat ground |
| camp with fire (1) | the Black Knoll's lee | shelter from the wind; the caravan stopped for the night |
| caravan (couched, 1) | beside the camp | stopped for the night |
| worm range | the erg's open sand | soft sand only |
| sand streamers (2) | the deep-erg crests | strongest wind |
| moon glints | the clay pan | the only smooth reflective ground |
| keep-outs | as v1 | |
| ground cannons, pinned pieces | as v1: the serir, the clay pan, the interdune corridors | as v1 |

Sketch: desert_v4_wild_sketch_v1.png (the same plan as v1). Current: desert_v4_wild_current.png.

## As installed (2026-11-30)
v1's finished painting made night per pixel (install.py night(): most colour taken to grey, then the moon's blue-grey), the same mask,
keep-outs, camp and caravan; the camp's smoke rider moonlit (smoke_a, tint .62/.66/.78) off the same fire pixel; moon glints on the clay
pan instead of the mirage; no vultures, no dust devils, no mirage (DesertTuning.WandererGround: v4 spawns neither).
The camp's and caravan's props (2026-12-01, the user: "a little blue/gray with a moonlight vibe"): after the warm night grade and the
pixel finish, build_r1.moon() lays a gentle cool blue-grey key over each whole cell -- prop, contact shadow and drifted sand base --
stronger on the lit sides than in the shadows, value kept, the fire's colour kept; never purple (DesertPropsTest: blue .9 - 1.3 x red).

## Placement sense (2026-12-01)
The gun ground is v1's (backdrop_story_v1~/guns.py, written to Backdrop3/v4/guns.json too): 16 pits, each with its story reason in v1's
placement table; placement_sense.py audit Desert 4: 0 flagged; gun_ground.py check 0 problems, replay >= 3 placed / >= 3 seen per pass
(was 3 / 3).
