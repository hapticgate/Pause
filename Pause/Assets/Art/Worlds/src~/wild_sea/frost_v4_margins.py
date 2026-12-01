"""Frost v4 (The Varr Ice Stream): the SHEAR-MARGIN REPAINT (2026-11-30). The first paint copied the plan's evenly spaced 45-degree
strokes literally (regular chevrons down both edges of the stream and ticks along the tributary). Real shear margins are irregular,
en-echelon crevasse fields of varied length and spacing that fade out at their ends. Only those bands are repainted: the pre-finish loop
with the bands flat magenta, four overlapping sections, Codex paints the bands (anchors + Frost v1/v2 crops as references); merge puts
back ONLY the band pixels (feathered), the loop is refinished with Frost's palette (wild_finish.py refinish) and only the bands' pixels
go into the installed mid, so everything else -- the overlays' ground, the plots, the gun discs -- stays bit for bit.
    python3 frost_v4_margins.py prep <pre-finish loop.png> <workdir>      # in<k>.png (+ mask.png); prompts are written by the caller
    python3 frost_v4_margins.py merge <pre-finish loop.png> <workdir> <out loop.png>
    python3 frost_v4_margins.py take <installed mid.png> <refinished mid.png> <workdir>    # the bands' pixels into the installed mid"""
import sys, os, numpy as np
from PIL import Image, ImageDraw, ImageFilter
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'story_sketch'))
from kit import spline, periodic
W, H, SH = 896, 4096, 1344
STARTS = [3900, 828, 1852, 2876]          # (each section 1344 tall, wrapping; centred on its own quarter)
sc = periodic([0, 600, 1100, 1600, 2100, 2600, 3100, 3600], [440, 420, 470, 500, 470, 430, 450, 470])
trib = spline([(-12, 560), (100, 700), (200, 860), (sc(1100) - 150, 1100)])

def mask():
    m = Image.new('L', (W, H), 0); d = ImageDraw.Draw(m)
    for y in range(H):
        if 1040 < y < 1150 or 1860 < y < 2140: continue
        d.line([(sc(y) - 160, y), (sc(y) - 100, y)], fill=255)
        if not (2730 < y < 3020): d.line([(sc(y) + 100, y), (sc(y) + 145, y)], fill=255)
    # the tributary's west margin (its ticks), a band along its south-west edge
    t = np.array(trib)
    for i in range(len(t) - 1):
        (x0, y0), (x1, y1) = t[i], t[i + 1]
        dx, dy = x1 - x0, y1 - y0; L = max(1e-6, (dx * dx + dy * dy) ** .5); nx, ny = -dy / L, dx / L   # left normal (screen coords)
        if y0 < 540: continue
        poly = [(x0 + nx * 6, y0 + ny * 6), (x1 + nx * 6, y1 + ny * 6), (x1 + nx * 66, y1 + ny * 66), (x0 + nx * 66, y0 + ny * 66)]
        d.polygon(poly, fill=255)
    return np.asarray(m) > 0

def prep(src, wd):
    a = np.asarray(Image.open(src).convert('RGB')).copy(); mk = mask()
    Image.fromarray((mk * 255).astype(np.uint8)).save(wd + '/mask.png')
    for k, y0 in enumerate(STARTS):
        rows = np.arange(y0, y0 + SH) % H
        c = a[rows].copy(); c[mk[rows]] = (255, 0, 255)
        Image.fromarray(c).resize((1024, 1536), Image.NEAREST).save(f'{wd}/in{k}.png')

def weight():
    """1 inside the bands, a soft ramp ~8 texels out of them (the painter's pixels just outside a band are its own continuation)"""
    from scipy import ndimage as nd
    m = mask()
    return np.clip(nd.gaussian_filter(nd.binary_dilation(m, iterations=4).astype(float), 3.) * 1.5, 0, 1) * 0 + np.maximum(
        m.astype(float), np.clip(nd.gaussian_filter(nd.binary_dilation(m, iterations=4).astype(float), 3.) * 1.5, 0, 1))

def tone(a, new, m):
    """the repainted bands toned to the ice round them: per side and per 64-row block, the band's mean luminance and spread moved to the
    painting's own ring just outside the band (2..14 texels out), so no band reads as a lighter or darker strip"""
    from scipy import ndimage as nd
    ring = nd.binary_dilation(m, iterations=14) & ~nd.binary_dilation(m, iterations=2)
    lum = lambda x: x @ [.2126, .7152, .0722]
    la, ln = lum(a), lum(new)
    xs = np.arange(W)[None, :]
    side = xs < np.array([sc(y) for y in range(H)])[:, None]
    out = new.copy()
    for y0 in range(0, H, 64):
        sl = slice(max(0, y0 - 32), min(H, y0 + 96))
        for sd in (True, False):
            bm = m[sl] & (side[sl] == sd); rm = ring[sl] & (side[sl] == sd)
            if bm.sum() < 50 or rm.sum() < 50: continue
            mu_t, sd_t = la[sl][rm].mean(), la[sl][rm].std(); mu_b, sd_b = ln[sl][bm].mean(), ln[sl][bm].std()
            k = min(1., sd_t * 1.15 / max(sd_b, 1e-3))
            blk = out[y0:y0 + 64]; bb = (m[y0:y0 + 64] & (side[y0:y0 + 64] == sd))
            L = ln[y0:y0 + 64][bb][:, None]
            nl = mu_t + (L - mu_b) * k
            blk[bb] = np.clip(blk[bb] * (nl / np.maximum(L, 1e-3)), 0, 255)
    return out

def fade_ends(new, m, L=70):
    """where a band stops (the confluence, the icefall, the dead lobe), its crevasses die out over its last ~70 rows: their contrast is
    eased to the band's smooth local tone, so the field fades into intact ice instead of ending on a straight line"""
    from scipy import ndimage as nd
    d = np.zeros(m.shape)
    for c in range(W):                          # rows from the nearest end of this column's run of band (the loop wraps)
        col = m[:, c]
        if not col.any(): continue
        if col.all(): d[:, c] = L; continue
        up = nd.distance_transform_edt(np.concatenate([col, col, col]))[H:2 * H]
        d[:, c] = up
    f = np.clip(d / L, 0, 1) ** .8
    smooth = np.stack([nd.gaussian_filter(new[..., i], 6) for i in range(3)], -1)
    o = smooth + (new - smooth) * np.maximum(f, .12)[..., None]
    return np.where(m[..., None], o, new)

def merge(src, wd, out):
    """each band row is taken from the section where it sits furthest from that section's top and bottom edge, toned to the ice round
    it, and blended in with a soft ramp"""
    a = np.asarray(Image.open(src).convert('RGB')).astype(float); m = mask(); w = weight()
    # each row: the two sections that hold it, cross-faded over ~24 rows where the better one (furthest from its own edge) changes
    rows = [[] for _ in range(H)]
    for k, y0 in enumerate(STARTS):
        b = np.asarray(Image.open(f'{wd}/out{k}.png').convert('RGB').resize((W, SH), Image.LANCZOS)).astype(float)
        for i in range(SH): rows[(y0 + i) % H].append((min(i, SH - 1 - i), b[i]))
    new = a.copy()
    for r in range(H):
        c = sorted(rows[r], key=lambda t: -t[0])
        if len(c) == 1: new[r] = c[0][1]; continue
        al = np.clip((c[0][0] - c[1][0]) / 24 + .5, 0, 1); new[r] = c[0][1] * al + c[1][1] * (1 - al)
    new = tone(a, new, m)
    new = fade_ends(new, m)
    o = a * (1 - w[..., None]) + new * w[..., None]
    Image.fromarray(np.clip(o, 0, 255).round().astype(np.uint8)).save(out)

def take(mid, refin, wd):
    from scipy import ndimage as nd
    a = np.asarray(Image.open(mid).convert('RGB')); b = np.asarray(Image.open(refin).convert('RGB'))
    t = weight() > 0
    o = a.copy(); o[t] = b[t]; Image.fromarray(o).save(mid)
    print('took', int(t.sum()), 'texels of the repainted bands into', mid)

if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'prep': prep(*sys.argv[2:4])
    elif cmd == 'merge': merge(*sys.argv[2:5])
    elif cmd == 'take': take(*sys.argv[2:5])
