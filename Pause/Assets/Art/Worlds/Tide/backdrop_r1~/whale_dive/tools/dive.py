import numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation, gaussian_filter, binary_erosion
H=np.array([30.,32.]); U=np.array([118.,163.]); U/=np.linalg.norm(U)
SPINES=[((30,32),(150,198),15.),((62,108),(112,178),8.),((128,80),(192,168),10.)]   # mother, escort calf, calf: head, tail, half width
DEEP=np.array([.07,.19,.20])
FOAM=[np.array(c)/255 for c in [(226,240,234),(190,218,212),(150,192,188),(244,250,246)]]
yy,xx=np.mgrid[0:256,0:256].astype(float)
S=(xx-H[0])*U[0]+(yy-H[1])*U[1]
def seglat(h,t):
    h=np.array(h,float); t=np.array(t,float); d=t-h; L=np.linalg.norm(d); u=d/L
    s=np.clip((xx-h[0])*u[0]+(yy-h[1])*u[1],0,L); px=h[0]+u[0]*s; py=h[1]+u[1]*s
    return np.hypot(xx-px,yy-py)
LATS=np.stack([seglat(h,t) for h,t,w in SPINES]); WID=np.array([w for _,_,w in SPINES])
own=np.argmin(LATS/WID[:,None,None],0)
LAT=np.take_along_axis(LATS,own[None],0)[0]/WID[own]           # 0 at the spine, 1 at the flank
def load(v): return np.array(Image.open(f'src/v{v}_clean.png')).astype(float)/255
def froth(rng,shape,scale=1.2,th=.55):
    n=gaussian_filter(rng.random(shape),scale); n=(n-n.min())/(n.max()-n.min()); return n>th
def sink(a, line, seed, keepfoam=1.0, foamw=3.0):
    rng=np.random.default_rng(seed)
    rgb=a[...,:3].copy(); al=a[...,3].copy()
    v=rgb.max(-1); isfoam=(al>0)&(v>=.55); body=(al>.5)&~isfoam
    eff=S-line-np.minimum(LAT,1.4)**2*14.     # the flanks go under before the spine: the waterline is a U round the back
    depth=np.clip(-eff,0,None); under=eff<0
    k=np.clip(.5+depth*.012,0,.88)
    rgb2=np.where(under[...,None], rgb*(1-k[...,None])+DEEP*k[...,None], rgb)
    al2=np.where(under, al*np.maximum(np.clip(.40-depth*.007,0,1),.10*np.clip(1-(depth-20)/20,0,1)), al)
    al2=np.where(under&isfoam,0,al2); al2=np.where(~under&isfoam, al*keepfoam, al2)
    sil=binary_dilation(body,iterations=2)
    band=sil&(np.abs(eff)<foamw)
    fm=band&froth(rng,band.shape,1.0,.45)
    pick=rng.integers(0,len(FOAM),band.shape)
    for i,c in enumerate(FOAM):
        m=fm&(pick==i); rgb2[m]=c; al2[m]=np.maximum(al2[m],.9)
    sheen=body&~under&(eff<9)&(eff>foamw)&(LAT<.6)
    rgb2[sheen]=np.clip(rgb2[sheen]*1.2+.035,0,1)
    near=binary_dilation(band,iterations=5)&~sil&~band
    sp=near&(rng.random(near.shape)<.035)
    rgb2[sp]=FOAM[1]; al2[sp]=np.maximum(al2[sp],.75)
    return np.dstack([rgb2,al2])
def save(f,p): Image.fromarray((np.clip(f,0,1)*255+.5).astype(np.uint8),'RGBA').save(p)
if __name__=='__main__':
    a=load(0)
    for i,line in enumerate([35,75,115,150,185,215]):
        save(sink(a,line,i,keepfoam=max(0,1-i*.2)),f'proc/d{i}.png')
