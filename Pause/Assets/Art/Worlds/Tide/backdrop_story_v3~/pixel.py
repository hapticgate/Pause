"""Tide v3 (The Drowned Harbour City): the GENTLE PIXEL FINISH after the style repaint (repaint.py; 2026-11-30, the user: the loops drifted
"paintier" than the game's art; anchors Port Halvard (Frost v2) and Forge City (Ember v2)). src~/story_sketch/pixel_finish.py's steps with
Tide's own settings, GENTLER ON THE WATER: the quick test (sharpen 1.0, local contrast .25 everywhere, a pale neutral ramp to .88) threw white
speckle along every wave and foam edge, so here the sharpen and the local contrast are light (.3 / .06) and scaled down again over water (the plan's water classes: sea, channel,
bay -- `WATER_GAIN` .2 of the land's), the pinned neutral ramp stops at .54 (no near-white palette entry for a foam edge to snap to), 112
k-means colours + 8 warm (the lit windows), a light dither (.15) and three despeckle passes. The stitched loop goes in straight after the buoy
stamp-out (the mute step grades it: finish.grade not needed); nothing moves: the mask and the keep-outs stay valid (the overlays are re-anchored by alive.py).
    ANCHORS=port_halvard_mid.png:forge_city_mid.png python3 pixel.py <in stitched loop.png> <out mid.png>"""
import os, sys, shutil, numpy as np
from PIL import Image
from scipy import ndimage as nd
HERE = os.path.dirname(os.path.abspath(__file__))
os.environ.setdefault('REPO', os.path.normpath(HERE + '/../../../../../..'))
sys.path.insert(0, os.environ.get('PIXEL_FINISH_DIR', os.path.normpath(HERE + '/../../src~/story_sketch')))
import pixel_finish as pf
CFG = dict(med=.16, p90=.34, chroma=.11, cell=1, colors=112, hot=8, neutrals=(.30, .42, .54), dither=.15, sharpen=.3, local=.06, despeckle=3,
           own=[], share=dict(input=.8, own=0, anchors=.2))
WATER_GAIN = .2            # the sharpen and local contrast over water, x the land's
KEY = 'tide3'

def water_mask():
    a = np.asarray(Image.open(HERE + '/class.png').convert('RGB')).astype(int)
    w = np.zeros(a.shape[:2], bool)
    for c in ((0, 0, 255), (0, 0, 128), (0, 128, 255)): w |= (a == c).all(-1)
    return nd.gaussian_filter(w.astype(np.float32), 3, mode='wrap')[..., None]

def main(src, out):
    if hasattr(pf, "check_anchors"): pf.check_anchors()
    pf.WORLDS[KEY] = CFG
    os.makedirs(HERE + '/palettes', exist_ok=True)
    if os.path.exists(HERE + '/palette_px.png'): shutil.copyfile(HERE + '/palette_px.png', f'{HERE}/palettes/{KEY}.png')
    pf.HERE = HERE
    a = pf.load(src)
    m = pf.mute(a, CFG['med'], CFG['p90'], CFG['chroma'])
    land = pf.sharpen(m, CFG['sharpen'], CFG['local']); sea = pf.sharpen(m, CFG['sharpen'] * WATER_GAIN, CFG['local'] * WATER_GAIN)
    wm = water_mask(); s = land * (1 - wm) + sea * wm
    pal = pf.palette(KEY, m, CFG)
    r = pf.quantize(pf.snap(s, CFG['cell']), pal, CFG['dither'], CFG['despeckle'])
    shutil.move(f'{HERE}/palettes/{KEY}.png', HERE + '/palette_px.png'); os.rmdir(HERE + '/palettes')
    rgb = (r * 255).round().astype(np.uint8)
    Image.fromarray(np.dstack([rgb, np.full(rgb.shape[:2], 255, np.uint8)]), 'RGBA').save(out, optimize=True)
    print('in', pf.stats(a), '\nout', pf.stats(r), '\npalette', len(pal))

if __name__ == '__main__': main(*sys.argv[1:3])
