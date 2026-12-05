# Limit break (1.3.0)

After a ship's **final upgrade** (every colour owned, weapon level 4), the ship can be **limit broken**: the player keeps
investing star dust in it, on any ship, the starters included. Code: `Pause/Assets/Scripts/Ship/ShipLimitBreak.cs` (the one
tuning block). Test: `LimitBreakTest` (`make test-fast SUITES=LimitBreakTest`).

## What it buys

| | Before the break | Limit broken | Where |
|---|---|---|---|
| Hearts | the hull + colours, under the dock-position cap (3 / 3 / 4 / 4, then 10; Paragon 12) | buy one at a time up to **10** on every standard ship, **20** on Paragon (the premium cheat ship: the same 10 -> 12 relationship, doubled) | `ShipLives.Max`, `ShipLimitBreak.MaxHearts` |
| Dock (starting) drones | 1 / 2 / 3 by colours | buy up to **5** (two buys after the final upgrade's 3) | `DroneSquad.StartingFor` |
| In-run squad cap | 6 (boss recruits) | **twice the starting drones**: 5 bought + 5 picked up = 10 (4 + 4 = 8 after one buy) | `DroneSquad.RunCap` |
| In-run drone upgrades | one level per modifier coin | **OVERCHARGE**: every 3rd levelling coin also gives a free level of the same atom to the next drone in line; every 2nd once nothing is left to buy on the ship | `ShotAtoms.Collect`, `ShipLimitBreak.OverchargeEveryFor` |

A bought drone starts **dormant**, like every dock slot: it still needs in-run coins to come online and grow. The overcharge
bonus is how a limit-broken squad keeps up with its extra slots: it goes to `DroneSquad.ModifierRecipient` (a dormant slot
first, then the weakest drone), so it often lights a bought drone early. 12 modifier catches give 12 levels unbroken, 16 limit
broken (+33%), 18 complete (+50%) (`LimitBreakTest` logs it). A catch that is already maxed pays dust as before and never
overcharges; Rapid's shared level gets the bonus too. Never in the tutorial.

The run's enemies answer the stronger squad on their own: `PlayerPower` / `HeartTiers` and `ShotAtoms.PowerLevel` read the
drones out and their levels, so a limit-broken run meets crystal enemies sooner.

## Prices

Two ladders per ship, one for hearts and one for drones, so what a ship's break costs never depends on the order of purchase
(that is what makes the cloud merge exact):

- first heart = **1.6 x the ship's last upgrade price** (its dearest colour, the Special; a Paragon skin)
- heart step k = first x **1.35^k**
- drone step j = **2 x** first x 1.35^j
- every step rounded to 50 and never over **30,000** (about the dearest hull, Gold Warden 29,250), or the ship's own last
  upgrade price when that is higher (Paragon: a flat 50,000 a step, one Paragon skin)

| Ship (pre-break hearts) | Hearts (each step) | Drones | All of it | Hours* |
|---|---|---|---|---|
| Neon Comet, Volt Viper (3) | 1,350 1,850 2,500 3,350 4,500 6,100 8,250 | 2,700 3,650 | 34,250 | 21 |
| Lightning (3) | 3,300 4,500 6,050 8,150 11,050 14,900 20,100 | 6,650 8,950 | 83,650 | 51 |
| Ligher, Paranoid, Solar Fang (4) | 6,650 8,950 12,100 16,350 22,050 29,750 | 13,300 17,950 | 127,100 | 77 |
| Ninja, Saboteur, UFO (5) | 9,950 13,450 18,150 24,500 30,000 | 19,900 26,900 | 142,850 | 87 |
| Crimson Halo, Dove, Turtle (6) | 13,500 18,200 24,550 30,000 | 26,950 30,000 | 143,200 | 87 |
| Ion Lancer, Jade Phantom, Gold Warden (7) | 16,800 22,700 30,000 | 30,000 30,000 | 129,500 | 78 |
| Paragon (12) | 8 x 50,000 | 2 x 50,000 | 500,000 | 303 |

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
  ceiling the row 3-4 ladders' last steps would be 33,000+ and Paragon's would climb to 650,000 (400 h for one heart).
- Paragon is a premium ship priced in its own currency of time already (50,000 a skin); its steps never cost more than one of
  its skins.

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

## The pulse

`LimitBreakPulse` (procedural, no new art): every 2.4 s three short jagged arcs crackle round an ellipse just outside the hull
for 0.5 s, crawling one way, re-jagging every 0.05 s with VoltArcs' stepped flicker; between pulses one tiny spark star blinks on
the rim. It uses the Volt Viper's banded arc texture (`Vfx/Lines/VoltViper_arc`, point filtered) on lines a hair thinner than a
weapon arc, and every point snaps to the hull's texel grid, so it stays crisp pixel art next to `VoltArcs` and the shot atom ARC.
On the dock berth (unscaled time, `SpaceDock.RefreshStatuses` -> `LimitBreakPulse.Sync`) and on the flown ship in a run (scaled
time: frozen with the world; hidden once dead; never in the tutorial). An OVERCHARGE fires it at once, and its upgrade card gets
electric keylines and recipient with the tag `OVERCHARGE` (`ScoreHud.UpgradeCard.cs`).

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
