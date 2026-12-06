# Orbit slingshot / planet skip (1.3.0)

The gateway at the end of every level waits for ever and PORTAL DANGER climbs while it does
(`PortalPressure`, docs/speed-and-loops.md section 3). From 1.3.0 that wait has an end the pilot can earn:
**survive PORTAL DANGER 10** and the waiting planet's gravity swings the ship round itself and slings it
**past** that planet, out into space and into the **orbit of the next one** on the roster, whose planetfall then takes
the ship down. It is how a player skips a planet.

Code: `Worlds/PlanetSkip.cs` (rules, saved state), `Worlds/OrbitSling.cs` (the transition and its timeline),
`WorldManager.SlingAdvance` (the world change), `LoopRules.SlingCompletesLoop`. Tests: `PlanetSkipTest`.

## Trigger

`WorldManager.Tick`, with the gateway open: `PortalPressure.DangersSurvived >= PlanetSkip.SlingDanger` (10). That is
the moment DANGER 10 has been lived out (DANGER 11 would begin) -- the same moment Hot Escape (`escape_danger_10`)
unlocks. Not during a committed planetfall descent (the pilot already chose to land), not when dead.
`PlanetSkip.Enabled = false` turns the feature off (the pressure goes on for ever, as before).

## Where a sling lands (the roster, `WorldManager.Worlds`)

| Leaving | Gateway leads to | Slung into | Note |
|---|---|---|---|
| Space | Frost | Verdant | Frost skipped |
| Frost | Verdant | Ember | |
| Verdant | Ember | Tide | |
| Ember | Tide | Storm | |
| Tide | Storm | Desert | |
| Storm | Desert (the final world) | Space | Desert skipped; round the end of the chain |
| Desert | Space (the portal round, the loop) | Frost | Space skipped; round the end of the chain |

`PlanetSkip.SlingFrom(w) = NextOnRoster(NextOnRoster(w))`, with `NextOnRoster(last) = Space` (`WorldManager.LoopWorld`).

## What a skip is

* **The world left** (its boss is behind the pilot) is cleared as on any way out: its world bonus
  (`RunScore.OnWorldCleared`), Hold Your Breath, the danger levels already paid.
* **The skipped world** is not visited: no boss, no world bonus, no world count, no "reached" achievement,
  no Codex discovery. If it was never reached before, it is **marked skipped** and stays **locked**: not a START WORLD
  choice (`PlayerStartWorld.Startable`, `Selected` and `Step` pass over it), not a Codex world entry, not granted by
  `AchievementMigration.Reevaluate` after a cloud restore.
* **The world slung into** is arrived at like any arrival (booked at the sling's switch): highestWorld rises, its
  achievement, its Codex entry, speed reset to the start speed, a fresh level -- which begins once its planetfall has
  taken the ship down (below).
* So skipping only changes the **order** worlds unlock in: the skipped world unlocks the first time it is really
  reached (a later normal flight, or the next loop) -- `WorldManager.CurrentIndex` clears the mark (`PlanetSkip.Reached`).

## The last world, the end of the chain, loops

* A sling from **Storm** passes over **Desert**, the final world, to **Space**; a sling from **Desert** passes over
  **Space** (its portal round) to **Frost**. Both go round the end of the chain like the final portal does: every
  boss comes back (`BossEncounter.ForgetDone`).
* **Loops** (`LoopRules.SlingCompletesLoop`): a loop completes when the sling **passes over or arrives on** the world
  the run began on. A run that began in Space and is slung from Desert to Frost has gone all the way round (LOOP 2);
  so has a run that began in Frost and lands on Frost. Skipping the start world can neither dodge the loop count nor
  the next loop's difficulty. A sling that does neither stays on the same loop with its scaling.
* Space is never marked skipped (it is always reached: every run can start there).

## First skip ever

Once per account: **100 star dust** (`PlanetSkip.FirstSkipDust`, granted straight into the balance through
`StarDustLedger.Grant`, with a "FIRST SLINGSHOT +100 STAR DUST" toast) and the **Slingshot** achievement
(`skip_slingshot`, World group / JOURNEY, Gold: its Codex claim pays the usual 25 on top). Only in a run that counts
(`Achievements.Real`: not the tutorial, not developer mode) and a ranked one (not a premium-ship run, as Hot Escape):
otherwise the skip still happens and the reward waits for a run that counts.

## Saved state and cloud merge

| PlayerPrefs key | Snapshot field | Meaning | Merge |
|---|---|---|---|
| `planetSkipSkipped` | `skippedWorlds` | bit mask: worlds slung past while never reached | OR |
| `planetSkipReached` | `reachedWorlds` | bit mask: worlds reached (Capture adds every world <= highestWorld not marked skipped) | OR |
| `planetSkipRewarded` | `skipRewarded` | the first-skip reward was paid | OR; never cleared by Apply |
| `planetSkipCount` | `planetSkips` | lifetime skips | max |

A world is skipped (locked) while its skipped bit is set and its reached bit is not, so a device that reached Frost
normally (even before 1.3.0, through the Capture rule) unlocks it on a device that skipped it. The currency merge adds
`FirstSkipDust` when only the side whose balance lost the merge was paid (`ProgressMerge.SkipRewardMissing`): the
merged flag is set, so a later merge or skip never pays it again, and the reward is never lost to a newer balance.
Two devices that both paid it offline keep the newer balance (one payment). Older blobs parse with all four empty.

## The transition (`OrbitSling`, `OrbitSlingTimeline`)

Procedural, pixel-crisp (point-filtered 1-px and ring sprites, positions snapped to a 1/32 u grid), plus the portal
arrival's own vortex; no new art.

| s | Beat |
|---|---|
| 0.00 | CAPTURE: "SLINGSHOT" banner, the board bursts (`Planetfall.ClearBoard`), the pressure and its chip stop, the gateway's collider goes off. Pixel gravity rings contract round the planet (portal) |
| 0.00-1.55 | SWING: the ship is drawn onto an orbit round the gateway and whips round it (angle ~ t^2, one turn and more, lined up to release heading straight up on the side facing the middle), stretched with speed, an afterimage trail in the planet's cue colour, stars streaking up to x5, camera hum |
| 1.55 | FLING: released on the tangent straight up and out of the view; speed lines rush down |
| 1.80-2.05 | FLASH builds to full white |
| 2.05 | SWITCH under full cover: the gateway goes, `SlingAdvance` books the world change, and the ship is **out in space**: the sky, rails, palette and music are (or become) **Space's**, never the planet's surface. The ship is back at its start and the world slung into comes on station from the top of the view: its planetfall's approach (`Planetfall.SpawnOrbit`, "LAND ON ...") |
| 2.50 | the flash has cleared; the pilot flies in the new world's orbit |
| 6.55 | the planet is ON STATION and waits (`Planetfall.OrbitWaiting`): no PORTAL DANGER, no gateway (so no second sling), nothing spawns, presses are free, the run (score, level clock) has not begun -- it is the run-start entry's planetfall with its approach played first |
| <= 9.05 | the pilot flies into it, or after `Planetfall.OrbitHoldSeconds` (2.5 s) on station its gravity takes the ship: the usual descent (7 s, mid-run pace) |
| +3.6 | under the descent's clouds Space's sky becomes the planet's (`WorldManager.ShowEntryWorld`; the arrival's banner, "LOOP n" included, after the clouds) |
| +7.0 | the descent hands the ship back over the new world's level; its level clock starts |

A sling **into Space** (from Storm) has no planet to wait for: at the switch the **portal arrival** opens at the ship's
start and the ship comes out of it into Space's level (Space's sky throughout). So does a sling whose planet can't be
drawn (its art missing, planetfalls off), which shows the world at once.

**Why the backdrop used to cut to the planet:** the sling ended with the portal arrival's path (`Arrive` applied the
destination's painter, music and backdrop at the switch, and the sling even staged the destination's backdrop under its
swing), so the ship landed straight on the planet's surface. Now `Arrive` takes the world to show (Space's for an orbit
end) and the sling stages that (`OrbitSling.ShownAfter`); only the planetfall's clouds switch to the planet, exactly as
a run that starts on a planet (`WorldManager.Start`, `WorldEntry`).

While it swings the ship is held and shielded, presses are free, nothing spawns, the weapon charge is frozen
(`WorldTransition.InProgress`), and `WorldManager.Advance` refuses (the gateway can't be entered mid-sling).

## Store setup (owner, not done by code)

`skip_slingshot` "Slingshot" -- "Outlast portal danger 10 and get slung past a planet." -- **5 points**, standard
(not incremental), Revealed (not hidden), not repeatable. To stay at the 1000-point cap, **`score_1m` drops 35 -> 30**
(it is not yet created in either store, so nothing live changes). See docs/achievements-store-setup.md.
