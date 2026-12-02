"""Desert v1 Day Dunes (the Erg Edge) and v4 Night Dunes (the same ground) -- the GUN GROUND of the low pass. Story: the cairn way's
guards dig their guns in on hard ground only: the serir of the cairn way itself and the GASSI, the gravel-floored corridors between the
erg's seif ridges (plan colour 206,166,114: firm ground, the story's 'interdune corridors'); never on a ridge's soft lit or shaded sand
(the worms swim there), never on the Black Knoll, the carcass, the clay pan's keep-out, a cairn, the camp or the caravan. One gun pit per
~170-260 rows in the low pass's reach, alternating corridors and the serir's edge (2026-12-01 placement sense: off the corridors'
open middles, no three in a line with each other or the camp and caravan; 16 pits, the 17th, a twin of the pit at 180,1650, left empty). Picked on the plan by desert_guns.py, (kind, x, y, r) in tile texels.
Written with:  REPO=<ws> python3 src~/story_sketch/gun_ground.py write Desert 1 backdrop_story_v1~/guns.py  (and Desert 4: the same file)"""
GUNS = [
    ('gassi', 348, 234, 50),       # the first gassi off the erg's edge, dug into the foot of its west seif: the cairn way's northmost post
    ('gassi', 276, 480, 50),       # the same corridor's mouth where it opens onto the serir, a pit facing the cairns
    ('gassi', 528, 546, 50),       # the third corridor east, in the lee of its seif's Y-junction: the post that watches the deep erg
    ('gassi', 528, 798, 50),       # the same corridor below the junction, in the lee of the ridge's west flank
    ('serir edge', 186, 1188, 50), # on the serir's gravel where the first seif runs out onto it, west of the glass pad's clay pan
    ('gassi', 336, 1308, 50),      # the first corridor south of the clay pan, against the seif that walls the pan's east side
    ('serir edge', 180, 1650, 50), # on the serir at the foot of the erg's edge, below the clay pan's south tail: the cairn way's middle post
    ('gassi', 348, 2130, 50),      # the first corridor where it bends east round the seif's tip, north of the buried bunker
    ('gassi', 312, 2382, 50),      # the corridor's south end at the erg's edge, east of the buried bunker
    ('serir edge', 204, 2418, 50), # on the serir beside the buried bunker, a pit on hard pebble ground facing the dunes
    ('gassi', 480, 2670, 50),      # the second corridor's mouth above the barchan train, where the seifs open out
    ('barchan lee', 500, 2844, 50), # in the lee of the barchan train's lead dune where it meets the first seif: the camp's own gun, covering it from the sand side
    ('gassi', 390, 3360, 50),      # the first corridor south of the cairn way's last cairn, in its seif's lee
    ('cairn way', 228, 3426, 50),  # on the cairn way's serir by the last cairn, west of the mirror silo: the way's southern guard
    ('gassi', 270, 3780, 50),      # the corridor mouth at the erg's edge south of the mirror silo, under the seif's west flank
    ('serir edge', 180, 3852, 50), # on the serir by the seif's tip, the cairn way's southmost post before the loop turns
]
