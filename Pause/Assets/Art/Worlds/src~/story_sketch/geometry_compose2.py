"""Second geometry pass (2026-11-30): the leftovers -- Highland Edge's Tarn (D) and the cliff's half-disc ledges (E), Swamp Delta's west
head-marsh bank remnant (F) and the Lily Mere's east rim (G). Like geometry_compose.py: a Codex local repaint of a 896 x 1344 crop of the
stitched loop, joined back only inside an edit mask, colour-matched on the untouched part, feathered. Output is an RGBA PATCH (alpha = the
feathered mask, cut to the job's x span) so it composes with every other patch whatever their order."""
import sys, os, numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation, binary_erosion, gaussian_filter, binary_fill_holes, binary_closing
G=os.environ['GEO']; J=G+'/'+os.environ.get('JOBS','jobs2')
def disk(r):
    y,x=np.mgrid[-r:r+1,-r:r+1]; return x*x+y*y<=r*r
def isin(a,cols,tol=6): return np.any([np.abs(a-np.array(c)).max(-1)<=tol for c in cols],0)
def plan(path,y0): return np.asarray(Image.open(path).convert('RGB')).astype(int)[(y0+np.arange(1344))%4096]
def box(x0,y0,x1,y1):
    m=np.zeros((1344,896),bool); m[y0:y1,x0:x1]=True; return m
def mD():
    o=plan(G+'/v1_plan_geo1.png',2600); n=plan(G+'/v1_plan_new.png',2600)
    f=isin(o,[(196,160,60),(40,128,120),(20,60,50)],3)|isin(n,[(196,160,60),(40,128,120),(20,60,50)],3)
    b=box(70,300,440,750); m=binary_fill_holes(binary_closing(binary_dilation(f&b,disk(12)),disk(6)))&b
    p=binary_dilation(isin(o,[(112,84,56),(104,112,60),(150,136,104),(20,20,10)],3),disk(10)); return m&~p
def mE():
    n=plan(G+'/v1_plan_new.png',3700); river=binary_dilation(isin(n,[(40,128,120),(20,60,50)],3)&(np.arange(896)>640),disk(3))
    return box(590,200,705,1060)&~river
def mF(): return box(20,566,212,716)
def mG():
    n=plan(G+'/v2_plan_new.png',2240); xs=np.arange(896)[None,:]
    river=binary_dilation(isin(n,[(30,132,130),(20,104,108),(70,150,132)])&(xs>300),disk(4))
    mere=binary_erosion(isin(n,[(44,110,96),(96,150,80),(236,228,200)]),disk(14))
    pads=binary_dilation(isin(n,[(96,150,80),(236,228,200)]),disk(6))
    yy,xx=np.mgrid[0:1344,0:896]; creek=(xx-346)**2+(yy-525)**2<=18**2
    return box(150,370,385,880)&~river&~mere&~pads&~creek
def mH():
    n=plan(G+'/v2_plan_new.png',2240); xs=np.arange(896)[None,:]
    river=binary_dilation(isin(n,[(30,132,130),(20,104,108),(70,150,132)])&(xs>300),disk(4))
    pads=binary_dilation(isin(n,[(96,150,80),(236,228,200)]),disk(6))
    yy,xx=np.mgrid[0:1344,0:896]; creek=(xx-346)**2+(yy-525)**2<=16**2
    return box(150,370,362,535)&~river&~pads&~creek
def mI(): return box(20,560,215,722)
JOBS={'H':(2,2240,mH,(2,422)),'I':(2,3700,mI,(3,260)),'D':(1,2600,mD,(40,480)),'E':(1,3700,mE,(520,896)),'F':(2,3700,mF,(0,260)),'G':(2,2240,mG,(160,420))}
def compose(j):
    v,y0,mf,(xa,xb)=JOBS[j]
    A=np.asarray(Image.open(f'{J}/art896_{j}.png').convert('RGB')).astype(float)
    O=np.asarray(Image.open(f'{J}/out_{j}.png').convert('RGB').resize((896,1344),Image.LANCZOS)).astype(float)
    m=mf(); keep=~binary_dilation(m,disk(30))
    near=binary_dilation(m,disk(120))&keep                      # match colour on the ring of untouched art round the edit
    for ch in range(3):
        if j in ('H','I'): a,b=1.,float(A[...,ch][near].mean()-O[...,ch][near].mean())   # Codex redrew the whole crop: a slope fitted on different content flattens the repaint; match the mean only
        else: a,b=np.polyfit(O[...,ch][near],A[...,ch][near],1)
        O[...,ch]=O[...,ch]*a+b
    print(j,'ring diff after match %.2f'%np.abs(O-A)[near].mean(),'edit px',int(m.sum()))
    al=np.clip(gaussian_filter(m.astype(float),5)*1.4,0,1)*binary_dilation(m,disk(10))
    C=A*(1-al[...,None])+O*al[...,None]
    Image.fromarray(np.clip(C,0,255).round().astype(np.uint8)).save(f'{J}/comp_{j}.png')
    rgba=np.dstack([np.clip(O,0,255).round(),al*255]).astype(np.uint8)[:,xa:xb]
    Image.fromarray(rgba,'RGBA').save(f'{J}/patch_{xa}_{y0}.png'); print(' patch',f'patch_{xa}_{y0}.png')
    ys=np.flatnonzero(m.any(1)); print(' edit rows (crop)',ys.min(),ys.max())
if __name__=='__main__':
    for j in sys.argv[1:]:
        if j.startswith('mask'):
            jj=j[4:]; m=JOBS[jj][2](); A=np.asarray(Image.open(f'{J}/art896_{jj}.png').convert('RGB')).copy(); A[m]=(A[m]*.5+np.array([255,0,255])*.5).astype(np.uint8)
            Image.fromarray(A).save(f'{J}/maskview_{jj}.png'); print(jj,int(m.sum()))
        else: compose(j)
