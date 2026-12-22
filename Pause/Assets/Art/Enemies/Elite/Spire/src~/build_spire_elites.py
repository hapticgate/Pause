#!/usr/bin/env python3
"""Builds the full elite art contract (10-cell hull strip, 10-cell lights strip, 3-cell death strip) for the five Spire elites
at the 192 px cell, from the APPROVED 7-cell strips (src~/approved/) plus the PixelLab picks (src~/picks/).

Everything that is not a PixelLab call is derived here, deterministically:
  cells 0-6   byte for byte the approved strip
  cells 7/8   bank LEFT / RIGHT = nearest-neighbour lean of idle cell 0 (rotate +-LEAN deg about the hull centroid after squeezing x by
              SQUEEZE, then an integer shift so the hull centroid equals cell 0's).  PixelLab animate-with-text-v3 was tried first
              (24 + 18 calls, raw in reviews/spire-elites-wire/raw): it could not hold the hull identity (redrew sails/bells, spun the
              Rivet Press 45 deg, drew red rings), so the affine lean is the documented fallback for EVERY elite.
  cell 9      damaged = PixelLab edit of cell 0 (picks/<v>_dmg.png), clipped to cell 0's bbox, alpha binarised, red pixels recoloured
  lights      _lights.png: additive overlay = the hull pixels that are LAMPS: hue 180..250, saturation >= .45, value >= .55
              (cobalt / cyan dial, window, core, coil and jet glow); every other pixel transparent black.  Cell for cell with the hull.
  death       cell 0 = idle cell 0 with a white-hot wash + a hard-step white burst (script), cells 1-2 = PixelLab (picks/<v>_death1/2.png),
              alpha binarised, red recoloured, 6 px margin cleared.
Run:  python3 build_spire_elites.py   (needs numpy + Pillow).  Writes strips, a byte copy into Resources, points.json, manifest.md.
"""
import os, sys, json, math, shutil
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
SPIRE = os.path.dirname(HERE)                                   # .../Art/Enemies/Elite/Spire
RES = os.path.abspath(os.path.join(SPIRE, '../../../Resources/Elites/Spire'))
CONTRACT_REDO = '/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/reviews/spire-elites-wire/rivet-redo-contract'
S = 192; M = 6
LEAN = 10.0; SQUEEZE = 0.94

# variant -> (key, out folder or None=live, nozzle/muzzle points measured by eye on the 5x grid of cell 0)
VARIANTS = {
 'carillon':     dict(key='spire_elite_carillon', out='live'),
 'steam_kettle': dict(key='spire_elite_steam_kettle', out='live'),
 'gale_vane':    dict(key='spire_elite_gale_vane', out='live'),
 'arc_rigger':   dict(key='spire_elite_arc_rigger', out='live'),
 'rivet_press':  dict(key='spire_elite_rivet_press', out='live'),
 'rivet_press_redo': dict(key='spire_elite_rivet_press', out='redo'),
}
# cell-0 points (x right, y down).  muzzles are checked against the ACTION cell 5 (painted within 2 px), nozzles snap to painted pixels.
POINTS = {
 'carillon': dict(muzzles=[('bell',94,92),('cornerUL',51,59),('cornerUR',140,59),('cornerLL',51,137),('cornerLR',140,137)], nozzles=[('a',82,148),('b',108,148)]),
 'steam_kettle': dict(muzzles=[('boiler',96,72),('nozzleL',36,113),('nozzleR',154,113)], nozzles=[('a',81,142),('b',111,142)]),
 'gale_vane': dict(muzzles=[('vane',96,37),('sailL',61,58),('sailR',131,58)], nozzles=[('a',80,131),('b',112,131)]),
 'arc_rigger': dict(muzzles=[('rig',108,108),('launcherL',41,45,77,46),('launcherR',149,45,114,46)], nozzles=[('a',82,140),('b',110,140)]),
 'rivet_press': dict(muzzles=[('press',96,96),('ramUL',38,38),('ramUR',152,38),('ramLL',38,152),('ramLR',152,152)], nozzles=[('a',80,150),('b',111,150)]),
 'rivet_press_redo': dict(muzzles=[('press',96,38),('ramUL',74,82),('ramUR',118,82),('ramLL',72,128),('ramLR',120,128)], nozzles=[('a',85,133),('b',106,133)]),
}

def cell(a, i): return a[:, i*S:(i+1)*S].copy()
def opaque(c): return c[..., 3] > 127
def centroid(c):
    ys, xs = np.nonzero(opaque(c)); return xs.mean(), ys.mean()
def bbox(c):
    ys, xs = np.nonzero(opaque(c)); return int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())
def binarise(c):
    c = c.copy(); c[..., 3] = np.where(c[..., 3] >= 128, 255, 0); c[c[..., 3] == 0] = 0; return c

def hsv(c):
    rgb = c[..., :3].astype(float) / 255
    mx = rgb.max(-1); mn = rgb.min(-1); d = mx - mn
    s = np.where(mx > 0, d / np.maximum(mx, 1e-9), 0)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    h = np.zeros_like(mx)
    m = d > 0
    h = np.where(m & (mx == r), ((g - b) / np.maximum(d, 1e-9)) % 6, h)
    h = np.where(m & (mx == g), (b - r) / np.maximum(d, 1e-9) + 2, h)
    h = np.where(m & (mx == b), (r - g) / np.maximum(d, 1e-9) + 4, h)
    return h * 60, s, mx

def is_red(c):
    h, s, v = hsv(c)
    return (c[..., 3] > 0) & ((h <= 15) | (h >= 345)) & (s > .5) & (v > .55)

def fix_red(c):
    """red / orange-red sparks -> pale cobalt-white (keeps value), so nothing red enters a Spire elite"""
    c = c.copy(); m = is_red(c)
    v = c[..., :3].max(-1).astype(float)
    c[m, 0] = np.clip(v[m] * .78, 0, 255); c[m, 1] = np.clip(v[m] * .90, 0, 255); c[m, 2] = np.clip(v[m] * 1.0, 0, 255)
    return c

def clear_margin(c, m=M):
    c = c.copy(); c[:m] = 0; c[-m:] = 0; c[:, :m] = 0; c[:, -m:] = 0; return c

def lean_map(deg, sx, c0):
    """returns the forward mapping used for bank cells: function pt(x,y)->(x',y') and the rendered cell (before the recentre shift)"""
    H, W = c0.shape[:2]
    ys, xs = np.nonzero(opaque(c0)); cx, cy = xs.mean(), ys.mean()
    t = math.radians(deg); co, si = math.cos(t), math.sin(t)
    yy, xx = np.mgrid[0:H, 0:W]; dx = xx - cx; dy = yy - cy
    ux = (co * dx - si * dy) / sx; uy = si * dx + co * dy
    sxp = np.rint(ux + cx).astype(int); syp = np.rint(uy + cy).astype(int)
    ok = (sxp >= 0) & (sxp < W) & (syp >= 0) & (syp < H)
    out = np.zeros_like(c0); out[ok] = c0[syp[ok], sxp[ok]]
    def fwd(x, y):
        dx, dy = (x - cx) * sx, (y - cy)
        return cx + co * dx + si * dy, cy - si * dx + co * dy
    return out, fwd

def shift(c, dx, dy):
    out = np.zeros_like(c); H, W = c.shape[:2]
    ys, xs = np.mgrid[0:H, 0:W]; sx_, sy_ = xs - dx, ys - dy
    ok = (sx_ >= 0) & (sx_ < W) & (sy_ >= 0) & (sy_ < H)
    out[ok] = c[sy_[ok], sx_[ok]]; return out

def bank(c0, deg):
    out, fwd = lean_map(deg, SQUEEZE, c0)
    ax, ay = centroid(c0); bx, by = centroid(out)
    p0, p1 = bbox(c0), bbox(out)                      # centre the hull between its pixel centroid and its bbox centre (both end up <= 6 px off)
    dx = int(round(((ax - bx) + ((p0[0]+p0[2]) - (p1[0]+p1[2])) / 2) / 2)); dy = int(round(((ay - by) + ((p0[1]+p0[3]) - (p1[1]+p1[3])) / 2) / 2))
    out = shift(out, dx, dy)
    return out, (lambda x, y: tuple(np.add(fwd(x, y), (dx, dy))))

def lights_of(c):
    h, s, v = hsv(c)
    m = (c[..., 3] > 127) & (h >= 180) & (h <= 250) & (s >= .45) & (v >= .55)
    out = np.zeros_like(c); out[m] = c[m]; out[m, 3] = 255; return out

def white_hot(c0):
    """death cell 0: idle hull washed toward white-hot + a hard-step white burst over the hull centre (hull stays fully opaque)"""
    c = c0.copy().astype(float); m = opaque(c0)
    cx, cy = centroid(c0)
    yy, xx = np.mgrid[0:S, 0:S]; d = np.hypot(xx - cx, yy - cy)
    t = np.where(d < 22, .85, np.where(d < 38, .65, .42))
    white = np.array([255, 248, 232.])
    for ch in range(3): c[..., ch] = np.where(m, c[..., ch] * (1 - t) + white[ch] * t, c[..., ch])
    c = c.astype(np.uint8)
    # burst: 8-point star in hard steps (|dx|+|dy| diamond + thin rays), inside the hull
    dx, dy = xx - cx, yy - cy
    star = (np.abs(dx) + np.abs(dy) <= 12) | ((np.abs(dx) <= 1) & (np.abs(dy) <= 30)) | ((np.abs(dy) <= 1) & (np.abs(dx) <= 30)) | \
           ((np.abs(np.abs(dx) - np.abs(dy)) <= 1) & (np.abs(dx) <= 22))
    sm = star & m
    c[sm, :3] = (255, 252, 244)
    return c

def nearest_painted(c, x, y, reach=3):
    best = None
    for r in range(reach + 1):
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                px, py = int(round(x)) + dx, int(round(y)) + dy
                if 0 <= px < S and 0 <= py < S and c[py, px, 3] > 128:
                    d = abs(dx) + abs(dy)
                    if best is None or d < best[0]: best = (d, px, py)
        if best: return best[1], best[2]
    return None

def build(name):
    v = VARIANTS[name]; key = v['key']
    ap = np.array(Image.open(f'{HERE}/approved/{name}.png').convert('RGBA'))
    assert ap.shape == (S, 7 * S, 4), ap.shape
    hull = [cell(ap, i) for i in range(7)]
    c0 = hull[0]
    bl, fl = bank(c0, +LEAN); br, fr = bank(c0, -LEAN)
    dm = np.array(Image.open(f'{HERE}/picks/{name}_dmg.png').convert('RGBA'))
    x0, y0, x1, y1 = bbox(c0)
    dm = fix_red(binarise(dm)); dm[:y0] = 0; dm[y1 + 1:] = 0; dm[:, :x0] = 0; dm[:, x1 + 1:] = 0     # never larger than the pristine bbox
    dm = clear_margin(binarise(dm))
    strip = np.concatenate(hull + [bl, br, dm], 1)
    lights = np.concatenate([lights_of(strip[:, i*S:(i+1)*S]) for i in range(10)], 1)
    d1 = clear_margin(fix_red(binarise(np.array(Image.open(f'{HERE}/picks/{name}_death1.png').convert('RGBA')))))
    d2 = clear_margin(fix_red(binarise(np.array(Image.open(f'{HERE}/picks/{name}_death2.png').convert('RGBA')))))
    death = np.concatenate([white_hot(c0), d1, d2], 1)
    # points
    pts = POINTS[name]; cells = [0, 1, 2, 3, 7, 8, 9]
    noz = {}
    for nm, x, y in pts['nozzles']:
        snapped = nearest_painted(c0, x, y)
        assert snapped, (name, nm)
        per = {0: snapped}
        for ci in (1, 2, 3): per[ci] = nearest_painted(strip[:, ci*S:(ci+1)*S], *snapped)
        per[7] = nearest_painted(bl, *fl(*snapped)); per[8] = nearest_painted(br, *fr(*snapped)); per[9] = nearest_painted(dm, *snapped)
        noz[nm] = per
    mz = {}
    for m_ in pts['muzzles']:
        nm, x, y = m_[:3]; x5, y5 = (m_[3], m_[4]) if len(m_) > 3 else (x, y)   # the arc rigger's pylons stand up in the action cell
        sn = nearest_painted(hull[5], x5, y5, 2)
        mz[nm] = dict(cell0=(x, y), cell5=sn)
    return key, strip, lights, death, noz, mz, (bbox(c0), bbox(bl), bbox(br), bbox(dm))

def save(arr, path):
    os.makedirs(os.path.dirname(path), exist_ok=True); Image.fromarray(arr).save(path)

def main():
    points, points_redo, man = {}, {}, ['# Spire elites: art contract manifest (192 px cells, x right, y DOWN from the cell top-left)\n',
        'Generated by build_spire_elites.py. Hull strip 1920x192 = 10 cells; lights strip same size; death strip 576x192 = 3 cells.\n',
        '| cell | meaning |\n|---|---|\n| 0-3 | idle | \n| 4 | tell |\n| 5 | action |\n| 6 | hit |\n| 7 | bank LEFT (affine lean +%g deg, squeeze %g) |\n| 8 | bank RIGHT (-%g deg) |\n| 9 | damaged (PixelLab edit of cell 0) |\n' % (LEAN, SQUEEZE, LEAN),
        'Lights mask rule: hull pixel is a lamp when hue 180..250, saturation >= .45, value >= .55. Death cell 0 = idle hull + script white-hot wash/burst, cells 1-2 PixelLab.\n']
    for name in VARIANTS:
        v = VARIANTS[name]
        key, strip, lights, death, noz, mz, bbs = build(name)
        outs = []
        if v['out'] == 'live':
            for d in (SPIRE, RES): outs.append(d)
        else: outs.append(CONTRACT_REDO)
        for d in outs:
            save(strip, f'{d}/{key}.png'); save(lights, f'{d}/{key}_lights.png'); save(death, f'{d}/{key}_death.png')
        tgt = points if v['out'] == 'live' else points_redo
        tgt[key] = dict(muzzles=[[n, mz[n]['cell5'][0] if mz[n]['cell5'] else mz[n]['cell0'][0], mz[n]['cell5'][1] if mz[n]['cell5'] else mz[n]['cell0'][1]] for n in mz],
                        nozzles=[[n, noz[n][0][0], noz[n][0][1]] for n in noz],
                        nozzleCells={n: {str(c): list(p) if p else None for c, p in noz[n].items()} for n in noz},
                        muzzleCell0={n: list(mz[n]['cell0']) for n in mz})
        man.append(f'\n## {name}{" (NEW redo strip, not yet approved)" if v["out"]=="redo" else ""}  ({key})\n')
        man.append('hull bbox (x0,y0,x1,y1) cell0 %s, bankL %s, bankR %s, damaged %s\n' % bbs)
        man.append('| muzzle | cell 0 | action cell 5 (painted, snapped) |\n|---|---|---|\n' + ''.join(f'| {n} | {mz[n]["cell0"]} | {mz[n]["cell5"]} |\n' for n in mz))
        man.append('| nozzle | ' + ' | '.join(f'cell {c}' for c in (0, 1, 2, 3, 7, 8, 9)) + ' |\n|---|' + '---|' * 7 + '\n' + ''.join(f'| {n} | ' + ' | '.join(str(noz[n][c]) for c in (0, 1, 2, 3, 7, 8, 9)) + ' |\n' for n in noz))
        print(name, 'ok', bbs, {n: noz[n] for n in noz})
    json.dump(points, open(f'{HERE}/points.json', 'w'), indent=1)
    json.dump(points_redo, open(f'{HERE}/points_redo.json', 'w'), indent=1)
    open(f'{SPIRE}/src~/manifest.md', 'w').write(''.join(man))

if __name__ == '__main__': main()
