# Verdant v2 "Hullhaven, the Landing Delta": the STORY GUN GROUND for the altitude low pass's ground cannons.
# Written to Backdrop3/v2/guns.json by:  REPO=<ws> python3 src~/story_sketch/gun_ground.py write Verdant 2 <this file>
# Checked by `gun_ground.py check Verdant 2` (0 problems) and `replay Verdant 2` (seeded per pass >= 2, in view at the seed >= 1).
# Discs (kind, x, y, r) in tile texels of mid.png (896 x 4096, row 0 = top). The delta's only firm ground is the natural
# levees, the karst and the island; the colony's old guard posts (and the invaders' batteries that took them over) stand
# in the levee forest along the banks (mask C: a gun pit under the trees), never on the water, the marshes, the town's
# stilts and walks, the hull, the paddies, the commons (the buffalo's), the dyke's stonework, the pump house or the camp.
GUNS = [
    # the head of the delta: the levees on both banks where the river enters
    ('eastlevee', 640, 60, 90),
    ('westlevee', 250, 60, 70),
    ('westlevee', 260, 230, 80),
    ('eastlevee', 650, 250, 85),
    # the survey post: the wooded foot of the karst on the river side, under the mast
    ('karst', 430, 420, 70),
    ('karst', 440, 580, 80),
    ('karst', 300, 760, 100),       # the forest at the karst's south foot, over the bend
    ('eastlevee', 690, 820, 60),    # the east levee opposite the bend (south of the karst-bend marsh)
    ('karst', 260, 960, 90),        # the west levee below the karst, facing the Fork
    # the island's high nose: its levee wood beside the paddies and the commons
    ('nose', 530, 1030, 45),        # the nose's tip, west of the paddies
    ('nose', 600, 1270, 75),        # the East Arm levee south of the paddies
    # the Furrow's levees: the island's wood west of the stilt houses and on the East Arm bank
    ('furrow', 335, 1510, 50),
    ('furrow', 620, 1470, 70),
    ('furrow', 360, 1630, 60),
    # round the hull: the island's wood behind the town, its guard posts off the walks
    ('hull', 380, 1800, 70),
    ('hull', 400, 1980, 80),
    ('hull', 600, 2020, 60),
    # the island's tail: its last high ground above the Confluence
    ('tail', 480, 2150, 90),
    ('tail', 490, 2300, 70),
    # the West Arm's west levee between the backswamp marshes
    ('westlevee', 260, 2450, 65),
    ('westlevee', 270, 2600, 55),
    # the dyke: the polders' guard on the levee at the dyke's head, and the river-side berm below the Breach
    ('dyke', 680, 2465, 55),
    ('dyke', 448, 2784, 50),
    # the Lily Mere's south rim: the levee between the mere, the west marsh and the river
    ('mererim', 250, 3080, 55),
    ('mererim', 225, 3175, 60),
    # the dyke's south crest east of the dead pump house: the polder colony's last firm ground (2026-12-01: moved east from (620, 3196,
    # r 50) -- the natural-forms repaint's slumped polders flooded the crest's foot beside the pump house, leaving no room for a cannon)
    ('crest', 760, 3210, 55),
    # the Mangrove Narrows: the levee forest on both banks, west round the fishing camp (off its huts), east by the weir creek
    ('camp', 260, 3330, 90),
    ('narrows', 620, 3360, 90),
    ('camp', 235, 3490, 60),
    ('narrows', 620, 3520, 90),
    ('camp', 230, 3690, 65),
    ('narrows', 630, 3720, 90),
    ('camp', 250, 3880, 85),
    ('narrows', 630, 3900, 90),
    ('camp', 250, 4040, 90),
    ('narrows', 620, 4060, 80),
]
