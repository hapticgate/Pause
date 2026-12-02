"""Frost v2 "Port Halvard": BRIDGES over its stitch seams (the backdrop audit, 2026-11-30). Port Halvard's sections met on four rows without a
seam: a hard dark cut across the whole tile at 1597..1599 (the ice field and the channel), and fainter full or half-width joins at 1047 (the rail
jumps, the trees and the shore ridges cut), 2943 (a line across the ice field and the snow slope) and 3554 (the cliff wall cut off on the west
half). The wrap (4095 -> 0), 1290..1299 (the painted ice-road crossing) and ~3515 were vetted and are not seams.
Port Halvard is the world's style anchor, so only a bridge strip over each seam is repainted: a 1024 x 1536 window of the loop goes to Codex
with that strip blurred out, Codex repaints the strip with the art above and below as its context (the painting is its own style reference),
and only the strip (plus S rows each side, where it is cross-faded into the old art) is written back; the bridge keeps the painter's
detail on the old art's own light and colour (its low frequencies). Every other texel of mid.png is byte-identical. far.png / sky.png are the same ground at half size dimmed (x .839 / x .659, measured):
only their rows over each bridge are re-derived from the new mid and feathered in.
    WORK=<dir> python3 repair_seam_v2.py prepare|run|apply [<strip> ...]       (strips: the keys of STRIPS; default all)
"""
import os, sys, subprocess, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE + '/../../src~/story_sketch')
import stitch
REPO = os.environ.get('REPO', os.path.abspath(HERE + '/../../../../../..'))
WORK = os.environ.get('WORK', HERE + '/work')
D = os.path.normpath(HERE + '/../../../Backgrounds/Resources/Worlds/Frost/Backdrop3/v2') + '/'
H, W, WH, S, IN = 4096, 896, 1344, 12, 3
STRIPS = {                       # seam row: (blurred strip b0, b1)
    'c1047': (1022, 1072),
    'c1598': (1574, 1624),
    'c2943': (2918, 2968),
    'c3554': (3529, 3579),
}
DIM = dict(far=.839, sky=.659)
LINE = {'c1598': (1598, 1599)}    # the cut's two dark rows (mean value 33 against 39 round them)
def top(k): b0, b1 = STRIPS[k]; return int(min(max((b0 + b1) // 2 - WH // 2, 0), H - WH))

def load(): return np.asarray(Image.open(D + 'mid.png').convert('RGBA'))

def prepare(k):
    os.makedirs(WORK, exist_ok=True)
    T = top(k); b0, b1 = STRIPS[k]
    win = load()[T:T + WH, :, :3].astype(float)
    blur = gaussian_filter(win, (7, 7, 0)); r0, r1 = b0 - T, b1 - T
    win[r0:r1] = blur[r0:r1]
    Image.fromarray(win.round().astype(np.uint8)).resize((1024, 1536), Image.LANCZOS).save(f'{WORK}/{k}_in.png')
    a, b = round(r0 * 1536 / WH), round(r1 * 1536 / WH)
    open(f'{WORK}/{k}.md', 'w').write(
        "You are repairing a finished piece of top-down pixel-art game background: a frozen northern harbour seen from straight above (sea ice "
        "in plates, an open dark channel, snow-covered cliffs and shore, a rail line and a road with lamps).\n"
        f"Image 1 ({WORK}/{k}_in.png) is the finished painting, 1024 x 1536. It is correct everywhere EXCEPT one horizontal strip, rows {a}..{b} "
        "counted from the top, which is BLURRED: two painted parts met there with a hard line.\n"
        "Repaint ONLY that blurred strip, in exactly the crisp, gritty, muted pixel-art style, colours and texture scale of the sharp art around it "
        "(this painting is itself the style reference). Every feature must run on through the strip continuously in POSITION, WIDTH and ANGLE, "
        "joining the sharp art above to the sharp art below: the ice plates and their pale pressure ridges and cracks, the open channel's edges "
        "and the floes along them, the cliff walls and snow ledges, the trees, the rail line, the road and the shore, the ski / sled tracks. No "
        "horizontal line, no change of texture or brightness at the strip's edges, and nothing new added.\n"
        "Everything outside the blurred strip must stay EXACTLY as it is: same pixels, same positions (do not shift, scale or re-frame the image).\n"
        f"Paint ONE opaque PORTRAIT image, 1024 wide by 1536 high, and save it to the exact output path.\nOutput: write the final PNG to {WORK}/{k}.png\n")

def run(k):
    prepare(k)
    if os.path.exists(f'{WORK}/{k}.png'): print('exists', k); return
    r = subprocess.run([REPO + '/scripts/codex-art.sh', WORK, f'{WORK}/{k}.md', f'{WORK}/{k}.last', f'{WORK}/{k}_in.png'],
                       stdout=open(f'{WORK}/{k}.log', 'w'), stderr=subprocess.STDOUT)
    print('repair', k, 'rc', r.returncode, 'ok' if os.path.exists(f'{WORK}/{k}.png') else 'NO OUTPUT', flush=True)

def bridge(mid, k):
    """mid (RGBA) with strip k bridged; returns (new mid, y0, y1)"""
    T = top(k); b0, b1 = STRIPS[k]
    rgb = mid[..., :3].astype(float) / 255; win = rgb[T:T + WH]
    out = np.asarray(Image.open(f'{WORK}/{k}.png').convert('RGB').resize((W, WH), Image.LANCZOS)).astype(float) / 255
    keep = np.ones(WH, bool); keep[b0 - T - 40:b1 - T + 40] = False
    best = (1e18, 0, 0)
    for dy in range(-6, 7):
        for dx in range(-6, 7):
            e = (((win.mean(-1) - np.roll(np.roll(out.mean(-1), dy, 0), dx, 1)) ** 2)[keep][:, 12:-12]).mean()
            if e < best[0]: best = (e, dy, dx)
    out = np.roll(np.roll(out, best[1], 0), best[2], 1); print(k, 'registered by', best[1], best[2], 'rms %.4f' % np.sqrt(best[0]))
    r0, r1 = b0 - T, b1 - T
    # TONE: the painter's strip comes back a little off in exposure and hue (a darker channel, greyer ice); the bridge keeps the painter's
    # DETAIL (what is above a blur of 8 texels: the plates, cracks, rails and trees running through) on the old art's own LOW FREQUENCIES
    # (its light and colour, which were right on both sides of the seam -- the cut's dark rows interpolated away first, LINE)
    old = win.copy()
    for y in LINE.get(k, ()):
        y0, y1 = min(LINE[k]) - 1, max(LINE[k]) + 1; t = (y - y0) / (y1 - y0)
        old[y - T] = win[y0 - T] * (1 - t) + win[y1 - T] * t
    out = np.clip(out - gaussian_filter(out, (8, 8, 0)) + gaussian_filter(old, (8, 8, 0)), 0, 1)
    # the joins: a smootherstep cross-fade over the S rows either side of the strip 
    # (inside the strip: the painter draws its own faint line where the blur began, so the old art holds to IN rows in and the bridge is
    # whole only from IN + S rows in -- round the seam row itself, at the strip's middle)
    seg = out[r0 - S:r1 + S].copy(); n = len(seg)
    i = np.arange(n, dtype=float); e = np.minimum(i, n - 1 - i) - S - IN       # rows inside the strip past IN
    t = np.clip(e / S, 0, 1); t = t * t * t * (t * (6 * t - 15) + 10)
    seg = seg * t[:, None, None] + win[r0 - S:r1 + S] * (1 - t[:, None, None])
    y0, y1 = b0 - S, b1 + S
    new = mid.copy(); new[y0:y1, :, :3] = (seg * 255).round().clip(0, 255).astype(np.uint8)
    return new, y0, y1

def apply(keys):
    mid = load(); new = mid.copy(); spans = []
    for k in keys: new, y0, y1 = bridge(new, k); spans.append((y0, y1))
    Image.fromarray(new, 'RGBA').save(D + 'mid.png', optimize=True)
    ch = np.abs(new.astype(int) - mid.astype(int)).max(-1) > 0
    rows = np.nonzero(ch.any(1))[0]
    print('mid texels changed', int(ch.sum()), 'in rows', [(int(a), int(b)) for a, b in spans], 'outside:', int(sum(1 for r in rows if not any(a <= r < b for a, b in spans))))
    rederive(new, spans)

def rederive(new, spans):
    """far / sky re-derived from mid over the given row spans (half-size, DIM-dimmed, feathered)"""
    for f, kd in DIM.items():
        old = np.asarray(Image.open(D + f + '.png').convert('RGBA')); a = old.copy().astype(float)
        for y0, y1 in spans:
            p0, p1 = y0 // 2 - 10, y1 // 2 + 10                # half-size rows over the bridge, with a feather either side
            t = new[2 * p0 - 16:2 * p1 + 16, :, :3]
            h = np.asarray(Image.fromarray(t).resize((448, t.shape[0] // 2), Image.LANCZOS)).astype(float)[8:8 + p1 - p0] * kd
            w = np.clip(np.minimum(np.arange(p1 - p0) + 1, p1 - p0 - np.arange(p1 - p0)) / 8., 0, 1)[:, None, None]
            a[p0:p1, :, :3] = h * w + a[p0:p1, :, :3] * (1 - w)
        a = a.round().clip(0, 255).astype(np.uint8)
        Image.fromarray(a, 'RGBA').save(D + f + '.png', optimize=True)
        print(f, 'texels changed', int((np.abs(a.astype(int) - old.astype(int)).max(-1) > 0).sum()))

# The alive overlays pinned inside a strip keep the art they are pinned to: the radar post's lamp (alive.py, headland, (330, 2952))
# blinks on the tip of the dome's antenna, which the 2943 bridge painted away -- the old art comes back in a feathered disc there
KEEP = [(331, 2957, 13, 'the radar post\'s antenna under its lamp')]

def keep(old_path):
    old = np.asarray(Image.open(old_path).convert('RGBA')).astype(float); mid = load(); new = mid.astype(float)
    yy, xx = np.mgrid[0:H, 0:W]; spans = []
    for x, y, r, why in KEEP:
        d = np.hypot(xx - x, yy - y); t = np.clip((r + 4 - d) / 4, 0, 1)[..., None]
        t = t * t * (3 - 2 * t); new = new * (1 - t) + old * t; spans.append((y - r - 6, y + r + 6)); print('kept', why)
    new = new.round().clip(0, 255).astype(np.uint8); new[..., 3] = mid[..., 3]
    Image.fromarray(new, 'RGBA').save(D + 'mid.png', optimize=True)
    ch = np.abs(new.astype(int) - mid.astype(int)).max(-1) > 0; print('mid texels changed', int(ch.sum()))
    rederive(new, spans)

def decals(old_path):
    """the designed sites' decals over a bridged strip: a decal's ring and clear texels are the very tile under it (FrostSitesTest
    CONGRUENT), so they are re-cut from the new mid; the texels the site painted (opaque, 3+ px in from clear, unlike the OLD mid)
    keep their paint. old_path: mid.png as it was before apply()."""
    import json
    from scipy.ndimage import binary_dilation
    old = np.asarray(Image.open(old_path).convert('RGB')).astype(int); new = np.asarray(Image.open(D + 'mid.png').convert('RGB')).astype(int)
    for name, s in json.load(open(D + 'sites/decals.json')).items():
        ys = (s['y0'] + np.arange(s['h'])) % H; xs = (s['x0'] + np.arange(s['w'])) % W
        o, n = old[ys][:, xs], new[ys][:, xs]
        if (o == n).all(): continue
        f = D + 'sites/decal_' + name + '.png'; d = np.asarray(Image.open(f).convert('RGBA')).copy()
        a = d[..., 3] > 0; inner = a & ~binary_dilation(~a, np.ones((7, 7), bool))
        painted = inner & (np.abs(d[..., :3].astype(int) - o).max(-1) > 2)
        d[..., :3] = np.where(painted[..., None], d[..., :3], n).astype(np.uint8)
        Image.fromarray(d, 'RGBA').save(f, optimize=True); print('decal', name, 're-cut on the new ground,', int(painted.sum()), 'painted texels kept')

if __name__ == '__main__':
    cmd, keys = sys.argv[1], sys.argv[2:] or list(STRIPS)
    if cmd == 'apply': apply(keys)
    elif cmd == 'decals': decals(keys[0])
    elif cmd == 'keep': keep(keys[0])
    else:
        for k in keys: {'prepare': prepare, 'run': run}[cmd](k)
