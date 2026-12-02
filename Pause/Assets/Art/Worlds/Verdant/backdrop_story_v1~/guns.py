# Verdant v1 "The Highland Edge": the STORY GUN GROUND for the altitude low pass's ground cannons.
# Written to Backdrop3/v1/guns.json by:  REPO=<ws> python3 src~/story_sketch/gun_ground.py write Verdant 1 <this file>
# Checked by `gun_ground.py check Verdant 1` (0 problems) and `replay Verdant 1` (seeded per pass >= 2, in view at the seed >= 1).
# Discs (kind, x, y, r) in tile texels of mid.png (896 x 4096, row 0 = top). The highland has no army: the guns are the
# invaders' batteries dug in under the plateau's autumn canopy (mask C, Verdant's "overgrown bunker in the forest edge"),
# always at a forest EDGE -- the Edge's lip, the Upper River's banks, the rims of the terraces' meadow, the Crown's foot,
# the Tarn's larches -- never on the Old Ones' stone, the water, the terraces' meadow (the herd's), the gauge or the hut.
# The plateau's forest is the free ground (wildfires and launch sites are dealt there too): the check reports it.
GUNS = [
('lip', 516, 114, 115),
('bank', 408, 138, 110),
('lip', 288, 474, 105),
('lip', 474, 486, 55),    # the lip east of the aqueduct's arches (clear of the stone)
('channel', 330, 858, 80),
('terraces', 432, 828, 62),    # north-west rim
('terraces', 246, 1164, 50),    # the west rim, the strip of wood above the Upper River
('terraces', 264, 1404, 55),    # south-west rim
('terraces', 558, 1332, 70),    # south rim
('lip', 462, 1506, 95),
('lip', 516, 1848, 50),    # the wood between the Upper River's last bend and the Edge
('bank', 180, 1710, 70),    # the Upper River's west bank under the West Ridge
('bank', 204, 1938, 70),
('gauge', 414, 1980, 55),
('bank', 522, 2280, 85),    # the forest above the gauge, between the West Ridge and the Crown
('saddle', 408, 2304, 55),
('saddle', 264, 2460, 55),
('saddle', 294, 2676, 55),
('saddle', 186, 2742, 55),
('crownfoot', 552, 2808, 75),
('tarn', 432, 2844, 70),
('tarn', 522, 3186, 70),
('tarn', 414, 3264, 65),
('tarn', 336, 3486, 60),
('lip', 492, 3510, 90),
('bank', 354, 3732, 90),
('lip', 456, 3888, 90),
('bank', 276, 4044, 90),
]
