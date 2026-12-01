"""Storm's alive LOOPS by Codex (user-approved 2026-11-30: "Codex makes the smoke, rain-shaft, scud and aurora loops"): one sheet per loop,
8 frames in a grid on a flat key background, in the anchors' crisp pixel rendering; alive_storm.py keys them out, cuts the frames, scales them
to the drawn size and places them at their story sites. Every drifting loop is painted with the ONE wind of the planet: its source at the
upper left of the cell, the plume trailing toward the lower right.
    python3 loops_storm.py <name> [...]     (names: LOOPS keys; an existing sheet is kept)"""
import os, sys, subprocess
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(HERE + '/../../../../../..')
WORK = os.environ.get('STORM_WORK', '/tmp/storm_paint') + '/loops'
STYLE_REF = os.environ.get('STORM_STYLE', os.environ.get('STORM_WORK', '/tmp/storm_paint') + '/style_anchors.png')

GREEN = ("BACKGROUND: every cell's background is ONE flat pure chroma green (#00FF00, RGB 0,255,0) with no texture, no shading and no "
         "anti-aliased fringe: the green is keyed out to transparency afterwards, so no green may appear anywhere in the effect itself.")
BLACK = ("BACKGROUND: every cell's background is pure flat black (#000000): the effect is LIGHT drawn over black and is added onto the game "
         "picture afterwards (black = nothing).")
GRID8 = ("LAYOUT: ONE image exactly 1024 wide by 512 high holding 8 equal square cells of 256 x 256 in 4 columns and 2 rows, read left to "
         "right, top row first: the 8 frames of ONE seamless loop (frame 8 flows back into frame 1). Every cell shows the SAME effect at the "
         "SAME place and size, only animated. Nothing may touch or cross a cell's border; leave a margin of at least 12 pixels.")
VIEW = ("VIEW: seen from very high above, looking STRAIGHT DOWN onto a gas giant's storm-cloud deck (orthographic map view, no horizon, no "
        "perspective). WIND: one wind, blowing toward the LOWER RIGHT: everything that drifts trails from the upper left toward the lower right.")
STYLE = ("STYLE: crisp hi-res PIXEL ART for a game, matching image 1's rendering (crisp hard-edged pixel clusters, a small consistent art-pixel "
         "grain of 2 x 2 output pixels, short limited colour ramps, muted dim values): NO airbrush, NO soft blur, NO photographic smoke, NO "
         "black outlines. Take ONLY the rendering from image 1, never its subject. SAME ARTIST as image 1: its texel scale, hard-edged clusters, dithering habits, light from the upper left, value range and muted saturation. ABSOLUTELY NO pink, magenta or purple-pink.")
NO = "HARD NO: text, letters, numbers, labels, frame lines, watermark, structures, ships, creatures. Do not edit any other file, do not commit."

LOOPS = {
    'smoke': (GREEN, "A thin column of DARK SOOTY SMOKE rising from a burning flare stack and immediately bent by the wind: its SOURCE (a small "
              "bright point where the gas burns: 2 or 3 pixels of pale yellow-white, then orange) sits at the UPPER LEFT of the cell, about 40 "
              "pixels from the left and 50 from the top; from it the smoke pours toward the LOWER RIGHT in a widening, tearing plume about 170 "
              "pixels long, dark grey-brown at its root, thinning to translucent cool grey and breaking into separate puffs at its far end. "
              "Across the 8 frames the puffs travel along the plume toward the lower right and the flame flickers; the plume's root never moves."),
    'smolder': (GREEN, "Thin SMOULDERING SMOKE from a crashed, torn hull: its SOURCE (a tiny dull ember glow, 2 or 3 dark red-orange pixels) "
                "at the UPPER LEFT of the cell, about 50 pixels from the left and 60 from the top; a thin, lazy, broken ribbon of dark grey smoke "
                "trails from it toward the LOWER RIGHT, about 140 pixels long, mostly translucent, breaking into wisps. Across the 8 frames the "
                "wisps creep along toward the lower right and the ember pulses gently; the source never moves."),
    'steam': (GREEN, "A puff of WHITE STEAM venting from a pipe: its SOURCE (a small vent mouth, 3 pixels) at the UPPER LEFT of the cell, about "
              "45 pixels from the left and 55 from the top; pale grey-white steam billows out and is blown toward the LOWER RIGHT, a soft "
              "rolling plume about 130 pixels long that thins to nothing. Across the 8 frames: a burst, the plume rolling away to the lower "
              "right, and a calm pause with only a wisp before the next burst."),
    'exhaust': (GREEN, "A faint ENGINE EXHAUST trail from an idling engine: its SOURCE (a dull warm exhaust port, 2 pixels) at the UPPER LEFT "
                "of the cell, about 45 pixels from the left and 50 from the top; a thin, faint, heat-hazy grey-blue trail drifts from it toward "
                "the LOWER RIGHT, about 110 pixels long, made of small separate puffs. Across the 8 frames the puffs move along the trail."),
    'vapour': (GREEN, "A pale COLD VAPOUR stream from a gas intake: its SOURCE (a small cyan-lit intake mouth, 3 pixels of pale cyan) at the "
               "UPPER LEFT of the cell, about 45 pixels from the left and 55 from the top; a thin, pale blue-white, translucent stream of "
               "condensing vapour curls from it toward the LOWER RIGHT, about 120 pixels long, fading out. Across the 8 frames it curls and "
               "drifts along toward the lower right."),
    'rain': (GREEN, "A RAIN SHAFT seen from straight above: a roughly round, darker, translucent grey-blue veil of falling rain about 170 "
             "pixels across, centred in the cell, slightly stretched toward the lower right by the wind; inside it many short pale rain "
             "streaks, all slanting the same way (toward the lower right), denser in the middle and thinning to the ragged edge. Across the "
             "8 frames the streaks shimmer and travel toward the lower right; the veil itself stays in place."),
    'scud': (GREEN, "SCUD: a few torn, ragged fragments of pale grey cloud peeling off the edge of a shelf cloud and drifting away toward "
             "the LOWER RIGHT: they start at the UPPER LEFT of the cell (where they tear off) and spread and thin out over about 180 pixels "
             "toward the lower right. Across the 8 frames the fragments travel toward the lower right, stretch and dissolve, and new ones "
             "tear off at the upper left."),
    'aurora': (BLACK, "An AURORA CURTAIN over a planet's night side, seen from above: two or three long, thin, folded ribbons of light lying "
               "across the cell from the left to the right, each a hard-edged band with a brighter lower edge and fine vertical rays fading "
               "upward; cool pale TEAL-CYAN fading to a cool pale blue, dim and quiet. Across the 8 frames the folds ripple slowly along the "
               "ribbons and the rays shimmer; the curtains stay in place."),
}

def run(name):
    os.makedirs(WORK, exist_ok=True)
    bg, what = LOOPS[name]
    out = f'{WORK}/{name}.png'
    if os.path.exists(out): print('exists', name); return
    grid = GRID8 if name != 'aurora' else ("LAYOUT: ONE image exactly 1024 wide by 1024 high holding 8 equal cells of 512 wide x 256 high in 2 "
                                           "columns and 4 rows, read left to right, top row first: the 8 frames of ONE seamless loop. Every cell "
                                           "shows the same curtains at the same place, only animated. Nothing touches a cell's border.")
    prompt = (f"You are making ONE animation sheet of game art for \"Pause\", a vertical phone-portrait 2D shooter (STORM world).\n\n{VIEW}\n\n"
              f"THE EFFECT: {what}\n\n{grid}\n{bg}\n\n{STYLE}\nImage 1 is the rendering reference.\n\n{NO}\n"
              f"Output: write the final PNG to {out}\n")
    open(f'{WORK}/{name}.md', 'w').write(prompt)
    r = subprocess.run([REPO + '/scripts/codex-art.sh', WORK, f'{WORK}/{name}.md', f'{WORK}/{name}.last', STYLE_REF],
                       stdout=open(f'{WORK}/{name}.log', 'w'), stderr=subprocess.STDOUT)
    print(name, 'rc', r.returncode, 'ok' if os.path.exists(out) else 'NO OUTPUT', flush=True)

if __name__ == '__main__':
    for a in sys.argv[1:]: run(a)
