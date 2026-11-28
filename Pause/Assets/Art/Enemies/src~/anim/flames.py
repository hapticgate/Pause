"""Live pixel flames for the enemy anim: one licking tongue per engine bell, in the flame's own drawn ramp.

Pixel-stepped (hard bands, a 2 px grain like the drawn flames), seamless over a loop: every wobble is a sum of
integer-frequency sines of the loop phase t (0..1), and the per-pixel crackle is hashed on (row, col, frame), so frame
n of N always draws the same thing and frame N == frame 0.
"""
import math
import numpy as np


def _hash(a, b, c):
    h = (a * 73856093) ^ (b * 19349663) ^ (c * 83492791)
    h = (h ^ (h >> 13)) * 1274126177
    return ((h ^ (h >> 16)) & 0xffff) / 65535.


def loop_noise(t, seed, terms=((1, .55), (2, .3), (3, .15))):
    """-1..1, seamless in t."""
    r = np.random.RandomState(seed)
    return sum(a * math.sin(2 * math.pi * (f * t) + r.rand() * 6.283) for f, a in terms)


def draw(img, noz, ramp, t, frame, strength=1., grain=2, seed=0, wobble=1., sparks=True, dir_=(0., 1.), glow=True):
    """img: HxWx4 uint8 (drawn on in place, alpha-over). noz: dict(x, y, w, len) in img px -- y is the bell's mouth (the
    flame's root). ramp: 5 rgb hot -> cool. strength scales the length (tell: gutter ~.5, fire: flare ~1.5)."""
    H, W = img.shape[:2]
    x0, y0, w, L0 = noz['x'], noz['y'], noz['w'], noz['len']
    n1 = loop_noise(t, seed)
    n2 = loop_noise(t, seed + 7, ((2, .6), (3, .4)))
    L = max(4., L0 * strength * (1 + .2 * n1))
    hw0 = w * .5 * (1 + .08 * n2)
    g = grain
    dx_, dy_ = dir_
    # never past the cell: the whole tongue (and its embers) stays >= 6 px inside, so a flare never ends in a flat cut
    room = (H - 6 - y0) if dy_ > 0 else (y0 - 6) if dy_ < 0 else 1e9
    L = max(4., min(L, room / 1.45 if sparks else room))
    rows = int(L / g) + 2
    layer = np.zeros((H, W, 4), np.uint8)
    # a stepped glow round the root (two bands, low alpha), pulsing with the length
    if glow:
        gr = hw0 * (1.25 + .2 * n1 * strength)
        ys, xs = np.mgrid[max(0, int(y0 - gr)):min(H, int(y0 + gr * 1.6) + 1), max(0, int(x0 - gr)):min(W, int(x0 + gr) + 1)]
        if ys.size:
            d = np.hypot((xs - x0) / gr, (ys - y0 - gr * .3) / (gr * 1.3))
            for lim, col, a in ((1., ramp[3], 26), (.62, ramp[2], 40)):
                m = d <= lim
                layer[ys[m], xs[m], :3] = col
                layer[ys[m], xs[m], 3] = np.maximum(layer[ys[m], xs[m], 3], a)
    for r in range(rows):
        u = r * g / L
        if u > 1.05:
            break
        # the body's half-width: full at the root, a little bulge, tapering to the tip
        prof = max(0., 1 - min(u, 1.) ** 1.7) ** .7 * (1 + .12 * math.sin(math.pi * min(1., u * 3.)))
        hw = hw0 * prof
        # tongues: the tail splits and licks side to side
        lick = wobble * hw0 * .3 * (u ** 1.3) * math.sin(2 * math.pi * (2 * t) + u * 5.5 + seed)
        cx = x0 + lick * (1 if dy_ != 0 else 0)
        for c in range(-int(hw / g) - 2, int(hw / g) + 3):
            px = c * g
            ax = abs(px) / max(hw, .5)
            jitter = (_hash(r, c + 50, frame * 31 + seed) - .5) * .5
            edge = ax + jitter * (.4 + u)
            if edge > 1.:
                continue
            heat = max(0., 1 - u) ** .6 * (1 - ax ** 1.5) + jitter * .3
            k = 0 if heat > .7 else 1 if heat > .5 else 2 if heat > .34 else 3 if heat > .16 else 4
            # along dir_ (down by default): the flame's own frame -> image
            fx = cx + px * dy_ - (r * g) * dx_
            fy = y0 + (r * g) * dy_ + px * dx_
            X, Y = int(round(fx)), int(round(fy))
            if 0 <= X < W - g + 1 and 0 <= Y < H - g + 1:
                layer[Y:Y + g, X:X + g, :3] = ramp[k]
                layer[Y:Y + g, X:X + g, 3] = 255
    if sparks:
        # two or three loose embers past the tip, drifting down the loop
        for s in range(3):
            ph = (t * (2 + s) + _hash(s, seed, 7)) % 1.
            if _hash(s, seed, int(t * 12)) < .35:
                continue
            sy = y0 + L * (.85 + .6 * ph) * dy_
            sx = x0 + (_hash(s, seed, 3) - .5) * hw0 * 1.6 + wobble * 3 * math.sin(2 * math.pi * t + s)
            X, Y = int(round(sx / g) * g), int(round(sy / g) * g)
            if 0 <= X < W - g and 0 <= Y < H - g:
                layer[Y:Y + g, X:X + g, :3] = ramp[1 if ph < .4 else 3]
                layer[Y:Y + g, X:X + g, 3] = 255
    return layer
