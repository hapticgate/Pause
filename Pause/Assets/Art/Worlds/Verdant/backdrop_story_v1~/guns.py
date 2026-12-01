# Verdant v1 "The Highland Edge": the STORY GUN GROUND for the altitude low pass's ground cannons.
# Written to Backdrop3/v1/guns.json by:  REPO=<ws> python3 src~/story_sketch/gun_ground.py write Verdant 1 <this file>
# Checked by `gun_ground.py check Verdant 1` (0 problems) and `replay Verdant 1` (seeded per pass >= 2, in view at the seed >= 1).
# Discs (kind, x, y, r) in tile texels of mid.png (896 x 4096, row 0 = top). The highland has no army: the guns are the
# invaders' batteries dug in under the plateau's autumn canopy (mask C, Verdant's "overgrown bunker in the forest edge"),
# always at a forest EDGE -- the Edge's lip, the Upper River's banks, the rims of the terraces' meadow, the Crown's foot,
# the Tarn's larches -- never on the Old Ones' stone, the water, the terraces' meadow (the herd's), the gauge or the hut.
# The plateau's forest is the free ground (wildfires and launch sites are dealt there too): the check reports it.
GUNS = [
    # the forest on the Edge's lip: batteries under the canopy where the plateau looks down over the valley
    ('lip', 430, 50, 115),
    # the Upper River's east bank forest: guns covering the river's open water
    ('bank', 360, 250, 110),
    ('lip', 440, 450, 105),
    ('lip', 480, 575, 55),          # the lip east of the aqueduct's arches (clear of the stone)
    # the forest south of the Old Ones' channel, between the aqueduct and the terraces
    ('channel', 320, 820, 80),
    # the forest rims of the terraces' meadow (the meadow itself is the herd's)
    ('terraces', 280, 955, 62),     # north-west rim
    ('terraces', 244, 1150, 50),    # the west rim, the strip of wood above the Upper River
    ('terraces', 300, 1290, 55),    # south-west rim
    ('terraces', 440, 1370, 70),    # south rim
    ('lip', 450, 1530, 95),
    ('lip', 460, 1710, 75),         # the wood between the Upper River's last bend and the Edge
    ('bank', 240, 1800, 70),        # the Upper River's west bank under the West Ridge
    ('bank', 270, 1960, 70),
    # the wood behind the colony's stream gauge: the old cleared track to the gauge house, overgrown
    ('gauge', 440, 2060, 55),
    ('bank', 330, 2230, 85),        # the forest above the gauge, between the West Ridge and the Crown
    # the forest saddle between the West Ridge and the Crown: the one wooded pass west of the peaks
    ('saddle', 250, 2350, 55),
    ('saddle', 250, 2470, 55),
    ('saddle', 250, 2600, 55),
    ('saddle', 250, 2720, 55),
    # the Crown's south foot: the wood where the peaks come down to the plateau
    ('crownfoot', 420, 2770, 75),
    # the Tarn's eastern larches: the wood between the lake and the Edge (east of the hermit's hut)
    ('tarn', 470, 2920, 70),
    ('tarn', 470, 3080, 70),
    ('tarn', 470, 3230, 65),
    ('tarn', 470, 3370, 60),
    # south of the Tarn: the Edge's lip and the Upper River's east bank again, alternating down to the seam
    ('lip', 430, 3510, 90),
    ('bank', 380, 3680, 90),
    ('lip', 430, 3850, 90),
    ('bank', 380, 4010, 90),
]
