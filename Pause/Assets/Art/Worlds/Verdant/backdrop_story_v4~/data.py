"""Verdant v4 "Night Forest" (the Sinkhole Forest): the placement data of the painted loop, from the plan's own geometry (nothing random).
  python3 data.py <out dir>   writes mask.txt (64 x 292 cells of 14 texels), keepout.json and beasts walk data (walk.json)
mask: W the open water far down in the cenotes and the karst window, B the bare rock (the Stone Forest, the cenote walls, the camp),
O the glade and the two blowdowns, C the closed canopy. Keep-outs: every cenote (wall, moss rim and water), the karst window, the Old
Mother, the camp, the Stone Forest, the glade (the herd's: kind "beasts") and every live overlay's box. Free ground: the canopy (where a
wildfire may burn) and the two blowdowns (the launch sites: the only open ground the storm left)."""
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src~', 'story_sketch'))
from build_data import cover, cells, W, H
from kit import periodic, spline
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__))
u = periodic([0, 600, 1200, 1800, 2400, 3000, 3600], [520, 470, 500, 470, 540, 450, 500])
CEN = [(300, 38, 38), (900, 54, 50), (1500, 112, 104), (3600, 44, 44), (2880, 58, 52), (2960, 46, 42)]
G = (240, 1700); GR = (96, 130)
OM = (u(1500) + 142, 1400); CP = (u(1500) - 150, 1470)
SF = spline([(80, 2960), (200, 2990), (230, 3300), (190, 3640), (90, 3660), (60, 3300)], True)
BLOW = [(360, 700), (380, 3350)]
# the live overlays (kind, what, x, y, w, h in tile texels), one line of story each:
SITES = [
    dict(kind='lantern', what='lamp', x=round(CP[0] + 18), y=CP[1] + 4, w=24, h=24),                 # the explorers' lantern by their tent on the rim
    dict(kind='fungus', what='fungus', x=round(u(900)), y=900, w=130, h=120),                           # glow fungus on the shaded wall of the north cenote
    dict(kind='mistbats', what='mist+bats', x=round(u(1500)), y=1500, w=230, h=220),                    # mist breathing out of the Great Cenote, bats leaving it at dusk
    dict(kind='mist', what='mist', x=round(u(2920)), y=2920, w=150, h=180),                             # mist over the uvala's two pools
    dict(kind='fireflies', what='fireflies', x=G[0], y=G[1] + 50, w=170, h=150),                       # fireflies over the glade's long grass
    dict(kind='fireflies', what='fireflies', x=round(u(2340)), y=2340, w=90, h=200),                    # fireflies over the karst window's open water
]
def ell(m, cx, cy, rx, ry):
    yy, xx = np.mgrid[0:H, 0:W]; dy = np.abs(yy - cy); dy = np.minimum(dy, H - dy)
    return m | (((xx - cx) / rx) ** 2 + (dy / ry) ** 2 <= 1)
def main(out):
    yy, xx = np.mgrid[0:H, 0:W]
    water = np.zeros((H, W), bool); rock = np.zeros((H, W), bool); open_ = np.zeros((H, W), bool)
    region = np.zeros((H, W), bool)
    for (y, r, ry) in CEN:
        x = u(y)
        water = ell(water, x + r * .08, y + ry * .08, r * .72, ry * .72)
        rock = ell(rock, x, y, r + 8, ry + 8)
        region = ell(region, x, y, r + 12, ry + 12)
    U = np.array([u(y) for y in range(H)])[:, None]
    kw = (yy >= 2150) & (yy <= 2535)
    water |= kw & (np.abs(xx - U) <= 12); rock |= kw & (np.abs(xx - U) <= 30); region |= kw & (np.abs(xx - U) <= 34)
    im = Image.new('L', (W, H), 0); ImageDraw.Draw(im).polygon([tuple(p) for p in SF], fill=1); sf = np.asarray(im).astype(bool)
    rock |= sf; region |= sf
    region = ell(region, OM[0], OM[1], 64, 64)
    region |= (np.abs(xx - CP[0]) <= 26) & (np.abs(yy - CP[1]) <= 22)
    glade = ell(np.zeros((H, W), bool), G[0], G[1], GR[0], GR[1]); open_ |= glade; region |= glade
    for (x, y) in BLOW: open_ = ell(open_, x, y, 70, 46)
    for s in SITES:
        region |= (np.abs(xx - s['x']) <= s['w'] / 2) & (np.minimum(np.abs(yy - s['y']), H - np.abs(yy - s['y'])) <= s['h'] / 2)
    def cell(ys, xs):
        if water[ys, xs].mean() >= .5: return 'W'
        if rock[ys, xs].mean() >= .4: return 'B'
        if open_[ys, xs].mean() >= .5: return 'O'
        return 'C'
    lines = cells(cell)
    discs = cover(region & ~glade, pad=7, rmin=30, stop=.002)
    def kind(d):
        if any(math.hypot(d['x'] - u(y), min(abs(d['y'] - y), H - abs(d['y'] - y))) < r + 40 for (y, r, ry) in CEN): return 'cenote'
        if 2140 < d['y'] < 2560: return 'karstwindow'
        if math.hypot(d['x'] - OM[0], d['y'] - OM[1]) < 80: return 'oldmother'
        if math.hypot(d['x'] - CP[0], d['y'] - CP[1]) < 60: return 'camp'
        if 2940 < d['y'] < 3680 and d['x'] < 260: return 'stoneforest'
        return 'life'
    discs = [dict(kind=kind(d), x=d['x'], y=d['y'], r=d['r']) for d in discs]
    discs.append(dict(kind='beasts', x=float(G[0]), y=float(G[1]), r=float(GR[1] + 8)))         # the glade: the herd's own ground
    os.makedirs(out, exist_ok=True)
    open(out + '/mask.txt', 'w').write('\n'.join(lines) + '\n')
    json.dump(dict(keepouts=discs), open(out + '/keepout.json', 'w'))
    # the herd's walk: a polygon inside the glade's long grass (the meadow's lit inner part), clear of its rim
    walk = []
    for k in range(10):
        a = 2 * math.pi * k / 10; walk += [round(G[0] + 66 * math.cos(a), 1), round(G[1] + 92 * math.sin(a), 1)]
    json.dump(dict(walk=walk), open(out + '/walk.json', 'w'))
    json.dump(SITES, open(HERE + '/sites.json', 'w'), indent=0)
    g = np.array([list(l) for l in lines])
    print(len(discs), 'discs', {c: round(float((g == c).mean()), 3) for c in 'WBOC'})
if __name__ == '__main__': main(sys.argv[1])
