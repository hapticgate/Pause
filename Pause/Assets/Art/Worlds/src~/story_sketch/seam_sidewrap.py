"""SIDE-WRAP SEAM (2026-12-02, stitch-seam vet pass 2): every ground loop (Backdrop3/v<n>/mid.png) also repeats ACROSS (BackdropTile.Layout:
TileZoom .98 of 1.02 x the view, three columns), so its right edge meets its left edge. Pass 1 found that join stepping (Tide v1 / v4 a
full-height line, Desert 5x, Frost 4x). The repair, from the tile's OWN texels only (no blur, no new colour; BackdropSeamTest checks it):
  1. tone(): the low-frequency shade step across the wrap (the mean colour of the strips either side, smoothed down the loop) is handed
     over by an additive ramp fading out over R columns each side; every shifted texel is snapped to the nearest colour the tile has.
  2. fix(): the tile is rolled so the wrap sits mid-tile and transposed, and the band +-h around it is re-laid segment by segment (L rows,
     ov overlap) from strips found elsewhere in the same tile (FFT-matched: both ends -> 'quilt', or one strip per side meeting on a
     wobbled minimum-difference cut -> 'recut'), each joined to its neighbours on DP cuts; source strips are not reused and never carry a
     colour absent from the wrap's own neighbourhood. The band runs through the loop's top / bottom join, so the corners match too.
  Protected texels (the live overlays' sites, the alive spots / nests, and the keep-outs of PAINTED PROPS -- not terrain keep-outs) are
  never replaced, never shaded and never used as a source.
    python3 seam_sidewrap.py <World> <v> [toneR=96]     (writes the tile in place)"""
import sys, os, json, glob
import numpy as np
from numpy.fft import rfft2, irfft2
from scipy.ndimage import gaussian_filter, binary_dilation
from scipy.ndimage import gaussian_filter1d
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from seam_recut import dp_cut

class Corr:
    def __init__(s, T, bad):
        s.T = T; s.Hh, s.Ww = T.shape[:2]
        s.F = [rfft2(T[..., c]) for c in range(3)]; s.F2 = rfft2((T * T).sum(-1)); s.FB = rfft2(bad.astype(np.float32))
        g = np.abs(np.diff(T, axis=0, append=T[:1])).sum(-1) + np.abs(np.diff(T, axis=1, append=T[:, :1])).sum(-1)
        s.G = g; s.FG = rfft2(g)
    def corr(s, F, K):
        Kp = np.zeros((s.Hh, s.Ww), np.float32); Kp[:K.shape[0], :K.shape[1]] = K
        return irfft2(np.conj(rfft2(Kp)) * F, s=(s.Hh, s.Ww))
    def cost(s, Mw, Tg):
        """cost[sy, cx] = sum Mw (T[sy+r, cx+j] - Tg[r, j])^2 (circular), and the protected texels under the patch footprint"""
        c = s.corr(s.F2, Mw) + (Mw[..., None] * Tg * Tg).sum()
        for ch in range(3): c -= 2 * s.corr(s.F[ch], Mw * Tg[..., ch])
        bad = s.corr(s.FB, np.ones(Mw.shape, np.float32))
        return c, bad
    def stats(s, shape):
        K = np.ones(shape, np.float32) / (shape[0] * shape[1])
        return s.corr(s.FG, K), [s.corr(s.F[ch], K) for ch in range(3)]

def fix(I, prot, rare=True, h=32, L=256, ov=64, o=8, m=12, ex=40, rough=1.0, seed=5, log=print, force=None, wi=0., lg=1.0, lc=1.0):
    H, W = I.shape[:2]; c0 = W // 2
    R = np.roll(I.astype(np.float32), c0, 1); P0 = np.roll(prot, c0, 1)
    T = np.ascontiguousarray(R.transpose(1, 0, 2)); PT = np.ascontiguousarray(P0.T)      # (W, H)
    n = 2 * h; ya = c0 - h
    badsrc = PT.copy()
    if rare:
        q = (I.astype(np.int32) // 12); key = q[..., 0] * 4096 + q[..., 1] * 64 + q[..., 2]
        near = np.unique(np.concatenate([key[:, :96].ravel(), key[:, -96:].ravel()]))
        rr = ~np.isin(key, near); rr = np.roll(rr, c0, 1).T
        badsrc |= binary_dilation(rr, iterations=2)
    C = Corr(T, binary_dilation(badsrc, iterations=2))
    # allowed source rows: the patch [sy, sy+n) clear of the band (+ ex)
    d = (np.arange(W) - ya) % W
    okrow = np.array([all(min(abs(((sy + r) - c0 + W // 2) % W - W // 2), 999) > h + ex for r in (0, n - 1)) and
                      not (((sy - (c0 - h - ex)) % W) < n + 2 * h + 2 * ex) for sy in range(W)])
    done = np.zeros(H, bool); out = T.copy(); step = L - ov; segs = int(np.ceil(H / step)); info = []
    rng = np.random.default_rng(seed); used = np.zeros((W, H), bool)
    for k in range(segs):
        s0 = k * step; cols = (s0 + np.arange(L)) % H
        Tg = out[ya:ya + n][:, cols]
        lefto = done[cols[:ov]].all(); righto = done[cols[-ov:]].all()
        base = np.zeros((n, L), np.float32)
        if lefto: base[:, :ov] = 1
        if righto: base[:, -ov:] = 1
        def mk(top, bot):
            M = np.maximum(base, wi)
            if top: M[:o] = 1
            if bot: M[n - o:] = 1
            return M
        res = {}
        Gp, Cp = C.stats((n, L))
        Gt = C.G[ya:ya + n][:, cols].mean(); Ct = Tg.reshape(-1, 3).mean(0)
        pen = lg * (Gp - Gt) ** 2 + lc * sum((Cp[ch] - Ct[ch]) ** 2 for ch in range(3))
        for name, (tp, bt) in {'quilt': (1, 1), 'A': (1, 0), 'B': (0, 1)}.items():
            M = mk(tp, bt); cst, bad = C.cost(M, Tg)
            cst = np.where(okrow[:, None] & (bad < .5) & ~used, cst / max(1, M.sum()) + pen, np.inf)
            j = np.unravel_index(np.argmin(cst), cst.shape); res[name] = (float(cst[j]), j)
        mode = force or ('quilt' if res['quilt'][0] <= 1.4 * (res['A'][0] + res['B'][0]) / 2 else 'recut')
        def patch(j): sy, cx = j; return T[(sy + np.arange(n)) % W][:, (cx + np.arange(L)) % H]
        if mode == 'quilt': Pn = patch(res['quilt'][1])
        else:
            PA, PB = patch(res['A'][1]), patch(res['B'][1])
            e = ((PA - PB) ** 2).sum(-1)
            nz = gaussian_filter(rng.standard_normal(e.shape), (3, 8)); nz /= nz.std() + 1e-9
            e = e + rough * (e.mean() + 1) * nz; lo, hi = o + 2, n - o - 2
            e[:lo] = 1e12; e[hi:] = 1e12; yc = dp_cut(e)
            Pn = np.where((np.arange(n)[:, None] < yc[None])[..., None], PA, PB)
        err = ((Tg - Pn) ** 2).sum(-1); r = np.arange(n)[:, None]; cc = np.arange(L)[None]
        yt = dp_cut(err[:o]); yb = dp_cut(err[n - o:]) + n - o
        mask = (r >= yt[None]) & (r < yb[None])
        if lefto: xl = dp_cut(err[:, :ov].T); mask &= cc >= xl[:, None]
        if righto: xr = dp_cut(err[:, -ov:].T) + L - ov; mask &= cc < xr[:, None]
        mask &= ~PT[ya:ya + n][:, cols]
        blk = out[ya:ya + n][:, cols]; blk[mask] = Pn[mask]; out[ya:ya + n, cols] = blk
        done[cols] = True
        for nm in (['quilt'] if mode == 'quilt' else ['A', 'B']):
            sy, cx = res[nm][1]
            used[np.ix_((sy + np.arange(-n, n)) % W, (cx + np.arange(-L, L)) % H)] = True
        info.append((k, mode, round(res['quilt'][0]), round(res['A'][0]), round(res['B'][0])))
    log(' '.join(f'{k}:{md[0]}' for k, md, *_ in info))
    R2 = out.transpose(1, 0, 2); return np.roll(R2, -c0, 1), info

def step(I, s=24, sig=64):
    L = I[:, -s:].mean(1); R = I[:, :s].mean(1)
    return gaussian_filter1d(R - L, sig, axis=0, mode='wrap')            # (H, 3): right-edge-strip minus left... (col0 side - col W-1 side)
def apply(I, prot=None, R=128, s=24, sig=64, k=1.0):
    I = I.astype(np.float32); H, W = I.shape[:2]
    D = step(I, s, sig) * k                                            # col-0 side is brighter by D
    x = np.arange(W).astype(np.float32)
    dl = x; dr = W - 1 - x                                             # distance from the wrap on each side
    wl = np.clip(1 - dl / R, 0, 1); wr = np.clip(1 - dr / R, 0, 1)
    wl = wl * wl * (3 - 2 * wl); wr = wr * wr * (3 - 2 * wr)
    shift = -.5 * D[:, None, :] * wl[None, :, None] + .5 * D[:, None, :] * wr[None, :, None]
    if prot is not None: shift[prot] = 0
    J = I + shift
    ch = np.abs(shift).sum(-1) > .75
    pal = np.unique(I.reshape(-1, 3).astype(np.int32), axis=0).astype(np.float32)
    _, idx = cKDTree(pal).query(J[ch], k=1)
    O = I.copy(); O[ch] = pal[idx]
    return O, D

RES = os.path.normpath(os.path.dirname(os.path.abspath(__file__)) + '/../../../Backgrounds/Resources/Worlds') + '/'
PROPS = {'domes', 'geoplant', 'tug', 'oldtown', 'northsuburb', 'southsuburb', 'volcano', 'hullhaven', 'beasts'}
LIVE = {'overlays', 'spots', 'nests', 'roosts', 'circles'}
def protected(w, v, H=4096, W=896, pad=8):
    M = np.zeros((H, W), bool); yy, xx = np.mgrid[0:H, 0:W]
    for f in glob.glob(f'{RES}{w}/Backdrop3/v{v}/*.json'):
        try: d = json.load(open(f))
        except Exception: continue
        def walk(o, key=''):
            if isinstance(o, dict):
                if 'x' in o and 'y' in o and key != 'sprites' and isinstance(o['x'], (int, float)):
                    r = max(float(o.get('r', 0) or 0), float(o.get('w', 0) or 0) / 2, float(o.get('h', 0) or 0) / 2, 16)
                    if key in LIVE or (key == 'keepouts' and o.get('kind') in PROPS and r <= 130):
                        R = (r * .6 if key == 'keepouts' else r) + pad
                        dx = np.minimum(np.abs(xx - o['x']), W - np.abs(xx - o['x'])); dy = np.minimum(np.abs(yy - o['y']), H - np.abs(yy - o['y']))
                        M[:] |= dx * dx + dy * dy <= R * R
                for k, x in o.items():
                    if k != 'sprites': walk(x, k)
            elif isinstance(o, list):
                for x in o: walk(x, key)
        walk(d)
    return M

if __name__ == '__main__':
    from PIL import Image
    w, v = sys.argv[1], int(sys.argv[2]); R = int(sys.argv[3]) if len(sys.argv) > 3 else 96
    p = f'{RES}{w}/Backdrop3/v{v}/mid.png'; im = Image.open(p); I = np.asarray(im.convert('RGB')).astype(np.float32)
    P = protected(w, v)
    if R: I, _ = apply(I, P, R=R)
    O, _ = fix(I, P, h=16, o=6, ex=24)
    O = np.clip(np.rint(O), 0, 255).astype(np.uint8)
    out = Image.fromarray(np.dstack([O, np.asarray(im)[..., 3]]), 'RGBA') if im.mode == 'RGBA' else Image.fromarray(O, im.mode)
    out.save(p, optimize=True)
