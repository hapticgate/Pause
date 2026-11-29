"""Desert v4 redo 'The Night Crossing': v1's erg + v3's rock shelves (the approved paints, same texel grid), night-graded like the props."""
import numpy as np, sys
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates, distance_transform_edt
D='/Users/sina/Developer/Pause-worktrees/backdrop-redos/Pause/Assets/Art/Backgrounds/Resources/Worlds/Desert/Backdrop3/'
O='/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/pl/backdrop_redos/work/desert/'
W,H=896,4096; CELL=14
rng=np.random.default_rng(404)
def tnoise(shape,kmin,kmax,beta):
    h,w=shape; ky=np.fft.fftfreq(h)*h; kx=np.fft.fftfreq(w)*w
    K=np.hypot(ky[:,None]*(w/h),kx[None,:])
    amp=np.where((K>=kmin)&(K<=kmax),1/np.maximum(K,1e-6)**beta,0)
    z=np.real(np.fft.ifft2(amp*(rng.standard_normal((h,w))+1j*rng.standard_normal((h,w)))))
    return (z-z.mean())/(z.std()+1e-9)
def load(v): return np.asarray(Image.open(f'{D}v{v}/mid.png').convert('RGB')).astype(float)/255
def grid(v,f): return np.array([list(l) for l in open(f'{D}v{v}/{f}.txt').read().split('\n') if l])
dune,rock=load(1),load(3)
M1,M3,C1,C3=grid(1,'mask'),grid(3,'mask'),grid(1,'ctx'),grid(3,'ctx')
yy,xx=np.mgrid[0:H,0:W].astype(float)
def shelf(cx,cy,a,b,ang=-0.52):
    dx=(xx-cx+W/2)%W-W/2; dy=(yy-cy+H/2)%H-H/2
    u=dx*np.cos(ang)+dy*np.sin(ang); v=-dx*np.sin(ang)+dy*np.cos(ang)
    return 1-np.sqrt((u/a)**2+(v/b)**2)          # >0 inside
f=np.maximum(shelf(190,810,520,330),shelf(400,2260,640,400))
f=f+.22*tnoise((H,W),2,10,1.2)+.10*tnoise((H,W),10,40,1.0)   # sand tongues
m=np.clip(f/.16+.5,0,1); m=gaussian_filter(m,6,mode='wrap'); m=m*m*(3-2*m)
# keep every painted feature whole on its own side: v1's (C) where dunes rule, v3's where rock rules
def cpx(M):
    k=np.kron((M=='C').astype(float),np.ones((CELL,CELL)))
    return np.pad(k,((0,H-k.shape[0]),(0,0)),mode='edge')[:H,:W]
c1,c3=cpx(M1),cpx(M3)
side=gaussian_filter(m,30,mode='wrap')>.5
grow=lambda c:np.clip(gaussian_filter(c,10,mode='wrap')*3,0,1)
m=np.where(side,np.maximum(m,grow(c3*side)),np.minimum(m,1-grow(c1*~side)))
m=np.where(side,m*(1-grow(c1*side)*0)+0,m)   # v1 features inside rock: dropped (rock wins)
m=gaussian_filter(m,2,mode='wrap')
# match the rock paint's tone to the dunes on open ground (per channel mean / contrast), so the join is geology, not a colour step
op1=(c1<.5); op3=(c3<.5)
for c in range(3):
    a,b=rock[...,c][op3],dune[...,c][op1]
    rock[...,c]=np.clip((rock[...,c]-a.mean())*(.5+.5*b.std()/a.std())+b.mean()*.5+a.mean()*.5,0,1)
day=dune*(1-m[...,None])+rock*m[...,None]
# the caravan track: well to well, round the tile
pts=np.array([(250,760),(330,1150),(480,1500),(520,1880),(430,2180),(300,2460),(240,2900),(380,3300),(520,3650),(430,4000),(250,760+H)],float)
t=np.linspace(0,1,len(pts)); ts=np.linspace(0,1,6000)
from scipy.interpolate import CubicSpline
cs=CubicSpline(t,pts,bc_type='natural'); P=cs(ts)
tr=np.ones((H,W),bool)
tr[(P[:,1].astype(int))%H,np.clip(P[:,0].astype(int),0,W-1)]=False
dist=distance_transform_edt(np.pad(tr,((64,64),(0,0)),mode='wrap'))[64:-64]
dist=dist+1.2*gaussian_filter(rng.standard_normal((H,W)),3,mode='wrap')*4
bed=np.exp(-(dist/3.2)**2); ruts=np.exp(-((dist-4.5)/1.1)**2)
worn=np.clip(.55+.45*tnoise((H,W),6,40,1.0),0,1)*(1-.6*np.clip(c1+c3,0,1))
day=day*(1+.07*bed[...,None]*worn[...,None])*(1-.16*ruts[...,None]*worn[...,None])
Image.fromarray((np.clip(day,0,1)*255).astype(np.uint8)).save(O+'day.png')
# night: the props' grade (build_r1.py night(): 65% to grey, moon tint), with the relief kept (local contrast up) so it is not flat
day=day*(1-.10*m[...,None])*(1+.04*(1-m[...,None]))     # the shelves a touch darker than the sand: two masses
luma=(day@np.array([.3,.59,.11]))[...,None]
low=gaussian_filter(luma,(24,24,0),mode='wrap')
L=np.clip(luma+(luma-low)*.8,0,1)                       # relief kept: moonlit crests, deep lee shadows
# split tone by light: deep blue shadows -> blue-grey sand -> pale warm-silver crests (hue ~215, never purple: g between r and b)
x=np.clip((L-.25)/.42,0,1)
SH=np.array([.045,.085,.17]); MD=np.array([.185,.25,.36]); HI=np.array([.56,.58,.56])
n=np.where(x<.5,SH+(MD-SH)*(x/.5),MD+(HI-MD)*((x-.5)/.5))
# the paint's own colour kept as a trace (warm stone, green palms), under the moon tint
chroma=day-luma
n=n+chroma*np.array([.55,.6,.7])*.9
b=day[...,2]-day[...,0]
water=np.clip((b-.06)/.1,0,1)*m
n=n*(1-water[...,None])+np.clip(day*np.array([.50,.82,1.0])*1.1+.03,0,1)*water[...,None]
# lamps: the relay post's two outposts and one lantern at each well (small warm core, soft pool)
def lamp(x,y,r=11,k=.5):
    d2=((xx-x)**2+(yy-y)**2)
    return k*np.exp(-d2/(2*r*r))[...,None]*np.array([1.0,.62,.25])+ .9*np.exp(-d2/(2*1.3**2))[...,None]*np.array([1,.8,.45])
LAMPS=[l.split() for l in open(O+'lamps.txt')] if __import__('os').path.exists(O+'lamps.txt') else []
for x,y in LAMPS: n=n+lamp(float(x),float(y))*np.clip(L*2.2,.35,1)
# flight lane: the middle 40% a little darker and calmer
lane=np.exp(-((xx-W/2)/(W*.2))**4)
n=n*(1-.10*lane[...,None])
n=np.clip(n,0,1)
out=(n*255+rng.uniform(-.5,.5,n.shape)).round().clip(0,255).astype(np.uint8)
Image.fromarray(np.dstack([out,np.full((H,W),255,np.uint8)]),'RGBA').save(O+'mid.png',optimize=True)
# class grid / context: per cell from the side that rules it
mc=m.reshape(H//CELL+1 if H%CELL else H//CELL,-1) if False else None
R,Cn=M1.shape
cell=np.array([[m[min(H-1,r*CELL+7),min(W-1,c*CELL+7)]>.5 for c in range(Cn)] for r in range(R)])
print(M1.shape,M3.shape,C1.shape,C3.shape)
Mo=np.where(cell,M3,np.where(M1=='T','W',M1))
def strip(ch):   # drop the shore flag (v4 is no shore layout)
    return format(int(ch,16)&~4,'x')
Co=np.where(cell,np.vectorize(strip)(C3),C1)
# a rock cell that lost its v1 feature / a dune cell: the ctx digit and class agree (C <-> 0)
Co=np.where(Mo=='C','0',Co)
bad=(Mo!='C')&(Co=='0'); Co=np.where(bad,'9',Co)
open(O+'mask.txt','w').write('\n'.join(''.join(r) for r in Mo)+'\n')
open(O+'ctx.txt','w').write('\n'.join(''.join(r) for r in Co)+'\n')
l=n@[.2126,.7152,.0722]; print('lum',l.mean().round(3),'p90',np.percentile(l,90).round(3),'std',l.std().round(3),'mean',n.reshape(-1,3).mean(0).round(3),'rock share',m.mean().round(2))
wrap=np.abs(n[0]-n[-1]).mean(); step=np.abs(np.diff(n,axis=0)).mean((1,2)); print('wrap',wrap.round(4),'median step',np.median(step).round(4),'max step',step.max().round(4))
import collections; print(collections.Counter(Mo.ravel()),collections.Counter(Co.ravel()))
