"""Repaint one long VERTICAL edge of a stitched loop with Codex, window by window down the whole tile: where the plan drew a boundary
as a ruler-straight line (Desert v3's lunette dune field against the playa) and the paint followed it. Each 896 x 672 window (560 rows
apart, so every row lies inside one window's interior) is handed to the model as finished art with the flaw named; only its column strip
x0..x1 comes back, joined to the loop by stitch's multi-band join (the window's top and bottom 24 rows and everything outside the strip
kept). Windows run in order on the loop as already repaired, so each one continues the edge its predecessor drew (the last one wraps
onto the first).
    WORK=<dir> python3 wild_edgefix.py <key> <x0> <x1> "<note>"     -> WORK/<key>/edge/edge_<top>.png (the windows, 896 x 672)
wild_install's stitch replays the saved windows (EDGE) after its band fixes, so the loop is rebuilt deterministically."""
import os, sys, subprocess, numpy as np
from PIL import Image
import wild_paint as wp

WIN, STEP, KEEP = 672, 560, 24

def tops(): return list(range(0, 4096, STEP))

def apply(a, top, x0, x1, win):
    """paste one repainted window's column strip into the loop a (uint8, 4096 x 896 x 3)"""
    import stitch as st
    rows = [(top + r) % 4096 for r in range(WIN)]
    A = a[rows].astype(float) / 255; B = win.astype(float) / 255
    m = np.ones((WIN, 896)); m[KEEP:WIN - KEEP, x0 + 12:x1 - 12] = 0
    a[rows] = (st.bands(A, B, m) * 255).round().astype(np.uint8)
    return a

def window(key, top):
    f = f'{wp.WORK}/{key}/edge/edge_{top}.png'
    return np.asarray(Image.open(f).convert('RGB').resize((896, WIN), Image.LANCZOS)) if os.path.exists(f) else None

def prompt(key, top, x0, x1, note):
    c = wp.WORLDS[key]; d = f'{wp.WORK}/{key}/edge'
    pa, pb = round(100 * x0 / 896), round(100 * x1 / 896)
    extra = (f"\n\nTHE JOB: reference image 1 is a finished painting with ONE flaw: in the vertical strip from {pa} percent to {pb} percent of its "
             "WIDTH, a boundary between two kinds of ground was drawn as a ruler-straight vertical line, which nature never makes. Repaint ONLY that "
             f"vertical strip so the boundary becomes natural; KEEP everything left of {pa} percent and right of {pb} percent, and the top and bottom "
             "few rows, EXACTLY as shown, pixel for pixel, same place, same scale, same tone. Do not invent new features (no water, no road, no "
             "objects). " + note)
    p = (f"You are repairing ONE strip of a game-art ground painting for \"Pause\", a vertical phone-portrait 2D shooter. {c['world']}.\n\n{wp.VIEW}{extra}\n\n"
         f"{wp.WILD}\n{c['dense']}\n\n{c['palette']}\n\n{wp.REF2}\n\n{wp.STYLE}\n\n{wp.NO}\n"
         f"Paint ONE opaque LANDSCAPE image, 1024 wide by 768 high (4:3), filled edge to edge, and save it to the exact output path at the end.\n"
         f"Output: write the final PNG to {d}/edge_{top}.png\n")
    open(f'{d}/edge_{top}.md', 'w').write(p)

if __name__ == '__main__':
    key, x0, x1, note = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), sys.argv[4]
    d = f'{wp.WORK}/{key}/edge'; os.makedirs(d, exist_ok=True)
    a = np.asarray(Image.open(f'{wp.WORK}/{key}/loop.png').convert('RGB')).copy()
    for top in tops():
        w = window(key, top)
        if w is None:
            rows = [(top + r) % 4096 for r in range(WIN)]
            Image.fromarray(a[rows]).resize((1024, 768), Image.LANCZOS).save(f'{d}/edge_{top}_plan.png')
            prompt(key, top, x0, x1, note)
            r = subprocess.run([wp.REPO + '/scripts/codex-art.sh', d, f'{d}/edge_{top}.md', f'{d}/edge_{top}.last',
                                f'{d}/edge_{top}_plan.png', f'{wp.WORK}/style_anchor.png'],
                               stdout=open(f'{d}/edge_{top}.log', 'w'), stderr=subprocess.STDOUT)
            print(key, 'edge', top, 'rc', r.returncode, flush=True)
            w = window(key, top)
            if w is None: print('NO OUTPUT', top, flush=True); sys.exit(1)
        a = apply(a, top, x0, x1, w)
    Image.fromarray(a).save(f'{d}/loop_edge.png'); print('done', key)
