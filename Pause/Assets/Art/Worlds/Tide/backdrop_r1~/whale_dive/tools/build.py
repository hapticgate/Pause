"""Tide whale dive frames (user-approved 2026-11-30, tide_whale_dive_6f_v1): python3 tools/build.py -> frames/v<variant>_<dive 0-5|wake 0|rise 0-2>.png
(256 px cells, the r2 whale strips' own pixels sunk / surfaced along a curved waterline; the raised fluke is PixelLab generate-image-v2,
src/pixellab_fluke.png; new pixels on each variant's 48-colour palette). src/v<n>_clean.png / _spout.npy: cell 7 with its blow lifted out.
Then ../build_whale_dive.py packs Backdrop3/whales_dive."""
# Tide whale dive (6) + rise (4) frames from the r2 whale strips: python3 build.py -> frames/v<variant>_<dive|rise>_<i>.png (256 cells)
import numpy as np, sys, os
from PIL import Image
from scipy.ndimage import binary_dilation, gaussian_filter
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import dive as D
import os
HERE=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(HERE)
STRIPS='../src/out2/bd_tide_prop_whales/r2_{}.png'
def cellof(v,i): return Image.open(STRIPS.format(v)).convert('RGBA').crop((i*256,0,i*256+256,256))
FLUKE='src/pixellab_fluke.png'; P=np.array([150.,197.])      # where the mother's tail stock meets the water
def palette(v):
    px=[]
    for i in range(2,14):
        a=np.array(cellof(v,i)); px.append(a[a[...,3]>200][:,:3])
    px=np.concatenate(px); rng=np.random.default_rng(1); px=px[rng.choice(len(px),min(len(px),40000),replace=False)]
    im=Image.fromarray(px.reshape(-1,1,3).astype(np.uint8)).quantize(48,method=Image.Quantize.MEDIANCUT)
    return np.array(im.getpalette()[:48*3]).reshape(48,3)/255
def toPal(rgb,pal):
    d=((rgb[...,None,:]-pal[None,None])**2).sum(-1); return pal[d.argmin(-1)]
def fluke(pal, v):
    f=Image.open(FLUKE).convert('RGBA'); bb=f.getbbox(); f=f.crop(bb)
    h=74; w=round(f.width*h/f.height)
    a=np.array(f).astype(float)/255; a[...,:3]*=a[...,3:]
    a=np.dstack([np.asarray(Image.fromarray(a[...,c].astype(np.float32),'F').resize((w,h),Image.LANCZOS)) for c in range(4)])
    al=np.clip(a[...,3],0,1); rgb=np.where(al[...,None]>1e-3,a[...,:3]/np.maximum(al[...,None],1e-3),0)
    rgb=toPal(np.clip(rgb,0,1),pal); al=(al>.5).astype(float)
    im=Image.fromarray((np.dstack([rgb,al])*255).astype(np.uint8),'RGBA').rotate(18,resample=Image.NEAREST,expand=True)
    return np.array(im).astype(float)/255
def paste(dst,src,x,y):
    h,w=src.shape[:2]; x0,y0=int(round(x)),int(round(y))
    sx0,sy0=max(0,-x0),max(0,-y0); ex,ey=min(w,256-x0),min(h,256-y0)
    s=src[sy0:ey,sx0:ex]; d=dst[y0+sy0:y0+ey,x0+sx0:x0+ex]
    a=s[...,3:]; oa=a+d[...,3:]*(1-a)
    d[...,:3]=np.where(oa>1e-4,(s[...,:3]*a+d[...,:3]*d[...,3:]*(1-a))/np.maximum(oa,1e-4),0); d[...,3:]=oa
def foam_ring(dst,c,rx,ry,seed,th=.5,width=2.2,alpha=.9):
    rng=np.random.default_rng(seed); yy,xx=np.mgrid[0:256,0:256]
    r=np.hypot((xx-c[0])/rx,(yy-c[1])/ry); band=np.abs(r-1)*min(rx,ry)<width
    n=gaussian_filter(rng.random((256,256)),1.0); n=(n-n.min())/(n.max()-n.min())
    m=band&(n>th); pick=rng.integers(0,len(D.FOAM),(256,256))
    for i,col in enumerate(D.FOAM):
        mm=m&(pick==i)&(dst[...,3]<.6); dst[mm,:3]=col; dst[mm,3]=alpha
def fluke_frame(base,fl,show,seed,ring=False):
    """the fluke's top `show` share above the water, its cut edge on P, a froth collar there"""
    out=base.copy(); h,w=fl.shape[:2]; ys=np.nonzero(fl[...,3].max(1)>0)[0]; top,bot=ys.min(),ys.max()-6   # bot: above its own splash
    xs=np.nonzero(fl[bot-4:bot,:,3].max(0)>0)[0]; cx=xs.mean() if len(xs) else w/2
    part=fl[:bot]
    if show<1:   # rising / slipping: the fluke squashed toward the water (seen from above, a raised fluke foreshortens as it tips)
        nh=max(4,int(round(bot*show))); part=np.array(Image.fromarray((part*255).astype(np.uint8),'RGBA').resize((w,nh),Image.NEAREST)).astype(float)/255
    paste(out,part,P[0]-cx,P[1]-part.shape[0])
    foam_ring(out,P+np.array([0,1]),9+6*show,3.5+2*show,seed,th=.42,width=2.0)
    if ring: foam_ring(out,P+np.array([0,2]),22,11,seed+7,th=.5,width=2.0,alpha=.75)
    return out
def rise(a,line,seed):
    """surfacing head first: emerged where the spine has come up past `line` (the inverse of D.sink)"""
    rng=np.random.default_rng(seed)
    rgb=a[...,:3].copy(); al=a[...,3].copy(); v=rgb.max(-1); isfoam=(al>0)&(v>=.55); body=(al>.5)&~isfoam
    eff=line-D.S-np.minimum(D.LAT,1.4)**2*14.
    depth=np.clip(-eff,0,None); under=eff<0
    k=np.clip(.5+depth*.012,0,.88)
    rgb2=np.where(under[...,None],rgb*(1-k[...,None])+D.DEEP*k[...,None],rgb)
    al2=np.where(under,al*np.maximum(np.clip(.40-depth*.007,0,1),.10*np.clip(1-(depth-20)/20,0,1)),al)
    al2=np.where(under&isfoam,0,al2)
    sil=binary_dilation(body,iterations=2); band=sil&(np.abs(eff)<3.0)
    fm=band&D.froth(rng,band.shape,1.0,.45); pick=rng.integers(0,len(D.FOAM),band.shape)
    for i,c in enumerate(D.FOAM):
        m=fm&(pick==i); rgb2[m]=c; al2[m]=np.maximum(al2[m],.9)
    # water sheeting off the fresh back: streaks of foam over the emerged part near the line
    wet=body&~under&(eff<14)&(eff>3)&D.froth(rng,band.shape,.8,.72)
    rgb2[wet]=D.FOAM[2]; al2[wet]=np.maximum(al2[wet],.8)
    near=binary_dilation(band,iterations=5)&~sil&~band; sp=near&(rng.random(near.shape)<.04)
    rgb2[sp]=D.FOAM[1]; al2[sp]=np.maximum(al2[sp],.75)
    return np.dstack([rgb2,al2])
def requant(f,pal,orig):
    """new pixels (not the original whale's) onto the variant's palette"""
    new=np.abs(f-orig).sum(-1)>1e-3
    q=f.copy(); q[new,:3]=toPal(f[new,:3],pal); return q
def with_spout(v,k):
    o=np.array(cellof(v,7)).astype(float)/255; sp=np.load(f'src/v{v}_spout.npy')
    o[...,3]=np.where(sp,o[...,3]*k,o[...,3]); return o
def build(v):
    a=D.load(v); pal=palette(v); fl=fluke(pal,v); out={}
    s=[D.sink(with_spout(v,[.45,0,0,0,0,0][i]),L,10*v+i,keepfoam=max(0,1-i*.3)) for i,L in enumerate([45,105,160,210,235,245])]
    out['dive']=[s[0],s[1],s[2],fluke_frame(s[3],fl,.6,v*31+3),fluke_frame(s[4],fl,1.0,v*31+4),fluke_frame(s[5],fl,.28,v*31+5,ring=True)]
    hid=np.zeros_like(a); foam_ring(hid,P+np.array([0,2]),30,15,v*31+9,th=.58,width=1.6,alpha=.5); out['wake']=[hid]
    r=[rise(with_spout(v,k),L,10*v+50+i) for i,(L,k) in enumerate([(-5,0),(60,0),(130,.35)])]
    full=with_spout(v,1.0); 
    out['rise']=r+[full]
    for k in out: out[k]=[requant(f,pal,a) for f in out[k]]
    return out
if __name__=='__main__':
    import os; os.makedirs('frames',exist_ok=True)
    for v in range(4):
        o=build(v)
        for k,fs in o.items():
            for i,f in enumerate(fs[:3] if k=='rise' else fs): D.save(f,f'frames/v{v}_{k}_{i}.png')
    print('ok')
