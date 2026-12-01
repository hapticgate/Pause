# Tide v4 "Night Currents" (v1's ground at night): the GUN GROUND of the low pass (ground cannons stand ONLY on these discs).
# The loop is open sea: the cannons stand on the GUN STACKS (src~/wild_sea/rocks.py: lone sea stacks on the shelf, an old concrete gun
# emplacement cast on each flat top, mask C) and on the Sandbank's dry crest (mask C), never on the water.
# Each disc's story reason is in story.md "cannon ground" table; by kind:
#   rock: a lone sea stack's flat top, its old concrete gun emplacement (the empty gun pit the cannon stands in)
#   sand: the dry crest of the Sandbank, the only sand above water, clear of the seals' haul-out
# (kind, x, y, r) in tile texels of Backdrop3/v4/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Tide 4 backdrop_story_v4~/guns.py
GUNS=[
('rock', 222, 294, 44),        
('rock', 198, 1026, 44),       
('rock', 258, 1614, 44),       
('rock', 324, 2328, 44),       
('rock', 216, 2736, 44),       
('sand', 204, 3162, 44),       
('sand', 150, 3174, 44),       
('rock', 342, 3660, 44),       
('rock', 174, 12, 44),         
('rock', 174, 492, 44),        
('rock', 324, 1152, 44),       
('rock', 174, 1758, 44),       
('rock', 216, 3864, 44),       
('sand', 270, 2904, 44),       
('rock', 236, 2170, 44),       
('rock', 170, 1356, 44),       
]
