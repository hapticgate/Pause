# The tutorial: THE FIRST PAUSE, then FIRST FLIGHT

There is no tutorial level. A first launch plays a ten-second playable cold open on top of the home intro, and the
first real runs name everything else once, the first time it appears. Approved mock: "Pause Tutorial Concepts"
(directions C and B). The old `tutorialS5` scene, the robot and the LIFT OFF hop are gone.

## 1. The cold open (`ColdOpen`, `ColdOpenSim`, `ColdOpenAudio`)

Who gets it: `ColdOpen.Due`, asked at the intro's TAP TO START. True when the tutorial flag (`HasDoneTut`) is not
set, or when a replay was asked for (`IntroLaunch.ArmReplay`, from Options > Tutorial or any PLAY pressed before the
flag exists). A returning pilot's tap hands the home menu over exactly as before.

Where it plays: in the home scene, on the intro. `HomeIntro` keeps the menu held and Space up, `IntroSim.toPlay`
stops the wipe, the dock and the buttons, and the hand-off never finishes by itself. `ColdOpen` is a child of the
intro; it ends by loading `gameS1` the way PLAY does.

| Beat | Time | What happens | Ends when |
|---|---|---|---|
| BarsDrop | 0 to 1.3 s | The logo's two pause bars leave the sign and land under Neon Comet as its exhaust; the ship rises in; HOLD strikes at 0.7 s. No control. | 1.3 s |
| Hold | from 1.3 s | HOLD, a ring under the ship. The world runs only while the finger is down. | the held finger has steered 50 mock px |
| Curtain | about 3.5 s | The dim Space boss fades in and a full-width pink curtain falls at 190 px/s. Inside 230 px time drags (down to 12 %) and LET GO strikes; 70 px short of the ship time stops itself. | the curtain is near and the world is frozen |
| TapPast | about 5.5 s | Frozen: red inner glow, giant pause bars, colour drained. TAP PAST IT, a ring above the curtain. | a blink from 16 px under the curtain to 34 px over it |
| Snap | about 7 s | The curtain shatters, the boss pulls back, PAUSE lights with "5 A RUN · TOP LEFT", five pips fly to the top left. `HasDoneTut` is set here. | 2.8 s |
| Done | about 10 s | `gameS1` loads: the run's own entry, WORLD 1 · SPACE, READY / GO. | |

Rules:

- The ship rides 64 mock px above the finger. Until the curtain is passed it flies only in the lower 55 % of the
  screen, so there is always room above the curtain to land in; a blink past it may land higher.
- A sign sits in the top band and moves to the bottom when the finger is above 46 % of the screen. A tap on a sign
  puts it out. SKIP is always on screen (top right, finger-sized tap area); Android Back is SKIP.
- Steering up into the curtain only meets the self-freeze. If a hitch carries the ship across without a blink, the
  curtain comes again above the ship (never a pass, never a hit).
- The drag is scripted and exists only here. The game has no slow motion mechanic.
- Nothing is new art. Ship: `ShipHullArt.StockRest(ShipId.Starter)`. Boss: `BossArt.Body` of the Space boss through
  the intro's neon shader (grey, 55 % bright, 75 % alpha). Curtain: `BossArt.Shot`. Bars, signs, ring, freeze and pips
  are drawn in code in the intro's red (`HomeIntro.SeamRed`) and white. Pink is the Space cue and this is Space.
- Sound: the intro's neon buzz and tick for every sign and freeze (`IntroAudio`); the tape-stop, the unpause snap,
  the curtain shatter and the hints' "time catch" are synthesised in `ColdOpenAudio` (no audio files).

The Season 2 message waits for TAP TO START (`HomeIntro.HoldsMessages`) and never shows over the gate or the cold
open; a tap on it is not a tap to start.

## 2. First-time hints (`FirstTimeHints`, `FirstTimeHintsRunner`)

`FirstTimeHints.Table` is the whole design: id, save key, trigger, icon, line, self-pause seconds.

| Hint | Fires when | Self-pause |
|---|---|---|
| Blink | the first enemy closes on the ship (within 27 % of the view's height, in its column) | 2.2 s, ring on the enemy |
| StarDust | the first star dust is on screen | |
| ShotAtom | the first shot atom is on screen | |
| PauseLimit | pauses first fall to 2 | |
| OutOfPauses | pauses first reach 0 | |
| FirstHit | the first heart is lost | |
| Shield | the first blue atom is on screen | |
| MineLaser | a rail mine first takes aim | 1.3 s |
| Elite | the first elite joins the fight | 1.4 s, ring on the elite |
| BossWarning | the first BOSS INCOMING (0.9 s after the banner) | |
| Codex | the first codex entry | |

- One PlayerPrefs bit each (`hint_seen_<key>`), device-local. A hint is marked seen when its chip actually shows.
- The runner rides along in `gameS1` until every hint is seen, then deletes itself. It watches the run (the elite
  and rail mine lists, the pause count, hearts lost, `BossWarning.Beat`, `Codex.Discovered`, a 5 Hz scan of pickups
  and enemies) instead of being called by it.
- The chip is the CodexToast strip (same plate, width, type floor). Top band under the HUD; the bottom strip while
  the finger is high. Hides after 3 s. A tap on it puts it out and is nothing else: the world is held, no pause is
  spent, the ship is not steered.
- A self-pause only starts when the world is running and no scripted moment owns it. It is free, a blink ends it
  early, and there are at most 6 a run.
- The run asks three questions: `FirstTimeHints.HoldsWorld` (moveBackGround), `FreePress` (score, movePlayer,
  PauseSlam) and `PressOnChip` (movePlayer).

## 3. Replay and reset

- Options > Tutorial (`leaderboard.playTut`): clears every hint bit and replays the cold open. Progress and the
  tutorial flag are untouched.
- The Season 2 restart (`Season2Migration`): clears the tutorial flag in the save (`ResetTutorial`) and the hint
  bits on the device (`WipeLocalTutorial`, and `AfterReconcile` for a merge that migrated). A Season 1 save's flag
  never comes back through a cloud merge. First Flight stays unlocked.

## Tests

`ColdOpenSimTest` (the rules on a fake clock), `ColdOpenTest` (the built cold open over `startS4`),
`FirstTimeHintsTest`, `Season2MigrationTest.TutorialRestarts`, `IntroSimTest.IntoPlay`, and the `coldopen-*` and
`game-hint*` screens of `ScreenFitTest`.
