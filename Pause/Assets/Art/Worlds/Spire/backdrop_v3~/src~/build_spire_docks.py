#!/usr/bin/env python3
"""Bakes Spire's five elite launch docks into the `docks` atlas (Backdrop3/docks.png + docks.json) from the approved closed | open drawings.

Inputs  (picks/spire_dock_<name>.png, 384 x 192 = CLOSED cell | OPEN cell, 192 px each, PixelLab, approved):
        hub_cradle (Carillon, circular iris hatch), tank_lid (Steam Kettle, round tank lid that slides off), deck_hangar (Gale Vane, rolling shutter),
        drum_bay (Arc Rigger, capacitor drum with two leaves), yard_lift (Rivet Press, freight lift with two steel leaves).
Output  docks.png + docks.json: <tag>_00..05 per dock, tag = the LandingSite kind string (hubcradle, tanklid, deckhangar, drumbay, yardlift), 192 px cells,
        the user-approved door strip (memory elite-dock-door-art): 0 closed | 1 closed + one small cobalt lamp lit (never shown: the ship's own
        launch light is the tell) | 2, 3 the dock's OWN drawn panels sliding / irising open | 4 fully open (the registered OPEN drawing inside the hatch) |
        5 closing (panels half back). No flash, no halo, no flat slab.
Method  DETERMINISTIC, pixel-copied: the CLOSED drawing is kept everywhere outside the hatch region H (so the frame never changes); inside H the base is
        the OPEN drawing (the shaded bay) and the closed panels are cut from the closed drawing (wedges / leaves / shutter / lid) and slid by whole pixels,
        clipped to H, over it. Soft cool steam (a few gaussian puffs, 6 alpha steps) rises in the open bay: about half of it at cell 4. Nothing is repainted.
Also writes docks_meta.json + hatch_<tag>.png (the region H) + bay_<tag>.png (where the steam may be), used by SpireDockTest to pixel-diff every cell.

    python3 build_spire_docks.py            (any cwd; writes into the Spire Backdrop3 folder next to Assets/Art)
"""
import json, math, os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..', '..'))        # Pause/Assets
OUT = os.path.join(ASSETS, 'Art/Backgrounds/Resources/Worlds/Spire/Backdrop3')
CELL, PAD, N = 192, 6, 6
YY, XX = np.mgrid[:CELL, :CELL]


def disc(cx, cy, r):
    return (XX - cx) ** 2 + (YY - cy) ** 2 <= r * r


def rect(x0, y0, x1, y1):
    return (XX >= x0) & (XX <= x1) & (YY >= y0) & (YY <= y1)


def shift(arr, dx, dy):
    """whole-pixel translate (arr: HxW or HxWx4), vacated pixels zero"""
    out = np.zeros_like(arr)
    h, w = arr.shape[:2]
    xs0, xs1 = max(0, -dx), min(w, w - dx)
    ys0, ys1 = max(0, -dy), min(h, h - dy)
    if xs1 > xs0 and ys1 > ys0:
        out[ys0 + dy:ys1 + dy, xs0 + dx:xs1 + dx] = arr[ys0:ys1, xs0:xs1]
    return out


# ---- the docks: hatch region H, the sliding pieces (mask, offset(t) -> (dx, dy)), cell openness t, lamp, pad point, mist level ----
# t per cell index (2, 3, 4 open, 5 closing); 1.0 = every closed panel is out of the hatch
T = {2: .33, 3: .70, 4: 1.0, 5: .48}
MIST = {2: .40, 3: .72, 4: 1.0, 5: .58}


def hub():
    H = disc(96, 95, 45)
    ang = np.arctan2(YY - 95.0, XX - 96.0)
    pieces = []
    for k in range(8):
        a0 = -math.pi + k * math.pi / 4 + math.pi / 8
        mid = a0 + math.pi / 8
        sec = H & (np.abs(np.angle(np.exp(1j * (ang - mid)))) <= math.pi / 8 + 1e-6)
        pieces.append((sec, (math.cos(mid) * 47.0, math.sin(mid) * 47.0)))
    return dict(H=H, closed_extra=None, pieces=pieces, lamp=(96, 40), pad=(0.0, 0.005), seat=None)


def tank():
    lid = disc(97, 95, 45) | rect(128, 86, 152, 114)
    H = lid | disc(131, 98, 56) | rect(128, 86, 152, 114)
    H &= rect(0, 0, 191, 191)
    return dict(H=H, pieces=[(lid, (34.0, 4.0))], lamp=(136, 52), pad=(-0.025, 0.005), seat='tank', lid=lid, open_lid=disc(131, 98, 56), bay=disc(92, 95, 40) & ~disc(131, 98, 56))


def deck():
    H = disc(96, 93, 38)
    return dict(H=H, pieces=[(H, (0.0, -78.0))], lamp=(44, 44), pad=(0.0, 0.016), seat=None)


def drum():
    H = disc(96, 96, 37)
    return dict(H=H, pieces=[(H & (XX < 96), (-14.0, 0.0)), (H & (XX >= 96), (14.0, 0.0))], lamp=(96, 26), pad=(0.0, 0.0), seat=None, bay=rect(85, 60, 107, 132))


def yard():
    H = rect(58, 57, 135, 132)
    return dict(H=H, pieces=[(H & (XX < 97), (-22.0, 0.0)), (H & (XX >= 97), (22.0, 0.0))], lamp=(95, 35), pad=(0.0, 0.005), seat=None, bay=rect(74, 60, 120, 130))


DOCKS = [('hubcradle', 'hub_cradle', hub), ('tanklid', 'tank_lid', tank), ('deckhangar', 'deck_hangar', deck), ('drumbay', 'drum_bay', drum), ('yardlift', 'yard_lift', yard)]

MIST_COL = np.array([208, 222, 238], np.float32)
LEVELS = np.array([0, .2, .4, .6, .8, 1.0], np.float32)
COVER, PEAK = .5, .46


def mist_field(bay, seed, level, cell):
    """soft steam: gaussian puffs rising out of the bay (deterministic per dock). The cover is a QUANTILE of the puff field over the bay pixels, so
    cell 4 (level 1) covers about COVER of the bay and the earlier / later cells proportionally less; alpha is soft-edged and quantised to LEVELS."""
    rng = np.random.RandomState(seed)
    ys, xs = np.nonzero(bay)
    cx0, cy0 = xs.mean(), ys.mean()
    span = max(xs.max() - xs.min(), ys.max() - ys.min()) * .5
    f = np.zeros((CELL, CELL), np.float32)
    phase = {2: 0.0, 3: 1.0, 4: 2.0, 5: 3.0}[cell]
    for i in range(6):
        bx = cx0 + rng.uniform(-.7, .7) * span
        by = cy0 + rng.uniform(-.4, .8) * span
        sg = span * rng.uniform(.28, .42)
        w = rng.uniform(.7, 1.0)
        drift = rng.uniform(.8, 1.5)
        cx = bx + math.sin(phase * 1.1 + i * 1.7) * 3.0
        cy = by - drift * 4.0 * phase
        f += w * np.exp(-(((XX - cx) / sg) ** 2 + ((YY - cy) / (sg * .85)) ** 2) * .5)
    vals = f[bay]
    thr = np.quantile(vals, 1.0 - COVER * level)
    soft = (vals.max() - thr) * .55 + 1e-6
    a = np.clip((f - thr) / soft, 0, 1) * PEAK
    idx = np.clip(np.round(a / PEAK * (len(LEVELS) - 1)), 0, len(LEVELS) - 1).astype(int)
    return LEVELS[idx] * PEAK * bay


def lamp_cell(closed, lamp):
    out = closed.copy()
    cx, cy = lamp
    core, halo = np.array([214, 234, 255, 255], np.uint8), np.array([70, 130, 255, 255], np.uint8)
    for dx in range(-2, 3):
        for dy in range(-2, 3):
            d = abs(dx) + abs(dy)
            if d <= 1: out[cy + dy, cx + dx] = core
            elif d <= 2 and out[cy + dy, cx + dx, 3] > 0: out[cy + dy, cx + dx] = halo
    return out


def build(tag, src, spec, seed):
    im = np.asarray(Image.open(os.path.join(HERE, 'picks', 'spire_dock_%s.png' % src)).convert('RGBA'))
    C, O = im[:, :CELL].copy(), im[:, CELL:].copy()
    d = spec['H']
    cells = [C.copy(), lamp_cell(C, spec['lamp'])]
    for ci in (2, 3, 4, 5):
        t = T[ci]
        out = C.copy()
        base = O.copy()
        if spec.get('seat') == 'tank' and t < 1.0:
            under = spec['open_lid'] & ~spec['lid']          # the seat under the open lid is not drawn: keep the closed drawing's
            base[under] = C[under]
        frame = base.copy()
        # steam over the bay
        bay = d & (base[..., 3] > 0)
        if spec.get('bay') is not None:
            bay &= spec['bay']
        m = mist_field(bay, seed, MIST[ci], ci)
        if t >= 1.0:
            pass
        a = m[..., None]
        rgb = frame[..., :3].astype(np.float32) * (1 - a) + MIST_COL * a
        al = np.maximum(frame[..., 3:4].astype(np.float32), a * 255.0)
        frame = np.concatenate([rgb, al], axis=-1).round().astype(np.uint8)
        # the closed panels, pixel-copied, slid by whole pixels, clipped to H
        if t < 1.0:
            for pm, (vx, vy) in spec['pieces']:
                dx, dy = int(round(vx * t)), int(round(vy * t))
                src_px = np.where(pm[..., None], C, 0).astype(np.uint8)
                moved = shift(src_px, dx, dy)
                mm = shift(pm.astype(np.uint8), dx, dy).astype(bool) & d
                frame[mm] = moved[mm]
        out[d] = frame[d]
        cells.append(out)
    # order: 0 closed, 1 lamp, 2, 3, 4, 5
    return cells


def main():
    meta = {}
    rows = []
    for k, (tag, src, fn) in enumerate(DOCKS):
        spec = fn()
        cells = build(tag, src, spec, 1000 + k)
        rows.append((tag, cells))
        Image.fromarray((spec['H'] * 255).astype(np.uint8), 'L').save(os.path.join(HERE, 'hatch_%s.png' % tag))
        bay = spec['H'].copy()
        if spec.get('bay') is not None:
            bay &= spec['bay']
        Image.fromarray((bay * 255).astype(np.uint8), 'L').save(os.path.join(HERE, 'bay_%s.png' % tag))   # where the steam may be (cell 4's open pixels)
        meta[tag] = dict(lamp=list(spec['lamp']), pad=list(spec['pad']), source=src)
    W = PAD + N * (CELL + PAD)
    Ht = PAD + len(rows) * (CELL + PAD)
    sheet = Image.new('RGBA', (W, Ht), (0, 0, 0, 0))
    sprites = []
    for r, (tag, cells) in enumerate(rows):
        y = PAD + r * (CELL + PAD)
        for i, c in enumerate(cells):
            x = PAD + i * (CELL + PAD)
            sheet.paste(Image.fromarray(c, 'RGBA'), (x, y))
            sprites.append({'n': '%s_%02d' % (tag, i), 'x': x, 'y': Ht - y - CELL, 'w': CELL, 'h': CELL})   # Unity rects: y from the bottom
    sheet.save(os.path.join(OUT, 'docks.png'), optimize=True)
    with open(os.path.join(OUT, 'docks.json'), 'w') as f:
        json.dump({'pixelScale': 1.0, 'sheetW': W, 'sheetH': Ht, 'sprites': sprites}, f, indent=1)
    with open(os.path.join(HERE, 'docks_meta.json'), 'w') as f:
        json.dump(meta, f, indent=1)
    print('docks.png', W, 'x', Ht)


if __name__ == '__main__':
    main()
