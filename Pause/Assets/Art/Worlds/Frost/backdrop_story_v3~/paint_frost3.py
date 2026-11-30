"""Frost v3 "Jernberg" stage-2 painting: the shared story_sketch/paint.py machinery (constants, crop_wrap) with this layout's own world entry,
the reference-2 text for the two style anchors (crops of ONLY Frost v2 Port Halvard and Ember v2 Forge City: frost3_style_anchor.png) and the
user's pixel-art style line. Run:  WORK=<dir> python3 paint_frost3.py 0 1:... (sections; k:ignore,ignore)"""
import os, sys, subprocess, numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE+'/../../src~/story_sketch')
import paint as P
WORK=os.environ.get('WORK', HERE+'/work')
REPO=os.environ.get('REPO', os.path.abspath(HERE+'/../../../../../..'))
W,H,SH,OW,OHT=P.W,P.H,P.SH,P.OW,P.OHT
C=dict(
 plan='frost3_plan.png', style_file=WORK+'/frost3_style_anchor.png', starts=[520,1600,2700,3760],
 world=('FROST world, "Jernberg, the mine at the head of the Ore Line": an ABANDONED iron mine and its company town on the inland tundra of an ice planet, in deep winter. '
        'The MOUNTAIN (the Jernberg) runs down the LEFT side of the picture, the frozen RIVER and the RAILWAY down the RIGHT side; between them, on a level bench, the works and the town. '
        'The company left years ago; one caretaker still lives here; nature is quietly taking it back'),
 key=("Plan key: WHITE / very pale blue-white = snow (the palest band at the far left = the mountain's wind-scoured summit ridge; the slightly darker grey-blue bands right of it = the mountain's snowy slopes); "
      "the DARK SLATE curved line down the left = the mountain's steep dark ROCK face where the slope drops to the bench; short dark lines on the slope = rock ribs; "
      "concentric DARK SLATE and GREY-BLUE rings = the OPEN PIT (there is exactly ONE pit in the whole place: paint a pit ONLY where the plan shows these rings), terraced benches stepping down (deeper = lower) to a frozen grey-green PIT LAKE in its bottom; the pale brown spiral line in it = the haul road; "
      "BLUE-GREY band with a pale line down its middle on the right = the frozen RIVER (smooth snow-dusted ice, a pressure crack down the middle), darker blue-grey edges = its low snowy banks; "
      "NAVY BLACK = open water that never freezes (the warm adit stream and the warm lead in the river, the rapids round the bridge piers); "
      "the thin dark line with a brown core on the right = the railway (the Ore Line), several thin lines = the sidings of the rail yard; GREY lines = snow-ploughed roads gone drifted; "
      "the big TAN area with a brown rim = the frozen TAILINGS POND (flat pale grey-beige ice and crusted tailings, rust-stained at its edges), the grey line along its lower and right side = the earth DAM wall; "
      "BROWN-GREY ovals = flat-topped SPOIL HEAPS of waste rock; DARK GREEN ovals = stands of dark SPRUCE; GREY-GREEN blobs = leafless WILLOW and BIRCH scrub; "
      "the PALE GREY-GREEN oval with small grey-green blobs = THE FEN, a FLAT frozen bog (snow over ice, sedge tufts, willow clumps): NOT a pit, NOT a quarry, NOT a crater, no terraces; "
      "the pale grey strip with dashes = the gravel AIRSTRIP, drifted over; small boxes = buildings (grey = snow-covered roofs, brick red = brick buildings, dark = fallen-in or dark machinery); small squares in a line = power-line pylons."),
 palette=("PALETTE (Frost's own ground palette, MUTED and DARK like the reference): blue-grey and slate snow in shadow and pale blue-white snow in the light, blue-grey ice, dark slate rock, navy-black open water. Cool family only for the ground: no green, pink, purple or aurora tint in ice or snow. "
          "The only colour is IRON and age: dull rust on the wagons, the pit walls, the stained tailings and old machinery; dull brick red on the winder house and power station; dark muted spruce green; grey-brown leafless willow and birch. "
          "Warm accents ONLY where there is life, tiny and few: the caretaker's one amber lit window, the diesel shed's amber lamp, the radio mast's small red light. Every other window is DARK. Low cold winter daylight; overall dark to medium values like the reference."),
 ref2=("Reference image 2 shows four crops of THIS GAME's approved ground art (a snowy harbour town and a volcanic foundry town): copy their RENDERING exactly -- crisp pixel art with hard pixel edges on a 2 x 2 output-pixel grid, a limited muted palette, no soft gradients, no airbrush, gritty texture, high micro-detail on every surface (every roof, rail, rock and drift built from small hard-edged clusters), dark worn values. "
       "Take ONLY that rendering from it, NOT its content or layout: NO lava, NO glowing furnaces, NO harbour, NO ships, nothing orange-hot; the snow and ice colours of the harbour crops are right for this picture."),
 style_text=("STYLE: crisp pixel art, hard pixel edges, limited muted palette, no soft gradients, no airbrush, gritty high micro-detail like the reference: every surface built from small hard-edged clusters on a consistent grid of about 2 x 2 output pixels, colour in short stepped ramps (3 to 5 tones per material), no smooth blending between tones, NO anti-aliased blur, NO glow, NO painterly or storybook look, NO black outlines round objects. ABSOLUTELY NO pink, magenta or purple."),
 dense=("DETAIL TO ADD: ABANDONED BUT NOT DEAD, NATURE TAKING OVER, QUIET: snow drifted to the windowsills and against every wall, snow-loaded roofs (some sagging, a few fallen in showing dark rafters), dark empty windows, broken fences, rusted machinery half buried, "
        "snow-covered rail wagons, drifted roads with no tracks (only one ski track and one snowcat track from the caretaker's cabin), leafless willow and birch growing through the yard, the gardens and round the tailings, scrub on the spoil heaps, small spruce seedlings on the edges, "
        "animal trails (thin dotted tracks) crossing the snow and the tailings, frost-cracked concrete, rust streaks running down from iron. On the mountain: wind-scoured snow, rock ribs, scree, cornices along the crest. On the pit: stepped bench walls with rust-stained rock faces, snow on every bench, the frozen pit lake. "
        "NOTHING MOVES and NOTHING WORKS except the two warm things: the open warm water (black, with thin wisps of steam and a rim of frost) and the caretaker's cabin. NO lit windows anywhere else, NO lights on the works, NO people, NO animals drawn, NO vehicles moving."),
 sections=[
  "THIS PICTURE HAS NO PIT: no open pit, no quarry, no terraced or stepped excavation, no crater, no pond or lake of any kind (the mine's one pit is elsewhere, not in this picture). The open bench is CALM, FLAT, EMPTY snow (a few willow clumps, faint drifts): NO buildings, sheds, huts, tanks or machinery on it except the ones named here. "
"LEFT throughout: the mountain's snowy slopes and its steep dark rock face, spruce stands on its lower slope. RIGHT throughout: the Ore Line railway, then the frozen river with its low snowy banks, spruce on the far bank at the right edge. "
  "TOP: THE POWER STATION by the river: a long brick hall with a snow-loaded roof, two tall cold round brick chimneys beside it (no smoke), the snowed-over coal yard (a dark heap under snow), the switchyard (a small grid of steel frames, insulators, a transformer), a short rail spur to the coal yard; next to the hall the small DIESEL SHED (the only working thing: one tiny amber lamp at its door, a thin exhaust stack). Left of it THE FEN: a FLAT frozen bog (snow over ice, sedge tufts, willow clumps), level with the snow round it, NOT a hole. "
  "MIDDLE: JERNBERG TOWN: the company town on terraces: three rows of long narrow two-storey barracks along curving streets that follow the slope (every roof different: snow-loaded, some sagging, some fallen in), a small white wooden CHURCH with a short steeple at the top, a long SCHOOL and a CANTEEN on its cross street, the MANAGER'S HOUSE (bigger, a porch, a walled garden) on its knoll at the left at the mountain's foot, birch growing in the old gardens, drifted streets with no tracks. On the mountain's summit at the far left a tiny RADIO MAST (a thin lattice mast, its small red light) with a weather hut. A line of POWER-LINE PYLONS runs down the bench from the power station through the town, wires sagging, one pylon fallen. "
  "LOWER: at the town's foot by the road THE CARETAKER'S CABIN: a small log cabin with a snow roof, ONE amber lit window, a stovepipe, a woodpile, a small orange-red snowcat parked beside it, a single ski track running down to the river. "
  "BOTTOM: SHAFT No. 1 at the mountain's foot: a tall dark steel HEADFRAME (an A-frame tower with a wheel at its top, seen from above: its long shadow falls to the lower right) and its BRICK WINDER HOUSE; below it the ADIT, a dark tunnel mouth in the rock with a small steaming POOL of black open water in front of it, frost round its rim; from the pool a narrow black open STREAM winds right across the snow to the river.",
  "LEFT throughout: the mountain's snowy slopes and its steep dark rock face. RIGHT throughout: the Ore Line railway, then the frozen river with its low banks, spruce on the far bank at the right edge. "
  "TOP: SHAFT No. 1 (the tall dark steel headframe, its brick winder house) at the mountain's foot; the adit's steaming black pool and the black open stream winding right across the snow to the river, where it opens THE WARM LEAD: a long strip of black open water in the river ice with wisps of steam and frosted edges. "
  "MIDDLE: THE OPEN PIT cut into the mountain's flank: an oval pit of concentric terraced BENCHES stepping down (snow on every bench, the bench walls rust-stained dark rock), a frozen grey-green PIT LAKE in its bottom; the HAUL ROAD spirals down round the benches and leaves over the rim to the right; on a bench a big rusted electric SHOVEL and, lower, a rusted haul truck, both half buried in snow, left where they stopped. At the pit's right rim the CRUSHER (a dark concrete block), and from it a long covered CONVEYOR GALLERY (a narrow roofed bridge on legs) running down to the mill. "
  "BOTTOM: THE MILL: the concentrator, five big roofs STEPPED down the slope one below the other toward the lower right, each snow-loaded and rusted at the eaves, the TOP roof fallen in (dark rafters, snow inside); a round concrete SILO beside it, a conveyor to the yard; at the lower left the first flat-topped SPOIL HEAP of grey-brown waste rock with scrub on it; at the lower right the rail yard's first sidings.",
  "LEFT: two big flat-topped SPOIL HEAPS of grey-brown waste rock (terraced edges, tipping scars, snow on the flats, leafless scrub growing on them), the mountain's slope and rock face at the far left. RIGHT throughout: the railway and the frozen river, spruce on the far bank at the right edge. "
  "TOP: the bottom of THE MILL (stepped snow-loaded roofs), its round SILO and the LOADOUT bin over the sidings; THE RAIL YARD: three sidings fanning out from the main line, a long rake of eight rusted ore wagons standing under snow, one wagon TIPPED OVER on its side, leafless birch growing between the tracks, a small wooden STATION building; the drifted company road beside the yard. "
  "MIDDLE: THE TAILINGS DAM: a large flat frozen pond of pale grey-beige crusted tailings and ice, RUST-STAINED along its edges (dull orange-brown streaks), held on its lower and right sides by a long straight-ish earth DAM wall (a snowy embankment with a crest track); a pipe on trestles coming down to it from the mill; leafless willow coming back in clumps round its edges; a thin dotted animal trail (the caribou's) crossing its surface. Keep the tailings surface CALM and FLAT (it is a big open level space). "
  "BOTTOM: the bench south of the dam: open snow, and THE AIRSTRIP starting: a long straight gravel strip running top to bottom, drifted over with snow (only its edge markers and faint gravel show), a small snow-loaded HANGAR beside it at the left with a WINDSOCK on a pole.",
  "THIS PICTURE HAS NO PIT: no open pit, no quarry, no terraced or stepped excavation, no crater, no pond or lake of any kind (the mine's one pit is elsewhere, not in this picture). The open bench is CALM, FLAT, EMPTY snow (a few willow clumps, faint drifts): NO buildings, sheds, huts, tanks or machinery on it except the ones named here. "
"LEFT throughout: the mountain's snowy slopes, its steep dark rock face, spruce stands on its lower slope. RIGHT throughout: the railway and the frozen river, spruce on the far bank at the right edge. "
  "TOP: THE AIRSTRIP: a long straight gravel strip running top to bottom, drifted over (edge markers, faint gravel), the hangar and windsock at its upper left; at its LOWER end leafless WILLOW scrub has taken the strip. "
  "MIDDLE: the open snowy bench, calm, a few willow clumps; on the right THE OLD BRIDGE: the old north road comes to the river and stops; its stone/concrete PIERS still stand in the river with black OPEN RAPIDS round them (dark water, rims of ice), the deck is gone; the road continues on the far bank to the right edge. Left of the middle THE MAGAZINE: two small concrete explosives bunkers inside a low round snowy earth BERM (a raised ring of snow-covered earth on FLAT ground, NOT a hole), a track to them. "
  "BOTTOM: THE POWER STATION by the river (long brick hall, two tall cold round brick chimneys, the snowed-over coal yard, the switchyard grid, the small diesel shed); at the lower left THE FEN (a FLAT frozen bog: snow over ice with sedge tufts and willow clumps, level with the snow round it, NOT a hole); at the very bottom the first barracks roofs of the town."],
)
P.WORLDS['frost3']=C
def prepare(k, ignore=()):
    c=C; d=f'{WORK}/frost3'; os.makedirs(d,exist_ok=True)
    plan=Image.open(f'{WORK}/{c["plan"]}').convert('RGB'); y0=c['starts'][k]
    canvas=np.asarray(P.crop_wrap(plan,y0,SH)).copy()
    import shutil; shutil.copyfile(c['style_file'],f'{d}/style.png')     # (inside the painter's workdir: it reads its references there)
    stylep=f'{d}/style.png'; n=len(c['starts']); rows=[(y0+i)%H for i in range(SH)]; bands=[]
    for nb in range(n):
        fin=f'{d}/s{nb}.png'
        if nb==k or nb in ignore or not os.path.exists(fin): continue
        ny=c['starts'][nb]; nrows={(ny+i)%H:i for i in range(SH)}
        ov=[i for i,r in enumerate(rows) if r in nrows]
        if not ov: continue
        nimg=np.asarray(Image.open(fin).convert('RGB').resize((W,SH),Image.LANCZOS))
        for i in ov: canvas[i]=nimg[nrows[rows[i]]]
        bands.append(('TOP' if ov[0]==0 else 'BOTTOM', round(100*len(ov)/SH)))
    Image.fromarray(canvas).resize((OW,OHT),Image.LANCZOS).save(f'{d}/s{k}_plan.png')
    refs=[f'{d}/s{k}_plan.png',stylep]; extra=''
    if bands:
        what=' and '.join(f'the {side} {pct} percent' for side,pct in bands)
        extra=(f"\n\nIMPORTANT, ALREADY PAINTED PARTS: in reference image 1, {what} of the picture {'is' if len(bands)==1 else 'are'} NOT plan: {'it is' if len(bands)==1 else 'they are'} FINISHED ART, "
               f"cut from the neighbouring paintings that yours must join. KEEP {'that band' if len(bands)==1 else 'those bands'} EXACTLY as shown, in the same place (same buildings, roads, slopes, colours, pixel for pixel as far as you can). "
               "Only the flat colour-coded part of image 1 is still to be painted: paint it in exactly the style, palette, scale and light of the finished part, and carry every road, rail, river, slope, wall and texture "
               "straight across the boundary so that no seam, step or change of style shows where plan meets finished art: the same snow texture, the same ice cracks, at the same contrast and brightness, right up to the boundary. "
               "Do NOT repeat anything from the finished part elsewhere in the picture, and do not invent landmarks the plan does not show.")
    prompt=(f"You are making ONE game-art ground painting for \"Pause\", a vertical phone-portrait 2D shooter. {c['world']}.\n\n{P.VIEW}\n\n{P.PLAN}\n{c['key']}{extra}\n\n"
            f"WHAT IS IN THIS AREA (positions are in the plan):\n{c['sections'][k]}\n\n{P.DENSE}\n{c['dense']}\n\n{c['palette']}\n{c['ref2']}\n\n"
            f"FLIGHT LANE: the ship flies over the middle of the picture. The middle third of the width must stay readable: there the ground keeps lower contrast than at the sides and has no tiny bright speckle.\n\n{c['style_text']}\n\n{P.NO}\n"
            f"Paint ONE opaque PORTRAIT image, 1024 wide by 1536 high (2:3), filled edge to edge, and save it to the exact output path at the end.\nOutput: write the final PNG to {d}/s{k}.png\n")
    open(f'{d}/s{k}.md','w').write(prompt)
    return d,refs
def run(k, ignore=()):
    d,refs=prepare(k,ignore)
    if os.path.exists(f'{d}/s{k}.png'): print('exists',k); return
    r=subprocess.run([REPO+'/scripts/codex-art.sh',d,f'{d}/s{k}.md',f'{d}/s{k}.last']+refs,stdout=open(f'{d}/s{k}.log','w'),stderr=subprocess.STDOUT)
    print('frost3',k,'rc',r.returncode,'ok' if os.path.exists(f'{d}/s{k}.png') else 'NO OUTPUT',flush=True)
if __name__=='__main__':
    for a in sys.argv[1:]:
        f=a.split(':'); run(int(f[0]),tuple(int(x) for x in f[1].split(',')) if len(f)>1 else ())
