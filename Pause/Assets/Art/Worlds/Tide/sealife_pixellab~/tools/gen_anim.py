import sys, json, concurrent.futures as cf
sys.path.insert(0,'.'); import plapi
import numpy as np
from PIL import Image
from scipy.ndimage import label
PICK={'tide':('key_tide_0.png',200),'fwhale':('key_fwhale_0.png',136),'orca':('key_orca_1.png',136),'narwhal':('key_narwhal_1.png',136)}
SUBJ={'tide':'a humpback whale mother and her calf at the ocean surface, seen from directly above',
      'fwhale':'a white beluga whale at the surface of icy water, seen from directly above',
      'orca':'a pod of three orcas at the surface of icy water, seen from directly above',
      'narwhal':'a pod of three narwhals with long tusks at the surface of icy water, seen from directly above'}
POSE={'tide':'both swimming level at the surface, heads up','fwhale':'swimming level at the surface, head up',
      'orca':'all three swimming level at the surface, heads up','narwhal':'all three swimming level at the surface, heads and tusks up'}
MOTION={
 'tide':'Seen straight down from high above, the whales stay in the same spot of the frame (no travel). The mother exhales: a misty white spout puffs up from her blowhole and drifts to the right and fades. Both roll gently side to side with white water foaming along their backs. Then the mother arches her back, her tail flukes lift up out of the water, dripping, and she slides head first down under the surface, the calf following, leaving a widening ring of white foam that fades.',
 'fwhale':'Seen straight down from high above, the whale stays in the same spot of the frame (no travel). It exhales a small misty puff from its blowhole that drifts to the right and fades, rolls gently to one side and back with ripples spreading round it, then arches and slips head first under the water, its tail flukes lifting briefly, leaving a ring of foam that fades.',
 'orca':'Seen straight down from high above, the pod stays in the same spot of the frame (no travel). One after another the orcas roll forward, tall black dorsal fins rising and cutting the water with white splashes, one exhales a misty puff that drifts to the right, the middle one breaches in a burst of white spray and crashes back, then all three arch and slip under the surface leaving rings of foam that fade.',
 'narwhal':'Seen straight down from high above, the pod stays in the same spot of the frame (no travel). The narwhals rise so their tusks break the surface first, swaying gently, small puffs of breath drift to the right, they roll lazily side to side with ripples spreading round them, then arch and slip back under the water one after another leaving soft rings of foam that fade.'}
def prep(k):
    fn,C=PICK[k]; im=np.array(Image.open(fn).convert('RGBA'))
    if k in ('fwhale',):   # drop the baked ripple rings: keep the biggest blob
        lab,n=label(im[...,3]>0); sizes=np.bincount(lab.ravel()); sizes[0]=0; im[lab!=sizes.argmax()]=0
    src=Image.fromarray(im); bb=src.getbbox(); src=src.crop(bb)
    out=Image.new('RGBA',(C,C),(0,0,0,0)); out.alpha_composite(src,((C-src.width)//2,(C-src.height)//2)); out.save(f'start_{k}.png'); return out
def run(k):
    st=prep(k)
    body={'first_frame':plapi.b64img(st),'description':MOTION[k],'frame_count':40,'seed':SEED,'no_background':True,
          'view':'high top-down','direction':'north','subject_description':SUBJ[k],'initial_pose':POSE[k]}
    r=plapi.call('POST','/animate-pixminimax',body); job=r.get('background_job_id') or r.get('job_id')
    res=plapi.wait(job,every=8,limit=1500)
    if res.get('status')!='completed': return k,'FAILED '+json.dumps(res)[:400]
    imgs=(res.get('last_response') or {}).get('images') or []
    for i,im in enumerate(imgs): plapi.decode(im).save(f'{TAG}_{k}_{i:02d}.png')
    return k,len(imgs)
import os
SEED=int(os.environ.get('SEED','11')); TAG=os.environ.get('TAG','anim')
if os.environ.get('MOTION_FILE'): MOTION.update(json.load(open(os.environ['MOTION_FILE'])))
ks=sys.argv[1:]
with cf.ThreadPoolExecutor(4) as ex:
    for k,n in ex.map(run,ks): print(k,n)
print(plapi.call('GET','/balance')['subscription']['generations'])
