# Enemy health bars, the HP curve and the pause attack

Flags (FeatureFlags, 1.5.0 group, both PULL, both OFF by default; developer mode can switch them in the Feature Flags page):

- `enemy_hp_bars` (stage A): enemies, elites and bosses wear a thin health bar instead of orbiting hearts (the player keeps hearts). 100 HP per legacy heart (a quarter = 25 HP). Damage is exact: a 15 HP tick is 15 HP, the fraction is carried by the target. Damage numbers and the pause attack rules below apply. Off = exactly master.
- `enemy_hp_curve` (stage B, needs stage A): spawn HP follows the curve and replaces the loop heart multiplier and the power shell.

## Spawn HP (EnemyHp; w = worlds cleared this run, p = current world progress 0..1, q = combat power 0..1 at spawn)

| Target | HP |
|---|---|
| Ordinary | 100 x hearts(def) x 1.12^(w+p) x (1 + 0.15 q); hearts(def) is 2 (3 veteran, 4 armoured) |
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
