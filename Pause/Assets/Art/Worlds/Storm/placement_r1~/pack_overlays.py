"""Pack Storm's baked-site overlays (placement r1, layouts v1-v4, user-approved) into one RGBA atlas per layout:
Backdrop3/v<n>/overlays.png + overlays.json (BackdropAtlas sprites + the site data + the keep-outs; StormBaked.cs reads it).
  * ov_<site>_<k>.png (8 frames side by side, screen px, the animated pixels only) is split into at most MaxChunks CHUNKS: the connected
    parts of the 8 frames' union alpha (dilated 2 px), merged greedily while a merge costs under Slack px. A lamp at each end of a hull is
    two small crops, not one big empty box: the sheet stays ~1/2 of a one-crop-per-frame pack (Storm's 20 MB budget).
  * every frame of a chunk is cropped to its own alpha box (lossless: the rest is fully transparent) and pivots on its centre; its offset
    from the prop's centre (decals.json piv: the frame's site point) is (dx, dy) frame px, y down. An empty crop is left out (drawn as
    nothing).
  * the pink-cue rule: the few strip pixels in WorldCue.IsPink's band (beacon and arc fringes) are depinked (saturation .2, value and hue
    kept), as the tiles' repainted pixels were.
  * `lit` = the union alpha box of the 8 frames (frame px, x0 y0 x1 y1): the only place anything may change.
python3 pack_overlays.py <placement_lead dir> <Resources/Worlds/Storm/Backdrop3 dir>"""
import json, sys, numpy as np
from PIL import Image
from scipy import ndimage
L = sys.argv[1].rstrip('/') + '/'
S = 1080 * .98 / 896
MaxChunks, Slack = 4, 2000

def pink_mask(a):
    # WorldCue.IsPink: alpha > 0, saturation > .25, value > .3, hue 285 - 352 (the gameplay cue's band)
    rgb = a[..., :3].astype(float) / 255; mx = rgb.max(-1); mn = rgb.min(-1); d = mx - mn
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]; dd = d + 1e-12
    h = np.where(mx == r, ((g - b) / dd) % 6, np.where(mx == g, (b - r) / dd + 2, (r - g) / dd + 4)) * 60
    return (a[..., 3] > 0) & (d / np.maximum(mx, 1e-9) > .25) & (mx > .3) & (h >= 285) & (h <= 352)

def depink(a):
    # the pink-cue rule: a strip pixel in the cue band (a beacon's or an arc's fringe: ~100 px a layout) keeps its value and hue at
    # saturation .2 (bake_lib.depink, the rule the tiles' repainted pixels were held to); repeated until the 8-bit result is clear
    a = a.copy(); n = 0
    for _ in range(6):
        m = pink_mask(a)
        if not m.any(): break
        n += int(m.sum())
        rgb = a[..., :3].astype(float); mx = rgb.max(-1); mn = rgb.min(-1); d = mx - mn
        k = (.20 * mx[m] / np.maximum(d[m], 1e-9))[:, None] * (1 - .02 * _)
        rgb[m] = mx[m][:, None] - (mx[m][:, None] - rgb[m]) * k
        a[..., :3] = np.clip(np.round(rgb), 0, 255).astype(np.uint8)
    assert not pink_mask(a).any()
    return a, n

def crop_cost(fr, box):
    y0, y1, x0, x1 = box; a = 0
    for f in fr:
        m = f[y0:y1, x0:x1, 3] > 0
        if m.any():
            ys, xs = np.nonzero(m); a += (ys.max() - ys.min() + 1) * (xs.max() - xs.min() + 1)
    return a

def chunks(fr):
    U = np.zeros(fr[0].shape[:2], bool)
    for f in fr: U |= f[..., 3] > 0
    lab, n = ndimage.label(ndimage.binary_dilation(U, iterations=2))
    boxes = [(s[0].start, s[0].stop, s[1].start, s[1].stop) for s in ndimage.find_objects(lab)]
    cs = [crop_cost(fr, b) for b in boxes]
    while len(boxes) > 1:
        best = None
        for i in range(len(boxes)):
            for j in range(i + 1, len(boxes)):
                a, b = boxes[i], boxes[j]; m = (min(a[0], b[0]), max(a[1], b[1]), min(a[2], b[2]), max(a[3], b[3]))
                c = crop_cost(fr, m); inc = c - cs[i] - cs[j]
                if best is None or inc < best[0]: best = (inc, i, j, m, c)
        if len(boxes) <= MaxChunks and best[0] > Slack: break
        inc, i, j, m, c = best
        boxes = [b for k, b in enumerate(boxes) if k not in (i, j)] + [m]; cs = [x for k, x in enumerate(cs) if k not in (i, j)] + [c]
    # (the boxes never overlap: dilated components, and a merge takes both; a pixel belongs to exactly one box)
    return sorted(boxes)

def pack(v, out):
    man = json.load(open(L + f'install_storm_v{v}.json'))
    dec = json.load(open(L + f'baked/storm_v{v}/decals.json'))
    cells = []   # (name, img)
    depinked = [0]
    ovs = []
    for i, o in enumerate(man['overlays']):
        if not o['draw']: continue
        pr = [p for p in dec[o['site']]['props'] if p['kind'] == o['kind'] and [p['x'], p['y']] == o['site_texel']]
        assert len(pr) == 1, (v, o['site'], o['kind']); pr = pr[0]
        assert not pr['mirror']
        im, n = depink(np.asarray(Image.open(L + o['strip']).convert('RGBA')))
        depinked[0] += n
        fw, fh = o['frame_px']; assert im.shape[1] == fw * 8 and im.shape[0] == fh
        px, py = pr['piv']
        assert abs(pr['x'] * S - px - o['frame_topleft_screen_px'][0]) < .06 and abs(pr['y'] * S - py - o['frame_topleft_screen_px'][1]) < .06
        fr = [im[:, f * fw:(f + 1) * fw] for f in range(8)]
        boxes = chunks(fr)
        covered = np.zeros((fh, fw), bool)
        for (y0, y1, x0, x1) in boxes: covered[y0:y1, x0:x1] = True
        U = np.zeros((fh, fw), bool)
        for f in fr: U |= f[..., 3] > 0
        assert not (U & ~covered).any()
        dx, dy = [], []
        for c, (by0, by1, bx0, bx1) in enumerate(boxes):
            for f in range(8):
                sub = fr[f][by0:by1, bx0:bx1]
                ys, xs = np.nonzero(sub[..., 3] > 0)
                if len(xs) == 0: dx.append(0); dy.append(0); continue
                x0, x1, y0, y1 = bx0 + xs.min(), bx0 + xs.max() + 1, by0 + ys.min(), by0 + ys.max() + 1
                cells.append((f'ov{i}_{c}_{f:02d}', fr[f][y0:y1, x0:x1]))
                dx.append(round((x0 + x1) / 2 - px, 3)); dy.append(round((y0 + y1) / 2 - py, 3))
        ys, xs = np.nonzero(U)
        ovs.append(dict(i=i, kind=o['kind'], site=o['site'], x=pr['x'], y=pr['y'], px=px, py=py, w=fw, h=fh, chunks=len(boxes), dx=dx, dy=dy,
                        lit=[int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1]))
    W = 1024
    order = sorted(cells, key=lambda c: -c[1].shape[0])
    pos = {}; x = 0; y = 0; shelf = 0
    for name, img in order:
        h, w = img.shape[:2]
        if x + w > W: x = 0; y += shelf + 1; shelf = 0
        pos[name] = (x, y); x += w + 1; shelf = max(shelf, h)
    H = (y + shelf + 3) // 4 * 4
    sheet = np.zeros((H, W, 4), np.uint8)
    sprites = []
    for name, img in cells:
        X, Y = pos[name]; h, w = img.shape[:2]
        sheet[Y:Y + h, X:X + w] = img
        sprites.append(dict(n=name, x=X, y=H - (Y + h), w=w, h=h))          # (pivot: the rect's centre)
    Image.fromarray(sheet, 'RGBA').save(out + 'overlays.png', optimize=True)
    a = sheet[..., 3].astype(float) / 255; rgb = sheet[..., :3].astype(float) / 255
    lum = (.2126 * rgb[..., 0] + .7152 * rgb[..., 1] + .0722 * rgb[..., 2])
    m = a > .01
    print(f'v{v}: {len(ovs)} overlays, {sum(o["chunks"] for o in ovs)} chunks, sheet {W}x{H} ({W*H*4/1024:.0f} KB RGBA32), '
          f'alpha-weighted mean lum {float((lum*a)[m].sum()/a[m].sum()):.3f}, opaque px {(a >= .999).sum()}, {depinked[0]} strip px depinked')
    keep = json.load(open(L + f'keepout_storm_v{v}.json'))
    discs, boxes = [], []
    for s in keep['sites']:
        boxes.append(dict(site=s['site'], x0=s['decal']['x0'], y0=s['decal']['y0'], w=s['decal']['w'], h=s['decal']['h']))
        for kx, ky, r in s['discs']:
            k = [p['kind'] for p in dec[s['site']]['props'] if p['x'] == kx and p['y'] == ky]
            assert len(k) == 1
            discs.append(dict(i=len(discs), kind=k[0], site=s['site'], x=kx, y=ky, r=r))
    json.dump(dict(sheetW=W, sheetH=H, sprites=sprites, frames=8, overlays=ovs, keepouts=discs, boxes=boxes),
              open(out + 'overlays.json', 'w'), separators=(',', ':'))

if __name__ == '__main__':
    for v in (1, 2, 3, 4): pack(v, sys.argv[2].rstrip('/') + f'/v{v}/')
