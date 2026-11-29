"""Port Halvard's ground lamps (FrostGroundLightsTuning.Points[2]): the warm lit texels the loop paints -- windows, quay lamps, crane cabs --
found as frost_redraw/ground_lights.py finds them (warm, lit, standing out of their 7 x 7 neighbourhood, the brightest of their 5 x 5),
the brightest first, none closer than SPACING texels, at most CAP; plus the three harbour lights the story names, by hand.
    python3 frost_lights.py <installed mid.png> [--write]   (--write puts the table into FrostGroundLights.cs)"""
import sys, re, numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd
W,H=896,4096; LIFT=.03; SPACING=34; CAP=44
NAMED=[(573,2247,'c'),(584,2418,'b'),(455,3011,'s')]           # (x, y, kind): filled in from the art: the mole heads (b amber over the red light, c cyan over the green), the lighthouse (s)
def hsv(rgb):
    r,g,b=rgb[...,0],rgb[...,1],rgb[...,2]; mx,mn=rgb.max(-1),rgb.min(-1); d=mx-mn; dd=np.where(d>0,d,1)
    h=np.where(mx==r,((g-b)/dd)%6,np.where(mx==g,(b-r)/dd+2,(r-g)/dd+4))*60
    return np.where(d>0,h,0),np.where(mx>0,d/np.maximum(mx,1e-6),0),mx
def detect(path):
    a=np.asarray(Image.open(path).convert('RGB')).astype(float)/255
    h,s,val=hsv(a); score=val-nd.uniform_filter(val,7,mode='wrap')
    warm=(h>=15)&(h<=65)&(s>.3)&(score>LIFT)
    peak=nd.maximum_filter(np.where(warm,score,-1),5,mode='wrap')
    ys,xs=np.nonzero(warm&(score>=peak)); order=np.argsort(-score[ys,xs],kind='stable'); kept=[(y,x,k) for x,y,k in NAMED]
    for i in order:
        y,x=int(ys[i]),int(xs[i])
        if x<96 or x>800: continue                      # under the side rails
        if all(min(abs(py-y),H-abs(py-y))**2+(px-x)**2>=SPACING**2 for py,px,_ in kept):
            kept.append((y,x,'f' if h[y,x]<30 else None))
            if len(kept)>=CAP+len(NAMED): break
    out=[]
    for n,(y,x,k) in enumerate(sorted(kept)):
        if k is None: k='wwwrwbww'[(x//7+y//11)%8]       # windows mostly, a quay-edge blink and a crane beacon among them (a fixed pattern of the spot)
        out.append((x,y,k))
    return out
if __name__=='__main__':
    pts=detect(sys.argv[1]); table=';'.join(f'{x},{y},{k}' for x,y,k in pts); print(len(pts),table[:200])
    if '--write' in sys.argv:
        cs='/Users/sina/Developer/Pause/.claude/ws-backdrop-stories/Pause/Assets/Scripts/Worlds/Backdrop/FrostGroundLights.cs'; s=open(cs).read()
        m=re.search(r'(public static readonly string\[\] Points =\s*\{\s*"",\s*"[^"]*",\s*")([^"]*)(")',s); assert m
        s=s[:m.start(2)]+table+s[m.end(2):]; open(cs,'w').write(s); print('written')
    im=Image.open(sys.argv[1]).convert('RGB'); d=ImageDraw.Draw(im)
    for x,y,k in pts: d.ellipse((x-6,y-6,x+6,y+6),outline={'w':(255,184,77),'f':(255,120,40),'b':(255,80,80),'c':(122,237,255),'r':(200,255,255),'s':(255,255,255)}[k])
    im.save('frost_lights_debug.png')
