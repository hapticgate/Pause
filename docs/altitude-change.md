# Altitude Change (10037)

Once per planet visit, around the middle of the level, the ship dives from its cruise altitude toward the ground. It holds
low for a stretch, then climbs back to cruise well before the boss. Code: `AltitudeTuning` (every knob), `AltitudePass`
(the state machine), `AltitudeChange` (the run's side), `AltitudeVeil` (the cloud cover). Test: `AltitudeChangeTest`.

## Goals

- **A moment in the middle of every planet level.** The level gets a shape: cruise, dive, a fast low pass, climb, boss.
- **It matters in play.** Down low there is more star dust, an elite takes off from a site right under the ship, and
  the ground rushes past faster.
- **The art stays sharp.** The user chose GroundZoom .49 to keep the ground from looking chunky. The dive must not undo that.
- **It stays fair.** No new hazards, nothing hidden, nothing that changes the play layer's scale or the lane. PAUSE works
  mid-move.
- **It is generic.** One ground-plane scale at the `BackdropSet` level, so the per-world backdrop redos (#615) inherit it.

## The pass

```
Cruise --level clock reaches diveAt - 2 s--> Warn ("DESCENDING", 2 s) --> Dive (2.4 s) --> Low
Low --climbAt, or 36 s before the boss, or forced--> Climb (2.6 s; forced 1.4 s) --> Done (cruise for the rest of the visit)
```

The **level clock** (`WorldManager.LevelClockSeconds`) runs 0 to 160 for every ship. A fast ship goes through the same
shape proportionally sooner. The clock was chosen over the spawner phases because it is the one clock every world, ship
and loop shares. Two guards on the real seconds to the boss (`SecondsLeftInWorld`) protect the end of the level:

- the climb starts no later than 36 s before the boss, so cruise is back before the 30 s boss warning;
- the dive does not start unless at least 52 s are left, enough for the warning, the dive, a 12 s hold and the climb lead.

The boss, its warning, a portal, a planetfall or lift-off, or the switch turning off all force a quick climb. A warning
that is cut short never dives. An entry, a transition, a death or a cinematic stops a pass from starting.

### Timing per world

All times are on the level clock (0 to 160). The boss warning comes at about 130.

| World   | Dive at | Climb at | Low for | Low GroundZoom | Scale | The pass in the world's story |
|---------|---------|----------|---------|----------------|-------|-------------------------------|
| Frost   | 60      | 96       | ~34 s   | .70 | x1.43 | drops under the ice cloud ceiling to skim the leads and the drowned rigs |
| Verdant | 64      | 100      | ~34 s   | .72 | x1.47 | dives into the canopy gap over the river and the ruined city |
| Ember   | 66      | 98       | ~30 s   | .70 | x1.43 | drops through the ash deck over the lava fields: a short, hot pass |
| Tide    | 62      | 100      | ~36 s   | .72 | x1.47 | comes down under the storm clouds to wave-top height over the rigs |
| Storm   | 70      | 100      | ~28 s   | .68 | x1.39 | sinks beneath the thunderhead deck: the shortest and shallowest pass |
| Desert  | 64      | 104      | ~38 s   | .72 | x1.47 | drops out of the dust haze to skim the dunes and the strip mines |
| Space   | -       | -        | -       | -   | -     | **no pass**: Space has no ground (see below) |

**Space skips the feature.** Its "ground" is a sky of planets and stations at very different depths. A single ground-plane
zoom would be wrong there, and a nebula or asteroid dive would need new art and a new depth model. Space is also the
first world, so a new player learns the shooter before the level gets a dive. An asteroid-field equivalent can come
later as its own feature.

## What changes down low (gameplay)

| Effect | Value | Where |
|--------|-------|-------|
| The ground rushes by | x the scale on screen (closer ground: same ground speed, faster across the view) | automatic (the ground plane's scale) |
| More star dust | x1.5 release rate, eased in with the depth | `PickupRules.StarDustRate` x `AltitudeChange.DustRate` |
| An elite takes off from a site below | once per pass, on reaching low altitude, the next elite is at most 3 s off | `EliteDirector` (`ConsumeEliteCall`) |
| Elites come sooner | elite gaps x0.65 (they run 1.54x as fast) | `EliteDirector` (`EliteGapRate`) |
| Sites are close up | the launch sites are drawn about 1.45x larger; only sites on the drawn view are offered | `LandingSites.KeepInZoomedView` |
| No weather event starts mid-move | `WorldHazards.Blocked` returns "altitude change" | `WorldHazards.Situation.altitudeMove` |

**Fairness.** The play layer (ship, enemies, shots, pickups, rails) is never scaled or moved. The veil sorts under it, so
nothing that plays is ever hidden. Enemy density is unchanged. The warning comes 2 s ahead. One elite at a time still
holds, and its join point is still checked against the rails and the view.

**PAUSE.** Every move is stepped with the backdrop's scaled time. A finger lift (timeScale 0) mid-dive or mid-climb
freezes the zoom, the scroll, the veil and the director on the exact frame. The move carries on from there when the world
runs again (tested).

**Not in this PR (proposed next).** Ground turrets or flak that only fire down low, and low-flying targets. Both need new
art and enemy behaviour; this PR keeps them out on purpose.

## How it is drawn

`BackdropSet` keeps a list of **ground-plane holders**:

- every tile and strip layer;
- every pool on a pinned, Ground or Landmark layer;
- every far layer at rate `<= MaxGroundRate`: the aurora, Storm's lightning glow and bolts, the wildfire palls;
- the cloud shadows;
- Frost's ground lights.

`Spec.OnGroundPlane(layer)` decides which layers count. `SetGroundScale(k)` sets every holder to `(k, k, 1)` about the set's
root, which follows the camera, so the zoom is centred on the view.

- **Pinned and keep-outs.** A ground point at local `p` is drawn at `root + k p`, and every child keeps its local placement.
  Every distance on the ground grows by the same k, so every keep-out holds at every zoom, mid-transition included. That
  covers worms vs props, whales vs floes, sites vs props, plumes, lanes and painted keep-out discs, because each is defined
  in ground units. No per-world code changed.
- **Scroll.** The ground's travel is unchanged, so it is drawn k times faster: the speed feel, physically right.
- **Near air.** Mist, wisps, the ceiling, rain, snow and dust are not scaled. They pass close to the ship at any height.
- **Decorative landforms** (`CoverBoulder`) are drawn at `origin + k Pos`, at k times their scale.
- **Elite sites** report their position through `anchor.TransformPoint`, so a parked or launching elite follows its site.
  Sites that the zoom pushes off the view are filtered out.
- **Screen fit.** A scale of 1 or more only ever shows less of the ground, and the tiles already cover the view at 1. The
  test checks coverage on 16:9, 19.5:9, 20:9 and 21:9 phones, a 4:3 tablet, a folded 23:9 fold, an unfolded ~6:5 fold and
  a 1:1 fold.
- **The camera** is never touched. The "camera ease" is the ground's zoom: a smootherstep in log zoom, so it has no jolt at
  either end and equal steps read as equal changes of height.

## Art quality: the approach

The options were weighed like this:

1. **Cap how close it goes: chosen.** Low GroundZoom is .68 to .72, a scale of x1.39 to x1.47, with a hard cap of x1.5
   (`MaxScale`) that the test enforces. On a 1080 px phone, a ground texel is ~1.2 px at cruise and ~1.7 px down low. The
   old full-width 512 px view the user called "chunky / low-res" was ~2.1 px, so the low pass stays well inside the
   approved range. The tiles are bilinear filtered, so they magnify soft, not blocky.
2. **Higher-res source art: not available.** No ground tile has a 2x master. `src~` and `backdrop_896~` hold the same
   896 px art. If 1792 px masters are ever painted, `AltitudeTuning.MaxScale` can rise.
3. **Atmospheric cover during the move: chosen.** The world's own approved planetfall cloud decks (`deck` and `deckDark`)
   swell to a peak of .55 alpha at the middle of the dive, exactly where the zoom changes fastest. They also grow x3 as the
   ship drops through them. The planetfall speed lines run down the sides and stay faint (.1) while low. The veil is loaded
   asynchronously when the warning comes up and released after the climb.
4. **Extra close-up detail layers: not done.** Generated detail would fight the hand-painted ground and the user's
   story-first rules for backdrops. Better to paint 2x masters (option 2) if more depth is wanted.

Previews compare the same patch of ground at cruise and low at 1:1 phone pixels (`altitude_change_quality_*`).

## Settings

- `AltitudeTuning.Enabled`: the global switch. Set it to false to ship dark: nothing dives, every hook reads 1, and a pass
  already under way climbs straight back out.
- `AltitudeTuning.Plans`: per world, `lowZoom` (how close), `diveAt` and `climbAt`.
- `MaxScale`: the art cap.
- `WarnSeconds`, `DiveSeconds`, `ClimbSeconds` and `ForcedClimbSeconds`: the timing of each move.
- `ClimbLeadSeconds` and `MinLowSeconds`: the boss guards.
- `LowDustRate`, `LowEliteGapScale` and `LowEliteLeadSeconds`: the gameplay effects.
- `VeilDivePeak`, `VeilClimbPeak`, `VeilZoomThrough`, `StreakMovePeak` and `StreakLowAlpha`: the veil.
- `WarnBanner` (the cue's text) and `BannerSeconds`.

## Risks

- **#615 backdrop redo.** The zoom lives in `BackdropSet` and `BackdropDirector.Pool`, not in any world's director. Any
  new pool on a pinned, ground or far layer is scaled automatically. Frost's per-variant tile zoom does not matter here,
  because the scale multiplies whatever cruise zoom a variant uses. The low zoom per world is converted with
  `Spec.PieceZoom` (`AltitudeTuning.LowScale`). If Frost's variants differ, the ratio still caps at x1.5.
- **A world-space object placed from a ground piece by a hand-made conversion.** Anything that converts with
  `position - Root.position` instead of `TransformPoint` would be off down low. A sweep found only the ceiling-coverage
  meters, which measure the air layers and are unscaled, so they are right. The Storm, Tide and Desert launch mists already
  use `TransformPoint` and `lossyScale`.
- **Memory.** The veil loads three planetfall textures (2048x1024 x2, 1024x2048) for about 50 s per visit, the same set a
  planetfall uses.
- **The scope of the hold.** The ground being bigger means about 45% less ground is on screen, so set pieces stay in view
  longer and look busier. Spawning is per ground distance and unchanged.

## Tests (`AltitudeChangeTest`)

- **Tuning:** every plan sits inside the level and the cap holds; Space has no plan.
- **The machine:** the one-pass order, the eases, exact end scales, forced, short and late visits, blocks, and pause
  mid-dive.
- **The switch:** off does nothing; turned off while low, it climbs back.
- **The hooks:** star dust, elites and weather.
- **For every planet world, through a live pass on the real `WorldBackdrop`:**
  - one scale on every ground holder and none on the air;
  - every ground piece drawn at `root + k p` and at k times its size, so every keep-out holds;
  - pinned pieces keep their ground coordinate;
  - the landform rides the scaled ground;
  - the sites offered are on the view;
  - the ground covers the view.
- **Pause and resume, live:** dive and climb.
- **Fit:** 8 screens, at cruise, mid-dive and low.
- **The veil:** peak, sorting and release.
- **Space:** never dives.

The existing backdrop suites run unchanged. Outside a live run (`Application.isPlaying` with a level clock) the pass never
leaves cruise, so every edit-mode backdrop test sees the ground at scale 1.
