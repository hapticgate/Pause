"""Desert v1 Day Dunes (the Erg Edge) and v4 Night Dunes (the same ground) -- the GUN GROUND of the low pass. Story: the cairn way's
guards dig their guns in on hard ground only: the serir of the cairn way itself and the GASSI, the gravel-floored corridors between the
erg's seif ridges (plan colour 206,166,114: firm ground, the story's 'interdune corridors'); never on a ridge's soft lit or shaded sand
(the worms swim there), never on the Black Knoll, the carcass, the clay pan's keep-out, a cairn, the camp or the caravan. One gun pit per
~170-260 rows in the low pass's reach, alternating corridors. Picked on the plan by desert_guns.py, (kind, x, y, r) in tile texels.
Written with:  REPO=<ws> python3 src~/story_sketch/gun_ground.py write Desert 1 backdrop_story_v1~/guns.py  (and Desert 4: the same file)"""
GUNS = [
    ('gassi', 225, 270, 50),
    ('gassi', 513, 440, 50),
    ('gassi', 241, 620, 50),
    ('gassi', 361, 880, 50),
    ('gassi', 217, 1160, 50),
    ('gassi', 633, 1330, 50),
    ('gassi', 217, 1600, 50),
    ('gassi', 473, 1860, 50),
    ('gassi', 593, 2030, 50),
    ('gassi', 257, 2300, 50),
    ('gassi', 313, 2480, 50),
    ('gassi', 449, 2730, 50),
    ('gassi', 617, 3020, 50),
    ('gassi', 353, 3210, 50),
    ('cairn way', 233, 3410, 50),
    ('gassi', 353, 3580, 50),
    ('gassi', 225, 3860, 50),
]
