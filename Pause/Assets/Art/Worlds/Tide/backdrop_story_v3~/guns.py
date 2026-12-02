# Tide v3 "The Drowned Harbour City": the GUN GROUND of the low pass (ground cannons stand ONLY on these discs).
# Story: the scavenger crews who live on what still breaks the surface mount their guns on it: the delta's mudbanks and
# stilt village, the Towers' and the New Quarter's flat roofs, the old town's roof rings round the drowned plaza, the
# Crescent's quay houses. Every footprint is on the painted deck (mask C), never water (no afloat guns on gun ground).
# The bay / lagoon (the moles, the harbour light, open sea: y ~3250..350): the MOORED GUN BARGES (barges.py, 2026-11-30), their decks mask C.
# Each disc's story reason is in story.md "Placement table: ground cannons (low pass)".
# (kind, x, y, r) in tile texels of Backdrop3/v3/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Tide 3 backdrop_story_v3~/guns.py
# (2026-12-01, placement sense: re-placed by story -- no rows, no clumps; the Crescent's disc in the village overlay's keep-out
# (230, 3240) dropped; gun_ground check 0 problems, replay >= 2 placed / >= 2 seen on every pass)
GUNS=[
('delta',288,510,42),('delta',252,648,60),('delta',666,492,75),('towers',636,714,45),('towers',696,1248,45),
('newquarter',702,1518,59),('oldtown',240,1818,79),('oldtown',216,2022,44),('newquarter',588,1800,52),('newquarter',666,2394,62),
('crescent',396,2652,51),('newquarter',702,2580,48),('barge',582,3426,44),('barge',228,3744,44),('barge',618,3930,44),
('barge',594,198,44)]
