"""Install Desert v2 "The Gorge of Ammar" into Resources/Worlds/Desert/Backdrop3/v2 (python3 install.py <graded loop.png>):
  mid.png     the graded loop, 896 x 4096 RGBA (opaque); held under DesertTuning.ShotLine (build_r1.shot_line: exposed down in linear light
              only if its 32 px patches' p99 is over the line; grade.json keeps the factor)
  sky.png     the same ground squeezed to the sky layer's 1024 x 2048, a step dimmer (it lies under the opaque loop: never seen; seamless)
  mask.txt / ctx.txt   data.py (the plan's own geometry)
  grade.json  "haze": the tile's own pale dust (build_r1.haze), "weather": a warm afternoon tint for the wisps / gusts / dust devils
  props.png / props.json   build_r1.pack(2): only the story's kinds, blended to this ground
The old v2 (the lilac salt mine) is copied to ./old_v2 first (once)."""
import sys, os, json, shutil, numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0,HERE+'/../backdrop_r1~'); sys.path.insert(0,HERE)
import build_r1, data
D=build_r1.D+'/v2'
OLD=HERE+'/old_v2'
WEATHER=[1.0,.92,.84]
def keep_old():
    if os.path.isdir(OLD): return
    os.makedirs(OLD)
    for f in ('mid.png','sky.png','flow.png','mask.txt','ctx.txt','grade.json','props.png','props.json'):
        shutil.copyfile(f'{D}/{f}',f'{OLD}/{f}')
    print('old v2 kept in',OLD)
def install(src):
    keep_old()
    im=Image.open(src).convert('RGB'); assert im.size==(896,4096)
    rgb=np.asarray(im)
    Image.fromarray(np.dstack([rgb,np.full(rgb.shape[:2],255,np.uint8)]),'RGBA').save(f'{D}/mid.png',optimize=True)
    lines,ctx=data.build()
    open(f'{D}/mask.txt','w').write('\n'.join(lines)+'\n'); open(f'{D}/ctx.txt','w').write('\n'.join(ctx)+'\n')
    T=rgb.astype(float)/255
    json.dump(dict(haze=build_r1.haze(2,T),weather=WEATHER),open(f'{D}/grade.json','w'))
    build_r1.shot_line(2)
    fin=np.asarray(Image.open(f'{D}/mid.png').convert('RGB')).astype(float)
    pad=np.concatenate([fin[-64:],fin,fin[:64]],0)          # resized with its wrap round it, so the sky joins itself too
    sky=Image.fromarray((pad*.8).round().astype(np.uint8)).resize((1024,2048+64),Image.LANCZOS).crop((0,32,1024,2048+32))
    sky.convert('RGBA').save(f'{D}/sky.png',optimize=True)
    build_r1.pack(2)
    print('installed',src,'->',D)
if __name__=='__main__': install(sys.argv[1])
