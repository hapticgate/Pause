"""Barrel-roll frames for every player ship and skin (ShipHullArt.Roll*, AltitudeShipFx's roll).

Code-rendered, no painting: each hull's painted idle cell (column 0 of a damage row) is lifted into a
2.5D solid -- a thickness field from the silhouette's distance transform (fat fuselage, thin wing tips;
a saucer becomes a lens) -- with the painted cell as its top, a derived underside (the armour colour
shaded by the top's own panels, glows plated over) as its belly and the plating just inside the edge as
its walls. That solid is turned about the ship's long (screen-vertical) axis and drawn per pixel with a
z-buffer at the cell's own pixel size, binary alpha.

Frames: RollFrames = 12 steps of 30 degrees; frame 0 is the idle cell itself, so the sheet holds 1..11.
Turning by +theta is a roll to the LEFT (the top turns to face left); a roll to the right plays the
same frames backward (frame i -> 12 - i).

Sheet: <Key>_roll.bytes (stock) and <Key>_roll_<Skin>.bytes (each skin), indexed PNG bytes decoded at run time
like the skin sheets (a palette PNG is ~4x smaller in the build than an imported ASTC texture):
11 columns x 3 rows (damage states, top to bottom), each cell the ship's hull rect (rect w x h of
<Key>_data.json, the same window the hull sprites are cut with), padded to a multiple of 4.

    python3 src~/roll_frames.py NeonComet        # one ship
    python3 src~/roll_frames.py --all            # every ship folder
"""

import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

L = np.array([-0.45, 0.35, 1.0]); L /= np.linalg.norm(L)


def rgb2hsv(c):
    c = c.astype(np.float32) / 255.
    mx = c.max(-1); mn = c.min(-1); d = mx - mn
    return mx, np.where(mx > 0, d / np.maximum(mx, 1e-6), 0)


def belly_colours(cell, alpha):
    rgb = cell[..., :3].astype(np.float32)
    lum = rgb @ np.array([.299, .587, .114])
    v, s = rgb2hsv(cell[..., :3])
    # the armour colour: the commonest hue among mid-bright, saturated pixels
    import colorsys
    m = alpha & (v > .25) & (v < .9)
    px = rgb[m] / 255.
    hs = np.array([colorsys.rgb_to_hsv(*p) for p in px[::3]])
    # by AREA: the plating is what covers the most hull (a neutral bone/grey armour counts as its own bin)
    neutral = hs[:, 1] < .22
    hist, edges = np.histogram(hs[~neutral, 0], 18, (0, 1))
    b = np.argmax(hist)
    sel = ~neutral & (hs[:, 0] >= edges[b]) & (hs[:, 0] < edges[b + 1])
    if neutral.sum() > sel.sum():
        sel = neutral
    base = (px[::3][sel].mean(0) * 255.) if sel.any() else rgb[m].mean(0)
    ml = max(float(np.median(lum[alpha])), 1.)
    # underside: the armour hue, shaded by the top's own luminance (keeps every panel and seam)
    t = np.clip(lum / ml, 0, 2.2) ** .55
    mono = base[None, None, :] * t[..., None] * .78
    # a third of the top's own colour survives underneath (darker): the accents read as the same ship
    v_, s_ = rgb2hsv(cell[..., :3])
    glow = (s_ > .5) & (v_ > .7)
    keep = np.where(glow[..., None], .12, .38)
    out = mono * (1 - keep) + rgb * .62 * keep
    # panel seams from the top drawing, a touch darker
    gx = ndi.sobel(lum, 1); gy = ndi.sobel(lum, 0)
    out[np.hypot(gx, gy) > 300] *= .7
    # dark rim like the top art's edge shading
    rim = alpha & ~ndi.binary_erosion(alpha)
    out[rim] *= .45
    return np.clip(out, 0, 255)


def solid(cell, thick=.15, belly=.7):
    alpha = cell[..., 3] > 127
    d = ndi.distance_transform_edt(alpha)
    d = ndi.gaussian_filter(d, 1.5) * alpha
    xs = np.where(alpha.any(0))[0]
    width = xs.max() - xs.min() + 1
    hmax = thick * width
    h = hmax * (d / max(d.max(), 1e-6)) ** .5
    h = np.where(alpha, np.maximum(h, 1.0), 0)
    top = h
    bot = -np.maximum(h * belly, 1.0) * alpha
    return alpha, top, bot


def render(cell, theta, alpha, top, bot, bellyc, sub=2, zstep=.5):
    H, W = alpha.shape
    rgb = cell[..., :3].astype(np.float32)
    ys, xs = np.nonzero(alpha)
    cx = W / 2.0
    # normals: top surface tilts with dh/dx; walls point outward
    dhx = np.gradient(top, axis=1)
    gx_wall = -np.gradient(ndi.distance_transform_edt(alpha), axis=1)
    c, s = np.cos(theta), np.sin(theta)

    pts_x, pts_y, pts_z, pts_k = [], [], [], []
    for dx in np.arange(sub) / sub:
        zt = top[ys, xs]; zb = bot[ys, xs]
        n = np.ceil((zt - zb) / zstep).astype(int) + 1
        rep = np.repeat(np.arange(len(ys)), n)
        off = np.arange(rep.size) - np.repeat(np.cumsum(n) - n, n)
        z = zb[rep] + off * zstep
        z = np.minimum(z, zt[rep])
        kind = np.where(off == n[rep] - 1, 0, np.where(off == 0, 2, 1))  # 0 top 1 wall 2 belly
        pts_x.append(xs[rep] + dx); pts_y.append(ys[rep]); pts_z.append(z); pts_k.append(kind)
    X = np.concatenate(pts_x); Y = np.concatenate(pts_y); Z = np.concatenate(pts_z); K = np.concatenate(pts_k)
    IX = X.astype(int)
    xr = (X + .5 / sub - cx)
    sx = xr * c - Z * s + cx
    depth = xr * s + Z * c
    ox = np.floor(sx).astype(int)
    ok = (ox >= 0) & (ox < W)
    idx = Y * W + ox
    order = np.lexsort((depth, idx))
    idx_s = idx[order]
    last = np.r_[idx_s[1:] != idx_s[:-1], True]
    win = order[last & ok[order]]

    out = np.zeros((H, W, 4), np.float32)
    k = K[win]; yy = Y[win]; xx = IX[win]
    col = np.where((k == 2)[:, None], bellyc[yy, xx], rgb[yy, xx])
    # normals before rotation
    nt = np.stack([-dhx[yy, xx] * .8, np.zeros_like(yy, float), np.ones_like(yy, float)], 1)
    nb = nt * np.array([1, 1, -1])
    gw = gx_wall[yy, xx]
    nw = np.stack([np.where(gw == 0, np.sign(xx - cx + .01), np.sign(gw)), np.zeros_like(gw), np.zeros_like(gw)], 1).astype(float)
    nrm = np.where((k == 0)[:, None], nt, np.where((k == 2)[:, None], nb, nw))
    nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
    rot = np.stack([nrm[:, 0] * c - nrm[:, 2] * s, nrm[:, 1], nrm[:, 0] * s + nrm[:, 2] * c], 1)
    lit = np.clip(rot @ L, 0, 1)
    ref = np.clip(nt / np.linalg.norm(nt, axis=1, keepdims=True) @ L, .2, 1)
    shade = np.where(k == 0, np.clip(.35 + .65 * lit / ref, .3, 1.15),
                     np.where(k == 2, .5 + .65 * lit, .5 + .5 * lit))
    # the wall: the plating just inside the edge (not the black rim line), mixed with the belly tone
    inner = ndi.binary_erosion(alpha, iterations=2)
    _, (iy, ix) = ndi.distance_transform_edt(~inner, return_indices=True)
    wallc = rgb[iy[yy, xx], ix[yy, xx]] * .5 + bellyc[yy, xx] * .45
    col = np.where((k == 1)[:, None], wallc, col) * shade[:, None]
    out[yy, ox[win], :3] = np.clip(col, 0, 255)
    out[yy, ox[win], 3] = 255
    return out.astype(np.uint8)


def frames(cell, n=12, **kw):
    alpha, top, bot = solid(cell, **kw)
    bellyc = belly_colours(cell, alpha)
    res = []
    for i in range(n):
        th = 2 * np.pi * i / n
        res.append(cell.copy() if i == 0 else render(cell, th, alpha, top, bot, bellyc))
    return res



FRAMES = 12
COLS = FRAMES - 1
STATES = 3
CELL = 256

import os, json, uuid, io

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)   # ShipArt/


def roll_sheet(sheet, rect):
    """sheet: the hull flipbook (H, W, 4) uint8. Returns the roll sheet (uint8 RGBA) and the clipped-pixel count."""
    x0, w, h = rect['x'], rect['w'], rect['h']
    y0 = CELL - (rect['y'] + h)          # rect y is Unity's bottom-up
    W = (COLS * w + 3) // 4 * 4
    H = (STATES * h + 3) // 4 * 4
    out = np.zeros((H, W, 4), np.uint8)
    clipped = 0
    for s in range(STATES):
        cell = sheet[s * CELL:(s + 1) * CELL, 0:CELL]
        for i, f in enumerate(frames(cell, FRAMES)[1:]):
            a = f[..., 3] > 0
            inside = np.zeros_like(a); inside[y0:y0 + h, x0:x0 + w] = True
            clipped += int((a & ~inside).sum())
            out[s * h:(s + 1) * h, i * w:(i + 1) * w] = f[y0:y0 + h, x0:x0 + w]
    return out, clipped


def png_bytes(arr):
    """An indexed PNG (256 colours + tRNS): a third of the RGBA size, visually identical at game scale.
    Alpha stays exactly binary (checked)."""
    a = arr[..., 3] > 127
    rgb = Image.fromarray(np.ascontiguousarray(arr[..., :3]), 'RGB')
    q = rgb.quantize(255, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    idx = np.array(q).astype(np.uint8) + 1          # 0 is the one transparent entry
    idx[~a] = 0
    pal = [0, 0, 0] + q.getpalette()[:255 * 3]
    out = Image.fromarray(idx, 'P')
    out.putpalette(pal + [0] * (768 - len(pal)))
    b = io.BytesIO()
    out.save(b, 'PNG', optimize=True, transparency=0)
    back = np.array(Image.open(io.BytesIO(b.getvalue())).convert('RGBA'))
    assert ((back[..., 3] > 127) == (arr[..., 3] > 127)).all() and set(np.unique(back[..., 3])) <= {0, 255}, 'alpha changed'
    return b.getvalue()


def write_meta(path, template):
    if os.path.exists(path + '.meta'):
        return
    text = open(template).read()
    import re
    text = re.sub(r'^guid: [0-9a-f]+', 'guid: ' + uuid.uuid4().hex, text, flags=re.M)
    text = re.sub(r'spriteID: [0-9a-f]+', 'spriteID: ' + uuid.uuid4().hex, text)
    open(path + '.meta', 'w').write(text)


def build(key):
    folder = os.path.join(ROOT, key)
    data = json.load(open(os.path.join(folder, key + '_data.json')))
    rect = data['rect']
    report = []
    tmpl = None
    for sk in data['skins']:
        name = sk['name']
        stock = name == 'Stock'
        src = os.path.join(folder, key + ('.png' if stock else '_' + name + '.bytes'))
        if not stock:
            tmpl = src + '.meta'
        sheet = np.array(Image.open(src).convert('RGBA'))
        arr, clip = roll_sheet(sheet, rect)
        path = os.path.join(folder, key + ('_roll.bytes' if stock else '_roll_' + name + '.bytes'))
        tmpl = tmpl or next(os.path.join(folder, f) for f in sorted(os.listdir(folder)) if f.endswith('.bytes.meta') and '_roll' not in f)
        open(path, 'wb').write(png_bytes(arr))
        write_meta(path, tmpl)
        report.append((os.path.basename(path), arr.shape, clip, os.path.getsize(path)))
    return report


def all_keys():
    return sorted(d for d in os.listdir(ROOT) if os.path.isfile(os.path.join(ROOT, d, d + '_data.json')) and os.path.isfile(os.path.join(ROOT, d, d + '.png')))


if __name__ == '__main__':
    keys = all_keys() if sys.argv[1:] == ['--all'] else sys.argv[1:]
    total = 0
    for k in keys:
        for name, shape, clip, size in build(k):
            total += size
            print('%-34s %4dx%-4d clipped=%-4d %7d bytes' % (name, shape[1], shape[0], clip, size))
    print('total', total)
