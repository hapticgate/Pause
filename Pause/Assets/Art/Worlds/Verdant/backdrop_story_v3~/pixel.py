"""Verdant v3 (The Swallowed City): the REGRADE onto the shared Verdant palette (regrade() below) and the GENTLE PIXEL FINISH (2026-11-30, the user: the story loops drifted "paintier" than the game's art; the
style anchors are Port Halvard (Frost v2) and Forge City (Ember v2) -- crisp, gritty, muted pixel art). No repaint: the installed tile as graded
(Backdrop3/v3/mid.png as the alive pass left it) goes through src~/story_sketch/pixel_finish.py with Verdant v3's own settings: muted a little
(value median .30 -> .25, lane chroma .19 -> .14), a LIGHT sharpen and local contrast (.35 / .08: the quick test's 1.0 / .25 threw bright
speckle on every crown), a light dither (.25 of a palette step), two despeckle passes (ties broken toward the texel's own colour: the fixed pixel_finish.py), its own 72-colour palette (palette_px.png beside this
file, k-means over this tile, its own art and the two anchors). Nothing moves: the mask, the keep-outs and the overlays stay valid; the ground
inside every disc stays under VerdantBakedTest's landmark limits (worst disc luminance .081 <= .34, value p90 .51 <= .60; lane value p90 .42 <= .52).
    ANCHORS=port_halvard_mid.png:forge_city_mid.png python3 pixel.py <in mid.png> <out mid.png>"""
import os, sys, shutil, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
os.environ.setdefault('REPO', os.path.normpath(HERE + '/../../../../../..'))
sys.path.insert(0, os.environ.get('PIXEL_FINISH_DIR', os.path.normpath(HERE + '/../../src~/story_sketch')))
import pixel_finish as pf
CFG = dict(med=.22, p90=.43, chroma=.16, cell=1, colors=72, neutrals=(.32, .45, .58, .70, .80), dither=.25, sharpen=.35, local=.08, despeckle=2,
           own=['Verdant/Backdrop3/v1/mid.png', 'Verdant/Backdrop3/v2/mid.png'], share=dict(input=.6, own=.2, anchors=.2))
LOSS = 1.2                 # the finish (the value curve, the quantize) takes ~1/6 of the chroma back off: aimed that much over
SHARED = ['Verdant/Backdrop3/v1/mid.png', 'Verdant/Backdrop3/v2/mid.png']   # the shared Verdant palette: The Highland Edge, Hullhaven (the Swamp Delta)

def _lab(a):
    l = np.where(a > .04045, ((a + .055) / 1.055) ** 2.4, a / 12.92)
    xyz = l @ np.array([[.4124, .3576, .1805], [.2126, .7152, .0722], [.0193, .1192, .9505]]).T / [.9505, 1, 1.089]
    f = np.where(xyz > .008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)

def _rgb(L):
    fy = (L[..., 0] + 16) / 116; f = np.stack([fy + L[..., 1] / 500, fy, fy - L[..., 2] / 200], -1)
    xyz = np.where(f > .206893, f ** 3, (f - 16 / 116) / 7.787) * [.9505, 1, 1.089]
    l = xyz @ np.array([[3.2406, -1.5372, -.4986], [-.9689, 1.8758, .0415], [.0557, -.2040, 1.0570]]).T
    l = np.clip(l, 0, 1); return np.where(l > .0031308, 1.055 * l ** (1 / 2.4) - .055, 12.92 * l)

def regrade(a):
    """onto the shared Verdant palette (2026-11-30 backdrop audit: v3 read as another planet beside The Highland Edge and Hullhaven --
    emerald, its colour cast ~10 Lab units greener, its chroma x1.34): in Lab, a* / b* are scaled about the origin and shifted so the tile's
    mean cast and mean chroma land on the two siblings' (their installed tiles, measured here); lightness is left to the mute step."""
    ref = np.concatenate([_lab(pf.load(pf.RES + r)[::4, ::4]).reshape(-1, 3) for r in SHARED])
    L = _lab(a); mu = L[..., 1:].reshape(-1, 2).mean(0); tgt = ref[:, 1:].mean(0); cref = np.hypot(ref[:, 1], ref[:, 2]).mean() * LOSS
    sub = L[::4, ::4, 1:].reshape(-1, 2); lo, hi = .2, 1.5
    for _ in range(30):                                    # the scale whose result has the siblings' mean chroma
        s = (lo + hi) / 2; c = np.hypot(*(sub * s + (tgt - s * mu)).T).mean(); lo, hi = (s, hi) if c < cref else (lo, s)
    L[..., 1:] = L[..., 1:] * s + (tgt - s * mu)
    print('regrade: cast', mu.round(1), '->', tgt.round(1), 'chroma x%.2f' % s, 'target C %.1f' % cref)
    return _rgb(L)
KEY = 'verdant3'

def main(src, out):
    pf.WORLDS[KEY] = CFG
    os.makedirs(HERE + '/palettes', exist_ok=True)
    if os.path.exists(HERE + '/palette_px.png'): shutil.copyfile(HERE + '/palette_px.png', f'{HERE}/palettes/{KEY}.png')
    pf.HERE = HERE                                   # the palette is this layout's own: palettes/verdant3.png -> palette_px.png
    a = regrade(pf.load(src)); r, pal = pf.finish(KEY, a)
    shutil.move(f'{HERE}/palettes/{KEY}.png', HERE + '/palette_px.png'); os.rmdir(HERE + '/palettes')
    rgb = (r * 255).round().astype(np.uint8)
    Image.fromarray(np.dstack([rgb, np.full(rgb.shape[:2], 255, np.uint8)]), 'RGBA').save(out, optimize=True)
    print('in', pf.stats(a), '\nout', pf.stats(r), '\npalette', len(pal))

if __name__ == '__main__': main(*sys.argv[1:3])
