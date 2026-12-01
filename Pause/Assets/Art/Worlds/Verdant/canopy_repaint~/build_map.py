"""Stitch the four canopy sections (min-error seam cut in each 320-row overlap, wrap included), finish, install into the workspace.
  python3 build_map.py <key> stitch|finish|install"""
import sys, os, json, numpy as np
from PIL import Image
from scipy import ndimage as nd
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from paint_map import SCR, RES, STARTS, CTX, SPAN, H, W, MAPS, WS
from finish2 import finish2
sys.path.insert(0, WS + '/Pause/Assets/Art/Worlds/src~/story_sketch')
from install import knee_rgb   # install.py's knee (the same function)

def load_secs(work):
    return [np.asarray(Image.open(f'{work}/s{k}.png').convert('RGB').resize((W, SPAN), Image.LANCZOS)).astype(np.float32) / 255 for k in range(4)]

def seam(u, l):
    """u, l: (n, W, 3) the same tile rows from the upper and the lower section; returns per column the first row taken from l"""
    n = u.shape[0]
    c = nd.gaussian_filter(np.abs(u - l).sum(-1), 1.0)
    # keep the cut in the middle 200 rows of the 320 overlap (a section's edge rows are its weakest)
    m = (n - 200) // 2; c[:m] += 50; c[n - m:] += 50
    D = c.copy(); B = np.zeros_like(c, dtype=np.int8)
    for x in range(1, W):
        p = D[:, x - 1]
        up = np.r_[np.inf, p[:-1]]; dn = np.r_[p[1:], np.inf]
        st = np.stack([up, p, dn]); a = st.argmin(0)
        D[:, x] += st[a, np.arange(n)]; B[:, x] = a - 1
    y = np.zeros(W, int); y[-1] = int(D[:, -1].argmin())
    for x in range(W - 1, 0, -1): y[x - 1] = y[x] + B[y[x], x]
    return y, float(c[y, np.arange(W)].mean())

def stitch(key):
    work = f'{SCR}/maps/{key}'; S = load_secs(work)
    out = np.zeros((H, W, 3), np.float32); owner = np.full((H, W), -1, int)
    cuts = {}
    for k in range(4):                      # boundary at STARTS[k]: upper = section k-1 (mod 4), lower = section k
        b = STARTS[k]; up = (k - 1) % 4
        rows = np.arange(b - CTX, b + CTX)  # tile rows (may be negative = wrap)
        u = S[up][rows - (STARTS[up] - CTX) + (H if k == 0 else 0)]
        l = S[k][rows - (b - CTX)]
        y, err = seam(u, l); cuts[k] = (y + b - CTX, err)
        print(f'{key} seam at row {b}: cut rows {y.min() + b - CTX}..{y.max() + b - CTX}, mean |diff| {err:.3f}')
    for k in range(4):
        top = cuts[k][0]; bot = cuts[(k + 1) % 4][0] + (H if k == 3 else 0)
        for x in range(W):
            rr = np.arange(top[x], bot[x])
            out[rr % H, x] = S[k][rr - (STARTS[k] - CTX), x]
    Image.fromarray((out * 255).round().astype(np.uint8)).save(f'{work}/loop.png')
    json.dump({str(k): [int(cuts[k][0].min()), int(cuts[k][0].max()), round(cuts[k][1], 3)] for k in cuts}, open(f'{work}/cuts.json', 'w'))

CALM = {'v1'}
def calm_water(key, a):
    """the plan's water where the painting shows water (teal, not white): the high-frequency hatching smoothed out (sigma 2.4, normalised
    inside the mask so the banks do not bleed in); white water at the falls and its rims left as painted"""
    from paint_map import ART
    cls = np.asarray(Image.open(ART + f'backdrop_story_{key}~/class.png').convert('RGB'))
    R, G, B = a[..., 0], a[..., 1], a[..., 2]
    m = (cls == (0, 0, 255)).all(-1) & (B > R) & (a.max(-1) < .42)
    white = nd.binary_dilation(a.min(-1) > .38, iterations=5)
    m = nd.binary_erosion(m, iterations=2) & ~white
    w = nd.gaussian_filter(m.astype(np.float32), 2.4, mode='wrap')
    out = a.copy()
    for ch in range(3):
        sm = nd.gaussian_filter(np.where(m, a[..., ch], 0), 2.4, mode='wrap') / np.maximum(w, 1e-3)
        out[..., ch] = np.where(m, sm, a[..., ch])
    print('calmed', int(m.sum()), 'water texels')
    return out

def finish(key):
    work = f'{SCR}/maps/{key}'; c = MAPS[key]
    a = np.asarray(Image.open(f'{work}/loop.png').convert('RGB')).astype(np.float32) / 255
    if key == 'v4':                         # the same planet: the painting's colours mapped onto the (new) Swamp Delta's, channel by channel
        b = np.asarray(Image.open(RES + 'v2/mid.png').convert('RGB')).astype(np.float32) / 255
        for ch in range(3):
            src = a[..., ch].ravel(); ref = np.sort(b[..., ch].ravel())
            rk = np.argsort(np.argsort(src, kind='stable'), kind='stable') / (len(src) - 1)
            a[..., ch] = ref[(rk * (len(ref) - 1)).astype(int)].reshape(a.shape[:2])
    if key in CALM:                         # the painter kept image 1's diagonal hatching on the rivers: calmed before the finish
        a = calm_water(key, a)
    r, pal = finish2(c['world'], a)
    r8 = (r * 255).round().astype(np.uint8)
    if key in ('v1', 'v2'): r8 = knee_rgb(r8)
    if key == 'v2':                         # install.py verdant2: the island nose's soft dim (the landmark limit)
        yy, xx = np.mgrid[0:H, 0:W]; e = ((xx - 490) / 230.) ** 2 + ((yy - 1150) / 200.) ** 2
        k = 1 - .08 * np.clip((1.6 - e) / .6, 0, 1)
        r8 = np.clip(np.rint(r8 * k[..., None]), 0, 255).astype(np.uint8)
    Image.fromarray(r8).save(f'{work}/finished.png')

def install(key):
    work = f'{SCR}/maps/{key}'; d = RES + key + '/'
    rgb = np.asarray(Image.open(f'{work}/finished.png').convert('RGB'))
    Image.fromarray(np.dstack([rgb, np.full((H, W), 255, np.uint8)]), 'RGBA').save(d + 'mid.png', optimize=True)
    if key in ('v1', 'v2'):
        Image.fromarray(rgb).resize((448, 2048), Image.LANCZOS).convert('RGBA').save(d + 'sky.png', optimize=True)
    if key == 'v4':
        story = WS + '/Pause/Assets/Art/Worlds/Verdant/backdrop_story_v4~'
        sys.path.insert(0, story); sys.path.insert(0, WS + '/Pause/Assets/Art/Worlds/src~/story_sketch')
        import overlays as vo
        before = sorted(f for f in os.listdir(d) if f.startswith('ov_') and f.endswith('.png'))
        for old in before: os.remove(d + old)
        vo.build(d + 'mid.png', d)
        after = sorted(f for f in os.listdir(d) if f.startswith('ov_') and f.endswith('.png'))
        print('v4 overlays', before, '->', after)

if __name__ == '__main__':
    key, step = sys.argv[1:3]
    {'stitch': stitch, 'finish': finish, 'install': install}[step](key)
