# Enemy health bars, the HP curve and the pause attack

Flags (FeatureFlags, 1.5.0 group, both PULL, both OFF by default; developer mode can switch them in the Feature Flags page):

- `enemy_hp_bars` (stage A): enemies, elites and bosses wear a thin health bar instead of orbiting hearts (the player keeps hearts). 100 HP per legacy heart (a quarter = 25 HP). Damage is exact: a 15 HP tick is 15 HP, the fraction is carried by the target. Damage numbers and the pause attack rules below apply. Off = exactly master.
- `enemy_hp_curve` (stage B, needs stage A): spawn HP follows the curve and replaces the loop heart multiplier and the power shell.

## Spawn HP (EnemyHp; w = worlds cleared this run, p = current world progress 0..1, q = combat power 0..1 at spawn)

| Target | HP |
|---|---|
| Ordinary | 100 x hearts(def) x Growth(w,p) x (1 + 0.25 q); hearts(def) is 2 (3 veteran, 4 armoured); Growth is the product of the EnemyHp.WorldStep table (1.10, 1.12, 1.15, 1.17, 1.18, 1.18, 1.18; repeats each loop) |
| Elite | 100 x MaxHearts x (1 + min(0.50, 0.06 w + 0.10 q)) |
| Boss | 100 x HeartsForWorld x (1 + 0.15 q) |

The base hearts stay the red bar (elite phases and boss phases read it); everything above is armour (blue up to the base, then crystal), shown as the bar's fill colour.

## The pause attack (PauseAttackTuning, one tunable place; active with `enemy_hp_bars`)

- Ordinary enemies: always die (the blink's damage is at least the enemy's max HP, any world or loop).
- Elites: 30 % of the elite's max HP per hit (its blink guard still stops a second hit in the same jump).
- Bosses: 8 % of max HP per hit. Boss i-frames stay 0.
- Pilot: invulnerable 0.25 s after the jump, counted in unscaled time of running frames (the frozen pause does not spend it), with a faint ship flicker (PlayerInvuln.PauseSafeAlpha).

Ultimates keep their rules (-25 % on bosses via ShipAttackHits.BossScale) and are unchanged.

## Bars (EnemyHpBar)

Two sprite renderers (back + fill) on one shared sprite from one shared pool (24 at most), drawn only when the owner is hit, parented to the owner while shown. Ordinary enemies show a bar once damaged; elites and the boss always. Fill = world cue colour (pink only in Space), blue then pale crystal while that armour layer is outermost. No outlines.

## Damage numbers (DamageNumbers)

Only critical hits, evolution hits and elite / boss kills (pooled score-board popups). Options switch DAMAGE NUMBERS, default on.

## Tuning for L1-L7 drones (table-driven)

Players now level drones and modules L1 to L7 (big jumps at L4 and L7), start with 3 drones (4 and 5 with Limit Break) and open 1-6 upgrades per box, so they out-scale a flat 1.12 per world faster mid-run. The curve therefore uses the WorldStep table (steeper in the middle worlds) and a 25 % power bonus. Retune by editing EnemyHp.WorldStep / OrdinaryPowerBonus only.

Assumed player DPS (design target: an ordinary enemy lasts about 2 s of squad focus, an elite about 25 s, a boss 60-80 s; the squad's landed DPS therefore has to grow roughly as the ordinary column / 2). Boss column is base hearts only (the q bonus adds up to 15 %).

| Loop | World | w | Ordinary HP (q 0 / q 1) | Elite 5-heart (q 0 / 1) | Boss (13 + world) | Assumed squad DPS to kill an ordinary in ~2 s |
|---|---|---|---|---|---|---|
| 1 | Space | 0 | 200 / 250 | 500 / 550 | 1300 | 100-125 HP/s |
| 1 | Frost | 1 | 220 / 275 | 530 / 580 | 1400 | 110-138 HP/s |
| 1 | Verdant | 2 | 246 / 308 | 560 / 610 | 1500 | 123-154 HP/s |
| 1 | Ember | 3 | 283 / 354 | 590 / 640 | 1600 | 142-177 HP/s |
| 1 | Tide | 4 | 332 / 414 | 620 / 670 | 1700 | 166-207 HP/s |
| 1 | Storm | 5 | 391 / 489 | 650 / 700 | 1800 | 196-245 HP/s |
| 1 | Desert | 6 | 462 / 577 | 680 / 730 | 1900 | 231-289 HP/s |
| 2 | Space | 7 | 545 / 681 | 710 / 750 | 2000 | 272-340 HP/s |
| 2 | Frost | 8 | 599 / 749 | 740 / 750 | 2100 | 300-374 HP/s |
| 2 | Verdant | 9 | 671 / 839 | 750 / 750 | 2200 | 336-419 HP/s |
| 2 | Ember | 10 | 772 / 965 | 750 / 750 | 2300 | 386-482 HP/s |
| 2 | Tide | 11 | 903 / 1129 | 750 / 750 | 2400 | 451-564 HP/s |
| 2 | Storm | 12 | 1065 / 1332 | 750 / 750 | 2500 | 533-666 HP/s |
| 2 | Desert | 13 | 1257 / 1572 | 750 / 750 | 2600 | 629-786 HP/s |
| 3 | Space | 14 | 1484 / 1854 | 750 / 750 | 2700 | 742-927 HP/s |
| 3 | Frost | 15 | 1632 / 2040 | 750 / 750 | 2800 | 816-1020 HP/s |
| 3 | Verdant | 16 | 1828 / 2285 | 750 / 750 | 2900 | 914-1142 HP/s |
| 3 | Ember | 17 | 2102 / 2627 | 750 / 750 | 3000 | 1051-1314 HP/s |
| 3 | Tide | 18 | 2459 / 3074 | 750 / 750 | 3100 | 1230-1537 HP/s |
| 3 | Storm | 19 | 2902 / 3627 | 750 / 750 | 3200 | 1451-1814 HP/s |
| 3 | Desert | 20 | 3424 / 4280 | 750 / 750 | 3300 | 1712-2140 HP/s |
| 4 | Space | 21 | 4041 / 5051 | 750 / 750 | 3400 | 2020-2525 HP/s |
| 4 | Frost | 22 | 4445 / 5556 | 750 / 750 | 3500 | 2222-2778 HP/s |
| 4 | Verdant | 23 | 4978 / 6223 | 750 / 750 | 3600 | 2489-3111 HP/s |
| 4 | Ember | 24 | 5725 / 7156 | 750 / 750 | 3700 | 2862-3578 HP/s |
| 4 | Tide | 25 | 6698 / 8373 | 750 / 750 | 3800 | 3349-4186 HP/s |
| 4 | Storm | 26 | 7904 / 9880 | 750 / 750 | 3900 | 3952-4940 HP/s |
| 4 | Desert | 27 | 9326 / 11658 | 750 / 750 | 4000 | 4663-5829 HP/s |

Playtest the first world on its own first; if players are ahead of the DPS column, raise WorldStep for those worlds.
