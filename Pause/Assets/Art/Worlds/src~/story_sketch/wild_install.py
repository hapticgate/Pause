"""The wild land layouts (2026-11-30), from the four painted sections to the installed loop:
    WORK=<dir> ANCHORS=port_halvard.png:forge_city.png python3 wild_install.py <key> stitch|finish
  stitch   the four sections (WORK/<key>/s0..s3.png, wild_paint.py) -> WORK/<key>/loop.png (stitch.py's seam join; a section's band of
           an already-painted neighbour eased in like paint.py's)
  finish   loop.png -> WORK/<key>/finished.png: the gentle pixel finish (wild_finish.py: the world's palette, explicit ANCHORS), then the
           world's own guard -- Ember: the lava held under the shot line (EmberBackdropTest.ShotLine, the knee of Ember v2's ember_grade.py)
Everything is deterministic; nothing moves (the plans' keep-outs, masks and overlay sites stay valid)."""
import sys, os, types, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import wild_paint
WORK = wild_paint.WORK
# rows refilled after the stitch (vetted on the seam crops): Verdant v4's s3 carries a 6-row smear where s0's band was pasted (rows 893-898)
PATCH = {'verdant4': [(892, 900)]}
# ...and the 160 rows above it darken toward that strip: tone ramped back onto the line between its neighbours
# loops whose overlaps keep the original rows up to the copy's inner edge (stitch.ORIG; the Desert loops: their bands came back soft)
ORIG = {'desert1', 'desert3'}
# loops whose four sections are tone-matched to their pooled colours before the join (stitch.TONE)
TONE = {'desert1', 'desert3'}
# seam bands repainted whole (wild_seamfix.py), where a section's own painting broke from the band it was handed
FIXES = {'verdant4': [(800, 980), (180, 320)], 'desert1': [(1290, 1430), (1580, 1710)], 'desert3': [(3700, 3900), (2980, 3100)]}
# long vertical edges repainted window by window (wild_edgefix.py): Desert v3's lunette dune field met the playa on a ruler-straight line
EDGE = {'desert3': (590, 800)}
RAMP = {'verdant4': [(720, 900)],
        # Desert v1: s3's top rows came back a shade off s2's (after the s2 -> s3 band fix, a residual step at row 1640): the dune sand
        # only (the serir has no step) ramped from the rows above to the rows below, after the band fixes
        'desert1': [(1560, 1780, 'sand')]}
# Verdant v4 (the night side: drawn dark by the runtime, VerdantTuning.Night) painted blue-black: matched to the Swamp Delta's day colours first
MATCH = {'verdant4': 'Verdant/Backdrop3/v2/mid.png'}
FINISH = {'ember3': 'ember', 'ember4': 'ember', 'verdant4': 'verdant2', 'desert1': 'desert', 'desert3': 'desert'}

def stitch(key):
    import stitch as st
    c = wild_paint.WORLDS[key]
    st.paint = types.SimpleNamespace(W=wild_paint.W, H=wild_paint.H, SH=wild_paint.SH, HERE=WORK, WORLDS={key: dict(starts=c['starts'])})
    st.W, st.H, st.SH = wild_paint.W, wild_paint.H, wild_paint.SH
    # the sections were painted in index order: a section carries the band of every neighbour painted before it
    n = len(c['starts']); dep = {}
    order = sorted(range(n), key=lambda k: c['starts'][k])
    for i, k in enumerate(order):
        up, dn = order[i - 1], order[(i + 1) % n]
        sides = tuple(s for s, nb in (('top', up), ('bottom', dn)) if nb < k)
        if sides: dep[k] = sides
    st.DEP[key] = dep
    if key in ORIG: st.ORIG.add(key)
    if key in TONE: st.TONE.add(key)
    loop = st.build(key, f'{WORK}/{key}/loop.png')
    if key in PATCH or key in FIXES or key in RAMP or key in EDGE:
        a = np.asarray(Image.open(f'{WORK}/{key}/loop.png').convert('RGB')).copy()
        for y0, y1 in PATCH.get(key, ()):
            # a smeared strip in one section's painting (Codex's edge where its neighbour's band was pasted): the rows refilled by
            # mirroring the clean rows above (upper half) and below (lower half), the art's own texels -- no blur
            m = (y0 + y1) // 2
            for y in range(y0, m): a[y % 4096] = a[(2 * y0 - 1 - y) % 4096]
            for y in range(m, y1): a[y % 4096] = a[(2 * y1 - y) % 4096]
            print('patched rows', y0, y1)
        for rp in RAMP.get(key, ()):
            y0, y1 = rp[:2]
            if rp[2:] == ('sand',): continue           # (after the band fixes, below)
            # the painting darkens toward the strip it was handed (a vignette in the model's output), then steps up: each row's
            # colour scaled so its smoothed tone runs linearly from the rows above y0 to the rows below y1 -- texels kept, only gain
            f = a.astype(float); n = 4096
            band = lambda lo, hi: f[[r % n for r in range(lo, hi)]].reshape(-1, 3).mean(0)
            top, bot = band(y0 - 60, y0), band(y1, y1 + 60)
            for y in range(y0, y1):
                t = (y - y0) / (y1 - y0)
                cur = band(y - 15, y + 16) if y + 16 <= y1 else band(y - 30, y1)
                g = ((1 - t) * top + t * bot) / np.maximum(cur, 1)
                a[y % n] = np.clip(f[y % n] * g, 0, 255).astype(np.uint8)
            print('ramped rows', y0, y1)
        for y0, y1 in FIXES.get(key, ()):
            # a seam band repainted by Codex with both sides as finished art (wild_seamfix.py): its rows pasted back, 10-row ramps at the ends
            f = f'{WORK}/{key}/fix/band_{y0}.png'
            if not os.path.exists(f): print('NO band fix yet', key, y0); continue
            top = (y0 + y1) // 2 - 336
            win = np.asarray(Image.open(f).convert('RGB').resize((896, 672), Image.LANCZOS)).astype(float)
            # the model redraws a few rows at the strip's own edges (a comb of ticks) and paints its strip a shade off: its inner rows
            # (12 in from each edge) joined to the loop by stitch's multi-band join -- pixel detail switches on the edge, the broad tone
            # eases across a wide band
            import stitch as st
            rows = [(top + r) % 4096 for r in range(672)]
            A = a[rows].astype(float) / 255; B = win / 255
            r = np.arange(672)[:, None]
            m = ((r < y0 - top + 12) | (r >= y1 - top - 12)).astype(float) * np.ones((1, 896))
            a[rows] = (st.bands(A, B, m) * 255).round().astype(np.uint8)
            print('band fix', y0, y1)
        for rp in RAMP.get(key, ()):
            if rp[2:] != ('sand',): continue
            y0, y1 = rp[:2]
            # only the dune sand's texels (orange and lit: R - B > 70, luminance > 110): its mean per row ramped, the gain on sand only
            f = a.astype(float); n = 4096
            sand = lambda r: (f[r % n, :, 0] - f[r % n, :, 2] > 70) & (f[r % n] @ np.array([.3, .59, .11]) > 110)
            def band(lo, hi):
                px = [f[r % n][sand(r)] for r in range(lo, hi)]
                return np.concatenate(px).mean(0)
            top, bot = band(y0 - 60, y0), band(y1, y1 + 60)
            for y in range(y0, y1):
                t = (y - y0) / (y1 - y0)
                cur = band(y - 15, y + 16)
                g = ((1 - t) * top + t * bot) / np.maximum(cur, 1)
                m = sand(y)
                a[y % n][m] = np.clip(f[y % n][m] * g, 0, 255).astype(np.uint8)
            print('sand-ramped rows', y0, y1)
        if key in EDGE:
            import wild_edgefix as we
            x0, x1 = EDGE[key]
            for top in we.tops():
                w = we.window(key, top)
                if w is None: print('NO edge window yet', key, top); continue
                a = we.apply(a, top, x0, x1, w)
            print('edge windows', key, x0, x1)
        Image.fromarray(a).save(f'{WORK}/{key}/loop.png')
    return loop

def finish(key):
    import wild_finish as wf, pixel_finish as pf
    wf.check_anchors()
    a = pf.load(f'{WORK}/{key}/loop.png')
    if key in MATCH:
        # the same planet (the user's rule, 2026-11-30): the painting's colours mapped onto its approved sibling's, channel by channel
        # (a histogram match: rank kept, so every edge, crown and light stays where it is), then the world's shared palette
        b = pf.load(RES + MATCH[key])
        for c in range(3):
            src = a[..., c].ravel(); ref = np.sort(b[..., c].ravel())
            rk = np.argsort(np.argsort(src, kind='stable'), kind='stable') / (len(src) - 1)
            a[..., c] = ref[(rk * (len(ref) - 1)).astype(int)].reshape(a.shape[:2])
        print('matched', key, 'to', MATCH[key])
    r, pal = pf.finish(FINISH[key], a)
    print('finish', key, 'in', pf.stats(a), 'out', pf.stats(r), 'palette', len(pal))
    if key.startswith('ember'):
        sys.path.insert(0, os.path.abspath(HERE + '/../../Ember/backdrop_story_v2~'))
        import ember_grade as eg
        print('shot-line p99 %.3f' % eg.p99(r))
        if eg.p99(r) > eg.TARGET:
            lo, hi = 0., 1.
            for _ in range(20):
                s = (lo + hi) / 2
                if eg.p99(eg.knee(r, .12, s)) > eg.TARGET: hi = s
                else: lo = s
            r = eg.knee(r, .12, lo); print('knee slope %.3f -> shot-line p99 %.3f' % (lo, eg.p99(r)))
    Image.fromarray((r * 255).round().astype(np.uint8)).save(f'{WORK}/{key}/finished.png', optimize=True)
    return r

RES = os.path.abspath(HERE + '/../../../Backgrounds/Resources/Worlds') + '/'
ART = os.path.abspath(HERE + '/../..') + '/'
LAYOUT = {'ember3': ('Ember', 3, 'Ash Ridges: the Ashfall Lee'), 'ember4': ('Ember', 4, 'Cracked Crust: the Spreading Lake'),
          'verdant4': ('Verdant', 4, 'Night Forest: the Sinkhole Forest')}

def meta(D):
    """a .meta for every new overlay strip (cloned from the folder's first strip's import settings, a guid from its own path)"""
    import hashlib, re
    src = sorted(f for f in os.listdir(D) if f.startswith('ov_') and f.endswith('.png.meta'))
    if not src: return
    tmpl = open(D + src[0]).read()
    for f in os.listdir(D):
        if f.startswith('ov_') and f.endswith('.png') and not os.path.exists(D + f + '.meta'):
            g = hashlib.md5(('wild-land ' + D.split('Resources/')[-1] + f).encode()).hexdigest()
            open(D + f + '.meta', 'w').write(re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + g, tmpl, 1)); print('meta', f, g)
    for f in os.listdir(D):
        if f.startswith('ov_') and f.endswith('.png.meta') and not os.path.exists(D + f[:-5]): os.remove(D + f); print('meta removed', f)

def install(key):
    """the finished tile -> Backdrop3/v<n>/mid.png (opaque RGB, as the old tiles), its mask (and Ember's ctx), keep-outs and live overlays
    (data.py's output in WORK/<key>_data; the overlays cut from the installed tile itself)"""
    import shutil, json
    world, v, title = LAYOUT[key]
    D = f'{RES}{world}/Backdrop3/v{v}/'; story = f'{ART}{world}/backdrop_story_v{v}~'
    Image.open(f'{WORK}/{key}/finished.png').convert('RGBA' if world == 'Verdant' else 'RGB').save(D + 'mid.png', optimize=True)   # (each world's old format)
    data = f'{WORK}/{key}_data/'
    for f in ('mask.txt', 'ctx.txt', 'keepout.json'):
        if os.path.exists(data + f): shutil.copyfile(data + f, D + f)
    if world == 'Ember':
        import wild_overlays
        wild_overlays.build(D + 'mid.png', D, f'{ART}Ember/placement_r5~/install_ember_v{v}.json', story=story, layout=v, title=title)
    else:
        sys.path.insert(0, story); import overlays as vo
        for old in os.listdir(D):
            if old.startswith('ov_') and old.endswith('.png'): os.remove(D + old)
        vo.build(D + 'mid.png', D)
        # the glade's herd walks the new glade: beasts.json keeps its walkers (the strip) and takes the new walk polygon, no avoid discs
        b = json.load(open(D + 'beasts.json')); w = json.load(open(data + 'walk.json'))
        b['walk'] = w['walk']; b['avoid'] = []
        json.dump(b, open(D + 'beasts.json', 'w'), separators=(',', ':'))
        meta(D)

if __name__ == '__main__':
    key, step = sys.argv[1:3]
    {'stitch': stitch, 'finish': finish, 'install': install}[step](key)
