# Verdant v3 "The Swallowed City": the GUN GROUND of the low pass (ground cannons stand ONLY on these discs).
# Story: the colony's guns were dug in as bunkers when the city was ordered out; the jungle swallowed them with the
# suburbs, so every gun is an overgrown bunker in the canopy (mask C; v3 has no clearings), never on a road, ruin or roof.
# Downtown's concrete (y 3346..3906) has no canopy, so its guns stand at its edges: Founders' Park and the ring road.
# Each disc's story reason is in story.md "Placement table: ground cannons (low pass)".
# (kind, x, y, r) in tile texels of Backdrop3/v3/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Verdant 3 backdrop_story_v3~/guns.py
GUNS=[
('park', 594, 3936, 37),
('park', 684, 18, 60),
('portbank', 708, 300, 60),
('railbridge', 180, 606, 49),
('southbank', 624, 642, 67),
('cloverleaf', 192, 1068, 85),
('cloverleaf', 630, 990, 80),
('jam', 342, 996, 80),
('carpark', 540, 1128, 65),
('southsuburb', 354, 1218, 80),
('southsuburb', 696, 1344, 75),
('southsuburb', 210, 1566, 80),
('southsuburb', 522, 1542, 47),
('checkpoint', 384, 1860, 75),
('checkpoint', 720, 1824, 80),
('jungle', 180, 2022, 85),
('jungle', 612, 2016, 85),
('jungle', 384, 2070, 80),
('jungle', 594, 2250, 85),
('jungle', 264, 2256, 76),
('northsuburb', 198, 2556, 75),
('northsuburb', 708, 2532, 75),
('schoolfield', 354, 2796, 70),
('northsuburb', 582, 2724, 70),
('northsuburb', 558, 2952, 80),
('schoolfield', 294, 3138, 70),
('interchange', 372, 3252, 85),
('interchange', 648, 3312, 90),
('interchange', 708, 2970, 60),
('ringroad', 180, 3324, 75),
('ringroad', 720, 3258, 65),
]
