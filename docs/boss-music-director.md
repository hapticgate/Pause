# Continuous boss music director

Mapped boss fights now use `BossMusicDirector`. The song schedules the encounter continuously; the old sequence of fixed-duration patterns, cooldowns, and repeated tells no longer runs while a mapped boss song is active.

> See also [boss rhythm patterns and the pause check](boss-rhythm-patterns.md): two fast patterns per boss counted in sixteenths of the song and two geometric waves (9 signature patterns a boss), a fast pattern on the song's drops, and a burst of 2-3 sealed rows once a phase.

## Song analysis

All seven entries in `BossBeatMaps.json` now include per-beat normalized energy, bass strength, and onset accents. Eight-beat analysis windows classify likely breakdowns, builds, driving sections, peaks, and drops; adjacent equal classifications merge into sections. These are measured heuristics, not hand-verified musical form. Beat-by-beat energy still controls intensity within those sections.

The existing calibrated beat grids are preserved, including Desert's drifting beat list. A source SHA-256 identifies the exact audio used for each arrangement. The assumed downbeat phase in the original maps remains unchanged and should be checked by ear when refining a song.

```sh
# Refresh arrangement features without replacing the calibrated beat grids:
python scripts/tools/boss_beatmap.py --arrangement-only
# Synthetic known-drop fixture and all seven source hashes/indexing:
python scripts/tests/boss-arrangement-test.py
```

These scripts use the analyzer's ffmpeg/librosa/numpy/scipy environment.

## Musical voices

> Superseded in part by [bullet waves](boss-bullet-waves.md): the pulse and signature voices below are now gap-guaranteed waves spawned on the arrangement's rhythm. The forecast accent voice (bombs, mines, fan) is unchanged, except the Tempest Engine's lattice accent, which is a heavy three-row wave.

- **Pulse:** continuous aimed fire on whole beats; builds and energetic sections add half-beats. Quiet passages retain a lighter pulse.
- **Signature:** each boss's own shape joins according to energy and bass. Space spirals, Frost gapped rings, Verdant homing seeds, Ember flame fans, Tide moving curtains, Storm rain, Desert closing pincers.
- **Accent:** forecast events are prepared two beats ahead while the other voices continue. This includes Ember bombs, Desert mine placements, Storm lattice rows, and fan accents. Looking ahead into the arrangement can prepare a drop accent during the preceding quiet passage.
- **Phrase variation:** direction, ring rotation, and lattice drift change across phrases or section transitions, without stopping the pulse. Per-phrase counters reset so pincers do not close indefinitely.

There is one initial musical warning. After it, the director never ends a firing sequence because an old `duration`, `interval`, `tell`, or `cooldown` expired. Geometry is reused through `BossPatternRunner.EmitMusical`; its timer-based `Step` is not called by the director. The old rotation remains available for missing audio, disabled beat sync, and explicit developer attack previews.

All firing decisions occur on the song's subdivision grid. These govern emission; bullet travel, homing, and physical bomb/mine fuses remain gameplay simulation. Fuses are chosen from beat lengths when prepared, and freeze with gameplay. This does not claim that every later collision or explosion lands on a musical beat.

## Signature specials (`BossSpecials`)

The waves are the whole fight's texture, but a boss's signature attacks live in its rotation table's non-pattern slots (the `Legacy` slots of `BossPatternTables`: the Archon's pod lasers, the Leviathan's glare beams, the Bloom Queen's vine lash and trunk toss, the Drake's jaw flamethrower and eruption columns, the Kraken's beak jet and surf wave, the Tempest Engine's coil beams, the Dune-Eater's lens beam). Before `BossSpecials` those only ran in the timed fallback, never in a mapped fight. Now, during the musical fight:

- A special lands **on a bar line**. Its tell starts `tellSeconds` before the bar line, shortened by however late the frame saw that moment (an audio-buffer step, a long frame), so the hazard ignites or the laser burns on the downbeat itself; later volleys are a whole number of beats apart (`volleyGap` rounded to beats). The executors are the ones `BossActor` always had (`Tell -> Beams / Hazards`); the boss shows the attack's own tell drawings with its parts charging.
- The director's waves **stop `HoldBeats` (6) before the landing** (`BossMusicDirector.HoldFromBeat`: no wave leaves, none is told, no accent is planned into it) and resume on the next rhythm sixteenth once the special is over. A wave is in flight for 2–6 beats (the Dune-Eater's slow tilted rows are the longest), and a wave that would still be in the air when the special lands is not fired at all (`BossWaveVoice.MaxTravelBeats`, from `BossMusicDirector.ArriveBeforeBeat`), so none reaches the ship's row while the special is live. The gap chain restarts from the ship's position.
- Cadence: one every `BossSpecials.Bars[world]` bars (8 for every boss), counted from the director's start; the rotation cycles the specials the fight's progress has unlocked (`minPhase`, `BossCatalog.UnlockedAttacks`). A boss whose specials are all still locked (Space's lasers come in the last third) fires its first on the first bar line after the unlock. With a special taking 3–4.5 s plus the hold, 8 bars (12.8 s at 150 bpm) leaves the waves about two thirds of the fight; 4 bars would leave them under a third.
- Pauses: a tell start the game slept through (the song runs on) is never launched late — the special moves to the next bar line with room for its whole tell (`Skipped`). A special already in its tell plays out in game time with everything else on screen (its hazards froze with the ship), so after a pause that one lands late for the song rather than being cancelled (a pause is the player's own power; cancelling the boss's attack with it would be an exploit).
- `BossSpecials.Enabled = false` is the waves-only fight (previews, tests); `ForcedAttack >= 0` and a missing song keep the timed rotation.

`BossSpecialsTest` proves the scheduling on a manual clock and on the real actor with the real hazard pools (every boss: the special goes live within a frame of a bar line, no wave arrives after the landing or leaves while it is live, the drawings are the special's), the pause rules, and measures the dodge bot (DodgeBot through the real `BossEncounter` on the real song clock) with the waves alone, specials every 8 bars and every 4 — the `[SPECIALS] <boss> dodge bot` lines of the log are the numbers behind `Bars`.

## Difficulty ladder (`BossDifficulty`)

The song's intensity (`energy * .75 + bass * .15 + progress * .1`) used to be the whole difficulty, so the ladder ran on the songs' arrangements: the Dune-Eater's quiet intro held the final boss at one wave a bar for its first ~28 s, while the Bloom Queen's song opens hot. `BossDifficulty` (one table, `Scripts/Bosses/Patterns/BossDifficulty.cs`) now shapes it per boss, in game seconds since the fight began:

```
level(t)  = rampSeconds <= 0 ? 1 : lerp(startIntensity, 1, smoothstep(t / rampSeconds))
intensity = min(level, max(raw, intensityFloor * level))
```

| Boss | Ramp | Start level | Floor | Wave speed | Beat sync from start |
| --- | ---: | ---: | ---: | ---: | --- |
| Void Archon | 6 s | .70 | .50 | x1.00 | yes |
| Hoarfrost Leviathan | 6 s | .70 | .50 | x1.00 | yes |
| Bloom Queen | 6 s | .70 | .50 | x1.00 | yes |
| Cinder Drake | 5 s | .70 | .50 | x1.04 | yes |
| Iron Kraken | 3 s | .90 | .62 | x1.07 | yes |
| Tempest Engine | none | 1 | .70 | x1.10 | yes |
| Dune-Eater | none | 1 | .74 | x1.12 | yes |

- Boss 1 no longer waits for its sparse ~40-second musical intro. Its intensity starts at least .25 (two waves per bar) and reaches a .50 floor after a six-second ramp (starting capped at .70), applied on bar lines. Song accents still drive variation above that floor.
- The floor is the attack-rate knob: >= .25 two waves a bar, >= .45 three, >= .62 a wave on every beat. Every floor stays under .75, where a wave stops showing its gap telegraph.
- With `beatSyncFromStart` the director's first wave leaves on the first beat that leaves its one-beat tell, not after two beats of calm; with the floor over .62 every beat is in the rhythm, so the first wave and every one after it are on the beat.
- The attack rotation is untouched: every boss keeps its phase structure (phase 1 its first attacks, the specials as their `minPhase` unlocks them; loops add their own head start, `LoopRules`, as before). The ladder works only through the waves' intensity, speed and start.
- The forecast skips subdivisions too close to the previous firing to satisfy the minimum wave spacing, avoiding warnings for overlaps the firing guard would suppress.
- The ramp level moves only on bar lines (`BossMusicDirector.RampClock`), so the rhythm a wave is told on is the rhythm it fires on.
- A told wave always fires: the tell is forecast from the last sixteenth's intensity, and a new beat's energy can drop that sixteenth from the rhythm (the Archon's calm opening did, about every 8 s on master). The director now fires the wave it is telling on its told sixteenth anyway (holds, spacing and the pool budget still apply). `BossDifficultyTest` checks every tell of every boss's first 30 s is answered within two beats.
- Denser means more waves on the beat inside the director's pool budget. Health is independent: 13 hearts at the selected starting world, +1 per subsequent world, +7 per loop.

`BossDifficultyTest` enforces the ladder (each knob monotonic, short ramps and beat-aligned starts, the last two without a ramp), measures each boss's real song from the fight's first frame old against new (the `[DIFFICULTY] TABLE` log lines), the dodgeability of the first 30 s (flood fill, gap widths) and the projectile budget of a whole fight.

## Pauses and load

The song keeps advancing during a pause. The director skips elapsed subdivisions and cancels expired accent plans on resume, without replaying missed bullets. Musical warning markers expire with unscaled audio time, including during pauses. No firing occurs while gameplay is frozen.

A live projectile budget reserves space for the pulse and future bursts. Under pressure, it suppresses secondary layers before filling the bounded pool; it does not expand the pool or silently overwrite existing shots. At an exhausted pool, even the pulse must defer until room is available. This is especially relevant to prolonged extreme slow motion.

## Validation

`BossMusicDirectorTest` simulates every entire song plus a loop, varying 30/60 FPS frames, moving the player across the field, inserting repeated two-second pauses, and applying five-second 0.06× slow-motion segments. It checks continuous firing, subdivision timing, no pause backlog, bounded populations, and changing phrases. Additional fixtures check quiet/build/drop density, drop look-ahead, the real actor's continuous path, and warning expiry during pauses.

Measured full-song peaks with that stress scenario:

| Boss | Peak live shots | Dropped shots |
| --- | ---: | ---: |
| Space | 68 | 0 |
| Frost | 88 | 0 |
| Verdant | 100 | 0 |
| Ember | 112 | 0 |
| Tide | 112 | 0 |
| Storm | 104 | 0 |
| Desert | 107 | 0 |

The pool holds 144. The longest measured firing gap during active play was 0.467 seconds, approximately one beat plus frame/loop timing. Scripted initial warnings and gameplay pauses are excluded from this gap measurement.

Run the combined checks:

```sh
scripts/unity-batch.sh -executeMethod AllTests.RunSuites \
  -suites BossPatternTest,BeatSyncTest,BossMusicDirectorTest,SpaceBossMusicTest,BossEncounterTest
```

The old `BossLadder.Measure` describes the fallback timer rotation, not this director. Passing these simulations proves timing and bounded population in the measured scenarios, not human dodgeability or perfect musical interpretation. Listening and gameplay review should refine section labels, trajectories, and density.

## Signature trig patterns (`BossSignatureTables`, `BossTrigPatterns`, `BossFormations3D`)

Five bullet-hell patterns a boss, on top of the waves and the specials: two from the first bar, two more at phase 2, the last at phase 3. `BossSpecials` lands the first one `OpenerBars` (3) bars into the fight and the rest half a cadence after its own specials; the waves stop `SignatureHoldBeats` (4) beats before one lands and no wave still in the air at the landing is fired. Every stream leaves a muzzle, flies a `PatternMotion` the test sim flies too, and is dropped before it is fired if it would cross the guaranteed lane (`BossPatternRunner.Fits`): `BossSignatureTest` measures the free run, the live cap (`BossSignatureTuning.MaxLive`), the pool and the maths of every one.

| Boss | Pattern (phase) | Stream | Maths |
|---|---|---|---|
| Void Archon | twin helix (1) | Helix from PodL/PodR | two strands at +-38 sin(2 pi t / 2) deg about straight down, one per pod arm: a double helix; a 3-shot rung on each bar line |
| Void Archon | armillary rings (1) | Ring3D from Core | hoops of 14 turning 80 deg/s about an axis leaned 58 deg, alternately leaned the other way (a gyroscope), widening .32 u/s as they come: the far side crawls, the near side sweeps |
| Void Archon | orbital spirograph (2) | Spiro from Core | 3 arms turning 55 deg/s, every shot on an epicycle .45 u at .9 Hz (a trochoid); the spin reverses each bar |
| Void Archon | void cube (2) | Cube from Chin | a cube of 20 (corners + edge middles) tumbling on two axes (70 and 45 deg/s), growing as it comes down |
| Void Archon | twin eight (3) | Orbit from PodL/PodR | 6 shots circle each pod on a figure-8 for 1.3 s, then fly out |
| Hoarfrost Leviathan | glacier breath (1) | Pulse from Jaw | a gapped ring out of the maw whose radius is v t + .55 sin(wt): it breathes; squashed .72 so it reads as a tilted ring |
| Hoarfrost Leviathan | snow globe (1) | Globe + Vortex from Crown + Crown | a Fibonacci sphere of 20 turning 60 deg/s about an axis leaned 25 deg, swelling .34 u/s (a wireframe globe whose meridians cross), shedding a corkscrew stream |
| Hoarfrost Leviathan | frost fracture (2) | Fork from Jaw | 3 shards that crack in two (+-22 deg) at .55 s and again (+-11 deg) at 1.1 s: a binary ice fracture |
| Hoarfrost Leviathan | blizzard vortex (2) | Tornado from Crown | 3 arms spinning 70 deg/s, each shot curving 38 deg/s for 1.6 s |
| Hoarfrost Leviathan | icicle maw (3) | AccelFan + Hook from Jaw + EyeL/EyeR | an aimed fan that starts slow and speeds up x3.2, inside two claws that hook inward |
| Bloom Queen | sunflower spores (1) | Phyllo from Bulb | golden-angle spiral: shot n leaves at n * 137.508 deg -- a sunflower head; 3 more seeds on each bar line |
| Bloom Queen | vine knot (1) | Knot from Stinger | a stream riding a trefoil knot (sin u + 2 sin 2u, cos u - 2 cos 2u, -sin 3u) that turns 40 deg/s in space, projected down |
| Bloom Queen | thorn briar (2) | Fork from Stinger | 2 thorns that branch +-30 deg at .5 s and +-15 deg at 1 s: a growing briar |
| Bloom Queen | bloom rose (2) | Rose from Bulb | rose curve with 5 petals: speed = v (.38 + .62 |cos(5 theta)|) |
| Bloom Queen | acid pincers (3) | Hook from CannonL/CannonR | mirror-symmetric: 3 globs a cannon splayed 25..61 deg outward that curve back in at 62 deg/s |
| Cinder Drake | wing sweep (1) | Hook from CannonL/CannonR | mirror-symmetric wing beats: 3 flames a wing splayed outward, hooking in at 58 deg/s |
| Cinder Drake | fire tunnel (1) | Vortex from Furnace | two strands wound on a cone that widens .45 u/s, turning 120 deg/s, seen almost down its axis: a corkscrew tunnel opening toward the ship |
| Cinder Drake | heat wave (2) | WaveWall from Jaw | a wall bobbing .38 sin(wt + 70 deg x): a travelling heat shimmer with a stepping gap |
| Cinder Drake | cinder wheel (2) | Arms from Furnace | 5 evenly spaced arms at 46 deg/s that wind back the way they came at 2.2 s |
| Cinder Drake | ember ram (3) | AccelFan + Hook from Furnace + CannonL/CannonR | slag slugs that start slow and ram x3.5, under the wings' hooks |
| Iron Kraken | whirlpool torus (1) | Ring3D from Beak | hoops of 14 turning 95 deg/s, leaned 64 deg, one behind the other and widening .36 u/s: a torus / whirlpool wall coming at the camera |
| Iron Kraken | ebb and flow (1) | Pulse from Beak | rings that surge out, are pulled back and surge again: r = v t + .7 sin(wt) |
| Iron Kraken | riptide braid (2) | Braid from LeftA/RightA | two anti-phase sine streams (+-.85 u) braided, from alternating arms |
| Iron Kraken | tentacle lash (2) | Lissa from LeftB/RightB | Lissajous 1:2 ribbons thrashing from alternating tentacles, the lash swinging side to side bar by bar |
| Iron Kraken | maelstrom (3) | Spiro from Beak | 4 arms at 62 deg/s, shots looping on a .5 u epicycle at 1 Hz; reverses each bar |
| Tempest Engine | forked lightning (1) | Fork from CoilL/CoilR | bolts from alternating coils that fork +-25 deg at .42 s and +-12.5 deg at .84 s |
| Tempest Engine | plasma globe (1) | Globe + Vortex from Core + Core | Fibonacci spheres of 22 turning 85 deg/s (the other way each bar) about a leaned axis, swelling .3 u/s out of the eye, shedding a corkscrew stream down their axis |
| Tempest Engine | tesla lissajous (2) | Lissa from Rods | Lissajous 2:3 arcs off the rods: x = .6 sin(wt + phi), y = .36 sin(1.5 wt) |
| Tempest Engine | storm eye (2) | Halo from Core | rings of 34 with a 52 deg gap sweeping +-45 deg |
| Tempest Engine | ball lightning (3) | Phyllo from Core | a dense golden-angle spiral out of the eye, 3 more on each bar line |
| Dune-Eater | sand serpent (1) | Sine from Maw | a stream slithering .85 sin(wt), swept 8 deg/s |
| Dune-Eater | scarab pincers (1) | Hook from Maw | two mirrored claws of 3 scarabs splayed 30..64 deg that snap shut at 66 deg/s |
| Dune-Eater | sand funnel (2) | Vortex from Maw | three strands on a cone widening .5 u/s, turning 140 deg/s: a dust funnel that opens toward the ship |
| Dune-Eater | sirocco spiral (2) | Phyllo from Lens | golden-angle sand spray off the sail lens, turned 30 deg a bar |
| Dune-Eater | dune surge (3) | WaveWall from Boom | dune walls bobbing in a travelling sine with a stepping gap |

**The beat.** A stream's volleys land on the song's sixteenth grid (`StepBeats`; slow streams carry their own `beats` so a ring leaves about once a beat). On top of that a trig stream swells on the bar line (`swell` more shots; on every beat of a drop / peak), turns bar by bar (`barTurn`) and may reverse its spin each bar (`barFlip`). With no song the same shapes are counted on a nominal half-second beat, which is what the tests fire.

**No wind-up.** The entrance is `BossConfig.IntroSeconds` = 2 s (`MaxWindUpSeconds`), the first wave leaves on the first beat after it, a signature pattern's telegraph is `BossSignatureTables.Tell` (.7 s: the lane it leaves free and the muzzle winding up).

**The 3D formations.** `Ring3D`, `Globe`, `Vortex`, `Knot` and `Cube` are rigid bodies of bullets turning in space: each shot is a point of the body, spun about the body's axis, that axis leaned toward the camera, the body's radius growing as it comes, the lot projected onto the play plane with a bounded perspective (`PatternMotion.Project`), while the body's centre flies the shot's straight velocity. The projected position is the shot: its path, its hit circle (the style's world radius, unchanged), what the fairness tests measure. A formation is steered past the guaranteed lane as one body (`Course3D`: the first course on which every point clears the lane), so no ring gets a bite taken out of it; anything still in the way is dropped shot by shot as ever.

**The bullets' look (`BossShotDepth.Look`, one switch, gameplay identical).** `Lit3D` (the default): every pattern shot has a height above the play plane that only its drawing reads -- it rises out of the boss and lands on the plane within a second, a 3D formation's shot adds its projected depth, bombs and thrown mines fly a lob -- shown as perspective scale, a soft ground shadow and a dimmer far side; and `Resources/Bosses/<Key>_spinshots.png` (8 rotation frames x rows of 128 px: lit, turning 3D sprites) replaces the flat 2-frame attack-shot rows. `Flat2D`: the flat 2-frame sprites, no shadow, no rise; only a 3D formation's shot is drawn up to 1.3x and in front on its near side, never smaller than authored. Under both the collider's local radius is divided by the drawn scale, so the hit circle never changes, and a shadow has no collider.
