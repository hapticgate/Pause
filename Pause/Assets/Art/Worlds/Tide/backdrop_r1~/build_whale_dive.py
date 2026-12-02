"""Tide whale dive atlas (user-approved 2026-11-30, tide_whale_dive_6f_v1): Resources/Worlds/Tide/Backdrop3/whales_dive.png + .json.

  python3 build_whale_dive.py     inputs: ./whale_dive/frames/v<variant>_<dive|wake|rise>_<i>.png (256 px cells, whale_dive/tools/build.py)

The whales' own surfaced frames stay in props (whales_<v>_02..13); this sheet holds what TideProps' whale cycle adds round them:
whales_dive_<v>_00..05 (the head tips under, the back arches and rolls down, the flukes rise and slip under into a foam ring),
whales_wake_<v>_00 (the ring fading over the hidden swim) and whales_rise_<v>_00..02 (surfacing head first; the props' cell 02 follows).
Each cell is resized and blended exactly like the props atlas's whales (build_atlas.resize_premul / blend, 190 px drawn on a 1080 px
screen), trimmed to its own opaque box, its pivot the 190 px cell's centre (so every frame sits where the props' whale does).
"""
import os, re, glob, json, numpy as np
from PIL import Image
import build_atlas as B
HERE = os.path.dirname(os.path.abspath(__file__))
SRC = f'{HERE}/whale_dive/frames'
PX = B.KINDS['whales'][0]           # 190
PAD = 2
def main():
    uniq = {}; names = []
    for p in sorted(glob.glob(f'{SRC}/v*_*.png')):
        v, kind, i = re.findall(r'v(\d)_(dive|wake|rise)_(\d+)\.png$', p)[0]
        a = np.asarray(Image.open(p).convert('RGBA')).astype(float) / 255
        f = B.blend(B.resize_premul(a, PX, PX), 'whales')
        ys, xs = np.nonzero(f[..., 3] > 2 / 255)
        x0, x1 = max(0, xs.min() - 1), min(PX, xs.max() + 2); y0, y1 = max(0, ys.min() - 1), min(PX, ys.max() + 2)
        f = f[y0:y1, x0:x1].copy()
        pk = B.is_pink(f[..., :3]) & (f[..., 3] > 0)
        if pk.any(): g = f[..., :3].mean(-1, keepdims=True); f[..., :3] = np.where(pk[..., None], g, f[..., :3])
        pivot = ((PX / 2 - x0) / (x1 - x0), (y1 - PX / 2) / (y1 - y0))
        pivot = tuple(q if abs(q) > 1e-4 else 1e-4 for q in pivot)     # an exact 0 reads as "centre" (BackdropAtlas)
        key = f.tobytes() + repr(pivot).encode(); uniq.setdefault(key, f)
        names.append((f'whales_{kind}_{v}_{int(i):02d}', key, pivot))
    items = sorted(uniq.items(), key=lambda t: -t[1].shape[0])
    def shelf(width):
        x = y = PAD; row = 0; place = []
        for key, f in items:
            h, w = f.shape[:2]
            if x + w + PAD > width: x = PAD; y += row + PAD; row = 0
            place.append((key, x, y)); x += w + PAD; row = max(row, h)
        return place, (y + row + PAD + 5) // 6 * 6
    # the narrowest-area shelf packing over widths in whole ASTC 6x6 blocks (the Tide budget counts every block)
    best = None
    for width in range(300, 1027, 6):
        place, H = shelf(width)
        if best is None or width * H < best[0] * best[1]: best = (width, H, place)
    width, H, place = best
    at = {key: (x, y) for key, x, y in place}; sheet = np.zeros((H, width, 4))
    for key, f in items:
        x, y = at[key]; h, w = f.shape[:2]; sheet[y:y + h, x:x + w] = f
    sprites = []
    for n, key, pv in names:
        x, y = at[key]; h, w = uniq[key].shape[:2]
        sprites.append(dict(n=n, x=x, y=H - y - h, w=w, h=h, px=round(pv[0], 5), py=round(pv[1], 5)))
    q = (sheet * 255 + .5).astype(np.uint8)
    for _ in range(4):
        pk = B.is_pink(q[..., :3].astype(float) / 255) & (q[..., 3] > 0)
        if not pk.any(): break
        g = q[..., :3].astype(float).mean(-1, keepdims=True); q[..., :3] = np.where(pk[..., None], g.astype(np.uint8), q[..., :3])
    Image.fromarray(q, 'RGBA').save(f'{B.D}/whales_dive.png', optimize=True)
    print('guard moved', B.guard(f'{B.D}/whales_dive.png'), 'texels out of the pink margin')
    json.dump(dict(sheetW=width, sheetH=H, sprites=sprites, frameMs=dict(dive=130, wake=130, rise=130)), open(f'{B.D}/whales_dive.json', 'w'), indent=0)
    astc6 = ((width + 5) // 6) * ((H + 5) // 6) * 16
    print(f'whales_dive: {len(sprites)} sprites, {len(uniq)} unique cells, {width} x {H}, ASTC 6x6 {astc6 / 1024:.0f} KB')
if __name__ == '__main__': main()
