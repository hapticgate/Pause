"""SEAM PASS 3 (2026-12-02): the repairs as applied (run from a scratch dir holding orig/<World><v>/ snapshots, cx.py from pass 1 and the
Codex window codex/Verdant1_2150). Join rows come from each tile's real paint scheme (the canopy repaint for Verdant v1/v2/v4: 0/1024/2048/3072
+-160). Desert sky = install.py's derivation with the wrap padded on BOTH axes (sky_desert.derive, inlined below)."""
import sys, os, json, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cx
sys.path.insert(0,'/Users/sina/Developer/Pause/.claude/ws-stitch-vet3/Pause/Assets/Art/Worlds/src~/story_sketch')
import pixel_finish as pf, seam_sidewrap as SW
R = cx.R; DRY = '--dry' in sys.argv
def derive(mid):
    fin = np.asarray(Image.open(mid).convert('RGB')).astype(float)
    pad = np.concatenate([fin[-64:], fin, fin[:64]], 0); pad = np.concatenate([pad[:, -56:], pad, pad[:, :56]], 1)   # 56 cols -> 64 at 8/7
    sky = Image.fromarray((pad * .8).round().astype(np.uint8)).resize((1024 + 128, 2048 + 64), Image.LANCZOS).crop((64, 32, 1024 + 64, 2048 + 32))
    return sky.convert('RGBA')
def out(w, v, layer): return f'work/out_{w}{v}_{layer}.png' if DRY else f'{R}{w}/Backdrop3/v{v}/{layer}.png'
def save(img, w, v, layer): img.save(out(w, v, layer), optimize=True); print('wrote', w, v, layer)
def rgba_like(rgb, im):
    return Image.fromarray(np.dstack([rgb, np.asarray(im)[..., 3]]), 'RGBA') if im.mode == 'RGBA' else Image.fromarray(rgb, im.mode)
def rederive(w, v, old, new, layers):
    """far / sky = the ground at half size (x a gain): only the rows over changed texels re-derived (as fix_all.py, pass 1)"""
    ch = np.abs(new.astype(np.float32) - old).sum(-1) > 0; rows_ch = np.unique(np.nonzero(ch)[0] // 2)
    for L in layers:
        F = Image.open(f'orig/{w}{v}/{L}.png'); Fa = np.asarray(F).copy()
        o = np.asarray(Image.fromarray(old.astype(np.uint8)).resize((F.width, F.height), Image.LANCZOS)).astype(np.float32)
        k = (o * Fa[..., :3]).sum() / (o * o).sum()
        n = np.asarray(Image.fromarray(new).resize((F.width, F.height), Image.LANCZOS)).astype(np.float32)
        rr = np.unique(np.clip(np.concatenate([rows_ch + d for d in (-1, 0, 1)]), 0, F.height - 1))
        Fa[rr, :, :3] = np.clip(np.rint(n[rr] * k), 0, 255).astype(np.uint8)
        save(Image.fromarray(Fa, F.mode), w, v, L); print('  re-derived', L, len(rr), 'rows, gain %.3f' % k)
def protect(I, O, discs, pad=4):
    yy, xx = np.mgrid[:I.shape[0], :I.shape[1]]
    for (x, y, r) in discs:
        m = (xx - x) ** 2 + (yy - y) ** 2 <= (r + pad) ** 2; I[m] = O[m]
    return I

# ---- Verdant v1: the canopy repaint's s1/s2 join (row ~2207): Codex repaint of rows 2150-2265, cols 0-720 --------------------------
im = Image.open('orig/Verdant1/mid.png'); O = np.asarray(im.convert('RGB')).astype(np.float32)
I = cx.merge('codex/Verdant1_2150', O.copy()); new = np.clip(np.rint(I), 0, 255).astype(np.uint8)
save(rgba_like(new, im), 'Verdant', 1, 'mid'); rederive('Verdant', 1, O, new, ['sky'])

# ---- Tide v2: a 2-row dark line across the whole width (rows 3994-3995, the s2/s3 join's inner edge): per-column gain to the rows
#      either side (low-frequency, sigma 12 cols), snapped to the tile's own colours ------------------------------------------------
from scipy.ndimage import gaussian_filter1d as g1
im = Image.open('orig/Tide2/mid.png'); O = np.asarray(im.convert('RGB')).astype(np.float32); L = O @ np.array([.3, .59, .11], np.float32)
I = O.copy(); ref = (g1(L[3990:3994].mean(0), 12, mode='wrap') + g1(L[3996:4000].mean(0), 12, mode='wrap')) / 2; pal = cx.tile_palette(O)
for y in (3994, 3995):
    k = ref / np.maximum(g1(L[y], 12, mode='wrap'), 1); row = np.clip(O[y] * k[:, None], 0, 255) / 255
    I[y] = pal[pf.nearest(row.astype(np.float32), pal)] * 255
save(rgba_like(np.clip(np.rint(I), 0, 255).astype(np.uint8), im), 'Tide', 2, 'mid')

# ---- Desert v1-v4 sky (also the visible `far` layer: DesertBackdropTest's lane contrast reads it): the re-derivation with the wrap
#      round it blended in over the 64 columns at each side edge only (ramp 1 at the edge -> 0 at 64); the centre stays bit for bit -----
for v in range(1, 5):
    old = np.asarray(Image.open(f'orig/Desert{v}/sky.png')).astype(float); new = np.asarray(derive(f'orig/Desert{v}/mid.png')).astype(float)
    x = np.arange(old.shape[1]); w = np.clip(1 - np.minimum(x, old.shape[1] - 1 - x) / 64, 0, 1)[None, :, None]
    o = np.rint(old * (1 - w) + new * w).astype(np.uint8); o[..., 3] = 255
    save(Image.fromarray(o, 'RGBA'), 'Desert', v, 'sky')

# ---- Ember v2 sky (its own old art, under the opaque loop): the side wrap re-laid by seam_sidewrap (tone ramp + strip re-lay) -------
im = Image.open('orig/Ember2/sky.png'); O = np.asarray(im.convert('RGB')).astype(np.float32); P = np.zeros(O.shape[:2], bool)
I, _ = SW.apply(O, P, R=96); I, _ = SW.fix(I, P, h=16, o=6, ex=24, log=lambda *a: None)
save(rgba_like(np.clip(np.rint(I), 0, 255).astype(np.uint8), im), 'Ember', 2, 'sky')

# ---- Verdant v1 sky: install.half(mid) re-derived whole from the repaired mid, with the wrap round it both ways (the old one predates
#      pass 2's side-wrap repair of the mid: its own side join stepped in .34 of the height)
p = out('Verdant', 1, 'mid'); M = np.asarray(Image.open(p).convert('RGB'))
pad = np.concatenate([M[-64:], M, M[:64]], 0); pad = np.concatenate([pad[:, -64:], pad, pad[:, :64]], 1)
save(Image.fromarray(pad).resize((448 + 64, 2048 + 64), Image.LANCZOS).crop((32, 32, 448 + 32, 2048 + 32)).convert('RGBA'), 'Verdant', 1, 'sky')

# ---- Verdant v4: a 3-row light line across the whole width at the canopy repaint's s3 end (rows 3232-3234; the thin-line measure
#      found it: 1.00 of the width): the same per-column gain to the rows either side, snapped to the tile's colours ---------------------
im = Image.open('orig/Verdant4/mid.png'); O = np.asarray(im.convert('RGB')).astype(np.float32); L = O @ np.array([.3, .59, .11], np.float32)
I = O.copy(); ref = (g1(L[3228:3232].mean(0), 12, mode='wrap') + g1(L[3235:3239].mean(0), 12, mode='wrap')) / 2; pal = cx.tile_palette(O)
for y in (3232, 3233, 3234):
    k = ref / np.maximum(g1(L[y], 12, mode='wrap'), 1); row = np.clip(O[y] * k[:, None], 0, 255) / 255
    I[y] = pal[pf.nearest(row.astype(np.float32), pal)] * 255
new = np.clip(np.rint(I), 0, 255).astype(np.uint8); save(rgba_like(new, im), 'Verdant', 4, 'mid')
if os.path.exists('orig/Verdant4/sky.png'): rederive('Verdant', 4, O, new, ['sky'])
