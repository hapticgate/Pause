"""Frost v2 (Port Halvard): install the designed sites baked by bake_frost.py (decal windows of the NEW loop + overlay strips) into
Backdrop3/v2/sites/ and write layout.json. The loop is 896 x 4096 texels (FrostTuning.TileTexels); a ground lamp is in tile texels."""
import json, os, re, shutil, sys
import numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
REPO=os.environ.get('REPO','/Users/sina/Developer/Pause/.claude/ws-backdrop-stories')+'/Pause/Assets'
ART=REPO+'/Art/Backgrounds/Resources/Worlds/Frost/Backdrop3'
NAMES=["whale","orca","station","lab","icebreaker","plane","snowcat","radar","fishcamp","flares","tanker","bears","narwhal","sonde","seals","heli","starship"]
TW,TH=896,4096; HIDE=24; v=2
src=open(REPO+'/Scripts/Worlds/Backdrop/FrostGroundLights.cs').read()
lights=re.findall(r'"([^"]*)"',re.search(r'Points =\s*\{(.*?)\};',src,re.S).group(1))
bd=f'{HERE}/baked/frost_v{v}'; cfg=json.load(open(f'{HERE}/sites/frost_v{v}.json'))
dec=json.load(open(f'{bd}/decals.json')); out=f'{ART}/v{v}/sites'
mid=np.array(Image.open(f'{ART}/v{v}/mid.png').convert('RGBA')).astype(int)
keepnames={s['name'] for s in cfg['sites'] if not s.get('skip')}
for f in os.listdir(out):
    if (f.startswith('decal_') or f.startswith('ov_')) and f.endswith('.png'):
        base=f[:-4]; nm=base.split('_')[1]
        if nm not in keepnames or (f.startswith('ov_') and not os.path.exists(f'{bd}/{f}')):
            os.remove(f'{out}/{f}'); os.path.exists(f'{out}/{f}.meta') and os.remove(f'{out}/{f}.meta'); print('removed',f)
sites=[]
for name,o in dec.items():
    if name not in keepnames: continue
    # (a decal cut from the loop before install.frost_regrade takes the same curve as the installed tile, so its ring stays congruent)
    from install import frost_regrade
    im=np.array(Image.open(f'{bd}/decal_{name}.png').convert('RGBA'))
    if os.environ.get('FROST_DECALS_REGRADED')!='1': im=frost_regrade(im)
    Image.fromarray(im,'RGBA').save(f'{out}/decal_{name}.png',optimize=True); im=im.astype(int); assert im.shape[1]==o['w'] and im.shape[0]==o['h'],name
    props=[]
    for k,p in enumerate(o['props']):
        shutil.copyfile(f'{bd}/{p["ov"]}',f'{out}/{p["ov"]}'); ov=Image.open(f'{bd}/{p["ov"]}')
        anim=np.asarray(ov)[...,3].max()>0
        props.append(dict(kind=NAMES.index(p['kind']),name=p['kind'],var=p['var'],x=p['x'],y=p['y'],dx=(p['x']-o['x0'])%TW,dy=(p['y']-o['y0'])%TH,px=p['piv'][0],py=p['piv'][1],
                          fw=ov.size[0]//8,fh=ov.size[1],strip=os.path.splitext(p['ov'])[0],draw=bool(anim),mirror=bool(p['mirror'])))
        assert 0<=props[-1]['dx']<o['w'] and 0<=props[-1]['dy']<o['h'],(name,k)
    discs=[dict(dx=(d[0]-o['x0'])%TW,dy=(d[1]-o['y0'])%TH,r=d[2]) for d in o['keepout']]
    hide=[]
    for i,it in enumerate(lights[v].split(';') if lights[v] else []):
        x,y,_=it.split(','); dx=(float(x)+.5-o['x0'])%TW; dy=(float(y)+.5-o['y0'])%TH
        if dx>=o['w'] or dy>=o['h']: continue
        ix,iy=int(dx),int(dy); d=0
        for yy in range(iy-1,iy+2):
            for xx in range(ix-1,ix+2):
                if 0<=yy<o['h'] and 0<=xx<o['w'] and im[yy,xx,3]>0: d=max(d,np.abs(im[yy,xx,:3]-mid[(yy+o['y0'])%TH,(xx+o['x0'])%TW,:3]).max())
        if d>HIDE: hide.append(i)
    sites.append(dict(name=name,x0=o['x0'],y0=o['y0'],w=o['w'],h=o['h'],props=props,discs=discs,hide=hide))
creatures=[dict(kind=NAMES.index(c['kind']),name=c['kind'],var=c['var'],x=c['x'],y=c['y']) for c in cfg.get('creatures',[])]
json.dump(dict(S=1.18125,sites=sites,creatures=creatures),open(f'{out}/layout.json','w'),indent=1)
json.dump({k:v_ for k,v_ in dec.items() if k in keepnames},open(f'{out}/decals.json','w'),indent=1)
print([s['name'] for s in sites],'hide',[(s['name'],s['hide']) for s in sites if s['hide']],'creatures',len(creatures))
