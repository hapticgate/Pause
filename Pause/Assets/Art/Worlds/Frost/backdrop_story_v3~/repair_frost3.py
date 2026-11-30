"""Frost v3 "Jernberg": SEAM REPAIR of the stitched loop (user: "make sure you are vetting your stiching"). Each Codex section was painted
with its neighbours' finished bands pasted in, and at the inner edge of a pasted band the painter's own continuation did not always meet
it (the rails jumped sideways, the runway changed width, the town's rows were cut, a hard line ran across the scrub). Here every such join
is repainted IN PLACE: a window of the stitched loop (896 x 1344 rows) goes to Codex with only the broken bands blurred out, and Codex
repaints those bands so that every line runs on through them; the repainted bands are registered back onto the loop and joined top and
bottom on minimum-difference seams (story_sketch/stitch.py).
    WORK=<dir> python3 repair_frost3.py prepare|run|apply <window> [<loop in> <loop out>];  python3 repair_frost3.py all <loop out>
The joins (loop rows, found by the row-step audit: the inner edges of the pasted bands, and s0 -> s1's pinned cut):"""
import os, sys, subprocess, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE); sys.path.insert(0, HERE + '/../../src~/story_sketch')
import paint_frost3 as pf
import stitch
H, W, WH = 4096, 896, 1344
WINDOWS = {
    'w1': dict(top=760, bands=[(960, 1060), (1556, 1642), (1815, 1905)]),     # the town's north end, s0 -> s1 (rails, road), s1's band edge
    'w2': dict(top=2800, bands=[(2900, 2990), (3705, 3815), (3995, 4090)]),   # the tailings dam, the airstrip / hangar, s3's band edge
}
D = pf.WORK + '/repair'

def window(loop, w):
    return loop[(WINDOWS[w]['top'] + np.arange(WH)) % H]

def prepare(w, loop):
    os.makedirs(D, exist_ok=True)
    # the MATERIAL reference is Port Halvard (Frost v2) itself, the same planet: its snow drifts, river ice and open water, rock and conifers
    # (the user, 2026-11-30: backdrops of one world look like they are from the same planet)
    ph = Image.open(os.path.normpath(HERE + '/../../../Backgrounds/Resources/Worlds/Frost/Backdrop3/v2/mid.png')).convert('RGB')
    ref = Image.new('RGB', (1344, 448))
    for i, (x, y) in enumerate(((448, 2550), (0, 900), (300, 2950))): ref.paste(ph.crop((x, y, x + 448, y + 448)), (i * 448, 0))
    ref.save(D + '/style.png')
    win = window(loop, w).astype(float)
    blur = gaussian_filter(win, (7, 7, 0))
    for b0, b1 in WINDOWS[w]['bands']:
        r0, r1 = b0 - WINDOWS[w]['top'], b1 - WINDOWS[w]['top']
        win[r0:r1] = blur[r0:r1]
    Image.fromarray(win.round().astype(np.uint8)).resize((1024, 1536), Image.LANCZOS).save(f'{D}/{w}_in.png')
    bands = ', '.join('%d..%d' % (round((b0 - WINDOWS[w]['top']) * 1536 / WH), round((b1 - WINDOWS[w]['top']) * 1536 / WH)) for b0, b1 in WINDOWS[w]['bands'])
    open(f'{D}/{w}.md', 'w').write(
        "You are repairing a finished piece of top-down pixel-art game background (a snowy abandoned mining settlement seen from straight above).\n"
        f"Image 1 ({D}/{w}_in.png) is the finished painting, 1024 x 1536. It is correct everywhere EXCEPT a few horizontal strips that are BLURRED "
        f"(rows {bands}, counted from the top): those strips were damaged at a stitching join.\n"
        "Repaint ONLY the blurred strips, in exactly the same crisp, gritty, muted pixel-art style as the sharp parts around them (image 2 is Port "
        "Halvard, this world's reference ground: match its snow, ice, open water and rock materials, colours and texture scale). Every linear feature must run on through each strip continuously in POSITION, WIDTH and ANGLE, joining the sharp art "
        "above to the sharp art below: the railway tracks (both rails and sleepers), the roads and their double tracks, the river banks and the "
        "ice's pressure crack, the stream, the power line and its pylons, fences, ski tracks, the runway's edges, tree lines and scrub. A building "
        "cut by a strip is completed as ONE building whose walls line up with its parts above and below; do not add new buildings, vehicles, "
        "pits or objects. No visible horizontal line or change of texture at a strip's edges.\n"
        "Everything outside the blurred strips must stay EXACTLY as it is: same pixels, same positions (do not shift, scale or re-frame the image).\n"
        f"Paint ONE opaque PORTRAIT image, 1024 wide by 1536 high, and save it to the exact output path.\nOutput: write the final PNG to {D}/{w}.png\n")
    return [f'{D}/{w}_in.png', D + '/style.png']

def run(w, loop):
    refs = prepare(w, loop)
    if os.path.exists(f'{D}/{w}.png'): print('exists', w); return
    r = subprocess.run([pf.REPO + '/scripts/codex-art.sh', D, f'{D}/{w}.md', f'{D}/{w}.last'] + refs, stdout=open(f'{D}/{w}.log', 'w'), stderr=subprocess.STDOUT)
    print('repair', w, 'rc', r.returncode, 'ok' if os.path.exists(f'{D}/{w}.png') else 'NO OUTPUT', flush=True)

def shift_of(a, b, mask):
    """integer (dy, dx) that best lays b over a on the masked (kept) rows: a small exhaustive search on the grey levels"""
    ga, gb = a.mean(-1), b.mean(-1); best = (1e18, 0, 0)
    for dy in range(-8, 9):
        for dx in range(-8, 9):
            sb = np.roll(np.roll(gb, dy, 0), dx, 1); e = (((ga - sb) ** 2)[mask][:, 12:-12]).mean()
            if e < best[0]: best = (e, dy, dx)
    return best[1], best[2], best[0]

def apply(w, loop):
    win = window(loop, w).astype(float) / 255
    out = np.asarray(Image.open(f'{D}/{w}.png').convert('RGB').resize((W, WH), Image.LANCZOS)).astype(float) / 255
    keep = np.ones(WH, bool)
    for b0, b1 in WINDOWS[w]['bands']: keep[b0 - WINDOWS[w]['top'] - 40:b1 - WINDOWS[w]['top'] + 40] = False
    dy, dx, e = shift_of(win, out, keep); out = np.roll(np.roll(out, dy, 0), dx, 1)
    print(w, 'registered by', dy, dx, 'rms %.4f' % np.sqrt(e))
    new = win.copy(); O = 28
    for b0, b1 in WINDOWS[w]['bands']:
        r0, r1 = b0 - WINDOWS[w]['top'], b1 - WINDOWS[w]['top']
        seg = out[r0 - O:r1 + O].copy()
        # top join: the loop above, the repaint below; bottom join: the repaint above, the loop below (min-difference seams, multi-band)
        mt, yt, _ = stitch.seam(win[r0 - O:r0 + 4], out[r0 - O:r0 + 4])
        mt = (np.arange(O + 4)[:, None] < yt[None, :]).astype(float)
        seg[:O + 4] = stitch.bands(win[r0 - O:r0 + 4], out[r0 - O:r0 + 4], mt, sigmas=(1.5, 3, 6))
        mb, yb, _ = stitch.seam(out[r1 - 4:r1 + O], win[r1 - 4:r1 + O])
        mb = (np.arange(O + 4)[:, None] < yb[None, :]).astype(float)
        seg[-(O + 4):] = stitch.bands(out[r1 - 4:r1 + O], win[r1 - 4:r1 + O], mb, sigmas=(1.5, 3, 6))
        new[r0 - O:r1 + O] = seg
    loop = loop.copy(); loop[(WINDOWS[w]['top'] + np.arange(WH)) % H] = (new * 255).round().astype(np.uint8)
    return loop

def touch_up(loop, stitched):
    """what a repaint lost and the story needs back, copied from the stitched (pre-repair) art at the same texels: w2 dropped the
    airstrip's windsock off its pole (the pole stayed, 338,3797..3830), and w1 painted a SECOND adit portal on the slope west of the haul
    road (255,1618): the mine has one adit, at the stream's source (270,1817), so the slope there goes back to its stitched rock and scree"""
    loop = loop.copy().astype(float); st = stitched.astype(float)
    yy, xx = np.mgrid[1540:1700, 180:330]
    m = gaussian_filter((((xx - 255) / 42.) ** 2 + ((yy - 1618) / 36.) ** 2 < 1).astype(float), 3)[..., None]
    loop[1540:1700, 180:330] = st[1540:1700, 180:330] * m + loop[1540:1700, 180:330] * (1 - m)
    y0, y1, x0, x1 = 3796, 3814, 339, 365
    m = np.zeros((y1 - y0, x1 - x0)); m[2:-2, 2:-2] = 1; m = gaussian_filter(m, 1.)[..., None]
    loop[y0:y1, x0:x1] = st[y0:y1, x0:x1] * m + loop[y0:y1, x0:x1] * (1 - m)
    return loop.round().astype(np.uint8)

if __name__ == '__main__':
    if sys.argv[1] == 'all':   # the whole repair from the stitched loop: w1, w2, then the touch-up
        S = np.asarray(Image.open(pf.WORK + '/frost3/loop.png').convert('RGB'))
        L = touch_up(apply('w2', apply('w1', S)), S)
        Image.fromarray(L).save(sys.argv[2]); print('wrote', sys.argv[2]); sys.exit()
    cmd, w = sys.argv[1], sys.argv[2]
    src = sys.argv[3] if len(sys.argv) > 3 else pf.WORK + '/frost3/loop.png'
    loop = np.asarray(Image.open(src).convert('RGB'))
    if cmd == 'prepare': print(prepare(w, loop))
    elif cmd == 'run': run(w, loop)
    elif cmd == 'apply': Image.fromarray(apply(w, loop)).save(sys.argv[4]); print('wrote', sys.argv[4])
