"""Candidate B: assemble a 2048x384 weapon strip from PixelLab drawings (64 px art -> 2x nearest = Paragon's density).
usage: pl_assemble.py Ship   (reads picks from picks.json[Ship], writes out/<Ship>_B.png)"""
import sys, json, math, os
import numpy as np
from PIL import Image
import wlib

SW = wlib.SW
RAW = SW + '/raw'
C = 128

def L(ship, name):
    return Image.open(f'{RAW}/{ship}/{name}.png').convert('RGBA')

def crop_content(im):
    bb = im.getbbox()
    return im.crop(bb) if bb else im

def place(art, scale=2, size=C, dy=0, dx=0, max_frac=.94):
    """art (native pixels) -> nearest x scale, centred in a size cell; shrinks the scale if it would not fit"""
    a = crop_content(art)
    s = scale
    big = a.resize((a.width * s, a.height * s), Image.NEAREST)
    if big.width > size * max_frac or big.height > size * max_frac:
        k = size * max_frac / max(big.width, big.height)
        big = wlib.fit(big, (max(1, int(big.width * k)), max(1, int(big.height * k))))
    out = Image.new('RGBA', (size, size))
    out.alpha_composite(big, ((size - big.width) // 2 + dx, (size - big.height) // 2 + dy))
    return out

def centred(art, size=64):
    """the art re-centred on its own canvas by its content bbox (PixelLab drawings drift)"""
    a = crop_content(art); out = Image.new('RGBA', (size, size))
    out.alpha_composite(a, ((size - a.width) // 2, (size - a.height) // 2)); return out

def scaled(cellimg, sx, sy, room=122):
    """squash / stretch a 128 cell around its centre (nearest), the smear / anticipation poses; the stretched content
    is kept inside room px (the pose is relative: a big drawing gets a slightly smaller base)"""
    bb = cellimg.getbbox()
    if bb:
        bw, bh = bb[2] - bb[0], bb[3] - bb[1]
        k = min(1.0, room / max(1, bw * sx), room / max(1, bh * sy))
        sx, sy = sx * k, sy * k
    w, h = int(round(C * sx)), int(round(C * sy))
    s = cellimg.resize((w, h), Image.NEAREST)
    out = Image.new('RGBA', (C, C))
    out.alpha_composite(s.crop((max(0, (w - C) // 2), max(0, (h - C) // 2), max(0, (w - C) // 2) + min(w, C), max(0, (h - C) // 2) + min(h, C))),
                        (max(0, (C - w) // 2), max(0, (C - h) // 2)))
    return out

def fade(cellimg, k):
    a = np.array(cellimg).astype(np.float32); a[..., 3] *= k
    a[a[..., 3] < 10] = 0
    return Image.fromarray(a.astype(np.uint8))

def thin(cellimg, keep, seed=0):
    """keep a random share of the light clusters (the sparks thinning out)"""
    a = np.array(cellimg)
    rng = np.random.default_rng(seed)
    blocks = rng.random((C // 4, C // 4)) < keep
    m = np.kron(blocks, np.ones((4, 4), bool))
    bright = a[..., :3].max(-1) > 150
    a[~(m & bright)] = 0
    return Image.fromarray(a)

def over(*cells):
    out = Image.new('RGBA', (C, C))
    for c in cells: out.alpha_composite(c)
    return out

def sweep(dormant, lit, frac, offset_deg, core_r, core_frac, centre=None, mode='angle', span=360, blend_core=False):
    """charge frame: the lit drawing revealed clockwise from the top (offset) up to frac of the turn; the core inside
    core_r (cell px) shown lit from core_frac on; both 128 cells"""
    d = np.array(dormant).astype(np.float32); l = np.array(lit).astype(np.float32)
    cx, cy = centre or (C / 2, C / 2)
    yy, xx = np.mgrid[0:C, 0:C] + .5
    ang = (np.degrees(np.arctan2(xx - cx, -(yy - cy))) - offset_deg) % 360
    r = np.hypot(xx - cx, yy - cy)
    if mode == 'x':          # left to right (a rack loading)
        bb = lit.getbbox() or (0, 0, C, C)
        m = (xx < bb[0] + frac * (bb[2] - bb[0]) + .5) & (r > core_r)
    elif mode == 'y':        # bottom to top
        bb = lit.getbbox() or (0, 0, C, C)
        m = (yy > bb[3] - frac * (bb[3] - bb[1]) - .5) & (r > core_r)
    elif mode == 'open':     # an eye opening: a band around the drawing's middle row widens
        bb = lit.getbbox() or (0, 0, C, C)
        cy = (bb[1] + bb[3]) / 2
        m = (np.abs(yy - cy) <= frac * (bb[3] - bb[1]) / 2 + .5) & (r > core_r)
    elif mode == 'in':       # from the rim in toward the core (energy converging)
        R = r[np.array(lit)[..., 3] > 0].max() if (np.array(lit)[..., 3] > 0).any() else C / 2
        m = (r >= R * (1 - frac) - .5) & (r > core_r)
    else:
        m = (ang < frac * span) & (r > core_r)
    if frac >= 1: m = r > core_r
    out = d.copy()
    out[m] = l[m]
    if frac >= core_frac:
        k = min(1, (frac - core_frac) / max(1e-6, 1 - core_frac) * .7 + .3)
        if blend_core:
            cm = r <= core_r
            out[cm] = d[cm] * (1 - k) + l[cm] * k
        else:  # the core grows out from the centre, crisp (no muddy cross-fade)
            cm = r <= core_r * k
            out[cm] = l[cm]
    # alpha union so nothing disappears where the dormant drawing is empty
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))

def glint(cellimg, frac, offset_deg, radius, colour=(110, 242, 238)):
    """a small light glint riding the head of the sweep (the orbiting comet / the lighting edge)"""
    if frac <= 0 or frac >= 1: return cellimg
    a = math.radians(frac * 360 + offset_deg)
    x, y = C / 2 + math.sin(a) * radius, C / 2 - math.cos(a) * radius
    g = Image.new('RGBA', (C, C)); px = g.load()
    x, y = int(x) // 2 * 2, int(y) // 2 * 2
    def dot(dx, dy, c):
        for i in range(2):
            for j in range(2):
                X, Y = x + dx * 2 + i, y + dy * 2 + j
                if 0 <= X < C and 0 <= Y < C: px[X, Y] = c
    for dx, dy in ((-2, 0), (2, 0), (0, -2), (0, 2)): dot(dx, dy, colour + (150,))
    for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)): dot(dx, dy, colour + (255,))
    dot(0, 0, (244, 255, 255, 255))
    return over(cellimg, g)

def key_dark(im, v=70):
    """drop the near-black fill PixelLab leaves inside rings (light effects carry no dark body)"""
    a = np.array(im.convert('RGBA'))
    a[a[..., :3].max(-1) < v] = 0
    return Image.fromarray(a)

def scarlet(strip, broad=False):
    """player reds must stay out of the hostile pink band (hue 285-352): raspberry / rose reds are turned to scarlet"""
    a = np.array(strip).astype(np.float32) / 255
    rgb = a[..., :3]; mx = rgb.max(-1); mn = rgb.min(-1); d = np.maximum(mx - mn, 1e-6)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    sat = np.where(mx > 0, d / np.maximum(mx, 1e-6), 0)
    out = rgb.copy()
    if broad:  # the NeonComet pass: every raspberry red turned scarlet
        m = (h >= 280) & (h < 357) & (sat > .2) & (a[..., 3] > 0)
        v = mx[m]; lo = v * (1 - sat[m])
        out[m] = np.stack([v, lo, lo + (v - lo) / 60.0], -1)
        a[..., :3] = out
        return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    band = (sat > .25) & (mx > .3) & (a[..., 3] > 0)             # the test's pink band only
    m = (h >= 318) & (h <= 352) & band   # rose / raspberry -> scarlet (hue 359)
    v = mx[m]; lo = v * (1 - sat[m])
    out[m] = np.stack([v, lo, lo + (v - lo) / 60.0], -1)
    m = (h >= 285) & (h < 318) & band   # magenta-violet -> blue-violet (hue 274)
    v = mx[m]; lo = v * (1 - sat[m])
    out[m] = np.stack([lo + (v - lo) * (14 / 60.0), lo, v], -1)
    a[..., :3] = out
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))

def comet_split(lit64, box):
    """NeonComet: lift the comet off the lit ring (box = x0,y0,x1,y1 in 64-art px) and fill the ring under it from the
    ring's own 90-degree-rotated copy (the octagon is symmetric); returns (ring without comet, comet layer mirrored so its
    tail trails a clockwise orbit)"""
    a = np.array(lit64.convert('RGBA'))
    m = np.zeros(a.shape[:2], bool)
    x0, y0, x1, y1 = box
    sub = a[y0:y1, x0:x1]
    m[y0:y1, x0:x1] = (sub[..., 2].astype(int) > sub[..., 0].astype(int) + 20) & (sub[..., 3] > 0)
    import scipy.ndimage as nd
    m = nd.binary_dilation(m, iterations=1)
    comet = np.zeros_like(a); comet[m] = a[m]
    ring = a.copy(); rot = np.rot90(a, -1)
    ring[m] = rot[m]
    return Image.fromarray(ring), Image.fromarray(comet[:, ::-1].copy())

def comet_at(comet64, deg):
    """the comet layer carried round the ring centre by deg (clockwise), nearest, as a 128 cell"""
    r = comet64.rotate(-deg, resample=Image.NEAREST, center=(32, 32))
    return r.resize((C, C), Image.NEAREST)

def plate_masks(dorm, n_outer):
    """the empty sockets of the dormant shell (dark, enclosed), each grown 3 px to take its rim: outer ones in clockwise
    order from the top, and the centre one"""
    import scipy.ndimage as nd
    a = np.array(dorm)
    dark = (a[..., 3] > 0) & (a[..., :3].max(-1) < 60)
    lab, n = nd.label(dark)
    comps = []
    for k in range(1, n + 1):
        m = lab == k
        if m.sum() < 40: continue
        yy, xx = np.nonzero(m)
        comps.append((m.sum(), xx.mean(), yy.mean(), m))
    comps.sort(key=lambda c: -c[0])
    comps = comps[:n_outer + 1]
    centre = min(comps, key=lambda c: (c[1] - C / 2) ** 2 + (c[2] - C / 2) ** 2)
    outer = [c for c in comps if c is not centre]
    outer.sort(key=lambda c: (math.degrees(math.atan2(c[1] - C / 2, -(c[2] - C / 2))) + 360 + 20) % 360)
    grow = lambda m: nd.binary_dilation(m, iterations=3)
    return [grow(c[3]) for c in outer], grow(centre[3])

def slot_masks(dorm, n, lit):
    """the n missiles of the lit rack (what changed from the empty one), left to right, as whole columns"""
    import scipy.ndimage as nd
    d = np.array(dorm).astype(int); l = np.array(lit).astype(int)
    ch = (np.abs(l[..., :3] - d[..., :3]).sum(-1) > 90) & (l[..., 3] > 0)
    xs = np.nonzero(ch.any(0))[0]
    cols = ch.sum(0).astype(float)
    x0, x1 = xs.min(), xs.max() + 1
    edges = [x0 + round(k * (x1 - x0) / n) for k in range(n + 1)]
    out = []
    for k in range(n):
        m = np.zeros_like(ch); m[:, edges[k]:edges[k + 1]] = ch[:, edges[k]:edges[k + 1]]
        out.append(nd.binary_dilation(m, iterations=1) & (l[..., 3] > 0))
    return out

def build(ship, p):
    cells = {}
    lit = place(centred(L(ship, p['ind'])))
    dorm = place(centred(L(ship, p['dormant'])))
    comet = None
    if p.get('orbit'):
        ring64, comet = comet_split(centred(L(ship, p['ind'])), p['orbit'])
        ring = ring64.resize((C, C), Image.NEAREST)
        lit = over(ring, comet_at(comet, 0))
    if p.get('plates') or p.get('slots'):
        if p.get('slots'): outer = slot_masks(dorm, p['slots'], lit)
        else: outer, centre_m = plate_masks(dorm, p['plates'])
        d = np.array(dorm); l = np.array(lit)
        for i in range(16):
            fr = d.copy()
            n = min(len(outer), (i * len(outer)) // 11) if i < 12 else len(outer)
            for m in outer[:n]: fr[m] = l[m]
            if i >= 12:
                k = (i - 11) / 4
                rest = ~np.any(outer, axis=0) if outer else np.ones(d.shape[:2], bool)
                fr[rest] = (d[rest] * (1 - k) + l[rest] * k).astype(np.uint8)
            if i == 15: fr = l.copy()
            cells[(0, i)] = Image.fromarray(fr)
    for i in range(16 if not (p.get('plates') or p.get('slots')) else 0):
        f = i / 15 if i == 15 else min(1.0, i / 15 * p.get('frac_scale', 1.0))
        st = p.get('steps')
        if st:  # whole plates / blades light one at a time; the core takes the last frames
            f = min(1.0, math.floor(i * st / 12) / st) if i < 15 else 1.0
        fr = sweep(dorm, lit, f, p.get('offset', 0), p.get('core_r', 14), 2 if st else p.get('core_frac', .55), mode=p.get('mode', 'angle'), span=p.get('span', 360), blend_core=p.get('blend_core', False))
        if st and i >= 12:  # the core fills over the last four frames
            k = (i - 11) / 4
            d = np.array(fr).astype(np.float32); l = np.array(lit).astype(np.float32)
            yy, xx = np.mgrid[0:C, 0:C] + .5
            cm = np.hypot(xx - C / 2, yy - C / 2) <= p.get('core_r', 14)
            d[cm] = d[cm] * (1 - k) + l[cm] * k
            fr = Image.fromarray(d.astype(np.uint8))
        if comet is not None:
            fr = sweep(dorm, ring, f, p.get('offset', 0), p.get('core_r', 14), p.get('core_frac', .55), blend_core=p.get('blend_core', False))
            fr = over(fr, comet_at(comet, f * 360 + p.get('offset', 0)))
        elif p.get('glint'): fr = glint(fr, f, p.get('offset', 0), p['glint'])
        cells[(0, i)] = fr
    ring = place(centred(key_dark(L(ship, p['ring']))))
    fl = place(centred(L(ship, p['release_flash'])))
    for i, k in enumerate((0, .55, 1, .3)):
        if p.get('ready', 'ring') == 'ring':
            cells[(1, i)] = over(fade(ring, k), lit) if k else lit
        else:  # the core flares: the flash star swells over the lit indicator
            cells[(1, i)] = over(lit, fade(scaled(fl, .3 + .25 * k, .3 + .25 * k), .4 + .6 * k)) if k else lit
    loop = [place(centred(L(ship, n.split('|')[0]).transpose(Image.FLIP_LEFT_RIGHT) if n.endswith('|m') else L(ship, n))) for n in p['shot']]
    for i in range(4): cells[(1, 4 + i)] = loop[i]
    cells[(1, 8)] = scaled(loop[0], .8, 1.28)
    cells[(1, 9)] = scaled(loop[2], .74, 1.38)
    for i, n in enumerate(p['impact']):
        if isinstance(n, list):  # [name, scale, alpha, thin]
            im = place(centred(L(ship, n[0])), scale=2)
            if n[1] != 1: im = scaled(im, n[1], n[1])
            if len(n) > 3 and n[3] < 1: im = thin(im, n[3], i)
            if n[2] != 1: im = fade(im, n[2])
        else:
            im = place(centred(L(ship, n)))
        cells[(1, 10 + i)] = im
    for i, n in enumerate(p['muzzle']):
        im = place(centred(L(ship, n[0])))
        if n[1] != 1: im = scaled(im, n[1], n[1])
        if len(n) > 3: im = thin(im, n[3], 7 + i)
        if n[2] != 1: im = fade(im, n[2])
        cells[(2, i)] = im
    cells[(2, 4)] = scaled(lit, 1.2, .8)
    cells[(2, 5)] = over(scaled(lit, .84, 1.2), fade(scaled(fl, .6, .6), .9))
    cells[(2, 6)] = fl
    cells[(2, 7)] = ring
    for i, n in enumerate(p['trail']):
        t = crop_content(L(ship, n))
        cells[(2, 8 + i)] = place(t, scale=3, max_frac=.8)
    strip = Image.new('RGBA', (2048, 384))
    for (r, c), im in cells.items(): strip.paste(im, (c * C, r * C))
    strip = scarlet(strip, bool(p.get('scarlet')))  # every strip: no hostile pink band
    return strip

if __name__ == '__main__':
    picks = json.load(open(SW + '/picks.json'))
    for ship in sys.argv[1:]:
        for var, p in picks[ship].items():
            s = build(ship, p)
            os.makedirs(SW + '/out', exist_ok=True)
            s.save(f'{SW}/out/{ship}_{var}.png')
            ok, pk, rows = wlib.audit(s)
            print(ship, var, 'audit', ok, 'pink', round(pk * 100, 3), 'border', [(r, c) for r, c, cov, b in rows if b])
