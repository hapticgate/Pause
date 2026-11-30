"""Desert v3 "Salt Flat" (the Dry Lake): the placement data from the plan's own geometry (nothing random).
  -> mask.txt (64 x 292 cells of 14 texels): W the lunette sand on the east shore (the basin's only soft sand: worms swim it,
     DesertTuning.SandOnly), O the salt crust (mirage glints: the hottest, flattest, palest ground), B the hard ground -- the playa's
     cracked clay, the shorelines and the gravel fans (dust devils walk the fans, the launch sites stand on the clay), C the painted
     features (the brine pool and its puddles, the racetrack islet and its stones' tracks, the mud deltas)
  -> ctx.txt  (same grid): 4 Shore round the brine pool (the only water), nothing else: the wild basin has no props (StoryKinds: none)
python3 data.py <out dir> [overlay png]"""
import sys, os, math, numpy as np
from scipy.ndimage import binary_dilation
from scipy.interpolate import CubicSpline
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE + '/../backdrop_story_v1~')
W, H, CELL, ROWS, COLS = 896, 4096, 14, 292, 64
GROW = 6
CX, CY = 452, 2048
_ys, _xs = [0, 700, 1400, 2048, 2700, 3400], [720, 706, 690, 684, 692, 708]
_cs = CubicSpline(_ys + [H], _xs + [_xs[0]], bc_type='periodic')
def lun(y): return _cs(np.asarray(y) % H)          # the lunettes' west foot (sketch.py)
BP = (470, 2380)                                    # the brine pool
HARM = ((2, .10, .6), (3, .13, 1.9), (5, .07, .4), (7, .05, 2.6))
IS = (330, 640)                                     # the racetrack islet

def build():
    yy, xx = np.mgrid[0:H, 0:W]
    sand = xx >= lun(yy)
    crust = ((xx - CX) / 170.) ** 2 + ((yy - CY - 60) / 1300.) ** 2 < 1
    # the brine pool (its salt margin, lobed) and its two puddles
    a = np.arctan2((yy - BP[1]) / 148., (xx - BP[0]) / 60.); r = 1 + sum(A * np.sin(m * a + p) for m, A, p in HARM)
    painted = ((xx - BP[0]) / 60.) ** 2 + ((yy - BP[1]) / 148.) ** 2 < (r * 1.04) ** 2
    for (x, y, rx, ry) in ((BP[0] + 58, BP[1] - 170, 22, 30), (BP[0] - 44, BP[1] + 178, 18, 24)):
        painted |= ((xx - x) / rx) ** 2 + ((yy - y) / ry) ** 2 < 1
    painted |= ((xx - IS[0]) / 38.) ** 2 + ((yy - IS[1]) / 30.) ** 2 < 1                    # the islet
    painted |= (xx > IS[0] + 30) & (xx < IS[0] + 330) & (yy > IS[1] - 46) & (yy < IS[1] + 52)   # its sailing stones' tracks
    for (x, y) in ((262, 1880), (258, 3200)):                                                # the mud deltas
        painted |= ((xx - x - 12) / 30.) ** 2 + ((yy - y) / 38.) ** 2 < 1
    water = binary_dilation(painted, iterations=GROW)
    near = binary_dilation(painted, iterations=GROW + 30) & ~water & (np.abs(yy - BP[1]) < 320) & (np.abs(xx - BP[0]) < 160)
    lines, ctx = [], []
    for rr in range(ROWS):
        row = crow = ''
        for c in range(COLS):
            ys = slice(rr * CELL, min(H, (rr + 1) * CELL)); xs = slice(c * CELL, (c + 1) * CELL)
            if water[ys, xs].mean() >= .2: ch = 'C'
            elif sand[ys, xs].mean() >= .5: ch = 'W'
            elif crust[ys, xs].mean() >= .5: ch = 'O'
            else: ch = 'B'
            row += ch
            crow += '4' if ch != 'C' and near[ys, xs].mean() > .5 else '0'
        lines.append(row); ctx.append(crow)
    return lines, ctx

if __name__ == '__main__':
    from data import overlay                        # (Desert v1's: the mask over the plan)
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    lines, ctx = build()
    open(out + '/mask.txt', 'w').write('\n'.join(lines) + '\n'); open(out + '/ctx.txt', 'w').write('\n'.join(ctx) + '\n')
    s = ''.join(lines); n = len(s)
    print({k: round(s.count(k) / n, 3) for k in 'WOBC'}, 'shore', round(''.join(ctx).count('4') / n, 4))
    overlay(lines, ctx, sys.argv[2] if len(sys.argv) > 2 else out + '/mask_overlay.png', HERE + '/plan.png')
