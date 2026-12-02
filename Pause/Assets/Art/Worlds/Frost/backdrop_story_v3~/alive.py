"""Frost v3 "Jernberg": the ALIVE pass -- the mine the company left, with one man and a few animals still living in it. The caretaker's
stove smoke, the diesel shed's exhaust (it runs his lights and the radio mast), the mast's red beacon on the summit, the warm mine water
steaming at the adit's portal pool and on the open lead in the river, the ducks wintering on that lead, the rapids round the old bridge piers, ravens on
the headframe and over the shaft, the caribou crossing the frozen tailings on their own trail, a fox mousing below the spoil heaps, snow
blowing off the summit and the pit rim. The caretaker's windows, porch and lantern, the diesel shed, the switch-room door, the weather
hut and the church lamp glow in code (FrostGroundLights Points[3]); these ride beside them. Every site stands on its painted thing;
nothing moves across a building (data.py keeps every dealt plot KEEP texels clear of each box).
    python3 alive.py [--install] [--preview out.mp4 y0 y1]
--install writes Backdrop3/v3/overlays.png + .json (FrostAlive, the same format as Port Halvard's: BackdropAtlas sprites ov<i>_00..07)."""
import sys, os, json, re, uuid
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, '..', '..', 'src~', 'story_sketch'))
import alive_fx as fx
import alive_life
alive_life.register(fx)
# The drawn scale of the loop: BackdropSet lays its tiles out over 1.02 x the view's width (mainWidth), so the 896 texel tile is drawn
# 1080 x .98 x 1.02 px wide on a 1080 px phone, not 1080 x .98 (alive_fx.S). Rendered at the true scale, one strip px is one screen px
# (FrostGroundLightsTest: "drawn unscaled"; at alive_fx.S every overlay wider than ~30 px came out 2% too large).
fx.S = 1080 * .98 * 1.02 / 896
ASSETS = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
OUT = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds', 'Frost', 'Backdrop3', 'v3') + '/'
TIDE_META = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds', 'Tide', 'Backdrop3', 'v1', 'overlays.png.meta')

STOVE = (.62, .63, .66); STEAM = (.66, .71, .79); DIESEL = (.50, .50, .52); RED = (1., .2, .12); ICE = (.78, .84, .92)
# (steam: a thin translucent veil, no solid core, over the dark water)


def site(kind, what, why, fx_, x, y, w, h, ms, **kw): return dict(kind=kind, what=what, why=why, fx=fx_, x=x, y=y, w=w, h=h, ms=ms, kw=kw)


SITES = [
    # 10 the old bridge: the north road's piers stand in the only other open water, the rapids
    site('bridge', 'rapids round the old bridge piers', 'the river runs open where it is pinched round the piers of the bridge the north road lost',
         'current', 745, 318, 40, 120, 200, ang=90, n=8, seed=31, color=ICE, alpha=.75, length=.08),
    # 9 the power station: the one diesel that still runs, for the caretaker and the mast
    site('diesel', 'the diesel shed\'s exhaust', 'the one engine left running: it powers the caretaker\'s lights and the radio mast',
         'exhaust', 673, 685, 30, 36, 100, color=DIESEL, lean=.3, n=4),
    # 11 the radio mast on the summit
    site('mast', 'the radio mast\'s red beacon', 'the caretaker keeps the weather station reporting; its mast still warns aircraft off the summit',
         'beacon', 120, 1252, 16, 16, 250, color=RED, on=2, halo=.5, core=1.8),
    site('summit', 'snow blowing off the summit ridge', 'wind scours the bright summit ridge above the town; nothing built up there but the mast',
         'spindrift', 50, 1166, 70, 56, 150, n=5, ang=8., length=.18, alpha=.35, color=(.70, .76, .86)),
    # 7 the caretaker's cabin at the foot of the town
    site('cabin', 'the caretaker\'s stove smoke', 'the one lived-in house in Jernberg: he keeps the stove going all winter',
         'smoke', 582, 1470, 40, 64, 150, color=STOVE, src=(.4, .9), lean=.25, n=3, r1=.17),
    # 6 Shaft No. 1: ravens on the headframe, the adit's warm water
    site('shaft', 'ravens perched on the headframe', 'the tallest thing left standing in the works: the ravens\' lookout',
         'ravens', 402, 1652, 26, 22, 200, spots=((.3, .45), (.62, .4), (.5, .7))),
    site('shaft', 'ravens circling over the shaft', 'ravens work the works from above, riding off the headframe',
         'gulls', 440, 1625, 70, 60, 150, n=3, seed=33, color=(.08, .08, .10), shade=(.22, .22, .26), shadow=False),
    site('adit', 'steam off the adit pool', 'the mine water comes out warm and never stops: it steams at the portal all winter',
         'steam', 270, 1817, 34, 44, 125, color=STEAM, src=(.5, .85), r1=.18, lean=.15, core=.97, rim=.5),
    site('lead', 'steam off the warm lead', 'the warm stream keeps the river open where it comes in: the warm lead smokes in the cold',
         'steam', 762, 1846, 44, 56, 125, color=STEAM, src=(.45, .85), r1=.2, lean=.2, core=.97, rim=.5),
    site('lead', 'ducks wintering on the warm lead', 'the only open water for miles: the ducks stay the winter on it',
         'ducks', 762, 1890, 30, 40, 200),
    # 5 the pit rim
    site('pit', 'snow blowing off the pit rim', 'the wind comes over the mountain and spills snow off the pit\'s upper bench',
         'spindrift', 150, 2140, 90, 50, 150, n=4, ang=12., length=.18, alpha=.35, color=(.70, .76, .86)),
    # 5 the spoil heaps: a fox's ground
    site('spoil', 'a fox mousing below the spoil heaps', 'foxes den in the spoil heaps and hunt voles in the scrub at their foot',
         'fox', 266, 2902, 30, 30, 150),
    # 2 the tailings: the caribou trail
    site('tailings', 'caribou crossing the tailings', 'the herd crosses the frozen tailings on its own trail (painted) and grazes the lichen at its edges',
         'caribou', 440, 3268, 64, 50, 200),
]


def build():
    tile = fx.load_drawn(OUT + 'mid.png', 'frost')
    return fx.render(tile, SITES)


def install(rendered):
    sheet, sprites = fx.best_atlas(rendered)
    H, W = sheet.shape[:2]
    Image.fromarray(sheet, 'RGBA').save(OUT + 'overlays.png', optimize=True)
    meta = OUT + 'overlays.png.meta'
    if not os.path.exists(meta):
        open(meta, 'w').write(re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + uuid.uuid4().hex, open(TIDE_META).read(), count=1))
    ovs = []
    for i, (s, frames, fw, fh, tlx, tly) in enumerate(rendered):
        lb = fx.lit_box(frames, tlx, tly)
        ovs.append(dict(i=i, kind=s['kind'], what=s['what'], x=s['x'], y=s['y'], px=fw / 2, py=fh / 2, w=fw, h=fh, ms=s['ms'],
                        lit=[round(lb[0] - tlx), round(lb[1] - tly), round(lb[2] - tlx), round(lb[3] - tly)]))
    json.dump(dict(sheetW=W, sheetH=H, sprites=sprites, tileW=896, tileH=4096, S=fx.S, frames=fx.F, overlays=ovs), open(OUT + 'overlays.json', 'w'),
              separators=(',', ':'))
    print(len(ovs), 'overlays, sheet', W, 'x', H, '%.0f KB RGBA32' % (W * H * 4 / 1024))


if __name__ == '__main__':
    r = build()
    if '--install' in sys.argv: install(r)
    if '--preview' in sys.argv:
        k = sys.argv.index('--preview')
        fx.preview('frost', OUT + 'mid.png', r, sys.argv[k + 1], int(sys.argv[k + 2]), int(sys.argv[k + 3]), loops=8, ms=[s['ms'] for s in SITES])
