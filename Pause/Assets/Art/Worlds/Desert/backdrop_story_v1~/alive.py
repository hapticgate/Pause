"""Desert v1 "Day Dunes" and v4 "Night Dunes" (the Erg Edge): the ALIVE pass (DesertAlive.cs), written next to each tile
(Resources/Worlds/Desert/Backdrop3/v1 and v4): alive.json (spots, circles, riders, props, sites -- the format of Desert v2's alive.py) and,
by day, life.png / .json (the vultures: v2's griffon, vulture_00..07). Every place is the story's (story.md placement tables); nothing random.
Night (v4): the caravan's camp fire lit and its smoke, the camels couched; the streamers still blow off the deep-erg crests in the moonlight;
the moon glints on the clay pan's crust; no vultures (they roost), no dust devils or mirage (DesertTuning.WandererGround: they need the sun).
python3 alive.py"""
import os, sys, json, importlib.util, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
RES = os.path.normpath(HERE + '/../../../Backgrounds/Resources/Worlds/Desert/Backdrop3')
sys.path.insert(0, HERE)
import data as plots
def _mod(name, path):
    spec = importlib.util.spec_from_file_location(name, path); m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m); return m
V2 = _mod('alive_v2', HERE + '/../backdrop_story_v2~/alive.py')        # (its vulture drawing; nothing of v2's data)
CELL = V2.CELL
# ---- the life of the Erg Edge (tile texels: x, y the sprite's centre, w its width, r its keep-out) ----------------------------------
DAY_SPOTS = [
    # sand streamers blowing east off the tallest crests of the deep erg (the strongest wind)
    dict(loop='sandplume', x=772, y=1000, w=96, alpha=.7, r=40),
    dict(loop='sandplume', x=760, y=2300, w=96, alpha=.7, r=40),
    dict(loop='sandplume', x=790, y=3520, w=90, alpha=.65, r=38),
    # heat shimmer over the clay pan (flat, pale, hard: it shimmers) and a mirage glint on its crust
    dict(loop='heat_shimmer', x=345, y=1446, w=150, alpha=.7, r=58),
    dict(loop='mirage_glint', x=380, y=1440, w=40, alpha=.8, r=24),
    # heat shimmer over the dark serir in full sun
    dict(loop='heat_shimmer', x=110, y=1900, w=130, alpha=.6, r=50),
]
NIGHT_SPOTS = [
    dict(loop='sandplume', x=772, y=1000, w=96, alpha=.55, r=40),
    dict(loop='sandplume', x=760, y=2300, w=96, alpha=.55, r=40),
    dict(loop='sandplume', x=790, y=3520, w=90, alpha=.5, r=38),
    # the moon on the clay pan's smooth crust: the only reflective ground
    dict(loop='mirage_glint', x=330, y=1440, w=34, alpha=.6, r=22),
    dict(loop='mirage_glint', x=392, y=1462, w=28, alpha=.5, r=20),
]
CIRCLES = [dict(x=606, y=612, r=84, w=24, period=21, n=3)]          # the vultures over the dead worm's ribs (by day only)
DAY_RIDERS = [dict(kind='camp', loop='smoke_b', dx=.02, dy=.36, w=.7, alpha=.85, tint=[.92, .9, .86])]           # the cook fire's smoke
NIGHT_RIDERS = [dict(kind='camp', loop='smoke_a', dx=.02, dy=.36, w=.75, alpha=.8, tint=[.62, .66, .78])]        # the camp fire's smoke, moonlit
# the elite LAUNCH SITES, placed by the story (never dealt): hard flat ground -- the serir and the clay pan -- never the soft dunes
SITES = [('crawler_bay', 110, 700, "a crawler bay dug into the serir's hard pebble pavement, off the cairn way"),
         ('glass_pad', 345, 1446, "a launch pad on the clay pan: the dried flood clay is the flattest ground at the erg's edge"),
         ('buriedbunker', 105, 2200, "an old bunker on the open serir, the wind keeping it bare of sand"),
         ('mirrorsilo', 110, 3600, "a mirror silo on the dark serir in full sun, far from the dunes' drifting sand")]
SITE_HALF = (48, 40)

def life(D):
    """the vultures' strip alone: one 512 x 64 sheet (v2's griffon, in the desert guard's colours)"""
    SW, SH = 8 * CELL, CELL
    sheet = Image.new('RGBA', (SW, SH), (0, 0, 0, 0)); sprites = []
    for f in range(8):
        sheet.alpha_composite(V2.vulture(f), (f * CELL, 0)); sprites.append(dict(n='vulture_%02d' % f, x=f * CELL, y=0, w=CELL, h=CELL))
    sys.path.insert(0, HERE + '/../../src~/story_sketch')
    from desert_finish import guard
    arr = np.asarray(sheet).astype(float) / 255; arr[..., :3] = guard(arr[..., :3]); arr[..., :3] = guard(arr[..., :3] * .985)
    Image.fromarray((arr * 255).round().astype(np.uint8), 'RGBA').save(D + '/life.png', optimize=True)
    json.dump(dict(sprites=sprites, sheetW=SW, sheetH=SH), open(D + '/life.json', 'w'), indent=1)

def check(D, spots, props):
    M = [l.rstrip('\n') for l in open(D + '/mask.txt')]
    for k, x, y, _ in SITES:                # every site's drawn footprint on free ground, clear of the props and the pinned loops
        hx, hy = SITE_HALF
        assert all(M[r][c] != 'C' for r in range((y - hy) // 14, (y + hy) // 14 + 1) for c in range(max(0, (x - hx) // 14), min(63, (x + hx) // 14) + 1)), k
        assert all(abs(x - p['x']) > 110 or abs(y - p['y']) > 110 for p in props), k
        assert all(abs(x - p['x']) > 110 or abs(y - p['y']) > 110 for p in spots if p['loop'] not in ('heat_shimmer', 'mirage_glint')), k
    for k, x, y in plots.PROPS:             # the people on free ground (the serir / the knoll's sand shadow)
        x0, x1, y0, y1 = plots.FOOT[k]
        assert all(M[r][c] != 'C' for r in range((y + y0) // 14, (y + y1) // 14 + 1) for c in range((x + x0) // 14, (x + x1) // 14 + 1)), k

def write(v):
    D = f'{RES}/v{v}'; night = v == 4
    spots = NIGHT_SPOTS if night else DAY_SPOTS
    props = [dict(kind=k, x=float(x), y=float(y)) for k, x, y in plots.PROPS]
    check(D, spots, props)
    sites = [dict(kind=k, x=float(x), y=float(y)) for k, x, y, _ in SITES]
    json.dump(dict(spots=spots, circles=[] if night else CIRCLES, riders=NIGHT_RIDERS if night else DAY_RIDERS, props=props, sites=sites),
              open(D + '/alive.json', 'w'), indent=1)
    if not night: life(D)
    print('alive ->', D)

if __name__ == '__main__':
    for v in (1, 4): write(v)
