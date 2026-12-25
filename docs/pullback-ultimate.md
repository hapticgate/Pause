# The pull-back ultimate (1.3.0)

Always on. It shipped behind the feature flag `pullback_ultimate` (default ON) in 1.3.0 and 1.4.0; the flag was retired
in 1.5.0 (its saved developer override is swept: `FeatureFlags.RetiredIds`), and with it the flag-off path (no Options
row, a one-lesson cold open).

## Before 1.3.0 (and AUTO today)

`ShipPowerController` counts a cooldown down (rolled in 30 to 60 s, shortened by the weapon level and by pickups) while
the world runs, and calls `Fire()` the frame it reaches zero. There is no input. `UltimateGun` slides out over the last
1.2 s, `ChargeIndicator` shows the charge building and its ready tell, `ShipAttackRunner.Fire()` plays the ship's attack
and `UltimateAudio` / `UltimateShotSound` its sound. That path is untouched: with the setting on AUTO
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
| Shown | Each banked charge is a munition **hovering just ahead of a wing** (`WingAmmo`, below): left wing = the first, right wing = the second. The charge indicator at the nose is **not drawn** in PULL BACK (it still runs: ticks, release, the firing slot). `ULTIMATE READY` / `ULTIMATE x2` pops at the ship when a charge banks. (Until 2026-12-08 two small yellow diamond pips over the indicator did this; the user found them not clear enough and they are gone.) |
| Fired | The pull spends the outer loaded munition: it slides into the firing slot ahead of the nose, locks, and the ultimate fires at the lock (`ShipPowerController.ChamberSeconds`, 0.12 s), with the trigger effect (`UltimateTriggerFx`, below). |

## The wing ammo and the trigger effect (2026-12-08)

User: the diamonds "seem to not be a good enough indicator that it's ready ... we [want] the ultimates to be like a loaded
'something' under each ship's wings, clear as day that they are ready and able to shoot", for every ship, and "an effect
that shows when an ultimate was triggered via pull mechanic".

Same day, after seeing the first version (munitions under the wings, the loader still at the nose): "have the weapons
hover in front of the wings so it can be visible and get rid of that loader in front of the ships too ... less bloat
around the ship ... when a firing happens the armed ammo comes into position and then gets triggered".

**Wing ammo** (`WingAmmo`, PULL BACK only). Each ship carries its own ultimate's ammunition: Neon Comet a comet canister,
Volt Viper a capacitor cell, Solar Fang a sunfire fang, Crimson Halo a haloed rail slug, Ion Lancer an ion cell, Jade
Phantom a ghost-fire capsule, Gold Warden a missile, Lightning a javelin rocket, Ligher a lit fuel canister, Paranoid an
eye pod, Ninja a shuriken clip, Saboteur a limpet mine, UFO a probe saucer, Dove a feather dart, Turtle a shell disc,
Paragon a warhead. Art: PixelLab, one drawing per ship (`Art/Weapons~/wing-ammo/`, `picks.json`), assembled by
`tools/build_sheet.py` into `Resources/Weapons/WingAmmo.png` with its derived drawings (glint x3, ghost, three fill steps,
white silhouette, glow ring). Drawn at the hull's own pixel density, hovering with a slow 1.5-pixel bob (both wings
together). Pickup flashes the nose indicator used to show (red atom, capacitor) flash the munitions instead.

| Slot state | Shown |
|---|---|
| Loaded (a held charge) | The munition, a glow ring in the weapon's energy colour breathing in four hard levels, a white glint down its body every 1.1 s (the two wings half a beat apart). It arrives with two ticks of white silhouette and a scale punch (1.45 to 1 over 0.22 s). |
| Filling (the charge being built) | Its ghost filling from the bottom up in four steps. |
| Empty | The ghost, faint. |

The mounts (`WingHardpoints`) are measured off each hull by `tools/wings.py` (the painted column at 0.62 of the
half-width; the top of its paint is the wing's leading edge) and written by `tools/emit_hardpoints.py`: the munition's
drawing sits 3 px clear above that edge. The hull's bob and bank per column are carried. A spinning hull (Ninja, UFO) keeps its ammo level beside it.

**The trigger** (`UltimateTriggerFx`), when a pull spends a charge. CHAMBER (0.12 s): the outer munition (the right wing
when both are held) slides off its wing into the firing slot ahead of the nose, growing a little, light haptic. LOCK: the
ultimate fires (`ShipPowerController.ServiceChamber`); the munition flashes white; round the ship the weapon's flash star,
a shockwave ring in its energy colour, twelve speed lines, a camera kick, a medium haptic and the ultimate's name
(`COMET DIVE!`). Then the munition streaks up from the slot on the weapon's own sparks and bursts in its muzzle flash.
Two pulls back to back both chamber (no wait between charges); a red atom's free shot waits for a chambering one; a
death drops it. Reduce motion: no kick, no speed lines. Tests: `WingAmmoTest` (every ship), the
indicator section of `PullBackUltimateTest`.

## The detector (`PullBackDetector`, pure)

Fed one sample of the **finger** a frame, in millimetres (`PullBackInput`: the screen's dpi, held to a 110 to 200 mm
long side so a mouse or a wrong dpi report still works). It never looks at the ship.

There are two ways to pull, and one stroke is one pull between them.

### The spike: a sudden pull, fired mid-stroke

A stroke begins when the downward speed (over the trailing 25 ms) reaches 150 mm/s and ends under 75 mm/s. Inside one
stroke a pull fires at once, on the first frame all of this holds:

| Rule | Constant | Value | Keeps out |
|---|---|---|---|
| Spike | `MinSpikeSpeed`, `MaxRampSeconds` | 440 mm/s (400 until 2026-12-21), reached within 0.04 s of the stroke's start | a drift back, however long |
| Distance | `MinDistance` | 6 mm down (was 12: too much effort) | a twitch |
| Straight | `MaxSideRatio` | sideways at most 0.5 of down (26.6 degrees) | a diagonal dodge |
| Short | `MaxStrokeSeconds` | 0.2 s | a slow drag that ends fast |
| From calm | `CalmWindow`, `CalmMaxTravel` | at most 18 mm of travel in the 0.12 s before (12 until the device log: measured, it barely matters; the tug's STEADY rule is the one that keeps dodges out) | zig-zags, circling, a dodge under way |
| Settled | `PressSettleSeconds` | 0.05 s after the finger lands | the landing slide of a blink |
| Once | `RefractorySeconds` | one a stroke (the next needs the finger seen slow or lifted first, so a hitch can't split one stroke into two); a 0.1 s guard between two (was 0.3 s: a cooldown on the second charge) | a double fire |
| Hitch | `MaxSampleGap` | a frame over 0.1 s restarts tracking | a load hitch |

A spike is about 20 to 50 mm in 0.07 to 0.14 s. It fires 30 to 50 ms into the stroke. On its own it was too much
(user, 1.3.0, on a Flip 7: it "still requires too quick and slightly too long of pull back"): the 25 ms peak caps what
a short stroke can show, so nothing under 12 mm fired, and a 25 mm pull had to be over in 0.1 s.

### The tug: a pull at the hand's own pace, fired mid-stroke

The first tug (judged whole once the finger had stopped and held still 0.04 s, at most 0.11 s long) still missed the
user's real pulls. A Samsung Flip 7 (60 fps, 0.0605 mm a pixel) logged every stroke (`[PULLDBG]`, developer builds):
the user's pulls are 14 to 44 mm, peak at 190 to 380 mm/s, and take 0.11 to 0.4 s; every one of them turned straight
back up at 30 to 55 mm/s within 0.03 to 0.05 s, so none was ever "held", and none came close to 0.11 s. All the misses
were the detector's: none was a pull refused for want of a charge.

So the tug now fires mid-stroke, as soon as its speed has peaked. A hand's stroke (minimum jerk) peaks halfway at 1.875
times its average speed: twice the way to the peak is the stroke's distance, and that over the peak its pace. The peak
is read off a parabola through the speeds around it, and the speed window's averaging taken back out.

| Rule | Constant | Value | Keeps out |
|---|---|---|---|
| Begins | `TugStartSpeed`, `TugLookBack` | 50 mm/s down over the drift the finger had before it; it starts where the finger was highest in the 0.05 s before that | |
| Judged | `TugPeakDrop`, `TugMinPeak` | once, the frame the speed falls under 0.95 of its best (a peak of 110 mm/s or more; 100 until 2026-12-21) | touch jitter |
| Quick | `TugPaceSeconds`, `TugPacePerBit` | at most 0.0545 + 0.0545 s x log2(distance / 8 mm + 1): 8 mm in 0.109 s, 12 mm in 0.127 s (0.06 + 0.06 until 2026-12-21) | an aimed short move (8 mm takes 0.18 s at a brisk pace) |
| ... or a longer pull | `TugLongDistance`, `TugLongPeak`, `TugLongPeakPerMm` | 10 mm or more, peaking at 137.5 mm/s plus 6.6 for each mm over 10: 12 mm at 151 mm/s, 20 at 203, 30 at 269 (125 + 6 until 2026-12-21) | a slow move straight down |
| Distance | `TugDistance` | 5.5 mm, both the whole stroke and the way come when it fires | a twitch |
| Straight | `MaxSideRatio` | as the spike's, the drift taken out, when it fires | a diagonal dodge |
| Steady | `CalmMaxTravel`, `TugSteadyWindow`, `TugSteadyTolerance` | the spike's calm, and over the 0.345 s before it the finger held one velocity (still, or steering) within 35 mm/s (0.3 s / 40 mm/s until 2026-12-13) | a move made just as a dodge ends |
| Settled, once | as the spike's | | |

What the finger does after does not matter. A stroke too short for its peak to be read off a frame or two (a 6 mm
flick at 30 fps) is judged whole when it stops instead, its duration a minimum-jerk stroke fitted to its samples, on
the same QUICK bound. A 23 mm pull of 0.13 s fires 0.1 s in, as its speed turns, not after it has stopped.

The user's logged strokes are regression traces in `PullBackDetectorTest` (each as the minimum-jerk stroke that reads
back the same distance, time and peak at 60 fps, the finger turning back up as it ends). All 14 straight pulls fire,
every phase and seed (7 of them had missed); the 4 slanted ones (sideways over half of down) never do. Two 36 mm pulls
that took 0.37 to 0.4 s still do not: a pull that slow is a casual dodge straight down (below).

Why not slower: the dodges in the false-positive model are the same hand movements (an aimed move IS a minimum-jerk
stroke), and the user's relaxed pulls are as slow as a brisk aimed move straight down, so every step slower costs false
pulls in the straight-down weaves. Measured (60 min a cell, 60 + 120 fps; "user" = logged straight pulls that fire
every time; the game-timed patterns are 0.00 and SideZigZag 0.00 in every row):

| Longer pull: peak at 10 mm + per mm | user | casual, avg of 5 / worst | brisk avg / worst | aggressive avg / worst |
|---|---|---|---|---|
| before (release 1.3.0: the held tug) | 7 of 16 | 0.00 / 0.00 | 0.01 / 0.05 | 1.19 / 2.77 |
| none (the mid-stroke tug's QUICK bound alone) | 12 of 16 | 0.00 / 0.00 | 0.30 / 0.75 | 5.19 / 11.18 |
| 150 + 6 | 12 of 16 | 0.00 / 0.00 | 0.37 / 0.98 | 5.71 / 12.15 |
| **125 + 6 (shipped)** | **14 of 16** | **0.02 / 0.05** | **0.89 / 1.95** | **7.63 / 15.88** |
| 125 + 4 | 14 of 16 | 0.15 / 0.33 | 3.32 / 6.95 | 11.08 / 23.03 |
| 125 + 2 | 16 of 16 | 1.99 / 4.18 | 8.41 / 17.72 | 12.71 / 26.33 |
| 125 flat | 16 of 16 | 7.45 / 16.08 | 10.54 / 21.85 | 12.97 / 26.93 |

The shipped setting, per heading (false pulls a minute):

| pace | Lateral | Anywhere | SideZigZag | UpDownZigZag | DownAndBack |
|---|---|---|---|---|---|
| casual | 0.00 | 0.02 | 0.00 | 0.05 | 0.05 |
| brisk | 0.18 | 0.58 | 0.00 | 1.72 | 1.95 |
| aggressive | 1.42 | 5.00 | 0.00 | 15.85 | 15.88 |

(before: casual 0.00 everywhere; brisk 0.00 / 0.00 / 0.00 / 0.02 / 0.05; aggressive 0.23 / 0.63 / 0.00 / 2.77 / 2.30.)
The cost sits in the straight-down-and-up weaves; sideways dodging (Lateral) stays near zero at the casual and brisk
paces, and dodges timed by the game's own attacks stay at 0. The user chose the slower pull over this cost. The three
`TugLong*` constants are the dial.

**2026-12-13, a little harder to fire by accident** (user: "auto-fire a little less easily"; recall still comes
first). The steady hand before a tug is asked for 15% longer (`TugSteadyWindow` 0.3 -> 0.345 s) and 12.5% steadier
(`TugSteadyTolerance` 40 -> 35 mm/s). Measured with the suite's own generators and seeds (60 min a cell, 60 + 120 fps):

| | user's logged pulls | relaxed-pull band (16 pulls, 6-40 mm, 60 + 120 fps, 8 seeds) | casual avg | brisk avg / worst | aggressive avg / worst |
|---|---|---|---|---|---|
| before (0.3 s / 40) | 14 of 14 | 69.9% | 0.01 | 0.90 / 2.03 | 7.83 / 16.94 |
| **after (0.345 s / 35)** | **14 of 14** | **69.9%** | **0.01** | **0.72 / 1.63** | **6.42 / 13.83** |

Per heading after (Lateral / Anywhere / SideZigZag / UpDownZigZag / DownAndBack): brisk 0.13 / 0.38 / 0.00 / 1.63 /
1.45, aggressive 1.08 / 3.91 / 0.00 / 13.83 / 13.28; game-timed patterns 0.00. About 20% fewer false pulls, and no pull
lost. The `TugLong*` dial was measured too and not moved: its smallest useful step (`TugLongPeakPerMm` 6 -> 6.3, or
`TugLongPeak` 125 -> 130) already drops the 12 mm / 0.15 s relaxed pull the user asked for, or one of the logged
device pulls.

**2026-12-21, tightened by 10%** (user: "the pull back is also a little too loose, tighten up the velocity a very little").
Every speed bound is 10% higher: `MinSpikeSpeed` 400 -> 440 mm/s, `TugMinPeak` 100 -> 110 mm/s, `TugLongPeak` 125 -> 137.5 mm/s and
`TugLongPeakPerMm` 6 -> 6.6 (a 20 mm pull must peak at 203 mm/s, was 185), and the quick bound's pace `TugPaceSeconds` /
`TugPacePerBit` 0.06 -> 0.0545 s. Distances, times, steadiness and AUTO are unchanged; all of it is in millimetres, so every
screen and dpi (Flip 7 cover included) behaves the same. In practice a pull needs about 20 mm in 0.17 s (was 0.2 s), 12 mm in
0.13 s (was 0.15 s), 8 mm in 0.10 s (was 0.12 s). Measured (30 min a cell): brisk worst heading 1.95 -> 0.60 false pulls a
minute, aggressive worst 15.9 -> 8.7. Cost: the two slowest of the user's 14 logged pulls (30.6 mm / 0.21 s, 18 mm / 0.176 s)
now fire only some of the time; the cold open's drag went 0.17 -> 0.16 s so its demonstration still fires.

Known limits: a finger resting at the very bottom of the screen has no room to pull (5.5 mm is needed). A fast,
straight-down retreat from a steady hand *is* the gesture, so it fires a held charge; that is the same thing AUTO does
with every charge.

### False positives

The repository has no recorded human touch traces, so `PullBackDetectorTest` synthesizes dodging: streams of
minimum-jerk moves whose durations follow Fitts' law at four paces, in five heading patterns, plus sidesteps timed by
the game's own windups (`EnemyBrain.TellFloorSeconds`, a lancer's and a rail mine's aim) and a weave at an elite
burst's shot interval. It logs fires per minute for every cell (`[PULLDET] FP/min ...`) and asserts: 0 for the game-timed
patterns and for side-to-side zig-zags at every pace; the casual pace at most 0.1 a minute over its five headings (the
worst under 0.3 in the suite's short run); the brisk pace under 1 a minute sideways-mostly and anywhere, under 3 in the
straight-down weaves; the aggressive pace bounded (under 2.5 and 7). The aggressive and frantic paces move faster than
an aimed hand does; their rates come from fast straight-down moves. (Before the device-log retune the casual and brisk
paces were asserted 0; the slower pull the user asked for costs what the table above shows.)

## The setting (`UltimateSettings`, Settings > ULTIMATE)

`ULTIMATE  PULL BACK` / `ULTIMATE  AUTO`, the last row of the SWITCHES group, over SHIP PERCH (`UltimateOptions`). In
builds that offer developer mode it sits on top of the developer block and shows with developer mode on.

The default is decided once per install, the first time anything asks (`Resolve`), and written to `ultimateMode`:

- the save already has the tutorial flag (`HasDoneTut`, the real one under developer mode): an **existing pilot**. AUTO,
  and `ultimatePullOffer` is set: the first time their ultimate fires in a real run a chip says
  "New: pull back to fire. Settings > ULTIMATE", once.
- otherwise a **new pilot**: PULL BACK, taught by the cold open. `ColdOpen.Build` resolves before the tutorial flag can
  be set, so a first launch is always "new".

A pilot who replays the cold open and fires its ultimate with a pull is moved to PULL BACK, unless they picked a mode in
Options themselves (`ultimateModeChosen`).

Saved through `PrefsSaver`. Synced like START WORLD: `ProgressSnapshot.ultimateMode` (1 AUTO, 2 PULL BACK, 0 = a save
from before 1.3.0). In a merge the newer side wins, and a side with 0 never erases the other's value. A fresh install
that restores a pre-1.3.0 cloud save keeps its own PULL BACK default; the in-run hint teaches it.

## Teaching it

- Cold open, lesson two: see `docs/tutorial.md`.
- Existing pilots, once, after the update (`TriggerLesson`; its flag `trigger_lesson_on_update` retired in 1.5.0): their first TAP TO START
  plays the cold open in its pull-only form (`ColdOpenSim.pullOnly`): the bars drop into their ship, then straight to
  PULL BACK with the boss fading in. No HOLD, no curtain. Passing it (`UltimateSettings.OnTutorialPull`) moves them to
  PULL BACK unless they chose a mode in Options; SKIP keeps AUTO and the one-time chip. Either way `triggerLessonDone`
  is set: synced as a `ProgressSnapshot` counter (merged by max = OR), so a second device that pulls the save never
  plays it. Any cold open that carries the pull lesson (a new pilot's, a replay) sets it too. Never in developer mode
  (not due, never marked). The run after it is pinned to Space like any cold open's.
- In a run (`FirstTimeHints.PullBack`, `PullBackHint`): "PULL BACK TO FIRE" the first time a charge is held, once per
  save, then never (2026-12-14; it used to come back on held charges 3, 6 and 11). It never shows to a pilot who has
  already fired one by pulling, and the cold open's own pull counts (`UltimateSettings.OnTutorialPull`), so a pilot who
  just passed lesson two is not taught it again. Its counters ride the cloud save with the hint bits; only a new save
  (the Season 2 restart) clears them.

## Tests

`PullBackDetectorTest` (synthetic traces, false positives per minute), `PullBackUltimateTest` (default and sync, AUTO
unchanged, banking, one pull one shot, pips, hint backoff, the cold open pure and built, the Options row),
`TestHarness.Sandbox` pins AUTO and the one-lesson cold open, so every older
suite runs as it always has.

## The score board's icon strip and the slim flying line (2026-12-13, line 2026-12-23)

- The PAUSES row is drawn as an icon strip (`ScoreHud.Status`): the hull hearts' heart + hearts left, the pause
  pickup's drawing + pauses left, the flown ship's drone drawing + drones flying, all as large icons (up to 24-26 units drawn,
  over the rows' 19-point type) with bold counts at 21, and in PULL BACK a short `ULT` lamp lit while a charge is banked. The
  PAUSES word is not drawn (its text still runs). No row is added: the board is 351 x 131 (a separate HEARTS row made it
  351 x 171). Beside a LOOP badge the strip shrinks to fit rather than overlap.
- Nothing clips: the strip sits in the board frame's CLEAR inside, 3 units in from it on every side. Each world's clear
  inside is measured from its `hud_board` art (`HudSkin.BoardClearPx`, sprite px in from each edge, so the bezel's corner
  brackets, connectors and snow are outside it) and mapped through the frame's nine-slice (`ScoreHud.BoardClear`). The
  strip's band is the PAUSES row cut to that area, reaching up to 3 units into the gap above the row; the icons are sized
  from the band's height (the pause icon at most 26 drawn, hearts and drones 24/26 of it), about 22 units on the
  opt3 frames. `StatusStripClear` checks every icon's drawn part and every count's glyphs against the frame PNG's own
  pixels (2-unit margin, no two parts touching, the LOOP badge included) with 999 hearts, pauses and drones, ULT and
  LOOP 999, on every world's frame and every ScreenFit device (`ScoreHudStatusTest`, and ResponsiveLayout's `STRIP` kind).
  Re-measure `BoardClearPx` after changing frame art (`ScoreHudStatusTest` fails until it matches).
- Never under 0.9x (`ScoreHud.SizeBoard`, every tick): when the strip would shrink, the board first widens to the right
  (up to `ScoreHud.BoardFree`, the width the lane leaves before the board would shrink beside the quick actions:
  `HudStyler.BoardFreeUnits`) if that keeps the strip at 0.9x or more beside the LOOP badge. Otherwise the LOOP badge
  moves just under the frame's painted bottom edge, right-aligned, and the board widens until the strip fits at full size
  on its own (past `BoardFree` if it must; the lane then fits the wider board, never into the quick actions). A normal run
  never triggers it: the board stays 351 x 131. With 999 hearts, pauses and drones, ULT and LOOP 999: about +18 to +29
  units with LOOP under the board on most phones (the narrowest included), up to +108 with LOOP on the row on 1080-wide
  phones in Space, and +140 to +150 with LOOP on the row on tablets and desktop windows. The LOOP badge on the row also
  stays inside the frame's clear inside (`LoopInset`). `ScoreHudStatusTest` checks every ScreenFit device (44) for the
  0.9x floor, the clearance, the widened board inside the safe area and clear of the quick actions and booster slots, and
  the 351-wide board in a normal run.
- While the finger is down (also with no PAUSES left) the board (rows, plate, frame; not the popups) goes, over 0.2 s,
  and the strip slides up to the panel's top left as one slim line with no plate: hearts and pauses (with an ink edge) at
  full, ULT only when ready, no drone count. Under it, a thin second deck: the `LV n` plate and level bar (`LevelBarHud`,
  the same objects as on the paused board). A change punches that icon alone. It all returns over 0.12 s when the finger
  lifts, on unscaled time; raycasts are untouched. Always full in the tutorial run and on death (`ScoreHud.Fade`).
- The drone strip (`ShotAtomHud`) is hidden, flying or paused, and shows for 1.2 s when a drone is gained or levels up, or
  an upgrade is caught. The drones round the ship are untouched.
- The paused screen has a DRONES button (`HudSkins/hud_drones`) directly left of Home, same row, size and spacing as
  the pair; the score board shrinks for it (`HudStyler.DronesFit`), and only a screen too narrow for that even at
  `TopBand.ReadoutMinScale` puts it under Replay. It opens and closes the squad list (`PauseDronePanel`), holding its
  pressed look while open; each pause starts closed. A press that lands on it is not the game's
  (`TouchInput.UiHoldAt`): no resume, pause spent, teleport or ultimate. Hidden with no pauses left.
- Under the REVIVE card there is no slim line, drone strip, pause drone panel or booster column; the board stays (dimmed,
  as when paused) unless the card reaches it.
