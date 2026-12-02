"""SEAM RECUT (2026-12-02, the stitch-seam vet; seam_audit.py finds them): a straight stitch join inside a ground loop re-joined from the
tile's OWN texels, no paint, no blur. Two ways, both whole-texel (the world's finished palette and grid stay exactly as they are):
  quilt(): one strip of the same tile from elsewhere, whose top rows match the art above the band and whose bottom rows the art below,
           pasted over the band and joined on minimum-difference cuts (top, bottom and -- for a part-width band -- both sides);
  recut(): a strip continuing the texture ABOVE and one continuing the texture BELOW (each matched at its own end only) meet on a
           minimum-difference cut through the band, wobbled by smooth noise so the new edge is never ruler-straight -- for joins where
           the two sections' textures differ (young ice against pack ice, a cloud deck, a canopy).
Features with a story (a dyke, a crevasse, a building) are not for this: repaint those (Codex, the window with the art above and below
kept) and paste only the box back on cuts, quantized to the tile's own colours. Rows wrap (the loop).
    from seam_recut import recut, quilt_search, quilt_apply"""
import numpy as np

def dp_cut(e):
    """e (h, w) cost; returns y[x]: a connected left-to-right path of minimum total cost (one row per column, steps of <= 1)"""
    h, w = e.shape; c = e.copy()
    for x in range(1, w):
        p = c[:, x - 1]; best = np.minimum(p, np.minimum(np.r_[np.inf, p[:-1]], np.r_[p[1:], np.inf])); c[:, x] += best
    y = np.zeros(w, int); y[-1] = int(c[:, -1].argmin())
    for x in range(w - 2, -1, -1):
        lo = max(0, y[x + 1] - 1); hi = min(h, y[x + 1] + 2); y[x] = lo + int(c[lo:hi, x].argmin())
    return y

def rows(I, a, n): return I[(a + np.arange(n)) % I.shape[0]]

def quilt_search(I, ya, n, xa, xb, o=10, sx_range=range(-32, 33, 2), exclude=200, stride=2, allow=None):
    """best source (sy, sx) for a patch of n rows at ya, cols xa..xb: cost = SSD of its top o rows vs the tile's rows ya..ya+o and its bottom o
    rows vs ya+n-o..ya+n (the art the patch must join). allow(sy) -> bool filters source rows."""
    H, W = I.shape[:2]
    cols = np.arange(xa, xb, stride) % W
    tgt = np.concatenate([rows(I, ya, o), rows(I, ya + n - o, o)], 0)[:, cols].reshape(2 * o, -1)       # (2o, k)
    offs = np.r_[np.arange(o), n - o + np.arange(o)]
    best = (np.inf, 0, 0)
    for sx in sx_range:
        S = I[:, (cols + sx) % W].reshape(H, -1)                                  # (H, k): row k of the shifted tile
        s2 = (S * S).sum(1); t2 = (tgt * tgt).sum(1)
        D = t2[:, None] + s2[None, :] - 2 * tgt @ S.T                              # (2o, H): dist of target row r to tile row k
        cost = np.zeros(H)
        for i, r in enumerate(offs): cost += np.roll(D[i], -r)                     # cost[sy] = sum_r D[r, sy + r]
        d = np.minimum(np.abs(np.arange(H) - ya) % H, H - np.abs(np.arange(H) - ya) % H)
        cost[d < exclude] = np.inf
        if allow is not None: cost[[not allow(k) for k in range(H)]] = np.inf
        k = int(cost.argmin())
        if cost[k] < best[0]: best = (float(cost[k]), k, sx)
    return best

def quilt_apply(I, ya, n, xa, xb, sy, sx, o=10, m=12):
    """paste rows sy.. (cols shifted by sx) over rows ya..ya+n, cols xa..xb, joined on DP cuts: top / bottom in the o-row overlaps,
    left / right in m-col margins (none when the patch spans the full width). Returns the new tile and the patch mask."""
    H, W = I.shape[:2]; full = (xb - xa) >= W
    cols = np.arange(xa, xb) % W
    T = rows(I, ya, n)[:, cols]; P = rows(I, sy, n)[:, (cols + sx) % W]
    e = ((T - P) ** 2).sum(-1)
    mask = np.ones((n, len(cols)), bool)
    yt = dp_cut(e[:o]); yb = dp_cut(e[n - o:]) + n - o
    r = np.arange(n)[:, None]
    mask &= (r >= yt[None]) & (r < yb[None])
    if not full:
        xl = dp_cut(e[:, :m].T); xr = dp_cut(e[:, -m:].T) + len(cols) - m
        c = np.arange(len(cols))[None]
        mask &= (c >= xl[:, None]) & (c < xr[:, None])
    out = I.copy(); R = (ya + np.arange(n)) % H
    blk = out[R][:, cols]; blk[mask] = P[mask]
    tmp = out[R]; tmp[:, cols] = blk; out[R] = tmp
    return out, mask

def search_side(I, ya, n, xa, xb, side, o=10, sx_range=range(-32, 33, 2), exclude=200, stride=2, allow=None):
    """like search, but only one end must match: side 'top' (rows ya..ya+o) or 'bottom' (rows ya+n-o..ya+n)"""
    H, W = I.shape[:2]
    cols = np.arange(xa, xb, stride) % W
    off0 = 0 if side == 'top' else n - o
    tgt = rows(I, ya + off0, o)[:, cols].reshape(o, -1)
    best = (np.inf, 0, 0)
    for sx in sx_range:
        S = I[:, (cols + sx) % W].reshape(H, -1)
        D = (tgt * tgt).sum(1)[:, None] + (S * S).sum(1)[None, :] - 2 * tgt @ S.T
        cost = np.zeros(H)
        for i in range(o): cost += np.roll(D[i], -(off0 + i))
        d = np.abs(np.arange(H) - ya) % H; d = np.minimum(d, H - d)
        cost[d < exclude] = np.inf
        if allow is not None: cost[[not allow(k) for k in range(H)]] = np.inf
        k = int(cost.argmin())
        if cost[k] < best[0]: best = (float(cost[k]), k, sx)
    return best

def recut(I, ys, h, xa, xb, o=10, m=12, rough=1.0, seed=3, srcA=None, srcB=None, **kw):
    """re-join texture A (above row ys) and B (below) on an irregular minimum-difference cut: a strip continuing A (its top rows match the
    art above the band) and one continuing B (bottom rows match the art below) meet on a DP path through the band (plus a smooth random
    wobble of strength `rough`, so the edge is never ruler-straight). Whole texels, no blending."""
    H, W = I.shape[:2]; ya = ys - h; n = 2 * h; full = (xb - xa) >= W
    cols = np.arange(xa, xb) % W
    if srcA is None: _, sa, xa_ = search_side(I, ya, n, xa, xb, 'top', o=o, **kw)
    else: sa, xa_ = srcA
    if srcB is None: _, sb, xb_ = search_side(I, ya, n, xa, xb, 'bottom', o=o, **kw)
    else: sb, xb_ = srcB
    T = rows(I, ya, n)[:, cols].astype(np.float32)
    PA = rows(I, sa, n)[:, (cols + xa_) % W].astype(np.float32); PB = rows(I, sb, n)[:, (cols + xb_) % W].astype(np.float32)
    r = np.arange(n)[:, None]
    yt = dp_cut(((T[:o] - PA[:o]) ** 2).sum(-1)); yb = dp_cut(((T[n - o:] - PB[n - o:]) ** 2).sum(-1)) + n - o
    e = ((PA - PB) ** 2).sum(-1)
    from scipy.ndimage import gaussian_filter
    rng = np.random.default_rng(seed); noise = gaussian_filter(rng.standard_normal(e.shape), (3, 6)); noise /= noise.std() + 1e-9
    e = e + rough * e.mean() * noise
    lo, hi = o + 2, n - o - 2
    e[:lo] = np.inf; e[hi:] = np.inf; e = np.where(np.isinf(e), 1e12, e)
    yc = dp_cut(e)
    new = np.where((r < yc[None])[..., None], PA, PB)
    mask = (r >= yt[None]) & (r < yb[None])
    if not full:
        ed = ((T - new) ** 2).sum(-1)
        xl = dp_cut(ed[:, :m].T); xr = dp_cut(ed[:, -m:].T) + len(cols) - m
        c = np.arange(len(cols))[None]; mask &= (c >= xl[:, None]) & (c < xr[:, None])
    out = I.copy(); R = (ya + np.arange(n)) % H
    blk = out[R].astype(np.float32); sub = blk[:, cols]; sub[mask] = new[mask]; blk[:, cols] = sub; out[R] = blk
    return out, dict(srcA=(sa, xa_), srcB=(sb, xb_))
