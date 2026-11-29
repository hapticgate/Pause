"""Source cells of an elite: the flameless hull, the flame mask, the flame ramp, the lights cell, the nozzles."""
import json, os
import numpy as np
from PIL import Image
from scipy import ndimage
RES = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'Resources'))

def world_of(key): return key.split('_')[0]

def elite(key):
    W = world_of(key).capitalize()
    d = json.load(open(f'{RES}/Elites/Defs/{key}.json'))
    c = d['cells']; C = d.get('cellPixels', 384)
    a = np.array(Image.open(f'{RES}/Elites/{W}/{key}.png').convert('RGBA'))
    lp = f'{RES}/Elites/{W}/{key}_lights.png'
    L = np.array(Image.open(lp).convert('RGBA')) if os.path.exists(lp) else None
    cell = lambda arr, i: arr[:, i * C:(i + 1) * C].copy()
    fl = [cell(a, i) for i in c['flight']]
    parked = cell(a, c['parked'])
    base = fl[0]
    # the flame: anything drawn in a flight cell outside the parked hull's silhouette, below the hull's mid line,
    # plus what differs between flight cells
    sil = ndimage.binary_closing(parked[..., 3] > 24, iterations=2)
    flame = np.zeros(base.shape[:2], bool)
    for f in fl:
        flame |= (f[..., 3] > 0) & ~sil
    for f in fl[1:]:
        flame |= np.abs(f.astype(int) - base.astype(int)).max(-1) > 12
    ys = np.nonzero(sil.any(1))[0]
    flame[:int(ys[0] + (ys[-1] - ys[0]) * .45)] = False
    # grow into the bells' glow: base pixels coloured like the drawn flame, touching it, in the lower hull
    fp = np.concatenate([f[flame & (f[..., 3] > 128)] for f in fl])[:, :3].astype(float)
    pal = fp[np.random.RandomState(0).choice(len(fp), min(400, len(fp)), replace=False)]
    rgb = base[..., :3].astype(float)
    near = np.zeros(flame.shape, bool)
    for k in range(0, len(pal), 50):
        dd = np.sqrt(((rgb[..., None, :] - pal[None, None, k:k + 50]) ** 2).sum(-1)).min(-1)
        near |= dd < 34
    near &= base[..., 3] > 0
    near[:int(ys[0] + (ys[-1] - ys[0]) * .6)] = False
    for _ in range(40):
        g = ndimage.binary_dilation(flame) & near & ~flame
        if not g.any(): break
        flame |= g
    hull = base.copy()
    inner = flame & sil
    hull[flame & ~sil] = 0
    # a flame pixel inside the silhouette (the bell's mouth): the parked drawing's own pixel there (engines off)
    hull[inner] = parked[inner]
    # painted fire in the bell (bright, saturated pixels in the flame's hue grown from the flame up into the bell): cleared --
    # the live flame replaces it and roots at the hole's top; it never doubles it
    import colorsys
    def hsv_arr(a):
        f = a[..., :3].astype(float) / 255.
        mxv = f.max(-1); mnv = f.min(-1); dd_ = mxv - mnv + 1e-6
        r_, g_, b_ = f[..., 0], f[..., 1], f[..., 2]
        h_ = np.where(mxv == r_, ((g_ - b_) / dd_) % 6, np.where(mxv == g_, (b_ - r_) / dd_ + 2, (r_ - g_) / dd_ + 4)) * 60
        return h_, dd_ / np.maximum(mxv, 1e-6), mxv
    fh, fs_, fv = hsv_arr(fp[None].astype(np.uint8))
    hot = fs_[0] > .3
    fhue = float(np.median(fh[0][hot])) if hot.any() else float(np.median(fh[0]))
    ph_, ps_, pv_ = hsv_arr(parked)
    hd = np.abs((ph_ - fhue + 180) % 360 - 180)
    fire = (hd < 28) & (ps_ > .45) & (pv_ > .55) & sil & (parked[..., 3] > 0)
    fire[:int(ys[0] + (ys[-1] - ys[0]) * .6)] = False
    seed_ = flame.copy()
    grown = np.zeros_like(flame)
    for _ in range(22):
        g = ndimage.binary_dilation(seed_ | grown) & fire & ~grown
        if not g.any(): break
        grown |= g
    grown = ndimage.binary_closing(grown, iterations=1) & (parked[..., 3] > 0)
    hull[grown] = 0
    flame |= grown
    dark = inner & ((parked[..., :3].astype(int) @ [3, 6, 1]) < 700)   # the parked bell's smoke specks: gone (the live flame shows there)
    hull[dark] = 0
    # flame pixels inside the silhouette (the bell's glow): back to the parked drawing's colour there? keep base
    fpix = np.concatenate([f[flame & (f[..., 3] > 128)] for f in fl])
    lab, n = ndimage.label(ndimage.binary_closing(flame & (base[..., 3] > 200), np.ones((5, 1))))
    noz = []
    for i in range(1, n + 1):
        yy, xx = np.nonzero((lab == i) & flame & (base[..., 3] > 200))
        if len(yy) < 12 or np.ptp(yy) < 16: continue
        top = yy.min()
        w = np.ptp(xx[yy < top + 6]) + 1
        rw = np.bincount(yy - top)          # the flame's width row by row (its opaque core, not the glow)
        noz.append(dict(x=float(xx[yy < top + 4].mean()), y=float(top) - 4, w=float(np.median(rw[:max(3, len(rw) // 2)])), len=float(np.ptp(yy) + 1)))
    noz.sort(key=lambda q: q['x'])
    # every baked flame pixel left at a bell (its lit lip, a stray ember) is erased and filled with the nozzle behind: the
    # nearest non-flame hull colour, in shadow -- the live flame is the only flame at that engine
    rmp = np.array(ramp(fp[:, :3] if fp.shape[1] == 3 else fp), float)
    hh, hs, hv = hsv_arr(hull)
    for q in noz:
        x, y, w = int(q['x']), int(q['y']), int(q['w'])
        box = np.zeros(flame.shape, bool)
        box[max(0, y - 16):y + 24, max(0, x - w - 4):x + w + 5] = True
        rgb = hull[..., :3].astype(float)
        dd2 = np.sqrt(((rgb[..., None, :] - rmp[None, None]) ** 2).sum(-1)).min(-1)
        hdd = np.abs((hh - fhue + 180) % 360 - 180)
        hot = box & (hull[..., 3] > 0) & (((dd2 < 40) & (rgb.max(-1) > 140)) | ((hdd < 28) & (hs > .45) & (hv > .5)))
        if not hot.any():
            continue
        below = hot.copy(); below[:y + 4] = False          # under the flame's root: the live flame is drawn there
        hull[below] = 0
        hot &= ~below
        if hot.any():
            # the nozzle's inside: the box's own neutral (low-saturation) hull colour, in shadow -- never a lava red
            neutral = box & (hull[..., 3] > 0) & ~hot & (hs < .35)
            base_col = np.median(hull[neutral][:, :3], 0) if neutral.any() else np.array([40, 36, 40])
            hull[hot, :3] = (base_col * .6).astype(np.uint8); hull[hot, 3] = 255
    # the lights strip's bell lights at a live flame: off (the flame is the light now)
    if L is not None:
        lc = cell(L, c['flight'][0])
        for q in noz:
            x, y, w = int(q['x']), int(q['y']), int(q['w'])
            lc[max(0, y - 16):, max(0, x - w - 4):x + w + 5][:int(q['len']) + 60] = 0
        lc[flame] = 0
    else:
        lc = None
    # loose specks (a baked ember or smoke pixel detached from the hull): gone
    lab2, n2 = ndimage.label(hull[..., 3] > 0, structure=np.ones((3, 3)))
    if n2 > 1:
        sz = ndimage.sum(np.ones_like(lab2), lab2, range(1, n2 + 1))
        for i2, z2 in enumerate(sz):
            if z2 < 40:
                hull[lab2 == i2 + 1] = 0
    return dict(key=key, def_=d, C=C, hull=hull, flame_mask=flame, flame_px=fpix, nozzles=noz, flight=fl, parked=parked,
                lights=lc, sil=sil)

def ramp(px, n=5):
    """The flame's own colours, hot to cool: n luminance bands of the drawn flame's opaque pixels (their medians)."""
    rgb = px[:, :3].astype(float)
    lum = rgb @ [.3, .59, .11]
    order = np.argsort(-lum)
    bands = np.array_split(order, n)
    return [tuple(int(v) for v in np.median(rgb[b], 0)) for b in bands]

if __name__ == '__main__':
    import sys
    e = elite(sys.argv[1])
    out = sys.argv[2]
    C = e['C']
    vis = np.zeros((C, C * 3, 4), np.uint8)
    vis[:, :C] = e['flight'][0]; vis[:, C:2 * C] = e['hull']
    m = np.zeros((C, C, 4), np.uint8); m[e['flame_mask']] = (255, 255, 255, 255); vis[:, 2 * C:] = m
    b = Image.new('RGBA', (C * 3, C), (30, 28, 44, 255)); b.alpha_composite(Image.fromarray(vis)); b.save(out)
    print(ramp(e['flame_px']), e['nozzles'])


def big(key):
    a = np.array(Image.open(f'{RES}/Enemies/{key}.png').convert('RGBA'))
    C = a.shape[0]
    return dict(key=key, C=C, cells=[a[:, i * C:(i + 1) * C].copy() for i in range(a.shape[1] // C)])


MINE_RECT = {}   # world -> (atlas, dormant rect x,y,w,h, pivot x,y)  (RailMineArt.cs, top-left origin)
_R = {'space': ('rail_mines_neon', (0, 0, 259, 308), (130.5, 154)), 'frost': ('rail_mines_neon', (0, 308, 267, 286), (134.5, 450.5)),
      'verdant': ('rail_mines_neon', (0, 594, 267, 298), (134.5, 742.5)), 'ember': ('rail_mines_neon', (0, 892, 268, 362), (135, 1072.5)),
      'tide': ('rail_mines_neon_tide', (0, 0, 265, 314), (126, 156.5)), 'storm': ('rail_mines_neon_storm', (0, 0, 265, 314), (133.5, 157)),
      'desert': ('rail_mines_neon_desert', (0, 0, 265, 314), (133.5, 157.5))}
_WAKE = {'space': (259, 0), 'frost': (267, 308), 'verdant': (267, 594), 'ember': (268, 892), 'tide': (265, 0), 'storm': (265, 0), 'desert': (265, 0)}


def mine(world, cell=384):
    """The dormant and waking panels re-cut into square cells with the body centre (the pivot) at the cell's centre."""
    at, (x, y, w, h), (px, py) = _R[world]
    a = np.array(Image.open(f'{RES}/Enemies/Mines/{at}.png').convert('RGBA'))
    def cut(x0, y0, pvx):
        out = np.zeros((cell, cell, 4), np.uint8)
        ox, oy = int(round(cell / 2 - (pvx - x0))), int(round(cell / 2 - (py - y0)))
        src = a[y0:y0 + h, x0:x0 + w]
        out[oy:oy + h, ox:ox + w] = src[:max(0, min(h, cell - oy)), :max(0, min(w, cell - ox))]
        return out, (ox, oy)
    dorm, off = cut(x, y, px)
    wx, wy = _WAKE[world]
    wake, _ = cut(wx, wy, px + (wx - x))
    return dict(world=world, dormant=dorm, waking=wake, cell=cell, offset=off)


def _hsv(a):
    f = a[..., :3].astype(float) / 255.
    mxv = f.max(-1); mnv = f.min(-1); dd_ = mxv - mnv + 1e-6
    r_, g_, b_ = f[..., 0], f[..., 1], f[..., 2]
    h_ = np.where(mxv == r_, ((g_ - b_) / dd_) % 6, np.where(mxv == g_, (b_ - r_) / dd_ + 2, (r_ - g_) / dd_ + 4)) * 60
    return h_, dd_ / np.maximum(mxv, 1e-6), mxv


def clear_baked(img, flames, hue, up=16, down=40, side=4, vmin=.55, smin=.4, hue_tol=28, white=True):
    """A painted flame / thruster glow at each live flame's root is erased: below the root -> transparent (the live flame
    is drawn there), above -> the box's neutral hull colour in shadow (the nozzle's inside). Returns (img, pixels changed)."""
    out = img.copy()
    h, s, v = _hsv(out)
    hd = np.abs((h - hue + 180) % 360 - 180)
    n_changed = 0
    for q in flames:
        x, y, w = int(q['x']), int(q['y']), int(q['w'])
        box = np.zeros(out.shape[:2], bool)
        box[max(0, y - up):y + down, max(0, x - w - side):x + w + side + 1] = True
        hot = box & (out[..., 3] > 0) & (((hd < hue_tol) & (s > smin) & (v > vmin)) | ((v > .92) & (s < .25) & white))
        below = hot.copy(); below[:y + 2] = False
        out[below] = 0
        hot &= ~below
        if hot.any():
            neutral = box & (out[..., 3] > 0) & ~hot & (s < .35)
            col = np.median(out[neutral][:, :3], 0) if neutral.any() else np.array([40, 36, 40])
            out[hot, :3] = (col * .6).astype(np.uint8); out[hot, 3] = 255
        n_changed += int(hot.sum() + below.sum())
    return out, n_changed
