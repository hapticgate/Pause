"""Storm's PIXEL FINISH (the alive pass 2026-11-30): the stitched repaint (stitch_storm.py) through story_sketch/pixel_finish.py with ONE
shared Storm palette for all four layouts (user rule 2026-11-30: "we do want the backdrops from the same worlds to look like they are from
the same planet": one cloud palette, one material, one light, one texture scale; v3 The Night Side is the same palette graded darker).
  * the palette (story_sketch/palettes/storm.png) is built ONCE from the finished v1 repaint (the material reference) and the two anchors,
    plus a pinned VIOLET-WHITE ramp for the lightning glow (blue-violet, hue ~245 - 255: well outside WorldCue.IsPink's 280 - 356) and a
    cool grey ramp for the brightest tops; every layout is quantized to it;
  * value targets are the tile AS STORED (the game draws Storm v1..v4 through BackdropGrade's darkening curve, VariantBrightness .6, so a
    stored median of .20 is drawn near .13): v1 / v2 / v4 one lane, v3 the same palette lower;
  * the six painted sites are pasted back over the finish from the original tile (sites.py masks): they keep their own pixels exactly;
  * a final guard eases any texel that would read pink to the blue-violet side (hue and value kept, saturation under the cue).
    python3 finish_storm.py <v> <loop.png> <out mid.png>       (ANCHORS=port_halvard.png:forge_city.png required)"""
import os, sys, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.normpath(HERE + '/../../src~/story_sketch'))
if not os.environ.get('ANCHORS'): sys.exit('finish_storm: set ANCHORS=<port_halvard mid>:<forge_city mid> (the two approved anchors)')
import pixel_finish as pf
import sites

BASE = dict(med=.20, p90=.38, chroma=.115, cell=1, colors=72, neutrals=(.30, .42, .54, .64, .72), dither=.4, sharpen=.8, local=.2, despeckle=0,
            own=[], share=dict(input=1., own=0., anchors=0.))   # (Storm's colours from Storm alone: the anchors give the hand, not the hues)
LANE = {1: (.25, .52), 2: (.26, .53), 3: (.17, .38), 4: (.25, .52)}          # (median, p90) stored: drawn (.6) about the anchors' .15 / .29
VIOLET = [(v * .58, v * .61, v) for v in (.40, .52, .64, .76)] + [(v * .68, v * .69, v) for v in (.60, .72, .84)] + [(v * .80, v * .80, v) for v in (.80, .90)]
pf.WORLDS['storm'] = BASE
# nearest colour: blue weighted like green (pixel_finish's luminance weights make blue differences cheap, so the slate snapped to grey)
pf.W8 = np.array([.50, .62, .60], np.float32)

def is_pink(rgb):
    mx = rgb.max(-1); mn = rgb.min(-1); d = mx - mn + 1e-9; r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    s = d / np.maximum(mx, 1e-9)
    return (h >= 280) & (h <= 356) & (s > .23) & (mx > .28)

def guard(rgb):
    """a pink-reading texel: red pulled down to the green (blue-violet / blue, value kept)"""
    m = is_pink(rgb)
    out = rgb.copy()
    out[..., 0] = np.where(m, np.minimum(rgb[..., 0], rgb[..., 1] + (rgb[..., 2] - rgb[..., 1]) * .25), rgb[..., 0])
    return out, int(m.sum())

def shared_palette(seed_input):
    p = f'{pf.HERE}/palettes/storm.png'
    if os.path.exists(p): return np.asarray(Image.open(p).convert('RGB')).reshape(-1, 3).astype(np.float32) / 255
    if os.environ.get('STORM_V') != '1': sys.exit('finish_storm: the shared palette is built from v1 (the material reference): finish v1 first')
    pal = pf.palette('storm', seed_input, BASE)
    pal = np.concatenate([pal, np.array(VIOLET, np.float32)])
    pal = np.round(pal[np.argsort(pal.max(1))] * 255) / 255
    keep = ~is_pink(pal[None])[0]
    pal = pal[keep]
    Image.fromarray((pal.reshape(1, -1, 3) * 255).round().astype(np.uint8)).save(p)
    return pal

def violet(a):
    """how much a texel is the lightning's violet-blue glow (blue well over green, red near green, lit): 0..1 (the deck's slate has blue
    only a little over green)"""
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    return np.clip((b - g - .12) * 8, 0, 1) * np.clip((r - g + .08) * 12, 0, 1) * np.clip(a.max(-1) * 3 - .6, 0, 1)

def mute_keep_violet(a, med, p90, chroma):
    """pixel_finish's mute, but the lightning's violet keeps most of its colour (the deck goes grey, the glow stays violet)"""
    m = pf.mute(a, med, p90, chroma)
    k = gaussian_filter(violet(a), 1.0)[..., None]
    lum = (m * [.2126, .7152, .0722]).sum(-1, keepdims=True)
    rich = np.clip(lum + (m - lum) * 2.2, 0, 1)
    return m * (1 - k) + rich * k

def quantize_keep_violet(s, a, pal):
    """the deck to the shared palette; the lightning's violet texels (of the painting) to the palette's violet ramp only, so the glow
    stays violet instead of snapping to the nearest grey"""
    r = pf.quantize(s, pal, BASE['dither'], BASE['despeckle'])
    vio = violet(a) > .35
    if vio.any():
        vp = pal[violet(pal[None])[0] > .2]
        if len(vp):
            idx = pf.nearest(s[vio].reshape(-1, 3), vp)
            r[vio] = vp[idx]
    return r

def run(v, src, out):
    os.environ['STORM_V'] = str(v)
    pf.check_anchors()
    a = pf.load(src)
    med, p90 = LANE[v]
    m = mute_keep_violet(a, med, p90, BASE['chroma'])
    s = pf.sharpen(m, BASE['sharpen'], BASE['local'])
    pal = shared_palette(m)
    r = quantize_keep_violet(s, a, pal)
    orig = sites.tile(v).astype(np.float32)
    pm = gaussian_filter(sites.mask(v).astype(np.float32), .7, mode='wrap')[..., None]
    r = orig * pm + r * (1 - pm)
    r, pinks = guard(r)
    r[-1] = r[0]      # (the wrap row: the per-row dither left top and bottom apart; the last row repeats the first, WorldBackdropTest's seam)
    Image.fromarray((np.clip(r, 0, 1) * 255).round().astype(np.uint8)).save(out)
    print(f'v{v}: in', pf.stats(a), '\n    out', pf.stats(r), f'\n    palette {len(pal)} (shared), {pinks} texels guarded off pink')

if __name__ == '__main__': run(int(sys.argv[1]), sys.argv[2], sys.argv[3])
