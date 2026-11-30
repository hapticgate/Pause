"""Desert v3 Salt Flat (the Dry Lake) -- the GUN GROUND of the low pass. Story: nobody lives in the basin; the guns are dug in on its
hard floor, the firmest open ground in the picture: the playa's cracked clay, the old shorelines and the gravel fans (mask B) and the
dry salt crust itself (O: hard bone-white salt you could drive on, as the tyre ruts show). Never on the lunette dunes' soft sand (W, the
worms swim it) or their ragged sand margin (every disc west of x 580), never on the brine pool, the racetrack islet and its stones'
tracks or a mud delta (C), every disc clear of the launch sites and the pinned loops. One gun pit per ~160-240 rows in the low pass's
reach, alternating sides of the crust. (kind, x, y, r) in tile texels. Written with:
  REPO=<ws> python3 src~/story_sketch/gun_ground.py write Desert 3 backdrop_story_v3~/guns.py   (then check / replay Desert 3)"""
GUNS = [
    ('playa', 256, 40, 50),
    ('playa', 464, 280, 50),
    ('playa', 304, 500, 50),
    ('playa', 280, 720, 50),
    ('playa', 528, 920, 50),
    ('playa', 264, 1140, 50),
    ('salt crust', 416, 1320, 50),
    ('playa', 280, 1480, 50),
    ('salt crust', 496, 1680, 50),
    ('salt crust', 368, 1840, 50),
    ('playa', 240, 2060, 50),
    ('salt crust', 368, 2200, 50),
    ('playa', 240, 2420, 50),
    ('salt crust', 496, 2620, 50),
    ('playa', 256, 2780, 50),
    ('playa', 576, 3000, 50),
    ('salt crust', 400, 3220, 50),
    ('playa', 280, 3440, 50),
    ('playa', 568, 3600, 50),
    ('playa', 448, 3760, 50),
    ('playa', 296, 3940, 50),
]
