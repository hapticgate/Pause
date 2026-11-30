"""Tide v2 story loop ("The Greyling Field", Art/Worlds/Tide/backdrop_story_v2~): its paint.py entry, kept in its own module so the shared
paint.py / stitch.py tables stay untouched. Work files (plan, sections, prompts, logs) go to $WORK (not the repo).
python3 tide2_paint.py 0 1 2 3      (paints those sections in that order, one Codex run each, skipping any already painted)"""
import os, sys, shutil
import paint, stitch
# this workspace's repo (the shared paint.py hard-codes another): the plan, the codex script and the Resources are read from here
paint.REPO = os.environ.get('REPO', os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *(['..'] * 6))))
paint.RES = paint.REPO + '/Pause/Assets/Art/Backgrounds/Resources/Worlds/'
WORK = os.environ.get('WORK', '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/rigpaint')
# the STYLE (2026-11-30, the user: the new grounds drifted soft and painterly; the locked look is the two approved anchors, Frost v2 Port Halvard
# and Ember v2 Forge City): image 2 is crops of ONLY those two, side by side, lifted so their pixel work shows. Port Halvard's harbour basin,
# quays and moored ships (its water and docks) and Forge City's furnaces, casting house and cooling towers (its industrial steel).
# ANCHOR_FROST / ANCHOR_EMBER must be the painted anchors (the repo's Ember v2 mid can still be the old circuit-board tile).
ANCHOR_FROST = os.environ.get('ANCHOR_FROST', '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/anchors/port_halvard_mid.png')
ANCHOR_EMBER = os.environ.get('ANCHOR_EMBER', '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/anchors/forge_city_mid.png')
ANCHOR_CROPS = ((ANCHOR_FROST, (60, 1800, 508, 3144), 1.95), (ANCHOR_EMBER, (300, 300, 748, 1644), 1.5))
paint.STYLE = ("STYLE: crisp pixel art, hard pixel edges, limited muted palette, no soft gradients, no airbrush, gritty high micro-detail like the reference: "
               "every surface built from small hard-edged pixel clusters on a consistent grid of about 2 x 2 output pixels, colour in short stepped ramps "
               "(3 to 5 tones per material), one-pixel highlights and shadows, no smooth blending between tones, NO anti-aliased blur, NO glow, NO glossy "
               "3D-render shading, NO storybook illustration look, NO black outlines round objects. ABSOLUTELY NO pink, magenta or purple.")
paint.NO = ("HARD NO: horizon, sky, clouds, fog, flying or moving vehicles, boats under way, wakes behind boats, people, UI, text, letters, numbers, labels, "
            "map symbols, arrows, frame, watermark. The only animals are the tiny ones the text names (seals lying on a deck, a gull colony's white "
            "specks). Do not edit any other file, do not commit.")
REF2 = ("Reference image 2 is the game's APPROVED PIXEL-ART LOOK, from two other worlds (left: a frozen harbour town with its basin, stone quays and "
        "moored ships; right: an industrial foundry town with furnaces, sheds, tanks and cooling towers): match ITS PIXEL SIZE, its crisp hard-edged "
        "clusters, its gritty micro-detail and its muted, limited colour ramps, and the way it draws harbour water, quays, moored hulls and industrial "
        "steel structures. Do NOT take its colours (no blue snow and ice, no lava, no orange glow: use the PALETTE below), its subjects or its layout.")
# SAME PLANET (2026-11-30, the user: "we do want the backdrops from the same worlds to look like they are from the same planet"): image 3 is crops of
# Tide's approved v3 (the Drowned Harbour City), the material and colour reference for the sea itself -- deep water, its whitecapped swell and
# foam, the jade shallows, the light -- beside the anchors' pixel look (image 2)
V3 = paint.RES + 'Tide/Backdrop3/v3/mid.png'
V3_CROPS = ((0, 2700, 448, 4044), (448, 3300, 896, 4644))          # the Crescent's shallows, foam and quay; the open bay's swell and a mole head
REF3 = ("Reference image 3 is THIS PLANET's approved ground art (another place on the same ocean planet, a drowned harbour): your sea must look like "
        "the SAME SEA on the SAME PLANET under the same sky: copy exactly its deep green-black water colour, its swell (rows of small white-capped crests "
        "and thin white foam lines in open water, at the same size and spacing), its jade-teal shallows with pale foam traces, its sand and rubble seen "
        "through the shallows, its light and its contrast. Take only those materials and colours from it, NOT its city, quays, boats or layout.")
STOCK_REF2 = "Reference image 2 is existing finished art of this same world: match its palette, its pixel size and its rendering of materials. Take ONLY the look from it; its layout must not be copied."
STORY = paint.REPO + '/Pause/Assets/Art/Worlds/Tide/backdrop_story_v2~/'
paint.HERE = WORK
stitch.DEP['tide2'] = {1: ('top',), 2: ('top',), 3: ('top', 'bottom')}
paint.WORLDS['tide2'] = dict(
 plan='tide2_plan.png', style=None, style_file=WORK + '/tide2/style.png', starts=[1550, 2650, 3700, 700],
 world=('TIDE world, "The Greyling Field": an ABANDONED OFFSHORE OIL AND GAS FIELD far out at sea on an ocean planet. A long shallow sandbank '
        '(the Greyling Bank) is cut down its length by one deep channel, THE SOUND, which the supply boats used; the platforms stand along its edges. '
        'The field was shut thirty years ago and the sea has taken it back: rust, kelp and reef on the steel, a gull colony, seals, fish. One old hand '
        'of the field still lives aboard the moored storage tanker. Abandoned, but not dead: quiet, small life, nature taking over'),
 key=("Plan key: BLACK-GREEN = DEEP water: the Sound down the middle, the Anchorage, and the open Outer Water at the ends (one deep sea: no edge where "
      "the Sound opens into it). DARK TEAL band along every bank = the DROP-OFF, where the bank falls into the deep. MID GREEN = the bank at mid depth. "
      "PALE JADE = the bank top: clear SHALLOW water over pale sand and weed (always water, never land). Faint pale wavy lines on the banks = SAND WAVES on "
      "the sea bed seen through the shallows. PALE SAND blob = a SANDBAR, just awash. DARK OLIVE ovals = KELP beds and reef. Grey / steel boxes = the "
      "decks of oil platforms seen from straight above; rust circles at their corners = their LEGS; a yellow triangle = a jack-up rig's hull. A pale "
      "line with small grey ticks = a PIPELINE on the sea bed under concrete mattresses (seen through the shallow water). A long rust-red shape = a "
      "tanker. Small red and green dots = channel BUOYS. A dashed line = a wire or a drag scar. The water in this plan is flat colour: you paint real sea."),
 palette=("PALETTE (Tide's own, MUTED, keep it): green-black deep water, deep teal, jade shallows, pale grey-green sand under the shallows, olive-brown "
          "kelp, muted reef greens; RUSTED steel (rust brown, oxide orange-brown, dark iron), FADED safety yellow and dirty white paint, concrete grey, "
          "gull-guano white streaks on the decks. The only small bright accents: the flare's small orange flame at Marta's boom tip, a few tiny red "
          "warning lamps, one warm amber window on the tanker. Grey overcast morning light from the upper left, overall dark to medium (most of the "
          "picture 10 to 35 percent value). No neon, no bright blue, no saturated colour."),
 dense=("DETAIL TO ADD: the sea is Tide's sea exactly as in reference image 3: in the open Outer Water rows of small white-capped swell crests and thin white foam lines; in the Sound (sheltered between the banks) the same swell smaller and calmer; calmer and clearer over the "
        "banks, a ring of white surf and small wakes trailing north (up) off every rig leg and round the tanker's bow and the sandbar (the tidal "
        "stream runs north up the Sound). The platforms are dense, gritty, real industrial steel seen from above: deck plates, grating, pipe racks, "
        "valves, tanks, stair towers, handrails, containers, lifeboat davits (empty), cable trays, all RUSTED and weathered, paint faded and peeling, "
        "streaked with rust and gull guano; moss and weed on low decks; mussel-crusted legs with a pale foam ring where they meet the sea; fish shoals "
        "as faint dark flecks in the shallows round the legs. The sea bed shows through the shallows: sand waves, weed patches, scattered "
        "debris (a lost container, a coil of cable). NOTHING is new, nothing is lit up except the accents named, nothing moves. "
        "NO platform, rig, wreck, boat or structure anywhere the plan does not show one: no extra rigs, no extra ships, no repeated pattern; the "
        "deep water stays EMPTY except for its swell and whitecaps."),
 sections=[
  ("TOP: the West Bank (left) and the East Shoal (right) either side of the deep, dark, narrow SOUND down the middle; on the right the PIPELINE comes "
   "up from below along the shoal and curves off the right edge near the top (toward the shore). UPPER LEFT: THE KESTREL, a toppled production "
   "platform: its tall steel LATTICE JACKET (a long rectangular frame of rusted cross-braced tubes) lies on its side across the West Bank, running "
   "diagonally from its four broken STUMPS at the bank's edge (centre left, just beside the Sound) up to the upper left, where its DECK lies broken "
   "off and tilted at its far end; it is half under water, overgrown with kelp, weed and reef, a pale foam line along its upper side, fish shoals round "
   "it. A red channel buoy that has dragged lies tilted on the bank just below the stumps. UPPER RIGHT: THE KINK: the pipeline is BROKEN where an "
   "anchor dragged across it: the pipe bent and parted over a dark SCOUR HOLE, a dark drag furrow in the sand leading to it from the Sound's edge. "
   "MIDDLE RIGHT: THE QUARTERS, an accommodation platform on four rusted legs: a square deck with a round HELIDECK grown over with moss and grass, its "
   "big painted H faded almost away, a rust-red accommodation block, all streaked white with GUANO and dotted with the nests of a GULL COLONY (tiny "
   "white specks); a long narrow steel BRIDGE (a truss walkway) runs down from it to MARTA. LOWER RIGHT: MARTA, the production platform: a bigger "
   "rusted steel deck on four legs, the lattice DERRICK tower, a faded yellow CRANE with its boom, pipe racks, tanks, a lifeboat station; from its "
   "lower right corner a long thin lattice FLARE BOOM angles out over the shoal to the lower right, with a scorched black burner at its tip and a small "
   "orange flame. The pipeline leaves Marta's riser on its left side and runs up the shoal past the Quarters to the Kink. A green buoy on the "
   "Sound's east edge near the top. CENTRE throughout: the Sound, deep, dark and calm (THE NARROWS), its drop-offs on both sides."),
  ("TOP: the lower half of Marta's legs and its flare boom on the right (already painted above), the Sound down the middle between the West Bank "
   "and the East Shoal; a red buoy and a green buoy marking the Sound's edges. MIDDLE LEFT: TERN, a stranded JACK-UP RIG on a pale SANDBAR in the "
   "shallows of the West Bank: a big TRIANGULAR faded-yellow hull, at each corner a tall rusted lattice LEG seen from above (a square lattice "
   "tower top with its rack), a grey deck house and a small white cabin on deck, a heliport net, rust streaks; SEALS (a few tiny grey-brown "
   "ovals) lying on its lower deck; surf and foam round the sandbar's edge. From its tow bridle on the lower right side a parted TOW WIRE trails "
   "across the sand into the Sound, toward THE TUG BRISK, sunk on the Sound's bed: a small tug hull seen dimly through the deep dark water (only "
   "its outline, darker green, no lights). Another red and green buoy pair lower down. LOWER: the banks end: the West Bank narrows to a pointed tip "
   "at the lower left, the East Shoal ends higher up on the right; the Sound opens into the OUTER WATER. BOTTOM: the Outer Water: open deep sea, "
   "long low swell lines and thin foam, EMPTY; a last red / green buoy pair where the Sound begins."),
  ("This is mostly OPEN SEA. TOP and MIDDLE: the OUTER WATER: open deep green-black sea with Tide's long low swell lines and thin pale foam, "
   "EMPTY: no ships, no rigs, no wrecks, no islands. BOTTOM: on the left the north tip of the West Bank coming in (its dark drop-off, then mid "
   "green, then pale jade shallows), on the right the deep Anchorage; a red buoy and a green buoy where the Sound begins between them."),
  ("TOP: the West Bank's north tip on the left, a red and a green buoy, the deep Sound in the middle and the deep ANCHORAGE on the right, open "
   "sea above. LEFT: THE KELP FLATS: the West Bank's shallows covered in a natural KELP forest seen from above: dark olive-brown kelp beds with "
   "fronds streaming north in the current, pale sand and sand waves between, a little foam; no structures. RIGHT MIDDLE: THE MERROW, a big "
   "old STORAGE TANKER at anchor in the deep Anchorage: a long rust-red hull lying top to bottom (bow DOWN, at the bottom, stern at the top), its "
   "flat deck with pipe runs, a manifold, catwalks, hatches, rust streaks and guano; at the stern (top end) a white DECKHOUSE with a funnel and ONE "
   "small warm-lit window; a small wooden FISHING BOAT tied at the stern ladder. Its bow is moored by a short hawser to a round orange-red MOORING "
   "BUOY just below it; foam at the bow. LOWER RIGHT: the East Shoal's north tip with its drop-off; the PIPELINE comes up along it from the "
   "bottom and curves off the right edge. BOTTOM: the West Bank and the Sound continue; the toppled Kestrel's far end on the lower left (already "
   "painted below). CENTRE: the Sound, deep, dark and calm."),
 ])


def style():
    """image 2: the two anchors' crops side by side (each 448 x 1344 texels -> 512 x 1536, the output's own pixel size), each lifted by
    v' = 1 - (1 - v)^k so their dark stored values show their pixel work (Frost is drawn at a 1.95 lift in game)"""
    from PIL import Image
    import numpy as np
    out = Image.new('RGB', (paint.OW, paint.OHT))
    for i, (p, box, k) in enumerate(ANCHOR_CROPS):
        a = np.asarray(Image.open(p).convert('RGB').crop(box)).astype(float) / 255; v = a.max(-1); nv = 1 - (1 - v) ** k
        a = a * (nv / np.maximum(v, 1e-4))[..., None]
        out.paste(Image.fromarray((a * 255).round().astype(np.uint8)).resize((paint.OW // 2, paint.OHT), Image.NEAREST), (i * paint.OW // 2, 0))
    os.makedirs(WORK + '/tide2', exist_ok=True); out.save(WORK + '/tide2/style.png')
    out = Image.new('RGB', (paint.OW, paint.OHT)); v3 = np.asarray(Image.open(V3).convert('RGB'))
    for i, (x0, y0, x1, y1) in enumerate(V3_CROPS):
        c = v3[np.arange(y0, y1) % v3.shape[0], x0:x1]
        out.paste(Image.fromarray(c).resize((paint.OW // 2, paint.OHT), Image.NEAREST), (i * paint.OW // 2, 0))
    out.save(WORK + '/tide2/planet.png')


def setup():
    os.makedirs(WORK, exist_ok=True)
    shutil.copyfile(STORY + 'plan.png', WORK + '/tide2_plan.png')
    style()


def run(k, ignore=()):
    """paint.run with this loop's image-2 note (the shared prepare writes the stock 'same world' sentence)"""
    import subprocess
    d, refs = paint.prepare('tide2', k, ignore)
    md = f'{d}/s{k}.md'; t = open(md).read()
    assert STOCK_REF2 in t; open(md, 'w').write(t.replace(STOCK_REF2, REF2 + ' ' + REF3))
    refs = [refs[0], WORK + '/tide2/style.png', WORK + '/tide2/planet.png']   # image 2: the anchors' crops; image 3: Tide v3's (approved) sea
    if os.path.exists(f'{d}/s{k}.png'): print('exists', k); return
    r = subprocess.run([paint.REPO + '/scripts/codex-art.sh', d, md, f'{d}/s{k}.last'] + refs, stdout=open(f'{d}/s{k}.log', 'w'), stderr=subprocess.STDOUT)
    print('tide2', k, 'rc', r.returncode, 'ok' if os.path.exists(f'{d}/s{k}.png') else 'NO OUTPUT', flush=True)


if __name__ == '__main__':
    setup()
    for a in sys.argv[1:]:
        f = a.split(':'); run(int(f[0]), tuple(int(x) for x in f[1].split(',')) if len(f) > 1 else ())
