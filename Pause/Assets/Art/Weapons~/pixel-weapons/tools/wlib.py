"""Ship-weapon strip helpers: key/fit Codex sheets, assemble strips, audit, previews, GIF of charge -> fire -> impact."""
import os, math, subprocess, colorsys, shutil
import numpy as np
from PIL import Image, ImageDraw

SW = os.path.dirname(os.path.abspath(__file__))
WS = '/Users/sina/Developer/Pause-worktrees/ship-weapons/Pause/Assets/Art'
RES = WS + '/Resources'
CELL, COLS, ROWS = 128, 16, 3
DARK = (14, 20, 36)

# ---- cell meaning (WeaponArt.cs) --------------------------------------------
# row 0: charge 0..15 | row 1: ready 0-3, shot 4-9 (4-7 loop, 8-9 smear), impact 10-15
# row 2: muzzle 0-3, release 4-7, trail 8-9, 10-15 unused
USED = {(0, c) for c in range(16)} | {(1, c) for c in range(16)} | {(2, c) for c in range(10)}

def key_green(img):
    a = np.array(img.convert('RGB')).astype(int)
    dist = np.sqrt(a[..., 0] ** 2 + (a[..., 1] - 255) ** 2 + a[..., 2] ** 2)
    alpha = np.clip((dist - 70) * 255 / 90, 0, 255)
    rgb = a.copy()
    rgb[..., 1] = np.minimum(rgb[..., 1], np.maximum(rgb[..., 0], rgb[..., 2]) + 50)
    out = np.dstack([np.clip(rgb, 0, 255), alpha]).astype(np.uint8)
    out[alpha < 8] = 0
    return Image.fromarray(out)

def fit(img, size, method=Image.LANCZOS):
    """premultiplied resize, so edges carry no fringe"""
    arr = np.array(img.convert('RGBA')).astype(np.float32)
    al = arr[..., 3:4] / 255.0
    pre = np.concatenate([arr[..., :3] * al, arr[..., 3:4]], axis=2)
    w, h = size if isinstance(size, tuple) else (size, size)
    chans = [Image.fromarray(pre[..., i]).resize((w, h), method) for i in range(4)]
    pre = np.stack([np.array(c).astype(np.float32) for c in chans], axis=2)
    alpha = np.clip(pre[..., 3], 0, 255)
    alpha[alpha < 12] = 0
    rgb = np.clip(pre[..., :3] / (np.maximum(alpha, 1)[..., None] / 255.0), 0, 255)
    out = np.dstack([rgb, alpha]).astype(np.uint8)
    out[out[..., 3] == 0] = 0
    return Image.fromarray(out)

def grid_cells(path, cols, rows):
    im = Image.open(path).convert('RGB')
    w, h = im.width // cols, im.height // rows
    return [im.crop((c * w, r * h, c * w + w, r * h + h)) for r in range(rows) for c in range(cols)]

def codex_strip(d):
    """Codex's three sheets in dir d -> 2048 x 384 RGBA strip"""
    strip = Image.new('RGBA', (COLS * CELL, ROWS * CELL))
    put = lambda im, r, c: strip.paste(fit(key_green(im), CELL), (c * CELL, r * CELL))
    for i, im in enumerate(grid_cells(f'{d}/charge_16.png', 4, 4)): put(im, 0, i)
    for i, im in enumerate(grid_cells(f'{d}/ready_shot_impact.png', 4, 4)): put(im, 1, i)
    for i, im in enumerate(grid_cells(f'{d}/muzzle_release_trail.png', 4, 3)):
        if i < 10: put(im, 2, i)
    return strip

def cell(strip, r, c):
    return strip.crop((c * CELL, r * CELL, c * CELL + CELL, r * CELL + CELL))

# ---- audit -----------------------------------------------------------------
def pink_share(im):
    a = np.array(im.convert('RGBA')).astype(np.float32) / 255
    m = a[..., 3] > .2
    if not m.any(): return 0.0
    rgb = a[..., :3][m]
    mx, mn = rgb.max(1), rgb.min(1)
    s = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    r, g, b = rgb[:, 0], rgb[:, 1], rgb[:, 2]
    d = np.maximum(mx - mn, 1e-6)
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    pink = (h >= 285) & (h <= 352) & (s > .25) & (mx > .3)
    return float(pink.mean())

def audit(strip):
    rows = []
    a = np.array(strip)[..., 3]
    ok = strip.size == (2048, 384)
    for r in range(ROWS):
        for c in range(COLS):
            al = a[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL]
            cov = (al > 0).mean()
            border = bool((al[0] > 0).any() or (al[-1] > 0).any() or (al[:, 0] > 0).any() or (al[:, -1] > 0).any())
            if ((r, c) in USED) != (cov > 0): ok = False
            rows.append((r, c, cov, border))
    pk = pink_share(strip)
    ok = ok and pk < .001
    return ok, pk, rows

# ---- previews --------------------------------------------------------------
_bg_cache = {}
def backdrop(kind, w, h, seed=0):
    key = (kind, w, h, seed)
    if key in _bg_cache: return _bg_cache[key].copy()
    if kind == 'dark':
        src = Image.open(WS + '/Backgrounds/starFieldMainGame.png').convert('RGBA')
        y = 600 + (seed * 377) % 3000
        im = src.crop((0, y, src.width, y + int(src.width * h / w))).resize((w, h), Image.LANCZOS)
        bg = Image.new('RGBA', (w, h), DARK + (255,)); bg.alpha_composite(im); im = bg
    else:
        src = Image.open(WS + '/Backgrounds/Resources/Worlds/Desert/Backdrop3/v2/mid.png').convert('RGBA')
        im = src.crop((0, 0, src.width, int(src.width * h / w))).resize((w, h), Image.LANCZOS)
        bg = Image.new('RGBA', (w, h), (200, 220, 235, 255)); bg.alpha_composite(im); im = bg
    _bg_cache[key] = im
    return im.copy()

def strip_view(strip, scale=1):
    """the strip on dark (top) and on the bright Frost ice (bottom)"""
    W, H = strip.width * scale, strip.height * scale
    s = strip.resize((W, H), Image.NEAREST)
    out = Image.new('RGBA', (W, H * 2))
    d = Image.new('RGBA', (W, H), DARK + (255,)); d.alpha_composite(s)
    b = backdrop('bright', W, H); b.alpha_composite(s)
    out.paste(d, (0, 0)); out.paste(b, (0, H))
    return out.convert('RGB')

def ingame_view(strip, px=(100, 64)):
    """every used cell at in-game size (cells scaled to px wide) on dark and bright"""
    tiles = []
    for size in px:
        for kind in ('dark', 'bright'):
            row = Image.new('RGBA', (COLS * (size + 4), 3 * (size + 4)))
            bg = backdrop(kind, row.width, row.height, 3)
            for r in range(ROWS):
                for c in range(COLS):
                    if (r, c) not in USED: continue
                    bg.alpha_composite(fit(cell(strip, r, c), size), (c * (size + 4), r * (size + 4)))
            tiles.append(bg)
    W = max(t.width for t in tiles); out = Image.new('RGB', (W, sum(t.height + 6 for t in tiles)), (0, 0, 0))
    y = 0
    for t in tiles: out.paste(t.convert('RGB'), (0, y)); y += t.height + 6
    return out

# ---- GIF ------------------------------------------------------------------
TICK = 1 / 24
READY_TICKS = [4, 2, 2, 2]; SHOT_TICKS = [2, 2, 2, 2]; IMPACT_TICKS = [1, 1, 2, 2, 2, 3]
MUZZLE_TICKS = [1, 1, 1, 2]; RELEASE_TICKS = [2, 1, 1, 3]
SPIN = {'Ninja': (540, -900), 'Saboteur': (720, 0), 'Turtle': (0, 420)}

def hull_sprite(ship):
    im = Image.open(f'{RES}/ShipArt/{ship}/{ship}.png').convert('RGBA').crop((0, 0, 256, 256))
    import json
    d = json.load(open(f'{RES}/ShipArt/{ship}/{ship}_data.json'))
    r = d['rect']; ppu = r['ppu']
    # rect y counts from the bottom of the 768 sheet in Unity; the idle cell is the top row
    return im, ppu

def _place(canvas, spr, cx, cy, world, unit, angle=0.0, alpha=1.0):
    px = max(1, int(round(world * unit)))
    s = fit(spr, px)
    if angle:
        s = s.rotate(angle, resample=Image.BICUBIC, expand=True)
    if alpha < 1:
        a = np.array(s); a[..., 3] = (a[..., 3] * alpha).astype(np.uint8); s = Image.fromarray(a)
    canvas.alpha_composite(s, (int(round(cx - s.width / 2)), int(round(cy - s.height / 2))))

def frame_at(ticks, t, loop):
    total = sum(ticks) * TICK
    if loop and total > 0: t = t % total
    for i, k in enumerate(ticks):
        t -= k * TICK
        if t < 0: return i
    return len(ticks)

def gif(strip, ship, out, unit=150, W=300, H=520, scale=2):
    """charge -> ready -> release + muzzle -> shot with trail -> impact, at 24 fps, on the dark game backdrop"""
    hull, ppu = hull_sprite(ship)
    hull_world = 256 / ppu * 3.3333  # whole 256 cell drawn at the ship's scale
    ship_x, ship_y = W / 2, H - 0.62 * unit
    nose = ship_y - 0.36 * unit
    ind_size = .42
    ind_y = nose - ind_size * unit * .5
    enemy = Image.open(f'{RES}/Enemies/space_fighter_1.png').convert('RGBA').crop((0, 0, 192, 192))
    tx, ty = W / 2 + 0.25 * unit, 0.85 * unit
    cspin, sspin = SPIN.get(ship, (0, 0))
    frames = []
    bg = backdrop('dark', W, H, 1)

    def base(hit_flash=False):
        c = bg.copy()
        _place(c, enemy, tx, ty, 192 / 128 * .55, unit)
        _place(c, hull, ship_x, ship_y, hull_world, unit)
        return c
    t = 0.0
    # charge: 16 drawings, 2 ticks each
    for i in range(16):
        for k in range(2):
            c = base(); _place(c, cell(strip, 0, i), ship_x, ind_y, ind_size, unit, -cspin * t); frames.append(c); t += TICK
    # ready loop x2
    t0 = t
    for k in range(sum(READY_TICKS) * 2):
        f = frame_at(READY_TICKS, t - t0, True)
        c = base(); _place(c, cell(strip, 1, f), ship_x, ind_y, ind_size, unit, -cspin * t); frames.append(c); t += TICK
    # anticipation squash (release 0), .14 s
    for k in range(3):
        c = base(); _place(c, cell(strip, 2, 4), ship_x, ind_y, ind_size, unit, -cspin * t); frames.append(c); t += TICK
    # release 1..3 + muzzle + the shot
    rel = RELEASE_TICKS[1:]
    sx, sy = ship_x, nose - .1 * unit
    dist = math.hypot(tx - sx, ty - sy); speed = 6.2 * unit * .45
    flight = dist / speed
    puffs = []
    t0 = t; n = int(math.ceil((flight + sum(IMPACT_TICKS) * TICK) / TICK)) + 10
    imp_t = None
    for k in range(n):
        lt = t - t0
        c = base()
        rf = frame_at(rel, lt, False)
        if rf < len(rel): _place(c, cell(strip, 2, 5 + rf), ship_x, ind_y, ind_size, unit, -cspin * t)
        mf = frame_at(MUZZLE_TICKS, lt, False)
        if mf < 4: _place(c, cell(strip, 2, mf), ship_x, nose - .05 * unit, .62 * .6, unit)
        if lt < flight:
            u = lt / flight
            px, py = sx + (tx - sx) * u, sy + (ty - sy) * u
            if k % 1 == 0: puffs.append([px, py, lt, len(puffs) & 1])
            for p in puffs:
                age = lt - p[2]
                if age < .32:
                    _place(c, cell(strip, 2, 8 + p[3]), p[0], p[1], .13 * (1 - age / .32 * .7), unit)
            sf = (4 + (k & 1)) if lt < .07 else frame_at(SHOT_TICKS, lt, True)
            sf = sf + 4 if sf < 4 else sf
            ang = math.degrees(math.atan2(-(tx - sx), -(ty - sy))) if not sspin else -sspin * lt
            _place(c, cell(strip, 1, sf), px, py, .36, unit, ang)
        else:
            if imp_t is None: imp_t = lt
            for p in puffs:
                age = lt - p[2]
                if age < .32: _place(c, cell(strip, 2, 8 + p[3]), p[0], p[1], .13 * (1 - age / .32 * .7), unit)
            f = frame_at(IMPACT_TICKS, lt - imp_t, False)
            if f < 6: _place(c, cell(strip, 1, 10 + f), tx, ty, .7 * .75, unit, 0, .85)
        frames.append(c); t += TICK
    for k in range(8): frames.append(base())
    tmp = out + '.d'
    shutil.rmtree(tmp, ignore_errors=True); os.makedirs(tmp)
    for i, f in enumerate(frames):
        f.convert('RGB').resize((W * scale, H * scale), Image.NEAREST).save(f'{tmp}/f{i:04d}.png')
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-framerate', '24', '-i', f'{tmp}/f%04d.png', '-vf',
                    'split[a][b];[a]palettegen=max_colors=128:stats_mode=full[p];[b][p]paletteuse=dither=none',
                    '-loop', '0', out], check=True)
    shutil.rmtree(tmp, ignore_errors=True)
    return os.path.getsize(out)
