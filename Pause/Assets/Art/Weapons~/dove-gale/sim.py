"""Gale Wings as the flight draws it (mirrors ShipAttacksV3 StartV3/StepGale/TurnShots/StepReturns, visual side):
the gust pieces along the gust front, the deflect whirls, the returned shots and their crashes, over several worlds.
usage: python3 sim.py <strip dir> <out.gif> [old]"""
import sys, math
import numpy as np
from PIL import Image, ImageDraw
import os
A = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
D, OUT = sys.argv[1], sys.argv[2]
OLD = len(sys.argv) > 3 and sys.argv[3] == 'old'
PPU = 90; VW, VH = 6.0, 10.67
W, H = int(VW * PPU), int(VH * PPU)
FPS = 24
def strip(n):
    try: im = Image.open(f'{D}/{n}.png').convert('RGBA')
    except FileNotFoundError: return None
    return [im.crop((i * 256, 0, i * 256 + 256, 256)) for i in range(16)]
MAIN, GUST, SHOT = strip('Dove_attack'), strip('Dove_attack_gust'), strip('Dove_attack_shot')
hull = Image.open(f'{A}/Resources/ShipArt/Dove/Dove.png').convert('RGBA').crop((0, 0, 256, 256))
hull = hull.crop(hull.getbbox())

def bg(kind):
    if kind == 'space':
        src = Image.open(f'{A}/Backgrounds/starFieldMainGame.png').convert('RGBA')
        im = src.crop((0, 900, src.width, 900 + int(src.width * H / W))).resize((W, H), Image.LANCZOS)
        b = Image.new('RGBA', (W, H), (14, 20, 36, 255)); b.alpha_composite(im); return b
    src = Image.open(f'{A}/Backgrounds/Resources/Worlds/{kind}/Backdrop3/v2/mid.png').convert('RGBA')
    im = src.crop((0, 0, src.width, min(src.height, int(src.width * H / W)))).resize((W, H), Image.LANCZOS)
    b = Image.new('RGBA', (W, H), (90, 100, 110, 255)); b.alpha_composite(im); return b

def wx(p): return (W / 2 + p[0] * PPU, H / 2 - p[1] * PPU)

def draw(canvas, cell, at, sx, sy, deg, alpha):
    if cell is None: return
    w, h = max(1, int(abs(sx) * PPU)), max(1, int(abs(sy) * PPU))
    im = cell.resize((w, h), Image.NEAREST)
    if sx < 0: im = im.transpose(Image.FLIP_LEFT_RIGHT)
    if deg: im = im.rotate(deg, expand=True, resample=Image.NEAREST)
    a = np.array(im).astype(np.float32); a[..., 3] *= alpha; im = Image.fromarray(a.astype(np.uint8))
    x, y = wx(at)
    canvas.alpha_composite(im, (int(x - im.width / 2), int(y - im.height / 2))) if -im.width < x - im.width / 2 < W and -im.height < y - im.height / 2 < H else None

def safe_comp(canvas, im, x, y):
    x, y = int(x), int(y)
    l, t = max(0, -x), max(0, -y)
    r, b = min(im.width, W - x), min(im.height, H - y)
    if r <= l or b <= t: return
    canvas.alpha_composite(im.crop((l, t, r, b)), (x + l, y + t))

def draw2(canvas, cell, at, sx, sy, deg, alpha):
    if cell is None: return
    w, h = max(1, int(abs(sx) * PPU)), max(1, int(abs(sy) * PPU))
    im = cell.resize((w, h), Image.NEAREST)
    if sx < 0: im = im.transpose(Image.FLIP_LEFT_RIGHT)
    if deg: im = im.rotate(deg, expand=True, resample=Image.NEAREST)
    a = np.array(im).astype(np.float32); a[..., 3] *= alpha; im = Image.fromarray(a.astype(np.uint8))
    x, y = wx(at)
    safe_comp(canvas, im, x - im.width / 2, y - im.height / 2)

GUST_S, RANGE, WIDTH = .8, 6.0, 60.0
PIECES, SPAN, MINS, INSET, TILT = 4, .5, .7, .2, 14
LOOPA, BURSTA = .6, .65
ship = (0.0, -3.6); nose = (0.0, -3.6 + .45)
boss = (0.6, 3.9)
rng = np.random.default_rng(3)
hostile = [[rng.uniform(-2.4, 2.4), rng.uniform(-2.2, 2.6), rng.uniform(-.6, .6), -2.4] for _ in range(14)]

def in_gust(p, front):
    d = (p[0] - nose[0], p[1] - nose[1]); dist = math.hypot(*d)
    if dist > RANGE + .1 or dist - .05 > front: return False
    return math.degrees(math.atan2(abs(d[0]), d[1])) <= WIDTH + 5

def frame_of(t, ticks_loop=True):
    return int(t * FPS)

def scene(kind, T=2.4):
    frames = []
    base = bg(kind)
    shots = [list(h) for h in hostile]
    returns = []   # [x, y, vx, vy, age]
    bursts = []    # (cells, start, at, scale, deg, alpha, mirror)
    for f in range(int(T * FPS)):
        t = f / FPS - .25
        c = base.copy()
        dr = ImageDraw.Draw(c)
        # boss stand-in
        bx, by = wx(boss); dr.ellipse((bx - 40, by - 26, bx + 40, by + 26), fill=(70, 60, 90, 255), outline=(150, 130, 170, 255))
        firing = t >= 0
        k = min(1.0, max(0.0, t / GUST_S)) if firing else 0
        front = RANGE * k
        # hostile shots fall; the gust turns the ones it reaches
        for s in shots:
            if s[3] is None: continue
            s[0] += s[2] / FPS * .2; s[1] += s[3] / FPS
            if firing and t < GUST_S + .05 and in_gust(s, front):
                ang = math.atan2(boss[1] - s[1], boss[0] - s[0])
                returns.append([s[0], s[1], math.cos(ang) * 18, math.sin(ang) * 18, 0.0])
                bursts.append((SHOT[8:] if (SHOT and not OLD) else None, t, (s[0], s[1]), .7, 0, BURSTA, 1))
                s[3] = None
        for s in shots:
            if s[3] is None: continue
            x, y = wx(s); dr.ellipse((x - 6, y - 6, x + 6, y + 6), fill=(255, 70, 170, 255), outline=(255, 220, 240, 255))
        # the hull
        hs = .9 * PPU / hull.height
        hi = hull.resize((int(hull.width * hs), int(hull.height * hs)), Image.NEAREST)
        x, y = wx(ship); c.alpha_composite(hi, (int(x - hi.width / 2), int(y - hi.height / 2)))
        # the gust
        if firing and t < GUST_S:
            fi = frame_of(t) % 8
            life_left = 1 - t / GUST_S
            fadek = 1 if life_left > .2 else (.6 if life_left > .1 else .3)
            if OLD:
                w = VW * (.5 + .6 * k)
                draw2(c, MAIN[fi], (nose[0], nose[1] + front * .85), w, 1.1, 0, LOOPA * fadek)
            else:
                R = max(front, .35)
                s = max(MINS, R * SPAN)
                for side in (1, -1):
                    for j in range(PIECES):
                        th = side * WIDTH * (j + .5) / PIECES
                        r = R - INSET * s
                        at = (nose[0] + math.sin(math.radians(th)) * r, nose[1] + math.cos(math.radians(th)) * r)
                        draw2(c, GUST[(fi + j * 3) % 8], at, s * side, s, -th - side * TILT, LOOPA * fadek)
        if firing and not OLD and abs(t - GUST_S) < .5 / FPS:
            R = front; s = max(MINS, R * SPAN)
            for side in (1, -1):
                for j in range(0, PIECES, 2):
                    th = side * WIDTH * (j + .5) / PIECES
                    r = R - INSET * s
                    at = (nose[0] + math.sin(math.radians(th)) * r, nose[1] + math.cos(math.radians(th)) * r)
                    bursts.append((GUST[8:], t, at, s, -th - side * TILT, BURSTA, side))
        # returns fly and crash
        for r_ in list(returns):
            r_[0] += r_[2] / FPS; r_[1] += r_[3] / FPS; r_[4] += 1 / FPS
            if math.hypot(r_[0] - boss[0], r_[1] - boss[1]) < .6:
                bursts.append((MAIN[8:], t, (r_[0], r_[1]), .8, 0, BURSTA, 1)); returns.remove(r_); continue
            fi = frame_of(r_[4]) % 8
            deg = math.degrees(math.atan2(r_[3], r_[2])) - 90
            if OLD: draw2(c, MAIN[fi], (r_[0], r_[1]), .6, .6, 0, LOOPA)
            else: draw2(c, SHOT[fi], (r_[0], r_[1]), .6, .6, deg, LOOPA)
        ticks = [1, 1, 1, 1, 1, 1, 2, 2]
        for b in list(bursts):
            cells, st, at, sc, deg, al, mir = b
            if cells is None: bursts.remove(b); continue
            n = int((t - st) * FPS); i, acc = 0, 0
            while i < 8 and acc + ticks[i] <= n: acc += ticks[i]; i += 1
            if i >= 8: bursts.remove(b); continue
            draw2(c, cells[i], at, sc * mir, sc, deg, al)
        frames.append(c.convert('RGB'))
    return frames

if __name__ == '__main__':
    kinds = ['space', 'Desert', 'Frost', 'Verdant']
    rows = [scene(k) for k in kinds]
    out = []
    for i in range(len(rows[0])):
        sheet = Image.new('RGB', (W * 2 + 6, H * 2 + 6))
        for j, r in enumerate(rows): sheet.paste(r[i], ((j % 2) * (W + 6), (j // 2) * (H + 6)))
        out.append(sheet.resize((sheet.width * 2 // 3, sheet.height * 2 // 3), Image.LANCZOS))
    out[0].save(OUT, save_all=True, append_images=out[1:], duration=int(1000 / FPS), loop=0)
    # a still of a few moments
    still = Image.new('RGB', (W * 4 + 18, H))
    for j, fi in enumerate((10, 16, 22, 28)): still.paste(rows[1 if j % 2 else 0][fi], (j * (W + 6), 0))
    still.save(OUT.replace('.gif', '_still.png'))
    print(len(out))
