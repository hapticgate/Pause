# deterministic crops / canvases that become the FIRST FRAMES sent to PixelLab (all inputs are PixelLab outputs or the approved key frames)
import sys; sys.path.insert(0,'/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Attacks/Spire~/src~')
from plw import *
import numpy as np
def L(n): return Image.open(RAW+'/'+n+'.png').convert('RGBA')
def canvas(w,h): return Image.new('RGBA',(w,h),(0,0,0,0))
def paste_c(cv,im,dx=0,dy=0,top=False):
    x=(cv.width-im.width)//2+dx; y=(0 if top else (cv.height-im.height)//2)+dy; cv.alpha_composite(im,(x,y)); return cv
def crop(im,box): return im.crop(box)
def nn(im,w,h): return im.resize((w,h),Image.NEAREST)
out={}
# chevron of the ring gap marker
gap=L('ring_gap_c77_0'); out['src_gap']=paste_c(canvas(64,64),crop(gap,(36,66,92,122)))
# steam body: the cone of the kettle key squeezed to 100x232, apex at the top
k=key('kettle_vent'); cone=crop(k,(0,34,192,170)); out['src_steam']=paste_c(canvas(128,256),nn(cone,104,232),top=True,dy=6)
# nozzle (top of the key) and the cloud at the far end
out['src_nozzle']=paste_c(canvas(128,128),nn(crop(k,(40,0,152,60)),112,60))
out['src_steamtip']=paste_c(canvas(128,128),nn(crop(k,(10,110,184,186)),128,56))
# wind band squeezed to 256x48
v=key('vane_gust'); out['src_wind']=nn(crop(v,(0,25,256,100)),256,48)
# arc bolt + pylons
r=key('rigger_span')
out['src_bolt']=nn(crop(r,(44,40,212,88)),256,64)
out['src_post']=paste_c(canvas(96,128),nn(crop(r,(210,42,246,82)),72,80))
for n,im in out.items(): im.save(f'{RAW}/{n}.png'); print(n,im.size)
