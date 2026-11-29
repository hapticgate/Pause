"""Class map of a story loop (the plan rendered in class colours, sk/<world>.py with CLASSMAP) -> the installed placement data:
mask.txt (64 x 292 cells of 14 texels: W water, B built, O open plot, C everything else) and the keep-out discs (a greedy cover of
everything painted, by largest inscribed disc first). All from the plan's own geometry: nothing random."""
import sys, json, numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt as edt
W,H,CELL,ROWS,COLS=896,4096,14,292,64
C={k:tuple(v) for k,v in json.load(open(__file__.rsplit('/',1)[0]+'/classes.json')).items()}
def load(world, names):
    a=np.asarray(Image.open(f'{__file__.rsplit("/",1)[0]}/{world}_class.png').convert('RGB')).astype(int)
    lab=np.full((H,W),'built',dtype=object)
    for n in names:
        lab[(a==np.array(C[n])).all(-1)]=n
    return lab
def ell(cx,cy,rx,ry):
    yy,xx=np.mgrid[0:H,0:W]; dy=np.abs(yy-cy); dy=np.minimum(dy,H-dy)
    return ((xx-cx)/rx)**2+(dy/ry)**2<=1
def cells(fn):
    out=[]
    for r in range(ROWS):
        row=''
        for c in range(COLS):
            row+=fn(slice(r*CELL,min(H,(r+1)*CELL)),slice(c*CELL,(c+1)*CELL))
        out.append(row)
    return out
def cover(region, pad=7, rmin=16, stop=.002, kind=None):
    """discs {x,y,r} covering `region` (bool H x W, wraps in y). kind: optional fn(x,y)->name."""
    P=256; big=np.concatenate([region[-P:],region,region[:P]],0)
    D=edt(big)[P:P+H]
    unc=region.copy(); total=region.sum(); discs=[]
    yy,xx=np.mgrid[0:H,0:W]
    while unc.sum()>stop*total and len(discs)<900:
        Dm=np.where(unc,D,0); i=int(Dm.argmax()); y,x=divmod(i,W); r=max(float(D[y,x])+pad,rmin)
        y0,y1=int(y-r-1),int(y+r+2)
        ys=np.arange(y0,y1)%H; xs=np.arange(max(0,int(x-r-1)),min(W,int(x+r+2)))
        dy=np.arange(y0,y1)-y
        m=(dy[:,None]**2+(xs[None,:]-x)**2)<=r*r
        sub=unc[np.ix_(ys,xs)]; sub[m]=False; unc[np.ix_(ys,xs)]=sub
        discs.append(dict(x=float(x),y=float(y),r=round(r,1)))
    return discs
def overlay(world, art, lines, discs, out):
    im=Image.open(art).convert('RGB'); a=np.asarray(im).astype(float)
    tint={'W':(40,90,255),'O':(255,230,40),'B':(255,40,200),'C':None}
    for r,row in enumerate(lines):
        for c,ch in enumerate(row):
            t=tint[ch]
            if t is None: continue
            s=a[r*CELL:(r+1)*CELL,c*CELL:(c+1)*CELL]; a[r*CELL:(r+1)*CELL,c*CELL:(c+1)*CELL]=s*.6+np.array(t)*.4
    im=Image.fromarray(a.astype(np.uint8))
    from PIL import ImageDraw
    d=ImageDraw.Draw(im)
    for q in discs:
        for dy in (-H,0,H): d.ellipse((q['x']-q['r'],q['y']+dy-q['r'],q['x']+q['r'],q['y']+dy+q['r']),outline=(255,255,255))
    h=H//2; o=Image.new('RGB',(W*2+8,h)); o.paste(im.crop((0,0,W,h)),(0,0)); o.paste(im.crop((0,h,W,H)),(W+8,0)); o.save(out)
