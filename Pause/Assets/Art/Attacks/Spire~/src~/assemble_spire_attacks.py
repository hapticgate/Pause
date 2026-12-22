#!/usr/bin/env python3
"""Deterministic assembly of the Spire elite attack atlases (PixelLab frames in -> Resources/Attacks/Spire/*.png out).

The FRAMES come from PixelLab (reviews/spire-elites-wire/raw_attacks/, every generation kept). This script only
 - crops / places / scales them (BOX down-sample, so edges stay crisp),
 - strips the 1 px dark outline the generator draws (user rule: no outlines/borders),
 - snaps every pixel to the Spire cue ramp (cobalt + ice-white, gunmetal/steam greys, one desaturated pale bronze ramp
   that stays clear of the amber 37 pickup hue), binarises alpha,
 - authors at half resolution and up-scales x2 nearest (the verifier's 64 px rule),
 - makes the wave bands / column tiles / arc strip tile (dither cross-fade, deterministic),
 - writes the atlases in the exact layouts of the other worlds' files (Desert ring, Storm/Tide strike, Ember jet, Tide wave).
Run:  python3 assemble_spire_attacks.py [outdir]
"""
import sys, os, colorsys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
RAW = os.environ.get('SPIRE_RAW', '/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/reviews/spire-elites-wire/raw_attacks')
OUT = sys.argv[1] if len(sys.argv) > 1 else '/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Resources/Attacks/Spire'

# ---- the cue ramp -------------------------------------------------------------------------------------------------
ICE = [(250, 252, 255), (228, 239, 253), (200, 222, 248), (165, 200, 242), (128, 170, 236)]
COBALT = [(88, 136, 232), (60, 104, 214), (42, 78, 184), (30, 56, 140), (22, 40, 98), (14, 26, 64)]
STEEL = [(214, 222, 236), (178, 190, 212), (140, 152, 178), (104, 116, 144), (74, 84, 110), (48, 56, 78)]
BRONZE = [(222, 200, 160), (190, 168, 130), (150, 132, 102), (112, 98, 76), (80, 70, 54)]
COOL = np.array(ICE + COBALT + STEEL, np.float32)
WARM = np.array(BRONZE, np.float32)

def load(n):
    return Image.open(f'{RAW}/{n}.png').convert('RGBA')

def hsv_arr(rgb):
    r, g, b = [rgb[..., i].astype(np.float32) / 255 for i in range(3)]
    mx = np.maximum(np.maximum(r, g), b); mn = np.minimum(np.minimum(r, g), b); d = mx - mn
    h = np.zeros_like(mx)
    m = d > 1e-6
    i = m & (mx == r); h[i] = ((g - b)[i] / d[i]) % 6
    i = m & (mx == g); h[i] = (b - r)[i] / d[i] + 2
    i = m & (mx == b); h[i] = (r - g)[i] / d[i] + 4
    return (h * 60) % 360, np.where(mx > 0, d / np.maximum(mx, 1e-6), 0), mx

def erode_dark(a, passes=2, vmax=0.36):
    """strip the generator's dark outline: opaque, dark pixels that touch transparency go (repeated)."""
    a = a.copy()
    for _ in range(passes):
        al = a[..., 3] > 127
        _, _, v = hsv_arr(a[..., :3])
        nb = np.zeros_like(al)
        nb[1:] |= ~al[:-1]; nb[:-1] |= ~al[1:]; nb[:, 1:] |= ~al[:, :-1]; nb[:, :-1] |= ~al[:, 1:]
        kill = al & nb & (v < vmax)
        a[kill, 3] = 0
    return a

def snap(a):
    """palette-snap + binary alpha (numpy RGBA)."""
    a = a.copy()
    al = a[..., 3] >= 128
    a[..., 3] = np.where(al, 255, 0)
    px = a[..., :3].astype(np.float32)
    h, s, v = hsv_arr(a[..., :3])
    warm = al & (s > 0.2) & (((h >= 8) & (h <= 75)))
    out = a[..., :3].astype(np.float32)
    for mask, pal in ((warm, WARM), (al & ~warm, COOL)):
        if not mask.any(): continue
        p = px[mask]
        # luminance-weighted nearest colour (the ramp's value order is what matters)
        d = ((p[:, None, :] - pal[None, :, :]) ** 2 * np.array([1.0, 1.1, 0.9], np.float32)).sum(2)
        out[mask] = pal[d.argmin(1)]
    a[..., :3] = out.astype(np.uint8)
    a[~al] = 0
    return a

def px(im): return np.asarray(im.convert('RGBA')).copy()
def img(a): return Image.fromarray(a, 'RGBA')

def bbox(a, thr=127):
    ys, xs = np.where(a[..., 3] > thr)
    if len(xs) == 0: return (0, 0, 1, 1)
    return (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)

def prep(im, passes=2):
    return erode_dark(px(im), passes)

def native(a, w, h):
    """BOX-resample an RGBA array to w x h (alpha-weighted colour), snap, return the array."""
    src = img(a)
    # alpha-premultiplied box filter keeps edge colours clean
    f = a.astype(np.float32); f[..., :3] *= f[..., 3:4] / 255.0
    big = Image.fromarray(np.clip(f, 0, 255).astype(np.uint8), 'RGBA').resize((w, h), Image.BOX)
    g = np.asarray(big).astype(np.float32)
    al = g[..., 3:4]
    rgb = np.where(al > 0, g[..., :3] * 255.0 / np.maximum(al, 1), 0)
    o = np.concatenate([np.clip(rgb, 0, 255), al], 2).astype(np.uint8)
    return snap(o)

def despeckle(a, minn=2):
    """drop opaque pixels with fewer than minn opaque 8-neighbours (isolated specks of the generator's edge noise)."""
    al = (a[..., 3] > 0).astype(np.int32)
    p = np.pad(al, 1)
    n = sum(p[1 + dy:p.shape[0] - 1 + dy, 1 + dx:p.shape[1] - 1 + dx] for dy in (-1, 0, 1) for dx in (-1, 0, 1) if (dy, dx) != (0, 0))
    a = a.copy(); a[(al == 1) & (n < minn)] = 0
    return a

def up2(a): return np.repeat(np.repeat(a, 2, 0), 2, 1)

def put(canvas, a, cx, cy, anchor='c'):
    """paste array a with its centre (or bottom-centre 'b', top-centre 't') at (cx, cy)."""
    h, w = a.shape[:2]
    x = int(round(cx - w / 2)); y = int(round(cy - h / 2 if anchor == 'c' else (cy - h if anchor == 'b' else cy)))
    y0, x0 = max(0, y), max(0, x); y1, x1 = min(canvas.shape[0], y + h), min(canvas.shape[1], x + w)
    if y1 <= y0 or x1 <= x0: return
    sub = a[y0 - y:y1 - y, x0 - x:x1 - x]
    m = sub[..., 3] > 0
    canvas[y0:y1, x0:x1][m] = sub[m]

BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16.0 + 1 / 32.0

def hwrap(a, k):
    """make an RGBA array tile left-right: period P = W-k, the first k columns dither-blend toward the tail columns."""
    H, W = a.shape[:2]; P = W - k
    out = a[:, :P].copy()
    for x in range(k):
        t = 1.0 - (x + 0.5) / k                       # weight of the tail column (1 at x=0)
        thr = BAYER[np.arange(H)[:, None] % 4, (x % 4)]
        use_tail = (thr < t)[:, 0]
        out[use_tail, x] = a[use_tail, P + x]
    return out

def vwrap(a, k):
    H, W = a.shape[:2]; P = H - k
    out = a[:P].copy()
    for y in range(k):
        t = 1.0 - (y + 0.5) / k
        thr = BAYER[y % 4, np.arange(W) % 4]
        use_tail = thr < t
        out[y, use_tail] = a[P + y, use_tail]
    return out

def fit(a, w, h):
    """crop to the opaque bounding box, nearest-neighbour-free BOX scale to fit w x h (keep aspect), return array."""
    x0, y0, x1, y1 = bbox(a)
    c = a[y0:y1, x0:x1]
    s = min(w / c.shape[1], h / c.shape[0])
    return native(c, max(1, int(round(c.shape[1] * s))), max(1, int(round(c.shape[0] * s))))

def cell(frames_native, size_native, anchor=('c', 0.5, 0.5)):
    pass

def save(a, name):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(a, 'RGBA').save(f'{OUT}/{name}')
    print('wrote', name, a.shape[1], 'x', a.shape[0])

def blank(w, h): return np.zeros((h, w, 4), np.uint8)

# =====================================================================================================================
# RING  (1024 x 128): bar x4, gapMarker a,b, glyph a,b   (Desert's layout)
# =====================================================================================================================
def build_ring():
    at = blank(512, 64)       # native (x2 -> 1024 x 128)
    # bars: the PixelLab bar frames 0-3 (crackle), the lens bar 56 px wide native, centred in a 64 px cell
    for i, fr in enumerate((0, 1, 2, 3)):
        a = prep(load(f'ring_bar2_anim_s31_{fr}'), 1)    # (bronze end caps kept: the second bar pass, from ring_bar_c22)
        x0, y0, x1, y1 = bbox(a)
        c = a[y0:y1, x0:x1]
        s = 112.0 / c.shape[1]
        b = native(c, 56, max(2, int(round(c.shape[0] * s / 2 * 1.3))))
        put(at[:, i * 64:(i + 1) * 64], b, 32, 32)
    # gap marker a,b (the chevron + its glow), 40 px native wide
    for i, fr in enumerate((0, 2)):
        a = prep(load(f'gap_blink_{fr}'), 1)
        b = fit(a, 42, 40)
        put(at[:, (4 + i) * 64:(5 + i) * 64], b, 32, 32)
    # glyph a,b: the bell-tick ring rune
    for i, fr in enumerate((0, 4)):
        a = prep(load(f'ring_glyph_anim_{fr}'), 3)
        b = fit(a, 58, 58)
        put(at[:, (6 + i) * 64:(7 + i) * 64], b, 32, 32)
    save(up2(at), 'spire_attack_ring.png')

# =====================================================================================================================
# STRIKE (768 x 512): row 0 six 128x384 column bodies; row 1: glyph a,b, burst x3, foot (Tide's slot at x 640)
# =====================================================================================================================
COL_ORDER = (0, 1, 2, 6, 3, 5)
def build_strike():
    at = blank(384, 256)      # native
    # column bodies: 128 x 256 PixelLab frames -> tile that wraps top-bottom, scaled to 58 x 192 native
    for i, fr in enumerate(COL_ORDER):
        a = prep(load(f'strike_col_anim_{fr}'), 2)
        a = vwrap(a, 40)
        b = native(a, 58, 192)
        put(at[0:192, i * 64:(i + 1) * 64], b, 32, 96)
    # lane glyph a,b
    for i, fr in enumerate((0, 2)):
        a = prep(load(f'strike_glyph_anim_{fr}'), 2)
        put(at[192:256, i * 64:(i + 1) * 64], fit(a, 58, 58), 32, 32)
    # burst x3: the press-stamp impact key, animated: flash, shock ring, dying sparks
    for i, nm in enumerate(('strike_burst_b_1', 'strike_burst_a_3', 'strike_burst_b_4')):
        a = prep(load(nm), 2)
        put(at[192:256, (2 + i) * 64:(3 + i) * 64], fit(a, 60, 60), 32, 32)
    # foot: the rivet point at the impact line (pivot = its bottom), same scale as the body: 85 source rows -> 64 native rows
    c = prep(load('strike_col_c102_0'), 2)[304:384]
    b = native(c, 58, 60)
    put(at[192:256, 5 * 64:6 * 64], b, 32, 64, 'b')
    save(up2(at), 'spire_attack_strike.png')

# =====================================================================================================================
# JET (768 x 384): six 128x256 steam-cone frames (apex at the top), nozzle x3, tip x3   (Ember's layout)
# =====================================================================================================================
def build_jet():
    at = blank(384, 192)
    for i in range(6):
        a = prep(load(f'jet_body_{i}'), 3)
        b = despeckle(despeckle(native(a, 64, 128), 3), 3)
        put(at[0:128, i * 64:(i + 1) * 64], b, 32, 0, 't')
    # nozzle flare: a ring of steam puffs bursting round the muzzle (PixelLab edit of the cloud, then animated), three growth stages for the tell
    for i, (fr, size) in enumerate(((0, 30), (2, 44), (4, 58))):
        a = prep(load(f'jet_flare_anim_{fr}'), 2)
        b = despeckle(fit(a, size, size), 2)
        put(at[128:192, i * 64:(i + 1) * 64], b, 32, 32)
    for i, fr in enumerate((0, 3, 5)):
        a = prep(load(f'jet_tip_{fr}'), 2)
        b = fit(a, 58, 40)
        put(at[128:192, (3 + i) * 64:(4 + i) * 64], b, 32, 32)
    save(up2(at), 'spire_attack_jet.png')

# =====================================================================================================================
# WAVE (512 x 384): three 512x96 bodies (tile left-right), capL, capR, gapMarker a,b  (Tide's layout)
# =====================================================================================================================
WAVE_FR = (0, 2, 4)
def build_wave():
    at = blank(256, 192)
    for i, fr in enumerate(WAVE_FR):
        a = prep(load(f'wave_body_{fr}'), 1)            # 256 x 48
        w = np.zeros((48, 256 + 40, 4), np.uint8)
        w[:, :256] = a
        w[:, 256:] = a[:, :40]                          # tail = the first columns again (the wrap source)
        t = hwrap(w, 40)                                # -> 256 x 48 that tiles
        t = snap(t)
        t[:, -1] = t[:, 0]                              # (the verifier's 'first and last column match'; one repeated column at the join is invisible)
        at[i * 48:(i + 1) * 48, :256] = t
    # caps: the band's ends, rounded where they meet the gap (a half-ellipse mask)
    band = at[0:48, :48].copy()
    capL = band.copy(); capR = at[0:48, 128:176].copy()
    yy, xx = np.mgrid[0:48, 0:48]
    r = 24.0
    mL = (((xx - 24.0) / 24.0) ** 2 + ((yy - 23.5) / 24.0) ** 2) <= 1.0
    mL = np.where(xx >= 24, True, mL)
    capL[~mL] = 0
    mR = (((xx - 23.0) / 24.0) ** 2 + ((yy - 23.5) / 24.0) ** 2) <= 1.0
    mR = np.where(xx <= 23, True, mR)
    capR[~mR] = 0
    at[144:192, 0:48] = capL
    at[144:192, 48:96] = capR
    for i, fr in enumerate((0, 3)):
        a = prep(load(f'wave_gap_anim_{fr}'), 1)
        put(at[144:192, (2 + i) * 48:(3 + i) * 48], fit(a, 44, 40), 24, 24)
    save(up2(at), 'spire_attack_wave.png')

# =====================================================================================================================
# ARC (1024 x 160): four 256x64 crackle frames (tile left-right, the bolt meets the centre line at both ends), two 64x96 posts
# =====================================================================================================================
ARC_FR = (0, 1, 3, 4)
def centre_y(a, cols):
    al = a[:, cols, 3] > 127
    _, s, v = hsv_arr(a[:, cols, :3])
    white = al & (s < .25) & (v > .85)
    ys = np.where(white.any(1))[0]
    return float(ys.mean()) if len(ys) else (a.shape[0] - 1) / 2.0

def shear_ends(a, run=28):
    """shift each column vertically so the bright core sits on the centre row at x=0 and x=W-1, easing to nothing by 'run'."""
    H, W = a.shape[:2]; mid = (H - 1) / 2.0
    cl = centre_y(a, slice(0, 3)); cr = centre_y(a, slice(W - 3, W))
    out = np.zeros_like(a)
    for x in range(W):
        if x < run: dy = (mid - cl) * (1 - x / run)
        elif x >= W - run: dy = (mid - cr) * (1 - (W - 1 - x) / run)
        else: dy = 0
        dy = int(round(dy))
        col = a[:, x]
        if dy > 0: out[dy:, x] = col[:H - dy]
        elif dy < 0: out[:H + dy, x] = col[-dy:]
        else: out[:, x] = col
    return out

def build_arc():
    at = blank(512, 80)       # native
    for i, fr in enumerate(ARC_FR):
        a = prep(load(f'arc_bolt_{fr}'), 0)
        b = native(a, 128, 32)
        b = shear_ends(b, 14)
        at[0:32, i * 128:(i + 1) * 128] = b
    # posts: lamp bright / lamp dim
    for i, fr in enumerate((0, 2)):
        a = prep(load(f'post_anim_{fr}'), 0)
        x0, y0, x1, y1 = bbox(a)
        c = a[y0:y1, x0:x1]
        s = 44.0 / c.shape[0]
        b = native(c, max(1, int(round(c.shape[1] * s))), 44)
        put(at[32:80, i * 32:(i + 1) * 32], b, 16, 24)
    save(up2(at), 'spire_attack_arc.png')

if __name__ == '__main__':
    only = sys.argv[2:] or ['ring', 'strike', 'jet', 'wave', 'arc']
    for n in only: globals()['build_' + n]()
