"""Install the approved enemy anims into the repo: atlases (+ .meta), elite def cell maps and nozzle offsets.

Layouts (EnemyAnim.cs / EliteArt.cs read them):
  elite  <World>/Anim/<key>_anim.png (+ _anim_lights.png): 384 px cells, 7 across x 4 rows, row-major:
         idle 0..15 | tell 16..21 | fire 22..24 | recoil 25..27; appended after the strip's own cells (+ _damaged, _banks)
  big    Enemies/Anim/<world>_big_anim.png: 320 px cells, 12 across x 3 rows: idle 0..11 | tell 12..19 | fire 20..23 | recoil 24..27 | hit 28
  mine   Enemies/Anim/<world>_mine_anim.png: 384 px cells, 5 across x 4 rows: idle 0..11 | arm 12..19 (the body centre = the cell centre)
"""
import sys, os, re, json, uuid
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import anim, specs, mines
from anim import REST

RES = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'Resources'))
TEMPLATE = RES + '/Enemies/verdant_big.png.meta'


def meta(png, point=False):
    t = open(TEMPLATE).read()
    t = re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + uuid.uuid4().hex, t, count=1)
    t = re.sub(r'spriteID: [0-9a-f]{32}', 'spriteID: ' + uuid.uuid4().hex, t)
    t = re.sub(r'maxTextureSize: \d+', 'maxTextureSize: 4096', t)
    t = t.replace('    filterMode: 1', '    filterMode: %d' % (0 if point else 1))
    p = png + '.meta'
    if os.path.exists(p):      # keep an installed asset's guid
        old = open(p).read()
        g = re.search(r'guid: ([0-9a-f]{32})', old).group(1)
        t = re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + g, t, count=1)
    open(p, 'w').write(t)


def folder(d):
    os.makedirs(d, exist_ok=True)
    m = d.rstrip('/') + '.meta'
    if not os.path.exists(m):
        open(m, 'w').write('fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n'
                           '  assetBundleName: \n  assetBundleVariant: \n' % uuid.uuid4().hex)


def grid(frames, cols, cell):
    rows = (len(frames) + cols - 1) // cols
    g = np.zeros((rows * cell, cols * cell, 4), np.uint8)
    for i, f in enumerate(frames):
        r, c = divmod(i, cols)
        g[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] = f
    return g


def save(arr, path, point=False):
    Image.fromarray(arr).save(path, optimize=True)
    meta(path, point)


def record(renderer):
    """Run the sequence, keeping each frame's pose (for the nozzle offsets)."""
    poses = []
    orig = renderer.frame

    def fr(pose, *a, **k):
        poses.append(pose)
        return orig(pose, *a, **k)
    renderer.frame = fr
    seq = renderer.sequence()
    return seq, poses


def cells_in(path):
    if not os.path.exists(path):
        return 0
    im = Image.open(path)
    return im.width // im.height


def elite(key):
    s = specs.SPECS[key]()
    W = s['world'].capitalize()
    an = anim.Anim(s)
    seq, poses = record(an)
    assert len(seq) == 28 and len(poses) == 28, (key, len(seq))
    d = f'{RES}/Elites/{W}/Anim'
    folder(d)
    save(grid([f[3] for f in seq], 7, 384), f'{d}/{key}_anim.png')
    if seq[0][4] is not None:
        save(grid([f[4] for f in seq], 7, 384), f'{d}/{key}_anim_lights.png')
    base = f'{RES}/Elites/{W}/{key}'
    n0 = cells_in(base + '.png') + cells_in(base + '_damaged.png') + cells_in(base + '_banks.png')
    dp = f'{RES}/Elites/Defs/{key}.json'
    txt = open(dp).read()
    dj = json.loads(txt)
    f0 = dj['cells']['flight'][0]
    # each def nozzle rides the live flame nearest its hover point
    fl = s['flames']
    new_offsets = []
    for nz in dj['nozzles']:
        off = nz.get('offsets') or []
        ox, oy = (off[f0 * 2], off[f0 * 2 + 1]) if len(off) > f0 * 2 + 1 else (0, 0)
        hx, hy = nz['x'] + ox, nz['y'] + oy
        j = int(np.argmin([np.hypot(f['x'] - hx, f['y'] - hy) for f in fl]))
        f = fl[j]
        full = list(off) + [0] * max(0, n0 * 2 - len(off))
        full = full[:n0 * 2]
        for pose in poses:
            if f.get('part'):
                x, y = an.part_xform(f['part'], pose, (f['x'], f['y']))
            else:
                x, y = f['x'], f['y']
            full += [int(round(ox + x - f['x'])), int(round(oy + y - f['y']))]
        new_offsets.append(full)
    # text edits (keep the def's own formatting): the offsets lines in nozzle order, the anim cell lists in "cells"
    it = iter(new_offsets)
    nz_start = txt.index('"nozzles"')
    head, tail = txt[:nz_start], txt[nz_start:]

    def rep(m):
        return m.group(1) + '[' + ', '.join(str(v) for v in next(it)) + ']'
    tail, n = re.subn(r'("offsets": )\[[^\]]*\]', rep, tail)
    assert n == len(new_offsets), (key, n)
    txt = head + tail
    txt = re.sub(r'\s*"anim(Flight|Tell|Action|Recoil)": \[[^\]]*\],?', '', txt)
    ins = ('"cells": {\n    "animFlight": [%s],\n    "animTell": [%s],\n    "animAction": [%s],\n    "animRecoil": [%s],'
           % tuple(', '.join(str(n0 + i) for i in r) for r in (range(0, 16), range(16, 22), range(22, 25), range(25, 28))))
    txt = txt.replace('"cells": {', ins, 1)
    json.loads(txt)
    open(dp, 'w').write(txt)
    print(key, 'n0', n0, 'lights', seq[0][4] is not None, 'nozzles->flames', len(new_offsets), len(fl))


def big(world):
    if world == 'verdant':
        import vmaw_build                   # Bloom Maw r2: PixelLab flap frames under the rigged body (user-approved)
        s = vmaw_build.spec()
        seq = vmaw_build.MawAnim(s).sequence()
    else:
        s = specs.SPECS[world + '_big']()
        seq = anim.Anim(s).sequence()
    assert len(seq) == 29 and seq[0][3].shape[0] == 320
    d = f'{RES}/Enemies/Anim'
    folder(d)
    save(grid([f[3] for f in seq], 12, 320), f'{d}/{world}_big_anim.png')
    print(world, 'big')


def mine(world):
    s = specs.SPECS[world + '_mine']()
    seq = mines.Mine(s).sequence()
    assert len(seq) == 20 and seq[0][3].shape[0] == 384
    d = f'{RES}/Enemies/Anim'
    folder(d)
    save(grid([f[3] for f in seq], 5, 384), f'{d}/{world}_mine_anim.png', point=True)
    print(world, 'mine')


ELITES = ['space_elite_orbit_reaver', 'space_elite_singularity_hauler', 'frost_elite_rimebreaker', 'frost_elite_whiteout_sentinel',
          'verdant_elite_thornlash', 'verdant_elite_leafblade', 'ember_elite_kilnback', 'ember_elite_brass_vulture',
          'tide_elite_thunderfin', 'tide_elite_trawler', 'storm_elite_skyhook_harrier', 'storm_elite_rod_dancer',
          'desert_elite_scorpion_walker', 'desert_elite_dune_stalker']
BIGS = ['space', 'frost', 'verdant', 'ember', 'tide', 'storm', 'desert']
MINES = ['space', 'frost', 'verdant', 'ember', 'tide', 'storm', 'desert']

if __name__ == '__main__':
    what = sys.argv[1:] or ['all']
    for k in ELITES:
        if 'all' in what or k in what:
            elite(k)
    for w in BIGS:
        if 'all' in what or w + '_big' in what:
            big(w)
    for w in MINES:
        if 'all' in what or w + '_mine' in what:
            mine(w)
