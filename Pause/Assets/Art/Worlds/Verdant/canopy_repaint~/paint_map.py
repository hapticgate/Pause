"""Canopy repaint of a whole Verdant story loop, four sequential Codex sections over the CURRENT art (layout kept), each section handed
the finished band of the neighbour(s) painted before it.   python3 paint_map.py <key: v1|v2|v4> [--from k]
Writes WORK/<key>/s<k>.png (1024 x 1536 = tile rows start-160 .. start+1184 at 8/7)."""
import sys, os, subprocess, numpy as np
from PIL import Image
SCR = '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/canopy'
WS = '/Users/sina/Developer/Pause/.claude/ws-verdant-canopy'
RES = WS + '/Pause/Assets/Art/Backgrounds/Resources/Worlds/Verdant/Backdrop3/'
ART = WS + '/Pause/Assets/Art/Worlds/Verdant/'
CODEX = '/Users/sina/Developer/Pause/scripts/codex-art.sh'
STARTS = [0, 1024, 2048, 3072]; CTX = 160; SPAN = 1024 + 2 * CTX; BAND = 366      # 320 tile rows at 8/7
H, W = 4096, 896

COMMON_VIEW = """VIEW: the camera is very high and looks STRAIGHT DOWN (orthographic aerial map, north up). One sun: light from the UPPER LEFT, shadows fall to the LOWER RIGHT. No horizon, no perspective. Everything is small: a hut roof is 14 to 24 pixels across, a big tree crown 30 to 45."""

CANOPY = """THE WHOLE POINT OF THIS REPAINT: in image 1 the forest is a uniform speckle of leaf clusters, like a painting seen too close, with no individual trees, no depth and no scale; water is speckle noise; forest meets water with no bank. PAINT THE FOREST AS INDIVIDUAL TREE CROWNS seen from straight above, like a real aerial orthophoto ({aerial}):
- every crown a separate, readable, roughly round object with a CRISP outline against its neighbours: a lit UPPER-LEFT rim, a mid-tone body of small lumpy leaf clusters, a darker core and a SHADED LOWER-RIGHT side;
- every crown CASTS a dark shadow down and to the right onto what lies below it (forest floor, water, a smaller crown);
- VARIED SIZES with a clear hierarchy: a few big emergent crowns (30 to 45 pixels across) standing above the rest, many mid crowns (14 to 24), small understory bushes (6 to 10) in the gaps;
- {species}
- leave GAPS and small CLEARINGS between crowns where the forest floor shows ({floor});
- at every forest/water edge: a darker wet bank, crowns overhanging the water, roots in the shallows, the trees' shadows and dark reflections on the water.
WATER: {water} NEVER diagonal hatching, never speckle noise.
ROCK (cliffs, towers, boulders, stone ruins): crisp faceted pixel rock: hard silhouettes, flat lit UPPER-LEFT planes, dark lower-right faces, cracks and ledges, moss and wet streaks, ferns and roots at the base, a cast shadow down-right, a damp dark ring where it meets the ground or water."""

STYLE = """Reference image 3 shows crops of THIS GAME's approved ground art (a snowy harbour town and a volcanic foundry town): copy ONLY ITS RENDERING: crisp pixel art with hard pixel edges, clear objects with hard silhouettes, light from the upper left, dark crevices, real cast shadows, a clear big-to-small shape hierarchy, a limited muted palette in short stepped ramps, gritty micro-detail. NOT its snow, ice, lava or blue colours and NOT its content. Reference image 4 shows crops of the SAME PLANET's approved jungle (the Swallowed City): its tree crowns, moss and water are the planet's material -- your crowns must look like they grew on the same planet, drawn by the same artist's hand. Do NOT copy image 1's rendering (it is only the layout), and copy nothing from image 4's content (no roads, no ruins).

STYLE: crisp pixel art, hard pixel edges, no soft gradients, no airbrush, no painterly brush strokes, no blur, no glow, no storybook look, no black outlines. FLIGHT LANE: the middle third of the width stays a little calmer and lower in contrast, no tiny bright speckle. HARD NO: sky, clouds, fog, horizon, people, animals, boats under way, text, labels, frame, watermark, pink, magenta or purple. Do not edit any other file, do not commit."""

MAPS = {
 'v2': dict(world='verdant2', title='VERDANT world, "Hullhaven, the Landing Delta" (the Swamp Delta)',
  place='The lower reach of a jungle planet\'s great river crossing a flat, hot delta of mangrove, reed beds and backswamp; a mostly abandoned stilt town (Hullhaven) round a colony-ship wreck, rice paddies and a grazing commons on the island nose, a broken dyke with a sand splay and drowned polders, a lily lake (the Lily Mere: giant lily pads), a fishing camp and a fish weir in the Mangrove Narrows, and at the head of the delta a group of grey limestone KARST towers with an old survey post and a radio mast on the biggest. Quiet, humid, half-abandoned.',
  aerial='the Sundarbans mangrove forest and Borneo peat swamp forest canopy from a drone',
  species='THREE species, each its own leaf colour and shape: round broadleaf mangrove (deep bottle green, dense, cauliflower-lumpy), nipa / fan palms (spiky star-shaped fronds, dull olive-yellow, along the water and in wet gaps), a taller emergent hardwood (lighter moss-olive, broad and lobed); plus a few DEAD grey snags (bare branching trunks from above) in the backswamp',
  floor='dark peat, moss, black-water pools, fallen grey logs',
  water='the river is calm slate-jade water, darker in the deep middle, with a few long gentle current lines running WITH the river, soft dark reflections of the bank trees, a few small ripple rings. The marshes, creeks and the mere are dark tea-green, still and glassy, with lily pads, drifts of floating duckweed, fallen logs and tufts of reeds round their edges.',
  palette='muted and humid: dull olive, moss and deep bottle greens with green-black shadows (never lime or neon), muted slate-jade river, dark tea-green marsh water, straw-olive reeds and rice, grey-buff sand, grey limestone, rust on the wreck, grey weathered timber. Overall DARK to medium (most of the picture between 15 and 40 percent value), shadows deep.',
  extra={2: 'THE LILY MERE (the round lily lake with giant lily pads in the lower left of this area): its shores are natural -- NO raised rim, NO ring bank, NO curved reed-grown arc or trace of an old embankment anywhere round it, above its creek in particular: there the swamp forest and loose reed tufts come straight down to the water in an irregular shore. Keep the mere, its giant pads and its one creek to the river where they are.', 0: 'THE KARST (upper left of this area): the three or four grey limestone towers with the survey post must be repainted as the BIG ROCK SET PIECE in the anchors\' hand, at exactly the same footprint and position: hard faceted fluted silhouettes, flat lit upper-left planes and ledges on the tower tops, dark lower-right faces and deep vertical cracks, moss and dark wet streaks down the faces, ferns, roots and small trees on the ledges and tops, a long cast shadow down-right onto the forest, and a damp dark ring with reeds and a little lapping water where its foot meets the marsh. The hut, the grassed landing pad and the radio mast on the biggest tower stay exactly where they are.'}),
 'v1': dict(world='verdant', title='VERDANT world, "The Highland Edge" (Autumn Canopy)',
  place='The highlands where the planet\'s great river is young: the edge of a high plateau ending in one long tall cliff (the Edge) down the east side above a low valley; a rocky ridge with bare peaks (the West Ridge) down the west side; the Upper River meandering on the plateau, the Great Fall over the Edge with its plunge pool, the Lower River down the valley with gravel bars and an oxbow lake, the Old Ones\' ruined stonework (a stone weir, an arched aqueduct over a ravine, a stair down the cliff with a shrine of three roofless towers, curved field terraces now an open meadow), a highland lake (the Tarn) ringed with larches and a lone hermit\'s hut. Late autumn, quiet, almost nobody.',
  aerial='a temperate autumn forest seen from a drone: the Appalachians or the Carpathians in October',
  species='THREE kinds, each its own colour and shape: autumn broadleaf crowns (round and lobed, in dull RUST, OCHRE, OLIVE and DULL GOLD -- each crown one colour, neighbours different), dark green-black CONIFERS (small pointed star-shaped crowns with a clear lit side, in groups on the poorer plateau ground and the ridges), golden LARCHES round the Tarn (narrow cones); plus a few bare grey dead snags',
  floor='brown leaf litter, moss, grey rock outcrops, fallen logs',
  water='the rivers are calm, dark cool slate-teal water with long current lines running with the flow, pale gravel bars, white water ONLY at the falls and their plunge pools; the Tarn and the oxbow lake still and glassy with dark reflections of the trees and a few fallen logs at the shore.',
  palette='muted, worn, late autumn: broadleaf crowns in rust, dull ochre, olive and dull gold with dark green-black evergreens; never neon or saturated orange, never bright yellow; slate-teal water; grey and brown-grey rock. Overall DARK to medium (most of the picture between 15 and 40 percent value), shadows deep; reds are dull rust, never crimson.',
  extra={}),
 'v4': dict(world='verdant2', title='VERDANT world, "The Sinkhole Forest"',
  place='Old-growth forest on a limestone plateau far from the great river: closed canopy over karst. A hidden river shows only where the cave roof fell in: a chain of CENOTES (sheer round shafts with mossy rims and dark water far below; the Great Cenote the biggest, with an explorers\' camp -- a small tent and a rope ladder -- on its west rim and the OLD MOTHER, one giant emergent tree, on its rim), an uvala where two run together, one karst window where the river runs open between a cave mouth and a swallow hole; shallow dells; a grassy glade (an old filled sinkhole); the Stone Forest (a patch of bare pale limestone pinnacles); two storm blowdowns where trees lie felled in rows. Painted at DAY values like image 1 (the game darkens it to night).',
  aerial='the old-growth karst forests of Belize and the Yucatan (cenotes) and the tsingy of Madagascar seen from a drone',
  species='THREE kinds, each its own colour and shape: huge old-growth broadleaf crowns (deep moss and bottle green, broad and lobed, the biggest of any Verdant map), strangler figs and mid-storey broadleaf (darker olive, lumpier), and tree ferns / palms (spiky star crowns, dull olive) in the damp dells and on the cenote rims; plus a few bare grey dead snags',
  floor='dark humus, moss, grey limestone outcrops, fallen logs',
  water='the cenote and window water is very dark, still and glassy far below the rims, with a few pale glints and floating leaves; the shaft walls are sheer grey rock with moss, ferns and hanging roots, lit on the lower-right inner wall (the light comes from the upper left) and dark on the upper-left inner wall.',
  palette='muted, cool and deep: moss, bottle and blue-green crowns with green-black shadows (never lime or neon), pale grey limestone, black-green water. Same values and colours as image 1 overall, shadows deep.',
  extra={}),
}

def ctx_rows(start): return np.arange(start - CTX, start - CTX + SPAN) % H

def prep(key, k, work):
    c = MAPS[key]
    mid = Image.open(RES + key + '/mid.png').convert('RGB'); a = np.asarray(mid)
    img = np.asarray(Image.fromarray(a[ctx_rows(STARTS[k])]).resize((1024, 1536), Image.LANCZOS)).copy()
    bands = []
    if k > 0:
        prev = np.asarray(Image.open(f'{work}/s{k-1}.png').convert('RGB').resize((1024, 1536), Image.LANCZOS))
        img[:BAND] = prev[1536 - BAND:]; bands.append('TOP')
    if k == 3:
        first = np.asarray(Image.open(f'{work}/s0.png').convert('RGB').resize((1024, 1536), Image.LANCZOS))
        img[1536 - BAND:] = first[:BAND]; bands.append('BOTTOM')
    Image.fromarray(img).save(f'{work}/in{k}.png')
    plan = ART + f'backdrop_story_{key}~/plan.png'
    pl = np.asarray(Image.open(plan).convert('RGB'))
    Image.fromarray(pl[ctx_rows(STARTS[k])]).resize((1024, 1536), Image.LANCZOS).save(f'{work}/plan{k}.png')
    if bands:
        bt = ' and the '.join(bands)
        btxt = (f"ALREADY PAINTED: in image 1 the {bt} 24 percent of the picture is NOT the old art: it is the FINISHED NEW painting of the "
                f"neighbouring area, which yours must join. KEEP that band EXACTLY as shown, pixel for pixel as far as you can (same crowns, shores, "
                f"rocks, colours), and carry every crown size, shore, river, cliff and texture straight across its boundary so no seam, step or "
                f"change of style shows. The rest of image 1 is the OLD art to repaint.")
    else:
        btxt = ''
    prompt = f"""You are REPAINTING one game-art ground painting for "Pause", a vertical phone-portrait 2D shooter. {c['title']}. {c['place']}

{COMMON_VIEW}

Reference image 1 is the CURRENT painting of exactly this area at exactly this framing. Its LAYOUT is approved and must stay: every river, shore, lake, marsh, creek, cliff, rock, ruin, building, walk, field and clearing stays at the same position, size and angle (shorelines within a few pixels) and runs off the picture's edges exactly where image 1's does (the result is stitched to its neighbours: no border, no vignette, nothing centred). Do not add or remove any landmark. Reference image 2 is the flat colour-coded PLAN of the same area (a map, not art), for where forest, water and open ground are.
{btxt}

{CANOPY.format(**c)}
{c['extra'].get(k, '')}

PALETTE: {c['palette']} NO pink, magenta or purple.

{STYLE}

Paint ONE opaque PORTRAIT image, 1024 wide by 1536 high (2:3), filled edge to edge, and save it to the exact output path at the end.
Output: write the final PNG to {work}/s{k}.png
"""
    open(f'{work}/s{k}.md', 'w').write(prompt)
    return [f'{work}/in{k}.png', f'{work}/plan{k}.png', SCR + '/jobs/in_anchor.png', SCR + '/jobs/in_v3.png']

def main():
    key = sys.argv[1]; k0 = int(sys.argv[sys.argv.index('--from') + 1]) if '--from' in sys.argv else 0
    only = '--only' in sys.argv
    work = f'{SCR}/maps/{key}'; os.makedirs(work, exist_ok=True)
    for k in range(k0, 4):
        for attempt in range(2):
            refs = prep(key, k, work)
            subprocess.run([CODEX, work, f'{work}/s{k}.md', f'{work}/s{k}.last'] + refs, stdout=open(f'{work}/s{k}.log', 'w'), stderr=subprocess.STDOUT)
            if os.path.exists(f'{work}/s{k}.png') and abs(Image.open(f'{work}/s{k}.png').size[0] / Image.open(f'{work}/s{k}.png').size[1] - 2 / 3) < .02: break
            print(key, k, 'retry', flush=True)
        print(key, 'section', k, 'done', os.path.exists(f'{work}/s{k}.png'), flush=True)
        if only: break

if __name__ == '__main__':
    main()
