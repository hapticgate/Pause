"""STITCH-SEAM AUDIT for every world's ground loop (Backdrop3/v<n>/mid.png, 896 x 4096; 2026-12-02, the user: "vet all the maps and fix
the stitching ... the line is visible"). The loops are painted in four overlapping sections and stitched (stitch.py, wild_stitch.py,
stitch_storm.py); a bad join shows as a straight horizontal line, a shade step or features cut along one row. Two measures per row
boundary y (row y-1 | row y, cyclic: y = 0 is the loop's wrap), both against the tile's OWN neighbouring rows so busy art is not flagged:
  LINE   per 128-col window (stride 32): the mean step across the boundary / the mean step across boundaries y-6..y-2 and y+2..y+6;
         the row's score is its worst window (a seam over part of the width still scores);
  SPAN   the share of the 64-col windows where that ratio is > 2 (a stitch line runs across most of the width; a drawn edge -- a roof,
         a quay, a fault -- across a few).
Prints the worst rows per tile and writes a contact sheet of their crops (worst first). Drawn edges (quays, roofs, dykes, faults) score
too: LOOK at the crops; the numbers only rank them.
    python3 seam_audit.py [<out dir>] [World:v ...]"""
import sys, os, numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import uniform_filter1d
HERE = os.path.dirname(os.path.abspath(__file__))
RES = os.path.normpath(HERE + '/../../../Backgrounds/Resources/Worlds') + '/'
WORLDS = ['Frost', 'Verdant', 'Ember', 'Tide', 'Storm', 'Desert']
NB = (-6, -5, -4, -3, -2, 2, 3, 4, 5, 6)

def steps(I): return np.abs(I - np.roll(I, 1, 0)).sum(2)          # steps[y]: |row y - row y-1| per texel (0..765)

def line(I):
    s = steps(I) / 255; sw = uniform_filter1d(s, 128, axis=1, mode='wrap')[:, ::32]
    nb = np.mean([np.roll(sw, k, 0) for k in NB], 0); r = sw / (nb + .02)
    return r.max(1), r.argmax(1) * 32

def span(I, win=64, k=2.0):
    s = steps(I); W = I.shape[1]; n = W // win
    sw = s[:, :n * win].reshape(s.shape[0], n, win).mean(2); nb = np.mean([np.roll(sw, j, 0) for j in NB], 0)
    return (sw > k * nb + 6).mean(1)

def worst(I, n=6, gap=40):
    L, X = line(I); S = span(I); out = []
    for y in np.argsort(-(L + 4 * S)):
        if len(out) >= n: break
        if all(min(abs(y - t), len(L) - abs(y - t)) > gap for t, *_ in out): out.append((int(y), float(L[y]), float(S[y]), int(X[y])))
    return out

def load(w, v): return np.asarray(Image.open(f'{RES}{w}/Backdrop3/v{v}/mid.png').convert('RGB')).astype(np.float32)

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 and ':' not in sys.argv[1] else None
    pick = [a for a in sys.argv[1:] if ':' in a]
    tiles = [(a.split(':')[0], int(a.split(':')[1])) for a in pick] or [(w, v) for w in WORLDS for v in (1, 2, 3, 4)]
    crops = []
    for w, v in tiles:
        I = load(w, v); ws = worst(I)
        print(f'{w} v{v}: ' + '  '.join(f'y{y} line {l:.2f} span {s:.2f}' for y, l, s, _ in ws))
        for y, l, s, x in ws:
            x0 = int(np.clip(x + 64 - 224, 0, 896 - 448)); rows = (y - 50 + np.arange(100)) % 4096
            crops.append((l + 4 * s, f'{w} v{v} y{y} line {l:.2f} span {s:.2f}', I[rows][:, x0:x0 + 448]))
    if out:
        crops.sort(key=lambda c: -c[0]); cols = 3; ch = 114
        S = Image.new('RGB', (cols * 452, ((len(crops) + cols - 1) // cols) * ch), (16, 16, 16)); d = ImageDraw.Draw(S)
        for i, (_, t, c) in enumerate(crops):
            x, y = (i % cols) * 452, (i // cols) * ch
            S.paste(Image.fromarray(c.astype(np.uint8)), (x, y + 14)); d.text((x + 2, y + 1), t, fill=(255, 255, 0))
            d.line([(x, y + 64), (x + 6, y + 64)], fill=(255, 0, 255))
        os.makedirs(out, exist_ok=True); S.save(f'{out}/seam_audit.png'); print('sheet', f'{out}/seam_audit.png')
