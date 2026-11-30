"""ember_guns.py <v> [...]: Ember keeps its gun ground in overlays.json's `guns` (EmberBaked.Load); this writes a story's guns.py
(GUNS = [(kind, x, y, r)], the format gun_ground.py write takes for every other world) into the installed overlays.json without
rebuilding the overlay sheet, and adds each disc to the keep-outs (kind 'gun ground') so nothing is dealt over the guns. wild_overlays.py reads the same guns.py when it rebuilds.  REPO=<ws> python3 ember_guns.py 3 4"""
import sys, os, json
# the guns' keep-out reaches GUARD texels beyond the disc: no eruption is dealt that close, so no pall's sweep (its box ~1.4 u round a
# centre ~1 u downwind of its fire) swallows a whole disc as easily (AltitudeLowPassTest: every disc has room, clear of the live props)
GUARD = 90
REPO = os.environ.get('REPO', '/Users/sina/Developer/Pause')
for v in sys.argv[1:]:
    ns = {}; exec(open(REPO + '/Pause/Assets/Art/Worlds/Ember/backdrop_story_v%s~/guns.py' % v).read(), ns)
    p = REPO + '/Pause/Assets/Art/Backgrounds/Resources/Worlds/Ember/Backdrop3/v%s/overlays.json' % v
    J = json.load(open(p))
    J['guns'] = [dict(i=i, kind=k, x=float(x), y=float(y), r=float(r)) for i, (k, x, y, r) in enumerate(ns['GUNS'])]
    # the guns' ground is a keep-out too: no mountain, wreck or pall is dealt over it (a cannon may stand inside a keep-out on gun ground)
    J['keepouts'] = [k for k in J['keepouts'] if k.get('kind') != 'gun ground'] + [dict(x=g['x'], y=g['y'], r=g['r'] + GUARD, kind='gun ground') for g in J['guns']]
    json.dump(J, open(p, 'w'), separators=(',', ':'))
    print('Ember v%s: %d gun discs -> overlays.json' % (v, len(J['guns'])))
