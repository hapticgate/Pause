# Verdant v3 (story redo): The Swallowed City

(Replaces the "overgrown ruined city" texture: one small motif of block / road strip / teal water repeated over the
whole tile. Story, layout sketch and painted
loop approved by the user 2026-11-29.)

## The place
The colony's capital, on the bend of its river. A real city: a gridded downtown on the dry terrace above the water,
a low town on the south bank, a ring road, an expressway through the middle, a rail yard, a river port, a stadium,
suburbs. At its centre stood the Conservatory, a glasshouse the size of a city block where the settlers grew the
planet's own plants under glass.

## What happened
The growth got out. It took the Conservatory in a season (a giant tree stands through its dome now), then the parks,
then the wet south bank. The city was ordered out along the expressway to the south: both carriageways were turned
outbound, and the jam is still there, every vehicle pointing the same way, packed solid behind the checkpoint at the
edge of town. The last lifter out came down on the fairground field. Then the jungle closed over the suburbs, climbed
the low town, and is still working on downtown's concrete.

## Terrain logic
- The RIVER comes in at the west edge, swings south round the terrace and leaves at the east edge: one river, real
  banks. Low wet ground lies along it and all over the south bank (standing water in the old streets).
- The TERRACE (downtown) is high and dry; the suburbs to north and south are low hills.
- OVERGROWTH follows water: thickest on the river banks, the south bank and the parks; closed canopy over the
  suburbs (eaten first, only their street loops show); thinnest on the terrace, the tower roofs and the highways,
  where grey concrete still shows.

## Highways (road logic first)
- **The expressway**: the spine, a dual carriageway with gentle curves, unbroken round the loop. At grade in the
  suburbs, on a VIADUCT on pillars through downtown (two spans collapsed: one gap), a pier BRIDGE over the river.
- **The ring road**: a full loop round the city. It meets the expressway twice: a **cloverleaf** in the south (four
  loops, four outer ramps) and a **turbine interchange** in the north (four flyover ramps, four outer ramps).
  It bridges the river twice: the west bridge is down, the east one stands.
- **Arterials**: Grand Avenue crosses town and climbs to the viaduct by a diamond of slip ramps; River Drive follows
  the north bank. Each suburb hangs off one cross road with a diamond junction; its streets are crescents and
  culs-de-sac. No road ends in nothing; every crossing is a bridge, a junction or an interchange.

## Key features and how they connect
1. **Downtown**: towers gutted, leaning, one toppled across the avenue. 2. **The Conservatory** in Founders' Park
(central landmark). 3. **Central Station and the rail yard** (a fan of sidings, rusted trains), the rail line and its
truss **bridge** with one span in the river. 4. **The river port** on the outside of the bend: wharf, cranes, sunk
barges. 5. **The south bank**: the flooded low town, the **stadium** (a pond in its bowl), the fairground field with
**the last lifter**. 6. **The cloverleaf, the jam, the checkpoint**. 7. **The suburbs**: the mall and its meadow of a
car park, the school field.

## Palette and mood
Verdant's own: lush, painted, lit (day-side value p90 about .5). Deep and bright greens, teal water, grey-olive
concrete, rust. Hot afternoon, steam, very quiet.

## Props and moving things
As installed: 85 keep-out discs (measured with the tile's wrap across as well as down) cover the whole painted city (everything from the turbine interchange to the cloverleaf, the
highways and rails beyond, the suburbs). Wildfires and launch sites stand only on what is left: the unbroken jungle between the
suburbs, the school field and the mall's car park (VerdantBakedTest, BackdropStoryLoopTest). This set has no herd. The one live
LIGHT is the last lifter's emergency beacon; the ALIVE pass (2026-11-30, alive.py beside this file: 20 more overlays, ov_1..20) shows the
jungle at work on the empty city: the river running east round the terrace and pulling past the rail bridge's fallen span and the downed
west bridge, sun glinting on the river and on the jam's windscreens, fish rising by the island, egrets on the sunk barges and in the
stadium's pond, a flock wheeling over the giant tree in the Conservatory and one over the southern jungle, and the hot afternoon's steam
breathing off the flooded south bank, the river's banks, the stadium's pond and the jungle pools. No lamp is lit (the city was ordered out). The installed tile is the plan rolled down 2100 texels, so the
jungle band straddles the top of a run's first view. The railway passes under the school field in a short tunnel. The lifter is crashed;
nothing flies.

PIXEL FINISH (2026-11-30): the tile got a GENTLE pixel finish toward the style anchors (Port Halvard, Forge City), no repaint:
pixel.py beside this file (light sharpen .35 / local contrast .08, light dither, despeckle with ties kept to the texel's own colour, its own
72-colour palette, palette_px.png). Value median .30 -> .25; worst disc luminance .081 (<= .34), p90 .51 (<= .60); lane value p90 .42.
SEAM + REGRADE (2026-11-30 backdrop audit): the y=1304 join (section 3 meeting section 0: the ring road's arcs, the cul-de-sacs and
the expressway jumped, the tone stepped) was BRIDGE-REPAINTED (bridge.py: one Codex pass over rows 1104..1504 of the pre-finish tile
with the plan's same rows as the map; merged over rows 1174..1434 with a 50-row feather, tone matched to the kept rows). And the tile
read as another planet beside The Highland Edge and Hullhaven (emerald, cast ~10 Lab units greener, chroma x1.34): pixel.py now
REGRADES it first onto the shared Verdant palette -- Lab a*/b* scaled and shifted so the mean cast and mean chroma land on v1's + v2's
(cast -16.8,17.4 -> -2.6,11.1; mean chroma 21.4 -> 14.4 as finished, siblings 14.1 / 15.1), value median .25 -> .22 (siblings .22),
and the palette is rebuilt from the tile plus v1 / v2 (not the old emerald v3).
Then (same day) the y=3609 join -- downtown's south blocks cut off mid-building, the viaduct broken at the line -- got the same bridge
repaint (bridge.py prep ... 3609; this time the plan cut from the ROLLED plan, data.py ROLL 2100: the 1304 pass had been handed the
unrolled plan's rows, the painter followed image 1 and the result was checked by eye). The finish's value p90 target went .43 -> .40: the
regrade had lifted the south suburb's disc to value p90 .62 (VerdantBakedTest's landmark limit .60); now worst disc lum .268, p90 .557. The merge also maps the new band's chroma onto the old band's quantiles (the painter's rust came back louder).

## Placement (story audit, 2026-11-30)
Every placement has its reason in the story; the swallowed city is all under its discs, so what is dealt keeps to the wild jungle beyond
the suburbs and the two open meadows. The audit moved nothing here: the zones were already the story's (data.py `free`); the table is
the record. Map: src~/story_sketch/story_placement.py verdant.

| prop | site (tile texels x, y) | story reason |
|---|---|---|
| dealt -- wildfires and their burn patches; launch sites (root hangars, pod pads) | mask C outside every disc | only the unbroken jungle beyond the suburbs: the dry high canopy, far from the river, the one ground that still burns in the hot afternoon and where the growth pushes its pods up; the wet city never burns |
| dealt -- launch sites only (no fire on grass) | mask B outside every disc | the two open meadows the evacuation left -- the school field and the mall's car park -- the only clear ground in the north suburb's reach |
| the river running east (3) | 330,505, 640,528, 815,430 | the one river comes in at the west edge and runs east round the terrace |
| the river pulling past the rail bridge's fallen span (1) | 262,515 | the rail bridge lost one span into the river |
| the river past the downed west bridge (1) | 160,425 | the ring road's west bridge is down in the river |
| sun glints on the river (2) | 575,540, 720,470 | the hot afternoon sun on the open river |
| fish rising by the island (1) | 380,588 | the river is full of life now the city is gone |
| egrets on the sunk barges (2) | 677,505, 600,552 | the river port's sunk barges are perches now |
| egrets in the stadium's pond (1) | 618,742 | the stadium's bowl is a pond |
| sun glinting on the jam's windscreens (2) | 455,1180, 455,1500 | the evacuation jam, every vehicle pointing out of town, still packed behind the checkpoint |
| a flock wheeling over the Conservatory's tree (1) | 620,4010 | the giant tree through the Conservatory's dome, where the growth began |
| a flock over the southern jungle (1) | 160,2330 | the unbroken jungle beyond the suburbs |
| steam off the flooded south bank (1) | 60,560 | the wet south bank, standing water in the old streets, in the hot afternoon |
| steam off the river's east bank (1) | 860,560 | overgrowth follows water: the steaming river banks |
| steam over the stadium's pond (1) | 618,738 | the stadium's pond in the hot afternoon |
| steam off the jungle pools (2) | 672,3142, 60,1640 | standing water in the jungle |
| the lifter's beacon (baked overlay) (1) | 322,756 | the last lifter's emergency beacon, still blinking on the fairground field where it came down |

## What is NOT there
No repeated block motif, no road stubs, no roads crossing without a junction, no scattered water rectangles.
