"""Placement overlay of an installed wild loop: the drawn ground, the mask cells (W water blue, O open green, B built / keep-out amber,
C ground untinted), every alive overlay's keep-out disc (red rings, labelled with its kind), and the cannon-ground discs (white rings, 'G').
    python3 wild_placement.py <frost_v1|frost_v4|tide_v1|tide_v4> <out.png>"""
import sys, os, json, numpy as np
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import wild_alive as wa
import alive_fx as fx

TINT = {'W': (40, 110, 255), 'O': (40, 220, 90), 'B': (255, 170, 30)}


def render(name, out):
    L = wa.LOOPS[name]; d = L['folder']
    g = fx.load_drawn(d + 'mid.png', L['world'])
    if name == 'tide_v4': g = g * .55
    im = Image.fromarray((np.clip(g, 0, 1) * 255).astype(np.uint8)).convert('RGBA')
    rows = open(d + 'mask.txt').read().split()
    ov = Image.new('RGBA', im.size, (0, 0, 0, 0)); dr = ImageDraw.Draw(ov)
    ch = im.height / len(rows); cw = im.width / len(rows[0])
    for r, row in enumerate(rows):
        for c, k in enumerate(row):
            if k in TINT: dr.rectangle([c * cw, r * ch, (c + 1) * cw - 1, (r + 1) * ch - 1], fill=TINT[k] + (70,))
    j = json.load(open(d + 'overlays.json'))
    for k in j['keepouts']:
        dr.ellipse([k['x'] - k['r'], k['y'] - k['r'], k['x'] + k['r'], k['y'] + k['r']], outline=(255, 50, 50, 255), width=2)
        dr.text((k['x'] + k['r'] + 2, k['y'] - 6), k['kind'], fill=(255, 90, 90, 255))
    for k in (json.load(open(d + 'guns.json'))['guns'] if os.path.exists(d + 'guns.json') else []):     # the gun ground (story_sketch/gun_ground.py)
        dr.ellipse([k['x'] - k['r'], k['y'] - k['r'], k['x'] + k['r'], k['y'] + k['r']], outline=(255, 255, 255, 255), width=3)
        dr.text((k['x'] - 4, k['y'] - 6), 'G', fill=(255, 255, 255, 255))
    Image.alpha_composite(im, ov).convert('RGB').save(out)


if __name__ == '__main__':
    render(*sys.argv[1:3])
