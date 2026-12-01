# Frost v2 "Port Halvard": the STORY GUN GROUND for the low pass's ground cannons (GroundCannons, gun ground).
# Discs (kind, x, y, r) in tile texels of Backdrop3/v2/mid.png (896 x 4096, row 0 = top = north; the loop wraps).
# Cannons stand ONLY on these discs. Each disc has its story reason in story.md, "Placement table: ground cannons (low pass)".
# Install: REPO=<ws> python3 src~/story_sketch/gun_ground.py write Frost 2 Frost/backdrop_story_v2~/guns.py
#          then `check Frost 2` (0 problems) and `replay Frost 2` (>= 2 placed, >= 1 seed in view on every pass).
# The port's quays are wall-to-wall painted cranes, containers, trucks and ships, so the port's guns stand on the two moles
# (each ~35 texels wide) and the fast ice frozen onto their seaward face, never on a roof, vehicle, crane or hull.
GUNS=[
    ('shelf', 300, 110, 65),        # 0  the glacier's ice shelf, north end: guns dug in on the tongue that buried the coast road
    ('coastroad', 235, 310, 50),    # 1  snow bench among the rocks above the coast road, north of the hamlet
    ('coastroad', 300, 470, 45),    # 2  shore ice at the coast road's edge, where the road comes off the glacier
    ('hamlet', 370, 660, 55),       # 3  the old hamlet's landing: the head of the ice road on the fast ice
    ('coastroad', 222, 940, 38),    # 4  snow behind the railway, south of the hamlet's last fence
    ('fjordmouth', 420, 1090, 55),  # 5  fast ice at the fjord's mouth, where the ice road passes the cliffs
    ('narrows', 258, 1228, 36),     # 6  the fjord narrows: frozen fjord beside the bridge's east pier, west of the fish huts
    ('narrows', 330, 1370, 40),     # 7  the fjord's south shore below the bridge, south of the fish huts
    ('depot', 450, 1620, 50),       # 8  the fuel depot's gate: the snow yard and shore north of the tank farm
    ('depot', 515, 1775, 45),       # 9  the fuel depot's point: shore ice under the tank farm's seaward fence
    ('northmole', 548, 1910, 42),   # 10 the north mole's root and its ice, by the pipeline
    ('northmole', 597, 2080, 45),   # 11 the north mole's seaward ice, facing the icebreaker
    ('northmole', 608, 2210, 40),   # 12 the north mole's head: the ice plate frozen to its end, by the green light
    ('southmole', 610, 2470, 45),   # 13 the south mole's head: mole end and its ice plate, by the red light
    ('southmole', 600, 2565, 40),   # 14 the south mole's seaward ice, south of the head
    ('southmole', 560, 2650, 45),   # 15 the south mole's middle, over the entrance
    ('southmole', 498, 2830, 42),   # 16 the south mole's root, where it leaves the headland
    ('lighthouse', 475, 3110, 42),  # 17 the headland: the rocks at the lighthouse's foot
    ('lighthouse', 455, 3160, 45),  # 18 the shore ice under the headland, east of the coast road's bend
    ('whaling', 315, 3275, 42),     # 19 the whaling station's shingle beach, north of the jetty
    ('whaling', 350, 3445, 45),     # 20 the whaling station's beach, south of the jetty
    ('shore', 415, 3560, 45),       # 21 shore ice by the coast road, where the road runs under the ice shelf
    ('shelf', 330, 3720, 60),       # 22 the ice shelf's south front
    ('shelf', 290, 3900, 65),       # 23 the ice shelf, between its crevasses
    ('shelf', 320, 4060, 60),       # 24 the ice shelf, over the buried road
]
