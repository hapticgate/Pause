"""Stitch a Storm layout's four repainted sections (paint_storm.py: 1024 x 1536 texels each, tile columns -64 .. 960, rows start .. start+1536)
into one 896 x 4096 loop that wraps both ways, then put the six painted sites back at their exact texels.
  ACROSS  each section's right margin (tile columns 0 .. 63 painted again past column 895) is the painter's own continuation of its right edge:
          the section's columns 0 .. 63 are joined to it on a min-difference VERTICAL seam (story_sketch/stitch.py's seam and multi-band join,
          transposed), so column 895 runs on into column 0;
  DOWN    each 512-row overlap with the next section (the last one wrapping to the top) is joined on a min-difference horizontal seam, the same way;
  SITES   the original tile's pixels under each prop's mask (sites.py) are pasted back, feathered 1 texel: the props and their live overlays
          (StormBaked) stay exactly where they were.
    python3 stitch_storm.py <v> <out.png>      (STORM_WORK: the sections; STORM_ORIG: the r3 tiles)"""
import os, sys, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.normpath(HERE + '/../../src~/story_sketch'))
import sites
from stitch import seam, bands
W, H, OW, OH, MX = 896, 4096, 1024, 1536, 64
STARTS = [0, 1024, 2048, 3072]
WORK = os.environ.get('STORM_WORK', '/tmp/storm_paint')
M = 48

def across(sec):
    """(OH, OW) section -> (OH, W) tile-width section whose column 895 runs on into column 0"""
    T = sec[:, MX:MX + W].copy()
    R = sec[:, MX + W:MX + W + MX]                          # tile columns 0 .. 63, painted as the continuation of column 895
    B = T[:, :MX]
    m, y, err = seam(R.transpose(1, 0, 2), B.transpose(1, 0, 2))   # (64, OH): 1 where R is kept (left of the seam)
    seam_mask = (np.arange(MX)[:, None] < y[None, :]).astype(float).T   # (OH, 64)
    Aext = np.concatenate([T[:, W - M:], R, T[:, MX:MX + M]], 1)
    Bext = np.concatenate([T[:, W - M:], B, T[:, MX:MX + M]], 1)
    mext = np.concatenate([np.ones((OH, M)), seam_mask, np.zeros((OH, M))], 1)
    J = bands(Aext.transpose(1, 0, 2), Bext.transpose(1, 0, 2), mext.T).transpose(1, 0, 2)
    T[:, W - M:] = J[:, :M]; T[:, :MX] = J[:, M:M + MX]; T[:, MX:MX + M] = J[:, M + MX:]
    return T, err, int(y.min()), int(y.max())

def build(v, out):
    d = f'{WORK}/v{v}'
    secs = {}
    for k in range(4):
        a = np.asarray(Image.open(f'{d}/s{k}.png').convert('RGB')).astype(float) / 255
        if a.shape[:2] != (OH, OW): raise SystemExit(f's{k} is {a.shape}')
        secs[k], err, lo, hi = across(a)
        print(f'v{v} s{k}: across rms {err:.4f}, seam columns {lo}..{hi}')
    loop = np.zeros((H, W, 3))
    for k in range(4): loop[(STARTS[k] + np.arange(OH)) % H] = secs[k]
    for k in range(4):
        n = (k + 1) % 4
        y0 = STARTS[n] + (H if n == 0 else 0); y1 = STARTS[k] + OH; h = y1 - y0
        A = secs[k][y0 - STARTS[k]:y0 - STARTS[k] + h]; B = secs[n][:h]
        m, y, err = seam(A, B)
        Mv = min(150, y0 - STARTS[k] - 4, OH - h - 4)
        Aext = np.concatenate([secs[k][y0 - STARTS[k] - Mv:y0 - STARTS[k] + h], secs[n][h:h + Mv]], 0)
        Bext = np.concatenate([secs[k][y0 - STARTS[k] - Mv:y0 - STARTS[k]], secs[n][:h + Mv]], 0)
        mext = np.concatenate([np.ones((Mv, W)), (np.arange(h)[:, None] < y[None, :]).astype(float), np.zeros((Mv, W))], 0)
        loop[(y0 - Mv + np.arange(h + 2 * Mv)) % H] = bands(Aext, Bext, mext)
        print(f'v{v} overlap s{k}->s{n} rows {y0 % H}..{(y0 + h) % H}: rms {err:.4f}, seam rows {int(y.min())}..{int(y.max())}')
    # the six sites back, exactly, with everything the masks hold (the gunship's boiling cloud and the wreck's smoke included: the
    # baked overlays animate those very pixels, so the ground under them must stay the r3 painting's)
    orig = sites.tile(v).astype(float)
    pm = gaussian_filter(sites.mask(v).astype(float), .7, mode='wrap')[..., None]
    loop = orig * pm + loop * (1 - pm)
    Image.fromarray((np.clip(loop, 0, 1) * 255).round().astype(np.uint8)).save(out)
    print('wrote', out)

if __name__ == '__main__': build(int(sys.argv[1]), sys.argv[2])
