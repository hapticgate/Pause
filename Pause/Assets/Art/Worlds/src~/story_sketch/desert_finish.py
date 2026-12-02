"""Desert v2 story loop: stitch the four painted sections (stitch.py) and grade the loop to Desert's day sets (finish.grade: one value curve
v' = hi * v^g, hue kept). Target: the day sets' lane (v1 / v3: value median .52 / .59, p90 .58 / .64, chroma .17 / .24) with a little more
spread for the canyon's walls; the shot line (32 px patches' p99 linear luminance <= .24) is held afterwards by install.py (build_r1.shot_line).
python3 desert_finish.py   -> $WORK/desert/loop.png, mid_raw_graded.png (graded only), mid_graded.png (pixel-finished: install this), grade.json"""
import os, json, numpy as np
from PIL import Image
import desert_paint, paint, stitch, finish
TARGET=dict(med=.52, p90=.64, p995=.80, chroma=.22)
def guard(rgb):
    """keep out of the player's colours (WorldBackdropTest.IsForbiddenDesert: red, star-dust amber, violet): the bright dune crests
    in amber's band and any lit red / violet are eased just under the saturation that would read as one (hue and value kept)"""
    mx=rgb.max(-1); mn=rgb.min(-1); d=mx-mn+1e-9; r,g,b=rgb[...,0],rgb[...,1],rgb[...,2]
    h=np.where(mx==r,((g-b)/d)%6,np.where(mx==g,(b-r)/d+2,(r-g)/d+4))*60; s=d/np.maximum(mx,1e-9)
    cap=np.ones_like(s)
    cap=np.where((h>=26)&(h<52)&(mx>.56),.42,cap)
    cap=np.where(((h>=341)|(h<19))&(mx>.42),.47,cap)
    cap=np.where((h>=246)&(h<304)&(mx>.42),.42,cap)
    k=np.where(s>cap,cap/np.maximum(s,1e-9),1.)[...,None]
    return mx[...,None]-(mx[...,None]-rgb)*k
if __name__=='__main__':
    # the palette's anchors are the SAME two files as the paint's style crops (the repo's Ember v2 mid can be the old circuit-board tile)
    os.environ.setdefault('ANCHORS',desert_paint.ANCHOR_FROST+':'+desert_paint.ANCHOR_EMBER)
    import pixel_finish
    d=f'{paint.HERE}/desert'
    loop=stitch.build('desert',f'{d}/loop.png')
    print('painted',{k:round(x,3) for k,x in finish.stats(loop).items()})
    raw,info=finish.grade(loop,TARGET); raw=guard(raw)          # the painting as painted, graded only (the style check's "raw")
    Image.fromarray((raw*255).round().astype(np.uint8)).save(f'{d}/mid_raw_graded.png')
    # the PIXEL FINISH (pixel_finish.py 'desert': mute onto the Desert lane, sharpen, palette + ordered dither, despeckle), then the colour guard
    out,pal=pixel_finish.finish('desert',loop.astype(np.float32)); out=guard(out)
    print('finished',{k:round(x,3) for k,x in finish.stats(out).items()},'palette',len(pal))
    Image.fromarray((out*255).round().astype(np.uint8)).save(f'{d}/mid_graded.png')
    json.dump(dict(target=TARGET,info=info,result=finish.stats(out)),open(f'{d}/grade.json','w'),indent=1)
