#!/usr/bin/env python3
"""Bakes Space's story-site atlas (sites.png / sites.json) and prints the C# part table for SpaceSites.cs.

The four Space layouts the user approved on 2026-11-28 (pl/stories/space_v1..v4.md, mock space_props_v<n> r1):
  v1 The Salvage Line          (sky_01)  broken freighter, salvage tug, container chain, collection + warning buoys
  v2 The Nebula Harvest        (sky_02)  gas rig on its asteroid, ore barges, relay mast on a split-off fragment
  v3 The Picket at the Rift    (sky_03)  navy picket + docked frigate, sensor buoys, a crashed fighter in its rock
  v4 The Maelstrom Observatory (sky_04)  observatory asteroid, habitat pod truss, relay mast

Coordinates are the mock's: native sky pixels of a 448 x 896 sky (the game's sky_0n is 896 x 1792, the same picture at 2x),
x right, y DOWN. Every part keeps the mock's centre and drawn width.

Each part becomes two cells of one size:
  s<v>_<i>        the part, graded the way the mock graded it (value x .8, chroma x .85, hazed 10 % toward the local sky,
                  lamps untouched), hard alpha (no halo, no outline), its blinking lamps drawn OFF (x LampOff)
  s<v>_<i>_lamp   only its blinking lamps, ON: SpaceSites fades this in and out over the part
plus `tether`, a small solid cell of the tether-line grey that SpaceSites stretches into each tow line / tether.
A cell's pivot (px, py) is its part's sway pivot: the tether end on its parent for a hanging part, else its centre.

Cells are drawn at about the size a phone shows them (CellPerSkyPx x the part's width in sky px, never above the source art),
so nothing is minified much without mip maps. PAD transparent pixels (>= the 6x6 ASTC block) between cells.

Art fixes on the approved art (reported with the install):
  freighter  the bow's rust-brown stem darkened into the hull's shadow (it read like a sea ship's keel)
  picket     mirrored, so the docked frigate faces the lane side and stays on screen (the platform sits half past the edge)
  v4 hulls   the white observatory and habitat dimmed .82 -> .74 / .72 (they were the brightest props)

    python3 build_sites_atlas.py [--table]      (from anywhere; writes into Art/Backgrounds/Resources/Worlds/Space/Backdrop)
"""
import json, os, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..', '..'))
OUT = os.path.join(ASSETS, 'Art/Backgrounds/Resources/Worlds/Space/Backdrop')
RAW = os.path.join(HERE, 'raw')
SKY_W, SKY_H = 448, 896
SKY_TINT = np.array([.84, .84, .94])        # BackdropCatalog: the Space sky layer's tint
CellPerSkyPx = 2.4                          # a phone draws a sky px ~2.4 px wide (1080 px / 448)
LampOff = .30                               # a blinking lamp's OFF brightness
PAD, SHEET_W = 6, 720
TETHER_RGB = (.30, .31, .36)

# kind, art index, centre (sky px), width (sky px); parent: index of the part it hangs from (-1 free); pivot: the tether end on
# the parent (sky px) it swings about (None: its own centre); near: the tether's end on this part (None: no tether);
# sway: (degrees, period s); lamps: 'blink' (beacons) or 'glow' (work lights, a slow soft pulse); under: tether drawn under the parts.
def P(kind, i, x, y, w, parent=-1, pivot=None, near=None, sway=(0.3, 23.0), lamps='glow', flip=False, dim=1.0, order=0, bob=0.0):
    return dict(kind=kind, i=i, x=x, y=y, w=w, parent=parent, pivot=pivot, near=near, sway=sway, lamps=lamps, flip=flip, dim=dim,
                order=order, bob=bob)

LAYOUTS = {
    1: dict(sky=1, under=False, parts=[
        P('freighter', 0, 25, 455, 150, sway=(0.25, 27.0)),
        P('tug', 0, 70, 575, 38, parent=0, pivot=(66, 532), near=(70, 560), sway=(1.2, 12.0)),
        P('containers', 0, 42, 650, 78, parent=1, pivot=(64, 590), near=(78, 628), sway=(0.9, 14.0), flip=True),
        P('buoy', 3, 18, 712, 22, parent=2, pivot=(6, 680), near=(16, 702), sway=(1.6, 9.0), lamps='blink'),
        P('buoy', 0, 82, 330, 15, sway=(2.4, 6.8), lamps='blink', bob=.7),
        P('buoy', 0, 84, 770, 15, sway=(2.2, 7.9), lamps='blink', bob=.7),
        P('buoy', 1, 80, 860, 15, sway=(2.5, 8.6), lamps='blink', bob=.7)]),
    2: dict(sky=2, under=True, parts=[
        P('gasrig', 0, 32, 440, 150, sway=(0.25, 25.0)),
        P('barges', 1, 42, 575, 72, parent=0, pivot=(40, 500), near=(44, 548), sway=(1.0, 15.0)),
        P('mast', 2, 44, 712, 40, parent=0, pivot=(30, 505), near=(40, 690), sway=(0.8, 19.0), lamps='blink')]),
    3: dict(sky=3, under=False, parts=[
        P('picket', 0, 432, 210, 140, sway=(0.25, 29.0), lamps='blink', flip=True),
        P('buoy', 1, 40, 150, 15, sway=(2.4, 7.1), lamps='blink', bob=.7),
        P('buoy', 1, 72, 232, 15, sway=(2.2, 8.3), lamps='blink', bob=.7),
        P('buoy', 1, 396, 360, 15, sway=(2.5, 6.6), lamps='blink', bob=.7),
        P('buoy', 1, 402, 470, 15, sway=(2.3, 7.7), lamps='blink', bob=.7),
        P('crashfighter', 0, 34, 470, 74, sway=(1.2, 26.0), lamps='blink')]),
    4: dict(sky=4, under=True, parts=[
        P('observatory', 0, 28, 345, 118, sway=(0.25, 28.0), dim=.74, order=1),
        P('habitat', 0, 26, 225, 66, parent=0, pivot=(30, 300), near=(40, 270), sway=(1.1, 17.0), dim=.72),
        P('mast', 3, 42, 720, 38, sway=(1.0, 21.0), lamps='blink')]),
}

def lum(a):
    c = np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)
    return .2126 * c[..., 0] + .7152 * c[..., 1] + .0722 * c[..., 2]

def sky(n):
    im = Image.open(os.path.join(OUT, 'sky_0%d.png' % n)).convert('RGB').resize((SKY_W, SKY_H), Image.BOX)
    return np.asarray(im).astype(float) / 255 * SKY_TINT

def raw(kind, i):
    im = Image.open(os.path.join(RAW, '%s_%d.png' % (kind, i))).convert('RGBA')
    a = np.asarray(im).astype(float) / 255
    if kind == 'freighter':
        # the bow's rust-brown stem read as a sea ship's keel: sink it into the hull's shadow
        yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]
        d = np.hypot(xx - 206, yy - 207) / 20.0
        k = np.clip(.42 + .58 * d ** 2, .42, 1.0)
        a[..., :3] *= k[..., None]
    im = Image.fromarray((a * 255).round().astype(np.uint8), 'RGBA')
    bb = im.getchannel('A').point(lambda v: 255 if v > 127 else 0).getbbox()
    return im.crop(bb)

def resize_rgba(im, w, h):
    if (w, h) == im.size: return im
    return im.convert('RGBa').resize((w, h), Image.LANCZOS).convert('RGBA')

def grade(rgb, ctx):
    """The mock's grade (compose.py): value down, chroma pulled toward the local sky, lamps untouched."""
    mx = rgb.max(-1); mn = rgb.min(-1); s = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    lamp = (mx > .78) & (s > .45)
    g = rgb * .80
    grey = g.mean(-1, keepdims=True); g = grey + (g - grey) * .85
    g = g * .90 + ctx * .10 * 1.6
    return np.where(lamp[..., None], rgb * .95, g), lamp

def components(mask):
    """4-connected components: a list of (area, w, h, pixel list)."""
    h, w = mask.shape; seen = np.zeros_like(mask, bool); out = []
    for y in range(h):
        for x in range(w):
            if not mask[y, x] or seen[y, x]: continue
            st = [(y, x)]; seen[y, x] = True; px = []
            while st:
                cy, cx = st.pop(); px.append((cy, cx))
                for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    ny, nx = cy + dy, cx + dx
                    if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True; st.append((ny, nx))
            ys = [p[0] for p in px]; xs = [p[1] for p in px]
            out.append((len(px), max(xs) - min(xs) + 1, max(ys) - min(ys) + 1, px))
    return out

def lamps_of(rgb, opaque):
    mx = rgb.max(-1); mn = rgb.min(-1); s = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    warm = (r >= g) & (g >= b * .9)                      # red / orange / amber / yellow
    cyan = (b >= r * 1.3) & (g >= r * 1.3)
    cand = opaque & (mx > .45) & (s > .35) & (warm | cyan)
    out = np.zeros_like(cand)
    h, w = cand.shape
    for area, bw, bh, px in components(cand):
        if area > 9 or bw > 4 or bh > 4: continue
        ys = np.array([p[0] for p in px]); xs = np.array([p[1] for p in px])
        y0, y1, x0, x1 = max(0, ys.min() - 2), min(h, ys.max() + 3), max(0, xs.min() - 2), min(w, xs.max() + 3)
        ring = opaque[y0:y1, x0:x1].copy(); ring[ys - y0, xs - x0] = False
        inner = mx[ys, xs].max()
        if ring.sum() < 3:                                   # a lamp on a mast tip / antenna, sky all round it
            if inner > .6: out[ys, xs] = True
            continue
        around = np.median(mx[y0:y1, x0:x1][ring])
        if inner >= 2.2 * around + .05 and inner > .55:
            out[ys, xs] = True
    return out

def bake_part(n, j, p, base0):
    src = raw(p['kind'], p['i'])
    if p['flip']: src = src.transpose(Image.FLIP_LEFT_RIGHT)
    sw, sh = src.size
    cw = min(sw, int(np.ceil(CellPerSkyPx * p['w'])))
    ch = max(1, round(sh * cw / sw))
    cell = resize_rgba(src, cw, ch)
    a = np.asarray(cell).astype(float) / 255
    alpha = (a[..., 3] > .5).astype(float)
    # the drawn height in sky px, as the mock had it (its width is p['w'])
    dh = max(1, round(sh * p['w'] / sw))
    cx, cy = p['x'], p['y']
    y0, y1 = max(0, int(cy - dh)), min(SKY_H, int(cy + dh)); x0, x1 = max(0, int(cx - p['w'])), min(SKY_W, int(cx + p['w']))
    ctx = base0[y0:y1, x0:x1].reshape(-1, 3).mean(0)
    rgb, lamp = grade(a[..., :3], ctx)
    rgb = rgb * p['dim']
    lamp &= alpha > 0
    # blinking lamps: small, compact spots of warm or cyan light, clearly brighter than the paint round them. A painted orange
    # collar, a hazard stripe or a yellow cab joins a bigger blob of its colour (LampCand) or is no brighter than its ring.
    blink = lamps_of(a[..., :3], alpha > 0)
    if p['lamps'] == 'blink' and not blink.any():
        # a beacon whose tip lamp is too small to stand out at this size: its brightest warm spot in the top third
        rgb0 = a[..., :3]; mx = rgb0.max(-1)
        top = np.zeros_like(blink); top[:max(3, ch // 3)] = True
        warm = (rgb0[..., 0] >= rgb0[..., 1]) & (rgb0[..., 1] >= rgb0[..., 2] * .9) & (alpha > 0) & top & (mx > .3)
        if warm.any():
            k = np.unravel_index(np.argmax(np.where(warm, mx, -1)), mx.shape)
            yy, xx = np.mgrid[0:ch, 0:cw]
            blink = warm & (np.abs(yy - k[0]) <= 1) & (np.abs(xx - k[1]) <= 1) & (mx >= .7 * mx[k])
    on = np.clip(rgb, 0, 1)
    base = on.copy(); base[blink] *= LampOff
    # pivot (fractions of the cell, y UP from the bottom), centre unless the part hangs from a tether end
    if p['pivot'] is not None:
        u = (p['pivot'][0] - (cx - p['w'] / 2)) / p['w']
        v = 1 - (p['pivot'][1] - (cy - dh / 2)) / dh
    else:
        u = v = .5
    return dict(name='s%d_%d' % (n, j), base=np.dstack([base, alpha]), lamp=np.dstack([on, blink.astype(float)]), cw=cw, ch=ch, dh=dh,
                px=u, py=v, lamps=int(blink.sum()), lampsGraded=int(lamp.sum()), on=on, alpha=alpha)

def main():
    cells = []
    table = []
    for n, L in LAYOUTS.items():
        base0 = sky(L['sky'])
        for j, p in enumerate(L['parts']):
            c = bake_part(n, j, p, base0)
            cells.append((c['name'], c['base'], c['px'], c['py']))
            cells.append((c['name'] + '_lamp', c['lamp'], c['px'], c['py']))
            al = c['alpha'] > 0; l = lum(c['on'])[al]
            table.append((n, j, p, c, float(l.mean()), float(np.percentile(l, 90))))
    tether = np.zeros((6, 6, 4)); tether[..., :3] = TETHER_RGB; tether[..., 3] = 1
    cells.append(('tether', tether, .5, .5))

    # shelf packing, tallest first
    order = sorted(range(len(cells)), key=lambda k: -cells[k][1].shape[0])
    x = y = PAD; shelf = 0; pos = {}
    for k in order:
        h, w = cells[k][1].shape[:2]
        if x + w + PAD > SHEET_W: x = PAD; y += shelf + PAD; shelf = 0
        pos[k] = (x, y); x += w + PAD; shelf = max(shelf, h)
    H = y + shelf + PAD
    H = (H + 3) // 4 * 4
    sheet = np.zeros((H, SHEET_W, 4))
    sprites = []
    for k, (name, a, u, v) in enumerate(cells):
        h, w = a.shape[:2]; x, y = pos[k]
        sheet[y:y + h, x:x + w] = a
        sprites.append({'n': name, 'x': x, 'y': H - y - h, 'w': w, 'h': h, 'px': round(u, 5) or 1e-5, 'py': round(v, 5) or 1e-5})
    sheet[sheet[..., 3] == 0] = 0
    Image.fromarray((np.clip(sheet, 0, 1) * 255).round().astype(np.uint8), 'RGBA').save(os.path.join(OUT, 'sites.png'), optimize=True)
    with open(os.path.join(OUT, 'sites.json'), 'w') as f:
        json.dump({'pixelScale': 1.0, 'sheetW': SHEET_W, 'sheetH': H, 'sprites': sprites}, f, indent=1)
    print('sites.png', SHEET_W, 'x', H, '(~%d KB ASTC 6x6)' % ((SHEET_W + 5) // 6 * ((H + 5) // 6) * 16 // 1024), file=sys.stderr)
    for n, j, p, c, m, p90 in table:
        print('  v%d part %d %-12s cell %3dx%-3d lamps %2d (of %3d graded) lum mean %.3f p90 %.3f' % (n, j, p['kind'], c['cw'], c['ch'], c['lamps'], c['lampsGraded'], m, p90), file=sys.stderr)
    if '--table' in sys.argv:
        for n, j, p, c, m, p90 in table:
            pv = p['pivot'] or (p['x'], p['y']); nr = p['near']
            print('            new StoryPart { layout = %d, kind = "%s", x = %gf, y = %gf, w = %gf, h = %gf, parent = %d, pivotX = %gf, pivotY = %gf, '
                  'tether = %s, nearX = %gf, nearY = %gf, swayDeg = %gf, swaySeconds = %gf, bob = %gf, blink = %s, order = %d },'
                  % (n, p['kind'], p['x'], p['y'], p['w'], c['dh'], p['parent'], pv[0], pv[1], 'true' if nr else 'false',
                     nr[0] if nr else 0, nr[1] if nr else 0, p['sway'][0], p['sway'][1], p['bob'], 'true' if p['lamps'] == 'blink' else 'false', p['order']))

if __name__ == '__main__':
    main()
