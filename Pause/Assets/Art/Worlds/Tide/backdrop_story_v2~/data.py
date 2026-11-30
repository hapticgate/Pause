"""Tide v2 "The Greyling Field": the placement data from the plan's class map (class.png: sketch.py rendered with CLASSMAP=classmap.json).
    python3 data.py [art.png]   -> tide2_mask.txt, tide2_discs.json (+ tide2_overlay.png over the art)
What may lie where is the story's (story.md, "Placement"): the game deals its pieces, launch pads, crests and marine life ONLY on the open deep
water -- the Outer Water at both ends of the loop and the Sound's wide south reach below Tern; everything else (both banks, the drop-offs, the
Narrows, the Anchorage with the Merrow, every rig, buoy, wire and wreck) is covered by keep-out discs. Nothing random: all from the plan."""
import json, os, sys, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..', 'src~', 'story_sketch'))
from build_data import W, H, C, cells, cover, overlay
a = np.asarray(Image.open(HERE + '/class.png').convert('RGB')).astype(int)
def cls(n): return (a == np.array(C[n])).all(-1)
sea, channel, shallow, mud = cls('sea'), cls('channel'), cls('shallow'), cls('mud')
yy = np.mgrid[0:H, 0:W][0]
OUTER = (yy >= 3640) | (yy < 650)           # the Outer Water, over the loop's seam
SOUTH = (yy >= 2780) & (yy < 3640)          # the Sound's wide south reach (Tern's tug and buoys are painted: their own class, so covered)
deep = sea | channel
free = deep & (OUTER | SOUTH)
# the mask: W where the ground IS water (every class but the painted steel, wrecks and buoys), C elsewhere; nothing is Built or Open
maskw = sea | channel | shallow | mud
def cell(ys, xs): return 'W' if maskw[ys, xs].mean() >= .9 else 'C'
lines = cells(cell)
from scipy.ndimage import binary_opening
region = binary_opening(~free, iterations=2)     # hairlines of the plan (the tow wire's dashes) are not structures
# every channel buoy (and the one adrift) is a painted prop out on open water: keep it covered whatever the opening did to its few pixels
BUOYS = [(247, 3640), (688, 3640), (307, 3150), (631, 3150), (328, 2700), (544, 2700), (355, 1460), (619, 1460), (230, 700), (662, 700), (523, 2080), (302, 2190)]
xx = np.mgrid[0:H, 0:W][1]
for bx, by in BUOYS: region |= (xx - bx) ** 2 + (yy - by) ** 2 <= 12 ** 2
discs = cover(region, pad=8, rmin=18, stop=.0002)
def kind(d):
    x, y = d['x'], d['y']
    if 2900 <= y < 3260 and x < 360: return 'tern'
    if 2200 <= y < 2760 and x > 560: return 'marta'
    if 1700 <= y < 2120 and x < 420: return 'kestrel'
    if 850 <= y < 1380 and x > 560: return 'merrow'
    if y >= 2780 or y < 650: return 'sound' if x > 200 and x < 700 else 'bank'
    return 'bank' if x < cxw(y) else ('sound' if x < 620 else 'shoal')
def cxw(y): return 400
for i, d in enumerate(discs): d['i'] = i; d['kind'] = kind(d)
discs = [dict(i=d['i'], kind=d['kind'], x=d['x'], y=d['y'], r=d['r']) for d in discs]
# (the GUN GROUND is guns.py -> Backdrop3/v2/guns.json via gun_ground.py: the painted gun barges and the wrecks' decks)
open(HERE + '/tide2_mask.txt', 'w').write('\n'.join(lines) + '\n')
json.dump(discs, open(HERE + '/tide2_discs.json', 'w'))
import collections
print(len(discs), 'discs', collections.Counter(''.join(lines)), 'free share %.3f' % free.mean())
if len(sys.argv) > 1: overlay('tide', sys.argv[1], lines, discs, HERE + '/tide2_overlay.png')
