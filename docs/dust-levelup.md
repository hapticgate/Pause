# Dust level-ups and drone picks (flag `dust_levelup`, on by default since 1.5.0)

**Shipped on in 1.5.0.** Everything on this page runs while the flag **DUST LEVEL-UPS + DRONE PICKS** is on
(`FeatureFlags.DustLevelUp`, Settings > developer > FEATURE FLAGS; `RunLevel.Active`), which is its default: every
player gets it. The flag stays as a developer kill-switch. A developer's OFF override (it applies only in developer
mode; release players always get the default) brings back the game exactly as described in [economy.md](economy.md)
and [drone-progression.md](drone-progression.md); that old path is kept, not deleted. A flagged practice run keeps the
old rules too.

Tests: every suite starts on the old rules (`TestHarness.Sandbox` and `AllTests` pin `RunLevel.ForceOffForTests`), so
no suite depends on the default. `DustLevelUpTest`, `FeatureFlagsTest`, `AchievementCatalogTest` and
`FirstTimeHintsTest` check the default (on) explicitly; the suites about the new rules turn them on with
`RunLevel.ForceForTests`, which wins over the pin.

## Star dust: only from enemy deaths

| Source in a run | Flag off (before 1.5.0) | Flag on (1.5.0 default) |
|---|---|---|
| Small / medium star trails (`spawnGoodStuff`, every 5-7 s) | 0.5 / 0.75 a star | **removed** |
| Bright Star trails (every 10-14 s; x3 in a boss fight) | 1 a star | **removed** |
| Low-pass dust shower, gravity-run x3 (`AltitudeChange.DustRate`) | faster trails | no trails; the rate adds pieces to enemy clusters instead |
| Flight trickle (`ScoreRules.FlightDust`) | 0.05 per unit flown | **removed** |
| Kill crumb, any kill incl. rocks and mines | 0.072 | **removed**; enemies and destroyed hazards drop dust instead |
| Elite down (`EliteRewards.Pay`) | 9, straight to the balance | **removed**; the elite drops three 5s |
| Blue shield atom | 2 on catch | **0** (it still shields) |
| OVERHEAL fusion | 3 | **0** |
| Maxed coin / core / recruit (2 / 2 / 5) | paid on catch | gone with the coins; a maxed squad's level-up pays three 5-25 dust cards (below; not a pickup) |
| **Ordinary enemy killed** | - | a cluster of 8-16 pieces (11.8 on average), mostly fractions: **0.25** (50%), **0.5** (20%), **0.75** (12%), **1** (10%), **2** (4%), **3** (3.5%), **4** (0.5%); worth 7.3 a kill, as before the 2 and 4 |
| **Hazard destroyed by the pilot** (rocks / asteroids, rail mines, any hazard-flagged body that goes through `AwardDestroyedTarget`) | - | 3-6 pieces (4.05 on average), 95% fractions, worth 1.7; never when it leaves the screen or expires |
| **Friendly-fire kill** (a hostile shot / beam / crash / mine blast destroys an enemy, rock or mine; `EliteShip.FriendlyKill`) | nothing | the same roll as the pilot's kill, rebuilt at **half** its quarters (`DustDrops.Scale`, `ScoreRules.FriendlyFireDustShare`), rounded UP to the next quarter, so a lone 0.25 stays 0.25. A drone's or a power's kill is the pilot's and pays in full. An elite killed by hostile fire (`EliteDamage.FriendlyFire`, which includes a rail mine's laser) drops half its cluster too (its 100 points stay whole); an elite baited into a crash or the side rail (`Crash` / `Rail`) is the pilot's kill and drops its full cluster. Still no score, chain, achievement, Atlas Log or death combo for it; an elite scuttling its own props pays nothing |
| **Elite killed** | - | 17 pieces: four **5**s, a **4**, a **2** and eleven fractions (30, as before) |
| **Boss destroyed** | - | a burst of 112 pieces at a run's first boss (4 **5**s, 3 **4**s, 14 **3**s, 6 **2**s, 30 **1**s, 55 fractions; 135), growing with every boss (below); nothing is paid until it is caught |
| End-of-run score bonus (max 0.90) | paid | kept (not a pickup) |

Kept unchanged, none of them a pickup: purchases (dust packs), rewarded ads and the double-dust ad, the first-death /
short-on-dust offers, achievement and Codex claims, the pre-registration reward, the first orbit-slingshot grant, the
DUST x2 booster's multiplier and the Gold Magnet's doubling (both multiply what is caught), developer tools.

### The eight values

Every drop is a mix of eight pieces, each with its own worth, pool and look (user, 2026-12-20: "a bunch of different versions: 1, 2, 3, 4 and 5 and all the fractional ones"):

| Value | Quarters | Pickup | Wallet (before the 60% share) | Where it falls |
|---|---|---|---|---|
| 0.25 | 1 | `DustBitPickup` (code-built, art family) | 0.125 | every drop, half of all pieces |
| 0.5 | 2 | `DustBitPickup` | 0.25 | every drop |
| 0.75 | 3 | `DustBitPickup` | 0.375 | every drop |
| 1 | 4 | small star prefab | 0.5 | enemies, hazards, bosses |
| **2** | 8 | `DustBitPickup` | 1.0 | enemies (4%), elites, bosses |
| 3 | 12 | medium star prefab | 0.75 | enemies, bosses |
| **4** | 16 | `DustBitPickup` | 2.0 | enemies (0.5%), elites, bosses |
| 5 | 20 | Bright star prefab | 1.0 | elites, bosses |

The 2 and 4 pay the wallet by face value (a 2 is two 1s' worth, a 4 four 1s'; `DustDropTuning.WalletOfWhole`); the 3 and 5 keep
their old discounted 0.75 / 1. The mixes were re-split so the TOTALS are the old ones: an ordinary kill's mean piece is
still 0.62 and pays the wallet the same 0.17 (`StarDustVarietyTest` holds both within 1%), an elite is still worth 30
(wallet 5.4), a boss's first burst 135 (wallet 30.6). An ordinary kill pours the same number of pieces (8-16); an elite is 17 pieces (was 20) and a boss's first burst 112 (was 124, capped 224 instead of 248): the denominations vary, the totals hold. Lucky Star promotes 1s on an ordinary kill at 1.65x the chance (`LuckyEnemyScale`), so its benefit is what it was. A caught 2 or 4 is scored and charges the ultimate like the whole star
nearest it (a 2 like a 1, a 4 like a 3); the pour flies them between the 1 and the 3 / 5 (`DustDrops.Weight`).

The 1, 3 and 5 are the same pickups as before (small / medium / Bright star prefab). The **fractions** (0.25 / 0.5 /
0.75) and the **2** and **4** (`DustBitPickup`) are code-built pickups cut from ONE generated sheet (`Resources/DustFamily/dust_sheet`, point
filtered: they batch on one texture), each scaled so its body is 5 / 7 / 9 / 14 / 18 of the 1's 11 art pixels wide, so they read by size and
shape at a glance (a scaled star stands in for a 2 or 4 missing from the sheet). The 1, 3 and 5 pickups' idle frames (`Pickups/Atoms/dustsm_idle_*`, `dustmd_idle_*`, `dust_idle_*`) are the generated v1 / v3 / v5 twinkles (5 frames played as a 10-frame ping-pong, nearest-neighbour to the old 44 / 108 / 180 px so every size, collider and prefab is unchanged), and the five shop dust icons are the generated ones. The pickup burst (`dust_burst_0..5`, `dustmd_burst_0..5`) is the generated 7-frame burst's first six frames (the seventh is empty). The HUD glyph is still the old art. They are most of
every pour: more dust on screen, no more paid. An enemy shot by another enemy, and anything killed after the ship is
dead, drops nothing. Ground cannons are not included (they are not destroyed through the kill funnel). Tuning lives in
`DustDropTuning`.

**Two values, on purpose.** A caught piece pays the run's **level** its face value, counted in quarters (four 0.25s are
exactly a 1). It pays the **wallet** that pickup's usual value x `DustDropTuning.WalletShare` (0.60): 0.30 / 0.45 /
0.60 for a 1 / 3 / 5. Fractions reach the wallet through a quarter bank (`DustDrops.BankQuarters`): every four
quarters caught pay exactly what one caught 1 pays, and what is left when the run settles is paid as its share of a 1,
so nothing drifts.

| | Pieces a kill | Worth a kill |
|---|---|---|
| First version | 3.9 | 4.7 |
| Denser drops | 5.75 | 7.24 |
| With fractions | 11.76 | 7.28 |

Each catch ticks (`DustStreak`): a short blip whose pitch climbs a semitone a piece while pieces keep coming within
0.7 s, up to 14 steps.

**Economy check** (`DustLevelUpTest`, `[DUSTLEVEL] ECONOMY`): 400 seeded runs of four 190 s levels
(`WorldManager.BaselineWorldSeconds`), on `DustEconomyTest`'s rates (per 120 s of play: 25-55 kills, 0-1 elites, 45-80
small and 8-18 large stars caught) scaled to the level length. The new side assumes a pilot reaches 55% of enemy and
hazard pieces, 70% of an elite's, 80% of a boss's, destroys the boss 70% of the time, and destroys 0.4 hazards for
every enemy killed. Take-home per run: 362 before the feature, 394 with it (x1.09). About 2,200 pieces caught a run
(2.9 a second) against about 480 stars and atoms before the feature. Both sides are models, not logged play.

### The boss burst grows through the run

`DustDropTuning.BossScale`: x(1 + `BossGrowthPerBoss` 0.15 for every boss destroyed earlier in the run), capped at
`BossGrowthCap` x2. It counts bosses destroyed, so it grows world by world and carries on through the loops.

| Boss of the run | Scale | Pieces (fractions / 1s / 2s / 3s / 4s / 5s) | Experience |
|---|---|---|---|
| 1st (loop 1, world 1) | x1.00 | 112 (55 / 30 / 6 / 14 / 3 / 4) | 135 |
| 2nd | x1.15 | 128 (63 / 34 / 7 / 16 / 3 / 5) | 154.5 |
| 2nd | x1.30 | 146 (72 / 39 / 8 / 18 / 4 / 5) | 175 |
| 3rd | x1.45 | 163 (80 / 44 / 9 / 20 / 4 / 6) | 195.5 |
| 4th | x1.60 | 179 (88 / 48 / 10 / 22 / 5 / 6) | 214.5 |
| 5th | x1.75 | 194 (96 / 52 / 10 / 24 / 5 / 7) | 232 |
| 6th | x1.90 | 213 (104 / 57 / 11 / 27 / 6 / 8) | 260 |
| 8th and on (loop 2) | x2.00 | 224 (110 / 60 / 12 / 28 / 6 / 8) | 270 |

## The level bar

Every caught piece is experience, at face value (`RunLevel`). The bar sits on the score board's SPEED row
(`LevelBarHud`): a slim gold strip along the row's top and an `LV n` plate between the speed figure and the SPD badge.
No row is added, so the board keeps its size. WHILE FLYING the board clears and the same plate and bar slide up to sit
as a thin second deck under the hearts / pauses / ULT line (ink edge, no board), so the next level-up is always in
sight; lifting the finger slides them back. One set of parts: never two bars. The bar creeps up to each catch. A full bar levels up: the bar flashes, the overflow carries, and a pick
opens. The level resets every run.

Experience needed for the next level (`RunLevel.Need`; constants `FirstNeed` 10, `EarlyStep` 11, `EarlyCurve` 2,
`SteepFrom` 7, `LateGrowth` 1.35): `10 + 11k + 2k^2` (k = level - 1) up to level 7, then x1.35 a level.

| Level | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Need | 10 | 23 | 40 | 61 | 86 | 115 | 148 | 200 | 270 | 364 | 492 | 664 | 896 | 1209 | 1633 |

Simulated arrival (mean, same model): LV2 9 s, LV3 25 s, LV4 53 s, LV5 94 s, LV6 149 s, LV7 202 s, LV8 273 s,
LV9 384 s, LV10 520 s, LV11 674 s; about 10 level-ups in a four-level run. There is no level cap.

### The first-ever run is slow and never stacks picks

All from the game's own onboarding state (no flag of this feature's own):

- **A flagged practice run** (`startMenu.youAreInTutorial`) levels nothing at all.
- **The first real run after the cold open, while it is eased** (`FirstFlightRamp.Easing`: its 75 s in World 1): a
  caught piece counts `RunLevel.FirstFlightXpShare` (0.3) of its experience and at most `FirstFlightLevelUps` (1)
  level-up can be earned; past that the bar waits a point short of full. The pick is banked, not opened
  (`DronePicks.HeldForOnboarding`). The wallet is untouched.
- **The rest of that first run** (`FirstFlightRamp.Active`): picks open one at a time, at least
  `DronePicks.FirstRunPickGap` (20 s of flight) after the one before closed. Never two in a row.
- **Every run**: no pick opens while a first-time hint chip is up, queued or holding the world.
- These waits are for **level-up picks** only. A chest's or vault's reward opens as soon as its opening is over and goes
  ahead of banked level-ups (only a world-holding hint, a scripted flight or a dead pilot can hold it).
- The first pick ever is introduced by a one-time hint chip, "Level up! Pick one upgrade" (`HintId.LevelUp`).

Simulated first-ever run: 0.98 level-ups banked in the ramp, the first pick at about 79 s, 8.7 level-up picks in a
four-level run (a later run: 9.9, the first at about 9 s).

### The pour

Every piece starts **exactly on the spot the body died on** and pours out of it (`DustPour`, `DustPourPiece`): a quick
ticking stream (a few pieces a frame; an elite in two waves, a boss in three, a beat apart), a spray up and out, an arc
down onto its place in a loose ring round the spot, one soft bounce with a glint, then an ordinary drifting pickup. Fractions
fly lower and quicker and land first; 3s and 5s fly higher and slower and land last. A ghost trails each piece in the air, and the guns' kill spark pops on the
spot. The motion is a closed formula of the time (no physics body, nothing allocated), applied as a difference each
frame so the scroll and the magnet keep acting.

(Before this, a piece went through `SpawnSpace.PickupSpot`, which moves a pickup overlapping an enemy's footprint to a
random x of the lane; the dying enemy's own footprint was still there, so the dust appeared somewhere else on screen.
`spawnGoodStuff.DropStar` now places it directly.)

### Pooling

The dust pieces are the pooled star pickups. With the flag on the pools are filled at run start
(`spawnGoodStuff.PrewarmDust`: 170 of each fraction, 36 twos, 150 ones, 48 threes, 18 fours, 20 fives) and keep up to 260 / 90 / 260 / 96 / 48 / 48
idle (`PrefabPool.SetCap`), so a capped 224-piece boss burst builds no object and its pieces are kept afterwards. Should a
pool run dry anyway, at most `DustDrops.MaxBuildsPerFrame` (6) pieces are built a frame and the rest follow on the next
frames. With the flag off the pools are as before (12 trail stars, a cap of 48).

## Enemies get tougher with the squad

Unchanged machinery: `PlayerPower.Levels` (enemy hearts, `HeartTiers`) and `ShotAtoms.PowerLevel` (spawn pressure,
`PowerCreep`). The build writes through, so both already see the active drones, a form's core level, a shot drone's
atom level and the shared Rapid level. `DroneBuild.HiddenPowerAtoms` adds the rest in shot-atom levels, and ONLY FOR MODULES THAT ACT
(the one table, `ModuleFit`, below): a drone module on a drone it acts on 1 a level; a squad or ship module once, at its best flying copy
(Stardust Siphon and Lucky Star half a level); a fusion its hidden part's levels plus 2. An evolution keeps counting the core level of the
drone it came from (`DroneBuild.PowerCore`). A
form's fifth level and a Mastery count as core levels (the old cap of 4 does not apply with the flag on).

## Random Mode

Everyone's normal run lets the player choose, through the Upgrade Queue (docs/upgrade-queue.md). **RANDOM MODE** is a game
mode picked before a run, in the Space Dock: one line in the header, "MODE  NORMAL / RANDOM" (`DockRunMode`), with "Every
upgrade is a surprise." under RANDOM. It is the run's choice, not a ship's; it is remembered and NORMAL by default
(`RandomMode`, a local preference).

* Every level-up and elite chest picks for the player the moment it is earned: the same three cards are rolled, a ready
  evolution or fusion among them is taken first, else one at even odds; a chest's items are applied as they land. No popup,
  no hold, no pause spent, no press to resume, no reroll or banish. An elite chest breaks open in flight, small, near the
  ship and under every shot. A short line under the score board names each gain.
* A boss's death still plays the slow motion and the pages (its vault), with the Upgrade Queue switch on or off.
* A run latches the mode at its start: a replay and a revive keep it.
* The paused board carries a small RANDOM; so does the home screen beside PLAY, since PLAY starts a run without the dock.
* Scores go to the same boards; star dust, achievements and unlocks work as ever.
* The old Settings > RANDOM UPGRADES switch, its 15-minute hand-over and the YOU CHOOSE NOW message are gone. Its cloud
  fields (`randomUpgradesChoice`, `randomUpgradesStage`) are still read and carried so older saves load; they decide nothing.
* The one-time "Level up! Pick one upgrade" and queue hints do not show in a Random Mode run.

## The pick: one of three

A level-up, an elite chest or a boss vault opens a pick (`DronePicks`, `DronePickDeck`, `DronePickView`). The world
freezes as on a pause, for free; three cards land one after another; the player taps exactly one.

| Rarity | The one pick |
|---|---|
| Common | +1 level, or a new type at L1 |
| Rare | +2 levels, or a new type at L2; Recruit (a new drone) appears from Rare up |
| Epic | +3 levels, or a new type at L3; a ready fusion (both parts at L7) is always one of the cards |
| Legendary | a Mastery (one past the max) for a type at L7; with nothing at L7, straight to L7; a ready fusion |

Each card rolls its own rarity; nothing in the run changes the odds.

| Source | Common | Rare | Epic | Legendary |
|---|---|---|---|---|
| Level-up (the Enemy odds) | 72 | 23.5 | 4 | 0.5 |
<!-- the two box rows: the old chest pick only (tests); boxes now roll upgrades, see "Elite chest and boss vault" -->
| Elite chest (the Elite odds) | 0 | 70 | 27 | 3 |
| Boss vault (the Boss odds) | 0 | 0 | 90 | 10 |

- **Reroll** costs **one pause and star dust collected this run**, and deals the same three rarities again. The pause
  goes through the pause's own bookkeeping (`score.SpendPauseForPick`: the HUD count, the out-of-pauses flash, the pause
  achievements); the last one may be spent. The dust is 15 for the run's first reroll and doubles every time with no
  ceiling: 15, 30, 60, 120, 240, 480 ... (`DronePicks.RerollBaseCost`, `RerollCostGrowth`). It comes off the run's
  take-home only (`score.SpendRunDust`, `StarDustLedger.SpendEarned`): never the saved wallet or anything bought, never
  below zero. The button shows both costs with their icons and is greyed out with no pause left or too little dust.
- **Banish**: swipe a new-type card sideways; that type is out for the run (3 a run) and the card is redrawn.
- Nothing here is sold.

### Every ship starts with its own drone

Like a Vampire Survivors character's starting weapon, each ship's first drone is its own type, lit at level 1 the moment the
run is flying (`DroneSquad.LightStarter`; there is no starter coin and no plain Gunner to replace). It levels up through
the normal picks. The extra dock drones (a ship's colours, a limit break) start as before: empty berths the first picks fill.
One table, `DroneStarters.Table`: ship id key -> type flying today, wave-1 fallback (used while a wave-2 type is behind
`drone_wave2`), v3 key (the roster in `docs/drone-v3-design.md`, also the dock art), name and flavour line. When v3 lands,
change the `type` column. The Space Dock card shows the starter (icon, name, line). Nothing is saved: a run starts clean.

| Ship | Starter (v3) | Flies today | Wave-1 fallback |
|---|---|---|---|
| Neon Comet | Picket | Gunner | Gunner |
| Volt Viper | Thunderhead | Tesla Coil | Arc |
| Solar Fang | Solar Mortar | Burn | Big Shot |
| Crimson Halo | Lancer | Lance | Pierce |
| Ion Lancer | Prism Ring | Lance | Pierce |
| Jade Phantom | Cryo Caster | Frost Rounds | Twin |
| Gold Warden | Sentry | Sentry | Hunter |
| Lightning | Falcon | Hunter | Hunter |
| Ligher | Corona | Nova Pulse | Arc |
| Paranoid | Singularity | Gravity | Hunter |
| Ninja | Saw Moon | Orbit Blade | Sweeper |
| Saboteur | Minelayer | Mine Layer | Crit |
| UFO | Scavenger | Magnet | Gunner |
| Dove | Tailgunner | Sweeper | Sweeper |
| Turtle | Pinball | Ricochet | Ricochet |
| Paragon | Missile Pod | Missile Pod | Split |

### Drones hold one type, modules ride in sockets (2.1)

`DroneBuild`: a drone SLOT holds exactly one DRONE type (a form, an evolution or a fusion), to `DroneTypes.MaxLevel` (L7 since 1.5.0; the Mastery is one more: [three-drone-start.md](three-drone-start.md) has the level ladder). A slot is empty (a dock slot not lit), open (a fresh Gunner:
a recruit) or typed. The run's FIRST drone is never open: it is the ship's signature drone,
typed from the first frame (below). A new drone type needs an empty or open slot and a type the squad
does not hold. A full squad only gets drone level-ups. Room comes back through **Recruit** (to `DroneSquad.RunCap`) or a
**fusion**.

**MODULES ARE NOT DRONES (2.1).** The 8 shot modules (Twin, Pierce, Split, Ricochet, Arc, Big Shot, Crit, Rapid) and the 11 perk modules
are upgrades for drones: every drone has up to `DroneBuild.Sockets` (3) sockets and a module never takes a drone slot. Rules (`ModuleSocketsTest`):

- SOCKETS GROW WITH THE DRONE'S LEVEL: 1 at L1, a 2nd at L4, a 3rd at L7 (`DroneBuild.SocketLevels`); an evolution or a fusion has all 3. The pause panel shows every
  socket: a module's chip and level, a dim empty square for an open one, a dim square marked L4 / L7 for one the drone has not unlocked yet.
- NO MORE THAN SIX DRONES for any ship (`DroneSquad.Capacity`): a Limit Break only starts the run with 4 or 5 of the six, bosses recruit nothing,
  vaults give modules and level-ups, never drones; a fusion at six merges in place (the second evolution's slot returns as an open drone).
- SHOT modules may sit on several drones (never twice on one; each copy levels on its own); PERK modules are once per run, afterwards only level-ups are dealt
  (except a copy for the drone whose evolution needs it, which arrives at the squad's level: a squad or ship module has one level for all its copies).
- A MODULE ONLY LANDS WHERE IT ACTS: see "Modules and drones: one table" below.
- A NEW module card goes to a RANDOM drone when it is taken (the card says RANDOM DRONE): among the FLYING drones (never a knocked-out one)
  with a free socket that do not hold it already, the ones with the FEWEST modules; a tie is random (`DroneBuild.ModuleTarget`). A drone whose
  evolution needs the module counts `DroneBuild.RecipeWeight` (3) times in the tie, so evolutions stay reachable (1 = pure random).
  No drone with a free socket for it: the module is not dealt as a new card.
- Modules LEVEL UP L1..L7 (`DroneTypes.MaxLevel`) like drones; every card is +1 level (a new module starts at L1). A level-up card levels the LOWEST
  copy (a tie is random) and says where: ON DRONE n.
- A SHOT module changes only the drone that holds it: a gun's bullets (`ShotAtoms` per-drone atom levels; Big Shot and Crit are read per drone), any other drone's own attack (`ModuleFit.For`).
  A SQUAD module (Rapid, Overclock, Siphon, Lucky Star, Amplifier, Echo, Time Shard, Plating, Afterburner, Phase Coil, Pause Cell, Tractor) works for the
  whole squad while a drone that holds it is flying and PAUSES while that drone is knocked out (its modules come back with it); copies do not stack,
  the best copy on a flying drone counts (`DroneBuild.ActiveLevel`).
- An EVOLUTION needs the drone at L7 holding its matching module at L7 (the module stays in its socket; `DroneBuild.CanFuse`). Fusions are unchanged
  (two evolutions at E3, a new slot).
- When a module lands, the drone flashes (`NotifyUpgrade`) and the module's chip pops onto it (`DroneModuleLooks.PopChip`, thin pixel chip, no outline).
- The pause panel lists the DRONES, one row each, with their module chips and levels at the row's right; the HUD strip shows the drone, then its two
  module chips with levels (there is no RAPID line: it is a chip). Nothing about a build is saved (a run's build lives in memory); the Atlas Log keeps
  per-type discovery levels as before. With everything at max and no room, an old-style card (a chest pick) pays star dust and a Legendary offers a Mastery; a LEVEL-UP of a squad that is truly maxed out pays the three dust cards below. A knocked-out drone
sits out its 14 s and returns with its type and level.

### Modules and drones: one table (2026-12-24)

**THE RULE: a module either does something the pilot can SEE on the drone that holds it, or it never lands there.**
`Gameplay/Roster/ModuleFit.cs` is the one table. Placement (`DroneBuild.CanHold`, `ModuleTarget`), the deck, the attacks
(`RosterAttacks`, `DroneForms`, the guns), the toughness count (`DroneBuild.HiddenPowerAtoms`) and the module parts drawn on a drone
(`DroneModuleLooks.MaskOf`) all ask it, so they cannot drift apart. `ModuleFitTest` loops every drone type x every module.

A drone type has a SHAPE (how it attacks: gun, missile pod, saw, coil, lance, beacon, mines, and the v3 primitives). Three families of module:

| family | modules | where it may land |
|---|---|---|
| drone | Twin, Pierce, Big Shot, Split, Ricochet, Crit, Arc | only on a drone it acts on |
| squad | Rapid, Overclock, Echo, Time Shard, Amplifier, Stardust Siphon | on a drone it acts on; the best flying copy then works for every drone it acts on |
| ship | Lucky Star, Plating, Afterburner, Phase Coil, Pause Cell, Tractor | any drone |

What does NOT land: Pierce anywhere but guns, shots, pods' homing shots and the Lancer; Ricochet anywhere but guns, straight shots, turrets and the
saw; every damage module (Crit, Split, Arc, Echo, Amplifier, Siphon) on a Beacon or a marking support (they deal no damage); Time Shard on a saw
(no body in the formation); nothing but squad and ship modules on a marking support. A drone's own evolution module always fits it, and all 20 of
them now act on their drone before it evolves.

**GUNS ARE UNCHANGED.** A gun reads its modules as shot atoms, with today's tables (Twin 2, 3, 4, 4, 5, 5, 6 bullets at 75%; Rapid +25% a
level; the 0.5 s cooldown floor). The one gun change: Big Shot draws the slug bigger on the five guns that draw their own bolt.

**EVERY OTHER DRONE IS "BASE PLUS EXTRAS".** Its own level sets the base (count, damage, size, period). A module adds to ONE lane; inside a lane
everything adds, nothing multiplies:

| lane | module | L1 | L2 | L3 | L4 | L5 | L6 | L7 |
|---|---|---|---|---|---|---|---|---|
| COUNT (extra objects at a share of the damage) | Twin | +1 at 50% | +1 at 65% | +1 at 80% | +2 at 50% | +2 at 60% | +2 at 70% | +3 at 55% |
| SIZE (radius, reach, blast, shot) | Big Shot | +6% | +12% | +18% | +24% | +30% | +36% | +42% |
| RATE (period / (1 + r)) | Rapid; Overclock while held | +8% | +16% | +24% | +32% | +40% | +48% | +56% |
| POWER | Amplifier (every drone) | +10% | +20% | +30% | +40% | +50% | +60% | +70% |
| POWER | Crit (a share of its hits x3) | 10% | 13% | 17% | 20% | 23% | 27% | 30% |
| on hit | Split: shards at a share to near enemies | 2 at 25% | 2 at 30% | 3 at 25% | 3 at 30% | 4 at 25% | 4 at 30% | 5 at 30% |
| on hit | Arc: links at a share | 1 at 40% | 1 at 50% | 2 at 40% | 2 at 50% | 3 at 40% | 3 at 50% | 4 at 50% |
| on hit | Echo: every Nth hit again at a share | 4th, 50% | 4th, 65% | 4th, 80% | 3rd, 70% | 3rd, 85% | 3rd, 100% | 2nd, 80% |

- Twin's extra objects are the drone's own: balls, lasers, blades, bolts, beams, rings, mines, missiles, shots, pods, fields.
- The rate lane is x2 at most and never under 0.1 s a beat; what a cap cannot show is paid as damage. A ball flies faster and a patrol saw
  sweeps faster (they have no beat); a coil and a mine have nothing to quicken, so their whole lane is paid as damage.
- Split and Arc fire at most once every 0.35 s a drone. Pierce (shots pass through L enemies) and Ricochet (L bounces off the screen edge) ride on
  projectiles; on a Lancer Pierce widens the beam 5% a level and runs it through L more enemies; on a saw Ricochet lets a cut skip on (Twin's ladder).
- Time Shard hangs its shards from every drone with a body, not only from guns.

**NO SILENT CAPS.** A drone flies 7 balls or lasers at most (Hyperball 8), a squad 24 balls; the damage of what does not fly is shared out over
what does (`RosterAttacks.ShareOfLost`). The pools are as big as what can be alive (96 shots, 40 mines, 32 fields, 96 missiles, 24 turn mines,
every orb drawn, lasers drawn from state instead of taking a line a frame); a shot, mine, echo or missile that still finds no room pays its damage
to the drone's next hit (`RosterAttacks.Owe`).

**THE HIT GATE** is one hit per enemy, per drone, per object of that drone (ball k, laser k), with the drone's own period as the gap (never under
0.1 s, so never a hit a frame). It was one gate per enemy for all drones with fixed gaps: drones blocked each other and a second ball or laser on
a big target added nothing. A fusion keeps the gaps it had (0.4 s a ball, its beat but at least 0.25 s a blade). A hitting ring strikes an enemy
once a pass, carrying what the frames added up to at 60 fps (it struck every frame, so it did half the damage at 30 fps).

**Placement.** A new module still goes to a random flying drone with a free socket, fewest modules first, but only among drones it fits; the drone
whose evolution needs it is always in the draw (x3). The LAST socket a drone will ever have is kept for its evolution module while it holds none
(`KeepsRecipeSocket`), so three other modules can no longer lock an evolution out. A squad or ship module has ONE level for all its copies: a second
copy (dealt only to the drone whose evolution needs it) arrives at the squad's level, and a level-up lifts all copies. A level-up card never goes to
a copy that does nothing.

**After evolving or fusing** the modules keep working on the new form by the same table (a Tailgunner's Twin adds three flak shots). One that cannot
act on the new form leaves and its socket is free again (`FreeDeadSockets`; a squad module stays while any flying drone uses it).

**Toughness** counts only modules that act: a drone module on the drone it acts on (a gun's Twin / Pierce / Split / Ricochet / Arc as shot atoms, as
before), a squad or ship module once at its best flying copy, a squad module only while some flying drone uses it. An evolution keeps counting the
core level of the drone it came from (`DroneBuild.PowerCore`), so evolving no longer makes enemies 0.69 power levels softer.

**Levels.** The six levels that changed nothing each give a small step (Missile Pod L2 blast .55 -> .60, Sentry L2 takes 4 hits and L5 takes 6,
Minelayer L5 blast -> 1.0, Lancer L5 damage -> 2.6, Beacon L5 ring -> 2.28). Pinball's and Prism Ring's cadence is their hit gate (it was a fixed
0.4 s and a 0.25 s floor). Arc Welder's saw line is as wide as its reach. E2 and E3 give +35% damage a step on Buzzsaw Halo, Storm Front, Railgun and
Cluster Swarm and +15% on Deadeye (they gave nothing); every evolution's E2 and E3 card says what the level gives.

**An evolution is never weaker than the L7 drone it came from** (x1.15 at E1 on the audit's single-target model, the evolution module held on both
sides). The roster data's `e1` lifts E1's damage and tapers to nothing at E3, so the strong end is not made stronger: Spectrum x1.8 (hit .3, reach
2.2), Plasma Mantle x1.55, Hyperball x1.6 (hit 1.6; its speed-up tops at x1.5, is kept between worlds and through a knock-out), Plasma Scythe x1.55
(hit 2.2), Event Horizon x1.2, Flak Curtain x1.67 (hit 1.2, radius 1.3: it bursts), Warhead x2.2. Vanguard keeps the Picket's gun (it had no attack
at all). Absolute Zero needed no change once its ring was made frame-rate independent.

### A fusion is stronger than its parents, an evolution than the drone it came from (2026-12-25)

`Gameplay/Roster/FusionPower.cs`, measured tables `FusionCalibData.cs` and `FusionTrimData.cs`, tests `FusionPowerTest`.

**The measure.** Every drone (L7), evolution (E1, E3) and fusion (F1) is FLOWN on the real attack code by `FusionArena` (editor): 30 s
against one boss-sized target above the ship and 30 s in a crowd of eight, on the ship's nose and on its wing. The damage a second each
landed is the table (`FusionCalibrate.Run` writes it; run it again after changing an attack, `FusionPowerTest` checks it is fresh).
As flown, 99 of 100 fusions landed less than their stronger E3 parent, many under a tenth of it.

**At the merge** (`DroneBuild.FuseLegendary`) the fusion gets one boost, fixed for the run: on the job it is built for (one target, or
a crowd: `FusionPower.CrowdJob`) it is lifted to x1.4 on the table of what its STRONGER parent landed as that parent stood, with its level
and its modules; on the other job it does not lose to that parent where that fits under x1.6.

**Tuned per fusion, not with one shared boost.** The table is a model, and as flown it missed by fusion: with full sockets a few landed
x3 and more. So `FusionCalibrate.Run` also makes every fusion by the real merge from its two E3 parents, with empty and with full
sockets (Twin and Crit L7), flies it, and writes a trim per fusion (`FusionTrimData`, `FusionPower.Trim`) so each lands x1.4 its stronger
parent as flown (the test holds x1.2 to x1.8, median x1.33 to x1.47, all 100, both socket states). Partly filled sockets blend the two
trims. A fusion that is above x1.4 by itself keeps its own number up to x2.0 (Thunderblade, x2.64 before, is x2.0). The card says the
gain ("HITS x1.4 YOUR GATLING WING; A NEW SLOT").

**A fusion levels F1..F3** (+12% damage and a 6% quicker beat a level): Legendary level-up cards, and a vault holds one once the
evolutions are at E3.

**When a drone evolves** (`DroneBuild.Fuse`) the evolution is held above x1.15 of what the drone landed with its modules (a gun with
Twin L4+ used to lose damage on becoming a non-gun). The floor fades as the evolution's own levels pass it. An evolution the floor
has to raise is trimmed the same way to x1.5 of the gun with its Twin (Flak Curtain jumped x4.6 before the trim).

**How a boost shows:** attacks on a beat (volleys, beams, rings, lightning, pods, turrets) beat up to x1.5 faster, the rest is harder
hits and, for shots and balls, a bigger object. No object is added.

**Support and control:** a support fusion's squad bonus is at least x1.25 the bonus of the support it was made from; a fusion freezes
x1.25 as long and burns and tugs a step harder; a fusion made from a Pulsar keeps a shield ring that clears enemy shots round the ship;
Warhawk (Deadeye + Vanguard) keeps a gun.

**Bug fixed on the way:** a shot of the v3 primitives that touched anything bigger than an ordinary enemy landed on nothing (the hit was
looked up again by the enemy's centre). Gatling Wing, Fortress, Salvage Fleet and every shot fusion did no damage to bosses and big
elites. Mines now also go off on a big enemy's edge.

**A roster attack on a boss takes `RosterAttacks.BossWeight` (x0.02).** Every other attack is converted on its way to a boss: a gun
fires once every 5 s there (a fifth of a heart a second), an ultimate takes x0.75. The roster's attacks had no conversion, and against
one big body they land 3 to 35 hearts a second each: with the shot fix a Gatling Wing and a Fortress killed any boss in 2 to 10 s, and
the ones whose hits already landed (Solar Mortar, Lancer, Railgun, the balls, a ring up close) were doing it in the game before.
Bosses only: ordinary enemies and elites take the hit as it is. No cap, no window, no change to boss health. One attack hits the
Hollow Warden's two bodies once, and a piercing shot hits a boss once. A burn's ticks on a boss take the same weight.

**Every drone has its own trim on a boss** (`FusionPower.BossTrim`, `FusionTrimData.Boss*`, written by `FusionCalibrate.Boss`): each
is flown alone against the world-1 boss and its roster hits trimmed to a ladder in plain guns: a drone L1 x1.0, L4 x1.3, L7 x1.6; an
evolution E1 x1.7, E2 x1.85, E3 x2.0; a fusion x1.25 its stronger E3 parent (never under x1.1, at most 2.5 guns). A gun's bullets are
not touched (a gun fires once every 5 s at a boss: `FloatieTuning.BossCooldown`, there since the guns came in, 2026-11-21).

**A close-range drone reaches a boss** (`RosterAttacks.BossReach`): a ring, a blade, a saw, a coil or a charge round the ship never
touched a boss from the row a pilot usually flies, so an average squad was a gun or two and passengers. While a boss is in the fight
every such drone or evolution lashes at it every 1.2 s: one thin line from the drone to the boss in the world's cue colour (pink
only in Space), starting past the ship when it would cross it; only while the fight is on, not while the boss dies (`BossReachTest`). Its trim
(`FusionPower.BossReachTrim`, `FusionTrimData.Reach*`) gives it 0.65 of its rung from the row and the whole rung up close. The six
fusions that fire behind, under or round the ship send part of their own fire at the boss (every second volley or field, the saw line,
every second charge, the spiral's first shot). Bosses only: nothing changes against any other enemy.

`BossFightTimeTest` holds it all: nothing alone does zero to a boss or kills one in under 25 s, a fusion beats its parent there, nothing
but a gun is worth more than 3 guns, L4 < L7 < E1 < E3, and a close-range drone lands from the row and x1.25 more up close.

**Elites take a shot exactly as before:** the shot fix does not apply to an elite (the user: enemy difficulty is fine as it is).

**Boss fights:** `BossFightTimeTest.Report` could not see any of this until 2026-12-25 (it now flies with the roster live): the test sandbox pins the dust level-ups off, so its typed drones,
evolutions and fusions sit idle. `BossFightTimeTest.ReportFusions` flies squads with fusions and v3 shots with the roster live, before
and after.

Built so far (14 types, 2 fusions); the build writes through to `DroneSquad` and `ShotAtoms`, so the guns, the HUD
strip and enemy scaling read it unchanged:

| Type | Class | Per level |
|---|---|---|
| Gunner / Sweeper / Hunter | form | straight / 25 degree fan / aimed; +25% fire rate a level |
| Twin, Pierce, Split, Ricochet, Arc | shot | today's atom tables at levels 1-5 (Mastery: 6) |
| Rapid | shot | the squad's shared fire rate, +25% a level |
| Big Shot | shot | its bullets +30 / 45 / 60 / 80 / 100% damage |
| Crit | shot | 10 / 15 / 20 / 25 / 30% of its bullets do triple damage |
| Overclock | perk | after a pause the squad's fire ramps to x1.5 ... x2.5 while the finger holds |
| Stardust Siphon | perk | drone kills drop +25 / 40 / 55 / 75 / 100% pieces |
| Lucky Star | perk | 10 / 18 / 26 / 34 / 42% of dropped 1s are 3s |
| Deadeye (Hunter L3 + Crit L3) | fusion | first shot at each new target crits |
| Hyperdrive (Overclock L3 + Rapid L3) | fusion | the ramp reaches x3 |

**Lucky Star** used to mean "coins drop more often". There are no coin drops now, so it makes the dust itself richer:
a share of every dropped 1 becomes a 3. It never changes how often anything drops, or any rarity.

### Wave 2 (flag `drone_wave2`, developer page, 1.5.0 group, default OFF)

The rest of the 30-upgrade plan: 15 more types and 8 more fusions (`DroneType.OrbitBlade` ... `ChronoLoop`). With the
flag off `DroneTypes.DealPool` / `ActiveCombos` are the first slice above (14 types, 2 fusions), every drone is a gun
and nothing in `Gameplay/Drones/` runs: the game is exactly as before. With it on the deck deals all 29 types and 10
fusions. Code: `DroneWave2` (flag, gun rule, every ladder in `DroneWave2Tuning`, the pure models), `DroneForms` (one
component on the `FloatieBattery`, stepped on its clock and hold), `DroneWave2World` (missiles, mines, frost / burn /
gravity), `DroneWave2Art` (cached code-drawn sprites). `DroneWave2Test` covers each one.

**No cooldown on a non-gun drone.** Only guns have a fire rate (Missile Pod, Sentry, Magnet, Medic, the shot drones).
Every other form reacts to the world or the finger: contact, position, soaked shots, sharp turns, pauses. A form that
is not a gun never fires a bullet. Shot mods and the bullet perks (Frost, Burn, Gravity, Time Shard, Echo) are dealt
only while another drone in the squad is still a gun.

| Type | Class | What it does (L1 -> L5, Mastery) | Look |
|---|---|---|---|
| Orbit Blade | form | leaves the flow and circles the ship; the blade cuts enemies and sweeps shots it touches; L5 two blades, bigger and faster. Mastery: every 3 sharp turns the blades fling out to the screen edge and boomerang home | cyan raked saw |
| Shield Warden | form | a gold plate on a ring around the ship turns (at a rate, never a snap) toward the nearest incoming shot and blocks it; L4 reflects what it blocks as a drone shot; L5 a second plate opposite. Mastery: reflections home | gold hex plate |
| Nova Pulse | form | soaks the enemy shots that touch it; the 6th (5th, 3rd) bursts a pink ring that clears shots and stuns small enemies. Mastery: the ring reaches the screen edge | pink orb + filling ring |
| Tesla Coil | form | an enemy entering its ring is zapped once on the way in, the zap chains to 1-5 more | blue coil ring, arcs |
| Lance | form | an enemy held in its lane for 1.2 s (down to 0.6 s) locks it on and a beam fires; L4 pierces the lane, L5 clears shots in it | lane + glow, white beam |
| Mine Layer | form | a mine at every sharp turn of the finger; touching enemies set it off; L3 mines drift to enemies, L5 blasts clear shots | red mines |
| Missile Pod | gun | volleys of 2-5 homing micro-missiles with a small blast; L5 blasts break shots | orange missiles, pod badge |
| Sentry | gun | waits in the flow; lifting to pause drops it off as a turret that fires from there; 3 (up to 8) shots knock it home and the next pause drops it again; L5 two turrets at the last two pause spots | Gold Warden turret |
| Magnet | gun (half damage) | pulls pickups in its reach; L3 chests too, L4 bends enemy shots away; L5 star dust from near the whole screen (85% of the view height from the ship, DustReach) and every other pickup on screen. Mastery: catches up to 6 shots and throws them back on the next pause | magnet badge |
| Medic | gun | every 25 (down to 8) drone kills bank a quarter heart; four heal a heart, else fill the heal bank; L5 a shimmer when both are full | medic cross |
| Frost Rounds | shot | hits slow the enemy 25% -> 50%; L5 a fully slowed small enemy freezes solid | ice bullets |
| Burn | shot | hits set enemies alight (damage over 2 s); L3 the fire spreads by touch, L5 on a kill | flame bullets |
| Gravity | shot | hits tug nearby small enemies in; L4 medium ones too, L5 a kill leaves a black hole that swallows shots | violet bullets, swirl |
| Time Shard | perk | lifting to pause fires 3-12 shots that hang in frozen time and fly on when you hold; L5 they fan | hourglass |
| Echo | perk | every 4th (down to 2nd) volley goes again from the ship's nose as a faint ghost; half damage at L1, full from L2, mods from L4 | echo chevrons |

| Fusion | Parts | Twist |
|---|---|---|
| Buzzsaw Halo | Orbit Blade + Ricochet | the blades fly out at enemies, bounce between them and come home |
| Glacier Pulse | Nova Pulse + Frost Rounds | the burst freezes small enemies solid; the next hit shatters them and the shards break shots |
| Storm Crown | Tesla Coil + Arc | chains to 6 |
| Cluster Swarm | Missile Pod + Split | each missile bursts into 4 seeking minis |
| Aegis | Shield Warden + Medic | every 8 blocked shots bank a quarter heart |
| Railgun | Lance + Pierce | a 0.45 s lock, a full-lane beam at 4x damage |
| Napalm Field | Mine Layer + Burn | mines leave a burning pool |
| Chrono Loop | Time Shard + Echo | what hung in frozen time comes back as two |

Card icons are ONE art set (`DroneTypes.IconPath`): a drone is its 1.5 sprite (`Resources/PickDrones/<key>_L1..L7`, the level shown by `DroneTypes.ArtLevel`), a fusion its evolution sprite (`PickDrones/<key>`), a module its square chip (`Resources/PickChips/<key>`, `<key>_locked` while undiscovered); `DronePicks/<key>` is only the stand-in for an art-less key. The ships' favourite upgrades are still not built.

**Every type looks its own** (`DroneLooks` + `DroneLookFx`, one row per `DroneType`; a new type adds its row with
`DroneLooks.Set`). The drone wears its card's ring colour (body tint, the notch arc, the card icon as its
badge), and its bullets are crisp pixel bolts with the colours baked in:

| Type | Bolt | Extra cue |
|---|---|---|
| Gunner | blue twin tracers | |
| Sweeper | lime crescent pellets | three-spark fan muzzle |
| Hunter | green dart | a lock-on reticle snaps onto its target |
| Twin | gold shells | |
| Pierce | long ice lance | exit cone + ring out of the far side of each enemy it passes |
| Split | lime crystal shard | shard burst on the hit |
| Ricochet | orange ball, dotted trail | ring flash at every wall bounce |
| Arc | violet zig-zag spark | the arc zaps (unchanged) |
| Rapid | red-hot streak | hot flicker muzzle |
| Big Shot | heavy orange slug, bigger with level | heavy muzzle puff, thump ring + chunks, a harder shove |
| Crit | orange star | a crit flies as a big gold star: white star flash, gold ring and sparks, a pixel CRIT tag |
| Overclock | violet double chevron | the squad and its sparks heat to orange as the ramp climbs, embers |
| Stardust Siphon | violet drop, gold heart | drone kills pour gold motes into the siphon drone |
| Lucky Star | green clover | green / gold sparkles where a 1 turned into a 3 |
| Deadeye | big gold dart | gold reticle; the first shot at a new target is the crit star |
| Hyperdrive | gold comet | white-hot bolts near the top of the ramp |

A Mastery (level 6) bolt is drawn x1.22 with a glowing trim, the drone's notches turn gold under a gold star
(5 of 5 notches; the strip shows 5 gold pips, the star and "M"). With the flag off none of this is used.


### Modules change how a drone looks, and every family has its own colour

`DroneModuleLooks` (an overlay on each drone, like the notch arc) draws a thin pixel detail for every module that changes what the drone's shots do:
FROST an icy rim + frost-blue core spark, BURN two flame vents + ember core spark, GRAVITY a dark dashed ring, ECHO two faint ghost copies trailing the
drone, PIERCE a needle barrel that grows with the level, TWIN a second barrel, SPLIT a forked tip, CRIT a twinkling gold glint, ARC a blue-white
flicker fleck, RICOCHET a teal bounce fleck. It reads `MaskOf(slot)` (the per-drone shot atoms + the drone's own type), shows the first 4 in priority
order (GRAVITY, FROST, BURN, ECHO, PIERCE, TWIN, SPLIT, CRIT, ARC, RICOCHET), each in its own place, one core spark only, no pink, alpha <= 0.92,
pooled renderers, no per-frame allocation. The parts are GENERATED pixel art (Assets/Art/Resources/ModuleParts, 64 px, packed at startup into one atlas so they batch; the code-drawn flecks are only a fallback when a sprite is missing). Echo reuses the drone\'s own drawing as its ghosts. `DroneLooks.FamilyColour` is the one palette: every family at least `MinFamilyDistance` (16) apart in
CIE-Lab (test: `DroneModuleLooksTest`); a fusion wears its main part's colour.

## The maxed-out level-up: three star dust cards

When the squad has nothing left to raise -- every armed drone and every module at `DroneTypes.MaxLevel` (never hardcoded), no open
slot a new type could take, no free socket a new module could take, no room for a recruit (`DronePickDeck.SquadMaxed`; a ready fusion is not a level and does not
count) -- the next level-up opens the PAUSED! popup with THREE star dust cards, 5 to 25 each, and the player takes ONE home
(`MaxedReward`, `DronePicks.IsDustPick`). Each card is its own roll, weighted toward the low amounts; 25 is the rarest.
ONE TABLE (`MaxedReward.Tiers`):

| Tier | Amounts | Weight | A card | Plate rarity |
|---|---|---|---|---|
| Common | 5-10 | 600 | 60.0% (10% each) | Common |
| Uncommon | 11-20 | 320 | 32.0% (3.2% each) | Rare |
| Rare | 21-24 | 68 | 6.8% (1.7% each) | Epic |
| Very rare | 25 | 12 | 1.2% | Legendary |

About one popup in 28 shows a 25. The dust is banked like any run dust (`score.AwardStarDust`: it counts in the run's
take-home, the DUST x2 booster applies, and Season 3's rules treat it as every kill's dust). No pause is spent, and the cards
cannot be rerolled (the button stays greyed with "NO REROLL WHEN MAXED OUT"). A loot box whose upgrade has nothing left to raise pays one such card for that upgrade (a five-upgrade legendary vault of a maxed squad pays five cards). A squad one level short of maxed gets an ordinary pick. Tests: `StarDustVarietyTest`.

## Elite chest and boss vault

`DroneChestPickup`, both in the Bastion vault art (`Resources/DronePicks/chest`, `vault`).

- **Elite chest**: a killed elite drops one `DronePickDeck.EliteChestChance` (17%) of the time.
- **Boss vault**: every destroyed boss drops one.
- **Upgrades only**: a chest or vault (every tier, queue on or off, Random Mode too) gives +1 levels of what the squad already
  has -- drones, evolutions, fusions, modules -- spread over different items (`DronePickDeck.GiftUpgrade`). Never a new
  drone, module or recruit: those come from level-ups. With nothing left to raise, an item is a star dust card.
- **One page**: all the items show together (in rows as the screen allows), a ready fusion or evolution is made on its own
  and shown with them, and one tap collects the lot. No card after card, no TAKE / SKIP.
- **Cards** (`BoxGifts`, one table; tier odds 70 / 22 / 6 / 2): elite chest 2 / 3 / 4 upgrades at 70 / 22 / 8%; boss vault
  3 / 4 / 5 / 6 at 70 / 22 / 6 / 2% (`VaultLine.Max` 6). The Shop boosts CHEST HAUL (50% more, cap 9, a second vault page) and RARE FINDS
  (rarer tiers, cards and items) change these for one run: docs/economy.md.

**The pull.** A box pops in where the enemy died (0.3 s), then flies to the ship by itself: accelerating, following it,
0.42 to 0.7 s from anywhere (`ChestMonster`). No catching needed; a touch opens it early. A pause holds it, a death removes
it, several open one after another. A level-up due at the same moment waits until the box is finished.

**Leaving the world.** The rewards open right after the opening, also on a planet's approach or with a portal open (the
popup freezes the approach). The level's gateway waits for an uncollected box (it is opened for the pilot after a grace) and
for its rewards, and opens once. A box or reward still waiting when the ship reaches the planet or portal is opened and
shown first (`LandingGate`). At the commit the board is emptied (`BoardSweep`): dust on screen rushes in and is credited,
dust a pour still held back is credited unbuilt, one-off rewards are collected as if caught, other pickups and the ship's mines, shots and
traps fade out.

**The opening** (`DroneChestOpening`): 1.6 s (chest) / 1.95 s (vault), just above the ship. Something inside knocks to get
out (uneven thumps from one table, 0.9 / 1.15 s; the sound is built from the same times), the box cracks and breaks into seven
jagged pieces of its own art. The world is held, and nothing of the pause screen shows: **PAUSED!, the dim and the cards come
only once the break is done**, in the same frame it ends. A finger that lifts (or lifts and settles back) lets it play out and
spends no pause; a quick tap (down and up) skips to the cards. A lift while the box is still flying is an ordinary pause.

**Text and buttons** follow the offer cards: themed cut-corner plates (`ThemedButton`) for every card and REROLL, the
HUD font in caps, bone titles with an ink stroke, palette colours only (rarity: bone, cyan, violet, gold).
`TagPaletteTest` keeps colour literals out of `Gameplay/Progression`.

## Achievements (in game only)

24 ids (`LevelUpAchievements`, in `AchievementCatalog.All`), of which 22 can be earned: **Mastered** and **Grand Master**
are retired (below). All 24 are in `AchievementCatalog.InGameOnly`: no
Play Games or Game Center row, no store id, never reported (`AchievementSync` and `AchievementIds` check `InStores`).
They are hidden, uncounted and unearnable while the flag is off (`AchievementCatalog.IsActive`). Rewards follow the
usual curve (`RewardFor`: 10-50 star dust by points). As with every achievement, a developer-mode or practice run
earns none. With the flag on by default (1.5.0) every player can earn them in a real run. The badges are
placeholders built from the drone-plan icons.

**Retired: Mastered (`lvl_mastery_first`) and Grand Master (`lvl_mastery_all`).** Mastery cards are never dealt (`PickKind.Mastery`), so
neither can be earned. `AchievementCatalog.IsRetired` / `LevelUpAchievements.Retired`: they are not active (so not counted, not
unlockable, never reported; the live total is 96 with the flag on, 74 with it off), and hidden from the Atlas Log list
unless the player already earned one. A player who did keeps the badge, sees it in the list (`IsListed`), can still collect its
dust once, and it is left out of the UNLOCKED counts, the section counters and the total. Save data is untouched and both ids stay
reserved (still in `Ids` and the catalogue) so they are never reused. The Mastery counter and hook are gone from
`LevelUpAchievements`; the per-type Mastery flags stay because the drone log still reads them for older profiles.
`AchievementTrackingTest.MasteryRetired` pins all of it.

| Id | Title | How | Tier | Reward |
|---|---|---|---|---|
| `lvl_run_5` | Warming Up | Reach run level 5 | Bronze | 10 |
| `lvl_run_10` | Double Digits | Reach run level 10 | Silver | 25 |
| `lvl_run_15` | Long Haul | Reach run level 15 | Platinum | 45 |
| `dust_pieces_500` | Dust Catcher | Catch 500 pieces of dropped star dust (lifetime) | Bronze | 10 |
| `dust_pieces_5000` | Dust Devil | Catch 5,000 pieces | Silver | 25 |
| `dust_pieces_50000` | Star Vacuum | Catch 50,000 pieces | Platinum | 50 |
| `lvl_streak` | Perfect Pitch | Catch 15 pieces in one unbroken streak (the tick's 14 steps) | Silver | 20 |
| `lvl_boss_sweep` | Clean Sweep | Catch every piece of a boss's burst | Gold | 35 |
| `lvl_chest_first` | Salvage Rights | Open an elite chest | Bronze | 10 |
| `lvl_chest_epic` | Purple Haul | Take an Epic card from an elite chest | Silver | 20 |
| `lvl_card_rare` | Blue Ribbon | Take a Rare card | Bronze | 10 |
| `lvl_card_epic` | Epic Find | Take an Epic card | Silver | 20 |
| `lvl_card_legendary` | Gold Standard | Take a Legendary card | Gold | 35 |
| `lvl_fusion_first` | Better Together | Evolve a drone with its module, or fuse two evolutions | Silver | 25 |
| `lvl_fusion_all` | Fusion Reactor | Make every evolution (lifetime; the 20 drone + module evolutions, not the 100 fusions) | Gold | 35 |
| `lvl_drone_l5` | Top of the Class | Level a drone to L5 | Silver | 20 |
| `lvl_squad_l5` | Dream Team | A full squad (at the run cap), every drone at L5 | Platinum | 45 |
| `lvl_mastery_first` | Mastered | RETIRED (Mastery cards are never dealt); kept for players who earned it | Gold | 30 |
| `lvl_mastery_all` | Grand Master | RETIRED (same); kept for players who earned it | Platinum | 50 |
| `lvl_recruit_full` | Full House | Recruit until the squad is at its cap | Gold | 30 |
| `lvl_reroll_10` | Second Opinion | Reroll 10 picks (lifetime) | Bronze | 10 |
| `lvl_banish_10` | Not In My Squad | Banish 10 upgrades (lifetime) | Bronze | 10 |
| `lvl_maxed_dust_first` | Overflow | Take a star dust card with a maxed squad | Silver | 25 |
| `lvl_maxed_dust_10` | Dust Dividend | Take 10 star dust cards with a maxed squad (lifetime) | Gold | 35 |

Tests: `DustLevelUpTest` (drop table, curve, odds, chest, squad rules, flow, economy sim, the board and the cards on
every device; `PAUSE_DUSTLEVEL_STILLS=<dir>` writes stills).

## Loot boxes and the PAUSED! popup

Every pick (level-up, and the cards a box used to deal) opens as a free pause: the run freezes, **PAUSED!** stamps in (the pause slam,
a screen kick, one sound), the cards deal as reels, one tap skips the reveal, and after the pick **HOLD TO FLY** waits for the finger
(the world stays frozen until the press, however many pauses are left; no pick ever spends one).

Elite chests and boss vaults **give upgrades** (`DroneChestPickup.BoxesGift`, on by default): when the box has broken open, PAUSED!
slams and EVERY item is on ONE page (`DroneVaultLineView`, `DronePicks.IsVault`), elite chest and boss vault alike. The items are rolled
as the opening ends (each sees the last) and applied at once: +1 levels of what the squad already has, spread over different items, never
a new drone, module or recruit; star dust only when nothing is left to raise. A ready fusion or evolution is made on its own and shown on
the same page. The tiles stand in rows as the screen allows: each flies out of the opening and lands with a pop, a rarity burst, a shine
sweep and a level tag that counts up (LV 3, then LV 3>4); a fusion shows EVOLVED! and a callout (EVOLVED: NAME!); then a final burst of
confetti mixed with star dust pieces that grows with the reward (`VaultLine.Fx`, one table: items, rarities, a fusion and the box tier
give points, the points pick the row). About 2 to 3 s (`VaultLine.Length`); a tap skips to the end, a tap (or 1.1 s) after it flies every
item into its drone, then HOLD TO FLY. No TAKE / SKIP, no choosing.

The counts are under **Elite chest and boss vault** above (`BoxGifts`).
`DronePicks.FortuneMax` / `FortunePips` is the hook for the Fortune meter (pips draw under the stamp when it is above 0).

## The start of the run: one armed drone

Every run starts with ONE armed drone: the ship's own signature drone (`DroneStarters`) at L1, and no popup. Extra berths (3 for every ship, 4 / 5 after a limit break's drone steps) stay empty until level-up picks arm them. Full flow, the rebalance numbers and the L1 -> L7 ladder: [three-drone-start.md](three-drone-start.md).
