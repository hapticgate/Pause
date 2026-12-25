# Altitude Change

Right before each planet's boss the ship dives from its cruise altitude to just over the ground and flies a **low pass**: a
short survival and star dust run. Ground cannons shoot up at it, a few elites dogfight it, star dust showers and everything
scores x1.5. Then it climbs back and the boss warning comes up: "we raise up and see the boss incoming". On Desert and Tide the
climb is denied: the ship stays down and fights the Dune-Eater or the Iron Kraken at ground level.

Code: `Scripts/Worlds/Backdrop/` has `AltitudeTuning` (the pass's knobs), `AltitudePass` (the state machine), `AltitudeChange`
(the run's side) and `AltitudeVeil` (the speed lines). `Scripts/Worlds/Altitude/` also has `AltitudeClouds` (the cloud the dive
punches through). `Scripts/Worlds/Altitude/` has `GroundCannonTuning`, `CannonShells`,
`GroundCannons`, `EliteDogfight`, `EntryShadows`, `AltitudeShipFx`, `AltitudeSwallow`, `AltitudeFeel`, `LowBossEmergence` and `DescentDev`.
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

All times are on the **level clock** (`WorldManager.LevelClockSeconds`, 0 to 190 for every ship; a fast ship goes through
the same shape proportionally sooner). The boss warning is 30 s, so it comes up at 160. The pass is anchored to the boss
(`AltitudeTuning` reads `WorldManager.BaselineWorldSeconds`), so when the level grew from 160 to 190 s (user, 2026-12-13:
"make each level about 30 seconds longer") the 30 s went into cruise before the dive and the pass itself is unchanged.

| Clock | What happens |
|-------|--------------|
| 109.6 | "DESCENDING" (2 s) |
| 111.6 | the **dive**, 2.4 s, safe from its first frame to the bottom: the board swallowed by the cloud, the grab (.3 s), the sway and shake building to the punch, two barrel rolls, the nose-down pitch and engine flare, three layers of cloud rushing past, the punch (whiteout, whoosh, kick) at 112.8, wisps; the music sweep, the rumble; **the speed eases down to 20**. Ordinary spawning stops here |
| 114.0 | **low**: the cannon barrage, dogfighting elites, the dust shower, x1.5, at speed 20 |
| 154.0 | **wind-down**, 2 s: "ASCENDING"; the cannons stop, shells in flight finish, the elites break off for good |
| 156.0 | the **climb**, 2.6 s: barrel roll (safe), the clouds run back (lighter), the shadow fades, the sweep, the rumble; the **dust vacuum**; **the speed eases back to exactly what it was** |
| 158.6 | **cruise**: the x1.5 ends, the tally banner (two lines: "LOW PASS" / "+2,340  85 DUST", 1.3 s) |
| 160.0 | the boss warning. No ordinary wave comes in between |

- **Length: 40 s of threat (`AltitudeTuning.ThreatSeconds`), 42 s down low, 47 s from the dive to cruise.** The first cut
  was 21.6 s; the playtest of 2026-11-30 asked for "about 1min", then for "about 45 seconds" with the ship slowed, so the
  level is no longer for it, then "maybe going down 40 seconds instad of 45 is good". The dive starts 5 s later; the end
  of the pass is where it always was (wind-down, "ASCENDING", climb, tally, then the 30 s boss warning). In those 40 s
  the cannons fire in spells of 4 to 6 s with the elites' turn between them (the barrage's ramp runs over the 40 s), and
  up to four elites come through.
- **Speed (`AltitudeSpeed`).** "Speed" is the figure on the HUD: `moveBackGround.speed` x 100, capped at 35. On the dive
  the ship's speed is stored and eased to **20** (the same 20 a boss fight holds): down from a fast ship's, up from a
  slow one's. (A ship under 20 used to keep its own speed; a DESCENT RUSH pass, a few seconds into the level, then held a
  stock ship at HUD 2 for the whole pass: "speed is at 2 vs 20?", 2026-11-30.) Down low it cannot rise: the ramp does not run, a blue atom adds no boost (a boost in progress is let go at the
  dive), and a hit's slowdown does not apply. On the climb it eases back to **exactly** the stored speed and the ramp
  carries on from there.
  - **The level is not longer for it.** The level's distance and clock go on being flown at the stored speed while the
    ship is held slow, so the boss comes when it always did. What is slow is what the pilot sees and feels: the ground,
    the walls, the HUD figure and the score's speed multiplier.
  - **The max-speed x2 streak is paused as it is** while the speed is held: it neither builds nor breaks (a lost heart still
    ends it), and a x2 already earned keeps paying. The descent is the game's doing, not the pilot's.
  - **Desert and Tide:** 20 from the dive through the denied climb, the warning and the fight (which holds its own 20);
    the stored speed comes back on the "ALTITUDE RESTORED" climb after the win.
  - **Nothing leaks:** a PAUSE holds it; DESCENT RUSH LOOP replays from the stored speed; a visit that ends down low lets
    the hold go and the next run or world sets its own speed.
- **Leaving the run mid-pass (`AltitudeChange.LeaveRun`).** Every way out of a run (Replay, Home, the dock, a quit) goes
  through `GameStateReset.Clear`, which sets timeScale back to 1 and clears the dead flag a frame before the scene load
  lands. The altitude change lets go right there: the pass, the speed hold, the spawn hold, the threat, the cues, the music
  duck, the roll -- and the dying scene's set is never stepped again, so a dead run's pass cannot run on through that last
  frame. Its reset puts the plain state back first and guards each part's teardown, so one part failing to let go can never
  leave the rest held into the next run. `AltitudeReplayTest` dies at every beat (the dive, the low pass, the wind-down, the
  climb; on Desert and Tide the "ASCENDING" card, the glitch, "ASCENT DENIED", the warning down low, the low boss and the
  "ALTITUDE RESTORED" climb) and leaves by Replay and by Home.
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
| 127.1 | "DESCENDING"; 129.1 the dive; 131.5 low: 40 s of threat, like every world |
| 171.5 | the wind-down; the bombardment and the elites **keep coming** (user, 2026-11-30: "continue to get bombarded and elites showing up") |
| 172.5 | "ASCENDING" on a climb's card: the lie (the player believes the climb is on) |
| 173.5 | the climb is **tried**: the pull-up starts, a stalled half-roll (safe); the hull noses up, judders, its thrusters sputter; the card is **hacked** |
| 174.3 | **denied**, as a hit (below), and on that frame the line slams in, alarm style: "ASCENT DENIED" over "THE SAND HAS US" (Desert) or "HULL SNAGGED" (Tide); the dogfight gets a fresh wave |
| 175.0 | the boss warning, **15 s instead of 30**, with the ship still low and the **pass still on**: cannons, elites, the shower and x1.5 all continue |
| 190.0 | the boss **comes out of the ground**. The cannons stop, shells finish, the elites break off, the bonus ends, the tally shows, the leftover dust is vacuumed in. The fight runs normally, at ground level |
| after the win | "ALTITUDE RESTORED": a barrel roll and the climb, then the normal lift-off |

- **The denied climb is a hit** (`AltitudeDenied`; the playtest: "doesnt feel as scary as it should"). On the world's
  clock from the instant the lock slams shut, a PAUSE holding all of it:
  - **the hit:** a deep impact and a three-pulse klaxon (`AltitudeSfx.Denied`) over the boss warning's own announce, the
    hit shake (the hard jolt, `HitFeedback`), a firm haptic, and the music **cut** (its low-pass shut to 240 Hz);
  - **the rumble:** once that jolt has rung out the camera keeps shaking for a second, .07 dying away, never over
    `CameraKick`'s ceiling so the board stays readable (the two never add up); haptic pulses every .09 s, firm then medium then light;
  - **the alarm:** three red pulses on the screen's edges, .42 s apart;
  - **the slam:** after .55 s the music comes back all at once, on the song's next beat when it has a clock, with one
    more kick, straight into the 15 s warning;
  - **the ship:** drawn only (the ship and what can hit it stay put): it noses up .16 through the pull-up with a growing
    judder and sputtering thrusters (the flames ride with the hull), is dragged .34 below its spot at the lock, and settles;
  - **the text** (`AltitudeGlitchText`; user, 2026-11-30: "show the assending text first then the jibbrish then dengined"),
    three beats on the banner's own spot, on the world's clock: **the lie** -- "ASCENDING" comes up 1 s before the
    pull-up as an ordinary climb's card (the classic slab and pop-in) and holds; **the hack** -- as the pull-up starts the
    card is corrupted: "ASCENDING" breaks up letter by letter (.2 s), then the lock line decodes in its place, each letter
    cycling random glyphs and locking in left to right, title then subtitle (.24 to .64 s), with the slab flickering and
    jolting, a red/cyan split under the type, and hex, error codes, mojibake and symbol runs ("0x7F", "ERR#41", "SEGV",
    "Ã¶â€", "#%&@", "×÷×") flickering over the safe area on 24 fps ticks with shade bars (the ░▒▓█ look, as
    25/50/75/100 % alpha blocks: the face has no block glyphs), 34 units, full density to .3 s, gone by .6 s; clean by .7 s; **the denial** -- on the lock
    the exact line hands over to the banner, on the same frame as the hit. Only glyphs Orbitron Bold has (its cmap: no
    `^`, no box drawing, no blocks, no `∆`, `¥`, `©` or `¼`); any other face gets ASCII only. A cycling glyph is never
    wider than its letter, so no line outgrows the banner's fit; nothing dims the field. `AltitudeGlitchTest` checks the
    glyphs against the .ttf, the order and the hit's frame, and the fit on five screens;
  - **the banner** slams in with an overshoot and a four-tick glitch (`WorldBanner.Style.Alarm`), fitted to the screen.
  Every strength is a knob in `AltitudeTuning` (`Denied*`, `Stall*`). The game has no reduced-motion setting: the shake
  and the red flash are `HitFeedback`'s (`HitFeedback.Enabled`), the vibration is SETTINGS > VIBRATION's, and
  `WorldBanner.ReducedMotion` is there for the banner's glitch if a setting is added.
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

The playtest: "too slow feels like a bloon ball coming at you". With `h` = time since launch / flight time:

- **flights are .7 to .9 s** (they were 1.4 to 2.4), never under .55 s on any loop;
- **perspective growth:** drawn size = `1 / (10 - 9c)`, `c = 1 - (1-h)^2`: 1 / its distance from the camera, the
  distance closing fast and easing in at the ship's row: .1 at the muzzle, a sixth a quarter of the way, a third
  half-way, and no balloon at the end (the playtest: "the cannons do get too big when they hit same altitude as the
  ship"). Its full drawn size is its hit circle's width **capped at .8** (`DrawnSize`; the hull is about .98 across), so
  a heavy shell is at most ship-sized and a single round smaller; its burst blooms x1.5 at most. It flies a straight
  line from the muzzle to its landing point, **nose first** (a depth charge tumbles end over end), with a two-copy
  **streak** behind it;
- **the rounds** (the playtest: "they are large blue bubbles ... i want them to look like more realistic"): each type has
  its own round in `Altitude/<world>_round_<n>` (4 x 64, drawn by a script, nose up): dark metal casings with a hot
  glowing tip and a tracer -- a slug for the heavy long guns, a slimmer tracer round for the trackers, a striped-fuze
  flak shell, a finned mortar bomb for the batteries (the fins turn), and a squat hazard-banded canister for Tide's Depth
  Charge Thrower -- in each world's metal and glow (Tide naval grey with brass bands and a teal tracer). The old
  `_shell_` strips are kept, unused;
- **a shadow the whole flight:** a soft dark disc on the ground under every shell. It starts 1.1 units down-right of the
  shell (the light is upper-left) and faint (10%), and closes on it and darkens (to 42%) as the shell comes down onto its
  point. It goes with the burst;
- **it can hit only at its dangerous moment**, `h >= .971` (`GroundCannonTuning.HitFrom`; not read off the drawn
  size), until .07 s after arrival. On a .75 s flight the shell is harmless for .73 s and can hit for .02 s plus the
  impact frame;
- **flak airbursts:** every flak fragment, and every third volley of the other guns, **bursts in the air** at the ship's
  row instead of coming down: a flash, a dark smoke puff that hangs 1.3 s and drifts down with the board's scroll, and a
  quick shrapnel ring. A burst hits only within **.26** of its point (`BurstRadius`; a shell's is .3 to .44), in the
  same short window, and goes through the budget like any shell. A shell the budget takes out of a volley still leaves
  its tube, as a harmless burst half-way up; a dud (the last word) bursts where it is. The bursts are pooled (24 at
  once): nothing is allocated per shot;
- its hitbox is an "Enimey" trigger circle at the landing point, on only while it is lethal, so a hit goes through
  `collisionDetection` like any other (hearts, shield, invulnerability, the safe roll);
- like every hostile shot in the game it goes through hostile fire (`FriendlyFireSources`; user: "ofc the cannons can
  cause friendly fire too"): a shell that lands on another enemy destroys it (its blast, the FRIENDLY FIRE word) and pays
  the pilot nothing; an airburst does the same within its radius; an elite that flies through a landing shell or a burst loses one heart, never more (its grace), and one
  brought down dies as an elite does (counted, its fixed elite reward, as for every hostile-fire elite death); the boss
  and its parts are immune. The elites see shells coming: each landing point is a threat to their evasion
  (`EliteEvasion`, `Kind.Shell`), live in the shell's hit window. `CannonFriendlyFireTest` holds all of it, and an airburst's reach (.26) and its hostile fire.

### Elites crash into the cannons

The playtest: "when we kill elites elites should crash down into the cannons to disable them", and again, because it
was hardly ever seen: "when elites are shot down they shrink in size and fly down into the cannon and crash into the
cannon while smoking and cause cannons to disable". The first cut only steered a wreck onto a cannon within 1.7 of where
it would have fallen on its own (.95 s), and the cannons are few and far apart, so most kills fell on open ground
(`AltitudeLowPassTest` WreckOdds logs the old rule's rate over the real pass next to the new one's: `[LOWPASS] ODDS`).

Every elite the pilot shoots down (`EliteShip.Died`, the pilot's own kills; a shell's, a rail's or a crash's kill
never counts) while a live cannon is on screen -- in the low pass, or in the dive once the cannons are seeded -- falls as a
wreck, and **about 40% of them** go down onto a cannon (user, 2026-12-13: "killing elites on low rides gives about 30 - 50 %
chance to kill a connon on the floor vs garenteed like it is right now"). The chance is
`GroundCannonTuning.EliteCannonKillChance` (.4; tune within .30 - .50), rolled per kill on the wrecks' own seeded stream
(`GroundCannons.SeedWreckRoll`; the placement rng is untouched). A **miss** still falls the same way (burning, smoking, its
death small) but crashes on open ground where it would have come down on its own (a medium blast), and the cannon fights
on. A **hit** goes down onto one: the **nearest on screen** to where it was shot down, one ahead of the ship counting 1.6 nearer, one
another wreck is already falling onto only when there is no other (a wreck whose cannon is wrecked under it steers for
another). Only with no live cannon on screen does it crash on open ground (a medium blast).

How it reads, over **1.6 s**: its own hull, darkened, shrinking away from the camera to .3 of its size (perspective),
spinning, a fire flickering on it (the world's muzzle-flash cells) and a thick smoke trail with embers in it (its own
pool of 112 puffs, so it never steals the airbursts'), on a visible **curve** -- out along its momentum and bowed to one
side, then hooking in onto the gun, whose place it follows as the ground rides. Where it was hit the elite's own death
goes small (a small blast, no break-up, no debris, no death strip: the hull is what falls). On the cannon: a large
explosion of the world's kind, a burst flash and shrapnel ring, a smoke billow, a camera kick and the explosion's sound;
the cannon is **dead for the rest of the pass** -- charred, knocked askew (-11 deg) with its turret slumped, a scorch
round it, smoking steadily; it never turns, glints or fires again, its shells already in the air carry on, the ones
still in its tubes never leave. Every piece is existing art; everything is pooled (4 wrecks, their fire, 112 smoke
puffs): a kill, a fall and a crash allocate nothing, and nothing has a collider, so the pilot's weapons never touch a
cannon. `AltitudeLowPassTest` (WreckCrash, WreckOdds, WreckChance: the band, the seeded rate, a miss leaves the cannon
alive, a hit disables it as before) holds it; `EliteCrashPreview` renders it (Ember v2, Tide v3).

### The warnings are subtle

The playtest: "their warnings are too obvious". The long swing-and-lock, the laser dot and the full-flight reticle are gone.

1. **Every turret looks at you** (the playtest: "this cannon is not really following"): its aim point follows the ship
   and the turret turns on its base after it, long guns and tube batteries alike. Only the turret turns: the pad, the
   base, its outline and the contact shadow stay put; the turret's own outline, flash and beacon are its children and
   turn with it, and the flat-fill outline and the rim light do not depend on the heading. The turn is **heavy**: 140
   degrees a second at most. While it turns it is drawn in **16 headings** (22.5 degrees apart): a point-filtered
   sprite turned a little every frame crawls pixel by pixel, a stepped one reads as a geared mount ratcheting round, and
   there is only one drawing per type (pre-rotated frames would mean new art). Through the glint it is drawn at its
   exact heading.
2. **The glint** (.25 s): the cannon that fires next flares white at its muzzle tip. That is the whole tell at the cannon.
3. **Fire:** it **snaps** onto where the ship will be .18 s on (a slight lead, capped; a ship that turns is not there)
   and stays locked there until its salvo has left. Every shell leaves the **barrel's tip** (`CannonDef.Muzzle`: .66 of
   the base's width from the pivot for a long gun, .25 for a tube battery, measured on the art) along the barrel, with a
   flash at the tip and a **kick** of the whole turret back along the barrel (.07 of the base's width, settled in .14 s).
   **It fires like its art** (user: "make sure each cannon will fire like their art, 3 heards 3 shots at a time"): each
   salvo goes out in **volleys**, one shell from **every tube** at once, each from its own mouth (`CannonDef.tubes`,
   counted and placed on the art's glint frame): one for a long gun, two for the Hail Battery's twin barrels, three for a
   triple battery, four for a quad. A salvo is rounded up to whole volleys, and the volleys go **tubes x the shot gap**
   apart (`VolleyGap`, the reload), so a battery of three puts out the same shells a second as three single shots.
4. **The landing marker:** small and faint (at most 42% opaque), the shell's true size, only for the last **.3 s**;
   white-hot while the shell can hit.

### The barrage

The playtest: "back to back the cannons shooting like crazy at you", then "even faster ... .05 to .1".

- **Cadence:** shells leave **.1 s apart at the start of the pass and .05 s apart at its end**, across every cannon
  combined (10 to 20 a second inside a spell; roughly 350 to 500 shells in the 40 s).
- **Salvos are shapes with a way out**, laid whole, from the cannons in the firing band in turn: a strafing column
  through the led point (the long guns: sidestep it), a row running off to one side, a slanted walking line, a wall with
  one gap, a ring round the ship (hold your ground), a fan of flak fragments. They grow by half over the pass.
- **Spells:** 4 s of fire early, 6 s late, then the guns hold: .6 s, or the elites' turn (2.4 s after the air clears)
  while an elite is in the fight. Salvos from different cannons overlap in the air, in one pool of 48 shells.
- **The sound has weight** (`AltitudeSfx`, PixelLab takes, in `Resources/Audio/Altitude`): a deep BOOM (four takes,
  pitch varied, at most one every .09 s through four voices) that arrives **after** the flash: .12 s for a cannon by the
  ship up to .35 s for one 8 units away, quieter and duller with distance, with a small camera kick as it lands; a
  whistle with each shell; a crump on landing; and a rumble bed under the whole spell. Pending booms are stepped with the
  world's clock: a PAUSE holds them.

### 18 types

`T` = long gun (one long barrel), `F` = tube battery (a short block of tubes); the number after it is its tubes, one
shell each a volley. Every turret turns after the ship.

| World | 1 | 2 | 3 |
|-------|---|---|---|
| Frost (ice) | Icicle Lance `T1`: a strafing column of 4 heavy shells | Hail Battery `T2`: flak into a fan of 5 | Rime Mortars `F3`: a row of 4 |
| Verdant (vines, seeds) | Seed Mortar `T1`: a strafing column of 7 | Spore Burst `T1`: flak into 6 | Thorn Vine `F4`: a slanted walking line of 6 |
| Ember (fire) | Magma Mortar `T1`: a column of 4 heavy shells | Cinder Flak `T1`: flak into 5 | Slag Triple `F3`: a row of 4 |
| Tide (water) | Depth Charge Thrower `F3`: a ring of 8 round the ship (hold still) | Water Spout `T1`: a column of 4 heavy shells | Brine Battery `F4`: a wall with one gap |
| Storm (neon, lightning) | Tesla Coil `F3`: a row of 4 | Ball Lightning `T1`: a strafing column of 7 | Neon Flak `T1`: flak into 5 |
| Desert (sand, glass) | Sand Mortar `T1`: a column of 4 heavy shells | Glass Flak `T1`: flak into 6 | Dune Battery `F4`: a slanted walking line of 6 |

### Fairness

- **The walker.** The measure is a walker slower than the ship: 5 u/s (the ship flies 7, and its pilot can PAUSE and
  blink besides), knowing a landing point only .33 s before the impact (the .45 s it can be read, less a .12 s
  reaction), walking to the nearest spot of the lane that no landing point it knows covers.
- **The budget (when a salvo is laid).** The walker flies the whole pool, what is in the air plus the new salvo, from where
  the ship is. A new shell that would hit it is dropped; so is the new shell that pushes it into an older one. A dropped
  shell still leaves its tube (every volley is one shell a tube) as a harmless airburst half-way up.
- **The last word (when a landing point becomes known).** Salvos overlap and the pilot is not the walker, so every shell
  is checked once more .33 s before it lands, from where the ship **really** is, against everything known. A shell the
  walker could not get away from is a **dud**: it bursts in the air and never lands. So what lands can always be dodged
  from where the pilot actually is.
- **Measured** (offline, the game's own code: six worlds x three lanes x loop factors 1 and 20, a 60 s barrage each,
  about 21,000 shells a row): **0 hits** on a walker at 5 and at 5.5 u/s; **about 2% of shells dropped by the budget and
  under 1.5% duds** (the target was under 25%: the shapes do the work, not the dropping). The development log prints the
  figures of every pass: `[Altitude] low pass over on <world>: cannons placed ..., shells fired ..., dropped ...`.
- **Later loops:** flights shorten by 1% per loop factor, never under x.8 or .55 s.
- **Turns.** No elite attack starts while a spell is in the air, and no spell starts while an elite's attack or its fire
  is live; after a spell has landed the cannons wait 2.4 s while an elite is in the fight, and once an elite has attacked
  the next threat is a spell. Half a second of breather follows each. So the densest fire and an elite attack never
  overlap and cannot combine into a spot with no way out.

### Seen on the ground

The playtest: "i dont see the cannons anywhere". They were there and firing (the live path is now tested end to end, and
the log line above answers "did they spawn?" for every pass). The cause was contrast: a house-sized piece (27 to 44 px of
an 896 px tile, the sizes asked for) drawn at the ground's own grade on busy painted ground, with every bright cue saved
for a telegraph that was mostly in the play layer. The sizes stay; what changed is contrast:

- a **crisp outline** about 2 px wide round the base and the turret: ink on the lit grounds, a rim of light in the
  world's colour on the dark ones (Ember's crust, Storm's night decks), where ink would not show;
  drawn with a flat fill (`Shaders/Resources/AltitudeFill`), since a sprite's tint only multiplies its own colours;
- the **turret lit** 70% of the way from the ground's grade to full light, brighter while it glints and fires;
- **streaks in the world's colour** behind every shell, so a dark shell on dark ground still draws a line of light;
- a **beacon** in the world's colour blinking on every emplacement (.22 s every 1.1 s), which flares into the glint.

## Dogfight elites (`EliteDogfight`)

During the pass the only air enemies are the world's own elites, flown dogfight style.

- **How many: 2 on screen at most, 4 in a pass.** Two is the most that stays readable next to the barrage, and only
  one of them may be attacking at a time. Four over the 40 s lets a pilot who shoots them down meet a new one about
  every ten seconds (the cap stays four: 45 s to 40 s would be 3.6), and keeps the pass's elite score (4 x 100 x the chain, x1.5) a bonus, not a farm.
- **In:** from a side, the top or from behind (below the view, up the flank away from the pilot). It can be shot as soon
  as its hull is in the view; its body only counts (and its attacks start) once it is at its station.
- **Engage:** its own brain flies it and its own attack fires, as in any elite fight.
- **Break off:** after its attack (or 5.5 s without one) it makes a diving pass across the view and out, loops round for
  1.3 s, and re-engages from another edge.
- **Out:** at the wind-down, or when a low boss comes out, every one leaves for good with **no escape penalty**.
- **Rewards:** shootable, paid as usual, x1.5.
- An elite in play when the dive starts sinks into the cloud with the rest of the board (`AltitudeSwallow`); the pass brings its own. The director's own timer stands still for the pass.

It is built on the existing hurt-and-hide machinery (off the board, back from elsewhere), so nothing about an
elite's fight changed.

### If it looks in the fight, it can be hit (`EliteShip.Reach.cs`)

- **Hittable** (guns, drones, ultimates, the pause blink; health bar shown): in play, and on the way in, breaking off, leaving,
  boosting away or a roamer over the rails, while its hull is in the view; a lift-off from half way (`LiftHitShare`).
- **Not hittable:** off the view, parked, the first half of a lift-off and the bottom of a DiveLoop. There it is drawn small,
  hazy and behind gameplay.
- **Contact** is unchanged: it rams, and rails, bodies and hostile fire hurt it, only once it has joined (`ContactLive`).
- A kill in any of these phases is a full kill. A hit on the way in or out flinches it without changing its path.

### Shadows as warnings (`EntryShadows`)

Every way in, first entries and re-engagements alike, casts the elite's **ground shadow a beat before** it is on the
board: its own silhouette, dark, running in along the path it will fly. A beat is one beat of the level song (below), or
.5 s without a clock.

## Rewards

- **Star dust shower: x1.71** while low (the first cut's x4 was "too much"; a boss fight is x3; x1.65 over the 45 s
  pass, raised so the 40 s pass pays the same). Over the 42 s down low that is about 30 extra "dust seconds": **about
  +10% star dust a planet** on a world worth about 310 (the 190 s level plus 40 s of boss at x3; +11% on the old 160 s
  level). A low boss world's pass runs 15 s longer (its warning), about +13% there.
- **Score x1.5** on what the pilot earns down low: distance, kills, elites, star dust, atoms, blinks. It **adds** to a x2
  streak carried into the dive (user, 2026-11-30: "make 2+1.5 = 3.5x"): **x3.5** with the x2, x1.5 without it (they used to
  multiply, x3). One combined factor (`ScoreMultiplier.FactorFor`), applied once inside `RunScore`, after the chain and speed
  cap; `RunScore.LowBonusPoints` is what the pass added over the x2 alone. A heart lost down low ends the x2 (x1.5 from
  then); a x2 still held after the climb pays x2 again. Boss, world and danger bonuses and every penalty are never scaled.
  No leaderboard rule or field changed.
- **HUD:** an amber plate in the read-out's SCORE row, in the x2 plate's slot (user: "on low altitude you cannot get 2x for
  max speed so replacing that spot makes most sense"): "x3.5 LOW" or "x1.5 LOW", the x2 plate hidden while it shows. 19
  units where it fits beside the score with its punch, else 17, else it drops a line to the PAUSES row's right end (LOOP n
  yields for the pass), like the NEW tag drops when its row is full. The panel never moves or resizes (ScoreHud.LowTag).
- **Dust vacuum:** during the climb every star dust on screen flies into the ship. It pulls dust only and is not a magnet
  (no combo, no fusion, never cuts a real magnet short).
- **Tally:** two lines, "LOW PASS" over "+2,340  85 DUST", as the ship levels out, gone before the warning's text.
- **Every banner fits the screen** (`WorldBanner.Layout`): the card, its border and its overshoot stay inside the safe area
  on every phone and tablet; a long line shrinks, then wraps. `AltitudeBannerFitTest` holds that for every altitude banner.

## The descent (`AltitudeClouds`)

The playtest of #615: "when descending it still doesnt fully feel like descending, make the descending animation last at least
2 seconds with clouds". The dive already took 2.4 s; what did not read was the drop: a x1.4 smootherstep zoom under a soft
painted deck at .55 alpha. The dive stays 2.4 s (`AltitudeChangeTest` holds 2.0 to 2.4, measured on the live pass) and now
reads as falling out of the sky through cloud:

- **Three cloud layers** lie between cruise and the ground, 15 banks in all (6 far, 5 mid, 4 near). They condense under the
  ship over the last .6 s of "DESCENDING"; as it drops they rush **up and outward** past the camera in perspective (size and
  distance from the centre both go as 1 / the bank's distance), the near layer first (.40 of the dive), then the mid (.51),
  then the far (.62), so the layers separate as the ship falls. A bank **thins as it grows** (its alpha, from 2.2x to 6.2x
  its size), and is drawn over the ship once it is 2.6x its size (it is going past). The ground's own scale is unchanged (one factor for every ground holder: every keep-out holds).
- **The punch** at .5 of the dive (1.2 s in): a world-tinted **whiteout** (peak .62, about .3 s wide: the ship and its
  shots stay visible), a **camera kick** of .045 (`CameraKick`), and a **whoosh** (the Dove's gust take,
  `Audio/Ultimate/Dove/gust_v2`, pitched to .78; `AltitudeSfx.Whoosh`), started at .36 so its swell lands on the punch.
- **After it** the ground is clear and small crisp pixel **streaks** (10, pooled) stream off the edges of the view, into the
  first .7 s of the low pass: the mix's fast, near-camera part (speed and parallax; never a bank).
- **The pull** (playtest of #615, again: "gravity pulling... something scary in the middle of a fight as enemies disappear
  in the clouds as player is pulled down into lower altitudes shaking left and right barrel rolling"). On the dive's own
  2.4 s, a PAUSE holding every part (the danger card that names it, "GRAVITY WELL", is the banner's, from the dive's first
  frame):
  - **the board is swallowed** (`AltitudeSwallow`): every hazard and elite is taken off on the dive's first frame (as a
    planetfall clears it, without the blasts, nothing paid), the hostile shots fizzle (`ShotPop`) and the area hazards go.
    What was on screen is seen sinking instead: a ghost of each (its own sprites) shrinks away toward the view's middle,
    drifts down, steps through the cloud's tones in five steps and, a third of the way in, drops under the cloud banks so
    the near bank covers it; gone in .9 s. 48 pooled renderers, built while "DESCENDING" is up; no collider, no script;
  - **the grab** (0 to .3 s): the hull yanked .3 down (half given back), the engines sputtering, a camera kick (.05) and a
    firm double haptic. No steering at all;
  - **the shake**: the hull sways left and right (.14 at 3.1 Hz, tilting with it) and the camera shakes (up to .06, under
    `CameraKick`'s .07), both building from the grab to the punch through the cloud (1.2 s) and dying away to the bottom;
  - **the rolls**: a full barrel roll as the grab lets go (.3 to 1.2 s), and at 1.32 s a second one, a full roll or a
    half-roll wobble (to 110 degrees and back, .7 s), each its own random way;
  - **gravity has the ship**: after the grab the pilot only drifts it toward the finger at .9 u/s (it flies 7 when free),
    with no pause-jump (`AltitudeChange.PullStep`, read by `movePlayer`); a finger still down when it lets go glides back
    under it;
  - **the sound**: a low rumble (the bed's own take on its own voice, `AltitudeSfx.Pull`) rising in level and pitch (.62 to
    1.3) from the grab into the whoosh at the punch, then cut away; the haptics are the grab's double, a building rumble
    and a firm triple on the punch.
  The climb stays lighter: no grab, no swallow, one roll, the clouds backwards and a small bump (.02) through the deck.
- **The ship:** the hull noses **down** (drawn up to 14% shorter at the middle of the dive)
  and its **engines flare** (the plumes up to x1.6, `AltitudeShipFx.EngineFlare` in `ShipThruster`); the climb noses it up
  (8% longer) with a lighter flare. All drawing, by the roll's stand-in: the ship's root is never touched.
- **The climb** plays the same banks backwards and lighter (whiteout .4, a softer whoosh, no kick): they come down over the
  view, close in under the ship and are left below. "ALTITUDE RESTORED" gets them too.
- **Safe:** `AltitudeChange.DiveShield` -- nothing can hit the ship from the dive's first frame to the bottom (the roll
  covered only its first .9 s); read by `collisionDetection` beside the roll's shield.
- **The cannons** are seeded at .44 of the dive (was .35), as the near banks go by and the whiteout comes, and have faded in
  (.7 s) by .74, before the ship levels out.

**Art (1.3.0, user: "i like these clouds ... i dont like these clouds ... use the first clouds i showed you for around the level
and for gravity rush ... and for gravity pull maybe a mix of both"):** every bank is the world's **own soft painted cloud**,
the banks of its ceiling (the deck the planetfall drops through, `cloud_bank_*` in its `weather` atlas) and its wisps
(`cloud_wisp_*`), drawn in the world's own ceiling material (its grade and alpha thickening) and tint
(`BackdropDirector.SoftClouds`): Storm's thunderheads, Frost's snow cloud, Desert's dust haze, Tide's sea mist, Verdant's
spore cloud, Ember's ash. Borrowed from the live backdrop, never copied: no texture is made or read for them. The script-drawn
pixel banks (four-tone lobes, Bayer dither, dissolve steps, hard drop shadows) are gone. The only crisp pixels left are the
dive's streaks and the whiteout's texel (one 16 x 40 atlas a world); the whiteout, the streaks and the swallow's sink take the
entry cloud decks' tones (`EntryClouds`). The painted planetfall decks (`AltitudeVeil`) only brush a denied climb; the veil
keeps the speed lines.

**Sorting:** a bank below the ship at -17..-15 (over the backdrop, under the weather); going by it, the wisps and the whiteout
at 48..51 (over the ship and the elites, under the bullets, floaties and every HUD sprite): the HUD reads through the move.

**Cost:** everything is pooled; a frame moves, scales, tints and re-sprites 15 banks, 10 wisps and the whiteout and
allocates nothing (`AltitudeChangeTest`). A PAUSE holds it all as a still frame.

### Clouds at the ship's height

User, 2026-12-01: "since we are so high have the ship pass clouds on the same plane sometimes, like when we rise up above the
clouds from ascending, have the clouds stay and drift away slowly vs just disappear ... and sometimes just in general have the
clouds be there". These are the world's own soft painted banks out at the ship's altitude (`AltitudeClouds`' air banks, the
same pool, kept for the whole planet visit). They are **not** the cloud shadows (`CloudShadowLayer`: clouds far above, seen
only as shadows on the ground), which are unchanged.

- **The linger.** The climb (the scheduled one, a forced one, the way out after a low boss and its ALTITUDE RESTORED) no
  longer clears its banks away at the top: it leaves them a little thinned, and they stay below the ship,
  scroll slowly down with the world (`LingerFall` .06 view heights / s for the far layer, x1.4 / x1.9 for the mid and near
  ones: parallax), drift sideways on a shared breeze at each bank's own pace (`LingerDrift`), and fade out: the near layer over 5.6 s, the far one over `LingerSeconds` 8. Still there 2 s after the climb, gone by about 8.
  The boss coming out or the run ending hurries what is left off in .6 s.
- **The cruise banks.** At cruise, now and then a group drifts by, sized to the view (a bank is .6-1.2 of its half width
  across, not a puff): 3-4 banks under the ship (.7 alpha: the ground reads through, crossing the view in 9 s), 2-3 of the
  world's wisps at the ship's height (.3 alpha, 6.5 s) and, in 40% of groups, a big near bank the ship flies
  across (.34 alpha, 4.8 s, laid on the ship's lane). One group every 25-45 s of calm cruise, start to start; the first 10-30 s into the visit. Each world's own
  cloud: Storm's thunderheads, Desert's dust haze, Ember's ash, Frost's snow haze, Tide's sea mist, Verdant's humid cloud.
  None in Space.
- **The rush groups** (the gravity run down low): from 3-5 s after the pull, one every 7-11 s until `RushRoom` (5 s) before
  the wind-down or the boss warning: 2-3 banks at .5 alpha sliding by fast (3.4 s across) **under the ground cannons**
  (`RushUnderOrder`, low mist over every backdrop layer: never hiding a gun) and, in half of them, one faint wisp at the ship's
  height (.22, 2.4 s). They thin out in .5 s when the run ends (wind-down, boss, card); `AltitudeAirCloudsTest` (Rush).
- **When.** A group shows only through calm cruise: a live planet level, at cruise (or back at cruise after the pass), no
  danger card, no glitch card, no boss warning, intro or fight, no entry, transition or way out. It starts only with
  `CruiseGroupSeconds` (12 s) of room before the dive's warning and the boss warning. A group under way when one of those
  comes thins out in `CruiseOutSeconds` (.5 s); the dive and the climb take the pool back.
- **Readable.** Nothing is drawn over play: the banks under the ship sort with the dive's below-ship banks (-16), the ones at
  the ship's height at `ShipPlaneOrder` -9 (over every backdrop layer and those banks, under the weather at -8, the hazards,
  the elites, every enemy, shot, shell, pickup, the ship and the HUD). The hull and the pickups share sorting order 0, so a
  bank drawn over the ship would be drawn over the star dust too: the ship passes over its height-mates, never under them.
  At the ship's height nothing is more opaque than `ShipPlaneAlphaCap` .35. No damage, no collider.
- **With the cloud shadows.** The two layers together cover at most `AirCoverCap` .65 of the view (the shadows' cover sampled
  four times a second; the banks fade out of the way at `AirYieldPerSecond` and come back under `AirCoverResume` .58), and a
  group waits while the shadows alone already take most of that. A bank never sits on the ship while a cloud shadow is on it
  too: it fades out of the way as the two come within `AirShipMargin` of each other, and goes at once if the ship darts
  under both.
- **Cost.** No new texture or renderer: the 15 pooled bank renderers and the backdrop's own weather atlas, made a moment
  ahead of the first group (or with "DESCENDING"); a frame allocates nothing (`AltitudeAirCloudsTest`); scaled dt, so a PAUSE holds
  it. The knobs are in `AltitudeTuning` ("clouds at the ship's own altitude").

## The gravity run (1.3.0)

The low section from **the pull** (the dive's first frame) until **the boss approach** (the wind-down's "ASCENDING"; on a
low boss world the denied climb's "ASCENDING") is an adrenaline rush. `GravityRun` owns the window (`Pulling`, `Active`,
`ElitesHeld`); every number is in `GravityRunTuning`.

**Clouds come in first.** Over the last `CloudBuildSeconds` (1.6 s) of "DESCENDING", `AltitudeClouds` builds the cover:
held wisps first (the first 40 %, up to alpha .55), then the banks condensing thin to thick from 25 % of the build while
they grow to 1.7x. Only once the cover is up does the pull start and the board sink into it (`AltitudeSwallow`).

**Elites: always engageable down low.** Root cause of "unkillable" elites: the dogfight's break-off cycle
(`EliteDogfight.Fly` -> `EliteShip.BreakOff` -> Hide: then untouchable, off the board for the loop, shadow and re-entry) kept each
elite out of reach 40-55 % of its time; the last-heart hide, the timed retreat (`engageLeft`), Verdant's roamers going
offstage and shield links / plates against 1-heart drone bolts did the rest, so the pass wound down before they died. Down
low (`EliteShip.RushHeld`) none of those apply: no break-off, no hide, no retreat, no roaming offstage, held under
`ReachTop` (.72 of the view), the guns hit it x`GunEliteDamage` (2) through its shields. During the pull every elite leaves
quietly and starts no attack; it can still be shot while it is on screen.

**Rewards** (exactly inside the window): star dust x3, every atom kind x2 (clocks run x2, every 2nd atom charged to the
planet's allowance), drone fire rate x1.5 (`FloatieTuning.Cooldown`).

**Feel:** a warm amber edge vignette pulsing on the song's beat, the song's pitch x1.05, a light heartbeat haptic every 2
beats, the speed lines held brighter (.22).

**Rush guns:** removed in 1.3.0 before release (user: "normal attoms and drone upgrades is enough"). The gravity run has no
pickups of its own: its rewards are the x3 dust, x2 atoms and the faster drone guns.

**Cannon varieties.** A 4th cannon per world (24 types), all long guns, each through the same budget:
Rail (Frost "Glacier Rail", Tide "Harpoon Rail": a .6 s glint, then 4 slugs on one point .22 s apart),
Cross (Verdant "Bramble Cross", Storm "Arc Cross": a 9-shell X round the led point, centre first, arms two steps out),
Bracket (Ember "Caldera Bracket", Desert "Dust Bracket": two ranging pairs either side, the killing shell .32 s later).
Every pass places the run's gun second (`GroundCannonTuning.TypeAt`: 1, 4, 2, 3). Art: PixelLab, `Altitude/<world>_cannon_4_base|turret`, `<world>_round_4`.

**One cannon family (1.3.0).** All 24 types are redrawn on PixelLab in the 4th types' style (each generation given its
world's 4th-type sprites as the forced palette); a battery's tubes are drawn onto its housing at exactly `TubeX`. Every turret
strip is `TurretFrames` (8) cells of 192: idle, hum, aim, charge, glint, fire, cool, wreck (`GroundCannonTuning.Frame*`).
A turret HUMS at rest (`HumOn` of every `HumEvery` s), lights its sight while slewing after the ship (AIM: turning faster
than `AimTurnRate`), winds up through its own glint (CHARGE for `ChargeShare` of it, then GLINT -- the Rail's long
.6 s tell included), FIRES (the cell's own 3 px kick plus the pixel-snapped `RecoilKick`, the flash, a smoke puff off the
mouth), COOLS (`CoolSeconds`), and is a charred bent WRECK once an elite crashes on it.

**The tell is the shot.** Through its glint a turret's aim point IS the led point (`CannonAim.Lead`, every frame) and the
barrel turns onto it at `TurretTurnRate`; the salvo is laid along that barrel (where its line crosses the led point's row,
`GroundCannons.AlongBarrel`), so the barrel that glinted is the barrel that fires. Only a barrel more than `LayMaxSlack` off
is laid onto the led point.

Tests: `GravityRunTest` (`make test-fast SUITES=GravityRunTest`).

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
- **Haptics** (`AltitudeFeel`): one pattern per move. **The dive:** a building rumble, light taps far apart closing up into
  medium then a firm buzz as the ground rushes in, and a last thud as the ship bottoms out (16 taps over 2.4 s). **The
  climb** (the ordinary one, a forced one, and "ALTITUDE RESTORED"): a lift, a firm double kick as the thrusters light,
  then medium and light pulses spreading out (8 taps over 1.15 s). **The denied pull-up** starts with the same ignition
  kick, cut .1 s before the lock: from the lock the hand is `AltitudeDenied`'s alone and no move's tap lands while it
  runs. Plus the jolt of the boss breaking the ground. SETTINGS > VIBRATION turns all of it off.

## Achievements (in game only, like Target Practice)

| Id | Name | Tier | How |
|----|------|------|-----|
| `low_treetop_flyer` | Treetop Flyer | Silver | fly a whole low pass without losing a heart |
| `low_dust_skimmer` | Dust Skimmer | Bronze | collect 500 star dust during low passes (lifetime) |
| `low_into_the_maw` | Into the Maw | Gold | destroy the Dune-Eater or the Iron Kraken down low |

No Play Games or Game Center row, no id, never reported. The stores still have 69.

## DESCENT RUSH (developer)

Settings > developer section, beside BOSS RUSH, and under the same rule: developer mode only (editor, development and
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
3. **Atmospheric cover during the move: chosen.** The cloud banks (`AltitudeClouds`, above) are thickest and the whiteout
   peaks at the middle of the dive, exactly where the zoom changes fastest. (The first cut used the planetfall decks, soft
   painted art at .55; they now only brush a denied climb.) The planetfall speed lines run down the sides and stay faint
   (.1) while low. The veil is loaded asynchronously when the warning comes up and released after the climb.
4. **Extra close-up detail layers: not done.** Generated detail would fight the hand-painted ground and the user's
   story-first rules for backdrops. Better to paint 2x masters (option 2) if more depth is wanted.

Previews compare the same patch of ground at cruise and low at 1:1 phone pixels (`altitude_change_quality_*`).

## Settings

- `AltitudeTuning.Enabled`: the global switch. False ships it dark: nothing dives, every hook reads 1, no cannon, no
  dogfight, the ordinary 30 s warning everywhere, and a pass already under way climbs straight back out.
- `AltitudeTuning`: `Plans` (per world: `lowZoom`, `diveAt`, `climbAt`), `MaxScale`, the move and cue timings,
  `LowDustRate`, `LowScoreMultiplier`, `LowBossWorlds`, the stall and the 15 s warning, the roll, shadow and sweep numbers.
- `AltitudeTuning` also holds the pass length (`ThreatSeconds`), the denied climb's strengths (`Denied*`, `Stall*`) and the
  guns' weight (`BoomDelayMin/Max`, `BoomFarDistance`, `BoomKick`, `ImpactKick`).
- `GroundCannonTuning`: the 18 types, the barrage's cadence (`ShotGapStart/End`), spells and lulls, the glint, the lead,
  the shell's grow curve and hit window, the marker, the budget's walker and its sight, the emplacement's size, grade,
  outline, beacon and orders.
- `AltitudeSfx`: gains, voice limits, the boom gate, the far boom's gain, cutoff and pitch, the rumble bed.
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
- **The barrage is pooled:** 48 shell slots (shell, two streak copies, marker disc and ring, hitbox) built during the
  warm-up, a fixed pool of pending booms, pooled audio voices (4 booms, 3 whistles, 4 crumps, one looping bed). A shot
  allocates nothing (asserted in `AltitudeLowPassTest`), the fairness walks run on one scratch pool, and at 20 shells a
  second the game plays at most one BOOM every .09 s with the bed carrying the density.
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
- **The descent's clouds** have not been seen on a device: the bank sizes, the whiteout's .62 and the over-the-ship sorting
  (it assumes the ship is on the Default sorting layer) are first guesses.
- **A world-space object placed from a ground piece by hand** (`position - Root.position`, not `TransformPoint`) would be
  off down low. Everything new here is parented to a ground-plane holder.

## Tests

- **`AltitudeChangeTest`:** the tuning, the machine (the wind-down, and the low boss order: climb tried, locked, warning
  while low, boss low, lock broken after), the switch, the hooks, and for every planet world through a live pass on the
  real backdrop: one scale on every ground holder, none on the air, pieces at `root + k p`, pinned pieces pinned, the
  ground covering the view on 8 screens, the veil, PAUSE; **the descent** (Tide, Storm, Desert live: the dive at least
  2 s, the clouds built before it, three layers under the ship then past it, one whiteout, whoosh and kick at the punch,
  wisps after, all gone low, the lighter climb and its banks lingering at cruise, the dive shield; every world's cloud its own soft painted cloud; no allocation
  a frame; PAUSE holds the banks).
- **`AltitudeAirCloudsTest`:** the linger after a climb on Frost and Tide (still drawn at +2 s, drifting down and sideways,
  gone by +10 s, below the ship) and held by a PAUSE; on every planet the cruise cadence (the first group 10-30 s in, then
  every 25-45 s over 150 s of cruise), none in the room before the descent's warning, the ship-height alpha cap, every bank
  under the weather and play, the dive still 2.4 s with the pool handed back; none through a boss warning, a boss fight or a
  danger card, and a group under way gone within .5 s of a card; none in Space; on Frost with its cloud shadows on, the ship
  held under a shadow: never a bank on it at the same time, and the two layers within their joint cap; no allocation a frame.
- **`AltitudeLowPassTest`:** the 18 types and their art (each type's tubes counted and placed on it); the shell's 1/distance
  size (strictly rising, faster and faster) and hit window; every volley one shell a tube from its own mouth; a shadow
  under every shell the whole flight, closing and darkening; airbursts and their puffs; the glint, the lead and the
  marker; **the real play path** (WorldManager's clock and DESCENT RUSH, no test input: cannons exist, are drawn above
  the ground and under the veil, outlined, beaconed, and fire); the **barrage's fairness** (60 s on every world at loop
  factors 1 and 20: 0 walker hits, the drop rate, the cadence and its ramp); no allocation per shot and a bounded pool;
  the boom after the flash and held by a PAUSE; the dust figures; PAUSE holds every shell and nothing is
  replayed; cannons on their ground, on no keep-out or prop, claimed, pinned and grounded at every zoom, graded within the
  backdrop's limits; the score bonus and HUD tag; the roll, the safe roll and the shadow, under PAUSE too; the vacuum; the
  dogfight with the cannons live (only elites, at most 2 and 5, every way in shadowed a beat ahead, **combined fairness**,
  quiet exits); the achievements; DESCENT RUSH.
- **`AltitudeBannerFitTest`:** every altitude banner (and the read-out holding the "x1.5 LOW" plate) inside the safe area on iPhone 15,
  1080x1920, 1080x2520, 1080x2640 and iPad, at its largest pose, with readable type.
- **`LowBossTest`:** the live sequence for Desert and Tide and that every other boss climbs; the denied climb as a hit
  (one impact, three pulses, the rumble's decay, the music cut and slam, the hull's struggle); the 15 s and 30 s warnings;
  for **every Desert and Tide variant** over seeded stretches of the loop, the emergence patch on open sand or water, on
  no keep-out, through no prop; the emergence art; the play layer unchanged down low on three screens.
