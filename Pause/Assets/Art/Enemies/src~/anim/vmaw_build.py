"""Bloom Maw r2: REAL flap frames (PixelLab animate-with-text-v3 from the approved drawing, run 'a') for the wings, the approved
body over them unchanged (the rig's body: jaw chew, live vent flames, charge FX), so the body never drifts.

python3 vmaw_build.py [run] -> out2/anim_verdant_big/r2_*"""
import sys, os
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import anim, specs, rig
from rig import Part, compose

HERE = os.path.dirname(os.path.abspath(__file__))
RUN = os.environ.get('VMAW_RUN', 'a')   # (run 'a': the approved r2 frames)
# flap frames (generated) for each sheet cell: idle beat then a glide; tell spreads the wings open, fire snaps them in
IDLE = [0, 1, 2, 3, 4, 5, 6, 7, 0, 0, 0, 0]
TELL = [1, 1, 2, 2, 3, 3, 4, 4]
FIRE = [5, 6, 7, 0]
RECOIL = [7, 0, 0, 0]
HIT = 0


def hsv(a):
    f = a[..., :3].astype(float) / 255.
    mx = f.max(-1); mn = f.min(-1); d = mx - mn + 1e-6
    r, g, b = f[..., 0], f[..., 1], f[..., 2]
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    return h, d / np.maximum(mx, 1e-6), mx


def body_mask(src):
    """The approved body: the central column (core, trunk, hub, jaw) and the copper pipes; everything else is wing."""
    H, W = src.shape[:2]
    ys, xs = np.mgrid[:H, :W]
    a = src[..., 3] > 24
    h, s, v = hsv(src)
    col = np.abs(xs + .5 - 128) <= 28
    copper = (h > 12) & (h < 48) & (s > .35) & (np.abs(xs + .5 - 128) <= 48) & (ys > 100)
    hub = (ys < 72) & (np.abs(xs + .5 - 128) <= 40)
    from scipy import ndimage
    m = a & (col | copper | hub)
    return ndimage.binary_dilation(m, iterations=1) & a


def wings(gen, bm):
    """A generated frame's wings: its own body area and its painted vent flames cleared."""
    g = gen.copy()
    g[bm] = 0
    h, s, v = hsv(g)
    ys = np.arange(g.shape[0])[:, None]
    flame = (ys < 64) & (h > 60) & (h < 170) & (v > .4) & (s > .12)
    g[flame] = 0
    # (speckle left by the clears)
    from scipy import ndimage
    lab, n = ndimage.label(g[..., 3] > 24)
    if n:
        sizes = ndimage.sum(np.ones_like(lab), lab, range(1, n + 1))
        for i, sz in enumerate(sizes):
            if sz < 30:
                g[lab == i + 1] = 0
    return rig.clamp_pink(g)


class MawAnim(anim.Anim):
    def sequence(self):
        seq = super().sequence()
        s = self.s
        P_ = self.pad
        gen = [np.array(Image.open(os.path.join(HERE, 'vmaw', RUN, f'f_{i:02d}.png')).convert('RGBA')) for i in range(8)]
        bm = s['_bm']
        order = IDLE + TELL + FIRE + RECOIL + [HIT]
        out = []
        for (ph, i, n, f, l, tk), gi in zip(seq, order):
            w = np.zeros_like(f)
            w[P_:P_ + 256, P_:P_ + 256] = wings(gen[gi], bm)
            c = compose(w, f)
            if ph == 'hit':
                c = c.astype(np.float32); c[..., :3] = c[..., :3] * .35 + 255 * .65; c = c.astype(np.uint8)
            out.append((ph, i, n, c, l, tk))
        return out


def spec():
    s = specs.verdant_big()
    src = s['src']
    bm = body_mask(specs.big_base('verdant_big')['src'])
    body = src.copy()
    body[~bm] = 0
    s['src'] = body
    s['_bm'] = bm
    # the body's own rig: only the jaw chews (the wings are the generated frames); the hit pose's flinch is the jaw's
    jaw = [p for p in s['parts'] if p.name == 'jaw']
    s['parts'] = jaw
    keep = lambda d: {k: v for k, v in d.items() if k == 'jaw'}
    s['idle'] = keep(s['idle']); s['wind'] = keep(s['wind']); s['strike'] = keep(s['strike'])
    s['tremble'] = keep(s.get('tremble', {})); s['flinch'] = keep(s.get('flinch', {}))
    s['idle_flap'] = False
    s['_renderer'] = MawAnim
    return s


if __name__ == '__main__':
    s = spec()
    gif, png, seq = anim.review(s, 'big', 2)
    print(gif, len(seq))
