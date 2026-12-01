"""Storm's ALIVE pass builder (StormAlive.cs reads what this writes): for a layout, from its story (story.md's placement table, the data
below) and its finished tile:
  * SPOTS  each plume at its SOURCE pixel on a painted prop (the prop's site texel + the source's measured offset on the prop drawing), each
           rain shaft / scud / aurora at its story place: Codex's 8-frame loop (loops_storm.py) keyed out, cut, scaled to its drawn size,
           its pixels muted toward the deck and darkened by the layout's drawn grade (the overlays are drawn ungraded over a graded ground),
           pivoted on the source; its drift (alpha centroid - source) recorded, which StormAliveTest holds to the planet's one wind;
  * NESTS  a lit cut of the finished tile over each painted lightning canyon (re-centred on the canyon's violet pixels): the canyon's
           violet-white light spread over the cloud round it in hard steps, alpha in four steps, graded like the tile;
  * CIRCLES, PROPS, SITES, ZONES  the creature haunts, the vortex and cell, the launch strips and the landmarks' works, as data.
Writes Backdrop3/v<n>/alive.json (data) and life.png + life.json (BackdropAtlas), and a check of every keep-out against the painted sites.
    python3 alive_storm.py <v> [--dry]      (STORM_WORK: Codex's loops in <work>/loops; --dry: report and preview only)"""
import os, sys, json, math, numpy as np
from PIL import Image
from scipy import ndimage as nd
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sites
RES = sites.RES
WORK = os.environ.get('STORM_WORK', '/tmp/storm_paint')
S = 1080 * .98 / 896
W, H = 896, 4096
LIFT = .6                      # StormTuning.VariantBrightness for v1..v4 on the mid tile (BackdropGrade: a darkening curve)

def drawn(rgb, k=LIFT):
    v = rgb.max(-1); nv = 1 - np.power(np.clip(1 - v, 0, 1), k)
    return rgb * (nv / np.maximum(v, 1e-4))[..., None]

# where each plume leaves its painted prop: offset (texels) from the prop's site texel, measured on the prop drawings (the same drawing in
# every layout: only its livery changes)
SOURCE = {('refinery', 'flare'): (3, -57), ('rods', 'vent'): (1, -48), ('wreck', 'fire'): (29, 8), ('tug', 'stern'): (-3, -46),
          ('skimmer', 'intake'): (-47, 28), ('gunship', 'rotor'): (62, -18)}
# loop -> drawn scale of Codex's cell (its art pixels are 2 x 2: .5 = one art pixel a screen px), frame time ms
LOOP = {'smoke': (.65, 120), 'smolder': (.55, 160), 'steam': (.5, 110), 'exhaust': (.6, 110), 'vapour': (.5, 130),
        'rain': (.85, 110), 'scud': (.75, 150), 'aurora': (.9, 220)}
# per loop: (chroma kept, value, alpha) -- the drawn deck is dim (VariantBrightness .6): a white puff over it reads as a hole, so the pale
# loops are pulled down to the deck's brightest tops; the rain veil is a thin veil (its streaks carry it)
LOOK = {'smoke': (.55, .92, 1.), 'smolder': (.55, .92, .9), 'steam': (.5, .68, .8), 'exhaust': (.5, 2.0, 1.), 'vapour': (.6, 1.0, .9),
        'rain': (.45, .8, .5), 'scud': (.5, .7, .7), 'aurora': (.8, .92, 1.)}
PLUMES = ('smoke', 'smolder', 'steam', 'exhaust', 'vapour')

# the stories (story.md): spots (loop, on prop+source | at a texel), nests, circles, props, sites, zones
STORY = {
 1: dict(spots=[('smoke', ('refinery', 'flare')), ('exhaust', ('tug', 'stern')), ('vapour', ('skimmer', 'intake')),
                ('smolder', ('gunship', 'rotor')), ('rain', (788, 2847))],
         nests=[(767, 866, 60), (880, 1365, 40), (736, 2024, 55), (582, 2522, 60)],
         circles=[('rays', 1, 760, 2660, 38, 30, 28, 3), ('jelly', 2, 228, 700, 30, 22, 40, 4)],
         props=[('vortex', 210, 3560), ('cell', 326, 174)],
         sites=[('refinerybay', 180, 3260), ('rodsilo', 700, 3450), ('airshipdock', 330, 880)],
         zones=[(440, 3160, 330), (540, 640, 300)]),
 2: dict(spots=[('steam', ('rods', 'vent')), ('smolder', ('wreck', 'fire')), ('exhaust', ('tug', 'stern')),
                ('rain', (277, 1379)), ('rain', (500, 2620))],
         nests=[(112, 2916, 60), (257, 1657, 60), (613, 3149, 55), (697, 1398, 55), (355, 4025, 55)],
         circles=[('rays', 2, 729, 3000, 42, 30, 30, 3)],
         props=[('vortex', 150, 3974), ('cell', 112, 2916)],
         sites=[('rodsilo', 330, 2120), ('refinerybay', 730, 1670)],
         zones=[(570, 1890, 320)]),
 3: dict(spots=[('smoke', ('refinery', 'flare')), ('exhaust', ('tug', 'stern')), ('smolder', ('wreck', 'fire')),
                ('aurora', (450, 1650)), ('aurora', (450, 3850))],
         nests=[(888, 2026, 60), (146, 2669, 60), (872, 340, 55), (343, 924, 55)],
         circles=[('jelly', 5, 803, 780, 34, 22, 44, 4)],
         props=[('vortex', 722, 1475)],
         sites=[('refinerybay', 250, 2470), ('airshipdock', 180, 860)],
         zones=[(458, 2250, 320)]),
 4: dict(spots=[('smoke', ('refinery', 'flare')), ('vapour', ('skimmer', 'intake')), ('exhaust', ('tug', 'stern')),
                ('rain', (163, 586)), ('rain', (595, 2021)), ('rain', (476, 3518)),
                ('scud', (724, 726)), ('scud', (57, 1181)), ('scud', (788, 2517))],
         nests=[(802, 214, 55), (787, 2448, 55), (258, 3551, 55)],
         circles=[('rays', 3, 600, 2330, 42, 30, 26, 3)],
         props=[('vortex', 799, 3754)],
         sites=[('refinerybay', 200, 1450), ('skyhookcradle', 640, 1560)],
         zones=[(416, 1323, 320), (142, 1925, 280)]),
}

def key_green(a):
    """Codex's flat chroma-green background -> straight alpha: each pixel unmixed from the key (c = a f + (1 - a) green), so a translucent
    veil painted over the green loses the green it was blended with; what green is left is despilled"""
    c = a[..., :3].astype(float) / 255
    e = c[..., 1] - np.maximum(c[..., 0], c[..., 2])
    alpha = np.clip(1 - (e - .02) / .75, 0, 1)
    alpha = np.where(e > .55, 0, alpha)
    K = np.array([0., 1., 0.])
    f = (c - (1 - alpha[..., None]) * K) / np.maximum(alpha[..., None], 1e-3)
    f = np.clip(f, 0, 1)
    f[..., 1] = np.minimum(f[..., 1], np.maximum(f[..., 0], f[..., 2]) + .03)
    alpha = np.where(alpha < .08, 0, alpha)
    return f, alpha

def key_black(a):
    rgb = a[..., :3].astype(float) / 255
    alpha = np.clip(rgb.max(-1) * 1.6, 0, 1)
    return np.where(alpha[..., None] > 1e-3, np.clip(rgb / np.maximum(alpha[..., None], 1e-3), 0, 1), 0), alpha

def frames_of(name):
    sheet = np.asarray(Image.open(f'{WORK}/loops/{name}.png').convert('RGBA'))
    hh, ww = sheet.shape[:2]
    cols, rows = (2, 4) if name == 'aurora' else (4, 2)
    cw, ch = ww // cols, hh // rows
    out = []
    for r in range(rows):
        for c in range(cols):
            cell = sheet[r * ch:(r + 1) * ch, c * cw:(c + 1) * cw]
            rgb, al = key_black(cell) if name == 'aurora' else key_green(cell)
            m = 6; al[:m] = 0; al[-m:] = 0; al[:, :m] = 0; al[:, -m:] = 0   # (nothing may touch a cell's border)
            out.append((rgb, al))
    return out

def mute(rgb, chroma=.6, value=.9):
    lum = (rgb * [.2126, .7152, .0722]).sum(-1, keepdims=True)
    return np.clip((lum + (rgb - lum) * chroma) * value, 0, 1)

def scaled(fr, k):
    """box-downscale each frame by k (the art pixel grain to the screen's), alpha stepped to 4 levels: crisp"""
    out = []
    for rgb, al in fr:
        h, w = al.shape; nh, nw = max(2, round(h * k)), max(2, round(w * k))
        pre = np.concatenate([rgb * al[..., None], al[..., None]], -1)
        im = np.stack([np.asarray(Image.fromarray((pre[..., c] * 255).astype(np.uint8)).resize((nw, nh), Image.BOX)).astype(float) / 255 for c in range(4)], -1)
        a = im[..., 3]; rgb2 = np.where(a[..., None] > 1e-3, im[..., :3] / np.maximum(a[..., None], 1e-3), 0)
        a = np.round(np.clip(a, 0, 1) * 4) / 4
        out.append((np.clip(rgb2, 0, 1), a))
    return out

def source_of(fr):
    """the plume's source: of the pixels that are solid in every frame's union, the one furthest UP-WIND (min x + .8 y)"""
    u = np.max([al for _, al in fr], 0)
    ys, xs = np.nonzero(u > .5)
    i = np.argmin(xs + .8 * ys)
    return float(xs[i]), float(ys[i])

def loop_frames(name, cache={}):
    if name not in cache:
        k, ms = LOOP[name]
        fr = scaled(frames_of(name), k)
        ch, va, al_k = LOOK[name]
        fr = [(mute(rgb, ch, va), np.round(al * al_k * 4) / 4) for rgb, al in fr]
        cache[name] = (fr, ms)
    return cache[name]

def crop_common(fr, pad=1):
    u = np.max([al for _, al in fr], 0)
    ys, xs = np.nonzero(u > 0)
    y0, y1, x0, x1 = max(0, ys.min() - pad), ys.max() + 1 + pad, max(0, xs.min() - pad), xs.max() + 1 + pad
    return [(rgb[y0:y1, x0:x1], al[y0:y1, x0:x1]) for rgb, al in fr], x0, y0

def nest_sprite(tile, x, y, r):
    """the lit cut of the canyon at (x, y): the violet-lit pixels and the cloud round them brightened toward violet-white in hard steps"""
    R = int(r * 1.6)
    ys = (int(y) - R + np.arange(2 * R)) % H; xs = (int(x) - R + np.arange(2 * R)) % W
    c = tile[np.ix_(ys, xs)]
    v = c.max(-1); violet = np.clip((c[..., 2] - c[..., 1]) * 6, 0, 1) * np.clip(v * 2.2, 0, 1)
    yy, xx = np.mgrid[0:2 * R, 0:2 * R]; d = np.hypot(yy - R + .5, xx - R + .5) / R
    glow = nd.gaussian_filter(violet, 3) * 2.2 + np.clip(1 - d, 0, 1) ** 1.5 * .35
    glow = np.clip(glow, 0, 1) * np.clip((1 - d) * 3, 0, 1)
    glow = np.round(glow * 4) / 4                                   # four hard steps
    lav = np.array([.80, .80, .97])
    lit = np.clip(c + (lav - c) * (glow[..., None] * .55) + glow[..., None] * .06, 0, 1)
    lit = drawn(lit)
    return lit, glow

def site_of(v, kind):
    return [o for o in sites.inst(v) if o['kind'] == kind][0]['site_texel']

def build(v, dry=False):
    st = STORY[v]
    tile = np.asarray(Image.open(RES + f'v{v}/mid.png').convert('RGB')).astype(float) / 255
    boxes = json.load(open(RES + f'v{v}/overlays.json'))['boxes']
    sprites, data = [], dict(spots=[], nests=[], circles=[], props=[], sites=[], zones=[])
    cells = []                                                      # (name, rgba uint8, pivot px py)
    for i, (loop, at) in enumerate(st['spots']):
        fr, ms = loop_frames(loop)
        fr, cx0, cy0 = crop_common(fr)
        h, w = fr[0][1].shape
        if loop in PLUMES:
            prop, src = at; sx, sy = site_of(v, prop); ox, oy = SOURCE[(prop, src)]
            tx, ty = (sx + ox) % W, (sy + oy) % H
            px, py = source_of(fr)
        else:
            tx, ty = at; px, py = w / 2, h / 2
        u = np.max([al for _, al in fr], 0); ys, xs = np.nonzero(u > .25)
        mx, my = float((xs * u[ys, xs]).sum() / u[ys, xs].sum()), float((ys * u[ys, xs]).sum() / u[ys, xs].sum())
        kx, ky = (tx + (mx - px) / S) % W, (ty + (my - py) / S) % H
        rr = .5 * math.hypot(xs.max() - xs.min(), ys.max() - ys.min()) / S
        for f, (rgb, al) in enumerate(fr):
            img = np.concatenate([drawn(rgb), al[..., None]], -1)
            cells.append((f'sp{i}_{f:02d}', (img * 255).round().astype(np.uint8), px / w, 1 - py / h))
        data['spots'].append(dict(i=i, kind=loop, x=round(tx, 1), y=round(ty, 1), kx=round(kx, 1), ky=round(ky, 1), r=round(rr * (.8 if loop in PLUMES else 1.0), 1),
                                  dx=round(mx - px, 1), dy=round(my - py, 1), w=int(w), h=int(h), ms=ms))
    for i, (x, y, r) in enumerate(st['nests']):
        # re-centre on the finished tile's violet pixels near the story's canyon
        R = int(r * 1.4); ys = (int(y) - R + np.arange(2 * R)) % H; xs = (int(x) - R + np.arange(2 * R)) % W
        c = tile[np.ix_(ys, xs)]; vio = np.clip(c[..., 2] - c[..., 1], 0, 1) * c.max(-1)
        if vio.sum() > 0:
            yy, xx = np.mgrid[0:2 * R, 0:2 * R]
            x = (x - R + (xx * vio).sum() / vio.sum()) % W; y = (y - R + (yy * vio).sum() / vio.sum()) % H
        lit, glow = nest_sprite(tile, x, y, r)
        img = np.concatenate([lit, glow[..., None]], -1)
        cells.append((f'nest{i}', (img * 255).round().astype(np.uint8), .5, .5))
        data['nests'].append(dict(i=i, x=round(float(x), 1), y=round(float(y), 1), r=float(r), w=int(glow.shape[1] * S), h=int(glow.shape[0] * S)))
    for kind, var, x, y, r, w, period, n in st['circles']:
        data['circles'].append(dict(kind=kind, variant=var, x=x, y=y, r=r, w=w, period=period, n=n))
    data['props'] = [dict(kind=k, x=x, y=y) for k, x, y in st['props']]
    data['sites'] = [dict(kind=k, x=x, y=y) for k, x, y in st['sites']]
    data['zones'] = [dict(x=x, y=y, r=r) for x, y, r in st['zones']]
    # nest sprites are drawn at screen px too: scale the texel cut by S (nearest: crisp)
    out = []
    for name, im, ppx, ppy in cells:
        if name.startswith('nest'):
            h, w = im.shape[:2]; im = np.asarray(Image.fromarray(im).resize((round(w * S), round(h * S)), Image.NEAREST))
        out.append((name, im, ppx, ppy))
    check(v, data, boxes)
    if dry: return data, out
    pack(v, out)
    json.dump(data, open(RES + f'v{v}/alive.json', 'w'), indent=1)
    print('wrote', RES + f'v{v}/alive.json', len(data['spots']), 'spots', len(data['nests']), 'nests')
    return data, out

def pack(v, cells, sheet_w=1024):
    """shelf-pack the cells into life.png + life.json (BackdropAtlas manifest; pivots px / py, 0..1 from the bottom-left)"""
    cells = sorted(cells, key=lambda c: -c[1].shape[0])
    x = y = rowh = 0; rects = []
    for name, im, px, py in cells:
        h, w = im.shape[:2]
        if x + w + 1 > sheet_w: x = 0; y += rowh + 1; rowh = 0
        rects.append((name, x, y, w, h, px, py, im)); x += w + 1; rowh = max(rowh, h)
    hh = (y + rowh + 3) // 4 * 4
    sheet = np.zeros((hh, sheet_w, 4), np.uint8)
    man = []
    for name, x, y, w, h, px, py, im in rects:
        sheet[y:y + h, x:x + w] = im
        e = dict(n=name, x=x, y=hh - y - h, w=w, h=h)     # BackdropAtlas rects: y from the bottom
        e['px'] = round(px, 4) if abs(px - .5) > 1e-3 else .5
        e['py'] = round(py, 4) if abs(py - .5) > 1e-3 else .5
        if e['px'] == 0: e['px'] = .0001
        if e['py'] == 0: e['py'] = .0001
        man.append(e)
    Image.fromarray(sheet).save(RES + f'v{v}/life.png')
    json.dump(dict(sheetW=sheet_w, sheetH=hh, sprites=man), open(RES + f'v{v}/life.json', 'w'))
    print('life atlas', sheet_w, 'x', hh, len(man), 'cells')

def wrapd(a, b, p): d = abs(a - b) % p; return min(d, p - d)

def check(v, d, boxes):
    """every keep-out against the painted sites' windows and against each other (the placement map's numbers)"""
    def to_box(x, y, r, b):
        cx, cy = b['x0'] + b['w'] / 2, b['y0'] + b['h'] / 2
        dx = max(0, wrapd(x, cx, W) - b['w'] / 2); dy = max(0, wrapd(y, cy, H) - b['h'] / 2)
        return math.hypot(dx, dy) - r
    bad = 0
    things = [('circle', c['x'], c['y'], c['r'] + c['w'] / 2) for c in d['circles']]
    things += [('site ' + s['kind'], s['x'], s['y'], 62) for s in d['sites']]
    things += [('prop ' + p['kind'], p['x'], p['y'], 175 if p['kind'] == 'vortex' else 60) for p in d['props']]
    things += [('spot ' + s['kind'], s['kx'], s['ky'], s['r']) for s in d['spots'] if s['kind'] in ('rain', 'scud')]
    for name, x, y, r in things:
        for b in boxes:
            g = to_box(x, y, r, b)
            if g < 0 and not name.startswith('spot'): print(f'  v{v} CONFLICT {name} ({x},{y}) r{r:.0f} meets painted {b["site"]} by {-g:.0f}'); bad += 1
    for i in range(len(things)):
        for j in range(i + 1, len(things)):
            a, b = things[i], things[j]
            if 'cell' in a[0] or 'cell' in b[0]: continue
            g = math.hypot(wrapd(a[1], b[1], W), wrapd(a[2], b[2], H)) - a[3] - b[3]
            if g < 0: print(f'  v{v} CONFLICT {a[0]} and {b[0]} overlap by {-g:.0f}'); bad += 1
    print(f'v{v}: {bad} placement conflicts')
    return bad

if __name__ == '__main__':
    build(int(sys.argv[1]), '--dry' in sys.argv)
