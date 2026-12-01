"""Desert v3 Salt Flat (the Dry Lake) -- the GUN GROUND of the low pass. Story: nobody lives in the basin; the guns are dug in on its
hard floor, the firmest open ground in the picture: the playa's cracked clay, the old shorelines and the gravel fans (mask B) and the
dry salt crust itself (O: hard bone-white salt you could drive on, as the tyre ruts show). Never on the lunette dunes' soft sand (W, the
worms swim it) or their ragged sand margin (every disc west of x 580), never on the brine pool, the racetrack islet and its stones'
tracks or a mud delta (C), every disc clear of the launch sites and the pinned loops. One gun pit per ~160-240 rows in the low pass's
reach, alternating sides of the crust. (kind, x, y, r) in tile texels. Written with:
  REPO=<ws> python3 src~/story_sketch/gun_ground.py write Desert 3 backdrop_story_v3~/guns.py   (then check / replay Desert 3)"""
GUNS = [
('playa', 234, 174, 50),
('playa', 534, 228, 50),
('playa', 282, 432, 50),
('playa', 222, 708, 50),
('playa', 558, 882, 50),
('playa', 396, 1044, 50),
('salt crust', 390, 1362, 50),
('playa', 252, 1404, 50),
('salt crust', 660, 1656, 50),
('salt crust', 354, 1968, 50),
('playa', 246, 1956, 50),
('salt crust', 468, 2196, 42),
('playa', 336, 2430, 50),
('salt crust', 492, 2634, 50),
('playa', 276, 2880, 50),
('playa', 606, 3000, 50),
('salt crust', 318, 3258, 50),
('playa', 204, 3570, 50),
('playa', 720, 3486, 50),
('playa', 462, 3810, 50),
('playa', 312, 3870, 50),
]
