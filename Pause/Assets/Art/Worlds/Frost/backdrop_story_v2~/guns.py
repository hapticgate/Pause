# Frost v2 "Port Halvard": the STORY GUN GROUND for the low pass's ground cannons (GroundCannons, gun ground).
# Discs (kind, x, y, r) in tile texels of Backdrop3/v2/mid.png (896 x 4096, row 0 = top = north; the loop wraps).
# Cannons stand ONLY on these discs. Each disc has its story reason in story.md, "Placement table: ground cannons (low pass)".
# Install: REPO=<ws> python3 src~/story_sketch/gun_ground.py write Frost 2 Frost/backdrop_story_v2~/guns.py
#          then `check Frost 2` (0 problems) and `replay Frost 2` (>= 2 placed, >= 1 seed in view on every pass).
# The port's quays are wall-to-wall painted cranes, containers, trucks and ships, so the port's guns stand on the two moles
# (each ~35 texels wide) and the fast ice frozen onto their seaward face, never on a roof, vehicle, crane or hull.
GUNS=[
    ('shelf', 390, 192, 65),        # 0  the glacier's ice shelf, north end: guns dug in on the tongue that buried the coast road
    ('coastroad', 288, 366, 50),    # 2  shore ice at the coast road's edge, where the road comes off the glacier
    ('coastroad', 186, 300, 45),    # 1  snow bench among the rocks above the coast road, north of the hamlet
    ('hamlet', 360, 654, 55),       # 3  the old hamlet's landing: the head of the ice road on the fast ice
    ('coastroad', 210, 924, 38),    # 4  snow behind the railway, south of the hamlet's last fence
    ('fjordmouth', 546, 978, 55),   # 5  fast ice at the fjord's mouth, where the ice road passes the cliffs
    ('narrows', 270, 1272, 36),     # 7  the fjord's south shore below the bridge, south of the fish huts
    ('narrows', 210, 1254, 40),     # 6  the fjord narrows: frozen fjord beside the bridge's east pier, west of the fish huts
    ('depot', 396, 1632, 50),       # 8  the fuel depot's gate: the snow yard and shore north of the tank farm
    ('depot', 270, 1644, 45),       # 9  the fuel depot's point: shore ice under the tank farm's seaward fence
    ('northmole', 612, 1926, 42),   # 10 the north mole's root and its ice, by the pipeline
    ('northmole', 588, 2166, 40),   # 12 the north mole's head: the ice plate frozen to its end, by the green light
    ('southmole', 600, 2676, 40),   # 15 the south mole's middle, over the entrance
    ('southmole', 354, 2910, 37),   # 16 the south mole's root, where it leaves the headland
    ('lighthouse', 396, 3120, 45),  # 18 the shore ice under the headland, east of the coast road's bend
    ('whaling', 240, 3126, 42),     # 19 the whaling station's shingle beach, north of the jetty
    ('shore', 510, 3702, 45),       # 21 shore ice by the coast road, where the road runs under the ice shelf
    ('shelf', 276, 3648, 60),       # 22 the ice shelf's south front
    ('shelf', 228, 3930, 65),       # 23 the ice shelf, between its crevasses
    ('shelf', 390, 4014, 60),       # 24 the ice shelf, over the buried road
]
