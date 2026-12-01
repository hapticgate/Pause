# Desert v2 "The Gorge of Ammar": the STORY GUN GROUND for the low pass's ground cannons.
# Discs (kind, x, y, r) in tile texels of Backdrop3/v2/mid.png (896 x 4096, row 0 = top, the ship flies north = up).
# With gun ground the cannons stand ONLY on these discs (BackdropDirector.GunGroundOnly). Every disc lies on the gorge floor
# (mask W wash sand, O reservoir crust, B benches), clear of every placed prop, elite site and alive spot keep-out; each has a
# story reason in story.md's placement table. The company (field station, dig, crawler hangar, canyon dock, mirror silo, buried
# silo) guards its ground; the nomads at the spring are peaceful (user, 2026-11-30: "small life, nature taking over"): no gun
# stands at the spring or the plunge pools; where nobody is, the guns take the only open floor between the walls.
# Install:  REPO=<ws> python3 ../../src~/story_sketch/gun_ground.py write Desert 2 guns.py   (then check / replay Desert 2)
GUNS = [
    ('narrows',  448,   60, 85),   # the Narrows' floor north of the loop seam: the only open ground between the walls
    ('throat',   448,  180, 70),   # the north throat between the upper ruins and the cistern: the wash is the only open floor
    ('throat',   448,  420, 72),   # the north throat where the wash leaves the reservoir, between the upper ruins
    ('crust',    460,  580, 80),   # the reservoir crust and wash, the company's battery between glass pad and mirror silo
    ('crust',    460,  750, 60),   # mid-reservoir, between the heat shimmers: the same battery
    ('silo',     595,  945, 66),   # the mirror silo's own guard gun on the east crust, south of the array
    ('dam',      480, 1000, 54),   # the last crust above the dam: it covers the breach
    ('bench',    495, 1335, 75),   # the east bench and wash below the rubble fan, under the island
    ('bench',    470, 1440, 90),   # the same terrace, between the Lower Town and the island mesa
    ('bench',    490, 1540, 75),   # the terrace north of the causeway's broken span, off the town's plaza steps
    ('wash',     470, 1720, 90),   # the wash south of the broken causeway, under the island's west face
    ('dock',     415, 1805, 50),   # the canyon dock's guard gun, north of its pad on the scoured floor
    ('dock',     440, 2005, 42),   # the canyon dock's guard gun, south of its pad
    ('dock',     480, 2060, 80),   # the scoured floor below the dock, opposite the Lower Town's south end
    ('wash',     460, 2140, 72),   # the wash below the Lower Town's south end, short of the cataract
    ('lip',      450, 2225, 78),   # the cataract's lip: the basalt step above the falls
    ('hangar',   560, 2470, 70),   # the open east floor under the cataract, north of the mine: the company's forward gun up the gorge, well off the spring
    ('quarry',   390, 3110, 80),   # the open floor short of the South Gate: the company's picket on the way in to its mine
    ('dig',      320, 2940, 72),   # the west floor under the tomb doors: the company's battery over the necropolis it digs
    ('station',  535, 3100, 80),   # the east bench under the rim housing, where its haul road comes down: the housing's guns
    ('gate',     470, 3360, 90),   # the sand outside the South Gate, between the fallen colossi's shadows: the company's picket
    ('reach',    600, 3450, 85),   # the east dune troughs of the Sand Reach, across from the buried silo: its guards
    ('reach',    470, 3560, 70),   # the Sand Reach's dune troughs east of the buried silo: the silo's guards
    ('reach',    330, 3690, 90),   # the dune trough south of the buried silo
    ('reach',    440, 3840, 74),   # the Reach's south end, where the dunes give way to the Narrows
    ('narrows',  448, 3940, 80),   # the Narrows' floor: the only open ground between the walls
    ('narrows',  448, 4040, 85),   # the Narrows' floor south of the loop seam: the only open ground between the walls
]
