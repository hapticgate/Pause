"""The wild land layouts' live overlays (2026-11-30: Ember v3 "Ash Ridges" and v4 "Cracked Crust"): the Caldera Fields overlay builder
(Ember v1's overlays.py: only the ANIMATED pixels of the painted features, cut from the installed tile itself, 8 frames at 125 ms, identical
frames sharing one atlas cell) made reusable -- the sites, keep-out discs and the layout's name come from the story folder -- plus the
volcano's own effects: ejected embers over a crater, a summit ash plume drifting downwind (east), drifting ash streamers, skylights' glow.
python3 wild_overlays.py <story folder (sites.json, discs.json)> <installed mid.png> <out dir: Backdrop3/v<n>/> <manifest out> <layout n> <title>"""
import json, sys, os, math, numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
S=1080*.98/896; F=8
# (kind, what, site x, y in tile texels, box w, h in texels)
SITES=[]
def crop(tile, x, y, w, h):
    """the tile's texels round (x, y) (w x h, wrapped down the loop) at screen scale: (fw x fh) float RGB, and the screen box's top-left"""
    H,W=tile.shape[:2]
    fw,fh=int(round(w*S)),int(round(h*S))
    tlx,tly=x*S-fw/2,y*S-fh/2
    # screen px (i, j) -> texel ((tlx + i + .5) / S, ...): bilinear from the tile (as the game draws it)
    xs=(tlx+np.arange(fw)+.5)/S-.5; ys=(tly+np.arange(fh)+.5)/S-.5
    x0=np.floor(xs).astype(int); y0=np.floor(ys).astype(int); fx=xs-x0; fy=ys-y0
    def at(yy,xx): return tile[np.ix_(yy%H,np.clip(xx,0,W-1))]
    a=at(y0,x0)*(1-fx)[None,:,None]+at(y0,x0+1)*fx[None,:,None]
    b=at(y0+1,x0)*(1-fx)[None,:,None]+at(y0+1,x0+1)*fx[None,:,None]
    return a*(1-fy)[:,None,None]+b*fy[:,None,None], fw, fh, tlx, tly
def lava_frames(c):
    v=c.max(-1); r,g,b=c[...,0],c[...,1],c[...,2]
    m=(v>.5)&(r>g*1.15)&(g>=b)                                   # the bright molten pixels only (not the crust, not the ground)
    fh,fw=v.shape; yy,xx=np.mgrid[0:fh,0:fw]
    out=[]
    for f in range(F):
        ph=2*math.pi*f/F
        k=1+.16*np.sin(ph+xx*.11+yy*.07)*np.clip((v-.42)/.3,0,1)  # a slow travelling shimmer, strongest on the hottest pixels
        rgb=np.clip(c*k[...,None],0,1); a=m.astype(float)
        out.append(np.dstack([rgb,a]))
    return out
def lamp_frames(c):
    v=c.max(-1); r,g,b=c[...,0],c[...,1],c[...,2]
    m=(v>.62)&(r>b*1.3)
    out=[]
    for f in range(F):
        k=.78+.22*math.cos(2*math.pi*f/F)                            # a 1 s pulse, never off (nothing flashes the field)
        out.append(np.dstack([np.clip(c*k,0,1),m.astype(float)]))
    return out
def _puffs(fh,fw,f,n,src,lean,rise,r0,r1):
    """n puffs leaving src (fractions of the box), each on its own phase: [(cx, cy, r, t)]"""
    out=[]
    for p in range(n):
        t=((f/F)+p/n)%1.0
        out.append((fw*(src[0]+lean*t*.9),fh*(src[1]-rise*t),max(1.5,fh*(r0+(r1-r0)*t)),t))
    return out
def _puff_frame(fh,fw,f,color,n,src,lean,rise,r0,r1,rim=.45,core=.55):
    """pixel-art smoke: each puff a SOLID core (opaque, the colour lit from the top-left) and a translucent rim; old puffs lose the core
    and thin away. Opaque pixels in every frame (EmberBakedTest draws each one exactly; a frame with none would check nothing)."""
    yy,xx=np.mgrid[0:fh,0:fw]; a=np.zeros((fh,fw)); col=np.zeros((fh,fw,3))+np.array(color)
    for cx,cy,r,t in sorted(_puffs(fh,fw,f,n,src,lean,rise,r0,r1),key=lambda q:-q[3]):   # oldest first, the young puffs drawn over
        d=np.clip(1-((xx-cx)**2+(yy-cy)**2)/r**2,0,1)
        fade=(1-t)*min(1,t*8+.4)
        solid=(d**.8*fade>core)
        thin=(d>0)&~solid&(d*fade>.12)
        lit=np.clip(1+.22*((cy-yy)+(cx-xx)*.5)/r,.8,1.2)                    # the puff's top-left lighter
        a=np.where(solid,1.0,np.where(thin,np.maximum(a,rim*fade),a))
        col=np.where((solid|thin)[...,None],np.clip(np.array(color)[None,None,:]*lit[...,None],0,1),col)
    a=np.round(a*4)/4                                                       # four alpha steps, no soft gradient (pixel art)
    return np.dstack([col,a])
def steam_frames(c, n=3):
    fh,fw=c.shape[:2]
    return [_puff_frame(fh,fw,f,(.62,.60,.58),n,(.5,.66),.4,.6,.09,.19) for f in range(F)]
def _disc(fh,fw,cx,cy,r):
    yy,xx=np.mgrid[0:fh,0:fw]; return np.clip(1-((xx-cx)**2+(yy-cy)**2)/max(r,1e-3)**2,0,1)
def plume_frames(c, color=(.40,.36,.33), n=4, lean=.45, src=(.3,.86), rise=.78, r0=.06, r1=.17):
    """chimney smoke: puffs leaving the stack (src), rising and leaning right with Ember's one wind (EmberTuning.Wind +1), growing and
    dissolving; n a loop so the column is continuous"""
    fh,fw=c.shape[:2]
    return [_puff_frame(fh,fw,f,color,n,src,lean,rise,r0,r1) for f in range(F)]
def heat_frames(c):  return plume_frames(c, color=(.62,.36,.20), n=3, lean=.25, src=(.45,.82), rise=.7, r0=.08, r1=.2)
def wreck_frames(c): return plume_frames(c, color=(.33,.30,.29), n=3, lean=.4, src=(.3,.85), rise=.75, r0=.07, r1=.19)
def blink_frames(c):
    """railhead / yard lamps: a slow on-off blink (on four frames, dim four): a working signal, not a flash (never off)"""
    v=c.max(-1); r,g,b=c[...,0],c[...,1],c[...,2]; m=(v>.62)&(r>b*1.3); out=[]
    for f in range(F):
        k=1.12 if f<4 else .5
        out.append(np.dstack([np.clip(c*k,0,1),m.astype(float)]))
    return out
def beacon_frames(c):
    """an aircraft-warning beacon on the plant's roof: red, lit two frames of the eight (a 1 Hz blink)"""
    fh,fw=c.shape[:2]; out=[]
    for f in range(F):
        a=np.zeros((fh,fw)); col=np.zeros((fh,fw,3))+np.array([1.,.25,.12])
        core=_disc(fh,fw,fw/2,fh/2,2.2)>0
        if f<2:
            halo=_disc(fh,fw,fw/2,fh/2,fw*.45)*(.55 if f==0 else .35)
            a=np.maximum(core,halo); col=np.where(core[...,None],np.array([1.,.85,.7]),col)
        else:
            a=core.astype(float); col=np.where(core[...,None],np.array([.42,.10,.06]),col)   # the lamp's dark glass between blinks
        a=np.where(a<.03,0,a); out.append(np.dstack([col,a.astype(float)]))
    return out
def flicker_frames(c):
    """the one lit furnace's mouth: an uneven fire flicker (a fixed sequence, not a pulse)"""
    v=c.max(-1); r,g,b=c[...,0],c[...,1],c[...,2]; m=(v>.45)&(r>b*1.4)
    seq=(1.0,.8,1.12,.9,1.06,.74,1.0,.88); out=[]
    for f in range(F): out.append(np.dstack([np.clip(c*seq[f],0,1),m.astype(float)]))
    return out
def sparks_frames(c):
    """embers spat off the slag tip where it pours over the scarp: a few bright sparks thrown up, arcing and falling, each on its own phase"""
    fh,fw=c.shape[:2]; out=[]
    P=[(.18,-.9,.0),(-.25,-1.1,.33),(.32,-1.0,.6),(-.08,-1.25,.15),(.42,-.8,.8),(-.35,-.95,.48)]
    for f in range(F):
        a=np.zeros((fh,fw)); col=np.zeros((fh,fw,3))+np.array([1.,.78,.36])
        for vx,vy,ph in P:
            t=((f/F)+ph)%1.0
            x=fw*(.5+vx*t*.9); y=fh*(.85+vy*t*.9+.95*t*t)
            if 0<=x<fw and 0<=y<fh:
                d=(_disc(fh,fw,x,y,1.8)>.25)*(1. if t<.6 else .5); a=np.maximum(a,d)
        a=np.where(a<.05,0,a); out.append(np.dstack([col,a]))
    return out
def pops_frames(c):
    """the sinking crawler: lava bubbles swelling and bursting round its hull, one at a time"""
    fh,fw=c.shape[:2]; out=[]
    pts=[(.18,.3),(.82,.42),(.3,.8),(.7,.75),(.12,.62),(.88,.2),(.5,.12),(.5,.9)]
    for f in range(F):
        a=np.zeros((fh,fw)); col=np.zeros((fh,fw,3))+np.array([1.,.62,.18])
        for i,(px,py) in enumerate(pts):
            age=(f-i)%F
            if age<3:
                r=1.5+age*1.6; d=(_disc(fh,fw,px*fw,py*fh,r)>.2)*(1. if age<2 else .5); a=np.maximum(a,d)
        a=np.where(a<.05,0,a); out.append(np.dstack([col,a]))
    return out

def embers_frames(c):
    """a crater's ejecta: glowing clots thrown up out of the lava lake, arcing and falling back (more, higher, than the slag tip's sparks)"""
    fh,fw=c.shape[:2]; out=[]
    P=[(.10,-1.0,.0),(-.22,-1.2,.25),(.30,-1.1,.5),(-.05,-1.35,.12),(.38,-.9,.75),(-.34,-1.0,.62),(.16,-1.3,.88),(-.14,-.85,.38)]
    for f in range(F):
        a=np.zeros((fh,fw)); col=np.zeros((fh,fw,3))+np.array([1.,.74,.32])
        for vx,vy,ph in P:
            t=((f/F)+ph)%1.0
            x=fw*(.5+vx*t*.9); y=fh*(.7+vy*t*.75+.8*t*t)
            if 0<=x<fw and 0<=y<fh:
                d=(_disc(fh,fw,x,y,2.2 if t<.4 else 1.6)>.25)*(1. if t<.55 else .5); a=np.maximum(a,d)
        a=np.where(a<.05,0,a); out.append(np.dstack([col,a]))
    return out
def ashplume_frames(c):
    """the summit's ash column: big grey-brown puffs leaving the crater's lee, carried east (downwind) and thinning"""
    fh,fw=c.shape[:2]
    return [_puff_frame(fh,fw,f,(.36,.33,.31),5,(.16,.8),.95,.55,.06,.16) for f in range(F)]
def streamer_frames(c, color=(.58,.55,.51)):
    """ash (or sand) lifted off the ridge crests by the wind: short pale streaks sliding east, one cell of alpha steps, each on its phase"""
    fh,fw=c.shape[:2]; out=[]
    rows=[(.18,0.),(.38,.42),(.58,.16),(.78,.64),(.28,.82),(.68,.3)]
    for f in range(F):
        a=np.zeros((fh,fw)); yy,xx=np.mgrid[0:fh,0:fw]
        for ry,ph in rows:
            t=((f/F)+ph)%1.0; x0=fw*(-.2+1.1*t); L=fw*.22; y0=fh*ry+fh*.04*math.sin(2*math.pi*t)
            m=(xx>=x0)&(xx<x0+L)&(np.abs(yy-y0)<1.2)
            fade=math.sin(math.pi*t)
            a=np.where(m,np.maximum(a,np.round(((xx-x0)/L).clip(0,1)*fade*.75*4)/4),a)
            if fade>.3: a=np.where(m&(xx>=x0+L*.8),1.0,a)        # each streak's head a SOLID grain cluster (opaque px in every frame: EmberBakedTest)
        a=np.where(a<.05,0,a); out.append(np.dstack([np.zeros((fh,fw,3))+np.array(color),a]))
    return out
def dust_frames(c): return streamer_frames(c, color=(.66,.62,.56))
def glow_frames(c):
    """a crater's or a skylight's molten light breathing: the bright pixels pulsing (a 1 s swell), never off"""
    v=c.max(-1); r,g,b=c[...,0],c[...,1],c[...,2]; m=(v>.42)&(r>g*1.1)&(g>=b*.9)
    out=[]
    for f in range(F):
        k=.86+.2*(.5+.5*math.cos(2*math.pi*f/F))
        out.append(np.dstack([np.clip(c*k,0,1),m.astype(float)]))
    return out
def fumarole_frames(c, n=3):   # (three puffs: a solid core in every frame)
    fh,fw=c.shape[:2]
    return [_puff_frame(fh,fw,f,(.70,.68,.58),n,(.4,.8),.5,.6,.1,.2) for f in range(F)]

KIND={'embers':embers_frames,'ashplume':ashplume_frames,'streamer':streamer_frames,'dust':dust_frames,'glow':glow_frames,'fumarole':fumarole_frames,'lava':lava_frames,'lamp':lamp_frames,'steam':steam_frames,'smoke':plume_frames,'heat':heat_frames,'wreck':wreck_frames,
      'blink':blink_frames,'beacon':beacon_frames,'flicker':flicker_frames,'sparks':sparks_frames,'pops':pops_frames}
def build(midp, outd, manp, story=None, layout=1, title=''):
    global SITES
    story=story or HERE
    SITES=json.load(open(story+'/sites.json'))
    tile=np.asarray(Image.open(midp).convert('RGB')).astype(float)/255
    cells=[]; ovs=[]; man=[]
    for i,s in enumerate(SITES):
        c,fw,fh,tlx,tly=crop(tile,s['x'],s['y'],s['w'],s['h'])
        # `parts`: effects on one spot whose boxes meet share ONE overlay (overlays never overlap: EmberBakedTest draws each exactly);
        # each part is drawn in its own box, pasted into the shared one, later parts over earlier ones
        if 'parts' in s:
            frames=[np.zeros((fh,fw,4)) for _ in range(F)]
            for q in s['parts']:
                cq,qw,qh,qx,qy=crop(tile,q['x'],q['y'],q['w'],q['h'])
                ox,oy=int(round(qx-tlx)),int(round(qy-tly))
                for f,hi in enumerate(KIND[q['what']](cq)):
                    lo=frames[f]; y0,x0=max(0,oy),max(0,ox); y1,x1=min(fh,oy+qh),min(fw,ox+qw)
                    h=hi[y0-oy:y1-oy,x0-ox:x1-ox]; l=lo[y0:y1,x0:x1]
                    ah=h[...,3:4]; al=l[...,3:4]; aa=ah+al*(1-ah)
                    rgb=np.where(aa>0,(h[...,:3]*ah+l[...,:3]*al*(1-ah))/np.maximum(aa,1e-6),0)
                    lo[y0:y1,x0:x1]=np.dstack([rgb,aa])
        else:
            frames=KIND[s['what']](c)
        frames=[(np.clip(fr,0,1)*255).round().astype(np.uint8) for fr in frames]
        al=np.stack([fr[...,3] for fr in frames]); anyp=(al>0).any(0)
        if not anyp.any(): print('EMPTY overlay',i,s); continue
        ys,xs=np.nonzero(anyp); lb=[tlx+xs.min(),tly+ys.min(),tlx+xs.max()+1,tly+ys.max()+1]
        px,py=fw/2,fh/2
        for f,fr in enumerate(frames):
            yy,xx=np.nonzero(fr[...,3]>0)
            if len(xx)==0: cells.append((f'ov{i}_{f:02d}',None,0,0,px,py)); continue
            x0,x1,y0,y1=xx.min(),xx.max()+1,yy.min(),yy.max()+1
            cells.append((f'ov{i}_{f:02d}',fr[y0:y1,x0:x1],int(x0),int(y0),px,py))
        anim=float(np.mean([(fr[...,3]>.05*255).sum() for fr in frames]))
        ovs.append(dict(i=i,kind=s['kind'],x=s['x'],y=s['y'],px=px,py=py,w=fw,h=fh,lit=[round(lb[0]-tlx),round(lb[1]-tly),round(lb[2]-tlx),round(lb[3]-tly)]))
        man.append(dict(overlay=i,kind=s['kind'],what=s['what'],draw=True,frames=F,frame_px=[fw,fh],frame_ms=125,loop_s=1.0,site_texel=[s['x'],s['y']],
                        frame_topleft_screen_px=[round(tlx,3),round(tly,3)],lit_box_screen_px=[round(q,3) for q in lb],anim_px_per_frame=int(round(anim)),
                        blend='alpha over the graded ground, UNGRADED and UNSCALED, pinned to the tile'))
    # shelf pack (tallest first), 1 px gutter, a 2 x 2 transparent cell for empty frames (pack_overlays.py's layout)
    # 1024 wide unless that runs past 2048 tall (the import's maxTextureSize: a taller sheet would be scaled), then 2048 wide
    order=sorted([c for c in cells if c[1] is not None],key=lambda c:-c[1].shape[0])
    for W in (1024,2048):
        pos={}; x=4; y=0; shelf=0; seen={}; alias={}
        for c in order:
            key=(c[1].shape,c[1].tobytes())
            if key in seen: alias[c[0]]=seen[key]; continue
            seen[key]=c[0]
            h,w=c[1].shape[:2]
            if x+w+1>W: x=0; y+=shelf+1; shelf=0
            pos[c[0]]=(x,y); x+=w+1; shelf=max(shelf,h)
        H=(y+shelf+3)//4*4
        if H<=2048: break
    assert H<=2048, H
    sheet=np.zeros((H,W,4),np.uint8); sprites=[]
    for name,img,ox,oy,pxv,pyv in cells:
        if img is None: sprites.append(dict(n=name,x=0,y=H-2,w=2,h=2,px=.5,py=.5)); continue
        X,Y=pos[alias.get(name,name)]; h,w=img.shape[:2]; sheet[Y:Y+h,X:X+w]=img
        pxn=(pxv-ox)/w; pyn=1-(pyv-oy)/h
        pxn=pxn if abs(pxn)>1e-6 else 1e-6; pyn=pyn if abs(pyn)>1e-6 else 1e-6
        sprites.append(dict(n=name,x=X,y=H-(Y+h),w=w,h=h,px=round(pxn,6),py=round(pyn,6)))
    Image.fromarray(sheet,'RGBA').save(outd+'overlays.png',optimize=True)
    keep=json.load(open(story+'/discs.json')); nof=json.load(open(story+'/nofire.json')) if os.path.exists(story+'/nofire.json') else []
    guns=[]                                     # the story's gun ground: guns.py (GUNS = [(kind, x, y, r)], gun_ground.py's format)
    if os.path.exists(story+'/guns.py'):
        ns={}; exec(open(story+'/guns.py').read(),ns)
        guns=[dict(i=i,kind=k,x=float(x),y=float(y),r=float(r)) for i,(k,x,y,r) in enumerate(ns['GUNS'])]
    keep=keep+[dict(x=g['x'],y=g['y'],r=g['r']+90,kind='gun ground') for g in guns]   # nothing dealt on the guns' ground (a cannon stands in a keep-out on gun ground)
    json.dump(dict(sheetW=W,sheetH=H,sprites=sprites,frameMs=125,frames=F,overlays=ovs,keepouts=keep,nofire=nof,guns=guns),open(outd+'overlays.json','w'),separators=(',',':'))
    json.dump(dict(world='ember',layout=layout,tile=f'Art/Worlds/Ember/backdrop_story_v{layout}~ (the story loop "{title}") -> Ember/Backdrop3/v{layout}/mid.png',S=S,
                   units='site_texel = tile texels; *_screen_px = px from the tile top-left on a 1080 px wide screen (texel * S)',overlays=man),open(manp,'w'),indent=1)
    print(len(ovs),'overlays, sheet',W,'x',H,'%.2f MB RGBA32'%(W*H*4/1e6),len(keep),'discs')
if __name__=='__main__':
    a=sys.argv[1:]; build(a[1],a[2],a[3],story=a[0],layout=int(a[4]),title=a[5])
