# add-world checklist

Tick as you go. `REF` = Spire (the newest finished world, and the climb world) or Desert (the plain case); `W` = the new world.
Regenerate the live list at any time with
`.claude/skills/add-world/scripts/world_audit.sh Spire <World>` (section 2 = hard-coded
counts, section 5 = reference files that do not mention the new world yet).

## A. File-by-file touch list (code under `Pause/Assets/Scripts/`)

| File | Change | Phase |
| --- | --- | --- |
| `Worlds/WorldManager.cs` | `Worlds[]` entry (`speedRampPerSecond`, `enemyRampScale`, `portalColor`, `musicResource ""`); the release switch (`<World>Enabled`/`<World>Live`, `LastLiveWorld`); header comments | 9, 10 |
| `Worlds/WorldPainter.cs` | `RailTextureName`, `RailBounds`, `VisibleRailEdges`, `EdgeFor`/`RailArtWorld` if needed | 9 |
| `Worlds/PlanetFlipbooks.cs` (+ `Art/Backgrounds/Resources/Worlds/Dock/<w>_rot_bare.png`, `_rot_far.png`) | `Names` entry, the 16-view rotation sheets | 1, 9 |
| `Worlds/Planetfall/PlanetfallDef.cs` | `PlanetfallCatalog.W` + `All` (12-cell entry fire, hole 147, pivot (256,338)) | 10 |
| `Worlds/Planetfall/LiftoffDef.cs` | `LiftoffCatalog.W` + `Defs` (no loop flag: `LastLiveWorld` decides) | 10 |
| `Worlds/PlanetSkip.cs`, `docs/planet-skip.md` | the orbit-slingshot row | 10 |
| `Worlds/Planetfall/Liftoff.cs`, `Worlds/WorldTransition.cs`, `WorldManager.cs` | comments that name the last world | 10 |
| `Worlds/Backdrop/BackdropCatalog.cs` | `Spec` for W (layers, rates, tables, cloud knobs, `variantSets` = 4 or 5) | 11 |
| `Worlds/Backdrop/BackdropSet.cs` | `CreateDirector` case | 9 |
| `Worlds/Backdrop/<W>Backdrop.cs`, `<W>Ambient.cs` (or `DesertAlive` data) | `<W>Tuning`, director, loops from `points.json` / `alive.json` | 11 |
| `Worlds/Backdrop/FrostAmbient.cs` (`BackdropVariants.ShippedWorlds`, shipped masks) | the world and its set count | 9, 11 |
| `Worlds/Backdrop/LandingSites.cs`, `DockGradeTable.cs` | new `LandingKind` values + `KindOf` strings; dock tint per variant | 11, 14 |
| `Worlds/Altitude/ClimbPass.cs`, `Worlds/Backdrop/AltitudeChange.cs`, `ClimbBands`, `ClimbRoster` | **climb worlds only**: gates, band sets, roster mix, speed caps | 11 |
| `Editor/Tools/WorldBackdropImport.cs` | **the world's grounds' import rule** (mid 4096 / sky 2048 on phones, 896/6 px per unit): without it phones shrink them to the 1024 cap | 11 |
| `Worlds/WorldMusic.cs` | **only when the user supplies a track**: `LoopOutSeconds` | -- |
| `Gameplay/Enemies/EnemyRoster.cs` | `WorldKeys`, 12 `Def(...)`, explosion kinds | 9, 12 |
| `Gameplay/Enemies/EnemyBehaviours.cs` | 12 `B("<key>", ...)` (+ `ChaserStyle` decision); each row's attack is the world's **themed** one | 12, 12b |
| `Gameplay/Enemies/WorldCue.cs`, `ShotSkins.cs`, `AttackArt.cs`, `Attacks/*.cs`, `AttackAudio.cs` | the world's cue colour, skins per shot kind, hazards, beam skin, attack cues | 12b |
| `Gameplay/Elites/EliteAttacks.cs`, `Art/Resources/Elites/Defs/*.json` | elite `shotKind`, new attack id only if the theme needs one | 12b, 14 |
| `Art/Resources/Attacks/<World>/*.png`, `Audio/Resources/Audio/Attack/<w>/*.wav` | attack art and cues | 12b |
| `Gameplay/Enemies/EnemyPalette.cs` + `Art/Enemies/src~/palette.env`, `common.py` | colours + `ThemeFor(N)` | 12 |
| `Gameplay/Enemies/EnemyDensity.cs`, `Gameplay/EnemyHp.cs` | `PilotLoadAt*Speed` entries (add an assertion), `WorldStep` | 9 |
| `Gameplay/Enemies/RailMineArt.cs` | the world's atlas file (`AtlasPathFor`), rects/pivots/core offsets | 12 |
| `Gameplay/Weapons/TargetExplosion.cs` | `Kind`, `KindForWorld` (new `Explosions.png` row) or documented reuse | 12 |
| `Gameplay/Elites/*` | only for genuinely new brains/attacks/shots (`add-elite-ship`) | 14 |
| `Bosses/BossCatalog.cs` | `BossDef` entry (3 attacks + themed pair, flash, heart colour, keys, `smokeStrength`) | 9 (stub), 13 |
| `Bosses/BossEmitterTable.cs` | **generated** by `Art/BossAttacks/src~/measure_emitters.py` | 13 |
| `Bosses/BossHearts.cs`, `BossWarning.cs`, `BossAttackFx.cs` (+ `build_boss_attack_fx.py`) | `Body` ellipse, `Accents`, a fx row | 13 |
| `AtlasLog/AtlasLogCatalogue.cs`, `AtlasLogBackdrops.cs` | `WorldIds`, world entry, `WorldThumbTexture` (sharp ground), backdrop titles, `ThumbUv` windows | 9, 16 |
| `AtlasLog/AtlasLogPanel.cs` | `MaxSections` (a chip per world plus BOSSES: 9 today, 10 for world 8) | 9 |
| `UI/HudSkin.cs` + `Art/Resources/HudSkins/<World>/` | board, home/replay panels, flight-complete, death plate | 16 |
| `Core/DeveloperUnlocks.cs` | F-key | 9 |
| `Core/Leaderboards/LeaderboardBoards.cs` | worlds-per-pass by season (`WorldsPerLoopFor`) | 10, 16 |
| `Core/WorldArtPreload.cs` | next-world preload | 9 |
| (automatic, verify only) | `DeveloperOptions`, `ScoreRules.WorldClearedPoints`, `MenuBackdrop.Candidates`, `EnemyDeathAudio`, `PortalPressure`, `LoopRules` | -- |

## B. Tests and tools that pin the world list (update or extend)

Suites in `Pause/Assets/Editor/Tests/` (register new ones in `AllTests.Suites`):

- Worlds/order/loop: `WorldLogicTest`, `WorldGatingTest`, `WorldLeakTest`, `WorldFlagsTest` (nothing leaks while the switch is off; art present when on), `<World>LoopSoakTest` (copy `SpireLoopSoakTest`),
  `LoopTest`, `LiftoffTest`, `OpenPortalTest`, `TransitionChargeTest`, `PlanetfallTest` (pins every world's strip), `WorldPlanetTest`, `DockPlanetTest`, `ReplayTest`, `DeveloperModeTest`, `SpeedCapTest`, `DifficultyRetuneTest`, `DifficultyRebalanceTest`, `WorldPaceTest`.
- Backdrop/art: `WorldBackdropTest` (budget, caps, atlases, palette), `BackdropSeamTest` (`Worlds` array; `v1..v4`, extend for 5 sets), `<W>BackdropTest`, `TextureCapGuardTest`, `AtlasLogBackdropTest` (`ThumbPixels`, `DiskPin`), `MenuBackdropTest`, `BackdropCellClipTest`, `UnusedAssetGuardTest`, `WorldRailTest`, `RailMatchTest`, `RailsVettingTest`; climb worlds: `ClimbPassTest`, `SpireBandsTest`, `SpireClimbOrderTest`, `SpireAliveTest`-style data/budget tests.
- Enemies: `EnemyRosterTest`, `EnemyBehaviourTest` (chaser styles, skins), `HazardSizeTest`, `EnemyDensityTest`, `EnemyDeathFlipbookTest`, `EnemyDeathAudioTest`, `RailMineArtTest` (SHA pin), `RailMineLaserTest`, `ExplosionV2Test`, `AtomClarityTest`, `HostileProjectileTest`, `AtlasLogTest`.
- Attacks: `ShotSkinTest`, `AttackHazardTest`, `AttackFairnessTest`, `AttackBudgetTest` (`ThemedFixtures`), `AttackAudioTest`.
- Boss: `BossAttackTest`, `BossEncounterTest`, `BossHeartsTest`, `BossDamageTest`, `BossIntroTest`, `BossWarningTest`, `BossLadderBotTest`.
- Elites: `EliteTest`, `EliteEvasionTest`, `<W>EliteTest` (model `FrostEliteTest`).
- Meta: `LeaderboardTest` (worlds per pass by season), `AchievementCatalogTest`, `SpaceTeasersTest`.
- Tools: `ReadabilitySweep.Worlds`, `Previews/*Preview` `Worlds` arrays, `PlanetfallPreview`/`LiftoffPreview`, `SpireBandFrames`, `AtlasLogThumbCapture`, a new `<W>BackdropPreview`.

## C. Definition of done per phase

**0 Brief** -- the user said yes to: name/order/story/hook, palette (collision check including the cue colour), 12 enemies, 5-6 elites, boss concept + 3 parts, difficulty tier, chaser-style decision, sound identity, themed attack column.

**1 Planet art** -- rotation sheets (16 views, 4x4, spin-axis tower sprite if there is a tall landmark) compared with Frost's gif; 6 planetfall files at exact sizes; the entry fire is the shared 12-cell strip; `verify_planetfall_art.py` PASS; cloud decks match the backdrop ceiling.

**2 Backdrop art** -- story.md + plan.png **approved by the user before painting**; every set painted by Codex (never PixelLab/RD), 896x4096 mid + sky, `verify_backdrop_tiles.py` PASS (wrap, stitch lines, p90, hue); joins opened at 1:1 and features line up; props sit in the story; alive loops anchored on painted emitters with a stated reason; docks on solid ground with a tint; in-game frames at 2/10/40 s with the phone's import settings and a device screenshot.

**3 Enemy strips** -- 11 strips (+ mine rows) PASS `verify_enemy_strip.py` (idle motion >= 3% per cell, no chaser special-casing) + `audit_cells.py`; stand-out on the world's tiles; fix pass done; floating rock; no off-palette reds; no baked outline.

**4 Deaths** -- 12 strips (mine, big included) PASS `--death`; timing/anchor rules.

**5 Rails** -- 725x2170, seamless, visibility ~ Space's; `RailBounds` measured (or a deliberate shared rail).

**6 Boss art** -- base atlas (20 cells), shots, card; damage (4 dramatic stages), fx, death (6 cells); rich animation pages; `verify_boss_art.py` PASS.

**7 Elite art** -- 5-6 strips + manifest; distinct silhouettes and roles; margins >= 16; damaged burn loops and hull lights; door strips from a registered open drawing.

**8 Sounds** -- WAVs for every roster key + elite (3 variants); screams only for living occupants; `verify_wavs.py` PASS; never beepy; audition WAV + sheet; boss damage/death sounds remain a known gap.

**9 Scaffold** -- compiles; in every list; `world_audit.sh` sections 2 and 5 empty; pinned tests generic or extended; `EnemyDensity`/`EnemyHp` entries; ramp numbers validated.

**10 Planetfall/lift-off/switch** -- def numbers measured; `LastLiveWorld` follows the switch; counts derived from live worlds (boards, dock planets, teasers) follow it; release default pinned by a test; previews opened at two device aspect ratios; `WorldTransition.InProgress` clean at the end.

**11 Backdrop wiring** -- Spec, Tuning, Director, Ambient; masks + points committed; import rule added; smoke bases within 3 px of emitters; clouds <= ~10% by 10 s; launch sites; all backdrop suites green; real-frame previews for every set.

**12 Roster** -- 12 defs + behaviours + palette + explosion + mine atlas (lit rows, beam not over-clamped); spawn tests green; no wrong-world leaks.

**12b Themed attacks** -- attack sheet approved; no two worlds' same-tier enemies share a skin; `verify_attack_art.py` PASS (zero pink outside Space); fairness and budget tests; cue colour on every skin and hazard; attack cues material-based.

**13 Boss** -- catalog, emitters regenerated, hearts ellipse, warning accent, fx row; own pattern table; attack previews show fair telegraphs.

**14 Elites** -- each its own brain/script/attack; muzzles/nozzles measured; sites per kind; `EliteTest` + `<W>EliteTest` green; a fight clip per elite.

**15 Audio** -- keys registered; `EnemyDeathAudioTest` green; user listened.

**16 Meta** -- Atlas Log entry with a sharp-ground world card, titled backdrop cards with per-variant crops, triple-tap tested with real pointer events; HUD skins; menu pool; boards/season decision noted; store texts (What's New leads with the world, Play <= 500 chars); docs updated.

**17 Release** -- CI green and equal to the control; soak green; `ReadabilitySweep` no new LOW/WEAK; device vet from fresh origin master; user go-ahead.

## D. World release gate (present this to the user)

- [ ] **RELEASE SWITCH**: one const flips the world into release builds (Spire: `WorldManager.SpireInRelease`; `SpireDefault` is on in release, development and `PAUSE_DEV` players and off in the editor/tests). Flipping it makes every test that walks `LiveWorldCount` include the world, so stand-in checks turn red until the real art/roster/boss exist (that is the point). It must also move the boards' worlds-per-pass (per season) and the store text. Do it last; invert the "release switch is off" checks in `WorldFlagsTest` / the loop soak.
- [ ] The loop plays end to end in the soak test: `prev lift-off -> <W> planetfall -> <W> -> boss -> <W> lift-off -> portal/loop -> Space (loop n+1)`, and for a run that began in `<W>` the loop portal back.
- [ ] Space continues cleanly after `<W>`: score/hearts/pauses/dust carried, speed = `ArrivalSpeed(loop)`, Space enemies only, calm window re-armed.
- [ ] Previews seen by the user: planet rotation + planetfall + lift-off, every backdrop set (real frames, phone import settings), every enemy (idle + death), elites + docks, boss attacks + damage + death, rails, menu pool, Atlas Log pages and cards.
- [ ] **Themed attacks (Phase 12b)**: every attack matches the world's material in its cue colour; attack sounds material-based.
- [ ] Readability: `ReadabilitySweep` before/after; lane contrast guard passes.
- [ ] Audio: authored cues for every key; loudness table PASS; user listened.
- [ ] CI failures vs the master control: none new.
- [ ] Builds: Mac + Android dev `Succeeded` from freshly fetched origin master (name the commit); every promised feature is on in the dev build (worlds in the chain, Atlas Log entries). No install unless asked.
- [ ] Store-side to-dos listed for the user (board limits, anything the user authors: world music, ambient).
- [ ] Docs updated: `docs/enemy-behaviours.md`, `docs/art-style.md`, `docs/speed-and-loops.md`, `docs/art-production-queue.md`, `docs/leaderboards.md`, `docs/planet-skip.md`, `docs/release/store-listing.md`.
- [ ] **Real-device pass only on the user's OK**; nothing is sent for review by an agent.

## E. Hygiene

- One jj workspace + bookmark + PR per change; never edit the main checkout; never touch other sessions' workspaces.
- PR bodies and commit messages carry no Claude attribution lines; each PR has CI green (all checks concluded success), a review at level high (or astra) and a `## Review` section.
- `.meta` only for new files; no importer rewrites.
- Staged art lives in `~` folders until the wiring change moves it; superseded art is deleted in that same change.
- Re-run a red suite once; compare with a plain-master run before blaming your branch.
- Clean up finished workspaces only after their PR is merged and the user has no pending feedback on them.

## F. Stand-ins during a build (pattern)

A world is added behind its switch long before every piece is real. Keep one `<World>StandIn` class that lists each borrowed piece and where its real art installs (Spire's list: backdrop under Desert's director, Desert's roster and boss, shot rows, planetfall folder, explosion/palette), and remove a line as its phase lands. Typical order of what becomes real: planet + planetfall, ground sets, rail, roster + mine + deaths, boss, elites, attack art, themed attacks, own boss pattern table, alive loops, Atlas Log cards, release flip. Known stand-in traps: borrowed boss tables (keep a copy so the donor world's rotation never changes), borrowed mine rects (re-lay by code so clamps hold), borrowed rails (match the footprint and the matte alpha), a borrowed sound donor (`DeathAlias`).

Test convention: tests that mean "every world that is live" use `WorldManager.LiveWorldCount` / `LastLiveWorld`; the few that mean the whole list (dev picker, `DeveloperUnlocks`, clamps, `EnemyRosterTest`, `EnemyBehaviourTest`, `WorldLeakTest`, `BossDamageTest`) use `WorldManager.Worlds.Length` so the real cast is held to the same floors before it is live.
