"""Desert v1 "Day Dunes" / v4 "Night Dunes" (the Erg Edge, one terrain): the placement data from the plan's own geometry (nothing random).
  -> mask.txt (64 x 292 cells of 14 texels): W the erg's open sand (worms swim it: DesertTuning.SandOnly), B the serir (the hard pebble
     plain west of the sand sea: dust devils walk it, the launch sites stand on it), O the clay pan (mirage glints), C the painted
     features (the Black Knoll, the carcass, the cairns)
  -> ctx.txt  (same grid, one hex digit): 1 Flat under the placed camp and caravan (PROPS), nothing else
python3 data.py <out dir> [overlay png]"""
import sys, os, math, numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation
from scipy.interpolate import CubicSpline
HERE = os.path.dirname(os.path.abspath(__file__))
W, H, CELL, ROWS, COLS = 896, 4096, 14, 292, 64
GROW = 6                                  # the painting may sit a few texels off the plan: every painted feature grows this much
_ys, _xs = [0, 600, 1300, 1900, 2500, 2900, 3300, 3800], [250, 236, 262, 240, 330, 470, 320, 246]
_cs = CubicSpline(_ys + [H], _xs + [_xs[0]], bc_type='periodic')
def erg(y):                                # the sand sea's west edge (sketch.py v2: lobes and bays at three scales, not a ruled line)
    y = np.asarray(y, float)
    return (_cs(y % H) + 16 * np.sin(2 * np.pi * 6 * y / H + .7) + 8 * np.sin(2 * np.pi * 15 * y / H + 2.1)
            + 4 * np.sin(2 * np.pi * 37 * y / H + .3))
K = (150, 2900)                           # the Black Knoll
CLAY = ((345, 1446), 78, 44)              # the clay pan (centre, half-axes)
CARCASS = (566, 512, 648, 716)            # the worm's ribs (x0, y0, x1, y1)
# ---- the story's live props, each PLACED where its people are (DesertAlive.cs: alive.json "props"; the game deals none at random):
PROPS = [('caravan', 132, 3020),          # the camels couched on the hard serir beside the tents, west of them under the knoll's south foot: level with the camp (both come into view together, so the caravan never stands alone), a keep-out clear of it (118 texels, as Ammar's 115) and clear of the barchan train (repaint over plan v2: the train covers 238..470 at the knoll's rows)
         ('camp', 250, 3020)]             # the caravan's tents tucked under the knoll's south-east flank: the only shelter from the west wind
FLAT = {'camp', 'caravan'}
# each kind's opaque footprint at the story's drawn size (DesertPropsTuning.StoryScale .8; measured by Desert v2's alive.footprints)
FOOT = {'camp': (-41, 36, -30, 25), 'caravan': (-44, 38, -48, 41)}

def build():
    yy, xx = np.mgrid[0:H, 0:W]
    serir = xx < erg(yy)
    (cx, cy), rx, ry = CLAY
    clay = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 < 1
    painted = ((xx - K[0]) / 80.) ** 2 + ((yy - K[1]) / 64.) ** 2 < 1                     # the knoll
    painted |= (xx >= CARCASS[0]) & (xx < CARCASS[2]) & (yy >= CARCASS[1]) & (yy < CARCASS[3])
    for y in range(40, H, 150):                                                           # the cairns
        x = float(erg(y)) - 56; painted |= (xx - x) ** 2 + (yy - y) ** 2 < 7 ** 2
    painted = binary_dilation(painted, iterations=GROW)
    lines, ctx = [], []
    flat = np.zeros((H, W), bool)
    for k, x, y in PROPS:
        x0, x1, y0, y1 = FOOT[k]; flat[y + y0:y + y1, x + x0:x + x1] = True
    for r in range(ROWS):
        row = crow = ''
        for c in range(COLS):
            ys = slice(r * CELL, min(H, (r + 1) * CELL)); xs = slice(c * CELL, (c + 1) * CELL)
            if painted[ys, xs].mean() >= .2: ch = 'C'
            elif clay[ys, xs].mean() >= .5: ch = 'O'
            elif serir[ys, xs].mean() >= .5: ch = 'B'
            else: ch = 'W'
            row += ch
            crow += '1' if ch != 'C' and flat[ys, xs].mean() > .5 else '0'
        lines.append(row); ctx.append(crow)
    return lines, ctx

def overlay(lines, ctx, out, plan=HERE + '/plan.png'):
    im = np.asarray(Image.open(plan).convert('RGB')).astype(float)
    tint = {'W': (40, 90, 255), 'O': (255, 230, 40), 'B': (40, 220, 60), 'C': (255, 40, 200)}
    for r, (row, crow) in enumerate(zip(lines, ctx)):
        for c, ch in enumerate(row):
            s = im[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL]; t = np.array(tint[ch]); k = .4 if ch != 'C' else .3
            if crow[c] != '0': t = np.array((255, 120, 0)); k = .6
            im[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL] = s * (1 - k) + t * k
    im = Image.fromarray(im.astype(np.uint8)); h = H // 2
    o = Image.new('RGB', (W * 2 + 8, h)); o.paste(im.crop((0, 0, W, h)), (0, 0)); o.paste(im.crop((0, h, W, H)), (W + 8, 0)); o.save(out)

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    lines, ctx = build()
    open(out + '/mask.txt', 'w').write('\n'.join(lines) + '\n'); open(out + '/ctx.txt', 'w').write('\n'.join(ctx) + '\n')
    s = ''.join(lines); n = len(s)
    print({k: round(s.count(k) / n, 3) for k in 'WOBC'}, 'flat', round(''.join(ctx).count('1') / n, 4))
    overlay(lines, ctx, sys.argv[2] if len(sys.argv) > 2 else out + '/mask_overlay.png', *(sys.argv[3:4]))
