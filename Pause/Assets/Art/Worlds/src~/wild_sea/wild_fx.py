"""The wild loops' LIFE kinds (Frost v1 / v4, Tide v1 / v4), on top of the shared alive kit (alive_fx.py: smoke, beacon, flash, shimmer,
current, glints, gulls ...): the animals the stories put on the ground, drawn as pixel art at the altitude's own scale (an adult seal ~6
screen px long, a walrus ~8, a bear ~7, its cubs ~4: dots and dashes from up here, read as a haul-out by their number and their stir).
Every kind is 8 frames that loop and holds OPAQUE pixels in every frame (the capture tests check every opaque strip pixel); nothing moves
farther than a few px (the herd stays on its painted floe / bank: the site box is the floe's, the animals never leave it).
    haulout(c, spots, kind)   seals / walrus lying in a pack, a head lifting now and then, one shuffling a pixel
    bears(c, spots)           a sow and her cubs: the sow swings her head, the cubs circle her
    glow(c, ...)              night plankton: cold green-teal pixels brightening and fading along a line or a patch (Tide v4)
    spout(c, ...)             a whale's blow: a puff of white spray at the surface, rising and gone (Frost lead / Tide deep)
    plunge(c, ...)            a gannet folding into a dive: a white bird, a splash ring (Tide)"""
import math, numpy as np
import alive_fx as fx

F = fx.F
SEAL = dict(body=(.20, .19, .20), hi=(.36, .35, .36), head=(.14, .13, .14), L=6, Wd=2)
WALRUS = dict(body=(.46, .34, .28), hi=(.60, .47, .38), head=(.36, .25, .20), L=8, Wd=3, tusk=(.92, .90, .82))
SANDSEAL = dict(body=(.30, .27, .25), hi=(.46, .42, .38), head=(.22, .19, .18), L=6, Wd=2)
KINDS = dict(seal=SEAL, walrus=WALRUS, sandseal=SANDSEAL)


def _put(a, col, x, y, cc, al=1.):
    h, w = a.shape; x, y = int(round(x)), int(round(y))
    if 0 <= x < w and 0 <= y < h: a[y, x] = max(a[y, x], al); col[y, x] = cc


def _animal(a, col, x, y, ang, K, lift=0, shuffle=0):
    """one lying animal: a body of K['Wd'] rows x K['L'] px along `ang`, a lit top row, its head at the front end (raised one px when lifted)"""
    d = (math.cos(ang), math.sin(ang)); n = (-d[1], d[0]); L, Wd = K['L'], K['Wd']
    x += d[0] * shuffle; y += d[1] * shuffle
    for i in range(L):
        for j in range(Wd):
            u = i - L // 2; v = j - Wd // 2
            if (i == 0 or i == L - 1) and (j == 0 or j == Wd - 1) and Wd > 2: continue      # rounded ends
            for e in ((0, 0), (.45, 0), (0, .45)):
                _put(a, col, x + d[0] * u + n[0] * v + e[0], y + d[1] * u + n[1] * v + e[1], K['hi'] if j == 0 else K['body'])
    hx, hy = x + d[0] * (L / 2 + lift), y + d[1] * (L / 2 + lift) - lift
    _put(a, col, hx, hy, K['head'])
    if 'tusk' in K: _put(a, col, hx + d[0], hy + d[1] + 1, K['tusk'])
    _put(a, col, x - d[0] * (L / 2) + n[0], y - d[1] * (L / 2) + n[1] + 1, (0, 0, 0), .3)    # a short shadow


def haulout(c, spots, kind='seal', seed=1):
    """spots: [(x, y, ang_deg)] box fractions -- each animal lies where its spot says; every frame two of them stir: a head lifts for two
    frames, one shuffles forward a px and back"""
    fh, fw = c.shape[:2]; K = KINDS[kind]; rng = np.random.default_rng(seed)
    st = [(int(rng.integers(F)), int(rng.integers(F))) for _ in spots]
    out = []
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3))
        for (x, y, ang), (f0, f1) in zip(spots, st):
            lift = 1 if (f - f0) % F < 2 else 0
            sh = 1 if (f - f1) % F == 3 else 0
            _animal(a, col, x * fw, y * fh, math.radians(ang), K, lift, sh)
        out.append(np.dstack([col, a]))
    return out


def bears(c, spots, seed=2):
    """spots: [(x, y, ang_deg, cubs)] -- a sow lying / standing, her head swinging; her cubs circling her a few px out, one step a frame"""
    fh, fw = c.shape[:2]; S = (.88, .85, .74); Sh = (.66, .62, .52); N = (.10, .09, .09); out = []
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3))
        for k, (x, y, ang, cubs) in enumerate(spots):
            X, Y = x * fw, y * fh; t = math.radians(ang); d = (math.cos(t), math.sin(t)); n = (-d[1], d[0])
            for i in range(7):
                for j in range(3):
                    if (i in (0, 6)) and j != 1: continue
                    u = i - 3; v = j - 1
                    _put(a, col, X + d[0] * u + n[0] * v, Y + d[1] * u + n[1] * v, S if j < 2 else Sh)
            sw = (0, 1, 1, 0, 0, -1, -1, 0)[(f + 3 * k) % F]
            hx, hy = X + d[0] * 4.5 + n[0] * sw, Y + d[1] * 4.5 + n[1] * sw
            _put(a, col, hx, hy, S); _put(a, col, hx + d[0], hy + d[1], N)
            _put(a, col, X - d[0] * 3 + n[0] * 2 + 1, Y - d[1] * 3 + n[1] * 2 + 2, (0, 0, 0), .3)
            for q in range(cubs):
                ph = 2 * math.pi * (f / F + q / max(cubs, 1)) + k
                cx, cy = X + math.cos(ph) * 6.5, Y + math.sin(ph) * 4.5
                e = (math.cos(ph + math.pi / 2), math.sin(ph + math.pi / 2))
                for i in (-1, 0, 1): _put(a, col, cx + e[0] * i, cy + e[1] * i, S if i < 1 else Sh)
                _put(a, col, cx + e[0] * 2, cy + e[1] * 2, N)
        out.append(np.dstack([col, a]))
    return out


def glow(c, color=(.35, .95, .80), path=None, n=26, seed=4, core=1):
    """night plankton (Tide v4): cold green-teal pixels lighting along `path` (box fractions, a polyline) or over the box, each one rising
    and fading over four frames in a wave running down the path; `core` of them stay lit (opaque) in every frame"""
    fh, fw = c.shape[:2]; rng = np.random.default_rng(seed)
    if path is None: pts = [(rng.random(), rng.random()) for _ in range(n)]
    else:
        P = np.array(path, float); seg = np.hypot(*np.diff(P, axis=0).T); cs = np.r_[0, np.cumsum(seg)]; pts = []
        for i in range(n):
            s = (i + rng.random()) / n * cs[-1]; k = min(np.searchsorted(cs, s, 'right') - 1, len(seg) - 1); t = (s - cs[k]) / max(seg[k], 1e-6)
            p = P[k] + (P[k + 1] - P[k]) * t; pts.append((p[0] + (rng.random() - .5) * .08, p[1] + (rng.random() - .5) * .08))
    C = np.array(color); dim = C * .55; out = []
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3))
        for i, (x, y) in enumerate(pts):
            age = (f - int(i * F / max(1, len(pts)) * 3)) % F
            lv = (1., .75, .5, .25, 0, 0, 0, 0)[age] if i >= core else 1.
            if lv <= 0: continue
            X, Y = x * fw, y * fh
            _put(a, col, X, Y, C if lv >= .75 else dim, lv)
            if lv >= .75:
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)): _put(a, col, X + dx, Y + dy, dim, .5)
        out.append(np.dstack([col, np.round(a * 4) / 4]))
    return out


def spout(c, color=(.88, .92, .95), at=(.5, .55), every=0):
    """a whale's blow: a white puff at the surface that rises and spreads for four frames, then a lingering wisp (one px held solid)"""
    fh, fw = c.shape[:2]; X, Y = at[0] * fw, at[1] * fh; out = []
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3)); age = (f - every) % F
        r = (1., 2., 3., 3.5, 4., 0, 0, 0)[age]
        if r:
            yy, xx = np.mgrid[0:fh, 0:fw]; dd = np.hypot(xx - X, (yy - (Y - age * 1.2)) * 1.3)
            m = dd < r; a[m] = (1. if age < 2 else .75 if age < 4 else .5); col[m] = color
        _put(a, col, X, Y, (.55, .62, .66))
        out.append(np.dstack([col, a]))
    return out


def plunge(c, color=(.95, .95, .92), shade=(.55, .55, .52), at=(.5, .5), f0=0):
    """a gannet folding into a dive: wings spread, folded, the splash, the ring spreading; a foam px stays (solid) at the entry"""
    fh, fw = c.shape[:2]; X, Y = at[0] * fw, at[1] * fh; out = []
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3)); age = (f - f0) % F
        if age == 0: fx._bird(a, col, None, X, Y - 4, False, color, shade, span=4)
        elif age == 1: fx._bird(a, col, None, X, Y - 2, True, color, shade)
        elif age == 2:
            for dx, dy in ((0, 0), (1, -1), (-1, -1), (0, -2)): _put(a, col, X + dx, Y + dy, color)
        else:
            r = 1 + (age - 3) * 1.4
            for k in range(16):
                t = 2 * math.pi * k / 16; _put(a, col, X + math.cos(t) * r * 1.3, Y + math.sin(t) * r, color, 1. if age < 5 else .5)
        _put(a, col, X, Y, color, 1.)
        out.append(np.dstack([col, a]))
    return out


fx.KIND.update(haulout=haulout, bears=bears, glow=glow, spout=spout, plunge=plunge)


def flag(c, color=(.92, .40, .16), shade=(.62, .24, .10), pole=(.30, .30, .32), at=(.5, .4)):
    """the buried mast's rag of flag, snapping in the katabatic wind (Frost v4: the wind blows DOWN the picture): the pole tip, and a rag
    two px wide streaming down from it, its tail flicking side to side"""
    fh, fw = c.shape[:2]; X, Y = at[0] * fw, at[1] * fh; out = []
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3))
        _put(a, col, X, Y - 1, pole); _put(a, col, X, Y, pole)
        flick = (0, 1, 1, 0, -1, -1, 0, 1)[f]
        for k in range(1, 5):
            dx = flick * (k - 2) / 2 if k > 2 else 0
            cc = color if k < 3 else shade
            _put(a, col, X + 1 + dx, Y + k, cc); _put(a, col, X + 2 + dx, Y + k, shade if k > 1 else cc)
        out.append(np.dstack([col, a]))
    return out


fx.KIND.update(flag=flag)


def seasmoke(c, color=(.74, .80, .88), srcs=((.15, .5),), wind=(1., -.12), n=3, alpha=.42, seed=3):
    """ARCTIC SEA SMOKE (frost smoke): the open water is far warmer than the air, so thin wisps steam off the surface itself -- low, flat
    streamers born over the water at each src (box fractions, every one ON the water), drawn out downwind (`wind`: the west wind, +x, with a
    slight rise up the picture) and thinning to nothing as they leave the water. Hard-edged: two alpha steps, no airbrush. `n` wisps per
    source, staggered in phase so the water never stops steaming."""
    fh, fw = c.shape[:2]; rng = np.random.default_rng(seed); out = []
    yy, xx = np.mgrid[0:fh, 0:fw].astype(float)
    import scipy.ndimage as nd
    N = nd.gaussian_filter(rng.standard_normal((fh * 2, fw * 3)), (1.2, 2.5), mode='wrap'); N = N / N.std()   # ragged edges, streaked downwind
    ph = [[(k + rng.random() * .5) / n for k in range(n)] for _ in srcs]
    dy0 = [[(rng.random() - .5) * .12 for _ in range(n)] for _ in srcs]
    for f in range(F):
        a = np.zeros((fh, fw))
        for (sx, sy), P, D in zip(srcs, ph, dy0):
            for p, d in zip(P, D):
                t = (f / F + p) % 1.0
                cx = (sx + wind[0] * .62 * t) * fw; cy = (sy + d + wind[1] * .62 * t) * fh
                rx = fw * (.05 + .16 * t); ry = fh * (.035 + .045 * t)
                oy, ox = int(fh * .5 + d * 97) % fh, int(fw + p * 211) % fw            # the wisp carries its own ragged pattern
                e = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
                e = e + .55 * N[(yy.astype(int) - int(cy) + oy) % (fh * 2), (xx.astype(int) - int(cx) + ox) % (fw * 3)]
                lvl = alpha * math.sin(math.pi * min(1., t * 1.15))
                a = np.maximum(a, np.where(e < .45, lvl, np.where(e < 1., lvl * .55, 0.)))
        a = np.round(a / .07) * .07                      # hard steps, not a gradient
        out.append(np.dstack([np.broadcast_to(np.array(color), (fh, fw, 3)) * (a[..., None] > 0), a]))
    return out


fx.KIND.update(seasmoke=seasmoke)
