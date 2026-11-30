# Boss rhythm patterns and the pause check

Two additions to the musical boss fight ([music director](boss-music-director.md), [beat timing](boss-beat-timing.md)):

1. **Fast rhythm patterns**: two per boss, counted in sixteenths of its song (`BossRhythmPatterns.cs`).
2. **The pause check**: one sealed wall per boss, the single attack that cannot be flown round (`BossPauseCheck.cs`).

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

One wall per boss, rail to rail, with no lane. This is the deliberate exception to "everything can be dodged without a pause".

| Boss | Wall | Falls at |
| --- | --- | ---: |
| Void Archon | event horizon | 2.6 u/s |
| Hoarfrost Leviathan | glacier wall | 2.6 u/s |
| Bloom Queen | briar hedge | 2.7 u/s |
| Cinder Drake | firewall | 2.8 u/s |
| Iron Kraken | tidal bore | 2.9 u/s |
| Tempest Engine | squall line | 3.0 u/s |
| Dune-Eater | sandstorm front | 3.1 u/s |

**How a pause gets through.** A pause is: lift the finger (the world freezes while a pause is left), press somewhere else, and the ship blinks to the finger (`movePlayer`: the pause-teleport; its landing erases the hitboxes it lands on). The wall is one row deep and the ship's rows are 3.2 u tall, so once the wall is inside them there is room above it to blink to.

**Timeline.** A tell of three beats, about 1.2 s, starting on a beat (the boss's pose, the klaxon, the wall's line marked rail to rail and its weak spot marked on it), then the shots fan out from the boss's muzzles to the line (.25 to .55 s) and hang there for 1.2 s, then fall. About 2.7 s from the first frame of the warning until anything moves (the timed fallback's tell is 1 s).

**Ways through.**

1. **A pause**, as above.
2. **A hole.** Wall shots are ordinary boss shots: a drone bullet, an ultimate, a sentry or a blink landing ends the one it meets (`HostileShots.ShootDown`, unchanged). A wall shot that is gone takes its two neighbours with it, once, so one hit is a hole about 1.4 u wide (a hull is .56 u). When the wall's tell starts the ship's active drones are readied (`FloatieBattery.ReadyWithin`): each fires once while the wall still hangs, and a bullet going up from the ship always meets the wall because the shots stand .42 u apart.
3. **The weak spot.** Two neighbouring shots, marked from the first frame, 1.2 u beside the ship. Whenever the wall is up and the player has no pause to spend (`IPatternHost.PlayerCanPause`), they crumble: a quarter second before the wall moves, or the moment the last pause is spent while it falls.

**Why the guarantee rests on the weak spot and not on the gun.** The "basic gun" is the drones. A drone slot can be dormant (no core picked up yet), and its bullet can be spent on something else, so "a drone will open it" cannot be promised for every ship in every run. The weak spot needs nothing from the player but to fly to a marked place 1.2 u away with over two seconds to do it. A player with a pause in hand does not get it: for them the wall is whole, and it costs a pause or a hole.

**The cue** (`BossPauseCue.cs`). New players do not know the wall is asking for a pause, so through the warning (the tell and the hang, until the wall moves) the game's own pause icon (`Resources/PauseGlow/pausedGlow_a` / `_b`, flipping on each beat) and the word PAUSE, lettered like the PAUSED caption (the logo's red, a white contour, an ink drop), sit just under the wall's line. It shows only while the player has a pause in hand; with none it shows nothing, since the weak spot crumbles by itself. It pulses on the song's beats, fades the moment the player pauses (on real time: the world is frozen), a hole opens or the last pause is spent, and otherwise freezes with the world. It is kept inside the safe area and the rails, clear of the wall's row, the weak spot's marker and the ship (0.62 u), preferring the middle under the line, then the side away from the ship, then lower, then above the line, and it stays put while its place stays clear. The first three walls a player meets get the whole cue; after that it is the icon alone, a little fainter (PlayerPrefs `boss_pause_cue_seen`, reset with the first-time hints in Options > Tutorial).

**When.** It takes a signature pattern's place, so it lands on a bar line that is a phrase line of the song: on the first landing of a phase when the song has just turned into a drop, otherwise on the phase's second. At most once a phase (three a fight), never the opener. `BossPauseCheck.Enabled = false` removes it; a fight without the signature library (`BossSignatureTuning.Enabled = false`) has none.

## Tests

| Suite | What it proves |
| --- | --- |
| `BossRhythmTest` | every fast pattern of every boss: on the sixteenth grid and its mask from a bar line and mid-bar at every phase; bar, phrase and drop accents; a 2.5 s freeze replays nothing and doubles nothing; a ship that only walks to the telegraphed lane during the tell (3.5 u/s, half the ship's top speed) is never hit on 1080x1920, 1080x2520 and 2400x1080, at every phase and at loop factor 20; the drop preference |
| `BossPauseCheckTest` | per boss on the three screens: sealed (the flood-fill solver finds no way through by flying); the warning's length; a pause gets through; one drone bullet opens a hole in time and the ship flies through it; with 0 pauses and no gun the weak spot crumbles and the ship is never touched; once a phase at most; the real pooled shots carry their places and a real shoot-down opens the hole; the cue: up through the warning only with a pause in hand, gone when the player pauses or a hole opens (the real runner's), frozen with the world, on the beat, the word for the first walls and then the icon (saved), and on seven screens (phones, a notch, a foldable, tablets, a wide window) inside the safe area and clear of the wall, the weak spot and the ship wherever it flies; in the real fight it shows for every wall with a pause in hand, never without one, and never over the bot's ship |
| `BossSignatureTest` | unchanged checks, now over 7 patterns a boss: a free run at every sampled instant on the three screens, the live cap, pooling, art, loop factor 20 |

The pause check is not in `BossDef.signatures`, so the suites that prove "every pattern leaves a free run" keep that claim for everything else.

Not covered by a machine: how the fast patterns and the wall feel on a device. Play-test them.
