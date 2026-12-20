# Limit break (1.3.0)

After a ship's **final upgrade** (every colour owned, weapon level 4), the ship can be **limit broken**: the player keeps
investing star dust in it, on any ship, the starters included. Code: `Pause/Assets/Scripts/Ship/ShipLimitBreak.cs` (the one
tuning block). Test: `LimitBreakTest` (`make test-fast SUITES=LimitBreakTest`).

## What it buys

| | Before the break | Limit broken | Where |
|---|---|---|---|
| Hearts | the hull + colours, under the dock-position cap (3 / 3 / 4 / 4, then 10; Paragon 12) | buy one at a time up to **10** on every standard ship, **20** on Paragon (the premium ship: the same 10 -> 12 relationship, doubled) | `ShipLives.Max`, `ShipLimitBreak.MaxHearts` |
| Starting drones | **3 on every ship, from the first run** (the signature drone + two picked from PAUSED! cards at the run's start); the colours no longer unlock drones | the first drone step starts runs with **4**, the full ladder with **5** (two buys): the extra drones are picked from PAUSED! cards at the run's start too | `DroneSquad.StartingFor`, `StartPicks` |
| In-run squad cap | 6 (3 started + 3 boss recruits) | **twice the starting drones**: 4 + 4 = 8 after the first step, 5 + 5 = 10 fully broken | `DroneSquad.RunCap` |
| In-run drone upgrades | one level per modifier coin | **OVERCHARGE**: every 3rd levelling coin also gives a free level of the same atom to the next drone in line; every 2nd once nothing is left to buy on the ship | `ShotAtoms.Collect`, `ShipLimitBreak.OverchargeEveryFor` |

A bought drone is a **berth picked at the run's start**: the run opens with one PAUSED! pick per berth after the signature
drone (2 picks unbroken, 3 after the first drone step, 4 fully broken; `StartPicks`, docs/three-drone-start.md), so a
limit-broken squad is armed from the first second and the player chooses its mix. (With the dust level-ups off, the legacy
economy still lights bought slots through coins.) The overcharge bonus is how a limit-broken squad keeps up with its extra
slots: it goes to `DroneSquad.ModifierRecipient` (a dormant slot first, then the weakest drone). 12 modifier catches give 12 levels unbroken, 16 limit
broken (+33%), 18 complete (+50%) (`LimitBreakTest` logs it). A catch that is already maxed pays dust as before and never
overcharges; Rapid's shared level gets the bonus too. Never in the tutorial.

The run's enemies answer the stronger squad on their own: `PlayerPower` / `HeartTiers` and `ShotAtoms.PowerLevel` read the
drones out and their levels, so a limit-broken run meets crystal enemies sooner.

## Prices

Two ladders per ship, one for hearts and one for drones, so what a ship's break costs never depends on the order of purchase
(that is what makes the cloud merge exact):

- first heart = **1.6 x the ship's last upgrade price** (its dearest colour, the Special)
- heart step k = first x **1.35^k**
- drone step j = **2 x** first x 1.35^j
- every step rounded to 50 and never over **30,000** (about the dearest hull, Gold Warden 29,250)
- **Paragon** (the premium ship) has its own flat ladder, the same for hearts and drones: the first step of each ladder
  **10,000**, every step after it **25,000** (`PremiumFirstStep`, `PremiumStep`). Its skins cost 50,000, so the curve above
  would start at 80,000 and sit on any ceiling from the first step.

| Ship (pre-break hearts) | Hearts (each step) | Drones | All of it | Hours* |
|---|---|---|---|---|
| Neon Comet, Volt Viper (3) | 1,350 1,850 2,500 3,350 4,500 6,100 8,250 | 2,700 3,650 | 34,250 | 21 |
| Lightning (3) | 3,300 4,500 6,050 8,150 11,050 14,900 20,100 | 6,650 8,950 | 83,650 | 51 |
| Ligher, Paranoid, Solar Fang (4) | 6,650 8,950 12,100 16,350 22,050 29,750 | 13,300 17,950 | 127,100 | 77 |
| Ninja, Saboteur, UFO (5) | 9,950 13,450 18,150 24,500 30,000 | 19,900 26,900 | 142,850 | 87 |
| Crimson Halo, Dove, Turtle (6) | 13,500 18,200 24,550 30,000 | 26,950 30,000 | 143,200 | 87 |
| Ion Lancer, Jade Phantom, Gold Warden (7) | 16,800 22,700 30,000 | 30,000 30,000 | 129,500 | 78 |
| Paragon (12) | 10,000, then 7 x 25,000 | 10,000 25,000 | 220,000 | 135 |

\* hours of a typical player's play (the income model below). Pre-break hearts without the all-skins set; the set's +2 means
two fewer heart steps.

### Why these numbers (the economy simulation)

`LimitBreakTest.Economy` uses the same seeded income model as `DustEconomyTest` / `BoostersTest` (levels of 120 s at 60 fps,
speed .10 -> .33, flight trickle + 45-80 small stars + 8-18 large + 0-2 blue atoms + 25-55 kill crumbs + 0-1 elites per level,
all through the real `ScoreRules`): **about 275 dust per 10 minutes, ~1,650 an hour**. For every step of every ship it checks
the time to afford it:

- **no step in minutes**: the quickest (Neon Comet's first heart, 1,350) is ~0.8 h of typical play, ~36 min for a flawless
  player (x1.35, adaptive difficulty's best case). Floor: 0.5 h typical, 20 min flawless.
- **none effectively unreachable**: the slowest standard step (the 30,000 ceiling) is ~18 h. Ceiling: 20 h. Without the
  ceiling the row 3-4 ladders' last steps would be 33,000+.
- Paragon is on its own flat ladder: 10,000 (~6 h) for the first heart and the first drone, 25,000 (~15 h) for every step
  after, 220,000 (~135 h) fully broken. The test pins those exact prices and the total. Drones cost the same as hearts
  here: with only two drone steps, a 2x drone price (50,000) would put one Paragon drone at ~31 h, outside the 20 h band
  every other step lives in.

The first heart always costs more than the Special before it (1.6x), so the break reads as the next tier up, and the starters'
whole break (~34k) costs about what the dearest hull does: a 10-heart Neon Comet is an investment, not a shortcut past the
roster.

How far to trust it: the income is the boosters' model (not logged play) and pickups dominate it; Dust x2 / Atom Rush and very
good players earn more. Re-check with real dust-per-run averages once the stats exist.

## The public price API

```csharp
// ShipLimitBreak.TryNextUpgradePrice(int shipId, out int price)
```

What the NEXT upgrade of an owned ship costs, limit-break steps included: before the final upgrade the cheapest colour still to
buy; after it the cheaper of the next heart and the next drone; `false` for an unowned / invalid ship or one with nothing left to
buy. Also `ShipLimitBreak.TryNextPrice(id, Kind.Heart | Kind.Drone, out price)` for one ladder.

## Dock

At the final upgrade the dock card's weapon row (four lit pips and MAX: nothing left to show) becomes the **LIMIT** row: the
title in the break's electric blue and two chips, **+HEART** and **+DRONE**, each with the next step's price (`MAX` once that
ladder is done). Tapping a chip previews the step like a swatch previews a colour: the chip gets an electric ring, the header
badge reads `5+1`, the status shows the price, and the action button reads **LIMIT BREAK** (the ship's first step, electric
fill) or **BUY**. Buying shows `LIMIT BREAK  +1 HEART` (then `+1 HEART` / `+1 DRONE`) and kicks the berth's pulse. A swatch tap
or Back drops the preview; `NEED n MORE` when short. The hearts line reads `HEARTS 6: 3 +3 LIMIT`, then `HEARTS 10: LIMIT MAX`.
Code: `DockPopup.LimitBreak.cs`, `SpaceDock.TapLimit` / `BuyLimit`.

### The "available" cue

Players did not notice a ship could be limit broken, so until a ship's first step is bought (`LimitBreakCue.ShowsFor`: owned,
final upgrade, a step left, never broken) the dock says so (1.3.0; always on, no flag).

- **Berth** (`DockBay.LimitCue.cs`): an electric dashed frame just outside the bay that marches (two dash phases every 0.12 s)
  and breathes in four hard levels (1.4 s), plus a small `LIMIT BREAK` pill on the bay's lane edge (the nose end of a row bay,
  the top edge of a lane bay; never on the service wall with the number and loadout). Procedural, point-filtered pixels.
- **Card**: the LIMIT row gets the same electric frame, a slanted highlight sweeps across its chips every 2.2 s, both chips'
  rings breathe until one is tapped, and a previewed first break sweeps the LIMIT BREAK button too.
- **Once**: the first time any berth shows the cue, an opaque `NEW: LIMIT BREAK` / `TAP THIS SHIP TO GO PAST MAX` bubble
  (`DockLimitCallout`) sits right beside that berth (above it, or below when the lot's top edge is close), over the lot's bands;
  it goes when a ship is tapped, on lift-off or after 8 s. Remembered in `limitBreakCueSeen` (device-local). Never in developer
  mode (every ship qualifies there). (The Codex toast was tried first: it lands on the dock's header text and did not read.)
- Once the first step is bought the cue retires: the berth's crackle (`LimitBreakPulse`) marks a broken ship from then on.
- Everything animates from pure functions of unscaled time; nothing allocates per frame (LimitBreakTest checks both).

### The purchase smash

Every bought step is a hammer hit on the card (`LimitBreakSmash`, `Shop/LimitBreakSmash.cs`). The purchase itself is paid and
saved on the tap. The card shows it when the hit lands.

1. **Anticipation**: the previewed chip and the card's ship pull back (scale −14 % / −12 %, ease-in). The ship trembles harder
   and harder, an electric ring implodes onto it, the Storm arc crackle starts, and a light haptic ticks.
2. **Impact**: a **hit-stop** holds the impact pose under a full flash (white, fading through electric blue). The sound is the
   gate smash, a louder arc crackle and the shield-release whoosh; the haptic is firm.
3. **After the freeze**: the camera rattles (the dock and the card, which is a world-space canvas), shockwave rings and a spark
   burst blow out from the ship, and the bought step lands. The header badge (hearts or drones) slams in from large (crash
   under 1, overshoot, settle), the chip punches with its next price, and the dust read-out drops. Once the badge settles, the
   purchase line (`LIMIT BREAK  +1 HEART`) shows and the berth's pulse kicks in.

| | STEP (every later buy) | FIRST (the ship's first step) | FINALE (10th heart / last drone) |
|---|---|---|---|
| wind-up | 0.16 s | 0.24 s | 0.22 s |
| hit-stop | 0.05 s (3 frames) | 0.10 s (6 frames) | 0.08 s (5 frames) |
| shake | 0.26 s, 2.2 % of the view | 0.42 s, 4.5 % | 0.36 s, 3.6 % |
| flash | 0.42, 0.16 s fade | 0.85, 0.32 s | 0.70, 0.26 s |
| rings / sparks | 1 / 8 | 2 / 16 | 3 / 12 |
| badge lands from | x1.6 | x2.2 | x2.0 |
| extra | | the LIMIT row **cracks**: crack lines on the freeze frame, then 12 shards fly off it; gate crack sound; a second firm thump | storm thunder crack; medium + firm double thump |
| input held | 0.21 s | 0.34 s | 0.30 s |
| whole smash | 0.53 s | 0.87 s | 0.84 s |

A first step that also maxes a ladder plays the FINALE and still cracks the row. Input is held only from the tap to the end of
the hit-stop. A full-screen raycast blocker and `SpaceDock.SmashBlocking` cover dock taps, chips, BUY and Android back. That is
0.34 s at most, inside the 0.6 s budget. The rest plays under live input.

Settings:

- **EFFECTS off**: no sound.
- **VIBRATION off**: no haptics (`Haptics`' own gate).
- **Reduce motion** (`HitFeedback.Enabled`, the game's screen-effects / reduced-motion hook): no shake, hit-stop, tremble,
  pull-back or flying debris, and the flash drops to a third. The rings and the badge punch stay so the purchase still reads.

The sound reuses existing clips: `Audio/Gate/gate_smash_*`, `gate_crack_*`, `Audio/Attack/Storm/arc_*`,
`Audio/Shockwave/shield_release_*` and `Audio/EnemyDeath/storm_crack_*`. The FX are procedural, built once, and do no
per-frame allocation.

## The pulse

`LimitBreakPulse` (procedural, no new art): every 2.4 s three short jagged arcs crackle round an ellipse just outside the hull
for 0.5 s, crawling one way, re-jagging every 0.05 s with VoltArcs' stepped flicker; between pulses one tiny spark star blinks on
the rim. It uses the Volt Viper's banded arc texture (`Vfx/Lines/VoltViper_arc`, point filtered) on lines a hair thinner than a
weapon arc, and every point snaps to the hull's texel grid, so it stays crisp pixel art next to `VoltArcs` and the shot atom ARC.
On the dock berth (unscaled time, `SpaceDock.RefreshStatuses` -> `LimitBreakPulse.Sync`) and on the flown ship in a run (scaled
time: frozen with the world; hidden once dead; never in the tutorial). An OVERCHARGE fires it at once, and its catch line over the drone
ends with the tag `OVERCHARGE` in the electric (`DroneCatchFx`).

## Save and cloud

PlayerPrefs `limitHearts<id>` / `limitDrones<id>` (steps bought). Cloud: `ProgressSnapshot.limitHearts` / `limitDrones`
(`id * 100 + count`, one entry per ship), merged **per ship by the larger count** (`ProgressMerge.MergeLimit`): a step bought
on either device is never lost and never doubled. Steps only the other side bought are paid from the newer balance
(`ProgressMerge.UnpaidLimitBreak` = the ladder cost of the merged count less the newer side's), as ships, skins and boosters
are. The counts only count while the ship is at its final upgrade, so developer mode (which shows every colour owned) switched
off leaves them dormant, never lost.

Edge: completing the all-skins set later can lift a ship's pre-break hearts by up to 2; bought hearts then stop at the cap
(10 / 20), so a fully broken ship gains nothing from the set. Rare (the set needs all 60 skins) and documented rather than
refunded.

## Out of scope

Ultimate swapping.
