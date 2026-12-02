"""Verdant v3 "The Swallowed City": the ALIVE pass (2026-11-30) -- the city is empty, but the jungle that took it is not: the river running
east round the terrace and past the fallen spans, sun glinting on the water and on the windscreens of the jam, egrets on the sunk barges and
in the stadium's pond, fish rising in the river, a flock wheeling over the giant tree through the Conservatory's dome and one over the
southern jungle, and the hot afternoon's steam breathing off the flooded south bank, the river's wet edges and the jungle pools. No lamp is
lit (the city was ordered out; the lifter's beacon, ov_0, stays the one light). The painted tile is unchanged; every site stands on its
painted thing.
    python3 alive.py [--install] [--preview out.mp4 y0 y1]
--install writes ov_<i>.png (8 frames side by side, screen px; a .meta for each new strip) and overlays.json into Backdrop3/v3/, keeping ov_0
(the beacon). VerdantBaked draws them all at 125 ms a frame, so each loop is one second."""
import sys, os, json, re, uuid
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..', 'src~', 'story_sketch'))
import alive_fx as fx
ASSETS = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
OUT = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds', 'Verdant', 'Backdrop3', 'v3') + '/'

FOAM = (.78, .92, .86); SUN = (1., .98, .86); WHITE = (.97, .97, .93); STEAM = (.88, .95, .90)


def site(kind, what, fx_, x, y, w, h, **kw): return dict(kind=kind, what=what, fx=fx_, x=x, y=y, w=w, h=h, kw=kw)


SITES = [
    # the river, west to east round the terrace: its current, the fallen spans it pulls past, the sun on it, fish rising
    site('river', 'the river running east', 'current', 330, 505, 90, 46, ang=0, n=7, seed=41, color=FOAM, alpha=.6),
    site('river', 'the river running east', 'current', 640, 528, 90, 40, ang=-5, n=6, seed=42, color=FOAM, alpha=.6),
    site('river', 'the river running east', 'current', 815, 430, 70, 50, ang=10, n=6, seed=43, color=FOAM, alpha=.6),
    site('river', 'the river pulling past the rail bridge\'s fallen span', 'current', 262, 515, 50, 44, ang=8, n=6, seed=44, color=FOAM),
    site('river', 'the river past the downed west bridge', 'current', 160, 425, 46, 46, ang=12, n=5, seed=45, color=FOAM),
    site('river', 'sun glints on the river', 'glints', 575, 540, 70, 40, n=6, seed=46, color=SUN),
    site('river', 'sun glints on the river', 'glints', 720, 470, 100, 50, n=6, seed=47, color=SUN),
    site('river', 'fish rising by the island', 'ripples', 380, 588, 60, 30, pts=((.2, .4), (.55, .7), (.85, .3)), color=(.70, .88, .82)),
    # the river port's sunk barges and the stadium's pond: egrets
    site('birds', 'egrets on the sunk barges', 'egrets', 677, 505, 34, 24, spots=((.3, .45), (.7, .6))),
    site('birds', 'egrets on the sunk barges', 'egrets', 600, 552, 34, 24, spots=((.35, .5), (.72, .4))),
    site('birds', 'egrets in the stadium\'s pond', 'egrets', 618, 742, 60, 36, spots=((.25, .4), (.55, .65), (.8, .35))),
    # the jam: sun on the windscreens
    site('jam', 'sun glinting on the jam\'s windscreens', 'glints', 455, 1180, 36, 220, n=7, seed=48, color=SUN),
    site('jam', 'sun glinting on the jam\'s windscreens', 'glints', 455, 1500, 36, 200, n=6, seed=49, color=SUN),
    # flocks: over the giant tree in the Conservatory, over the southern jungle
    site('birds', 'a flock wheeling over the Conservatory\'s tree', 'gulls', 620, 4010, 100, 70, n=6, seed=50, color=WHITE, shade=(.72, .74, .70)),
    site('birds', 'a flock over the southern jungle', 'gulls', 160, 2330, 80, 60, n=5, seed=51, color=WHITE, shade=(.72, .74, .70)),
    # the hot afternoon's steam
    site('steam', 'steam off the flooded south bank', 'mist', 60, 560, 140, 90, color=STEAM, alpha=.34, seed=61),
    site('steam', 'steam off the river\'s east bank', 'mist', 860, 560, 120, 90, color=STEAM, alpha=.3, seed=62),
    site('steam', 'steam over the stadium\'s pond', 'mist', 618, 738, 110, 56, color=STEAM, alpha=.26, seed=63),
    site('steam', 'steam off the jungle pools', 'mist', 672, 3142, 150, 100, color=STEAM, alpha=.3, seed=64),
    site('steam', 'steam off the jungle pools', 'mist', 60, 1640, 120, 90, color=STEAM, alpha=.28, seed=65),
]


def build():
    tile = fx.load_drawn(OUT + 'mid.png', 'verdant')
    return fx.cap_luminance(fx.render(tile, SITES))      # (under WorldBackdropTest's atlas brightness ceiling as drawn)


def install(rendered):
    cur = json.load(open(OUT + 'overlays.json'))['overlays']
    keep = [o for o in cur if o['kind'] == 'crashplane']
    meta0 = open(OUT + 'ov_%d.png.meta' % keep[0]['i']).read()
    for o in cur:
        if o not in keep:
            if os.path.exists(OUT + 'ov_%d.png' % o['i']): os.remove(OUT + 'ov_%d.png' % o['i'])     # (its .meta stays: a reused index keeps its GUID)
    ovs = list(keep); used = {o['i'] for o in keep}; i = 1; tex = 0
    for s, frames, fw, fh, tlx, tly in rendered:
        while i in used: i += 1
        strip = np.concatenate(frames, 1)
        p = OUT + 'ov_%d.png' % i
        Image.fromarray(strip, 'RGBA').save(p, optimize=True)
        if not os.path.exists(p + '.meta'): open(p + '.meta', 'w').write(re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + uuid.uuid4().hex, meta0, count=1))
        ovs.append(dict(i=i, kind=s['kind'], x=s['x'], y=s['y'], px=fw / 2, py=fh / 2, w=fw, h=fh)); used.add(i)
        tex += ((fw * 8 + 5) // 6) * ((fh + 5) // 6) * 16
    for o in cur:
        if o['i'] not in used and os.path.exists(OUT + 'ov_%d.png.meta' % o['i']): os.remove(OUT + 'ov_%d.png.meta' % o['i'])
    json.dump(dict(overlays=ovs), open(OUT + 'overlays.json', 'w'))
    print(len(ovs), 'overlays (%d alive), %.0f KB ASTC 6x6' % (len(rendered), tex / 1024))


def with_beacon(rendered):
    """the installed beacon (ov_0) as a rendered entry, for the preview"""
    o = [q for q in json.load(open(OUT + 'overlays.json'))['overlays'] if q['kind'] == 'crashplane'][0]
    st = np.asarray(Image.open(OUT + 'ov_%d.png' % o['i']).convert('RGBA'))
    fr = [st[:, f * o['w']:(f + 1) * o['w']] for f in range(8)]
    return rendered + [(dict(x=o['x'], y=o['y']), fr, o['w'], o['h'], o['x'] * fx.S - o['px'], o['y'] * fx.S - o['py'])]


if __name__ == '__main__':
    r = build()
    if '--install' in sys.argv: install(r)
    if '--preview' in sys.argv:
        k = sys.argv.index('--preview')
        fx.preview('verdant', OUT + 'mid.png', with_beacon(r), sys.argv[k + 1], int(sys.argv[k + 2]), int(sys.argv[k + 3]), loops=8)
