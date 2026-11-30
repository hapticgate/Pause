"""Ember v1 "Hearthwell": the live overlays of the story loop -- only the ANIMATED pixels of the painted features, cut from the installed
(graded) tile itself, 8 frames at 125 ms (EmberBaked): the lava's shimmer where it runs fast (the boil, the Notch, the trestle reach, the
river mouth, the slag tip, the furnace), the lamps' slow pulse (plant, lake station, railhead), the steam over the cooling towers and the
spring terraces. Each overlay's pixels lie inside its own box; nothing else changes.
python3 overlays.py <installed mid.png> <out dir: Backdrop3/v1/> <manifest out: placement_r5~/install_ember_v1.json>
(the sites: SITES below, tile texels, hand-set on the painted loop). Writes overlays.png + overlays.json (keepouts / nofire from discs.json,
nofire.json beside this file)."""
import json, sys, os, math, numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
S=1080*.98/896; F=8
# (kind, what, site x, y in tile texels, box w, h in texels)
SITES=json.load(open(HERE+'/sites.json'))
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
def steam_frames(c, n=3):
    fh,fw=c.shape[:2]; yy,xx=np.mgrid[0:fh,0:fw]
    out=[]
    for f in range(F):
        a=np.zeros((fh,fw))
        for p in range(n):
            t=((f/F)+p/n)%1.0                                          # each puff rises and fades over the loop
            cx=fw*(.5+.18*t); cy=fh*(.62-.42*t); rr=min(fw,fh)*(.16+.14*t)
            a=np.maximum(a,np.clip(1-((xx-cx)**2+(yy-cy)**2)/rr**2,0,1)**1.5*.34*(1-t)*min(1,t*4))
        a[a<.02]=0
        col=np.ones((fh,fw,3))*np.array([.70,.68,.66])
        out.append(np.dstack([col,a]))
    return out
KIND={'lava':lava_frames,'lamp':lamp_frames,'steam':steam_frames}
def build(midp, outd, manp):
    tile=np.asarray(Image.open(midp).convert('RGB')).astype(float)/255
    cells=[]; ovs=[]; man=[]
    for i,s in enumerate(SITES):
        c,fw,fh,tlx,tly=crop(tile,s['x'],s['y'],s['w'],s['h'])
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
    W=1024
    order=sorted([c for c in cells if c[1] is not None],key=lambda c:-c[1].shape[0])
    pos={}; x=4; y=0; shelf=0
    for c in order:
        h,w=c[1].shape[:2]
        if x+w+1>W: x=0; y+=shelf+1; shelf=0
        pos[c[0]]=(x,y); x+=w+1; shelf=max(shelf,h)
    H=(y+shelf+3)//4*4
    sheet=np.zeros((H,W,4),np.uint8); sprites=[]
    for name,img,ox,oy,pxv,pyv in cells:
        if img is None: sprites.append(dict(n=name,x=0,y=H-2,w=2,h=2,px=.5,py=.5)); continue
        X,Y=pos[name]; h,w=img.shape[:2]; sheet[Y:Y+h,X:X+w]=img
        pxn=(pxv-ox)/w; pyn=1-(pyv-oy)/h
        pxn=pxn if abs(pxn)>1e-6 else 1e-6; pyn=pyn if abs(pyn)>1e-6 else 1e-6
        sprites.append(dict(n=name,x=X,y=H-(Y+h),w=w,h=h,px=round(pxn,6),py=round(pyn,6)))
    Image.fromarray(sheet,'RGBA').save(outd+'overlays.png',optimize=True)
    keep=json.load(open(HERE+'/discs.json')); nof=json.load(open(HERE+'/nofire.json'))
    json.dump(dict(sheetW=W,sheetH=H,sprites=sprites,frameMs=125,frames=F,overlays=ovs,keepouts=keep,nofire=nof),open(outd+'overlays.json','w'),separators=(',',':'))
    json.dump(dict(world='ember',layout=1,tile='Art/Worlds/Ember/backdrop_story_v1~ (the story loop "Caldera Fields: Hearthwell") -> Ember/Backdrop3/v1/mid.png',S=S,
                   units='site_texel = tile texels; *_screen_px = px from the tile top-left on a 1080 px wide screen (texel * S)',overlays=man),open(manp,'w'),indent=1)
    print(len(ovs),'overlays, sheet',W,'x',H,'%.2f MB RGBA32'%(W*H*4/1e6),len(keep),'discs',len(nof),'nofire')
if __name__=='__main__': build(*sys.argv[1:4])
