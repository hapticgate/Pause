# Altitude Change

Right before each planet's boss the ship dives from its cruise altitude to just over the ground and flies a **low pass**: a
short survival and star dust run. Ground cannons shoot up at it, a few elites dogfight it, star dust showers and everything
scores x1.5. Then it climbs back and the boss warning comes up: "we raise up and see the boss incoming". On Desert and Tide the
climb is denied: the ship stays down and fights the Dune-Eater or the Iron Kraken at ground level.

Code: `Scripts/Worlds/Backdrop/` has `AltitudeTuning` (the pass's knobs), `AltitudePass` (the state machine), `AltitudeChange`
(the run's side) and `AltitudeVeil` (the clouds). `Scripts/Worlds/Altitude/` has `GroundCannonTuning`, `CannonShells`,
`GroundCannons`, `EliteDogfight`, `EntryShadows`, `AltitudeShipFx`, `AltitudeFeel`, `LowBossEmergence` and `DescentDev`.
Tests: `AltitudeChangeTest`, `AltitudeLowPassTest`, `LowBossTest`.

## What the user asked for, and what was dropped

- **Built:** the feel (music sweep, haptics, the ship's ground shadow, barrel rolls that are safe), the x1.5 score bonus with
  its HUD tag, ground cannons you only dodge, shadows as warnings, low boss fights for Desert and Tide with real emergence
  frames, a generous dust shower, a dust vacuum and a tally on the climb, three in-game-only achievements, and a DESCENT RUSH
  developer switch.
- **Dropped by the user:** ground targets you can shoot (nothing on the ground can be attacked: "just fly over and survive
  and get a bunch of star dust"), so also no target art, no wrecks and no "Ground Control" achievement; dive gates; prop
  obstacles; a Space equivalent (Space still skips).
- **Changed from v1:** the pass moved from mid-level to the last stretch before the boss; the v1 elite call-up from a site and
  the faster elite gaps went (the pass now brings its own elites, dogfight style).

## The pass

All times are on the **level clock** (`WorldManager.LevelClockSeconds`, 0 to 160 for every ship; a fast ship goes through
the same shape proportionally sooner). The boss warning is 30 s, so it comes up at 130.

| Clock | What happens |
|-------|--------------|
| 98.0  | "DESCENDING" (2 s) |
| 100.0 | the **dive**, 2.4 s: barrel roll (safe), clouds, the music sweep, the rumble. Ordinary spawning stops here |
| 102.4 | **low**: cannons, dogfighting elites, the dust shower, x1.5 |
| 124.0 | **wind-down**, 2 s: "ASCENDING"; the cannons stop, shells in flight finish, the elites break off for good |
| 126.0 | the **climb**, 2.6 s: barrel roll (safe), clouds, the shadow fades, the sweep, the rumble; the **dust vacuum** |
| 128.6 | **cruise**: the x1.5 ends, the tally banner ("LOW PASS  +2,340   85 DUST", 1.3 s) |
| 130.0 | the boss warning. No ordinary wave comes in between |

- **Length: 21.6 s of threat, 23.6 s down low, 28.6 s from the dive to cruise** (the ask was roughly 20 to 30 s). That is
  four or five cannon volleys (one every 4.2 s; with an elite in the fight the cannons wait 2.4 s after each has landed, so the elites get their turn) and two or three elite passes: long enough to be a real beat of the level and to make
  the shower felt, short enough that it never becomes the level.
- **Guards:** the climb starts no later than 34 s of real flight before the boss (30 s warning + 2.6 s climb + 1.3 s tally),
  and a dive does not start unless 48 s are left. The boss, a portal, a planetfall or lift-off, or the switch turning off all
  force a quick climb (1.4 s). An entry, a transition, a death or a cinematic stops a pass from starting.
- **The same on every world**, so the shower and the bonus are worth the same everywhere. Only the height differs:

| World   | Low GroundZoom | Scale | Boss |
|---------|----------------|-------|------|
| Frost   | .70 | x1.43 | climbs first |
| Verdant | .72 | x1.47 | climbs first |
| Ember   | .70 | x1.43 | climbs first |
| Storm   | .68 | x1.39 | climbs first |
| Tide    | .72 | x1.47 | **stays low**: the Iron Kraken rises from the sea |
| Desert  | .72 | x1.47 | **stays low**: the Dune-Eater erupts from the sand |
| Space   | -   | -     | no pass (no ground) |

**PAUSE.** Everything is stepped with the backdrop's scaled time. A finger lift freezes the zoom, the scroll, the veil, the
roll, every cannon, aim, shell and reticle, the elites and the shadows on the exact frame. Nothing is replayed afterwards:
the same shells carry on. A pause-blink out of a reticle is a dodge.

## Low bosses (Desert, Tide)

These two worlds dive later, so their pass before the attempt is as long as everyone's, then keep it going through a short
boss warning:

| Clock | What happens |
|-------|--------------|
| 115.6 | "DESCENDING"; 117.6 the dive; 120 low: 21.5 s of threat, like every world |
| 141.5 | "ASCENDING": 2 s of calm (no cannon charges, no elite attacks) |
| 143.5 | the climb is **tried**: the pull-up starts, a stalled half-roll (safe) |
| 144.3 | **denied**: the ship is dropped back. A jolt (the hit shake and red edge flash), the boss warning's klaxon, a firm haptic, and the line "ASCENT DENIED: THE SAND HAS US" (Desert) or "ASCENT DENIED: HULL SNAGGED" (Tide) |
| 145.0 | the boss warning, **15 s instead of 30**, with the ship still low and the **pass still on**: cannons, elites, the shower and x1.5 all continue |
| 160.0 | the boss **comes out of the ground**. The cannons stop, shells finish, the elites break off, the bonus ends, the tally shows, the leftover dust is vacuumed in. The fight runs normally, at ground level |
| after the win | "ALTITUDE RESTORED": a barrel roll and the climb, then the normal lift-off |

- **Why no ordinary spawns are ever needed low:** spawning is held from the dive until the boss itself holds it.
- **The 15 s warning** is `BossWarningConfig.Lead`: 15 only on a low boss world with the ship down (or on its way down) for
  the boss, 30 everywhere else and with the feature off.
- **The fight is the same fight.** The play layer (ship, shots, rails, the pause-check wall, the pattern stage, the camera)
  is never scaled; only the backdrop's ground plane is. `LowBossTest` holds the rails, lane, reach and boss rest equal at
  cruise and low on 1080x1920, 1080x2520 and 2400x1080.

### Where the boss comes out (`LowBossEmergence`)

A boss must never burst out of a building, a rooftop, a dock, a road or a prop. When the entrance starts, the ground on
screen is searched with the backdrop's own data for a patch the breach fits on:

- every cell of the variant's **placement mask** under the footprint and a 25% rim is open water (Tide) or open sand
  (Desert: dunes, troughs, flats; never a painted feature);
- the planner is **free** there: no painted keep-out disc, no lane, no claimed footprint (props, sites, wanderers, cannons);
- the world's **live props** are clear.

The patch nearest the boss's resting place wins and is **claimed** for the fight. The boss's emergence frames play at the
patch as it rides the ground, after a shadow and a tremor, then it settles onto its resting place.

| Case | What happens |
|------|--------------|
| a patch of radius .6 (else .45) in view | it comes out of the ground there |
| none in view (a built-up stretch is passing) | the nearest patch just above the view, within 18 ground units: it comes out there, out of sight, and sweeps in over the top edge |
| none at all | the ordinary entrance from the sky. No shipped variant gets here (`LowBossTest` sweeps every one) |

Props are never moved or removed. The radius is the breach in the ground (the boss itself rises above it); the rim and the
mask check add about .3. How often a patch is in view depends on the variant and on how many props are down there: with a
busy ground the boss more often comes out just above the view and sweeps in.

**Emergence art:** `Bosses/Desert_emerge.png` and `Bosses/Tide_emerge.png`, 10 frames each (5 x 2 cells of the body's own
cell): the ground bulging, cracks or a foam ring, the breach, the body through with debris, sand or water pouring off,
settling into the idle pose. Built by hand from each boss's own idle cell; frame 9 matches it pixel for pixel.

## Ground cannons

Distant cannons on the ground shoot **up** at the ship. They are scenery: the ship never targets or shoots them.

### The shell

With `h` = time since launch / flight time:

- drawn size = `.12 + .88 x h^2.2`: tiny at the muzzle, slow to grow, then a swell on arrival;
- **it can hit only at full size**: size >= .9, which is `h >= .947`, until .07 s after arrival. On a 1.9 s flight the
  shell is harmless for 1.80 s and can hit for .10 s plus the impact frame;
- its hitbox is an "Enimey" trigger circle at the reticle, on only while it is lethal, so a hit goes through
  `collisionDetection` like any other (hearts, shield, invulnerability, the safe roll).
- like every hostile shot in the game it goes through hostile fire (`FriendlyFireSources`): a shell that lands on another
  enemy hits it too, so an elite that flies through a landing shell loses a heart.

### The telegraph is motion

1. **Aim** (tracking turrets, .9 s): the barrel swings onto the ship. Its aim point, a laser dot in the ship's row, chases
   the ship at 2 u/s: slower than any ship flies, so moving sideways always leaves it behind.
2. **Lock** (.35 s): the dot stops dead and becomes a bracket, the muzzle glows. The shot will go **there**: where the ship
   was at the lock, never a lead.
3. **Fire:** the barrel kicks back, a muzzle flash at its tip, and a **reticle** appears where each shell will land: a ring
   closing onto the landing disc, the shadow filling in, white-hot while it can hit. The flight is never under 1 s.

A fixed type (a mortar, a tube battery) charges for .6 s instead and lobs at where the ship is.

### 18 types

`T` = tracking turret (long barrel, turns), `F` = fixed.

| World | 1 | 2 | 3 |
|-------|---|---|---|
| Frost (ice) | Icicle Lance `T`: one heavy shell | Hail Battery `T`: flak that splits into 4 | Rime Mortars `F`: three in a row |
| Verdant (vines, seeds) | Seed Mortar `T`: its reticle follows, then locks | Spore Burst `T`: flak into 5 | Thorn Vine `F`: four walking across the lane |
| Ember (fire) | Magma Mortar `T`: one heavy shell | Cinder Flak `T`: flak into 4 | Slag Triple `F`: three in a row |
| Tide (water) | Depth Charge Thrower `F`: a ring round the ship (hold still) | Water Spout `T`: one heavy shell | Brine Battery `F`: a curtain with one gap |
| Storm (neon, lightning) | Tesla Coil `F`: three in a row | Ball Lightning `T`: its reticle follows, then locks | Neon Flak `T`: flak into 3 |
| Desert (sand, glass) | Sand Mortar `T`: one heavy shell | Glass Flak `T`: flak into 5 | Dune Battery `F`: four walking across the lane |

### Fairness

- **The budget.** Before a volley is fired, a walker slower than any real pilot (3.2 u/s after a .25 s reaction, .1 fatter
  than the ship) flies it, walking to the telegraphed safe lane. A shell that would hit that walker is dropped. So a fired
  volley can always be dodged by walking to the safe lane.
- **Measured** (offline, 21,600 volleys: all 18 types, three lanes, loop factors 1 and 20, five starts): **0 hits** on a
  3.5 u/s walker, closest pass .06 clear, with a third of the tracker volleys locked .7 beside the ship. Only the "walk"
  and "three in a row" types at loop factor 20 ever lose shells to the budget (1.3% of all shells).
- **Later loops:** flights shorten by 1.5% per loop factor, never under x.72 or 1 s; the volley gap never under 3.2 s.
- **Turns.** After a volley has landed the cannons wait 2.4 s while an elite is in the fight, and once an elite has
  attacked the next threat is a volley. So the pass alternates (measured in the tests: 2 to 4 volleys and 2 elite attacks
  a pass) and lingering elite fire never starves the cannons.
- **One threat at a time.** A cannon may charge only when no elite is attacking and none of its fire is live. An elite may
  start an attack only when no cannon is charging and no shell is in the air. Half a second of breather follows each. So a
  volley and an elite attack never overlap and cannot combine into a spot with no way out.

### On the ground

- **Story placement.** Each type stands on the ground it belongs on, taken from the variant's mask, else on a fallback:

| World | Stands on | Fallback |
|-------|-----------|----------|
| Frost | quays, the headland (built or open ground) | any land; never the leads |
| Verdant | clearings (the school field, a car-park corner) | an overgrown bunker in the jungle edge; never on a road, a rail or a bridge (the mask marks them built, so nothing stands on built ground there), never the river |
| Ember | the lava-rock crust | none; never the lava |
| Tide | rooftops, the breakwater, quay edges (built ground) | afloat, but only on its moored floating gun platform (its own pad: pontoon, mooring lines, foam); never loose in the channel |
| Storm | a platform or rig deck | any land |
| Desert | dunes and flats beside the ruins | none; never a painted feature |

- **Never on a prop; keep-outs respected.** A spot must be free on the world's planner (every claimed footprint and lane)
  and clear of its live props. Painted keep-out areas are avoided first. Where a stretch of the loop is one big painted
  place (Verdant's downtown, Tide's drowned city), a cannon may stand as part of it, but only with its whole footprint on
  its own ground there: a rooftop in Tide, a park under the trees in Verdant, never half on a street or the water. Each
  cannon then **claims** its footprint, so props, sites, worms, wanderers and whales keep clear of it as they do of each
  other.
- **Pinned.** Cannons live on the ground plane: drawn at `root + k x` their ground place and `k x` their size at every zoom.
  They ride the ground, never slide, and leave with it.
- **Grounded.** Each is an emplacement: the world's soft-edged **pad** (the ground's own material: sandbags, a concrete
  slab, a rock ring; no dark plate), a **contact shadow** down-right (the backdrops' light is upper-left), the base, then
  the turret, whose long barrel overhangs the base. All of it is drawn at the ground's grade (x.82, darker on a night
  variant); only the muzzle glow, the flash and the reticles are bright.
- **Scale from the world, not from the ship** ("smaller is better"). A base is about one ordinary house of its world, measured
  on the tiles (px of the 896 px tile; `GroundCannonTuning.SizeFor`):

  | World | Median house-sized structure | Largest of that kind | Cannon base |
  |-------|------------------------------|----------------------|-------------|
  | Frost | 27 | 45 (warehouse) | 27 = .22 ground units |
  | Verdant | 42 | 62 | 35 = .29 |
  | Ember | 60 | 118 | 44 = .36 |
  | Tide | 50 | 75 | 40 = .33 |
  | Storm | 77 | 95 | 44 = .36 |
  | Desert | 50 | 73 | 40 = .33 |

  Like every prop it is drawn `k x` its size: small early in the dive, full size down low (.32 to .52 units; the ship is
  .78), shrinking on the climb. It reads by its outline, its long barrel and its muzzle flash; the shells are what grows.
- **Spread out.** No two cannons within 2 ground units of each other.
- **The ground crawls** (about .3 to .5 ground units a second: one view in a whole pass), so cannons cannot ride in from
  above in time. The first three, one of each type, are placed straight into the view at the middle of the dive, under the
  thickest cloud, and fade in. More come in above the view on a long pass.

## Dogfight elites (`EliteDogfight`)

During the pass the only air enemies are the world's own elites, flown dogfight style.

- **How many: 2 on screen at most, 3 in a pass.** Two is the most that stays readable next to a cannon volley, and only
  one of them may be attacking at a time. Three lets a pilot who kills quickly meet one more, and keeps the pass's elite
  score (3 x 100 x the chain, x1.5) a bonus, not a farm.
- **In:** from a side, the top or from behind (below the view, up the flank away from the pilot). Off the board it cannot
  be hit or hit anything.
- **Engage:** its own brain flies it and its own attack fires, as in any elite fight.
- **Break off:** after its attack (or 5.5 s without one) it makes a diving pass across the view and out, loops round for
  1.3 s, and re-engages from another edge.
- **Out:** at the wind-down, or when a low boss comes out, every one leaves for good with **no escape penalty**.
- **Rewards:** shootable, paid as usual, x1.5.
- An elite already in play when the pass starts joins in as it is. The director's own timer stands still for the pass.

It is built on the existing hurt-and-hide machinery (off the board, untouchable, back from elsewhere), so nothing about an
elite's fight changed.

### Shadows as warnings (`EntryShadows`)

Every way in, first entries and re-engagements alike, casts the elite's **ground shadow a beat before** it is on the
board: its own silhouette, dark, running in along the path it will fly. A beat is one beat of the level song (below), or
.5 s without a clock.

## Rewards

- **Star dust shower: x4** while low (v1 was x1.5; a boss fight is x3). The pass is about 24 s of a 160 s level, so that
  is 96 "dust seconds" where 24 would have fallen: **about +23% star dust a planet** on a world worth about 310 (the level
  plus 50 s of boss at x3). Four clusters where one fell reads as a shower; the economy moves by under a quarter.
  A low boss world's pass is 15 s longer, so it pays about +40% there. That is the one unevenness; lower `LowDustRate`
  for those two if it matters.
- **Score x1.5** on what the pilot earns down low: distance, kills, elites, shielded shots, star dust, atoms, blinks. It is
  applied to the finished figure inside `RunScore`, so the chain and speed cap and the x2 streak are untouched. Boss, world
  and danger bonuses and every penalty are never scaled. No leaderboard rule or field changed.
- **HUD:** "x1.5 LOW" hangs under the read-out while the bonus is on (the SCORE, SPEED and PAUSES rows are full).
- **Dust vacuum:** during the climb every star dust on screen flies into the ship. It pulls dust only and is not a magnet
  (no combo, no fusion, never cuts a real magnet short).
- **Tally:** "LOW PASS  +2,340   85 DUST" as the ship levels out, gone before the warning's text.

## Feel

- **Barrel roll** on the dive, on the climb, and when a low boss world's lock breaks: one full turn in .9 s. No ship has
  roll frames, so it is drawn the same way for every hull: a stand-in shows the hull's own current sprite squashed by the
  cosine of the turn (edge-on at a quarter, mirrored and shaded on its back at a half), tilted and lifted a touch. The
  ship's root, colliders and control are never touched.
- **Safe rolls:** the ship cannot be hit while a roll or a stalled roll runs, under PAUSE too.
- **The ship's shadow** on the ground: it grows (.34 to .8 of the hull), darkens, comes in under the ship and sharpens
  (four copies that start spread apart and converge) as the ship descends.
- **Music:** a low-pass sweep over the level song on each move, closing to 900 Hz over 2 beats and opening over 2, starting
  on the next beat. The level tracks had no beat data, so `scripts/tools/level_beatmap.py` made
  `Resources/LevelBeatMaps.json` (bpm and first beat for the six planet tracks) and `LevelBeat` runs the boss rhythm work's
  `BeatClock` over it. The sweep shares the music source's one low-pass with the kill cam and stands down for it.
- **Haptics:** a rumble through each move, as strong as the ground is rushing (light, medium, firm, medium, light), plus
  the jolt of the denied climb and of the boss breaking the ground.

## Achievements (in game only, like Target Practice)

| Id | Name | Tier | How |
|----|------|------|-----|
| `low_treetop_flyer` | Treetop Flyer | Silver | fly a whole low pass without losing a heart |
| `low_dust_skimmer` | Dust Skimmer | Bronze | collect 500 star dust during low passes (lifetime) |
| `low_into_the_maw` | Into the Maw | Gold | destroy the Dune-Eater or the Iron Kraken down low |

No Play Games or Game Center row, no id, never reported. The stores still have 69.

## DESCENT RUSH (developer)

Options > developer section, beside BOSS RUSH, and under the same rule: developer mode only (editor, development and
PAUSE_DEV builds), never a release build, and a developer-mode run saves no best, posts to no board and unlocks nothing.

- **ON:** three seconds into each world's level the level jumps to a second before "DESCENDING". The pass, the climb, the
  warning and the boss then run in order; on Desert and Tide the denied climb, the 15 s low warning, the low boss and
  "ALTITUDE RESTORED". Then the portal and the next world, where it does it again. Space goes straight to its boss.
- **LOOP:** when the pass is over the level is wound back and the pass plays again, until the switch is turned off.
- **World picker:** the developer section's own START picker.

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
2. **Higher-res source art: not available.** No ground tile has a 2x master. `src~` and `backdrop_896~` (archived out of the repo on 2026-11-29; git history keeps it) hold the same
   896 px art. If 1792 px masters are ever painted, `AltitudeTuning.MaxScale` can rise.
3. **Atmospheric cover during the move: chosen.** The world's own approved planetfall cloud decks (`deck` and `deckDark`)
   swell to a peak of .55 alpha at the middle of the dive, exactly where the zoom changes fastest. They also grow x3 as the
   ship drops through them. The planetfall speed lines run down the sides and stay faint (.1) while low. The veil is loaded
   asynchronously when the warning comes up and released after the climb.
4. **Extra close-up detail layers: not done.** Generated detail would fight the hand-painted ground and the user's
   story-first rules for backdrops. Better to paint 2x masters (option 2) if more depth is wanted.

Previews compare the same patch of ground at cruise and low at 1:1 phone pixels (`altitude_change_quality_*`).

## Settings

- `AltitudeTuning.Enabled`: the global switch. False ships it dark: nothing dives, every hook reads 1, no cannon, no
  dogfight, the ordinary 30 s warning everywhere, and a pass already under way climbs straight back out.
- `AltitudeTuning`: `Plans` (per world: `lowZoom`, `diveAt`, `climbAt`), `MaxScale`, the move and cue timings,
  `LowDustRate`, `LowScoreMultiplier`, `LowBossWorlds`, the stall and the 15 s warning, the roll, shadow and sweep numbers.
- `GroundCannonTuning`: the 18 types, the volley gap, the aim and lock times, the shell's grow curve and hit window, the
  budget's walker, the emplacement's size, grade and orders.
- `EliteDogfight`: how many, when they come in, how long they engage and loop.
- `LowBossEmergence`: the patch radii, the rim, the look-ahead.

## Performance

- **No set-up on one frame.** The cannon textures are on the world's background warm list (`ArtWarm`), loaded during the
  level. Their sprites, the reticle and the shell slots (renderers and pooled hitboxes) are made one small step a frame
  over the two seconds of "DESCENDING". Nothing is created on the dive's first frame or on an impact frame.
- **A low boss's emergence flipbook** is warmed with the rest of the boss's art (`BossArt.WarmPaths`, `QueueWarm`) and
  released with it (`WorldArtCaches`).
- **Nothing runs under PAUSE.** Placement, its ground search and a landing shell's hostile fire only happen when the
  world's clock moves. A placement that found no room is not searched again until the ground has moved on .3 units.
- **No per-frame allocation:** a cannon keeps its type's sprites; no key string is built to look them up. Armed hitboxes
  share one physics sync a frame.
- **The dust vacuum** asks what a pickup is, and switches its mover off, once per pickup, not every frame.
- **Still on one frame:** the emergence patch search (a grid scan of the view when the boss's entrance starts, in the
  entrance's slow motion). It could be precomputed per variant if it shows up on a device.

## Risks and things to look at on a device

- **Not played yet.** There is no local Unity here; everything is covered by edit-mode tests in CI and by an offline run of
  the cannon budget. The feel numbers (roll, sweep, rumble, shower, volley pace) are first guesses to tune on a phone.
- **The level songs' beat grids** were fitted by tempo search and not checked by ear (their 10 s windows drift up to about
  100 ms). That is fine for a filter sweep and a one-beat shadow lead; it would not be for anything tighter.
- **The tally on a low boss world** shows as the boss comes out, so it shares the screen with the boss's name card.
- **The dust economy** rises about 23% a planet (about 40% on Desert and Tide).
- **Cannons placed into the view** rely on the dive's clouds to cover their fade-in.
- **A world-space object placed from a ground piece by hand** (`position - Root.position`, not `TransformPoint`) would be
  off down low. Everything new here is parented to a ground-plane holder.

## Tests

- **`AltitudeChangeTest`:** the tuning, the machine (the wind-down, and the low boss order: climb tried, locked, warning
  while low, boss low, lock broken after), the switch, the hooks, and for every planet world through a live pass on the
  real backdrop: one scale on every ground holder, none on the air, pieces at `root + k p`, pinned pieces pinned, the
  ground covering the view on 8 screens, the veil, PAUSE.
- **`AltitudeLowPassTest`:** the 18 types and their art; the shell's size and hit window; the turret's aim and lock;
  **fairness** on 1080x1920, 1080x2520 and 2400x1080 at loop factors 1 and 20; PAUSE holds every shell and nothing is
  replayed; cannons on their ground, on no keep-out or prop, claimed, pinned and grounded at every zoom, graded within the
  backdrop's limits; the score bonus and HUD tag; the roll, the safe roll and the shadow, under PAUSE too; the vacuum; the
  dogfight with the cannons live (only elites, at most 2 and 3, every way in shadowed a beat ahead, **combined fairness**,
  quiet exits); the achievements; DESCENT RUSH.
- **`LowBossTest`:** the live sequence for Desert and Tide and that every other boss climbs; the 15 s and 30 s warnings;
  for **every Desert and Tide variant** over seeded stretches of the loop, the emergence patch on open sand or water, on
  no keep-out, through no prop; the emergence art; the play layer unchanged down low on three screens.
