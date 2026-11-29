"""Dove GALE WINGS attack art from PixelLab drawings (raw/DoveGale, pixel-weapons/Dove) -> three Powers2 strips
(4096 x 256, 16 cells of 256: 0-7 loop, 8-15 burst):
  Dove_attack.png        loop: the pair of gust wings (dock / home preview), burst: a returned shot crashing (feather burst)
  Dove_attack_gust.png   loop: one feathered gust piece (the flight lays them along the gust front), burst: it breaking
                         into drifting feathers when the gust is spent
  Dove_attack_shot.png   loop: a turned shot flying home (nose up, the flight turns it), burst: the deflect whirl where
                         the gust catches a hostile shot
usage: python3 build.py <raw dir> <Dove weapon drawings dir> <out dir>"""
import sys, math
import numpy as np
from PIL import Image

RAW, PW, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
C = 256

def L(p): return Image.open(p).convert('RGBA')
def R(n): return L(f'{RAW}/{n}.png')
def P(n): return L(f'{PW}/{n}.png')

def crop(im):
    bb = im.getbbox(); return im.crop(bb) if bb else im

def up(im, k):
    return im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.NEAREST)

def fade(im, k):
    a = np.array(im).astype(np.float32); a[..., 3] *= k; a[a[..., 3] < 10] = 0
    return Image.fromarray(a.astype(np.uint8))

def thin(im, keep, seed, block=4):
    a = np.array(im); h, w = a.shape[:2]
    rng = np.random.default_rng(seed)
    m = np.kron(rng.random((h // block + 1, w // block + 1)) < keep, np.ones((block, block), bool))[:h, :w]
    a[~m] = 0
    return Image.fromarray(a)

def put(cell, im, cx, cy):
    cell.alpha_composite(im, (int(round(cx - im.width / 2)), int(round(cy - im.height / 2))))

def blank(): return Image.new('RGBA', (C, C))

TEAL = [(20, 106, 112), (54, 194, 194), (166, 242, 238)]   # the Dove's hue ramp (ShipArt/Dove data.json)
def teal(im):
    """a trailing layer recoloured to the Dove's teal ramp by brightness (the echo reads as wind, not grey)"""
    a = np.array(im).astype(np.float32)
    lum = a[..., :3].mean(-1) / 255
    lo, mid, hi = (np.array(c, np.float32) for c in TEAL)
    t = np.clip((lum - .35) / .6, 0, 1)[..., None]
    rgb = np.where(t < .5, lo + (mid - lo) * (t * 2), mid + (hi - mid) * (t * 2 - 1))
    a[..., :3] = rgb
    return Image.fromarray(a.astype(np.uint8))

def clamp_cell(im):
    """nothing may cross the cell edge"""
    a = np.array(im); a[:2] = 0; a[-2:] = 0; a[:, :2] = 0; a[:, -2:] = 0
    return Image.fromarray(a)

# ---- drawings ---------------------------------------------------------------------------------------------
piece = [crop(R(f'segA_f{i}')) for i in range(1, 9)]          # 8-frame looping gust piece (128 x 64 art)
feathers = [crop(P('trail_10')), crop(P('trail_13'))]           # the Dove's own feather fluff (weapon trail art)
shot = [R(f'shotA_f{i}') for i in range(8)]
# two drawings of the animation went dark at the orb: the orb is taken from the first one
orb = np.array(shot[0])[:20]
for i in (4,):
    a = np.array(shot[i]); a[:20] = orb; shot[i] = Image.fromarray(a)
shot = [crop(s) for s in shot]
whirl = {n: crop(R(f'deflect_{n}')) for n in (8, 6, 13, 7, 15, 11)}

# ---- the gust piece (gust strip) ----------------------------------------------------------------------------
# 2x nearest (Paragon's density), its hump at the cell's middle; a fainter, smaller echo trails it (the layered gust)
# and two feathers peel off and drift back down across the loop.
GX, GY = C // 2, C // 2
def gust_loop(i):
    cell = blank()
    p = up(piece[i], 2)
    echo = fade(teal(up(piece[(i + 4) % 8], 1.6)), .5)
    put(cell, echo, GX + 10, GY + 34)
    put(cell, p, GX, GY)
    for j, (f, x0, y0, dx, dy) in enumerate(((feathers[0], 70, 70, -26, 70), (feathers[1], 170, 84, 30, 60))):
        t = ((i + 4 * j) % 8) / 8.0
        al = min(1.0, t * 4, (1 - t) * 3)
        fe = up(f, 2).rotate(-30 + 70 * t * (1 if j else -1), expand=True, resample=Image.NEAREST)
        put(cell, fade(fe, al), x0 + dx * t, y0 + dy * t)
    return clamp_cell(cell)

def gust_burst(i):
    """the piece breaks up into feathers and streaks that drift on and fade (8 frames, the first the strongest)"""
    cell = blank()
    k = i / 7.0
    p = up(piece[(7 + i) % 8], 2)
    p = thin(p, max(0.0, 1 - k * 1.25), 11 + i, 6)
    put(cell, fade(p, max(0.0, 1 - k)), GX + 8 * k, GY - 10 * k)
    rng = np.random.default_rng(5)
    for j in range(7):
        ang = rng.uniform(-150, -30) * math.pi / 180 if j % 2 else rng.uniform(20, 160) * math.pi / 180
        x0, y0 = GX + rng.uniform(-90, 90), GY + rng.uniform(-30, 30)
        sp = rng.uniform(30, 60)
        fe = up(feathers[j % 2], 2).rotate(rng.uniform(-60, 60) + 90 * k * (1 if j % 2 else -1), expand=True, resample=Image.NEAREST)
        al = max(.15, min(1.0, (1 - k) * 1.4)) * (1 if i > 0 else .6) * .85
        put(cell, fade(fe, al), x0 + math.cos(ang) * sp * k, y0 + math.sin(ang) * sp * k * .6 + 40 * k)
    return clamp_cell(cell)

# ---- the turned shot (shot strip) -------------------------------------------------------------------------
def shot_loop(i):
    cell = blank(); put(cell, up(shot[i], 3), C // 2, C // 2); return clamp_cell(cell)

WHIRL = [(8, 1.4, 1, 0), (6, 1.9, 1, 90), (13, 2.4, 1, 180), (11, 2.8, .9, 270), (7, 3.1, .7, 0), (15, 3.3, .45, 90),
         (15, 3.45, .25, 180), (7, 3.6, .12, 270)]
def shot_burst(i):
    n, k, al, rot = WHIRL[i]
    w = whirl[n].rotate(rot, expand=True)
    w = up(w, k)
    if i >= 5: w = thin(w, 1 - (i - 4) * .2, 30 + i, 3 * int(k))
    cell = blank(); put(cell, fade(w, al), C // 2, C // 2)
    return clamp_cell(cell)

# ---- the wings and the crash (main strip) ----------------------------------------------------------------
def wings_loop(i):
    """the dock / home picture of the gust: two gust pieces mirrored into a pair of wings meeting at the top"""
    cell = blank()
    p = piece[i]
    right = p; left = piece[(i + 3) % 8].transpose(Image.FLIP_LEFT_RIGHT)
    echo_r = fade(teal(up(piece[(i + 4) % 8], .8)), .5); echo_l = echo_r.transpose(Image.FLIP_LEFT_RIGHT)
    cy = C // 2 - 8
    put(cell, echo_l, C // 2 - echo_l.width // 2 + 2, cy + 26)
    put(cell, echo_r, C // 2 + echo_r.width // 2 - 2, cy + 26)
    put(cell, left, C // 2 - left.width // 2 + 3, cy)
    put(cell, right, C // 2 + right.width // 2 - 3, cy)
    for j, (x0, y0, dx, dy) in enumerate(((60, 120, -14, 50), (196, 120, 14, 50), (128, 100, 0, 60))):
        t = ((i + 3 * j) % 8) / 8.0
        al = min(1.0, t * 4, (1 - t) * 3)
        fe = feathers[j % 2].rotate(-20 + 60 * t, expand=True, resample=Image.NEAREST)
        put(cell, fade(fe, al), x0 + dx * t, y0 + dy * t)
    return clamp_cell(cell)

IMPACT = [('flash_4', .7, 1), ('impact_11', .8, 1), ('impact_9', 1, 1), ('impact_10', 1, 1), ('impact_9', 1, .8, .35), ('impact_10', 1, .6, .2)]
def crash(i):
    """the Dove's own weapon impact (flash, feathers and gold shards) at 3x, with feathers thrown clear"""
    cell = blank()
    j = min(i, len(IMPACT) - 1)
    spec = IMPACT[j]
    im = up(crop(P(spec[0])), 3 * spec[1])
    if len(spec) > 3: im = thin(im, spec[3] + (i - j) * -.1 if i > j else spec[3], 40 + i, 6)
    al = spec[2] * (1 if i < 6 else (.5 if i == 6 else .25))
    put(cell, fade(im, al), C // 2, C // 2)
    k = i / 7.0
    for f in range(6):
        ang = f * math.pi / 3 + .4
        r = 20 + 85 * (1 - (1 - k) ** 2)
        fe = up(feathers[f % 2], 2).rotate(math.degrees(-ang) + 150 * k, expand=True, resample=Image.NEAREST)
        if i >= 1: put(cell, fade(fe, max(0.0, 1 - k * .9)), C // 2 + math.cos(ang) * r, C // 2 - math.sin(ang) * r + 12 * k)
    return clamp_cell(cell)

def strip(loop, burst):
    s = Image.new('RGBA', (C * 16, C))
    for i in range(8):
        s.paste(loop(i), (i * C, 0)); s.paste(burst(i), ((8 + i) * C, 0))
    a = np.array(s); a[a[..., 3] == 0] = 0
    return Image.fromarray(a)

if __name__ == '__main__':
    strip(wings_loop, crash).save(f'{OUT}/Dove_attack.png')
    strip(gust_loop, gust_burst).save(f'{OUT}/Dove_attack_gust.png')
    strip(shot_loop, shot_burst).save(f'{OUT}/Dove_attack_shot.png')
    print('ok')
