"""Stitch a wild loop's four painted sections into one 896 x 4096 loop with the shared story_sketch/stitch.py (minimum-difference seams,
multi-band joins), then render a crop strip at every section join and at the loop wrap for the seam vetting (user: "make sure you are
vetting your stiching"): each strip is the 896-wide band round the join, 2x, with the join row marked at the edges.
    WORK=<paint dir> python3 wild_stitch.py <frost_v1|frost_v4|tide_v1> <out.png> <seams.png>"""
import sys, os, numpy as np
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'story_sketch'))
import paint, stitch
import paint_wild

# which ends of each section were painted with a finished neighbour band pasted in (paint_wild.prepare without NOBANDS)
DEP = {'frost_v1': {}, 'frost_v4': {}, 'tide_v1': {}}      # (frost_v1 s1 was repainted without bands; s2's pasted band is the OLD s1's, so no end is pinned)


def run(name, out, seams):
    paint.HERE = paint_wild.WORK
    paint.WORLDS[name] = dict(starts=paint_wild.STARTS)
    stitch.DEP[name] = DEP.get(name, {})
    loop = stitch.build(name, out)
    joins = [1024, 2048, 3072, 0]
    strips = []
    for j in joins:
        rows = (j - 120 + np.arange(240)) % 4096
        s = Image.fromarray((loop[rows] * 255).round().astype(np.uint8)).resize((896, 480), Image.NEAREST)
        d = ImageDraw.Draw(s)
        d.line([(0, 240), (14, 240)], fill=(255, 60, 60), width=3); d.line([(882, 240), (896, 240)], fill=(255, 60, 60), width=3)
        d.text((20, 6), '%s join at row %d%s' % (name, j, ' (the loop wrap)' if j == 0 else ''), fill=(255, 255, 0))
        strips.append(s)
    sheet = Image.new('RGB', (896, 480 * len(strips) + 6 * (len(strips) - 1)), (0, 0, 0))
    for i, s in enumerate(strips): sheet.paste(s, (0, i * 486))
    sheet.save(seams)


if __name__ == '__main__':
    run(*sys.argv[1:4])
