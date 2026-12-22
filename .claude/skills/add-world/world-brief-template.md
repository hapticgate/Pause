# World brief template (Phase 0)

The starter proposals for World 5 Tide and World 6 Storm that used to live in this skill are gone (both worlds are built and shipped); this is the
template to fill in for the next world. Keep the filled brief in the scratchpad and paste its slots into every job prompt (`art-briefs.md` "Slots").
Everything marked **OPEN** needs the user's answer before Phase 0 closes. Names are working titles until he approves them. Build one world to the
release gate before starting the next.

Order today: `Space -> Frost -> Verdant -> Ember -> Tide -> Storm -> Desert -> Spire -> (lift-off) -> Space, loop + 1`. The next world is index 8.

## Hues that are already spoken for

| Owner | Hue (deg) | Note |
| --- | --- | --- |
| Space | indigo ~240-250, magenta ~330 (the only world with pink hostile cues, 312-326) | north-star nebula look |
| Frost | cyan/white ~180-200 | cue icy white-cyan 195 |
| Verdant | lime ~75-90, olive | cue jade 135 |
| Ember | orange ~20-40, black | cue amber 32 |
| Tide | aqua / sea-foam ~188 | cue aqua-white |
| Storm | white-violet ~258 | pale cue |
| Desert | sun-white / gold ~45 | cue S <= .33, never star-dust amber |
| Spire | cobalt ~220, furnace orange, peach/lilac cloud | cue pale cobalt |
| Pickups | blue shield atom cyan **178**, green repair **82**, violet capacitor **259**, star dust amber **37**, red pause atom ~**7** | `HostileShotPalette` header |
| Player red | 345..15 | never on anything hostile |

A world accent that fills big areas at a pickup's hue makes that pickup harder to read; small lamps are fine, a whole backdrop is not.
The world's **cue colour** (`WorldCue`) must be distinct from the pickups and the player's red.

## One-page brief

**Name / index / one line.** What the planet is, from orbit, in one sentence a painter could start from.

**Story.** Who lives or lived here, what happened, what the ship flies over at atmosphere level. Every backdrop set, prop and loop must belong to it
(one camera: straight down; one light: upper left; real scale: a roof is 14-24 px on the 896 loop). OPEN: the user approves story + plan.png per set.

**Ground sets.** 4 (or 5 for a climb world): name, place, time of day, which is the night set, the long geography each loop runs along, what is NOT there.

**Palette.** Dark base + material colours + one electric hue + 1-2 accents, per-variant light; explicit collision check against the table above; enemy light; boss flash / heart / warning colours; cue colour.

**Hook / altitude.** Art-only, a normal low pass, or a climb (gates, bands, roster mix). OPEN.

**Roster of 12.** alien, big, chaser, fighter_1..4, mine, 4 rocks (one floating): name, silhouette, movement, shoots?, counter, themed attack, cue.

**5-6 elites.** Name, role (brain), authored script (entrance, phase 1, phase 2, desperation, exit), attack idea, launch-site kind and where it can sit (solid ground only).

**Boss.** Concept, three firing parts with tell poses, signature attacks, twin/phase idea, rich-animation frame budget.

**Pace.** `speedRampPerSecond` / `enemyRampScale` (last steps +.0002 / +.15: Desert .00425 / 1.80, Spire .00445 / 1.95), pilot load, HP step.

**Sounds.** Materials for death cues, which units scream. The user authors backdrop, ambient and music.

**Release.** Switch name, season boundary for the boards' worlds per pass, store text line.

**Open questions.** List them; do not start art until the direction is approved.
