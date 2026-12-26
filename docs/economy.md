# Star dust economy

> Since 1.5.0 the flag `dust_levelup` is on by default and replaces the in-run sources below with enemy drops: see [dust-levelup.md](dust-levelup.md). This page describes the old rules, which a developer's OFF override still brings back.

Star dust is a float (`StarDustLedger`, saved as `PlayerCurrecny`). Shop prices (ships 300-29,250, Volt Viper 300 and Lightning 1,200 being the entry ships, as pinned by `ShipPriceTest`; skins from the `ShipSkins.RowPrices` base of 350-1,700 per colour and 850-4,300 per Special by dock row, scaled up for ships 03-15 by `shopingShips.UpgradePriceFor`)
and saved balances are unchanged.

## The dial

`ScoreRules.DustRewardScale = 0.60` (one place, `Core/Scoring/ScoreRules.cs`). Every dust REWARD goes through
`ScoreRules.RewardDust(base)`; the star and blue-atom PICKUPS do not. There is no per-award rounding (dust is a
float, so a 0.12 kill crumb pays 0.072, never 0 and never a lost remainder); only the end-of-run score bonus is
tidied to 0.01 after scaling.

| Source | Base (master) | Now | Path |
|---|---|---|---|
| Small star pickup | 0.5 | 0.5 (unchanged) | `collisionDetection` -> `score.AwardStarDust` |
| Large star pickup | 1 | 1 (unchanged) | same |
| Blue (shield) atom pickup | 2 | 2 (unchanged) | same; a collectible the pilot flies into |
| Flight trickle | 1/12 per unit distance | x0.60 (0.05/unit) | `ScoreRules.FlightDust` |
| Any kill (weapons, ultimate, powers, ram, teleport kill, death combo chain) | 0.12 | 0.072 | `AwardDestroyedTarget` -> `score.AwardRewardDust` |
| Elite down | 15 | 9 | `EliteRewards.Pay` -> `score.AwardRewardDust` |
| FRIENDLY FIRE kill (a hostile shot, beam, crash or mine blast destroys it, not the pilot / a drone / a power) | none before | HALF of the same kill: `ScoreRules.FriendlyFireDustShare` = 0.5 (an elite killed by hostile fire, `EliteDamage.FriendlyFire`: 4.5 of its 9; an elite LURED into a rock, mine, rail or another elite, `Crash` / `Rail`, is the pilot's kill and pays the full 9). Score, chain, achievements, Atlas Log and death combo stay unpaid for ordinary kills; an elite's 100 points stay whole | `EliteShip.FriendlyKill` -> `collisionDetection.AwardFriendlyFireDust`; `EliteRewards.Pay` |
| End-of-run score bonus | min(1.5, 0.02 sqrt(score)) | x0.60, cap 0.90 | `ScoreRules.ScoreDustBonus` |
| Achievements (claimed in the Atlas Log) | 10 to 50 each (`AchievementCatalog.RewardFor`; 5 or 25 before 1.3.0) | same | `AchievementStore.Claim` -> `StarDustLedger.Grant` |
| Codex unlock | 5-25 per entry (`AtlasLogPayout.For`); some kinds are paid on discovery, others on COLLECT, see `docs/atlas-log-and-achievement-rewards.md` | same | `AtlasLog.PayDiscovery` / `AtlasLog.CollectReward` -> `StarDustLedger.Grant` |
| Bosses, worlds, loops, daily, leaderboards | no dust | - | - |

See `docs/atlas-log-and-achievement-rewards.md` for the claimable rewards.

Tutorial practice dust uses the same paths (so the Tutorial Complete card shows the reduced reward numbers);
it never touches the saved balance. Developer mode earns no bonus, as before.

## Effect

`DustEconomyTest` simulates seeded runs: pickups master + about 6% (the medium star dust: 0.75 a piece on 18% of the small trail stars, small stays 0.5, Bright Star 1; points are 1 / 3 / 5), rewards 0.60x. Rewards are only a part of a
typical run (the stars are most of it), so the combined income drops by less than 40% (see the test log lines
`[DUSTECON]`). Prices are untouched, so ships and skins take proportionally more runs to afford.

## Max-speed streak (2x score)

Holding the speed cap for 15 s without losing a heart doubles the score gained from then on
(`ScoreMultiplier`, see `docs/speed-and-loops.md`). Star dust is not multiplied: the dust rewards and the
flight trickle are unchanged. The end-of-run score bonus reads `RunScore.Total`, so a doubled score raises
it, but it is `min(1.5, 0.02 sqrt(score))` x `DustRewardScale` and caps at 5,625 points (0.90 dust), so
doubling a 3,000-point run moves it from 0.66 to 0.78 dust at most. No retune needed.

## Boosters (bought with star dust)

Six repeatable purchases (Atom Rush, Chest Haul and Rare Finds are at the end of this section), `Boosters` (`Scripts/Boosters/`). No store product, no platform code: iOS is the same code.

| | Price | What it does |
|---|---|---|
| Dust x2 | `Boosters.DustBoosterPrice` = 600 | Doubles pickup and reward dust for 5 minutes of play (`DustBoosterSeconds` = 300). Buying again adds 5 minutes onto what is left (stored time caps at an hour). |
| Hazard clear | `Boosters.HazardClearPrice` = 200 per charge | One charge, held (max 9), fires AUTOMATICALLY when a hit would cost a heart: the heart is kept. |
| Homing atoms | `Boosters.HomingPrice` = 1000 | For 5 minutes of play (`HomingSeconds` = 300) every atom that comes on screen flies at the ship; dodge it or teleport and it misses. Buying again adds 5 minutes onto what is left (stored time caps at an hour). |

**What the multiplier touches:** star and large-star pickups, the blue atom, the flight trickle, kill crumbs and elite rewards (`score.AwardStarDust`, `score.calcScore`).
**On/off switch:** each held booster has a switch on its Shop row (`Boosters.SetOn`). Off, it does nothing (no x2, no homing, no auto-fired Hazard Clear, ads come back) and, since the timed boosters count play time that only `Boosters.Tick` spends, its time left stays frozen. On resumes it; buying one switches it on. The flag is a device-local pref (`boosterDustOff` / `boosterHomingOff` / `boosterClearOff`), not synced.

**Purchases before the 5-minute change** (10 minutes each) stay in the old counters (`boosterDustBought`, `boosterHomingBought`, cloud `boostDustBought` / `boostHomingBought`) and keep their 10 minutes; new purchases count in `boosterDustBought5m` / `boosterHomingBought5m` (cloud `boostDustBought5m` / `boostHomingBought5m`).

**What it never touches:** claims (achievements, Codex), purchases (packs), the end-of-run score bonus, the tutorial and practice runs. Score is never affected, and the leaderboard's "run star dust" board reads `Boosters.RankedDust` (earned minus what the booster added).
**The clock** counts only unfrozen frames of a real run (`score.payDust`, called from `StepRunning`): not in a menu, not while the world is frozen with the finger up, not during a scripted entrance, a dead player, or a practice run. It is saved in milliseconds, so a restart keeps it.
**Stacking:** `Boosters.DustMultiplier(boosterActive, adDoubled)` is additive (1 + 1 + 1), capped at 3x. Never 4x.

### Where the dust price comes from

`BoostersTest` simulates 10 minutes (5 levels of 120 s, 60 fps, speed 0.10 to 0.33 per level, 12 seeded runs), the same model as `DustEconomyTest`:

| | Dust |
|---|---|
| Typical 10 minutes of play (flight + pickups + kills + elites, no score bonus) | about 275 |
| What x2 adds (equal to the base) | about 275 = 46% of 600 |
| Flawless run (adaptive difficulty's best case, x1.35) | about 370 = 62% of 600 |
| Rule: earn back under 70% | 420 at a price of 600 |

So even a flawless player never earns back the price (it is a net cost; the value is the ad-free time (one purchase is 5 minutes, `Boosters.DustBoosterSeconds`; the table above models 10) and a faster ramp). `BoostersTest` fails if a retune of the economy moves the extra dust over 70% of the price.
**How far to trust it:** the sim uses seeded pickup, kill and elite counts that match the `DustEconomyTest` model, not logged play. The star counts per level (45-80 small, 8-18 large) and the 120 s level length are assumptions, and pickups are most of the income. A player who collects far more than the model (a magnet or Gold Magnet run, a very good player) can pass 70%; the 1.35x flawless case is the adaptive-difficulty estimate, itself "not measured in play". Re-check with real averages once the Play Console or leaderboard stats give dust per run.

**Hazard clear, 200:** one typical 4-level run earns about 220 (same sim), so a charge costs about one run's earnings. It saves a heart (or the run, on a fatal hit), but extending a run by a level only pays about 55 dust, so it never pays for itself. Max 9 held so a hoard cannot sit on screen.

### Homing atoms rules

`AtomHoming` (`Scripts/Gameplay/Pickups/`), driven by the atom mover (`moveItemEnmInStrightLine.Step`), so it runs only on the frames the world moves. While `Boosters.HomingRunning` (time left, a real run, not the tutorial or a practice run), an atom that is `AtomHoming.LockBelowTop` inside the top of the view leaves its `AtomWander` drift and locks onto the ship ONCE. It flies like a slow missile: `Speed` 6 u/s (never under 1.6x its own fall), turn rate `TurnRate` 2.2 rad/s (a ~2.7 u turn circle), straight down to start. Reaching the hull collects it the ordinary way (`collisionDetection`), so it pays, scores and counts as if flown into.
It MISSES (and goes back to its wander from where it is, never locking again) when the ship is more than `MissAngle` (100 deg) off its heading (a late side-step: a ~2 u dodge in the last ~1.5-2 u does it, an early one is followed), on any pause-jump (`movePlayer` calls `AtomHoming.OnTeleport`, which breaks every lock), or after `MaxSeconds` (4 s) without a catch.
Only atoms home (what the mover hands to `AtomWander`): star dust is never pulled, so it does not overlap DUST x2 or the Magnetic Atom, though a homed Magnetic Atom still pulls dust as usual. Its time does not switch ads off (`AnyActive` reads the multiplier only). The clock is the multiplier's: `score.payDust` -> `Boosters.Tick`, unfrozen real-run frames only, saved in milliseconds. A run with homing time spent routes to the Power-Ups board (`LeaderboardRunTag.PowerHoming`, label HOMING).
No payback rule is pinned for it: atoms pay score and powers, not dust, so the 70% dust rule above does not apply. Re-check if atoms ever start paying dust.

### Hazard clear rules

Clears every rock, mine and ordinary ship in view, and every hostile projectile in flight (`HostileShots.ClearIn`). It leaves bosses, elites (and their drones and shot hitboxes), backdrop rocks, weather, pickups and timed area attacks (jets, waves, blast rings, strikes, lashes). Bosses and elites take no damage from it.
It is not a kill: it never calls `AwardDestroyedTarget`, so there is no run score, kill chain, combo, achievement, Atlas Log entry, secret-meter charge or dust. A run that used it still counts for score and leaderboards (see the tracker's open questions). It is automatic (the game is one-finger, so there is no button): `collisionDetection` is the one place a heart is lost, and a hit that would remove one (the fatal hit included) spends a held charge instead, keeps the heart, runs the clear from the ship and starts the usual 2 s post-hit i-frames, so the same hazard cannot hit again. Hits that cost no heart (shield, Hard Shell, Cloak, i-frames) spend nothing. A boss, elite or timed area attack that hits is absorbed but not removed. Never in the tutorial or practice runs, when dead, or in scripted entrances (then the hit lands). There is no cooldown: the i-frames are the guard. Developer mode grants nothing: it fires, and spends, only real held charges (buy them in the Shop). The run shows the charges held ("x2") under its Shop icon in the non-interactive active-booster column (`BoosterHud`, right edge under the Replay/Home pair), next to the Dust x2 and Homing Atoms countdowns. The save helps a player survive a run, which matters for the leaderboard question in the tracker.

### Atom Rush (500 dust per charge)

A held charge (up to 9), spent when a real run starts (`Boosters.BeginRush`, from `score.Awake`; never in the tutorial or a practice run, never while switched off). For that one run every shot-atom drop chance is x3 (`ShotAtomTuning.RushMultiplier`): ordinary kills 8% -> 24% (18% -> 54% on the world the run began on) with the 12 s cooldown halved to 6 s; elites already always drop, so Rush does not change them (`ShotAtoms.EnemyDropChance`, `StartingLevelDropChance`, `EnemyDropCooldown`, `EliteDropChance`; corrected from the code on 2026-12-07). Shown in the run HUD column as "x3". It is not a leaderboard power-up bit (the shared board's rules cap the bits at 1..7).

### Chest Haul (700) and Rare Finds (500)

Both are held charges that work exactly like Atom Rush: up to 9 of each, bought with star dust only, one spent when a real run starts (`Boosters.BeginHaul` / `BeginFinds`, from `score.Awake`; never in the tutorial or a practice run, never while switched off), kept through a revive, a new one on a replay. The two stack with each other and with everything else.

**CHEST HAUL** (`Boosters.ChestHaulPrice`): every elite chest and boss vault of the run holds 50% more (`BoxGifts.Hauled`, `BoostMath.Haul`): 2 -> 3, 3 -> 4 or 5 (a coin flip), 4 -> 6, 5 -> 7 or 8, 6 -> 9. The vault's cap rises from 6 to 9 (`VaultLine.Most`); the items stay on one page. A chest queued or left waiting keeps the boost whenever it is opened in that run.

| Rewards | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | average |
|---|---|---|---|---|---|---|---|---|---|
| Elite chest | 70% | 22% | 8% | | | | | | 2.38 |
| Elite chest, hauled | | 70% | 11% | 11% | 8% | | | | 3.57 |
| Boss vault | | 70% | 22% | 6% | 2% | | | | 3.4 |
| Boss vault, hauled | | | 35% | 35% | 22% | 3% | 3% | 2% | 5.1 |

(Fusions and evolutions a chest or vault makes count inside the cap, on top of the rolled number. A box only raises what the squad already has.)

**RARE FINDS** (`Boosters.RareFindsPrice`): for the run, every rarity above the lowest weighs x1.5 and the lowest gives up the difference, so odds still add to 100% (`BoostMath.Better`; where the lowest is too small to give it all it goes to 0 and the rest share the total). The random stream is the same as without the boost, and with it off the odds are untouched.

| | COMMON / NORMAL | RARE | EPIC / ELITE | LEGENDARY |
|---|---|---|---|---|
| Level-up card | 72 | 23.5 | 4 | 0.5 |
| Level-up card, Rare Finds | 58 | 35.25 | 6 | 0.75 |
| Chest and vault tier | 70 | 22 | 6 | 2 |
| Chest and vault tier, Rare Finds | 55 | 33 | 9 | 3 |

A box's items are picked from what the squad already has and can still raise, each alike; with Rare Finds which item gets the level is weighted by its rarity, so the items of each rarity above the lowest on offer weigh 1.5x as a group. The star dust cards of a maxed squad are not changed (they are not upgrades, and this keeps the boost from paying dust).

**Store rules.** Star dust can be bought with money and both boosts change random rewards, so each Shop row has an ODDS button that shows the odds without and with the boost (`ShopOddsView`), computed from the tables above, never typed.

**Where the prices come from.** A typical 4-level run takes home about 394 dust (dust-levelup.md; 220 under the old rules).
- 700 for Chest Haul is about 1.8 runs: it adds real items (about +1.2 a chest, +1.7 a vault), but it cannot be bought for every run out of what runs earn. It costs more than Atom Rush (500) because it adds rewards from every box.
- 500 for Rare Finds is about 1.3 runs, the same as Atom Rush: it changes which upgrades turn up, not how many on the level-up cards.
- Neither pays for itself. The only dust either can add is a maxed squad's extra box items, about 11.3 dust each (`MaxedReward.Tiers`): Chest Haul would need 62 extra items (some 36 vaults) in one run to earn back 700; Rare Finds, which only adds items through richer box tiers (+0.2 a box), far more. `BoostersTest` pins both.
These are prices from the model above, not from logged play: revisit them with real dust-per-run numbers.

### Cloud save

Fourteen monotonic counters (the six named here plus `boostDustBought5m`, `boostHomingBought5m`, `boostRushBought`, `boostRushUsed`, `boostHaulBought`, `boostHaulUsed`, `boostFindsBought`, `boostFindsUsed`) (`ProgressSnapshot.boostDustBought`, `boostDustUsedMs`, `boostClearBought`, `boostClearUsed`, `boostHomingBought`, `boostHomingUsedMs`), merged per counter by the LARGER value (`ProgressMerge`). Held = bought - used. A max can't duplicate a paid item (a sum would) or bring back a used one; a booster bought only on the other device is paid for from the newer balance (`UnpaidBoosters`), as ships and skins are. A purchase writes the new balance and the counter together and saves at once, so a restart never leaves "paid, nothing received".

## Limit break (star dust sink after the final upgrade)

Hearts (to 10, Paragon 20) and dock drones (to 5) bought per ship after its final colour: first heart 1.6x the ship's dearest colour, x1.35 a step, drones 2x, each step rounded to 50 and never over 30,000 (Paragon: its own flat ladder, 10,000 for the first heart and the first drone, 25,000 every step after, 220,000 / ~135 h fully broken). With this model's ~1,650 dust an hour, every standard step takes 0.8 h to 18 h of typical play; a starter's whole break ~21 h, a mid-roster ship's ~77-87 h. Tables, the simulation and the cloud rule: [limit-break.md](limit-break.md) (`LimitBreakTest`).
