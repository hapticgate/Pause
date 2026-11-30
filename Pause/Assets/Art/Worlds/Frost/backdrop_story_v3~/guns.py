"""Frost v3 "Jernberg": the GUN GROUND -- where a low pass's ground cannons stand (story_sketch/gun_ground.py write Frost 3 guns.py -> Backdrop3/v3/
guns.json). Discs (kind, x, y, r) in tile texels, each on open, level snow or the story's flat plots (mask O, else the C snow of Frost's land
fallback; never on a roof, rock or water), clear of every live overlay's keep-out, spaced down the whole loop so a low pass always finds two.
The reasons are the story.md placement table's gun-ground rows."""
GUNS = [
    ('bench', 483, 203, 30),       # the bench's north end where the old north road ran out to the bridge (zone B)
    ('bench', 469, 343, 37),       # the bench by the magazine, the road's staging ground (zone B)
    ('forest edge', 362, 591, 34), # the snow clearing at the forest's edge west of the power station, where the coal road turned
    ('square', 470, 938, 34),      # the town square between the canteen and the barracks rows, the miners' parade ground
    ('rail side', 604, 1183, 34),  # the snow flat beside the Ore Line east of the town: the old loading verge
    ('town foot', 443, 1482, 34),  # the open snow below the barracks by the power-line pylon
    ('yard', 612, 1692, 30),       # the shaft's stockpile yard (zone E), scraped flat for the ore heaps
    ('power line', 458, 2062, 34), # the snow strip along the power line south of the warm stream
    ('garden', 546, 2128, 34),     # the flat by the dry house's old kitchen garden
    ('mill foot', 434, 2330, 34),  # the level snow at the foot of the mill's conveyor gallery
    ('tailings', 469, 3115, 70),   # the frozen tailings (zone C), the only big level ground on the bench
    ('tailings', 469, 3409, 70),   # the tailings' south pond, clear of the caribou trail
    ('apron', 371, 3661, 30),      # the airstrip apron by the hangar (zone A), the company's hard-standing
    ('apron', 508, 3730, 30),      # the apron's east side across the strip, by the fuel tanks' old stand
    ('strip side', 400, 3950, 30), # the snow verge west of the runway, the strip's cleared shoulder
    ('strip side', 401, 4061, 34), # the runway's south shoulder, cleared with the strip
]
