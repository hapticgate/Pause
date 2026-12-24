# Enemy health bars, the HP curve and the pause attack

Flags (FeatureFlags, 1.5.0 group, both PULL, both OFF by default; developer mode can switch them in the Feature Flags page):

- `enemy_hp_bars` (stage A): enemies, elites and bosses wear a thin health bar instead of orbiting hearts (the player keeps hearts). 100 HP per legacy heart (a quarter = 25 HP). Damage is exact: a 15 HP tick is 15 HP, the fraction is carried by the target. Damage numbers and the pause attack rules below apply. Off = exactly master.
- `enemy_hp_curve` (stage B, needs stage A): spawn HP follows the curve and replaces the loop heart multiplier and the power shell.

## Spawn HP (EnemyHp; w = worlds cleared this run, p = current world progress 0..1, q = combat power 0..1 at spawn)

| Target | HP |
|---|---|
| Ordinary | 100 x hearts(def) x Growth(w,p) x (1 + 0.25 q); hearts(def) is 2 (3 veteran, 4 armoured); Growth is the product of the EnemyHp.WorldStep table (1.10, 1.12, 1.15, 1.17, 1.18, 1.18, 1.18; repeats each loop) |
| Elite | 100 x MaxHearts x (1 + min(0.50, 0.06 w + 0.10 q)) |
| Boss | 100 x HeartsForWorld x (1 + 0.15 q) x BossConfig.BossHealthScale (4: user Dec 22 2026 bosses 2x health, Dec 24 2026 another 100 %; implemented as hits counting a quarter against the same hearts, the bar and the pause attack's 8 % read the scaled max; tune per world in `BossConfig.WorldHealthScale`, measure with `-executeMethod BossFightTimeTest.Report`) |

The base hearts stay the red bar (elite phases and boss phases read it); everything above is armour (blue up to the base, then crystal), shown as the bar's fill colour.

## The pause attack (PauseAttackTuning, one tunable place; active with `enemy_hp_bars`)

- Ordinary enemies: always die (the blink's damage is at least the enemy's max HP, any world or loop).
- Elites: 30 % of the elite's max HP per hit (its blink guard still stops a second hit in the same jump).
- Bosses: 8 % of max HP per hit. Boss i-frames stay 0.
- Pilot: invulnerable 0.25 s after the jump, counted in unscaled time of running frames (the frozen pause does not spend it), with a faint ship flicker (PlayerInvuln.PauseSafeAlpha).

Ultimates keep their rules (-25 % on bosses via ShipAttackHits.BossScale) and are unchanged.

## Bars (EnemyHpBar)

Two sprite renderers (back + fill) on one shared sprite from one shared pool (24 at most), drawn only when the owner is hit, parented to the owner while shown. Ordinary enemies show a bar once damaged; elites always. Fill = world cue colour (pink only in Space), blue then pale crystal while that armour layer is outermost. No outlines.

The boss has its own bar (`BossSectionBar`): three sections, each a third of the whole health (armour included), drained right to left, each in its world's HUD board frame, hung under the HUD's top elements (the boss rests lower to leave it room). The current section is bright, the waiting ones dimmed; an emptied one breaks (flash, pieces, the boss's impact burst, `gate_crack`) and stays as a cracked dark socket. Same colour rule as above. Attack phases are unchanged: they follow the red hearts in thirds (or the clock), so with 13 or more hearts the heart-driven change lands within one heart after a section breaks on an unarmoured boss.

## Damage numbers (DamageNumbers)

Only critical hits, evolution hits and elite / boss kills (pooled score-board popups). Options switch DAMAGE NUMBERS, default on.

## Tuning for L1-L7 drones (table-driven)

Players now level drones and modules L1 to L7 (big jumps at L4 and L7), start with 3 drones (4 and 5 with Limit Break) and open 1-6 upgrades per box, so they out-scale a flat 1.12 per world faster mid-run. The curve therefore uses the WorldStep table (steeper in the middle worlds) and a 25 % power bonus. Retune by editing EnemyHp.WorldStep / OrdinaryPowerBonus only.

Assumed player DPS (design target: an ordinary enemy lasts about 2 s of squad focus, an elite about 25 s, a boss 60-80 s; the squad's landed DPS therefore has to grow roughly as the ordinary column / 2). Boss column is base hearts only (the q bonus adds up to 15 %).

| Loop | World | w | Ordinary HP (q 0 / q 1) | Elite 5-heart (q 0 / 1) | Boss (13 + world) | Assumed squad DPS to kill an ordinary in ~2 s |
|---|---|---|---|---|---|---|
| 1 | Space | 0 | 200 / 400 | 500 / 600 | 1300 | 100-200 HP/s |
| 1 | Frost | 1 | 220 / 440 | 530 / 630 | 1400 | 110-220 HP/s |
| 1 | Verdant | 2 | 246 / 492 | 560 / 660 | 1500 | 123-246 HP/s |
| 1 | Ember | 3 | 283 / 566 | 590 / 690 | 1600 | 142-283 HP/s |
| 1 | Tide | 4 | 332 / 664 | 620 / 720 | 1700 | 166-332 HP/s |
| 1 | Storm | 5 | 391 / 782 | 650 / 750 | 1800 | 196-391 HP/s |
| 1 | Desert | 6 | 462 / 924 | 680 / 750 | 1900 | 231-462 HP/s |
| 2 | Space | 7 | 545 / 1090 | 710 / 750 | 2000 | 273-545 HP/s |
| 2 | Frost | 8 | 599 / 1198 | 740 / 750 | 2100 | 300-599 HP/s |
| 2 | Verdant | 9 | 671 / 1342 | 750 / 750 | 2200 | 336-671 HP/s |
| 2 | Ember | 10 | 772 / 1544 | 750 / 750 | 2300 | 386-772 HP/s |
| 2 | Tide | 11 | 903 / 1806 | 750 / 750 | 2400 | 452-903 HP/s |
| 2 | Storm | 12 | 1065 / 2130 | 750 / 750 | 2500 | 533-1065 HP/s |
| 2 | Desert | 13 | 1257 / 2514 | 750 / 750 | 2600 | 629-1257 HP/s |
| 3 | Space | 14 | 1484 / 2968 | 750 / 750 | 2700 | 742-1484 HP/s |
| 3 | Frost | 15 | 1632 / 3264 | 750 / 750 | 2800 | 816-1632 HP/s |
| 3 | Verdant | 16 | 1828 / 3656 | 750 / 750 | 2900 | 914-1828 HP/s |
| 3 | Ember | 17 | 2102 / 4204 | 750 / 750 | 3000 | 1051-2102 HP/s |
| 3 | Tide | 18 | 2459 / 4918 | 750 / 750 | 3100 | 1230-2459 HP/s |
| 3 | Storm | 19 | 2902 / 5804 | 750 / 750 | 3200 | 1451-2902 HP/s |
| 3 | Desert | 20 | 3424 / 6848 | 750 / 750 | 3300 | 1712-3424 HP/s |
| 4 | Space | 21 | 4041 / 8082 | 750 / 750 | 3400 | 2021-4041 HP/s |
| 4 | Frost | 22 | 4445 / 8890 | 750 / 750 | 3500 | 2223-4445 HP/s |
| 4 | Verdant | 23 | 4978 / 9956 | 750 / 750 | 3600 | 2489-4978 HP/s |
| 4 | Ember | 24 | 5725 / 11450 | 750 / 750 | 3700 | 2863-5725 HP/s |
| 4 | Tide | 25 | 6698 / 13396 | 750 / 750 | 3800 | 3349-6698 HP/s |
| 4 | Storm | 26 | 7904 / 15808 | 750 / 750 | 3900 | 3952-7904 HP/s |
| 4 | Desert | 27 | 9326 / 18652 | 750 / 750 | 4000 | 4663-9326 HP/s |

Playtest the first world on its own first; if players are ahead of the DPS column, raise WorldStep for those worlds.
