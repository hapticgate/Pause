# Frost v1 "The Long Lead": the GUN GROUND of the low pass (ground cannons stand ONLY on these discs).
# Each disc's story reason is in story.md "cannon ground" table; by kind:
#   driftpack: the drifting pack east of the lead: wide first-year floes welded by the cold, thick enough by midwinter to bear a gun on their flat middles (never on the brash or the nilas)
#   oldfloe: the Old Floe: multi-year ice metres thick, flat between its frozen melt ponds -- the thickest ice in the loop
#   oldpack: the welded old pack west of the lead: big old floes frozen together, flat between the old storm ridges
# (kind, x, y, r) in tile texels of Backdrop3/v1/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Frost 1 backdrop_story_v1~/guns.py
GUNS=[
('oldpack', 320, 40, 44),
('driftpack', 548, 210, 44),
('oldpack', 344, 380, 44),
('driftpack', 572, 550, 44),
('oldpack', 368, 720, 44),
('oldfloe', 232, 880, 40),
('driftpack', 620, 1003, 44),
('oldpack', 416, 1173, 44),
('driftpack', 656, 1343, 44),
('oldpack', 120, 1600, 54),
('oldpack', 428, 1740, 44),
('driftpack', 632, 1910, 44),
('oldpack', 404, 2080, 44),
('oldpack', 200, 2340, 50),
('driftpack', 608, 2476, 44),
('oldpack', 356, 2646, 44),
('driftpack', 560, 2816, 44),
('oldpack', 296, 2950, 44),
('driftpack', 536, 3156, 44),
('oldpack', 296, 3326, 44),
('oldpack', 180, 3480, 50),
('driftpack', 512, 3609, 44),
('oldpack', 296, 3779, 44),
('driftpack', 524, 3949, 44)]
