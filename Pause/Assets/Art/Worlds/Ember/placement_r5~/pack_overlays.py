"""Pack Ember baked overlays (v1-v4; v4 = the original layout 4 painting, 896 x 1792) into one RGBA atlas per layout: overlays.png + overlays.json (BackdropAtlas sprites + site data).
Each frame of ov_<i>.png is cropped to its own alpha box (lossless: the rest is fully transparent), the crop keeps the site point as its pivot."""
import json, sys, numpy as np
from PIL import Image
L = '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/pl/placement_lead/'
S = 1080 * .98 / 896
def pack(v, out):
    man = json.load(open(L + f'install_ember_v{v}.json'))
    ovj = json.load(open(L + f'baked/ember_v{v}/overlays.json'))
    cells = []   # (name, img, ox, oy, pivx, pivy)
    ovs = []
    for o in man['overlays']:
        if not o['draw']: continue
        i = o['overlay']; src = ovj[str(i)]
        im = np.asarray(Image.open(L + f'baked/ember_v{v}/ov_{i}.png').convert('RGBA'))
        fw, fh = o['frame_px']; assert im.shape[1] == fw * 8 and im.shape[0] == fh
        px, py = src['piv']
        assert abs(src['x'] * S - px - o['frame_topleft_screen_px'][0]) < .06 and abs(src['y'] * S - py - o['frame_topleft_screen_px'][1]) < .06
        for f in range(8):
            fr = im[:, f * fw:(f + 1) * fw]
            ys, xs = np.nonzero(fr[..., 3] > 0)
            if len(xs) == 0: cells.append((f'ov{i}_{f:02d}', None, 0, 0, px, py)); continue
            x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
            cells.append((f'ov{i}_{f:02d}', fr[y0:y1, x0:x1], int(x0), int(y0), px, py))
        lb = o['lit_box_screen_px']; tl = o['frame_topleft_screen_px']
        ovs.append(dict(i=i, kind=o['kind'], x=src['x'], y=src['y'], px=px, py=py, w=fw, h=fh,
                        lit=[round(lb[0] - tl[0]), round(lb[1] - tl[1]), round(lb[2] - tl[0]), round(lb[3] - tl[1])]))
    # shelf pack (tallest first), 1 px transparent gutter, the 2 x 2 transparent cell at the origin for empty frames
    W = 1024
    order = sorted([c for c in cells if c[1] is not None], key=lambda c: -c[1].shape[0])
    pos = {}; x = 4; y = 0; shelf = 0
    for c in order:
        h, w = c[1].shape[:2]
        if x + w + 1 > W: x = 0; y += shelf + 1; shelf = 0
        pos[c[0]] = (x, y); x += w + 1; shelf = max(shelf, h)
    H = y + shelf
    H = (H + 3) // 4 * 4
    sheet = np.zeros((H, W, 4), np.uint8)
    sprites = []
    for name, img, ox, oy, pxv, pyv in cells:
        if img is None:
            sprites.append(dict(n=name, x=0, y=H - 2, w=2, h=2, px=.5, py=.5)); continue
        X, Y = pos[name]; h, w = img.shape[:2]
        sheet[Y:Y + h, X:X + w] = img
        # pivot = the site point inside the crop (x right, y up), 0..1 of the rect (may lie outside it); never exactly 0 (BackdropAtlas reads 0 as .5)
        pxn = (pxv - ox) / w; pyn = 1 - (pyv - oy) / h
        pxn = pxn if abs(pxn) > 1e-6 else 1e-6; pyn = pyn if abs(pyn) > 1e-6 else 1e-6
        sprites.append(dict(n=name, x=X, y=H - (Y + h), w=w, h=h, px=round(pxn, 6), py=round(pyn, 6)))
    Image.fromarray(sheet, 'RGBA').save(out + 'overlays.png', optimize=True)
    a = sheet[..., 3].astype(float) / 255; rgb = sheet[..., :3].astype(float) / 255
    lum = (.2126 * rgb[..., 0] + .7152 * rgb[..., 1] + .0722 * rgb[..., 2])
    m = a > .01
    print(f'v{v}: {len(ovs)} overlays, sheet {W}x{H} ({W*H*4/1e6:.2f} MB RGBA32), alpha-weighted mean lum {float((lum*a)[m].sum()/a[m].sum()):.3f}')
    keep = json.load(open(L + f'keepout_ember_v{v}.json'))['keepouts']
    tileH = Image.open(L + f'baked/ember_v{v}/tile.png').size[1]          # v4: the original painting, 896 x 1792 (EmberBaked reads tileH; absent = 4096)
    extra = dict(tileH=tileH) if tileH != 4096 else {}
    json.dump(dict(sheetW=W, sheetH=H, sprites=sprites, frameMs=125, frames=8, overlays=ovs, **extra,
                   keepouts=[dict(i=k['i'], kind=k['kind'], x=k['x'], y=k['y'], r=k['r']) for k in keep]), open(out + 'overlays.json', 'w'), separators=(',', ':'))
if __name__ == '__main__':
    for v in ([int(q) for q in sys.argv[2:]] or (1, 2, 3, 4)): pack(v, sys.argv[1] + f'/v{v}/')
