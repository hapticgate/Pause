"""The story loops' ALIVE pass, shared kit (Tide v3, Verdant v3, Frost v2; after Ember v1 Hearthwell's overlays.py): the live, animated pixels
drawn over a painted ground at the spots its story names -- chimney and cook smoke, steam, lamps and windows flickering on a fixed sequence
(never noise), beacons, water shimmering where it breaks, currents running past stakes, glints, gulls hovering, a lighthouse beam, idling
exhaust, a low haze. Every effect is 8 frames that loop (frame 8 = frame 0), drawn as PIXEL ART: smoke and steam are puffs with SOLID cores
(opaque pixels in every frame, so a capture test checking every opaque strip pixel has something to check) and stepped translucent rims; a
lamp is the painted lamp itself (cut from the drawn tile) brightened and dimmed. Nothing here touches the painted tile.
Each world's backdrop_story_v<n>~/alive.py lists its sites (tile texels, from the story) and writes its own format:
  * atlas(...)    one packed RGBA sheet + sprite list (Tide's / Frost's overlays.png + .json, the BackdropAtlas layout: ov<i>_00..07, pivoted on
                  the site point, identical frames sharing one cell, a 2 x 2 transparent cell for an empty frame);
  * strips(...)   one strip per site, 8 frames side by side (Verdant's ov_<i>.png);
  * preview(...)  an MP4 of a stretch of the loop at in-game scale with every overlay drawn over the drawn (graded) ground."""
import math, os, json, subprocess, tempfile, numpy as np
from PIL import Image

F = 8
S = 1080 * .98 / 896                # screen px per tile texel at GroundZoom .49 (tile .98): every story loop's 896 px tile
LIFT = {'tide': .7, 'tide_night': .55, 'verdant': .95, 'frost': 1.95}; TINT = {'frost': .92}      # preview.py's: BackdropGrade's curve per world (Frost: GroundShade)
# (Tide's lift is per variant, TideTuning.VariantBrightness: v1 / v3 .7, v2 / v4 .55 -- 'tide_night' is the Greyling Field's)


def drawn(a, world):
    """the tile as the game draws it: BackdropGrade's value curve (and Frost's ground shade)"""
    k = LIFT[world]; v = a.max(-1); nv = 1 - np.power(np.clip(1 - v, 0, 1), k)
    return np.clip(a * (nv / np.maximum(v, 1e-4))[..., None] * TINT.get(world, 1), 0, 1)


def load_drawn(mid, world):
    return drawn(np.asarray(Image.open(mid).convert('RGB')).astype(float) / 255, world)


def crop(tile, x, y, w, h):
    """the drawn tile's texels round (x, y) (w x h texels, wrapped down the loop) at screen scale: (fh x fw x 3), fw, fh, the box's top-left (screen px)"""
    H, W = tile.shape[:2]
    fw, fh = int(round(w * S)), int(round(h * S))
    tlx, tly = x * S - fw / 2, y * S - fh / 2
    xs = (tlx + np.arange(fw) + .5) / S - .5; ys = (tly + np.arange(fh) + .5) / S - .5
    x0 = np.floor(xs).astype(int); y0 = np.floor(ys).astype(int); fx = xs - x0; fy = ys - y0
    def at(yy, xx): return tile[np.ix_(yy % H, np.clip(xx, 0, W - 1))]
    a = at(y0, x0) * (1 - fx)[None, :, None] + at(y0, x0 + 1) * fx[None, :, None]
    b = at(y0 + 1, x0) * (1 - fx)[None, :, None] + at(y0 + 1, x0 + 1) * fx[None, :, None]
    return a * (1 - fy)[:, None, None] + b * fy[:, None, None], fw, fh, tlx, tly


def _disc(fh, fw, cx, cy, r):
    yy, xx = np.mgrid[0:fh, 0:fw]; return np.clip(1 - ((xx - cx) ** 2 + (yy - cy) ** 2) / max(r, 1e-3) ** 2, 0, 1)


def _blank(fh, fw, col=(0, 0, 0)):
    return np.zeros((fh, fw)), np.zeros((fh, fw, 3)) + np.array(col, float)


# ---- smoke, steam, exhaust: pixel-art puffs ---------------------------------------------------------------------------------------------
def _puff_frame(fh, fw, f, color, n, src, lean, rise, r0, r1, rim=.45, core=.55, drift=0.):
    """each puff a little cloud of three lobes: a SOLID core while it is young (opaque, lit from the top-left, a darker shade low right),
    stepped translucent rims, and as it rises and grows it loses the core and thins away in steps (pixel art: four alpha levels)"""
    yy, xx = np.mgrid[0:fh, 0:fw]; a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3)) + np.array(color)
    C = np.array(color, float); hi = np.clip(C * 1.16 + .03, 0, 1); lo = C * .74
    P = []
    for p in range(n):
        t = ((f / F) + p / n) % 1.0
        P.append((fw * (src[0] + lean * t * .9 + drift * math.sin(2 * math.pi * t)), fh * (src[1] - rise * t), max(1.6, fh * (r0 + (r1 - r0) * t)), t, p))
    for cx, cy, r, t, p in sorted(P, key=lambda q: -q[3]):
        sgn = 1 if p % 2 else -1
        d = np.zeros((fh, fw))
        for ox, oy, k in ((0, 0, 1.), (-.55 * sgn, -.35, .72), (.6 * sgn, -.2, .64)):
            rr = r * k
            d = np.maximum(d, np.clip(1 - ((xx - cx - ox * r) ** 2 + (yy - cy - oy * r) ** 2) / rr ** 2, 0, 1))
        grow = min(1, t * 6 + .5)                              # a puff appears at the stack small and whole
        life = 1 - t
        lvl = np.where(d > 0, np.clip(d ** .5 * 1.25, 0, 1), 0) * grow
        solid = (lvl * life > core) & (t < .62)
        thin = (lvl > .05) & ~solid
        al = np.where(solid, 1., np.where(thin, np.clip(rim * (life ** .7) * (.55 + .45 * lvl), 0, .85), 0))
        sh = ((xx - cx) * .5 + (yy - cy)) / r                    # light from the top-left
        cc = np.where((sh < -.25)[..., None], hi, np.where((sh > .45)[..., None], lo, C))
        put = al > a * .9
        a = np.where(solid, 1., np.where(thin & put, np.maximum(a, al), a))
        col = np.where((solid | (thin & put))[..., None], cc, col)
    a = np.round(a * 4) / 4
    return np.dstack([col, a])


def smoke(c, color=(.62, .62, .60), n=4, lean=.3, src=(.5, .86), rise=.78, r0=.07, r1=.2, rim=.55, core=.5, drift=0.):
    """a chimney's / a cook fire's column: puffs leaving src (box fractions), rising, leaning with the wind (lean, signed), growing, dissolving"""
    fh, fw = c.shape[:2]
    return [_puff_frame(fh, fw, f, color, n, src, lean, rise, r0, r1, rim, core, drift) for f in range(F)]


def steam(c, color=(.80, .82, .84), **kw):
    """white steam: quicker to thin (smaller cores)"""
    kw.setdefault('n', 3); kw.setdefault('r0', .08); kw.setdefault('r1', .22); kw.setdefault('core', .58); kw.setdefault('rim', .45)
    return smoke(c, color=color, **kw)


def exhaust(c, color=(.55, .55, .56), **kw):
    """an idling engine: small quick puffs from a stack or a tailpipe"""
    kw.setdefault('n', 3); kw.setdefault('rise', .6); kw.setdefault('r0', .07); kw.setdefault('r1', .16); kw.setdefault('src', (.5, .8))
    return smoke(c, color=color, **kw)


# ---- lights ---------------------------------------------------------------------------------------------------------------------------
# (three levels each: identical frames share one atlas cell, so a lamp costs three cells, not eight)
SEQ = {'pulse': [1.0, 1.0, .9, .8, .8, .8, .9, 1.0],                              # a 1 s breath, never off
       'flicker': [1.0, .84, 1.1, 1.0, 1.1, .84, 1.0, .84],                       # a lamp's uneven but FIXED flicker (no noise)
       'tv': [1.0, .86, .86, 1.12, .86, 1.0, 1.12, .86],                          # a window with something moving behind it
       'fire': [1.0, .8, 1.14, .8, 1.14, .8, 1.0, 1.14]}


def lamp(c, seq='flicker', thr=.42, warm=1.25, gain=1.0, phase=0):
    """the painted lamps / lit windows of the box (warm and bright against their neighbours), brightened and dimmed on a fixed sequence"""
    m = lamp_mask(c, thr, warm)
    s = SEQ[seq]; out = []
    for f in range(F):
        k = s[(f + phase) % F] * gain
        out.append(np.dstack([np.clip(c * k, 0, 1), m.astype(float)]))
    return out


def lamp_mask(c, thr=.42, warm=1.25):
    v = c.max(-1); r, g, b = c[..., 0], c[..., 1], c[..., 2]
    return (v > thr) & (r > b * warm) & (r >= g * .9)


def lamp_sites(tile, x0, y0, x1, y1, base, join=7, most=8, thr=.42, warm=1.25, minpx=3):
    """the painted lamps / lit windows in tile box (x0, y0)-(x1, y1): grouped into clusters (lamps within `join` texels of each other), one
    small lamp site per cluster (the `most` brightest clusters), each a copy of `base` (kind, what, kw) on its own box -- a whole district's
    windows as a handful of small cells instead of one big sparse one"""
    from scipy import ndimage as nd
    xs = np.arange(x0, x1); ys = np.arange(y0, y1) % tile.shape[0]
    c = tile[np.ix_(ys, xs)]
    m = lamp_mask(c, thr, warm)
    lab, n = nd.label(nd.binary_dilation(m, iterations=join // 2))
    out = []
    for k, sl in enumerate(nd.find_objects(lab)):
        mm = m[sl] & (lab[sl] == k + 1)
        if mm.sum() < minpx: continue
        yy, xx = np.nonzero(mm)
        bx0, bx1 = sl[1].start + xx.min(), sl[1].start + xx.max() + 1; by0, by1 = sl[0].start + yy.min(), sl[0].start + yy.max() + 1
        out.append((float(c[sl][mm].max(-1).sum()), dict(base, x=int(x0 + (bx0 + bx1) // 2), y=int(y0 + (by0 + by1) // 2),
                                                          w=int(bx1 - bx0 + 4), h=int(by1 - by0 + 4), kw=dict(base.get('kw', {}), thr=thr, warm=warm))))
    out.sort(key=lambda q: -q[0])
    return [q[1] for q in out[:most]]


def beacon(c, color=(1., .22, .12), on=2, halo=.45, core=2.2, dark=(.40, .10, .06), dot=None):
    """a warning / mole / pad light: lit `on` frames of the eight (a 1 Hz blink), its dark glass between blinks (never a hole)"""
    fh, fw = c.shape[:2]; out = []
    cx, cy = (fw / 2, fh / 2) if dot is None else (dot[0] * fw, dot[1] * fh)
    hot = tuple(min(1, q * .6 + .45) for q in color)
    for f in range(F):
        a, col = _blank(fh, fw, color)
        k = _disc(fh, fw, cx, cy, core) > 0
        if f < on:
            h = _disc(fh, fw, cx, cy, fw * halo) * (.55 if f == 0 else .35)
            h = np.round(h * 4) / 4
            a = np.maximum(k.astype(float), h); col = np.where(k[..., None], np.array(hot), col)
        else:
            a = k.astype(float); col = np.where(k[..., None], np.array(dark), col)
        out.append(np.dstack([col, a]))
    return out


def flash(c, color=(1., .80, .45), seq=(1., .55, .2, 0, 0, 0, 0, .15), core=2.4, halo=.5):
    """a harbour light's character: one long flash and its fade every second, the lamp always faintly lit"""
    fh, fw = c.shape[:2]; out = []
    for f in range(F):
        a, col = _blank(fh, fw, color)
        k = (_disc(fh, fw, fw / 2, fh / 2, core) > 0)
        s = seq[f]
        h = np.round(_disc(fh, fw, fw / 2, fh / 2, fw * halo) ** 1.5 * .8 * s * 4) / 4
        a = np.maximum(k.astype(float), h)
        col = np.where(k[..., None], np.array(color) * (.55 + .45 * s), col)
        out.append(np.dstack([np.clip(col, 0, 1), a]))
    return out


def sweep(c, color=(1., .9, .62), length=.48, width=.22, core=2.4):
    """a lighthouse's turning beam: a wedge of light round the lamp, one turn over the eight frames"""
    fh, fw = c.shape[:2]; yy, xx = np.mgrid[0:fh, 0:fw]; cx, cy = fw / 2, fh / 2
    ang = np.arctan2(yy - cy, xx - cx); rr = np.hypot(xx - cx, yy - cy) / (min(fw, fh) * length); out = []
    for f in range(F):
        th = 2 * math.pi * f / F
        da = np.abs((ang - th + math.pi) % (2 * math.pi) - math.pi)
        beam = np.clip(1 - da / width, 0, 1) * np.clip(1 - rr, 0, 1) * (rr > .08)
        a = np.round(np.clip(beam * 1.1, 0, .75) * 4) / 4
        k = _disc(fh, fw, cx, cy, core) > 0
        a = np.where(k, 1., a)
        col = np.zeros((fh, fw, 3)) + np.array(color)
        out.append(np.dstack([col, a]))
    return out


# ---- water ----------------------------------------------------------------------------------------------------------------------------
def shimmer(c, thr=.38, sat=.35, amp=.22, kx=.13, ky=.09, dirn=1):
    """foam / surf / churned water where it breaks: the pale foam pixels of the box, a travelling brightness wave over them"""
    v = c.max(-1); mn = c.min(-1); m = (v > thr) & ((v - mn) / np.maximum(v, 1e-3) < sat)
    fh, fw = v.shape; yy, xx = np.mgrid[0:fh, 0:fw]; out = []
    for f in range(F):
        ph = 2 * math.pi * f / F * dirn
        k = 1 + amp * np.sin(ph + xx * kx + yy * ky) * np.clip((v - thr * .8) / .3, .3, 1)
        out.append(np.dstack([np.clip(c * k[..., None], 0, 1), m.astype(float)]))
    return out


def current(c, color=(.72, .84, .80), n=7, ang=90, length=.22, seed=1, alpha=.75, solid=.34):
    """a current running past stakes / a break: short foam streaks travelling across the box along `ang` (deg, 90 = down the screen), looping"""
    fh, fw = c.shape[:2]; rng = np.random.default_rng(seed)
    d = np.array([math.cos(math.radians(ang)), math.sin(math.radians(ang))]); nrm = np.array([-d[1], d[0]])
    L = abs(d[0]) * fw + abs(d[1]) * fh; Wd = abs(nrm[0]) * fw + abs(nrm[1]) * fh
    st = [(rng.random(), (rng.random() - .5) * .8, .6 + .6 * rng.random(), rng.random() < solid) for _ in range(n)]
    yy, xx = np.mgrid[0:fh, 0:fw]; out = []
    for f in range(F):
        a = np.zeros((fh, fw))
        for p0, off, ln, sol in st:
            s = ((p0 + f / F) % 1.0 - .5) * L; o = off * Wd
            cx, cy = fw / 2 + d[0] * s + nrm[0] * o, fh / 2 + d[1] * s + nrm[1] * o
            px, py = xx - cx, yy - cy
            u = px * d[0] + py * d[1]; w = px * nrm[0] + py * nrm[1]
            hl = L * length * ln / 2
            env = np.clip(1 - np.abs(s) / (L / 2), 0, 1) ** .5
            seg = (np.abs(u) < hl) & (np.abs(w) < 1.05)
            lvl = (1. if sol else alpha) * env
            a = np.maximum(a, np.where(seg, np.clip(1 - np.abs(u) / hl, 0, 1) ** .3 * lvl, 0))
        a = np.round(a * 4) / 4
        out.append(np.dstack([np.zeros((fh, fw, 3)) + np.array(color), a]))
    return out


def glints(c, color=(.92, .96, .90), n=7, seed=3, region=None):
    """sun or lamp glints winking on open water: one bright pixel and its cross for two frames each"""
    fh, fw = c.shape[:2]; rng = np.random.default_rng(seed); out = [np.zeros((fh, fw, 4)) for _ in range(F)]
    placed = 0; tries = 0
    while placed < n and tries < 1000:
        tries += 1
        x, y = int(rng.integers(2, fw - 2)), int(rng.integers(2, fh - 2))
        if region is not None and not region(x / fw, y / fh): continue
        f0 = int(rng.integers(F)); placed += 1
        for df, big in ((0, False), (1, True), (2, False)):
            im = out[(f0 + df) % F]
            im[y, x] = (*color, 1. if df < 2 else .5)
            if big:
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)): im[y + dy, x + dx] = (*color, .75)
                for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)): im[y + dy, x + dx] = (*color, .35)
    # every frame holds a solid pixel: the faintest glint of the field stays lit (a lamp reflection)
    for im in out:
        if not (im[..., 3] >= 1).any(): im[fh // 2, fw // 2] = (*[q * .8 for q in color], 1.)
    return out


def ripples(c, color=(.70, .82, .78), pts=((.3, .35), (.68, .6), (.45, .8)), solid=True):
    """fish rising in the pens: a ring spreading from each point in turn (a splash pixel at its start)"""
    fh, fw = c.shape[:2]; yy, xx = np.mgrid[0:fh, 0:fw]; out = []
    for f in range(F):
        a = np.zeros((fh, fw))
        for i, (px, py) in enumerate(pts):
            age = (f - i * F // len(pts)) % F
            if age > 4: continue
            r = 1.2 + age * 2.0
            d = np.abs(np.hypot((xx - px * fw) / 1.3, yy - py * fh) - r)
            ring = (d < .7) * (1. if age < 2 else .75 if age < 4 else .5)
            a = np.maximum(a, ring)
            if age == 0: a[int(py * fh), int(px * fw)] = 1.
        out.append(np.dstack([np.zeros((fh, fw, 3)) + np.array(color), np.round(a * 4) / 4]))
    return out


# ---- birds ------------------------------------------------------------------------------------------------------------------------------
def _bird(a, col, im, x, y, up, color, shade, span=4):
    """a gull seen from above: a body pixel pair and two wings, raised (short) or spread (long)"""
    h, w = a.shape
    def put(px, py, cc, al=1.):
        px, py = int(round(px)), int(round(py))
        if 0 <= px < w and 0 <= py < h: a[py, px] = max(a[py, px], al); col[py, px] = cc
    put(x, y, color); put(x, y + 1, shade)
    for s in (-1, 1):
        if up:
            put(x + s, y - 1, color); put(x + 2 * s, y - 1, shade)
        else:
            for k in range(1, span + 1): put(x + s * k, y + (1 if k == span else 0), color if k < span else shade)


def gulls(c, color=(.92, .93, .90), shade=(.62, .64, .66), n=4, seed=5, orbit=.22, shadow=True):
    """gulls hovering and wheeling slowly over the boats / the pens: each on a small loop of its own, wings beating"""
    fh, fw = c.shape[:2]; rng = np.random.default_rng(seed)
    B = [(rng.random() * 2 * math.pi, .35 + .65 * rng.random(), int(rng.integers(4)), .2 + .6 * rng.random(), .2 + .6 * rng.random()) for _ in range(n)]
    out = []
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3))
        for ang, rad, f0, bx, by in B:
            t = ang + 2 * math.pi * f / F
            x = fw * bx + math.cos(t) * rad * orbit * fw * .5; y = fh * by + math.sin(t) * rad * orbit * fh * .35
            if shadow:
                sx, sy = int(round(x + 6)), int(round(y + 8))
                if 0 <= sx < fw and 0 <= sy < fh and a[sy, sx] == 0: a[sy, sx] = .25; col[sy, sx] = (0, 0, 0)
            _bird(a, col, None, x, y, ((f + f0) % 4) < 2, color, shade)
        out.append(np.dstack([col, a]))
    return out


def egrets(c, spots=((.3, .4), (.65, .6)), color=(.95, .95, .92), bill=(.86, .70, .25)):
    """white egrets standing in the shallows; one at a time lifts and spreads its wings"""
    fh, fw = c.shape[:2]; out = []
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3))
        for i, (px, py) in enumerate(spots):
            x, y = int(px * fw), int(py * fh)
            act = (f - i * 3) % F
            def put(dx, dy, cc, al=1.):
                X, Y = x + dx, y + dy
                if 0 <= X < fw and 0 <= Y < fh: a[Y, X] = al; col[Y, X] = cc
            put(2, 2, (0, 0, 0), .3); put(3, 2, (0, 0, 0), .3)
            for dy in (0, 1): put(0, dy, color); put(1, dy, color)
            put(1, -1, color); put(2, -2, bill)
            if act in (1, 2):
                for k in range(2, 5): put(-k + 1, 0 - (act == 1), color); put(k, 0 - (act == 1), color)
        out.append(np.dstack([col, a]))
    return out


# ---- haze -------------------------------------------------------------------------------------------------------------------------------
def mist(c, color=(.86, .92, .88), alpha=.28, seed=9, solid_spot=False):
    """low haze breathing over still water / wet ground (soft: the Verdant strips; it keeps a few solid wisps when asked)"""
    fh, fw = c.shape[:2]; rng = np.random.default_rng(seed); yy, xx = np.mgrid[0:fh, 0:fw]
    env = np.exp(-(((xx - fw / 2) / (fw * .34)) ** 2 + ((yy - fh / 2) / (fh * .3)) ** 2))
    blobs = [(rng.random() * fw, rng.random() * fh, (.12 + .12 * rng.random()) * fw, rng.random() * 2 * math.pi) for _ in range(9)]
    out = []
    for f in range(F):
        a = np.zeros((fh, fw))
        for bx, by, r, ph in blobs:
            k = .55 + .45 * math.cos(2 * math.pi * f / F + ph)
            x = bx + 4 * math.sin(2 * math.pi * f / F + ph)
            a = np.maximum(a, np.exp(-(((xx - x) / r) ** 2 + ((yy - by) / (r * .55)) ** 2)) * k)
        a = np.round(np.clip(a * env * alpha * 1.6, 0, alpha) * 8) / 8
        out.append(np.dstack([np.zeros((fh, fw, 3)) + np.array(color), a]))
    return out


KIND = dict(smoke=smoke, steam=steam, exhaust=exhaust, lamp=lamp, beacon=beacon, flash=flash, sweep=sweep, shimmer=shimmer, current=current,
            glints=glints, ripples=ripples, gulls=gulls, egrets=egrets, mist=mist)


PLUMES = ('smoke', 'steam', 'exhaust')


def anchored(s):
    """a plume's site is its stack's MOUTH: the box is centred so the mouth sits at the plume's source (src, box fractions); the box centre
    becomes the overlay's site texel"""
    if s['fx'] not in PLUMES: return s
    src = s.get('kw', {}).get('src', (.5, .86) if s['fx'] != 'exhaust' else (.5, .8))
    s = dict(s); s['mouth'] = (s['x'], s['y'])
    s['x'] = int(round(s['x'] - (src[0] - .5) * s['w'])); s['y'] = int(round(s['y'] - (src[1] - .5) * s['h']))
    return s


def render(tile, sites):
    """[(site, frames uint8 RGBA, fw, fh, tlx, tly)] -- every site's 8 frames at screen scale, its box centred on its texel"""
    out = []
    for s in map(anchored, sites):
        c, fw, fh, tlx, tly = crop(tile, s['x'], s['y'], s['w'], s['h'])
        frames = KIND[s['fx']](c, **s.get('kw', {}))
        frames = [(np.clip(fr, 0, 1) * 255).round().astype(np.uint8) for fr in frames]
        for fr in frames: fr[fr[..., 3] == 0, :3] = 0
        al = np.stack([fr[..., 3] for fr in frames])
        if not (al > 0).any(): raise SystemExit('EMPTY overlay %r' % (s,))
        if (al == 0).all(axis=(1, 2)).all(): raise SystemExit('no pixels %r' % (s,))
        out.append((s, frames, fw, fh, tlx, tly))
    return out


def lit_box(frames, tlx, tly):
    anyp = np.stack([fr[..., 3] > 0 for fr in frames]).any(0); ys, xs = np.nonzero(anyp)
    return [tlx + xs.min(), tly + ys.min(), tlx + xs.max() + 1, tly + ys.max() + 1]


def atlas(rendered, W=1024):
    """the BackdropAtlas sheet: every frame cropped to its own pixels, identical crops shared, shelf-packed (tallest first, 1 px gutter);
    returns sheet (H x W x 4 uint8), sprites [n, x, y (from the bottom), w, h, px, py (the site point, normalised)]"""
    cells = []
    for i, (s, frames, fw, fh, tlx, tly) in enumerate(rendered):
        px, py = fw / 2, fh / 2
        for f, fr in enumerate(frames):
            yy, xx = np.nonzero(fr[..., 3] > 0)
            if len(xx) == 0: cells.append(('ov%d_%02d' % (i, f), None, 0, 0, px, py)); continue
            x0, x1, y0, y1 = xx.min(), xx.max() + 1, yy.min(), yy.max() + 1
            cells.append(('ov%d_%02d' % (i, f), fr[y0:y1, x0:x1], int(x0), int(y0), px, py))
    order = sorted([c for c in cells if c[1] is not None], key=lambda c: -c[1].shape[0])
    pos = {}; x = 4; y = 0; shelf = 0; seen = {}; alias = {}
    for c in order:
        key = (c[1].shape, c[1].tobytes())
        if key in seen: alias[c[0]] = seen[key]; continue
        seen[key] = c[0]; h, w = c[1].shape[:2]
        if x + w + 1 > W: x = 0; y += shelf + 1; shelf = 0
        pos[c[0]] = (x, y); x += w + 1; shelf = max(shelf, h)
    H = (y + shelf + 3) // 4 * 4
    sheet = np.zeros((H, W, 4), np.uint8); sprites = []
    for name, img, ox, oy, pxv, pyv in cells:
        if img is None: sprites.append(dict(n=name, x=0, y=H - 2, w=2, h=2, px=.5, py=.5)); continue
        X, Y = pos[alias.get(name, name)]; h, w = img.shape[:2]; sheet[Y:Y + h, X:X + w] = img
        pxn = (pxv - ox) / w; pyn = 1 - (pyv - oy) / h
        pxn = pxn if abs(pxn) > 1e-6 else 1e-6; pyn = pyn if abs(pyn) > 1e-6 else 1e-6
        sprites.append(dict(n=name, x=X, y=H - (Y + h), w=w, h=h, px=round(pxn, 6), py=round(pyn, 6)))
    return sheet, sprites


def best_atlas(rendered, widths=(512, 640, 768, 896, 1024, 1280, 1536, 2048)):
    """the narrowest-area shelf pack of the widths tried (at most 2048 a side)"""
    best = None
    for W in widths:
        sh, sp = atlas(rendered, W)
        if sh.shape[0] > 2048: continue
        if best is None or sh.shape[0] * sh.shape[1] < best[0].shape[0] * best[0].shape[1]: best = (sh, sp)
    return best


def preview(world, mid, rendered, out, y0, y1, x0=0, x1=896, loops=8, ms=None, title=None):
    """an MP4 of tile rows y0..y1 (texels; may run past the tile's end: it wraps) at in-game scale (1 px = one 1080 px phone px), the overlays
    drawn over the drawn ground at their frame time (ms per overlay, default 125), `loops` seconds-ish long"""
    tile = load_drawn(mid, world); H = tile.shape[0]
    rows = np.arange(y0, y1) % H
    g = tile[rows, x0:x1]
    G = Image.fromarray((g * 255).round().astype(np.uint8)).resize((int(round((x1 - x0) * S)), int(round((y1 - y0) * S))), Image.BILINEAR).convert('RGBA')
    msl = [(ms[i] if ms else 125) for i in range(len(rendered))]
    tot = int(loops * 1000); step = 125 if not ms else math.gcd(125, *msl)
    step = max(step, 25)
    with tempfile.TemporaryDirectory() as td:
        n = 0
        for t in range(0, tot, step):
            base = G.copy()
            for i, (s, frames, fw, fh, tlx, tly) in enumerate(rendered):
                f = (t // msl[i] + (i * 3)) % F
                for dy in (0, -H * S, H * S):
                    X = int(round(tlx - x0 * S)); Y = int(round(tly + dy - y0 * S))
                    if Y > base.height or Y + fh < 0: continue
                    im = Image.fromarray(frames[f], 'RGBA')
                    bx0, by0 = max(0, -X), max(0, -Y); bx1, by1 = min(fw, base.width - X), min(fh, base.height - Y)
                    if bx1 > bx0 and by1 > by0: base.alpha_composite(im.crop((bx0, by0, bx1, by1)), (X + bx0, Y + by0))
            fr = base.convert('RGB'); w2, h2 = fr.width + fr.width % 2, fr.height + fr.height % 2
            q = Image.new('RGB', (w2, h2), (0, 0, 0)); q.paste(fr, (0, 0)); q.save(f'{td}/f{n:04d}.png'); n += 1
        subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', str(1000 / step), '-i', f'{td}/f%04d.png', '-c:v', 'libx264', '-pix_fmt', 'yuv420p',
                        '-crf', '14', '-r', '40' if step == 25 else str(max(8, int(1000 / step))), out], check=True)
    print(out, G.size, n, 'frames')


def cap_luminance(rendered, cap=.6):
    """WorldBackdropTest's atlas ceiling (AtlasMaxLuminance .66, as drawn: the alpha-weighted mean Rec.709 luminance of an atlas's opaque
    pixels x the sheet's peak alpha): every overlay's frames scaled down (colour only, alpha kept) until its own mean x its peak alpha is
    at most `cap` -- so any sheet of them is too.
    White steam and sparkle glints come out a light grey, as the game's other set-piece art is."""
    out = []
    for s, frames, fw, fh, tlx, tly in rendered:
        st = np.stack(frames).astype(float) / 255; a = st[..., 3]; m = a > .01
        lum = (st[..., :3] @ np.array([.2126, .7152, .0722]))
        mean = float((lum[m] * a[m]).sum() / max(a[m].sum(), 1e-6)) if m.any() else 0.
        drawn = mean * min(1., float(a.max()))
        if drawn > cap:
            k = cap / drawn
            frames = [np.dstack([(fr[..., :3].astype(float) * k).round().astype(np.uint8), fr[..., 3]]) for fr in frames]
        out.append((s, frames, fw, fh, tlx, tly))
    return out
