"""Tide v1 / v4 (The Hollin Bank, and its night: v4's mid is a byte copy of v1's): the GUN STACKS (2026-11-30, the user's decision).
The loop is open sea but for the Sandbank, so a low pass had nowhere to stand its cannons. Story: a broken line of lone sea stacks -- old drowned
headland rock left standing on the shelf as the sea rose -- break the surface along the shelf west of the current seam, inshore and on the lip of the break; an old war-time
gun emplacement (a cracked concrete pad with an empty round gun pit) was cast on each flat top, and the low pass's cannon stands in it.
Each stack is painted INTO the tile by Codex (one crop each from the pre-finish loop at 2x, a red box where the flat top goes: the painter
makes the stack, its surf ring, wet dark waterline and spray, and keeps the sea texel for texel), merged back only where it changed, then
the loop is finished with Tide's palette and ONLY the stacks' pixels are taken into the installed mid (the rest stays bit for bit, so the
live overlays are unchanged).
    python3 rocks.py prep <pre-finish loop.png> <workdir>
    python3 rocks.py run <workdir> [k ...]                     # Codex (scripts/codex-art.sh, the lock)
    python3 rocks.py merge <pre-finish loop.png> <workdir> <out.png> <changed-mask.png>
DATA (wild_alive.py imports ROCKS): each flat top's box is mask C (Deck: the cannons' story ground); a keep-out disc 'rock' (no dealt
piece on it; a COVER kind in gun_ground.py: the painted place itself); one gun disc on each top in backdrop_story_v<n>~/guns.py."""
import os, sys, subprocess, numpy as np
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(HERE + '/../../../../../..')
# (x, y) flat-top centre in tile texels (896 x 4096, y down, wraps), where it stands
ROCKS = [(232, 300, 'on the shelf south of the canyon head'),
         (212, 1010, 'on the shelf where it narrows towards the Hollin Bank'),
         (246, 1600, 'on the shelf inshore of the Hollin Bank'),
         (236, 2170, 'on the shelf in the lee of the Hollin Bank'),
         (214, 2720, 'on the shelf inshore of the long current seam'),
         (232, 3850, 'on the shelf south of the Sandbank'),
         # the second set (2026-12-01): six were not enough for 2+ cannons a pass and a <= 2 s opening at every travel offset
         # (story_sketch/gun_ground.py replay); the rest of the drowned headland's line, inshore (x 170) and on the lip of the break (x 270..330)
         (170, 4, 'on the inshore shelf south of the canyon head'),
         (170, 484, 'on the inshore shelf north of the canyon head'),
         (330, 1140, 'on the lip of the shelf break where the shelf narrows'),
         (170, 1356, 'on the inshore shelf where it narrows towards the Hollin Bank'),
         (170, 1756, 'on the inshore shelf beside the Hollin Bank'),
         (170, 1932, 'on the inshore shelf in the lee of the Hollin Bank'),
         (330, 2316, 'on the lip of the shelf break below the Hollin Bank'),
         (270, 2884, 'on the lip of the shelf break by the long current seam'),
         (330, 3644, 'on the lip of the shelf break south of the Sandbank')]
TW, TH, GUN_R, KEEP_R = 100, 88, 44, 80            # the flat top TW x TH; the gun disc; the keep-out disc (the whole stack and its surf)
C, K = 160, 2
PROMPT = """You are ADDING one natural object to a finished game-art ground painting for "Pause", a vertical phone-portrait 2D shooter
(TIDE world, "The Hollin Bank": open sea over the edge of a continental shelf, seen straight down from very high, north up, light from
the upper left; one long swell rolls in from the south-south-west).

Image 1 ({w} x {w} pixels) is a piece of the painting: the jade shelf water {where}. Image 2 is the same piece with a RED BOX: that is
exactly where the new object's FLAT TOP goes.

TASK: write ONE new PNG in the working directory, exactly {w} x {w} pixels, named {out}: image 1 with ONE LONE SEA STACK painted in -- a
pinnacle of dark weathered rock rising sheer out of the sea, its FLAT TOP filling the red box ({bw} x {bh} pixels). Seen from straight
above: the flat top is a cracked old CONCRETE GUN EMPLACEMENT cast on the rock -- a grey weathered pad with a round, EMPTY gun pit in the
middle (a low ring wall, no gun in it), a few rust stains and bird droppings; round the pad, seen STRAIGHT DOWN (no perspective, no tall side wall: the flanks show only as a ring about 15-25 pixels wide all round the pad), the stack's rough rock flanks (dark slate and
brown-grey, a lit upper-left edge, shadowed lower-right faces, ledges and cracks). At the waterline: a DARK WET band of rock, then a
ragged ring of white SURF FOAM round the whole base, heaviest on the south-south-west side where the swell hits, a little SPRAY flecking
off it, and a short calm lee slick to the north-north-east. Everything outside a margin of about 30 pixels round the stack and its foam
stays EXACTLY as in image 1 (the same water, the same swell, the same tone). Same art as image 1: crisp hi-res pixel art, hard-edged pixel
clusters on a small pixel grid (about 2 x 2 output pixels), Tide's palette (green-black and jade sea, thin white-mint foam, dark slate
rock, weathered concrete grey), NO blur, NO soft airbrush, no black outlines. No red box in the output. HARD NO: text, labels, people,
animals, birds, boats, buildings other than the low concrete pad, a gun, frame, border, pink, magenta, purple, a second stack.
Do not edit any other file."""

def box(k):
    x, y, _ = ROCKS[k]; return x - TW // 2, y - TH // 2, x + TW // 2, y + TH // 2

def crop(a, x, y):
    H, W = a.shape[:2]; rows = np.arange(y - C, y + C) % H; cols = np.clip(np.arange(x - C, x + C), 0, W - 1)
    return a[rows][:, cols], rows, cols

def prep(src, wd):
    os.makedirs(wd, exist_ok=True)
    a = np.asarray(Image.open(src).convert('RGB'))
    for k, (x, y, where) in enumerate(ROCKS):
        c, _, cols = crop(a, x, y)
        im = Image.fromarray(c).resize((2 * C * K, 2 * C * K), Image.NEAREST); im.save(f'{wd}/crop_{k}.png')
        b = im.copy(); d = ImageDraw.Draw(b)
        x0 = (x - TW // 2 - cols[0]) * K; y0 = (C - TH // 2) * K
        d.rectangle([x0, y0, x0 + TW * K, y0 + TH * K], outline=(255, 0, 0), width=4); b.save(f'{wd}/box_{k}.png')
        open(f'{wd}/rock_{k}.md', 'w').write(PROMPT.format(w=2 * C * K, where=where, bw=TW * K, bh=TH * K, out=f'rock_{k}.png'))

def run(wd, *ks):
    sh = os.environ.get('CODEX_ART', REPO + '/scripts/codex-art.sh')
    for k in (ks or range(len(ROCKS))):
        k = int(k)
        if os.path.exists(f'{wd}/rock_{k}.png'): print(k, 'exists'); continue
        r = subprocess.run([sh, wd, f'{wd}/rock_{k}.md', f'{wd}/rock_{k}.last', f'{wd}/crop_{k}.png', f'{wd}/box_{k}.png'],
                           stdout=open(f'{wd}/rock_{k}.log', 'w'), stderr=subprocess.STDOUT)
        print(k, 'rc', r.returncode, 'ok' if os.path.exists(f'{wd}/rock_{k}.png') else 'NO OUTPUT', flush=True)

def merge(src, wd, out, mask_out):
    """each stack crop goes back where the painter CHANGED it (dilated, feathered 3 texels), capped to an ellipse round the stack"""
    from scipy import ndimage as nd
    a = np.asarray(Image.open(src).convert('RGB')).astype(float); M = np.zeros(a.shape[:2])
    for k, (x, y, _) in enumerate(ROCKS):
        c, rows, cols = crop(a, x, y)
        b = np.asarray(Image.open(f'{wd}/rock_{k}.png').convert('RGB').resize((2 * C, 2 * C), Image.LANCZOS)).astype(float)
        yy, xx = np.mgrid[0:2 * C, 0:2 * C]; cx = x - cols[0]
        cap = np.hypot((xx - cx) / (TW * .5 + 70), (yy - C) / (TH * .5 + 70)) < 1
        ch = (np.abs(b - c).max(-1) > 14) & cap
        ch |= np.hypot((xx - cx) / (TW / 2 + 10), (yy - C) / (TH / 2 + 10)) < 1
        w = np.clip(nd.gaussian_filter(nd.binary_dilation(ch, iterations=3).astype(float), 1.5), 0, 1) * cap
        n = c * (1 - w[..., None]) + b * w[..., None]
        for i, r in enumerate(rows): a[r, cols] = n[i]; M[r, cols] = np.maximum(M[r, cols], w[i])
    Image.fromarray(np.clip(a, 0, 255).round().astype(np.uint8)).save(out)
    Image.fromarray((M * 255).round().astype(np.uint8)).save(mask_out)

def take(mid, refin, mask, out):
    """only the stack texels (merge mask > 0) of a refinished loop go into a copy of the installed mid"""
    a = np.asarray(Image.open(mid).convert('RGB')); b = np.asarray(Image.open(refin).convert('RGB'))
    t = np.asarray(Image.open(mask)) > 0
    o = a.copy(); o[t] = b[t]; Image.fromarray(o).save(out)
    print('took', int(t.sum()), 'stack texels into', out)

def guns():
    return [('rock', x, y, GUN_R) for x, y, _ in ROCKS]

if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'prep': prep(*sys.argv[2:4])
    elif cmd == 'run': run(sys.argv[2], *sys.argv[3:])
    elif cmd == 'merge': merge(*sys.argv[2:6])
    elif cmd == 'take': take(*sys.argv[2:6])
    elif cmd == 'guns': print(guns())
