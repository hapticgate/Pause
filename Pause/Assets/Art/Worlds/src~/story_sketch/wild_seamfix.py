"""Repaint one seam band of a stitched loop with Codex: a 896x672 window centred on the band, the band itself swapped for the plan,
the rows above and below kept as finished art for the model to join. Usage: wild_seamfix.py <key> <y0> <y1> [art "<note>"]  (band rows, loop coords;
`art`: the strip keeps the stitched painting itself, seam and all, to be repainted in place -- for ground the plan's flat symbols would
be misread, e.g. Verdant's canopy grid taken for a river)
-> WORK/<key>/fix/band_<y0>.png (the repainted window at 896x672), pasted by wild_install's stitch via FIXES."""
import os, sys, subprocess, numpy as np
from PIL import Image
import wild_paint as wp

def prepare(key, y0, y1):
    c = wp.WORLDS[key]; d = f'{wp.WORK}/{key}/fix'; os.makedirs(d, exist_ok=True)
    loop = Image.open(f'{wp.WORK}/{key}/loop.png').convert('RGB'); plan = Image.open(f'{wp.WORK}/{key}_plan.png').convert('RGB')
    top = (y0 + y1) // 2 - 336
    win = np.asarray(wp.crop_wrap(loop, top, 672)).copy(); pl = np.asarray(wp.crop_wrap(plan, top, 672))
    art = len(sys.argv) > 4 and sys.argv[4] == 'art'
    if not art: win[y0 - top:y1 - top] = pl[y0 - top:y1 - top]
    Image.fromarray(win).resize((1024, 768), Image.LANCZOS).save(f'{d}/band_{y0}_plan.png')
    pa, pb = round(100 * (y0 - top) / 672), round(100 * (top + 672 - y1) / 672)
    extra = (f"\n\nIMPORTANT, ALREADY PAINTED PARTS: in reference image 1, the TOP {pa} percent and the BOTTOM {pb} percent of the picture are NOT plan: they "
             "are FINISHED ART that yours must join. KEEP both bands EXACTLY as shown, in the same place, pixel for pixel. Paint ONLY the flat colour-coded strip "
             "between them, in exactly the style, palette, scale and light of the finished parts, carrying every crown, gap, path, shore, ring of stone and texture "
             "straight across both boundaries so no seam, step or change of tone shows: no horizontal line, no strip darker or lighter than its neighbours. Any "
             "feature cut by the strip (a pool, a ring of stones, a trunk) must be ONE whole, continuous object.")
    if art:
        note = sys.argv[5] if len(sys.argv) > 5 else ''
        extra = (f"\n\nTHE JOB: reference image 1 is a finished painting with ONE flaw: across the strip from {pa} percent to {100 - pb} percent of its height "
                 "two paintings were joined and the join shows (a horizontal line, a change of tone or texture, objects cut and not matching). Repaint ONLY that "
                 "strip, so that the ground runs on continuously from the top part into the bottom part with no line, no step and no change of tone; KEEP the top "
                 f"{pa} percent and the bottom {pb} percent EXACTLY as shown, pixel for pixel, same place, same scale. Inside the strip keep the same kind of ground "
                 "the picture shows there (do not invent new features: no river, no road, no clearing, no new objects). " + note)
        prompt = (f"You are repairing ONE strip of a game-art ground painting for \"Pause\", a vertical phone-portrait 2D shooter. {c['world']}.\n\n{wp.VIEW}{extra}\n\n"
                  f"{wp.WILD}\n{c['dense']}\n\n{c['palette']}\n\n{wp.REF2}\n\n{wp.STYLE}\n\n{wp.NO}\n"
                  f"Paint ONE opaque LANDSCAPE image, 1024 wide by 768 high (4:3), filled edge to edge, and save it to the exact output path at the end.\n"
                  f"Output: write the final PNG to {d}/band_{y0}.png\n")
        open(f'{d}/band_{y0}.md', 'w').write(prompt)
        return d, [f'{d}/band_{y0}_plan.png', f'{wp.WORK}/style_anchor.png']
    prompt = (f"You are repairing ONE strip of a game-art ground painting for \"Pause\", a vertical phone-portrait 2D shooter. {c['world']}.\n\n{wp.VIEW}\n\n"
              f"{wp.PLAN}\n{c['key']}{extra}\n\n{wp.WILD}\n{c['dense']}\n\n{c['palette']}\n\n{wp.REF2}\n\n{wp.STYLE}\n\n{wp.NO}\n"
              f"Paint ONE opaque LANDSCAPE image, 1024 wide by 768 high (4:3), filled edge to edge, and save it to the exact output path at the end.\n"
              f"Output: write the final PNG to {d}/band_{y0}.png\n")
    open(f'{d}/band_{y0}.md', 'w').write(prompt)
    return d, [f'{d}/band_{y0}_plan.png', f'{wp.WORK}/style_anchor.png']

if __name__ == '__main__':
    key, y0, y1 = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
    d, refs = prepare(key, y0, y1)
    r = subprocess.run([wp.REPO + '/scripts/codex-art.sh', d, f'{d}/band_{y0}.md', f'{d}/band_{y0}.last'] + refs,
                       stdout=open(f'{d}/band_{y0}.log', 'w'), stderr=subprocess.STDOUT)
    print(key, y0, 'rc', r.returncode, 'ok' if os.path.exists(f'{d}/band_{y0}.png') else 'NO OUTPUT', flush=True)
