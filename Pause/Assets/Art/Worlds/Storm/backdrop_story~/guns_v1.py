# Storm v1: the GUN GROUND of the low pass (ground cannons stand ONLY on these discs: BackdropDirector.GunGroundOnly).
# Story: the concession arms its own works. A gun platform rides the dense anvil banks (mask O: the only cloud thick enough to hold its
# lift cells; where none is in reach, the thinner deck beside the work, mask C) beside each work it guards -- the refinery and the rods, the tug's buoy line, the mast, the skimmer, the wreck the salvagers
# strip, the downed gunship -- and a few pickets hold the banks along the haulers' route between them. Never on a work's own frame, a
# plume, a lightning nest, a creature circle, the vortex or the cell, or a launch strip; the dark lanes (W) carry nothing.
# Each disc's story reason is in story.md "Ground cannons (low pass)" (per layout).
# (kind, x, y, r) in tile texels of Backdrop3/v1/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Storm 1 Storm/backdrop_story~/guns_v1.py
GUNS=[
('picket', 402, 114, 50),    # a picket platform on the dense bank where the haulers' route runs between the refinery and the gunship: no stretch of it goes unguarded
('gunship', 570, 366, 64),    # the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it
('tug', 186, 612, 55),    # covers the moorings where the tug waits for a skimmer that is not coming back
('skimmer', 468, 960, 64),    # covers the moored skimmer, its intake still drawing gas, from the lane's scavengers
('mast', 714, 1734, 64),    # the relay mast's guard post on the bank at its foot: it links the works to the moorings
('picket', 582, 2064, 64),    # a picket platform on the dense bank where the haulers' route runs between the mast and the wreck: no stretch of it goes unguarded
('wreck', 228, 2370, 48),    # the long-dead airship wreck: salvagers strip it under a gun on the bank beside it
('wreck', 714, 2472, 64),    # the long-dead airship wreck: salvagers strip it under a gun on the bank beside it
('refinery', 456, 2724, 64),    # the Halyard concession guards its last refinery and the rods platform: its own battery on the bank beside them
('refinery', 696, 3210, 64),    # the Halyard concession guards its last refinery and the rods platform: its own battery on the bank beside them
('picket', 210, 42, 64),    # a picket platform on the dense bank where the haulers' route runs between the refinery and the gunship: no stretch of it goes unguarded
]
