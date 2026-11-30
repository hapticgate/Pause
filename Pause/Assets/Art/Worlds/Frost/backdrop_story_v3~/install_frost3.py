"""Install Frost v3 "Jernberg" into Backdrop3/v3/ (as story_sketch/install.py's frost() does for v2):
    python3 install_frost3.py <finished loop.png>
mid.png = the 896 x 4096 loop (opaque RGBA); far / sky = the same ground at half size (448 x 2048), a step dimmer each (as v2's);
mask.txt from data.py on the finished loop; flow.png blank (the floe strip drifts over the whole ground: nothing drifts over a mine town)."""
import os, sys, subprocess, numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
D=os.path.normpath(HERE+'/../../../Backgrounds/Resources/Worlds/Frost/Backdrop3/v3')+'/'
W,H=896,4096
# The one hand-placed pixel fix: the generator hut on the Ore Line by the power station (the diesel the caretaker keeps running) was painted
# without an exhaust stack, so its live exhaust (alive.py) would rise off a bare roof. A 2 x 7 texel stack is set on its roof, in the
# finished palette's own colours (a lit snow rim, rusty iron, a dark mouth), and the exhaust rises from its mouth.
STACK=dict(x=672,top=682,bottom=689)
def stack(rgb):
    rgb=rgb.copy(); x,t,b=STACK['x'],STACK['top'],STACK['bottom']
    rgb[t,x:x+2]=(3,4,6)                                   # the mouth
    rgb[t+1,x:x+2]=(47,55,66)                              # the snow-lit rim
    rgb[t+2:b,x]=(24,25,30); rgb[t+2:b,x+1]=(37,33,33)     # the pipe: shade left, rusty iron right
    rgb[b,x:x+2]=(13,11,12)                                # where it meets the roof
    return rgb
# SAME PLANET (the user, 2026-11-30: "backdrops from the same worlds look like they are from the same planet"): Jernberg is graded onto Port
# Halvard (Frost v2), the world's first loop. Its snow, ice and mid tones already sit on Port Halvard's (per-luminance colour within ~.01), but its
# darks did not: 11% of the texels were near-neutral black (lum < .02; Port Halvard 0.3%), where Port Halvard's darkest ground (the sea, rock
# shadow, open leads) bottoms out at lum ~.04 - .06 in a navy (b - lum ~ +.045). Every colour of the finished palette is moved (a colour map,
# so the palette stays 64 colours): its luminance quantile-matched to Port Halvard's below lum .12 (eased to none by .18), and its tint at that
# luminance set to Port Halvard's (its own departure from its bin's mean kept: rust, lamplight, the beacon).
PH=os.path.normpath(HERE+'/../../../Backgrounds/Resources/Worlds/Frost/Backdrop3/v2/mid.png')
LW=np.array([.2126,.7152,.0722])
def planet(rgb, ref=PH, cut=.12, ease=.18, strength=.85):
    a=rgb.reshape(-1,3).astype(float)/255; r=np.asarray(Image.open(ref).convert('RGB')).reshape(-1,3).astype(float)/255
    la,lr=a@LW,r@LW
    qs=np.linspace(0,1,513); qa,qr=np.quantile(la,qs),np.quantile(lr,qs)
    def tint(x,l):                                             # mean tint (rgb - lum) by luminance, smoothed
        e=np.linspace(0,.3,31); b=np.clip(np.digitize(l,e)-1,0,29); t=np.zeros((30,3))
        for k in range(30):
            m=b==k; t[k]=(x[m]-l[m,None]).mean(0) if m.sum()>300 else np.nan
        c=(e[:-1]+e[1:])/2; ok=~np.isnan(t[:,0])
        return lambda v: np.stack([np.interp(v,c[ok],t[ok,j]) for j in range(3)],-1)
    ta,tr=tint(a,la),tint(r,lr)
    u,inv=np.unique(rgb.reshape(-1,3),axis=0,return_inverse=True); c=u.astype(float)/255; l=c@LW
    w=strength*np.clip((ease-l)/(ease-cut),0,1)                # 1 below cut, eased to 0 at ease
    l2=l+(np.interp(np.interp(l,qa,qs),qs,qr)-l)*w
    resid=c-l[:,None]-ta(l)
    t2=ta(l)+(tr(l2)-ta(l))*w[:,None]
    c2=np.clip(l2[:,None]+t2+resid,0,1)
    return (c2*255).round().astype(np.uint8)[inv.ravel()].reshape(rgb.shape)
def half(rgb,dst,pad=64,feather=4):
    """the half-size copy, resized across the wrap (padded with the loop's own other end) and its join feathered over a few rows: at half
    size the loop's top and bottom rows differ more than the full tile's (WorldBackdropTest's seam limit, .02)"""
    t=np.concatenate([rgb[-pad:],rgb,rgb[:pad]],0)
    h=np.asarray(Image.fromarray(t).resize((448,t.shape[0]//2),Image.LANCZOS)).astype(float)[pad//2:pad//2+2048]
    top,bot=h[:feather].copy(),h[-feather:][::-1].copy()
    for i in range(feather):
        w=(feather-i)/(2*feather+1); m=(top[i]+bot[i])/2
        h[i]=top[i]+(m-top[i])*w*2; h[-1-i]=bot[i]+(m-bot[i])*w*2
    Image.fromarray(h.round().clip(0,255).astype(np.uint8)).convert('RGBA').save(dst,optimize=True)
if __name__=='__main__':
    im=Image.open(sys.argv[1]).convert('RGB'); assert im.size==(W,H)
    rgb=planet(stack(np.asarray(im)))
    Image.fromarray(np.dstack([rgb,np.full((H,W),255,np.uint8)]),'RGBA').save(D+'mid.png',optimize=True)
    half((rgb*.85).astype(np.uint8),D+'far.png'); half((rgb*.67).astype(np.uint8),D+'sky.png')
    fl=Image.open(D+'flow.png'); Image.new('RGBA',fl.size,(0,0,0,0)).save(D+'flow.png',optimize=True)
    subprocess.run([sys.executable,HERE+'/data.py',sys.argv[1],D+'mask.txt'],check=True)
    print('installed',D)
