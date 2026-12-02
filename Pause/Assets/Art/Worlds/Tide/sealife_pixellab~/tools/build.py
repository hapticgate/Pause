"""Sea life v2 (PixelLab, 2026-12-01; user, playtest #615: the whales felt "so out of place ... coming in and out of water"):
python3 tools/build.py  ->  Art/Backgrounds/Resources/Worlds/{Tide,Frost}/Backdrop3/sealife.png + .json, and tools/out/ previews.

Sources (src/<species>/, all PixelLab: tools/gen_keys.py generate-image-v2 keyframes with a Frost v2 Port Halvard style crop,
tools/gen_anim.py + gen_rise.py animate-pixminimax clips; the API key is read from Pause/.env inside the process, never stored):
  start.png   the surfaced keyframe          shadow.png  its deep shadow (the rise clip's first frame)
  rise_NN     12-frame rise (shadow -> start) main_NN     40-frame surface cycle (blow, roll, arch, flukes / breach, dive, rings)
  out_NN      (orca) 16-frame dive-out from main_40 (main ends back at the surface)
Each species' cycle (one canvas, ONE centre pivot for every frame -- the footprint never moves):
  PRE    2 frames: the deep shadow fading in under a faint ripple (nothing pops: frame 0 is almost empty)
  RISE   8 picks of rise_NN; while deep (DEPTH) the body is the keyframe sunk: darkened to the water, blurred, stepped alpha;
         the white water of the surface break is the model's own
  MAIN   picks of main_NN (+ out_NN): blow, roll, arch, flukes / breach, the dive and its fading foam rings (the last frame almost empty)
Every frame keeps water on it: a faint ripple ring under the body (where the model drew none) so it never reads as a cut-out.
Finish (the anchors' crisp pixel look, Frost v2 / Ember v2): cyan foam muted toward the world's water whites, one palette per
species (median cut, no dither), alpha snapped (1 / the depth steps / 0). Sizes: the new body area is matched to the old cell's,
so the drawn size and the keep-out stay as they were (SCALE in the JSON; TidePropsTuning.SeaLifeScale /
FrostPropsTuning.SeaLifeDrawK hold the same numbers), capped so every frame's union stays inside the old drawn cell."""
import json, os, sys
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..'))
RES = os.path.join(ASSETS, 'Art/Backgrounds/Resources/Worlds')
OUT = os.path.join(HERE, 'tools', 'out')

R8 = [2, 4, 6, 8, 9, 10, 11, 12]                       # rise picks (rise_12 ~ start, main_00 == start)
SPECIES = {
    # name in the sheet, world, ms a frame, water (deep / light), main picks, out picks
    'tide':    dict(n='whales2_0', world='Tide', ms=140, deep=(18, 40, 46), light=(120, 160, 160),
                    main=[2, 4, 6, 7, 8, 9, 10, 11, 12, 13, 15, 18, 21, 24] + list(range(25, 41)), out=[]),
    'fwhale':  dict(n='whale2', world='Frost', ms=120, deep=(20, 28, 40), light=(130, 150, 168),
                    main=[2, 4, 5, 6, 7, 8, 9, 10, 12, 14, 16, 18, 20, 22, 24, 26] + list(range(27, 41)), out=[]),
    'orca':    dict(n='orca2', world='Frost', ms=120, deep=(20, 28, 40), light=(130, 150, 168),
                    main=[2, 5, 8, 11, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 28, 30, 32, 34, 37, 40],
                    out=[3, 5, 7, 9, 10, 11, 12, 13, 14, 16], rise=[2, 4, 6, 7, 9, 10, 11, 12]),   # (rise_08: a spiky crown of spray, off-style)
    'narwhal': dict(n='narwhal2', world='Frost', ms=120, deep=(20, 28, 40), light=(130, 150, 168),
                    main=list(range(1, 26, 2)) + list(range(26, 41)), out=[]),
}
# the old surfaced cell each species replaces (its body area sets the new drawn size)
OLD = {'tide': ('Tide', 'whales_0_06'), 'fwhale': ('Frost', 'whale_03'), 'orca': ('Frost', 'orca_03'), 'narwhal': ('Frost', 'narwhal_0_03')}
FROST_CELL = 128


def load(p):
    return np.array(Image.open(p).convert('RGBA')).astype(float) / 255.0


def cell(world, name):
    j = json.load(open(f'{RES}/{world}/Backdrop3/props.json'))
    im = Image.open(f'{RES}/{world}/Backdrop3/props.png').convert('RGBA')
    s = next(s for s in j['sprites'] if s['n'] == name)
    y = im.height - s['y'] - s['h']
    return np.array(im.crop((s['x'], y, s['x'] + s['w'], y + s['h']))).astype(float) / 255.0


def body_area(a):
    """opaque, not-foam pixels (the animal itself)"""
    lum = a[..., :3].mean(-1)
    return float(((a[..., 3] > .5) & (lum < .62)).sum())


def sunk(start, depth, deep):
    """the keyframe under `depth` (0 surface .. 1 deep) of water: smaller, blurred, darkened to the water, stepped alpha"""
    C = start.shape[0]
    im = Image.fromarray((start * 255).astype(np.uint8), 'RGBA')
    s = 1 - .08 * depth
    w = max(4, int(round(C * s)))
    im = im.resize((w, w), Image.NEAREST)
    big = Image.new('RGBA', (C, C), (0, 0, 0, 0)); big.paste(im, ((C - w) // 2, (C - w) // 2))
    big = big.filter(ImageFilter.GaussianBlur(.6 + 1.6 * depth))
    a = np.array(big).astype(float) / 255.0
    k = .45 + .45 * depth
    a[..., :3] = a[..., :3] * (1 - k) + np.array(deep) / 255.0 * k
    al = a[..., 3] * (.95 - .55 * depth)
    a[..., 3] = np.where(al > .14, np.clip(np.round(al * 4) / 4, .25, 1), 0)
    return a


def ripple(shape, cx, cy, rx, ry, phase, light, alpha=.38):
    """a faint dashed ring (two, staggered) spreading from the body: the water it sits in"""
    C = shape[0]
    yy, xx = np.mgrid[0:C, 0:C]
    out = np.zeros(shape)
    for k, ph in enumerate((phase, (phase + .5) % 1)):
        g = 1 + .45 * ph
        r = np.hypot((xx - cx) / (rx * g), (yy - cy) / (ry * g))
        band = np.abs(r - 1) * min(rx, ry) * g < .7
        ang = np.arctan2(yy - cy, xx - cx)
        dash = (np.sin(ang * (9 + 2 * k) + ph * 6) > -.2)
        m = band & dash
        out[m, :3] = np.array(light) / 255.0
        out[m, 3] = alpha * (1 - ph)
    return out


def over(dst, src):
    a = src[..., 3:]; oa = a + dst[..., 3:] * (1 - a)
    rgb = np.where(oa > 1e-4, (src[..., :3] * a + dst[..., :3] * dst[..., 3:] * (1 - a)) / np.maximum(oa, 1e-4), 0)
    return np.concatenate([rgb, oa], -1)


def mute(a):
    """cyan foam / rings toward the world's muted water whites (no saturated cyan in the anchors)"""
    rgb = a[..., :3]
    mx, mn = rgb.max(-1), rgb.min(-1)
    sat = np.where(mx > 1e-4, (mx - mn) / np.maximum(mx, 1e-4), 0)
    cyan = (rgb[..., 2] >= rgb[..., 0]) & (rgb[..., 1] >= rgb[..., 0]) & (sat > .18) & (mx > .45)
    grey = rgb.mean(-1, keepdims=True)
    t = np.where(cyan, .7, .25)[..., None]
    out = a.copy(); out[..., :3] = rgb * (1 - t) + grey * t
    out[..., :3] = np.clip(out[..., :3] * .94, 0, 1)        # a touch under the source's glare
    return out


def palette_of(frames, n=40):
    px = np.concatenate([f[f[..., 3] > .1][:, :3] for f in frames])
    rng = np.random.default_rng(3)
    if len(px) > 60000: px = px[rng.choice(len(px), 60000, replace=False)]
    im = Image.fromarray((px.reshape(-1, 1, 3) * 255).astype(np.uint8)).quantize(n, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    return np.array(im.getpalette()[:n * 3]).reshape(n, 3) / 255.0


def to_pal(a, pal):
    rgb = a[..., :3]
    d = ((rgb[..., None, :] - pal[None, None]) ** 2).sum(-1)
    out = a.copy(); out[..., :3] = pal[d.argmin(-1)]
    al = a[..., 3]
    out[..., 3] = np.where(al >= .9, 1, np.where(al < .12, 0, np.clip(np.round(al * 4) / 4, .25, 1)))
    out[out[..., 3] == 0, :3] = 0
    return out


def build(sp):
    S = SPECIES[sp]
    src = os.path.join(HERE, 'src', sp)
    start = load(f'{src}/start.png'); C = start.shape[0]
    deep, light = S['deep'], S['light']
    ys, xs = np.nonzero(start[..., 3] > .5)
    cx, cy = (xs.min() + xs.max()) / 2, (ys.min() + ys.max()) / 2
    rx, ry = (xs.max() - xs.min()) / 2 * 1.04 + 2, (ys.max() - ys.min()) / 2 * 1.0 + 2
    frames, kinds = [], []
    # PRE: the shadow fades in
    for i, d in enumerate((1.0, 1.0)):
        f = sunk(start, d, deep); f[..., 3] *= (.35, .65)[i]
        frames.append(f); kinds.append('pre')
    # RISE: the model's surfacing over the sunk keyframe while deep
    for j, r in enumerate(S.get('rise', R8)):
        m = load(f'{src}/rise_{r:02d}.png')
        depth = max(0.0, (12 - r) / 11.8)                       # rise_02 .85 deep .. rise_11 just under, rise_12 the surface
        if depth > 0:
            base = sunk(start, depth, deep)
            lum = m[..., :3].mean(-1)
            foam = (m[..., 3] > .5) & (lum > .6)                 # the model's white water breaking the surface
            top = np.zeros_like(m); top[foam] = m[foam]
            f = over(base, top)
        else:
            f = m
        frames.append(f); kinds.append('rise')
    for r in S['main']: frames.append(load(f'{src}/main_{r:02d}.png')); kinds.append('main')
    for r in S['out']: frames.append(load(f'{src}/out_{r:02d}.png')); kinds.append('out')
    # the water under every frame
    n = len(frames)
    for i in range(n):
        fade = min(1.0, (n - 1 - i) / 4.0 + .25)                # the last ring thins out with the foam: nothing to pop
        rp = ripple(frames[i].shape, cx, cy, rx, ry, (i % 10) / 10.0, light, (.26 if kinds[i] != 'pre' else .2) * fade)
        frames[i] = over(rp, frames[i])
    frames = [mute(f) for f in frames]
    pal = palette_of(frames)
    frames = [to_pal(f, pal) for f in frames]
    # size: the new body area matched to the old surfaced cell's
    ow, on = OLD[sp]
    old = cell(ow, on)
    s_rel = (body_area(old) / max(1.0, body_area(frames[len(frames) // 3]))) ** .5     # old cell px per new px
    union = np.zeros((C, C), bool)
    for f in frames: union |= f[..., 3] > 0
    uy, ux = np.nonzero(union)
    half = max(abs(ux.min() - C / 2), abs(ux.max() + 1 - C / 2), abs(uy.min() - C / 2), abs(uy.max() + 1 - C / 2))
    return dict(frames=frames, C=C, s_rel=s_rel, old_w=old.shape[1], half=half, n=len(frames), kinds=kinds)


def pack(world, items):
    """shelf-pack the trimmed frames; every sprite pivots on its canvas centre"""
    rects = []
    for name, f in items:
        a = f[..., 3] > 0
        if a.any():
            ys, xs = np.nonzero(a); x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
        else:
            x0, x1, y0, y1 = f.shape[1] // 2 - 1, f.shape[1] // 2 + 1, f.shape[0] // 2 - 1, f.shape[0] // 2 + 1
        rects.append((name, f, x0, y0, x1 - x0, y1 - y0))
    W = 1024 if world == 'Frost' else 2048
    x = y = 2; row = 0; place = []
    for name, f, x0, y0, w, h in sorted(rects, key=lambda r: -r[5]):
        if x + w + 2 > W: x = 2; y += row + 2; row = 0
        place.append((name, f, x0, y0, w, h, x, y)); x += w + 2; row = max(row, h)
    H = y + row + 2
    H = 1 << int(H - 1).bit_length()
    sheet = np.zeros((H, W, 4))
    sprites = []
    for name, f, x0, y0, w, h, X, Y in sorted(place, key=lambda p: p[0]):
        sheet[Y:Y + h, X:X + w] = f[y0:y0 + h, x0:x0 + w]
        C = f.shape[0]
        px = (C / 2 - x0) / w; py = (y0 + h - C / 2) / h               # the canvas centre, y up
        px = px if abs(px) > 1e-6 else 1e-5; py = py if abs(py) > 1e-6 else 1e-5   # (an exact 0 reads as "centre")
        sprites.append(dict(n=name, x=int(X), y=int(H - Y - h), w=int(w), h=int(h), px=round(float(px), 5), py=round(float(py), 5)))
    return (sheet * 255).round().astype(np.uint8), sprites, W, H


def main():
    os.makedirs(OUT, exist_ok=True)
    built = {sp: build(sp) for sp in SPECIES}
    for world in ('Tide', 'Frost'):
        items, meta = [], {}
        for sp, S in SPECIES.items():
            if S['world'] != world: continue
            b = built[sp]
            for i, f in enumerate(b['frames']): items.append((f"{S['n']}_{i:02d}", f))
            # the old body's size, but never past the old cell: the union of every frame (spout, foam rings) stays inside
            # the old drawn cell, so the keep-out (claimed round that cell) still covers the widest frame with its margin
            fit = (b['old_w'] / 2) / b['half']                       # old cell px per new px that puts the union on the cell's edge
            s = min(b['s_rel'], fit)
            if world == 'Tide':
                scale = s                                            # screen px (1080 px screen) per art px: the old cell was cut at its drawn px
            else:
                scale = b['C'] * s / FROST_CELL                      # the new canvas' drawn width as a share of the old 128 cell's
            meta[S['n']] = dict(frames=b['n'], ms=S['ms'], canvas=b['C'], scale=round(scale, 4),
                                halfExtent=int(b['half']), oldCell=b['old_w'])
            print(f"{world} {S['n']}: {b['n']} frames, canvas {b['C']}, area match {b['s_rel']:.3f}, fit {fit:.3f}, scale {scale:.4f}, union half {b['half']} px, old cell {b['old_w']}")
        sheet, sprites, W, H = pack(world, items)
        assert not ((sheet[..., 0] > 200) & (sheet[..., 1] < 80) & (sheet[..., 2] > 200) & (sheet[..., 3] > 0)).any(), 'pink texel'
        d = f'{RES}/{world}/Backdrop3'
        Image.fromarray(sheet, 'RGBA').save(f'{d}/sealife.png', optimize=True)
        json.dump(dict(sheetW=W, sheetH=H, sprites=sprites, kinds=meta), open(f'{d}/sealife.json', 'w'), indent=0)
        print(world, 'sheet', W, 'x', H, len(sprites), 'sprites')
    np.save(os.path.join(OUT, 'built.npy'), {sp: dict(frames=b['frames'], kinds=b['kinds']) for sp, b in built.items()}, allow_pickle=True)


if __name__ == '__main__':
    main()
