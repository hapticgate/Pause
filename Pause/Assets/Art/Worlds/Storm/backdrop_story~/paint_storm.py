"""Storm deck REPAINT (2026-11-30, user-approved: "yea please lets make it great"): the four cloud decks, painted soft and airbrushed in r3,
repainted as crisp pixel art in the anchors' rendering (Frost v2 Port Halvard, Ember v2 Forge City), keeping each layout's composition
(bright banks, dark lanes, the violet-lit lightning canyons) and its six painted sites at their exact texels.

Sections: four per layout, each 1024 x 1536 TEXELS painted 1:1 (no resample): tile columns -64 .. 960 (the loop wraps across, so both side
margins are painted twice and joined on min-difference seams, stitch_storm.py) and rows start .. start + 1536, starts 0 / 1024 / 2048 / 3072
(512-row overlaps, the last one wrapping to the top).
  image 1  the GUIDE: the r3 tile in that framing, the props' own pixels (sites.py masks) diffused over with the cloud round them (they are
           pasted back afterwards), and every finished neighbour's overlap rows pasted in (the painter keeps those exactly);
  image 2  the RENDERING reference: 1:1 crops of the two anchors only (never Storm's own soft art);
  image 3  (v2, v3, v4) the MATERIAL reference: 1:1 crops of the finished, approved v1 repaint (material_v1.png). User rule 2026-11-30: "we
           do want the backdrops from the same worlds to look like they are from the same planet": one cloud palette, one cloud material,
           one light direction (upper left), one texture scale for all four; v3 is that same palette graded darker.
    python3 paint_storm.py <v>:<k> [...]      (runs scripts/codex-art.sh one at a time; an existing s<k>.png is kept)"""
import os, sys, json, subprocess, numpy as np
from PIL import Image
from scipy import ndimage as nd
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sites
REPO = os.path.normpath(HERE + '/../../../../../..')
WORK = os.environ.get('STORM_WORK', '/tmp/storm_paint')
W, H = 896, 4096
OW, OH, MX = 1024, 1536, 64
STARTS = [0, 1024, 2048, 3072]
STYLE_REF = os.environ.get('STORM_STYLE', WORK + '/style_anchors.png')
MATERIAL_REF = WORK + '/material_v1.png'          # built from the finished v1 sections (material_ref below) before v2 / v4 / v3 are painted

def material_ref():
    """four 512 x 768 1:1 crops of the finished v1 sections (a bright bank, a dark lane, a violet canyon, a streaked edge), 1024 x 1536"""
    d = f'{WORK}/v1'
    secs = [np.asarray(Image.open(f'{d}/s{k}.png').convert('RGB')) for k in range(4)]
    picks = [(0, 64, 0), (1, 448, 384), (2, 64, 700), (3, 448, 300)]           # (section, x, y): spread over the deck
    out = np.zeros((1536, 1024, 3), np.uint8)
    for n, (k, x, y) in enumerate(picks):
        out[(n // 2) * 768:(n // 2 + 1) * 768, (n % 2) * 512:(n % 2 + 1) * 512] = secs[k][y:y + 768, x:x + 512]
    Image.fromarray(out).save(MATERIAL_REF)

DECK = {
    1: "THE BANDED DECK: long wind-sheared cloud BANKS running diagonally from the upper left to the lower right, broken and braided, with eddies "
       "curling off their edges; between the bright banks lie DARK SLATE LANES (downdrafts) where the deck sinks into shadow. Along the banks the "
       "cloud heaps up into lumpy cumulus tops lit softly from the upper left; deep inside a few of the brightest banks a cool VIOLET-WHITE "
       "lightning glow lights the cloud from within (where image 1 shows it).",
    2: "THE THUNDERHEAD FIELD: a crowded field of towering cumulonimbus TOPS seen from straight above: big lumpy cauliflower crowns, each built "
       "of many smaller rounded turrets, bright on their upper-left faces and falling into deep blue-grey shadow on the lower right; narrow DARK "
       "CANYONS between the towers; in some canyons a cool VIOLET-WHITE lightning glow lights the towers' flanks from below (where image 1 shows it).",
    3: "THE NIGHT SIDE: the same storm deck at NIGHT: very dark, blue-black and deep slate; the cloud forms are read only by faint cool rim light "
       "on their tops and by the LIGHTNING: a few cells glow VIOLET-WHITE from inside and spill their light over the turrets round them (where "
       "image 1 shows it). Most of the deck lies in near darkness, but it is still cloud with form everywhere, never flat black.",
    4: "THE GUST-FRONT: ragged, broken SHELF-CLOUD EDGES running roughly from the upper left to the lower right, exactly where image 1 "
       "has its brighter cloud masses; each edge is a torn, lumpy, irregular rim of cumulus turrets on its upper-left side, and behind it "
       "(downwind, lower right) the cloud is combed into broken streaks and sinks into a darker, rain-shadowed trough. The edges are "
       "IRREGULAR natural cloud, NOT arcs: never concentric rings, never parallel curved stripes, never a rainbow or fingerprint pattern, "
       "never a straight dark slot. A few cells in the edges glow VIOLET-WHITE from inside (where image 1 shows it).",
}

def guide_src(v):
    """the r3 tile with the props' own pixels diffused over by the cloud round them (they come back unchanged after the paint)"""
    a = sites.tile(v); m = sites.mask(v)
    m = nd.binary_dilation(m, iterations=3)
    b = a.copy(); known = ~m
    # diffusion fill: repeated normalised blurs from the known pixels inwards
    acc = np.where(known[..., None], a, 0.); wgt = known.astype(float)
    for s in (2, 4, 8, 16, 32):
        ac = np.stack([nd.gaussian_filter(acc[..., c], s, mode='wrap') for c in range(3)], -1); wg = nd.gaussian_filter(wgt, s, mode='wrap')
        fill = ac / np.maximum(wg, 1e-6)[..., None]
        sel = (~known) & (wg > 1e-3)
        b[sel] = fill[sel]; known = known | sel
        acc = np.where(known[..., None], b, 0.); wgt = known.astype(float)
    # a little of the deck's own grain back over the fill so it reads as cloud, not a smooth hole
    g = a - nd.gaussian_filter(a, (3, 3, 0), mode='wrap')
    rows, cols = np.nonzero(m)
    sh = np.roll(np.roll(g, 1311, 0), 301, 1)          # grain from far away (never the prop's own)
    b[m] = np.clip(b[m] + sh[m] * .8, 0, 1)
    return b

SAME_PLANET = """SAME PLANET: image 3 is the FINISHED painting of another region of this same gas giant. Yours must read as the same planet: use exactly image 3's cloud PALETTE (the same blue-blacks, slates, blue-greys, grey-white tops and violet-white glow, nothing new), its cloud MATERIAL (the same cluster shapes, turret sizes and edge treatment), its LIGHT DIRECTION (lit from the upper left) and its TEXTURE SCALE (the same art-pixel grain and turret size at 1:1). Only the cloud FORMATION differs (image 1's composition){NIGHT}.

"""

def frame(img, y0):
    ys = (y0 + np.arange(OH)) % H; xs = (np.arange(OW) - MX) % W
    return img[np.ix_(ys, xs)]

def notes(v, k):
    """the story places this section holds (concept v1 placement tables): where the guide's violet canyons must stay"""
    p = os.path.join(HERE, f'concept_v{v}.json')
    if not os.path.exists(p): return ''
    items = [i for i in json.load(open(p)) if i['type'] == 'nest']
    out = []
    for n in items:
        for dy in (0, H):
            y = n['y'] + dy - STARTS[k]
            for dx in (0, W, -W):
                x = n['x'] + dx + MX
                if 0 <= y < OH and 0 <= x < OW:
                    out.append(f"a lightning-lit violet canyon centred near {round(100 * x / OW)} percent across and {round(100 * y / OH)} percent down")
    return ('KEEP THESE LIGHTNING CANYONS where they are: ' + '; '.join(out) + '.') if out else ''

def prepare(v, k):
    d = f'{WORK}/v{v}'; os.makedirs(d, exist_ok=True)
    src = f'{d}/guide_src.png'
    if not os.path.exists(src): Image.fromarray((guide_src(v) * 255).round().astype(np.uint8)).save(src)
    g = frame(np.asarray(Image.open(src).convert('RGB')), STARTS[k]).copy()
    bands = []
    rows = (STARTS[k] + np.arange(OH)) % H
    for nb in range(4):
        f = f'{d}/s{nb}.png'
        if nb == k or not os.path.exists(f) or os.environ.get('STORM_NOBAND'): continue     # (NOBAND: a pure draft, joined by stitch's seam)
        nimg = np.asarray(Image.open(f).convert('RGB'))
        nrows = {(STARTS[nb] + i) % H: i for i in range(OH)}
        ov = [i for i, r in enumerate(rows) if r in nrows]
        if not ov: continue
        for i in ov: g[i] = nimg[nrows[rows[i]]]
        bands.append(('TOP' if ov[0] == 0 else 'BOTTOM', round(100 * len(ov) / OH)))
    if bands:
        # the draft graded to the finished band's tone (per channel mean / spread), so the guide shows no step at the boundary for the
        # painter to copy (v4 s1: a finished band brighter than its draft came back as a hard cut and patch blocks)
        fin = np.zeros(OH, bool)
        for nb in range(4):
            f = f'{d}/s{nb}.png'
            if nb == k or not os.path.exists(f) or os.environ.get('STORM_NOBAND'): continue
            nrows = {(STARTS[nb] + i) % H for i in range(OH)}
            fin |= np.array([r in nrows for r in rows])
        if fin.any() and (~fin).any():
            gf = g.astype(np.float32); a, b = gf[fin], gf[~fin]
            ma, sa = a.reshape(-1, 3).mean(0), a.reshape(-1, 3).std(0) + 1e-3
            mb, sb = b.reshape(-1, 3).mean(0), b.reshape(-1, 3).std(0) + 1e-3
            gf[~fin] = (b - mb) / sb * sa + ma
            g = np.clip(gf, 0, 255).round().astype(np.uint8)
    Image.fromarray(g).save(f'{d}/s{k}_guide.png')
    extra = ''
    if bands:
        what = ' and '.join(f'the {s} {p} percent' for s, p in bands)
        extra = (f"\n\nALREADY PAINTED: in image 1, {what} of the picture is FINISHED ART from the neighbouring painting yours joins. KEEP it exactly as "
                 "shown, pixel for pixel as far as you can, and carry every cloud bank, lane, streak and the same rendering straight across the boundary: "
                 "no seam, no horizontal line, no band that looks smoother, softer, flatter, darker or lighter than its neighbour. Only the soft draft part "
                 "of image 1 is still to be repainted. Paint it as ONE continuous image by hand: never cut, paste, tile or blend rectangular pieces of image 1 or of your own drafts into it, and never leave a straight horizontal or vertical edge, step or patch boundary anywhere.")
    NIGHT = ': this region is on the NIGHT side, so the same palette is graded DARKER (the same hues, lower values), never a different colour' if v == 3 else ''
    sp = SAME_PLANET.replace('{NIGHT}', NIGHT)
    prompt = f"""You are repainting ONE game-art ground painting for "Pause", a vertical phone-portrait 2D shooter. STORM world: the ship flies at the top of a gas giant's atmosphere, looking STRAIGHT DOWN onto the storm deck far below (orthographic, map view, no horizon, no sky, no perspective). {DECK[v]}

Image 1 is the current painting of exactly this area, at exactly the framing and size of your output: a SOFT, AIRBRUSHED DRAFT. Keep its COMPOSITION: every bright bank, tower top, dark lane, canyon and violet lightning glow stays where image 1 has it, at the same size and angle, and runs off the picture's edges where image 1's does (the result is stitched to its neighbours above, below, left and right: no vignette, no border, nothing centred). Replace its RENDERING completely: no airbrush, no soft glow gradients, no photographic cloud.{extra}
{notes(v, k)}

{sp if v != 1 else ''}Image 2 is the RENDERING reference (other worlds of the same game: a frozen port and a forge town). Take ONLY its rendering from it: the crisp hard-edged pixel clusters, the small consistent art-pixel grain (one art pixel = one or two output pixels, as in image 2 at this size), the short limited colour ramps, the gritty hand-placed texture, the muted, dim values and the restraint. Do NOT copy its subject: no land, ice, water, buildings, roads, rails, lava or lights. SAME ARTIST: every backdrop of this game must look painted by the same artist as image 2: the same texel scale (art pixels the size of image 2's), the same hard-edged clusters, the same dithering habits (small ordered checker and broken-cluster transitions, never smooth blends), the same light from the UPPER LEFT, image 2's value range and its muted saturation. Only the palette and the material (cloud instead of land) differ.

HOW TO PAINT THE CLOUD: every cloud form is built of hand-placed pixel clusters: rounded turrets and lumps with a lit upper-left face (2 or 3 light steps), a mid tone, and a shadowed lower-right side (2 or 3 dark steps), cleanly stepped, never blended; shadow pockets between turrets in dark slate; wind-combed streaks as broken lines of clusters, not smooth strokes. Lots of small detail at every scale, like image 2's sea and snow, but calm and readable. The forms must look like real volumetric cloud seen from above: NEVER flat bands, flat blobs, stripes, contour lines, concentric rings or parallel arcs, straight lines or slots, a pattern, a repeated stamp, or rectangular patches / visible tile blocks: one continuous painting.
WIND: one wind for the whole picture, blowing toward the LOWER RIGHT: shear, streaks and torn edges all trail toward the lower right.

PALETTE: Storm's own: blue-black, deep slate, cool blue-grey and grey-white cloud tops; the lightning glow a cool VIOLET-WHITE to pale lavender-blue, only where image 1 glows, and only a little spill onto the cloud round it. Muted, dim, like image 2's values: the brightest cloud tops are a soft grey-white, never pure white, and are small. ABSOLUTELY NO pink, magenta, purple-pink, green, orange or warm colours.

FLIGHT LANE: the ship flies over the middle of the picture: the middle third of the width keeps lower contrast than the sides and has no tiny bright speckle.

STYLE: crisp hi-res PIXEL ART painted for a game: hard-edged pixel clusters on a consistent small pixel grid, limited colour ramps, NO anti-aliased blur, NO soft airbrushed gradients, NO glow haze, NO black outlines.

HARD NO: structures, ships, platforms, balloons, buoys, wrecks, machines, creatures, people, UI, text, letters, numbers, labels, frame, watermark, horizon, sky, sun, ground, land, sea, ice. Do not edit any other file, do not commit.
Paint ONE opaque PORTRAIT image, exactly 1024 wide by 1536 high, filled edge to edge, and save it to the exact output path at the end.
Output: write the final PNG to {d}/s{k}.png
"""
    open(f'{d}/s{k}.md', 'w').write(prompt)
    refs = [f'{d}/s{k}_guide.png', STYLE_REF]
    if v != 1:
        if not os.path.exists(MATERIAL_REF): material_ref()
        refs.append(MATERIAL_REF)
    return d, refs

def run(v, k):
    d, refs = prepare(v, k)
    if os.path.exists(f'{d}/s{k}.png'): print('exists', v, k); return
    r = subprocess.run([REPO + '/scripts/codex-art.sh', d, f'{d}/s{k}.md', f'{d}/s{k}.last'] + refs, stdout=open(f'{d}/s{k}.log', 'w'), stderr=subprocess.STDOUT)
    ok = os.path.exists(f'{d}/s{k}.png')
    if ok:
        im = Image.open(f'{d}/s{k}.png')
        if im.size != (OW, OH): im.convert('RGB').resize((OW, OH), Image.NEAREST).save(f'{d}/s{k}.png'); print('resized from', im.size)
    print(v, k, 'rc', r.returncode, 'ok' if ok else 'NO OUTPUT', flush=True)

if __name__ == '__main__':
    for a in sys.argv[1:]:
        v, k = map(int, a.split(':')); run(v, k)
