"""The wild sea / ice loops (Frost v1 "The Long Lead", Frost v4 "The Varr Ice Stream", Tide v1 "The Hollin Bank"; Tide v4 is v1's ground
at night): stage-2 painting. Each approved plan (sk/<name>.py, CLEAN_PLAN) is cut into four overlapping 896 x 1344 sections, one Codex run
each (scripts/codex-art.sh: one Codex at a time across every workspace):
  image 1  the plan of the section, with the already-painted neighbours' overlap rows pasted in at their place;
  image 2  the STYLE: crops of ONLY the two approved anchors (Frost v2 Port Halvard, Ember v2 Forge City) side by side, lifted so their pixel
           work shows -- never another new painting.
    WORK=<dir> ANCHOR_FROST=<port_halvard mid.png> ANCHOR_EMBER=<forge_city mid.png> python3 paint_wild.py frost_v1:0 frost_v1:1 ...
Self-contained (the shared story_sketch/paint.py tables are not touched)."""
import os, sys, subprocess, hashlib
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..', '..'))
WORK = os.environ.get('WORK', '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/wild/paint')
ANCHOR_FROST = os.environ.get('ANCHOR_FROST', REPO + '/Pause/Assets/Art/Backgrounds/Resources/Worlds/Frost/Backdrop3/v2/mid.png')
ANCHOR_EMBER = os.environ.get('ANCHOR_EMBER', '')
TIDE_SIBLING = REPO + '/Pause/Assets/Art/Backgrounds/Resources/Worlds/Tide/Backdrop3/v3/mid.png'   # Tide v3 The Drowned Harbour City (approved)
OLD_FORGE = {'f267b953348ae825b41a1543716ee225', '3a477190dcf022a39af9a4e2298b26ef'}   # the OLD circuit-board Ember v2 tile: never a style anchor
W, H, SH = 896, 4096, 1344
OW, OHT = 1024, 1536
STARTS = [0, 1024, 2048, 3072]          # painted in this order: 0, 1, 2 (each joins the one above), 3 (joins 2 above and 0 below, over the wrap)

STYLE = ("STYLE: crisp PIXEL ART exactly like reference image 2: hard pixel edges on a consistent small pixel grid (art pixels of about 2 by 2 output "
         "pixels), a LIMITED MUTED palette, NO soft gradients, NO airbrush, NO blur, NO smooth 3D-render shading, NO glossy volumes: gritty high "
         "micro-detail, every ice ridge, crack, floe edge, wave crest and foam line drawn as small hard pixel clusters with one-pixel highlights and "
         "shadows, like the reference. NO black outlines round objects. ABSOLUTELY NO pink, magenta or purple.")
VIEW = ("VIEW: the camera is very high and looks STRAIGHT DOWN (orthographic aerial map view, north is up). No horizon, no perspective, no vanishing "
        "point. Everything is SMALL, as seen from the edge of the atmosphere: an ice floe a few pixels to a hundred across, a pressure-ridge block 2 to 4 "
        "pixels, a wave crest one or two pixels thick. Keep that scale everywhere.")
PLAN = ("Reference image 1 is a flat colour-coded PLAN (a map, not art) of exactly the area you paint, at exactly the framing of your output. PAINT THE "
        "FINISHED GROUND OVER THIS PLAN: every edge, lead, ridge, shoal, reef and shelf line stays at the same position, size and angle as in the plan and "
        "runs off the picture's edges exactly where the plan's does (the result is stitched to its neighbours: no vignette, no border, no edge-specific "
        "shape, nothing centred for composition). The plan is deliberately bare and flat: do NOT copy its flat colours or its emptiness; give every "
        "surface its own natural texture as described below.")
NATURE = ("This is WILDERNESS: no buildings, no roads, no vehicles, no ships, no people, no animals (living things are added later by the game), no "
          "human objects of any kind except the ONE small thing the text names. NO repeated stamp, no regular grid, no tiling texture, no noise "
          "pattern: every floe, crack, crest and drift is its own hand-placed shape following the natural logic the text gives.")
ONLY = ("PAINT ONLY WHAT IMAGE 1 SHOWS: the key describes the WHOLE world; anything it names that is not drawn in image 1 (a sandbank, a reef, "
        "a buoy, a berg, a nunatak, a lake, a polynya ...) lies elsewhere in the world and must NOT appear in this picture. Never add a feature of your own.")
NO = "HARD NO: horizon, sky, clouds, fog, flying things, people, animals, UI, text, letters, numbers, labels, map symbols, frame, watermark. Do not edit any other file, do not commit."
STYLE_NOTE = ("Reference image 2 is the game's APPROVED PIXEL-ART LOOK, cut from two other finished grounds (left: sea ice, a ship channel and harbour "
              "water from a frozen port; right: an industrial town on dark ground): match ITS PIXEL SIZE, its crisp hard-edged clusters, its gritty "
              "micro-detail, its muted limited colour ramps and the way it draws ice, water and rock. Take ONLY the look: not its subjects, its layout, "
              "its buildings or (for the right half) its colours. SAME ARTIST: every backdrop in this game must look painted by ONE hand -- the anchors' texel scale, hard-edged clusters, dithering habits, light from the UPPER LEFT, their value range and their muted saturation; only the palette and the materials change from world to world.")

FROST_PAL = ("PALETTE (Frost's own ground palette, keep it): navy to near-black water, blue-grey and steel-blue ice, frost-white snow, dark slate rock. "
             "Cool blue-white family only: no green, pink, purple or aurora tint anywhere. Low cold light from the upper left; short blue shadows to the lower right.")
WORLDS = {
 'frost_v1': dict(
  sibling=('the LEFT panel is the SAME PLANET\'s sea ice and channel water, cut from Frost\'s approved ground (Port Halvard): this ice must read as the '
           'same planet -- match ITS snow, ice and sea-water colours and its light exactly; '),
  crop=((ANCHOR_FROST, (448, 400, 896, 1744), 1.95), (ANCHOR_EMBER, (300, 2300, 748, 3644), 1.5)),
  world=('FROST world, "The Long Lead": open PACK ICE far out on a frozen sea in midwinter, no coast in view. A steady wind blows from the WEST '
         '(left); a current runs NORTH (up) under the ice'),
  key=("Plan key: PALE BLUE-GREY on the LEFT = the OLD PACK: big old floes welded together by refrozen cracks (thin darker lines), low rounded old "
       "pressure ridges (white strips with a pale drift tail to their right). The large PALEST rounded shape on the left = THE OLD FLOE, a thick "
       "multi-year floe; its BLUE ovals = last summer's melt ponds, frozen. NAVY-BLACK strip down the middle = THE LONG LEAD, open black water; "
       "DARK SLATE parts of the lead = old stretches skinned over with thin grey new ice (nilas), with one fresh crack down them. Dashed pale edge = "
       "brash ice. Dark wedges branching right = side leads. The half-disc of black water = the polynya. MID GREY-BLUE on the RIGHT = the drifting "
       "pack: pale angular shapes on it = floes (small and angular by the lead, big further right), the grey between them = brash and young ice. "
       "White diagonal strips with blocks = THE GREAT RIDGE (a pressure ridge of rubble), cut by the lead, its right half offset upward. The white "
       "rectangle = a TABULAR ICEBERG frozen in; the black tongue below it = its wake of open water with brash. The tiny orange mark on the old floe "
       "= the ONE human trace: a small tilted survey beacon mast half buried in a snow drift."),
  palette=FROST_PAL,
  dense=("DETAIL: on the ice, wind-carved sastrugi and snow drifts all running LEFT TO RIGHT (the wind), with drift tails to the RIGHT of every "
         "ridge and hummock; hummocks on the old floe; rubble blocks along ridges with blue shadows; refrozen cracks as thin dark seams; the floe edges "
         "crisp with a thin bright rim and a dark waterline; brash ice as tiny pale plates crowding the lead's edges; grey nilas with finger-rafting "
         "and frost flowers on the old stretches; the open lead and polynya black-navy with only tiny ice plates and a very faint ripple. The water "
         "stays the darkest, calmest thing. NO marks in the water: no dotted or dashed line, no diamonds, no symbols. Floes are irregular broken "
         "slabs, every one a different angular shape (never a row of identical hexagons), each with its own cracks and snow drifts. The polynya's rim "
         "is ragged, broken along the floe edges round it, never a clean curve."),
  sections=[
   "TOP: the lead's OLD stretch skinned over with dark grey nilas, a fresh crack down it; a side lead (also refrozen) branching right. LEFT: the old "
   "pack with refrozen cracks and a low old ridge; THE OLD FLOE (frozen blue melt ponds, hummocks, the tiny survey beacon half buried in a drift). "
   "RIGHT: drifting pack, small angular floes by the lead, big floes further right with grey brash between them. BOTTOM: the lead turns to OPEN "
   "BLACK WATER.",
   "TOP: the bottom of the Old Floe on the left. MIDDLE: THE LONG LEAD, open black water, widening, brash ice crowding its edges; a young side lead "
   "(black) branching right and zigzagging along floe edges, pinching out. LEFT: the old pack, welded floes, two low rounded old ridges with "
   "drift tails. RIGHT: drifting pack; small sheared floes by the lead, big floes further out. LOWER MIDDLE: THE POLYNYA, the lead's widest point, a "
   "broad half-disc of black open water on the lead's right side. BOTTOM: another young side lead branching right.",
   "TOP: the open lead with a young side lead branching right. UPPER MIDDLE: the lead narrows and turns back to old grey nilas. MIDDLE RIGHT: THE "
   "GREAT RIDGE's right half: a long line of piled rubble blocks crossing the drifting pack diagonally from the lead up to the right edge, snow "
   "drifted on its right (downwind) side. LEFT: the old pack, a low old ridge. BOTTOM LEFT: the Great Ridge's LEFT half, crossing the old pack "
   "diagonally from the left edge up to the lead (lower than the right half: the lead has cut it and the pack carried the right half north).",
   "TOP LEFT: the top end of the Great Ridge's left half. UPPER RIGHT: THE BERG: a flat-topped tabular iceberg frozen into the pack, sharp "
   "straight edges, a rubble bow-wave piled on its upper face; BELOW it its WAKE: a tongue of black open water with brash. A refrozen side lead "
   "runs from the lead toward the berg. LEFT: old pack with a low old ridge. The lead down the middle: old grey nilas with a fresh crack, seal "
   "breathing holes (tiny dark dots) along it. RIGHT: drifting pack."]),
 'frost_v4': dict(
  sibling=('the LEFT panel is the SAME PLANET\'s ice sheet, cut from Frost\'s approved ground (Port Halvard): this ice must read as the same '
           'planet -- match ITS snow and ice colours and its light exactly (darker: this is night); '),
  crop=((ANCHOR_FROST, (0, 3400, 448, 4744), 1.95), (ANCHOR_EMBER, (300, 2300, 748, 3644), 1.5)),
  world=('FROST world, "The Varr Ice Stream" at NIGHT: inland on a continental ICE SHEET under a bright moon. One ice stream, a river of fast glacier '
         'ice, flows DOWN the picture through the slow ice of the plateau; the katabatic wind also blows down the picture'),
  key=("Plan key: PALE BLUE-GREY = the PLATEAU, slow ice under wind-packed snow (short vertical strokes = sastrugi running top to bottom). "
       "MID STEEL-BLUE band = THE ICE STREAM (fast, smooth glacier ice). DARK GREY stripes along it = MORAINES (rock debris carried on the ice). "
       "Short black diagonal strokes along both edges of the stream = SHEAR-MARGIN CREVASSES. Black arcs across the stream = the ICEFALL's "
       "transverse crevasses, pale blocks among them = SERACS. Wide light/dark arcs below it = OGIVES. Dark polygons = NUNATAKS (rock peaks through "
       "the ice), a dark cap above each = its wind scoop, BRIGHT BLUE below each = blue ice scoured in its lee. The bright blue tongue on the right = "
       "THE DEAD LOBE, stagnant blue ice spilling off the stream, rimmed by an end moraine. The blue oval = a frozen melt lake. The stream joining "
       "from the upper left = the west tributary. The tiny orange mark = the ONE human trace: the top of an old radio mast with a rag of flag, nearly "
       "buried in snow."),
  palette=("PALETTE (Frost's own, darker: night): deep navy shadow, moonlit blue-grey and steel-blue ice, cold silvery snow highlights, BLUE ICE in "
           "saturated cobalt only where the plan shows it, dark slate rock and moraine. The MOON lights from the upper LEFT: every serac, crevasse "
           "lip, ridge and nunatak casts a long blue shadow to the LOWER RIGHT. No warm light anywhere, no aurora tint, no green, pink or purple."),
  dense=("DETAIL: crevasses as sharp black slits with a bright upper lip and snow bridges; seracs as tilted blocks with shadow; flow-stripe "
         "foliation along the stream; moraines as gritty dark rubble bands; sastrugi and snow dunes on the plateau all running top to bottom; "
         "drift tails below each nunatak; wind-polished blue ice with fine cracks; the lake's radial cracks. Calm and readable in the stream's middle."),
  sections=[
   "TOP: the smooth stream between its moraines, shear-margin crevasses down both edges, plateau both sides. UPPER LEFT: the north NUNATAK "
   "(rock peak, wind scoop above, blue ice below); right beside its blue ice the tiny buried radio mast. MIDDLE: the WEST TRIBUTARY entering from "
   "the left edge and flowing down-right toward the stream. BOTTOM RIGHT: the frozen melt lake on the plateau.",
   "TOP: THE CONFLUENCE: the tributary joins the stream, its moraines merging; the frozen lake on the right plateau. MIDDLE: the smooth stream "
   "between its moraines, shear crevasses down both edges. LOWER: THE ICEFALL: the whole stream broken by curved transverse crevasses and toppled "
   "seracs (a chaos of tilted, broken ice blocks of every size, not neat cubes). BOTTOM: the first OGIVES below it. The plateau's snow keeps "
   "EXACTLY the sastrugi pattern, direction and scale of the finished band above.",
   "TOP: the foot of the icefall. UPPER HALF: THE OGIVES: light and dark bands bowed downward across the stream. UPPER LEFT: the west NUNATAK "
   "with blue ice below it. LOWER RIGHT: THE DEAD LOBE: the stream's right edge spills out right past the EAST NUNATAK into a stagnant tongue of "
   "blue ice with an end moraine. Plateau both sides.",
   "TOP RIGHT: the end of the dead lobe and its end moraine. MIDDLE: the smooth stream between its moraines, shear crevasses down both edges; "
   "plateau both sides with sastrugi. No ogives, no icefall, no nunatak in this picture."]),
 'tide_v1': dict(
  crop=((TIDE_SIBLING, (224, 3100, 672, 4444), 1.0), (ANCHOR_FROST, (300, 1800, 748, 3144), 1.95), (ANCHOR_EMBER, (300, 2300, 748, 3644), 1.5)),
  sibling=('the LEFT panel is the SAME PLANET\'s open sea, cut from Tide\'s approved ground (The Drowned Harbour City): this sea must read as the '
           'same planet -- match ITS water colours, its wave texture and its light exactly; '),
  world=('TIDE world, "The Hollin Bank": OPEN SEA over the edge of a continental shelf on an ocean planet, no land anywhere. ONE long swell rolls '
         'in from the lower left (south-south-west); a current runs UP the picture (north) along the shelf edge'),
  key=("Plan key: the thin lines crossing everything = the SWELL CRESTS, all parallel, one direction; over the shelf they bend back and crowd "
       "together. JADE on the LEFT = THE SHELF (shallower water). DARK TEAL band = the DROP-OFF at the shelf edge. NEAR-BLACK GREEN on the RIGHT = THE "
       "DEEP. Paler jade spur = THE HOLLIN BANK; PALE jade crescent with a brown-grey line = THE REEF at its tip; WHITE lines just below the reef = "
       "BREAKING SURF (the only foam). Paler oval behind the reef = a calm LAGOON with dark kelp. The sand-coloured shape = THE SANDBANK (sand awash), "
       "white surf on its lower-left face. The dark notch in the shelf = an underwater CANYON. Dotted pale line = the CURRENT SEAM (foam, weed and "
       "slick). Short stacked strokes = a TIDE RIP (short steep chop). The tiny black-and-red dot on the reef = the ONE human trace: a small "
       "isolated-danger buoy."),
  palette=("PALETTE (Tide's own, keep it): green-black deep sea, deep teal, jade and pale jade shallows, warm sand only on the Sandbank, white-mint "
           "foam ONLY where waves break (the reef, the Sandbank, a little in the rip). Overcast cool daylight. No land, no neon, no bright blue, no "
           "pink."),
  dense=("DETAIL: swell crests as long parallel lines of darker trough and lighter crest, all one direction, closer together and bent over the "
         "shelf, wrapping round the bank; the reef's breakers as white foam lines peeling in sets with spray, the lagoon smooth and pale with dark "
         "kelp beds; sand ripples and pale sand showing through the shallows; the seam as a thin wavering line of foam scum and amber weed with a "
         "glassy slick beside it; the rip as short choppy white-flecked waves. NO breaking foam anywhere else. THE DEEP (the plan's plain dark "
         "right side) is NOT flat and NOT ruled lines: paint it as the SAME PLANET's open sea in the LEFT reference panel -- green-black water "
         "covered in a fine chop of small hard-edged pixel wave clusters (dark troughs, teal-grey facets, a rare one-pixel glint) riding the long "
         "swell, darker and calmer than the reference's harbour mouth, no whitecaps."),
  sections=[
   "LEFT: the shelf, swell crests crowding and bending. CENTRE-LEFT: the drop-off band and the current seam running up. RIGHT: the deep, long "
   "regular swell. MIDDLE-LEFT: THE CANYON, a dark notch where deep water reaches into the shelf (the swell bends round it). Nothing else: no "
   "sandbank, no reef, no buoy, no surf in this picture.",
   "LEFT: the shelf. MIDDLE: THE HOLLIN BANK begins to reach out to the right: paler shoaling water, the seam curving round it, a TIDE RIP of short "
   "chop off its tip. RIGHT: the deep. BOTTOM: THE REEF on the bank's tip: breakers peeling on its lower side, a calm pale lagoon with kelp behind "
   "it (above), the tiny buoy on the reef.",
   "TOP: the reef and the bank's lower slope. MIDDLE: the shelf narrows back; the seam runs up along the drop-off. LEFT: the shelf with crests "
   "crowding. RIGHT: the deep. BOTTOM-LEFT: the top of THE SANDBANK.",
   "TOP-LEFT: THE SANDBANK: pale sand awash with ripples, white surf on its lower-left face. MIDDLE: the shelf, the seam along the drop-off. "
   "RIGHT: the deep, long regular swell. No reef, no buoy, no canyon in this picture."]),
}

def check_anchors():
    for p in (ANCHOR_FROST, ANCHOR_EMBER, TIDE_SIBLING):
        if not p or not os.path.exists(p): sys.exit('paint_wild: set ANCHOR_FROST / ANCHOR_EMBER to the two anchors')
        f = hashlib.md5(open(p, 'rb').read()).hexdigest()
        if f in OLD_FORGE: sys.exit(f'paint_wild: {p} is the OLD circuit-board Ember tile, not Forge City')

def style(name):
    """image 2: the two anchors' crops side by side (each 448 x 1344 texels -> 512 x 1536), lifted v' = 1 - (1 - v)^k so their dark stored values show"""
    out = Image.new('RGB', (OW, OHT)); n = len(WORLDS[name]['crop']); pw = OW // n
    for i, (p, box, k) in enumerate(WORLDS[name]['crop']):
        src = np.asarray(Image.open(p).convert('RGB')); x0, y0, x1, y1 = box
        a = src[np.arange(y0, y1) % src.shape[0]][:, x0:x1].astype(float) / 255; v = a.max(-1); nv = 1 - (1 - v) ** k
        a = a * (nv / np.maximum(v, 1e-4))[..., None]
        out.paste(Image.fromarray((a * 255).round().astype(np.uint8)).resize((pw, OHT), Image.NEAREST), (i * pw, 0))
    d = f'{WORK}/{name}'; os.makedirs(d, exist_ok=True); out.save(f'{d}/style.png'); return f'{d}/style.png'

def crop_wrap(im, y0, h):
    a = np.asarray(im); return Image.fromarray(a[np.arange(y0, y0 + h) % im.height])

def prepare(name, k):
    c = WORLDS[name]; d = f'{WORK}/{name}'; os.makedirs(d, exist_ok=True)
    plan = Image.open(f'{WORK}/{name}_plan.png').convert('RGB')
    y0 = STARTS[k]; canvas = np.asarray(crop_wrap(plan, y0, SH)).copy()
    rows = [(y0 + i) % H for i in range(SH)]; bands = []
    for nb in range(4):
        fin = f'{d}/s{nb}.png'
        if nb == k or not os.path.exists(fin) or os.environ.get('NOBANDS'): continue   # NOBANDS: each section painted from the plan alone (stitch.py joins them)
        nrows = {(STARTS[nb] + i) % H: i for i in range(SH)}
        ov = [i for i, r in enumerate(rows) if r in nrows]
        if not ov: continue
        nimg = np.asarray(Image.open(fin).convert('RGB').resize((W, SH), Image.LANCZOS))
        for i in ov: canvas[i] = nimg[nrows[rows[i]]]
        bands.append(('TOP' if ov[0] == 0 else 'BOTTOM', round(100 * len(ov) / SH)))
    Image.fromarray(canvas).resize((OW, OHT), Image.LANCZOS).save(f'{d}/s{k}_plan.png')
    refs = [f'{d}/s{k}_plan.png', style(name)]
    extra = ''
    if bands:
        what = ' and '.join(f'the {side} {pct} percent' for side, pct in bands)
        one = len(bands) == 1
        extra = (f"\n\nIMPORTANT, ALREADY PAINTED PARTS: in reference image 1, {what} of the picture {'is' if one else 'are'} NOT plan: {'it is' if one else 'they are'} "
                 f"FINISHED ART, cut from the neighbouring paintings that yours must join. KEEP {'that band' if one else 'those bands'} EXACTLY as shown, in the same "
                 "place, pixel for pixel as far as you can. Only the flat colour-coded part of image 1 is still to be painted: paint it in exactly the style, "
                 "palette, scale and light of the finished part, and carry every lead, ridge, crack, crest, shoal and shelf line straight across the boundary so "
                 "that no seam, step or change of style shows. The SURFACE TEXTURE of the new part must be the finished part's own, at the same contrast and "
                 "brightness, right up to the boundary: no horizontal line, no band that looks smoother, flatter, darker or lighter than its neighbour. Do NOT "
                 "repeat anything from the finished part elsewhere in the picture. GENERATE the new part as a real painting (the image tool, with both references): "
                 "do NOT make it by filtering, texturing or tinting the flat plan with code -- a flat plan shape with noise on it is a failed result. Only the "
                 "pasting-back of the finished band may be done with code.")
    prompt = (f"You are making ONE game-art ground painting for \"Pause\", a vertical phone-portrait 2D shooter. {c['world']}.\n\n{VIEW}\n\n{PLAN}\n{c['key']}{extra}\n\n"
              f"WHAT IS IN THIS AREA (positions are in the plan):\n{c['sections'][k]}\n" f"{ONLY}\n\n{NATURE}\n{c['dense']}\n\n{c['palette']}\n\nREFERENCE IMAGE 2, the SAME PLANET: {c['sibling']}the other panel(s) are the style anchors described next.\n{STYLE_NOTE}\n\n"
              f"FLIGHT LANE: the ship flies over the middle of the picture. The middle third of the width must stay readable: lower contrast than the sides, "
              f"no tiny bright speckle.\n\n{STYLE}\n\n{NO}\n"
              f"Paint ONE opaque PORTRAIT image, 1024 wide by 1536 high (2:3), filled edge to edge, and save it to the exact output path at the end.\n"
              f"Output: write the final PNG to {d}/s{k}.png\n")
    open(f'{d}/s{k}.md', 'w').write(prompt)
    return d, refs

def run(name, k):
    check_anchors()
    d, refs = prepare(name, k)
    if os.path.exists(f'{d}/s{k}.png'): print('exists', name, k); return
    r = subprocess.run([REPO + '/scripts/codex-art.sh', d, f'{d}/s{k}.md', f'{d}/s{k}.last'] + refs,
                       stdout=open(f'{d}/s{k}.log', 'w'), stderr=subprocess.STDOUT)
    print(name, k, 'rc', r.returncode, 'ok' if os.path.exists(f'{d}/s{k}.png') else 'NO OUTPUT', flush=True)

if __name__ == '__main__':
    for a in sys.argv[1:]:
        n, k = a.split(':'); run(n, int(k))
