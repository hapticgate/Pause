"""Stage-2 painting of the WILD land loops (Ember v3 Ash Ridges, Ember v4 Cracked Crust, Verdant v4 Night Forest, Desert v1 Day Dunes
(v4 Night Dunes shares it), Desert v3 Salt Flat): the approved plan cut into four overlapping 896 x 1344 sections, one Codex prompt each.
Image 1 = the plan of the section (with already-painted neighbours' overlap rows pasted in), image 2 = crops of ONLY the two style anchors
(Port Halvard, Frost v2; Forge City, Ember v2 -- never the repo's old Ember v2 circuit-board tile).
    python3 wild_paint.py <key>:<section>[:ignore,..] ...      (WORK=<dir> holds <key>_plan.png, style_anchor.png and the outputs)"""
import os, sys, subprocess
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.environ.get('REPO', os.path.abspath(HERE + '/../../../../../..'))
WORK = os.environ.get('WORK', HERE + '/wild_work')
W, H, SH = 896, 4096, 1344
OW, OHT = 1024, 1536
STYLE = ("STYLE: crisp pixel art, hard pixel edges, limited muted palette, no soft gradients, no airbrush, gritty high micro-detail like the reference: "
         "every surface built from small hard-edged clusters on a consistent grid of about 2 x 2 output pixels, colour in short stepped ramps (3 to 5 tones "
         "per material), no smooth blending between tones, NO anti-aliased blur, NO bloom, NO storybook illustration look, NO black outlines round "
         "objects. ABSOLUTELY NO pink, magenta or purple.")
VIEW = ("VIEW: the camera is very high and looks STRAIGHT DOWN (orthographic aerial map view, north is up). One light for the whole picture, from the "
        "upper left: lit faces up-left, short shadows to the lower right. No horizon, no perspective. Everything is SMALL, as seen from the edge of the "
        "atmosphere: a boulder is 2 to 6 pixels, a tree crown 8 to 16, a tent 6 to 10. Keep that scale everywhere.")
PLAN = ("Reference image 1 is a flat colour-coded PLAN (a map, not art) of exactly the area you paint, at exactly the framing of your output. PAINT THE "
        "FINISHED GROUND OVER THIS PLAN: every shore, channel, ridge, flow, rim and footprint stays at the same position, size and angle as in the plan "
        "and runs off the picture's edges exactly where the plan's does (the result is stitched to its neighbours: no vignette, no border, nothing "
        "centred for composition). The plan is deliberately flat and bare: do NOT copy its flat colours, its flat drop shadows or its emptiness; give "
        "every area its own natural texture and relief.")
REF2 = ("Reference image 2 shows four crops of THIS GAME's approved ground art (a snowy harbour town and a volcanic foundry town): copy their RENDERING "
        "exactly -- crisp pixel art with hard pixel edges on a 2 x 2 output-pixel grid, a limited muted palette, no soft gradients, no airbrush, gritty "
        "texture, high micro-detail on every surface, dark worn values. Take ONLY that rendering from it: NOT its towns, buildings, snow or layout.")
WILD = ("WILDERNESS: this is untouched natural ground. Nature makes every shape: nothing repeats, no two ridges, rocks, crowns or cracks alike, no "
        "copy-pasted stamp, no regular grid, no generator noise. Calm open ground stays calm, with only its own fine natural texture.")
NO = ("HARD NO: horizon, sky, clouds, fog banks, people, animals, vehicles in motion, buildings, roads, UI, text, letters, numbers, labels, map "
      "symbols, frame, watermark. Do not edit any other file, do not commit.")
WORLDS = {
 'ember3': dict(starts=[2180, 3230, 184, 1234],
  world='EMBER world (a volcanic planet), "The Ashfall Lee": a wild plain of grey ash at the foot of a GREAT VOLCANO, nobody lives here',
  key=("Plan key: GREY-BROWN = the ash plain; the pale shaded shapes with a thin bright line and a DARK edge on their right = ASH RIDGES (dune-like "
       "ridges of ash, SOFTER AND LOWER than sand dunes: the bright line is a sinuous scalloped crest, ROUNDED and dusted pale grey, running top to bottom; the pale shading to its left the broad smooth lit "
       "windward slope fading into the plain with NO edge; the dark band the narrow steep lee face. The plan's fills are ONLY SYMBOLS: paint real "
       "wind-sculpted ash dunes seen from the air, smooth slopes, never geometric, never blocky, no flat-topped bands, no straight parallel sides, "
       "no square ends -- each ridge tapers to a point or forks); thin dark lines = rain gullies "
       "cut in the ash; the broad PALE GREY winding band = THE WASH, a smooth flat channel of pale grey mud with braided bars and one thin dark "
       "thread of water; the big OVAL in brown rings with dark spokes = THE GREAT VOLCANO, a huge cone seen from above (the spokes are erosion "
       "gullies running down its flanks from the summit, the lighter upper-left part its lit flanks); the black circle with orange core = its "
       "SUMMIT CRATER with a lava lake; dark bands with an ORANGE / YELLOW core = LIVE LAVA FLOWS (black crust, a glowing channel); a dark band "
       "with a dashed line and small orange dots = a LAVA TUBE (a roofed ridge of crust, the dots glowing skylights); a broad BLACK band = an OLD "
       "COOLED FLOW (no glow); the dark horseshoe = a collapsed flank scar; BLACK lumpy ovals = KIPUKAS (islands of old black rock) with a pale "
       "wedge of ash in their lee; the small brown round cone = a young CINDER CONE; small yellow rings = fumarole vents with sulphur; the tiny "
       "khaki box = a small half-buried survey rover."),
  palette=("PALETTE (muted, like the reference): ash in dark warm greys and brown-greys, the lit slopes a little paler, lee faces near black-brown; "
           "the volcano's flanks dark brown-grey with darker gullies; old lava and kipukas black with dark grey highlights; the ONLY bright colours "
           "are the lava (deep orange with yellow-white only in the hottest cores and the crater) and small pale sulphur yellow at the vents. "
           "Overall DARK: most of the picture 12 to 30 percent value. MOOD: grey, hushed, soft ash everywhere, wild."),
  dense=("DETAIL: the ash ridges are smooth wind-shaped forms with fine wind ripples and rain rills, crisp crest lines, never rocky; the volcano is "
         "HUGE and must read as a mountain seen from straight above: deep radial gullies (barrancos) and ridges between them running from the summit "
         "to its foot, scoria and blocks, a raised crater rim casting shadow, the lit upper-left flanks and dark lower-right flanks; the live flows "
         "have rough black clinker edges, levees and a glowing core, cracked crust plates; where a flow meets the Wash its front is a lobe of black "
         "crust; the Wash's mud is smooth with faint flow lines. NOTHING man-made except the one tiny half-buried rover where the plan shows it."),
  sections=[
   "THE GREAT VOLCANO, whole: the huge cone filling most of the left and middle of the picture from near its top to near its bottom, its glowing "
   "SUMMIT CRATER a little above the middle -- a WIDE collapsed caldera (as wide as the plan shows, about a third of the cone): its rim stepped down in slumped terraces, a ring of lumpy spatter ramparts round a BROAD GLOWING LAVA LAKE with dark crust rafts drifting on it and yellow-white upwellings, three overflow notches in its right and lower rim where the flows spill out -- erosion gullies running down every flank outside the rim. At its upper left a collapsed flank scar (dark horseshoe) "
   "with a small vent in its floor. THREE LIVE FLOWS run from the crater down the right flank to the Wash on the right: the upper one an open "
   "channel; the middle one BRAIDED (it splits round an island of crust and rejoins); the lower one becomes a LAVA TUBE (a dark roofed ridge with "
   "three small glowing skylights) and breaks out again before reaching the Wash. Each flow front ends in a black lobe on the Wash's bank. A broad "
   "OLD BLACK FLOW (no glow) runs down the lower-left flank. RIGHT: the pale WASH curving down along the volcano's foot; beyond it, at the right "
   "edge, ash ridges. TOP and BOTTOM edges: the ash plain and ridges.",
   "TOP: the volcano's south foot and apron (its gullies and the end of the old black flow at the upper left; the lowest live flow's front at the "
   "Wash at the upper right). The pale WASH swings from the right back toward the middle going down. Everywhere else: ASH RIDGES on both sides of "
   "the Wash, crests top to bottom, each with its pale windward slope and dark lee face, rain gullies running down to the Wash. LOWER LEFT: a "
   "black KIPUKA (rock island) with a pale ash tail on its right. Nothing glows in this picture except the one flow front at the top.",
   "The ash plain: the pale WASH winding top to bottom through the middle, ASH RIDGES on both sides (crests top to bottom, pale lit slopes, dark "
   "lee faces, ridges that end, fork and rejoin), rain gullies cutting through gaps in the ridges to the Wash. UPPER LEFT: a black KIPUKA with a "
   "moat on its left and a pale ash tail on its right. RIGHT, near the bottom: the young CINDER CONE (a round cone with a glowing crater) and, "
   "above it, a line of four small yellow fumarole vents. Nothing else glows.",
   "TOP RIGHT: the young CINDER CONE with its glowing crater and its breached lower-left wall; ITS ONE LAVA FLOW runs from the breach down to the "
   "left to the pale WASH in the middle, its front a black lobe on the Wash's bank. LEFT, below the middle: a black KIPUKA with a pale ash tail, "
   "and in its lee (right side) a tiny half-buried survey rover with a faint drifted-over track leading to it from the upper left. The WASH bends "
   "to the right toward the bottom. BOTTOM: the north flank of the GREAT VOLCANO rising (gullies, the collapsed flank scar at the lower left) "
   "and its uppermost live flow reaching the Wash at the bottom right. Ash ridges fill the rest."]),
 'ember4': dict(starts=[2000, 3050, 4, 1054],
  world='EMBER world (a volcanic planet), "The Spreading Lake": a wild lava lake cooling from the top, its crust split by one rift',
  key=("Plan key: the bright YELLOW-WHITE line with ORANGE edges = THE RIFT, an open seam of lava where new crust is born; bands of PLATES either "
       "side of it = the crust: next to the rift narrow plates in dull red with ORANGE seams (young, hot), further away wider plates in dark red-grey "
       "with dull red seams, furthest away big BLACK-GREY plates with cold dark seams and a fine polygon net of cooling joints; straight DARK "
       "horizontal lines = transform FAULTS (between the two rift ends the fault glows orange; beyond them it is a cold scar); round brown cones "
       "with an orange core on the rift = small SPATTER CONES; grey domes with a split = TUMULI (crust domes pushed up); the pale grey-brown band "
       "down the left edge = the SHORE BENCH of old solid rock with striped high-lava marks; ridged lines along it = PRESSURE RIDGES of crumpled "
       "crust; the tiny box with a red dot on the bench = a small seismic probe on a tripod."),
  palette=("PALETTE (muted, like the reference's lava town): black-grey and dark brown-grey crust, dull red and rust for the warm young plates, the "
           "only bright colour the lava in the rift and the young seams (deep orange, yellow-white only in the rift's core). Overall DARK: most of "
           "the picture 10 to 28 percent value. MOOD: dark, hot, slow, ordered by nature."),
  dense=("DETAIL: every plate its own ragged natural shape (NEVER a ruled grid or brick wall): rough edges, slabs tilted and broken, ropy pahoehoe "
         "folds on young plates, chunky clinker and cracks on old ones; seams are irregular cracks of varying width; the rift's edges are torn and "
         "splashed; the faults are straight but with shattered rubble; the pressure ridges are piled broken slabs. NOTHING man-made except the one "
         "tiny probe on the bench."),
  sections=[
   "The RIFT runs top to bottom: in the upper part about 60 percent across from the left, jumping to about 72 percent across at a straight "
   "east-west TRANSFORM FAULT about half way down (the fault glows only between the two rift ends, beyond them it is a cold scar). A small SPATTER "
   "CONE sits on the rift at the very top. Bands of plates either side of the rift, young and hot near it, old, wide and black far from it. LEFT "
   "EDGE: the shore bench with high-lava marks and pressure ridges; on it, a quarter of the way down, a tiny seismic probe. A few tumuli on the "
   "old crust.",
   "The RIFT runs top to bottom about 72 percent across from the left; a SPATTER CONE sits on it a quarter of the way down. Plates either side, "
   "young near the rift, old and black away from it. LEFT EDGE: the shore bench and pressure ridges. RIGHT EDGE: pressure ridges against the east "
   "shore. A few tumuli on the old crust.",
   "The RIFT runs top to bottom about 72 percent across from the left, and at the very bottom meets a straight east-west TRANSFORM FAULT (glowing "
   "only between the rift ends). Plates either side, young near the rift, old and black away from it. LEFT EDGE: the shore bench and pressure "
   "ridges. Two tumuli on the old crust on the left.",
   "At the top a straight east-west TRANSFORM FAULT: above it the rift is about 72 percent across, below it the RIFT continues about 60 percent "
   "across from the left, top to bottom. A SPATTER CONE on the rift near the bottom. Plates either side, young near the rift, old and black away "
   "from it. LEFT EDGE: the shore bench and pressure ridges; at the bottom left a tiny seismic probe on the bench. A tumulus on the old crust."]),
 'verdant4': dict(starts=[900, 1950, 3000, 4050],
  world='VERDANT world (a jungle planet), "The Sinkhole Forest", AT NIGHT under a moon: old-growth forest on a limestone plateau, its river running underground',
  key=("Plan key: the dotted dark teal-green = CLOSED OLD-GROWTH CANOPY (individual round tree crowns); round shafts with a grey rim, a mossy "
       "green ring and DARK BLUE water in the middle = CENOTES (sinkholes: sheer limestone walls dropping to water far below; the pale grey part of "
       "the wall is the moonlit side, the small cyan dots glowing fungus on the shaded walls); the long channel with mossy walls and blue water "
       "between two black holes = THE KARST WINDOW (the river running in the open out of a cave mouth and into a swallow hole); dark round dips = "
       "DELLS (shallow forest hollows, still forested); the light green oval = THE GLADE (an open meadow); the grey band of small pale triangles = "
       "THE STONE FOREST (sharp limestone pinnacles); the brown ovals with stripes = BLOWDOWNS (clearings with fallen trunks lying in rows); the "
       "big green crown = THE OLD MOTHER, one giant tree; the tiny brown box with an amber dot = a small tent with a lit lantern, a rope ladder "
       "down the cenote wall."),
  palette=("PALETTE (NIGHT, muted like the reference): canopy in dark blue-greens and deep teal-greens with moonlit crown tops in cool grey-green; "
           "limestone cool grey; water near-black blue with small moon glints; the glade a dark cool green; glowing fungus small cyan-green points; "
           "the ONLY warm light is the tiny lantern (amber). Moonlight from the upper left. Overall DARK: most of the picture 8 to 25 percent value, "
           "never a blue wash or flat. No purple, no pink. MOOD: quiet, cool, deep and still."),
  dense=("DETAIL: every tree crown individually readable and different in size and shape, moonlit on its upper-left; the cenotes are SHEER deep "
         "shafts: vines and roots hanging down the walls, ledges, dark water far below, the lower-right inner wall moonlit; dells dip with darker "
         "crowns; the Stone Forest is a crowd of sharp pale blades with black gaps; blowdowns show grey fallen trunks lying in parallel rows. NOTHING "
         "man-made except the one tiny tent, lantern and rope ladder. No paths, no roads, no ruins, no lakes or streams anywhere the plan shows none."),
  sections=[
   "Closed night canopy everywhere except: TOP middle a small CENOTE; in the upper-left quarter two or three DELLS in a straight line; just above "
   "the middle THE GREAT CENOTE, a big deep shaft of water in the middle of the picture, with THE OLD MOTHER (the giant crown) on its upper-right "
   "rim and the tiny explorers' tent with a lantern on its left rim, a rope ladder down the wall; LEFT below the middle THE GLADE, an open meadow "
   "in the forest; BOTTOM middle the top end of the KARST WINDOW (a cave mouth where the river comes out). There is NO Stone Forest and NO blowdown "
   "in this area: not one limestone pinnacle, not one fallen trunk -- the dells are soft forested hollows, darker crowns only.",
   "Closed night canopy everywhere except: TOP middle THE KARST WINDOW, the river running down in the open between mossy limestone walls from a "
   "cave mouth to a swallow hole; MIDDLE the UVALA, two cenotes run together into one long sink; RIGHT a line of two or three DELLS; BOTTOM LEFT "
   "the start of THE STONE FOREST (pale limestone pinnacles).",
   "Closed night canopy everywhere except: LEFT top half THE STONE FOREST (a long patch of sharp pale limestone pinnacles); MIDDLE a BLOWDOWN "
   "clearing (fallen trunks in rows); lower middle a CENOTE; BOTTOM LEFT a line of DELLS.",
   "Closed night canopy everywhere except: TOP middle-left a small CENOTE; upper left a line of DELLS; a BLOWDOWN clearing left of the middle; "
   "lower middle a CENOTE."]),
 'desert1': dict(starts=[2300, 3350, 304, 1354],
  world='DESERT world, "The Erg Edge": the west edge of a sand sea under one steady west wind, empty and wild',
  key=("Plan key: the dotted dark grey-brown on the left = THE SERIR, a bare plain of dark wind-polished pebbles (desert pavement); warm khaki = "
       "SAND; the pale shaded shapes with a thin bright line and a dark brown edge on their right = DUNE RIDGES: the bright line is the SHARP SINUOUS "
       "CREST (gently lobed, the lobes rounded), the pale shading to its left the broad smooth lit windward slope fading into "
       "the sand with NO edge, the dark band on its right the narrow steep slip face in shadow, concave downwind; the plan's flat fills are ONLY "
       "SYMBOLS -- paint it as the transverse and crescentic ridges of the NAMIB SAND SEA look in aerial photographs: every crest a smooth, "
       "SINUOUS, rounded line of uneven size that forks, merges and fades out, NEVER a zig-zag, never chevrons, never ruled straight segments, "
       "never parallel stripes; the serir's edge RAGGED, with sand lobes and tongues and pebble bays, NEVER a straight line -- an AERIAL VIEW OF A REAL SAND SEA, crescentic and barchanoid dunes, sharp sinuous crests, smooth wind-sculpted slopes, "
       "never geometric, never blocky, no flat-topped bands, no straight parallel sides, no square ends (ridges taper to points or fork); the small "
       "arrowhead shapes = BARCHANS: proper crescent dunes, a convex rounded back on the left (upwind), two horns tapering to sharp points on the "
       "RIGHT (downwind), the slip face in shadow in the hollow between the horns; the flat sand between the ridges = firm interdune floors with "
       "fine ripples and a little gravel; the black "
       "oval = THE BLACK KNOLL (a low knoll of black rock), its pale sand tail to the right and a curved echo dune on its left; the tan line from the "
       "left edge = a dry WADI bed; the pale cream oval with a crack net = a CLAY PAN; the white rib arc = the bleached ribs of a giant dead "
       "sand-worm; small dark dots along the serir = stone CAIRNS (tiny piles of stones)."),
  palette=("PALETTE (muted, like the reference's restraint, in DAY light): warm khaki and ochre sand, the lit slopes pale buff, slip faces in warm "
           "brown shadow; the serir darker grey-brown; the knoll black-brown; clay pale cream; bones off-white. No orange glow, no red, no purple. "
           "Overall mid values (sand about 45 to 60 percent). MOOD: hot, bright, empty, still."),
  dense=("DETAIL: sand ripples (fine parallel lines across the wind, i.e. running top to bottom) on every windward slope, crisp knife-edge crests, "
         "smooth dark slip faces with small avalanche scallops, flat interdune corridors with coarser ripples and scattered pebbles; the serir is a "
         "dense mosaic of small pebbles with faint wind streaks to the right; the clay pan is cracked into polygons. NOTHING man-made except the tiny "
         "cairns. No ruins, no huts, no wrecks, no palms, no water."),
  sections=[
   "LEFT: the SERIR (pebble plain) bulging far into the picture around THE BLACK KNOLL a little above the middle (black rock, a curved echo dune "
   "on its left, a long pale sand shadow streaming to its right); downwind of it a train of five BARCHANS growing toward the right; a line of tiny "
   "cairns down the serir. RIGHT: the DUNE RIDGES of the sand sea, crests top to bottom, sinuous and lobed near the serir, bigger and smoother "
   "to the right.",
   "LEFT third: the SERIR with a line of tiny cairns. The rest: DUNE RIDGES, crests top to bottom, sinuous and gently lobed near the serir, bigger, "
   "straighter and further apart to the right; ridges end and their neighbours take over (Y-junctions), never parallel stripes.",
   "LEFT third: the SERIR with a line of tiny cairns. The rest: DUNE RIDGES. Upper right of the middle, in a flat corridor between two ridges: the "
   "long arc of the bleached RIBS of a giant dead sand-worm, half buried. BOTTOM LEFT: the dry WADI crossing the serir from the left edge and "
   "ending against the first dune in a small pale CLAY PAN cracked into polygons.",
   "TOP LEFT: the CLAY PAN in an interdune hollow at the end of the wadi. LEFT: the SERIR with a line of tiny cairns, widening toward the bottom. "
   "The rest: DUNE RIDGES, crests top to bottom."]),
 'desert3': dict(starts=[1700, 2750, 3800, 754],
  world='DESERT world, "The Dry Lake": a closed desert basin whose lake has dried to a salt flat, empty and wild',
  key=("Plan key: grey-brown fans with pale lines on the left = GRAVEL FANS from the hills with braided dry channels (DRY gravel and pebbles, "
       "fanning out from the left edge, the pale lines dry channels between gravel bars -- NEVER water, never a pool, never salt: the ONLY water in "
       "the whole basin is the one lobed brine pool in the salt crust); tan = the CLAY PLAYA (dry "
       "mud-cracked lake floor); thin pale rings = OLD SHORELINES (low beach ridges: like the Lake Bonneville shorelines seen from the air -- each one WAVERING and irregular, following the basin's ground, broken and faded in places, unevenly spaced, NEVER smooth concentric arcs or parabolas, never evenly nested); the OFF-WHITE area with a hexagon net = the SALT CRUST (DRY, hard, bone-white salt you could walk on -- NEVER water, never green, never a pool, all the way to its pointed ends; white "
       "salt pushed up into polygon ridges -- the plan's hexagons are ONLY A SYMBOL: paint NATURAL salt polygons, irregular, four- to seven-sided, every one a different size and shape, larger toward the middle of the crust, their raised white rims buckled and broken in places, never a regular honeycomb); the lobed grey-green shape = the BRINE POOL, the last water in the lowest ground: an irregular shallow shoreline with bays and points, pale green shallows grading to a darker middle, an uneven BROKEN white evaporation crust along its edge with salt-crystal rims creeping into the water and the crust's pressure-ridge plates running right up to it, a faint rust-ochre mineral stain on its left side, a few dark wet mud patches, two small satellite puddles -- never a perfect ellipse, never concentric rings; warm sand on "
       "the right = LUNETTE DUNES: long crescent arcs concave to the lake, each a sharp curving crest (the thin bright line), a smooth lit slope toward the lake fading into the sand with no edge, a narrow shaded slip face on the right; the plan's fills are ONLY SYMBOLS -- paint an aerial view of real dunes, smooth wind-sculpted slopes, never geometric, never blocky, no flat-topped bands, no straight parallel stripes; the small black oval = a dark rock islet "
       "with thin lines = tracks of SAILING STONES (each line ends in a small stone); small lobes at the fan tips = mud deltas; the faint dashed pair "
       "of lines = old tyre ruts; the grey-brown band across the top or bottom = the gravel SILL closing the basin."),
  palette=("PALETTE (muted, like the reference's restraint, in DAY light): salt warm off-white and pale grey (never pure white glare), clay tan and "
           "buff, gravel grey-brown, sand warm ochre, the brine dull grey-green (NEVER pink or turquoise). Overall mid-bright values. MOOD: wide, "
           "white-hot, silent, empty."),
  dense=("DETAIL: the salt crust's polygon ridges are raised, crisp and irregular (cells of different sizes, never a perfect honeycomb), smaller "
         "toward the brine pool; the clay is cracked into small polygons; shorelines are low pale gravel ridges; the fans have braided channels "
         "with pebbles; the lunettes have ripples and crisp crests. NOTHING man-made except the faint old tyre ruts. No oasis, no palms, no "
         "buildings, no rocks scattered at random."),
  sections=[
   "MIDDLE: the SALT CRUST (white polygon ridges) top to bottom, and in it, a little above the middle, the BRINE POOL (lobed, natural: "
   "see the key; no rings, no ellipse). Round the crust: tan clay with mud cracks and two or three thin shoreline rings. LEFT: a GRAVEL FAN from the left edge near "
   "the top, its channels reaching the clay in a small mud delta. RIGHT: the LUNETTE DUNES. Lower third: a faint dashed pair of old tyre ruts "
   "crossing the whole basin from left to right, nearly level.",
   "TOP: the salt crust narrowing to its south end; below it clay and the shoreline rings closing round the basin's south end; LEFT: a GRAVEL FAN "
   "a third of the way down, a small mud delta at its tip; RIGHT: the LUNETTE DUNES; BOTTOM: the grey-brown gravel SILL across the picture. THERE IS NO WATER ANYWHERE IN THIS PICTURE: no pool, no puddle, no green, no wet stain (the brine pool is in another picture).",
   "TOP: the gravel SILL across the picture (the basin's rim). Below it the basin's north end: shoreline rings, tan clay with mud cracks; LEFT: a "
   "GRAVEL FAN; just left of the middle near the bottom, a small dark ROCK ISLET standing on DRY cracked clay, with five sailing stones' thin "
   "tracks running to the right from it across the dry clay; at the very bottom middle the white salt crust's pointed north tip. THERE IS NO "
   "WATER ANYWHERE IN THIS PICTURE: no pool, no puddle, no green, no wet stain (the brine pool is far to the south, in another picture); "
   "RIGHT: the LUNETTE DUNES.",
   "TOP: tan clay with mud cracks, shoreline rings, the end of the sailing-stone tracks; the SALT CRUST begins just below the top and widens "
   "downward in the middle; LEFT: a GRAVEL FAN at the bottom; RIGHT: the LUNETTE DUNES. THERE IS NO WATER ANYWHERE IN THIS PICTURE: no pool, no puddle, no green, no wet stain (the brine pool is in another picture)."]),
}

SIBLING = {'desert': 'Desert v2, the Gorge of Ammar: its sand sea, red-rock walls and gravel floors by day',
           'verdant': 'Verdant v1, the Highland Edge, and v2, the Swamp Delta: their forest canopy, water and stone',
           'ember': 'Ember v1, Hearthwell, and v2, Anvil: their ash ground, black rock and lava'}
SIBLING_STUFF = {'desert': 'warm sand, rock, gravel and sun-bleached tones', 'verdant': 'tree crowns, foliage greens, water and limestone',
                 'ember': 'ash, black basalt and molten lava'}

def crop_wrap(im, y0, h):
    a = np.asarray(im); idx = (np.arange(y0, y0 + h)) % im.height
    return Image.fromarray(a[idx])

def prepare(w, k, ignore=()):
    c = WORLDS[w]; d = f'{WORK}/{w}'; os.makedirs(d, exist_ok=True)
    plan = Image.open(f'{WORK}/{w}_plan.png').convert('RGB')
    y0 = c['starts'][k]
    canvas = np.asarray(crop_wrap(plan, y0, SH)).copy()
    stylep = f'{WORK}/style_anchor.png'
    n = len(c['starts']); rows = [(y0 + i) % H for i in range(SH)]; bands = []
    for nb in range(n):
        fin = f'{d}/s{nb}.png'
        if nb == k or nb in ignore or not os.path.exists(fin): continue
        ny = c['starts'][nb]; nrows = {(ny + i) % H: i for i in range(SH)}
        ov = [i for i, r in enumerate(rows) if r in nrows]
        if not ov: continue
        nimg = np.asarray(Image.open(fin).convert('RGB').resize((W, SH), Image.LANCZOS))
        for i in ov: canvas[i] = nimg[nrows[rows[i]]]
        bands.append(('TOP' if ov[0] == 0 else 'BOTTOM', round(100 * len(ov) / SH)))
    Image.fromarray(canvas).resize((OW, OHT), Image.LANCZOS).save(f'{d}/s{k}_plan.png')
    refs = [f'{d}/s{k}_plan.png', stylep]
    extra = ''
    # the user's rule (2026-11-30): "backdrops from the same world look like they are from the same planet": crops of the world's
    # approved sibling loops as the MATERIAL and COLOUR reference (the anchors stay the rendering reference)
    world = w.rstrip('0123456789')
    sib = f'{WORK}/sibling_{world}.png'
    if os.path.exists(sib):
        refs.append(sib)
        extra += (f"\n\nReference image 3 shows four crops of THIS WORLD's APPROVED paintings ({SIBLING[world]}): your ground is on the SAME PLANET. "
                  "Use exactly their materials and colours -- the same " + SIBLING_STUFF[world] + ", the same light and the same value range -- so "
                  "that your picture and theirs could sit side by side as one place. Copy their materials, NOT their layout or their features.")
    if bands:
        what = ' and '.join(f'the {side} {pct} percent' for side, pct in bands)
        one = len(bands) == 1
        extra += (f"\n\nIMPORTANT, ALREADY PAINTED PARTS: in reference image 1, {what} of the picture {'is' if one else 'are'} NOT plan: {'it is' if one else 'they are'} "
                 f"FINISHED ART, cut from the neighbouring paintings that yours must join. KEEP {'that band' if one else 'those bands'} EXACTLY as shown, in the same place, "
                 "pixel for pixel as far as you can. Paint the flat colour-coded part in exactly the style, palette, scale and light of the finished part, and carry every "
                 "ridge, flow, channel, crack, shore and texture straight across the boundary so that no seam, step or change of style shows: no horizontal line, no band "
                 "smoother, flatter, darker or lighter than its neighbour. Do NOT repeat anything from the finished part elsewhere, and invent nothing the plan does not show.")
    elif k:
        refs.append(f'{d}/s0.png')
        extra += (f"\n\nReference image {len(refs)} is another part of this SAME painting (a different area of the same place): your picture must look painted by the same hand "
                 "on the same day: same palette, scale, texture and light. Do not copy its layout.")
    prompt = (f"You are making ONE game-art ground painting for \"Pause\", a vertical phone-portrait 2D shooter. {c['world']}.\n\n{VIEW}\n\n{PLAN}\n{c['key']}{extra}\n\n"
              f"WHAT IS IN THIS AREA (positions are in the plan):\n{c['sections'][k]}\n\n{WILD}\n{c['dense']}\n\n{c['palette']}\n\n{REF2}\n\n"
              "FLIGHT LANE: the ship flies over the middle of the picture. The middle third of the width must stay readable: there the ground keeps lower contrast "
              f"than at the sides and has no tiny bright speckle.\n\n{STYLE}\n\n{NO}\n"
              f"Paint ONE opaque PORTRAIT image, 1024 wide by 1536 high (2:3), filled edge to edge, and save it to the exact output path at the end.\nOutput: write the final PNG to {d}/s{k}.png\n")
    open(f'{d}/s{k}.md', 'w').write(prompt)
    return d, refs

def run(w, k, ignore=()):
    d, refs = prepare(w, k, ignore)
    if os.path.exists(f'{d}/s{k}.png'): print('exists', w, k); return
    r = subprocess.run([REPO + '/scripts/codex-art.sh', d, f'{d}/s{k}.md', f'{d}/s{k}.last'] + refs, stdout=open(f'{d}/s{k}.log', 'w'), stderr=subprocess.STDOUT)
    print(w, k, 'rc', r.returncode, 'ok' if os.path.exists(f'{d}/s{k}.png') else 'NO OUTPUT', flush=True)

if __name__ == '__main__':
    for a in sys.argv[1:]:
        f = a.split(':'); run(f[0], int(f[1]), tuple(int(x) for x in f[2].split(',')) if len(f) > 2 else ())
