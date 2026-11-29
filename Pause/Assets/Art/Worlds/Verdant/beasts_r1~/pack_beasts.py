"""Verdant's LIVE beasts (missing props r1, user-approved 2026-11-28: "approve just animate them to move around"): the herd of each layout's
glade walks and grazes as sprites over the baked ground (VerdantBeasts.cs). Data-driven: a ground swap is a re-run.

  python3 pack_beasts.py [LAYOUT ...]        (default 1 2 4: v3 has no glade)

Inputs beside this script:
  herds.json                   per layout: the glade's walk polygon and avoid discs (pond, huts) in tile texels, the herd (walker names), the story
  anim/<name>_walk/f_00..07    PixelLab walk cycles at 3x the herd drawing's pixels (255 x 255 used)
  ../../../Backgrounds/Resources/Worlds/Verdant/Backdrop3/v<n>/mid.png   the INSTALLED ground (the knee applied): the tone match reads the glade there
Writes Backdrop3/v<n>/beasts.png (one row per walker, 8 frames side by side, a common cell; screen px at the .49 altitude, drawn unscaled) and
beasts.json (cellW / cellH, per walker its feet pivot px / py in the cell, speed texels/s, stride texels per 8-frame cycle; the walk polygon
flattened x0 y0 x1 y1 ...; the avoid discs x y r). Every frame: box back to the drawing's pixels, premultiplied LANCZOS to the herd's drawn
scale (200 px per 256 cell), tone-matched to the glade (lightness pulled to the ground's, chroma 20 % toward it), a soft contact shadow under
the feet (light from the upper left). Pink-free (checked)."""
import sys, os, json, numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
D = os.path.normpath(os.path.join(HERE, '../../../Backgrounds/Resources/Worlds/Verdant/Backdrop3'))
SPEED = {'deer0': 7.0, 'deer1': 7.0}; STRIDE = {'deer0': 9.0, 'deer1': 9.0}      # texels / s and texels per cycle (the rest: tapirs 5 / 8)
HERD_PX = 200 / 256
FRAMES = 8


def load(p): return np.asarray(Image.open(p).convert('RGBA')).astype(float) / 255


def premul_resize(a, w, h):
    pm = a.copy(); pm[..., :3] *= pm[..., 3:4]; out = np.zeros((h, w, 4))
    for c in range(4): out[..., c] = np.asarray(Image.fromarray(pm[..., c].astype(np.float32), 'F').resize((w, h), Image.LANCZOS))
    out = np.clip(out, 0, 1); al = out[..., 3:4]; out[..., :3] = np.where(al > 1e-4, out[..., :3] / np.maximum(al, 1e-4), 0); return out


def frames_screen(name):
    out = []
    for i in range(FRAMES):
        a = load(f'{HERE}/anim/{name}_walk/f_{i:02d}.png')[:255, :255]
        pm = a.reshape(85, 3, 85, 3, 4).copy(); pm[..., :3] *= pm[..., 3:4]; pm = pm.mean((1, 3)); al = pm[..., 3:4]
        r = np.dstack([np.where(al > 1e-4, pm[..., :3] / np.maximum(al, 1e-4), 0), al])
        out.append(premul_resize(r, round(85 * HERD_PX), round(85 * HERD_PX)))
    return out


def glade(T, walk):
    P = np.array(walk); x0, y0 = P.min(0).astype(int); x1, y1 = P.max(0).astype(int)
    ys = np.arange(y0, y1) % T.shape[0]; xs = np.clip(np.arange(x0, x1), 0, T.shape[1] - 1)
    return T[np.ix_(ys, xs)][..., :3].reshape(-1, 3)


def tone(f, ground):
    L = lambda a: a[..., :3] @ np.array([.3, .59, .11])
    m = f[..., 3] > .5; gl = L(ground).mean(); fl = L(f)[m].mean()
    k = float(np.clip(gl * 1.05 / max(fl, 1e-3), .5, 1.0))
    rgb = f[..., :3] * k; lum = L(rgb)[..., None]; gm = ground.mean(0)
    rgb = lum + (rgb - lum) * .8 + (gm - gm.mean()) * .2
    o = f.copy(); o[..., :3] = np.clip(rgb, 0, 1); return o


def shadow(f):
    al = f[..., 3]; h, w = al.shape; ys, xs = np.nonzero(al > .5)
    if not len(ys): return f
    fy = ys.max(); cx = xs.mean(); bw = (xs.max() - xs.min()) * .5
    yy, xx = np.mgrid[0:h, 0:w]
    sh = np.clip(1 - (((xx - cx - 2) / (bw + 1)) ** 2 + ((yy - fy - .5) / 2.6) ** 2), 0, 1) * .42
    out = f.copy(); a = f[..., 3:4]; sa = sh[..., None] * (1 - a)
    col = np.array([.03, .05, .02])
    out[..., :3] = (f[..., :3] * a + col * sa) / np.maximum(a + sa, 1e-4); out[..., 3] = (a + sa)[..., 0]; return out


def is_pink(rgb):   # WorldCue.IsPink with a margin: hue 290-345, saturation > .3, value > .35
    mx = rgb.max(-1); mn = rgb.min(-1); d = np.maximum(mx - mn, 1e-6); r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    return (h > 280) & (h < 350) & (d / np.maximum(mx, 1e-6) > .25) & (mx > .3)


def pack(v, cfg):
    T = load(f'{D}/v{v}/mid.png'); ground = glade(T, cfg['walk'])
    strips = {n: [shadow(tone(f, ground)) for f in frames_screen(n)] for n in cfg['herd']}
    H = max(f.shape[0] for fr in strips.values() for f in fr); W = max(f.shape[1] for fr in strips.values() for f in fr)
    sheet = np.zeros((H * len(strips), W * FRAMES, 4)); walkers = []
    for r, n in enumerate(cfg['herd']):
        fr = strips[n]
        for k, f in enumerate(fr): sheet[r * H:r * H + f.shape[0], k * W:k * W + f.shape[1]] = f
        ys, xs = np.nonzero(fr[0][..., 3] > .5)
        walkers.append(dict(name=n, px=round(float(xs.mean()), 3), py=round(float(ys.max()), 3), speed=SPEED.get(n, 5.0), stride=STRIDE.get(n, 8.0)))
    u8 = (sheet * 255 + .5).astype(np.uint8)
    pink = int((is_pink(u8[..., :3].astype(float) / 255) & (u8[..., 3] > 5)).sum()); assert pink == 0, (v, pink)
    Image.fromarray(u8, 'RGBA').save(f'{D}/v{v}/beasts.png', optimize=True)
    json.dump(dict(cellW=W, cellH=H, frames=FRAMES, walkers=walkers, walk=[float(c) for p in cfg['walk'] for c in p],
                   avoid=[dict(x=float(a[0]), y=float(a[1]), r=float(a[2])) for a in cfg['avoid']]),
              open(f'{D}/v{v}/beasts.json', 'w'), separators=(',', ':'))
    print(f'v{v}: {len(walkers)} walkers ({", ".join(cfg["herd"])}), sheet {u8.shape[1]} x {u8.shape[0]}, cell {W} x {H}')


if __name__ == '__main__':
    herds = json.load(open(f'{HERE}/herds.json'))
    for v in [int(a) for a in sys.argv[1:]] or [int(k) for k in herds]: pack(v, herds[str(v)])
