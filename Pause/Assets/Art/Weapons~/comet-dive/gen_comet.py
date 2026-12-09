"""Generates the Comet Dive comet drawings (PixelLab; key from Pause/.env via plapi, never printed) into ./raw."""
import os, io, base64, json, time, sys
from PIL import Image
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','wing-ammo','tools'))
import plapi
from wa import ref, shotcell, hull
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'raw')
os.makedirs(OUT,exist_ok=True)
desc=('A huge blazing comet diving straight UP the screen, seen from directly above: at the top a big white-hot round comet head '
      'with an electric cyan corona and a four-point cyan star glint, behind it a long wide roaring tail of crimson red and orange fire '
      'that tapers to a point at the bottom, with cyan sparks and embers peeling off the tail. Vertical, fills the whole image height. '
      'Crisp pixel art for a neon 2D space shooter, hard stepped glow bands, a few ink outline pixels on the head only, transparent background. '
      'Colours: white, electric cyan, scarlet crimson red, orange. No pink, no magenta, no green.')
body={'description':desc,'image_size':{'width':64,'height':128},'no_background':True,
      'reference_images':[ref(hull('NeonComet'),'colour palette only: crimson red, cyan, white')],
      'style_image':ref(shotcell('NeonComet')),'style_options':{'color_palette':False,'outline':False,'detail':True,'shading':True}}
g0=plapi.call('GET','/balance')['subscription']['generations']
r=plapi.call('POST','/generate-image-v2',body); res=plapi.wait(r.get('background_job_id') or r.get('id'))
ims=(res.get('last_response') or {}).get('images') or []
for i,im in enumerate(ims):
    b=(im.get('base64') if isinstance(im,dict) else im).split(',',1)[-1]
    Image.open(io.BytesIO(base64.b64decode(b))).convert('RGBA').save(f'{OUT}/head_{i}.png')
print(res.get('status'), len(ims), 'cost', g0-plapi.call('GET','/balance')['subscription']['generations'])
