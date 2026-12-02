"""THE SPACE SKY RESTYLE (2026-11-30, the user: "lets make all our backdrops seem it came from the same artist"): the four Space sky tiles
(sky_01..04, 896 x 1792) repainted in the hand of the backdrop anchors (Frost v2 Port Halvard, Ember v2 Forge City), keeping each sky's
nebula composition (its story site in SpaceSites.cs is laid out on it). Story and placement table: story.md.

    python3 sky.py paint <v> <A|B>    one Codex section (scripts/codex-art.sh, queued behind the shared lock)
    python3 sky.py build <v>          stitch A + B into the loop, pixel-finish it with the Space palette, write the tile
    python3 sky.py palette            (re)build palettes/space.png from all four repaints (muted) and the old approved skies
    python3 sky.py check <v>          the test's numbers + the wrap identity on the built tile

THE LOOP. The sky layer is wrap-blended (BackdropSkyWrap, SkyWrapBlend .1): a copy shows the art's first 90 % (1613 rows) and cross-fades
its last 179 rows into its first. The tile is built 1613-periodic (row r == row r + 1613), so the cross-fade mixes identical pixels: the
loop is the art itself, no ghosting, no seam. Loop row L is tile row 179 + L.
SECTIONS. A = loop rows 0..1343 (the old sky's tile rows 179..1522 as its composition); B = loop rows 807..2150 (mod 1613): its top 537
and bottom 538 rows are A's finished art pasted in (KEEP), its middle 269 rows (the old tile's rows 1523..1791) are new and join A's top
across the wrap. Codex paints 1024 x 1536; a section is 896 x 1344 (x .875). The overlaps are joined on minimum-difference seams.
FINISH. pixel_finish (the fixed copy: PFIN=<dir>, ANCHORS set explicitly): mute to the OLD tile's own value median / p90 and chroma (the
approved darkness and the gameplay guards stay), sharpen, quantize to the one Space palette with the ordered dither, despeckle. Stars
(found before the finish: small bright points over their 7 x 7 surroundings) are stamped back after it as crisp 1-texel points (2 x 1 /
2 x 2 for the brightest few), never crosses, and none inside a story site's keep-out disc or the outer 15 % of the width brighter than
the field's median star (story.md rules 2 and 3)."""
import os, sys, re, json, subprocess, importlib.util
import numpy as np
from PIL import Image
from scipy import ndimage as nd

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.environ.get('REPO', os.path.abspath(HERE + '/../../../../../../..'))
RES = REPO + '/Pause/Assets/Art/Backgrounds/Resources/Worlds/Space/Backdrop/'
OLD = HERE + '/../../backdrop_v4~/sky'   # the approved airbrushed v4 tiles (the composition and the value targets)
W, H, P, PRE = 896, 1792, 1613, 179       # tile, loop period, the wrap-blend pre-roll (round(1792 * .1))
SH, OW, OH = 1344, 1024, 1536
STARTS = {'A': 0, 'B': 807}
pf = None
def pfin():
    global pf
    if pf is None:
        d = os.environ.get('PFIN', REPO + '/Pause/Assets/Art/Worlds/src~/story_sketch')
        spec = importlib.util.spec_from_file_location('pixel_finish', d + '/pixel_finish.py'); pf = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(pf)
    return pf

STORY = {
 1: ("THE SALVAGE LINE, the old freight lane along a dust river. A diagonal river of indigo and blue dust with a muted violet heart, edged by "
     "ragged near-black dust lanes, crosses the sky; its LEFT bank is a calm dark shore (a salvage crew works a broken freighter there: keep "
     "the left 15 percent of the picture dark and quiet, no bright cloud rim, no bright star)."),
 2: ("THE NEBULA HARVEST, the gas wall at the system's edge. A tall violet-magenta cloud wall fills the LEFT side, cut by a curved dark dust "
     "trench; to the right is near-black void with a loose cluster of small stars. (A gas rig harvests the wall's outer edge at the far left: "
     "keep the left 15 percent of the picture in the wall's darker tones, no bright knot, no bright star.)"),
 3: ("THE PICKET AT THE RIFT, the cold border. A cooler blue-teal cloud band crosses the sky, split by a dark winding rift lane, with broad "
     "clear dark zones. (A navy picket floats inside the rift's bend at the upper right and sensor buoys line both edges of the picture: keep "
     "the left and right 15 percent calm, mid-to-dark tones, no bright star.)"),
 4: ("THE MAELSTROM, a whirlpool of dust. A broken spiral of violet-purple dust arcs winds around a near-black eye. (An observatory sits on "
     "the whirlpool's outer rim at the far left: keep the left 15 percent of the picture in the rim's darker tones, no bright knot, no bright star.)"),
}
STYLE = ("REFERENCE IMAGE 2 is the LOOK: four crops of THIS GAME's two approved backdrop paintings (a snowy sea-ice coast and a volcanic "
         "foundry ground). Take ONLY their rendering, never their content (no ice, rock, lava, buildings, rails, roads or towns in space): "
         "crisp pixel art at that exact pixel size (one art pixel = one output pixel), every surface built from small HARD-EDGED pixel "
         "clusters, colour in short stepped ramps of 3 to 5 tones per material, transitions between tones stepped or broken by a fine "
         "ordered dither, gritty high micro-detail, dark muted values, light from the upper left. Paint the gas and dust of the nebula the "
         "way those paintings paint snow and lava rock: irregular clumped clusters with a lit upper-left rim and a dark lower-right side, "
         "NOT soft clouds -- but natural, like a real dark nebula photographed and then hand-pixelled: never plates, tiles, cells, "
         "honeycomb, bricks, stripes or any regular pattern.")
RULES = ("STYLE: crisp pixel art, hard pixel edges, limited muted palette, NO soft gradients, NO airbrush, NO glow, NO bloom, NO blur, NO "
         "photographic nebula, NO smooth fractal noise. The nebula is made of hard pixel clusters and dithered bands. Dust lanes are ragged "
         "near-black bands with frayed, irregular edges (natural, never geometric, never smooth tubes, never a regular pattern). STARS: "
         "crisp single pixels or 2-pixel points only, mostly dim white, a few pale blue or pale amber; NO four-point crosses, NO sparkles, "
         "NO halos, NO lens flares; sparse, never a speckle field. Keep it DARK: the whole picture stays near-black to deep indigo, the "
         "brightest cloud tones are small rims, nothing glows. Muted colour: the violet stays dusky, never hot pink or neon.\n\n"
         "DO NOT PAINT: planets, moons, suns, galaxies, spiral galaxy cores, comets, ships, stations, asteroids, rocks, structures, text, "
         "frames, borders, vignettes or UI. Sky only: dust, gas and stars.\n\n"
         "FLIGHT LANE: the player's ship flies over the middle of the picture (20 to 80 percent of the width). There the sky keeps lower "
         "contrast than at the sides and has no bright speckle.")

def load(p): return np.asarray(Image.open(p).convert('RGB')).astype(np.float32) / 255
def save(a, p): Image.fromarray((np.clip(a, 0, 1) * 255).round().astype(np.uint8)).save(p)
def old(v): return load(f'{OLD}/sky_0{v}.png')
def old_loop(v): return old(v)[PRE:]                       # loop rows 0..1612 of the old composition (tile rows 179..1791)
def loop_rows(k): return (STARTS[k] + np.arange(SH)) % P

def prepare(v, k):
    d = f'{HERE}/work/sky_0{v}'; os.makedirs(d, exist_ok=True)
    ol = old_loop(v); rows = loop_rows(k); canvas = ol[rows].copy(); extra = ''
    if k == 'B':
        a = section(v, 'A')
        if a is None: sys.exit('paint A first')
        arows = {int(r): i for i, r in enumerate(loop_rows('A'))}
        for i, r in enumerate(rows):
            if int(r) in arows: canvas[i] = a[arows[int(r)]]
        # the new middle (loop rows 1344..1612): the old composition there does NOT flow into A's top (the old art looped at 1792, not
        # at 1613), and the painter keeps a hard edge it is shown. So the guide is a cross-fade from the old composition (which A
        # continues at row 1343) into the old art that ran INTO loop row 0: the old tile's rows above row 179 (tile rows -90..178, the
        # old tile wrapping at 1792), which A continues at its top. Nothing is mirrored (a mirrored guide got painted as literal
        # chevrons), and the painter only has to turn a soft blend into clean clusters.
        mid = [i for i, r in enumerate(rows) if r >= SH]; n = len(mid); ot = old(v)
        t = np.clip((np.arange(n) - n * .15) / (n * .7), 0, 1); t = t * t * (3 - 2 * t)
        for j, i in enumerate(mid):
            canvas[i] = ol[rows[i]] * (1 - t[j]) + ot[(PRE - n + j) % H] * t[j]
        extra = ("\n\nIMPORTANT, ALREADY PAINTED PARTS: in reference image 1, the TOP 40 percent and the BOTTOM 40 percent are FINISHED ART "
                 "(cut from the painting this one must join, above and below). KEEP both bands EXACTLY as shown, pixel for pixel as far as "
                 "you can, in the same place. Only the soft, airbrushed MIDDLE strip (about the middle 20 percent of the height) is still to "
                 "be repainted: paint it in exactly the style, palette, pixel size and cluster texture of the finished bands, and carry every "
                 "cloud edge and dust lane straight through so the top band flows into the bottom band with no seam, step, horizontal line or "
                 "change of style. The bottom band continues the TOP of the same sky, so the middle must turn the clouds coming down from "
                 "the top band into the clouds that the bottom band starts with. The middle strip of image 1 is only a ROUGH BLENDED GUIDE: "
                 "repaint it completely as one natural continuous nebula; where it looks ghosted or double-exposed, paint real, irregular, "
                 "asymmetric cloud instead (never a mirror image, never a straight horizontal edge). Do not repeat anything from the bands elsewhere.")
        what = "image 1 is mostly finished art (see below)"
    else:
        what = "image 1 is the CURRENT sky of this area: an older soft, airbrushed painting"
    Image.fromarray((canvas * 255).round().astype(np.uint8)).resize((OW, OH), Image.LANCZOS).save(f'{d}/s{k}_ref.png')
    prompt = (f"You are repainting ONE game-art backdrop for \"Pause\", a vertical phone-portrait 2D space shooter: a deep-space SKY tile seen "
              f"from inside the system, scrolling slowly behind the gameplay.\n\nTHIS SKY: {STORY[v]}\n\n"
              f"REFERENCE IMAGE 1: {what}. KEEP ITS COMPOSITION: every big cloud mass, dark lane, void and the overall diagonal / curve "
              f"stays at the same position, size and angle and leaves the picture's edges where image 1's do. Change only the RENDERING: "
              f"repaint it completely in the look of reference image 2. Do not copy image 1's soft airbrushed texture or its four-point "
              f"star crosses.{extra}\n\n{STYLE}\n\n{RULES}\n\n"
              f"Paint ONE opaque PORTRAIT image, 1024 wide by 1536 high (2:3), filled edge to edge, and save it to the exact output path "
              f"at the end.\nOutput: write the final PNG to {d}/s{k}.png\n")
    open(f'{d}/s{k}.md', 'w').write(prompt)
    return d, [f'{d}/s{k}_ref.png', HERE + '/style_anchor_crops.png']

def paint(v, k):
    d, refs = prepare(v, k)
    if os.path.exists(f'{d}/s{k}.png'): print('exists', v, k); return
    r = subprocess.run([REPO + '/scripts/codex-art.sh', d, f'{d}/s{k}.md', f'{d}/s{k}.last'] + refs,
                       stdout=open(f'{d}/s{k}.log', 'w'), stderr=subprocess.STDOUT)
    print(v, k, 'rc', r.returncode, 'ok' if os.path.exists(f'{d}/s{k}.png') else 'NO OUTPUT', flush=True)

def section(v, k):
    p = f'{HERE}/work/sky_0{v}/s{k}.png'
    if not os.path.exists(p): return None
    return np.asarray(Image.open(p).convert('RGB').resize((W, SH), Image.LANCZOS)).astype(np.float32) / 255

def seam(A, B):
    """A above, B below over the same rows: the minimum-difference path left to right; mask 1 where A is kept"""
    e = nd.gaussian_filter(((A - B) ** 2).sum(-1), 2) + 1e-4
    h, w = e.shape; m = max(6, h // 8)
    pen = np.zeros(h); pen[:m] = np.linspace(1, 0, m); pen[-m:] = np.linspace(0, 1, m); e = e + pen[:, None] * e.mean() * 8
    c = e.copy()
    for x in range(1, w):
        p = c[:, x - 1]; c[:, x] += np.minimum(p, np.minimum(np.r_[np.inf, p[:-1]], np.r_[p[1:], np.inf]))
    y = np.zeros(w, int); y[-1] = c[:, -1].argmin()
    for x in range(w - 2, -1, -1):
        lo = max(0, y[x + 1] - 1); y[x] = lo + c[lo:min(h, y[x + 1] + 2), x].argmin()
    return nd.gaussian_filter((np.arange(h)[:, None] < y[None, :]).astype(np.float32), 1.2), y

def stitch(v):
    a, b = section(v, 'A'), section(v, 'B')
    loop = np.zeros((P, W, 3), np.float32); loop[:SH] = a
    ra, rb = loop_rows('A'), loop_rows('B')
    bi = {int(r): i for i, r in enumerate(rb)}
    # B's new rows
    for i, r in enumerate(rb):
        if r >= SH: loop[r] = b[i]
    joins = {}
    # join 1: loop rows 807..1343 -- A above, B below; join 2: loop rows 0..537 -- B above (it comes from the wrap), A below
    for name, rs, upper in (('A>B', np.arange(807, SH), 'A'), ('B>A', np.arange(0, 538), 'B')):
        Ar = a[rs]; Br = b[[bi[int(r)] for r in rs]]
        U, D = (Ar, Br) if upper == 'A' else (Br, Ar)
        m, y = seam(U, D); loop[rs] = U * m[..., None] + D * (1 - m[..., None])
        joins[name] = dict(rows=[int(rs[0]), int(rs[-1])], seam_rows=[int(rs[0] + y.min()), int(rs[0] + y.max())],
                           band_rms=round(float(np.sqrt(((Ar - Br) ** 2).mean())) * 255, 2))
    return loop, joins

# ---- the finish ------------------------------------------------------------------------------------------------------------------------
def space_cfg(v):
    o = old(v); val = o.max(-1)
    return dict(med=float(np.median(val)), p90=float(np.percentile(val, 90)), chroma=float((o.max(-1) - o.min(-1)).mean()),
                cell=1, colors=56, dither=.35, sharpen=.7, local=.18, despeckle=1)

def find_stars(a):
    """small bright points: value over the 7 x 7 median by .16 and over .30, components of <= 8 texels; returns (y, x, colour, peak)"""
    val = a.max(-1); med = nd.median_filter(val, 7, mode='wrap')
    m = ((val > med + .16) & (val > .30)) | (val > .62)
    lab, n = nd.label(m); out = []
    for i, sl in enumerate(nd.find_objects(lab), 1):
        if sl is None: continue
        sub = lab[sl] == i
        hh, ww = sub.shape; ys, xs = np.nonzero(sub); vv = val[sl][sub]; j = vv.argmax()
        haloed = vv[j] > .6 and hh <= 14 and ww <= 14 and sub.sum() <= 120          # a painted star with a soft halo
        if not haloed and (sub.sum() > 40 or hh > 11 or ww > 11 or (sub.sum() > 8 and sub.sum() > .45 * hh * ww)): continue   # a point or a thin cross, never a cloud knot
        y, x = ys[j] + sl[0].start, xs[j] + sl[1].start
        out.append((int(y), int(x), a[y, x].copy(), float(vv[j]), (sl[0].start, sl[0].stop, sl[1].start, sl[1].stop)))
    return out

SITES = None
SITE_MARGIN = 6
def sites(v):
    """story parts of sky v: (x, y, r) in tile px, both orientations (the half-turn)"""
    src = open(REPO + '/Pause/Assets/Scripts/Worlds/Backdrop/SpaceSites.cs').read(); out = []
    for m in re.finditer(r'layout = (\d), kind = "\w+", x = ([\d.]+)f, y = ([\d.]+)f, w = ([\d.]+)f, h = ([\d.]+)f', src):
        L, x, y, w, h = int(m.group(1)), *map(float, m.groups()[1:])
        if L != v: continue
        r = max(w, h) + SITE_MARGIN  # the part's drawn half-size (sky px -> tile px: x 2) + a small margin (2026-12-01: the 1.25 x keep-out
                                     # dimmed too wide and the user missed the stars)
        out += [(2 * x, 2 * y, r), (W - 2 * x, H - 2 * y, r)]
    return out

QUIET_STAR = .55       # the brightest a painted star may be, and a restored star inside a site disc (SpaceSkyArtTest: <= .62)
def stamp_stars(fin, stars, pal, v, loop_row0=PRE):
    """the stars back as crisp points; in the keep-outs and the outer 15 % none brighter than the field's median star"""
    if not stars: return fin, 0
    peaks = np.array([s[3] for s in stars]); medpk = float(np.median(peaks)); top = float(np.percentile(peaks, 96))
    sp = sites(v); n = 0
    # star colours: the palette's light end (the pinned neutrals and the lightest cloud tones)
    light = pal[pal.max(1) > .45]
    for y, x, c, pk in stars:
        tys = ((y + loop_row0) % H, (y + loop_row0) % H - P)     # (tile rows 0..178 repeat loop rows 1434..1612)
        quiet = True     # every painted star joins the faint field: the BRIGHT field is the old tiles' own, stamped back (restore_stars)
        if quiet and pk > QUIET_STAR: c = c * (QUIET_STAR / pk); pk = QUIET_STAR
        lp = light[light.max(1) <= QUIET_STAR + 1e-3] if quiet else light
        col = lp[pf.nearest(c[None], lp)[0]] if len(lp) else c
        fin[y, x] = col; n += 1
        if pk >= top and not quiet:                  # the brightest few: a 2-texel point
            fin[y, (x + 1) % W] = col
    return fin, n

EDGE_CAP = .42
def calm_edges(q, pal, v, loop_row0=PRE):
    """story.md rules 2 and 3: in the outer 15 % of the width (the sun's and the sites' ground) and inside every site keep-out, the
    cloud keeps to the lower half of its ramp: a texel brighter than EDGE_CAP (HSV value) takes the palette colour nearest to it scaled
    down to the cap. The cap eases back to none between 15 and 22 % of the width (no vertical line where a bright rim crosses it)."""
    h, w = q.shape[:2]
    x = np.arange(w); d = np.minimum(x, w - 1 - x) / w
    capx = np.where(d < .15, EDGE_CAP, np.where(d < .22, EDGE_CAP + (1 - EDGE_CAP) * ((d - .15) / .07) ** 2, 1.))
    cap = np.broadcast_to(capx, (h, w)).copy()
    yy = (np.arange(h) + loop_row0) % H
    for sx, sy, r in sites(v):
        for ty in (yy, yy - P):                       # (tile rows 0..178 repeat loop rows 1434..1612)
            dist = np.sqrt((x[None, :] - sx) ** 2 + (ty[:, None] - sy) ** 2)
            cap = np.minimum(cap, np.where(dist < r, EDGE_CAP, np.where(dist < r * 1.3, EDGE_CAP + (1 - EDGE_CAP) * ((dist - r) / (r * .3)) ** 2, 1.)))
    val = q.max(-1); hot = val > cap
    if hot.any():
        tgt = q[hot] * (cap[hot] / val[hot])[:, None]
        q = q.copy(); q[hot] = pal[pf.nearest(tgt, pal)]
    return q

def build_palette():
    pfin(); srcs = []
    for v in range(1, 5):
        lp, _ = stitch(v) if os.path.exists(f'{HERE}/work/sky_0{v}/sB.png') else (section(v, 'A'), None)
        if lp is None: continue
        c = space_cfg(v); m = pf.mute(lp, c['med'], c['p90'], c['chroma'])
        f = m.reshape(-1, 3); srcs.append(f[::max(1, len(f) // 30000)][:30000])
    for v in range(1, 5):
        f = old(v).reshape(-1, 3); srcs.append(f[::max(1, len(f) // 8000)][:8000])
    x = np.concatenate(srcs)
    pal = pf.kmeans(x, 56)
    # the star ramp (neutral, a pale blue and a pale amber) so a star never snaps to violet
    ramp = np.array([[.55, .56, .60], [.70, .71, .76], [.86, .87, .90], [.97, .97, 1.], [.62, .74, .88], [.88, .78, .60]], np.float32)
    pal = np.concatenate([pal, ramp]); pal = pal[np.argsort(pal.max(1))]; pal = np.round(pal * 255) / 255
    os.makedirs(HERE + '/palettes', exist_ok=True)
    Image.fromarray((pal.reshape(1, -1, 3) * 255).round().astype(np.uint8)).save(HERE + '/palettes/space.png')
    print('palette', len(pal))

def finish_loop(v, loop):
    pfin(); c = space_cfg(v)
    pal = np.asarray(Image.open(HERE + '/palettes/space.png').convert('RGB')).reshape(-1, 3).astype(np.float32) / 255
    stars = find_stars(loop)
    # take the star points out before the finish (so the mute's percentiles and the sharpen see cloud only)
    calm = loop.copy()
    if stars:
        med3 = nd.median_filter(loop, (13, 13, 1), mode='wrap')
        for *_, (y0, y1, x0, x1) in stars:
            ys, xs = slice(max(0, y0 - 5), y1 + 5), slice(max(0, x0 - 5), x1 + 5); calm[ys, xs] = med3[ys, xs]
    m = pf.mute(calm, c['med'], c['p90'], c['chroma'])
    s = pf.sharpen(m, c['sharpen'], c['local'])
    q = pf.quantize(s, pal, c['dither'], c['despeckle'])
    q = calm_edges(q, pal, v)
    q, n = stamp_stars(q, [(y, x, np.clip(col, 0, 1), pk) for y, x, col, pk, _ in stars], pal, v)
    return q, len(stars)

# ---- the voids (2026-12-01 polish: the user approved the restyle; the dark voids still read as flat 2-3 tone fills next to the anchors'
# textured ground) -----------------------------------------------------------------------------------------------------------------------
VOID_LOCAL, VOID_SOFT = .075, .025      # a void: the 25 x 25 mean value under VOID_LOCAL (fully), easing out over VOID_SOFT
VOID_DARK = .075                        # only texels this dark are re-toned (stars, cloud rims and edges keep their pixels)
DUST_AMP = 1.7                          # the dust field's reach, in ramp steps either side of the void's own tone
FAR_STAR_DENSITY, FAR_STAR_MAX = 1 / 650., .20     # distant stars: one per this many void texels, never brighter than this (HSV value)
def roughen(fin, pal, v, loop_row0=PRE):
    """story.md 'How it is painted': the voids get the anchors' texture without getting brighter. On the loop (1613 x 896, every filter
    wrapped, so the loop identity holds):
      1. DUST: a wrapped multi-octave noise field (zero mean, a little longer across than down: drifting veils) moves each void texel up
         or down a short dark ramp built from the void's own colour (scaled x .7 .. x 2.6, snapped to the palette), between steps by the
         4 x 4 ordered (Bayer) dither -- stepped bands and dithered fringes, never a gradient; lone texels then join their neighbours;
      2. DISTANT STARS: very dim single texels (value <= FAR_STAR_MAX) scattered through the voids, none in the outer 15 % or in a site
         keep-out (story.md rules 2 and 3), none touching another star.
    Deterministic (seeded per sky)."""
    h, w = fin.shape[:2]; rng = np.random.default_rng(1000 + v)
    val = fin.max(-1); loc = nd.uniform_filter(val, 25, mode='wrap')
    wv = np.clip((VOID_LOCAL + VOID_SOFT - loc) / VOID_SOFT, 0, 1) * (val <= VOID_DARK)
    if not wv.any(): return fin
    # the void's own colour: the commonest dark texel colour
    q = (fin[wv > .5] * 255).round().astype(int); key = q[:, 0] * 65536 + q[:, 1] * 256 + q[:, 2]
    u, c = np.unique(key, return_counts=True); k = int(u[c.argmax()]); dom = np.array([k >> 16, (k >> 8) & 255, k & 255], np.float32) / 255
    dark = pal[pal.max(1) <= .13]
    ramp = []
    for s in (.7, 1., 1.35, 1.8, 2.6):
        p = dark[pf.nearest((dom * s)[None], dark)[0]]
        if not any(np.allclose(p, r) for r in ramp): ramp.append(p)
    ramp = np.array(sorted(ramp, key=lambda p: p.max())); base = int(np.argmin([np.abs(r - dom).sum() for r in ramp]))
    n = np.zeros((h, w), np.float32)
    for (sy, sx), a in (((2, 3), .25), ((5, 9), .35), ((14, 24), .4)):
        f = nd.gaussian_filter(rng.standard_normal((h, w)).astype(np.float32), (sy, sx), mode='wrap'); n += a * f / f.std()
    n /= n.std()
    t = np.tile(pf.BAYER, (h // 4 + 1, w // 4 + 1))[:h, :w]
    LW = np.array([.2126, .7152, .0722], np.float32); lum0 = float((fin[wv > 0] * LW).sum(-1).mean())
    def tone(bias):
        li = np.clip(np.floor(base + DUST_AMP * n * wv - bias * wv + .5 + t), 0, len(ramp) - 1).astype(np.int32)
        li = np.where(wv > 0, pf.despeckle(np.where(wv > 0, li, 99), 1), -1)
        out = fin.copy(); m = (li >= 0) & (li < len(ramp)); out[m] = ramp[li[m]]
        return out, float((out[wv > 0] * LW).sum(-1).mean())
    # THE SAME DARKNESS: the ramp's steps are uneven, so a zero-mean field still lifts the voids; a bias (bisected) holds their mean luminance
    lo, hi = 0., 2.5
    for _ in range(14):
        mid = (lo + hi) / 2; _, l = tone(mid)
        lo, hi = (mid, hi) if l > lum0 else (lo, mid)
    out, _ = tone(hi)
    # distant stars
    far = pal[(pal.max(1) > .12) & (pal.max(1) <= FAR_STAR_MAX)]
    far = far[(far.max(1) - far.min(1)) < .08] if ((far.max(1) - far.min(1)) < .08).any() else far
    cand = np.argwhere(wv >= 1)
    rng2 = np.random.default_rng(2000 + v); pick = cand[rng2.random(len(cand)) < FAR_STAR_DENSITY]
    sp = sites(v); placed = 0
    for y, x in pick:
        if x < .15 * W or x > .85 * W: continue
        tys = ((y + loop_row0) % H, (y + loop_row0) % H - P)
        if any((x - sx) ** 2 + (ty - sy) ** 2 < (r + 8) ** 2 for sx, sy, r in sp for ty in tys): continue
        nb = out[[(y - 1) % h, y, (y + 1) % h]][:, [(x - 1) % w, x, (x + 1) % w]].max(-1)
        if nb.max() > .1: continue                      # never against another star or a cloud
        out[y, x] = far[rng2.integers(len(far))]; placed += 1
    roughen.stats = dict(ramp=len(ramp), void_share=round(float((wv > .5).mean()), 3), far_stars=placed)
    return out

# ---- the bright star field (2026-12-01, the user: "why did we remove so many stars from the space levels"): the finish (the palette
# quantize, the value-matched mute, the halo removal and the .55 caps) had cut the old tiles' bright stars (local peaks over .6) from
# 709 / 155 / 163 / 703 to 54 / 11 / 60 / 185. Every bright star of the OLD tile comes back at its own position (the composition did not
# move), at its old peak brightness and hue (snapped to the palette's star ramp): a 1-texel core, a 1-texel plus for the brightest, a
# 2 x 2 for the next; no halo. Inside a site disc (the part's drawn size + SITE_MARGIN, both orientations) it is held at QUIET_STAR.
STAR_PLUS, STAR_BLOCK, STAR_MIN = .88, .76, .6
STAR_RAMP = np.array([[v * .96, v * .98, v] for v in (.62, .72, .82, .91, 1.)] +                       # cool whites
                     [[.55, .64, .80], [.70, .80, .97], [.80, .68, .50], [.98, .86, .64],          # pale blue, pale amber
                      [.66, .58, .82], [.84, .76, .99], [.56, .76, .78], [.72, .93, .95]], np.float32)   # pale violet, pale cyan
def old_bright_stars(v):
    """the OLD tile's bright stars: 8-connected groups of 3 x 3 local maxima over STAR_MIN -> (y, x, colour, value) at each group's peak"""
    o = old(v); val = o.max(-1)
    pk = (val > STAR_MIN) & (val >= nd.maximum_filter(val, 3, mode='wrap'))
    lab, n = nd.label(pk, structure=np.ones((3, 3))); out = []
    for i, sl in enumerate(nd.find_objects(lab), 1):
        sub = (lab[sl] == i) * val[sl]; y, x = np.unravel_index(sub.argmax(), sub.shape)
        y += sl[0].start; x += sl[1].start; out.append((int(y), int(x), o[y, x].copy(), float(val[y, x])))
    return out

def restore_stars(tile, v, keep=None):
    star = STAR_RAMP
    pal = np.asarray(Image.open(HERE + '/palettes/space.png').convert('RGB')).reshape(-1, 3).astype(np.float32) / 255
    dim = pal[(pal.max(1) > .3) & (pal.max(1) <= QUIET_STAR + 1e-3)]          # a held star inside a disc: the palette's dim light tones
    sp = sites(v); n = 0
    stars = sorted(old_bright_stars(v), key=lambda s: -s[3])[:keep]   # brightest first; keep: the trim to the old count (stamp_bright)
    body = [(y, x) for y, x, _, _ in stars if y >= PRE]
    for y, x, c, pk in stars:
        if y < PRE:                                # an old pre-roll star: it lands on its copy row (rows 0..178 == rows 1613..1791)
            y += P
            if any(abs(y - by) <= 2 and min(abs(x - bx), W - abs(x - bx)) <= 2 for by, bx in body): continue   # the old copy already had it
        inside = any((x - sx) ** 2 + (ty - sy) ** 2 < (r + 2) ** 2 for sx, sy, r in sp for ty in ((y, y - P) if y >= P else (y,)))   # (+2: a plus
                                                   # arm / 2 x 2 never reaches in; rows >= 1613 also show as rows 0..178)
        if inside and pk > QUIET_STAR: c = c * (QUIET_STAR / pk); pk = QUIET_STAR
        ramp = dim if inside else star
        core = ramp[pf.nearest(c[None], ramp)[0]]
        tile[y, x] = core; n += 1
        if inside: continue
        if pk >= STAR_PLUS:                       # a 1-texel plus, its arms a dimmer tone of the same tint
            arm = star[pf.nearest((core * .58)[None], star[star.max(1) < core.max() - .05])[0]] if (star.max(1) < core.max() - .05).any() else core
            for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                yy, xx = y + dy, (x + dx) % W
                if PRE <= yy < H and tile[yy, xx].max() < arm.max(): tile[yy, xx] = arm
        elif pk >= STAR_BLOCK:                    # a 2 x 2
            for dy, dx in ((0, 1), (1, 0), (1, 1)):
                yy, xx = y + dy, (x + dx) % W
                if PRE <= yy < H: tile[yy, xx] = core
    tile[:PRE] = tile[P:P + PRE]                   # the loop identity: rows 0..178 == rows 1613..1791
    restore_stars.count = n
    return tile

def stamp_bright(tile, v):
    """restore_stars, trimmed (dimmest dropped) so the bright-star count lands at <= the old tile's (pre-roll copies can add a few)"""
    target = bright_count(old(v)); n = len(old_bright_stars(v)); lo, hi = 0, n
    t = restore_stars(tile.copy(), v)
    if bright_count(t) <= target: return t
    while lo < hi:                                  # the most stars that keep the count <= target
        mid = (lo + hi + 1) // 2
        if bright_count(restore_stars(tile.copy(), v, mid)) <= target: lo = mid
        else: hi = mid - 1
    return restore_stars(tile.copy(), v, lo)

def bright_count(a):
    val = a.max(-1); pk = (val > STAR_MIN) & (val >= nd.maximum_filter(val, 3, mode='wrap'))
    return int(nd.label(pk, structure=np.ones((3, 3)))[1])

def build(v, out=None):
    loop, joins = stitch(v)
    save(loop, f'{HERE}/work/sky_0{v}/loop_raw.png')
    fin, ns = finish_loop(v, loop)
    pal = np.asarray(Image.open(HERE + '/palettes/space.png').convert('RGB')).reshape(-1, 3).astype(np.float32) / 255
    fin = roughen(fin, pal, v); print(v, 'voids', roughen.stats)
    # tile row r = loop row (r - 179 + d) mod 1613: rows 0..178 == rows 1613..1791. WorldBackdropTest's wrap check compares the two
    # rows either side of the loop's start (tile rows 178 / 179) against the plain-seam limit (.02): the phase d (<= 6 rows, 3 sky px:
    # the sites do not visibly move) puts that pair on the calmest neighbouring rows near the composition's own phase.
    best = min(range(-6, 7), key=lambda d: (np.abs(fin[(d - 1) % P] - fin[d % P]).mean(), abs(d)))
    tile = fin[(np.arange(H) - PRE + best) % P]
    tile = stamp_bright(tile, v)
    out = out or f'{HERE}/work/sky_0{v}/sky_0{v}.png'
    save(tile, out); print(v, 'stars', ns, 'phase', best, 'joins', json.dumps(joins), '->', out)
    json.dump(dict(joins=joins, stars=ns, phase=best), open(f'{HERE}/work/sky_0{v}/build.json', 'w'), indent=1)
    return out

def finish_section_preview(v, k, out):
    """section A alone, finished (the first look against the anchors)"""
    a = section(v, k); fin, ns = finish_loop(v, a); save(fin, out); return out

def check(p):
    a = load(p)
    L = (a * [.2126, .7152, .0722]).sum(-1); val = a.max(-1); ch = a.max(-1) - a.min(-1)
    sub = a.reshape(-1, 3)[::3]
    shown = round(H * .9)
    wrap = float(np.abs(a[:PRE] - a[shown:shown + PRE]).max())
    t_seam = float(np.abs(a[PRE] - a[PRE - 1]).mean() * .75)      # the test's WrapBlendSeam: displayed row 1612 vs the blended row 0
    Lr = L * 255; hf = np.abs(Lr - nd.gaussian_filter(Lr, 1)); g = np.hypot(*np.gradient(nd.gaussian_filter(Lr, 3)))
    smooth = float(((hf < 2) & (g > .15)).sum() / max(1, (g > .15).sum()))
    q = (a * 255).astype(int); key = q[..., 0] * 65536 + q[..., 1] * 256 + q[..., 2]
    return dict(meanL=round(float((sub * [.2126, .7152, .0722]).sum(-1).mean()), 4), p90L=round(float(np.percentile(L, 90)), 3),
                v90=round(float(np.percentile(val, 90)), 3), chroma=round(float(ch.mean()), 3), smooth=round(smooth, 3),
                colours=int(len(np.unique(key))), wrap_maxdiff=wrap, wrap_seam=round(t_seam, 4))

if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'paint': paint(int(sys.argv[2]), sys.argv[3])
    elif cmd == 'prepare': print(prepare(int(sys.argv[2]), sys.argv[3]))
    elif cmd == 'build': build(int(sys.argv[2]), sys.argv[3] if len(sys.argv) > 3 else None)
    elif cmd == 'palette': build_palette()
    elif cmd == 'preview': print(finish_section_preview(int(sys.argv[2]), sys.argv[3], sys.argv[4]))
    elif cmd == 'check':
        for p in sys.argv[2:]: print(os.path.basename(p), check(p))
