"""Desert v2 story loop ("The Gorge of Ammar", Art/Worlds/Desert/backdrop_story_v2~): its paint.py entry, kept in its own module so the
shared paint.py / stitch.py tables stay untouched. Work files (plan, sections, prompts, logs) go to $WORK (not the repo).
python3 desert_paint.py 0 1 3 2      (paints those sections in that order, one Codex run each, skipping any already painted)"""
import os, sys, shutil
import paint, stitch
WORK=os.environ.get('WORK','/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/desert_paint2')
# the STYLE (2026-11-30, the user: the new grounds drifted soft and painterly; the locked look is the two approved anchors, Frost v2 Port
# Halvard and Ember v2 Forge City): image 2 is crops of ONLY those two, side by side, lifted so their pixel work shows (ANCHOR_FROST /
# ANCHOR_EMBER: their mid.png, from fix/tutorial-music-song-codex@origin and feat/forge-city-story@origin)
ANCHOR_FROST=os.environ.get('ANCHOR_FROST',paint.RES+'Frost/Backdrop3/v2/mid.png')
ANCHOR_EMBER=os.environ.get('ANCHOR_EMBER',paint.RES+'Ember/Backdrop3/v2/mid.png')
ANCHOR_CROPS=((ANCHOR_FROST,(0,1750,448,3094),1.7),(ANCHOR_EMBER,(300,2300,748,3644),1.5))      # (town, rock slopes, quays / ruins, yards, ground)
paint.STYLE=("STYLE: crisp PIXEL ART exactly like reference image 2: hard pixel edges on a consistent small pixel grid, a LIMITED MUTED palette, NO soft gradients, "
            "NO airbrush, NO blur, NO smooth 3D-render shading, NO glossy or rounded volumes: gritty high micro-detail, every rock ledge, block and wall drawn as small hard "
            "pixel clusters with one-pixel highlights and shadows, like the reference. NO black outlines round objects. ABSOLUTELY NO pink, magenta or purple.")
STORY=paint.REPO+'/Pause/Assets/Art/Worlds/Desert/backdrop_story_v2~/'
paint.HERE=WORK
stitch.DEP['desert']={1:('top',),3:('top','bottom'),2:('top','bottom')}     # (3 repainted last, between 2 and 0)
paint.WORLDS['desert']=dict(
 plan='desert_plan.png', style=None, style_file=WORK+'/desert/style.png', starts=[980,2004,3028,4052],
 style_note=("Reference image 2 is the game's APPROVED PIXEL-ART LOOK, from two other worlds (left: a snowy harbour town on rock slopes; right: an industrial "
             "town on dark ground): match ITS PIXEL SIZE, its crisp hard-edged clusters, its gritty micro-detail and its muted, limited colour ramps, and the way it "
             "draws rock, walls, ruins and ground. Do NOT take its colours (no blue snow, no lava, no orange glow: use the PALETTE below), its subjects or its layout."),
 world=('DESERT world, "The Gorge of Ammar": a deep RED-ROCK CANYON cut through a sandstone plateau on a dead desert planet. A river dug it and is long gone: '
        'its floor is a dry sandy riverbed (the WASH). At a cataract in the gorge stand the ruins of AMMAR, an ancient temple city: stone houses on the benches, homes cut into the '
        'cliffs, a stepped temple on a rock island, a broken dam upstream. The west plateau (LEFT edge) is a dune sea, the east plateau (RIGHT edge) bare wind-scoured caprock'),
 key=("Plan key: PALE CREAM bands = the hard CAPROCK at each rim (the canyon's edge seen from above). RED-RUST bands = the LIT EAST WALL (cliff faces, stepped in red sandstone layers, "
      "lit by the sun). DARK BROWN bands = the SHADED WEST WALL (the same cliffs in shadow). The thin darker strip at each wall's foot = talus (scree). Mid terracotta = the gorge FLOOR "
      "(benches of old river terrace: firm reddish ground, small stones). Pale SAND strip down the middle = the WASH, the dry riverbed (soft pale sand with faint braided channel lines, "
      "smooth, calm). Orange-tan areas at the far left = the WEST DUNE SEA on the plateau (dune crests run top to bottom). PALE GREY-WHITE = dry silt and salt CRUST of the old reservoir. "
      "BLACK band = a basalt DYKE (a dark rock ridge on the plateaus, the black lip of a dry waterfall in the gorge). GREY-BROWN = flood gravel and cobbles. Cream / tan boxes and strips = "
      "ruined stone buildings (roofless: you see walls and rooms from above), tiny dark rectangles = carved doorways in the cliff. TEAL with green dots = a spring pool with palms."),
 palette=("PALETTE: a RED ROCK canyon: rust, terracotta, brick red and burnt orange sandstone walls with cream and pale ochre layers, deep warm UMBER-BROWN shadows (shadows are brown, never "
          "purple or blue), warm pale sand in the wash, pale bone-cream stone for the ruins, pale grey-white salt crust. Accents are tiny and few: the green of the spring and its palms. "
          "Hot clear daylight, overall medium brightness: the wash is the palest thing but never white; no glare. NO lilac, NO purple, NO pink, NO blue water anywhere except the one small spring pool."),
 dense=("DETAIL TO ADD: canyon walls with real geology: horizontal sandstone strata seen from above as stepped ledges following the rim's curve, vertical cracks, alcoves, fallen blocks at the foot, "
        "scree fans; the caprock rim with a crisp lip and a little overhang shadow; the west dune sea with sharp dune crests and ripples; the east caprock with long smooth wind-polished "
        "yardang ridges and bare slickrock; the wash with faint braided channels, ripples, a few small boulders and dry driftwood. RUINS: every building is a ROOFLESS stone ruin seen from above "
        "(wall tops, room outlines, collapsed rubble, sand drifted into corners), joined in irregular rows along the streets; no two alike; NO intact roofs, NO modern buildings, NO vehicles, "
        "NO tents (living things are added later by the game). Everything at the plan's scale: a ruined house is about 14 to 24 pixels across. "
        "MOOD: abandoned, but not too abandoned: quiet, a little life, NATURE TAKING OVER: tufts of dry grass and low thorn scrub in the ruins' corners and along the "
        "wash's banks, a few small acacia-like trees on the benches, creepers on the dam and the temple steps, sand drifted into the rooms; small, sparse and muted, never a forest."),
 sections=[
  ("TOP: the south end of the OLD RESERVOIR: pale grey-white cracked silt and salt crust filling the gorge wall to wall, faint pale 'bathtub ring' lines on the walls just above it, the pale "
   "sand wash cutting a shallow channel down its middle. Then THE BROKEN DAM: a massive curved wall of cut stone blocks across the gorge's throat, bowed upstream (toward the top), BREACHED in "
   "the middle where the wash runs through, broken blocks tumbled below the gap in a rubble fan; at its west (left) end a ROUND RUINED INTAKE TOWER. From it the AQUEDUCT, a narrow stone "
   "channel, runs down along a ledge of the left (shaded) wall. LEFT MIDDLE: the LOWER TOWN OF AMMAR on the bench between the left wall and the wash: rows of ROOFLESS stone house ruins packed "
   "along curving streets that follow the wall's curve (no grid), lanes and small stairs between the rows, a round PLAZA with a dark round CISTERN beside it; nearest the dam the rows are washed "
   "away into a grey-brown GRAVEL BAR (the flood scar). In the shaded left wall two tiers of small dark carved CLIFF-DWELLING doorways, and near the bottom the THOUSAND STEPS, a narrow stair "
   "zigzagging up the wall to the rim. CENTRE: the WASH, calm pale sand. The PROCESSIONAL CAUSEWAY, a raised stone road, runs from the plaza across the wash to the island, its MIDDLE SPAN "
   "MISSING (fallen blocks in the sand). RIGHT MIDDLE: THE ISLAND: a tall oval rock mesa with sheer red cliffs all round and a cream caprock top, standing in a crescent-shaped DRY OLD RIVER LOOP "
   "of grey-brown cobbles that curves round its right side under the outer canyon wall; on its top the HIGH TEMPLE: a stepped pyramid of four square cream stone tiers seen from above, a "
   "forecourt with a dry rectangular pool to its south, two rows of column stumps, a ramp down the island's left side to the causeway. BOTTOM: the black BASALT DYKE begins to cross: a dark rock "
   "ridge on the left plateau. LEFT EDGE strip: the west dune sea. RIGHT EDGE strip: east caprock with yardangs."),
  ("TOP: the south end of the lower town's ruins on the left bench and the calm wash in the middle. UPPER MIDDLE: THE CATARACT: the black basalt DYKE crosses the whole picture diagonally (a dark "
   "rocky ridge on both plateaus, falling slightly to the right); in the gorge it forms the black lip of a DRY WATERFALL step with a NOTCH where the wash passes, three round dry PLUNGE POOLS "
   "(potholes) in the sand just below it. Just below the dyke at the foot of the left wall: THE WEEPING WALL, a small spring: a dark wet green streak down the cliff, a small teal POOL and six "
   "date PALMS round it; around it on the flat bench open bare ground (keep it empty). MIDDLE RIGHT: THE QUARRIES: a side canyon comes in from the right edge, angled down-left, joining the gorge; "
   "its walls are cut into neat rectangular STEPS (ancient quarry benches), a few big cut stone BLOCKS lie on its floor near the mouth. LEFT: THE NECROPOLIS: a row of small carved TOMB doorways "
   "with pale cut facades along the shaded left wall, and on the plateau rim above it three rows of low round burial MOUNDS; a dashed dirt HAUL ROAD zigzags up the left wall from the floor to the "
   "rim near the bottom; the rim's open ground is bare (keep it empty). BOTTOM: THE SOUTH GATE: a low ruined stone wall across the whole gorge floor with a gateway at the wash flanked by two "
   "square pylons, and two FALLEN COLOSSI: huge stone statues lying on their backs half buried in sand, one each side of the wash. CENTRE throughout: the calm pale wash."),
  ("TOP: the south gate wall and the two fallen colossi (already painted). UPPER MIDDLE: THE SAND GAP: on the left the canyon rim BREAKS and the plateau's dune sea pours over it in a broad "
   "SAND RAMP sweeping down into the gorge. MIDDLE: THE SAND REACH: the gorge is wide here and its floor is buried in DUNES: smooth orange-tan sand with crescent dune crests running top to bottom "
   "(their sharp crests and shaded slip faces on the right side), ripple patterns, the wash lost under the sand; calm, bare, no ruins, no rocks on the sand. BOTTOM: the gorge narrows again into "
   "THE NARROWS: both walls close in, red lit wall on the right, shaded brown wall on the left, a narrow pale sand wash between them with faint braided lines."),
  ("TOP: THE NARROWS (the upper gorge): a tight canyon, the two walls close, a narrow pale sand wash winding down the middle with faint braided channel lines, a few fallen blocks at the wall feet; "
   "on the right plateau rim near the top a small ROUND RUINED WATCHTOWER. MIDDLE: the gorge opens wide into THE OLD RESERVOIR: a broad basin floored wall to wall with pale grey-white cracked "
   "silt and SALT CRUST (polygonal crack pattern, smooth and flat), two or three pale 'bathtub ring' lines on the walls round it marking old water levels, the pale sand wash cutting a shallow "
   "winding channel down its middle. The crust is EMPTY: NO ruins, foundations, walls, rooms, blocks or buildings anywhere on it (nothing was ever built on the reservoir's bed), only its cracks, "
   "a few salt-white patches and the wash. BOTTOM: the curved BROKEN DAM across the gorge's throat with its round intake tower at the left end (already painted below)."),
 ])
def style():
    """image 2: the two anchors' crops side by side (each 448 x 1344 texels -> 512 x 1536, the output's own pixel size), each lifted by
    v' = 1 - (1 - v)^k so their dark stored values show their pixel work (Frost is drawn at a 1.95 lift in game)"""
    from PIL import Image
    import numpy as np
    out=Image.new('RGB',(paint.OW,paint.OHT))
    for i,(p,box,k) in enumerate(ANCHOR_CROPS):
        a=np.asarray(Image.open(p).convert('RGB').crop(box)).astype(float)/255; v=a.max(-1); nv=1-(1-v)**k
        a=a*(nv/np.maximum(v,1e-4))[...,None]
        out.paste(Image.fromarray((a*255).round().astype(np.uint8)).resize((paint.OW//2,paint.OHT),Image.NEAREST),(i*paint.OW//2,0))
    os.makedirs(WORK+'/desert',exist_ok=True); out.save(WORK+'/desert/style.png')
def setup():
    os.makedirs(WORK,exist_ok=True)
    shutil.copyfile(STORY+'plan.png',WORK+'/desert_plan.png')
    style()
if __name__=='__main__':
    setup()
    for a in sys.argv[1:]:
        f=a.split(':'); paint.run('desert',int(f[0]),tuple(int(x) for x in f[1].split(',')) if len(f)>1 else ())
