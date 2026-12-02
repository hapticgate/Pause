"""Ember v2 "Anvil": finish.py's graded loop (the old v2 tile's lane median / p90 / chroma) -> the installed tile, held under Ember's SHOT
LINE (EmberBackdropTest.ShotLine: the 99th percentile of the 32 px patches' mean linear luminance <= EmberTuning.ShotLine .24): the lava's
brightest pixels are eased down in linear light above a knee (hue kept) until the patches' p99 is under TARGET. The ground off the lava is
not touched. python3 ember_grade.py <mid_graded.png> <out mid.png>"""
import sys, numpy as np
from PIL import Image
TARGET=.225; P=32
def lin(a): return np.where(a<=.04045,a/12.92,((a+.055)/1.055)**2.4)
def srgb(l): return np.where(l<=.0031308,l*12.92,1.055*np.power(np.maximum(l,0),1/2.4)-.055)
def lum(a): return lin(a)@np.array([.2126,.7152,.0722])
def p99(a):
    L=lum(a); H,W=L.shape; return float(np.percentile(L[:H//P*P,:W//P*P].reshape(H//P,P,W//P,P).mean((1,3)),99))
# the four rows where a section's painted part meets the band it was given of its finished neighbour (paint.py starts + band heights):
# the painter kept the band but painted the new part a shade off it, so a faint straight line shows along the row. HEAL eases that step
# out over REACH rows each side at a finer scale across the row than stitch.ease's (sigma 6 texels, not 48); nothing is moved.
EDGES=(1644,2744,3784,300)
REACH=70
def heal(a):
    from scipy.ndimage import gaussian_filter1d
    a=a.copy(); H=a.shape[0]
    for e in EDGES:
        up=a[(e-8+np.arange(8))%H].mean(0); dn=a[(e+np.arange(8))%H].mean(0)
        d=gaussian_filter1d(dn-up,6,axis=0,mode='wrap')
        for k in range(REACH):
            w=(1-k/REACH)**1.5*.5
            a[(e+k)%H]-=d*w; a[(e-1-k)%H]+=d*w
    return np.clip(a,0,1)
def unblue(a):
    """the story's palette has no blue: the spring pools (painted pale blue) and any other blue-dominant texel go milky warm grey at their value"""
    mx=a.max(-1); mn=a.min(-1); b=(a[...,2]>a[...,0])&(a[...,1]>a[...,0])&((mx-mn)>.03)      # cyan to blue (teal pools included)
    g=a[b].mean(-1,keepdims=True); a=a.copy(); a[b]=np.clip(g*np.array([1.04,1.0,.94]),0,1); return a, int(b.sum())
# (v2 has no hot springs: SPRINGS is unused here, kept for the shared shape of the script)
# the Steam Terraces (v1's springs disc): blended into their ground like every Ember layout's hot springs (EmberBakedTest: disc mean value
# <= 1.2 x its ring, mean saturation <= ring + .16) -- the pale ochre steps toned down to a dim ochre a step over the basalt, feathered out
SPRINGS=(292,745,95)
def springs(a, ratio=1.12, satadd=.12):
    H,W=a.shape[:2]; x0,y0,r=SPRINGS; R=r/1.25
    yy,xx=np.mgrid[0:H,0:W]; d=np.sqrt((xx-x0)**2+(yy-y0)**2)
    def stats(o):
        mx=o.max(-1); mn=o.min(-1); sat=(mx-mn)/np.maximum(mx,1e-3); disc=d<R; ring=(d>1.15*R)&(d<1.6*R)
        return mx[disc].mean()/mx[ring].mean(), sat[disc].mean(), sat[ring].mean()
    wgt=np.clip((1.12*R-d)/(.3*R),0,1)[...,None]
    out=a
    for _ in range(30):
        v,sd,sr=stats(out)
        if v<=ratio and sd<=sr+satadd: break
        kv=min(1,ratio/v)**.6; L=out.mean(-1,keepdims=True); ks=.9 if sd>sr+satadd else 1
        t=(L+(out-L)*ks)*kv; out=out*(1-wgt)+t*wgt
    return np.clip(out,0,1), stats(out)
def knee(a,k0,s):
    l=lin(a); Y=l@np.array([.2126,.7152,.0722]); Y2=np.where(Y>k0,k0+(Y-k0)*s,Y)
    return np.clip(srgb(l*(Y2/np.maximum(Y,1e-6))[...,None]),0,1)
if __name__=='__main__':
    a=np.asarray(Image.open(sys.argv[1]).convert('RGB')).astype(float)/255
    a=heal(a); a,nb=unblue(a); print('blue texels made warm grey',nb)
    print('graded: shot-line p99 %.3f'%p99(a))
    out=a; s=1.0
    if p99(a)>TARGET:
        lo,hi=0.0,1.0
        for _ in range(20):
            s=(lo+hi)/2; o=knee(a,.12,s)
            if p99(o)>TARGET: hi=s
            else: lo=s
        s=lo; out=knee(a,.12,s)
    v=out.max(-1); lane=out[:,180:716]
    print('knee slope %.3f: shot-line p99 %.3f, value p90 %.3f, lane median %.3f, lane chroma %.3f, lane lum median %.3f'%(
        s,p99(out),np.percentile(v,90),np.median(lane.max(-1)),(lane.max(-1)-lane.min(-1)).mean(),np.median(lum(lane))))
    Image.fromarray((out*255).round().astype(np.uint8)).save(sys.argv[2],optimize=True)
