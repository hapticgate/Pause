"""The six painted sites of each Storm layout, kept at their exact texels through the deck repaint.
The props were baked into the four layouts in different liveries over different cloud, so a prop's own pixels are the ones whose STRUCTURE
agrees across the four layouts (local luminance pattern, normalised, correlated pairwise in a 5 x 5 window) while the cloud round it does not.
Per kind: agreement > THR, closed, holes filled, small bits dropped, dilated 2 texels. The mask is placed at each layout's site texel.
The repaint pastes the original tile back under it (feathered) and the pixel finish leaves it alone, so the live overlays (cut from these
very pixels) still sit exactly on their lamps.
    python3 sites.py <v> <out_mask.png>      (L mask, 896 x 4096, 255 = the prop's own pixels)"""
import json, os, sys, numpy as np
from PIL import Image
from scipy import ndimage as nd
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(HERE + '/../../..')                      # Pause/Assets/Art
RES = ROOT + '/Backgrounds/Resources/Worlds/Storm/Backdrop3/'
PL = ROOT + '/Worlds/Storm/placement_r1~/'
W, H = 896, 4096
S = 1080 * .98 / 896
THR, PAD = .42, 24
ORIG = os.environ.get('STORM_ORIG', '')                          # folder holding the ORIGINAL v<n>_mid.png (the tiles before the repaint)

def tile(v):
    p = f'{ORIG}/v{v}_mid.png' if ORIG else RES + f'v{v}/mid.png'
    return np.asarray(Image.open(p).convert('RGB')).astype(np.float32) / 255

def inst(v): return json.load(open(PL + f'install_storm_v{v}.json'))['overlays']

def crop(a, cx, cy, n):
    ys = (cy - n // 2 + np.arange(n)) % H; xs = (cx - n // 2 + np.arange(n)) % W; return a[np.ix_(ys, xs)]

def norm(c):
    g = c.mean(-1); g = g - nd.uniform_filter(g, 15); return g / (np.sqrt(nd.uniform_filter(g * g, 15)) + .02)

def kind_mask(kind, tiles):
    cs = []
    for v in (1, 2, 3, 4):
        for o in inst(v):
            if o['kind'] == kind: n = int(round(o['frame_px'][0] / S)) + PAD; cs.append(norm(crop(tiles[v], *o['site_texel'], n)))
    n = min(c.shape[0] for c in cs); cs = [c[(c.shape[0] - n) // 2:(c.shape[0] - n) // 2 + n, (c.shape[0] - n) // 2:(c.shape[0] - n) // 2 + n] for c in cs]
    acc, k = 0, 0
    for i in range(len(cs)):
        for j in range(i + 1, len(cs)):
            num = nd.uniform_filter(cs[i] * cs[j], 5); den = np.sqrt(nd.uniform_filter(cs[i] ** 2, 5) * nd.uniform_filter(cs[j] ** 2, 5)) + 1e-4
            acc = acc + num / den; k += 1
    m = acc / k > THR
    m = nd.binary_closing(m, iterations=3); m = nd.binary_fill_holes(m)
    lab, nl = nd.label(m); sz = nd.sum(m, lab, range(1, nl + 1)); m = np.isin(lab, 1 + np.where(sz >= 80)[0])
    return nd.binary_dilation(m, iterations=2)

def mask(v):
    tiles = {u: tile(u) for u in (1, 2, 3, 4)}
    km = {}
    out = np.zeros((H, W), bool)
    for o in inst(v):
        k = o['kind']
        if k not in km: km[k] = kind_mask(k, tiles)
        m = km[k]; n = m.shape[0]; cx, cy = o['site_texel']
        ys = (cy - n // 2 + np.arange(n)) % H; xs = (cx - n // 2 + np.arange(n)) % W
        out[np.ix_(ys, xs)] |= m
    return out

if __name__ == '__main__':
    v = int(sys.argv[1]); Image.fromarray((mask(v) * 255).astype(np.uint8)).save(sys.argv[2])
