"""FROST v4 CREVASSE-BAND ENDS (2026-12-03). The shear-margin repaint (wild_sea/frost_v4_margins.py, lrwvkqvz) ended every crevasse band
on a flat, smoothed rectangle: its fade_ends() eased the last ~70 rows of each band to a gaussian of itself and tone() shaded the band in
hard 64-row blocks, all inside the band mask's straight-edged box -- so each end read as a dull slab with ruled edges (the confluence
1040 / 1100 / 1150, the icefall 1860 / 2140, the dead lobe 2730 / 3020). The generator is not re-runnable (its Codex sections are gone
and later passes -- seam pass 2/3, the side-wrap re-join -- were laid on the installed mid), so the ends are repaired here in place, from
the tile's OWN texels only (every output texel is a copy of a texel of the same tile: no blur, no crossfade, no new colour):
  1. band: in each end zone (the last ~80 rows, ragged) the smoothed band is replaced by the band's own crisp texels from deeper in the
     same band (shifted along the band, column-matched to the stream's centre line; the shift is the one whose far edge joins best);
  2. taper: the band is kept only beyond a ragged, pixel-stepped diagonal cut -- it narrows from its open side to a point on its
     pinch side (the side that is darker: the moraine / margin it dies against), ~6..70 rows from the old end;
  3. pinch: near that cut each crevasse (the band's darkest texels) is eroded step by step (1..3 texels), so it narrows and stops
     along its own length instead of being sliced; the texels it gives up take the nearest uncracked band texel of the same piece;
  4. ice: the vacated part (plus a ragged 0..3-texel bite out of the old box edge) is filled from the surrounding ice by a copy from
     the same tile, the translation whose 3-texel ring matches best (never from a band, a protected site or the region itself),
     in two pieces (near the end / near the cut) so each meets its own neighbours.
far / sky (the ground at half size x a gain, as seam_pass3.rederive) are re-derived over the changed texels only (+3 at half size).
Protected texels (seam_sidewrap.protected: live overlays, painted props) are never written or used as a source.
    python3 frost4_crevasse_ends.py [<out dir>]     (once, on the pre-repair tile of ykuvmupr; default: writes the installed Frost v4
                                                     mid / far / sky in place; deterministic)"""
import sys, os, numpy as np
from PIL import Image
from scipy import ndimage as nd
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE); sys.path.insert(0, os.path.join(HERE, '..', 'wild_sea'))
import frost_v4_margins as G
import seam_sidewrap as SW
RES = os.path.normpath(HERE + '/../../../Backgrounds/Resources/Worlds') + '/Frost/Backdrop3/v4/'
H, W = G.H, G.W
SC = np.array([G.sc(y) for y in range(H)]); SCR = np.rint(SC).astype(int)
# (band, end row, dir: +1 the band lies below the end, -1 above). 'T' = the west tributary's band, ending at the confluence.
SPOTS = [('W', 1040, -1), ('E', 1040, -1), ('T', 1100, -1), ('W', 1150, 1), ('E', 1150, 1), ('W', 1860, -1), ('E', 1860, -1),
         ('W', 2140, 1), ('E', 2140, 1), ('E', 2730, -1), ('E', 3020, 1)]
NB = {'W': (-160, -100), 'E': (100, 145)}

def noise(shape, scale, amp, seed):
    """smooth value noise, quantised to whole texels (a pixel-stepped ragged edge)"""
    r = np.random.RandomState(seed); g = r.uniform(-1, 1, (shape[0] // scale + 3, shape[1] // scale + 3))
    z = nd.zoom(g, scale, order=1)[:shape[0], :shape[1]]
    return np.rint(z * amp)

def streaks(shape, ang, long, short, seed):
    """value noise stretched along the crevasses' own direction (ang, degrees from +x, screen coords): en-echelon blobs"""
    r = np.random.RandomState(seed); g = r.uniform(-1, 1, (64, 64))
    yy, xx = np.mgrid[:shape[0], :shape[1]].astype(float); c, s_ = np.cos(np.radians(ang)), np.sin(np.radians(ang))
    u = (xx * c + yy * s_) / long; v = (-xx * s_ + yy * c) / short
    return nd.map_coordinates(g, [v % 63, u % 63], order=1, mode='wrap')

def frame(spot, yy, xx):
    """per texel of the window: depth into the band from its end (rows / texels), across position 0..1 (west / north edge -> 1), and
    the band-source mapping for a shift S along the band"""
    b, ye, dr = spot
    if b in 'WE':
        n0, n1 = NB[b]; n = xx - SCR[yy % H]
        d = dr * (yy - ye); q = (n - n0) / (n1 - n0)
        def src(S):
            ys = (yy + dr * S) % H; return ys, xx - SCR[yy % H] + SCR[ys]
        return d, q, src
    t = np.array(G.trib); e = t[-1]; tg = (t[-1] - t[-6]); tg = tg / np.hypot(*tg); nr = np.array([-tg[1], tg[0]])
    px, py = xx - e[0], yy - e[1]
    d = -(px * tg[0] + py * tg[1]); q = ((px * nr[0] + py * nr[1]) - 6) / 60
    def src(S):
        return np.rint(yy - S * tg[1]).astype(int) % H, np.rint(xx - S * tg[0]).astype(int)
    return d, q, src

def ring_fill(I, V, forbid, win, unknown, rng=(80, 90), ringw=3):
    """copy into V the translation of the tile whose texels on V's ring (known texels only) match best (FFT-correlated over the
    window +-rng); V may not take a forbidden source"""
    from scipy.signal import correlate
    y0, y1, x0, x1 = win
    if not V.any(): return I, None
    Rk = (nd.binary_dilation(V, iterations=ringw) & ~V & ~unknown).astype(np.float64); Vk = V.astype(np.float64)
    rows = np.arange(y0 - rng[0], y1 + rng[0]) % H
    A = I[rows].astype(np.float64); F = forbid[rows].astype(np.float64)
    R = I[np.arange(y0, y1) % H][:, x0:x1].astype(np.float64)
    cnt = correlate(F, Vk, 'valid', method='fft')
    ssd = sum(correlate(A[..., c] ** 2, Rk, 'valid', method='fft') - 2 * correlate(A[..., c], Rk * R[..., c], 'valid', method='fft')
              for c in range(3)) + (Rk[..., None] * R ** 2).sum()
    jx = np.arange(cnt.shape[1]); bad = (cnt > .5) | (np.abs(jx - x0) > rng[1])[None]
    ssd[bad] = np.inf
    i, j = np.unravel_index(np.argmin(ssd), ssd.shape); dy, dx = i - rng[0], j - x0
    if not np.isfinite(ssd[i, j]): return I, None                     # (no clean source that size: pm_fill starts at random)
    vy, vx = np.nonzero(V)
    I[(vy + y0) % H, vx + x0] = I[(vy + y0 + dy) % H, vx + x0 + dx]
    return I, (int(dy), int(dx), round(float(ssd[i, j]) / max(1, Rk.sum()), 1))

def pm_fill(I, V, forbid, win, seed, init=None, rng=(80, 90), hp=3, iters=10):
    """PatchMatch-style refinement of the fill of V (Wexler-like, but every texel takes ONE source texel -- its best patch's centre --
    never an average): each texel of V keeps an offset into the tile; its 7x7 patch (known texels weigh 1, filled ones .5) is compared
    with the source patch; offsets propagate from neighbours and are searched at random in shrinking radii. Sources: never forbidden,
    never in V."""
    y0, y1, x0, x1 = win; r = np.random.RandomState(seed)
    rows = np.arange(y0 - rng[0] - hp, y1 + rng[0] + hp) % H
    A = I[rows].astype(np.float32).copy(); oy = rng[0] + hp - y0                       # window row of tile row y: y + oy
    Vl = np.zeros(A.shape[:2], bool); vy, vx = np.nonzero(V); vy = vy + y0 + oy; vx = vx + x0; Vl[vy, vx] = True
    okc = ~forbid[rows] & ~Vl
    okc[:hp] = okc[-hp:] = False; okc[:, :hp] = okc[:, -hp:] = False
    wgt = np.where(Vl, .5, 1.).astype(np.float32)
    ky, kx = np.mgrid[-hp:hp + 1, -hp:hp + 1]; ky = ky.ravel(); kx = kx.ravel()
    n = len(vy)
    def dist(sy, sx, sel=slice(None)):
        py, px = vy[sel][:, None] + ky, vx[sel][:, None] + kx
        P = A[py, px]; Q = A[sy[:, None] + ky, sx[:, None] + kx]
        return (((P - Q) ** 2).sum(-1) * wgt[py, px]).sum(1)
    def valid(sy, sx):
        ok = (sy >= 0) & (sy < A.shape[0]) & (sx >= 0) & (sx < W) & (np.abs(sx - vx) <= rng[1]) & (np.abs(sy - vy) <= rng[0])
        o = np.zeros(n, bool); o[ok] = okc[sy[ok], sx[ok]]; return o
    if init is None: init = (0, 0)
    sy = vy + init[0]; sx = vx + init[1]
    bad = ~valid(sy, sx)
    while bad.any():                                                                   # (any invalid start: a random valid source)
        ty = vy[bad] + r.randint(-rng[0], rng[0] + 1, bad.sum()); tx = vx[bad] + r.randint(-rng[1], rng[1] + 1, bad.sum())
        tt = np.zeros(n, bool); tt[bad] = True
        sy2, sx2 = sy.copy(), sx.copy(); sy2[bad] = ty; sx2[bad] = tx; v = valid(sy2, sx2) & bad
        sy[v] = sy2[v]; sx[v] = sx2[v]; bad &= ~v
    A[vy, vx] = A[sy, sx]; D = dist(sy, sx)
    idx = -np.ones(A.shape[:2], int); idx[vy, vx] = np.arange(n)
    for it in range(iters):
        for (ny, nx) in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            j = idx[vy + ny, vx + nx]; has = j >= 0
            cy = np.where(has, sy[np.maximum(j, 0)] - ny, sy); cx = np.where(has, sx[np.maximum(j, 0)] - nx, sx)
            v = valid(cy, cx) & has
            if v.any():
                d2 = np.full(n, np.inf, np.float32); d2[v] = dist(cy[v], cx[v], v); b = d2 < D
                sy[b], sx[b], D[b] = cy[b], cx[b], d2[b]
        rad = max(rng)
        while rad >= 1:
            cy = sy + r.randint(-rad, rad + 1, n); cx = sx + r.randint(-rad, rad + 1, n); v = valid(cy, cx)
            if v.any():
                d2 = np.full(n, np.inf, np.float32); d2[v] = dist(cy[v], cx[v], v); b = d2 < D
                sy[b], sx[b], D[b] = cy[b], cx[b], d2[b]
            rad //= 2
        A[vy, vx] = A[sy, sx]; D = dist(sy, sx)
    I[(vy - oy) % H, vx] = A[vy, vx]
    return I, round(float(D.mean()) / len(ky), 1)

def repair(I, spot, forbid_all, prot, seed):
    b, ye, dr = spot
    if b in 'WE':
        n0, n1 = NB[b]; cx = SCR[ye]
        x0, x1 = max(0, cx + n0 - 30), min(W, cx + n1 + 30)
        y0, y1 = (ye - 16, ye + 200) if dr > 0 else (ye - 199, ye + 17)
        Lt, d0 = (110 if b == "W" else 95), 6; Dz = d0 + Lt + 40
    else:
        x0, x1, y0, y1 = 150, 420, 900, 1160
        Lt, d0 = 90, 6; Dz = d0 + Lt + 40
    yy, xx = np.mgrid[y0:y1, x0:x1]
    m = G_MASK[yy % H, xx]
    d, q, src = frame(spot, yy, xx)
    inb = m & (q > -.1) & (q < 1.1) & (d > -12)
    if b == 'T': inb &= (yy < 1112) & (xx < 340)      # the tributary's piece only (not the main west band beside it)
    # pinch side: the darker of the two strips just outside the band's sides over the zone
    L = I[yy % H, xx] @ np.array([.2126, .7152, .0722])
    zone = (d >= 0) & (d < Dz)
    qp = 1 - q if b == 'E' or b == 'T' else q       # 0 at the pinch side: the margin's OUTER edge (the plateau side), so the field
                                                    # draws back toward the slow ice and the fast stream ice closes in behind it
    # the frontier: a pinch toward one side, broken into en-echelon fragments along the crevasses' own direction (45 deg up-glacier:
    # up-right on the west margin, up-left on the east), so the field thins out crevasse group by crevasse group
    ang = -45 if b in 'WT' else -135
    j = 24 * streaks(d.shape, ang, 10, 4, seed) + 10 * streaks(d.shape, ang + 20, 5, 3, seed + 9) + noise(d.shape, 3, 1.5, seed + 5)
    zone_r = inb & (d < Dz + noise(d.shape, 7, 4, seed + 1))
    T = zone_r & (d > d0 + Lt * np.clip(qp, 0, 1) ** 1.3 + j)
    T = nd.binary_opening(T, iterations=1) & zone_r                     # (no one-texel whiskers)
    lab, nl = nd.label(T); sz = nd.sum(T, lab, range(1, nl + 1))
    T &= np.isin(lab, 1 + np.nonzero(sz >= 40)[0])                      # (no crumbs)
    T |= zone_r & (d > d0 + Lt + 32)                                    # (the band itself stays whole past the frontier)
    # 1. crisp band from deeper in the band: the shift whose far edge (the rows just past the zone) joins best
    edge = inb & (d >= Dz + 4) & (d < Dz + 10)
    best = None
    for S in range(Dz + 10, Dz + 200, 2):
        ys, xs = src(S)
        if (xs < 0).any() or (xs >= W).any(): continue
        ok = G_MASK[ys, np.clip(xs, 0, W - 1)]
        if ok[zone_r].mean() < .97 or prot[ys, np.clip(xs, 0, W - 1)][zone_r].any(): continue
        ey, ex = src(S - 7)
        c = np.abs(I[ey[edge], ex[edge]] - I[yy[edge] % H, xx[edge]]).mean() if edge.any() else 0
        if best is None or c < best[0]: best = (c, S)
    S = best[1]; ys, xs = src(S)
    B = I[ys, np.clip(xs, 0, W - 1)].copy()          # the band's own texels, mapped onto the window
    # 3. pinch: erode the crevasses (darkest texels) near the cut
    LB = B @ np.array([.2126, .7152, .0722]); crev = LB < 6.5
    tdist = nd.distance_transform_edt(T)            # texels from the cut (or the window edge)
    core = nd.distance_transform_edt(crev)
    need = np.clip((14 - tdist) / 4, 0, 4)          # within ~14 texels of the cut a crevasse loses up to 3 rims
    drop = T & crev & (core <= need)
    keep = ~crev | drop
    _, (iy, ix) = nd.distance_transform_edt(~(~crev & T), return_indices=True)
    B2 = B.copy(); B2[drop] = B[iy[drop], ix[drop]]
    out = I.copy()
    sel = T & ~prot[yy % H, xx]
    out[yy[sel] % H, xx[sel]] = B2[sel]
    # 4. the vacated part + a ragged bite out of the old box edge, filled from the surrounding ice in two pieces
    V0 = zone_r & ~T
    bite = noise(d.shape, 5, 3, seed + 2) + 3.5                         # 0..6 texels past the old box edge and its end, ragged
    dark = (L < 6.5) & ~m & (d >= 0)                # (the bite never eats a moraine: a long dark run beside the band)
    lab, nl = nd.label(dark, structure=np.ones((3, 3))); sz = nd.sum(dark, lab, range(1, nl + 1))
    dark = np.isin(lab, 1 + np.nonzero(sz >= 120)[0])
    V = V0 | (nd.distance_transform_edt(~V0) <= bite) & ~T & ~nd.binary_dilation(dark, iterations=1) & (d < Dz) & (d > -9 + noise(d.shape, 4, 4, seed + 3))
    V &= ~prot[yy % H, xx]
    forbid = forbid_all | ~STREAM; forbid[yy[V] % H, xx[V]] = True
    info = []
    mid = d0 + Lt * .45
    p1, p2 = V & (d < mid), V & (d >= mid)
    out, i1 = ring_fill(out, p1, forbid, (y0, y1, x0, x1), p2)
    out, i2 = ring_fill(out, p2, forbid, (y0, y1, x0, x1), np.zeros_like(V))
    vy, vx = np.nonzero(V); a = p1[vy, vx]
    init = (np.where(a, i1[0] if i1 else 0, i2[0] if i2 else 0), np.where(a, i1[1] if i1 else 0, i2[1] if i2 else 0))
    out, i3 = pm_fill(out, V, forbid, (y0, y1, x0, x1), seed, init); info = [i1, i2, i3]
    print(spot, 'band shift', S, 'band', int(sel.sum()), 'ice', int(V.sum()), info)
    return out

def bridge(I, a, b, dy):
    """the confluence's medial moraine, which the old box swallowed between the tributary's lateral (ending ~(355,1145)) and the
    medial line below (from ~(379,1182)): laid along that path from the line's own texels dy rows further down it (each source row's
    darkest run is its centre; a texel is taken in the core (+-3) or where it is darker, so the rim stays speckled)"""
    Lr = lambda r: r @ np.array([.2126, .7152, .0722])
    for y in range(a[1], b[1] + 1):
        xc = int(round(a[0] + (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1])))
        ys = y + dy; row = I[ys]; c0 = xc + 2
        seg = nd.uniform_filter1d(Lr(row[c0 - 12:c0 + 22]), 5); sc_ = c0 - 12 + int(seg.argmin())
        for k in range(-5, 6):
            src = row[sc_ + k]; tgt = I[y, xc + k]
            if abs(k) <= 3 or Lr(src) < Lr(tgt): I[y, xc + k] = src
    return I

G_MASK = STREAM = None
def stream_ice():
    """where the vacated band takes its ice from: the fast ice of the stream (and the tributary) between its margins -- not the
    plateau, the icefall's seracs or the dead lobe"""
    yy, xx = np.mgrid[0:H, 0:W]
    m = np.abs(xx - SCR[yy]) < 92
    m[1852:2150] = False
    from PIL import ImageDraw
    t = Image.new('L', (W, H), 0); ImageDraw.Draw(t).line([tuple(p) for p in G.trib], fill=255, width=1)
    m |= (nd.distance_transform_edt(np.asarray(t) == 0) < 50) & (yy > 600)
    return m

def main(outdir=None):
    global G_MASK, STREAM
    G_MASK = G.mask(); STREAM = stream_ice()
    mid = RES + 'mid.png'; im = Image.open(mid); O = np.asarray(im.convert('RGB')).astype(np.float32)
    prot = SW.protected('Frost', 4)
    Lm = O @ np.array([.2126, .7152, .0722], np.float32)
    flat = np.sqrt(np.maximum(nd.uniform_filter(Lm ** 2, 9) - nd.uniform_filter(Lm, 9) ** 2, 0)) < 2.0   # (the frozen lake's flat ice
    forbid = nd.binary_dilation(G_MASK, iterations=3) | prot | nd.binary_dilation(flat, iterations=4)   #  is no source for crevassed ice)
    I = O.copy()
    for k, sp in enumerate(SPOTS): I = repair(I, sp, forbid, prot, 11 + 7 * k)
    I = bridge(I, (355, 1145), (379, 1182), 60)
    new = np.clip(np.rint(I), 0, 255).astype(np.uint8)
    pal = {tuple(c) for c in np.unique(O.reshape(-1, 3).astype(np.uint8), axis=0)}
    assert all(tuple(c) in pal for c in np.unique(new.reshape(-1, 3), axis=0)), 'a new colour'
    od = outdir or RES; os.makedirs(od, exist_ok=True)
    Image.fromarray(new, 'RGB').save(od + '/mid.png', optimize=True)
    ch = np.abs(new.astype(np.float32) - O).sum(-1) > 0
    chh = nd.binary_dilation(ch.reshape(H // 2, 2, W // 2, 2).any((1, 3)), iterations=3)
    print('changed', int(ch.sum()), 'texels in rows', np.nonzero(ch.any(1))[0].min(), '..', np.nonzero(ch.any(1))[0].max())
    for Lr in ('far', 'sky'):                        # seam_pass3.rederive: the ground at half size x its gain, changed rows only
        F = Image.open(RES + Lr + '.png'); Fa = np.asarray(F).copy()
        o = np.asarray(Image.fromarray(O.astype(np.uint8)).resize((F.width, F.height), Image.LANCZOS)).astype(np.float32)
        k = (o * Fa[..., :3]).sum() / (o * o).sum()
        n = np.asarray(Image.fromarray(new).resize((F.width, F.height), Image.LANCZOS)).astype(np.float32)
        Fa[chh, :3] = np.clip(np.rint(n[chh] * k), 0, 255).astype(np.uint8)
        Image.fromarray(Fa, F.mode).save(od + '/' + Lr + '.png', optimize=True); print('re-derived', Lr, int(chh.sum()), 'texels, gain %.3f' % k)

if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else None)
