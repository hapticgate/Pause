"""Desert v3 Salt Flat (the Dry Lake) -- the GUN GROUND of the low pass. Story: nobody lives in the basin; the guns are dug in on its
hard floor, the firmest open ground in the picture: the playa's cracked clay, the old shorelines and the gravel fans (mask B) and the
dry salt crust itself (O: hard bone-white salt you could drive on, as the tyre ruts show). Never on the lunette dunes' soft sand (W, the
worms swim it) or their ragged sand margin (every disc west of x 580), never on the brine pool, the racetrack islet and its stones'
tracks or a mud delta (C), every disc clear of the launch sites and the pinned loops. One gun pit per ~160-240 rows in the low pass's
reach, alternating sides of the crust. (kind, x, y, r) in tile texels. Written with:
  REPO=<ws> python3 src~/story_sketch/gun_ground.py write Desert 3 backdrop_story_v3~/guns.py   (then check / replay Desert 3)"""
GUNS = [
('playa', 234, 174, 50),       # the north playa's cracked clay at the gravel fan's toe, west of the old shoreline rings
('playa', 534, 228, 50),       # the clay inside the shoreline rings' east arm, short of the lunette margin
('playa', 282, 432, 50),       # the clay at the rings' west arm, north of the glass pad
('playa', 222, 708, 50),       # the clay at the fan's toe, west of the sailing stone's track
('playa', 558, 882, 50),       # the clay below the stone's track, above the salt crust's north tip
('salt crust', 396, 1044, 50), # the salt crust's north tip, where the tyre ruts come onto it
('salt crust', 390, 1362, 50), # the crust's west half mid-basin, beside the ruts
('shoreline', 252, 1404, 50),  # the west shoreline's gravel beside the ruts, across from the crust pit
('playa', 660, 1656, 50),      # the clay strip between the crust's east edge and the lunette margin
('salt crust', 354, 1968, 50), # the crust's west edge by the boulder
('shoreline', 246, 1956, 50),  # the west shoreline gravel at the crust's edge, a pit's width from the boulder pit
('salt crust', 468, 2196, 42), # the crust north of the brine pool, off its keep-out
('salt crust', 336, 2430, 50), # the crust west of the brine pool, between the pool and the shoreline track
('salt crust', 492, 2634, 50), # the crust south of the brine pool and its islet's stones
('playa', 276, 2880, 50),      # the west clay below the dark fan where the old track crosses
('playa', 606, 3000, 50),      # the clay at the crust's south tail, inside the lunette margin
('playa', 318, 3258, 50),      # the clay round the south salt lobe's west edge
('playa', 524, 3300, 50),      # the east clay flat north of the crawler bay: the bay's own guard pit (moved off the lunette sand at 720,3486)
('playa', 204, 3570, 50),      # the west clay at the southern fans' foot
('playa', 462, 3810, 50),      # the southern fan's toe on hard clay
('shoreline', 312, 3870, 50),  # the south end's shoreline gravel, before the loop turns
]
