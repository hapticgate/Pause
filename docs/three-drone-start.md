# Runs start with the ship's own drone; 3 berths, L1 -> L7 (1.5.0, amended 2026-12-21)

User, 2026-12-20: "unlock all 3 drones right at the start for the player, limit break brings one more to 4, full limit break
brings drones to 5 ... arming the drones with pause cards". Drones and modules now level L1 -> L7. Code: `DroneSquad`, `DroneStarters`, `DroneTypes` (the level ladder). Test: `ThreeDroneStartTest`.

## The start of every run, step by step

1. The run begins (the ship, the world, the calm first seconds). `ShotAtoms.BeginRun` -> `DroneSquad.BeginRun`: the squad has
   `DroneSquad.StartingFor(ship)` berths: **3** for every ship (the colours no longer unlock berths), 4 after a limit break's
   first drone step, 5 after the full ladder. (The flagged practice run keeps one berth: it teaches the basics first.)
2. The moment the run is flying, `DroneSquad.LightStarter` lights slot 1: the ship's own signature drone (`DroneStarters`) at L1.
   **That is the only drone armed at the start of a run (amended 2026-12-21).** No pick popup opens, nothing is queued, and
   developer builds do the same (developer unlocks never arm drones).
3. The other berths stay empty. From the first level-up on, picks offer a new drone for an open berth, a module, an
   evolution or a fusion (`DronePickDeck`); a new drone is dealt only while a berth is open.
4. From then on **level-up picks level what you have**: with no open berth every card is a level-up for a drone you fly, a
   module, an evolution or a Recruit (a new drone only while a slot is open: Recruit cards, a fusion's freed slot; bosses recruit nothing).

(The first version of this feature queued one PAUSED! "start pick" per extra berth, `StartPicks` / `PickSource.RunStart`. The user
dropped it on 2026-12-21: the ship deploys with its default drone and everything else is earned by levelling up.)

## Limit break

| | berths | armed at the start | run cap (`RunCapFor`) |
|---|---|---|---|
| unbroken | 3 | 1 (the signature drone) | 6 (3 Recruit cards) |
| first drone step bought | 4 | 1 | 6 |
| full drone ladder (two steps) | 5 | 1 | 6 |

`DroneSquad.BaseStartingSlots` (3) + `ShipLimitBreak.Drones(ship)` (0..2). `ShipLimitBreak.StartingDroneCap` stays 5. NO RUN FLIES MORE THAN SIX DRONES (`DroneSquad.Capacity` 6, 2.0.0): a limit break only starts a run with more of the six, and Recruit cards fill the rest for any ship;
bosses recruit nothing and a fusion never opens a seventh berth (at six it merges in place and frees the second evolution's slot as an open drone). The prices did not change (the ladders in
docs/limit-break.md), but a drone step now buys one more berth (armed by level-up offers).

## Rebalance: three drones from second 1

(These heart numbers are the **legacy / kill-switch** path, enemy_hp_bars off. The shipped default has the bars and the HP curve ON: its numbers are in the next section.)

Three drones from second 1 triple the opening firepower, so the early pressure follows the existing power scaling instead of
a new system (all numbers in `HeartTierTuning`): enemy hearts = red x G^P and the threat factor T^P, with P the pilot's power.

| knob | before | after |
|---|---|---|
| `WDrone` (power levels per active drone) | 1.0 | **1.35** |
| `GEnemy` (hearts growth per power level) | 1.14 | **1.125** (so a maxed ship stays at about x9 as before) |
| `PowerFull` (the 0..1 run-power scale) | 16 | **18** (6 drones count more) |

First 60 s of a run (3 drones L1 vs the old 1 drone), ship weapon level 0 / 2 / 4:

| | before (1 drone) | after (3 drones) |
|---|---|---|
| P | 1.13 / 1.43 / 1.73 | 4.43 / 4.73 / 5.03 |
| ordinary enemy hearts (x red) | x1.16 / 1.21 / 1.25 | **x1.68 / 1.74 / 1.81** (+45%) |
| enemy threat (fire rate, shot speed; T = 1.07) | x1.08 / 1.10 / 1.12 | x1.35 / 1.38 / 1.40 |
| spawn rate (`PowerCreep`: 4 power per extra active drone) | x1.00 | x1.22 |
| elite gap | x1.00 | x0.89 |
| maxed ship (6 drones, everything maxed) | hearts x8.8 | hearts x9.0 |

So the opening squad does about 3x the damage against enemies with about 1.45x the hearts, 1.25x the threat, 22% more spawns and
an elite arriving 11% sooner: the first minute is clearly easier than a one-drone start but no longer trivial, and the
curve joins the old one by the time a run is built. The elite ease-in (first elite 60 s in the run's first world) is the
user-approved one and did not change. Enemy health bars are the parallel PR's; this rebalance only moves the existing knobs.
`ThreeDroneStartTest` pins these ratios so a later change to the knobs has to be a decision.

## With the enemy health bars on (the default since this PR)

`enemy_hp_bars` and `enemy_hp_curve` (#665) are ON by default. With the curve on, ordinary enemies' HP follows `EnemyHp` (world growth x power bonus) and **replaces** the heart-power shell, so the heart numbers above (WDrone / GEnemy) only matter when the flags are off (the kill-switch path). The opening pressure with bars on comes from the same power factor `q` = `RunPower.Score01` (P / PowerFull), which the armed squad now lifts from the first second (q about 0.25 with 3 drones):

| knob (`EnemyHp`) | before | after |
|---|---|---|
| `OrdinaryPowerBonus` (ordinary HP x (1 + this x q)) | .25 | **1.0** |
| `ElitePowerStep` (elite +this x q, capped +50 % with the world step) | .10 | **.20** |
| `BossPowerBonus` | .15 | **.25** |

First world, ordinary 2-heart enemy: **200 HP -> about 254 HP** with the armed squad (q .27), up to **400 HP** at full power (was 250); an opening elite 500 -> about 527, up to 600 at q 1 (was 550); a boss 1300 -> 1625 at q 1 (was 1495). The assumed-DPS table in docs/enemy-hp-bars.md was regenerated for the new q-1 column. Test suites that check the legacy hearts (BossHearts, Elite, HostileReach ... 12 suites) pin them with `EnemyHp.ForceLegacyForTests`; every other suite and the shipped game run with the bars on, and `EnemyHpBarsTest` / `ThreeDroneStartTest` check the shipped defaults.

The Options screen has its DAMAGE NUMBERS row back (`DamageNumbersOptions`, ON / OFF, saved as `damageNumbers`): the last switch, a pitch under ULTIMATE, so the rows above moved up one pitch (the column is centred and scrolls on short screens) and the SHIP PERCH slider sits 4 units lower so the hit pads never touch on a scrolled short phone.

## L1 -> L7

One constant: `DroneTypes.MaxLevel` (7), `MasteryLevel` = MaxLevel + 1 (a Legendary's step past the max). Everything reads them (the
pick deck, the HUD notches, the marks, the loot boxes, the atlas log text, the achievements' words, the art loader); never
write 5 or 7 for a level anywhere else. More levels later: raise `MaxLevel`; every table below stretches by itself.

**The tables are stretched, not rewritten** (`DroneTypes.Spread` / `SpreadInts`): every ladder written for L1..L5 + the
Mastery (the whole of `DroneWave2Tuning`, Big Shot, Crit, Overclock, Siphon, Lucky Star) keeps its first level, its last level
and the Mastery, with the levels between interpolated (counts rounded, never stepping back):

| new level | L1 | L2 | L3 | **L4** | L5 | L6 | **L7** | Mastery (L8) |
|---|---|---|---|---|---|---|---|---|
| plays as the old | L1 | L1 -> L2 | L2 -> L3 | **L3** | L3 -> L4 | L4 -> L5 | **L5** | Mastery |
| what it is | the drone | stat step | stat step | **power step** | stat step | stat step | **power step** | the sixth, as before |

L4 and L7 are the old L3 and L5: the levels where the old ladders added behaviour (a second blade or plate, the beam
piercing its lane, a third missile, mines that drift, a kill's fire spreading ... `DroneTypes.FromOld(old)` gives the new
level of an old threshold: 2 -> L3, 3 -> L4, 4 -> L6, 5 -> L7), and the levels between are plain stat steps (a bigger ring, a
faster turn, a shorter lock). The text a card shows at a level is the line of the old step it plays as (`DroneTypes.ToOld`).
The shot-atom drones (Twin, Pierce, Split, Ricochet, Arc, Rapid) read the shot-atom ladder directly (it already runs to
L10), so L6 and L7 are two more steps of that ladder. A form drone's fire rate is +16.7% a level in a dust run (+100% at L7, what
L5 was; `DroneSquad.RunRateStep`).

**Evolutions need both drones at L7** (`DroneTypes.ComboPartLevel` = `MaxLevel`, was L3; the Legendary "fuse early" shortcut is gone):
an Epic or Legendary pick offers the fusion once both parts are L7. The deck's Legendary Mastery card needs a drone at L7.

**Art** (generated, never drawn in code): the 11 drone sprite sets x L1..L7 (plus the fusion and Recruit sprites) ship with #662 as `Resources/PickDrones/<key>_L1..L7` (L1 / L4 / L7 are the big looks; `DroneTypes.ArtLevel` maps a level onto them). This PR adds no art of its own.

Note for docs/drone-v3-design.md (when it lands): its level tables are L1..L5; with this PR read them as the L1 / L4 / L7
power steps above, with the stretch table for the levels between.

## Performance and layouts

Five drones on screen from the first second use the pools that were already sized for `DroneSquad.Capacity` (6): drone
bullets (`ShotAtomTuning.MaxBullets`), orbit slots, marks and the HUD strip (`ShotAtomHud.MaxLines`) are all per-slot arrays;
(the start picks are gone; level-ups use the pick popup's views.) `ThreeDroneStartTest` steps a 5-drone squad and asserts no allocation per frame,
and checks the popup layout at tall, wide, foldable-cover and short aspect ratios.

## The dust level-ups kill-switch

With `dust_levelup` off there is no pick at all, so the legacy economy runs as before except that every ship now has 3 dormant slots at the start (the coins and recruits light them); the old 1 / 2 / 3 colour track is gone for everyone. This is a deliberate change of the kill-switch path, not a bug.

## Save compatibility

Nothing new is saved. `limitDrones<id>` (0..2 bought) keeps its meaning (4 and 5 starting drones); the colours' old drone
unlock simply stops mattering (a ship owned at any colour level starts with 3). `DroneDiscoveryStore` levels above 5 save as
before (its cap is 99).
