# Storm v3: the GUN GROUND of the low pass (ground cannons stand ONLY on these discs: BackdropDirector.GunGroundOnly).
# Story: the concession arms its own works. A gun platform rides the dense anvil banks (mask O: the only cloud thick enough to hold its
# lift cells; where none is in reach, the thinner deck beside the work, mask C) beside each work it guards -- the refinery and the rods, the tug's buoy line, the mast, the skimmer, the wreck the salvagers
# strip, the downed gunship -- and a few pickets hold the banks along the haulers' route between them. Never on a work's own frame, a
# plume, a lightning nest, a creature circle, the vortex or the cell, or a launch strip; the dark lanes (W) carry nothing.
# Each disc's story reason is in story.md "Ground cannons (low pass)" (per layout).
# (kind, x, y, r) in tile texels of Backdrop3/v3/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Storm 3 Storm/backdrop_story~/guns_v3.py
GUNS=[
('gunship', 240, 4086, 64),    # the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it
('gunship', 510, 336, 64),    # the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it
('tug', 672, 744, 64),    # covers the mooring whose tug keeps the last lamp supplied
('tug', 234, 582, 49),    # covers the mooring whose tug keeps the last lamp supplied
('skimmer', 564, 1206, 64),    # the abandoned skimmer's old gun, still on the bank beside the dark hull
('picket', 648, 1842, 64),    # a picket platform on the dense bank where the haulers' route runs between the skimmer and the refinery: no stretch of it goes unguarded
('picket', 546, 1896, 52),    # a picket platform on the dense bank where the haulers' route runs between the skimmer and the refinery: no stretch of it goes unguarded
('refinery', 654, 2292, 59),    # the last lamp guards itself: the staffed refinery's battery on the bank beside its flare
('mast', 570, 2694, 64),    # the relay mast's guard post on the bank at its foot
('mast', 516, 3222, 64),    # the relay mast's guard post on the bank at its foot
('wreck', 570, 3342, 45),    # the wreck still glows with embers: salvagers work it under a gun on the bank beside it
('wreck', 228, 3510, 64),    # the wreck still glows with embers: salvagers work it under a gun on the bank beside it
]
