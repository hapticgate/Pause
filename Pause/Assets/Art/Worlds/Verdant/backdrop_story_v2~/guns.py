# Verdant v2 "Hullhaven, the Landing Delta": the STORY GUN GROUND for the altitude low pass's ground cannons.
# Written to Backdrop3/v2/guns.json by:  REPO=<ws> python3 src~/story_sketch/gun_ground.py write Verdant 2 <this file>
# Checked by `gun_ground.py check Verdant 2` (0 problems) and `replay Verdant 2` (seeded per pass >= 2, in view at the seed >= 1).
# Discs (kind, x, y, r) in tile texels of mid.png (896 x 4096, row 0 = top). The delta's only firm ground is the natural
# levees, the karst and the island; the colony's old guard posts (and the invaders' batteries that took them over) stand
# in the levee forest along the banks (mask C: a gun pit under the trees), never on the water, the marshes, the town's
# stilts and walks, the hull, the paddies, the commons (the buffalo's), the dyke's stonework, the pump house or the camp.
GUNS = [
('eastlevee', 720, 3978, 90),
('westlevee', 192, 204, 70),
('westlevee', 234, 60, 80),
('karst', 696, 246, 70),
('karst', 360, 750, 80),
('karst', 252, 660, 100),    # the forest at the karst's south foot, over the bend
('eastlevee', 696, 822, 60),    # the east levee opposite the bend (south of the karst-bend marsh)
('karst', 186, 870, 90),    # the west levee below the karst, facing the Fork
('nose', 228, 1050, 45),    # the nose's tip, west of the paddies
('nose', 546, 1242, 47),    # the East Arm levee south of the paddies
('furrow', 390, 1608, 50),
('furrow', 636, 1458, 70),
('hull', 474, 1872, 70),
('hull', 588, 1986, 60),
('tail', 456, 2262, 70),
('westlevee', 192, 2388, 55),
('dyke', 630, 2526, 55),
('dyke', 264, 2652, 50),
('mererim', 246, 3096, 55),
('mererim', 192, 3120, 60),
('narrows', 588, 3300, 90),
('camp', 306, 3354, 60),
('narrows', 654, 3408, 90),
('camp', 216, 3516, 65),
('narrows', 606, 3726, 90),
('camp', 180, 3900, 90),
('narrows', 588, 42, 80),
]
