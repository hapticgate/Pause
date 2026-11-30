"""Tide v2 story loop ("The Greyling Field"): stitch the four painted sections (stitch.py), grade the loop to Tide's approved v3 lane (finish.grade:
one value curve v' = hi * v^g, hue kept, chroma capped), then the PIXEL FINISH (pixel_finish.py, world 'tide': Tide's shared palette from the approved v3
Drowned Harbour City and the two anchors) at GENTLE settings for water: a full-strength unsharp mask lifts every swell crest into a white speckle
(seen on Tide v3), so the sharpen and local-contrast are low and the despeckle runs twice.
python3 tide2_finish.py   -> $WORK/tide2/loop.png, mid_raw_graded.png (graded only), mid_graded.png (pixel-finished: install this), grade.json"""
import os, json, numpy as np
from PIL import Image
import tide2_paint, paint, stitch, finish
# Tide v3's lane as installed (finish.stats: lane value median .187, p90 .488, chroma .088, p995 .885)
TARGET = dict(med=.19, p90=.49, p995=.885, chroma=.088)
if __name__ == '__main__':
    # the palette's anchors are the SAME two files as the paint's style crops (the repo's Ember v2 mid can be the old circuit-board tile)
    os.environ.setdefault('ANCHORS', tide2_paint.ANCHOR_FROST + ':' + tide2_paint.ANCHOR_EMBER)
    os.environ.setdefault('REPO', paint.REPO)
    import pixel_finish
    pixel_finish.RES = paint.RES
    # TIDE'S SHARED PALETTE (palettes/tide.png; 2026-11-30, the user: the backdrops of one world must look like one planet): built once from
    # Tide's approved v3 ground (the Drowned Harbour City) and the two anchors only -- no share of this loop -- so every Tide story layout
    # quantizes to the very same sea, sand, rust and light. (Built with v3 itself as the 'input': palettes/tide.png exists before this runs,
    # so `share` only applies if it is ever rebuilt -- rebuild it from v3, never from a new layout.) Gentle settings for water (a full-strength sharpen speckles the swell crests).
    pixel_finish.WORLDS.setdefault('tide', dict(med=TARGET['med'], p90=TARGET['p90'], chroma=TARGET['chroma'], cell=1, colors=72, neutrals=(.30, .44, .58, .72, .84),
                                                dither=.35, sharpen=.45, local=.08, despeckle=2, own=['Tide/Backdrop3/v3/mid.png'],
                                                share=dict(input=.5, own=.3, anchors=.2)))
    d = f'{paint.HERE}/tide2'
    # s3: the painter drew a flat 6-row line where its pasted bottom band begins (rows 965..970 of the 1536-row paint): rows above it, copied
    # down over the line (s3_codex.png keeps the painting as delivered)
    import shutil
    if not os.path.exists(f'{d}/s3_codex.png'): shutil.copyfile(f'{d}/s3.png', f'{d}/s3_codex.png')
    a = np.asarray(Image.open(f'{d}/s3_codex.png').convert('RGB')).copy(); src = a.copy()
    rs = np.random.RandomState(7); walk = np.clip(np.cumsum(rs.randint(-1, 2, a.shape[1])), -40, 40)
    end = 972 + (np.abs(walk) % 5)                              # the patch's lower edge wanders (no straight line left behind)
    for x in range(a.shape[1]):
        n = end[x] - 965; a[965:end[x], x] = src[965 - n:965, x]
    Image.fromarray(a).save(f'{d}/s3.png')
    stitch.CONTRAST = True   # Tide's painter drops the whitecaps' strength past a pasted band: ease contrast too
    loop = stitch.build('tide2', f'{d}/loop.png')
    # the s3 / s0 paste edge at row ~1545 (s3's drop-off bands meet s0's at a different width): a Codex retouch of a 512-row strip of the
    # stitched loop (tide2/fix1545: in.png, the band to repaint marked, out.png) is laid back over its middle, feathered top and bottom
    fx = f'{d}/fix1545/out.png'
    if os.path.exists(fx):
        y0, n = 1290, 512
        r = np.asarray(Image.open(fx).convert('RGB').resize((896, n), Image.LANCZOS)).astype(float) / 255
        t = np.arange(n); w = np.clip(np.minimum((t - 110) / 40, (330 - t) / 40), 0, 1)[:, None, None]
        loop[y0:y0 + n] = loop[y0:y0 + n] * (1 - w) + r * w
        Image.fromarray((loop * 255).round().astype(np.uint8)).save(f'{d}/loop.png')
    # the gun barges (story.md "Placement": the gun ground's open-water decks), painted by Codex into 576-texel crops of the loop
    # (tide2/barges: <name>_in / _marked / _out) and laid back round each barge only (a feathered oval: the barge, its chains and foam)
    from scipy.ndimage import gaussian_filter
    for name, x0, y0, sz, bs in (('entrance', 160, 3572, 576, ((300, 3830), (610, 3890))), ('south', 182, 2712, 576, ((470, 3000),)), ('mouth', 182, 1312, 576, ((470, 1600),)),
                                 ('north', 182, 12, 576, ((470, 300),))):
        p = f'{d}/barges/{name}_out.png'
        if not os.path.exists(p): continue
        r = np.asarray(Image.open(p).convert('RGB').resize((sz, sz), Image.LANCZOS)).astype(float) / 255
        yy, xx = np.mgrid[0:sz, 0:sz]; w = np.zeros((sz, sz))
        for gx, gy in bs: w = np.maximum(w, (((xx + x0 - gx) / 110.) ** 2 + ((yy + y0 - gy) / 84.) ** 2 <= 1).astype(float))
        w = gaussian_filter(w, 8)[..., None]
        rows = (y0 + np.arange(sz)) % loop.shape[0]
        loop[rows, x0:x0 + sz] = loop[rows, x0:x0 + sz] * (1 - w) + r * w
    # the s0 / s1 paste edge at row ~2893 (the same drop-off step): a Codex retouch of the 512-row strip from 2636 (tide2/fix2892, cut from
    # the loop with the barges in), its band (strip rows 150..290) laid back feathered; the south barge below it is untouched
    fx = f'{d}/fix2892/out.png'
    if os.path.exists(fx):
        y0, n = 2636, 512
        r = np.asarray(Image.open(fx).convert('RGB').resize((896, n), Image.LANCZOS)).astype(float) / 255
        t = np.arange(n); w = np.clip(np.minimum((t - 120) / 30, (310 - t) / 30), 0, 1)[:, None, None]
        loop[y0:y0 + n] = loop[y0:y0 + n] * (1 - w) + r * w
    Image.fromarray((loop * 255).round().astype(np.uint8)).save(f'{d}/loop.png')
    print('painted', {k: round(x, 3) for k, x in finish.stats(loop).items()})
    raw, info = finish.grade(loop, TARGET)               # the painting as painted, graded only (the style check's "raw")
    Image.fromarray((raw * 255).round().astype(np.uint8)).save(f'{d}/mid_raw_graded.png')
    print('graded', {k: round(x, 3) for k, x in finish.stats(raw).items()}, info)
    out, pal = pixel_finish.finish('tide', raw.astype(np.float32))
    pk = finish.is_pink(out); out[pk] = (out[pk] @ np.array([.3, .59, .11]))[:, None]
    print('finished', {k: round(x, 3) for k, x in finish.stats(out).items()}, 'palette', len(pal), 'pink', int(pk.sum()))
    # the loop's wrap (row 4095 -> 0) lies inside one painted section, in the Outer Water's busiest whitecaps (every row step there is above
    # the tile's p95): row 4095 is a checkerboard of its two neighbours' finished pixels, so the step is split over two rows (palette kept)
    ck = (np.arange(out.shape[1]) % 2 == 0)
    out[-1] = np.where(ck[:, None], out[-2], out[0])
    Image.fromarray((out * 255).round().astype(np.uint8)).save(f'{d}/mid_graded.png')
    json.dump(dict(target=TARGET, info=info, result=finish.stats(out), palette=len(pal)), open(f'{d}/grade.json', 'w'), indent=1)
