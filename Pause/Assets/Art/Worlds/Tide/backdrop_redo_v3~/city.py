"""Tide v3 redo 'The Drowned Harbour City': Tide's own sea (the approved r1 quilt of v1's paint, option B: open water), the city's
drowned plan painted into it (the swell / foam texture carried through, as the approved shoals are), the buildings baked on their blocks."""
import numpy as np, os, json, sys, glob
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt, binary_dilation
SP='/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/pl/'
O=SP+'backdrop_redos/work/tide/'
W,H=896,4096; CELL=14; S=1080*.98/896
rng=np.random.default_rng(303)
def tnoise(shape,kmin,kmax,beta):
    h,w=shape; ky=np.fft.fftfreq(h)*h; kx=np.fft.fftfreq(w)*w
    K=np.hypot(ky[:,None]*(w/h),kx[None,:])
    amp=np.where((K>=kmin)&(K<=kmax),1/np.maximum(K,1e-6)**beta,0)
    z=np.real(np.fft.ifft2(amp*(rng.standard_normal((h,w))+1j*rng.standard_normal((h,w)))))
    return (z-z.mean())/(z.std()+1e-9)
def smooth(x,a,b): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def hsv2rgb(h,s,v):
    h=h%360/60; c=v*s; x=c*(1-np.abs(h%2-1)); z=np.zeros_like(h); seg=np.floor(h).astype(int)%6
    r=np.choose(seg,[c,x,z,z,x,c]); g=np.choose(seg,[x,c,c,x,z,z]); b=np.choose(seg,[z,z,x,c,c,x]); m=v-c
    return np.stack([r+m,g+m,b+m],-1)
g=np.asarray(Image.open(SP+'tide/r1/tiles/v1B_mid.png').convert('RGB')).astype(float)/255
base_mask=np.array([list(l) for l in open(SP+'tide/r1/tiles/v1B_mask.txt').read().split('\n') if l])
yy,xx=np.mgrid[0:H,0:W].astype(float)
PU=H/20; K=(2*PU)/W; X0=224.0
u=yy+K*(xx-X0); v=yy-K*(xx-X0)
fu=(u/PU)%1; fv=(v/PU)%1
bi=np.floor(u/PU).astype(int)%20; bj=np.floor(v/PU).astype(int)%20
def cyc(a,p): return np.minimum(a%p,p-a%p)
# --- the plan ---------------------------------------------------------------------------------------------------------------
CITY0,CITY1=560,3600                      # the city along the tile; the open bay beyond (wraps)
cx=448+26*np.sin(2*np.pi*yy/H*2+.6)       # the shipping channel's centre line
CH=92                                     # its half width
ragged=18*tnoise((H,W),3,14,1.0)+6*tnoise((H,W),14,60,.8)
ext=np.minimum(yy-CITY0,CITY1-yy)+ragged*3     # >0 inside the city's length
E=smooth(ext,-40,60)
dch=np.abs(xx-cx)-CH                       # >0 on the banks
bank=smooth(dch,0,2.0)
# the harbour basin on the east bank (deep), its mouth to the channel
BX,BY,BA,BB=660.0,2375.0,135.0,95.0
bd=np.sqrt(((xx-BX)/BA)**2+((yy-BY)/BB)**2)
basin=1-smooth(bd,.92,1.04)
mouth=((np.abs(yy-BY-10)<38)&(xx<BX)&(xx>cx)).astype(float); mouth=gaussian_filter(mouth,4)
deep=np.clip(basin+mouth,0,1)
# streets: the grid lines (main streets every block, an alley through some blocks)
du=np.minimum(fu,1-fu)*PU; dv=np.minimum(fv,1-fv)*PU
hsh=((bi*7+bj*13)%5)
al=np.where(hsh[...,None]==np.array([0,3])[None,None,:],1,0).max(-1)       # 40% of blocks carry an alley
da_u=np.abs(fu-.5)*PU; da_v=np.abs(fv-.5)*PU
dalley=np.where(hsh==0,da_u,np.where(hsh==3,da_v,99))
dst=np.minimum(np.minimum(du,dv)-11,dalley-4)+1.0*tnoise((H,W),40,200,.6)   # >0 inside a block (signed distance from the street edge)
inblock=smooth(dst,0,2.0)
hgt=smooth(np.abs(xx-cx),CH,330)          # the ground rises away from the channel
city=E*bank*(1-deep)
T=city*inblock*(.55+.45*hgt)               # shallows over a block's rubble
Tst=city*(1-inblock)*(.10+.22*hgt)        # water over the pavement: a little paler than the channel
# per block tone: jade rubble, some rust-brown, some slate
bh=((bi*31+bj*17)%7)
hue=np.choose(bh,[158,150,166,38,154,200,160]).astype(float)+8*tnoise((H,W),4,20,.8)
sat=np.choose(bh,[.42,.36,.40,.30,.44,.16,.38]).astype(float)
E3=(E*np.clip(bank+deep*0+.0,0,1))[...,None]
glow=gaussian_filter(g,(7,7,0),mode='wrap')
gfine=gaussian_filter(g,(1.6,1.6,0),mode='wrap')
calm=glow+(gfine-glow)*.22+(g-gfine)*1.0      # the long swell flattened, the paint's fine grain kept crisp
calm=np.minimum(calm,glow+.16)                 # the breakers' white caps are gone inside the breakwaters
g0=g.copy(); g=g*(1-E[...,None])+calm*E[...,None]
lum=g@np.array([.3,.5,.2]); lo=gaussian_filter(lum,5,mode='wrap'); detail=lum-lo
# ruined footprints inside the blocks: a finer broken lattice (walls a touch paler, rooms darker)
RP=PU/7
wall=np.minimum(cyc(u,RP),cyc(v,RP))
rooms=smooth(wall,1.2,3.2)
broken=smooth(tnoise((H,W),20,90,.7),-.6,.5)
wl=(wall<1.6)&(tnoise((H,W),25,110,.7)>-.5)
vv=np.clip(.17+.08*(hgt)+.09*(tnoise((H,W),6,60,.5)*.5+.5)-.06*rooms*broken+.15*wl+1.0*detail,0,.5)
spk=rng.random((H,W)); rub=tnoise((H,W),60,400,.3)
vv=vv+np.where(spk>.93,.07,0)*broken-np.where(spk<.08,.05,0)+.035*np.sign(rub)*(np.abs(rub)>.9)
vv=np.clip(vv,0,.52)
bottom=hsv2rgb(hue,sat-.08*hgt,vv)
out=g*(1-.80*T[...,None])+bottom*(.80*T[...,None])+g*np.array([.30,.44,.36])*.8*T[...,None]
pave=hsv2rgb(np.full((H,W),170.0),np.full((H,W),.30),np.clip(.15+.9*detail,0,.4))
out=out*(1-.5*Tst[...,None])+pave*(.5*Tst[...,None])
# the kerb: the block's edge shows as a broken paler line, a darker drop into the street just outside
kerb=np.exp(-((dst-1.5)/1.6)**2)*city*(.25+.6*hgt)*smooth(tnoise((H,W),30,160,.6),-.5,.6)
drop=np.exp(-((dst+5)/4.0)**2)*city*(dst<0)
out=out*(1-.30*drop[...,None])+kerb[...,None]*np.array([.42,.60,.54])*.55
# the quay walls: where a block meets the channel or the basin, a crisp strip of pale stone, then the drop
qd=np.minimum(dch,(bd-1.0)*BB)
qd=np.where(mouth>.25,99,qd)
qs=((qd>0)&(qd<4.5)).astype(float)*inblock*E*smooth(tnoise((H,W),30,200,.5),-1.1,-.5)
stone=np.clip(.30+.9*detail+.05*np.sign(tnoise((H,W),200,800,.2)),0,.5)[...,None]*np.array([.92,1.0,.96])
out=out*(1-qs[...,None])+stone*qs[...,None]
out=out*(1-.28*(((qd<=0)&(qd>-6)).astype(float)*E*gaussian_filter(inblock,3))[...,None])
# the channel and the basin: deepest, darkest, calm (the flight lane)
lane=np.clip((1-bank)+deep,0,1)*E
out=out*(1-.24*lane[...,None])
out=out*(1-.38*(city*(1-inblock))[...,None])   # the canals: dark water between the blocks
out=out+np.clip(detail*5+(lum>.3)*.3,0,1)[...,None]*np.exp(-(dst/4.0)**2)[...,None]*city[...,None]*np.array([.5,.74,.66])*.5   # surf on the block rims
out=np.clip(out,0,1)
ground=out.copy()
# --- the buildings ----------------------------------------------------------------------------------------------------------
def node(n,j):    # lattice centre: column n (0: x 112, 1: 336, 2: 560, 3: 784), row j
    x=X0+n*224.0; y=(2*j+(n%2)+1)*PU/2 if n%2==0 else (2*j+2)*PU/2
    return x,y
SITES=[l.split() for l in open(O+'sites.txt') if l.strip() and not l.startswith('#')]
def load(name):
    p=O+f'raw/{name}.png'
    return np.asarray(Image.open(p).convert('RGBA')).astype(float)/255 if os.path.exists(p) else None
def drop_water(a):
    """the painted sea disc round a piece goes (teal water reached from outside); its white surf ring stays, so the piece stands in the real ground's water"""
    from scipy.ndimage import label
    rgb=a[...,:3]; al=a[...,3]>.5
    mx=rgb.max(-1); mn=rgb.min(-1); d=mx-mn; s_=d/np.maximum(mx,1e-3)
    teal=(rgb[...,1]>=rgb[...,0]+.03)&(rgb[...,2]>=rgb[...,0]+.02)&(s_>.18)&(mx<.62)
    foam=(s_<.22)&(mx>.55)
    dark=(mx<.16)
    passable=~al|teal|foam|(dark&teal)
    lab,n=label(passable)
    outside=set(np.unique(lab[~al]))-{0}
    fl=np.isin(lab,list(outside))&al
    # only the skirt: the lower 45% of the piece's own box
    ys=np.nonzero(al.any(1))[0]; cut=ys.min()+(ys.max()-ys.min())*.50
    fl&=(np.arange(a.shape[0])[:,None]>cut)
    o=a.copy(); o[...,3]=np.where(fl&teal,0.0,a[...,3])
    return o
def tone(a,shift=0.0):
    rgb=a[...,:3].copy(); al=a[...,3]
    vmax=rgb.max(-1); s=(vmax-rgb.min(-1))/np.maximum(vmax,1e-3)
    lit=np.clip((vmax-.72)/.15,0,1)*np.clip((s-.3)/.25,0,1)*(rgb[...,0]>rgb[...,2]+.15)      # amber lamps / windows stay
    L=(rgb@np.array([.3,.59,.11]))[...,None]
    d=(rgb*.8+L*.2)*np.array([.74,.80,.78])                                                # under Tide's overcast: darker, cooler, calmer
    if shift:                                                                             # a second livery: the rust / red roofs turned
        warm=np.clip((rgb[...,0]-rgb[...,2]-.08)/.15,0,1)[...,None]
        alt=np.stack([d[...,0]*(1-.45*shift),d[...,1]*(1+.10*shift),d[...,2]*(1+.55*shift)],-1)
        d=d*(1-warm)+alt*warm
    o=a.copy(); o[...,:3]=d*(1-lit[...,None])+rgb*lit[...,None]
    o[...,3]=np.where(al>=.5,1.0,0.0)
    return o
def paste(dst,spr,cx_,by_):
    h,w=spr.shape[:2]; x0=int(round(cx_-w/2)); y0=int(round(by_-h*.74))
    ys=(np.arange(y0,y0+h))%H; xs=np.arange(x0,x0+w)
    ok=(xs>=0)&(xs<W)
    sub=dst[np.ix_(ys,xs[ok])]; s=spr[:,ok]
    a=s[...,3:4]
    dst[np.ix_(ys,xs[ok])]=sub*(1-a)+s[...,:3]*a
def shadow(dst,spr,cx_,by_):
    h,w=spr.shape[:2]; a=spr[...,3]
    sh=np.zeros((h+40,w+40)); sh[20+10:20+10+h,20+14:20+14+w]=a
    sh=gaussian_filter(sh,7)*.38
    x0=int(round(cx_-w/2))-20; y0=int(round(by_-h*.74))-20
    ys=(np.arange(y0,y0+h+40))%H; xs=np.arange(x0,x0+w+40); ok=(xs>=0)&(xs<W)
    dst[np.ix_(ys,xs[ok])]*=(1-sh[:,ok])[...,None]
placed=[]
for s in sorted(SITES,key=lambda s:float(s[2])):
    name,x,y=s[0],float(s[1]),float(s[2]); sc=float(s[3]) if len(s)>3 else .9; shift=float(s[4]) if len(s)>4 else 0
    a=load(name)
    if a is None: print('missing',name); continue
    a=drop_water(a)
    n=int(round(256*sc))
    im=Image.fromarray((a*255).astype(np.uint8),'RGBA').resize((n,n),Image.LANCZOS)
    spr=tone(np.asarray(im).astype(float)/255,shift)
    shadow(out,spr,x,y); paste(out,spr,x,y)
    al=spr[...,3]>.5; ys_,xs_=np.nonzero(al)
    ccx=x-n/2+xs_.mean(); ccy=y-n*.74+ys_.mean(); r=.5*max(xs_.max()-xs_.min(),ys_.max()-ys_.min())*1.12+14
    placed.append(dict(kind=name.split('_')[0],x=round(float(ccx),1),y=round(float(ccy%H),1),r=round(float(r),1)))
# drawn at Tide's v3 share (TideTuning.VariantBrightness .5): the tile is painted lighter so the city reads as v1 / v2 / v4 do in game;
# the channel (the lane) is lifted least
gain=1.42-.22*np.clip(lane,0,1)[...,None]
out=out*gain; out=np.where(out>.72,.72+(out-.72)*.45,out)
out=np.clip(out,0,1)
# the wrap: the first and last rows eased toward each other (the lift raised the sea's own row step there)
for k in range(6):
    w_=(1-k/6)*.5; a_=out[k].copy(); b_=out[-1-k].copy(); m_=(a_+b_)/2
    out[k]=a_+(m_-a_)*w_; out[-1-k]=b_+(m_-b_)*w_
# no pink, as painted: any texel in the cue's band (hue 285-352) loses its colour
r_,g_,b_=out[...,0],out[...,1],out[...,2]; mx_=out.max(-1); mn_=out.min(-1); d_=mx_-mn_
h_=np.zeros_like(mx_); mm=d_>1e-6
rr=mm&(mx_==r_); gg=mm&(mx_==g_)&~rr; bb=mm&~rr&~gg
h_[rr]=(60*((g_-b_)[rr]/d_[rr]))%360; h_[gg]=60*((b_-r_)[gg]/d_[gg])+120; h_[bb]=60*((r_-g_)[bb]/d_[bb])+240
pk=(h_>=275)&(h_<=358)&(d_/np.maximum(mx_,1e-6)>.18)&(mx_>.25)
out[pk]=(out[pk]@np.array([.3,.59,.11]))[:,None]*np.array([.98,1.0,.98]); print('pink texels greyed',int(pk.sum()))
o8=(out*255).round().clip(0,255).astype(np.uint8)
Image.fromarray(np.dstack([o8,np.full((H,W),255,np.uint8)]),'RGBA').save(O+'mid.png',optimize=True)
Image.fromarray((ground*255).astype(np.uint8)).save(O+'ground_only.png')
# --- class grid: W deep / B shallows; the base sea's own shoals stay in the bay ------------------------------------------------
R,C=base_mask.shape
Bm=(T>.30)
M=base_mask.copy()
for r in range(R):
    for c in range(C):
        y0,x0=r*CELL,c*CELL
        e=E[y0:y0+CELL,x0:x0+CELL].mean()
        if e>.5: M[r,c]='B' if Bm[y0:y0+CELL,x0:x0+CELL].mean()>.6 else 'W'
        elif e>.05: M[r,c]='W'
open(O+'mask.txt','w').write('\n'.join(''.join(r) for r in M)+'\n')
keep=[dict(i=i,**p) for i,p in enumerate(placed)]
json.dump(dict(units='tile texels (896 x 4096, y down, wraps); screen px = texels * 1080*.98/896',keepouts=keep),open(O+'keepout_tide_v3.json','w'))
json.dump(dict(world='tide',layout=3,tile='backdrop_redos/work/tide/mid.png -> Tide/Backdrop3/v3/mid.png',S=S,
               units='site_texel = tile texels; *_screen_px = px from the tile top-left on a 1080 px wide screen (texel * S)',
               overlays=[dict(overlay=i,kind=p['kind'],what='none (no animated pixels: nothing to draw)',draw=False) for i,p in enumerate(placed)]),open(O+'install_tide_v3.json','w'))
json.dump({str(i):dict(kind=p['kind'],var=0,x=p['x'],y=p['y'],piv=[0,0]) for i,p in enumerate(placed)},open(O+'overlays_src_v3.json','w'))
json.dump(dict(sheetW=4,sheetH=4,sprites=[],tileW=W,tileH=H,S=S,frames=8,overlays=[],keepouts=keep),open(O+'overlays.json','w'),separators=(',',':'))
import collections
L=out@[.2126,.7152,.0722]; print('lum',L.mean().round(3),'p90',np.percentile(L,90).round(3),'placed',len(placed),collections.Counter(M.ravel()))
st=np.abs(np.diff(out,axis=0)).mean((1,2)); print('wrap',np.abs(out[0]-out[-1]).mean().round(4),'median step',np.median(st).round(4),'max',st.max().round(4))
free=np.ones((R,C),bool)
for p in placed:
    for r in range(R):
        dy=min(abs(r*CELL+7-p['y']),H-abs(r*CELL+7-p['y']))
        if dy>p['r']+10: continue
        for c in range(C):
            if (c*CELL+7-p['x'])**2+dy**2<(p['r']+10)**2: free[r,c]=False
print('B cells clear of discs',int(((M=='B')&free).sum()),'W clear',int(((M=='W')&free).sum()))
