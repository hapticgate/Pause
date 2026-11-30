# Tide v4 (wild): Night Currents, "The Hollin Bank by night"

(Replaces the current night loop: green fractal plankton noise and swirl stamps, with wrecks, rocks and farms stamped over it.
Story and sketch v1, APPROVED 2026-11-30 ("love all of those scetches lets get it build please"); built.)

## Night variant decision
I propose sharing Tide v1's terrain: the SAME painted ground, graded night, with its own night life.
- Night Currents is literally the same sea after dark. The concept is the current seam, which is what lights up.
- **Budget:** Tide is at 21.97 of 22 MB.
  - Today's v1 overlays (1.75 MB) are the largest piece of a set.
  - The wild loops need only small overlays (breakers, seam glow, buoy).
  - Sharing one mid between v1 and v4 makes the night set's only new texture its overlay sheet.
- **Cost:** a small catalog change, so v4 can name v1's mid. I would check that this does not break BackdropResolutionTest or TideBakedTest.
- **Alternative, if you would rather not repeat the layout:** paint a separate night mid on the same plan. That needs about 1.6 MB, which has to come from the freed overlays.

## Natural logic: what lights up, and why
- **The seam:** dinoflagellates concentrate where the current meets the shelf water. The seam becomes a glowing line that flares and drifts north.
- **Breakers:** each set breaking on the reef and the Sandbank flashes blue-green as it rolls. Plankton lights up when the water is churned.
- **Whales and mantas:** surfacing and diving, they leave glowing trails in their zones (along the shelf break and the seam).
- **The moon:** a band of glitter on the swell crests, drifting slowly. It is a screen-space overlay, not painted.

## Layout, features, placement
Identical to Tide v1: see the v1 placement table. The life clusters are the same, and the reasons hold at night. The one
human trace is the same buoy. Its light is the only warm point in the loop: two white flashes, then a pause.

## Mood
Black water, a faint moon, and cold blue-green light only where the sea moves.

## Alive pass
- The seam glow pulsing and drifting north.
- Breakers flashing in sets.
- Whale and manta glow trails, and the buoy flash.
- Moon glitter drifting.
- No birds at night.
- The night grade comes from TideTuning (Night[4], brightness .55).


## As built (2026-11-30): alive overlays and cannon ground
Painted by Codex section by section against the plan (Art/Worlds/src~/wild_sea/paint_wild.py; style anchors Port Halvard + Forge City, same-planet references cut from the world's approved siblings), stitched and seam-vetted (wild_stitch.py), literal plan marks removed (wild_fixes.py), pixel-finished with the world's shared palette (wild_finish.py), installed with wild_install.py; the alive pass is wild_alive.py (every overlay has a keep-out disc; movers never touch them). Masks: every cell W (Tide cannons fall back to the afloat platform outside the alive discs; the pinned pieces are the baked overlays). No human props are dealt on a wild set.

## Placement (prop | site | reason)
The ground is v1's, byte for byte, so v1's zones hold, with the night's life:

| prop | site | reason |
|---|---|---|
| whales (dealt) | deep water along the shelf break, from the canyon north | Upwelling brings the krill; at night their surfacing lights the plankton. |
| mantas (dealt) | the seam water south of the bank | Plankton gathers in the convergence at the seam. |
| elite launch sites (floating) | the lee of the reef, the lee of the Sandbank, the calm water north of the bank's base | Only the bank breaks the swell. |
| isolated-danger buoy (painted) | on the reef | It marks the hazard; its Fl(2) is the only warm light in the loop. |
| no birds | -- | Night. |

| alive overlay | site (tile texels) | reason |
|---|---|---|
| the reef's breakers lit green by plankton | (470, 2052) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| the reef's breakers lit green by plankton | (545, 2008) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| the reef's breakers lit green by plankton | (615, 1962) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| the isolated-danger buoy's white flash | (570, 1945) | The buoy marks the reef (the one human trace); foam and weed ride the current seam north. |
| plankton glowing in the tide rip | (715, 1790) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| plankton glowing along the current seam | (392, 600) | The buoy marks the reef (the one human trace); foam and weed ride the current seam north. |
| plankton glowing along the current seam | (396, 1300) | The buoy marks the reef (the one human trace); foam and weed ride the current seam north. |
| plankton glowing along the current seam | (391, 2700) | The buoy marks the reef (the one human trace); foam and weed ride the current seam north. |
| plankton glowing along the current seam | (397, 3420) | The buoy marks the reef (the one human trace); foam and weed ride the current seam north. |
| the Sandbank's surf glowing | (150, 3548) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| the Sandbank's surf glowing | (232, 3530) | The swell breaks only where the bank shoals: the reef crest and the rip off its tip. |
| grey seals asleep on the Sandbank | (190, 3260) | The dry crest of the Sandbank is the only sand above water in the loop. |
| moonlight glittering on the swell of the deep | (790, 1100) | The moon glitters on the long swell of the deep, out in the open water. |
| moonlight glittering on the swell of the deep | (800, 2500) | The moon glitters on the long swell of the deep, out in the open water. |
| moonlight glittering on the swell of the deep | (790, 3700) | The moon glitters on the long swell of the deep, out in the open water. |

| cannon ground | site | reason |
|---|---|---|
| cannon ground | -- | none named: the Hollin Bank is open sea but for the Sandbank (y 3094..3458), and a low pass needs 2+ cannons on firm ground on every pass at every travel offset (story_sketch/gun_ground.py replay: 0 with the Sandbank alone). So this loop has no guns.json and its cannons are placed by Tide's standard rules. The Sandbank's dry crest is mask C (firm ground), so a cannon dealt there stands on sand, never on the seals (their keep-out). |
