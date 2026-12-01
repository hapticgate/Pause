# Tide v3 "The Drowned Harbour City": the GUN GROUND of the low pass (ground cannons stand ONLY on these discs).
# Story: the scavenger crews who live on what still breaks the surface mount their guns on it: the delta's mudbanks and
# stilt village, the Towers' and the New Quarter's flat roofs, the old town's roof rings round the drowned plaza, the
# Crescent's quay houses. Every footprint is on the painted deck (mask C), never water (no afloat guns on gun ground).
# The bay / lagoon (the moles, the harbour light, open sea: y ~3250..350): the MOORED GUN BARGES (barges.py, 2026-11-30), their decks mask C.
# Each disc's story reason is in story.md "Placement table: ground cannons (low pass)".
# (kind, x, y, r) in tile texels of Backdrop3/v3/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Tide 3 backdrop_story_v3~/guns.py
# (2026-12-01: the New Quarter roof south of the bridge, 656,2400 -> 661,2395: its centre's cannon footprint lapped the drowned street
# to the west, so the low pass stood it ~4 texels off its ring; 5 texels up-east it stands whole on the roof, on the disc's centre)
GUNS=[
('delta',250,430,85),('delta',255,610,85),('delta',658,430,75),('delta',658,640,75),
('towers',638,900,45),('towers',654,1008,48),('towers',650,1152,45),('towers',699,1259,54),
('newquarter',625,1470,59),('newquarter',716,1512,69),
('oldtown',260,1740,85),('oldtown',220,2150,85),
('newquarter',592,1805,52),('newquarter',599,1923,63),
('newquarter',661,2395,62),('bridgehead',202,2528,45),('newquarter',598,2528,48),('newquarter',711,2571,56),
('crescent',404,2662,51),('newquarter',598,2664,48),('crescent',334,2705,58),('crescent',286,2776,42),('crescent',246,2832,42),
('crescent',202,3184,45),('crescent',230,3240,42),
('barge',600,3390,44),('barge',240,3720,44),('barge',640,3900,44),('barge',250,4060,44),('barge',620,170,44)]
