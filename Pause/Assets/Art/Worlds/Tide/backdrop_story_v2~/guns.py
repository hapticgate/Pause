# Tide v2 "The Greyling Field": the GUN GROUND of the low pass (ground cannons stand ONLY on these discs).
# Story: the field is dead steel on a sandbank; whoever holds it now mounts guns on the only firm ground there is -- the wrecks' decks
# (Marta's production deck, the Kestrel's broken-off deck and its fallen jacket, Tern's hull on its sandbar, the Merrow's tank deck) and,
# where the field has no deck (the Outer Water, the Sound's two mouths), five rusted gun barges of its own, painted, moored fore and aft.
# Every footprint is on painted steel (mask C), never water (no afloat guns on gun ground). The Quarters' roof is the gull colony's.
# Each disc's story reason is in story.md "Placement" (ground cannons rows).
# (kind, x, y, r) in tile texels of Backdrop3/v2/mid.png (896 x 4096, row 0 = top). Written with:
#   REPO=<ws> python3 src~/story_sketch/gun_ground.py write Tide 2 Tide/backdrop_story_v2~/guns.py
GUNS = [
    ('merrow',   732, 1075, 46),   # the Merrow's tank deck forward of the deckhouse: its owner's gun, covering the Anchorage
    ('merrow',   718, 1170, 48),   # the Merrow's foredeck, over the mooring: the same crew's second gun
    ('kestrel',   90, 1905, 40),   # the Kestrel's broken-off deck on the West Bank: the only flat steel on the bank
    ('kestrel',  235, 2000, 50),   # the Kestrel's fallen jacket, its top frame awash: a gun over the Narrows
    ('marta',    693, 2555, 55),   # Marta's production deck between the derrick and the crane: it holds the Narrows' south end
    ('tern',     205, 3092, 50),   # Tern's hull on its sandbar: the southmost wreck, over the Sound's south reach
    ('barge',    470, 3000, 44),   # the gun barge moored in the Sound's south reach below Tern, holding the route where the tow parted
    ('barge',    300, 3830, 44),   # the gun barge west of the outermost buoys, covering the field's way in
    ('barge',    610, 3890, 44),   # its pair, east of the outermost buoys
    ('barge',    470, 1600, 44),   # the gun barge in the Sound's north mouth inside the buoys, holding the way into the Narrows
    ('barge',    470,  300, 44),   # the gun barge on the north approach beyond the Anchorage, watching the far end of the route
]
