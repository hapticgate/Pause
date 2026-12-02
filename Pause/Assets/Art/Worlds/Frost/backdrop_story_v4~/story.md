# Frost v4 (wild): Glacier Night, "The Varr Ice Stream"

(Replaces the 448 x 896 repeated tile of blocky ice cliffs with stamped lit huts and a camp. Becomes one 896 x 4096 loop.
Story and sketch v1, APPROVED 2026-11-30 ("love all of those scetches lets get it build please"); built.)

## Night variant decision
I propose a NEW terrain rather than sharing v1's.
- The set is named Glacier Night.
- Frost's four sets then become four distinct places: sea ice, coast, tundra and ice sheet.
- FrostProps already treats v4 as a glacier, with no wet kinds and its dark mask class as crevasses, so the engine expects this.

## The place
The ice sheet inland, on a clear moonlit night. One ice stream, the Varr, flows down the middle of the loop toward a sea off the loop to the south.

## Natural logic
- **Ice flow:** the ice flows SOUTH, down the page. The ship flies up-glacier.
- **Wind:** the katabatic wind pours down the same way.
- **The stream and the plateau:**
  - The stream is fast and smooth, striped with moraines.
  - The plateau on either side is slow ice under wind-packed snow, with sastrugi running north to south.
- **Shear margins:** where fast ice tears past slow, crevasses run at 45 degrees and point up-glacier, down both edges.
- **Moraines, and how the loop closes:**
  - At the confluence a tributary's lateral moraine and the stream's merge into a new medial moraine.
  - Lower down, the stream's east edge spills out into the dead lobe and takes the east-most moraine with it.
  - So the loop closes with the same stripes it started with.
- **Icefall:** where the bed steps down, transverse crevasses and seracs cross the stream. Below it are ogives: bands bowed downstream, one pair per year.
- **Nunataks** are rock through the ice. Each has a wind-cut scoop on its upwind (north) side, a drift beside it, and blue ice scoured in its lee.

## Flow, in flight order
1. The ogives, then the icefall.
2. The smooth stream between its moraines.
3. The confluence with the west tributary.
4. The north nunatak and the buried mast.
5. The west nunatak.
6. The dead lobe against the east nunatak.
7. The ogives again, where the loop closes.

## Key natural features
1. **The ice stream.** The flight lane.
2. **The icefall and the ogives.**
3. **The confluence.**
4. **The dead lobe and the east nunatak.**
5. **Nunataks and the frozen melt lake.** Two more nunataks, and last summer's pond on the east plateau, frozen dark blue and cracked.

## The one human trace
The top of an old traverse camp's radio mast with a rag of flag, nearly drifted over beside the north nunatak. Traverses
camped by nunataks because they are the only landmarks on the sheet.

## Mood
Moonlit and still. The moon is in the north-west, and every serac and ridge casts a long blue shadow to the south-east.
Frost's palette, darker. No aurora tint on the ground.

## Placement (prop | site | reason)
| prop | site | reason |
|---|---|---|
| whales, orcas, narwhals, seals, bears | none | There is no water anywhere. FrostProps already keeps wet kinds off v4. |
| elite launch sites | the smooth stream between the confluence and the icefall (2), the stream below the dead lobe (1), the dead lobe's flat top (1) | Only flat, crevasse-free ground. Never the shear margins, the icefall or the ogive troughs. |
| dealt pieces / landmarks (zones) | the west plateau between the tributary and the icefall; the east plateau south of the dead lobe | Firm, wind-packed snow away from crevasses. Never on the stream. |
| snow petrels (alive) | round the north and east nunataks | Snow petrels nest in nunatak rock: the only rock in the loop. |
| radio mast (painted) | the drift beside the north nunatak | Explained above under the human trace. |

Left empty on purpose: the shear margins, the icefall, the lake and most of the plateau.

## Alive pass
- Spindrift streaming down-glacier across the plateau, and snow plumes off the nunatak summits.
- The mast's flag fluttering. Its light is dead, so it has none.
- Snow petrels wheeling round the nunataks.
- A faint moonlight glint drifting over the blue-ice patches.
- No water life.

## Engine and process notes
- Convert v4 to a two-column 896 x 4096 loop.
- Rebuild the mask from the plan: crevasse class for the margins and icefall; flat class for the stream, the plateau and the lobe.
- Replace sites/layout.json with no designed sites, or an empty layout.


## As built (2026-11-30): alive overlays and cannon ground
Painted by Codex section by section against the plan (Art/Worlds/src~/wild_sea/paint_wild.py; style anchors Port Halvard + Forge City, same-planet references cut from the world's approved siblings), stitched and seam-vetted (wild_stitch.py), literal plan marks removed (wild_fixes.py), pixel-finished with the world's shared palette (wild_finish.py), installed with wild_install.py; the alive pass is wild_alive.py (every overlay has a keep-out disc; movers never touch them). Masks: W = the open lead, polynya and wake (v1 only), O = the cannon plots on old ice / plateau, B = under the alive discs, C = the rest (Frost cannons: on = Clearing, alt = Land). No human props are dealt on a wild set.

| alive overlay | site (tile texels) | reason |
|---|---|---|
| the buried radio mast's rag of flag snapping in the katabatic wind | (200, 530) | The one human trace: the buried mast's rag of flag in the katabatic wind. |
| snow petrels at their nest ledges on the north nunatak | (110, 376) | Snow petrels nest on bare rock: the nunataks are the only rock in the loop. |
| snow petrels over the east nunatak | (780, 3066) | Snow petrels nest on bare rock: the nunataks are the only rock in the loop. |
| spindrift running down the plateau | (740, 640) | The katabatic wind runs down the plateau (north to south): spindrift streams down the picture. |
| spindrift running down the plateau | (120, 2980) | The katabatic wind runs down the plateau (north to south): spindrift streams down the picture. |
| snow pouring off the icefall's seracs | (480, 1990) | Snow pours off the seracs where the bed steps down. |
| spindrift running down the plateau | (770, 1600) | The katabatic wind runs down the plateau (north to south): spindrift streams down the picture. |
| moonlight glinting on the blue ice below the north nunatak | (112, 500) | The wind scours the snow off the ice in each nunatak's lee: polished blue ice catches the moon. |
| moonlight glinting on the blue ice below the west nunatak | (122, 2530) | The wind scours the snow off the ice in each nunatak's lee: polished blue ice catches the moon. |

Shear margins, repainted (2026-11-30): the first paint copied the plan's evenly spaced 45-degree strokes literally -- regular chevrons down both edges of the stream and evenly spaced ticks along the tributary. Real shear margins are where the fast ice tears past the slow plateau ice: irregular, en-echelon crevasse fields, cracks of varied length and spacing in loose staggered rows, denser in places, sparse in others, dying out where a margin ends (the confluence, the icefall, the dead lobe). Only those bands were repainted (src~/wild_sea/frost_v4_margins.py: the bands flat magenta in the pre-finish loop, four overlapping sections painted by Codex against the anchors and Frost's v1 / v2 grounds, toned to the ice round them, faded at their ends, cross-faded where the sections meet, finished with Frost's palette; only the bands' texels went into the mid). The mask, the plots, the gun discs and the overlays are unchanged.

Launch-pad plots (mask O): the plateau's flat snow between the loop's edge and the shear margin, about 240-270 texels wide so a pad and its clear rim fit (west x 30-300 at y 1250-1850 and y 3300-3800; east x 650-880 at y 860-1080 and x 640-880 at y 3420-3920), never on the frozen melt lake or a nunatak; and the ice stream itself between its shear margins (|x - stream| < 95), above and below the icefall: smooth, flat fast ice, and the only flat ice inside the docks' reach (the loop is drawn two ground columns wide, so a pad stands within ~145 texels of the middle).

| cannon ground (Backdrop3/v4/guns.json, from guns.py) | disc (x, y, r) | reason |
|---|---|---|
| plateau | (222, 108, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (642, 252, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (618, 492, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (510, 642, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (186, 606, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (726, 876, r 54) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (696, 1146, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (252, 1230, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (120, 1500, r 54) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (216, 1506, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (294, 1920, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (402, 1848, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (210, 2178, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (552, 2316, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (348, 2478, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (684, 2652, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (216, 2736, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (528, 3018, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (228, 3234, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (666, 3366, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (150, 3384, r 54) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (678, 3726, r 50) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (252, 3846, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |
| plateau | (552, 4002, r 44) | the plateau beside the ice stream: slow ice under wind-packed snow, firm and flat, clear of the shear crevasses |

Written and checked with `story_sketch/gun_ground.py write / check / replay Frost 4`: every disc on firm ice (mask O/B, else C), off the water and clear of every alive keep-out; the replay places >= 3 cannons on every low pass (>= 2 seen in view while it is hostile) at every travel offset.

## Placement sense (2026-12-01)
The user: "cannons need to be placed sensibly" -- by story, not just on legal ground. The gun discs were audited (`src~/story_sketch/placement_sense.py audit Frost 4`) and re-placed (`placement_sense.py place`): each disc slid within its own story place (never off to another kind's) to the feature-side ground the place gives it -- the foot of a ridge, a wall or a bank, a rim, a shore -- off the open middle, so no three discs or story props stand in a straight line within one view (span 700, >= 40 texels off the line) and none clumps (no disc with two others within 200 texels). The plateau discs ran in columns down both margins of the ice stream; they now stand off those columns, on the plateau's firm snow nearer the stream's shear margin and back from it in turn, off the open snowfield's middle. Every reason in the tables above stands: the same crews in the same places, now standing by the thing they use for cover. gun_ground.py check: 0 problems; replay (min cannons placed / seen in view per low pass, mean seen): before 3 / 2, 3.63, after 3 / 2, 3.63. Held by PlacementSenseTest.
