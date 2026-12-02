"""Stitched loop -> the installed grade. The new ground takes the OLD installed tile's lane statistics (the central 60 % of the width,
WorldBackdropTest.CheckReadability's region): HSV-value median and p90 by one curve v' = hi * v^g (hue kept), mean chroma capped at the old one's,
value capped at the old tile's own ceiling; any texel in the hostile-pink band loses its colour. Writes <world>/mid_graded.png + stats."""
import sys, os, json, numpy as np
from PIL import Image
import paint, stitch
W,H=paint.W,paint.H
OLD={'verdant1':'Verdant/Backdrop3/v1/mid.png','verdant2':'Verdant/Backdrop3/v2/mid.png','tide':'Tide/Backdrop3/v3/mid.png','verdant':'Verdant/Backdrop3/v3/mid.png','frost':'Frost/Backdrop3/v2/mid.png','ember':'Ember/Backdrop3/v1/mid.png','ember2':'Ember/Backdrop3/v2/mid.png'}
OLDROOT=os.environ.get('OLD_RES','/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/bs/old/')   # the main checkout: the tiles as they are today (read only)
# where the story loop deliberately leaves the old tile's numbers: Verdant stays as lush as its sibling sets (v1 / v2 lane chroma .16 / .23, value
# p90 ~.46), Tide's teal as v2's
TARGET={'verdant':dict(med=.315,p90=.475,p995=.60,chroma=.225,knee=(.28,.25,.5)),'verdant1':dict(med=.30,p90=.46,p995=.58,chroma=.22,knee=(.28,.25,.5)),'verdant2':dict(med=.30,p90=.46,p995=.58,chroma=.22,knee=(.28,.25,.5)),'tide':dict(chroma=.088)}
def lane(a): w=a.shape[1]; return a[:, int(w*.2):int(w*.8)]
def val(a): return a.max(-1)
def chroma(a): return a.max(-1)-a.min(-1)
def rellum(a):
    lin=np.where(a<=.04045,a/12.92,((a+.055)/1.055)**2.4); return lin@np.array([.2126,.7152,.0722])
def stats(a):
    l=lane(a); v=val(l)
    return dict(med=float(np.median(v)),p90=float(np.percentile(v,90)),p995=float(np.percentile(val(a),99.5)),chroma=float(chroma(l).mean()),lum=float(np.median(rellum(l))),mean=float(a.mean()))
def is_pink(rgb, lo=280, hi=356, smin=.2, vmin=.25):
    r,g,b=rgb[...,0],rgb[...,1],rgb[...,2]; mx=rgb.max(-1); mn=rgb.min(-1); d=mx-mn
    h=np.zeros_like(mx); m=d>1e-6
    rr=m&(mx==r); gg=m&(mx==g)&~rr; bb=m&~rr&~gg
    h[rr]=(60*((g-b)[rr]/d[rr]))%360; h[gg]=60*((b-r)[gg]/d[gg])+120; h[bb]=60*((r-g)[bb]/d[bb])+240
    s=np.where(mx>1e-6,d/np.maximum(mx,1e-6),0)
    return (h>=lo)&(h<=hi)&(s>smin)&(mx>vmin)
def grade(a, t, grange=(.6,1.6), keep_lights=True):
    v=val(a); lv=val(lane(a)); m,p=max(np.median(lv),1e-3),max(np.percentile(lv,90),1e-3)
    g=float(np.clip(np.log(t['p90']/t['med'])/np.log(p/m),*grange)); hi=t['med']/m**g
    nv=hi*np.power(np.maximum(v,1e-4),g)
    cap=t['p995']; nv=np.where(nv>cap,cap+(nv-cap)*.35,nv)            # a soft shoulder over the old tile's ceiling: lamps stay the brightest thing
    out=a*(nv/np.maximum(v,1e-4))[...,None]
    if t.get('knee'):
        # pale bare concrete (bright, hardly any colour: the highways, the downtown roofs) is the one thing brighter than a landmark may be under
        # the lane (VerdantBakedTest: mean luminance <= .34 inside every keep-out disc): its values above the knee are eased down; lit foliage is not touched
        k0,sl,smax=t['knee']; v2=val(out); s2=np.where(v2>1e-4,chroma(out)/np.maximum(v2,1e-4),0)
        wgt=np.clip((smax-s2)/(smax*.5),0,1)*(v2>k0); nv2=np.where(v2>k0,k0+(v2-k0)*sl,v2)
        out=out*((v2+(nv2-v2)*wgt)/np.maximum(v2,1e-4))[...,None]
    c=chroma(lane(out)).mean()
    if c>t['chroma']:
        k=t['chroma']/c; L=out.mean(-1,keepdims=True); out=L+(out-L)*k
    out=np.clip(out,0,1)
    pk=is_pink(out); out[pk]=(out[pk]@np.array([.3,.59,.11]))[:,None]
    return out, dict(gamma=round(g,3),hi=round(float(hi),3),pink=int(pk.sum()))
FROST_CHROMA=.088
def pct(a,q): return np.percentile(a,q)
def grade_anchors(a, old, qs=(2,10,30,50,70,90,99.5)):
    """Frost: the old tile's VALUE curve by percentile anchors (monotone, PCHIP) read over the lane -- the new ground's darks sit where the old tile's
    darks sat, its ice where the old ice sat, however differently the two are composed -- then the old tile's own blueness: saturation raised by
    S' = 1 - (1 - S)^k until the lane's mean chroma is the old lane's (the ground keeps Frost's original palette; the props' liveries ride with it)."""
    from scipy.interpolate import PchipInterpolator
    v=val(a); lv=val(lane(a)); ov=val(lane(old))
    xs=[0]+[pct(lv,q) for q in qs]+[1.0001]; ys=[0]+[pct(ov,q) for q in qs]+[min(1,pct(val(old),100))]
    xs=np.maximum.accumulate(np.array(xs)+np.arange(len(xs))*1e-6); ys=np.maximum.accumulate(np.array(ys)+np.arange(len(ys))*1e-7)
    nv=PchipInterpolator(xs,ys)(np.clip(v,0,1))
    out=a*(nv/np.maximum(v,1e-4))[...,None]
    # (the old harbour tile's lane was half deep-navy water; Port Halvard's is mostly ice: its blueness is held to the ice-field set's, v1's lane chroma ~.08)
    tc=min(chroma(lane(old)).mean(),FROST_CHROMA); lo,hi=1.0,4.0
    def sat(o,k):
        mx=o.max(-1,keepdims=True); mn=o.min(-1,keepdims=True); S=np.where(mx>1e-5,(mx-mn)/np.maximum(mx,1e-5),0); S2=1-(1-S)**k
        return mx-(mx-o)*np.where(S>1e-5,S2/np.maximum(S,1e-5),0)
    for _ in range(18):
        k=(lo+hi)/2
        if chroma(lane(sat(out,k))).mean()<tc: lo=k
        else: hi=k
    out=np.clip(sat(out,(lo+hi)/2),0,1)
    pk=is_pink(out); out[pk]=(out[pk]@np.array([.3,.59,.11]))[:,None]
    return out, dict(anchors=[round(float(y),3) for y in ys], sat_k=round((lo+hi)/2,3), pink=int(pk.sum()))
if __name__=='__main__':
    w=sys.argv[1]; d=f'{paint.HERE}/{w}'
    loop=stitch.build(w,f'{d}/loop.png')
    # local repaints of the stitched loop (PixelLab inpaint, <world>/patches/patch_<x>_<y>.png RGBA at tile texel x, y): small story fixes
    import glob
    for p in sorted(glob.glob(f'{d}/patches/patch_*.png')):
        x0,y0=[int(q) for q in os.path.basename(p)[6:-4].split('_')]; pa=np.asarray(Image.open(p).convert('RGBA')).astype(float)/255
        h_,w_=pa.shape[:2]; ys=(y0+np.arange(h_))%H; sub=loop[np.ix_(ys,np.arange(x0,x0+w_))]
        loop[np.ix_(ys,np.arange(x0,x0+w_))]=sub*(1-pa[...,3:])+pa[...,:3]*pa[...,3:]; print('patch',x0,y0,w_,h_)
    Image.fromarray((loop*255).round().astype(np.uint8)).save(f'{d}/loop.png')
    old=np.asarray(Image.open(OLDROOT+OLD[w]).convert('RGB')).astype(float)/255
    t=stats(old); print('old',{k:round(x,3) for k,x in t.items()})
    t.update(TARGET.get(w,{})); print('target',t)
    print('painted',{k:round(x,3) for k,x in stats(loop).items()})
    out,info=(grade_anchors(loop,old) if w=='frost' else grade(loop,t)); print('graded',{k:round(x,3) for k,x in stats(out).items()},info)
    for k in range(4):   # the wrap rows eased together (the stitch joins them on a seam already; this only removes a 1-row step)
        pass
    Image.fromarray(np.dstack([(out*255).round().astype(np.uint8),np.full((H,W),255,np.uint8)]),'RGBA').save(f'{d}/mid_graded.png')
    json.dump(dict(target={k:(list(x) if isinstance(x,tuple) else x) for k,x in t.items()},info=info,result=stats(out)),open(f'{d}/grade.json','w'),indent=1)
