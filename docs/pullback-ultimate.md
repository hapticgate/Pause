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

A pull is about 20 to 50 mm in 0.07 to 0.14 s. It fires 30 to 50 ms into the stroke.

Known limits: a finger resting at the very bottom of the screen has no room to pull (6 mm is needed). A fast,
straight-down retreat from a steady hand *is* the gesture, so it fires a held charge; that is the same thing AUTO does
with every charge.

### False positives

The repository has no recorded human touch traces, so `PullBackDetectorTest` synthesizes dodging: streams of
minimum-jerk moves whose durations follow Fitts' law at four paces, in five heading patterns, plus sidesteps timed by
the game's own windups (`EnemyBrain.TellFloorSeconds`, a lancer's and a rail mine's aim) and a weave at an elite
burst's shot interval. It logs fires per minute for every cell (`[PULLDET] FP/min ...`) and asserts 0 at the casual and
brisk paces and for the game-timed patterns. The aggressive and frantic paces move faster than an aimed hand does; their
rates are logged and bounded, and come only from fast straight-down moves.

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
