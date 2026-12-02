"""Tide v3 "The Drowned Harbour City": the ALIVE pass (2026-11-30) -- the live overlays at the spots the story names, so the scavengers' city
reads as lived in: cook smoke from the delta's stilt huts, the Crescent's houses and Old Town's roofs, the stilt village's and the market's
lamps, the domed hall's lit clock, the towers' windows and the helipad's and roof's warning lights, steam off a tower's roof plant, fish rising
in the stadium's pens, gulls over the Crescent's boats, the river running past the delta's fish weirs, water breaking over the snapped bridge's
span, the Breach's rubble and the beached freighter's stern, surf on the mole heads, the harbour light's flash, the crane jibs' red lamps and
the docks' lit sheds. The painted tile is unchanged; every site stands on its painted thing, inside the city's keep-out discs.
    python3 alive.py [--install] [--preview out.mp4 y0 y1]
--install writes Backdrop3/v3/overlays.png + .json (TideBaked: the BackdropAtlas sprites ov<i>_00..07, the overlays, the keep-outs kept as they
are) and placement_r3~/install_tide_v3.json (TideBakedTest's manifest). Every Tide overlay runs at its kind's frame time (TidePropsTuning: 125 ms),
so each loop is one second."""
import sys, os, json, re, uuid
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..', 'src~', 'story_sketch'))
import alive_fx as fx
ASSETS = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
OUT = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds', 'Tide', 'Backdrop3', 'v3') + '/'
MAN = os.path.join(ASSETS, 'Art', 'Worlds', 'Tide', 'placement_r3~') + '/'

SMOKE = (.64, .64, .62); PEAT = (.58, .56, .52)


def site(kind, what, fx_, x, y, w, h, **kw): return dict(kind=kind, what=what, fx=fx_, x=x, y=y, w=w, h=h, kw=kw)


SITES = [
    # 17 the Delta: the stilt village's cook smoke, its lamps; the river running past the fish weirs
    site('village', 'stilt hut cook smoke', 'smoke', 266, 444, 48, 76, color=PEAT, src=(.4, .9)),
    site('village', 'stilt hut cook smoke', 'smoke', 219, 580, 44, 68, color=PEAT, src=(.4, .9), n=3),
    site('farm', 'river past the fish weirs', 'current', 431, 468, 50, 44, ang=96, n=6, seed=11),
    site('farm', 'river past the fish weirs', 'current', 516, 550, 56, 40, ang=96, n=6, seed=13),
    site('farm', 'river past the fish weirs', 'current', 455, 646, 60, 44, ang=96, n=7, seed=12),
    # 16 the Terraces / 15 the Towers: lit windows, the helipad's light, the roof beacon, a roof plant's steam
    site('platform', 'helipad light', 'beacon', 845, 843, 16, 16, color=(1., .78, .25), dark=(.36, .26, .10), on=3, halo=.5, core=1.8),
    site('platform', 'roof warning beacon', 'beacon', 792, 942, 16, 16, color=(1., .2, .12), on=2, halo=.5, core=1.8),
    site('platform', 'roof plant steam', 'steam', 662, 983, 44, 64, lean=.28, src=(.4, .9)),
    # 14 the flooded stadium: fish rising in the pens
    site('farm', 'fish rising in the stadium pens', 'ripples', 695, 1645, 62, 40, pts=((.25, .35), (.62, .3), (.45, .7), (.78, .65)), color=(.52, .66, .62)),
    # 8-10 Old Town: cook smoke, the hall's clock, the rooftop market's lanterns
    site('village', 'Old Town chimney smoke', 'smoke', 131, 1911, 48, 72, color=SMOKE, src=(.4, .9), n=3),
    site('village', 'a market stall\'s cook fire', 'smoke', 329, 1914, 44, 66, color=PEAT, src=(.4, .9), n=3, r1=.17),
    # 6 the snapped bridge, 12 the Breach: water breaking over the fallen span and the rubble
    site('wreck', 'the river running past the snapped span', 'current', 520, 2470, 70, 46, ang=95, n=7, seed=31),
    site('wreck', 'the river pulling past the Breach\'s rubble', 'current', 530, 2205, 64, 90, ang=100, n=7, seed=32),
    # 3 the Crescent: cook smoke, the houses' lamps, gulls over the moored boats
    site('village', 'Crescent chimney smoke', 'smoke', 142, 2792, 48, 74, color=SMOKE, src=(.4, .9)),
    site('village', 'Crescent chimney smoke', 'smoke', 137, 2970, 48, 74, color=SMOKE, src=(.4, .9), n=3),
    site('village', 'Crescent chimney smoke', 'smoke', 130, 3190, 48, 74, color=SMOKE, src=(.4, .9)),
    site('village', 'gulls over the Crescent\'s boats', 'gulls', 248, 2975, 64, 56, n=4, seed=21),
    # 4-5 Docklands: the crane jibs' red lamps, the sheds' lit windows, the sea at the beached freighter's stern
    site('dock', 'crane jib lamp', 'beacon', 631, 2855, 14, 14, color=(1., .2, .12), on=4, halo=.45, core=1.6),
    site('dock', 'crane jib lamp', 'beacon', 731, 2852, 14, 14, color=(1., .2, .12), on=2, halo=.45, core=1.6),
    site('freighter', 'the sea at the beached freighter\'s stern', 'shimmer', 745, 2955, 70, 56),
    # 2 the moles and the harbour light
    site('atoll', 'surf on the west mole head', 'shimmer', 318, 3595, 80, 50),
    site('atoll', 'surf on the east mole head', 'shimmer', 512, 3556, 80, 50, dirn=-1),
    site('lighthouse', 'the harbour light', 'flash', 344, 3551, 36, 36),
]


# the lit windows and lamps: found on the painted tile in each region (fx.lamp_sites: clusters of warm lit texels), one small overlay a cluster
LAMPS = [  # (kind, what, region x0, y0, x1, y1, sequence, most)
    ('village', 'stilt village lamps', 180, 400, 340, 690, 'flicker', 5),
    ('platform', 'tower windows', 560, 820, 860, 1260, 'tv', 6),
    ('village', 'the domed hall\'s lit clock', 255, 1980, 270, 1995, 'pulse', 1),
    ('village', 'rooftop market lanterns', 290, 1870, 380, 1990, 'flicker', 4),
    ('village', 'Crescent windows', 80, 2760, 260, 3220, 'flicker', 6),
    ('dock', 'dock sheds\' windows', 590, 2795, 820, 2830, 'flicker', 3),
]


def _box(s):
    s = fx.anchored(s); w, h = s['w'] * fx.S, s['h'] * fx.S     # the overlay's screen box (frames are the box at screen scale, +1 px)
    return s['x'] * fx.S - w / 2 - 2, s['y'] * fx.S - h / 2 - 2, s['x'] * fx.S + w / 2 + 2, s['y'] * fx.S + h / 2 + 2


def _meet(a, b):
    """two overlays' boxes overlap: a lamp under a plume / a surf is left to the plume (one overlay a spot: TideBakedTest captures each exact)"""
    A, B = _box(a), _box(b)
    return A[0] < B[2] and B[0] < A[2] and A[1] < B[3] and B[1] < A[3]


def sites(tile):
    out = list(SITES)
    for kind, what, x0, y0, x1, y1, seq, most in LAMPS:
        found = fx.lamp_sites(tile, x0, y0, x1, y1, dict(kind=kind, what=what, fx='lamp', kw=dict(seq=seq)), most=most + 6,
                              thr=.3 if 'clock' in what else .5, warm=1.1 if 'clock' in what else 1.6, join=5)
        # (the repaint's rust and ochre roofs are warm too: a lamp is a small bright cluster; a big warm patch is a roof, not a light)
        found = [f for f in found if f['w'] * f['h'] <= 30 * 30 and not any(_meet(f, s) for s in SITES)][:most]
        for k, f in enumerate(found): f['kw'] = dict(f['kw'], phase=k * 3 % 8)
        out += found
    return out


def build():
    tile = fx.load_drawn(OUT + 'mid.png', 'tide')
    return fx.render(tile, sites(tile))


def install(rendered):
    sheet, sprites = fx.best_atlas(rendered, widths=(512,))      # 512 wide, under the 512 x 912 budget
    H, W = sheet.shape[:2]
    Image.fromarray(sheet, 'RGBA').save(OUT + 'overlays.png', optimize=True)
    meta = OUT + 'overlays.png.meta'
    if not os.path.exists(meta):
        m = open(OUT + '../v1/overlays.png.meta').read()
        open(meta, 'w').write(re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + uuid.uuid4().hex, m, count=1))
    cur = json.load(open(OUT + 'overlays.json'))
    ovs = []; man = []
    for i, (s, frames, fw, fh, tlx, tly) in enumerate(rendered):
        lb = fx.lit_box(frames, tlx, tly); px, py = fw / 2, fh / 2
        anim = float(np.mean([(fr[..., 3] > .05 * 255).sum() for fr in frames]))
        ovs.append(dict(i=i, kind=s['kind'], x=s['x'], y=s['y'], px=px, py=py, w=fw, h=fh, ms=125,
                        lit=[round(lb[0] - tlx), round(lb[1] - tly), round(lb[2] - tlx), round(lb[3] - tly)]))
        man.append(dict(overlay=i, kind=s['kind'], what=s['what'], effect=s['fx'], draw=True, frames=fx.F, frame_px=[fw, fh], frame_ms=125, loop_s=1.0,
                        phase='random per overlay (TideDirector), never shared', site_texel=[s['x'], s['y']],
                        frame_topleft_screen_px=[round(tlx, 3), round(tly, 3)], lit_box_screen_px=[round(q, 3) for q in lb],
                        anim_px_per_frame=int(round(anim)),
                        blend='alpha over the graded ground, UNGRADED and UNSCALED, pinned to the tile (scrolls with it, no parallax, no bob)'))
    cur.update(sheetW=W, sheetH=H, sprites=sprites, overlays=ovs)
    json.dump(cur, open(OUT + 'overlays.json', 'w'), separators=(',', ':'))
    m = json.load(open(MAN + 'install_tide_v3.json'))
    m['overlays'] = man
    m['alive'] = 'the alive pass, 2026-11-30: Art/Worlds/Tide/backdrop_story_v3~/alive.py draws every overlay (no prop strip behind them)'
    json.dump(m, open(MAN + 'install_tide_v3.json', 'w'), indent=1)
    print(len(ovs), 'overlays, sheet', W, 'x', H, '%.0f KB RGBA32' % (W * H * 4 / 1024))


def check_discs():
    d = json.load(open(OUT + 'overlays.json'))['keepouts']
    for s in sites(fx.load_drawn(OUT + 'mid.png', 'tide')):
        best = min(((s['x'] - k['x']) ** 2 + (s['y'] - k['y']) ** 2) ** .5 - k['r'] for k in d)
        if best > 0: print('OUTSIDE every disc by %.0f texels:' % best, s['what'], s['x'], s['y'])


if __name__ == '__main__':
    r = build()
    check_discs()
    if '--install' in sys.argv: install(r)
    if '--preview' in sys.argv:
        k = sys.argv.index('--preview')
        fx.preview('tide', OUT + 'mid.png', r, sys.argv[k + 1], int(sys.argv[k + 2]), int(sys.argv[k + 3]), loops=8)
