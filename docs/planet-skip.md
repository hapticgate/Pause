# Orbit slingshot / planet skip (1.3.0)

The gateway at the end of every level waits for ever and PORTAL DANGER climbs while it does
(`PortalPressure`, docs/speed-and-loops.md section 3). From 1.3.0 that wait has an end the pilot can earn:
**survive PORTAL DANGER 10** and the waiting planet's gravity swings the ship round itself and slings it
**past** that planet, out into space and into the **orbit of the next one** on the roster. That planet waits like any
gateway: fly into it (its planetfall), or survive PORTAL DANGER 10 again and be slung past it too. It is how a player
skips a planet -- or several in a row.

Code: `Worlds/PlanetSkip.cs` (rules, saved state), `Worlds/OrbitSling.cs` (the transition and its timeline),
`WorldManager.SlingAdvance` (the skip and the orbit), `WorldManager.OrbitWorld` (the planet waiting in orbit).
Tests: `PlanetSkipTest`.

## Trigger

`WorldManager.Tick`, with the gateway open: `PortalPressure.DangersSurvived >= PlanetSkip.SlingDanger` (10). That is
the moment DANGER 10 has been lived out (DANGER 11 would begin) -- the same moment Hot Escape (`escape_danger_10`)
unlocks. Not during a committed planetfall descent (the pilot already chose to land), not when dead. The orbit after a
sling is a gateway like any other, so the same trigger fires there too (a chain).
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

* **The world left** (its boss is behind the pilot) is cleared as on any way out, at the first sling: its world bonus
  (`RunScore.OnWorldCleared`), Hold Your Breath, the danger levels already paid. Once per chain: a further sling or
  the landing never pays it again.
* **The skipped world** is not visited: no boss, no world bonus, no world count, no "reached" achievement,
  no Codex discovery. If it was never reached before, it is **marked skipped** and stays **locked**: not a START WORLD
  choice (`PlayerStartWorld.Startable`, `Selected` and `Step` pass over it), not a Codex world entry, not granted by
  `AchievementMigration.Reevaluate` after a cloud restore.
* **The world slung into** is not arrived at yet: its planet waits in orbit (below). Fly into it and its planetfall
  arrives there like any arrival: highestWorld rises, its achievement, its Codex entry, speed reset to the start speed,
  a fresh level. Until then `CurrentIndex` is still the world left, exactly as at any waiting gateway.
* **Chains:** survive DANGER 10 in that orbit and the planet waiting there is skipped as well (marked, counted, never
  entered), on to the world after it, and so on for as long as the pilot keeps surviving. Each sling is one skip.
* So skipping only changes the **order** worlds unlock in: the skipped world unlocks the first time it is really
  reached (a later normal flight, or the next loop) -- `WorldManager.CurrentIndex` clears the mark (`PlanetSkip.Reached`).

## The last world, the end of the chain, loops

* A sling past **Desert**, the final world (from Storm, or from Desert's orbit), goes to **Space**; a sling past
  **Space** (from Desert's portal round) goes to **Frost**. Both go round the end of the chain like the final portal
  does: every boss comes back (`BossEncounter.ForgetDone`; `PlanetSkip.WrapsPast`).
* **Loops**: a loop completes when a sling **passes over** the world the run began on (counted at that sling), or when
  the pilot **arrives on** it (counted at the arrival, `LoopRules.CompletesLoop`, as any arrival). A run that began in
  Space and is slung from Desert to Frost has gone all the way round (LOOP 2); so has a run that began in Frost and
  lands on Frost. Every pass or arrival counts once, so a chain can neither dodge the loop count nor the next loop's
  difficulty, nor count one twice. The landing's banner says "LOOP n" when the chain looped.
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
| 2.05 | SWITCH under full cover: the gateway goes, `SlingAdvance` books the skip, and the ship is **out in space**: the sky, rails, palette and music are (or become) **Space's**, never the planet's surface. The ship is back at its start and the world after the skipped one comes on station from the top of the view: a gateway like any other (`WorldManager.OrbitWorld`) -- its planetfall's approach ("LAND ON ...") and **PORTAL DANGER from the start** (`PortalPressure.Open`, Space's cast pressing as on a lift-off's flight) |
| 2.50 | the flash has cleared; the pilot flies in the new world's orbit |
| 6.55 | the planet is ON STATION and waits for ever, as any gateway: nothing lands by itself |
| any time | the pilot flies into it: the usual planetfall (7 s); under its clouds (+3.6 s) Space's sky becomes the planet's and the world changes (`WorldManager.Advance`: the arrival, "LOOP n" in its banner when the chain looped); +7.0 s the ship is handed back over the new level |
| DANGER 10 survived | the sling again, past THIS planet, to the orbit of the one after it (a chain) |

A sling **into Space** (from Storm, or from Desert's orbit) has no planet to wait for: at the switch the **portal
arrival** opens at the ship's start and the ship comes out of it into Space's level (Space's sky throughout). So does a
sling whose planet can't be drawn (its art missing, planetfalls off), which arrives at once.

**At very high danger:** the orbit is a gateway, so it behaves as one. With the slingshot on, no gateway gets past
DANGER 10 (the sling fires there, from a level's gateway or an orbit alike) and the pressure starts again from nothing
in the next orbit; with `PlanetSkip.Enabled` off the pressure climbs for ever, as before 1.3.0.

**Why the backdrop used to cut to the planet:** the sling ended with the portal arrival's path (`Arrive` applied the
destination's painter, music and backdrop at the switch, and the sling even staged the destination's backdrop under its
swing), so the ship landed straight on the planet's surface. Now the sling only books the skip and shows Space
(`WorldManager.ShowSpace`, staged under the swing by `OrbitSling.ShownAfter`); the arrival and the planet's look come
with the planetfall's clouds, as after any gateway.

While it swings the ship is held and shielded, presses are free, nothing spawns, the weapon charge is frozen
(`WorldTransition.InProgress`), and `WorldManager.Advance` refuses (the gateway can't be entered mid-sling).

## Store setup (owner, not done by code)

`skip_slingshot` "Slingshot" -- "Outlast portal danger 10 and get slung past a planet." -- **5 points**, standard
(not incremental), Revealed (not hidden), not repeatable. To stay at the 1000-point cap, **`score_1m` drops 35 -> 30**
(it is not yet created in either store, so nothing live changes). See docs/achievements-store-setup.md.
