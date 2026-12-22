---
name: add-world
description: Add a whole new planet world to Pause (the next world after Spire, world index 8; worlds 1-7 are Frost, Verdant, Ember, Tide, Storm, Desert, Spire) as an ordered, executable playbook for the coordinator -- brief, planet rotation + planetfall + lift-off, how the last live world hands over to the Space loop, story-first backdrops (plan.png approved before painting, Codex-painted 896x4096 loops, seams, props, alive loops, climb/altitude bands, Atlas Log cards), the 11-enemy roster + behaviours + death strips + mines, THEMED ATTACKS in the world's cue colour (pink only in Space), boss (atlas, rich animation, shots, card, damage, death), rails, elites and docks, authored death sounds, Atlas Log/menus/dev/leaderboards, the release switch, tests, PR/CI process and gates. Use when the user says "start World N", "add a new world / planet", "what does a world need", or when auditing that an existing world missed a piece. Backdrop grounds go to Codex; props and animations to PixelLab; code/tests to Sonnet subagents.
---

# Add a world

A world in Pause is **a re-theme of `gameS1`**, not a scene: a `WorldTheme`
entry, a backdrop spec + director, an enemy roster, a boss, rails, a
planetfall/lift-off pair and a pile of art. Frost (1) to Spire (7) were each added
one at a time by a coordinator (Claude) who gave art to Codex / the art APIs and
code/tests to subagents. This skill is that experience as a playbook; the Spire
build (Dec 2026, the climb tower) taught the hardest lessons and they are written in as rules. Companion
files (read them when the phase says so):

| File | What it is |
| --- | --- |
| `checklist.md` | The file-by-file touch list, the per-phase definition of done, and the world release gate -- tick it as you go |
| `art-briefs.md` | Reusable prompt templates (planet, backdrop story + paint, props, loops, enemy strips, deaths, elites, boss, damage, rails, sounds, attack art, fix passes) |
| `world-brief-template.md` | The **one-page brief template** for Phase 0 (`world-5-6-briefs.md` is a leftover redirect stub: delete it) |
| `docs/world-attacks-design.md`, `world-attacks-art.md`, `world-attack-colors.md`, `world-attacks-codex-prompts.md`, `world-attacks-implementation-plan.md`, `world-attacks-audit.md` (repo `docs/`) | **THEMED ATTACKS**: the attack for every enemy/elite/boss/mine, the cue-colour and fairness contracts, the attack art list, the build plan. Read before Phase 12b |
| `docs/altitude-change.md`, `docs/planet-skip.md`, `docs/desert-world-plan.md`, `docs/enemy-hp-bars.md`, `docs/elites/elite-scripts.md` (repo `docs/`) | The altitude / climb system, the orbit slingshot, the Desert plan (the last full worked plan), enemy HP and the pause attack, authored elite scripts |
| `scripts/` | `world_audit.sh` (what a world touches), `run_codex.sh`, `contact_sheet.py`, and pre-flight verifiers that reproduce the Unity tests' numbers on art before it is wired: `verify_backdrop_tiles.py` (story loops: size, wrap, stitch lines, p90, hue, atlases), `verify_enemy_strip.py`, `verify_planetfall_art.py`, `verify_boss_art.py`, `verify_wavs.py`, `verify_attack_art.py` |

Path note: `scripts/<tool>` in this skill means `.claude/skills/add-world/scripts/<tool>`,
except **`scripts/unity-batch.sh`**, which is the repo's own machine-wide Unity wrapper
(run from any workspace root).

Unity: `/Applications/Unity/Hub/Editor/6000.3.23f1/Unity.app/Contents/MacOS/Unity`.
Project root is the inner `Pause/`; code is under `Pause/Assets/Scripts/`, tests
under `Pause/Assets/Editor/Tests/`. `<World>` = display name ("Spire"), `<w>` =
lower-case key ("spire"), `N` = world index (Space 0, Frost 1, Verdant 2, Ember 3,
Tide 4, Storm 5, Desert 6, **Spire 7**; the next new world is **8**). Tide, Storm and Desert
are live in every build (their old release flags are gone); Spire is the only world that has
a release switch today (section 4, Phase 10).

## 0. How the coordinator works (read first)

- **Roles.** The coordinator (you) writes briefs, launches jobs, audits every
  output (numbers *and* by opening the images), integrates, and talks to the
  user. Code/tests = Claude subagents spawned with `model: sonnet` (Sonnet 5.5 only: never opus/fable),
  told to use the `add-elite-ship` skill for elites. Never do feature work in the main chat.
  Found a bug on the way (capture, audit, review)? Spawn a fix agent and open the fix PR now, do not just list it.
- **Who makes which art (user rules, Oct-Dec 2026).**
  - **Backdrop grounds and skies = Codex only** (hi-res, crisp pixel art on a 4 px grid, never photoreal).
    PixelLab and Retro Diffusion painted Spire's first tiles and the user rejected them ("they don't do a good job"). If Codex image
    generation is unavailable, **hold the backdrop job** and do only non-painting work meanwhile.
  - **Props placed on a backdrop** (a bridge, a tower, a lamp, a machine) and **animations/loops** can come from **PixelLab**
    (key in the repo `.env`, never printed); stills for enemies/ships/UI from Retro Diffusion or PixelLab. Code may tint, align,
    composite and measure art; it must not draw art. Keep every generated image (raw folders), price a batch first, one retry per asset.
  - **Style references for new units**: Eventide Bastion (`Art/Enemies/Elite/Space/space_elite_eventide_bastion.png`) and Paragon
    (`Art/Resources/ShipArt/Paragon/src~/ship_alone.png`) plus the world's own approved pieces; one pipeline, palette and pixel scale per asset class.
  - **Neon pixel art is the bar** (approved Space planet set and in-game art); never present the Oct-3 "Akira cel" samples as reference.
- **Codex CLI preflight (before every world, and before any job).** `codex --version` (0.179.0 on Dec 21), `codex login status`.
  Models: art/coding jobs `-m gpt-5.6-luna`; plan and PR review `-m gpt-6.2-astra` read-only. Headless flags:
  `codex exec --skip-git-repo-check -s workspace-write -C <dir> -m <model> ... < /dev/null` (`--full-auto` is rejected; **always give it a stdin** (the prompt via `-`, or `< /dev/null`): a job hung
  2 h on "Reading additional input from stdin"). Run one Codex job at a time through the repo's lock script `scripts/codex-art.sh` (mkdir lock slots, default 3: `CODEX_SLOTS=1` for one; `scripts/run_codex.sh` sets it). **Image generation needs a paid ChatGPT plan and has its own
  cap**: probe with a tiny image-gen call first; a Free-plan login has no `image_gen` tool at all (Dec 21), and a 429 `usage_limit_reached` carries its own `resets_at`
  (the text limits can be free while images are capped). Missing tool or cap: hold the backdrop jobs and say so. A usage-limit hit stops a job mid-run; wait for the reset, relaunch the
  *same prompt* in the *same workspace*. `-i` image refs resolve relative to the shell's cwd, not `-C`: pass absolute paths. The launcher's "completed" notice is not the run finishing:
  check `pgrep -f 'codex exec'` and the `-o` last-message file, and look at the output folder before calling a run stuck. Codex cannot be messaged mid-run.
- **One workspace + one bookmark + one PR per change.** The repo is jj (load `jj-sensei:wisdom` before any VC command; `jj git fetch` needs `PATH=/opt/homebrew/bin`).
  Each job/agent gets its own jj workspace under `/Volumes/DeveloperStorage/workspaces/Pause/ws-<name>` on fresh `master@origin`. **Never edit the main checkout**
  (it stays clean on master; Codex and the user use it) and never touch other sessions' workspaces. Bundle follow-ups into the one open PR (no splitting, version bump included); parallel agents
  get disjoint files on their own bookmarks that the coordinator folds in.
- **PR gate (every PR).** CI is the merge gate and runs the Unity suites: agents push and wait, they do not run suites locally (local Unity only when CI cannot verify the change -- captures,
  memory/perf, kill cam, builds -- one Unity at a time, `UNITY_BATCH_MAX_JOBS=1`, warm Library clone). Parallel PRs queue for the single Unity CI seat, so 30-50 min runs are normal and a concurrency group keeps only
  one pending run (a newer pending cancels the older: re-run cancelled ones one at a time). **Merge only when every check has concluded success; a pending or queued check is not green.** Every PR also gets a review:
  `tools/codex-pr-review.sh <N>` (astra, writes `reviews/pr-<N>-astra.md`), or, when Codex is out of tokens, the `code-review` skill at level **high** on the PR number; apply the real findings, and put a `## Review`
  section (what was found, applied, declined and why) in the PR body. PR bodies and commits carry no Claude attribution lines (user rule). Open new PRs against master, not stacked bases (GitHub merges stacked PRs into their bases).
- **User touchpoints.** (1) Phase 0: the user approves the *direction* (palette, hook, boss concept, names). (2) **Backdrops: the story + plan.png of every ground set before any painting** (Phase 2a),
  then the painted candidates. (3) After every other art output: open the PNGs / a contact sheet and give an **honest critique** (what is strong, what is weak, the measured numbers, what you will fix); art agents
  **show candidates and wait for the user's pick before pushing** (the Frost batch's "no approval gate" was one batch only). (4) The release gate. Never hand over a demo build unless it was built from a freshly
  fetched origin master and the report names the commit. No phone install unless the user says so (dev APK `BuildScript.BuildAndroidDev`; adb serial in the `pause-build-run` memory).
- **The user authors the world's backdrop/ambient/music sounds himself.** Do not generate those (Spire's Ascent Protocol and Regal Glitch are his). `WorldTheme.musicResource` stays `""` until he drops a track in;
  then add its `WorldMusic.LoopOutSeconds` entry. Enemy/elite *death cues and screams* are ours (Phase 8) and are **mandatory**: there is no synthesized fallback, a roster/elite key with no WAVs is silent and
  `EnemyDeathAudioTest` fails. Every other sound we make is noise/impact/material based: never a beep, chirp, blip or coin.
- **Performance is top priority.** 60 fps on phones for a whole run; pools bounded and cleaned at run end, no per-frame allocations or material instancing, no GPU readbacks in fights, new art packed so it batches,
  and a soak test that flies the world. A level-end slowdown/crash (Nov 22) held every release until it was fixed.
- **Every screen must adapt.** Layouts are dynamic for tall phones (~9:20), 9:16, tablets 3:4 and foldable covers (Flip 7 cover ~1:1.1, 948x1048); captures are 1080x2520 and 948x1048.

## 1. Anatomy of a world

### 1a. Runtime pieces (code)

| Piece | File(s) (`Pause/Assets/Scripts/...`) | What it does |
| --- | --- | --- |
| `WorldTheme`, `WorldManager.Worlds[]` | `Worlds/WorldTheme.cs`, `Worlds/WorldManager.cs` | The world list **is the order**. Index = world number; `speedRampPerSecond` / `enemyRampScale` set pace; `portalColor`, `musicResource`. `LastLiveWorld`/`LiveWorldCount` come from the release chain (`SpireLive`); `PortalDestination` = next world, or `RunLoop.StartWorld` after the last. `Advance`, `OpenGateway`, `StartLoop`, `EndLevel` live here |
| Entry | `Worlds/WorldEntry.cs`, `PlayerStartWorld.cs` | A run from the menu begins with its entry; a replay does not. The start world is the furthest reached or the Options pick |
| Planet + planetfall | `Worlds/PlanetFlipbooks.cs`, `PlanetSpin` shader, `Worlds/Planetfall/Planetfall.cs`, `PlanetfallDef.cs` (`PlanetfallCatalog.All`), `PlanetfallArt.cs`, `PlanetfallTimeline.cs`, `LegPlanet.cs` | **One planet art per world**: the 16-view rotation sheet `Worlds/Dock/<w>_rot_bare` (4096x4096, 4x4) turned by `PlanetSpin` is the only planet the game draws (Dock, Space teasers, the flight's planet ahead, planetfall, lift-off, kill cam). The arrival: the planet drifts into the *Space* backdrop, the ship touches it, dives through two cloud decks, `WorldManager.Advance(false)` switches the world under the clouds, breakthrough. `PlanetfallCatalog.For(from,to,loop)` -> only `to == from+1`, never a loop |
| Lift-off, slingshot | `Worlds/Planetfall/Liftoff.cs`, `LiftoffDef.cs` (`LiftoffCatalog.Defs`), `LiftoffTimeline.cs`, `Worlds/OrbitSling.cs`, `PlanetSkip.cs` | The departure: after the boss the ship climbs through the *departed* world's clouds (its own planetfall art backwards), a calm interlude flight with a skirmish to the next planet (`LegPlanet`), then `Gateway()` -> `OpenGateway()` (next planetfall) or, for the last live world, the loop **portal**. Outlast PORTAL DANGER 10 and the waiting planet slings the ship past to the world after it (`docs/planet-skip.md`: a new world is a row in that table) |
| Transition guard | `Worlds/WorldTransition.cs` | `InProgress` is *derived* from the live Planetfall/Liftoff/portal; reusing them needs no registration; a brand-new kind of transition must read here |
| Loop rules | `Worlds/LoopRules.cs` (`RunLoop`, `LoopDifficulty`) | Everything that scales per loop; reads `LeaderboardBoards.WorldsPerLoop` |
| Altitude / climb | `Worlds/Altitude/*` (`AltitudePass`, `ClimbPass`, `ClimbTuning`), `Worlds/Backdrop/AltitudeChange.cs`, `WorldBackdrop.StageBand/SwapBand`, `ClimbBands`, `ClimbRoster` | Every world dives LOW before its boss (`docs/altitude-change.md`). A **climb world** (Spire) reverses it: starts low, rises through gates (level clock 65 s / 125 s of 190) with an "ASCENDING" warning, a cloud punch, a band swap under the cloud, a speed cap per band and a roster mix per band |
| Painter / rails | `Worlds/WorldPainter.cs` | `RailTextureName`, `RailBounds`, `EdgeFor`, `VisibleRailEdges`, `RailArtWorld` (a world may borrow another's rail art), shader `WorldRailRepeat` |
| Backdrop | `Worlds/Backdrop/BackdropCatalog.cs` (`Spec`, `VariantCount`), `BackdropSet.cs` (`CreateDirector`), `<World>Backdrop.cs` (`<World>Tuning`, director), `<World>Ambient.cs`/`DesertAlive.cs` (loops, `points.json`, `alive.json`), `GroundPlacement.cs`, `LandingSites.cs`, `DockGradeTable.cs`, `CloudShadows.cs`, `BackdropGrade.cs`, `FrostAmbient.cs` (`BackdropVariants`), `MenuBackdrop.cs`; importer `Editor/Tools/WorldBackdropImport.cs` | Four or five ground sets per landing (`Spec.variantSets`, up to `BackdropVariants.AbsoluteMax` 5), pieces pinned to the mid tile, cluster grammar, measured emitters, cloud ceiling, elite launch sites with per-backdrop dock tint |
| Roster | `Gameplay/Enemies/EnemyRoster.cs`, `EnemyBehaviours.cs`, `EnemyPalette.cs`, `WorldCue.cs`, `EnemyArt.cs`/`EnemyFlipbook.cs` (7-cell idle), `EnemyDeathFlipbook.cs` (3-cell death), `RailMineArt.cs`, `EnemyDensity.cs`, `EnemyHp` (curve), `HazardSize.cs`, `HostileShotPalette.cs` | The 11 standard enemies + mine; spawners pick **only from the current world**. Enemies carry HP bars (`docs/enemy-hp-bars.md`): a new world adds its `EnemyHp.WorldStep` entry and bar colour |
| Explosions / audio | `Gameplay/Weapons/TargetExplosion.cs`, `Gameplay/EnemyDeathAudio.cs` | A world material per world; authored WAVs `Resources/Audio/EnemyDeath/<key>_<n>.wav` + `_scream_<n>` |
| Elites | `Gameplay/Elites/*` (the `add-elite-ship` skill), `Art/Resources/Elites/Defs/<key>.json` | 5-6 per world: brain + authored script + attack + landing sites |
| Boss | `Bosses/BossCatalog.cs`, `BossArt.cs`, `BossEmitterTable.cs` (**generated**), `BossHearts.cs`, `BossWarning.cs`, `BossAttackFx.cs`, `BossEncounter.cs`, rich animation (`FeatureFlags.BossRichAnim`) | Index-aligned with `WorldManager.Worlds`; a world may have its own copy of the attack table (Spire's twin shares one health pool) |
| Meta | `AtlasLog/AtlasLogCatalogue.cs` (`WorldIds`, `WorldThumbTexture`), `AtlasLog/AtlasLogBackdrops.cs` (titles, `ThumbUv`), `AtlasLog/AtlasLogPanel.cs` (`MaxSections`), `UI/HudSkin.cs` + `Art/Resources/HudSkins/<World>/`, `Core/DeveloperUnlocks.cs`, `Menu/DeveloperOptions.cs`, `Core/Leaderboards/LeaderboardBoards.cs`, `Core/WorldArtPreload.cs`, `MenuBackdrop.cs` | Atlas Log (the old "Codex" screen, renamed), HUD skins, dev picker, boards, art preload, menu pool |

### 1b. Art tree

| Path (under `Pause/Assets/Art/`) | Contents |
| --- | --- |
| `Backgrounds/Resources/Worlds/Dock/<w>_rot_bare.png` (4096x4096, 16 views 4x4), `<w>_rot_far.png` (1024x1024) | The world's planet: rotation flipbook for every place the planet is shown |
| `Backgrounds/Resources/Worlds/<World>/Planetfall/` | 6 files: `<w>_planet_limb.png` 2048x1024, `_cloud_deck.png` + `_cloud_deck_dark.png` 2048x1024 (tile both axes), `_entry_fx.png` **6144x1024 (12 cells of 512x1024, pivot (256,338), no opening)**, `_breakthrough.png` 5120x1024 (5 cells), `_entry_streaks.png` 1024x2048 (tile vertically) |
| `Backgrounds/Resources/Worlds/<World>/Backdrop3/` | `v1..v4` (Spire `v1..v5`) `{sky 896x1792, mid 896x4096}.png` (+ optional far/flow, `mask.txt`, `grade.json`); atlases (landmarks, props, smoke, fires, weather, sites, docks, `life.png` + `alive.json` ...) each with `.json`; `points.json` |
| `Resources/Worlds/<World>/rail_<name>_wide_v1.png` | 725x2170 side rail |
| `Resources/HudSkins/<World>/hud_board.png` (+ home/replay panels, death plate) | the world's score board and panels |
| `Resources/Enemies/<key>.png` | 11 idle strips: 7 square cells (192 px; the big 256). The mine is a row of a mine atlas |
| `Resources/Enemies/Death/<key>.png` | 12 death strips: 3 cells (576x192; big 768x256), the mine included |
| `Resources/Elites/<World>/<key>.png` (+ `_parked/_liftoff/_death`) | 5-6 elite strips; sources in `Enemies/Elite/<World>/` |
| `Resources/Bosses/<Key>*.png` | base atlas 1920x1536, `_shots`, `_card`, `_damage`, `_damage_fx`, `_death`, rich-animation pages |
| `Resources/Attacks/<World>/`, `Resources/Weapons/Explosions.png` | themed attack atlases; one explosion row per `TargetExplosion.Kind` |
| `Worlds/<World>/{descent~,backdrop_story_v*~}/`, `Worlds/src~/story_sketch/`, `Enemies/src~/<w>_death/`, `Bosses/<Key>Damage~/` | Unity-ignored (`~`) working/staging folders: story.md + plan.png, painting scripts, sources, manifests, previews |

### 1c. Where the world order lives (everything that must move together)

`WorldManager.Worlds[]` order; `EnemyRoster.WorldKeys`; `BossCatalog.All` order; `BossEmitterTable.Worlds`; `BossAttackFx` rows; `RailMineArt` rows;
`AtlasLogCatalogue.WorldIds`; `PlanetfallCatalog.All`; `LiftoffCatalog.Defs`; `PlanetFlipbooks.Names`; `EnemyDensity.PilotLoadAt*Speed`; `EnemyHp.WorldStep`; `BossWarning.Accents`;
`TargetExplosion.Kind` rows; `WorldCue` arrays; `AtlasLogPanel.MaxSections` (a chip per world plus BOSSES: **9 today, so world 8 needs 10**); `BackdropVariants.ShippedWorlds`.
Run `scripts/world_audit.sh Spire <World>` after the scaffold to list every one still missing (section 2 of its output is the hard-coded-count list).

## 2. Constraints (the rules a world must keep)

1. **Enemies never use the player's red** (`#D8232C/#86121F/#FF5B45`; hue 345..15 at saturation > .5). Tests: `EnemyRosterTest.PaletteCompliance` (< 2% of texels), `palette.env` checked against `EnemyPalette`.
2. **Pink belongs to Space only** (user, Oct 11). Every other world's shots, beams, hazards, telegraphs, impacts and warning banner use **that world's own cue colour** (`WorldCue`, `docs/world-attack-colors.md`:
   Frost icy white-cyan, Verdant jade, Ember amber-white, Tide aqua-white, Storm white-violet, Desert sun-white/gold, Spire pale cobalt). Pickups own cyan 178, green 82, violet 259, amber 37 and the pause atom's red ~7:
   a world cue or palette that sits on one of those, or on the player's red, hurts readability -- decide this in Phase 0. Enemy bodies carry no pink either (sun-white/world-light cores).
3. Each world has its **own palette family on a dark base**, multi-colour and sensible for the place (dark base + material colours + one electric hue + 1-2 accents, light per variant day/dusk/night), not one ramp. It must not collide with the others or with the pickup hues.
4. **Staging**: art is generated into `~` folders (Unity ignores them, so `UnusedAssetGuardTest` sees no orphans); anything under a `Resources/` folder is a root and ships. **Delete superseded art in the same change that wires the new art, never before.**
5. **Never edit Codex's art by hand** (sources, `~` folders): ask for a redo. Exceptions: deterministic repairs that use only existing pixels (a row shift, a measured recolour), with the original saved first.
6. Don't touch the PAUSE logo, HapticGate splash, or other worlds' art/tests except to extend lists.
7. **`.meta` churn**: commit `.meta` only for **new** files; Unity rewrites others (boss cards, importer-set textures): don't commit those.
8. Neon pixel art, nearest-neighbour only, no blur, no photoreal (`docs/art-style.md`). **No outlines or borders on enemy ships** (the pale outline was tried on Tide/Desert and dropped Oct 19; fix readability with colour, light rims and animation; thin dark keylines on warning beams and projectiles are fine). **Visibility fixes for attacks: brighter colour and animation, never big borders or halos.**
9. **No space imagery** in planet backdrops: the ship is at *atmosphere level* looking straight down.
10. **THEMED ATTACKS (user requirement, applies to every world).** "The attack patterns for each world should match the enemies there ... frost: ice attacks and blasts; fire: flame throwers, fire lasers; water: surf waves, water guns, thunder;
    forest: vines, leaves, tree trunks." A world is **not done** while its shooters fire Space's darts. Every enemy, elite, boss and mine gets an attack whose shape, motion, trail, impact and sound match its material, in the
    world's cue colour. Fairness: an instant-hit hazard (cone, column, band, ring, strike) needs a >= .7 s tell, a drawn footprint >= .4 s before it is live and a >= 1.4 u safe corridor; budgets are held by a dodge-bot hit-rate test. See `docs/world-attacks-design.md`.
11. **Cohesion: one story, real scale, one light.** Every generated piece belongs to its world's story and its scale and light; things grow out of their setting, never pasted on like a sticker. The first Spire planet put a giant tower on a swirly gas planet "like a sticker, islands floating in space" and was rejected.
12. **Friendly fire exists**: anything that shoots, fires a laser or makes a hazard can hurt other enemies. Elites and enemies stay in the fight zone below the scoreboard.

## 3. Phase map

Owners: **C** = Codex job, **P** = PixelLab/art-API job, **A** = Claude subagent, **Y** = you (coordinator), **U** = user. Hours are wall-clock estimates; Codex image limits can add half a day.

| # | Phase | Owner | Needs | Can run alongside | Est. |
| --- | --- | --- | --- | --- | --- |
| 0 | World brief | Y + U | -- | -- | 0.5 h + user |
| 1 | Planet rotation sheet + planetfall/lift-off art | C + P | 0 | 2, 9 | 2-4 h |
| 2a | Backdrop story.md + plan.png per set (user approves) | Y + U | 0 | 1, 3 | 1-2 h + user |
| 2b | Backdrop painting: sections, stitch, finish (per set) | C | 2a | 3 | 3-6 h per set |
| 2c | Props (PixelLab) + weather/sites/docks atlases | P + C | 2b | 3 | 2-4 h |
| 2d | Alive loops, anchored on painted emitters | P | 2c | 4 | 2-4 h |
| 3 | Enemy idle strips x11 (+ mine row) (+ fix pass) | C/P | 0 | 1, 2 | 2-4 h (+1.5) |
| 4 | Enemy death strips x12 | C/P | 3 | 2d | 1.5-2.5 h |
| 5 | Rails | C | 2b | any | 0.5-1 h |
| 6 | Boss: atlas, shots, card, damage, death, rich animation | C/P | 0 | 7 | 4-8 h |
| 7 | Elites x5-6 (+ docks, hull lights) | C | 0, 2c | 6 | 3-5 h |
| 8 | Death sounds + screams | C | 3, 7 | any | 1-2 h (+1 revision) |
| 9 | Scaffold: the world exists (code) | A | 0 | 1-8 | 3-5 h |
| 10 | Planetfall / lift-off / loop wiring + release switch | A | 1, 9 | 11 | 3-5 h |
| 11 | Backdrop wiring (director, masks, emitters, sites, import, bands) | A | 2d, 9 | 12 | 6-10 h |
| 12 | Roster, behaviours, mines, explosion kind, density, HP | A | 3, 4, 8, 9 | 11 | 4-6 h |
| 12b | **THEMED ATTACKS** (skins, hazards, boss signature attacks, sounds) | C (attack art) + A | 3, 6, 7, 12 | 13 | 6-8 h + art |
| 13 | Boss wiring (catalog, emitters, hearts, fx row, damage/death, rich anim) | A | 6, 9 | 11 | 3-5 h |
| 14 | Elite wiring (`add-elite-ship`, landing kinds, dock tint) | A | 7, 11 | 13 | 1-2 h each |
| 15 | Audio hookup + tests | A | 8, 12, 14 | -- | 1-2 h |
| 16 | Meta: Atlas Log cards, HUD skins, menus, dev, boards, docs, store texts | A | 9-14 | -- | 2-4 h |
| 17 | Soak, readability sweep, device vet, release gate | A + Y + U | all | -- | 4-8 h |

Work on **one world at a time**. Run Codex jobs one at a time; code agents may run in parallel on disjoint files. Start Phase 9 on day one.

## 4. The phases

Every phase lists: **Do**, **Accept** (numbers a test or script checks), **Show** (what the user sees). Prompts live in `art-briefs.md`; the file-level touch list is in `checklist.md`.

### Phase 0 -- World brief (you + the user)

Write the brief once (the template is `world-brief-template.md`; Spire's was `.claude/spire/brief.md`), keep it in the scratchpad and paste its slots into every job prompt (`art-briefs.md` "Slots"); add the world to
`docs/art-production-queue.md`. Get a yes on the **direction** only:

1. **Name, order, setting.** Index N, the planet's look from orbit and its **one-sentence story** (who lives there, what happened, what the ship flies over), what the ship flies over at atmosphere level, the ground sets
   (4, or 5 for a climb world) with their names and time of day (declare the night set).
2. **Palette.** Dark base + material colours + one electric hue + accents, an explicit collision check against the other worlds, the pickup hues and the world cue colour (`WorldCue`). Name the world's **enemy light**
   (`EnemyPalette.Theme.light`) and **boss flash/heart/warning colours**.
3. **Hook** (optional mechanic or altitude shape): art-only, a normal low pass, or a **climb** (Spire). A mechanic is a new system: scope it, test it, keep it out of the critical path.
4. **Roster of 12** (11 idle strips + the mine): alien, big, chaser, fighter_1..4, mine, 4 rocks (one floating). Name, silhouette, movement, shoots?, counter (`docs/enemy-behaviours.md`).
5. **5-6 elites**: name, role (brain), authored script, attack idea, launch-site kind.
6. **Boss**: concept, 3 attack parts, silhouette within the 384 cell, any twin/phase idea.
7. **Difficulty tier**: `speedRampPerSecond`, `enemyRampScale` (the last worlds step +.0002 / +.15: Desert .00425 / 1.80, Spire .00445 / 1.95), pilot load, HP step.
8. **Sound identity** for deaths/screams.
9. **Themed attacks** (constraint 10): per unit, one line: name, primitive (`Shot`, `Lob`, `Laser`, `Lunge`, `Ring`, `Sling`, `Fuse`... or the new cone/jet, band/wave, ring/blast, lane strike, lash), tell, counter, cue colour. A world whose attack column repeats another world's is not accepted.

**Accept:** the user answered the open questions (or said "your call"). **Show:** the one-page brief + 2-3 reference sentences, not art.

### Phase 1 -- Planet rotation, planetfall and lift-off art

The planet art serves **two** sequences (this world's approach + dive from the previous world's lift-off, and its own lift-off) and is seen in space first, then the horizon (limb), then the cloud decks.

**Do**

1. **Rotation sheet.** `Worlds/Dock/<w>_rot_bare.png`: 16 views of one full turn in a 4x4 atlas (4096x4096, 1024 px frames, frame 1 top-left, row-major) and `<w>_rot_far.png` (1024x1024, the same frames at 256). The `PlanetSpin` shader wraps the frames on a **sphere and clips outside the disc**: anything drawn
   **past the rim slides round the rim and reads as an overlay**, anything painted on the face reads flat. A tall landmark (Spire's tower) must therefore be **its own sprite on the spin axis / pole**, not paint on the face. Distinct silhouette from the other planets. Compare the rotation gif with Frost's
   (and Desert's) before shipping; check it in the game's flight (`WorldPlanetTest`, `DockPlanetTest`). There is no static `<w>_planet.png` any more (deleted Dec 14).
2. **Planetfall set** (6 files, sizes above), made by Codex with the other worlds' finished files as absolute-path `-i` references. The cloud decks continue into the backdrop's ceiling weather (colour and brightness match) and the cloud-break hand-off must not flash a different colour.
3. **Entry fire = the shared 12-cell strip, never a bespoke fireball.** Same format as Frost's: `<w>_entry_fx.png` 6144x1024, 12 cells of 512x1024, hull pivot (256, 338), hull fit ~147 px, **no opening** cut in the plasma (`entryFrames = 12`, `entryHolePx 147`, `entryHoleX = null`). A PixelLab edit/recolour of an existing world's strip works (Spire's is an icy-white recolour of the Frost-style fire, #711); a thin S-ribbon is rejected.
   Tune the entry `heat`/`flash` colours to the cloud-break hand-off so the dive shows no colour pop. **Delete the old strip in the same commit** that installs the new one.
4. Verify: `python3 scripts/verify_planetfall_art.py <Planetfall dir> <w> [--dock <Dock dir>]` (sizes, tile seams, 12 non-empty cells, clipping, rotation sheet) and prints the numbers `PlanetfallDef` needs. Open the preview gifs; critique; commit.

**Accept:** verifier PASS; files at exact sizes; hues >= 22 degrees from the player's red. **Show:** the rotation gif beside Frost's, a contact sheet of the six files, the entry-fx loop gif.

### Phase 2 -- Backdrop art (story first, painted by Codex)

The ship flies at **atmosphere level over the surface**, under a cloud ceiling. Since Nov 2026 every shipped ground is a **story loop**, not a tile recipe. Spire's first backdrop (built from this skill's old "four seamless 512x1024 tiles, A over B"
recipe) was rejected on sight: wallpaper that repeated inside one screen, stitched by squares, three different cameras. The verdict is in `reviews/spire-backdrop-review.md`; its rules are below.

**2a. Story and plan (before any painting, user approves)**

1. Per ground set write `<World>/backdrop_story_vN~/story.md` (model: `Ember/backdrop_story_v1~/story.md`: the place, who is there, what happened, terrain logic, key features and how they connect, the loop closing on one named feature, what is NOT there) and
   a `plan.png` layout sketch. **The user approves story + plan before a single pixel is painted.** Tile-recipe art reads as wallpaper ("looks so random and AI generated").
2. **One camera for the whole world: straight down, no horizon, one sun from the upper left.** What changes between bands/sets is how far away the ground is. A climb world shows the band below through gaps (smaller and hazier) instead of switching to side views of a tower; the
   tower is never drawn whole: huge-radius arcs entering from alternating sides. Banned: a calm river-like centre channel with busy zig-zag edges (Desert Nov 21); scale that makes the ground read 3-4x closer than other worlds (a roof is 14-24 px, a big shed 40-70 on the 896 loop).
3. Geography runs the whole loop (a coast, a canal, a gorge, a trestle), not even texture of same-sized things. Several sets must read as **different places at a glance**; declare which is the night set and the density (open ground ~50-75%, never busier than the quiet Desert craters).

**2b. Painting, stitching, finishing**

1. Size: **mid 896x4096** (one loop ~2 screens, aspect 4.57:1), **sky 896x1792**; far/flow optional. Painted by Codex in overlapping sections over the plan, each section given the finished edge band of its neighbour as context (so the overlap already agrees), then joined with a min-error seam
   and multi-band blend (`Art/Worlds/src~/story_sketch/`: `paint.py`, `stitch.py`, `finish.py`/`pixel_finish.py` to snap to the world's palette on a 4 px pixel grid, `install.py`). Crisp hard-edged pixel clusters on that grid, same pixel size as the other worlds, never painterly or photoreal.
2. **Never join separately generated pictures by cutting or blending.** Spire's first tiles were two unrelated 512 squares with a pasted cross to fake wrapping: every cut line stepped 1.4-7x an ordinary neighbouring row, halves differed ~30% in tone, halves were mirrored. Pixel-dither cross-fades read as noise and were rejected; inpainting a small 200 px PixelLab window gave janky stone.
3. **Seams are measured before anything ships.** Wrap: the top row against the bottom row as a step relative to the median row step; stitch lines: `BackdropSeamTest`'s measure (per row boundary and 64-column window, over 2x the neighbouring steps + 6; limit .40 of the width, side wrap .20, thin line .80) -- `scripts/verify_backdrop_tiles.py` reproduces it and
   `src~/story_sketch/seam_audit.py` adds crops. **Misaligned features are the bug the numbers miss**: Anchor Ward's lava canal jumped 14 px at the arched bridge where two chunks met, and a seam under a tower read as "something weird". Open the join at 1:1 on a phone-sized crop. Fixes, in order of preference: re-run the section so its neighbour's band is in context; a
   deterministic row shift that uses only existing pixels (rows eased back to 0 over ~400 rows, cut columns chosen per row on plain ground, crates/lamps carried whole, original kept in `~`); cover the join with a **whole prop** (reuse the tile's own drawn bridge, or a standalone PixelLab prop with clean outline and shadow, baked into the tile).
4. Brightness: p90 of HSV value inside the world's `WorldBackdropTest` caps (shipped mids sit around .24-.46, Desert and Spire at ~.55-.62; keep far enough below the enemies that the lane contrast guard passes: brightest enemy tone >= 7:1 against the lane). Add the world to `BackdropSeamTest.Worlds` (it checks `v1..v4`; extend for 5 sets).
5. **Import settings decide the on-screen resolution.** `WorldBackdropImport` whitelists each world's ground by path (Ember's, Tide's, Desert's ... `IsSpireHdTile`): a new world not listed there gets the generic 1024 backdrop-atlas cap and phones shrink the mid 4x and sky 2x ("extremely low rez": #691). Required: **mid 4096 / sky 2048 on every platform**, 896/6 px per unit, ASTC 6x6,
   and `TextureCapGuardTest` (no phone texture side over 4096). Check the on-screen texel size too: tiles are drawn at `TileZoom` (~1.18 screen px per texel at 1080 wide); a climb's low zoom made Spire's roots 1.73 px/texel (#695) -- hold it within ~15% of cruise (`ClimbPassTest`).

**2c. Props and pieces**

1. Props placed on a backdrop (a bridge, tower, gondola, lamp, machine, crate) may be **PixelLab**; they must match the backdrop's scale, light and palette and **sit in it** (roots/shadow/feathered base on real ground, never on water or floating), never pasted on.
2. Atlases (landmarks, props, pipes, fires, weather, sites, docks) are 256-cell atlases + JSON (y from the bottom), >= 14 px clear margin, p90 <= .55; weather: cloud banks for the ceiling that continue the planetfall deck, wisps, mist, palls, low alpha. Pieces are pinned to the mid tile (same scroll rate), placed by affinity mask, grown as clusters with long calm gaps.
3. **Elite docks** (user, Oct 20): tinted per backdrop so they never pop brighter than the ground (`DockGradeTable`), **one dock out at a time**, each anchored on **solid ground** (cliff, shelf, platform; never water, never floating) with a verified anchor, or no dock at all. Doors are the site's own drawn panels sliding or irising (image-generate a registered `<site>_open.png` of the same base with the hatch open and a lit bay,
   then animate cell 0 -> lamp -> wipe/iris reveal -> open -> closing with soft mist or steam in the open bay); no flat dark slabs, no flash, flare or halo at launch (one small blinking light). Assert changed pixels lie inside the hatch and the open fraction is monotonic.

**2d. Alive loops (lamps, falls, furnaces, drums, gondolas)**

1. **Every loop must make sense where it sits**, with a stated reason tied to the story, checked on an annotated placement map: water falls only where painted water meets an edge, smoke only from painted stacks, beacons only on mast/antenna tips and blinking as one system, wakes only behind moving vessels, movers follow painted cables.
2. **Anchor on the painted emitter pixel** (separate ax/ay anchors, measured on the pixels, not the manifest's nominal points; plume base within 3 px of the emitter and on opaque art). Systems that belong together share a clock (group/phase: a deck's lamps chase in steps, pylon lamps share a schedule, drums charge in sequence); loops are out of phase otherwise.
3. **No motion on things that should be static** (a ship's stern that wiggled "moved weird" and was rejected). Blink ratio brightest/darkest >= 4 (window flicker >= 2.2), particles clearly visible (2-4 px specks), smoke <= ~70% alpha, never hiding enemies/bullets. Count live loops against the other worlds (Desert 5-15, Ember 12-49, Tide 10-38 on screen; Spire had 0 until it was wired) and vet with in-game frames + gifs, not a collage.
4. Mechanisms on master: Desert-style spots (`Backdrop3/v<n>/alive.json` + `life.png/json`, `DesertAlive`) or Ember/Tide-style `overlays.json`; Spire's per-spot fps, group/phase and mover (gondola on its cable) landed in its alive-loops PR. Budget the atlases (< 20 MB, <= 4096, import 2048 point ASTC 4x4).

**2e. Install-time measurements (Phase 11)**: `ground_masks.py` (32x64 `W/B/O/C` per variant -> `mask.txt`) and `measure_points.py` (`points.json`) -- only on the pixels where smoke/lights belong.

**Accept (all of 2):** story + plan approved; `verify_backdrop_tiles.py` PASS on every set; `BackdropSeamTest`, `WorldBackdropTest`, `TextureCapGuardTest` green; manifests with measured p90; texture budget plausible (Spire: ~2.25 MB ASTC per resident set, 4.5 MB while two overlap at a swap).
**Show:** story + plan first, then in-game frames at 2 s / 10 s / 40 s of every set **built with the phone's import settings from freshly fetched origin master**, and finally a real device screenshot (1080x2520, Flip 7 cover 948x1048). Four editor seam vets once passed while the phone showed 4x-shrunk tiles: the editor's 2048 cap hid it.

### Phase 3 -- Enemy idle strips

11 strips: `<w>_alien`, `_big`, `_chaser`, `_fighter_1..4`, four rocks (`_rock_<a..d>`, one **floating**: a chunk of the world's ground that sways upright), and the mine (a row of a mine atlas, Phase 12).

**Contract per strip:** 7 square cells in one row, cell side = height (**192 px; the big 256** -> 1344x192 / 1792x256); cells 0-3 idle (one fixed anchor and scale: centroid within **3 px**, area within **+-4%** of cell 0; the hull stays put but the idle must be
**visibly alive**: >= 3% of the body's pixels change between consecutive idle cells at 12 fps -- turbines/claws/core/visor bobbing, not hull drift and not a lone glint; Spire's idle cells were redone calm after a ship's rear "moved weird"), 4-5 tell, 6 hit flash (same hull, white-hot accent, not a recolour).
>= 6 px clear margin in every cell. A light rim so it stands out of the backdrop, **no baked outline** (constraint 8) (`ReadabilitySweep` stand-out >= 10% of the footprint, aliens >= 15%).

**Detail floor (Unity-enforced; do NOT posterise):** key pose has >= 300 distinct colours (aim 1500+) and >= 3000 colour boundaries (big >= 6000); no ruler-straight vertical cut >= 29 px; nothing on a cell's outer columns.
Enemy recolours must be coherent (one hull, brass/world trim, a lit core, flames): banded "clown" recolours are rejected; a ground-up repaint with its own palette per enemy is the bar.

**Do:** pass other worlds' strips and the finished backdrop tiles as references with the Bastion/Paragon style refs; verify `verify_enemy_strip.py <strips...>` and `Art/Enemies/src~/audit_cells.py`; render `contact_sheet.py --backdrop <v1..vN/mid.png>` to judge readability on every variant; order a **fix pass** (originals saved, untouched cells byte-identical).
**Idle must not be mute** and no chaser may be special-cased in `IdleTicks`/`FlipbookIdleTicks`: every strip plays its 4 idle cells at the role's ticks.
**Quality traps (all seen):** near-static idle (< 3%); posterising; edges cut by cell borders; drift; a blown-out hit cell; stray colours from another world; margins under 6 px; bodies too dark for the backdrop; a thick black halo; rocks that read as rectangles.

**Accept:** every strip PASS in `verify_enemy_strip.py`; no off-palette reds. **Show:** contact sheet 2x on `#0b0b1a` and on a mid tile.

### Phase 4 -- Death strips

`Resources/Enemies/Death/<key>.png` for **all 12 including the mine and the big**: 3 cells (576x192; big 768x256), each at **exactly the idle cell's scale and anchor** (cell 0 centroid within 3 px of idle cell 3). Timing is fixed in `EnemyDeathFlipbook` (0.08 s flash / 0.11 s rupture / 0.20 s smoke). Cell 0 = intact enemy + white-hot starburst in the world's colours;
cell 1 = rupture; cell 2 = no hull, drifting debris/vapour/sparks; bright parts >= 6 px from the edge. Scripting them from each idle cell 3 (registered by construction, drift 0 px) worked well for Storm (`build_<w>_enemy_death.py`). Each death strip also powers the **Atlas Log triple-tap death**; an enemy without one cannot be triple-tapped.
**Accept:** `verify_enemy_strip.py --death <strip> --idle-png <idle>` PASS; `EnemyDeathFlipbookTest`. **Show:** `preview.png` + gif.

### Phase 5 -- Rails

`Resources/Worlds/<World>/rail_<name>_wide_v1.png`, **725x2170**, same structure as Space's rails, world-specific weathering and lamp colour, **vertically seamless**, transparent outside the rail. A world may reuse another's rail (`WorldPainter.RailArtWorld`; Desert borrowed Storm's and the user wanted the current rails kept) -- Spire got its own with Storm's footprint and Storm's alpha for the matte, so the rendered width matches. Keep the rail's **visibility equal to Space's** (`RailMatchTest`; a 60% dim was reverted). Measure `RailBounds` on the PNG.
**Accept:** 725 wide, tile test, `RailMatchTest`/`WorldRailTest`. **Show:** the rail over each variant.

### Phase 6 -- Boss art

The boss is **one 384x384 cell at 3.3 world units**; the hit box is the shared `BossConfig.BodyHitbox` (2.1 x 1.1).

**6a. Base set** (`Art/Resources/Bosses/`, staged first in `Art/Bosses/<Key>~/`): `<Key>.png` **1920x1536** = 5 x 4 cells of 384, all 20 non-empty (row 0 idle 0-3 + hit 4; row 1 tell0 a,b / tell1 a,b / fire 9; row 2 tell2 a,b / death 0-2; row 3 death 3-4 / retreat 0-1 / portrait), same scale and registration, **no alpha > 24 within 6 px of a cell border**;
`<Key>_shots.png` 1024x128 (bolt 0-1, shard 2-3, lane telegraph 4, beam 5-6, muzzle charge 7); `<Key>_card.png` 1024x288. Design around **three named firing parts**, each with a drawn tell pose. Redraw sheets at native resolution (Spire's first sheets were upscaled and soft).
**6b. Damage + fx + death:** 5 hearts -> 4 damage stages and "make the last 2 frames way more damaged": `_damage.png` 768x1536 (2 columns x 4 rows, registered to the pristine idle cell, real cut holes), `_damage_fx.png` 2304x768 (bold smoke row, electrical row), `_death.png` 2304x384 (6 cells).
**6c. Rich animation:** every boss plays ~75-100 PixelLab frames (idle, drift, hurt, enrage, per-attack windup/fire/recover) behind `FeatureFlags.BossRichAnim` (`boss_rich_anim`, docs in its header; packed pages measured for muzzles). Boss damage is exactly the heart tiers with ~0.25 s i-frames only where the rules say; do not add per-firing caps.
**Accept:** `verify_boss_art.py <Bosses dir> <Key>`; late stages dramatic. **Show:** damage sheet with fx, death gif, the card.

### Phase 7 -- Elite art

5-6 elites (Frost 5, Ember 6; Verdant has only 1 -- do not copy that). Layout per the `add-elite-ship` skill, 192 cells, hull ~100-120 px wide, >= 16 px margin, distinct silhouettes **and** roles, optional `_parked`, `_liftoff`, `_death`; shrink big hulls (floors 1.5/1.7), animate **all engines when damaged** (a painted-flame damaged cell is rejected: erase the flames and ship a damaged burn loop), and add animated hull lights. Docks: Phase 2c.
Elite rules the design already encodes (`docs/elites/elite-scripts.md`): max **1 alive**, no follow-the-player brain, **authored scripts** (entrance, fixed phase-1 loop, phase-2 pattern, last-heart desperation, warned exit; randomness only in small aim offsets), on screen >= ~80% of the fight (turn at the edge, flinch instead of hide), AttackRate ~1.2, armoured 5 hearts / others 3, escape costs half the score, a boss arrival destroys elites with no penalty. De-clone roles within a world (strafers, pendulum casters).
**Accept:** `EnemyRosterTest.CellsHoldOnePoseEach` rules (`verify_enemy_strip.py --frames 7`). **Show:** contact sheet + hover/bank gif + a gameplay clip of each elite's fight.

### Phase 8 -- Death sounds and screams

Authored WAVs for **every roster key and every elite**: `<key>_0/_1/_2.wav` and, **only for units with a living occupant or creatures**, `<key>_scream_0/_1/_2.wav`. Scripts in `Audio/EnemyDeathSrc~/` (`build_<w>_sounds.py`; model: `build_verdant_ember_sounds.py` + `build_revision.py`). Reuse donors via `EnemyDeathAudio.DeathAlias` + one authored thin layer where a donor fits (`docs/storm-sounds.md`).
Rules (the user hit each bug): **not beepy** (no sustained pure tones, sine sweeps above 1.5 kHz, square chirps, coin/alarm-like), round and low (centroid < 1.8 kHz, bigs < 900 Hz, < 12% above 4 kHz), soft 2-8 ms attacks, layered (thump + material + detail + 80-250 ms room); mono 44.1 kHz 16-bit; deterministic seeds. **Loudness is perceived**: A-weighted loudest 50 ms within +-1.5 dB of **-15** (bigs/elites up to 2 dB louder). Screams: 0.7-1.2 s (elites 1.0-1.3 s), radio-filtered, centroid < 1.5-1.7 kHz, < 8% above 3.5 kHz, peak -9 dBFS (`ScreamVolume` .5). Every cue a believable physical/organic event for *that* unit.
Boss damage/death sounds are a known gap for every world; `EnemyDeathAudio.ScreamBorrow` stays empty without the user's go. Never produce backdrop/ambient/music.
**Accept:** `verify_wavs.py <EnemyDeath dir> <w>_ --big <names>` PASS; `EnemyDeathAudioTest`. **Show:** the audition WAV and sheet; say which cues need ear-tuning (you cannot listen).

### Phase 9 -- Scaffold: the world exists (Claude agent)

Own workspace + bookmark `feat/world-<w>`. Goal: the world compiles, is in every list, count-parameterised tests pass with placeholders (Spire's scaffold, #672, is the model: stand-ins named in one `SpireStandIn` class so each can be replaced and tracked). Because `Worlds` gets the entry before its art exists, **nothing reaches the live chain until the release switch (Phase 10) is flipped**.

1. `WorldManager.Worlds` entry (`displayName`, `resourceFolder`, `musicResource = ""`, `portalColor` (never red), `speedRampPerSecond`, `enemyRampScale`); check `DifficultyRetuneTest`, `WorldPaceTest` (boss met between HUD 32 and 35; every phase incl. Chaos before the boss), `SpeedCapTest`; update header comments.
2. `EnemyRoster.WorldKeys`, `AtlasLogCatalogue.WorldIds`, `BossEmitterTable` (empty now, regenerated in Phase 13), `BackdropSet.CreateDirector` case, `PlanetFlipbooks.Names`, `WorldPainter` (rail name/bounds/edges), `WorldCue`, `BackdropVariants.ShippedWorlds`, `WorldArtPreload`, cover boulders, achievements coverage, dock planets and Space teasers (all gated on `LiveWorldCount`).
3. `EnemyDensity.PilotLoadAt*Speed` (the lookup clamps silently: add an entry and an assertion; later worlds go up by .5), `EnemyHp.WorldStep`, `DeveloperUnlocks` F-key (F8 = Spire; the picker is automatic).
4. `AtlasLogPanel.MaxSections` = worlds + 1 (**10 for world 8**); re-check `AtlasLogTest` layout at the tested aspect ratios.
5. `BossCatalog` placeholder entry (own table copy if it will differ from the borrowed one) so "one boss per world" holds.
6. Make every hard-coded world count/list generic or extend it (`scripts/world_audit.sh Spire <World>` section 2 and 5; test list in `checklist.md`).
7. Docs: `docs/leaderboards.md` worlds-per-pass (see Phase 16).

**Accept:** compiles; CI green against master for `WorldLogicTest, WorldGatingTest, WorldLeakTest, AtlasLogTest, DeveloperModeTest, EnemyRosterTest, BossEncounterTest, DifficultyRetuneTest, WorldPaceTest, SpeedCapTest, WorldFlagsTest` (art-dependent checks stay red until their phase).

### Phase 10 -- Planetfall, lift-off, the loop and the release switch (Claude agent)

Read section 5 first.

**Release switch (the Spire pattern).** A world is in `Worlds[]` and the catalogues long before its art/roster/boss exist, so production must not reach it yet. `WorldManager.SpireEnabled` (an overridable setting; `SpireDefault(isEditor, isDebugBuild, pauseDev)` is on in development and `PAUSE_DEV` players and off in the editor/tests) feeds `SpireLive = DesertLive && SpireEnabled`, which feeds `LastLiveWorld`/`LiveWorldCount`
(`HasNext`, `PortalDestination`, boss rush, Atlas Log, dock planets, teasers, boss tables, achievements, menu backdrop, dev picker). There is no per-def loop flag: `WorldManager.LastLiveWorld` decides which lift-off is the final one (after its interlude `OpenGateway` opens the portal round to Space with its pressure, or starts the loop at once when the flight was not flown). Tide/Storm/Desert once had the same pattern (`TideEnabled`...); they are gone now that those worlds are live.
Rules learned going live with Spire (the release-flip PR, #708):
- **Note the dev APK is not a Unity development build**: keying a default on `Debug.isDebugBuild` left Spire out of the dev APK; the `PAUSE_DEV` define marks developer builds. Before handing over a demo, check on the phone that every promised feature is on (worlds in the chain, Atlas Log entries). Pin the defaults with a test.
- A release flip is one const (`WorldManager.SpireInRelease`) and **must also move every count derived from live worlds**: `SpireFlipped` (boards' worlds per pass, 7 vs 8) has to follow `SpireLive`, else a release build has `LiveWorldCount` 8 but `WorldsPerLoop` 7.
- **Leaderboard worlds-per-pass is per season** (`LeaderboardBoards.WorldsPerLoopFor(season)`): Seasons 1 and 2 keep 7 so archived boards decode exactly as before; Season 3 on follows the live chain. A new world changes the label scale, so decide the season boundary with the user before the flip.
- `WorldFlagsTest` pins that nothing leaks while the switch is off and that the art is present when it is on; `SpireLoopSoakTest` walks the chain with the switch off and on (copy it); store text: **What's New leads with the new world, Google Play <= 500 chars** (`docs/release/store-listing.md`).

1. Install the art: `git mv`-equivalent from `descent~/` into `Backgrounds/Resources/Worlds/<World>/Planetfall/` (6 files) and `Worlds/Dock/` (the rotation sheets); `.meta` for new files only (`PlanetfallArtImporter`, `DockArtImporter`).
2. `PlanetfallCatalog.<World>` (`world = N`, `folder`, 6 file names, measured `limbApexPx/limbEdgePx`, `entryFrames = 12`, `entryShipPx (256,338)`, `entryHolePx 147`, `burstFrames = 5`, colours `cue/heat/cold/flash/shade`, `openBanner "LAND ON <WORLD>"`, `urgeBanner "DIVE INTO <WORLD>"`, `chipPrefix "ORBIT  DANGER "`) added to `PlanetfallCatalog.All`; numbers from `verify_planetfall_art.py`. The planet itself is the rotation flipbook.
3. `LiftoffCatalog.<World>` (`world = N`, `planet = PlanetfallCatalog.<World>`, `interludeWorld = 0`, `banner = "LIFT OFF"`) in `Defs` (no loop flag: `LastLiveWorld` decides, so the previous last world's def stops being final when the switch is on). Add the orbit-slingshot row (`PlanetSkip`).
4. Update every comment that names "the last world"; tests: `PlanetfallTest` (pins every world's strip: sizes, 12 cells, no pink), `LiftoffTest`, `OpenPortalTest`, `TransitionChargeTest`, `LoopTest`, `BossEncounterTest`, `WorldPlanetTest`: move "X is last / X's lift-off starts the loop" to the new last world.
5. Previews: `PLANETFALL_FROM=<N-1> PLANETFALL_PREVIEW_DIR=... -executeMethod PlanetfallPreview.Run` (turns the new world on when FROM is the last live world and **restores the setting**), `LIFTOFF_WORLD=<N> LIFTOFF_PREVIEW_DIR=... -executeMethod LiftoffPreview.Run`, `*_DEVICES` for sizes.
**Accept:** the suites above clean on CI; both previews look right (no colour pop at the cloud break).

### Phase 11 -- Backdrop wiring (Claude agent)

Clone the closest director (`EmberBackdrop.cs` for story-loop worlds, `DesertBackdrop.cs`/`SpireBackdrop.cs` for the alive-spot and climb patterns): `<World>Backdrop.cs`, `<World>Ambient.cs`, `<World>BackdropTest`.

1. Install art (`install.py` of the story pipeline) into `Backdrop3/`; run the world's `ground_masks.py` and `measure_points.py`; commit `mask.txt` per set and `points.json`; **add the world's grounds to `WorldBackdropImport`** (Phase 2b #5) and the seam/size tests.
2. `BackdropCatalog.specs`: a `Spec` (`folder`, `keyAtlas`, `variantSets` -- the count is `BackdropCatalog.VariantCount(world)` and every consumer (Atlas Log cards, viewer dots, `BackdropVariants.Installed`, shipped mask, menu pool) reads it; `BackdropVariants.AbsoluteMax` is 5),
   `brightness/saturation`, `variantBrightness`, `variantNight`, cloud knobs, the layer stack (rates strictly increasing except a pinned layer sharing its host's; `MaxGroundRate` .05; pieces <= `MaxLandmarkSize` 1.8). Clouds thin to <= ~10% by 10 s and are gone by ~14 s.
3. `<World>Tuning` + `<World>Director`: the **cluster grammar** (a structure with a pipe run and its smoke; a feature front; a vessel with a bridge; lone pieces; a long calm gap), `Pin(piece,x,gy)`, per-set loops from `points.json`/`alive.json`. Smoke placement: the loop's anchor sits ON the measured emitter, drawn above the piece and leaning with `Wind`.
4. **Climb worlds**: one ground set per band (`ClimbBands`: Spire's `v1` Anchor Ward or `v4` Ballast Basin, `v2` Tether Ring, `v3` Listening Deck or `v5` Conductor Gallery), band swap under the cloud punch (`SwapBand` cross-fade, alphas sum to 1, whiteout peak), roster mix per band (`ClimbRoster`), speed cap per band; tests `ClimbPassTest`, `SpireBandsTest`, `SpireClimbOrderTest` (the order of the four climbs), `SpireLoopSoakTest`; preview `SpireBandFrames` (`SPIRE_FRAMES_H=2520` for the phone).
5. **Elite launch sites**: `LandingKind` values + `LandingSite.KindOf` strings, the director's `LandingSites`, dock tint per variant (`DockGradeTable`), `EmergeScale*`. A world without `LandingSites` gets **no elites**.
6. **Delete superseded art in the same commit** (Spire's old PixelLab tiles were dropped with their loops). Tests: `<World>BackdropTest`, and in `WorldBackdropTest`: texture budget (Spire set <= 6 MB), the value/chroma/sky/tile/cloud caps, atlas dictionaries, palette check.
**Accept:** all `*BackdropTest`, `WorldBackdropTest`, `BackdropSeamTest`, `TextureCapGuardTest` green; real-frame previews for every set at 2/10/40 s on **phone import settings**.

### Phase 12 -- Roster, behaviours, mines, density (Claude agent)

1. `EnemyRoster`: 12 `Def(...)` (keys `<w>_alien`, `_big`, `_chaser`, `_fighter_1..4`, `_mine`, 4 rocks) with names/lore and brains of their own numbers (not clones of the previous world); `frameScale` where a strip draws small; spawners read `WorldManager.CurrentIndex` at every spawn.
2. `EnemyBehaviours` rows `B("<key>", ...)` at the previous world's budgets (`AttackBudgetTest` pins them); `ChaserStyle` has a fixed set of values and `EnemyBehaviourTest` demands one style per world: add a style in `ChaserEnemy` or change the test to `min(worlds, styles)` (decide in Phase 0).
3. Palette: `Art/Enemies/src~/palette.env`, `EnemyPalette` constants + `ThemeFor(N)`, `common.py` WORLD_THEMES; no reds, no pink.
4. **Explosion material**: `TargetExplosion.Kind` rows follow `Weapons/Explosions.png`; a new material needs a Codex row + `Kind` + `KindForWorld`; or reuse and say so.
5. **Rail mines**: `RailMineArt` slices `Enemies/Mines/rail_mines_neon.png` (4-world atlas, SHA-1 pinned by `RailMineArtTest`); each later world's mine is a row of its **own atlas file** routed by `RailMineArt.AtlasPathFor(world)` with measured rects/pivots/core offsets (`RailMineLaserTest`); Codex draws the mine too small and clips arcs at the panel edge (check width vs Tide's 0.65 u +-10% and the outer 8 px alpha; pivots measured per atlas). Spire's mine was re-laid onto Desert's cuts and pivots by code so every clamp holds. Mines need **lit** rows (bright saturated core and beam), and the beam texture must not be over-clamped (the Desert mine beam at 256 was a 4x blur: raise its cap).
6. `EnemyDensity`/`EnemyHp`/`LoopRules`: nothing else per world. `WorldGatingTest`/`WorldLeakTest` must pass with **no edits** (if they need one, you found a leak).
7. Install idle + death strips.
**Accept:** `EnemyRosterTest, EnemyBehaviourTest, HazardSizeTest, EnemyDensityTest, EnemyDeathFlipbookTest, RailMineArtTest, RailMineLaserTest, WorldGatingTest, WorldLeakTest, AtlasLogTest, ExplosionV2Test` green on CI.

### Phase 12b -- THEMED ATTACKS (Codex for attack art, Claude agent for code, **mandatory**)

Run after the roster and boss art are drafted, alongside Phases 12-13; the method is `docs/world-attacks-design.md` and `docs/world-attacks-implementation-plan.md`.

1. **Attack sheet** for every roster unit, elite, the mine and the boss's 5 attacks (name, reused primitive vs new, telegraph >= the unit's current tell and >= .7 s for instant hits, damage and hit box never harder than today, counter, **cue colour**, VFX, sound identity, size). Show it to the user with the brief.
2. **Cue contract**: the world's `WorldCue` colour (never pink outside Space) as keyline/core, material <= half the saturated area and clear of 178/82/259/37, pointed shapes only (a round pearl gets a spiked rim), stepped hostile motion, flicker at `HostileShotPalette.FlickerHz`.
3. **Art**: `art-briefs.md` section 10: per world `<w>_attack_shots.png` (1024x256), `<w>_attack_fx.png`, plus strike / jet / wave / ring / lash / beam / log strips as the attacks need (`docs/world-attacks-art.md`); procedural ones are listed as code-only. Verify with `scripts/verify_attack_art.py <files> --world <w> --sheet out.png --backdrops <mid tile>` (non-Space worlds are held to zero pink pixels).
4. **Code**: `ShotSkins.For(world, kind)` (`ShotSkins.Enable(world)` once the art is in `Resources/Attacks/<World>/`), the world's `EnemyBehaviours` rows, elite `shotKind`s, the boss's two signature attacks (`BossAttack.minPhase`), the mine beam (`AttackArt.Beam(world)`), cues (`AttackAudio`, material-based). The area-hazard cores exist on master: `EnemyAttack.Blast`/`.Strike` on the shared `AttackHazard` base (tell >= .7 s, footprint previewed, burns crossing shots, pooled, cleared on world change / death); elites and bosses call `AttackBlast.Arm`/`AttackStrike.Arm`. A world's phase adds a fixture row to `AttackBudgetScenarios.ThemedFixtures`, never edits the cores.
5. **Tests**: `ShotSkinTest`, `AttackHazardTest`, `AttackFairnessTest`, `AttackBudgetTest` (dodge bot <= 1.15x the attack replaced; pin first with `-executeMethod AttackBudgetTest.Sweep -only <key>`), `AttackAudioTest`, `AtomClarityTest`, `HostileProjectileTest`, `ReadabilitySweep`, `EnemyBehaviourTest` ("no two worlds' same-tier fighters share a skin / attack").
**Accept:** every atlas passes `verify_attack_art.py` before the user sees it; tests clean; `ReadabilitySweep` no new LOW/WEAK; the user saw the attack sheet and previews. Do not reuse the previous world's attack because "it is the same tier".

### Phase 13 -- Boss wiring (Claude agent)

1. Install `Bosses/<Key>*.png` (imported by folder: max 4096, CompressedHQ, no mips) and the rich-animation pages.
2. `BossCatalog` entry: `id = CodexPrefix + "<w>"`, `name`, `title`, `artKey/damageKey/deathKey`, `lore` (3 hint-giving sentences), sway, `flash` (never the player's red), `heartColor`, `smokeStrength`, **3 `BossAttack`s** (+ the themed pair = 5) (`kind` Aimed/Fan/Lob/Beam, `tell` pose, `tellSeconds` .6-1.0, `emitters`, `fireFrame`, `volleys/count/spreadDeg/speed`, `style`, `rail`, beam fields, `cooldown` 1.1-1.4). Patterns unlock in thirds; loops tighten cooldowns. Every attack has a telegraph, a readable safe gap and no unavoidable shot in the first volley.
   Borrowing another boss's pattern table through an emitter-name alias is a stand-in (Spire's Crown Warden did, until its own were written): keep its own table copy so the other world's rotation never changes.
3. Muzzle table: seed `Art/BossAttacks/src~/measure_emitters.py` (one reference frame + offset per named part), run it to regenerate `BossEmitterTable.cs` (never hand-edit); `BossAttackTest` checks every muzzle lands on opaque art in every pose (a fix for Spire was needed in the script).
4. `BossHearts.Body(boss)` ellipse, `BossWarning.Accents`, `BossAttackFx` row (extend `build_boss_attack_fx.py`), `BossDamageTest`/`BossHeartsTest` literals. A twin or shared-health boss (Hollow Warden): dedupe only **area** hits, never shots/drones/beams/rams; cancel and replan an unannounced row after a hitch.
5. Rewards need no code; `BossAttackPreview`, `BossDamagePreview`, `BossWarningPreview` -> contact sheets.
**Accept:** `BossAttackTest, BossEncounterTest, BossHeartsTest, BossDamageTest, BossIntroTest, BossWarningTest, BossLadderBotTest, AtlasLogTest` clean. **Show:** attack previews with telegraphs; damage sheet; hearts overlay.

### Phase 14 -- Elite wiring (Claude agent, `add-elite-ship` skill)

Per elite follow that skill (sync art, `measure_elite_points.py`, def JSON, brain/script/attack, landing kind, tests, previews). `EliteTest` pins counts per world; add `<World>EliteTest` for new brains (model `FrostEliteTest`). Elite shot colours pass through the world cue; hearts must not be red. Elites do not spawn in the first 20 s, during a boss or the tutorial. Per-world sign-off: a gameplay GIF/MP4 of **each** elite's fight before the next world.
**Accept:** `EliteTest, EliteEvasionTest, <World>EliteTest, AtlasLogTest, EnemyRosterTest.CellsHoldOnePoseEach`.

### Phase 15 -- Audio hookup (Claude agent)

Copy WAVs into `Audio/Resources/Audio/EnemyDeath/` (metas for new files); `EnemyDeathAudioTest`: add `<World>Keys` to `AllKeys` and `ScreamingNew`. **Accept:** `EnemyDeathAudioTest` clean; the user listens.

### Phase 16 -- Meta (Claude agent)

1. **Atlas Log** (the screen once called Codex): world entry (`WorldIds`, lore in the user's voice), enemies/elites/boss list automatically, triple-tap death for every enemy with a death strip (test with **real pointer events**). **World card and detail art must cut a sharp ground layer** (`AtlasLogCatalogue.WorldThumbTexture`), **never the blurred/mirrored far/sky layer** (Spire's card was a low-contrast smudge with a seam: #710); backdrop cards get a **per-variant crop window** (`AtlasLogBackdrops.ThumbUv`/`ThumbCentre`) so each shows its namesake feature (Conductor Gallery's ring). `AtlasLogBackdropTest.ThumbPixels` checks every card is >= 95% opaque with real detail; `DiskPin` pins every world's backdrop count to its folders (a fifth set was invisible because several consumers capped at 4: #698). Titles for every set. Preview with `AtlasLogThumbCapture` on the Flip 7 and its cover.
2. **Menus**: `MenuBackdrop` picks from unlocked worlds' real tiles automatically; **no bespoke menu vistas, no mock UI boxes/lines in previews** (rendered device-like with the ScreenFit rig).
3. **HUD skins**: score board, home/replay panel, FLIGHT COMPLETE, death plate (`HudSkin`, `HudSkins/<World>/`): thin dark-bronze machinery frame with teal light strips and a thin, slightly robotic world creature (approved Desert "opt3"; use the approved PNG as the base layer and only add the creature; Space unchanged, Tide keeps its board); every frame fits all aspect ratios and clears its cards.
4. **Dev**: picker row (automatic), F-key (Phase 9).
5. **Leaderboards**: the shared board's worlds count and its label scale are per season (`LeaderboardBoards.WorldsPerLoopFor`); flag the season decision, update `docs/leaderboards.md` and any store-side numeric board limits for the user.
6. **Store texts**: What's New leads with the new world; Play <= 500 chars; App Store <= 4000 (`docs/release/store-listing.md`). Never click Send/Submit for review.
7. **Docs**: `docs/enemy-behaviours.md` ("### <World>" table), `docs/art-style.md`, `docs/speed-and-loops.md`, `docs/art-production-queue.md`, `docs/planet-skip.md`, `docs/project-layout.md` if folders changed.
8. **Strings**: no localisation layer; user-visible text lives in code (banners, planetfall banners, lore, boss names).

### Phase 17 -- Soak, vets and release

See `checklist.md` "World release gate". In order:

1. **PRs**: each phase lands as its PR on master behind the switch (CI green, review high + `## Review`, no merge on pending checks). A world's art-only `~` commits may merge early.
2. **CI baseline**: compare failures against a plain-master run; only differences are yours. Flaky meters exist (allocation meters, some `EliteTest` landing checks): re-run a failing suite once before blaming your change. For deletions run the full `RunAll`.
3. **Soak**: `SpireLoopSoakTest`-style walk of the chain (real `Planetfall`, `Liftoff`, `StartLoop`) twice, asserting at each hand-off the world index, `RunLoop.Index`, score/hearts carried, no portal where none is due, no wrong-world object, speed reset to `ArrivalSpeed(loop)`, music/rails/backdrop of the right world, the 8 s calm re-armed.
4. **Readability sweep**: `ReadabilitySweep.Run` (`READABILITY_DIR`), add the world first; no new LOW/WEAK.
5. **Device vet**: build from freshly fetched origin master (report the commit), check every promised feature is on (world in chain, Atlas Log entries, 5th backdrop), then 1080x2520 and Flip 7 cover 948x1048 captures with the phone's import settings and a real device screenshot. `BuildScript.BuildMac` + `BuildAndroidDev`; no install unless the user says.
6. **Release gate**: present the checklist, previews, known-failure diff and open questions; the user flips the switch / approves; **real-device pass only on his OK**; nothing is sent for review.

## 5. Seamless return to Space (how the loop continues the Space world)

`L` = the last live world:

```
... -> World L-1 --boss--> lift-off (L-1) --interlude--> OpenGateway --> planetfall(L) --> World L
World L --boss--> lift-off (L) --interlude (Space sky)--> loop portal (pressure) --> Space, RunLoop.Index + 1
```

- **Boss over** -> `WorldManager.OnBossOver` -> `OpenPortal()` -> `Liftoff.Spawn(LiftoffCatalog.For(CurrentIndex, PortalDestination, !HasNext))`. Stage `Portal`: level clock stopped, spawning suspended, `WorldTransition.InProgress` true (weapon charge frozen then released).
- **Rise** swaps backdrop and rails to `interludeWorld` (Space) *while the clouds cover the view*; **Interlude** is a calm Space flight to the next planet; then `Liftoff.Gateway()` -> `WorldManager.OpenGateway(stationX, flown)`: with a next world, its planetfall (or the portal); on the last live world the flown interlude opens the **portal round to Space with its pressure**, and the unflown fallback (missing lift-off art) runs `StartLoop()` at once -> `Advance(true)` (`Planetfall.ClearBoard`, `RunScore.OnWorldCleared(L)`, `RunLoop.Advance()`, `CurrentIndex = RunLoop.StartWorld`, `SpeedRamp.SetNatural(ArrivalSpeed(loop))`, `ApplyDifficulty`, painter/music/backdrop apply, banner `Space  LOOP n`).
- **Outlasting the gateway** (PORTAL DANGER 10) slings the ship past the waiting planet to the next (`OrbitSling`, `PlanetSkip`).
- **A run that began elsewhere** (developer start, replay): `PortalDestination` != the interlude world -> `OpenGateway()` -> the loop **portal** (`LoopTest.LoopBackFromAn<L>Start`). **Failure safety**: if `StartLoop` throws or changes nothing the portal opens.

Adding a world therefore means `LastLiveWorld` moves to it with the switch (Phase 10), and every test that says "<old last> loops" moves (`checklist.md`). Saves are fine (`highestWorld` is an int).

## 6. Things easy to miss (flagged)

1. **THEMED ATTACKS are mandatory (Phase 12b)**; **pink only in Space** (constraint 2).
2. **The rail-mine atlas is SHA-1 pinned** and a world's mine needs its own atlas + routing.
3. `ChaserStyle` has a fixed value count; `EnemyBehaviourTest` demands one per world.
4. `BossAttackFx` is a row per boss; `BossEmitterTable` is generated; `BossHearts.Body` / `BossWarning.Accents` are per-world switches.
5. `TargetExplosion.Kind` rows are tied to `Explosions.png` rows.
6. `LandingKind` is an enum per world; no `LandingSites` override = no elites; docks need a tint and a solid-ground anchor.
7. `AtlasLogPanel.MaxSections` is worlds + 1 (10 for world 8). `EnemyDensity.PilotLoadAt*Speed` clamps silently. `MenuBackdrop` / `BackdropVariants` cap at `AbsoluteMax` 5 sets.
8. `WorldBackdropTest`, `BackdropSeamTest`, `WorldBackdropImport` and the importer whitelist hard-code per-world data: a new world needs its own block in each (a missing import rule silently shipped Spire at quarter resolution). Same for `HostileProjectileTest`, `BossHeartsTest`, `AtomClarityTest`, `ReadabilitySweep` and the preview tools' `Worlds` arrays.
9. `DeveloperModeTest`, `WorldLogicTest`, `ReplayTest`, `LoopTest`, `SpeedCapTest`, `DifficultyRebalanceTest`, `WorldFlagsTest`, `PlanetfallTest`, `AtlasLogBackdropTest`, `DockPlanetTest` pin world indices/ramps/lists.
10. **No synthesized death-sound fallback.** Boss damage/death sounds are a gap for every world.
11. `LastLiveWorld` must move with the switch (the old last world's lift-off then hands on to the new planetfall); counts derived from live worlds (`WorldsPerLoop`, boards, dock planets, teasers) must follow the switch.
12. Per-world texture budgets in `WorldBackdropTest`; the planet rotation sheet is a 4096 texture (at most 2 resident: `PlanetFlipbooks.MaxLoaded`). `TextureCapGuardTest`: no phone texture side > 4096 except the planetfall strips (allowed by pattern).
13. Delete old art in the same change that wires the replacement (stage in `~`); for a deletion run the **full** `RunAll` and compare with the control.
14. Rail visibility must equal Space's. Clouds thin after ~10 s; the ceiling continues the planetfall deck.
15. Pieces must be **pinned to the ground**, grown as clusters with calm gaps; scattered stickers were the standing complaint.
16. The Atlas Log needs a death strip per enemy, a sharp world-card ground, titles for every backdrop set and a crop window per variant.
17. Copy-paste hazard in prompts: search your prompt for the other world's nouns before launching (an Ember prompt once said "icebreaker steel + glacier ice").
18. Cloud-save/`PrefsHighestWorld`/menu pool: nothing to change, but test a save with `highestWorld` = N-1.

## 7. Pitfalls

- **Testing UI**: a feature passed tests that called its hook directly yet failed on a real touch (a sub-`Canvas` without a `GraphicRaycaster`). Interactive UI needs a test that sends **real pointer events**. Preview/batch tools must **lay out like a device** (ScreenFit rig, `MenuBackdropPreview` settings).
- **Art that fails the Unity quality tests is held back, not excused.** Do not loosen floors; send it back with the failing numbers.
- **Editor frames lie about resolution**: the editor's 2048 cap hid a 4x phone shrink. Vet with the phone's import settings and a device screenshot, and prefer a test that guards the import setting over trusting frames.
- **Stale `Unity.Licensing.Client`** makes batch builds hang or print fake compiler errors: `unity-batch.sh` handles it; the swap guard can stall every Unity job (needs the user).
- **Stacked PRs** merge into their bases, not master; the Unity CI seat is single so long queues are normal; never kill agents' queued wrappers.
- **Image generation is mandatory for Codex art** ("use image generation" in every prompt; procedural-only results are rejected); a hung `codex exec` usually means a missing `< /dev/null`.
- Believing a manifest's emitter points: measure on pixels. A collage mock is not evidence: show real in-game frames.
- Brightness drift: raising a world's brightness needs a deliberate test-limit change with a reason, and the lane contrast guard must still pass.
- Merging art whose wiring is not ready: orphans fail `UnusedAssetGuardTest` (keep it in `~`).
- Skipping the honest critique: name the weak parts ("entry plasma is a thin ribbon", "ground reads as wallpaper") before the user finds them.

## 8. What the last four builds taught (short)

- **Tide (4)**: a second mine atlas file; ocean ground = `W` mask cells; an enemy repaint that whitened hulls was rejected (fix visibility by colour and light); its board was kept when the others were redone.
- **Storm (5)**: scaffold + art branches into one integration, then roster / boss / elites / sounds on four sibling branches in parallel (disjoint files); boss damage and the mine atlas are the pieces that need painted art after the first round, so start those Codex jobs early; death strips scripted from idle cell 3; Codex mines come out too small.
- **Desert (6)**: the loved city-grid/night-craters were later judged too noisy -- keep only the quiet night craters, open ~50-75% sand, crisp 32-colour pixel art, each variant distinct; day variants must be daytime; keep the sandworm readable and retint it per palette; dim orange crest glow so it does not read as Ember lava; borrowed Storm rails were left alone; docks hug the hatch.
- **Spire (7)**: the climb world. Backdrops were rejected twice (tile recipe, then no story) before the story-loop pipeline with Codex (PixelLab tiles were "not a good job"); five sets, four climbs per run, first look failed because the demo came from a stale merge and the phone import cap shrank the tiles; entry fire reused the Frost strip format; planet tower as its own sprite; thumbnails cut the sharp ground; alive loops audited (0 live loops against 5-49 elsewhere) and wired from painted emitters; release flip also moved the boards' worlds count; mid-build stand-ins live in `SpireStandIn`.
