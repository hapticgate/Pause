"""Verdant v4 "Night Forest" (the Sinkhole Forest): the live overlays -- only the ANIMATED pixels of the night, cut from / drawn over the
installed tile at screen scale (VerdantBaked: ov_<i>.png, 8 frames side by side, 125 ms, drawn unscaled and ungraded, pinned to the ground):
the explorers' lantern breathing, the glow fungus on the north cenote's shaded wall pulsing, mist breathing out of the Great Cenote with bats
leaving it, mist over the uvala's pools, fireflies over the glade's long grass and over the karst window's open water.
python3 overlays.py <installed mid.png> <out dir: Backdrop3/v4/>   (the sites: sites.json beside this file, written by data.py)"""
import json, sys, os, math, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..', 'src~', 'story_sketch'))
from wild_overlays import crop, _disc, F, S

def q4(a): return np.round(np.clip(a, 0, 1) * 4) / 4          # four alpha steps: pixel art, no soft gradient

def lamp_frames(c):
    """the lantern: its warm pixels breathing (a 1 s swell, never off), a small warm halo on the ground round it"""
    fh, fw = c.shape[:2]; v = c.max(-1); r, g, b = c[..., 0], c[..., 1], c[..., 2]
    m = (v > .45) & (r > b * 1.4)
    out = []
    for f in range(F):
        k = .82 + .26 * (.5 + .5 * math.cos(2 * math.pi * f / F))
        halo = q4(_disc(fh, fw, fw / 2, fh / 2, fw * .42) * .5 * k)
        col = np.where(m[..., None], np.clip(c * k, 0, 1), np.array([1., .72, .36]))
        core = (_disc(fh, fw, fw / 2, fh / 2, 2.4) > 0) | m
        a = np.where(core, 1., halo)
        col = np.where((core & ~m)[..., None], np.array([1., .86, .55]), col)
        out.append(np.dstack([col, a]))
    return out

def fungus_frames(c):
    """glow fungus: the cyan-green pixels on the cenote wall pulsing slowly, each patch on its own phase"""
    fh, fw = c.shape[:2]; v = c.max(-1); r, g, b = c[..., 0], c[..., 1], c[..., 2]
    m = (g > r * 1.25) & (b > r * 1.1) & (v > .32)
    yy, xx = np.mgrid[0:fh, 0:fw]
    pts = [(.3, .35), (.62, .3), (.78, .52), (.55, .74), (.28, .66)]
    out = []
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3)) + np.array([.45, .95, .82])
        for i, (px, py) in enumerate(pts):
            k = .5 + .5 * math.cos(2 * math.pi * (f / F + i * .2))
            a = np.maximum(a, (_disc(fh, fw, px * fw, py * fh, 2.2) > 0) * (.5 + .5 * k))
        a = np.maximum(a, m * (.75 + .25 * math.cos(2 * math.pi * f / F)))
        col = np.where(m[..., None], np.clip(c * (1.05 + .2 * math.cos(2 * math.pi * f / F)), 0, 1), col)
        out.append(np.dstack([col, q4(a)]))
    return out

def mist_frames(c, bats=False):
    """mist: pale blue-grey veils breathing out of the shaft and drifting slowly east with the night air, never opaque (a quarter to a half);
    bats: a few small dark wing shapes leaving the shaft in a slow spiral"""
    fh, fw = c.shape[:2]; yy, xx = np.mgrid[0:fh, 0:fw]
    out = []
    BAY = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) + .5) / 16
    dith = np.tile(BAY, (fh // 4 + 1, fw // 4 + 1))[:fh, :fw]
    for f in range(F):
        d = np.zeros((fh, fw))
        for p in range(6):                                                         # thin wisps, stretched along the drift, each on its phase
            t = (f / F + p / 6) % 1.0
            cx = fw * (.22 + .5 * t + .1 * ((p * .618) % 1)); cy = fh * (.22 + .56 * ((p * .382 + .1) % 1) - .06 * t)
            rx = fw * (.09 + .09 * t) * (.8 + .4 * ((p * .27) % 1)); ry = rx * (.3 + .15 * ((p * .53) % 1))
            ex = (xx - cx + 5 * np.sin(yy * .21 + p * 1.7)) / rx; ey = (yy - cy + 3 * np.sin(xx * .09 + p * 2.3)) / ry   # torn, uneven edges
            d = np.maximum(d, np.clip(1 - ex ** 2 - ey ** 2, 0, 1) * math.sin(math.pi * t))
        # two alpha steps, the fringe broken by an ordered dither (pixel-art haze, not a soft blob)
        a = np.where(d > .6, .3, np.where(d > dith * .6, .16, 0.))
        col = np.zeros((fh, fw, 3)) + np.array([.60, .68, .72])
        if bats:
            for p in range(5):
                t = (f / F + p / 5) % 1.0
                ang = 2 * math.pi * (t * .8 + p / 5); rad = min(fw, fh) * (.08 + .36 * t)
                bx = fw / 2 + rad * math.cos(ang); by = fh / 2 + rad * math.sin(ang) * .8
                up = (f + p) % 2 == 0                                                       # wings up / down: the flap
                for dx, dy in ((-3, -2 if up else 1), (-2, -1 if up else 1), (-1, 0), (0, 0), (0, 1), (1, 0), (2, -1 if up else 1), (3, -2 if up else 1)):
                    X, Y = int(round(bx + dx)), int(round(by + dy))
                    if 0 <= X < fw and 0 <= Y < fh: a[Y, X] = 1.; col[Y, X] = (.10, .10, .12)
        out.append(np.dstack([col, a]))
    return out

def fireflies_frames(c):
    """fireflies: small yellow-green sparks drifting low over the grass / the water, each blinking on its own phase (on three frames of eight)"""
    fh, fw = c.shape[:2]
    pts = [(.15, .3, 0), (.32, .62, 3), (.48, .22, 5), (.6, .5, 1), (.75, .72, 6), (.86, .35, 2), (.25, .82, 4), (.68, .12, 7), (.4, .42, 2), (.55, .86, 5)]
    out = []
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3)) + np.array([.58, .70, .32])     # (luminance .62: under the atlas ceiling .66 as drawn; WorldBackdropTest)
        for i, (px, py, ph) in enumerate(pts):
            age = (f - ph) % F
            if age >= 3: continue
            x = px * fw + 3 * math.sin(2 * math.pi * (f / F + i * .37)); y = py * fh + 2 * math.cos(2 * math.pi * (f / F + i * .21))
            a = np.maximum(a, (_disc(fh, fw, x, y, 1.6 if age == 1 else 1.1) > 0) * (1. if age == 1 else .75))
            a = np.maximum(a, q4(_disc(fh, fw, x, y, 4.5) * (.35 if age == 1 else .2)))
        out.append(np.dstack([col, a]))
    return out

KIND = {'lamp': lamp_frames, 'fungus': fungus_frames, 'mist': mist_frames, 'mist+bats': lambda c: mist_frames(c, True), 'fireflies': fireflies_frames}

def build(midp, outd):
    tile = np.asarray(Image.open(midp).convert('RGB')).astype(float) / 255
    sites = json.load(open(HERE + '/sites.json'))
    ovs = []
    for j, s in enumerate(sites):
        i = 6 + j                     # (numbered on from the old layout's ov_6..ov_9, so their import settings carry over)
        c, fw, fh, tlx, tly = crop(tile, s['x'], s['y'], s['w'], s['h'])
        frames = [(np.clip(fr, 0, 1) * 255).round().astype(np.uint8) for fr in KIND[s['what']](c)]
        strip = np.concatenate(frames, 1)
        Image.fromarray(strip, 'RGBA').save(f'{outd}/ov_{i}.png', optimize=True)
        ovs.append(dict(i=i, kind=s['kind'], x=s['x'], y=s['y'], px=fw / 2, py=fh / 2, w=fw, h=fh))
        print(i, s['kind'], fw, 'x', fh, 'alpha>.3 texels/frame %.0f' % np.mean([(fr[..., 3] > 76).sum() for fr in frames]))
    json.dump(dict(overlays=ovs), open(f'{outd}/overlays.json', 'w'))

if __name__ == '__main__': build(*sys.argv[1:3])
