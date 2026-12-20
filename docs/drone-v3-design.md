# Drone roster v3 (1.5): a Vampire Survivors-inspired squad, in space

Status: DESIGN ONLY (no gameplay code). Revision 2: the product owner answered every open question (section 11 is now the decision log), added the ENEMY HEALTH BAR
system (section 6) and the plan was reviewed by Codex (gpt-6.2-astra); its fixes are folded in and marked (Codex). Branch `docs/drone-v3-design`. Replaces the drone half of the 1.5 plan in [dust-levelup.md](dust-levelup.md) and
supersedes the wave-2 roster (`drone_wave2`, PR #654). The pick flow, level curve, reroll/banish, chest/vault and limit-break rules in
[dust-levelup.md](dust-levelup.md), [drone-progression.md](drone-progression.md) and [limit-break.md](limit-break.md) stay as they are unless a section
below says "CHANGES". Balance is read against [ship-ultimate-power-audit.md](ship-ultimate-power-audit.md).

Read order for a reviewer: sections 1 (rules), 2 (the 18 weapons), 3 (modules and their animations), 4 (evolutions) and 5 (the gamble loop) carry the
product decisions; 6-11 are the plumbing that makes them shippable.

Contents: 0 Today - 1 Principles (incl. the PAUSE RULE) - 2 Weapons - 3 Modules (the rack) - 4 Evolutions - 5 Loot and gamble loop - 6 Enemy health bars, balance, clutter, perf -
7 Codex - 8 Migration - 9 Implementation plan (PRs) - 10 Art: placeholders now, final asks later - 11 Decisions (resolved) and what is still open.

---

## 0. What exists today (grounding)

All from master 412f56c6.

- **Squad.** `DroneSquad`: dock drones 1 / 2 / 3 by ship colours (+ up to 2 more with Limit Break = 5). Run cap `RunCap` = 6 unbroken, `min(10, 2 x starting)` limit
  broken (`Capacity` = 10). Boss recruits and the RECRUIT card add an OPEN slot (a fresh plain Gunner). The slot COUNT does not change; v3 shows an open slot as an empty '+' berth instead of a Gunner (principle 9).
- **Build.** `DroneBuild`: every slot holds one `DroneType` at L1..L5 (+ a sixth "Mastery" step on a Legendary). 14 first-slice types (Gunner, Sweeper,
  Hunter; shot mods Twin, Pierce, Split, Ricochet, Arc, Big Shot, Crit; Rapid; perks Overclock, Stardust Siphon, Lucky Star) + 15 wave-2 types behind the
  `drone_wave2` flag (default OFF) + 10 fusions. Today the shot mods are drones that carry the effect on their own straight gun, and the drones share a
  "formation" of wings and orbits. `DroneTypes.Count` = 40.
- **Picks.** `DronePicks` / `DronePickDeck`: level-up (72 / 23.5 / 4 / 0.5 % Common / Rare / Epic / Legendary), elite chest (12 % per elite; 0 / 70 / 27 / 3, one
  card at least Epic), boss vault (1 / 3 / 5 picks at 70 / 25 / 5 %; 0 / 0 / 90 / 10). Common +1 level or new type at L1, Rare +2 / L2, Epic +3 / L3 (+ a
  ready fusion always offered), Legendary a Mastery or straight to L5. Reroll = one pause + run dust (15, 30, 60 ... doubling). Banish 3 a run.
- **Damage.** A plain drone bullet is 1.0 "shot". By the code it takes ONE heart off a 2-heart enemy, whatever its weight, and its weight (a quarter-heart
  multiple) off an elite or boss (`FloatieTuning.EliteWeight/BossWeight` = 1, `HeartDamage`: 4 quarters a heart; bosses have 13 hearts at the run's first
  world, +1 per world, +7 per loop). Base drone cooldown 2.0 s, 5.0 s while a boss is up, +25 % fire rate per core level, floor 0.5 s. **Bosses have NO hit invulnerability in the code today**
  (verified, section 6.4): `BossConfig.HitInvulnerableSeconds` = 0 and `BossEncounter.TakePlayerHit` lands every positive hit. A boss's escape clock is 105 s (`BossConfig.EscapeSeconds` = 120 - 15).
  Enemies are on a HEART model today; v3 moves them to HEALTH BARS (section 6). One plain bullet at perfect contact is 20 landed boss HP/s (100 HP / 5 s) in the new unit.
- **Perf rails.** 128 pooled drone bullets (`ShotAtomTuning.MaxBullets`), 40 ultimate projectiles, a ten-drone stress check exists.
- **Control.** One finger: the ship follows the touch, LIFTING the finger PAUSES the world, a new touch resumes it (and the ship blinks to it). Picks freeze the
  world for free. Portrait view: orthographic size about 5, so roughly 10 u tall and 4.6-5.6 u wide; the ship rides near y = -3; "u" below is a world unit.

---

## 1. Principles (binding; from the product owner)

1. **Space-themed Vampire Survivors.** We take VS's weapon verbs (Bible, Garlic, Lightning Ring, Runetracer, Whip, Knife, Magic Wand, Fire Wand, Axe, Santa
   Water, Clock Lancet, Peachone, Pentagram, La Borra, Gatti Amari...) and give each a space reason. 18 weapons, 13 modules, 19 evolutions.
2. **Every drone is a little ship with a story** that explains WHERE it flies and WHAT it does. If the story cannot justify the placement, the placement
   is wrong. Each story is 2-3 sentences, Codex-ready, and is the first thing the Codex shows (section 7).
3. **No shared orbit.** Only SAW MOON and PRISM RING orbit the ship. Every other drone owns a different placement: wing, behind, hover above, trail path,
   parked at the bottom, roaming, planted, tethered, docked on the hull. One screen of ten drones must read as ten different behaviours.
4. **No healing, no shield drones.** MEDIC, SHIELD WARDEN and their fusion AEGIS are removed for good. Nothing in the squad heals or blocks for the ship.
5. **L1 to L5 are big jumps.** L2 and L4 are NUMBERS (damage, rate, reach, count). **L3 is a new BEHAVIOUR** (something the drone could not do at L2).
   **L5 is a TRANSFORMATION**: new sprite, new verb, and a short slow-mo showcase moment the first time it happens for each drone in a run (0.5 s at 25 % speed,
   a small camera push, a ring and the drone's name; tap to skip; never re-played for the same drone in that run). The only declared exception is
   MISSILE POD, whose levels each add a missile with a new target class (the owner's explicit design).
6. **Drones and modules are SEPARATE things** (the Vampire Survivors model; owner decision after the first draft). DRONES keep their slots exactly as today
   (1-3 dock, 5 limit broken, run cap 6, up to 10). MODULES are not drones: they live in a MODULE RACK on the ship. Sockets = **min(6, 3 + bosses beaten + the run-level 5 and run-level 10 milestones)**: 3 at the start, a socket at
   run level 5, one at run level 10, and one for each boss beaten, never more than 6 (so a run that beats no boss still reaches 5). Modules never fly, never fire, never cover the hull (section 3).
7. **Evolutions.** A weapon at L5 plus its paired module in the rack (any module level) can EVOLVE. Evolutions drop from boss vaults and elite chests once the
   player is READY (section 4.2), and appear as an ordinary card ONLY when no other card can be dealt. The MODULE STAYS in the rack after the evolution and
   can feed a different evolution. Because it stays, one module may pair with more than one weapon (Arc, Crit, Big Shot, Overclock and Split each do).
8. **Full roster in 1.5.** All 18 weapons, 13 modules and 19 evolutions ship together (no wave 2).
9. **Squad cap as today.** 1-3 dock drones (Limit Break 5); run cap 6 unbroken, up to 10 limit broken. The RECRUIT card and the pick-1-of-3 now MIX drone cards
   and module cards (section 5.1); a full rack only offers module level-ups, a full squad only drone level-ups. **An open or freed drone slot is shown as an empty '+' berth (a ghost outline),
   not a Cadet drone.** An empty berth is a capacity state only: excluded from targeting, fire, power scaling and overcharge (Codex risk 4). The fresh pilot's first drone is a real Picket L1, commissioned by the existing starter core, so the first pick has something to level. The RECRUIT card now means "+1 drone berth".
10. **Frost and fire must look and act differently.** CRYO CASTER fires slow-sticking ice shards in straight lines; SOLAR MORTAR lobs arcing fireballs that leave
    burning pools. Different silhouette, motion, sound, colour, and verb.
11. **Carried over from wave 2:** (a) a drone that is not a gun has NO wall-clock cooldown; it charges from what it does (hits, soaks, pauses, turns,
    distance flown) or reacts to the world; (b) modules that only work on bullets are only dealt while the squad has a gun (CanDeal).
12. **THE PAUSE RULE (Codex risk 3).** Lifting the finger freezes combat, charges and collisions: nothing charges, pulls, ticks or fires while paused. A drone whose verb is tied to the pause (Picket broadside, Beacon replant, Sentry drop, Minelayer pin, Scavenger throw, Time Shard) QUEUES one action at the lift point and executes it on the resume; at most one per pause and never more than once every 4 s, and the pause is already a scarce resource. The blink's distance never counts as flight for the Minelayer's trail or for turn charge. Touches that belong to a pick (taking a card, skipping a reveal, a wager) never plant, blink or throw. Placements cannot be used to farm a frozen enemy.
13. **Enemies have HEALTH BARS, the player keeps hearts** (decision, section 6). Enemy HP rises gradually over a run so chip damage matters and the power curve has something to push.
14. **Art rules.** Pixel-art neon look; FX thin and low glow, never covering the hull or the drones; no pink outside the Space world. **For now EVERYTHING is a
    code-drawn / procedural PLACEHOLDER** (sprites, projectiles, module chips, evolutions) until PixelLab / Codex credits return; one registry swaps a
    placeholder for real art by dropping a sprite in a known path (section 10). No PR is ever blocked on real art.

Vocabulary used in the tables: **dmg** in shots (1.0 = one plain drone bullet; quarter steps), **cd** seconds between volleys (a gun's base is 2.0 s;
guns slow to cd x 2.5 against a boss as today), **tick** = contact damage with a per-enemy re-hit gap (a weapon's own re-hit gap is the only gate on a boss, section 6.4),
**u** world units, **anchor** = where the drone sits relative to the ship (x right, y up).

**The shared placement solver.** Every anchor below is a preference. A single `DronePlacement` solver (stage 4) gives each drone a strategy (Wing, Behind, Hover,
Orbit, Trail, Parked, Roam, Planted, Tethered, Docked), then separates drones by at least 0.45 u, never lets one sit on the hull, and folds a drone that would
leave the view into the nearest inner column (the existing `DroneFormation.KeepVisible` rules, kept for the Flip cover screens). Drawing order: drones
under hostile shots; module FX under drones.

---

## 2. The 18 weapons

Key to every entry. **Story** (Codex text). **Placement** (portrait phone, relative to the ship). **Attack**. The **L1..L5 table**: *What* (the change),
*Numbers*, *Look* (what the placeholder / final art shows). **L5 showcase.** **VS** inspiration. **Finger** (how it reads with lift = pause / touch = resume + blink).
Cards: Common +1, Rare +2, Epic +3 levels, so a drone is felt to "jump" on most picks.

### 2.1 SAW MOON (orbiter 1 of 2)
**Story.** A salvage tug's cutting disc, torn off a wrecked hull and spun up on a gravity tether. It circles its new home the way it once circled a
dead star, and cuts what drifts too close. At full power the tether snaps on purpose: the disc becomes a thrown blade that always comes home.
**Placement.** ORBIT, clockwise at 250-380 deg/s, ring radius 1.0 u from the hull centre (the inner ring). Nothing else is allowed on that ring.
**Attack.** Contact: an enemy is cut once each time a blade reaches it (re-hit gap 0.5 s); an enemy bullet the blade sweeps is destroyed.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | one small blade circles | 1 blade, hit r 0.16, dmg 0.5, 250 deg/s | tiny grey-cyan disc, short motion smear |
| 2 | NUMBERS: bigger, faster, harder | hit r 0.22, dmg 0.75, 300 deg/s | disc grows, teeth read |
| 3 | NEW: second blade opposite; blades chop shots into sparks | 2 blades, enemy shots cut (destroyed) | two discs, spark when a shot dies |
| 4 | NUMBERS: wider ring, harder cut | ring 1.2 u, dmg 1.0, 380 deg/s | amber trim on the discs |
| 5 | TRANSFORM: fling + boomerang (Cross): every 3 sharp turns or 12 hits the pair is flung up the lane to 6 u and curves home | fling dmg 1.5 each pass out and back, 1.0 s trip | full blades, comet trail, thin tether line |
**L5 showcase.** The tether line snaps, both discs shoot off the top of the screen, hang for a heartbeat in slow-mo, then boomerang back through the rest of the
wave. **VS:** King Bible (orbit), Cross (boomerang). **Finger:** lifting freezes the saws mid-spin as a hazard-cutter around your frozen hull; the fling
charge (turns) comes from your steering.

### 2.2 PRISM RING (NEW; orbiter 2 of 2)
**Story.** A survey ship's navigation prisms: little crystal buoys that bend the beam of a star-chart laser. Orbiting them around a ship turns the beam into a
net. Pointed together they form a laser fence; four of them in formation write a rotating square of light.
**Placement.** ORBIT, counter-clockwise at 90 deg/s (slow), ring radius 1.35 u (the OUTER ring; never shares a radius with the Saw Moon).
**Attack.** Each prism emits thin laser lines; a laser ticks the enemies and cuts the shots it crosses. Lasers are stretched-quad sprites, hit-tested as
segments at 20 Hz.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | one prism, short horizontal laser to both sides | 1 prism, laser 1.2 u each side, tick 0.25 / 0.25 s | one cyan prism, thin 2 px beam |
| 2 | NUMBERS: longer, wider, faster ticks | laser 1.8 u, tick 0.25 / 0.2 s | beam 3 px, soft end caps |
| 3 | NEW: second prism, a laser JOINS the two and cuts whatever crosses it (shots too) | 2 prisms opposite, link tick 0.3 / 0.2 s | the link beam brighter than the side beams |
| 4 | NUMBERS + vertical lasers added: a cross per prism | laser 2.2 u, + vertical 1.6 u, tick 0.3 | each prism shows a four-point star |
| 5 | TRANSFORM: four prisms, a rotating laser SQUARE | 4 prisms at the corners, half-size 1.5 u, 45 deg/s rotation, edge tick 0.35 / 0.2 s, plus side/vertical beams | square of light that visibly turns |
**L5 showcase.** The prisms slide apart into the corners, the edges snap on one after another, the square turns once in slow-mo and the first enemy
inside is cut four ways. **VS:** King Bible (orbit), Song of Mana (line beams). **Finger:** frozen with the world on a lift (the pause rule); non-gun, no cooldown.

### 2.3 CORONA (NEW; docked)
**Story.** A refinery barge's venting collar: a ring of superheated exhaust that was supposed to keep ice off the intakes. Bolted under a fighter's belly it
scorches and shoves whatever gets close. Run hot enough and it exhales one shockwave the whole screen feels.
**Placement.** DOCKED under the hull at (0, -0.5), a ring around the belly (radius grows with level). It is part of the ship, not a follower.
**Attack.** Aura: continuous heat tick + knockback to everything inside the ring. A heat gauge (charge from ticks landed) powers the L5 pulse.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | heat ring under the ship | ring r 0.8, tick 0.25 / 0.5 s, knockback 0.4 u | thin amber ring, faint heat shimmer |
| 2 | NUMBERS: wider, hotter | r 1.1, tick 0.35 / 0.5 s, knockback 0.6 u | ring thickens, ember motes |
| 3 | NEW: pushes enemy SHOTS away (deflect, not destroy) | shots inside the ring are shoved out at 3 u/s | shots bend around the ring |
| 4 | NUMBERS: widest ring | r 1.4, tick 0.5 / 0.4 s | white-hot inner edge |
| 5 | TRANSFORM: the heat gauge fills from ticks (60 landed ticks); at full a SCREEN KNOCKBACK PULSE sweeps outward | pulse pushes everything 2 u, dmg 1.0, clears shots; ring r 1.6 | corona with flares, gauge as a thin arc |
**L5 showcase.** The ring flares to white, time slows, and the pulse expands off all four screen edges. **VS:** Garlic. **Finger:** frozen on a lift (it keeps its glow, nothing ticks); the gauge only fills from ticks landed, never from time.

### 2.4 THUNDERHEAD (NEW; high above)
**Story.** A storm-chaser's seeded cloud: a captive thundercell on a leash, towed above its pilot like an umbrella. It does not aim; it picks a target the way
lightning does, from above. At full charge the cell grows an anvil and goes for whatever is the biggest threat in the sky.
**Placement.** HOVER at the TOP of the play field: x follows the ship with a 0.6 s lag, y = ship + 3.6 u clamped under the view top (a cloud, drawn small, 0.8 u).
**Attack.** A GUN (own fire rate): strikes random enemies on screen. AoE 0.35 u at the strike point.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | random strikes | 1 bolt / 2.4 s, dmg 1.0 | small cloud, one jagged bolt, tiny flash |
| 2 | NUMBERS | 1 bolt / 2.0 s, dmg 1.25 | cloud darkens, bolt thicker |
| 3 | NEW: each strike CHAINS to two more enemies | chain reach 1.6 u, 0.75 each | fork lines between targets |
| 4 | NUMBERS | 1 bolt / 1.4 s, dmg 1.5, chain 2 | thunder rolls (sound), cloud sparks |
| 5 | TRANSFORM: targets the STRONGEST (elite / boss first), two bolts at once, chain 3 | 2 bolts / 1.4 s, dmg 1.5, chain 3 | anvil-top cloud, forked white-blue bolts |
**L5 showcase.** The cloud swells to an anvil, the screen dims for a beat, and the first bolt lands on the biggest hull on screen. **VS:** Lightning Ring.
**Finger:** it is a gun, so it runs only while the world runs; nothing charges during a pause.

### 2.5 PINBALL (NEW; bounces off the screen)
**Story.** A cargo drone's runaway ballast: a heavy ball bearing the loader was never able to stop, so the ship rigged a launcher to give it a job. It ricochets
off the very edges of the sky and does not care what it hits.
**Placement.** DOCKED launcher on the ship's right shoulder (+0.4, +0.3); the BALL is free and bounces off all four screen edges (never lost). It never hurts the ship.
**Attack.** The ball tick-hits on contact (re-hit gap 0.4 s).
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | one ball | r 0.22, speed 5 u/s, dmg 1.0 | grey-teal ball, bright rim |
| 2 | NUMBERS | speed 6, dmg 1.25 | ball glows brighter on each edge hit |
| 3 | NEW: a second ball | 2 balls, launched 40 deg apart | second ball a different tint |
| 4 | NUMBERS: bigger | r 0.3, dmg 1.5 | larger ball |
| 5 | TRANSFORM: ACCELERATES per bounce (+8 %, up to x2) and leaves a damaging trail | trail tick 0.25 / 0.25 s, speed cap 10 u/s | comet tail, speed lines at the screen edge |
**L5 showcase.** Both balls ignite and the first edge hit rings the screen like a bell. **VS:** Runetracer. **Finger:** paused, the balls hang in space; on resume
they leave at the speed they had.

### 2.6 ARC WELDER (NEW; clings to the hull)
**Story.** A shipyard's plasma welder with its own power cell, bolted to a hull seam and never told to stop. It strikes at anything that touches its side of the
ship, and learned to do it on both sides when the second tip was fitted.
**Placement.** DOCKED on the hull's left flank (-0.35, 0); the L3 second tip on the right. Drawn 0.3 u. It never leaves the hull.
**Attack.** A GUN: a horizontal plasma crescent swipe sideways.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | one swipe to one side | reach 1.2 u, cd 1.8 s, dmg 1.0 | thin teal crescent |
| 2 | NUMBERS | reach 1.6 u, cd 1.5 s, dmg 1.25 | crescent widens |
| 3 | NEW: BOTH sides | two swipes, one per flank | mirror crescents |
| 4 | NUMBERS | reach 2.0 u, cd 1.2 s, dmg 1.5 | brighter core, sparks |
| 5 | TRANSFORM: a 360 degree LASH around the ship | reach 2.4 u, cd 1.2 s, dmg 1.5 per hit, full circle | a ring of plasma whips round the hull |
**L5 showcase.** The welder tip fans into a whip; one slow-mo lap round the hull. **VS:** Whip. **Finger:** swipes fire only with the world running.

### 2.7 PICKET (was Gunner)
**Story.** The picket ship is the fleet's oldest job: fly wing, fire straight, hold the line. Nothing clever, and that is why it is still the best at it.
When the pilot lifts a finger it stands down on its beam and saves a broadside for the resume.
**Placement.** WING at (+0.95, -0.1); the L3 second picket takes (-0.95, -0.1). The pilot's first drone is a real Picket L1 (the starter core). An open or freed slot is an empty '+' berth, never a Picket.
**Attack.** A GUN: one straight bolt up its lane.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | straight shot | cd 2.0 s, dmg 1.0 | plain cyan bolt |
| 2 | NUMBERS | cd 1.6 s | muzzle flash, bolt brighter |
| 3 | NEW: a second picket on the other wing | 2 guns, 1.0 each | mirror wing, matching tint |
| 4 | NUMBERS | cd 1.3 s, dmg 1.25 | bolts get a bright core |
| 5 | TRANSFORM: BROADSIDE on finger lift: pausing arms it, resuming fires 6 bolts out each side | 6 bolts x 1.0, 15 deg spread, once per pause | gun ports open along the hull |
**L5 showcase.** The pickets turn 90 degrees, ports open, and the broadside rolls out in slow-mo on resume. **VS:** Knife. **Finger:** the whole L5 verb is the pause: arming happens on the lift, the broadside fires on the resume (once per pause, at most one every 4 s).

### 2.8 FALCON (was Hunter)
**Story.** A bounty hunter's retriever: it sits on the pilot's shoulder until something worth chasing shows up, then it is gone. It always comes back. At full
training it calls the target for the whole squad.
**Placement.** WING-PERCH on the nose (0, +0.7). It leaves to hunt and returns to the perch.
**Attack.** A GUN with its own cycle: darts to the nearest enemy within 4.5 u (hit on contact), returns.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | hunt the nearest | cd 2.2 s, dmg 1.0, speed 7 u/s | small grey-green bird-ship, thin vapour trail |
| 2 | NUMBERS | cd 1.7 s, dmg 1.25 | trail thicker |
| 3 | NEW: two hunts per cycle (two different targets) | 2 targets | two vapour trails |
| 4 | NUMBERS | dmg 1.5, speed 9 u/s | sleeker body |
| 5 | TRANSFORM: MARKS a target; the squad focuses it | mark = +25 % dmg from every drone, until the target dies (1 mark) | bracket reticle on the target |
**L5 showcase.** The falcon locks, a thin bracket snaps round the toughest enemy, and every drone swings to it. **VS:** Magic Wand. **Finger:** while paused you can read the
reticle on the marked target (a tactical pause).

### 2.9 TAILGUNNER (was Sweeper)
**Story.** A rear-gunner pod from an old bomber: it faces backwards because that is where the bomber's trouble always came from. It guards the tail and
the flanks, and it is the reason chasers do not live long.
**Placement.** BEHIND the ship at (0, -1.15), under the exhaust, facing down and out.
**Attack.** A GUN firing DOWN the screen (and diagonals from L3).
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | one shot straight back | cd 2.0 s, dmg 1.0 | small bolt downward |
| 2 | NUMBERS | cd 1.6 s | muzzle flash, brighter bolt |
| 3 | NEW: a fan of three behind and to the sides | 3 shots (down, +/-35 deg), 0.75 each | three bolts |
| 4 | NUMBERS | cd 1.3 s, 1.0 each | bolts thicken |
| 5 | TRANSFORM: FLAK CURTAIN behind the ship | shells burst 2.5 u behind into a flak cloud r 0.5 u, 1.2 s, tick 0.5 / 0.3 s | wide lingering burst row under the tail |
**L5 showcase.** A flak shell bursts and a wall of puffs hangs behind the ship in slow-mo. **VS:** Phiera Der Tuphello. **Finger:** the curtain is drawn frozen while paused (no ticks).

### 2.10 MISSILE POD
**Story.** A weapons-bay pod hung under a freight tug's chin: dumb, loud, and honest about it. It was bought for one job and learned five.
**Placement.** HOVER above-left at (-1.1, +1.7), x smoothed (0.3 s), always a little behind the ship's x.
**Attack.** A GUN: homing micro-missiles in salvos. EACH LEVEL ADDS ONE MISSILE WITH A DIFFERENT TARGET CLASS (the owner's rule):
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | one missile at the NEAREST enemy | cd 2.4 s, dmg 1.0, blast r 0.55 | dull-grey rocket with a small plume |
| 2 | + a missile at ELITES / the BOSS (else the second nearest) | cd 2.0 s, dmg 1.0 each | second rocket, bigger |
| 3 | + a missile at the nearest enemy SHOT (interceptor: destroys it, no dmg) | 3 missiles, cd 2.0 s | interceptor is a smaller rocket |
| 4 | + a missile at the nearest HAZARD or MINE; blasts bigger | 4 missiles, blast r 0.88, cd 1.7 s | rockets with larger heads |
| 5 | TRANSFORM: full salvo: SIX missiles, each a different target (nearest, strongest, shot, hazard, farthest, random) | 6 missiles, dmg 1.0, blast 0.9, cd 1.7 s | the pod opens its bay doors, rack of six |
**L5 showcase.** Bay doors open, six smoke trails fan out and each finds its own victim in slow-mo. **VS:** Fire Wand, Cherry Bomb. **Finger:** the cycle is frozen on a lift and resumes where it stopped (no free salvo).

### 2.11 SOLAR MORTAR (was Burn; fire)
**Story.** A sun-skimmer's rooftop mortar, left over from a mining colony that lobbed slag at pirates. It sits high above the pilot and throws burning slag in
slow arcs, so it hits what is below the arc, not what is in front of the pilot. Fire left on the ground keeps burning.
**Placement.** HOVER high above-right at (+1.1, +2.8): the highest drone (the Thunderhead cloud is a separate, higher lane, x-offset away).
**Attack.** A GUN with an ARC: a fireball is lobbed (visible parabola, 0.9 s flight) to the densest cluster; AoE on landing.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | one fireball, a little burn | cd 3.0 s, dmg 1.0, blast r 0.6, burn 0.3 / s for 2 s | orange-red slag ball, arc shadow on the ground |
| 2 | NUMBERS | cd 2.6 s, blast r 0.8, burn 0.45 / s | ball grows, ember trail |
| 3 | NEW: the landing leaves a BURNING POOL | pool r 0.8, 3 s, tick 0.3 / 0.5 s | flame puddle on the ground layer |
| 4 | NUMBERS | cd 2.2 s, dmg 1.5, pool 4 s | bigger pool, flame tongues |
| 5 | TRANSFORM: fire SPREADS between pools and to enemies in them; a burning kill leaves a new pool | spread reach 1.5 u, flame bridge | pools connect with flame lines |
**L5 showcase.** The mortar lobs and the screen slows as pools ignite one after another in a chain. **VS:** Axe (arc), Santa Water (pools). **Finger:** a lob in flight hangs while paused.

### 2.12 CRYO CASTER (was Frost Rounds; ice)
**Story.** A cold-storage hauler's coolant spear-gun, built to pin cargo crates in place. Fired at a ship it does the same: shards that stick, spread cold, and
slow everything they touch. Pack enough of them into a small enemy and it freezes solid.
**Placement.** LOW AT THE SIDE (-1.0, -0.9), on the ship's left, level with its tail.
**Attack.** A GUN of straight icicles; shards STICK and slow (nothing like the mortar's arc).
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | one shard that sticks | cd 1.8 s, dmg 0.5, slow 20 % for 2 s | pale-blue crystal shard stuck in the hull |
| 2 | NUMBERS | cd 1.5 s, dmg 0.75, slow 30 % | longer shard, frost mist |
| 3 | NEW: stuck shards SHATTER into shrapnel when the enemy dies or after 1.5 s | 4 shards x 0.25, r 0.8 | shard breaks into four slivers |
| 4 | NUMBERS: two shards alternating | cd 1.2 s, slow 45 % | two barrels |
| 5 | TRANSFORM: small enemies FREEZE SOLID and shatter | freeze 1.6 s, shatter blast 1.0 r 0.7, stacking cap 60 % slow | frozen enemies tint ice-blue, then burst |
**L5 showcase.** A frozen enemy lights ice-blue, the squad's shots hit it in slow-mo, and it explodes into frost. **VS:** Clock Lancet. **Finger:** shards hang with the world.

### 2.13 MINELAYER (trails your path)
**Story.** A buoy-tender: it follows its pilot's wake and drops a marker buoy behind the ship every few metres, built to mark channels. Reload the buoys with
charge and they become mines; teach them and they hunt.
**Placement.** TRAIL: follows 1.0 u behind the ship ALONG ITS RECORDED PATH (a breadcrumb follower, not a fixed offset). It also drops one mine where you lifted the finger.
**Attack.** Mines are placed every 1.2 u of flight (distance, not time; none while you hover), at most 8 alive (12 at L5); a mine bursts on touch, 8 s life.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | one mine per 1.4 u of path | dmg 1.5, blast r 0.7, trigger r 0.3 | small round buoy-mine with a blinking light |
| 2 | NUMBERS | blast r 0.95 | mine a little larger |
| 3 | NEW: CHAIN: a burst sets off mines within 1.2 u | chain blast 1.0 each | a line of mines flashing in sequence |
| 4 | NUMBERS | spacing 1.0 u, dmg 2.0 | mine with a warm core |
| 5 | TRANSFORM: mines HUNT | creep 1.5 u/s toward the nearest enemy then pounce, 12 alive | mines grow small fins and follow enemies |
**L5 showcase.** The trail wakes up and every mine turns in the same breath. **VS:** Santa Water, Bone. **Finger:** lifting queues one mine at the lift point, placed on the resume (a "pin"); the blink's distance counts as no flight.

### 2.14 LANCER (was Lance)
**Story.** A dock crane's cutting lance, parked on the gantry floor of the screen and aimed straight up, where the pilot's traffic passes. It does nothing until
something enters its lane, then it fires once. It learned to turn its beam in a sweep last.
**Placement.** PARKED at the SCREEN BOTTOM (y = view bottom + 0.55) in the ship's lane: x follows the ship's x, lag 0.35 s.
**Attack.** A charged beam: it charges only while an enemy sits in its lane above it (no timer: an empty lane never fires), then fires a piercing beam.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | locks and fires on a lane enemy | lock 1.2 s, lane half-width 0.32, dmg 2.0 | amber nozzle glow, thin white beam |
| 2 | NUMBERS | lock 0.9 s | glow charges faster |
| 3 | NEW: the beam PIERCES the whole lane | pierce all, dmg 2.5 | beam goes to the top edge |
| 4 | NUMBERS | beam half-width 0.14, dmg 3.0 | beam thicker |
| 5 | TRANSFORM: SWEEPING beam | lock 0.6 s, beam sweeps +/-35 deg in 0.5 s, dmg 3.0 | beam arcs like a searchlight |
**L5 showcase.** The lance rotates on its mount, the beam sweeps the sky once in slow-mo, cutting every lane. **VS:** Song of Mana (vertical beam). **Finger:** paused, the lock glow stays so you can read it.

### 2.15 BEACON (was Nova Pulse)
**Story.** A lighthouse tender's emergency beacon, thrown out wherever the pilot stops: a planted pylon that eats incoming shots and answers with a ring of
light. Plant a new one and the old one goes off in a farewell flash.
**Placement.** PLANTED at the point where you lifted your finger (offset +0.6 u up if a Sentry is planted there), at most one (two at L5).
**Attack.** Soaks enemy shots within its radius; after N soaks it bursts as a ring (stuns small enemies; no timer).
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | soaks shots, bursts after 6 | soak r 0.8, ring r 1.6, stun small 1.4 s, dmg 0.75 | small pylon with a pulsing lamp |
| 2 | NUMBERS | soak r 1.2, burst after 5 | lamp brightens |
| 3 | NEW: the OLD beacon DETONATES when you plant a new one (a free burst each time you lift) | free burst ring r 1.6 | farewell flash when replaced |
| 4 | NUMBERS | ring r 2.1, burst after 4, stuns medium too | larger ring |
| 5 | TRANSFORM: the burst runs to the SCREEN EDGE | burst after 3, dmg 1.0, ring to the edge | double ring |
**L5 showcase.** The beacon ignites a column of light and the ring crosses the screen in slow-mo. **VS:** Pentagram. **Finger:** built on the pause: lifting QUEUES a plant at the lift point; the old beacon bursts when the new one lands on the resume, not during the freeze.

### 2.16 SINGULARITY (was Gravity)
**Story.** A research probe's mini collapsed-star lens, shot ahead of the pilot to see what falls in. It does not fire at anything; it just makes things come to it.
At full power it eats bullets and small ships alike.
**Placement.** DRIFTS AHEAD: a slow wander 1.8-3.2 u above the ship, x leaning toward the densest cluster (a lissajous, 0.5 u/s).
**Attack.** Gravity well: pulls small enemies inward and ticks them; no timer (no gun). **Boss floor:** a small measurable chip on bosses and elites (a thin core tick, 0.1 shot/s at L1 rising to 0.25 shot/s at L5), so it never contributes nothing against a boss.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | weak well | r 1.0, pull 0.35, tick 0.15 / 0.25 s | dark disc with faint ripple |
| 2 | NUMBERS | r 1.4 | ripple wider |
| 3 | NEW: crowded enemies are CRUSHED at the core | within 0.3 u of the centre tick 0.5 / 0.25 s | enemies stretch toward the core |
| 4 | NUMBERS | r 1.8, pull 0.55, medium enemies too | accretion ring |
| 5 | TRANSFORM: black hole: EATS shots and small enemies | enemy shots entering r 0.4 are destroyed; small enemies at the core die | pure black disc with a thin ring |
**L5 showcase.** The well collapses to a pinpoint, light bends, and everything on the screen leans toward it. **VS:** La Borra / Gorgeous Moon. **Finger:** frozen on a lift: nothing is pulled or crushed while paused.

### 2.17 SCAVENGER (was Magnet)
**Story.** A junk dealer's drone: it goes where the loot is, picks it up and comes home. It has no taste for fighting but it will throw back whatever you give it.
**Placement.** ROAMS: flies to the nearest star dust or pickup on screen (speed 4 u/s), then returns to a home berth (+0.9, -0.6) when idle.
**Attack.** A weak gun (0.5 per 3 s, 0.5 per 1.5 s at L5) and a collector; what it grabs counts as caught by the pilot. This gun is its boss floor (about 0.17 shot/s at L1, 0.33 at L5).
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | collects dust near it | reach 3 u, speed 4 u/s | small boxy drone with a hook |
| 2 | NUMBERS | reach 4.5 u, speed 5 u/s | second arm |
| 3 | NEW: also fetches CHESTS and VAULTS | fetches pickups the pilot can not reach | thin tow-cable drawn |
| 4 | NUMBERS: a tractor bend pushes near shots away | bend 1.3 u | green tractor shimmer |
| 5 | TRANSFORM: CATCHES enemy shots in a net and THROWS them back | holds up to 6, thrown on a finger lift, dmg 1.0 each | a net drawn in front of the drone |
**L5 showcase.** The net opens, six shots wrap into it and are thrown back in slow-mo. **VS:** Gatti Amari. **Finger:** lifting queues the throw; the held shots are thrown on the resume.

### 2.18 SENTRY
**Story.** A drop-pod turret from a colony ship's perimeter: it lands where its pilot stops, plants its feet and defends the spot. It is only a turret, but it is a turret
that was dropped exactly where you needed one.
**Placement.** PLANTED at the point where you lift (offset +0.6 u sideways if a Beacon is there); it lands with a small drop animation.
**Attack.** A GUN: aimed shots at the nearest enemy; takes 3 hits then is knocked out until the next lift.
| L | What | Numbers | Look |
|---|---|---|---|
| 1 | one turret | hp 3 hits, cd 1.8 s, dmg 1.0 | small tripod turret |
| 2 | NUMBERS | hp 5 | armour plates |
| 3 | NEW: faster fire | cd 1.4 s | twin barrels glow |
| 4 | NUMBERS: bursts on death | knock-out blast clears shots r 1.2 | wiring and sparks on death |
| 5 | TRANSFORM: TWO turrets (the last two lift points) | hp 8, cd 1.1 s | heavy turrets with a big barrel |
**L5 showcase.** Two pods slam down at once in slow-mo. **VS:** Peachone / Ebony Wings. **Finger:** lifting queues a drop at the lift point (a build action), landed on the resume; one turret per pause.

---
## 3. Modules (the MODULE RACK)

### 3.1 What a module is
A module is a passive item, not a ship. It never flies, never fires, never covers the hull. It lives as a CHIP in a thin MODULE RACK on the HUD and changes
what EVERY drone's shots (and aura, zone and beam hits) do. There are **13 modules**: Twin, Big Shot, Rapid, Overclock, Lucky Star, Stardust Siphon, Time Shard,
Pierce, Split, Ricochet, Arc, Crit, Echo. RECRUIT stays a card that adds a DRONE slot.

**Rack rules.** Sockets = min(6, 3 + bosses beaten + the run-level 5 and 10 milestones) (principle 6). Each module holds one
socket and levels L1..L5 (no sixth step). A module card never lands on a full rack (only a level-up for a module you already hold). The rack is cleared at
run start like the squad. The rack is never part of the drone slot count, never part of Limit Break, and never shown on the ship's sprite.

**Why 13 and not the old drone-mods.** Today Twin, Pierce, Split, Ricochet, Arc, Big Shot, Crit, Rapid, Overclock, Siphon, Lucky Star are DRONES that carry the effect
on their own straight gun (and Time Shard / Echo are wave-2 drones). That makes a build "six guns that each carry one trick". As modules, one trick lifts every weapon, and the
drone slots are free for the 18 weapons, which finally have room to be different from each other.

### 3.2 How one module reads on three kinds of weapon
Every module is defined once (an effect function per level, section 3.3) and read by every weapon through its class, so a new weapon gets all 13 for free.
**Child-hit rule (Codex risk 6).** A child (a Twin bolt, a Split shard, an Arc hop, an Echo ghost) inherits an EXPLICIT subset of the module effects, authored per module, and a child never spawns a second generation (a shard does not split, a hop does not arc, a ghost does not echo). Single-target damage and crowd coverage are budgeted separately (section 6.5). A module card is only dealt when some weapon in the squad can use it, including zone-only squads.
**G** = gun / projectile (Picket, Falcon, Tailgunner, Missile Pod, Solar Mortar, Cryo Caster, Sentry, Thunderhead bolts, Arc Welder swipes, Scavenger's weak gun).
**C** = contact / orbit / aura / beam (Saw Moon, Prism Ring, Corona, Pinball ball, Lancer beam). **Z** = zone / placed (Minelayer mines, Beacon, Singularity, Sentry body).

### 3.3 The 13 modules, per level
| Module | VS passive | L1 | L2 | L3 | L4 | L5 | On C (contact/beam) | On Z (zone/placed) |
|---|---|---|---|---|---|---|---|---|
| TWIN | Duplicator | 2 bolts, 0.75 each | 2 bolts, 0.85 | 3 bolts, 0.75 | 3 bolts, 0.85 | 4 bolts, 0.75 | +1 instance (blade, ball, prism) at L2 and L4 | a second 50 % copy offset 0.4 u from L3 |
| BIG SHOT | Candelabrador | +10 % dmg and size | +20 % | +30 % | +40 % | +50 % | same, and the aura/beam gets wider | blast/pool radius +10 %/level |
| RAPID | Empty Tome | +15 % fire rate | +30 % | +45 % | +60 % | +75 % | tick gap shortened by the same factor | charge fills the same factor faster |
| OVERCLOCK | Bracer | HOLD: squad fire ramps to x1.3 (6 s) | x1.5 | x1.7 | x1.85 (4 s ramp) | x2.0 (4 s); shots +10 %/level faster | the ramp also speeds orbit and spin | no effect |
| LUCKY STAR | Clover | 10 % of dropped 1s are 3s; +4 % Epic+ odds (relative) | 18 %, +8 % | 26 %, +12 % | 34 %, +16 % | 42 %, +20 % | no effect on fights: it is the economy / rarity module | same |
| STARDUST SIPHON | Crown / Attractorb | drone kills drop +25 % dust; pickup reach +0.3 u | +40 %, +0.6 u | +55 %, +0.9 u | +75 %, +1.2 u | +100 %, +1.5 u | same | same |
| TIME SHARD | Spellbinder | lingering effects last +10 %; on a pause 3 bolts hang | +20 %, 4 bolts | +30 %, 6 bolts | +40 %, 8 bolts | +50 %, 10 bolts in a fan | +duration to freezes and marks | +duration to mines, pools, beacons |
| PIERCE | (ours) | shots pass 1 enemy | 2 | 3 | 4 | 5 | beams +10 % length per level | no effect (mines and pools already hit all) |
| SPLIT | (ours) | a hit bursts into 2 shards (0.5) | 2 | 3 | 3 | 4 | a contact hit throws 1-2 shards | a burst throws 2-4 mini sparks |
| RICOCHET | (ours) | shots bounce 1 time | 2 | 3 | 4 | 5 | orbit blades rebound off enemies; Lancer: n/a | mines hop to the next enemy once |
| ARC | (ours) | a hit arcs to 1 more, reach 2.0 | 1, 2.25 | 2, 2.5 | 2, 2.75 | 3, 3.0 (0.75 each) | contact hits arc too | a blast arcs to 1-3 enemies |
| CRIT | (ours) | 10 % of hits x3 | 15 % | 20 % | 25 % | 30 % | contact ticks can crit | blasts can crit |
| ECHO | (ours) | every 4th volley fires again as a ghost at half dmg | 4th, full dmg | 3rd | 3rd, carries module effects | 2nd | the ghost repeats the swipe / pulse | the ghost is a smaller copy placed 0.3 s later |

Design notes. (1) OVERCLOCK and RAPID stack; the 0.5 s cooldown floor and the per-weapon fire-rate ceilings in section 6 keep them honest. (2) LUCKY STAR and
STARDUST SIPHON do nothing in a fight: they are the "greedy" modules (a real choice against Crit). (3) TIME SHARD keeps wave 2's "shots hang in frozen air as you
pause" and adds duration, so it is the module that rewards pausing. (4) Modules that only affect bullets (Twin, Pierce, Split, Ricochet, Arc) are only dealt
while the squad has a G or C weapon that can use them (CanDeal), like wave 2.

### 3.4 What a module LOOKS like (placeholders first, art later)
Principles: FX are thin (1-2 px lines), low glow, never cover the hull or a drone, readable on a phone, and each module has one colour and one shape.
No pink outside Space: the palette below avoids it. **Everything below is drawn in code** (lines, quads, tiny procedural sprites, `ModuleFx`) until real art swaps in.

**(a) On the shots.** The module's look appears on every weapon it touches (this is the main read):
| Module | Colour | On-shot look |
|---|---|---|
| TWIN | cyan | the bolt is doubled: two parallel thin bolts, a 2 px gap (3 / 4 bolts fan slightly) |
| BIG SHOT | orange | a fatter slug with a bright core and a larger impact ring |
| RAPID | warm white | a faster muzzle flicker (3 frames) and a short stretched bolt |
| OVERCLOCK | amber | the bolt stretches with the ramp (more stretch = hotter) and the muzzle flicker speeds up |
| LUCKY STAR | green-gold | a tiny gold sparkle that rides some shots; a gold ping on a 3-piece |
| STARDUST SIPHON | violet-blue | a faint violet thread draws from each kill to the ship's tail; dust motes curve to the ship |
| TIME SHARD | pale teal | shots near a pause leave a ghost after-image and hang with little tick-marks |
| PIERCE | white-cyan | a thin streak at the exit side of an enemy; the bolt lengthens per enemy passed |
| SPLIT | lime | 2-4 tiny shards spray at the impact point |
| RICOCHET | teal | a small spark and a visible turn-angle at each bounce |
| ARC | blue-white | a 2 px lightning hop to the next enemy |
| CRIT | gold | a gold four-point star flash on the hit and a brief "x3" tick |
| ECHO | pale violet | the ghost volley is a half-opacity copy, a thin ring on the muzzle |

**(b) The rack.** A thin HUD module rack under the level bar: 3 to 6 pixel CHIPS (14 px on a 1x phone, scaling with the board; at most 40 % of the screen width,
wrap-safe for the Flip cover), each with 1-5 level pips under it; empty sockets are dim outlines, locked ones show a tiny padlock until the next boss.
When an evolution is one step away (weapon at L5 and the module held, or the module held and the weapon at L4) the chip and the DRONE'S badge pulse together in the module's colour.

**(c) The install animation** (the card taken becomes the chip, 0.9 s, the world is already frozen by the pick):
1. the card shrinks and flies to its rack socket as a chip, leaving a thin trail in the module colour (0.35 s);
2. the socket flashes (1 frame white, then the module colour), a tiny haptic tick;
3. ONE thin pulse line (1 px) runs from the rack down the ship and out along EVERY drone in turn (0.05 s apart, 0.25 s total);
4. each drone's badge gets a small tick in the module colour (so the player SEES every drone received the module); the drones that cannot use it (a pure Z drone with a bullet module)
   flicker grey once instead.
The pulse is the same for all modules (so it reads fast); the details below make each one feel different.

**(d) Optional socket light.** A 2 px light on the ship's tail flame in the module colour of the most recent module (test it on the phone; drop it if busy; never the hull).

**Per-module animation spec** (install = the special beat on top of (c); level-up = what visibly escalates L1 to L5; evolution = the chip + drone merge, below):
| Module | Install special | L1 to L5 escalation | Notes for the placeholder |
|---|---|---|---|
| TWIN | the chip splits into two chips that fly to two drones, then rejoin | L1 two bolts; L3 a third bolt appears; L5 four bolts with a faint fan | two sine-offset lines |
| BIG SHOT | the chip swells and the pulse is a thick bar | slug width +10 % a level; L5 a visible ring at impact | scale only |
| RAPID | the pulse is a rapid stutter (5 short dashes) | muzzle flicker 3 to 8 frames; L5 bolts come as a short ribbon | dash lines |
| OVERCLOCK | the chip heats from amber to white and shivers | the held ramp glows at the rack (a thin bar fills while you hold); L5 bar is double | a 1 px fill bar |
| LUCKY STAR | a gold star pops over the chip and a coin-ping plays (no beep/coin sound: a soft chime) | L1 a sparkle; L5 a constellation of five dots that twinkle | star glyph |
| STARDUST SIPHON | dust motes spiral into the chip | thread brightness and mote count per level; L5 a visible slow vortex at the tail | motes |
| TIME SHARD | the chip stills, a thin clock-ring ticks once and the pulse freezes mid-line for 0.1 s | after-image count 1 to 5; L5 shots release in a fan | ghost lines |
| PIERCE | a needle line shoots through the chip | exit streak length x per level; L5 streak ends in a tiny flare | line + dot |
| SPLIT | the chip cracks into shards that fly to the drones | shards 2 to 4, fan wider | little triangles |
| RICOCHET | the chip bounces twice off the rack frame | bounce sparks per level; L5 shows the full zig-zag | polyline |
| ARC | a tiny arc crackles chip to chip along the rack | hops 1 to 3 visible; L5 hops fork | 2 px jagged line |
| CRIT | a gold star burns in over the chip | star flash grows; L5 a persistent gold shimmer on crits | star glyph |
| ECHO | the chip blinks twice (a visible echo) | ghost opacity .5 to 1; L5 the ghost carries a faint trail | alpha copy |

**(e) Level-up (any module).** The chip's pips fill with a tick, the chip flashes once, and the thin pulse runs out to the drones again (shorter, 0.15 s). L3 adds a corner
mark to the chip; L5 gives the chip a thin bright frame and a one-time "MAX" ping, and any weapon waiting on it starts pulsing (section 4.2).

**(f) Evolution moment, module side.** The chip lifts out of the rack toward the weapon, a thin line connects them, both brighten and shake for 0.3 s, the chip dissolves into the drone
(the drone's sprite swaps, section 4.3) and then REFORMS in its socket with a pulse (the module stays, owner decision). The rack chip keeps a small "used in X" pip so a
shared module (Arc, Crit...) shows which evolutions it already fed.

---

## 4. Evolutions

### 4.1 The 19 evolutions
Recipe = weapon at L5 + the module in the rack at ANY level (the weapon is consumed into the evolved drone; the module STAYS). The evolved drone keeps the weapon's slot, its
placement strategy and its story thread, cannot be levelled further and counts as a level-5-plus drone for enemy scaling. Thermal Shock is the one UNION (two weapons).
| # | Evolution | Recipe | Effect (numbers) | Story line (Codex) | VS analogue |
|---|---|---|---|---|---|
| 1 | BUZZSAW HALO | Saw Moon L5 + Ricochet | 3 blades; each flung blade bounces up to 4 times between enemies and comes home; fling every 8 hits; dmg 1.5 | The disc was never meant to come back; now it does, with company. | Death Spiral |
| 2 | SPECTRUM | Prism Ring L5 + Split | each of the 4 prisms splits its beam into 3 fan beams in 5 colour bands, rotating 45 deg/s; edge tick 0.5 / 0.2 s (the magenta band is violet outside Space) | Split a beam enough and you get weather. | Rainbow fan beams (Mannajja-style) |
| 3 | PLASMA MANTLE | Corona L5 + Arc | ring r 1.8 becomes a plasma shell; tick 0.75 / 0.3 s and each tick arcs to 3 more; gauge fills twice as fast; kills inside drop one extra dust piece | The collar caught fire and kept the fire. | Soul Eater |
| 4 | STORM FRONT | Thunderhead L5 + Arc | the cloud widens into a full-width front, 3 bolts / 1.2 s, dmg 1.5, chain 5 | One cloud, then a squall line. | Thunder Loop |
| 5 | HYPERBALL | Pinball L5 + Overclock | 3 balls, accelerating to x3 (14 u/s); each bounce rings a small shock (r 0.6, 0.5); trail tick 0.5 | It never stops, and now it never slows. | NO FUTURE |
| 6 | PLASMA SCYTHE | Arc Welder L5 + Big Shot | one giant rotating plasma scythe r 2.8, tick 1.0 / 0.4 s; each sweep leaves a crescent shock outward | The welder grew a blade the size of the ship. | Bloody Tear |
| 7 | GATLING WING | Picket L5 + Rapid | both wings become gatlings: fire ramps 1 to 5 shots/s while the finger is down (0.4 each); keeps the broadside | The line holder learned to hold it louder. | Thousand Edge |
| 8 | DEADEYE | Falcon L5 + Crit | each hunt's first hit on a new target is a guaranteed x3; two marks; executes enemies under 25 % hearts | It never misses and it never forgets a face. | Holy Wand |
| 9 | RAILGUN | Lancer L5 + Pierce | lock 0.45 s, a full-screen beam pierces everything and clears shots, dmg 4 | The crane found a power line. | Mannajja |
| 10 | CLUSTER SWARM | Missile Pod L5 + Split | each missile bursts into 4 seekers (0.45 each); 6 missiles a salvo | Six rockets, twenty-four problems. | Hellfire |
| 11 | SOLAR FLARE | Solar Mortar L5 + Big Shot | one huge fireball, blast r 1.6, pool r 1.6 for 6 s, cd 3.2 s | They stopped throwing slag and threw a small sun. | La Borra |
| 12 | ABSOLUTE ZERO | Cryo Caster L5 + Time Shard | frozen enemies stay frozen 3.2 s; after 12 frozen kills the whole screen freezes 2 s (charge-based, no timer) | The coolant ran out of room to be cold. | Infinite Corridor |
| 13 | EVENT HORIZON | Singularity L5 + Lucky Star | black hole r 2.2; eaten enemies drop +50 % dust and may drop 3s; every 20 eaten, a jackpot burst of dust | Everything that falls in comes back as luck. | Gorgeous Moon |
| 14 | DEMOLITION FIELD | Minelayer L5 + Crit | mines crit x3 at 30 %, chain radius x1.5, spacing 0.7 u: the trail is a dense field | The buoys learned to blow up in order. | (Santa Water + Bone ending) |
| 15 | FLAK CURTAIN | Tailgunner L5 + Twin | two curtains, rear-left and rear-right, shells doubled | One gunner became a wall. | (Phiera Der Tuphello ending) |
| 16 | FORTRESS | Sentry L5 + Echo | one bastion turret with 4 barrels, hp 12, an echo turret that fires 1 s behind it | A turret that echoes itself into a keep. | (Peachone ending) |
| 17 | SALVAGE FLEET | Scavenger L5 + Stardust Siphon | three small scavengers roam, collect and throw shots; each pays +25 % dust on its own catch | One junk dealer, a whole fleet. | (Gatti Amari ending) |
| 18 | PULSAR | Beacon L5 + Overclock | the beacon pulses continuously after 2 soaks, the ring rate ramps with the finger hold, every burst reaches the edge and stuns all | A lighthouse that went supernova on a schedule. | Pentagram evolution |
| 19 | THERMAL SHOCK (union) | Solar Mortar L5 + Cryo Caster L5 | fireballs on a frozen enemy detonate for x3; shards that hit a burning enemy shatter at once; the second drone's slot becomes an empty '+' berth | The fire and the cold agreed on one thing. | (a union evolution) |

Module sharing (resolved double-booking). Because the module stays, ARC, CRIT, BIG SHOT, OVERCLOCK and SPLIT each pair with two weapons and nothing else changes
(each WEAPON evolves at most once, so a squad with Arc can evolve Corona AND Thunderhead). The owner's pairings are kept exactly; no module had to be changed.
Solar Mortar has two routes (Big Shot -> Solar Flare, Cryo Caster -> Thermal Shock); taking one consumes the mortar, so it is a real choice, and it is the only weapon with two.

### 4.2 Readiness rule (when an evolution is offered)
An evolution has THREE visible states on the HUD (Codex risk 5): **NEEDS SOCKET** (the weapon is L5 but its module is not in the rack, or the rack is full of other modules: the module chip pulses dim and the card is dealt only if it is legal), **READY FOR CHEST** (the weapon is at L5 and flying (not knocked out), and its module is in the rack at any level: the chip and the drone pulse together, and the next vault or chest holds the forge card) and **FORGED**. (Thermal Shock: both weapons at L5.) Recipe assistance is only ever applied to LEGAL cards (never a module card a full rack cannot take).
- **Vault and chest (the main way).** When any evolution is READY, the first pick of a boss vault, and any elite-chest pick, contains an EVOLUTION card in slot 1: a
  "forge" card, always at least Epic-bordered. If several are ready the card shows the first by recipe order and a swipe cycles through the others.
- **Level-up picks (the fallback).** A normal level-up pick shows an EVOLUTION card ONLY when no other card can be dealt (no drone room, no rack room, every drone and module maxed:
  today's STAR DUST fallback card). It replaces that dust card.
- **One-step-away assist (not a guarantee).** While a recipe has exactly one half missing, the other half is dealt 2x as likely (a missing module on a pick; a weapon at L4 offers
  a +1 level-up first). After two boss vaults with an unfinished recipe in the squad, the NEXT vault guarantees the missing half as a card (pity, section 5.3).

### 4.3 The evolution moment (design)
1. the forge card is tapped: the world is already frozen; the camera pushes in on the weapon drone (0.3 s);
2. the module chip lifts out of the rack and links to the drone (3.4 f);
3. the drone shakes, a white ring pulses, the sprite swaps to the evolved placeholder (a 0.5 s slow-mo at 25 %), the name and the one-line story appear under it;
4. the chip reforms in the rack; the evolved drone's first volley is its signature (bright, once).
Skippable by tap. The Codex entry is revealed and its clip unlocked at this moment (section 7).

---

## 5. Loot and the gamble loop

Goal (owner): upgrades must feel impactful and gamble-like, not "artificial". The mechanics stay honest: odds are shown, the near-miss is a flourish on real rolls, and
extra luck is VISIBLE (a meter), never hidden.

### 5.1 The deal (CHANGES to `DronePickDeck`)
Card kinds: NewDrone, DroneLevelUp, NewModule, ModuleLevelUp, Recruit, Evolution (forge), Dust. Rarity sets the size of the one pick:
| Rarity | Drone | Module |
|---|---|---|
| Common | +1 level or new at L1 | +1 level or new at L1 |
| Rare | +2 levels or new at L2; RECRUIT appears from Rare | +2 levels or new at L2 |
| Epic | +3 levels or new at L3 | +3 levels or new at L3 |
| Legendary | straight to L5 (the sixth "Mastery" step is retired: Legendary is the jump) | straight to L5 |
- Each card picks a kind: with both a drone option and a module option, 65 % drone / 35 % module (module share is 0 when the rack is full and nothing to level up, 0 for a bullet module with no gun to use it).
- While there is room in the squad or the rack, at least one card is a NEW drone or module (the weakest card gives way), as today.
- Banish works on a new module too (3 a run, shared with drones). Reroll is unchanged (one pause + the run's dust, 15 doubling).
- **Sockets.** Run level 5 and run level 10 each unlock one socket, and each boss beaten unlocks one (a chip-shaped lock opens with a short flourish; never more than 6).
- A maxed squad AND a full, maxed rack: the cards pay star dust as today, and an evolution card replaces one dust card when something is ready (4.2).

### 5.2 Where the dust "coins" go
Star dust is the XP (level bar) AND the reroll currency: unchanged. Elite chests (12 % of elites) and boss vaults (1 / 3 / 5 picks) keep their odds, with the additions below.

### 5.3 The gamble layer (new, concrete)
1. **Reel reveal.** The three cards land as three reels (0.6 / 0.9 / 1.2 s), each a vertical strip of drone/module glyphs sliding to a stop on the real card. The rarity
   COLOUR reaches the card border first (a beat before the face), so "it is gold" lands before "it is the Prism Ring". Epic and Legendary reels slow-roll (+0.35 s), with a rising
   haptic tick and a violet / gold crack of light. Common and Rare snap into place.
2. **No fabricated near-misses (Codex).** The reel strip shows only REAL candidates (other cards of the dealt rarity and kind from this very deal), never invented "so close" symbols. The tension comes from the rarity colour landing first, the slow-roll and the haptic ramp. **One tap skips the reveal without selecting a card** (important across a five-pick vault).
3. **Fortune meter (pity, visible).** A thin arc of pips around the level bar that SHOWS the whole run to the guarantee (14 pips; the odds bonus caps at pip 12, pips 13-14 are the hard-pity countdown). Each LEVEL-UP pick that deals no Epic or Legendary card adds a pip; each pip adds +0.6 % Epic and +0.1 % Legendary
   (so a full meter: Epic 4 % to 11.2 %, Legendary 0.5 % to 1.7 %). At 14 dry picks in a row the next level-up pick has one Epic card guaranteed (hard pity). Any Epic or better DEALT empties the meter.
   LUCKY STAR scales the gain (+4 % / +8 % / ... +20 % relative Epic+ odds, section 3.3). Chest and vault picks do not touch the meter.
4. **Chest aura shows its worth.** The elite chest's rarity (its best card) is rolled when it drops and tints it (Rare cyan / Epic violet / Legendary gold; a faint spark ring on the top two). Risky to pick up? It is a
   decision: a gold chest near a boss volley is worth the danger. The chest keeps its guarantee (one card at least Epic).
5. **Vault tumbler.** A vault shows its pick count as sealed dots (unknown until opened: 1 / 3 / 5), and each pick lights a dot. The last pick of a vault of 3 or 5 is dealt one rarity higher on one card (Boss odds 90 / 10 become 80 / 20 for that card).
6. **Wager (voluntary risk).** On a revealed card, HOLD it for 0.6 s to WAGER one pause (the same pause a reroll costs): 30 % the card is re-rolled one rarity higher (same drone or module, bigger jump), 70 % nothing changes and the pause is gone. One wager a pick. **It is only offered when success IMPROVES the actual card** (not an L4 to L5 card that is already L5 either way, not a Legendary, not with no pause left) and the button shows the exact stake and prize ("1 pause - 30 % - L2 to L4"). A real cost, a real thrill, and the player chooses it.
7. **Mystery crate (rare, risky).** From run level 4, 12 % of picks add a FOURTH face-down card (rarity hidden): Common 40 / Rare 38 / Epic 18 / Legendary 4 (a better-than-level-up average). Face-down means you take it blind, with one honest clue: a weapon-or-module rattle sound. **Hidden until the player's 3rd run** (and the FirstFlight rules still apply: no stacked picks, banked level-ups).
8. **Evolution as a jackpot.** The forge card (4.2) uses the Legendary reel (slow-roll, gold crack, the slow-mo of 4.3): it is the biggest "win" in the game and happens at the vault, where the player has fought for it.
9. **Honesty.** The odds table is one tap away on the pick screen (a small "i"): level-up 72 / 23.5 / 4 / 0.5 shifted by the Fortune pips shown on the bar. No hidden luck.

### 5.4 Pick-moment prototypes (from the Codex review; to try, in order of cheapness)
1. A Picket L3 card fires one tracer, then shows the second wing crossing the lane it did not cover.
2. A wager previews the exact winning salvo as hollow missiles; success fills their silhouettes with one ignition sound.
3. Each dry pick lights a star; the fourteenth completes the constellation and labels the next deal "EPIC GUARANTEED".
4. The mystery crate rattles with a weapon or module sound (one honest clue, rarity hidden).
5. Pin one recipe as a navigation beacon: matching cards show the ingredient and the socket it would occupy.
6. The pilot aims the evolved drone's first signature volley with the normal resume touch.
7. Thermal Shock previews by alternating a frozen target and its fire detonation; the second berth turns into a '+' before the player commits.
8. Multi-pick vaults play a rising three-note or five-note docking cadence; fast taps still play the final chord.

### 5.5 Tuning notes
Target feel (to confirm on a phone): about one Epic every 4-5 minutes at the median pace without pity, and the first Legendary around run level 12; a full Fortune meter turns a dry streak into a likely Epic. Median run length is a few minutes of levelling; the numbers ride on the existing curve (`RunLevel.Need`).

---

## 6. Enemy health bars, balance, clutter, performance

### 6.1 The decision: enemies get HEALTH BARS (the player keeps hearts)
Today every ordinary enemy carries two hearts, elites three or five, bosses 13 to 19, and a plain drone bullet takes one heart whatever its weight (it rounds up to the next quarter,
`FloatieGuns.Damage` via `HeartDamage.InQuarters`). That wastes the whole roster: a 0.15-shot Singularity tick, a 0.3 Cryo shard or a module's 0.75 child hit cannot show what it did.
**Enemies switch to a health bar; the player keeps hearts.** Chip damage then matters, a tick is worth exactly what it says, an evolution visibly shortens a fight, and enemy HP can rise
gradually over a run so the squad's power curve has something to push against.

**Unit: 100 HP per legacy heart.** A plain Picket bolt is 100 HP, a quarter shot 25, a Singularity tick 15. The weapon tables in this document stay in SHOTS (1.0 shot = 100 HP).
The bullet path stops rounding to quarters: it passes exact HP, and divided volleys (a Twin pair, a Split burst) keep fractional remainders so nothing is lost to rounding.
The player's hearts, the ship's i-frames and hostile damage are untouched.

### 6.2 Spawn HP and the one growth curve (starting values from the Codex review; to be tuned from the baseline)
HP is decided ONCE at spawn and snapshotted: a pickup never heals or hardens an enemy already being fought.
| Target | Spawn HP |
|---|---|
| Ordinary enemy | Start at **200**. After the opening fifth of a run, authored veterans are **300** and armoured hulls **400**, through the existing tier eligibility. Times **1.12^(w + p) x (1 + 0.15 q)**. |
| Elite | Base **100 x EliteDef.MaxHearts** (600 for three authored hearts, 1,000 for five). Times **1 + min(0.50, 0.06 w + 0.10 q)**. |
| Boss | Base **100 x BossConfig.HeartsForWorld(world)**: **1,300** on any starting planet, then +100 per world, including wraps. Times **1 + 0.15 q**. |
Variables: **w** = worlds cleared since this run started; **p** = the current world's flight progress, 0 to 1; **q** = combat power, 0 to 1, sampled on world entry (the squad's drone levels, modules at 0.5 a level and evolutions at +4, section 6.6;
economy modules excluded). Example: world 1 half-way at q 0.3 is 200 x 1.058 x 1.045 = about 221 HP; world 4 two-thirds through at q 0.6 is 200 x 1.55 x 1.09 = about 338.
**One place.** This curve REPLACES the old loop and world HP multipliers (`LoopDifficulty.EnemyHearts` and the hearts-per-enemy growth) rather than stacking on them (Codex risk 2). Hostile
fire rate and the crystal extra shot keep following `PlayerPower` independently; they are not changed. A before/after-forge comparison on an identical wave is a standing test.

**Rollout in two stages behind two flags (Codex).** Stage A, flag `enemy_hp_bars`: the bars appear with the legacy totals EXACTLY (hearts x 100, crystal to blue to red overflow preserved), so a flag-on run plays exactly like master.
Stage B, flag `enemy_hp_curve`: the curves above replace the old multipliers. Preserved in both: the crystal / blue / red layers as ARMOUR NOTCHES on the bar, the spawn-time crystal threat flag, the elite red-health phase and last-heart retreat thresholds,
and the boss's time-or-health phase progression; one-hit hazards (rocks and mines) and the tutorial's enemies stay one-hit; the pause-teleport blink still kills ordinary enemies, deals 200 HP to an elite and a ship strike 100 HP (as the Codex read the code).
**Ultimates keep their rules:** they execute ordinary enemies, deal 100 HP per accepted elite contact under the existing firing allowance, and deal 100 x the accepted boss weight after the live ship scaling and caps (the audit's probe omits the live modifiers).

### 6.3 What the player sees (placeholders: code-drawn quads)
- **Small enemies:** a thin bar appears 0.7 flight-seconds after the enemy SURVIVES a hit, then fades; buried targets (burrowers) show none. Armour boundaries are notches, a crystal layer a small glyph.
- **Elites:** a persistent thin bar above the hull. No outline or border box on the enemy itself (the no-borders rule); the bar's own thin track is fine.
- **Bosses:** ONE fixed segmented HUD bar beside the escape clock; each segment is one legacy heart (13 to 19 segments), so the old language survives. A segment's size is its share of the boss's HP, which grows with the curve.
- **Numbers (owner override of the Codex).** NO floating numbers for ordinary chip hits (they would cover the screen). Small pixel numbers appear for: **critical hits (gold)**, **evolution hits**, and **kills on elites and bosses**. A settings toggle ("DAMAGE NUMBERS", on by default) hides them all; reduce-motion makes them fade in place with no drift.
- Bars and numbers are pooled and batched (section 6.8); under load the numbers shed first, then the small-enemy bars.

### 6.4 The boss invulnerability question: what the code actually does
The owner's earlier decision (2026-10-20) was a boss that is invulnerable for about 0.25 s after a hit and nothing else limiting it. **The code today does not do that.** `BossConfig.HitInvulnerableSeconds` = **0**,
`BossEncounter.TakePlayerHit` lands every positive hit (it returns Landed without opening a window), and the `hitWindow` field is only ever zeroed and counted down. The ordinary-enemy window (`Toughness.HitWindow`) is also 0.
The Codex review is right: **there is no boss i-frame today**, so every earlier statement of "0.25 s" in this document was wrong and has been removed. All balance is therefore in LANDED HP per second with no per-hit gate; a weapon's own re-hit gap
(a saw's 0.5 s, a laser tick's 0.2-0.3 s) is the only limit. If the owner wants the 0.25 s window back it is a one-constant change plus a test, and it would lower every contact weapon (open question 1).

### 6.5 Damage budget, in landed HP per second (Codex risk 1)
Hits that LAND count; a perfect-contact plain drone is 100 HP / 5 s = **20 HP/s** against a boss (its cooldown is x2.5 slower while a boss is up), but real uptime (aim, boss movement, phase shields) is about a quarter to a third of that.
| Case | Target landed HP/s against a boss |
|---|---|
| Weapon L1 | 1.5 - 2.5 |
| Weapon L3 | 3 - 4.5 |
| Weapon L5 | 5 - 7 |
| Evolution | 10 - 14 (never more than 2x its L5 weapon) |
| 3 x L5 weapons + 3 modules (no ultimate) | 17 - 25, so the **first boss (1,300 HP, up to 1,495) dies in 60 - 80 s** |
| 3 x L3 weapons + 2 modules | 9 - 13: the boss is killable in time only with one ultimate cast |
The boss's escape clock is **105 s** (`BossConfig.EscapeSeconds` = 120 - 15). The first boss must therefore be comfortable at an L5 squad, tense at L3 and an escape at L1.
Rules: (1) a non-gun weapon takes a BOSS contact scale (a tuning knob, start 0.3) because a gun is slowed 2.5x against a boss and an aura is not; (2) re-hit gaps are per attacking weapon and target; (3) ordinary enemies take exact HP now, so a tick is a tick;
(4) the gun cooldown floor stays 0.5 s; no module stack may shorten a non-gun re-hit gap under 0.2 s; (5) Scavenger and Singularity have a small measurable boss floor even with nothing to catch or pull (see their entries).
**Stage 1 (the baseline) measures all of this on seeded fights** before any weapon ships; the table is a starting point, not a promise.

### 6.6 Against the ship ultimates ([audit](ship-ultimate-power-audit.md))
In the new unit the fully upgraded ultimates are 0.34 to 15.18 boss hearts a minute, i.e. **0.6 to 25 HP/s averaged over the charge** (median 2.05 hearts/min, 3.4 HP/s; Ligher 25, Gold Warden 13, Solar Fang and Paragon 10). The point is the SHAPE: an ultimate is a SPIKE (about 100 to 740 HP in one to three seconds, x0.75 against a boss), the squad is the BASE. An evolved squad (10 - 14 HP/s per drone)
would out-sustain the weak ultimates (Lightning 0.7, Paranoid 0.3 hearts/min); the audit already flags those as the weak ones, and this document does not tune against them. Compare each ultimate's spike to the squad's 60 - 80 s kill line: no single cast may take more than a fifth of the first boss.
**Enemy scaling of the squad (power):** `PlayerPower` and `HeartTiers` read the squad; v3 counts a weapon's level as today (its core level), a module as 0.5 per level, an evolution as +4 (replacing the old fusion bonus of 2), and excludes empty '+' berths (they were open Gunners before and inflated power: Codex risk 4).

### 6.7 Shots, clearing and the bullet pool (Codex risks 6, 7, 9)
- **Clearing.** Enemy projectiles carry a CLEARABLE flag. Ordinary enemy shots are clearable; a boss's signature patterns are NOT (an interceptor or an aura may push them, never delete the pattern that defines the fight). A test counts the shots that survive a hull-width lane with Prism, Corona and Saw Moon all on, so dodging is never solved by sitting still.
- **Pool.** The 128-bullet pool decides damage today (a full pool truncates a volley). v3 RESERVES 96 for primary volleys, caps secondary spawns (Split shards, Echo ghosts, mini-seekers) at 32, pools the bar quads separately, and sheds cosmetic trails first. A full pool must never silently drop a primary volley.
- **Modules** multiply: the child-hit rule (section 3.2) and the per-module ceilings keep single-target damage inside the table above; crowd coverage is budgeted separately.

### 6.8 Screen clutter and performance at 10 drones, 60 fps, mid-range phone
| Budget | Cap | How enforced |
|---|---|---|
| Squad update | 1.2 ms average per frame at 10 drones | one `DroneSquadRunner` ticks all drones (no per-drone MonoBehaviour Update); contact tick at 20 Hz, not per frame |
| Pooled bullets | 128 shared (96 primary + 32 secondary) + 40 beam / segment quads | the existing pool; overflow drops the OLDEST cosmetic one |
| Allocations | 0 per frame | no LINQ / closures in the squad; NonAlloc physics with one shared buffer; a test counts GC allocations over 600 frames at 10 drones |
| Overlap queries | at most 40 per frame | staggered across frames (1 in 3), results cached 50 ms |
| Mines / pools / sentries | 12 / 8 / 2 alive | oldest recycled |
| FX per drone | 16 particles, 4 lines | thin (alpha about 0.5), no additive stacking, shed first under load |
| Sprites from the squad | at most 300 renderers, shared atlas, one material per FX class | SRP batcher friendly |
| Health bars and numbers | one dynamic mesh for all bars, a pooled pixel-font for numbers | at most 24 bars and 8 numbers at once |
| L5 showcase | one at a time, 0.5 s | queued; skipped under load |
Dynamic shedding: if the last 30 frames averaged over 14 ms, drop in this order: (1) damage numbers, then module on-shot sparks and trails, (2) small-enemy bars and drone trails, (3) FX alpha by 30 %, (4) never gameplay. Above 6 drones FX alpha x0.7 and per-drone particles halve.
**On-device profile (Codex risk 9):** ten drones with Cluster Swarm, Spectrum and incoming fire on a warm phone; record missed spawns, GPU time and p99 frame time. This is a release gate for the roster, not only a unit test.
Clutter rules: no two drones share a placement slot (the solver separates them by 0.45 u); lasers and rings are 1-3 px; the hull and tail flames always stay clear (FX draw UNDER the hull's sorting layer). The ten-drone capture on a 480x854 phone and a Flip cover (the existing DroneSquadReview export, extended in stage 4) must show every drone distinct.

### 6.9 What removing Medic and Shield Warden changes
Two drones fewer and no defensive drone at all: survivability stays in the ship's hearts, the pause, its ultimate and its secret power. Aegis (their fusion) is gone with them. Dust levels and rarities keep the squad's power rising, so there is no healing hole to fill.

---

## 7. Codex

### 7.1 Entries (all of them)
55 entries across three tabs (the existing DRONES page from branch `feat/preview-videos` lists a data-driven `DroneEntry` list; v3 is data only):
**WEAPONS (18):** Saw Moon, Prism Ring, Corona, Thunderhead, Pinball, Arc Welder, Picket, Falcon, Tailgunner, Missile Pod, Solar Mortar, Cryo Caster, Minelayer, Lancer, Beacon, Singularity, Scavenger, Sentry.
**MODULES (13):** Twin, Big Shot, Rapid, Overclock, Lucky Star, Stardust Siphon, Time Shard, Pierce, Split, Ricochet, Arc, Crit, Echo.
**EVOLUTIONS (19):** the table in 4.1. (Atom fusions keep their own category as on the branch.)
Each entry: id (the registry key, section 8.1), name, category, **story** (weapons 2-3 sentences: section 2; modules 1-2 sentences: below; evolutions: the line in 4.1), **how to unlock**, recipe (evolutions: the weapon and module ids, shown even while locked), and the clip steps.
**How each unlocks.** A weapon / module is FOUND when a card of it is taken in any run (new type or level-up). A weapon's L3 and L5 steps unlock when that level is first reached; a module's L1 and L5 clips unlock the same way. An evolution is FOUND when it is forged (the forge moment, 4.3), and a locked evolution still shows its recipe (a hint, not the answer's clip). The how-to text while locked:
weapon: "FIND IT ON A LEVEL-UP CARD IN A RUN"; module: "FIND IT ON A LEVEL-UP CARD; IT FILLS A RACK SOCKET"; evolution: "TAKE <WEAPON> TO L5 WITH <MODULE> IN THE RACK, THEN OPEN A BOSS VAULT OR AN ELITE CHEST".

### 7.2 Module stories (Codex-ready)
| Module | Story |
|---|---|
| TWIN | A surplus coupling that welds a second barrel to every gun it passes. Nobody asked for the second barrel, but nobody sent it back. |
| BIG SHOT | A fat cartridge kit scavenged from a siege mining rig. What it hits stays hit. |
| RAPID | A manual for loading the gun in half the time. Pilots swear the pages are the only thing that was ever fast. |
| OVERCLOCK | A pressure clamp bolted to the throttle. Hold your finger down and every gun on the ship gets hotter. |
| LUCKY STAR | A star-chart card that always seems to be face up on top of the deck. Dust bends toward its pilot. |
| STARDUST SIPHON | A lamprey rig on the tail that drinks the dust a wreck leaves behind. It pulls it in from farther every time. |
| TIME SHARD | A splinter of a stopped clock. When you lift your finger it holds your last shots in the air, and it keeps lingering effects lingering. |
| PIERCE | A needle-nosed round that does not stop for hulls. |
| SPLIT | A fragmenting charge: one hit becomes a shower. |
| RICOCHET | Ball-bearing coating that bounces a round back into the fight. |
| ARC | A little capacitor that lets a hit jump to the next hull in reach. |
| CRIT | A targeting chip that sometimes sees the weak point. When it does, it is tripled. |
| ECHO | A ghost relay that replays your volley a moment later. The second volley is never quite late. |

### 7.3 Preview videos (ties into feat/preview-videos)
The branch defines `DroneEntry` (id, name, category, story, effect, howTo, recipe, `DroneStep`[] = {label, level, clip}) and `DroneClipCatalog` / `PreviewClips` (MP4 360x504, looping, in `StreamingAssets/PreviewVideos/<id>.mp4`, indexed at build). v3 changes only the DATA:
- clip ids: `wpn-<key>-l1`, `wpn-<key>-l3`, `wpn-<key>-l5` for weapons; `mod-<key>-l1`, `mod-<key>-l5` for modules; `evo-<key>` for evolutions (the branch's `form-` / `shot-` / `perk-` / `fusion-` prefixes are retired; a missing clip is never an error, it falls back to the still art as today);
- a new `DroneRoster.Build` reads the single definition table (`DroneDefs`, stage 4) instead of `DroneTypes.FullPool`, so the Codex and the game cannot drift;
- the removed types keep `hidden = true` entries (saves stay valid).
**Capture (headless):** one scripted `DroneClipScenario` per clip (the build, the flight path, a set enemy wave, the L5 slow-mo), recorded by the same batch-mode capture harness as the marketing footage (#653: levels 1-2 mode, runs with the screen locked). 3 s loops, placeholder art is fine; the clips regenerate when the art swaps.

---

## 8. Migration

### 8.1 Types, flags, saves
- **`DroneType`.** The enum is rewritten (`DroneTypes.Count` 40 to 18 weapons + 13 modules + 19 evolutions; an open slot is a state, not a type). The persisted identifier is the STRING KEY (`DroneTypes.Key`, Resources/DronePicks/<key>), not the int, so renames cost nothing in saves. Keys:
  gunner to picket, sweeper to tailgunner, hunter to falcon, orbit_blade to saw_moon, sentry stays, nova_pulse to beacon, missile_pod stays, lance to lancer, tesla_coil to thunderhead, mine_layer to minelayer, magnet to scavenger, frost_rounds to cryo_caster, burn to solar_mortar, gravity to singularity; modules keep their keys (twin, pierce, split, ricochet, arc, rapid, big_shot, crit, overclock, siphon, lucky_star, time_shard, echo); evolutions: buzzsaw_halo stays, storm_crown to storm_front, napalm_field to demolition_field, chrono_loop to absolute_zero, glacier_pulse to thermal_shock (discovery credit only), cluster_swarm and railgun and deadeye stay; hyperdrive retired (Overclock + Rapid are both modules now).
- **Removed.** shield_warden, medic, aegis, hyperdrive: their keys stay in `DroneDiscoveryStore`'s "droneLog" string untouched (unknown keys are kept by design) and their entries are `hidden`.
- **`droneLog` (the Codex discovery log, "key:bestLevel").** A reader maps old keys to the new ones on load (best level wins); the Mastery level 6 maps to "reached L5 + a Mastery" and counts as L5 for clip unlocks. Clips are re-derived, never stored.
- **Flag.** `drone_wave2` (default off) is folded into one new flag `drone_v3` (Group150, default OFF while the PRs land; the flip in stage 6 turns it ON for 1.5). `drone_wave2` stays readable as an alias for one release, then is deleted. With `drone_v3` off the game is exactly master (the current picks, first-slice types, the 10 first fusions), as wave 2 promised.
- **Mastery (the sixth level)** is retired. A run that has a Legendary and a maxed squad gets an evolution instead (4.2) or dust. Nothing persists across runs, so there is no save to migrate.
- **Run state.** The squad, the rack and the Fortune meter are per-run (cleared in `DroneBuild.BeginRun`). Nothing new is saved except the Codex log; the Fortune meter and the rack do not carry between runs.
- **Limit Break / slots.** No changes: `DroneSquad.Capacity` 10, `RunCap` 6 or 2x starting; the rack is separate (3 to 6).

### 8.2 Achievements (`lvl_*` ids)
The ids are PERMANENT (store rows exist), so every id stays and only its logic moves:
| id | v3 meaning |
|---|---|
| lvl_run_5 / 10 / 15, dust_pieces_*, lvl_streak, lvl_boss_sweep, lvl_chest_*, lvl_card_rare / epic / legendary | unchanged |
| lvl_fusion_first ("Better Together") | forge the first evolution (the store text is updated to say evolution: owner decision) |
| lvl_fusion_all ("Fusion Reactor") | forge all 19 evolutions (count = `DroneTypes.ActiveCombos.Length` becomes the evolution count; local only if the store row has no step count, to be checked) |
| lvl_drone_l5, lvl_squad_l5 | a weapon at L5 / a full squad of L5 weapons (modules do not count toward the squad) |
| lvl_mastery_first ("Mastered") | the first evolution is the new "mastery" moment; the id stays |
| lvl_mastery_all ("Grand Master") | reach L5 with all 18 weapons (the old "every drone type's Mastery") |
| lvl_recruit_full, lvl_reroll_10, lvl_banish_10, lvl_maxed_dust_* | unchanged |
New in-game-only ids (no store rows): rack full (6 sockets), wager win, mystery crate opened, first Fortune full meter. The store descriptions of the four renamed achievements are edited in Play Console and App Store Connect when 1.5 ships (a store-setup checklist item for the owner).

---

## 9. Implementation plan (ordered PRs)

Rules for every PR: behind a flag that is OFF until the last stage (`enemy_hp_bars`, `enemy_hp_curve`, `drone_v3`); with a flag off the game is exactly master; no PR waits for real art (placeholders from stage 4, section 10);
tests run on CI (local Unity one at a time for captures); one PR per concern, each in its own workspace. The six stages are the Codex review's order, each with its acceptance tests; the sub-PRs are the work packages inside a stage.
**Gate: the roster is NOT filled in until stage 4's on-device proof passes (Codex risk 10).**

1. **Baseline.** `DroneBaselineTest` plus a tool: seeded stationary and moving bosses, clustered enemies and incoming volleys; record landed damage by source (gun, ultimate, ram, blink), kills, escapes, the plain bullet's real boss value and the current pause-exploit surface. Output: a measured table that replaces the 6.5 starting values. Acceptance: reproducible to within a few percent across runs.
2. **Bars only** (flag `enemy_hp_bars`). The bar renderer (one batched mesh), the elite bar, the segmented boss HUD bar, notches, buried-target hiding; HP = hearts x 100 EXACTLY. Acceptance: `LegacyHpParityTest` (same kills at the same hits as master), crystal / blue / red overflow, burrowing, pooling, the player's hearts untouched, phone and Flip captures, flag off = master byte-for-byte in behaviour.
3. **Numeric damage and scaling** (flag `enemy_hp_curve`). Exact-HP damage with fractional carry, the single spawn-HP curve (6.2), damage numbers with the settings toggle. Acceptance: extend `QuarterHeartsTest`, `HeartTiersTest` and `EliteScriptTest` for fractional hits, armour, simultaneous lethals, single rewards, every ship cast and world wraps; an identical-wave before/after-forge comparison; ultimates against the live scales.
4. **Roster slice, rack, and the on-device proof.** `DroneDefs` (single definition table), the `DronePlacement` solver and its ten strategies, the pause rule engine (queued actions, frozen charge), the empty '+' berth state, the art registry and procedural placeholders (section 10), the module rack and its install animation, the L5 showcase hook, the `DroneAudit` fixture, and ONE gun (Picket), ONE contact weapon (Saw Moon), ONE placed weapon (Beacon), plus ONE complete forge (Saw Moon + Ricochet = Buzzsaw Halo).
   Acceptance: tests for the empty berth (no targeting, power or overcharge), Limit Break 5 to 10, sockets `min(6, 3 + bosses + level 5 and 10)`, charge freezes on a lift, retained modules, anchors stay in view on a phone and a Flip cover, zero allocations over 600 frames, save-key mapping; **and an on-device session**: control feel with one finger (lift / resume), readability, the ten-drone profile. Only then the roster fills.
5. **Draft and forge.** The new deal (mixes, caps, banish for modules), readiness states (NEEDS SOCKET / READY FOR CHEST / FORGED), legal-only recipe assistance, the Fortune meter and hard pity, the reel reveal and skip, wager (only when it improves the card), the mystery crate (level 4, hidden until run 3), chest aura, vault tumbler, odds panel, the pick-moment prototypes (5.4).
   Acceptance: seeded rerolls, banishes, dry streaks to pip 14, level-4 and run-3 gating, Legendary jumping to L5, competing recipes, the evolution card as a normal card ONLY as the last fallback, haptic and reduce-motion gating.
6. **Content batches and release.** In batches, each with ladder tests (L1..L5 numbers), the L3 behaviour test, the L5 showcase event and a pause test per weapon: **A** orbit and aura (Saw Moon to finish, Prism Ring, Corona, Arc Welder); **B** guns and strikes (Falcon, Tailgunner, Thunderhead, Pinball); **C** heavy (Missile Pod, Solar Mortar, Cryo Caster, Lancer: the fire-vs-ice distinction test and the Missile Pod target-class test); **D** zone and utility (Minelayer, Singularity, Scavenger, Sentry, plus Beacon's conflict test against Sentry); the other 12 modules; the 18 other evolutions and the Thermal Shock union; then the Codex, preview-video data, migration, achievements, the `drone_wave2` alias and the flag flips (default ON for 1.5), the balance pass from the measured table, and a sustained 60 fps profile on a warm phone.
   Acceptance: every ladder and recipe, Thermal Shock, the skippable 0.5 s showcase once per drone per run, `DroneDiscoveryMigrationTest`, `AchievementCatalogTest` (ids unchanged), flag-off parity, sustained 60 fps.
7. **Cleanup (after 1.5 ships one release).** Delete the wave-2 code paths and the old fusion table, the flag aliases, the heart-based enemy code; update dust-levelup.md and drone-progression.md.

---

## 10. Art: placeholders now, final asks later

**Everything is a placeholder until PixelLab / Codex credits return. No PR is blocked on real art.** One registry, `DroneArtRegistry` (stage 4), is the only place that picks a sprite:
- known path: `Resources/DroneArt/<id>/<slot>.png`, slots: `body` (idle), `body_fire`, `body_l5`, `proj`, `impact`, `icon` (64 px card icon, also the Codex still), `chip` (modules, 14-16 px), `fx_<name>` for named effects. Evolutions use the same slots under their own id.
- resolution: dropped sprite in that path wins; otherwise the procedural placeholder for that slot (a coloured pixel silhouette generated from a small recipe in code: shape + palette + frame count), so a missing file is never an error;
- the Codex still art (`icon`) and the preview clips (section 7.3) re-resolve through the same registry, so a swap shows everywhere;
- point filtering, pixel-perfect, same pixel density as the player ships; thin FX only (1-3 px), low glow, never covering the hull; no pink outside the Space world (placeholder palettes obey it).

Final art asks (for later), per item. Every weapon needs body idle (2 frames), fire (2), L5 body (a distinct sprite, 2 frames), the projectile / FX, the impact and a 64 px icon.
| Drone | Body (idle / L5) | Projectile / FX | L5 look |
|---|---|---|---|
| Saw Moon | grey-cyan disc with teeth / bigger amber-trim disc | none (the blade is the sprite), spark | boomerang blades, comet trail |
| Prism Ring | cyan crystal buoy / four crystals | thin laser line (2 caps), link beam | rotating square |
| Corona | amber vent collar under the hull | thin heat ring, ember mote | white corona with flares |
| Thunderhead | small dark cloud / anvil cloud | jagged bolt (3 variants), fork line | anvil cloud, forked bolt |
| Pinball | launcher on the shoulder; teal ball | ball, bounce spark | comet-tail ball |
| Arc Welder | teal welder tip, flank clamp | plasma crescent (3 sizes) | full ring lash |
| Picket | cyan wing fighter | cyan bolt | gun ports open, broadside bolt |
| Falcon | grey-green bird-ship | vapour trail | reticle bracket (UI sprite) |
| Tailgunner | rear gun pod | bolt, flak puff | wall of puffs |
| Missile Pod | grey bay pod / open-bay pod | rocket (2 sizes), plume | six trails |
| Solar Mortar | rooftop mortar, orange | fireball + arc shadow, pool (4 frames), flame tongue | flame bridge lines |
| Cryo Caster | pale-blue spear-gun | crystal shard, sliver, frost mist | ice tint, shatter burst |
| Minelayer | buoy tender | round buoy-mine, blink | finned hunter mine |
| Lancer | amber crane lance, parked | white beam (thin, wide) | searchlight sweep |
| Beacon | pylon with a lamp | pulse ring (2 sizes) | edge ring |
| Singularity | dark disc | accretion ring | pure black hole |
| Scavenger | boxy hook drone | tow cable, net | open net |
| Sentry | tripod turret / heavy turret | aimed bolt, drop-in dust | twin pods |
| '+' empty berth | thin ghost outline of a drone, dim | pulse when a new drone can land | none |
| Enemy bars, numbers | thin bar quad (small / elite), segmented boss HUD bar, armour notch and crystal glyph, pixel digits (white, gold) | placeholders are code-drawn quads and a tiny pixel font | none |
| Modules (13) | one 14-16 px chip each in the module colour | on-shot FX per 3.4 (13 small FX sets) | MAX frame |
| Evolutions (19) | one evolved sprite each (2 frames) | one signature FX each | the showcase frame |
The user's art direction notes (pixel-art neon, thin low-glow FX) apply unchanged.

---

## 11. Decisions (resolved) and what is still open

### 11.1 Decisions (the owner said GO on every recommendation)
1. **Damage unit:** a plain bullet's real boss value is MEASURED in the baseline (stage 1), then every weapon is set in HP (section 6).
2. **Non-gun drones:** no wall-clock cooldown; charge meters (hits, soaks, kills landed) for Corona, Lancer, Beacon, Singularity and the like.
3. **Module sockets:** min(6, 3 + bosses beaten + the run-level 5 and 10 milestones).
4. **Achievements:** every `lvl_*` id stays; the four renamed ones (Better Together, Fusion Reactor, Mastered, Grand Master) get their store text updated.
5. **Open slot:** an empty berth shown as a '+' ghost; no Cadet drone.
6. **Luck:** a visible Fortune pity meter, hard pity at 14 dry picks.
7. **Wager:** costs one pause (and is only offered when it improves the card).
8. **Mystery crate:** from run level 4, hidden until the player's 3rd run.
9. **Mastery:** the sixth level is retired; a Legendary jumps straight to L5.
10. **Evolutions:** a normal card only when nothing else can be dealt; otherwise guaranteed in the first vault pick or an elite chest.
11. **Unions:** only one in 1.5, Thermal Shock.
12. **L5 showcase:** 0.5 s, skippable, first time per drone per run only.
13. **Utility floors:** Scavenger and Singularity get a small damage floor against bosses.
14. **Placeholder palette:** code-drawn placeholders for the first playtest.
15. **Enemies get health bars; the player keeps hearts;** enemy HP rises gradually over a run (section 6).
16. **Damage numbers:** none for chip hits; pixel numbers for crits (gold), evolution hits and elite / boss kills; a settings toggle.
17. **Codex review adopted:** the 100 HP per heart unit, the spawn-HP table and curve as starting values, exact-legacy migration first behind a flag, all ten risks and their fixes, the eight pick-moment ideas and the six-stage order.

### 11.2 Still open (smaller; none blocks stage 1)
1. **Boss i-frames.** The 2026-10-20 decision (0.25 s after a hit) is not what the code does (it is 0, section 6.4). Keep it as it is (recommended: with exact HP and contact scales a window is not needed) or restore 0.25 s?
2. **The HP starting values** (200 / 300 / 400, 1.12 per world, +15 % per q, boss +15 % q) are the Codex's starting values; stage 1 and stage 3 re-tune them. Enemy HP growth is the largest feel change in the plan: playtest the first world on its own before the rest.
3. **Damage numbers default.** ON with the limited set above, as decided. Confirm after seeing it on a phone.
4. **Elite chests** drop on 12 % of kills and an escaping boss gives no vault: measure ready-to-forge time and the share of runs that end ready (stage 5) before raising the chest chance.
5. **Time Shard and Echo** have no Vampire Survivors analogue (they are ours); fine as marked.
