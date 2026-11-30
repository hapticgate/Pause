"""Side-by-side STYLE CHECK at in-game scale (1 px = 1 phone px, the tile at 1080 x .98 / 896), each tile drawn with its own world's in-game
grade (BackdropGrade's value lift: Verdant's variant brightness, Frost's 1.95 lift and 1.05 saturation, Ember as painted):
    python3 style_compare.py <out.png> <title> <json: [[label, path, world, variant, [x0, y0, x1, y1]], ...] in rows: [[...row 1...], [...row 2...]]>"""
import sys, json, numpy as np
from PIL import Image, ImageDraw, ImageFont
S = 1080 * .98 / 896
LIFT = {('Verdant', 1): .95, ('Verdant', 2): .9, ('Verdant', 3): .95, ('Frost', 1): 1.95, ('Frost', 2): 1.95, ('Frost', 3): 1.95, ('Frost', 4): 1.95, ('Ember', 2): 1.0}
SAT = {'Frost': 1.05}
def F(s, b=False): return ImageFont.truetype('/System/Library/Fonts/Helvetica.ttc', s, index=1 if b else 0)

def drawn(a, world, v):
    k = LIFT.get((world, v), 1.); val = a.max(-1); nv = 1 - np.power(np.clip(1 - val, 0, 1), k)
    out = a * (nv / np.maximum(val, 1e-4))[..., None]
    s = SAT.get(world, 1.)
    if s != 1. and k > 1:
        lum = (out * [.2126, .7152, .0722]).sum(-1, keepdims=True); out = lum + (out - lum) * (1 + (s - 1) * min(1, (k - 1) / (k - 1)))
    return np.clip(out, 0, 1)

def panel(label, path, world, v, box):
    a = np.asarray(Image.open(path).convert('RGB').crop(tuple(box))).astype(float) / 255
    im = Image.fromarray((drawn(a, world, v) * 255).round().astype(np.uint8))
    return label, im.resize((round(im.width * S), round(im.height * S)), Image.NEAREST)

if __name__ == '__main__':
    out, title, rows = sys.argv[1], sys.argv[2], json.loads(sys.argv[3])
    R = [[panel(*c) for c in row] for row in rows]
    PAD, TOP, LAB = 20, 70, 34
    W = max(sum(im.width for _, im in row) + PAD * (len(row) + 1) for row in R)
    H = TOP + sum(max(im.height for _, im in row) + LAB + PAD for row in R)
    o = Image.new('RGB', (W, H), (16, 18, 22)); d = ImageDraw.Draw(o)
    d.text((PAD, 18), title, font=F(30, True), fill=(255, 255, 255))
    y = TOP
    for row in R:
        x = PAD
        for lab, im in row:
            d.text((x, y), lab, font=F(19), fill=(200, 204, 210)); o.paste(im, (x, y + LAB)); x += im.width + PAD
        y += max(im.height for _, im in row) + LAB + PAD
    o.save(out); print(out, o.size)
