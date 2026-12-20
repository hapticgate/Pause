# Runs start armed: 3 drones from PAUSED! cards (1.5.0)

User, 2026-12-20: "unlock all 3 drones right at the start for the player, limit break brings one more to 4, full limit break
brings drones to 5 ... arming the drones with pause cards". Drones and modules now level L1 -> L7. Code: `StartPicks`,
`DroneSquad`, `DronePicks` (source `RunStart`), `DroneTypes` (the level ladder), `DroneLevelArt`. Test: `ThreeDroneStartTest`.

## The start of every run, step by step

1. The run begins (the ship, the world, the calm first seconds). `ShotAtoms.BeginRun` -> `DroneSquad.BeginRun`: the squad has
   `DroneSquad.StartingFor(ship)` slots: **3** for every ship (the colours no longer unlock drones), 4 after a limit break's
   first drone step, 5 after the full ladder. (The flagged practice run keeps one drone: it teaches the basics first.)
2. The moment the run is flying, `DroneSquad.LightStarter` lights slot 1: the ship's own signature drone (`DroneStarters`) at L1.
3. In the same frame it queues one start pick per remaining berth (`StartPicks.CountFor`: 2 / 3 / 4) as `PickSource.RunStart`.
4. The picks open one after another as soon as the run is in ordinary flight (`DronePicks.CanOpen`), before the first enemy
   (the 8 s calm start is longer than the pick). The world freezes exactly as on a pause but for free (`HoldsWorld` /
   `FreePress`): **no pause is spent**, and nothing in the first seconds is lost. PAUSED! is stamped over it and the three
   cards deal as reels.
5. The three cards are **three different drones for the open berth, each NEW at L1** (`StartPicks.Deal`): never a drone
   the squad already flies (so pick 2 never repeats pick 1 or the signature drone), never a banished one, never the Medic or
   Shield Warden, only types the feature flags allow (`drone_wave2` types only with the flag on; with it off the pool is the
   wave-1 one: a pick that cannot find three FORM drones tops up with shot / perk drones so it always shows three). FORM
   drones (they fire on their own) come before shot / perk modules. A start pick cannot be rerolled (a reroll costs a pause)
   or skipped without choosing.
6. Tapping a card writes it into its berth (`DronePickDeck.Apply`), the drone flashes and flies in, HOLD TO FLY, the next pick
   opens, and after the last one the run flies with a full armed squad. The first-ever run is treated the same way (the
   first-flight easing does not hold the start picks; the later level-up picks still wait for it).
7. From then on **level-up picks level what you have**: with no open berth every card is a level-up for a drone you fly, a
   module, an evolution or a Recruit (a new drone only while a slot is open: Recruit / evolution freed slots, boss recruits).

## Limit break

| | start | run cap (`RunCapFor`) | start picks |
|---|---|---|---|
| unbroken | 3 (signature + 2 picked) | 6 (3 boss recruits) | 2 |
| first drone step bought | 4 | 8 | 3 |
| full drone ladder (two steps) | 5 | 10 | 4 |

`DroneSquad.BaseStartingSlots` (3) + `ShipLimitBreak.Drones(ship)` (0..2). `ShipLimitBreak.StartingDroneCap` stays 5. The run cap rule is
unchanged (the squad may grow as many drones again as it started with, never past `Capacity` 10): bosses still grant their
recruits up to it, so a limit-broken run has room for more than it started with. The prices did not change (the ladders in
docs/limit-break.md), but a drone step now buys one more armed drone at the very start of every run.

## Rebalance: three drones from second 1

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
pick deck, the HUD notches, the marks, the loot boxes, the codex text, the achievements' words, the art loader); never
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

**Art** (generated, never drawn in code): `Resources/DroneLevels/<v3 key>/L1..L7`, 128 px pixel art, point filtered, 18 drones
(the 16 signature drones + Arcwelder and Beacon). L1 / L4 / L7 are the generated L1 / L3 / L5 (the big looks), the others the
generated steps between. `DroneLevelArt.Get(key, level)` falls back to the nearest level that has a file and caches the
sprites (no per-frame allocation); `DroneLevelArt.Look(level)` is which big look a level wears.

Note for docs/drone-v3-design.md (when it lands): its level tables are L1..L5; with this PR read them as the L1 / L4 / L7
power steps above, with the stretch table for the levels between.

## Performance and layouts

Five drones on screen from the first second use the pools that were already sized for `DroneSquad.Capacity` (10): drone
bullets (`ShotAtomTuning.MaxBullets`), orbit slots, marks and the HUD strip (`ShotAtomHud.MaxLines`) are all per-slot arrays;
the start picks reuse the pick popup's views. `ThreeDroneStartTest` steps a 5-drone squad and asserts no allocation per frame,
and checks the popup layout at tall, wide, foldable-cover and short aspect ratios.

## The dust level-ups kill-switch

With `dust_levelup` off there are no start picks, so the legacy economy runs as before except that every ship now has 3 dormant slots at the start (the coins and recruits light them); the old 1 / 2 / 3 colour track is gone for everyone. This is a deliberate change of the kill-switch path, not a bug.

## Save compatibility

Nothing new is saved. `limitDrones<id>` (0..2 bought) keeps its meaning (4 and 5 starting drones); the colours' old drone
unlock simply stops mattering (a ship owned at any colour level starts with 3). `DroneDiscoveryStore` levels above 5 save as
before (its cap is 99).
