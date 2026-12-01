# Storm v2: the GUN GROUND of the low pass (ground cannons stand ONLY on these discs: BackdropDirector.GunGroundOnly).
# Story: the concession arms its own works. A gun platform rides the dense anvil banks (mask O: the only cloud thick enough to hold its
# lift cells; where none is in reach, the thinner deck beside the work, mask C) beside each work it guards -- the refinery and the rods, the tug's buoy line, the mast, the skimmer, the wreck the salvagers
# strip, the downed gunship -- and a few pickets hold the banks along the haulers' route between them. Never on a work's own frame, a
# plume, a lightning nest, a creature circle, the vortex or the cell, or a launch strip; the dark lanes (W) carry nothing.
# Each disc's story reason is in story.md "Ground cannons (low pass)" (per layout).
# (kind, x, y, r) in tile texels of Backdrop3/v2/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Storm 2 Storm/backdrop_story~/guns_v2.py
GUNS=[
('tug', 192, 270, 64),    # the tug waiting out the storm in the calm corner keeps a gun on the bank beside it
('gunship', 594, 336, 64),    # the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it
('skimmer', 720, 870, 64),    # covers the skimmer moored to wait for calm below the canyon's lightning
('skimmer', 570, 858, 64),    # covers the skimmer moored to wait for calm below the canyon's lightning
('skimmer', 528, 1422, 64),    # covers the skimmer moored to wait for calm below the canyon's lightning
('refinery', 624, 1692, 45),    # the weather station's battery on the bank beside its rods: someone still staffs it
('wreck', 498, 2166, 64),    # the wreck a tower tore open still burns: a gun on the bank beside it holds scavengers off until the fire dies
('picket', 288, 2352, 64),    # a picket platform on the dense bank where the haulers' route runs between the refinery and the wreck: no stretch of it goes unguarded
('picket', 696, 2766, 64),    # a picket platform on the dense bank where the haulers' route runs between the wreck and the mast: no stretch of it goes unguarded
('mast', 318, 3216, 49),    # the relay mast's guard post on the bank at its foot
('mast', 696, 3228, 54),    # the relay mast's guard post on the bank at its foot
('picket', 516, 3804, 64),    # a picket platform on the dense bank where the haulers' route runs between the mast and the gunship: no stretch of it goes unguarded
('gunship', 624, 3894, 64),    # the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it
]
