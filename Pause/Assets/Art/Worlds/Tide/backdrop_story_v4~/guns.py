# Tide v4 "Night Currents" (v1's ground at night): the GUN GROUND of the low pass (ground cannons stand ONLY on these discs).
# The loop is open sea: the cannons stand on the GUN STACKS (src~/wild_sea/rocks.py: lone sea stacks on the shelf, an old concrete gun
# emplacement cast on each flat top, mask C) and on the Sandbank's dry crest (mask C), never on the water.
# Each disc's story reason is in story.md "cannon ground" table; by kind:
#   rock: a lone sea stack's flat top, its old concrete gun emplacement (the empty gun pit the cannon stands in)
#   sand: the dry crest of the Sandbank, the only sand above water, clear of the seals' haul-out
# (kind, x, y, r) in tile texels of Backdrop3/v4/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Tide 4 backdrop_story_v4~/guns.py
GUNS=[
('rock', 232, 300, 44), ('rock', 212, 1010, 44), ('rock', 246, 1600, 44), ('rock', 236, 2170, 44), ('rock', 214, 2720, 44),
('sand', 186, 3147, 44), ('sand', 150, 3390, 44), ('rock', 232, 3850, 44),
('rock', 170, 4, 44), ('rock', 170, 484, 44), ('rock', 330, 1140, 44), ('rock', 170, 1356, 44), ('rock', 170, 1756, 44),
('rock', 170, 1932, 44), ('rock', 330, 2316, 44), ('rock', 270, 2884, 44), ('rock', 330, 3644, 44), ('sand', 186, 3124, 44)]
