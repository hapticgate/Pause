"""Stitch a world's four painted sections (1024 x 1536 -> 896 x 1344 each, at their plan rows) into one 896 x 4096 loop.
Every overlap is joined along a minimum-difference seam (dynamic programming, left to right), feathered a few px."""
import sys, os, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
import paint
W,H,SH=paint.W,paint.H,paint.SH
def seam(A,B):
    """A, B: (h, W, 3) the same rows from the upper and the lower painting. Returns mask (h, W): 1 where A is kept (above the seam)."""
    e=((A-B)**2).sum(-1); e=gaussian_filter(e,2)+1e-4
    h,w=e.shape
    # keep the seam off the band's ends (so each side has room to feather)
    pen=np.zeros(h); m=max(6,h//10); pen[:m]=np.linspace(1,0,m)*e.mean()*8; pen[-m:]=np.linspace(0,1,m)*e.mean()*8
    e=e+pen[:,None]
    c=e.copy()
    for x in range(1,w):
        p=c[:,x-1]; best=np.minimum(p,np.minimum(np.r_[np.inf,p[:-1]],np.r_[p[1:],np.inf])); c[:,x]+=best
    y=np.zeros(w,int); y[-1]=c[:,-1].argmin()
    for x in range(w-2,-1,-1):
        lo=max(0,y[x+1]-1); hi=min(h,y[x+1]+2); y[x]=lo+c[lo:hi,x].argmin()
    mask=(np.arange(h)[:,None]<y[None,:]).astype(float)
    return gaussian_filter(mask,(2.5,2.5)), y, float(np.sqrt(e).mean())
# sections painted with finished bands of their neighbours pasted in (paint.prepare): which of their ends carried a band
DEP={'verdant1':{1:('top',),2:('top',),3:('top','bottom')},'verdant2':{1:('top',),2:('top',),3:('top','bottom')},'tide':{3:('top','bottom'),1:('top',),2:('top','bottom')},'verdant':{1:('top','bottom'),3:('top','bottom'),2:('top','bottom')},'frost':{1:('top','bottom'),3:(('top',448),'bottom'),2:('bottom',)},'ember':{1:('top',),2:('top',),3:('top','bottom')},'ember2':{1:('top',),2:('top',),3:('top','bottom')}}
def ease(sec, h, side, reach=140, sig=48):
    """The painter keeps a pasted band but may paint the new part a shade off it: the low-frequency step at the band's inner edge
    (blurred along the row, so no drawn edge is touched) is ramped out over `reach` rows of the new part."""
    from scipy.ndimage import gaussian_filter1d
    n=sec.shape[0]
    if side=='top': inner=sec[h:h+8].mean(0); band=sec[h-8:h].mean(0); rows=np.arange(h,min(n,h+reach)); wgt=1-(rows-h)/reach
    else: inner=sec[n-h-8:n-h].mean(0); band=sec[n-h:n-h+8].mean(0); rows=np.arange(max(0,n-h-reach),n-h); wgt=1-(n-h-1-rows)/reach
    step=gaussian_filter1d(band-inner,sig,axis=0,mode='nearest')
    sec[rows]=np.clip(sec[rows]+step[None]*(wgt**1.5)[:,None,None],0,1)
    if CONTRAST:
        # the painter may also paint the new part with weaker or stronger texture (fewer whitecaps): ramp the local contrast (detail around a
        # broad local mean, its strength measured on 40-row strips either side of the band's edge, blurred along the row) the same way
        from scipy.ndimage import gaussian_filter as _g
        lo=lambda a: _g(a,(6,6,0),mode='nearest')
        if side=='top': A=sec[h:h+40]; B=sec[max(0,h-40):h]
        else: A=sec[n-h-40:n-h]; B=sec[n-h:n-h+40]
        sd=lambda a: np.sqrt(((a-lo(a))**2).mean(0))+.004
        ratio=np.clip(gaussian_filter1d(sd(B)/sd(A),sig,axis=0,mode='nearest'),.6,2.2)
        sub=sec[rows]; m=lo(sub); g=1+(ratio[None]-1)*(wgt**1.5)[:,None,None]
        sec[rows]=np.clip(m+(sub-m)*g,0,1)
    return float(np.abs(step).mean())
CONTRAST=False
MARGIN=150
ORIG=set()
TONE=set()
def bands(A, B, mask, sigmas=(1.5,3,6,12,24,48)):
    """A where mask is 1, B where 0, joined band by band (an undecimated Laplacian stack): each band of detail is mixed by the mask blurred to
    that band's own scale, so pixel detail cuts on the seam and the broad tone eases across. Rows only (the mask is blurred down the tile)."""
    out=np.zeros_like(A); ga,gb=A,B; mk=gaussian_filter(mask,(1.0,1.0))
    for sg in sigmas:
        na=gaussian_filter(ga,(sg,sg,0),mode='nearest'); nb=gaussian_filter(gb,(sg,sg,0),mode='nearest')
        out+=(ga-na)*mk[...,None]+(gb-nb)*(1-mk[...,None])
        ga,gb=na,nb; mk=gaussian_filter(mask,(sg*1.6,sg*.8),mode='nearest')
    return np.clip(out+ga*mk[...,None]+gb*(1-mk[...,None]),0,1)
def build(w, out):
    c=paint.WORLDS[w]; d=f'{paint.HERE}/{w}'
    order=sorted(range(len(c['starts'])),key=lambda k:c['starts'][k])
    secs={k:np.asarray(Image.open(f'{d}/s{k}.png').convert('RGB').resize((W,SH),Image.LANCZOS)).astype(float)/255 for k in order}
    st=dict(zip(order,[c['starts'][k] for k in order]))
    if w in TONE:
        # TONE: a section painted a shade off its siblings (Desert v1's s2 more orange and grainier) -- each section's colours mapped onto
        # the pooled colours of all four, channel by channel (a histogram match: rank kept, every edge and texel where it was)
        pool=[np.sort(np.concatenate([secs[k][...,ch].ravel() for k in order])) for ch in range(3)]
        for k in order:
            for ch in range(3):
                src=secs[k][...,ch].ravel(); rk=np.argsort(np.argsort(src,kind='stable'),kind='stable')/(len(src)-1)
                secs[k][...,ch]=pool[ch][(rk*(len(pool[ch])-1)).astype(int)].reshape(secs[k].shape[:2])
        print('tone-matched',w)
    for i,k in enumerate(order):
        up=order[i-1]; dn=order[(i+1)%len(order)]
        htop=(st[up]+SH-st[k])%H; hbot=(st[k]+SH-st[dn])%H
        for side,h in (('top',htop),('bottom',hbot)):
            for spec in DEP.get(w,{}).get(k,()):
                sd,hh=(spec,h) if isinstance(spec,str) else spec     # (side, band height) where the band was pasted under an older cut of the sections
                if sd==side and 16<hh<SH-16: print('ease',k,side,hh,'mean step %.4f'%ease(secs[k],hh,side,reach=220))
    loop=np.zeros((H,W,3)); own=np.full(H,-1)
    # lay each section down, then resolve each overlap (section i with the next one down, cyclic)
    for k in order:
        rows=(c['starts'][k]+np.arange(SH))%H; loop[rows]=secs[k]
    rep=[]
    for i,k in enumerate(order):
        n=order[(i+1)%len(order)]
        y0=c['starts'][n]; y1=c['starts'][k]+SH                      # overlap rows [y0, y1) (y1 may exceed H: wraps)
        if n==order[0]: y0+=H
        h=y1-y0
        if h<=0: raise SystemExit(f'gap between sections {k} and {n}')
        A=secs[k][y0-c['starts'][k]:y0-c['starts'][k]+h]; B=secs[n][:h]
        m,y,err=seam(A,B)
        # ORIG: the painter's copy of a pasted band is a resampled (softer) copy, and its own painting starts on a line at the band's
        # inner edge: keep the ORIGINAL rows right up to that line (the seam on the band's last rows) instead of a seam through the copy
        if w in ORIG:
            later_top='top' in [sp if isinstance(sp,str) else sp[0] for sp in DEP.get(w,{}).get(n,())]
            later_bot='bottom' in [sp if isinstance(sp,str) else sp[0] for sp in DEP.get(w,{}).get(k,())]
            if later_top and not later_bot: y=np.full(W,h-3)
            elif later_bot and not later_top: y=np.full(W,3)
        # multi-band join: fine detail switches on the seam, broad tone (the painter's shade of water / canopy / ice) crosses over a wide band
        M=min(MARGIN, y0-c['starts'][k]-4, SH-h-4)
        Aext=np.concatenate([secs[k][y0-c['starts'][k]-M:y0-c['starts'][k]+h], secs[n][h:h+M]],0)
        Bext=np.concatenate([secs[k][y0-c['starts'][k]-M:y0-c['starts'][k]], secs[n][:h+M]],0)
        mext=np.concatenate([np.ones((M,W)),(np.arange(h)[:,None]<y[None,:]).astype(float),np.zeros((M,W))],0)
        loop[(y0-M+np.arange(h+2*M))%H]=bands(Aext,Bext,mext)
        rep.append((k,n,y0%H,h,round(err,4),int(y.min()),int(y.max())))
    Image.fromarray((loop*255).round().astype(np.uint8)).save(out)
    for r in rep: print('overlap %d->%d rows from %d (%d tall): rms diff %.4f, seam rows %d..%d'%r)
    return loop
if __name__=='__main__': build(sys.argv[1], sys.argv[2])
