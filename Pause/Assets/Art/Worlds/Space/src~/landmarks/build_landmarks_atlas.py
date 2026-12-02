#!/usr/bin/env python3
"""Bakes Space's landmark atlas, the Old Courier Lane (courier.png / courier.json; SpaceLandmarks.cs, story.md beside this file).
Source: raw/<name>.png, cut by cut_sheet.py from the Codex sheet (prompt codex_sheet.md: the approved Space props and the Frost v2 /
Forge City anchors as the style reference), plus the tiny movers drawn here by hand (husk, dust_0/1).
Every cell:
  * drawn at about the size a phone shows it (CellPerSkyPx x its width in sky px, never above the source), hard alpha;
  * PIXEL FINISH (Art/Worlds/src~/story_sketch/pixel_finish.py, ANCHORS set explicitly to the Frost v2 Port Halvard and Ember v2 Forge
    City tiles): sharpened to hard cluster edges and quantized to one limited palette (palettes/space_landmarks.png, k-means over the
    landmarks, the approved story-site props and the two anchors) with a light ordered dither, lone pixels despeckled;
  * GRADED like the story sites (value x DIM, chroma x .85, hazed 10 % toward the Space sky);
  * LAMPS placed by hand (LAMPS: the stern light, the grow-lights, the windows, the beacons): small hard clusters in amber / pale
    green / white (never red, never pink), drawn OFF (x LampOff) on the part and ON in its <name>_lamp cell; a STEADY light (a lit
    window that never changes) is baked into the part at full.
The art is drawn for the RIGHT edge, lit from the upper left; SpaceLandmarks mirrors it on the left. The comet's pivot is its nucleus.
    ANCHORS=<port_halvard_mid.png>:<forge_city_mid.png> python3 build_landmarks_atlas.py
"""
import json, os, sys
import numpy as np
from PIL import Image
from scipy import ndimage as nd
HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..', '..'))
OUT = os.path.join(ASSETS, 'Art/Backgrounds/Resources/Worlds/Space/Backdrop')
RAW = os.path.join(HERE, 'raw')
if not os.environ.get('ANCHORS'): sys.exit('set ANCHORS=<Frost v2 Port Halvard mid.png>:<Ember v2 Forge City mid.png> (explicit, absolute)')
sys.path.insert(0, os.path.join(ASSETS, 'Art/Worlds/src~/story_sketch'))
import pixel_finish as pf                                   # (reads ANCHORS at import)

CellPerSkyPx = 2.4
LampOff = .30
PAD = 6
SKY_TINT = np.array([.84, .84, .94])
GREENS = [(.12, .20, .13), (.18, .29, .17), (.26, .39, .22), (.36, .50, .29)]
AMBER, GREEN, WHITE, ICE = (1.0, .72, .30), (.62, .95, .55), (.92, .95, 1.0), (.80, .92, 1.0)

# name: drawn width (sky px; SpaceLandmarks' table), DIM (value), pivot (None: centre; else fractions of the cell, x right, y DOWN)
CELLS = {
    'tender':   dict(w=150, dim=.78),
    'ark':      dict(w=120, dim=.80),
    'prospect': dict(w=118, dim=.80),
    'relay':    dict(w=118, dim=.80),
    'comet':    dict(w=150, dim=.62, pivot='nucleus'),
    'buoy':     dict(w=16, dim=.85),
    'buoydead': dict(w=16, dim=.80),
    'skiff':    dict(w=30, dim=.82),
    'cargo_0':  dict(w=11, dim=.80), 'cargo_1': dict(w=11, dim=.80), 'cargo_2': dict(w=11, dim=.80),
    'drone':    dict(w=9, dim=.85),
}
# Lamps, by hand, in fractions of the cell (x right, y DOWN): (fx, fy, colour, size px, steady). Steady lamps are baked into the part.
LAMPS = {
    'tender':   [(.351, .085, AMBER, 4, False),                                   # the stern light on the bridge mast: blinks
                 (.380, .194, AMBER, 3, True)],                                   # a bridge window, dim and steady
    'ark':      [(.418, .406, GREEN, 4, False), (.333, .505, GREEN, 4, False), (.212, .371, GREEN, 4, False),
                 (.236, .471, GREEN, 3, False), (.394, .490, GREEN, 3, False),     # the grow-lights under the dome: breathe
                 (.773, .535, AMBER, 4, True)],                                   # the keeper's window
    'prospect': [(.328, .022, AMBER, 4, False),                                   # the claim beacon: blinks
                 (.185, .349, GREEN, 4, True)],                                   # the caretaker's window (the seedlings)
    'relay':    [(.905, .025, AMBER, 4, False),                                   # the beacon on the dish's antenna: pings
                 (.080, .872, AMBER, 3, True)],                                   # the pod's one lit port
    'comet':    [(.115, .48, ICE, 6, False), (.125, .30, ICE, 5, False), (.095, .64, ICE, 5, False)],    # the coma: breathes
    'buoy':     [(.497, .050, AMBER, 5, False)],                                  # the buoy lamp: blinks (the middle one flickers)
    'skiff':    [(.447, .328, AMBER, 4, False)],                                  # the lamp man's cabin light: steady
}
# The movers drawn by hand at cell size: 1 = dark tone, 2 = mid, 3 = light (rows top to bottom)
HAND = {
    'husk':   (dict(w=4), ['.23.', '2332', '.22.'], [(.30, .33, .26), (.52, .58, .44), (.74, .80, .64)]),
    'dust_0': (dict(w=6), ['.12..', '12321', '.221.', '..1..'], [(.20, .18, .17), (.34, .31, .28), (.50, .45, .40)]),
    'dust_1': (dict(w=6), ['..2.', '.231', '1221', '.1..'], [(.20, .18, .17), (.34, .31, .28), (.50, .45, .40)]),
}

def lum(a):
    c = np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)
    return .2126 * c[..., 0] + .7152 * c[..., 1] + .0722 * c[..., 2]

def sky_ctx():
    """the Space sky's edge bands (outer 20 % of every sky), tinted: what the landmarks are hazed toward"""
    acc = []
    for n in range(1, 5):
        a = np.asarray(Image.open(os.path.join(OUT, 'sky_0%d.png' % n)).convert('RGB').resize((224, 448), Image.BOX)).astype(float) / 255
        acc.append(np.concatenate([a[:, :45].reshape(-1, 3), a[:, -45:].reshape(-1, 3)]))
    return np.concatenate(acc).mean(0) * SKY_TINT

def load_raw(name):
    im = Image.open(os.path.join(RAW, name + '.png')).convert('RGBA')
    return im.crop(im.getchannel('A').point(lambda v: 255 if v > 127 else 0).getbbox())

def resize(im, w):
    sw, sh = im.size
    w = min(w, sw); h = max(1, round(sh * w / sw))
    if (w, h) == im.size: return im
    return im.convert('RGBa').resize((w, h), Image.LANCZOS).convert('RGBA')

def fill_clear(rgb, alpha):
    """transparent pixels take the nearest opaque colour, so sharpening / dithering never pulls the key's black into an edge"""
    idx = nd.distance_transform_edt(~alpha, return_distances=False, return_indices=True)
    return rgb[idx[0], idx[1]]

def grade(rgb, dim, ctx):
    g = rgb * dim
    grey = g.mean(-1, keepdims=True); g = grey + (g - grey) * .85
    return np.clip(g * .90 + ctx * .10 * 1.6, 0, 1)

def palette(samples):
    cfg = dict(colors=40, neutrals=(.14, .24, .36, .50, .64), warm=(), own=[], share=dict(input=.8, own=0., anchors=.2),
               med=.2, p90=.4, chroma=.08)
    pal = pf.palette('space_landmarks', samples.reshape(-1, 1, 3), cfg)
    # the story's colours k-means drops (the sites and anchors carry none): the ark's foliage under its dome, the prospect's seedlings
    return np.concatenate([pal, np.array(GREENS, np.float32)])

def nucleus(alpha):
    """the comet's head: the centroid of the densest opaque column block in the cell's left third"""
    h, w = alpha.shape
    cols = alpha[:, :max(2, w // 3)].sum(0)
    x = int(np.argmax(np.convolve(cols, np.ones(5), 'same')))
    ys = np.nonzero(alpha[:, max(0, x - 2):x + 3].any(1))[0]
    return x / w, (ys.min() + ys.max()) / 2 / h

def lamp_px(cell, lamps, on):
    """cell (h, w, 4 float); paint the lamps: ON at full, OFF at LampOff; only on the cell's own pixels"""
    out = np.zeros_like(cell) if on else cell
    h, w = cell.shape[:2]
    for fx, fy, col, size, steady in lamps:
        if steady and on: continue
        x0, y0 = int(round(fx * w - size / 2)), int(round(fy * h - size / 2))
        for y in range(max(0, y0), min(h, y0 + size)):
            for x in range(max(0, x0), min(w, x0 + size)):
                if cell[y, x, 3] < .5: continue
                k = 1.0 if (on or steady) else LampOff
                edge = (size >= 3) and (y in (y0, y0 + size - 1)) and (x in (x0, x0 + size - 1))
                c = np.array(col) * k * (.7 if edge else 1.0)
                if on: out[y, x, :3] = c; out[y, x, 3] = 0 if edge else 1
                else: out[y, x, :3] = np.maximum(out[y, x, :3], c)
    return out

def main():
    pf.check_anchors()
    ctx = sky_ctx()
    srcs = {}
    for name, c in CELLS.items():
        im = resize(load_raw(name), int(np.ceil(CellPerSkyPx * c['w'])))
        a = np.asarray(im).astype(float) / 255
        alpha = a[..., 3] > .5
        srcs[name] = (fill_clear(a[..., :3], alpha), alpha)
    # one palette for the whole set: the landmarks as graded, the approved story-site props, the anchors (pixel_finish.palette)
    sites = np.asarray(Image.open(os.path.join(OUT, 'sites.png')).convert('RGBA')).astype(float) / 255
    samp = [grade(rgb, CELLS[n]['dim'], ctx)[al] for n, (rgb, al) in srcs.items()] + [sites[..., :3][sites[..., 3] > .5]]
    pal = palette(np.concatenate(samp))
    cells = {}
    for name, (rgb, alpha) in srcs.items():
        c = CELLS[name]
        s = pf.sharpen(rgb.astype(np.float32), .45, .10)
        g = grade(s, c['dim'], ctx).astype(np.float32)
        q = pf.quantize(g, pal, .25, 1)
        cell = np.concatenate([q, alpha[..., None].astype(float)], -1)
        cell[~alpha] = 0
        lamps = LAMPS.get(name, [])
        base = lamp_px(cell.copy(), lamps, False)
        pv = (.5, .5)
        if c.get('pivot') == 'nucleus': pv = nucleus(alpha)
        cells[name] = (base, pv)
        if any(not l[4] for l in lamps): cells[name + '_lamp'] = (lamp_px(cell, lamps, True), pv)
    for name, (c, rows, cols) in HAND.items():
        h, w = len(rows), len(rows[0])
        cell = np.zeros((h, w, 4))
        for y, row in enumerate(rows):
            for x, ch in enumerate(row):
                if ch != '.': cell[y, x, :3] = cols[int(ch) - 1]; cell[y, x, 3] = 1
        cells[name] = (cell, (.5, .5))
    # shelf pack, tallest first, at the sheet width (multiple of 6: the ASTC block) that gives the fewest blocks
    order = sorted(cells, key=lambda n: (-cells[n][0].shape[0], n))
    def pack(SW):
        x = y = PAD; shelf = 0; place = {}
        for n in order:
            h, w = cells[n][0].shape[:2]
            if x + w + PAD > SW: x = PAD; y += shelf + PAD; shelf = 0
            place[n] = (x, y); x += w + PAD; shelf = max(shelf, h)
        return place, y + shelf + PAD
    widest = max(c[0].shape[1] for c in cells.values()) + 2 * PAD
    # (never taller than 1536: the importer clamps Space art at 2048, and a near-square sheet wastes less)
    SHEET_W = min(range(6 * ((widest + 5) // 6), 1543, 6),
                  key=lambda W: (pack(W)[1] > 1536, ((W + 5) // 6) * ((pack(W)[1] + 5) // 6)))
    place, H = pack(SHEET_W)
    sheet = np.zeros((H, SHEET_W, 4))
    sprites = []
    for n in sorted(cells):
        c, (px, py) = cells[n]; h, w = c.shape[:2]; x0, y0 = place[n]
        sheet[y0:y0 + h, x0:x0 + w] = c
        sprites.append(dict(n=n, x=x0, y=H - y0 - h, w=w, h=h, px=round(px, 5), py=round(1 - py, 5)))
    sheet[..., 3] = (sheet[..., 3] > .5)
    sheet[sheet[..., 3] == 0] = 0
    Image.fromarray((sheet * 255).round().astype(np.uint8), 'RGBA').save(os.path.join(OUT, 'courier.png'), optimize=True)
    json.dump(dict(pixelScale=1.0, sheetW=SHEET_W, sheetH=H, sprites=sprites), open(os.path.join(OUT, 'courier.json'), 'w'), indent=1)
    al = sheet[..., 3] > 0
    L = lum(sheet[..., :3][al])
    print('courier.png', SHEET_W, 'x', H, 'cells', len(sprites), 'palette', len(pal), 'lum mean %.3f p90 %.3f' % (L.mean(), np.percentile(L, 90)))

if __name__ == '__main__': main()
