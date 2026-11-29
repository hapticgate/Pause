"""Install Tide's baked placement (r3, user-approved) into the Unity project, data-driven so a re-bake is a file swap + a re-run.

  python3 pack_overlays.py [LEAD_DIR] [LAYOUT ...]

LEAD_DIR is the placement lead's folder (baked/tide_v<n>/, install_tide_v<n>.json, keepout_tide_v<n>.json, sites/tide_v<n>.json).
A layout is installed iff baked/tide_v<n>/overlays.json exists. Per layout it
  * copies the manifests (install_tide_v<n>.json, keepout_tide_v<n>.json, the lead's overlays.json as overlays_src_v<n>.json) beside
    this script (TideBakedTest reads them from here);
  * writes the ground: baked/tide_v<n>/tile.png -> Backdrop3/v<n>/mid.png (RGBA, the props, villages, piers and docks are IN it), and
    the class grid beside the ground the sites were baked on (sites/tide_v<n>.json "ground": <x>_mid.png -> <x>_mask.txt, or the
    mask.txt beside an installed mid.png) -> Backdrop3/v<n>/mask.txt, checked to cover the tile in square cells;
  * packs the overlays: every frame of ov_<i>.png (8 frames side by side, screen px) of a `draw: true` manifest entry is cropped to its
    own alpha box (lossless: the rest is fully transparent), identical crops shared, and packed (MaxRects) into one RGBA sheet, Backdrop3/v<n>/overlays.png + .json
    (BackdropAtlas sprites ov<i>_00..07, each pivoted on the overlay's site point; the tile size, S, every overlay's site / pivot /
    frame size / lit box / frame time (props.json frameMs of its kind) and the keep-out discs). A layout with no animated overlay
    (v3: cliffs and stacks only) still gets its json (the keep-outs), and no sheet.
The tile period is the tile's own height (the data), never assumed: the r3 bake made all four grounds 896 x 4096.

  python3 pack_overlays.py --repack [LAYOUT ...]

re-packs the INSTALLED sheets (Backdrop3/v<n>/overlays.png + .json) in place, pixel for pixel: every rect is cut out and packed again
(MaxRects, see pack_rects), only the sprites' x / y and the sheet size change. 2026-11-28: the shelf packer left v2's and v4's sheets
(the crashed starships' window frames, eight ~280 x 290 cells) 15 % empty and Tide over its texture budget (WorldBackdropTest); MaxRects
packs them 896 x 980 -> 1292 x 588 (v2) and 640 x 1288 -> 828 x 876 (v4).
"""
import json, os, shutil, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))          # .../Pause/Assets
B3 = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds', 'Tide', 'Backdrop3')
DEFAULT_LEAD = '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/pl/placement_lead'
SCREEN, TILE_ZOOM, FRAMES = 1080, .98, 8


def _maxrects(sizes, W, H, heur):
    """MaxRects into W x H (sizes already grown by the gutter): {index: (x, y)} top-left, y down, or None when they do not fit."""
    free, pos = [(0, 0, W, H)], {}
    for i in sorted(range(len(sizes)), key=lambda i: (-max(sizes[i]), -sizes[i][0] * sizes[i][1], i)):
        w, h = sizes[i]; best = None
        for fx, fy, fw, fh in free:
            if w <= fw and h <= fh:
                score = (min(fw - w, fh - h), max(fw - w, fh - h)) if heur == 'bssf' else (fw * fh - w * h, min(fw - w, fh - h)) if heur == 'baf' else (fy + h, fx)
                if best is None or score < best[0]: best = (score, fx, fy)
        if best is None: return None
        _, x, y = best; pos[i] = (x, y); nf = []
        for f in free:
            fx, fy, fw, fh = f
            if x >= fx + fw or x + w <= fx or y >= fy + fh or y + h <= fy: nf.append(f); continue
            if x > fx: nf.append((fx, fy, x - fx, fh))
            if x + w < fx + fw: nf.append((x + w, fy, fx + fw - x - w, fh))
            if y > fy: nf.append((fx, fy, fw, y - fy))
            if y + h < fy + fh: nf.append((fx, y + h, fw, fy + fh - y - h))
        nf = list(dict.fromkeys(nf))
        free = [a for a in nf if not any(a != b and b[0] <= a[0] and b[1] <= a[1] and a[0] + a[2] <= b[0] + b[2] and a[1] + a[3] <= b[1] + b[3] for b in nf)]
    return pos


def pack_rects(sizes, gutter=1, step=4):
    """Packs (w, h) rects (each kept `gutter` px clear of the next) into the smallest-area sheet whose sides are multiples of `step`
    (at most 2048, the overlays' import cap): (W, H, [(x, y) top-left, y down, per rect])."""
    grown = [(w + gutter, h + gutter) for w, h in sizes]
    area = sum(w * h for w, h in grown)
    up = lambda n: (n + step - 1) // step * step
    best = None
    for W in range(up(max(w for w, _ in grown)), 2048 + 1, step):
        for H in range(up(max(max(h for _, h in grown), area // W)), 2048 + 1, step):
            if best and W * H >= best[0]: break
            p = _maxrects(grown, W, H, 'bssf') or _maxrects(grown, W, H, 'baf') or _maxrects(grown, W, H, 'bl')
            if p: best = (W * H, W, H, p); break
        if best and up(max(h for _, h in grown)) * W >= best[0]: break
    _, W, H, p = best
    return W, H, [p[i] for i in range(len(sizes))]


def mask_for(lead, v, tile_w, tile_h):
    ground = json.load(open(os.path.join(lead, 'sites', f'tide_v{v}.json')))['ground']
    src = ground[:-len('_mid.png')] + '_mask.txt' if ground.endswith('_mid.png') else os.path.join(os.path.dirname(ground), 'mask.txt')
    rows = [l for l in open(src).read().replace('\r', '').split('\n') if l]
    cols = max(len(r) for r in rows)
    cell = tile_w / cols
    assert abs(tile_h / cell - len(rows)) < 1, f'v{v}: mask {cols}x{len(rows)} does not cover the {tile_w}x{tile_h} tile in square cells'
    return src, '\n'.join(rows) + '\n'


def pack(lead, v):
    bk = os.path.join(lead, 'baked', f'tide_v{v}')
    if not os.path.exists(os.path.join(bk, 'overlays.json')):
        print(f'v{v}: not baked (no overlays.json), left as it is'); return
    out = os.path.join(B3, f'v{v}')
    man = json.load(open(os.path.join(lead, f'install_tide_v{v}.json')))
    ovj = json.load(open(os.path.join(bk, 'overlays.json')))
    keep = json.load(open(os.path.join(lead, f'keepout_tide_v{v}.json')))['keepouts']
    ms = json.load(open(os.path.join(B3, 'props.json')))['frameMs']
    for f, dst in ((f'install_tide_v{v}.json', None), (f'keepout_tide_v{v}.json', None)):
        shutil.copyfile(os.path.join(lead, f), os.path.join(HERE, f))
    shutil.copyfile(os.path.join(bk, 'overlays.json'), os.path.join(HERE, f'overlays_src_v{v}.json'))

    # the ground and its class grid
    tile = Image.open(os.path.join(bk, 'tile.png')).convert('RGBA')
    TW, TH = tile.size
    S = SCREEN * TILE_ZOOM / TW
    assert abs(S - man['S']) < 1e-6, (S, man['S'])
    tile.save(os.path.join(out, 'mid.png'), optimize=True)
    msrc, mask = mask_for(lead, v, TW, TH)
    open(os.path.join(out, 'mask.txt'), 'w').write(mask)

    cells, ovs = [], []   # cells: (name, img, ox, oy, pivx, pivy)
    for o in man['overlays']:
        if not o['draw']: continue
        i = o['overlay']; src = ovj[str(i)]
        im = np.asarray(Image.open(os.path.join(bk, f'ov_{i}.png')).convert('RGBA'))
        fw, fh = o['frame_px']; assert im.shape[1] == fw * FRAMES and im.shape[0] == fh, (v, i, im.shape)
        px, py = src['piv']
        tl = o['frame_topleft_screen_px']
        assert abs(src['x'] * S - px - tl[0]) < .06 and abs(src['y'] * S - py - tl[1]) < .06, (v, i)
        assert o['frames'] == FRAMES and o['frame_ms'] == ms[o['kind']], (v, i, o['frame_ms'], ms[o['kind']])
        for f in range(FRAMES):
            fr = im[:, f * fw:(f + 1) * fw]
            ys, xs = np.nonzero(fr[..., 3] > 0)
            if len(xs) == 0: cells.append((f'ov{i}_{f:02d}', None, 0, 0, px, py)); continue
            x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
            cells.append((f'ov{i}_{f:02d}', fr[y0:y1, x0:x1], int(x0), int(y0), px, py))
        lb = o['lit_box_screen_px']
        ovs.append(dict(i=i, kind=o['kind'], x=src['x'], y=src['y'], px=px, py=py, w=fw, h=fh, ms=ms[o['kind']],
                        lit=[round(lb[0] - tl[0]), round(lb[1] - tl[1]), round(lb[2] - tl[0]), round(lb[3] - tl[1])]))

    # identical crops (the same prop variant at two sites, e.g. v1's turbines) share one rect; the unique ones are packed (pack_rects:
    # MaxRects, 1 px transparent gutter, the sheet size that needs the least area) with a 2 x 2 transparent cell that serves the empty frames
    uniq = {}
    for c in cells:
        if c[1] is not None: uniq.setdefault(c[1].tobytes() + bytes(str(c[1].shape), 'ascii'), c[1])
    if uniq:
        keys = list(uniq)
        W, H, p = pack_rects([(uniq[k].shape[1], uniq[k].shape[0]) for k in keys] + [(2, 2)])
        pos = {k: p[n] for n, k in enumerate(keys)}; empty = p[len(keys)]
    else:
        W, H, pos, empty = 4, 4, {}, (0, 0)
    sheet = np.zeros((H, W, 4), np.uint8)
    for k, img in uniq.items():
        X, Y = pos[k]; h, w = img.shape[:2]
        sheet[Y:Y + h, X:X + w] = img
    sprites = []
    for name, img, ox, oy, pxv, pyv in cells:
        if img is None:
            sprites.append(dict(n=name, x=empty[0], y=H - (empty[1] + 2), w=2, h=2, px=.5, py=.5)); continue
        X, Y = pos[img.tobytes() + bytes(str(img.shape), 'ascii')]; h, w = img.shape[:2]
        # pivot = the site point inside the crop (x right, y up), 0..1 of the rect (may lie outside it); never exactly 0 (BackdropAtlas reads 0 as .5)
        pxn = (pxv - ox) / w; pyn = 1 - (pyv - oy) / h
        pxn = pxn if abs(pxn) > 1e-6 else 1e-6; pyn = pyn if abs(pyn) > 1e-6 else 1e-6
        sprites.append(dict(n=name, x=X, y=H - (Y + h), w=w, h=h, px=round(pxn, 6), py=round(pyn, 6)))
    png = os.path.join(out, 'overlays.png')
    if uniq: Image.fromarray(sheet, 'RGBA').save(png, optimize=True)
    else:                                    # nothing animates (v3): the json carries the keep-outs, there is no sheet
        for f in (png, png + '.meta'):
            if os.path.exists(f): os.remove(f)
    json.dump(dict(sheetW=W, sheetH=H, sprites=sprites, tileW=TW, tileH=TH, S=S, frames=FRAMES, overlays=ovs,
                   keepouts=[dict(i=k['i'], kind=k['kind'], x=k['x'], y=k['y'], r=k['r']) for k in keep]),
              open(os.path.join(out, 'overlays.json'), 'w'), separators=(',', ':'))
    print(f'v{v}: tile {TW}x{TH} (period {TH} texels), mask {os.path.basename(msrc)}, {len(ovs)} overlays, {len(keep)} keep-outs, ' +
          (f'sheet {W}x{H} ({W * H * 4 / 1e6:.2f} MB RGBA32)' if uniq else 'no sheet'))




def repack(v):
    """Re-packs the installed Backdrop3/v<n>/overlays.png + .json in place: the same pixels per sprite, new rects."""
    out = os.path.join(B3, f'v{v}'); jp, png = os.path.join(out, 'overlays.json'), os.path.join(out, 'overlays.png')
    if not os.path.exists(png): print(f'v{v}: no overlay sheet'); return
    d = json.load(open(jp)); sheet = np.asarray(Image.open(png).convert('RGBA'))
    OH = d['sheetH']; assert sheet.shape[:2] == (OH, d['sheetW']), (v, sheet.shape)
    cut = lambda s: sheet[OH - s['y'] - s['h']:OH - s['y'], s['x']:s['x'] + s['w']]
    rects = []
    for s in d['sprites']:
        r = (s['x'], s['y'], s['w'], s['h'])
        if r not in rects and cut(s)[..., 3].any(): rects.append(r)
    W, H, p = pack_rects([(r[2], r[3]) for r in rects] + [(2, 2)])
    new = np.zeros((H, W, 4), np.uint8)
    for (x, y, w, h), (X, Y) in zip(rects, p): new[Y:Y + h, X:X + w] = sheet[OH - y - h:OH - y, x:x + w]
    empty = p[-1]
    for s in d['sprites']:
        r = (s['x'], s['y'], s['w'], s['h'])
        X, Y = p[rects.index(r)] if r in rects else empty
        assert r in rects or not cut(s)[..., 3].any(), (v, s['n'])
        s['x'], s['y'] = X, H - (Y + s['h'])
    for s in d['sprites']:   # every sprite cuts exactly the pixels it cut before
        o = next(q for q in json.load(open(jp))['sprites'] if q['n'] == s['n'])
        a = sheet[OH - o['y'] - o['h']:OH - o['y'], o['x']:o['x'] + o['w']]; b = new[H - s['y'] - s['h']:H - s['y'], s['x']:s['x'] + s['w']]
        assert a.shape == b.shape and (a == b).all(), (v, s['n'])
    print(f'v{v}: {d["sheetW"]}x{OH} ({d["sheetW"] * OH * 4 // 1024} KB) -> {W}x{H} ({W * H * 4 // 1024} KB RGBA32)')
    d['sheetW'], d['sheetH'] = W, H
    Image.fromarray(new, 'RGBA').save(png, optimize=True)
    json.dump(d, open(jp, 'w'), separators=(',', ':'))


if __name__ == '__main__':
    if sys.argv[1:2] == ['--repack']:
        for v in [int(a) for a in sys.argv[2:]] or (1, 2, 3, 4): repack(v)
        sys.exit(0)
    lead = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_LEAD
    for v in [int(a) for a in sys.argv[2:]] or (1, 2, 3, 4): pack(lead, v)
