# Comet Dive (Neon Comet's ultimate, 2026-12-08)

Replaces COMET STREAK. User: the first ship's attack "is very much like the drone attack and folks are getting confused if
they are firing the ultimate". The streaks were small straight bolts up the screen, the same read as a drone's straight
shot.

Code: `CometDive` (tuning and art), `ShipAttackRunner.Step` (`ShipAttack.CometDive`), `AttackProjectile.SetDive`.

| | COMET STREAK (before) | COMET DIVE |
|---|---|---|
| Look | the ship's small comet loop strip, 0.8 units | a huge blazing comet (PixelLab, `Resources/Weapons/CometDive.png`, three drawings cycled on 2s), 2.1 units head to tail |
| Path | straight up its lane | leaves the nose 12 degrees out to its side, swings into its lane at 70 degrees/s |
| Speed | 13 | dives: 0.6 x 13, accelerating to 1.25 x 13 |
| Ordinary enemies | stops at the first (signature: comets 3+ pierce 1 at level 2, all at level 4) | crashes through 2, then stops on the next (the signature adds 1 on top, same levels) |
| Trail | none | a burning trail of ember puffs, crimson and orange |
| End | small burst | a crash burst twice the size |
| Launch | | a small camera kick as the first comet leaves (not with reduce motion) |
| Boss / elite | stops, delivers 1 / shots | unchanged |

Upgrades read `+1 COMET` (were `+1 STREAK`). The pierce change is the only balance change: the starter clears a line of
ordinary enemies; boss damage and cooldowns are as before. Test: `SignatureUpgradesG1Test.CometPiercesAtLevelFour`.

Art source: `Pause/Assets/Art/Weapons~/comet-dive/` (`gen_comet.py`, the three picked drawings, `build.py`).
