"""Tide v3 STYLE REPAINT (2026-11-30, the user: the story loops drifted "paintier" than the game's art; the anchors are Port Halvard
(Frost v2) and Forge City (Ember v2): crisp, gritty, muted, high-detail pixel art with hard edges). The story, the plan and the layout stay;
the four sections are painted again by Codex with the approved plan as image 1 and four crops of ONLY the two anchors as image 2, then
stitched (stitch.py), the roadstead buoys stamped out, and given the gentle pixel finish (its mute step is the grade) (pixel.py beside this file).
    python3 repaint.py style <port_halvard_mid.png> <forge_city_mid.png>     # the style image (four crops)
    python3 repaint.py paint 0 1 2 3                                          # one Codex run per section, in this order
    python3 repaint.py stitch <out.png>
    python3 repaint.py clean <loop.png> <out.png>                             # the roadstead buoys stamped out
Work files go to $TIDE_REPAINT (default: ./repaint_work beside this file); the anchors are never the repo's Ember v2 (the old circuit tile)."""
import os, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
SK = os.path.normpath(HERE + '/../../src~/story_sketch'); sys.path.insert(0, SK)
import paint, stitch
WORK = os.environ.get('TIDE_REPAINT', HERE + '/repaint_work')
paint.HERE = WORK; paint.REPO = os.path.normpath(HERE + '/../../../../../..')
paint.RES = paint.REPO + '/Pause/Assets/Art/Backgrounds/Resources/Worlds/'
os.makedirs(WORK, exist_ok=True)
import shutil; shutil.copyfile(HERE + '/plan.png', WORK + '/plan.png')      # paint.prepare reads the plan from its work dir
W = 'tide_r2'
C = dict(paint.WORLDS['tide'])
C.update(
    plan='plan.png', style=None, style_file=WORK + '/tide_style_anchor.png', starts=[1420, 2500, 3620, 420],
    palette=("PALETTE (Tide's own hues, but MUTED and worn like the reference's restraint): green-black and dark slate-teal sea, dull jade shallows, thin pale-grey foam only on the "
             "waterlines (never bright white speckle on the swell); rust, wet grey concrete, dark slate, dull copper green, grey-brown weathered timber; very few small warm AMBER lit "
             "windows and lanterns (tiny, only where people still live). Overcast, cool, quiet light from the upper left, overall DARK to medium (most of the picture between 12 and 35 "
             "percent value, the brightest tenth about 45 percent), shadows deep. No neon, no bright blue, no sand, no dry land, no lawns: the pale 'high ground' of the plan is still "
             "UNDER shallow clear water (pavement, rubble and walls seen through it). Only the delta's mudbanks carry reeds. "
             "MOOD: QUIET, nature slowly taking the city back, small life only: moss, weeds and small bushes sprouting on old roofs and in roof gutters, a stunted tree in a roofless "
             "shell here and there, kelp and dark weed in the shallows, reeds creeping into the drowned streets at the city's edge, gull droppings on the high ledges; the scavengers are "
             "few: a handful of lit windows, a few rowing boats, a garden of buckets on one roof. Nothing busy, nothing new, nothing shiny."),
    dense=("DETAIL TO ADD: the water has fine, LOW-contrast swell built from short hard-edged dark bands (two or three tones of the same dark green, no white crests out on open water), "
           "calmer and darker inside the city; every waterline has a thin broken pale foam edge one or two pixels wide. Every roof has clutter built from small hard-edged clusters: water "
           "tanks, chimneys, dormers, skylights, antennas, tarps, scavenger shacks of tin and timber, washing lines, moss and weeds, plank walkways and rope bridges from roof to roof, "
           "small moored rowing boats and rafts tied to chimneys and quays, mooring posts, nets, floating debris caught in corners, sunken walls and street lines seen through the shallows."),
)
REF2 = ("Reference image 2 shows four crops of THIS GAME's approved ground art (a snowy harbour town on a frozen sea and a volcanic foundry town): copy their RENDERING exactly -- "
        "crisp pixel art with hard pixel edges on a 2 x 2 output-pixel grid, a limited muted palette, no soft gradients, no airbrush, gritty texture, high micro-detail on every surface "
        "(every roof, quay stone, boat and wave built from small hard-edged clusters), dark worn values, small sparse warm lights. Take ONLY that rendering from it: NOT its snow, ice, "
        "lava, navy-blue or brown-black colours and NOT its content or layout.")
STYLE = ("STYLE: crisp pixel art, hard pixel edges, limited muted palette, no soft gradients, no airbrush, gritty texture, high micro-detail like the reference: every surface built "
         "from small hard-edged clusters on a consistent grid of about 2 x 2 output pixels, colour in short stepped ramps (3 to 5 tones per material), no smooth blending between tones, "
         "NO anti-aliased blur, NO glow, NO storybook or oil-painting look, NO photographic water, NO black outlines round objects. ABSOLUTELY NO pink, magenta or purple.")
paint.WORLDS[W] = C
stitch.DEP[W] = {1: ('top',), 2: ('top',), 3: ('top', 'bottom')}
OLD_REF2 = "Reference image 2 is existing finished art of this same world: match its palette, its pixel size and its rendering of materials. Take ONLY the look from it; its layout must not be copied."

def style(ph, fc):
    """four crops of the anchors only (each 448 x 672 texels -> 512 x 768, nearest): Port Halvard's quays and town, its mole and headland,
    Forge City's arcs of roofs and its yards (no lava)"""
    cr = [(ph, 30, 1950), (ph, 250, 2600), (fc, 448, 1900), (fc, 300, 2480)]
    o = Image.new('RGB', (1024, 1536))
    for i, (f, x, y) in enumerate(cr):
        o.paste(Image.open(f).convert('RGB').crop((x, y, x + 448, y + 672)).resize((512, 768), Image.NEAREST), ((i % 2) * 512, (i // 2) * 768))
    o.save(C['style_file'])

def prepare(k):
    d, refs = paint.prepare(W, k)
    p = f'{d}/s{k}.md'; t = open(p).read()
    assert OLD_REF2 in t and paint.STYLE in t
    t = t.replace(OLD_REF2, REF2).replace(paint.STYLE, STYLE)
    if refs[1] != f'{d}/style.png':          # the paint.py fallback (a finished neighbour as the look) is not wanted: the anchors stay the look
        refs[1] = f'{d}/style.png'
        t = t.replace(t[t.index(' It is another part of this SAME painting'):t.index('\n\nFLIGHT LANE')], '')
    open(p, 'w').write(t)
    return d, refs

def clean(src, out):
    """stamp out the painter's red / green channel buoys in the roadstead (rows < 300, > 3590: the dealt pieces' water): every small
    strongly red or green blob is covered with the same rows' water 56 texels east"""
    from scipy import ndimage as nd
    a = np.asarray(Image.open(src).convert('RGB')).astype(float) / 255; H, Wd = a.shape[:2]
    yy = np.mgrid[0:H, 0:Wd][0]; r, g, b = a[..., 0], a[..., 1], a[..., 2]
    odd = ((yy < 300) | (yy > 3590)) & (((r > .3) & (r > 1.6 * g)) | ((g > .28) & (g > 1.4 * r) & (g > 1.25 * b)))
    lab, n = nd.label(nd.binary_dilation(odd, iterations=4)); o = a.copy()
    for i, (ys, xs) in enumerate(nd.find_objects(lab)):
        if ys.stop - ys.start > 40 or xs.stop - xs.start > 40: continue
        y0, y1, x0, x1 = max(0, ys.start - 6), min(H, ys.stop + 6), max(0, xs.start - 6), min(Wd, xs.stop + 6)
        m = nd.binary_dilation(lab[y0:y1, x0:x1] == i + 1, iterations=5)
        blk = o[y0:y1, x0:x1]; blk[m] = a[y0:y1][:, (np.arange(x0, x1) + 56) % Wd][m]
    Image.fromarray((o * 255).round().astype(np.uint8)).save(out)

def water(src, out, small=15, large=45.):
    """even the open water (2026-11-30 backdrop audit: hard-edged dark rectangles in the water lanes, vertical tone steps): the painter
    took the sketch's dredged-channel band (class 0,0,128) as a straight dark strip with ruled edges, and the four sections came in at
    slightly different sea tones. Over the plan's water classes, away from every quay / mole / boat (eroded 4, 8 for the line pass so no foam edge is touched; anything off the local
    water tone is kept out too), (1) the ruled lines go: a texel that a 9-wide
    row median changes (the waves are horizontal strokes and survive it, a thin near-vertical line does not) and that keeps changing down
    the rows (a vertical blur of that change over .018) takes the median's value, (2) each channel's broad
    tone (a 15-texel median, so a hard step is caught hard) is swapped for a wide (sigma 45) normalised blur of all the water around it: the wave texture stays, the rectangles and the steps
    go, the channel keeps only a soft deepening."""
    from scipy import ndimage as nd
    a = np.asarray(Image.open(src).convert('RGB')).astype(float) / 255; H, Wd = a.shape[:2]
    c = np.asarray(Image.open(HERE + '/class.png').convert('RGB')).astype(int)
    w = np.zeros((H, Wd), bool)
    for col in ((0, 0, 255), (0, 0, 128), (0, 128, 255)): w |= (c == col).all(-1)
    w |= nd.binary_dilation(w, iterations=30) & (a.max(-1) < .2) & ~(c == (255, 0, 255)).all(-1)   # the painted deep water runs past the plan's edge
    med = np.stack([nd.median_filter(a[..., i], 21, mode='wrap') for i in range(3)], -1)
    odd = np.abs(a - med).max(-1) > .09                                     # boats, buoys, foam, the freighter: not water
    lab, n = nd.label(odd); size = nd.sum(odd, lab, np.arange(1, n + 1))
    odd = np.isin(lab, 1 + np.flatnonzero(size >= 14))                     # the ruled lines come as loose 1-4 texel dashes: those stay in
    odd = nd.binary_dilation(odd, iterations=5)
    core = nd.binary_erosion(np.pad(w, 8, mode='wrap'), iterations=4)[8:-8, 8:-8] & ~odd
    m = core.astype(float)
    def low(x, sy, sx):
        den = nd.gaussian_filter(m, (sy, sx), mode='wrap')
        return np.stack([nd.gaussian_filter(x[..., i] * m, (sy, sx), mode='wrap') for i in range(3)], -1) / np.maximum(den, 1e-4)[..., None], den
    fe = nd.gaussian_filter(m, 1.5, mode='wrap')
    hm = np.stack([nd.median_filter(a[..., i], size=(1, 9), mode='wrap') for i in range(3)], -1)   # kills a thin near-vertical line, keeps the wave strokes
    score = nd.gaussian_filter(np.abs(a - hm).max(-1), (8, .01), mode='wrap')                       # ...but only where it runs on down the rows
    deep_in = nd.binary_erosion(np.pad(w, 12, mode='wrap'), iterations=8)[12:-12, 12:-12]                 # clear of every shore / mole foam line
    line = nd.binary_dilation(deep_in & ~odd & (score > .018), iterations=1) & deep_in
    o = a.copy(); o[line] = hm[line]
    ll, _ = low(o, large, large)
    filled = np.where(core[..., None], o, ll)                               # land / boats stand in as the wide water tone
    ls = np.stack([nd.median_filter(filled[..., i], size=int(small), mode='wrap') for i in range(3)], -1)   # a median: the step stays sharp in it
    o = np.clip(o + (ll - ls) * fe[..., None], 0, 1)
    Image.fromarray((o * 255).round().astype(np.uint8)).save(out)

def run(k):
    import subprocess
    d, refs = prepare(k)
    if os.path.exists(f'{d}/s{k}.png'): print('exists', k); return
    r = subprocess.run([paint.REPO + '/scripts/codex-art.sh', d, f'{d}/s{k}.md', f'{d}/s{k}.last'] + refs,
                       stdout=open(f'{d}/s{k}.log', 'w'), stderr=subprocess.STDOUT)
    print(k, 'rc', r.returncode, 'ok' if os.path.exists(f'{d}/s{k}.png') else 'NO OUTPUT', flush=True)

if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'style': style(*sys.argv[2:4])
    elif cmd == 'prompt': [prepare(int(k)) for k in sys.argv[2:]]
    elif cmd == 'paint': [run(int(k)) for k in sys.argv[2:]]
    elif cmd == 'stitch': stitch.build(W, sys.argv[2])
    elif cmd == 'clean': clean(*sys.argv[2:4])
    elif cmd == 'water': water(*sys.argv[2:4])
