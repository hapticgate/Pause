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
    own alpha box (lossless: the rest is fully transparent), identical crops shared, and shelf-packed into one RGBA sheet, Backdrop3/v<n>/overlays.png + .json
    (BackdropAtlas sprites ov<i>_00..07, each pivoted on the overlay's site point; the tile size, S, every overlay's site / pivot /
    frame size / lit box / frame time (props.json frameMs of its kind) and the keep-out discs). A layout with no animated overlay
    (v3: cliffs and stacks only) still gets its json (the keep-outs), and no sheet.
The tile period is the tile's own height (the data), never assumed: the r3 bake made all four grounds 896 x 4096.
"""
import json, os, shutil, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))          # .../Pause/Assets
B3 = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds', 'Tide', 'Backdrop3')
DEFAULT_LEAD = '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/pl/placement_lead'
SCREEN, TILE_ZOOM, FRAMES = 1080, .98, 8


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

    # identical crops (the same prop variant at two sites, e.g. v1's turbines) share one rect; shelf pack the unique ones (tallest
    # first, 1 px transparent gutter) at the sheet width that needs the least area; the 2 x 2 transparent cell at the top-left
    # serves the empty frames
    uniq = {}
    for c in cells:
        if c[1] is not None: uniq.setdefault(c[1].tobytes() + bytes(str(c[1].shape), 'ascii'), c[1])
    def shelf(W):
        pos = {}; x = 4; y = 0; h0 = 0
        for k, img in sorted(uniq.items(), key=lambda kv: -kv[1].shape[0]):
            h, w = img.shape[:2]
            if x + w + 1 > W: x = 0; y += h0 + 1; h0 = 0
            pos[k] = (x, y); x += w + 1; h0 = max(h0, h)
        return pos, max(4, (y + h0 + 3) // 4 * 4)
    if uniq:
        W = min((w for w in (512, 640, 768, 896, 1024, 1280, 1536, 2048) if w >= max(i.shape[1] for i in uniq.values()) + 5), key=lambda w: w * shelf(w)[1])
    else:
        W = 4
    pos, H = shelf(W)
    sheet = np.zeros((H, W, 4), np.uint8)
    for k, img in uniq.items():
        X, Y = pos[k]; h, w = img.shape[:2]
        sheet[Y:Y + h, X:X + w] = img
    sprites = []
    for name, img, ox, oy, pxv, pyv in cells:
        if img is None:
            sprites.append(dict(n=name, x=0, y=H - 2, w=2, h=2, px=.5, py=.5)); continue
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


if __name__ == '__main__':
    lead = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_LEAD
    for v in [int(a) for a in sys.argv[2:]] or (1, 2, 3, 4): pack(lead, v)
