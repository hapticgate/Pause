# Codex prompt templates for a new world

Reusable, parametrised versions of the prompts that produced the shipped worlds
(the originals are in the coordinator's scratchpad; the structure and numbers
below are copied from the ones that worked). Fill the `<...>` slots, keep the numbers.
**Who makes what:** backdrop grounds and skies = Codex only (image generation needed: probe first); props placed on a backdrop, animations and loops = PixelLab;
enemy/boss/UI stills = Codex, Retro Diffusion or PixelLab per the art-via-APIs rule. Code may tint, align, composite and measure art, never draw it.

Launch with `scripts/run_codex.sh <job> <prompt.md> [ref-image ...]` (the refs become `-i` flags; one jj workspace
`ws-codex-<job>` on fresh master@origin, `codex exec -C <ws> -s workspace-write -m gpt-5.6-luna -c
model_reasoning_effort='"high"'`, absolute `-i` paths, the prompt on stdin via `-`; a hand-run `codex exec` without a prompt on stdin needs `< /dev/null`). One Codex job at a time; Codex cannot be messaged
mid-run; image generation has its own cap (probe, wait for `resets_at`). After each job: run the verifier named in the template, open the images,
write the critique, commit on the job's branch.

## Slots (define once per world, paste into every prompt)

| Slot | Meaning | Example (Ember) |
| --- | --- | --- |
| `<WORLD>` / `<w>` / `<N>` | display name / lower-case key / index | Ember / ember / 3 |
| `<LOOK>` | 2-4 sentences of what the world is and looks like from above | molten volcanic forge world: black basalt, glowing lava rivers, brass refineries... |
| `<PALETTE>` | the dark base + electric hue + accents, in words *and* hexes | basalt/brass/amber: black basalt, amber-gold lava, white-gold furnace light, a few magenta heat lamps |
| `<NO>` | what this world must NOT contain | no green, no ice, no cyan; never the player's red |
| `<HUE_RULE>` | hue constraints | every hue at least 22 degrees from the player's red #FF3E4E; plus the pickup hues (cyan 178, green 82, violet 259, amber 37) and the world's cue colour kept clear of large areas (pink exists only in Space) |
| `<GROUND>` | what the ship flies over | lava rivers, forge city plate maze, ash ridges, obsidian night volcano |
| `<TIME_SETS>` | the 4 variants, with the night one declared | v1 caldera fields, v2 forge city, v3 ash plains and ember rivers, v4 obsidian NIGHT volcano |
| `<ENEMY_THEME>` | the cast's materials | scorched iron, obsidian, molten orange, brass |
| `<LIGHT>` | the signature enemy light | sodium orange |

## 0. Common preamble (start EVERY prompt with this)

```
You are making game art for "Pause" (Unity, vertical 2D shooter, phone portrait). Work ONLY inside this git
worktree; do not edit any .cs / .meta / existing file; do not delete anything; do not commit.
New files go ONLY to <OUTPUT FOLDER> (generators, prompts, candidates in its src~/ subfolder; the trailing ~
matters: Unity ignores it).
Read ./docs/art-style.md (neon pixel art, rugged cyberpunk/steampunk industrial, 1 px dark outline on solid forms,
4-6 tone ramps per material, rim light, glowing neon cores; one electric hue per world on a dark base; NO red
anywhere: red means friendly) and ./docs/user-art-and-world-brief.md.
WORLD: <WORLD>, world <N> in the loop Space -> Frost -> Verdant -> Ember -> ... : <LOOK>
PALETTE: <PALETTE>. <NO>. <HUE_RULE>.
[OPTIONAL: paste this paragraph only into UI/character art prompts] UI / CHARACTER ART (tutorial, menu or codex sprites): the user rejected a painterly
"happy" tutorial robot ("too happy, not cyberpunk enough, more pixel arty"). Demand TRUE low-res pixel art: author on a
native grid (e.g. 64x64 / 96x96), upscale ONLY by an exact integer factor with nearest-neighbour, no smoothing or
anti-aliased edges; verify by down-scaling by that factor and up-scaling again == identical image. Limited palette per
small sprite (<= ~24 colours), stern/menacing faces, never cute, never smiling.
The level is flown at ATMOSPHERE LEVEL, looking straight down from just under the cloud ceiling. NOT SPACE: no
stars/planets/stations/comets/asteroids anywhere in <WORLD>'s backdrop art.
PREVIEWS: never draw mock UI (boxes, buttons, lines, labels) into previews; show the art itself, on a plain dark ground or the real tiles.
METHOD (mandatory): use IMAGE GENERATION for the painted content: generate several candidates, inspect them,
pick the best, then pixel-clean (nearest-neighbour only, NO blur, limited palette PER MATERIAL RAMP -- but rich
tonal ramps, not a global small palette). Procedural-only results will be rejected.
VERIFY programmatically (write verify.py and print its table): <list the checks for this job>. Fix until all pass.
Also write preview.png (a contact sheet on dark #0b0b1a at 2x) and, where it animates, preview.gif.
Finish with a short summary, the measured numbers, and your honest caveats (what is weakest).
```

**Pre-launch lint** (do it every time): search the finished prompt for the other worlds' nouns
(`ice`, `frost`, `forest`, `lava`, `ember`, `icebreaker`...). `prompt_ember_death.md` shipped with
"Ember = icebreaker steel + glacier ice + cyan" copied from the Frost prompt.

## 1. Planet rotation sheet + planetfall + lift-off (J1) -- `Art/Worlds/<World>/descent~/`

References (`-i`, absolute paths): `Backgrounds/Resources/Worlds/Dock/{frost,desert,spire}_rot_bare.png` (the rotation look),
`Backgrounds/Resources/Worlds/{Frost,Desert,Spire}/Planetfall/*` (limb, decks, entry fire), and each world's `descent*/manifest.json` (read-only).
The entry fire is NOT a Codex job: recolour/edit an existing world's 12-cell strip with PixelLab (Spire's icy-white strip came from Frost's format).

```
<preamble, OUTPUT FOLDER = ./Pause/Assets/Art/Worlds/<World>/descent~/>
CONTEXT: worlds are visited in order Space -> Frost -> Verdant -> Ember -> Tide -> Storm -> Desert -> Spire -> <WORLD>. Between planets the ship LIFTS OFF
through the clouds, flies a calm stretch of space, and then a new planet appears and the ship dives through its
atmosphere (planetfall). The SAME planet plays everywhere it is shown (dock, flight, planetfall, lift-off, kill cam).
LOOK: <LOOK>. STORY: <one sentence>. Spherical shading, soft pixel-dithered terminator, a distinctive SILHOUETTE different from
every other world's (<RING_OR_FEATURE>), readable at small size.
Files:
1) <w>_rot_bare.png 4096x4096 RGBA: ONE full turn of the planet in 16 views, a 4x4 atlas of 1024 px frames (frame 1 top-left, row-major),
   the same planet from the same height in every frame, disc ~.91 of the frame width, centred, on transparent, thin atmosphere rim in <RIM_COLOUR>.
   The game wraps these frames on a sphere (PlanetSpin) and clips outside the disc: paint everything on the face as surface (it turns with the
   sphere); nothing outside the rim (anything there slides round the rim and reads as an overlay); a TALL landmark (<TOWER>) is a separate clean
   sprite on the spin axis, delivered as its own layer, never painted onto the face. Also <w>_rot_far.png 1024x1024: the same 16 views at 256 px.
2) <w>_planet_limb.png 2048x1024: the close-approach curved horizon filling the lower ~65%; layered atmosphere band
   along the curve; detail below (<GROUND>); transparent above; horizon y = 355 at the centre column, ~720 at the side edges.
3) <w>_cloud_deck.png + <w>_cloud_deck_dark.png 2048x1024: high cloud tops seen from above (<CLOUD_LOOK>);
   SEAMLESSLY tileable on both axes (wrap edges identical); the dark variant is the deeper layer.
4) <w>_entry_fx.png 6144x1024 = 12 loop cells of 512x1024, the SAME format and loop as Frost's strip (PixelLab edit/recolour of it, not a new fireball):
   hull pivot (256, 338), hull fit ~147 px, NO opening cut in the plasma, fierce and WIDE (white-hot core, <HEAT_COLOURS> edge flames, shed sparks),
   flickering strongly, NOT a thin ribbon, nothing clipped at the cell sides. Tune the heat/flash colour to the cloud-break hand-off (no colour pop).
   Delete the old strip in the same commit that installs the new one.
5) <w>_breakthrough.png 5120x1024 = 5 frames of 1024x1024: the burst as the ship breaks out of the clouds
   (<BURST_LOOK>), frame 0 small and sharp, frame 4 nearly full-cell and thinning.
6) <w>_entry_streaks.png 1024x2048, tileable vertically: dense layered speed lines / ribbons (<STREAK_COLOURS>).
The cloud colour and brightness must CONTINUE into the world's backdrop ceiling (cloud banks painted later): say in the
manifest what the ceiling should match.
VERIFY: sizes, RGBA, tile seams (both axes for decks, vertical for streaks), 12 non-empty entry cells, 16 non-empty rotation frames,
hue rules. Compare the rotation gif with Frost's.
```

Local check: `scripts/verify_planetfall_art.py <Planetfall dir> <w> --dock <Dock dir>` (prints the `PlanetfallDef` numbers).

## 2a. Backdrop story + plan (coordinator + user, NO painting yet) -- `Art/Worlds/<World>/backdrop_story_vN~/`

The tile recipe (four seamless 512x1024 layers, "A over B") is retired: Spire's tiles built that way were rejected as wallpaper, stitched by squares, three cameras at once
(`reviews/spire-backdrop-review.md`). Shipped worlds use authored **story loops**: one 896x4096 ground per set (~2 screens), sky 896x1792.

Per ground set write `story.md` (model: `Art/Worlds/Ember/backdrop_story_v1~/story.md`) with the headings **The place / Who is there / What happened / Terrain logic**
(HIGH, LOW, open ground, flows: water and lava only run downhill) **/ Key features and how they connect / The loop** (it closes on one named feature, e.g. a lake across the seam)
**/ What is NOT there / Scale and light** (camera straight down, no horizon, one sun from the upper left; a roof is 14-24 px, a big shed 40-70 on the 896 loop; same pixel size as the other worlds).
Then a layout sketch `plan.png`. Show both to the user and **paint only after he approves** ("write up a proper story for each backdrop with a plan first before drawing them").
Several sets must be clearly different places; declare the night set; keep ~50-75% open ground; no calm river-like centre channel with busy edges; geography runs the whole loop.
A climb world also states how each band shows the one below it (smaller and hazier through gaps), never a side view of the tower.

## 2b. Backdrop painting (Codex ONLY, image generation) -- same folder

Refs (absolute paths): the world's approved `plan.png`, the neighbour sections' finished bands, and 2-3 shipped mids for pixel size and finish
(`Ember/Backdrop3/v1/mid.png`, `Tide/Backdrop3/v1/mid.png`, `Desert/Backdrop3/v4/mid.png`). Pipeline: `Art/Worlds/src~/story_sketch/paint.py` -> `stitch.py` -> `finish.py` / `pixel_finish.py` -> `install.py`.

```
<preamble>
You are painting section <k> of 4 of ground set v<N> "<NAME>" of <WORLD>, strictly over story.md and plan.png (layout, features, scale).
Camera: straight down, no horizon, one sun from the upper left. Crisp hard-edged pixel clusters on a 4 px grid, the same pixel size as the reference tiles,
per-material tonal ramps on a dark base, NO photoreal or painterly blur, no space imagery, nothing that looks pasted on: every structure has its footprint,
shadow and approach on the ground. Light and scale are the same in every section.
The first <n> rows of this section are the FINISHED bottom band of section <k-1> (and the last rows the top band of section <k+1> when given): continue them
exactly, never redraw them, so the overlap already agrees before any seam is cut.
Do not bake smoke, steam or animated-looking effects into the ground (loops are separate layers); static lights are fine.
Write manifest.json (what each region is, measured p90) and preview.png at 1080x2520 phone framing.
VERIFY: size, opacity, p90 of HSV value in the world's band, hue rules, edge band equal to the supplied neighbour band.
```

Then stitch (min-error seam + multi-band blend; **never join separately generated pictures by cutting or blending, never a pixel-dither cross-fade**), finish to the world's palette on the 4 px grid and install.
Local check: `scripts/verify_backdrop_tiles.py <Backdrop3 dir> [--variants N] [--forbid-hue a b ...]` (size, wrap, stitch lines, p90), then open every join at 1:1: **features must line up across a join**
(Anchor Ward's lava canal jumped 14 px at a bridge). Fix a bad join by re-running that section with its neighbour's band in context, a deterministic row shift using only existing pixels (original kept), or covering the join with a whole prop.
Re-run only the sections that fail; leave good ones byte-identical.

### 2b-redo -- repaint of a weak section or set

```
<preamble>
USER FEEDBACK (verbatim): "<quote>". REPAINT exactly <set / section>, over the same story.md and plan.png, with its neighbours' finished bands as context.
Save the current version first to src~/originals_v1/. Do NOT touch <files that were good> (byte-identical). Requirements as 2b; sky/far stay hazier than mid
but painted in the same material language (never flat haze); the ground still reads as one place. Write preview_before_after.png.
```

## 2c. Props, weather and sites (props = PixelLab; weather/sites/docks atlases = Codex or PixelLab) -- same folder

Props placed on a backdrop (a bridge, tower, gondola, lamp, machine) may be PixelLab, generated at the **backdrop's own pixel size, light and palette**, with a clean outline-free ground contact (roots, shadow, feathered base), and they
must belong to the set's story (a stone U-bridge over the canal seam is the model: reuse the tile's own drawn bridge or a standalone prop, baked into the tile). Never on water, never floating, never pasted on.

```
<preamble>
Keep the world, palette, viewpoint and pixel style of the ground sets already in ./Pause/Assets/Art/Worlds/<World>/backdrop_story_v*~/ and Backdrop3/v*/mid.png. Reference for the atlas conventions: Tide's / Ember's atlases.
Story first: every piece must belong to its set's story.md; lots of life (<WORLD-appropriate equivalents>); bring contrast and drama.
Atlas conventions EXACTLY: 1024x1024 RGBA PNG atlases of 256x256 cells, JSON {"sprites":[{"n":name,"x","y","w","h"}]}
with y measured FROM THE BOTTOM (Unity rects); each piece centred with >= 14 px clear margin; transparent; crisp
neon pixel art; nearest-neighbour; NO blur. Each ground-standing piece carries only a SMALL feathered base (not a big
terrain plate: they must not read as stickers on the tile).
DELIVER FIVE atlases + JSONs:
1) landmarks (p90 value <= 0.55), 16 pieces: <list: 2 tall structures, 3 compounds, 2 towers, workshop, dome cluster,
   2 rigs/derricks, 2 vessels, 1 pump/fall station, 1 viaduct/bridge> -- smoke is animated separately.
2) pipes (p90 <= 0.55), 16: straight x2, bend x2, tee, cross, manifold x2, pipe bridge x2 (on trestles), pump house,
   leak x2 (burst seam with a visible emitter base), <world-fluid> pipe, tangle x2. Pipe-end points listed per piece.
3) <fires/feature grounds> 16: <static features: vents, scars, beds, pools, flare stacks, wreckage, a crew crawler>;
   emitter points marked in the manifest.
4) weather 16 (lighter, semi-transparent, soft pixel-clustered edges, low alpha; never hide enemies/bullets):
   cloud_bank_00..03 (big masses for the CEILING at level start: continue the planetfall deck -- same colour/brightness),
   cloud_wisp_00..03, mist_00..02, <gust>_00..02, <pall>_00..01, <particles>_00.
5) sites 12 (ground launch sites for elite ships, closed/open pairs, dark with strong shape and small bright lights,
   emergence point at the cell centre): <5 site kinds as _closed/_open pairs> + lights_off, lights_on.
Append a "pieces" section to manifest.json: per piece the atlas, name, role (Landmark/Pipe/Feature/Cloud/Atmosphere/Site),
nominal emitter/pipe-end points, size hint, notes. Write preview_b.png (contact sheet + a phone mock composing pieces on
v1/mid and v2/mid).
VERIFY: dimensions/RGBA, every rect inside the image and non-overlapping, margins >= 14, p90 rules, no space imagery,
no hue violations.
```

Local check: `verify_backdrop_tiles.py <Backdrop3 dir> --atlas-margin 14 --strict-margin` (atlas part).

## 2d. Alive loops (PixelLab animate-with-text on real tile crops) -- same folder

**Every loop must make sense where it sits.** Before generating, mark every loop on an annotated placement map of the set with its story reason: water falls only where painted water meets an
edge, smoke only from painted stacks, beacons only on mast/antenna tips and blinking as one system, wakes only behind moving vessels, movers follow painted cables. Anchor on the
painted emitter pixel (measured, separate ax/ay), give loops of one system a shared clock (group/phase), leave static things static, and vet with in-game frames and gifs.

```
<preamble>
Study the set's story.md, its mid tile and the annotated placement map. USER FEEDBACK: the world must feel alive (other worlds show 5-49 live loops on screen; a ground with 0 reads dead).
Atlas conventions as 2c (256 cells, JSON y from the bottom) or per-set `life.png` / `alive.json` spots, names <loop>_00.._NN. EVERY loop SEAMLESS
(last frame flows into first), frames genuinely DIFFERENT, pieces centred with >= 6 px margin, GROUND-ATTACHED loops
anchored at the BOTTOM-CENTRE of the cell (x=128, y~236 from the top; the plume/flame base of EVERY frame on that point,
no sideways offset, no base wobble -- state it in the manifest). Animate real crops of the tile so scale and light match; no motion
on anything that should be static (a ship's stern that wiggled was rejected).
READABILITY: smoke/steam <= ~70% alpha at densest, never hiding enemies/bullets; flames small-to-medium, bright, dark
outlines; lights small and crisp. Embers/spores/rain particles CLEARLY visible: 2-4 px bright specks with trails.
LESSON (must apply): blinking lights need a MEASURED brightest/darkest frame brightness ratio >= 4.0 (lamp OFF, igniting,
FULL ON with a large pixel-stepped bloom, fading), window flicker >= 2.2, strobe >= 4; verify with alpha-weighted brightness
sums per frame and print them.
DELIVER (8-frame loops unless said): 1) smoke: smoke_a (thick dark stack smoke with underlight), smoke_b (lighter steam-smoke
column) 2) <fire-loops>: flare_00..07, fountain/vent_00..07 3) eruption/column: erupt_a (HUGE billowing column), erupt_b
(thin ribbon leaning with the wind) 4) leaks (4-frame loops): steam_vent, pipe_drip, <particles>_rain, <surface>_bubble
5) lights (4-frame loops): beacon_<colourA>, beacon_<colourB>, window_lights, strobe_white.
Append "loops" to manifest.json: per loop frames, recommended fps, anchor, the painted emitter it sits on and its story reason, group/phase, draw alpha.
Write preview_c.png (every loop's frames, with per-frame brightness sums for the blinkers) and preview_c.gif (600x1300
mock with everything playing in place).
VERIFY: dimensions, RGBA, rects, margins, seamlessness (frame N->0 difference comparable to adjacent), frames differ, blink
ratios, plume-base offset from the anchor per frame (<= 0.5 px target, report the max), hue rules.
```

## 3. Enemy idle strips (J4) -- `Pause/Assets/Art/Resources/Enemies/` (live) or staged `Art/Enemies/src~/<w>_enemies/`

Refs: `Resources/Enemies/{ember,frost,space}_*.png`, the finished backdrop mid tiles (`v1..v4/mid.png`), the boss atlas.

```
<preamble, OUTPUT = ./Pause/Assets/Art/Enemies/src~/<w>_enemies/ (sources) and the 11 strips beside them; do NOT
write into Resources/ until I say>
Draw the <WORLD> cast: 11 horizontal strips, 7 square cells each, cell side = strip height (192 px; the big 256): 1344x192
(1792x256 for <w>_big). Cells 0-3 IDLE: ONE fixed hull and anchor -- the body centroid within 3 px of cell 0 and its area
within +-4% in all four idle cells, BUT THE IDLE MUST BE CLEARLY VISIBLE at 12 fps (the user called the Steel Hound's
"too mute"): >= 3% of the body's pixels change between every pair of consecutive idle cells (0>1, 1>2, 2>3 and the
seam 3>0). Move real parts -- turbines, claws, core, visor, wings, legs -- with a 2-3 px bob/rotation drawn on the limbs,
NOT a drifting hull and NOT a single glint; the hull itself stays anchored (centroid within 3 px). Four genuinely
different drawings, never 2 cells repeated.
Cell 4 and 5 = the TELL (anticipation, then the discharge), cell 6 = HIT: the same hull in a white-hot flash with a cracked
part and a few chips -- NEVER a blown-out whole-body white or an off-palette recolour. Same scale and anchor in all 7
cells. >= 6 px clear margin to every cell edge in EVERY cell. 1 px dark outline plus a LIGHT RIM (upper-left, 2 px) and a
few bright accent pixels so the silhouette pops off the dark backdrop (target: >= 10% of the body's pixels 3:1 clear of the
v1..v4 mid tiles' mean; aliens >= 15%).
DETAIL FLOOR (Unity tests): the key pose (cell 0) has >= 300 distinct colours (aim 1500+) and >= 3000 colour boundaries
(the big >= 6000); NO global small palette, NO posterising to ~20 colours (a previous pass did and was rejected); smooth
4-6 tone ramps per material plus 1-2 px detail (rivets, scratches, rust, glints). Nothing on a cell's outer columns; no
ruler-straight vertical edge >= 29 px (cells must hold ONE pose each, composed on the grid, not sliced from a sheet).
Palette: <ENEMY_THEME>, signature light <LIGHT>; shots are not drawn here. NEVER the player's reds (#D8232C #86121F #FF5B45
within L1 24 on more than 2% of texels).
THE CAST (design each from its role AND its counter, one line each):
 <w>_alien "<Name>": <design>      <w>_chaser "<Name>": <design>      <w>_big "<Name>": <design> (reads properly BIG)
 <w>_fighter_1 "<Name>" (tier 1) ... <w>_fighter_4 "<Name>" (tier 4, heaviest): <designs; four DISTINCT silhouettes>
 <w>_rock_<a> .. <d>: four rocks; <d> is the FLOATING one (a chunk of the world's ground, upright, sways): <designs>
 Rocks idle must still MOVE visibly (a "rock" with four identical idle cells was rejected). Chasers get the same
 4-cell loop as everyone else (the game must not special-case them to a 2-cell loop, see SKILL.md Phase 12).
The mine is NOT a strip: it is drawn separately as new rows of the neon mines atlas (template MINES below) -- skip it here.
Write preview.png (each strip at 2x on #0b0b1a, and each key pose over the four v*/mid.png tiles) and audit.py that prints,
per strip: tones, boundaries, outline columns, longest straight cut, idle centroid drift and area ratio, margins per cell,
red share, stand-out share on the tiles.
```

Local check: `scripts/verify_enemy_strip.py <strips>` (includes the per-frame idle-motion % check, `--min-motion`, default 3)
+ `Pause/Assets/Art/Enemies/src~/audit_cells.py`. Reference: the old `space_chaser` strip FAILS the motion check (0.3-0.4%).

### 3-fix -- fix pass on named strips

```
<preamble>. You MAY overwrite exactly these live strips: <list>. Save originals first in src~/<w>_fixes/original/.
Study the good strips (<list>) as the quality tier. Measured defects: <per strip: cell, number, the rule>. Every cell NOT
listed must stay byte-identical. Dimensions unchanged. Verify and print before/after numbers (area ratio, centroid offsets,
margins, tones/boundaries) and write preview.png with before/after rows at 2x.
```

### MINES -- the rail-mine rows (the user-approved neon atlas style)

```
<preamble, OUTPUT = ./Pause/Assets/Art/Enemies/src~/<w>_mines/rail_mines_neon_<N>.png>
Extend the rail-mine atlas for <WORLD> (and <WORLD2> if drawn together): the original atlas
./Pause/Assets/Art/Resources/Enemies/Mines/rail_mines_neon.png (1254x1254: rows = worlds, columns = Dormant, Waking,
Charging, Burst) is the style reference and MUST NOT be altered. New file: same 4 columns, one row per new world, cells in
the same proportions and the same neon-pixel language (clamp on the rail side, body, glowing core, burst in the world's
colours; clamp reach ~0.33 u so the rail-grip maths holds), each frame's dormant body centred on the same pivot as the
original rows. Core glow: the brightest pixels in Waking/Charging mark where the laser leaves.
```

## 4. Enemy death strips (J7) -- `Pause/Assets/Art/Resources/Enemies/Death/<key>.png`, scripts in `Art/Enemies/src~/<w>_death/`

Refs: `Resources/Enemies/Death/{space,frost,ember}_*.png` (density, timing feel, flash/rupture/smoke language).

```
<preamble, with "Write the new PNGs to ./Pause/Assets/Art/Resources/Enemies/Death/<key>.png (that folder holds the others:
look at them); scripts/candidates/prompts to ./Pause/Assets/Art/Enemies/src~/<w>_death/">
TASK: <WORLD> enemy DEATH ANIMATION strips (3-frame death flipbooks like space_*.png). SPEC: for each key make <key>.png,
transparent RGBA, width = 3 x height, three square cells; cell side = the enemy's own cell side (576x192; the big 768x256) so
each death cell is drawn at EXACTLY the same scale and anchor as that enemy's idle cell 3 (the body must not jump when
the death starts). Keys (12): <w>_alien, _chaser, _fighter_1..4, the four rocks, _mine (design from the neon mine atlas's
Dormant cell), 768x256 for <w>_big. Cell 0 (shown 0.08 s) = the intact enemy (idle cell 3) with a white-hot <flash colour>
starburst at the core; cell 1 (0.11 s) = RUPTURE: body cracked and half dissolved, dark and desaturated, radial discharge
cracks, chips flying outward; cell 2 (0.20 s) = NO hull, only drifting <debris/vapour/sparks>, a few chips. Bright parts >= 6 px
from the cell edges (sparks may fill 80-90% of the cell in cell 2). Palette: <ENEMY_THEME>; keep the flash and fragments
inside the same ramps as that enemy's idle strip so nothing looks pasted from another world.
PER-ENEMY DESIGN: first LOOK at each <w>_* idle strip, then design each death from that enemy's own anatomy (core, wings, pipes,
jaw). <one line per enemy>. Rocks just SHATTER into <material> chunks, then dust. No <forbidden element>.
Write preview.png (per key: idle cell 3 then the 3 death cells at 2x on dark ground) + preview.gif cycling cells 0,1,2 for 4
representative enemies at game timing (0.08/0.11/0.20 s).
VERIFY: sizes (width = 3 x height), RGBA, bright parts >= 6 px from edges, cell 0 anchored to the idle cell (centroid within 3 px),
no off-palette hue dominating.
```

Local check: `verify_enemy_strip.py --death <strip> --idle-png <idle strip>`.

## 5. Rails -- built-in image edit, `Pause/Assets/Art/Resources/Worlds/<World>/rail_<name>_wide_v1.png`

Use Codex's built-in image-edit tool with the closest existing rail (`Resources/Worlds/{Space,Frost,Verdant,Ember}/rail_*`)
as the **edit target**:

```
Use case: style-transfer. Asset type: production scrolling side rail texture for a pixel-art sci-fi game. Edit target: supplied
<CLOSEST> rail. Make a <WORLD> world variant of this exact rail. Preserve the exact image dimensions (725 x 2170), vertical
full-height framing, rail thickness, silhouette and position, black/transparent exterior margins, straight front orthographic
view, densely detailed rugged pixel art, riveted metal armour plates, copper brackets, ribbed hoses, vents and structural rhythm.
Weathering: <world-specific: salt-encrusted barnacles and kelp stains / scorched scale and ice-pitting / ...>. Replace the lamps
and coils with <world lamp colour> (NOT red, NOT hostile pink); sparse bright lamp cores. Keep dark heavy structure, crisp
stepped pixel shading, no painterly smoothing, no large effects. Continuous vertical rail cut flush at top and bottom, matching
cross sections suitable for vertical repetition, no end caps. Genuine transparent background outside the rail, no text, no scene.
```
then a **seam refinement** edit ("fix ONLY the vertical tiling seam; modify narrow strips near top and bottom so the last row
joins the first row; leave the middle 90% unchanged"). Verify: 725 wide, `a[0] == a[-1]`, transparent margins, visibility vs Space.

## 6a. Boss base set (J6) -- `Art/Bosses/<Key>~/` (staged), final in `Art/Resources/Bosses/`

Refs: `Resources/Bosses/{Space,Frost,Verdant,Ember}.png` + `_shots.png` + `_card.png`.

```
<preamble>
TASK: the <WORLD> end-of-level boss "<NAME>" (<TITLE>): <concept: silhouette, materials, three firing parts -- name them:
e.g. Jaw, Furnace, Brow>. It is one 384x384 cell on screen at 3.3 world units; hit box is shared; keep the bulk inside the cell
with room for the aura.
1) <Key>.png 1920x1536 = 5 columns x 4 rows of 384x384 cells, ALL 20 non-empty, identical scale and registration in every
   cell: row 0 idle 0-3 (a 4-drawing loop: subtle) + hit; row 1 tell0 a,b / tell1 a,b / fire; row 2 tell2 a,b / death 0-2;
   row 3 death 3-4 / retreat 0-1 / portrait. Each TELL lights the part that is about to fire (tell0 = part 1, tell1 = part 2,
   tell2 = part 3); the FIRE cell shows the muzzle burst of attack 0. NO pixel with alpha > 24 within 6 px of a cell border: glows
   and smoke must taper off naturally inside the cell (a hard rectangular cut was a user complaint). The death cells may use
   up to ~90% of the cell only at the fireball peak.
2) <Key>_shots.png 1024x128 = 8 cells of 128: bolt 0-1, shard 2-3, lane telegraph 4, beam 5-6, muzzle charge 7 -- in <flash colour
   family>, NEVER red; the game draws hostile shots in the world's cue colour (pink only in Space), so keep them bright and chunky.
3) <Key>_card.png 1024x288: the intro name card, "<NAME>" and "<TITLE>" in the world's neon, dark panel, readable.
Style: neon pixel art, rugged industrial, 1 px outline, rim light; <materials>; NOT cartoonish.
VERIFY: sizes, RGBA, 20 non-empty cells, per-cell alpha-24 border margin table, registration (centroid per idle cell).
```

Local check: `scripts/verify_boss_art.py <Bosses dir> <Key>`.

## 6b. Boss damage + fx + death (J9) -- `Art/Bosses/<Key>Damage~/`

Refs: `Resources/Bosses/{Space,Frost,Ember}_damage*.png`, `Ember_death.png`, the generator `Art/Bosses/SpaceDamage~/make_damage.py`.

```
<preamble>
TASK: battle-damage art for the World <N> (<WORLD>) boss. Bosses have 5 hearts; as it loses hearts it must look progressively
wrecked, smoking and shorting out. Done before for Space/Frost/Ember; the user's one correction: "make the last 2 frames way more
damaged" -- so make the late stages DRAMATICALLY wrecked from the start.
REFERENCES: ./Pause/Assets/Art/Resources/Bosses/<Key>.png (pristine; keep its design, silhouette, registration), the Space/Frost/
Ember _damage/_damage_fx for FORMAT and quality. Do NOT redesign the boss. Every damage cell must register EXACTLY with the
pristine idle cell: the alpha bbox of each damage cell lies within the pristine bbox grown by at most 6 px.
1) <Key>_damage.png 768x1536: 384 cells, 2 cols x 4 rows. Row r = damage stage r+1, CUMULATIVE; columns = 2-frame idle loop A,B
   (B differs slightly: glow flicker, a loose part shifting, a drip). stage 1 (4 hearts left): visible damage right away, NOT subtle
   (<concrete>); stage 2: clearly worse (<concrete>); stage 3 (2 left): DRAMATICALLY wrecked: a large hull breach showing the
   glowing core/machinery, a whole side cluster torn away or hanging, plates missing so the skeleton shows, one eye/lamp
   shattered; stage 4 (1 left): near-destroyed but still the recognisable boss inside the pristine footprint (never bigger):
   deep breaches front and back, mangled clusters, the core guttering and unstable. Each stage unmistakably different at game
   scale (the boss is ~190 px on screen). Proper painted pixel art (reshape armour edges, cut real holes) -- NOT decals. Do NOT
   bake smoke or electricity into these cells.
2) <Key>_damage_fx.png 2304x768: 384 cells, 6 x 2, transparent, drawn over ANY body frame at the same registration: row 0 SMOKE/
   STEAM loop (6 seamless frames; bold, clearly visible, heavy and opaque -- Space's was too faint -- jetting from breaches
   without covering the eyes/centre), row 1 ELECTRICAL loop (6 seamless frames; big crackling arcs, 2-3 px bright lines, some
   frames with a flash, erratic).
3) <Key>_death.png 2304x384: 6 cells at ~0.12 s each, registered to the pristine cell: 0 stage-4 wreck with a white-hot flash
   bursting through every breach; 1 hull splitting open along the breaches, core exposed, big plates blown out; 2 core overload:
   a huge fireball swallows the centre (parts may reach 90% of the cell); 3 fireball peak, a few dark chunks silhouetted; 4
   expanding shockwave ring and smoke, glowing chunks drifting; 5 fading smoke, drifting embers, a few settled hot chunks.
4) preview.png (pristine then the 4 stages with smoke + arcs composited at full strength, 2x on #0b0b1a) + preview.gif of
   stage 4 with overlays; <Key>_death_preview.png.
VERIFY: dimensions, RGBA, registration (bbox rule), stage-to-stage differences, no stray pixels across cell borders.
```

## 7. Elites (J8) -- `Art/Enemies/Elite/<World>/` (+ `src~/`)

Refs: `Resources/Elites/{Frost,Ember,Space}/*.png`, their `manifest.md` files, the world's enemy strips and boss.

```
<preamble, OUTPUT = ./Pause/Assets/Art/Enemies/Elite/<World>/>
TASK: draw <5-6> ELITE enemy ships for <WORLD>. They launch out of the ground sites of the world's backdrop (<site kinds>) and fly
top-down, nose toward the top, thrusters at the bottom. Compact: hull about 100-120 px wide in a 192 cell, >= 16 px clear margin.
Distinct silhouettes, personalities and attacks; they must read as different at ~1 world unit on screen:
 1. <w>_elite_<name> "<Display>": <silhouette>. (Attack idea: <...>.)   2. ...   (one block each; roles: herder, kiter, tender,
 tank/shield, interceptor, sniper -- mix them)
DELIVERABLES for EACH: <w>_elite_<name>.png = a 1344x192 RGBA flight strip of SEVEN 192x192 cells: 0 landed / engines off,
1 grounded idle (restrained glow), 2 lift-off ignition, 3 airborne straight hover, 4 bank left, 5 bank right, 6 second-heart damaged
(cracked, sparking). Same hull, same scale and anchor in every cell (hover/bank centroids within ~4 px), transparent, true alpha.
Also <name>_concept.png (one hero painting), a combined manifest_new_elites.md (cell table; approximate pixel positions at the hover
cell of engine nozzles and weapon muzzles, x from the left, y from the top; extra cells), contact_sheet.png (all strips stacked at 2x,
plus one existing elite for comparison) and preview.gif cycling cells 3,4,3,5.
Shot/heart colours are NOT drawn in the hull: hearts and shots will be wired in code (the world's cue colour); do not put the player's red anywhere.
Optional extra strips <key>_parked.png / _liftoff.png / _death.png (any number of square cells) -- ask first.
VERIFY: strip size, RGBA, margins >= 16, hover/bank scale and centroid numbers, distinct silhouettes (report bbox sizes).
```

## 8. Death sounds + screams (J10) -- `Pause/Assets/Audio/Resources/Audio/EnemyDeath/`, scripts in `Pause/Assets/Audio/EnemyDeathSrc~/`

```
You are a game SOUND DESIGNER building audio for "Pause" (Unity, vertical 2D shooter, phone). Work ONLY inside this git worktree;
do not edit any .cs/existing .meta file; do not commit. READ FIRST (the approved sounds and the exact toolkit/rules):
./Pause/Assets/Audio/EnemyDeathSrc~/build_space_death_sounds.py, build_space_screams.py, build_verdant_ember_sounds.py,
build_revision.py, sound_notes_*.md, and analyse the WAVs in ./Pause/Assets/Audio/Resources/Audio/EnemyDeath/. Reuse the toolkit
(copy it into build_<w>_sounds.py; keep style, loudness method, verification table). New WAVs go ONLY to the EnemyDeath folder;
scripts/notes/sheets/auditions to EnemyDeathSrc~ (build_<w>_sounds.py, sound_notes_<w>.md, sheet_<w>.png, audition_<w>.wav: variant 0
of each in order, 1.2 s gaps, each scream mixed over its death sound).
USER RULES (verbatim origin): "they have to make sense for the units, I don't want random beeping, that's annoying." Every sound is a
believable physical/organic event for what the unit IS, never a tone, chirp, blip, siren or coin. Not beepy (no sustained pure tones,
no sine sweeps above 1.5 kHz, no square chirps); round and low (centroid < 1.8 kHz, bigs < 900 Hz, < 12% energy above 4 kHz);
soft 2-8 ms attacks; layered (thump + material body + detail + 80-250 ms room); mono 44.1 kHz 16-bit WAV; numpy + wave only;
deterministic seeds; 3 round-robin variants named <key>_0/_1/_2.wav (cross-correlation peak < 0.6, length within +-20%).
LOUDNESS (a bug the user hit: "randomly some of them scream really loudly"): equalise PERCEIVED loudness, never peak: A-weighted
level of the loudest 50 ms of every death cue within +-1.5 dB of -15 dB (bigs/elites up to 2 dB louder), no ringing 1-3 kHz
resonance with a tonal run > 100 ms. Print the A-weighted table and fix until it passes.
DEATH CUES (x3): inspect every sprite (./Pause/Assets/Art/Resources/Enemies/<key>.png, elites in Resources/Elites/<World>/) and the names
in AtlasLogCatalogue so the sound fits the drawn creature/machine: <one line per key: material event, ~duration>. Insect machines =
chitin crunch + small servo/wing buzz-burst (noise based, < 90 ms, masked); pilots' machines = servo/metal tear; creatures =
wet/organic burst; rocks = their material; mines = a concussive pop with the mine's contents.
SCREAMS (x3, <key>_scream_<0|1|2>.wav): ONLY for units with a living occupant or creatures: <list; justify each in the notes>. NO screams
for chasers, bigs, mines, rocks. A held painful, scared "ahhhh": 0.7-1.2 s (elites 1.0-1.3 s), quick attack, sustained vowel with natural
pitch contour (rise, 5-7 Hz vibrato and fear tremor, then a long falling pitch with growing breathiness), radio-filtered/muffled, cut by
the blast with a 20 ms fade, centroid < 1500 Hz (creatures < 1700), < 8% above 3.5 kHz, peak -9 dBFS, ~10-14 dB under its death cue in
game (the game plays screams at x0.5 with a 34-55 ms delay). Voices distinct per unit.
DO NOT make backdrop, ambient or music sounds: the user authors those himself.
VERIFY with the full per-file table (duration, peak, A-weighted loudest-50 ms, RMS, centroid, HF share, attack, longest tonal run,
clipping, variant differences, scream+death mix peak) and fix until it passes. Finish with a summary, caveats (you cannot listen: say what
protects against beepiness/harshness) and which sounds most need ear-tuning.
```

Revision prompt (use when the user gives feedback): "Rewrite WAVs IN PLACE (same names) ... USER FEEDBACK (verbatim): '<quote>' ...
TASKS: 1) screams longer/more present 2) death cues with no character (<keys>) get an identity layer 3) bring hot heavy cues down
~1.5-2 dB 4) re-run the verification table for every changed file; list what you changed."

## 9. Optional: a new explosion material (only if the world adds a `TargetExplosion.Kind`)

```
<preamble, OUTPUT = ./Pause/Assets/Art/Weapons/ExplosionsV3~/>
Extend ./Pause/Assets/Art/Resources/Weapons/Explosions.png (2048x768, 16 columns x 6 rows of 128 px: rows Metal, Rock, Mine, Ice, Spore,
Magma; cols 0-9 burst, row 0 cols 10-12 flash star x2 + ring) with ONE new row for <MATERIAL> in exactly the same style: compact soft
neon-pixel bursts, no outline, no red, core + debris <= 55-65% of the cell, a hot core that swells, breaks into glowing debris and fades.
Deliver a NEW file with the extra row(s) appended (2048 x (768 + 128 per row)); the existing rows must be byte-identical.
```

## 10. Attack art (J12, THEMED ATTACKS) -- `Art/Attacks/<World>~/` (staged), final in `Art/Resources/Attacks/<World>/`

User requirement (every new world): "the attack patterns for each world should match the enemies there ... ice attacks and blasts, fire attacks, flame throwers,
fire lasers, surf wave attacks, water guns, thunder ... for space, laser neon attacks ... vine attacks, leaf attacks, tree trunks ... not all enemies should be doing the
same attacks as first world; if you need animations have codex make it, else do it yourself".

The full set lives in repo `docs/`: `world-attacks-art.md` (exact files, sizes, cell grids per world), `world-attacks-codex-prompts.md` (the preamble, the per-atlas prompts P1-P9,
a filled slot sheet per world, the verification list). For a new world fill a new slot sheet from the same template (`<MATERIAL>`, `<BODY_RAMP>`, `<PINK>`, `<AVOID>`, `<REFS>`, the shots table,
`SPECIAL`, `TRAIL`, `GLYPH_MOTIF`, strike/jet/lash bodies) and run the atlases the world's attacks need:

| File | Size | Always? |
| --- | --- | --- |
| `<w>_attack_shots.png` | 1024x256, 8x2 cells of 128 (bolt, shard, shell, slag, pool, 3 signature cells; 2 frames each) | yes |
| `<w>_attack_fx.png` | 1024x256 (impact x4, special x4, trail x4, glyph x2, flash x2) | yes |
| `<w>_attack_beam.png` | 1024x128 (aim, beam a,b, flash a,b, spark x3): the mine's laser skin | yes |
| `<w>_attack_strike.png` | 768x512 (column body x6 of 128x384, glyph x2, burst x3) | if it has a lane strike (eruption / thunder / icicle drop) |
| `<w>_attack_jet.png` | cone or column loop, 6 frames + nozzle + tip | if it has a flamethrower / water jet |
| `<w>_attack_wave.png` | 512x480 seamless band + caps + gap markers | if it has a sweeping wave |
| `<w>_attack_ring.png` | 1024x128 (ring bars, gap markers, muzzle glyph) | if it has a blast ring |
| `<w>_attack_lash.png` | 1024x128 (link, tip, root, dash) | if it has a whip |

Hard rules (copy into every prompt; they are the reason this section exists): every projectile >= 30% the world's cue colour (`WorldCue`; pink 312-326 only for Space) or white-hot in its opaque pixels, a cue-coloured core/edge on every strip, and ZERO pink or pale-pink pixels outside Space,
the world's material only as the secondary colour, pointed shapes (a pearl/bubble gets a spiked cue-colour rim), never red, never a saturated pickup hue (178 / 82 / 259 / 37), nothing within
4 px of a cell border, nearest-neighbour only, authored at 64 px and upscaled x2. Verifier: `scripts/verify_attack_art.py <files> --world <w> --sheet out.png --backdrops <mid tile>` (non-Space worlds are held to zero pink pixels).
Pre-launch lint: the other worlds' nouns must not appear in the prompt.

## What to look at when you critique (copy into your reply to the user)

- **Planet:** silhouette distinct? entry plasma wide? decks tile? cloud colour continues into the backdrop?
- **Backdrop:** do the four sets differ at a glance? sky/far as strong as mid? night side clearly night? where are the pipes/smoke/fire?
  do pieces sit sensibly (clusters, pinned, calm gaps), do smokes sit on stacks? real in-game frames, not a collage.
- **Enemies:** tones/boundaries numbers, anchor/scale drift, margins, stand-out on each tile, rocks that move, the weakest strip.
- **Deaths:** body continuity, readable at game scale, forbidden colours.
- **Boss:** stage 3-4 dramatic? smoke bold? clipped cells? attacks readable (tell before shot)?
- **Attack art:** cue colour first, material second at 40 px over a bright and a dark tile? five shapes of one world distinct, none atom-like (round, smooth, calm)? frames flicker?
- **Sounds:** table PASS; "most need ear-tuning: ...".
