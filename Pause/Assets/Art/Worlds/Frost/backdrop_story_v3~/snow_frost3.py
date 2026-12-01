"""Frost v3 "Jernberg": the OPEN SNOW repainted to read like Port Halvard's (the user, 2026-12-01: Jernberg's ground snow is finer and
busier than Port Halvard's broad wind-drift snow). Port Halvard's snow is broad sastrugi and drift fields: long wind-aligned streaks,
calm large shapes, fine grain only round the things standing in it. Jernberg's was peppered with fine grain and lone dark specks.
Only the open snow changes -- never the town, the works, the rails and roads, the runway, the dam and tailings, trees, scrub, rock,
the river, or anything an alive overlay is pinned to:
  1 the loop goes to Codex in four overlapping windows (896 x 1344 rows, the wrap included) with Port Halvard's own snow fields as the
    material reference (its glacier sastrugi, its wind-streaked drift on the sea ice, its calm snow caps); Codex repaints the open snow;
  2 each repaint is registered back and keeps the old loop's broad light (what is below a blur of SIG texels: the slopes' shading, the
    exposure), the windows joined on minimum-difference seams (story_sketch/stitch.py) inside their overlaps;
  3 it is laid in only where the ground is OPEN SNOW: the plan's snow class, away from every other class, away from every object standing
    in it (a dark blob of 10+ texels: a bush, a stump, a hut, a fence -- lone specks are the grain being replaced), and outside every
    alive overlay's box; the weight ramps from none at an object to all over NEAR..FAR texels, so the fine grain stays only round things;
  4 the changed texels are snapped to the finished palette (palettes/frost3.png, no dither, despeckled), and install_frost3's grade
    (planet) and half-size copies make mid / far / sky. mask.txt is kept: no plot, building or water cell changes with the snow's texture.
    WORK=<dir> python3 snow_frost3.py prepare|run <window>...;  python3 snow_frost3.py compose <finished.png> <out.png>;
    python3 snow_frost3.py install <out.png>"""
import os, sys, subprocess, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt as edt, label
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE); sys.path.insert(0, HERE + '/../../src~/story_sketch')
import stitch
H, W, WH = 4096, 896, 1344
TOPS = {'n0': 0, 'n1': 1000, 'n2': 2000, 'n3': 3000}          # (n3 runs over the wrap to row 248)
SIG, NEAR, FAR, KEEP = 40, 2, 12, 8
WORK = os.environ.get('WORK', HERE + '/work') + '/snow'
REPO = os.environ.get('REPO', os.path.abspath(HERE + '/../../../../../..'))
RES = os.path.normpath(HERE + '/../../../Backgrounds/Resources/Worlds/Frost/Backdrop3') + '/'
# Port Halvard's snow fields: the glacier's sastrugi (top-left and bottom-left), the wind-streaked drift on the sea ice
REF = [(0, 3640), (280, 1150), (0, 10)]

def rows(top): return (top + np.arange(WH)) % H

def prepare(w):
    os.makedirs(WORK, exist_ok=True)
    ph = Image.open(RES + 'v2/mid.png').convert('RGB')
    ref = Image.new('RGB', (1344, 448))
    for i, (x, y) in enumerate(REF): ref.paste(ph.crop((x, y, x + 448, y + 448)), (i * 448, 0))
    ref.save(WORK + '/style.png')
    mid = np.asarray(Image.open(RES + 'v3/mid.png').convert('RGB'))
    Image.fromarray(mid[rows(TOPS[w])]).resize((1024, 1536), Image.LANCZOS).save(f'{WORK}/{w}_in.png')
    open(f'{WORK}/{w}.md', 'w').write(
        "You are retexturing the SNOW of a finished piece of top-down pixel-art game background: an abandoned arctic iron-mining settlement "
        "seen from straight above, at night-blue light.\n"
        f"Image 1 ({WORK}/{w}_in.png, 1024 x 1536) is the finished painting. Image 2 is Port Halvard, the same world's reference ground: "
        "its snow is BROAD and CALM -- wide wind-drift fields and sastrugi with long, gently curving wind-aligned streaks and ridges, large "
        "smooth shapes shaded in two or three close blue-white tones, and fine grain only where something stands in the snow.\n"
        "In image 1 the open snow is too fine and busy: peppered with tiny specks, single dark pixels and noisy grain. Repaint ONLY the open "
        "snow ground (the snowfields, the mountain's snow slopes, the open flats between things) so it reads like Port Halvard's snow: broad "
        "drift fields and sastrugi with long streaks aligned to one wind (running roughly from upper-left to lower-right), calm large shapes "
        "that follow the land's slopes, no speckle. Keep its overall brightness and the light and shadow of the slopes as they are.\n"
        "Everything that is not open snow must stay EXACTLY as it is, same pixels and positions: every building, shed, ruin and roof, the "
        "headframe and the mill, the railway and its sidings, the roads and tracks, the runway, the tailings dam and the frozen tailings, the "
        "river and its ice, the pit, the cliffs and rock, every tree, bush and scrub patch, fences, poles and the power line. Do not add or "
        "remove any object. Do not shift, scale, crop or re-frame the image.\n"
        "Crisp pixel art in exactly the style of both images: hard pixel edges, a limited palette, no painterly blur, no gradients.\n"
        f"Paint ONE opaque PORTRAIT image, 1024 wide by 1536 high, and save it to the exact output path.\nOutput: write the final PNG to {WORK}/{w}.png\n")
    return [f'{WORK}/{w}_in.png', WORK + '/style.png']

def run(w):
    refs = prepare(w)
    if os.path.exists(f'{WORK}/{w}.png'): print('exists', w); return
    r = subprocess.run([REPO + '/scripts/codex-art.sh', WORK, f'{WORK}/{w}.md', f'{WORK}/{w}.last'] + refs,
                       stdout=open(f'{WORK}/{w}.log', 'w'), stderr=subprocess.STDOUT)
    print('snow', w, 'rc', r.returncode, 'ok' if os.path.exists(f'{WORK}/{w}.png') else 'NO OUTPUT', flush=True)

def registered(w, old):
    """window w's repaint at loop scale, laid over the old loop (integer shift) and carrying the old loop's broad light"""
    win = old[rows(TOPS[w])]
    out = np.asarray(Image.open(f'{WORK}/{w}.png').convert('RGB').resize((W, WH), Image.LANCZOS)).astype(float) / 255
    ga, gb = gaussian_filter(win.mean(-1), 1), gaussian_filter(out.mean(-1), 1); best = (1e18, 0, 0)
    for dy in range(-10, 11):
        for dx in range(-10, 11):
            e = ((ga - np.roll(np.roll(gb, dy, 0), dx, 1))[20:-20, 20:-20] ** 2).mean()
            if e < best[0]: best = (e, dy, dx)
    out = np.roll(np.roll(out, best[1], 0), best[2], 1); print(w, 'registered by', best[1], best[2], 'rms %.4f' % np.sqrt(best[0]))
    return np.clip(out - gaussian_filter(out, (SIG, SIG, 0), mode='nearest') + gaussian_filter(win, (SIG, SIG, 0), mode='nearest'), 0, 1)

def layer(old):
    """the four repaints as one loop: each overlap joined on a minimum-difference seam"""
    keys = sorted(TOPS, key=TOPS.get); C = np.zeros_like(old); have = np.zeros(H, bool)
    for w in keys:
        r = registered(w, old); ix = rows(TOPS[w])
        ov = have[ix]
        if ov[0]:
            n = int(np.argmin(ov)) if not ov.all() else WH; a = C[ix[:n]]; b = r[:n]   # (the overlap: this window's leading run of rows already laid)
            m, _, cost = stitch.seam(a, b); r = r.copy(); r[:n] = a * m[..., None] + b * (1 - m[..., None])
            print(w, 'joined over', n, 'rows, seam cost %.4f' % cost)
        last = keys[-1] == w
        if last:                                                          # the wrap: n3 runs into n0's top rows
            wrap = np.nonzero(ix < TOPS[w])[0]                            # rows of n3 past 4095
            if len(wrap):
                a = r[wrap]; b = C[ix[wrap]]
                m, _, cost = stitch.seam(a, b); r = r.copy(); r[wrap] = a * m[..., None] + b * (1 - m[..., None])
                print('wrap joined over', len(wrap), 'rows, seam cost %.4f' % cost)
        C[ix] = r; have[ix] = True
    return C

def weight(old):
    """1 on open snow far from anything standing in it, 0 on everything else"""
    cls = np.asarray(Image.open(HERE + '/class.png').convert('RGB'))
    snow = (cls == 255).all(-1)
    v = old.max(-1)
    base = gaussian_filter(v * snow, 20, mode='wrap') / np.maximum(gaussian_filter(snow.astype(float), 20, mode='wrap'), 1e-3)
    dark = v < .62 * base
    lab, n = label(dark); size = np.bincount(lab.ravel()); big = (size >= 10)[lab] & dark
    def ramp(d): t = np.clip((d - NEAR) / (FAR - NEAR), 0, 1); return t * t * (3 - 2 * t)
    w = ramp(edt(~big)) * ramp(edt(snow))
    # every alive overlay's box (alive.py SITES), KEEP texels round it: the pins stay on the very art they were placed on
    import importlib.util as iu
    sp = iu.spec_from_file_location('jernberg_alive', HERE + '/alive.py'); al = iu.module_from_spec(sp); sp.loader.exec_module(al)
    yy, xx = np.mgrid[0:H, 0:W]
    for st in al.SITES:
        x, y, bw, bh = st['x'], st['y'], st['w'] / al.fx.S, st['h'] / al.fx.S
        dy = np.abs(yy - y); dy = np.minimum(dy, H - dy)
        w[(np.abs(xx - x) <= bw / 2 + KEEP) & (dy <= bh / 2 + KEEP)] = 0
    return gaussian_filter(w, 1.0, mode='wrap')

def compose(src, dst):
    old = np.asarray(Image.open(src).convert('RGB')).astype(float) / 255
    C = layer(old); w = weight(old)[..., None]
    mix = old * (1 - w) + C * w
    pal = np.asarray(Image.open(HERE + '/../../src~/story_sketch/palettes/frost3.png').convert('RGB')).reshape(-1, 3).astype(np.float32) / 255
    sys.path.insert(0, HERE + '/../../src~/story_sketch'); import pixel_finish as pf
    q = pf.quantize(mix.astype(np.float32), pal, 0., 4)
    ch = w[..., 0] > .02
    out = np.where(ch[..., None], q, old)
    out8 = (out * 255).round().astype(np.uint8)
    Image.fromarray(out8).save(dst)
    Image.fromarray((w[..., 0] * 255).astype(np.uint8)).save(WORK + '/weight.png')
    print('open snow repainted on %.1f%% of the loop (weight > .5: %.1f%%), %d texels changed' %
          (100 * ch.mean(), 100 * (w > .5).mean(), int((np.abs(out8.astype(int) - (old * 255).round().astype(int)).max(-1) > 0).sum())))

def install(src):
    import importlib.util as iu
    sp = iu.spec_from_file_location('inst', HERE + '/install_frost3.py'); m = iu.module_from_spec(sp); sp.loader.exec_module(m)
    rgb = m.planet(m.stack(np.asarray(Image.open(src).convert('RGB'))))
    Image.fromarray(np.dstack([rgb, np.full((H, W), 255, np.uint8)]), 'RGBA').save(m.D + 'mid.png', optimize=True)
    m.half((rgb * .85).astype(np.uint8), m.D + 'far.png'); m.half((rgb * .67).astype(np.uint8), m.D + 'sky.png')
    print('installed mid / far / sky (mask.txt kept)')

if __name__ == '__main__':
    cmd, args = sys.argv[1], sys.argv[2:]
    if cmd in ('prepare', 'run'):
        for w in args or sorted(TOPS): {'prepare': prepare, 'run': run}[cmd](w)
    elif cmd == 'compose': compose(*args)
    elif cmd == 'install': install(*args)
