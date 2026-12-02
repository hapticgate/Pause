"""Tide v3 (The Drowned Harbour City): the MOORED GUN BARGES (2026-11-30, user-approved). The bay and the lagoon (rows ~3250 round the
wrap to ~350) had no deck, so a low pass opening over the open water went up to ~26 s with no cannon in view. Story: the scavenger crews
moor a few armed barges out there -- rusty flat steel barges, a gun platform (an empty ring: the low pass's cannon stands in it) and
crates on deck, tied to the east breakwater and to old pilings in the roadstead. Five, alternating sides of the shipping channel (kept
clear: it is the harbour's road), spaced so every travel offset opens with a cannon in view (gun_ground.py replay: 0 passes over 2 s).
Each barge is painted INTO the tile by Codex (one crop each, the pre-finish loop at 2x, a red box where the deck goes: the painter makes
the barge, its contact shadow and the lapping ring and blends the water), then pixel.py finishes the loop as before.
    python3 barges.py prep <pre-finish loop.png> <workdir>       # crop_k.png, box_k.png, barge_k.md per barge
    python3 barges.py run <workdir> [k ...]                      # Codex (scripts/codex-art.sh)
    python3 barges.py merge <pre-finish loop.png> <workdir> <out.png>
    python3 barges.py guns                                        # the barge gun discs, for guns.py
DATA: data.py imports BARGES: the deck box is mask C (Deck: the cannons' story ground) and a keep-out disc 'barge' (no dealt piece on it;
a COVER kind in gun_ground.py, the painted place itself)."""
import os, sys, subprocess, numpy as np
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(HERE + '/../../../../../..')
# (x, y) deck centre in tile texels (896 x 4096, y down, wraps); the deck box DW x DH; the gun disc r; the keep-out disc r
BARGES = [(600, 3390, 'moored inside the east breakwater, on the docklands shallows'),
          (240, 3720, 'off the west mole head, on the roadstead'),
          (640, 3900, 'at old pilings in the roadstead, east of the channel'),
          (250, 4060, 'at old pilings in the roadstead, west of the channel'),
          (620, 170, 'in the lagoon off the delta, east of the channel')]
DW, DH, GUN_R, KEEP_R = 98, 84, 44, 70
C, K = 160, 2                  # the crop's half size (texels) round each barge, the upscale for Codex
PROMPT = """You are ADDING one small object to a finished game-art ground painting for "Pause", a vertical phone-portrait 2D shooter (TIDE world,
"The Drowned Harbour City": an old port city drowned by the sea, seen straight down from very high, north up, light from the upper left).

Image 1 (crop.png in the working directory, {w} x {w} pixels) is a piece of the painting: {where}. Image 2 is the same piece with a RED
BOX: that is exactly where the new object goes.

TASK: write ONE new PNG, barge.png, in the working directory, exactly {w} x {w} pixels: image 1 with ONE MOORED GUN BARGE painted in, its
flat deck filling the red box ({bw} x {bh} pixels, the box's long side across): a rusty flat steel scavenger barge, a raised round GUN
PLATFORM in the middle of the deck (a steel ring with sandbags, EMPTY: no gun in it), a few ammo crates and a tarp at the deck's edges, a
rail, rust streaks; mooring lines from its corners {moor}. A dark contact shadow on the water to its lower right, a thin ring of lapping
foam round its hull. Everything outside a margin of about 20 pixels round the box stays EXACTLY as in image 1 (the same water, the same
waves, the same tone). Same art as image 1: crisp hi-res pixel art, hard-edged pixel clusters on a small pixel grid (about 2 x 2 output
pixels), Tide's palette (rust, wet steel grey, weathered timber, green-black sea, thin white-mint foam), NO blur, NO soft airbrush, no
black outlines. No red box in the output. HARD NO: text, labels, people, animals, frame, border, pink, magenta, purple, a second barge,
any boat under way. Do not edit any other file."""

def box(k):
    x, y, _ = BARGES[k]; return x - DW // 2, y - DH // 2, x + DW // 2, y + DH // 2

def crop(a, x, y):
    H, W = a.shape[:2]; rows = np.arange(y - C, y + C) % H; cols = np.clip(np.arange(x - C, x + C), 0, W - 1)
    return a[rows][:, cols], rows, cols

def prep(src, wd):
    os.makedirs(wd, exist_ok=True)
    a = np.asarray(Image.open(src).convert('RGB'))
    for k, (x, y, where) in enumerate(BARGES):
        c, _, _ = crop(a, x, y)
        im = Image.fromarray(c).resize((2 * C * K, 2 * C * K), Image.LANCZOS); im.save(f'{wd}/crop_{k}.png')
        b = im.copy(); d = ImageDraw.Draw(b)
        d.rectangle([(C - DW // 2) * K, (C - DH // 2) * K, (C + DW // 2) * K, (C + DH // 2) * K], outline=(255, 0, 0), width=4); b.save(f'{wd}/box_{k}.png')
        moor = 'to the breakwater beside it' if 'breakwater' in where or 'mole' in where else 'to a few old timber pilings beside it (paint the pilings)'
        open(f'{wd}/barge_{k}.md', 'w').write(PROMPT.format(w=2 * C * K, where=where, bw=DW * K, bh=DH * K, moor=moor).replace('crop.png', f'crop_{k}.png').replace('barge.png', f'barge_{k}.png'))

def run(wd, *ks):
    for k in (ks or range(len(BARGES))):
        k = int(k)
        if os.path.exists(f'{wd}/barge_{k}.png'): print(k, 'exists'); continue
        r = subprocess.run([REPO + '/scripts/codex-art.sh', wd, f'{wd}/barge_{k}.md', f'{wd}/barge_{k}.last', f'{wd}/crop_{k}.png', f'{wd}/box_{k}.png'],
                           stdout=open(f'{wd}/barge_{k}.log', 'w'), stderr=subprocess.STDOUT)
        print(k, 'rc', r.returncode, 'ok' if os.path.exists(f'{wd}/barge_{k}.png') else 'NO OUTPUT', flush=True)

def merge(src, wd, out):
    """each barge crop goes back where the painter CHANGED it (it keeps the water outside texel for texel: what differs is the barge, its
    shadow, its foam and its mooring lines), dilated and feathered 3 texels; nothing beyond the crop's 'about 20 px' brief is taken far
    from the deck (an ellipse 3x the deck caps it)"""
    from scipy import ndimage as nd
    a = np.asarray(Image.open(src).convert('RGB')).astype(float)
    for k, (x, y, _) in enumerate(BARGES):
        c, rows, cols = crop(a, x, y)
        b = np.asarray(Image.open(f'{wd}/barge_{k}.png').convert('RGB').resize((2 * C, 2 * C), Image.LANCZOS)).astype(float)
        yy, xx = np.mgrid[0:2 * C, 0:2 * C]
        cap = np.hypot((xx - C) / (1.5 * DW + 40), (yy - C) / (1.5 * DH + 40)) < 1
        ch = (np.abs(b - c).max(-1) > 14) & cap
        ch |= np.hypot((xx - C) / (DW / 2 + 10), (yy - C) / (DH / 2 + 10)) < 1
        w = np.clip(nd.gaussian_filter(nd.binary_dilation(ch, iterations=3).astype(float), 1.5), 0, 1)[..., None]
        n = c * (1 - w) + b * w
        for i, r in enumerate(rows): a[r, cols] = n[i]
    Image.fromarray(np.clip(a, 0, 255).round().astype(np.uint8)).save(out)

def guns():
    return [('barge', x, y, GUN_R) for x, y, _ in BARGES]

if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'prep': prep(*sys.argv[2:4])
    elif cmd == 'run': run(sys.argv[2], *sys.argv[3:])
    elif cmd == 'merge': merge(*sys.argv[2:5])
    elif cmd == 'guns': print(guns())
