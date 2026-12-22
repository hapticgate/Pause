#!/usr/bin/env python3
"""Verifies the built Spire elite art contract and writes contact sheets.  usage: verify_spire_elites.py [sheetdir]"""
import os, sys, json
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_spire_elites as B
S = B.S; M = B.M
SHEETS = sys.argv[1] if len(sys.argv) > 1 else '/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/reviews/spire-elites-wire'
TILE = '/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Backgrounds/Resources/Worlds/Spire/Backdrop3/v2/mid.png'
fails = 0
def chk(what, ok):
    global fails
    print(('PASS ' if ok else 'FAIL ') + what)
    if not ok: fails += 1
def load(p): return np.array(Image.open(p).convert('RGBA'))
def cell(a, i): return a[:, i*S:(i+1)*S]
def ctr(c):
    ys, xs = np.nonzero(c[..., 3] > 127); return xs.mean(), ys.mean(), (xs.min()+xs.max())/2, (ys.min()+ys.max())/2
def edge_stray(c, m=M):
    a = c[..., 3] > 0; e = a.copy(); e[m:S-m, m:S-m] = False; return int(e.sum())
def redmask(c):
    h, s, v = B.hsv(c); return (c[..., 3] > 0) & ((h <= 15) | (h >= 345)) & (s > .5) & (v > .55)
def pink(c): return int(((c[..., 3] > 0) & (c[..., 0] > 230) & (c[..., 1] < 110) & (c[..., 2] > 170)).sum())

for name, v in B.VARIANTS.items():
    key = v['key']; d = B.SPIRE if v['out'] == 'live' else B.CONTRACT_REDO
    ap = load(f'{B.HERE}/approved/{name}.png')
    hull = load(f'{d}/{key}.png'); lt = load(f'{d}/{key}_lights.png'); dt = load(f'{d}/{key}_death.png')
    t = name + ': '
    chk(t + f'sizes hull {hull.shape[1]}x{hull.shape[0]} lights {lt.shape[1]}x{lt.shape[0]} death {dt.shape[1]}x{dt.shape[0]}', hull.shape == (S, 10*S, 4) and lt.shape == (S, 10*S, 4) and dt.shape == (S, 3*S, 4))
    chk(t + 'cells 0-6 identical to the approved strip (byte for byte pixels)', np.array_equal(hull[:, :7*S], ap))
    if v['out'] == 'live':
        chk(t + 'byte copy in Resources', open(f'{d}/{key}.png','rb').read() == open(f'{B.RES}/{key}.png','rb').read() and open(f'{d}/{key}_lights.png','rb').read() == open(f'{B.RES}/{key}_lights.png','rb').read() and open(f'{d}/{key}_death.png','rb').read() == open(f'{B.RES}/{key}_death.png','rb').read())
    stray = sum(edge_stray(cell(hull, i)) for i in range(10)); chk(t + f'no stray pixel within {M} px of any hull cell edge ({stray})', stray == 0)
    stray = sum(edge_stray(cell(lt, i)) for i in range(10)); chk(t + f'lights margin ({stray})', stray == 0)
    stray = sum(edge_stray(cell(dt, i)) for i in range(3)); chk(t + f'death margin ({stray})', stray == 0)
    c0 = cell(hull, 0)
    for i, nm in ((7, 'bank L'), (8, 'bank R'), (9, 'damaged')):
        ci = cell(hull, i); a = ctr(c0); b = ctr(ci)
        chk(t + f'{nm} differs from cell 0', not np.array_equal(ci, c0))
        chk(t + f'{nm} centroid {b[0]-a[0]:+.1f},{b[1]-a[1]:+.1f} / bbox centre {b[2]-a[2]:+.1f},{b[3]-a[3]:+.1f} within 6 px of cell 0', max(abs(b[0]-a[0]), abs(b[1]-a[1]), abs(b[2]-a[2]), abs(b[3]-a[3])) <= 6)
    chk(t + 'bank L differs from bank R', not np.array_equal(cell(hull, 7), cell(hull, 8)))
    # damaged: not larger than pristine
    o0 = int((c0[..., 3] > 127).sum()); od = int((cell(hull, 9)[..., 3] > 127).sum()); bb0 = B.bbox(c0); bbd = B.bbox(cell(hull, 9))
    chk(t + f'damaged opaque {od} <= pristine {o0}, bbox {bbd} inside {bb0}', od <= o0 and bbd[0] >= bb0[0] and bbd[1] >= bb0[1] and bbd[2] <= bb0[2] and bbd[3] <= bb0[3])
    # colour rules
    for i in range(7, 10):
        n = int(redmask(cell(hull, i)).sum()); n0 = int(redmask(cell(ap, i if i < 7 else 0)).sum()) if i < 7 else int(redmask(c0).sum())
        chk(t + f'hull cell {i} red px {n} <= approved cell 0 red px {n0}', n <= n0)
    for i in range(3):
        n = int(redmask(cell(dt, i)).sum()); chk(t + f'death cell {i} no red ({n})', n == 0)
    for arr, nm in ((hull, 'hull'), (lt, 'lights'), (dt, 'death')): chk(t + f'{nm}: no hot pink ({pink(arr)})', pink(arr) == 0)
    # death cell 0
    m0 = c0[..., 3] > 127; cov = int((m0 & (cell(dt, 0)[..., 3] > 127)).sum())
    chk(t + f'death cell 0 covers {cov}/{int(m0.sum())} = {cov/m0.sum():.3f} of idle cell 0', cov >= .98 * m0.sum())
    # cell 1 differs, cell 2 has far fewer opaque px than the hull (no hull)
    chk(t + 'death cell 1 differs from 0 and 2 from 1', not np.array_equal(cell(dt, 1), cell(dt, 0)) and not np.array_equal(cell(dt, 2), cell(dt, 1)))
    chk(t + f'death cell 2 has no hull (opaque {int((cell(dt,2)[...,3]>0).sum())} < 80% of hull (loose heuristic; judged by eye) {int(m0.sum())})', (cell(dt, 2)[..., 3] > 0).sum() < .80 * m0.sum())
    # lights
    bad = 0; tot = 0
    for i in range(10):
        hc = cell(hull, i); lc = cell(lt, i); lit = lc[..., 3] > 0
        h, s, vv = B.hsv(hc); lamp = (hc[..., 3] > 127) & (h >= 180) & (h <= 250) & (s >= .45) & (vv >= .55)
        bad += int((lit & ~lamp).sum()) + int((lit & (hc[..., 3] <= 127)).sum()); tot += int(lit.sum())
        bad += int(((lc[..., :3].sum(-1) > 0) & ~lit).sum())
    chk(t + f'lights only on lamp pixels of the hull ({tot} lit px, {bad} stray)', bad == 0 and tot > 20)
    # points
    pj = json.load(open(f'{B.HERE}/' + ('points.json' if v['out'] == 'live' else 'points_redo.json')))[key]
    for nm, x, y in pj['muzzles']:
        ok = False
        for dy in range(-2, 3):
            for dx in range(-2, 3):
                if cell(hull, 5)[y+dy, x+dx, 3] > 128: ok = True
        chk(t + f'muzzle {nm} ({x},{y}) painted on action cell 5 (+-2)', ok)
    for nm, per in pj['nozzleCells'].items():
        for ci, p in per.items():
            ok = p is not None and cell(hull, int(ci))[p[1], p[0], 3] > 128
            chk(t + f'nozzle {nm} cell {ci} {p} painted', bool(ok))

# contact sheets
def sheet(name, v):
    key = v['key']; d = B.SPIRE if v['out'] == 'live' else B.CONTRACT_REDO
    hull = Image.open(f'{d}/{key}.png').convert('RGBA'); dt = Image.open(f'{d}/{key}_death.png').convert('RGBA'); lt = Image.open(f'{d}/{key}_lights.png').convert('RGBA')
    cells = [hull.crop((i*S, 0, i*S+S, S)) for i in range(10)] + [dt.crop((i*S, 0, i*S+S, S)) for i in range(3)]
    lcells = [lt.crop((i*S, 0, i*S+S, S)) for i in range(10)]
    labels = ['idle0','idle1','idle2','idle3','tell','action','hit','bank L','bank R','damaged','death0','death1','death2']
    tile = Image.open(TILE).convert('RGBA') if os.path.exists(TILE) else None
    outs = []
    for bgname in ('flat', 'tile'):
        Z = 2; cols = 5; rows = 3 + 1
        W = cols*S*Z; H = rows*S*Z
        im = Image.new('RGBA', (W, H), (24, 20, 50, 255))
        if bgname == 'tile' and tile is not None:
            for y in range(0, H, tile.height):
                for x in range(0, W, tile.width): im.alpha_composite(tile.crop((0, 0, min(tile.width, W-x), min(tile.height, H-y))), (x, y))
        dr = ImageDraw.Draw(im)
        for i, c in enumerate(cells):
            x, y = (i % cols)*S*Z, (i // cols)*S*Z
            im.alpha_composite(c.resize((S*Z, S*Z), Image.NEAREST), (x, y)); dr.text((x+4, y+2), labels[i], fill=(255, 255, 255, 255))
        # lights row: additive over black, cells 0,5,7,8,9
        for j, i in enumerate((0, 5, 7, 8, 9)):
            x, y = j*S*Z, 3*S*Z
            dr.rectangle([x, y, x+S*Z, y+S*Z], fill=(0, 0, 0, 255)); im.alpha_composite(lcells[i].resize((S*Z, S*Z), Image.NEAREST), (x, y)); dr.text((x+4, y+2), 'lights '+labels[i], fill=(255, 255, 255, 255))
        p = f'{SHEETS}/sheet_{name}_{bgname}.png'; im.save(p); outs.append(p)
    return outs
for name, v in B.VARIANTS.items(): print(sheet(name, v))
print('FAILS', fails); sys.exit(1 if fails else 0)
