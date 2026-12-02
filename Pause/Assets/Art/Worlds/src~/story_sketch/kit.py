"""Layout-sketch kit for the backdrop story redos: a top-down plan of one 896 x 4096 ground loop (wraps top to bottom),
drawn from hand-set coordinates only (no noise, no random)."""
import math, numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.interpolate import CubicSpline
W,H,S=896,4096,2
def F(s,b=False): return ImageFont.truetype('/System/Library/Fonts/Helvetica.ttc', s, index=1 if b else 0)
def spline(pts, closed=False, n=14):
    p=[np.array(q,float) for q in pts]; out=[]
    N=len(p)
    rng=range(N if closed else N-1)
    for i in rng:
        p0=p[(i-1)%N] if (closed or i>0) else p[0]; p1=p[i]; p2=p[(i+1)%N]; p3=p[(i+2)%N] if (closed or i+2<N) else p[-1]
        for k in range(n):
            t=k/n
            out.append(tuple(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t**3)))
    if not closed: out.append(tuple(p[-1]))
    return out
def periodic(ys, xs):
    cs=CubicSpline(list(ys)+[ys[0]+H], list(xs)+[xs[0]], bc_type='periodic')
    return lambda y: float(cs(y%H)) if np.isscalar(y) else cs(np.asarray(y)%H)
def offset(pts, d):
    """the polyline moved d to its left-hand normal (screen coords)"""
    out=[]
    for i,(x,y) in enumerate(pts):
        a=pts[max(i-1,0)]; b=pts[min(i+1,len(pts)-1)]
        tx,ty=b[0]-a[0],b[1]-a[1]; l=math.hypot(tx,ty) or 1
        out.append((x+ty/l*d, y-tx/l*d))
    return out
def rot(pts, cx, cy, deg):
    c,s=math.cos(math.radians(deg)),math.sin(math.radians(deg))
    return [(cx+(x-cx)*c-(y-cy)*s, cy+(x-cx)*s+(y-cy)*c) for x,y in pts]
def box(cx,cy,w,h,deg=0): return rot([(cx-w/2,cy-h/2),(cx+w/2,cy-h/2),(cx+w/2,cy+h/2),(cx-w/2,cy+h/2)],cx,cy,deg)
def oval(cx,cy,rx,ry,deg=0,n=40,a0=0,a1=360):
    return rot([(cx+rx*math.cos(math.radians(a0+(a1-a0)*i/n)), cy+ry*math.sin(math.radians(a0+(a1-a0)*i/n))) for i in range(n+1)],cx,cy,deg)
import os, json as _json
CLASSMAP=_json.load(open(os.environ['CLASSMAP'])) if os.environ.get('CLASSMAP') else None    # class mode: "r,g,b" -> [r,g,b]; any other opaque colour -> magenta (built)
def _cm(c):
    if CLASSMAP is None or c is None: return c
    if len(c)>3 and c[3]<200: return None                      # shadows, glows, tints: not ground
    k=','.join(str(int(v)) for v in c[:3])
    return tuple(CLASSMAP.get(k,(255,0,255)))
class Plan:
    def __init__(s, bg):
        bg=_cm(bg)
        s.im=Image.new('RGB',(W*S,H*S),bg); s.d=ImageDraw.Draw(s.im,'RGBA'); s.marks=[]; s.names=[]
    def _each(s, pts):
        ys=[p[1] for p in pts]
        for dy in (-H,0,H):
            if max(ys)+dy<-40 or min(ys)+dy>H+40: continue
            yield [(x*S,(y+dy)*S) for x,y in pts]
    def poly(s, pts, fill=None, outline=None, width=1):
        fill=_cm(fill); outline=_cm(outline)
        if fill is None and outline is None: return
        for q in s._each(pts):
            if fill is not None: s.d.polygon(q, fill=fill)
            if outline: s.d.line(q+[q[0]], fill=outline, width=int(width*S), joint='curve')
    def line(s, pts, fill, width=1, dash=None):
        fill=_cm(fill)
        if fill is None: return
        for q in s._each(pts):
            if not dash: s.d.line(q, fill=fill, width=max(1,int(round(width*S))), joint='curve'); continue
            on,off=dash; acc=0; draw=True; seg=[q[0]]
            for a,b in zip(q,q[1:]):
                l=math.hypot(b[0]-a[0],b[1]-a[1]); pos=0
                while pos<l:
                    lim=(on if draw else off)*S; step=min(lim-acc,l-pos); pos+=step; acc+=step
                    pt=(a[0]+(b[0]-a[0])*pos/l, a[1]+(b[1]-a[1])*pos/l)
                    if draw: seg.append(pt)
                    if acc>=lim-1e-6:
                        if draw and len(seg)>1: s.d.line(seg, fill=fill, width=max(1,int(round(width*S))))
                        draw=not draw; acc=0; seg=[pt]
            if draw and len(seg)>1: s.d.line(seg, fill=fill, width=max(1,int(round(width*S))))
    def road(s, pts, width, fill, edge=None, centre=None):
        if edge: s.line(pts, edge, width+2.4)
        s.line(pts, fill, width)
        if centre: s.line(pts, centre, max(.6,width*.08), dash=(7,6))
    def circle(s,x,y,r,fill=None,outline=None,width=1): s.poly(oval(x,y,r,r),fill,outline,width)
    def snapshot(s, path=None):
        import os
        path=path or os.environ.get('CLEAN_PLAN')
        if path: s.im.resize((W,H),Image.NEAREST if CLASSMAP else Image.LANCZOS).save(path)
    def mark(s,n,x,y): s.marks.append((n,x,y%H))
    def name(s,t,x,y,size=20,fill=(255,255,255),deg=0): s.names.append((t,x,y%H,size,fill,deg))
    def save(s, path, title, sub, legend, notes, lanecol=(255,225,60), cut=0):
        full=s.im.resize((W,H),Image.LANCZOS); d=ImageDraw.Draw(full,'RGBA')
        for t,x,y,size,fill,deg in s.names:
            f=F(size,True); w=d.textlength(t,font=f)
            if deg:
                tmp=Image.new('RGBA',(int(w)+12,size+12),(0,0,0,0)); td=ImageDraw.Draw(tmp)
                td.text((6,4),t,font=f,fill=fill,stroke_width=3,stroke_fill=(0,0,0)); tmp=tmp.rotate(deg,expand=True,resample=Image.BICUBIC)
                full.paste(tmp,(int(x-tmp.width/2),int(y-tmp.height/2)),tmp)
            else: d.text((x-w/2,y-size/2),t,font=f,fill=fill,stroke_width=3,stroke_fill=(0,0,0))
        for n,x,y in s.marks:
            r=17; d.ellipse((x-r,y-r,x+r,y+r),fill=(255,255,255),outline=(0,0,0),width=3)
            f=F(21,True); t=str(n); w=d.textlength(t,font=f); d.text((x-w/2,y-11),t,font=f,fill=(0,0,0))
        full=Image.fromarray(np.roll(np.asarray(full),-cut,axis=0))
        HALF=H//2; GAP=70; LEG=900; TOP=170; BOT=110
        out=Image.new('RGB',(40+W+GAP+W+40+LEG, TOP+HALF+BOT),(20,22,26)); o=ImageDraw.Draw(out)
        o.text((40,28),title,font=F(52,True),fill=(255,255,255)); o.text((40,96),sub,font=F(26),fill=(200,205,210))
        xa,xb=40,40+W+GAP
        out.paste(full.crop((0,0,W,HALF)),(xa,TOP)); out.paste(full.crop((0,HALF,W,H)),(xb,TOP))
        for x,t in ((xa,'PART 1  the first half of the loop (the ship flies UP the page)'),(xb,'PART 2  continues from the top of part 1; its top joins the bottom of part 1')):
            o.rectangle((x,TOP,x+W-1,TOP+HALF-1),outline=(255,255,255),width=2); o.text((x,TOP-34),t,font=F(24,True),fill=lanecol)
        # the hidden side strips (under the game's side rails) and one phone screen for scale
        for x in (xa,xb):
            ov=Image.new('RGBA',(71,HALF),(0,0,0,70)); out.paste(ov,(x,TOP),ov); out.paste(ov,(x+W-71,TOP),ov)
        sc=int(2340/1080*W/.98)   # texels of the loop one phone screen shows top to bottom
        x=xa+W+GAP//2; o.line((x,TOP+HALF-sc,x,TOP+HALF),fill=(255,255,255),width=3)
        for yy in (TOP+HALF-sc,TOP+HALF-1): o.line((x-12,yy,x+12,yy),fill=(255,255,255),width=3)
        tmp=Image.new('RGBA',(520,34),(0,0,0,0)); ImageDraw.Draw(tmp).text((0,2),'one phone screen, top to bottom',font=F(24,True),fill=(255,255,255)); tmp=tmp.rotate(90,expand=True)
        out.paste(tmp,(x-34,TOP+HALF-sc//2-260),tmp)
        x=xb+W+40; y=TOP-34
        o.text((x,y),'LEGEND',font=F(34,True),fill=lanecol); y+=52
        def wrap(t,f,width):
            words=t.split(); lines=[]; cur=''
            for w in words:
                if o.textlength((cur+' '+w).strip(),font=f)>width: lines.append(cur); cur=w
                else: cur=(cur+' '+w).strip()
            lines.append(cur); return lines
        for n,head,body in legend:
            if n is not None:
                o.ellipse((x,y,x+34,y+34),fill=(255,255,255)); t=str(n); w=o.textlength(t,font=F(21,True)); o.text((x+17-w/2,y+6),t,font=F(21,True),fill=(0,0,0))
            elif isinstance(body,tuple):
                o.rectangle((x+2,y+6,x+32,y+28),fill=body[0],outline=(255,255,255)); body=body[1]
            o.text((x+46,y+3),head,font=F(24,True),fill=(255,255,255)); hw=o.textlength(head+'  ',font=F(24,True))
            ls=wrap(body,F(21),LEG-90)
            if ls and o.textlength(ls[0],font=F(21))+hw<LEG-90 and len(ls)==1:
                o.text((x+46+hw,y+6),ls[0],font=F(21),fill=(205,210,215)); y+=40
            else:
                y+=32
                for l in ls: o.text((x+46,y),l,font=F(21),fill=(205,210,215)); y+=26
                y+=10
        y+=14
        for t in notes:
            for l in wrap(t,F(21),LEG-50): o.text((x,y),l,font=F(21),fill=(255,235,170)); y+=26
            y+=8
        out.save(path); print(path,out.size, 'legend bottom',y,'of',out.height)
