# World attacks audit (what every hostile attack is today)

Read-only audit, written before the themed-attack redesign. Companion docs:
`world-attacks-design.md` (the themed attack for each enemy), `world-attacks-art.md` (art list),
`world-attacks-codex-prompts.md` (Codex prompts), `world-attacks-implementation-plan.md` (how to build it).

User requirement (verbatim): "the attack patterns for each world should match the enemies there, for example,
frost world there will be ice attacks and blasts etc, for fire world fire attacks, flame throwers, fire lasers etc,
for water world, surf wave attacks, water guns, thunder etc... for space, laser neon attacks etc. does that make
sense, not all enemies should be doing same attacks as first world; if you need animations have codex make it, else
do it yourself; and for forest world (he wrote 'frost' by mistake: Verdant) have vine attacks, leaf attacks, tree
trunks etc. ... and update skill to remember that for next worlds we create".

Method: read `EnemyBehaviours.cs`, `EnemyBrain.cs` (`EnemyVolley`), `RailMineLaser.cs`, `EliteShots.cs`,
`EliteAttacks.cs`, `EliteArt.cs` (`EliteFxArt`), `HostileShotPalette.cs`, `ShotOutline.cs`, `HostileShots.cs`,
`BossCatalog.cs`, `BossProjectiles.cs`, `BossArt.cs`, `BossAttackFx.cs`, the 15 elite def JSONs, and opened the four
boss shot atlases and `boss_attack_fx.png`.

## 1. Headline findings

1. **Every roster and elite shot, in every world, is the same four procedural sprites.** `EliteShot.Launch` picks
   `EliteFxArt.Bolt` (a 10x20 dart), `Shard` (a 12x16 arrowhead), `Shell` (a 14x24 dart with fletching), `Slag` (a 19 px
   burr), `Orb` (a 21 px burr), `Slab`, and the `Glob` is the same burr again (pool = a 24x14 puddle). The per-world colours in
   `EnemyBehaviours.ShotColor` (Frost cyan, Verdant lime, Ember amber) are collapsed by `HostileShotPalette.Body`
   (hue forced into 312-326), so a Frost Icicle's bolt, a Verdant Hornet's stinger and an Ember Scorch's bolt are the
   same pink dart. Only Space looks "right" (neon pink on indigo), and only because the dart *is* a neon bolt.
2. **Bosses are the only themed shots, and only in their painted art.** `<World>_shots.png` (1024x128, 8 cells of 128:
   bolt 0-1, shard 2-3, telegraph 4, beam 5-6, charge 7) is painted in the world's material (Frost: ice crystals in
   cyan with a bronze cap; Ember: fire spikes and shards; Verdant: lime thorn darts and spiky spore balls; Space: pink
   neon lozenges and hearts). In game each gets a pink rim (`BossArt.ShotRim`, tinted `HostileShotPalette.Trace(Body(boss.flash))`).
   Their beams are pink bands in Space/Frost/Ember, but **lime in Verdant** (cells 5-6 of `Verdant_shots.png`); only the
   `HostileGlow` sheath is pink there. The motion is still four generic kinds: `Aimed`, `Fan`, `Lob`, `Beam`.
3. **No hostile attack has a sound.** There is no shot, beam, telegraph or impact audio under `Scripts/Gameplay/Elites`,
   `Scripts/Bosses` (apart from `BossWarningAudio`, the WARNING stinger) or `Scripts/Gameplay/Enemies`. Death sounds exist
   (`EnemyDeathAudio`); attack sounds are a whole missing layer.
4. **Behaviour primitives are already varied** (aimed, fan, ring, lob pool, laser, lunge, curtain, sling, slab, orb), so
   the work is mostly *skin + motion + FX*, with only five genuinely new hazard shapes (cone/column, sweeping band, expanding
   ring, lane strike, lashing arc).
5. **18 roster enemies shoot** (Space 5, Frost 5, Verdant 3, Ember 5; one of them, Bile Mite, only 2 in 5) and **6 more
   attack with the body** (`Lunge`: Needle, Steel Claw, Flake, Wasp, Mantis, Cinder). The four mines fire the *same* laser.
   Rocks (14), chasers (4) and three aliens (Cryo Jelly, Snap Sprout, Ember Imp) never attack; Gnat has no attack either.
6. **The Tide stand-in has no attacks of its own**: `EnemyRoster.For` clamps world 4 to Ember's cast, `BossCatalog.ForWorld`
   clamps to Ember's boss, there are no Tide elites. Its attack set is *designed* here, not audited.

## 2. The rules every attack already obeys (must survive the redesign)

| Rule | Where | Value |
| --- | --- | --- |
| Hostile hue family | `HostileShotPalette.HueMin/HueMax` | 312-326 deg, sat .62-.8 (body), core = body 75% to white, trace (outline light ring) = body 30% to white |
| Never the player's red | `HostileGlow.IsPlayerRed` (hue past 332 to 15) | `EnemyBehaviourTest`, `AtomClarityTest` |
| Pickup hues kept clear | cyan 178, green 82, violet 259, amber 37, red ~7 | `AtomClarityTest`: `MinHueGap` plus `MinShotCues` of 5 cues (hue, softness, size, silhouette, hostile-edge) for roster/elite shots; `MinBossCues` for painted boss shots |
| Outline | `ShotOutline.For(sprite, size, bold)`; bold two-ring keyline (`BoldKey` 2,2,8 near-black + `BoldTrace`) on bright worlds (`BackdropCatalog.CurrentIsBright`, `Spec.Bright`) | `HostileProjectileTest`, `ReadabilitySweep` (3:1 WCAG stand-out) |
| Danger flicker | `HostileShotPalette.FlickerHot`, 5 Hz hard on/off core | every `EliteShot` |
| Telegraph floor | `EnemyBrain.TellFloorSeconds` .45 s; aim locked at windup, `aimCone` limited, no lead | `EnemyBehaviourTest` |
| Fire only when fair | `MinFireAbove` 1.6 u above the pilot, `MinFireDistance` 1.8 u away, in view | `EnemyBrain` |
| Budget | `EnemyThreat.MaxEnemyShots` 12 roster shots alive, `VolleyGap` .4 s between two enemies' windups, `ShotWeight` .5 per live shot in the spawner ceiling, `EnemyDensity.MaxPilotLoad` | `EnemyDensityTest` |
| Shot vs shot | `HostileShots` masses Light 1 / Heavy 2 / Fixed 3, `VolleyGap` .6 s (same volley never clashes); lasers burn crossing shots; player weapons shoot light and heavy shots down; pools are fixed | `HostileProjectileTest` |
| Friendly fire | `FriendlyFire.HostileHit` on every hazard except the shooter | `HostileFireTest` |
| Pause | timers only advance through `Step(dt)` on running frames | all |

## 3. Shot sprite and hitbox reference (what a "kind" means today)

`EliteShot.Launch` (file `Gameplay/Elites/EliteShots.cs`): drawn height = `shotSize`; hit radius = `shotSize` x factor.

| `EliteShots.Kind` | Sprite (`EliteFxArt`) | Hit radius factor | Life | Mass | Special |
| --- | --- | --- | --- | --- | --- |
| Bolt | `Bolt` 10x20 dart | .30 | 4 s | Light | |
| Shard | `Shard` 12x16 arrowhead | .32 | 4 s | Light | can bounce (`def.shotBounces`) |
| Slag | `Slag` 19 px burr | .42 | 7 s | Heavy | sinks with the board, wobbles, `ride` 0 |
| Shell | `Shell` 14x24 finned dart | .36 | 4 s | Heavy | pierces 2 hazards |
| Glob | `Slag` burr, then `Pool` puddle | .40 | `lobSeconds` + `poolSeconds` | Fixed (pool) | `Lob()`: arc to a marked spot (`mark` ring), harmless and untouchable in the air, lands as a pool that rides the board |
| Slab | `Slab` (ice block; Frost only) | .42 | 12 s | Fixed | glides to a spot, drifts, bounces off rails, soaks `hazardArmour` hits |
| Orb | `Orb` burr + `Ring` fuse mark | .40 | 6 s | Heavy | `Fuse()`: bursts into `hazardCount` shards; shot down first it just pops |
| (any) Sling | | | | | `Sling(bend, to, seconds)`: curves through a ringed well, deadly all the way |

Roster-shot-only differences (`AsRosterShot`): never hurts its shooter, may ride the board (`ride`), pilots' shots fly in
world space at `EnemyVolley.PilotShotSpeed` 1.25 x `EnemyBrain.ViewScale`.
