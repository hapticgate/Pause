"""Frost v2 "Port Halvard": the ALIVE pass (2026-11-30) -- a cold, still port that has not given up: smoke from the town's and the old
hamlet's chimneys and the fish camp's stoves, steam off the fish camp's ice holes and the cannery, the icebreaker's funnel and the brash ice
it keeps moving in the channel, trawlers idling at the fish quay and a truck idling on the coast road, the crane tops' and the depot's red
warning lamps, the radar post's blink, the lighthouse's turning beam, gulls over the fish quay. The 47 painted lamps already glow in code
(FrostGroundLights); these ride beside them. The painted tile is unchanged; every site stands on its painted thing.
    python3 alive.py [--install] [--preview out.mp4 y0 y1]
--install writes Backdrop3/v2/overlays.png + .json (FrostAlive: the BackdropAtlas sprites ov<i>_00..07, pivoted on the site point, and per
overlay its tile texel, frame size, lit box and frame time). Frost runs each overlay at its OWN frame time (ms below): slow beacons, a slow
beam, smoke at a still-air pace; nothing swings faster than FrostGroundLightsTuning.MaxHz (3 Hz) by more than a step."""
import sys, os, json, re, uuid
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..', 'src~', 'story_sketch'))
import alive_fx as fx
ASSETS = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
OUT = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds', 'Frost', 'Backdrop3', 'v2') + '/'
TIDE_META = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds', 'Tide', 'Backdrop3', 'v1', 'overlays.png.meta')

SMOKE = (.66, .70, .76); STOVE = (.60, .62, .66); STEAM = (.78, .83, .89); FUNNEL = (.40, .40, .43); RED = (1., .2, .12)


def site(kind, what, fx_, x, y, w, h, ms, **kw): return dict(kind=kind, what=what, fx=fx_, x=x, y=y, w=w, h=h, ms=ms, kw=kw)


SITES = [
    # 7 the old hamlet on the north beach: chimneys; a truck idling on the coast road
    site('hamlet', 'hamlet chimney smoke', 'smoke', 146, 601, 44, 70, 150, color=SMOKE, src=(.4, .9), lean=.25),
    site('hamlet', 'hamlet chimney smoke', 'smoke', 191, 752, 44, 70, 150, color=SMOKE, src=(.4, .9), lean=.25, n=3),
    site('road', 'a truck idling on the coast road', 'exhaust', 276, 873, 30, 34, 100, color=(.72, .74, .78), lean=.14),
    # 6 the fish camp on the ice: stove smoke, steam off the fishing holes
    site('fishcamp', 'fish camp stove smoke', 'smoke', 322, 1229, 40, 60, 150, color=STOVE, src=(.4, .9), lean=.25, n=3, r1=.17),
    site('fishcamp', 'fish camp stove smoke', 'smoke', 350, 1259, 40, 60, 150, color=STOVE, src=(.4, .9), lean=.25, n=3, r1=.17),
    site('fishcamp', 'steam off the fishing holes', 'steam', 343, 1304, 30, 40, 125, color=STEAM, src=(.5, .85), r1=.18, lean=.21),
    # 3 the fuel depot on the north point: the tank roof's warning lamp
    site('depot', 'the fuel depot\'s warning lamp', 'beacon', 380, 1742, 16, 16, 250, color=RED, on=2, halo=.5, core=1.8),
    # 3-4 the fish quay, the cannery, the town: trawlers idling, the cannery's steam, chimney smoke up the slope, gulls
    site('cannery', 'the cannery\'s steam', 'steam', 234, 1987, 44, 70, 125, color=STEAM, src=(.4, .9), lean=.25),
    site('fishquay', 'a trawler idling', 'exhaust', 320, 2005, 30, 34, 100, color=(.62, .64, .68), lean=.14),
    site('fishquay', 'a trawler idling', 'exhaust', 317, 2097, 30, 34, 100, color=(.62, .64, .68), lean=.14),
    site('fishquay', 'gulls over the fish quay', 'gulls', 300, 2060, 70, 70, 150, n=5, seed=71),
    site('town', 'town chimney smoke', 'smoke', 98, 2165, 34, 56, 150, color=SMOKE, src=(.4, .9), lean=.25, n=3),
    site('town', 'town chimney smoke', 'smoke', 136, 2254, 34, 56, 150, color=SMOKE, src=(.4, .9), lean=.25),
    site('town', 'town chimney smoke', 'smoke', 57, 2322, 34, 56, 150, color=SMOKE, src=(.4, .9), lean=.25, n=3),
    site('town', 'town chimney smoke', 'smoke', 155, 2401, 34, 56, 150, color=SMOKE, src=(.4, .9), lean=.25),
    site('town', 'town chimney smoke', 'smoke', 94, 2475, 34, 56, 150, color=SMOKE, src=(.4, .9), lean=.25, n=3),
    # 3 the cargo quay: the gantry cranes' red lamps
    site('cargo', 'crane top lamp', 'beacon', 300, 2322, 14, 14, 250, color=RED, on=2, halo=.45, core=1.6),
    site('cargo', 'crane top lamp', 'beacon', 300, 2406, 14, 14, 250, color=RED, on=2, halo=.45, core=1.6),
    site('cargo', 'crane top lamp', 'beacon', 296, 2486, 14, 14, 250, color=RED, on=2, halo=.45, core=1.6),
    # 5 the icebreaker in the channel: funnel smoke, brash ice moving past it
    site('icebreaker', 'the icebreaker\'s funnel', 'smoke', 675, 2067, 50, 84, 125, color=FUNNEL, src=(.4, .9), lean=.26, r1=.22),
    site('icebreaker', 'brash ice moving in the channel', 'current', 672, 2150, 30, 80, 200, ang=90, n=7, seed=72, color=(.78, .84, .92), alpha=.75, length=.07),
    site('channel', 'brash ice moving in the channel', 'current', 652, 1350, 36, 110, 200, ang=91, n=8, seed=73, color=(.78, .84, .92), alpha=.75, length=.06),
    site('channel', 'brash ice moving in the channel', 'current', 668, 3250, 36, 110, 200, ang=91, n=8, seed=74, color=(.78, .84, .92), alpha=.75, length=.06),
    # 2 the south headland: the radar post's blink, the lighthouse's beam
    site('headland', 'the radar post\'s lamp', 'beacon', 330, 2952, 14, 14, 250, color=RED, on=1, halo=.45, core=1.6),
    site('headland', 'the lighthouse\'s turning beam', 'sweep', 460, 3007, 90, 90, 375),
]


def build():
    tile = fx.load_drawn(OUT + 'mid.png', 'frost')
    return fx.cap_luminance(fx.render(tile, SITES))      # (under WorldBackdropTest's atlas brightness ceiling as drawn)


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
