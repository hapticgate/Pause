# Storm v4: the GUN GROUND of the low pass (ground cannons stand ONLY on these discs: BackdropDirector.GunGroundOnly).
# Story: the concession arms its own works. A gun platform rides the dense anvil banks (mask O: the only cloud thick enough to hold its
# lift cells; where none is in reach, the thinner deck beside the work, mask C) beside each work it guards -- the refinery and the rods, the tug's buoy line, the mast, the skimmer, the wreck the salvagers
# strip, the downed gunship -- and a few pickets hold the banks along the haulers' route between them. Never on a work's own frame, a
# plume, a lightning nest, a creature circle, the vortex or the cell, or a launch strip; the dark lanes (W) carry nothing.
# Each disc's story reason is in story.md "Ground cannons (low pass)" (per layout).
# (kind, x, y, r) in tile texels of Backdrop3/v4/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Storm 4 Storm/backdrop_story~/guns_v4.py
GUNS=[
('gunship',634,348,64),    # the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it
('mast',332,821,64),    # the warning mast on the leading edge: its guard post on the bank at its foot
('mast',700,869,64),    # the warning mast on the leading edge: its guard post on the bank at its foot
('refinery',192,1303,64),    # the platform still working in the calm behind the shelf keeps its battery on the bank beside it
('tug',256,1655,64),    # covers the tug holding its mooring against the gusts
('tug',705,1873,64),    # covers the tug holding its mooring against the gusts
('tug',401,1953,64),    # covers the tug holding its mooring against the gusts
('skimmer',253,2372,64),    # covers the skimmer working the outflow under the shelf
('skimmer',381,2788,64),    # covers the skimmer working the outflow under the shelf
('wreck',191,3169,64),    # the wreck the front caught is dead: salvagers strip it under a gun on the bank beside it
('wreck',319,3393,64),    # the wreck the front caught is dead: salvagers strip it under a gun on the bank beside it
('picket',270,3808,64),    # a picket platform on the dense bank where the haulers' route runs between the wreck and the gunship: no stretch of it goes unguarded
('picket',270,4032,64),    # a picket platform on the dense bank where the haulers' route runs between the wreck and the gunship: no stretch of it goes unguarded
('gunship',346,4044,64),    # the downed gunship's crew dragged its guns onto the bank beside the hulk and still hold it
]
