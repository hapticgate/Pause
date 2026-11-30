"""Fixes applied to a stitched wild loop BEFORE the pixel finish (wild_finish.py calls fix(name, loop)): the places where the painter copied
a plan mark literally (user: "no literal sketch geometry") or added something the story does not have.
  tide_v1  the current seam: the plan's dashed line came back as an even white dash run (a road marking). The seam is foam scum and weed
           (story.md): its bright texels are broken into irregular clumps along the line, the rest go back to the water around them, and
           the clumps that stay take a little of the weed's amber.
  frost_v1 the plan's sastrugi strokes on the big east floes came back as two straight white bars on each floe (painted before the clean
           plan): every long, thin, near-horizontal, near-white run east of the lead is filled from the floe around it."""
import math, numpy as np, scipy.ndimage as nd
H, W = 4096, 896


def periodic(ys, xs):
    ys = list(ys) + [ys[0] + H]; xs = list(xs) + [xs[0]]
    return lambda y: float(np.interp(y % H, ys, xs))


def _fill(a, m):
    """fill the texels under mask m from the nearest texel outside it"""
    idx = nd.distance_transform_edt(m, return_distances=False, return_indices=True)
    b = a.copy(); b[m] = a[idx[0][m], idx[1][m]]; return b


def tide_v1(a):
    ex = periodic([0, 400, 800, 1150, 1450, 1700, 1880, 2050, 2250, 2500, 2800, 3150, 3500, 3800],
                  [300, 320, 290, 300, 340, 470, 590, 600, 500, 360, 290, 270, 320, 310])
    v = a.max(-1)
    yy, xx = np.mgrid[0:H, 0:W]
    sx = np.array([ex(y) + 86 for y in range(H)])[:, None]
    band = np.abs(xx - sx) < 34
    bright = band & (v > .5)
    # irregular clumps along the line: a smooth 1-D noise down the loop (fixed seed), kept where it is high
    rng = np.random.default_rng(7)
    n = nd.gaussian_filter1d(rng.standard_normal(H * 2), 9, mode='wrap')[:H]
    n = (n - n.min()) / (n.max() - n.min())
    keep = (n > .58)[:, None] & bright
    drop = bright & ~keep
    drop = nd.binary_dilation(drop, iterations=1) & band
    a = _fill(a, drop)
    weed = np.array([.62, .55, .32])
    a[keep] = a[keep] * .7 + weed * .3 * a[keep].max(-1, keepdims=True) / .62
    print('tide_v1 seam: %d dash texels dropped, %d kept as scum' % (drop.sum(), keep.sum()))
    # the Sandbank's sand waves came back as white foam bars across the dry sand: bright, thin, near-horizontal runs on the sand are
    # filled from the sand around them (the surf on its south face is below the sand and stays)
    v = a.max(-1); th = v - nd.grey_opening(v, size=(7, 7))
    box = np.zeros((H, W), bool); box[3020:3480, 60:300] = True
    sand = box & (a[..., 0] > a[..., 2] * 1.02)
    sand = nd.binary_closing(sand, iterations=6) & box
    bars = sand & (th > .1)
    bars = nd.binary_dilation(bars, iterations=1) & sand
    a = _fill(a, bars)
    print('tide_v1 sand bars: %d texels filled' % bars.sum())
    return a


def frost_v1(a):
    lx = periodic([0, 500, 1000, 1400, 1800, 2200, 2600, 3000, 3400, 3800], [430, 462, 508, 548, 536, 500, 468, 436, 404, 408])
    v = a.max(-1)
    th = v - nd.grey_opening(v, size=(9, 9))
    m = (th > .12) & (v > .8)
    lab, n = nd.label(m)
    east = np.array([lx(y) + 40 for y in range(H)])
    bars = np.zeros(n + 1, bool)
    for i, o in enumerate(nd.find_objects(lab)):
        h = o[0].stop - o[0].start; w = o[1].stop - o[1].start
        cy = (o[0].start + o[0].stop) // 2
        if o[1].start > east[cy] and w >= 22 and h <= .4 * w: bars[i + 1] = True
    mb = nd.binary_dilation(bars[lab], iterations=2)
    print('frost_v1 floe bars: %d components, %d texels filled' % (bars.sum(), mb.sum()))
    a = _fill(a, mb)
    # the lead's water came back with small pale diamonds in it (a plan mark): anything pale wholly inside the dark lead is water again
    v = a.max(-1); yy, xx = np.mgrid[0:H, 0:W]
    near = np.abs(xx - np.array([lx(y) for y in range(H)])[:, None]) < 40
    dark = (v < .3) & near
    lead = nd.binary_fill_holes(nd.binary_closing(dark, iterations=4)) & near
    holes = nd.binary_dilation(lead & ~dark, iterations=1) & lead
    a = _fill(a, holes)
    # a stick the painter planted by the south seal hole (the plan's hole dot), and snowflake glyphs it drew for the nilas's frost flowers
    y0, y1, x0, x1, dy = 3100, 3176, 360, 412, -64                      # the stick: the ice 64 texels north of it (the same ground), feathered
    h, w = y1 - y0, x1 - x0; gy, gx = np.mgrid[0:h, 0:w]
    f = np.clip(np.minimum(np.minimum(gy, h - 1 - gy), np.minimum(gx, w - 1 - gx)) / 12, 0, 1)[..., None]
    a[y0:y1, x0:x1] = a[y0:y1, x0:x1] * (1 - f) + a[y0 + dy:y1 + dy, x0:x1] * f
    m = np.zeros((H, W), bool)
    v = a.max(-1); th = v - nd.grey_opening(v, size=(7, 7))
    fl = np.zeros((H, W), bool); fl[110:240, 440:680] = True
    m |= fl & (th > .1)
    m = nd.binary_dilation(m, iterations=1)
    print('frost_v1 lead marks %d, stick and glyphs %d texels filled' % (holes.sum(), m.sum()))
    return _fill(a, m)


def fix(name, a):
    f = globals().get(name)
    return f(a) if f else a
