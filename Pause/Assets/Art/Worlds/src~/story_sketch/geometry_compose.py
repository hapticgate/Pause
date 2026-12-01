"""Join a geometry repaint (Codex output of a 896 x 1344 crop of the loop) back into the loop: only inside the edit mask
(the changed plan features, old and new, dilated; protected things cut out), colour-matched on the untouched part, feathered."""
import sys, os, json, numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation, gaussian_filter, binary_fill_holes, binary_closing
G=os.environ['GEO']          # work dir: v<N>_plan_new.png, jobs/art896_<J>.png, jobs/out_<J>.png (Codex), outputs comp_/alpha_
W=os.path.dirname(os.path.abspath(__file__))+'/../../Verdant'   # the story folders (the OLD plan.png, before the redraw)
def disk(r):
    y,x=np.mgrid[-r:r+1,-r:r+1]; return x*x+y*y<=r*r
def isin(a,cols,tol=3): return np.any([np.abs(a-np.array(c)).max(-1)<=tol for c in cols],0)
JOBS={
 'A':dict(v=2,y0=2380,feat=[(118,128,70),(34,86,78),(44,110,96),(96,150,80),(236,228,200),(120,150,110),(64,126,108)],
          boxes=[(0,0,430,940),(520,140,896,800),(520,780,896,1240)],
          protect=[(190,176,130),(150,136,100),(40,30,20),(30,132,130),(20,104,108),(70,150,132),(16,60,48),(126,92,60),(150,120,84)],
          discs=[(800,2615,52),(548,3140,34),(482,2712,30)]),
 'B':dict(v=2,y0=3800,feat=[(118,128,70),(34,86,78)],boxes=[(0,296,240,620),(660,690,896,1060)],
          protect=[(160,160,148),(118,120,112),(30,132,130),(20,104,108),(16,60,48)],discs=[(252,440,40)]),
 'C':dict(v=1,y0=560,feat=[(150,156,80),(118,112,64)],boxes=[(220,280,700,800)],
          protect=[(170,160,128),(60,140,130),(150,140,112),(124,116,96),(40,128,120)],discs=[]),
}
def mask(j):
    c=JOBS[j]; rows=(c['y0']+np.arange(1344))%4096
    old=np.asarray(Image.open(f"{W}/backdrop_story_v{c['v']}~/plan.png").convert('RGB')).astype(int)[rows]
    new=np.asarray(Image.open(f"{G}/v{c['v']}_plan_new.png").convert('RGB')).astype(int)[rows]
    f=isin(old,c['feat'])|isin(new,c['feat'])
    box=np.zeros(f.shape,bool)
    for x0,y0,x1,y1 in c['boxes']: box[y0:y1,x0:x1]=True
    m=binary_fill_holes(binary_closing(binary_dilation(f&box,disk(14)),disk(6)))&box
    p=binary_dilation(isin(old,c['protect'])|isin(new,c['protect']),disk(8))
    yy,xx=np.mgrid[0:1344,0:896]
    for x,y,r in c['discs']:
        dy=(y-c['y0'])%4096; p|=(xx-x)**2+(yy-dy)**2<=r*r
    m&=~p
    if j=='C':
        edge_ok=np.zeros_like(m)
        for y in range(1344):
            r=new[y]; e=np.flatnonzero(isin(r[None],[(150,140,112),(124,116,96)])[0]&(np.arange(896)>500))
            edge_ok[y,:(e.min()-6 if len(e) else 896)]=True
        m&=edge_ok
    return m
def compose(j):
    c=JOBS[j]; A=np.asarray(Image.open(f'{G}/jobs/art896_{j}.png').convert('RGB')).astype(float)
    O=np.asarray(Image.open(f'{G}/jobs/out_{j}.png').convert('RGB').resize((896,1344),Image.LANCZOS)).astype(float)
    m=mask(j); keep=~binary_dilation(m,disk(30))
    # per-channel affine colour match on the untouched part
    for ch in range(3):
        x=O[...,ch][keep]; y=A[...,ch][keep]; a,b=np.polyfit(x,y,1); O[...,ch]=O[...,ch]*a+b
    print(j,'outside diff after match %.2f'%np.abs(O-A)[keep].mean(), 'edit share %.3f'%m.mean())
    al=gaussian_filter(m.astype(float),5); al=np.clip(al*1.4,0,1)*binary_dilation(m,disk(10))
    C=A*(1-al[...,None])+O*al[...,None]
    Image.fromarray(np.clip(C,0,255).round().astype(np.uint8)).save(f'{G}/jobs/comp_{j}.png')
    Image.fromarray((al*255).astype(np.uint8)).save(f'{G}/jobs/alpha_{j}.png')
if __name__=='__main__':
    for j in sys.argv[1:]:
        if j.startswith('mask'):
            jj=j[4:]; Image.fromarray((mask(jj)*255).astype(np.uint8)).save(f'{G}/jobs/mask_{jj}.png'); print(jj,'mask share %.3f'%mask(jj).mean())
        else: compose(j)
