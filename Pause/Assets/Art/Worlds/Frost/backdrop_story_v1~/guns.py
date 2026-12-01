# Frost v1 "The Long Lead": the GUN GROUND of the low pass (ground cannons stand ONLY on these discs).
# Each disc's story reason is in story.md "cannon ground" table; by kind:
#   driftpack: the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas)
#   oldfloe: the Old Floe: multi-year ice metres thick, flat between its frozen melt ponds -- the thickest ice in the loop
#   oldpack: the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges
# (kind, x, y, r) in tile texels of Backdrop3/v1/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Frost 1 backdrop_story_v1~/guns.py
GUNS=[
('oldpack', 372, 54, 44),
('driftpack', 630, 258, 44),
('oldpack', 216, 456, 44),
('driftpack', 540, 552, 44),
('oldpack', 318, 654, 44),
('oldfloe', 282, 936, 40),
('driftpack', 600, 888, 44),
('oldpack', 408, 1224, 44),
('driftpack', 702, 1356, 44),
('oldpack', 222, 1674, 54),
('oldpack', 426, 1752, 44),
('driftpack', 678, 1998, 44),
('oldpack', 240, 2034, 44),
('oldpack', 378, 2310, 50),
('driftpack', 666, 2466, 44),
('oldpack', 264, 2622, 44),
('driftpack', 564, 2808, 44),
('oldpack', 324, 2988, 42),
('driftpack', 582, 3186, 44),
('oldpack', 312, 3444, 44),
('oldpack', 210, 3438, 50),
('driftpack', 606, 3702, 44),
('oldpack', 234, 3852, 44),
('driftpack', 522, 3990, 44),
]
