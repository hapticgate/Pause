# Enemy animation upgrade -- elites, bigs, rail mines (all 7 worlds)

User: "i want some of the elites and larger enemies to have more frames like move their arms their engines
have flames that move and such like the rail mines and such too".

## 1. Audit (what plays today)

| family | sheet | frames | driven by | pinned by |
|---|---|---|---|---|
| Elites (35, 4-6 a world) | `Resources/Elites/<World>/<key>.png`, 384 px square cells in ONE row (8-12 cells) + companions `_damaged`, `_banks` (Space), `_lights` (additive, same cells), `_death`; ASTC 6x6 on Android | flight loop 2 (Ember), 3 (Desert), 4 (Frost/Verdant/Tide/Storm), 8 (Space); bank cells (Space: 3-cell bank loops); damaged loop 6; **tell / action / hit = -1 everywhere** -> attacks are procedural (muzzle charge glow, squash, recoil kick, hit tint) | `EliteArt.Load` (1-row strips, companions appended), `EliteShip.Animate / FlightFrame / RenderProcedural`, `EliteCells` in `Resources/Elites/Defs/<key>.json`; nozzles carry per-cell `offsets` | `EliteTest`, `<World>EliteTest` (strip size / cells), `FrostVerdantEliteFramesTest`, `FrameElitesDamagedTest`, `EliteBankTest`, `EliteEngineFireTest`, `EliteHdTest`, `EmberEliteFramingTest`, `TideEliteFramingTest`, `FrostDockTest` (lights) |
| Bigs (7, `<world>_big`) | `Resources/Enemies/<world>_big.png`, 7 cells of 256 px (1792x256) | 0-3 idle (holds 6,4,6,4; Verdant flaps 6,2,3,3), 4-5 tell (3,4 ticks), 6 hit | `EnemyArt.Frames` (fixed `EnemyRoster.FrameCount` = 7), `EnemyFlipbook` (Periodic tell / brain Windup->Release) | `EnemyRosterTest` (strip = 7 square frames), `CalmIdleTest`, `FrameStillsTest`, `RosterCleanupTest` |
| Rail mines (7) | `Resources/Enemies/Mines/rail_mines_neon*.png` (4-world 1254x1254 + Tide/Storm/Desert 1254x314 + Verdant lit), per-frame rects + pivots, 384 PPU, point, **uncompressed** | 4 states (dormant, waking, charging, burst) mapped onto 7 flipbook slots `{D,W,D,D,W,C,B}`; idle = dormant with one waking blink; arming loops waking<->charging at 4 ticks | `RailMineArt.Flipbook`, `RailBombAnimator : EnemyFlipbook` (Burst() holds the burst frame) | `RailMineArtTest` (SHA-1 of the 4-world atlas, sizes, rects, pivots, clamp-stays-put, widths, lit signatures, idle pulse <= 25%), `RailMineLaserTest` (CorePx), `RailMineThemedTest`, `RailMinePacingTest` |

Texture budgets: `WorldBackdropTest.<World>TextureBudgetBytes` measures only `Resources/Worlds/<World>` (Desert 31.3 / 32 MB) --
enemy / elite / mine atlases are NOT in it. `MineFlameArtTest` caps `Resources/Attacks`. Nothing caps enemy art today -> this
work adds its own pin (`EnemyAnimTest`, per-world cap) instead of touching the backdrop budgets.

## 2. Method (the boss round-2 recipe)

The approved still is never redrawn. `Bosses/src~/anim/rig.py` (re-used as is): the still is cut into parts (polygon x
opaque pixels, pivot, parent, z), each part is RotSprite-transformed per pose, holes are back-filled from the core in shadow,
and FX are pixel-stepped (orbs, rings, sparks, bolts, shards). Same silhouette, palette, registration in every frame.
New for enemies (`SP/pl/enemy_anim/`, installed to `Art/Enemies/src~/anim/`):

* **Live flames** (`flames.py`): the drawn flames are lifted off the still (flight cells differ ONLY below the nozzles, so
  the flame mask = flight-cell pixels outside the hull's parked silhouette / below the bell) and re-drawn every frame as a
  pixel-stepped tongue per nozzle in the flame's OWN sampled ramp (white core -> hot -> mid -> edge), length / width /
  lick / side-wobble / detached sparks from a seeded noise loop (seamless over the idle loop). Exhaust glow at each bell
  pulses with the flame length. Tell: flames gutter low; fire: flare long; recoil: settle.
* **Spinning parts**: rotors / fans / cores / drills turn by their symmetry step (e.g. 4-blade fan: 90 deg over the loop).
* **Pink rule**: attack glows use the world's `WorldCue` colour -- pink ONLY in Space (code rule since 2026-10-11:
  `WorldCue`, `HostileShotPalette` header; "no pink on any rail mine" outside Space). Every non-Space frame passes the
  boss `clamp_pink` (hue 276..358 margin for ASTC drift). Bodies keep their own palette; no atom hues added.
* PixelLab: one comparison call (`animate-with-text-v3` on the frost big, native 256) logged to `calls.tsv`; the rig
  stays primary because PixelLab re-paints details (the boss test drifted the face / spikes).

## 3. Frame layouts (new, additive: old strips stay for codex, fallbacks and the pinned tests)

**Elites** -- companion `<key>_anim.png` (+ `<key>_lights_anim.png`, the lights cut with the same parts / poses), a GRID of
384 px cells (7 across, <= 4096), appended after the strip's cells:
`idle 0..15 | tell 0..5 | fire 0..2 | recoil 0..2` (28 cells). Def gains `cells.flightLoop` -> the 16 anim cells,
`tellLoop` (played by tell progress `attackClock / TellSeconds`, last 2 trembling), `actionLoop` (fire then hold the
last fire cell while the action lasts) and `recoilLoop` (played once after the attack ends). Nozzle `offsets` written per
new cell (bells move with their part). With drawn tell/action the procedural muzzle glows stay ON (the drawn charge is the
body's; the shot cue keeps its glow) -- `EliteShip` n-muzzles condition changes to `tell < 0 || action < 0 || drawnAnim`.
Bank / damaged / parked / lift-off cells unchanged.

**Bigs** -- `Resources/Enemies/Anim/<world>_big_anim.png`, 320 px cells (the 256 body at a 1.25 margin, BossAnim's rule),
12 across: `idle 0..11 | tell 0..7 | fire 0..3 | recoil 0..3 | hit` (29 cells, 3840 x 960). `EnemyAnim` (new) slices it;
`EnemyFlipbook` plays it when present: idle 12 x 3 ticks, Periodic / Windup tell by progress (last 3 tremble), Release
fire 1,1,2,2 then recoil 2,2,3,3, hit flash cell. The 7-cell strip stays (codex, `EnemyRosterTest`).

**Rail mines** -- `Resources/Enemies/Mines/<world>_mine_anim.png`, uniform cells with ONE pivot per world (the body
centre carried by the clamp, which never moves): `idle 0..11 | arm 0..7` (20 cells). Burst / hit keep the old atlas
column (pinned). `RailMineArt.Flipbook` -> `RailMineArt.Anim(world)`; `EnemyFlipbook` mine path loops arm 0..7 while near /
in windup. ASTC 4x4 (crisp enough at 2 atlas px per screen px; the old atlases stay uncompressed + SHA-pinned).

## 4. Picks ("some", per the user) and what moves

Bigs (all 7: the biggest bodies on the board, 4-frame idles today):
| world | enemy | idle | attack (tell / fire / recoil) |
|---|---|---|---|
| Space | Bastion | 3 thruster flames lick, antennae sway, side armour pods breathe, pink cage core pulses | cage charges pink, flames gutter; flash + kick |
| Frost | Glacier Golem | ice fists swing / pump, shoulder crystal crowns sway, chest core pulses | fists draw back + up, mouth core charges ice-white; fists punch down |
| Verdant | Bloom Maw | petal wings open / close (keeps its flap), leaf fronds sway, jaw chews, lime buds pulse | wings spread, jaw gapes, jade charge; snap |
| Ember | Magma Skull | jaw chomps, horns flex, lava cracks pulse, eyes flare | jaw drops, maw fills amber; roar kick |
| Tide | Nautilus Bulwark | antenna feelers curl, side cannons bob, eyes / mouth glow pulse | cannons draw back, mouth charges aqua; recoil |
| Storm | Cloud Whale | wings beat, tesla coils crackle (arcs), tail-fins | coils charge white-violet, wings lift; discharge |
| Desert | Sandbarge | 4 fan rotors SPIN, drill nose turns, sun core pulses | drill spins up, core charges sun-white; flash |

Elites (2 a world: the ones with visible limbs / engines):
| world | elite | what moves |
|---|---|---|
| Space | Orbit Reaver | crescent horn-claws pinch open / shut, 4 flames lick; tell: claws spread wide, eyes charge pink |
| Space | Singularity Hauler | front grab-claws open / close, 4 flames; tell: claws open, cage core charges |
| Frost | Rimebreaker | side ice claws flex, crystal prow shimmer, 3 flames; tell: claws rear back |
| Frost | Whiteout Sentinel | ice-blade crown fans out / in, 3 flames; tell: blades flare |
| Verdant | Thornlash | both curled vine whips lash (curl rig), 2 flames; tell: whips coil back, fire: crack forward |
| Verdant | Leafblade | scythe leaf-wings flex, root tendrils sway, 2 flames; tell: wings rise |
| Ember | Kilnback | bone rib-claws flex, carapace lobes breathe, furnace grate pulses, 5 flames; tell: lobes open, furnace flares |
| Ember | Brass Vulture | tusk claws snap, horned turrets turn, 2 flames; tell: turrets aim in |
| Tide | Thunderfin | manta wings flap, 2 flames; tell: wings lift, cells charge aqua |
| Tide | Trawler | net frame swings, side hulls bob, 2 flames |
| Storm | Skyhook Harrier | both anchor hooks swing on their chains, 3 flames; tell: hooks wind back |
| Storm | Rod Dancer | X blade-wings scissor, 3 flames; tell: blades open, rod tip arcs |
| Desert | Scorpion Walker | big claws pinch, legs step, 3 flames; tell: claws raise |
| Desert | Dune Stalker | horn mandibles open / close, blue wings flex, 2 flames |

Rail mines (all 7): idle = the core turns (snowflake / iris / coil / lens glint rotates), the lugs' lights chase round
the shell, the shell ticks a few degrees on its clamp (clamp never moves), Ember's cracks pulse, Verdant's vines creep;
arm = the charge-up: core brightens in steps, halo ring pulses outward, arcs / shards crackle in the world cue, lugs
blink fast.

## 5. Review gate and order

1. Test ONE: Ember Kilnback (elite: claws + 5 flames) -> check frames, flames, clipping, pink -> then scale.
2. Per world: `SP/pl/out2/anim_<world>_<enemy>/r1_0.gif` (2x, dark bg: idle x2, tell, fire, recoil, idle) and `r1_1.png`
   (frame sheet), keys appended to `READY.txt` one line a world; newest copy opened from `SP/pl/show/`.
3. After approval: install atlases + `EnemyAnim.cs`, `EliteArt` grid companion, `EliteCells` loops, `EnemyFlipbook` /
   `RailMineArt` anim paths, `EnemyAnimTest` (layouts, frame counts, pivots, no pink outside Space, clamp still, memory
   cap), adjust the pinned tests on principle; CI via `unity-tests.yml`.

Memory (ASTC 6x6 elites / bigs, 4x4 mines; loaded only for the world in play):
elite 2688x1536 ~1.8 MB + lights ~1.8 MB; big 3840x960 ~1.6 MB; mine ~1.2 MB -> per world ~2 x 3.6 + 1.6 + 1.2 ~= 10 MB
worst case if both elites are resident.
