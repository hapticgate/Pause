"""Ember v3 "Ash Ridges" (the Ashfall Lee): the placement data of the painted loop, all from the plan's own geometry (nothing random).
  CLASSMAP=classmap.json CLEAN_PLAN=<class png> python3 sketch.py <layout png>   (the plan in class colours), then
  python3 data.py <class png> <out dir>   writes mask.txt, ctx.txt (64 x 292 cells of 14 texels) and discs.json (the keep-outs) + sites.json
mask: W the live lava (the three flows, the crater lake, the cinder cone's flow), B the painted features (the volcano's body, the kipukas,
the cinder cone, the fumaroles, the crawler), O the Wash, C the ash ridges. The keep-outs cover the whole cone (no eruption, pall or launch
site on it: the volcano IS the landmark), every flow, the kipukas, the cinder cone and every live overlay's box. Free ground: the ash
ridges and the Wash."""
import sys, os, json, math, numpy as np
from PIL import Image
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src~', 'story_sketch'))
from build_data import cover, cells, W, H, CELL, ROWS, COLS
from scipy.ndimage import binary_dilation
HERE = os.path.dirname(os.path.abspath(__file__))
VC = (272, 2850); VRX, VRY = 262, 610
# the live overlays (kind, what, x, y, w, h in tile texels; `parts` share one box: overlays never overlap). One line of story each:
SITES = [
    # the wide crater (user: much bigger): its lava lake breathing, clots thrown up off it, the ash column rising off the lake's central vent (texel 280,2760, the plume's source) and carried east over the rim by the one west wind
    dict(kind='crater', what='glow+embers+ashplume', x=327, y=2707, w=322, h=355,
         parts=[dict(what='glow', x=286, y=2770, w=230, h=230), dict(what='embers', x=286, y=2720, w=240, h=200), dict(what='ashplume', x=334, y=2712, w=158, h=160)]),
    # flow 1 (the braided channel's northern arm) running down the east apron, steaming where its front meets the Wash's wet mud
    dict(kind='flow1', what='lava+steam', x=555, y=2457, w=140, h=135,
         parts=[dict(what='lava', x=540, y=2480, w=110, h=90), dict(what='steam', x=600, y=2420, w=50, h=60)]),
    # flow 2 (the braid round its crust island) and its steaming front
    dict(kind='flow2', what='lava+steam', x=582, y=2865, w=185, h=80,
         parts=[dict(what='lava', x=550, y=2860, w=120, h=70), dict(what='steam', x=650, y=2875, w=50, h=60)]),
    # flow 3, open where it leaves the summit
    dict(kind='flow3', what='lava', x=360, y=2980, w=50, h=70),
    # flow 3's tube: its three skylights glowing through the roof
    dict(kind='skylights', what='glow', x=440, y=3150, w=120, h=210),
    # flow 3 breaking out of the tube and steaming at the Wash
    dict(kind='flow3out', what='lava+steam', x=590, y=3307, w=170, h=75,
         parts=[dict(what='lava', x=565, y=3305, w=120, h=70), dict(what='steam', x=607, y=3321, w=50, h=60)]),   # steam source = the painted tip (607,3331) on the Wash
    # the collapsed side vent still steaming in its horseshoe scar
    dict(kind='sidevent', what='steam', x=184, y=2475, w=60, h=70),   # source = the vent's glow (184,2485)
    # the young cinder cone: its crater glowing and spitting
    dict(kind='cinder', what='glow+embers', x=720, y=1232, w=90, h=100,
         parts=[dict(what='glow', x=720, y=1250, w=50, h=50), dict(what='embers', x=720, y=1220, w=90, h=90)]),
    # its one flow leaving the breach
    dict(kind='cinderflow', what='lava', x=620, y=1417, w=100, h=195),
    # the cinder flow's front steaming on the Wash
    dict(kind='cinderfront', what='steam', x=545, y=1760, w=60, h=70),
    # the fumarole line's sulphur wisps
    dict(kind='fumaroles', what='fumarole', x=804, y=1050, w=90, h=110),
    # heat haze over the still-warm flow where it crosses the buried ridges
    dict(kind='haze', what='heat', x=560, y=1556, w=70, h=80),   # source = the flow's lava (559,1582)
    # ash lifted off the tall east ridges' crests by the wind (deepest ash, downwind)
    dict(kind='streamers', what='streamer', x=800, y=600, w=140, h=120),
    dict(kind='streamers', what='streamer', x=800, y=3500, w=140, h=120),
    # dust gusts along the Wash where the wind funnels down a gully gap
    dict(kind='gusts', what='dust', x=520, y=1950, w=120, h=100),
]
def main(classp, out):
    a = np.asarray(Image.open(classp).convert('RGB')).astype(int)
    water = (a == [0, 0, 255]).all(-1); open_ = (a == [255, 255, 0]).all(-1); feat = (a == [255, 0, 255]).all(-1)
    yy, xx = np.mgrid[0:H, 0:W]
    volc = ((xx - VC[0]) / (VRX * 1.06)) ** 2 + ((yy - VC[1]) / (VRY * 1.06)) ** 2 < 1
    def cell(ys, xs):
        if water[ys, xs].mean() >= .25: return 'W'
        if feat[ys, xs].mean() >= .3 or volc[ys, xs].mean() >= .5: return 'B'
        if open_[ys, xs].mean() >= .5: return 'O'
        return 'C'
    lines = cells(cell)
    g = np.array([list(l) for l in lines])
    near = lambda m: binary_dilation(m, iterations=1)
    flat = g == 'O'; rocky = near(g == 'B') & (g != 'B'); shore = near(g == 'W') & (g != 'W'); plain = g == 'C'
    ctx = (flat * 1 + rocky * 2 + shore * 4 + plain * 8)
    region = feat | water | volc
    for s in SITES:
        region |= (np.abs(xx - s['x']) <= s['w'] / 2) & (np.minimum(np.abs(yy - s['y']), H - np.abs(yy - s['y'])) <= s['h'] / 2)
    discs = cover(region, pad=7, rmin=24, stop=.002)
    def kind(d):
        if ((d['x'] - VC[0]) / VRX) ** 2 + ((d['y'] - VC[1]) / VRY) ** 2 < 1.2: return 'volcano'
        return 'feature'
    discs = [dict(x=d['x'], y=d['y'], r=d['r'], kind=kind(d)) for d in discs]
    os.makedirs(out, exist_ok=True)
    open(out + '/mask.txt', 'w').write('\n'.join(lines) + '\n')
    open(out + '/ctx.txt', 'w').write('\n'.join(''.join('%x' % v for v in r) for r in ctx) + '\n')
    json.dump(discs, open(HERE + '/discs.json', 'w'))
    json.dump(SITES, open(HERE + '/sites.json', 'w'), indent=0)
    sh = {c: float((g == c).mean()) for c in 'WBOC'}
    print(len(discs), 'discs', {k: round(v, 3) for k, v in sh.items()})
if __name__ == '__main__': main(*sys.argv[1:3])
