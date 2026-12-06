# The pull-back ultimate (1.3.0)

Feature flag `pullback_ultimate` (`FeatureFlags.PullbackUltimate`, group 1.3.0, default ON). Off: the ultimate fires
itself as before 1.3.0, Options has no ULTIMATE row, the cold open has one lesson, no hint mentions the pull.

## Before 1.3.0 (and AUTO today)

`ShipPowerController` counts a cooldown down (rolled in 30 to 60 s, shortened by the weapon level and by pickups) while
the world runs, and calls `Fire()` the frame it reaches zero. There is no input. `UltimateGun` slides out over the last
1.2 s, `ChargeIndicator` shows the charge building and its ready tell, `ShipAttackRunner.Fire()` plays the ship's attack
and `UltimateAudio` / `UltimateShotSound` its sound. That path is untouched: with the setting on AUTO, or the flag off,
every line runs as it did.

## PULL BACK

| | |
|---|---|
| Charged | The charge **banks** instead of firing. Up to `UltimateSettings.MaxBank` (2). |
| Second charge | The cooldown is rerolled and keeps running while one charge is held. With two held it waits, and pickups' cuts are ignored (a capacitor atom says CHARGE FULL). |
| Fire | One sudden pull of the finger toward the bottom of the screen fires **one** charge (`TryPullFire`). The gun jumps to its firing slot on the pull (`UltimateGun.Punch`). |
| Nothing charged | A pull does nothing, and is not remembered for a charge that arrives later. |
| No cooldown | A pull made while the last ultimate is still playing fires **at once**: the two attacks overlap (`ShipAttackRunner` plays up to 4 runs, every verb keeps its state per run). A second top-tier cinematic fired into the first extends the one cinematic state (its ease-out is called off) instead of being refused. Two charges, two quick pulls: two shots. |
| World stopped a moment | A pull made while the world is stopped (a hint's self-pause, a boss's entrance) is kept for `PullBufferSeconds` (0.35 s) and fires as it runs again. |
| Never | Dead, paused (finger up), a world transition, a boss's entrance. |
| Shown | The indicator stays on its ready drawing while a charge is held, and two pips sit over it: full gold = held, filling in four steps = the one being built, dim outline = empty. `ULTIMATE READY` / `ULTIMATE x2` pops at the ship when a charge banks. |

## The detector (`PullBackDetector`, pure)

Fed one sample of the **finger** a frame, in millimetres (`PullBackInput`: the screen's dpi, held to a 110 to 200 mm
long side so a mouse or a wrong dpi report still works). It never looks at the ship.

There are two ways to pull, and one stroke is one pull between them.

### The spike: a sudden pull, fired mid-stroke

A stroke begins when the downward speed (over the trailing 25 ms) reaches 150 mm/s and ends under 75 mm/s. Inside one
stroke a pull fires at once, on the first frame all of this holds:

| Rule | Constant | Value | Keeps out |
|---|---|---|---|
| Spike | `MinSpikeSpeed`, `MaxRampSeconds` | 400 mm/s, reached within 0.04 s of the stroke's start | a drift back, however long |
| Distance | `MinDistance` | 6 mm down (was 12: too much effort) | a twitch |
| Straight | `MaxSideRatio` | sideways at most 0.5 of down (26.6 degrees) | a diagonal dodge |
| Short | `MaxStrokeSeconds` | 0.2 s | a slow drag that ends fast |
| From calm | `CalmWindow`, `CalmMaxTravel` | at most 12 mm of travel in the 0.12 s before | zig-zags, circling, a dodge under way |
| Settled | `PressSettleSeconds` | 0.05 s after the finger lands | the landing slide of a blink |
| Once | `RefractorySeconds` | one a stroke (the next needs the finger seen slow or lifted first, so a hitch can't split one stroke into two); a 0.1 s guard between two (was 0.3 s: a cooldown on the second charge) | a double fire |
| Hitch | `MaxSampleGap` | a frame over 0.1 s restarts tracking | a load hitch |

A spike is about 20 to 50 mm in 0.07 to 0.14 s. It fires 30 to 50 ms into the stroke. On its own it was too much
(user, 1.3.0, on a Flip 7: it "still requires too quick and slightly too long of pull back"): the 25 ms peak caps what
a short stroke can show, so nothing under 12 mm fired, and a 25 mm pull had to be over in 0.1 s.

### The tug: a short, relaxed pull, judged whole

A tug is judged on the whole stroke, not a 25 ms peak: how far it went and how long it took, read once it has stopped.

| Rule | Constant | Value | Keeps out |
|---|---|---|---|
| Begins | `TugStartSpeed`, `TugLookBack` | 50 mm/s down over the drift the finger had before it; it starts where the finger was highest in the 0.05 s before that | |
| Stops | `TugEndSpeed`, `TugHoldSeconds`, `TugHoldRadius` | under 25 mm/s over that drift, and then stays there (up and down, on its drift) 0.04 s within 0.6 mm | a dodge that turns straight back up, or runs on into the next |
| Quick | `TugSeconds`, `TugSpeed` | a hand's stroke (minimum jerk) fitted to its samples took at most 0.11 s, at 68 mm/s or better | an aimed move: 8 mm takes 0.18 s at a brisk pace |
| Distance | `TugDistance` | 5.5 mm down, start to rest, the drift taken out | a twitch |
| Straight | `MaxSideRatio` | as the spike's, the drift taken out | a diagonal dodge |
| Steady | `CalmMaxTravel`, `TugSteadyWindow`, `TugSteadyTolerance` | the spike's calm, and over the 0.3 s before it the finger held one velocity (still, or steering) within 40 mm/s | a move made just as a dodge ends |
| Settled, once | as the spike's | | |

What fires, every seed and frame phase: 8 mm in up to 0.105 s, 7 mm in 0.095 s, 6 mm in 0.08 s (0.06 s at 30 fps),
at 30, 60 and 120 fps, made from a still hand or out of a steering drift. It fires 0.04 s after the stop, about 0.15 s
after an 8 mm tug began. The spike's rules and numbers did not change, so every pull that fired before fires the same
way and at the same moment.

Why 0.11 s and not slower: the dodges in the false-positive model below are the same hand movements as tugs (an aimed
move IS a minimum-jerk stroke), so what keeps them apart is the duration. A brisk aimed 8 mm move takes 0.18 s, and its
fast tail is what a slower tug would catch. Measured (240 min a cell, 60 + 120 fps; brisk pace; the casual pace and the
game-timed patterns are 0.00 for every row, SideZigZag 0.00 for every row, Lateral 0.00 down to 0.12 and 0.004 to
0.025 below it; the last column is the suite's own run, `make test-fast`, brisk pace):

| `TugSeconds` / `TugSpeed` | 8 mm fires up to (30 / 60 / 120 fps) | brisk Anywhere | brisk UpDownZigZag | brisk DownAndBack | brisk, all five | `make test-fast` (8 min a cell) |
|---|---|---|---|---|---|---|
| spike only (before) | never (12 mm and up only) | 0.004 | 0.013 | 0.033 | 0.050 | 0.00 |
| 0.10 / 75 | 0.095 s | 0.008 | 0.013 | 0.038 | 0.058 | 0.00 |
| **0.11 / 68 (shipped)** | **0.105 s** | 0.013 | 0.017 | 0.050 | **0.079** | **0.00** |
| 0.115 / 65 | 0.105 / 0.105 / 0.110 s | 0.025 | 0.033 | 0.058 | 0.117 | UpDownZigZag 0.13 |
| 0.12 / 62.5 | 0.110 s | 0.042 | 0.058 | 0.088 | 0.188 | UpDownZigZag 0.13 |
| 0.125 / 60 | 0.115 s | 0.050 | 0.071 | 0.125 | 0.250 | UpDownZigZag 0.13 |
| 0.13 / 57.7 | 0.120 s | 0.075 | 0.100 | 0.167 | 0.354 | UpDownZigZag 0.13 |
| 0.135 / 55.5 | 0.125 s | 0.083 | 0.183 | 0.238 | 0.529 | UpDownZigZag 0.25 |
| 0.14 / 53.5 | 0.130 s | 0.100 | 0.263 | 0.321 | 0.708 | UpDownZigZag 0.25, DownAndBack 0.25 |

So "8 mm in 0.12 s" at every frame rate (0.13 / 57.7) costs about 0.35 false pulls a minute of brisk dodging, one every
3 minutes, 0.3 more than before, and the suite's brisk check fails; the shipped tuning adds 0.03 a minute over the
spike alone and keeps it at 0.00. The two constants are the dial.

Known limits: a finger resting at the very bottom of the screen has no room to pull (5.5 mm is needed). A fast,
straight-down retreat from a steady hand *is* the gesture, so it fires a held charge; that is the same thing AUTO does
with every charge. A tug made and lifted before it has stopped (0.04 s) is not a pull, but lifting the finger pauses
the run anyway.

### False positives

The repository has no recorded human touch traces, so `PullBackDetectorTest` synthesizes dodging: streams of
minimum-jerk moves whose durations follow Fitts' law at four paces, in five heading patterns, plus sidesteps timed by
the game's own windups (`EnemyBrain.TellFloorSeconds`, a lancer's and a rail mine's aim) and a weave at an elite
burst's shot interval. It logs fires per minute for every cell (`[PULLDET] FP/min ...`) and asserts 0 at the casual and
brisk paces and for the game-timed patterns. The aggressive and frantic paces move faster than an aimed hand does; their
rates are logged and bounded, and come only from fast straight-down moves. (Over longer runs the brisk pace is not
quite 0 for the spike either: the full suite's 30-min cells see one spike in DownAndBack, 0.03 a minute, before the tug
and after it.)

## The setting (`UltimateSettings`, Options > ULTIMATE)

`ULTIMATE  PULL BACK` / `ULTIMATE  AUTO`, the last row of the SWITCHES group, over SHIP PERCH (`UltimateOptions`). In
builds that offer developer mode it sits on top of the developer block and shows with developer mode on.

The default is decided once per install, the first time anything asks (`Resolve`), and written to `ultimateMode`:

- the save already has the tutorial flag (`HasDoneTut`, the real one under developer mode): an **existing pilot**. AUTO,
  and `ultimatePullOffer` is set: the first time their ultimate fires in a real run a chip says
  "New: pull back to fire. Options > ULTIMATE", once.
- otherwise a **new pilot**: PULL BACK, taught by the cold open. `ColdOpen.Build` resolves before the tutorial flag can
  be set, so a first launch is always "new".

A pilot who replays the cold open and fires its ultimate with a pull is moved to PULL BACK, unless they picked a mode in
Options themselves (`ultimateModeChosen`).

Saved through `PrefsSaver`. Synced like START WORLD: `ProgressSnapshot.ultimateMode` (1 AUTO, 2 PULL BACK, 0 = a save
from before 1.3.0). In a merge the newer side wins, and a side with 0 never erases the other's value. A fresh install
that restores a pre-1.3.0 cloud save keeps its own PULL BACK default; the in-run hint teaches it.

## Teaching it

- Cold open, lesson two: see `docs/tutorial.md`.
- Existing pilots, once, after the update (`TriggerLesson`, flag `trigger_lesson_on_update`): their first TAP TO START
  plays the cold open in its pull-only form (`ColdOpenSim.pullOnly`): the bars drop into their ship, then straight to
  PULL BACK with the boss fading in. No HOLD, no curtain. Passing it (`UltimateSettings.OnTutorialPull`) moves them to
  PULL BACK unless they chose a mode in Options; SKIP keeps AUTO and the one-time chip. Either way `triggerLessonDone`
  is set: synced as a `ProgressSnapshot` counter (merged by max = OR), so a second device that pulls the save never
  plays it. Any cold open that carries the pull lesson (a new pilot's, a replay) sets it too. Never in developer mode
  (not due, never marked), never with `pullback_ultimate` off. The run after it is pinned to Space like any cold open's.
- In a run (`FirstTimeHints.PullBack`, `PullBackHint`): "PULL BACK TO FIRE" the first time a charge is held, then on
  held charges 3, 6 and 11, then never. It stops for good once the pilot has fired three ultimates by pulling. Counted
  in charges, device-local; Options > Tutorial clears it.

## Tests

`PullBackDetectorTest` (synthetic traces, false positives per minute), `PullBackUltimateTest` (default and sync, AUTO
unchanged, banking, one pull one shot, pips, hint backoff, the cold open pure and built, the Options row),
`FeatureFlagsTest` (the flag's probe). `TestHarness.Sandbox` pins AUTO and the one-lesson cold open, so every older
suite runs as it always has.
