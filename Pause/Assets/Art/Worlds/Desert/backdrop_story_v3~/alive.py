"""Desert v3 "Salt Flat" (the Dry Lake): the ALIVE pass (DesertAlive.cs), written next to the tile (Resources/Worlds/Desert/Backdrop3/v3):
alive.json (the format of Desert v2's alive.py: spots, circles, sites; no props -- the wild basin has no people) and life.png / .json: the
layout's bird strip, vulture_00..07 by DesertAlive's name, drawn here as a small grey WADER (an avocet-like shorebird from above: pale grey
back, white belly, black wingtips, a long neck and bill forward) -- the flock wheeling low over the brine pool, the only water.
Every place is the story's (story.md placement table); nothing random.   python3 alive.py"""
import os, sys, json, math, numpy as np
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__))
D = os.path.normpath(HERE + '/../../../Backgrounds/Resources/Worlds/Desert/Backdrop3/v3')
CELL, SS = 64, 8
BP = (470, 2380)
SPOTS = [
    # heat shimmer over the salt crust (the hottest, flattest, palest ground), north and south of the pool
    dict(loop='heat_shimmer', x=452, y=1500, w=170, alpha=.7, r=64),
    dict(loop='heat_shimmer', x=452, y=2950, w=170, alpha=.7, r=64),
    # the brine: glints on the last water, the pool and its north puddle
    dict(loop='mirage_glint', x=BP[0] + 4, y=BP[1] - 30, w=40, alpha=.8, r=24),
    dict(loop='mirage_glint', x=BP[0] - 6, y=BP[1] + 70, w=34, alpha=.7, r=22),
    dict(loop='mirage_glint', x=BP[0] + 58, y=BP[1] - 170, w=26, alpha=.6, r=18),
    # sand streamers off the lunette crests (the dunes the west wind built on the east shore)
    dict(loop='sandplume', x=792, y=1200, w=90, alpha=.65, r=38),
    dict(loop='sandplume', x=790, y=3000, w=90, alpha=.65, r=38),
]
# the waders: a small flock wheeling low over the pool's east shore (the life spot on the plan), lifting and settling
CIRCLES = [dict(x=BP[0] + 50, y=BP[1] - 110, r=46, w=13, period=13, n=5),
           dict(x=BP[0] - 20, y=BP[1] + 120, r=34, w=12, period=11, n=3)]
SITES = [('glass_pad', 450, 520, "a pad on the hard clay at the playa's north end, by the racetrack islet: never on the crust (it breaks)"),
         ('crawler_bay', 550, 3460, "a crawler bay on the east clay flat between the crust and the lunettes' sand margin"),
         ('mirrorsilo', 122, 2600, "a mirror silo on the playa's west clay between the two southern fans, west of the tyre ruts, in full sun (one dock at a time: "
                                   "a pass apart from the crawler bay, not 140 rows behind it)")]
SITE_HALF = (48, 40)

def wader(f):
    """one frame, facing UP: a glide (f 0..4, the wingtips flexing), then one quick beat (5..7)"""
    S = CELL * SS; im = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im); c = S / 2
    beat = [0, 0, 0, 0, 0, .6, 1, .5][f]; flex = math.sin(f / 5 * 2 * math.pi) * .03 if f < 5 else 0
    span = (.40 - .14 * beat) * S; sweep = (.05 + .07 * beat) * S
    grey, dark, white = (150, 152, 150, 255), (34, 32, 32, 255), (226, 224, 216, 255)
    for s in (-1, 1):
        tip = (c + s * span, c + sweep - flex * S)
        lead = [(c + s * .03 * S, c - .05 * S), (c + s * span * .6, c - .03 * S + sweep * .5), (tip[0], tip[1] - .015 * S)]
        trail = [(tip[0], tip[1] + .02 * S), (c + s * span * .6, c + .07 * S + sweep * .6), (c + s * .04 * S, c + .06 * S)]
        d.polygon(lead + trail, fill=grey)
        d.polygon([(c + s * span * .62, c - .03 * S + sweep * .55), tip, (tip[0], tip[1] + .02 * S), (c + s * span * .66, c + .05 * S + sweep * .6)], fill=dark)   # black tips
    d.ellipse([c - .035 * S, c - .09 * S, c + .035 * S, c + .1 * S], fill=white, outline=dark, width=int(.008 * S))     # body
    d.line([(c, c - .09 * S), (c, c - .19 * S)], fill=white, width=int(.022 * S))                                     # neck
    d.line([(c, c - .19 * S), (c + .01 * S, c - .26 * S)], fill=dark, width=int(.008 * S))                            # bill
    d.polygon([(c - .025 * S, c + .09 * S), (c + .025 * S, c + .09 * S), (c, c + .15 * S)], fill=grey)                  # tail
    return im.resize((CELL, CELL), Image.LANCZOS)

def life():
    SW, SH = 8 * CELL, CELL
    sheet = Image.new('RGBA', (SW, SH), (0, 0, 0, 0)); sprites = []
    for f in range(8):
        sheet.alpha_composite(wader(f), (f * CELL, 0)); sprites.append(dict(n='vulture_%02d' % f, x=f * CELL, y=0, w=CELL, h=CELL))
    sys.path.insert(0, HERE + '/../../src~/story_sketch')
    from desert_finish import guard
    arr = np.asarray(sheet).astype(float) / 255; arr[..., :3] = guard(arr[..., :3])
    Image.fromarray((arr * 255).round().astype(np.uint8), 'RGBA').save(D + '/life.png', optimize=True)
    json.dump(dict(sprites=sprites, sheetW=SW, sheetH=SH), open(D + '/life.json', 'w'), indent=1)

def data():
    M = [l.rstrip('\n') for l in open(D + '/mask.txt')]
    for k, x, y, _ in SITES:
        hx, hy = SITE_HALF
        assert all(M[r][c] != 'C' for r in range((y - hy) // 14, (y + hy) // 14 + 1) for c in range((x - hx) // 14, (x + hx) // 14 + 1)), k
        assert all(M[r][c] != 'O' for r in range((y - hy) // 14, (y + hy) // 14 + 1) for c in range((x - hx) // 14, (x + hx) // 14 + 1)), k + ' on the crust'
        assert all(abs(x - p['x']) > 110 or abs(y - p['y']) > 110 for p in SPOTS), k
    sites = [dict(kind=k, x=float(x), y=float(y)) for k, x, y, _ in SITES]
    json.dump(dict(spots=SPOTS, circles=CIRCLES, riders=[], props=[], sites=sites), open(D + '/alive.json', 'w'), indent=1)

if __name__ == '__main__':
    life(); data(); print('alive ->', D)
