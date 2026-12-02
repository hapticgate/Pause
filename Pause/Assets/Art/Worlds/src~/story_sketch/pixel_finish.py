"""The PIXEL FINISH every story-loop ground gets after grading (2026-11-30, the user: the new backdrops drifted "more paintier" than the game's
art; anchors: Frost v2 Port Halvard and Ember v2 Forge City -- crisp, gritty, muted, high-detail pixel art with hard edges). Reusable per world:
    python3 pixel_finish.py <world> <in.png> <out.png> [--cell 1|2] [--colors N] [--palette-only]
  1. MUTE: the value scaled onto the world's target (median / p90 of the HSV value, a power curve through both) and the chroma pulled toward
     the luminance to the target mean chroma (the anchors sit at .07 - .08; a world keeps a little more where its story needs colour);
  2. SHARPEN: an unsharp mask (radius 1 texel) so the painter's soft cluster edges become hard, and a local-contrast boost (radius 4)
     for the anchors' grit;
  3. SNAP: to the art-pixel grid -- `cell` texels (1 = the tile texel itself, 1.18 phone px at GroundZoom .49; 2 = clusters of 2 x 2
     texels): each cell takes its median colour, drawn as a hard block;
  4. QUANTIZE: to the world's LIMITED PALETTE (palettes/<world>.png, built once by k-means from the world's own approved art and the two
     anchors, all muted the same way, and kept: the same palette for every layout of the world), with a 4 x 4 ordered (Bayer) dither of
     a fraction of one palette step, so a soft gradient becomes stepped bands broken by a fixed pixel pattern instead of an airbrushed ramp;
  5. DESPECKLE: a lone texel (no neighbour of its colour) takes its neighbours' colour, so every mark is a cluster, as in the anchors.
The result is RGB, the tile's size; nothing moves (keep-outs, masks and overlays stay valid). Deterministic: no random anywhere (k-means is
seeded and its sample is a fixed stride)."""
import sys, os, json, numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage as nd
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.environ.get('REPO', '/Users/sina/Developer/Pause')
RES = REPO + '/Pause/Assets/Art/Backgrounds/Resources/Worlds/'
ANCHORS = os.environ['ANCHORS'].split(':') if os.environ.get('ANCHORS') else [RES + 'Frost/Backdrop3/v2/mid.png', RES + 'Ember/Backdrop3/v2/mid.png']   # (absolute; ANCHORS=a:b overrides)
# The OLD Ember v2 tile (the circuit-board lava grid, before Forge City was painted) still sits at Ember/Backdrop3/v2/mid.png on bases that
# predate the Forge City art: it must never be sampled as the style anchor. Known by its file md5 and by the md5 of its decoded RGB pixels
# (a re-encoded copy keeps the pixels). Every anchor is checked before anything runs.
OLD_FORGE = {'f267b953348ae825b41a1543716ee225', '3a477190dcf022a39af9a4e2298b26ef'}
def check_anchors():
    import hashlib
    for o in ANCHORS:
        if not os.path.exists(o): sys.exit(f'pixel_finish: anchor missing: {o} (set ANCHORS=port_halvard.png:forge_city.png)')
        f = hashlib.md5(open(o, 'rb').read()).hexdigest()
        px = hashlib.md5(np.ascontiguousarray(np.asarray(Image.open(o).convert('RGB'))).tobytes()).hexdigest()
        if f in OLD_FORGE or px in OLD_FORGE:
            sys.exit(f'pixel_finish: {o} is the OLD circuit-board Ember tile, not Forge City: refusing (set ANCHORS to the painted Forge City mid.png)')
# per world: the value targets (HSV value median / p90 of the tile as stored), the mean chroma, the art-pixel cell, the palette size,
# the dither strength (x one palette step), the sharpen amount, the world's own approved art the palette is sampled from, and the
# share of each source in the palette sample
WORLDS = {
    'verdant': dict(med=.23, p90=.42, chroma=.12, cell=1, colors=72, neutrals=(.32, .45, .58, .70, .80, .88), dither=.45, sharpen=1.0, local=.25, despeckle=2,
                    own=['Verdant/Backdrop3/v3/mid.png'], share=dict(input=.55, own=.25, anchors=.20)),
    # Ember: value and chroma of the anchor Forge City itself (the v2 story loop as graded: lane median .16, chroma .09); `hot` extra
    # colours taken from the molten pixels alone (lava is a few per cent of the texels, so a plain k-means keeps too few of its oranges
    # and yellows and the river turns to brown bands)
    'ember': dict(med=.15, p90=.30, chroma=.09, cell=1, colors=96, hot=12, neutrals=(), warm=(.18, .26, .34, .42, .50, .58, .66, .74), dither=.3,
                  sharpen=.6, local=.15, despeckle=1,
                  own=['Ember/Backdrop3/v2/mid.png'], share=dict(input=.55, own=.45, anchors=0.)),   # (Ember's palette from Ember alone: Frost's blues have no place here)
    # Desert v2 "The Gorge of Ammar": the red-rock canyon keeps more colour than the anchors (its story is the red sandstone), its value on the
    # Desert day sets' lane; palette from the repainted loop, Desert's approved red-rock range (the approved Ammar painting, v3's sands) and the anchors
    'desert': dict(med=.54, p90=.66, chroma=.21, cell=1, colors=64, neutrals=(.40, .55, .68, .80), dither=.4, sharpen=.55, local=.08, despeckle=2,
                   own=['Desert/Backdrop3/v2/mid.png', 'Desert/Backdrop3/v3/mid.png'], share=dict(input=.55, own=.35, anchors=.10)),
}
# a layout whose season or ground differs from the world's first finished one keeps its own palette (palettes/<key>.png), the same settings:
# verdant = The Highland Edge (v1, autumn: rust, ochre, slate water); verdant2 = Hullhaven, the Landing Delta (v2, the swamp's greens and tea water)
WORLDS['verdant2'] = dict(WORLDS['verdant'])

def load(p): return np.asarray(Image.open(p).convert('RGB')).astype(np.float32) / 255

def mute(a, med, p90, chroma):
    v = a.max(-1); m0, q0 = np.median(v), np.percentile(v, 90)
    g = np.log(p90 / med) / np.log(max(q0, 1e-3) / max(m0, 1e-3)); k = med / m0 ** g            # v' = k v^g through both targets
    nv = np.clip(k * np.power(np.clip(v, 1e-4, 1), g), 0, 1)
    a = a * (nv / np.maximum(v, 1e-4))[..., None]
    lum = (a * [.2126, .7152, .0722]).sum(-1, keepdims=True)
    c0 = (a.max(-1) - a.min(-1)).mean(); s = min(1., chroma / max(c0, 1e-4))
    return np.clip(lum + (a - lum) * s, 0, 1)

def sharpen(a, amount, local=0.):
    b = nd.gaussian_filter(a, (1, 1, 0), mode='wrap')
    a = a + (a - b) * amount                                                   # hard cluster edges
    if local:                                                                  # the anchors' grit: local contrast at a few texels
        c = nd.gaussian_filter(a, (4, 4, 0), mode='wrap'); a = a + (a - c) * local
    return np.clip(a, 0, 1)

def snap(a, cell):
    if cell <= 1: return a
    H, W = a.shape[:2]; h, w = H // cell, W // cell
    blk = a[:h * cell, :w * cell].reshape(h, cell, w, cell, 3)
    med = np.median(blk.reshape(h, cell, w, cell, 3).transpose(0, 2, 1, 3, 4).reshape(h, w, cell * cell, 3), axis=2)
    return np.repeat(np.repeat(med, cell, 0), cell, 1)

def kmeans(x, k, iters=18):
    rng = np.random.default_rng(1)
    c = x[rng.choice(len(x), k, replace=False)]
    for _ in range(iters):
        lab = nearest(x, c)
        for j in range(k):
            m = lab == j
            if m.any(): c[j] = x[m].mean(0)
    return c

W8 = np.array([.30, .59, .11], np.float32) ** .5            # perceptual-ish channel weights for the nearest colour
def nearest(x, pal, chunk=1 << 18):
    out = np.empty(len(x), np.int32); P = pal * W8
    for i in range(0, len(x), chunk):
        d = ((x[i:i + chunk, None, :] * W8 - P[None]) ** 2).sum(-1); out[i:i + chunk] = d.argmin(1)
    return out

def palette(world, inp, cfg=None):
    """the world's palette: built once (palettes/<world>.png), then reused for every layout of the world"""
    cfg = cfg or WORLDS[world]; p = f'{HERE}/palettes/{world}.png'
    if os.path.exists(p): return np.asarray(Image.open(p).convert('RGB')).reshape(-1, 3).astype(np.float32) / 255
    def sample(a, n):
        f = a.reshape(-1, 3); step = max(1, len(f) // n); return f[::step][:n]
    N = 120000; srcs = [(sample(inp, int(N * cfg['share']['input'])))]
    for o in cfg['own']: srcs.append(sample(mute(load(RES + o), cfg['med'], cfg['p90'], cfg['chroma']), int(N * cfg['share']['own'] / len(cfg['own']))))
    for o in ANCHORS:
        if os.path.exists(o) and cfg['share']['anchors'] > 0: srcs.append(sample(load(o), int(N * cfg['share']['anchors'] / len(ANCHORS))))
    pal = kmeans(np.concatenate(srcs), cfg['colors'])
    if cfg.get('hot'):                                                        # the molten ramp, from the hot pixels of the input and own art
        x = np.concatenate(srcs); hot = x[(x.max(1) > .45) & (x[:, 0] > x[:, 1] * 1.15) & (x[:, 1] >= x[:, 2])]
        if len(hot) > cfg['hot'] * 20: pal = np.concatenate([pal, kmeans(hot, cfg['hot'])])
    # k-means drops rare light neutrals (foam, spray, smoke, pale stone), which then snap to the nearest olive: pin a cool-grey ramp
    ramp = np.array([[v * .96, v, v * 1.02] for v in cfg.get('neutrals', ())], np.float32).clip(0, 1)
    if len(ramp): pal = np.concatenate([pal, ramp])
    # ... and a WARM stone ramp (Ember's pale rock, rims, roofs and smoke: without it they snap to the lava's yellows)
    warm = np.array([[v, v * .9, v * .8] for v in cfg.get('warm', ())], np.float32).clip(0, 1)
    if len(warm): pal = np.concatenate([pal, warm])
    pal = pal[np.argsort(pal.max(1))]
    pal = np.round(pal * 255) / 255                    # stored as 8-bit: a fresh run and a cached run quantize to the very same colours
    os.makedirs(os.path.dirname(p), exist_ok=True)
    Image.fromarray((pal.reshape(1, -1, 3) * 255).round().astype(np.uint8)).save(p)
    return pal

BAYER = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) + .5) / 16 - .5
def despeckle(idx, passes):
    """clean clusters: a texel none of whose 8 neighbours shares its palette colour takes the colour most of them have (the painter's
    and the dither's lone speckle; the anchors' clusters are 2+ texels), `passes` times"""
    H, W = idx.shape
    for _ in range(passes):
        nb = np.stack([np.roll(np.roll(idx, dy, 0), dx, 1) for dy in (-1, 0, 1) for dx in (-1, 0, 1) if dy or dx])
        lone = (nb != idx[None]).all(0)
        if not lone.any(): break
        ys, xs = np.nonzero(lone); c = nb[:, ys, xs]; own = idx[ys, xs]
        # the colour most neighbours have; a tie goes to the one nearest the texel's own (the palette runs dark to light, so a plain
        # argmax broke every tie toward the darkest and darkened the whole tile by a fifth)
        best = np.empty(len(own), idx.dtype)
        for n, (col, o) in enumerate(zip(c.T, own)):
            cnt = np.bincount(col); top = np.flatnonzero(cnt == cnt.max()); best[n] = top[np.abs(top - o).argmin()]
        idx = idx.copy(); idx[ys, xs] = best
    return idx

def quantize(a, pal, dither, passes=0):
    H, W = a.shape[:2]
    # one palette step: the median distance from a palette colour to its nearest neighbour
    d = np.sqrt(((pal[:, None] - pal[None]) ** 2).sum(-1)); d[d == 0] = 9; step = float(np.median(d.min(1)))
    t = np.tile(BAYER, (H // 4 + 1, W // 4 + 1))[:H, :W][..., None] * step * dither
    idx = nearest((a + t).reshape(-1, 3), pal).reshape(H, W)
    if passes: idx = despeckle(idx, passes)
    return pal[idx]

def finish(world, a, cell=None, colors=None):
    check_anchors()
    cfg = dict(WORLDS[world])
    if colors: cfg['colors'] = colors
    m = mute(a, cfg['med'], cfg['p90'], cfg['chroma'])
    s = sharpen(m, cfg['sharpen'], cfg.get('local', 0.))
    g = snap(s, cell or cfg['cell'])
    pal = palette(world, m, cfg)
    return quantize(g, pal, cfg['dither'], cfg.get('despeckle', 0)), pal

def stats(a):
    v = a.max(-1); q = (a * 255).astype(int); key = q[..., 0] * 65536 + q[..., 1] * 256 + q[..., 2]
    return dict(med=round(float(np.median(v)), 3), p90=round(float(np.percentile(v, 90)), 3), chroma=round(float((a.max(-1) - a.min(-1)).mean()), 3),
                colours=int(len(np.unique(key))))

if __name__ == '__main__':
    world, src, out = sys.argv[1:4]
    cell = int(sys.argv[sys.argv.index('--cell') + 1]) if '--cell' in sys.argv else None
    colors = int(sys.argv[sys.argv.index('--colors') + 1]) if '--colors' in sys.argv else None
    a = load(src); r, pal = finish(world, a, cell, colors)
    Image.fromarray((r * 255).round().astype(np.uint8)).save(out)
    print('in', stats(a), '\nout', stats(r), '\npalette', len(pal))
