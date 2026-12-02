"""Verdant v3 (The Swallowed City): the BRIDGE REPAINTS of the painted joins (2026-11-30 backdrop audit): y=1304, a full-width step where
section 3's bottom meets section 0 (the ring road's arcs, the cul-de-sac streets and the expressway jump at the cut, the tone steps), and
y=3609, downtown's south blocks cut off mid-building. One Codex pass over
a 400-row band round each join (the pre-finish tile, 2x), the plan's same rows as the map: repaint the middle so every road, ramp, rail and
the viaduct runs on unbroken and the tone is one; the band's top and bottom 90 rows are the hand-off and are kept. The result goes back over
rows Y0+70 .. Y1-70 with a 50-row feather (the kept rows stay the old art exactly), then pixel.py finishes the tile as before.
    python3 bridge.py prep <pre-finish tile.png> <workdir> [join row, 1304]   # band.png, plan_band.png, bridge.md, join.txt
    python3 bridge.py run <workdir>                             # Codex (scripts/codex-art.sh: one at a time)
    python3 bridge.py merge <pre-finish tile.png> <workdir> <out.png>"""
import os, sys, subprocess, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(HERE + '/../../../../../..')
HALF, K = 200, 2                    # the band: the join +- 200 rows; the upscale for Codex
JOINS = (1304, 3609)
ROLL = 2100                        # data.py's: the installed tile is the plan rolled down 2100 texels (the 1304 pass was cut from the
                                   # unrolled plan by mistake -- the painter followed image 1 and the result was checked by eye)

def band(wd): j = int(open(wd + '/join.txt').read()); return j, j - HALF, j + HALF
PROMPT = """You are REPAIRING one strip of a finished game-art ground painting for "Pause", a vertical phone-portrait 2D shooter (VERDANT world,
"The Swallowed City": an abandoned city swallowed by jungle, seen straight down from very high, north up).

Image 1 (band.png in the working directory, {w} x {h} pixels) is the strip as it is now. It was stitched from two paintings and the join runs
straight across its MIDDLE (at about row {mid}): above and below the join the ring road's curved arcs, the small residential streets with their
turning circles, the railway, the expressway, the city blocks and their buildings do NOT line up (some are cut off at the line), and the tone jumps.
Image 2 is the flat colour-coded PLAN (a map, not art) of exactly this strip: it shows where every road, ramp, rail and the expressway runs.

TASK: write ONE new PNG, bridge.png, in the working directory, exactly {w} x {h} pixels: the same strip with the join HEALED. Keep the top {keep}
rows and the bottom {keep} rows essentially as they are (they meet the rest of the painting). Repaint the middle so that every road, arc, street,
turning circle, the railway and the expressway runs on UNBROKEN from the top part into the bottom part along the plan's lines, every building
the cut runs through is ONE whole building (or a whole ruin), the jungle is one continuous forest across the old cut, and nothing shows where
the join was (no straight line, no tone step, no half buildings).
Same art: crisp hi-res pixel art, hard-edged pixel clusters, the same greens, concrete and rust as image 1, the same scale (a house roof 14 to 24
pixels at this size x{k}), the same light from the upper left. No new landmarks; small overgrown ruins like those already there are fine.
HARD NO: horizon, sky, clouds, fog, people, animals, text, labels, frame, border, watermark, pink, magenta, purple. Do not edit any other file."""

def prep(src, wd, join='1304'):
    os.makedirs(wd, exist_ok=True); open(wd + '/join.txt', 'w').write(str(int(join))); J, Y0, Y1 = band(wd)
    a = Image.open(src).convert('RGB').crop((0, Y0, 896, Y1)); a = a.resize((896 * K, (Y1 - Y0) * K), Image.LANCZOS); a.save(wd + '/band.png')
    p = Image.fromarray(np.roll(np.asarray(Image.open(HERE + '/plan.png').convert('RGB')), ROLL, axis=0)).crop((0, Y0, 896, Y1)).resize((896 * K, (Y1 - Y0) * K), Image.NEAREST); p.save(wd + '/plan_band.png')
    open(wd + '/bridge.md', 'w').write(PROMPT.format(w=896 * K, h=(Y1 - Y0) * K, mid=(J - Y0) * K, keep=90 * K, k=K))

def run(wd):
    if os.path.exists(wd + '/bridge.png'): print('exists'); return
    r = subprocess.run([REPO + '/scripts/codex-art.sh', wd, wd + '/bridge.md', wd + '/bridge.last', wd + '/band.png', wd + '/plan_band.png'],
                       stdout=open(wd + '/bridge.log', 'w'), stderr=subprocess.STDOUT)
    print('rc', r.returncode, 'ok' if os.path.exists(wd + '/bridge.png') else 'NO OUTPUT')

def merge(src, wd, out):
    J, Y0, Y1 = band(wd)
    a = np.asarray(Image.open(src).convert('RGB')).astype(float)
    b = np.asarray(Image.open(wd + '/bridge.png').convert('RGB').resize((896, Y1 - Y0), Image.LANCZOS)).astype(float)
    old = a[Y0:Y1]
    # the painter's tone drifts: match the new band's mean and spread per channel to the old band's kept rows
    keep = np.r_[0:90, Y1 - Y0 - 90:Y1 - Y0]
    for c in range(3):
        b[..., c] = (b[..., c] - b[keep, :, c].mean()) / max(b[keep, :, c].std(), 1e-3) * old[keep, :, c].std() + old[keep, :, c].mean()
    # ...and its hot colours: the painter's rust comes back louder (orange girders); each texel's chroma is mapped through the two
    # bands' chroma quantiles, so the new band carries the old one's spread of saturation
    def chroma(x): return x.max(-1) - x.min(-1)
    co, cn = chroma(old), chroma(b); q = np.linspace(0, 100, 101)
    target = np.interp(cn, np.percentile(cn, q), np.percentile(co, q)); lum = (b * [.2126, .7152, .0722]).sum(-1, keepdims=True)
    b = np.clip(lum + (b - lum) * (target / np.maximum(cn, 1e-3))[..., None], 0, 255)
    y = np.arange(Y1 - Y0)[:, None, None]
    w = np.clip(np.minimum(y - 70, (Y1 - Y0 - 70) - y) / 50., 0, 1)
    a[Y0:Y1] = old * (1 - w) + b * w
    Image.fromarray(np.clip(a, 0, 255).round().astype(np.uint8)).save(out)

if __name__ == '__main__':
    {'prep': prep, 'run': run, 'merge': merge}[sys.argv[1]](*sys.argv[2:])
