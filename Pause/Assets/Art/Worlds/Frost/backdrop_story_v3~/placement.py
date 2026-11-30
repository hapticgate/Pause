"""Jernberg's PLACEMENT overlay (the user: props "placed in a sensable story driven way not just all thrown down"): the installed loop at in-game
scale with every story placement labelled -- the dealt-prop / launch plots (mask O, zones A / B / C / E), every live overlay (alive.py SITES) and
every glowing lamp (FrostGroundLights), each numbered against the story.md placement table.
    python3 placement.py <mid.png> <mask.txt> <out.png>"""
import os, sys, re, numpy as np
from PIL import Image, ImageDraw, ImageFont
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); sys.path.insert(0,HERE+'/../../src~/story_sketch')
import alive_fx as fx
import importlib.util as _iu     # (Jernberg's alive.py by path: story_sketch/ has its own alive.py, earlier on sys.path)
_sp=_iu.spec_from_file_location('alive',HERE+'/alive.py'); alive=_iu.module_from_spec(_sp); _sp.loader.exec_module(alive)
def F(s,b=False): return ImageFont.truetype('/System/Library/Fonts/Helvetica.ttc', s, index=1 if b else 0)
W,H,CELL=896,4096,14; S=1080*.98/896
ZONES=[('A','airstrip + apron',3600,170),('B','bench by the magazine',170,430),('C','the frozen tailings',2960,3520),('E','the shaft\'s stockpile yard',1680,1830)]
def lamps():
    cs=open(HERE+'/../../../../Scripts/Worlds/Backdrop/FrostGroundLights.cs').read()
    pts=re.findall(r'"([^"]*)"',re.search(r'Points =\s*\{(.*?)\};',cs,re.S).group(1))[3]
    return [(int(a),int(b),k) for a,b,k in (p.split(',') for p in pts.split(';') if p)]
if __name__=='__main__':
    mid,maskp,out=sys.argv[1:4]
    t=fx.load_drawn(mid,'frost'); im=Image.fromarray((t*255).astype(np.uint8)).convert('RGBA')
    ov=Image.new('RGBA',im.size,(0,0,0,0)); d=ImageDraw.Draw(ov)
    mask=[l.rstrip('\n') for l in open(maskp)]
    for r,row in enumerate(mask):
        for c,ch in enumerate(row):
            if ch=='O': d.rectangle((c*CELL,r*CELL,c*CELL+CELL-1,r*CELL+CELL-1),fill=(255,220,40,90))
    im=Image.alpha_composite(im,ov); d=ImageDraw.Draw(im)
    for z,name,y0,y1 in ZONES:
        y=(y0+((y1-y0)%H)//2)%H; d.text((605,y-10),f'zone {z}: {name}',font=F(15,True),fill=(255,230,80),stroke_width=3,stroke_fill=(0,0,0))
    for i,s in enumerate(alive.SITES):
        w,h=s['w']/S,s['h']/S; x,y=s['x'],s['y']
        for dy in (0,-H,H): d.rectangle((x-w/2,y+dy-h/2,x+w/2,y+dy+h/2),outline=(90,230,255),width=2)
        d.text((x+w/2+3,y-8),str(i+1),font=F(15,True),fill=(90,230,255),stroke_width=3,stroke_fill=(0,0,0))
    for x,y,k in lamps(): d.ellipse((x-5,y-5,x+5,y+5),outline=(255,170,60),width=2)
    big=im.resize((round(W*S),round(H*S)),Image.NEAREST); hh=big.height//2
    leg=[f'{i+1}  {s["what"]}  --  {s["why"]}' for i,s in enumerate(alive.SITES)]
    o=Image.new('RGB',(big.width*2+90+760,hh+150),(16,18,22)); od=ImageDraw.Draw(o)
    od.text((30,24),'FROST v3  Jernberg  -  story placement (in-game scale)',font=F(40,True),fill=(255,255,255))
    od.text((30,80),'yellow = the plots where a dealt prop or an elite launch site may stand (zones A / B / C / E; also the low pass\'s ground cannons); cyan = live overlays (numbered); amber rings = glowing lamps. Nothing else is placed.',font=F(19),fill=(200,205,210))
    o.paste(big.crop((0,0,big.width,hh)),(30,130)); o.paste(big.crop((0,hh,big.width,2*hh)),(60+big.width,130))
    y=130; x=90+2*big.width
    od.text((x,y),'LIVE OVERLAYS',font=F(24,True),fill=(90,230,255)); y+=36
    for l in leg:
        words=l.split(); line=''
        for wd in words:
            if od.textlength(line+' '+wd,font=F(16))>720: od.text((x,y),line,font=F(16),fill=(215,220,225)); y+=21; line='   '+wd
            else: line=(line+' '+wd).strip() if line else wd
        od.text((x,y),line,font=F(16),fill=(215,220,225)); y+=27
    y+=10; od.text((x,y),'PLOTS (dealt props, launch sites)',font=F(24,True),fill=(255,230,80)); y+=34
    for z,txt in (('A','the airstrip and its apron: the company staged the closing from its one runway (the last convoy, the strip\'s relay mast); elites lift off from the strip'),
                  ('B','the open bench by the magazine: the old north road\'s staging ground, the road out before the bridge went'),
                  ('C','the frozen tailings: the only big level ground on the bench; a relay mast or the stranded convoy, a launch pad on the ice (clear of the caribou)'),
                  ('E','the shaft\'s stockpile yard: scraped flat for the ore heaps, empty since the closing; the one open ground between the bench and the tailings')):
        words=(z+'  '+txt).split(); line=''
        for wd in words:
            if od.textlength(line+' '+wd,font=F(16))>720: od.text((x,y),line,font=F(16),fill=(215,220,225)); y+=21; line='   '+wd
            else: line=(line+' '+wd).strip() if line else wd
        od.text((x,y),line,font=F(16),fill=(215,220,225)); y+=27
    o.save(out); print(out,o.size)
