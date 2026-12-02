"""Checks on an installed canopy repaint vs the old tile:  python3 validate.py <key> <old mid.png>
  VerdantBakedTest's disc limits (mean luminance <= .34, value p90 <= .60 inside every keep-out disc), no pink (WorldCue.IsPink),
  layout drift: water (river/marsh) old vs new; water on the FREE ground (outside every disc: where wildfires / launch sites are dealt);
  water under each gun disc and overlay site."""
import sys, json, colorsys, numpy as np
from PIL import Image
from scipy import ndimage as nd
sys.path.insert(0, '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/canopy')
from paint_map import RES, H, W
key, oldp = sys.argv[1], sys.argv[2]
d = RES + key + '/'
new = np.asarray(Image.open(d + 'mid.png').convert('RGB')).astype(np.float32) / 255
old = np.asarray(Image.open(oldp).convert('RGB')).astype(np.float32) / 255
discs = json.load(open(d + 'keepout.json'))['keepouts']
lum = new @ np.array([.2126, .7152, .0722], np.float32); val = new.max(-1)
wl = wp = 0
yy, xx = np.mgrid[0:H, 0:W]
cover = np.zeros((H, W), bool)
for c in discs:
    y0, y1 = max(0, int(c['y'] - c['r'])), min(H, int(c['y'] + c['r'])); x0, x1 = max(0, int(c['x'] - c['r'])), min(W, int(c['x'] + c['r']))
    m = (xx[y0:y1, x0:x1] - c['x']) ** 2 + (yy[y0:y1, x0:x1] - c['y']) ** 2 <= c['r'] ** 2
    if m.sum() == 0: continue
    v = np.sort(val[y0:y1, x0:x1][m]); wl = max(wl, float(lum[y0:y1, x0:x1][m].mean())); wp = max(wp, float(v[int(len(v) * .9)]))
    # the game's cover wraps in y (and x): mark with wrap
    dy = np.abs(yy - c['y']); dy = np.minimum(dy, H - dy); dx = np.abs(xx - c['x']); dx = np.minimum(dx, W - dx)
    if c['r'] < 400: cover |= dx * dx + dy * dy <= c['r'] ** 2
mx, mn = new.max(-1), new.min(-1); s = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
r, g, b = new[..., 0], new[..., 1], new[..., 2]
hue = np.zeros_like(mx); dl = np.maximum(mx - mn, 1e-6)
hue = np.where(mx == r, ((g - b) / dl) % 6, np.where(mx == g, (b - r) / dl + 2, (r - g) / dl + 4)) * 60
pink = int(((s > .25) & (mx > .3) & (hue >= 285) & (hue <= 352)).sum())
def water(a):
    R, G, B = a[..., 0], a[..., 1], a[..., 2]
    w = nd.uniform_filter(((B > R + .02) & (G > R + .015) & (a.max(-1) < .5)).astype(np.float32), 7) > .6
    return nd.binary_opening(w, iterations=2)
wo, wn = water(old), water(new)
free = ~cover
print(f'{key}: discs {len(discs)} worst mean lum {wl:.3f} (<= .34) worst p90 {wp:.3f} (<= .60) -> {"OK" if wl <= .34 and wp <= .60 else "FAIL"}')
print(f'{key}: pink texels {pink}')
print(f'{key}: water share old {wo.mean():.3f} new {wn.mean():.3f}; IoU {(wo & wn).sum() / max((wo | wn).sum(), 1):.3f}')
print(f'{key}: free ground {free.mean():.3f}; water on free ground old {wo[free].mean():.4f} new {wn[free].mean():.4f}')
try:
    guns = json.load(open(d + 'guns.json'))['guns']
    bad = []
    for gn in guns:
        m = (xx - gn['x']) ** 2 + (yy - gn['y']) ** 2 <= (gn['r'] * .5) ** 2
        if wn[m].mean() > wo[m].mean() + .15: bad.append((gn['i'], round(float(wo[m].mean()), 2), round(float(wn[m].mean()), 2)))
    print(f'{key}: gun discs {len(guns)}; wetter by > .15 at the core: {bad}')
except FileNotFoundError: pass
