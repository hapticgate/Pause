import sys, json, concurrent.futures as cf
sys.path.insert(0,'.'); import plapi
import numpy as np
from PIL import Image, ImageFilter
WATER={'tide':(20,46,52),'fwhale':(22,32,46),'orca':(22,32,46),'narwhal':(22,32,46)}
SUBJ={'tide':'a humpback whale mother and her calf, seen from directly above','fwhale':'a white beluga whale, seen from directly above',
      'orca':'a pod of three orcas, seen from directly above','narwhal':'a pod of three narwhals with long tusks, seen from directly above'}
def shadow(k):
    st=Image.open(f'start_{k}.png').convert('RGBA'); C=st.width
    a=np.array(st).astype(float)
    m=(a[...,3]>0).astype(float)
    sm=Image.fromarray((m*255).astype(np.uint8)).resize((int(C*.92),int(C*.92)),Image.LANCZOS)
    big=Image.new('L',(C,C),0); big.paste(sm,((C-sm.width)//2,(C-sm.height)//2)); big=big.filter(ImageFilter.GaussianBlur(2.2))
    al=np.array(big).astype(float)/255*.5
    al=np.where(al>.12,np.round(al*4)/4,0)          # a few crisp alpha steps, no soft gradient
    out=np.zeros((C,C,4)); out[...,:3]=WATER[k]; out[...,:3]*=.55; out[...,3]=al*255
    im=Image.fromarray(out.astype(np.uint8),'RGBA'); im.save(f'shadow_{k}.png'); return im
def job(spec):
    k,kind=spec
    if kind=='rise':
        first=shadow(k); last=Image.open(f'start_{k}.png').convert('RGBA')
        body={'first_frame':plapi.b64img(first),'last_frame':plapi.b64img(last),'frame_count':12,'seed':5,'no_background':True,
              'description':'Seen straight down from high above, staying in the same spot: the dark blurred shape deep under the water rises toward the surface, growing sharper and clearer, then the back breaks the surface with a collar of white water and spreading ripples.',
              'view':'high top-down','direction':'north','subject_description':SUBJ[k],'initial_pose':'deep under the water, a dark blurred shape'}
        tag='rise'
    else:
        first=Image.open('c_orca_40.png').convert('RGBA')
        body={'first_frame':plapi.b64img(first),'frame_count':16,'seed':5,'no_background':True,
              'description':'Seen straight down from high above, staying in the same spot: the three orcas arch their backs one after another, their tall black dorsal fins slice down and they slip under the surface, leaving rings of white foam and ripples that spread and fade until only calm water is left.',
              'view':'high top-down','direction':'north','subject_description':SUBJ[k],'initial_pose':'all three at the surface, heads up'}
        tag='out'
    r=plapi.call('POST','/animate-pixminimax',body); res=plapi.wait(r.get('background_job_id') or r.get('job_id'),every=8,limit=1500)
    if res.get('status')!='completed': return k,tag,'FAILED '+json.dumps(res)[:400]
    imgs=(res.get('last_response') or {}).get('images') or []
    for i,im in enumerate(imgs): plapi.decode(im).save(f'{tag}_{k}_{i:02d}.png')
    return k,tag,len(imgs)
specs=[('tide','rise'),('fwhale','rise'),('orca','rise'),('narwhal','rise'),('orca','out')]
with cf.ThreadPoolExecutor(5) as ex:
    for r in ex.map(job,specs): print(*r)
print(plapi.call('GET','/balance')['subscription']['generations'])
