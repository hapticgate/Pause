# The tutorial: THE FIRST PAUSE, then FIRST FLIGHT

There is no tutorial level. A first launch plays a ten-second playable cold open on top of the home intro, and the
first real runs name the few things a pilot cannot work out alone, once per save, the first time each appears. Approved mock: "Pause Tutorial Concepts"
(directions C and B). The old `tutorialS5` scene, the robot and the LIFT OFF hop are gone.

## 1. The cold open (`ColdOpen`, `ColdOpenSim`, `ColdOpenAudio`)

Who gets it: `ColdOpen.Due`, asked at the intro's TAP TO START. True when the tutorial flag (`HasDoneTut`) is not
set, or when a replay was asked for (`IntroLaunch.ArmReplay`, from Settings > Tutorial or any PLAY pressed before the
flag exists). A returning pilot's tap hands the home menu over exactly as before.

Where it plays: in the home scene, on the intro. `HomeIntro` keeps the menu held and Space up, `IntroSim.toPlay`
stops the wipe, the dock and the buttons, and the hand-off never finishes by itself. `ColdOpen` is a child of the
intro; it ends by loading `gameS1` the way PLAY does.

| Beat | Time | What happens | Ends when |
|---|---|---|---|
| BarsDrop | 0 to 1.95 s | The logo's two pause bars leave the sign (1.35 s flight) and land under Neon Comet as its exhaust; the ship rises in (1.65 s); HOLD strikes at 1.05 s. No control. | 1.95 s |
| Hold | from 1.95 s | HOLD, a ring under the ship. The world runs only while the finger is down. | the held finger has steered 50 mock px |
| Curtain | about 3.5 s | The dim Space boss fades in and a full-width pink curtain falls at 190 px/s. Inside 230 px time drags (down to 12 %) and LET GO strikes; 70 px short of the ship time stops itself. | the curtain is near and the world is frozen |
| TapPast | about 5.5 s | Frozen: red inner glow, giant pause bars, colour drained. TAP PAST IT, a ring above the curtain. | a blink from 16 px under the curtain to 34 px over it |
| PullBack (1.3.0) | from the blink | LESSON TWO. The curtain shatters but the boss stays. The ship's own charge drawing fills at its nose in 1.05 s, PULL BACK lights ("SWIPE DOWN TO FIRE"), and every 2.6 s THE SLINGSHOT plays (2026-12-13, players kept tapping): a ghost fingertip lands under the ship and presses (0.45 s), holds (to 0.83 s), drags 110 px straight down in 0.17 s (a pull that fires) on an elastic band from the ship's wings while the ghost ship is pulled back, then the band snaps and the ship springs home with a flash; chevrons run down both sides of the ship. It plays with the finger lifted too (no bare "touch here" ring once charged). A held finger gets a live band that tightens as the finger comes down. Two quick taps in a row (each under 0.3 s and 14 px) light the stronger hint: the line says DON'T TAP · HOLD, THEN DRAG DOWN, the slingshot grows and draws its track, one nudge (sound + haptic); a held stroke puts it out. Letting go still pauses, and the moment the finger lifts the line says PUT YOUR FINGER BACK · THEN PULL DOWN, breathing (a gentle swell and brighten, 1.2 Hz; a sign tapped away lights again for it) until the finger touches again; the tap hint wins over it. An attempt that was not a pull is coached for 3.3 s (A LITTLE QUICKER / A LITTLE FARTHER / STRAIGHT DOWN / HOLD STILL, THEN PULL). | one real pull of the held finger, with the ultimate charged (`PullBackDetector`, the run's own detector and thresholds) |
| Fire (1.3.0) | 1.2 s | The shot goes from the nose into the boss (white core, Space pink, gone in 0.28 s), the ship's shot sound plays, the boss flashes and shakes at 0.08 s. `HasDoneTut` is set two frames after the pull. | 0.8 s |
| Snap | about 9 s (after Fire with lesson two) | The curtain shatters, the boss pulls back (1.2 s), PAUSE lights with "5 A RUN · TOP LEFT", five pips fly to the top left (from 1.35 s). `HasDoneTut` is set two frames after the blink (its disk write waits for the hand-off). The world eases from the drag back to full speed over 0.3 s. | 4.8 s (PAUSE and its line are read in it) |
| Done | about 12 s | `gameS1` loads: the run's own entry, WORLD 1 · SPACE, READY / GO. | |

Two lessons since 1.3.0 (`ColdOpenSim.pullLesson`; `ColdOpen.PullLessonOverride` turns it off for tests and captures): JUMP OVER (the blink past
the curtain) and FIRE THE ULTIMATE (PullBack, Fire). With the lesson on, the blink is `crossed`, not `passed`: the
tutorial is marked done when the pull fires (or on SKIP). With the lesson off (tests only) the two rows marked 1.3.0 do not
exist and the blink is the pass, as before. See `docs/pullback-ultimate.md`.

Rules:

- The ship rides 64 mock px above the finger. Until the curtain is passed it flies only in the lower 55 % of the
  screen, so there is always room above the curtain to land in; a blink past it may land higher.
- A sign sits in the top band and moves to the bottom when the finger is above 46 % of the screen. A tap on a sign
  puts it out. Every sign that goes by itself stays lit 1.5 x as long as it did (ReadBase 1.8 s + 0.09 s a character).
- PACE (user, 2026-12-13: "slow it down"): every scripted beat, sign hold, demonstration loop and transition is 1.5 x
  what it was (`ColdOpenSim.Pace`). Not slowed: the curtain's fall, the drag and the self-freeze (the world's own
  motion), the slingshot's 0.17 s drag (it is a pull that fires), the band snap, the shot, the shatter, the sign's strike
  flicker, the pip flights, the hand-off's gateway (it matches the run's portal arrival) and `PullBackDetector`.
- THE FIRST LAUNCH CANNOT BE SKIPPED (user, 2026-12-13): while the tutorial has never been passed (`ColdOpen.Done`
  false: the first launch, or PLAY before it was ever passed) there is no SKIP button, Android Back in the cold open is
  consumed and does nothing, and the intro before it cannot be hurried (`IntroSim.noRush`: taps before TAP TO START
  neither fold the HapticGate mark early nor speed it up). A replay of a passed tutorial (Settings > Tutorial) and the update's
  pull-only lesson keep SKIP (top right, finger-sized tap area; Android Back is SKIP there) and the intro's tap to
  hurry. The flag is only set by the pass (the pull, or the blink with lesson two off): an app killed mid-way plays
  the cold open again from the logo on its next launch.
- Steering up into the curtain only meets the self-freeze. If a hitch carries the ship across without a blink, the
  curtain comes again above the ship (never a pass, never a hit).
- The drag is scripted and exists only here. The game has no slow motion mechanic.
- Nothing is new art. Ship: `ShipHullArt.StockRest(ShipId.Starter)`. Boss: `BossArt.Body` of the Space boss through
  the intro's neon shader (grey, 55 % bright, 75 % alpha). Curtain: `BossArt.Shot`. Bars, signs, ring, freeze and pips
  are drawn in code in the intro's red (`HomeIntro.SeamRed`) and white. Pink is the Space cue and this is Space.
- Sound: the intro's neon buzz and tick for every sign and freeze (`IntroAudio`); the tape-stop, the unpause snap,
  the curtain shatter and the hints' "time catch" are synthesised in `ColdOpenAudio` (no audio files).

The Season 2 message waits for TAP TO START (`HomeIntro.HoldsMessages`) and never shows over the HapticGate mark or the cold
open; a tap on it is not a tap to start.

### The hand-off into the run (`ColdOpenHandOff`, `PortalArrival`)

The cold open still plays in the home scene and the run still lives in `gameS1`. The switch between them is the
game's own gateway: the ship leaves the cold open through the portal and arrives in the run through it, the way every
run in Space begins. The scene change happens inside the gateway.

1. The cold open ends (3.2 s after the curtain is passed): the vortex opens at the ship (the portal arrival's own
   opening, `ColdOpenHandOff.ExitPortalScale`) and the ship dives into it (`ExitShipScale`). 1.1 s, `ExitSeconds`.
2. The run is asked for, with the vortex standing open and empty in the last frame.
3. The run (pinned to Space) plays its normal portal arrival (`WorldEntry`, `ColdOpenHandOff.EntryDue`), placed where
   the cold open's gateway stood and already open (`TakeArrival`, `PortalArrival.OpenAt`): the ship flies out of it
   onto the pilot's finger and it closes (2.1 s).

SKIP leaves at once (no dive); the run's arrival then opens from nothing at the ship's place.

| What would jump | What carries it across |
|---|---|
| The load hitch | `gameS1` is preloaded from the cold open's first frame with its activation held. The one frame that runs its `Awake` / `Start` shows the cold open's last frame (a screenshot over everything). |
| The field of view (menus 2.85 u half-width, runs 3.72 u) | The cold open zooms the home camera out to the run's view during the bars' drop. |
| The sky | The run flies the same Space variant and orientation, each tile layer from the scroll it had reached, at the same speed. |
| The ship | Same hull (the equipped ship), same size on screen, same perch above the finger. It goes into the gateway and comes out of the same gateway. |
| READY / GO, the SPACE banner | Neither on a hand-off: the countdown is skipped, the banner is not shown. |
| The rails and the HUD | They fade in as the screenshot dissolves (0.55 s); the five pips fly onto the HUD's pause counter. |
| The finger | A finger (or mouse button) that is down at the hand-off is still down in the run: the scene load clears Unity's input state, so the hold is carried over it (`TouchInput.CarryHold`, `HeldCarry`) until it is let go. This arrival (the cold open's gateway, played through) runs on real time, finger or not (`PortalArrival.RealTime`), and the ship comes out onto the held finger, or its start. Once it is through, a lift is the pause and the next touch the blink, as ever. |
| The safety | If the run never arrives, the cover and the carried hold are let go after 10 s (`MaxWaitSeconds`). |

Music: the cold open has no song of its own (the old tutorial's track played under it for a while and took away from
the intro; it is deleted). No music plays under it either: the home music the intro started fades out
over `ColdOpen.MusicFadeSeconds` as the cold open begins (`MenuMusic.HushForTutorial`) and is stopped, and the run's
song starts with the run as after any PLAY. The cold open's own sounds (bars, sign buzz, tape stop, snap, shatter, pip ticks)
are unchanged.

Why not move the cold open into `gameS1`: the bars drop out of the logo the intro has just lit, on the home scene's
own objects, so the cold open would then need the same hand-off at its start instead of its end, and it would put
tutorial switches into every run system (spawners, score, hearts, boss clock).

## 2. First-time hints (`FirstTimeHints`, `FirstTimeHintsRunner`)

`FirstTimeHints.Table` is the whole design: id, save key, trigger, icon, line, self-pause seconds.

| Hint | Fires when | Line | Self-pause |
|---|---|---|---|
| Blink | the first enemy closes on the ship (within 27 % of the view's height, in its column) | "*Let go* to stop time. *Tap* to blink" | 2.5 s, ring on the enemy |
| OutOfPauses | pauses first reach 0 | "*Out of pauses*. *Red atoms* give one back" | |
| MineLaser | a rail mine's warning line is first drawn on screen, mine and line in view, with at least half its warning still to come | "*Rail mine*: get off the line" | 2.5 s, on the drawn line |
| Elite | the first elite joins the fight | "*Elite*: a blink hits for 2 hearts, not a kill" | 2.5 s, ring on the elite |
| PullBack (1.3.0) | an ultimate is first charged and held, for a pilot on PULL BACK who has never fired one by pulling (the cold open's pull counts) | "*PULL BACK* TO FIRE" | |
| PullBackOffer (1.3.0) | an existing pilot's ultimate fires itself (AUTO), once | "New: *pull back* to fire. *Settings* > ULTIMATE" | |

Retired (user, 2026-12-14: "tone back some of the more intuitive tutorial points"; `FirstTimeHints.Retired`). They never
fire and count as seen; their rows and keys stay so a key is never reused, and one comes back by leaving the list:

| Hint | Was | Why it went |
|---|---|---|
| StarDust | "*Star dust*: cash for ships and boosters" | a pickup, picked up and spent on sight |
| ShotAtom | "Kills drop *shot atoms*: they upgrade your drones" | a pickup; the drones show their upgrades (#638) |
| PauseLimit | "*5 pauses* a run. Red atoms give one back" | the cold open teaches "5 A RUN · TOP LEFT"; the refill moved into OutOfPauses |
| FirstHit | "A hit costs a *heart* and *5 speed*" | the HUD's hearts row shows it |
| Shield | "*Shield*: ram them. Anything you touch breaks" | the shield shows itself on the first ram |
| BossWarning | "A *boss* is coming. Dodge its fire" | BOSS INCOMING is its own banner |
| Atlas Log | "Your *Atlas Log* lives on the home screen" | NEW ATLAS LOG ENTRY is its own toast |

- ONCE PER SAVE, EVER. One PlayerPrefs bit each (`hint_seen_<key>`). A hint is marked seen when its chip actually
  shows, and the bit is written to disk at once (`PrefsSaver.SaveNow`, not the 10 s batch). The bits, and
  `PullBackHint`'s counters, ride the cloud save (`ProgressSnapshot.CounterKeys`, merged by max), so a restored save or
  a second device does not teach them again. Replay after a death, the next run and Settings > Tutorial never clear
  them. The two pull-back hints are each for one kind of pilot (`FirstTimeHints.Applies`); to anyone else they count as
  seen.
- The runner rides along in `gameS1` until every hint is seen, then deletes itself. It watches the run (the elite
  and rail mine lists, the pause count, the ultimate's bank, a 5 Hz scan of enemies) instead of being called by it.
- The chip is the AtlasLogToast strip (same plate, width, type floor). Top band under the HUD; the bottom strip while
  the finger is high. Hides after its reading time (`DwellSeconds`: its fade-in, 1.2 s and .06 s a character, at
  least 3 s). A tap on it puts it out and is nothing else: the world is held, no pause is
  spent, the ship is not steered.
- Time stopped: a chip shown while a self-pause holds the world, and the Blink chip ("Let go to stop time"),
  wear the PAUSED look around a line that stays readable (`FirstTimeHintsRunner.PausedStyleFor`): a "TIME STOPPED"
  tab above it in `PausedLabel.Letter`'s logo lettering, the in-run icon's red-glow `PauseGlow` bars with
  `PausedOverlayAnim`'s pop-in and glint in the icon slot, `PausedLabel`'s red halo and a red accent along the foot,
  and the chip pops on `PausedLabel`'s squash and stretch ticks. The line keeps the chip's face, size and sentence
  case (white, ink outline and shadow); its emphasis is the PAUSED red lifted toward white (over 5:1 on the ink).
  Words, place, timing and tap are the same as any chip.
- One at a time, with air: the next queued chip waits 0.8 s (`GapSeconds`) after the last one went by itself; an
  urgent chip that cuts one off before it was read brings it back after. No chip shows while something else owns the
  screen (`Covered`: a banner or danger card, BOSS INCOMING's banner, a boss entrance, the run's entry): the others
  wait in the queue, an urgent one is not taken and fires the next time its moment comes. A chip already up when a
  banner arrives keeps the rest of its time for after it. The atlas log chip waits for the NEW ATLAS LOG ENTRY toast it
  explains to be read first.
- Reading time: a chip's time (and a queued chip's wait) count only while the game is running. Pause and the chip
  stays at full strength until the game resumes, then finishes its remaining time. Its fade-in runs on real time.
- A self-pause only starts when the world is running and no scripted moment owns it. Every one lasts the same 2.5 s
  (`FirstTimeHints.SelfPauseSeconds`; 3.5 s until 2026-12-14). It is free, a blink ends it early, and there are at most 6 a run.
- The rail mine's freeze waits for the warning: a mine's windup draws its blinking aim line only for its last
  `RailMineLaser.AimSeconds` (0.5 to 0.7 s), so the hint fires on the line's first drawn frame
  (`FirstTimeHintsRunner.MineWarningShown`: drawn, and still drawn for at least 0.05 s, and at least half the warning
  still to come), never on the windup's start. The windup is the world's clock, so it is frozen with the world:
  the beam cannot fire inside the freeze, and after it the pilot still has the rest of the warning to get off the line.
- The shield chip's "anything you touch breaks" is the shield's ram (`collisionDetection`): every ordinary enemy,
  asteroid and hostile shot or beam it touches breaks. An elite it rams loses a heart instead (`EliteShip.ShieldRam`,
  at most one every 0.5 s), and a boss takes a ram hit (`BossRam`).
- The run asks three questions: `FirstTimeHints.HoldsWorld` (moveBackGround), `FreePress` (score, movePlayer,
  PauseSlam) and `PressOnChip` (movePlayer).

### The gentle start (`FirstFlightRamp`)

The first real run after the cold open (a fresh install, a Season 2 restart, an Settings > Tutorial replay) is fed
slowly in World 1; every later run is unchanged. The cold open's end leaves a saved mark, the next real run takes it.
It is not a mode: it multiplies into the spawn director's own roll, lowers `EnemyDensity`'s own threat ceiling and adds
a "first flight" reason to the directors' own gates. At 75 s every factor is exactly 1. The boss clock is untouched.

| Seconds after the calm window | Spawn rate vs normal | Threats allowed (normal 11) | Held back until |
|---|---|---|---|
| 0 | 40 % | 1 | |
| 10 | 43 % | 1.5 | |
| 25 | | | the asteroid field, world hazards (40 s until the star dust and shot atom chips were retired) |
| 30 | 61 % | 4.5 | |
| 50 | | | rail mines (and their lasers) |
| 60 | 94 % | 10 | |
| 75 | 100 % | 11 | (the ramp ends) |
| 85 | | | elites |

The spawn director's own calm arrival is untouched and comes first: 8 s with nothing spawning (skipped by a ship
launching at SPEED 10+), then the opening heavy and the board filling one slot at a time. The ramp's clock only runs
while the director is spawning, so it starts where the calm window ends, or at once for a fast ship.

All of it is one tuning block at the top of `FirstFlightRamp.cs`. Enemy speed is the board's scroll, and a first run
already opens at the starter ship's speed 0 and ramps on the normal curve, so speed needed no factor of its own.

## 3. Replay and reset

- Settings > Tutorial (`leaderboard.playTut`): replays the cold open only. Progress, the tutorial flag and every hint
  bit are untouched: a hint already seen never shows again (until 2026-12-14 the replay cleared them all).
- The Season 2 restart (`Season2Migration`): clears the tutorial flag and the hint bits in the save (`ResetTutorial`)
  and the hint bits on the device (`WipeLocalTutorial`, and `AfterReconcile` for a merge that migrated). A Season 1 save's flag
  never comes back through a cloud merge. First Flight stays unlocked.

## Tests

`ColdOpenSimTest` (the rules on a fake clock), `ColdOpenTest` (the built cold open over `startS4`),
`ColdOpenHandOffTest` (the hand-off, measured), `FirstFlightRampTest`, `FirstTimeHintsTest`, `PullBackUltimateTest` (lesson two, the pull-back hints), `Season2MigrationTest.TutorialRestarts`, `IntroSimTest.IntoPlay`, and the `coldopen-*` and
`game-hint*` screens of `ScreenFitTest`.
