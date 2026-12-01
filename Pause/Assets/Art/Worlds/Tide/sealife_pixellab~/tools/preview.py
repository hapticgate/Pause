"""One still review sheet (no video): old vs new frame strips per species, on the real water at in-game scale, plus a mid-motion
frame on a bigger crop of the ground. python3 tools/preview.py OUT.png  (after tools/build.py)"""
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..'))
RES = os.path.join(ASSETS, 'Art/Backgrounds/Resources/Worlds')
TEX = 1080 / 896.0                         # screen px (1080 px phone) per ground texel at the .49 altitude
# water crops (tile px): Tide v3's channel, Frost v1's widest lead
WATER = {'Tide': ('Tide/Backdrop3/v3/mid.png', 418, 194), 'Frost': ('Frost/Backdrop3/v1/mid.png', 567, 1862)}
# the old cells' drawn width on the phone (px): Tide's are cut at their drawn px; Frost's 128 cell is drawn at FrostPropsTuning.Size
FROST_OLD_PX = {'whale': 54 * 1.2, 'orca': 46 * 1.2, 'narwhal_0': 52 * 1.2}


def font(n):
    try: return ImageFont.load_default(size=n)
    except TypeError: return ImageFont.load_default()


def sheet_frames(world, atlas, prefix):
    j = json.load(open(f'{RES}/{world}/Backdrop3/{atlas}.json'))
    im = Image.open(f'{RES}/{world}/Backdrop3/{atlas}.png').convert('RGBA')
    out = []
    for s in sorted([s for s in j['sprites'] if s['n'].rsplit('_', 1)[0] == prefix], key=lambda s: s['n']):
        y = im.height - s['y'] - s['h']
        out.append((im.crop((s['x'], y, s['x'] + s['w'], y + s['h'])), s))
    return out, j


def on_canvas(fr, s, C):
    """a trimmed frame back on its canvas (pivot = canvas centre)"""
    c = Image.new('RGBA', (C, C), (0, 0, 0, 0))
    px, py = s.get('px') or .5, s.get('py') or .5
    x = int(round(C / 2 - px * s['w'])); y = int(round(C / 2 - (1 - py) * s['h']))
    c.alpha_composite(fr, (x, y)); return c


def water(world, w, h):
    p, cx, cy = WATER[world]
    t = Image.open(f'{RES}/{p}').convert('RGBA')
    tw, th = int(w / TEX), int(h / TEX)
    crop = t.crop((cx - tw // 2, cy - th // 2, cx - tw // 2 + tw, cy - th // 2 + th))
    return crop.resize((w, h), Image.NEAREST)


def strip(world, cells, cell_px, zoom, label, per_row=20):
    """cells: canvas images; each drawn at cell_px phone px, x zoom (nearest), on the world's water"""
    W = int(round(cell_px * zoom)); rows = (len(cells) + per_row - 1) // per_row
    out = Image.new('RGBA', (per_row * W, rows * W + 22), (16, 18, 22, 255))
    d = ImageDraw.Draw(out); d.text((4, 3), label, fill=(225, 228, 230, 255), font=font(15))
    for i, c in enumerate(cells):
        bg = water(world, W, W)
        k = c.resize((W, W), Image.NEAREST)
        bg.alpha_composite(k)
        out.paste(bg, ((i % per_row) * W, 22 + (i // per_row) * W))
    return out


def main(dst):
    blocks = []
    tl = TEX  # (unused in the old Tide path: its cells are already phone px)
    # ---- Tide whale pairs
    old_t, _ = sheet_frames('Tide', 'props', 'whales_0')
    dive, _ = sheet_frames('Tide', 'whales_dive', 'whales_dive_0')
    wake, _ = sheet_frames('Tide', 'whales_dive', 'whales_wake_0')
    rise, _ = sheet_frames('Tide', 'whales_dive', 'whales_rise_0')
    C_old = 200
    old_cells = [on_canvas(f, s, C_old) for f, s in (rise + old_t[2:14] + dive + wake)]
    new_t, jt = sheet_frames('Tide', 'sealife', 'whales2_0')
    meta = jt['kinds']['whales2_0']; C = meta['canvas']; sc = meta['scale']
    new_cells = [on_canvas(f, s, C) for f, s in new_t]
    blocks.append(strip('Tide', old_cells, C_old, .8, 'TIDE  old whale pair (rise 3, surfaced 12, dive 6, wake 1) -- x0.8 of the phone', 22))
    blocks.append(strip('Tide', new_cells, C * sc, .8, f'TIDE  new PixelLab whale pair, {len(new_cells)} frames @ {meta["ms"]} ms -- x0.8 of the phone', 20))
    hero = [(new_cells[k], C * sc, 'Tide') for k in (8, 14, 27, 32)]
    # ---- Frost
    for prefix_old, prefix_new, label in (('whale', 'whale2', 'beluga (whale)'), ('orca', 'orca2', 'orcas'), ('narwhal_0', 'narwhal2', 'narwhals')):
        of, _ = sheet_frames('Frost', 'props', prefix_old)
        nf, jf = sheet_frames('Frost', 'sealife', prefix_new)
        m = jf['kinds'][prefix_new]
        old_px = FROST_OLD_PX[prefix_old]
        blocks.append(strip('Frost', [on_canvas(f, s, 128) for f, s in of], old_px, 2, f'FROST  old {label}, 8 cells -- x2 of the phone', 20))
        new_px = old_px * m['scale']
        cells = [on_canvas(f, s, m['canvas']) for f, s in nf]
        blocks.append(strip('Frost', cells, new_px, 2, f'FROST  new PixelLab {label}, {len(cells)} frames @ {m["ms"]} ms -- x2 of the phone', 20))
        hero.append((cells[len(cells) // 3], new_px, 'Frost'))
    # ---- mid-motion frames on a bigger crop of the real ground, at 1x and 2x the phone
    H = 300
    panel = Image.new('RGBA', (len(hero) * (H + 8), H * 2 + 40), (16, 18, 22, 255))
    d = ImageDraw.Draw(panel); d.text((4, 3), 'mid-motion on Tide v3 / Frost v1 water: top 1x the phone (1080 px wide screen), bottom 2x', fill=(225, 228, 230, 255), font=font(15))
    for i, (c, px, world) in enumerate(hero):
        for z, yo in ((1, 22), (2, 22 + H + 8)):
            bg = water(world, H, H)
            w = int(round(px * z)); k = c.resize((w, w), Image.NEAREST)
            bg.alpha_composite(k, ((H - w) // 2, (H - w) // 2))
            panel.paste(bg, (i * (H + 8), yo))
    blocks.append(panel)
    Wd = max(b.width for b in blocks)
    out = Image.new('RGBA', (Wd, sum(b.height + 10 for b in blocks)), (16, 18, 22, 255))
    y = 0
    for b in blocks: out.paste(b, (0, y)); y += b.height + 10
    out.convert('RGB').save(dst, optimize=True)
    print(dst, out.size)


if __name__ == '__main__':
    main(sys.argv[1])
