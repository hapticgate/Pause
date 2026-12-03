# Boss rhythm patterns, geometric waves and the pause check

Three additions to the musical boss fight ([music director](boss-music-director.md), [beat timing](boss-beat-timing.md)):

1. **Fast rhythm patterns**: two per boss, counted in sixteenths of its song (`BossRhythmPatterns.cs`).
2. **The pause check**: once a phase, a burst of 2-3 sealed rows back to back, in each boss's own way: the single attack that cannot be flown round (`BossPauseCheck.cs`).
3. **Geometric waves**: two signature waves per boss built on real maths (Fibonacci, factorials, star polygons, Sierpinski, primes, interference, log spirals), all dodgeable without a pause (`BossGeometryPatterns.cs`).

## Audit: what was already on the beat

Every boss song already had a measured beat map (`Resources/BossBeatMaps.json`: BPM, first beat, bar line, per-beat energy, sections). An independent comb scan of the onset envelope of each MP3 (librosa, 120-180 bpm in .01 steps) agrees with the stored tempo to .01 bpm (Verdant's and Desert's maps are explicit drifting beat lists, so their one number is nominal).

| Boss | Song | BPM (map / re-measured) | Drops | What fired before, and how it sat on the beat |
| --- | --- | ---: | ---: | --- |
| Void Archon | `Boss_Space` | 150.005 / 150.00 | 6 | reactor arcs (waves), pod lasers, 5 signature shapes |
| Hoarfrost Leviathan | `Boss_Frost` | 150.005 / 150.01 | 6 | ice rings, glare beams, 5 shapes |
| Bloom Queen | `Boss_Verdant` | 148.3 nominal / 148.72 | 11 | petal seed clusters, vine lash, trunk toss, 5 shapes |
| Cinder Drake | `Boss_Ember` | 150.025 / 150.00 | 3 | flame cone, furnace bombs, flamethrower, eruptions, 5 shapes |
| Iron Kraken | `Boss_Tide` | 146.000 / 146.00 | 6 | sweeping curtains, tidal walls, beak jet, surf wave, 5 shapes |
| Tempest Engine | `Boss_Storm` | 150.015 / 150.01 | 5 | rain columns, lattice, coil beams, 5 shapes |
| Dune-Eater | `Boss_Desert` | 146.03 nominal / 146.03 | 5 | closing jaws, grit arcs, mines, lens beam, 5 shapes |

Timing was already driven by the music clock, not by frames: `BeatClock` follows `AudioSettings.dspTime` anchored to the source's sample position; `BossMusicDirector` fires waves on the sixteenth grid of `BeatNow`; `BossSpecials` lands specials and signature patterns on bar lines; a pattern's volleys land on the grid through `BossPatternRunner.StepBeats`. What was missing was anything *fast*, any rhythm inside a pattern (every stream fired at a constant rate), and any use of the song's phrases and drops by the patterns themselves.

## Fast rhythm patterns

Four stream kinds, all straight shots through `FireM`, so each is dropped before it is fired if it would cross the guaranteed lane. The lane is the gap, however fast the stream.

| Kind | Shape |
| --- | --- |
| `Whirl` | arms that step `rotStep` degrees every volley: a spiral whose pitch is the song's, at any tempo; `barFlip` turns it back each bar |
| `FlipFan` | a fan leaning `angle` degrees left, the next right, sixteenth after sixteenth |
| `Stutter` | an aimed fan on the sixteenths of `mask`; a burst keeps its first hit's aim and opens `amp` degrees a hit |
| `Sweep` | a stream whose heading wipes `rotStep` degrees a volley across `spread` and back, starting on the ship's side; `mirror`: two, like scissors |

| Boss | Phase 1 | Phase 2 |
| --- | --- | --- |
| Void Archon | pulsar whirl (4 arms, 4.3 u/s, `xxxxxxxxxxxxxx--`) | ion stutter (triplets from alternating pods, 4.5 u/s, `xxx--xxx--xxx---`) |
| Hoarfrost Leviathan | hail stutter (4.5 u/s, `xxx---xxx---xx--`) | whiteout sweep (4.4 u/s) |
| Bloom Queen | pollen flurry (flip fans from alternating cannons, 4.5 u/s) | thorn whirl (4 arms, 4.5 u/s) |
| Cinder Drake | spark flurry (flip fans of 4, 4.7 u/s) | backdraft sweep (double curtain, 4.6 u/s) |
| Iron Kraken | sonar stutter (a 3-3-2 tresillo, 4.8 u/s) | undertow sweep (mirrored, one curtain an arm, 4.7 u/s) |
| Tempest Engine | strobe stutter (alternating coils, 5 u/s, `xxxx----xx--xx--`) | cyclone whirl (5 arms, 4.8 u/s) |
| Dune-Eater | sandblast flurry (flip fans of 5, 5 u/s) | haboob scissors (mirrored out of the maw, 5 u/s) |

The older shapes fly at 2.2 to 3.6 u/s. The first boss gets the same treatment as the rest.

### The beat

- **Sixteenths.** Every fast stream volleys once a sixteenth (`beats = .5` under each boss's `beatsScale = .5`).
- **`mask`.** The sixteenths of the *song's* bar the stream plays (`BossRhythm.Mask("xxx-----xxx-----")`). A rest fires nothing and shows no fire pose. A pattern that starts mid-bar still plays the song's bar.
- **Downbeats.** `swell` more shots on each bar line (the trig library's rule).
- **Phrases.** `crash`: a slow ring across the downward arc on a phrase line, every 4 bars of the song.
- **Drops.** In a drop or peak every beat swells, not only the bar line. And `BossSpecials` plays a fast pattern, out of turn, when a signature landing falls within 2 bars of the song turning into a drop (`PreferFastOnDrops`); the rotation keeps its place. Never the opener.
- **No song.** The timed fallback counts the stream's own volleys as sixteenths, sixteen to a bar.

### PAUSE

Nothing in the library keeps a clock of its own: a volley exists only when the runner asks for it. `BossActor.StepFight` returns before the attacks when game `dt` is 0, so a freeze fires nothing. The song runs on meanwhile; on the first frame back `StepBeats` sees its next sixteenth more than one frame old, moves it forward by whole steps (the missed volleys are dropped, not replayed) and calls `RhythmSkipped`, so a stutter burst cut by the freeze opens a fresh burst and aims at where the ship is now.

## The pause check

Once a phase each boss throws a burst of 2 or 3 sealed rows, back to back: rows of its own shots, rail to rail, with no lane. This is the deliberate exception to "everything can be dodged without a pause". It comes like any other attack: the boss's tell pose (.9 s, as any signature), then the rows. There is no klaxon, no line marked across the lane, no marked weak spot, no on-screen PAUSE cue and no long hang (the old `pause_klaxon` clips and `BossPauseCue` are gone). A row leaves the boss's muzzles, settles on its line for .2 s and falls; the next row follows a few beats behind.

| Boss | Burst | Rows | Beats apart | Shape on its line | How it falls | Muzzles | Shot | Falls at |
| --- | --- | ---: | ---: | --- | --- | --- | --- | ---: |
| Void Archon | event horizon | 3 | 4 (a bar) | V, ends .5 u high | together | PodL + PodR | pulsar shard (3) | 2.6 u/s |
| Hoarfrost Leviathan | icicle fringe | 2 | 3 | zigzag .3 u (icicles) | together | Jaw | ice shard (1) | 2.6 u/s |
| Bloom Queen | acid hedge | 3 | 3.5 (off-beat) | tilted .6 u, leaning the other way each row | together | CannonL + CannonR | sap glob (3) | 2.7 u/s |
| Cinder Drake | slug battery | 3 | 3 | flat | together | CannonL + CannonR + Furnace | brass slug (1) | 2.8 u/s |
| Iron Kraken | tidal rows | 2 | 4 (a bar) | arch .4 u (a crest) | a wipe over .45 s, from the arms' own side | row 1 LeftA + LeftB, row 2 RightA + RightB | water bolt (1) | 2.9 u/s |
| Tempest Engine | rain curtain | 3 | 3 | zigzag .15 u | a wipe over .15 s, back and forth | CoilL + CoilR | arc bolt (1) | 3.0 u/s |
| Dune-Eater | sand pincers | 2 | 3.5 | flat | the two ends first, closing in over .4 s | Maw | sand spit (1) | 3.1 u/s |

**Rhythm.** The burst lands on the scheduler's bar line (a phrase line of the song) and the rows land on the song's grid, `rowBeats` apart. On a fast song the step widens to the next half beat that keeps `BossPauseCheck.MinGapSeconds` (.95 s to react, plus the row's own height in time: its rise over its speed and its wipe / pincer stagger). The timed fallback counts the same beats at .5 s.

**Ways through every row.**

1. **A pause.** Lift the finger (the world freezes while a pause is left), press on the far side of the row: the ship blinks there (`movePlayer`). The rows are far enough apart that there is room to land between one row and the next inside the ship's rows, so a player can pause over each row in turn.
2. **A hole.** Row shots are ordinary boss shots: a drone bullet, an ultimate, a sentry or a blink landing ends the one it meets (`HostileShots.ShootDown`, unchanged), and a row shot that is gone takes its two neighbours with it, so one hit is a hole about 1.4 u wide (a hull is .56 u). Once a row has formed and the row before it has gone past the ship, the ship's active drones are readied for it (`IPatternHost.SealRowArmed` -> `FloatieBattery.ReadyWithin`): they fire at once, and a bullet going up from the ship meets THAT row with time to spare (at least .6 s before it arrives).
3. **The weak spot, with no pause left.** When the player has no pause to spend (`IPatternHost.PlayerCanPause`), the two shots of each armed row nearest the ship crumble by themselves: the moment the row is armed, or the moment the last pause is spent. Nothing marks them beforehand; the hole opening in front of the ship is the cue. A player with a pause in hand does not get it: for them each row costs a pause or a hole.

**Why the guarantee rests on the weak spot and not on the gun.** The "basic gun" is the drones. A drone slot can be dormant and a bullet can be spent on something else, so "a drone will open it" cannot be promised for every ship in every run. The weak spot needs nothing from the player but to step a shot's width.

**When.** It takes a signature pattern's place, so it lands on a bar line that is a phrase line of the song: on the first landing of a phase when the song has just turned into a drop, otherwise on the phase's second. At most once a phase (three a fight), never the opener. `BossPauseCheck.Enabled = false` removes it; a fight without the signature library (`BossSignatureTuning.Enabled = false`) has none.

## Geometric waves

Each boss has two signature waves built on a piece of real maths (`BossGeometryPatterns.cs`), the sixth and seventh of its signature table: one unlocked at phase 2, one at phase 3, so the fight ramps up with them. They are signature streams like the others: their volleys land on the song's grid, swell on the bar line and turn bar by bar, every shot leaves one of the boss's muzzles in its own drawing, and every shot that would cross the guaranteed safe lane in the ship's rows is dropped before it is fired (`FireM` / `Fits`). So every one of them can be dodged without a pause, and `BossSignatureTest` measures the free run, the live cap and the telegraphs of each on three screens at every phase like any other signature. Every growing count is capped (a burst is never more than 16 shots).

| Boss | Wave | The maths | Numbers |
| --- | --- | --- | --- |
| Void Archon | void star | the star polygon {7/3}: 7 points, every third joined, as one rigid star expanding | 2 shots an edge, turning 17 deg a volley, 2.5 u/s, Core |
| Void Archon | event ripples | two sources: a ring from each pod whose speeds ripple 1 + .35 cos(3 theta +- 40 deg k) | 7 shots a ring, 2.6 u/s |
| Hoarfrost Leviathan | ice fractal | Pascal's triangle mod 2, a row a beat: a shot where C(r, j) is odd -- a Sierpinski triangle | 8 rows, 7 deg a slot, 2.9 u/s, Jaw |
| Hoarfrost Leviathan | frost hexagram | the star polygon {6/2}: two triangles, a snow crystal | 2 shots an edge, 10 deg a volley, back each bar, Crown |
| Bloom Queen | fibonacci bloom | fans of F(n) = 1, 1, 2, 3, 5, 8, 13 spores, each a golden angle on | over 120 deg, 2.6 u/s, Bulb |
| Bloom Queen | seed multiplier | aimed bursts of n! = 1, 2, 6, 24 seeds, capped at 12 | 7 deg apart, alternating cannons |
| Cinder Drake | magma doubling | aimed bursts of 2^n = 1, 2, 4, 8, 16, capped at 16 | 5 deg apart, Furnace |
| Cinder Drake | prime slugs | a fan at 6 consecutive primes, the window sliding a prime a volley: the gaps are the prime gaps | 2.5 deg a unit, alternating cannons |
| Iron Kraken | tidal interference | two sources: a ring off each front arm rippling 1 + .3 cos(4 theta +- 30 deg k) | 8 shots a ring, 2.8 u/s |
| Iron Kraken | nautilus | 2 arms on the equiangular spiral r = e^(b theta), outer / inner 2.2 | 7 shots an arm over 160 deg, 23 deg a volley, Beak |
| Tempest Engine | prime static | a fan at 7 consecutive primes, sliding two primes a volley | 2 deg a unit, alternating coils, 3.5 u/s |
| Tempest Engine | fractal lightning | Pascal's triangle mod 2 to 16 rows | 4.5 deg a slot, a row every three sixteenths, Core |
| Dune-Eater | dune nautilus | 3 arms on the equiangular spiral, outer / inner 2, winding the other way each volley | 6 shots an arm over 120 deg, Maw |
| Dune-Eater | golden dunes | fans of F(n) = 1, 1, 2, 3, 5, 8 sand spits, each a golden angle on | over 90 deg, 3.2 u/s, Lens |

## Tests

| Suite | What it proves |
| --- | --- |
| `BossRhythmTest` | every fast pattern of every boss: on the sixteenth grid and its mask from a bar line and mid-bar at every phase; bar, phrase and drop accents; a 2.5 s freeze replays nothing and doubles nothing; a ship that only walks to the telegraphed lane during the tell (3.5 u/s, half the ship's top speed) is never hit on 1080x1920, 1080x2520 and 2400x1080, at every phase and at loop factor 20; the drop preference |
| `BossPauseCheckTest` | per boss on the three screens: 2-3 rows back to back from its own muzzles, no two bosses the same burst; no mark, no klaxon, no cue; every row sealed (the flood-fill solver finds no way through by flying); a ship that blinks over each row in turn always has room to land between rows; the drones are readied for every row in time and one bullet holes THAT row; with 0 pauses every row crumbles by the ship and the ship is never touched; rows on the song's grid; once a phase at most; the real pooled shots carry their places; and every boss in the real `BossEncounter` on its song: rows back to back, no mark, drones readied for every row, room to blink above every row, crumbles only without a pause |
| `BossSignatureTest` | also the geometric waves: at least two a boss, no two with the same numbers, the sequences are the maths they say (Fibonacci, capped factorial / doubling, Pascal mod 2 = Gould's sequence, the primes), and their free run like every signature's |
| `BossSignatureTest` | unchanged checks, now over 7 patterns a boss: a free run at every sampled instant on the three screens, the live cap, pooling, art, loop factor 20 |

The pause check is not in `BossDef.signatures`, so the suites that prove "every pattern leaves a free run" keep that claim for everything else.

Not covered by a machine: how the fast patterns, the geometric waves and the bursts feel on a device. Play-test them.
