# PixelLab helpers for the Spire elite attack art (generation only; assembly is assemble_spire_attacks.py).
# Every call is logged to _spend.log and every output (rejects too) is kept under reviews/spire-elites-wire/raw_attacks/.
import sys,os,io,json,time,base64,random
sys.path.insert(0,'/private/tmp/claude-501/s/489766819099/scratchpad')
import pllib
from pllib import req,img,wait
from PIL import Image
RV='/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/reviews/spire-elites-wire'; RAW=RV+'/raw_attacks'; LOG=RV+'/_spend.log'
KEYS='/private/tmp/claude-501/s/489766819099/scratchpad/art/reviews/spire-elites/picks/attacks/'
def spend(name,ep,n=1):
    open(LOG,'a').write(f'{time.strftime("%H:%M:%S")}\tPL\t{n}\twire_attacks_{name} {ep}\n')
def post(ep,body,name,tries=8):
    for _ in range(tries):
        r=req(ep,body)
        if r.get('http_error')==429: time.sleep(15); continue
        break
    if 'http_error' in r: print('HTTP',name,r); return None
    spend(name,ep)
    out=wait(r,RAW,name)
    if out:
        for i,f in enumerate(out): f.save(f'{RAW}/{name}_{i}.png')
    return out
def gen(name,desc,size,refs=(),seed=None,nobg=True,style=None):
    seed=seed if seed is not None else random.randint(1,10**6)
    body={'description':desc,'image_size':{'width':size[0],'height':size[1]},'no_background':nobg,'seed':seed}
    if refs: body['reference_images']=[{'image':img(r),'size':{'width':r.width,'height':r.height}} for r in refs]
    if style: body['style_image']={'image':img(style),'size':{'width':style.width,'height':style.height}}
    open(f'{RAW}/{name}.seed','w').write(str(seed)); open(f'{RAW}/{name}.prompt','w').write(desc)
    return post('/generate-image-v2',body,name)
def edit(name,src,desc,size,seed=None,nobg=True):
    seed=seed if seed is not None else random.randint(1,10**6)
    body={'method':'edit_with_text','edit_images':[{'image':img(src),'width':src.width,'height':src.height}],'image_size':{'width':size[0],'height':size[1]},'description':desc,'no_background':nobg,'seed':seed}
    open(f'{RAW}/{name}.seed','w').write(str(seed)); open(f'{RAW}/{name}.prompt','w').write(desc)
    return post('/edit-images-v2',body,name)
def anim(name,first,action,frames=8,seed=None,enhance=False):
    seed=seed if seed is not None else random.randint(1,10**6)
    body={'first_frame':img(first),'action':action,'frame_count':frames,'no_background':True,'seed':seed}
    open(f'{RAW}/{name}.seed','w').write(str(seed)); open(f'{RAW}/{name}.prompt','w').write(action)
    return post('/animate-with-text-v3',body,name)
def key(n): return Image.open(KEYS+'spire_attack_'+n+'.png').convert('RGBA')
