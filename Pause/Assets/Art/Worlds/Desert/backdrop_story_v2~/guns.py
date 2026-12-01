# Desert v2 "The Gorge of Ammar": the STORY GUN GROUND for the low pass's ground cannons.
# Discs (kind, x, y, r) in tile texels of Backdrop3/v2/mid.png (896 x 4096, row 0 = top, the ship flies north = up).
# With gun ground the cannons stand ONLY on these discs (BackdropDirector.GunGroundOnly). Every disc lies on the gorge floor
# (mask W wash sand, O reservoir crust, B benches), clear of every placed prop, elite site and alive spot keep-out; each has a
# story reason in story.md's placement table. The company (field station, dig, crawler hangar, canyon dock, mirror silo, buried
# silo) guards its ground; the nomads at the spring are peaceful (user, 2026-11-30: "small life, nature taking over"): no gun
# stands at the spring or the plunge pools; where nobody is, the guns take the only open floor between the walls.
# Install:  REPO=<ws> python3 ../../src~/story_sketch/gun_ground.py write Desert 2 guns.py   (then check / replay Desert 2)
GUNS = [
    ('narrows', 468, 96, 85),       # the Narrows' floor north of the loop seam: the only open ground between the walls
    ('throat', 438, 342, 72),       # the north throat where the wash leaves the reservoir, between the upper ruins
    ('crust', 492, 582, 77),        # the reservoir crust and wash, the company's battery between glass pad and mirror silo
    ('dam', 474, 1008, 50),         # the last crust above the dam: it covers the breach
    ('bench', 540, 1368, 75),       # the east bench and wash below the rubble fan, under the island
    ('wash', 474, 1668, 90),        # the wash south of the broken causeway, under the island's west face
    ('dock', 396, 1740, 50),        # the canyon dock's guard gun, north of its pad on the scoured floor
    ('hangar', 516, 2280, 70),      # the open east floor under the cataract, north of the mine: the company's forward gun up the gorge, well off the spring
    ('dig', 384, 2676, 50),         # the west floor under the tomb doors: the company's battery over the necropolis it digs
    ('quarry', 324, 3144, 80),      # the open floor short of the South Gate: the company's picket on the way in to its mine
    ('gate', 558, 3348, 90),        # the sand outside the South Gate, between the fallen colossi's shadows: the company's picket
    ('reach', 648, 3546, 85),       # the east dune troughs of the Sand Reach, across from the buried silo: its guards
    ('reach', 246, 3702, 90),       # the dune trough south of the buried silo
    ('reach', 366, 3846, 74),       # the Reach's south end, where the dunes give way to the Narrows
]
