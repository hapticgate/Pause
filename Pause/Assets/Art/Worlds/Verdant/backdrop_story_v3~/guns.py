# Verdant v3 "The Swallowed City": the GUN GROUND of the low pass (ground cannons stand ONLY on these discs).
# Story: the colony's guns were dug in as bunkers when the city was ordered out; the jungle swallowed them with the
# suburbs, so every gun is an overgrown bunker in the canopy (mask C; v3 has no clearings), never on a road, ruin or roof.
# Downtown's concrete (y 3346..3906) has no canopy, so its guns stand at its edges: Founders' Park and the ring road.
# Each disc's story reason is in story.md "Placement table: ground cannons (low pass)".
# (kind, x, y, r) in tile texels of Backdrop3/v3/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Verdant 3 backdrop_story_v3~/guns.py
GUNS=[
('park',618,3948,62),('park',628,72,60),('portbank',690,295,60),('railbridge',195,590,70),('southbank',690,600,70),
('cloverleaf',190,950,85),('cloverleaf',640,940,80),('jam',370,1100,80),('carpark',540,1150,70),
('southsuburb',200,1250,80),('southsuburb',680,1350,75),('southsuburb',210,1500,80),('southsuburb',680,1530,75),
('checkpoint',380,1720,75),('checkpoint',580,1720,80),
('jungle',210,1950,85),('jungle',620,1900,85),('jungle',370,2120,80),('jungle',620,2250,85),('jungle',210,2300,80),
('northsuburb',200,2560,75),('northsuburb',680,2600,75),('schoolfield',210,2740,70),
('northsuburb',520,2760,70),('northsuburb',620,2920,80),('schoolfield',190,3020,70),
('interchange',350,3220,85),('interchange',600,3200,90),('interchange',680,3060,60),('ringroad',178,3300,75),('ringroad',705,3290,70)]
