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
overlay is the last lifter's emergency beacon. The installed tile is the plan rolled down 2100 texels, so the
jungle band straddles the top of a run's first view. The railway passes under the school field in a short tunnel. The lifter is crashed;
nothing flies.

## What is NOT there
No repeated block motif, no road stubs, no roads crossing without a junction, no scattered water rectangles.

## Placement table: ground cannons (low pass)
The low pass's ground cannons stand ONLY on the story's gun ground (Backdrop3/v3/guns.json, from backdrop_story_v3~/guns.py;
checked and replayed by src~/story_sketch/gun_ground.py). When the city was ordered out its guns were dug in as bunkers; the
jungle closed over them with the suburbs, so every gun is an overgrown bunker in the canopy (mask C: v3 has no clearings),
never on a road, ruin, roof or water, and clear of the last lifter's beacon. Downtown's concrete has no canopy, so its guns
stand in Founders' Park and along the ring road at its edges.

| what | site (tile texels) | story reason |
|---|---|---|
| ground cannons only (gun discs, 31) | Founders' Park, north and south of the Conservatory (618,3948 / 628,72) | the park gone wild round the glasshouse: the city's last battery, clear of the dome and its glass wings |
| ground cannons only | the river port's bank (690,295) | canopy above the wharf on the outside of the bend: the port's guard post over the cranes |
| ground cannons only | the rail bridge's south bank (195,590) | the jungle at the truss bridge's south end: the bridge's guard bunker |
| ground cannons only | the south bank, east (690,600) | the wet canopy on the bank opposite the port, east of the stadium bowl |
| ground cannons only | the cloverleaf's outer fields (190,950 / 640,940) | canopy beside the cloverleaf's outer ramps: the interchange's flak bunkers |
| ground cannons only | the jam's verge (370,1100) | canopy between the rail line and the jammed expressway: the guns that covered the evacuation |
| ground cannons only | the mall car park's west edge (540,1150) | the trees at the edge of the car-park meadow, off the meadow and the mall |
| ground cannons only | the south suburb (200,1250 / 680,1350 / 210,1500 / 680,1530) | bunkers in the closed canopy between the suburb's crescents and culs-de-sac |
| ground cannons only | both sides of the checkpoint (380,1720 / 580,1720) | the checkpoint at the edge of town: its gun pits in the jungle either side of the jam |
| ground cannons only | the unbroken jungle between the suburbs (210,1950 / 620,1900 / 370,2120 / 620,2250 / 210,2300) | the outer defence line between the suburbs, long swallowed (free ground: a wildfire or launch site may take one) |
| ground cannons only | the north suburb (200,2560 / 680,2600 / 520,2760 / 620,2920) | bunkers in the canopy between the north suburb's crescents, off the roofs and the water tower |
| ground cannons only | beside the school field (210,2740 / 190,3020) | the canopy north and south of the field and its rail tunnel, off the field itself |
| ground cannons only | the turbine interchange's lobes (350,3220 / 600,3200 / 680,3060) | the jungle inside the interchange's flyover ramps north of downtown |
| ground cannons only | the ring road's inner verges (178,3300 / 705,3290) | the last canopy before downtown's concrete, west and east inside the ring road |
