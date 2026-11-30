"""Ember v4 "Cracked Crust" (the Spreading Lake): the placement data of the painted loop, from the plan's own geometry (nothing random).
  python3 data.py <out dir>   writes mask.txt, ctx.txt (64 x 292 cells of 14 texels), discs.json (the keep-outs) and sites.json
mask: W the open rift and the active fault segments (the only open lava), B the painted features (the spatter cones, the tumuli, the probe),
O the two shore benches (old solid rock), C the crust plates. Keep-outs: the rift (its glowing young strips), the cones, the active fault
segments, the tumuli, the probe and every live overlay's box. Free ground: the old plates (the launch sites' broad thick crust) and the benches."""
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src~', 'story_sketch'))
from build_data import cover, cells, W, H
from kit import periodic
from scipy.ndimage import binary_dilation
HERE = os.path.dirname(os.path.abspath(__file__))
TA, TB = 1300, 2700
def rx(y):
    y = y % H
    if TA <= y < TB: return 540 + 9 * math.sin(2 * math.pi * (y - TA) / 700)
    return 640 + 9 * math.sin(2 * math.pi * ((y - TB) % H) / 700)
shore = periodic([0, 600, 1300, 1800, 2400, 3000, 3500], [160, 176, 150, 168, 182, 156, 172])
eshore = periodic([0, 900, 1800, 2600, 3400], [826, 814, 830, 818, 822])
CONES = [(rx(3420), 3420), (rx(2010), 2010)]
TUMULI = [(300, 620, 26), (250, 980, 20), (380, 1980, 22), (260, 2240, 30), (330, 3120, 24), (230, 3560, 20), (760, 2050, 18), (800, 3700, 16)]
PROBE = (122, 2330)
# the live overlays (kind, what, x, y, w, h in tile texels), one line of story each:
SITES = [
    # the spatter cones fountaining where gas pushes up hardest (one on each rift segment)
    dict(kind='fountain', what='glow+embers', x=round(CONES[0][0]), y=3410, w=80, h=100,
         parts=[dict(what='glow', x=round(CONES[0][0]), y=3420, w=40, h=40), dict(what='embers', x=round(CONES[0][0]), y=3400, w=80, h=90)]),
    dict(kind='fountain', what='glow+embers', x=round(CONES[1][0]), y=2000, w=80, h=100,
         parts=[dict(what='glow', x=round(CONES[1][0]), y=2010, w=40, h=40), dict(what='embers', x=round(CONES[1][0]), y=1990, w=80, h=90)]),
    # the rift itself: the open seam's light breathing and its gas, one stretch of each segment
    dict(kind='rift', what='glow+steam', x=round(rx(700)), y=700, w=60, h=180,
         parts=[dict(what='glow', x=round(rx(700)), y=710, w=40, h=160), dict(what='steam', x=round(rx(700)), y=650, w=50, h=60)]),
    dict(kind='rift', what='glow+steam', x=round(rx(2400)), y=2400, w=60, h=180,
         parts=[dict(what='glow', x=round(rx(2400)), y=2410, w=40, h=160), dict(what='steam', x=round(rx(2400)), y=2350, w=50, h=60)]),
    # (the alive pass, richer: the rift is open its whole length) its light breathing and its gas rising off the open seam along five more
    # stretches of the two segments, clear of the cones and the faults
    *[dict(kind='rift', what='glow+steam', x=round(rx(y)), y=y, w=60, h=180,
           parts=[dict(what='glow', x=round(rx(y)), y=y + 10, w=40, h=160), dict(what='steam', x=round(rx(y)), y=y - 50, w=50, h=60)])
      for y in (230, 1020, 1660, 3040, 3800)],
    # the youngest plates beside the rift: their glowing cooling seams flickering (the crust still hot a plate's width out)
    *[dict(kind='seams', what='glow', x=round(rx(y) + dx), y=y, w=70, h=110) for y, dx in ((470, 78), (1480, -78), (2260, 78), (3230, -78), (3600, 78))],
    # the active fault segments: crust grinding past crust, heat haze and sparks
    dict(kind='fault', what='heat+sparks', x=590, y=TA - 10, w=110, h=60,
         parts=[dict(what='heat', x=590, y=TA - 14, w=100, h=52), dict(what='sparks', x=590, y=TA - 10, w=50, h=50)]),
    # (the TB fault is painted a few texels north of the plan's line: its haze rises off the painted fault)
    dict(kind='fault', what='heat+sparks', x=590, y=TB - 14, w=110, h=68,
         parts=[dict(what='heat', x=590, y=TB - 22, w=100, h=52), dict(what='sparks', x=590, y=TB - 10, w=50, h=50)]),
    # the seismic probe's red beacon on the west bench (the one instrument, on solid rock off the moving crust)
    dict(kind='probe', what='beacon', x=PROBE[0], y=PROBE[1] - 8, w=20, h=20),
]
def main(out):
    yy, xx = np.mgrid[0:H, 0:W]
    R = np.array([rx(y) for y in range(H)])[:, None]
    lava = np.abs(xx - R) <= 6
    fault = np.zeros((H, W), bool)
    for t in (TA, TB): fault |= (np.abs(yy - t) <= 4) & (xx >= 540) & (xx <= 640)
    lava |= fault
    feat = np.zeros((H, W), bool)
    for (x, y) in CONES: feat |= (xx - x) ** 2 + (yy - y) ** 2 <= 26 ** 2
    for (x, y, r) in TUMULI: feat |= (xx - x) ** 2 + (yy - y) ** 2 <= (r + 4) ** 2
    feat |= (np.abs(xx - PROBE[0]) <= 12) & (np.abs(yy - PROBE[1]) <= 14)
    S = np.array([shore(y) for y in range(H)])[:, None]; E = np.array([eshore(y) for y in range(H)])[:, None]
    bench = (xx < S) | (xx > E)
    def cell(ys, xs):
        if lava[ys, xs].mean() >= .2: return 'W'
        if feat[ys, xs].mean() >= .3: return 'B'
        if bench[ys, xs].mean() >= .5: return 'O'
        return 'C'
    lines = cells(cell)
    g = np.array([list(l) for l in lines])
    near = lambda m: binary_dilation(m, iterations=1)
    ctx = (g == 'O') * 1 + (near(g == 'B') & (g != 'B')) * 2 + (near(g == 'W') & (g != 'W')) * 4 + (g == 'C') * 8
    region = feat | (np.abs(xx - R) <= 24) | binary_dilation(fault, iterations=6)
    for s in SITES:
        region |= (np.abs(xx - s['x']) <= s['w'] / 2) & (np.minimum(np.abs(yy - s['y']), H - np.abs(yy - s['y'])) <= s['h'] / 2)
    discs = cover(region, pad=7, rmin=24, stop=.002)
    def kind(d):
        if any(math.hypot(d['x'] - x, d['y'] - y) < 40 for x, y in CONES): return 'cone'
        if abs(d['x'] - rx(d['y'])) < 40: return 'rift'
        return 'feature'
    discs = [dict(x=d['x'], y=d['y'], r=d['r'], kind=kind(d)) for d in discs]
    os.makedirs(out, exist_ok=True)
    open(out + '/mask.txt', 'w').write('\n'.join(lines) + '\n')
    open(out + '/ctx.txt', 'w').write('\n'.join(''.join('%x' % v for v in r) for r in ctx) + '\n')
    json.dump(discs, open(HERE + '/discs.json', 'w'))
    json.dump(SITES, open(HERE + '/sites.json', 'w'), indent=0)
    print(len(discs), 'discs', {c: round(float((g == c).mean()), 3) for c in 'WBOC'})
if __name__ == '__main__': main(sys.argv[1])
