#!/usr/bin/env python3
"""Composes the CHEST HAUL and RARE FINDS shop icons from the game's own art (no drawn shapes): the vault chest, the star
dust sprite and the up-arrow of the Atom Rush icon, on the 64 px grid with the #111735 outline, upscaled nearest 4x.
Standard library only.  usage: python3 -I compose_chest_boosts.py <Pause/Assets/Art>"""
import colorsys, os, struct, sys, zlib

OUTLINE = (0x11, 0x17, 0x35, 255)
GRID, SCALE = 64, 4


def read_png(path):
    data = open(path, 'rb').read()
    pos, idat, palette, trns = 8, b'', None, b''
    while pos < len(data):
        n = struct.unpack('>I', data[pos:pos + 4])[0]
        kind, body = data[pos + 4:pos + 8], data[pos + 8:pos + 8 + n]
        if kind == b'IHDR':
            w, h, depth, colour = struct.unpack('>IIBB', body[:10])
            assert depth == 8 and body[12] == 0, path
        elif kind == b'PLTE':
            palette = body
        elif kind == b'tRNS':
            trns = body
        elif kind == b'IDAT':
            idat += body
        pos += 12 + n
    size = {2: 3, 3: 1, 6: 4}[colour]
    raw, stride = zlib.decompress(idat), w * size
    prev, rows, at = bytearray(stride), [], 0
    for _ in range(h):
        kind, line = raw[at], bytearray(raw[at + 1:at + 1 + stride])
        at += 1 + stride
        for i in range(stride):
            a = line[i - size] if i >= size else 0
            b, c = prev[i], prev[i - size] if i >= size else 0
            if kind == 1:
                line[i] = (line[i] + a) & 255
            elif kind == 2:
                line[i] = (line[i] + b) & 255
            elif kind == 3:
                line[i] = (line[i] + (a + b) // 2) & 255
            elif kind == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[i] = (line[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        prev = line
        row = []
        for x in range(w):
            px = line[x * size:x * size + size]
            if colour == 6:
                row.append(tuple(px))
            elif colour == 2:
                row.append((px[0], px[1], px[2], 255))
            else:
                k = px[0]
                row.append(tuple(palette[3 * k:3 * k + 3]) + (trns[k] if k < len(trns) else 255,))
        rows.append(row)
    return rows


def write_png(path, rows):
    h, w = len(rows), len(rows[0])
    raw = b''.join(b'\x00' + bytes(v for px in row for v in px) for row in rows)

    def chunk(kind, body):
        return struct.pack('>I', len(body)) + kind + body + struct.pack('>I', zlib.crc32(kind + body))

    with open(path, 'wb') as out:
        out.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0))
                  + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


def solid_box(rows):
    pts = [(x, y) for y, row in enumerate(rows) for x, px in enumerate(row) if px[3] >= 200]
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    return min(xs), min(ys), max(xs) + 1, max(ys) + 1


def fit(rows, width):
    """The sprite's solid part, resampled to 'width' grid pixels: one source pixel per cell (hard pixels, no blending)."""
    x0, y0, x1, y1 = solid_box(rows)
    height = max(1, round((y1 - y0) * width / (x1 - x0)))
    out = []
    for y in range(height):
        row = []
        for x in range(width):
            px = rows[y0 + int((y + .5) * (y1 - y0) / height)][x0 + int((x + .5) * (x1 - x0) / width)]
            row.append((px[0], px[1], px[2], 255) if px[3] >= 160 else (0, 0, 0, 0))
        out.append(row)
    return out


def hue(layer, pick, to):
    """Pixels whose hue (degrees) and saturation pass 'pick' take the hue 'to'."""
    out = []
    for row in layer:
        new = []
        for r, g, b, a in row:
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if a and pick(h * 360, s, v):
                r, g, b = (round(c * 255) for c in colorsys.hsv_to_rgb(to / 360, s, v))
            new.append((r, g, b, a))
        out.append(new)
    return out


def stamp(canvas, layer, left, top):
    """Puts 'layer' on the canvas with a one-pixel outline round it."""
    solid = {(left + x, top + y): px for y, row in enumerate(layer) for x, px in enumerate(row) if px[3]}
    for x, y in solid:
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            at = (x + dx, y + dy)
            if at not in solid and 0 <= at[0] < GRID and 0 <= at[1] < GRID:
                canvas[at[1]][at[0]] = OUTLINE
    for (x, y), px in solid.items():
        if 0 <= x < GRID and 0 <= y < GRID:
            canvas[y][x] = px


def arrow(art):
    """The red up-arrow of the Atom Rush icon, on the grid."""
    icon = read_png(os.path.join(art, 'Resources/ShopIcons/booster_atom_rush.png'))
    grid = [[icon[y * SCALE + 2][x * SCALE + 2] for x in range(GRID)] for y in range(GRID)]

    def red(px):
        h, s, v = colorsys.rgb_to_hsv(px[0] / 255, px[1] / 255, px[2] / 255)
        return px[3] > 0 and s > .55 and v > .55 and (h * 360 < 24 or h * 360 > 345)

    seeds = {(x, y) for y in range(40, GRID) for x in range(42, GRID) if red(grid[y][x])}
    x0, y0 = min(x for x, _ in seeds), min(y for _, y in seeds)
    x1, y1 = max(x for x, _ in seeds) + 1, max(y for _, y in seeds) + 1
    return [[grid[y][x] if (x, y) in seeds else (0, 0, 0, 0) for x in range(x0, x1)] for y in range(y0, y1)]


def save(art, name, canvas):
    big = [[px for px in row for _ in range(SCALE)] for row in canvas for _ in range(SCALE)]
    write_png(os.path.join(art, 'Shop~/icons/src', name + '_raw.png'), canvas)
    write_png(os.path.join(art, 'Shop~/icons', name + '.png'), big)
    write_png(os.path.join(art, 'Resources/ShopIcons', name + '.png'), big)


def main(art):
    chest = read_png(os.path.join(art, 'Resources/DronePicks/chest.png'))
    star = read_png(os.path.join(art, 'Resources/Pickups/Atoms/dustmd_idle_0.png'))
    up = arrow(art)

    # CHEST HAUL: the chest with stars heaped out of its top, and the arrow. (The chest's pink trim goes amber: this icon
    # shows in every world, and pink belongs to Space.)
    canvas = [[(0, 0, 0, 0)] * GRID for _ in range(GRID)]
    box = hue(fit(chest, 44), lambda h, s, v: (h > 280 or h < 10) and s > .35, 40)
    stamp(canvas, fit(star, 21), 4, 4)
    stamp(canvas, fit(star, 18), 39, 6)
    stamp(canvas, box, 6, 61 - len(box))
    stamp(canvas, fit(star, 25), 16, 1)
    stamp(canvas, up, 62 - len(up[0]), 61 - len(up))
    save(art, 'booster_chest_haul', canvas)

    # RARE FINDS: one great star with a blue and a violet one (the rarity colours), and the arrow.
    canvas = [[(0, 0, 0, 0)] * GRID for _ in range(GRID)]
    warm = lambda h, s, v: h < 70 and s > .25
    stamp(canvas, fit(star, 44), 14, 1)
    stamp(canvas, hue(fit(star, 25), warm, 195), 2, 33)
    stamp(canvas, hue(fit(star, 21), warm, 262), 24, 41)
    stamp(canvas, up, 62 - len(up[0]), 61 - len(up))
    save(art, 'booster_rare_finds', canvas)


if __name__ == '__main__':
    main(sys.argv[1])
