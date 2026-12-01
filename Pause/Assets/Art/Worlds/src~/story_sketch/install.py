"""Install a story loop into the game's Resources: python3 install.py <tide|verdant|frost> <graded tile.png>
(the tile: paint/<world>/mid_graded.png, or the bake's tile for a world with props baked on top). Data from <world>_data.py."""
import sys, os, json, shutil, numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
REPO=os.environ.get('REPO','/Users/sina/Developer/Pause/.claude/ws-backdrop-stories')
A=REPO+'/Pause/Assets/'; R=A+'Art/Backgrounds/Resources/Worlds/'
W,H=896,4096; S=1080*.98/896
def tile(src,dst):
    im=Image.open(src).convert('RGB'); assert im.size==(W,H)
    a=np.dstack([np.asarray(im),np.full((H,W),255,np.uint8)])
    Image.fromarray(a,'RGBA').save(dst,optimize=True); return np.asarray(im)
def half(rgb,dst,size=(448,2048)):
    Image.fromarray(rgb).resize(size,Image.LANCZOS).convert('RGBA').save(dst,optimize=True)
def blank(dst):
    im=Image.open(dst); Image.new('RGBA',im.size,(0,0,0,0)).save(dst,optimize=True)
def tide(src):
    d=R+'Tide/Backdrop3/v3/'; m=A+'Art/Worlds/Tide/placement_r3~/'
    tile(src,d+'mid.png')
    shutil.copyfile(HERE+'/tide_mask.txt',d+'mask.txt')
    keep=json.load(open(HERE+'/tide_discs.json'))
    json.dump(dict(sheetW=4,sheetH=4,sprites=[],tileW=W,tileH=H,S=S,frames=8,overlays=[],keepouts=keep),open(d+'overlays.json','w'),separators=(',',':'))
    json.dump(dict(units='tile texels (896 x 4096, y down, wraps); screen px = texels * 1080*.98/896',keepouts=keep),open(m+'keepout_tide_v3.json','w'))
    json.dump(dict(world='tide',layout=3,tile='Art/Worlds/Tide/backdrop_story_v3~ (the story loop) -> Tide/Backdrop3/v3/mid.png',S=S,
                   units='site_texel = tile texels; *_screen_px = px from the tile top-left on a 1080 px wide screen (texel * S)',overlays=[]),open(m+'install_tide_v3.json','w'))
    json.dump({},open(m+'overlays_src_v3.json','w'))
    blank(d+'flow.png')        # the current streaks drift over the whole ground: none over a drowned city (nothing moving passes over a painted roof)
def verdant(src):
    d=R+'Verdant/Backdrop3/v3/'
    ROLL=2100      # verdant data.py's ROLL: the plan's rows rolled down so the jungle band lies just above a run's first view
    Image.fromarray(np.roll(np.asarray(Image.open(src).convert('RGB')),ROLL,axis=0)).save(HERE+'/_v_rolled.png')
    rgb=tile(HERE+'/_v_rolled.png',d+'mid.png'); half(rgb,d+'sky.png')
    shutil.copyfile(HERE+'/verdant_mask.txt',d+'mask.txt')
    ov=json.load(open(d+'overlays.json'))
    for o in ov['overlays']: o['y']=(2752+ROLL)%H       # the last lifter's beacon rides with the ground
    json.dump(ov,open(d+'overlays.json','w'))
    json.dump(dict(keepouts=json.load(open(HERE+'/verdant_discs_final.json'))),open(d+'keepout.json','w'))
# Frost v2's regrade (2026-11-29, CI: "Frost/v2/mid under gameplay contrast guard as drawn (lum 0.275 <= .24)"): finish.py matched the old tile's lane
# median / p90 but left the loop's mean value at .167 against the old tile's .125, and FrostTuning.Brightness lifts it to .275 as drawn. One value
# curve v' = v^1.15 (hue and saturation kept, lamps at 1 stay 1) brings the mean to .129 and the drawn luminance to .226 (v1 draws .222). The
# designed sites' decals (frost_install_sites.py) are windows of this tile: they take the same curve, so their rings stay congruent.
FROST_GAMMA=1.15
def frost_regrade(a8, g=FROST_GAMMA):
    a=a8.astype(np.float64)/255; rgb=a[...,:3]; v=rgb.max(-1)
    k=np.where(v>1e-6,np.power(np.maximum(v,1e-6),g)/np.maximum(v,1e-6),1.0)
    out=a8.copy(); out[...,:3]=np.clip(np.rint(rgb*k[...,None]*255),0,255).astype(np.uint8); return out
def frost(src):
    d=R+'Frost/Backdrop3/v2/'
    tile(src,d+'mid.png')
    a=frost_regrade(np.asarray(Image.open(d+'mid.png').convert('RGBA'))); Image.fromarray(a,'RGBA').save(d+'mid.png',optimize=True); rgb=a[...,:3]
    # sky / far lie under the opaque loop: the same ground at half size, a step dimmer each (the old layers' medians: .11 / .14 against the mid's .165)
    half((rgb*.85).astype(np.uint8),d+'far.png'); half((rgb*.67).astype(np.uint8),d+'sky.png')
    shutil.copyfile(HERE+'/frost_mask.txt',d+'mask.txt')
    blank(d+'flow.png')        # the floe strip drifts over the whole ground: Port Halvard's floes are painted where the sea is

# Verdant v2 "Hullhaven, the Landing Delta" (2026-11-30): the swamp delta's story loop, installed as drawn (no roll: VerdantTuning.StartV[2] sets the
# first view). The r1 tile, its prop overlays and its data go to Art/Worlds/Verdant/backdrop_v2_r1_old~ first (kept, not imported). Every Verdant
# ground takes the shot line's soft knee in LINEAR light (VerdantShotVisibilityTest; backdrop_r1~/build_r1.py knee). The one overlay is the survey
# mast's beacon on the karst (v3's beacon strip, the same 8 frames), at BEACON (tile texels, measured on the painting).
BEACON=(323,397)          # (moved from (251,437) with the 2026-12-01 canopy repaint: the mast is now drawn on the post's east side)
def knee_rgb(a8, t=.12, s=.35):
    a=a8.astype(np.float64)/255
    lin=np.where(a<=.04045,a/12.92,((a+.055)/1.055)**2.4); y=lin@np.array([.2126,.7152,.0722])
    lin=lin*np.where(y>t,(t+(y-t)*s)/np.maximum(y,1e-6),1.0)[...,None]
    a=np.where(lin<=.0031308,lin*12.92,1.055*np.power(np.maximum(lin,0),1/2.4)-.055)
    return np.clip(np.rint(a*255),0,255).astype(np.uint8)
def verdant2(src):
    d=R+'Verdant/Backdrop3/v2/'; old=A+'Art/Worlds/Verdant/backdrop_v2_r1_old~/'
    if not os.path.isdir(old):
        os.makedirs(old)
        for f in sorted(os.listdir(d)):
            if not f.endswith('.meta'): shutil.copyfile(d+f,old+f)
    for f in os.listdir(d):
        if f.startswith('ov_'): os.remove(d+f)            # the r1 props' strips (starship, stilt villages, crash plane): retired with their props
    rgb=knee_rgb(np.asarray(Image.open(src).convert('RGB')))
    # the island's high nose (the commons and the paddies: sunlit lime meadow) is the one stretch brighter than a landmark may be under the lane
    # (VerdantBakedTest: mean luminance <= .34 inside every keep-out disc; measured .348 on a paddies disc): a soft local dim there, x .92 at its heart
    yy,xx=np.mgrid[0:H,0:W]; e=((xx-490)/230.)**2+((yy-1150)/200.)**2
    k=1-.08*np.clip((1.6-e)/.6,0,1)
    rgb=np.clip(np.rint(rgb*k[...,None]),0,255).astype(np.uint8)
    Image.fromarray(rgb).save(HERE+'/_v2_knee.png')
    rgb=tile(HERE+'/_v2_knee.png',d+'mid.png'); half(rgb,d+'sky.png')
    json.dump(dict(knee=[.12,.35]),open(d+'grade.json','w'))
    shutil.copyfile(HERE+'/verdant2_mask.txt',d+'mask.txt')
    shutil.copyfile(R+'Verdant/Backdrop3/v3/ov_0.png',d+'ov_0.png')
    json.dump(dict(overlays=[dict(i=0,kind='beacon',x=BEACON[0],y=BEACON[1],px=48.0,py=48.0,w=96,h=96)]),open(d+'overlays.json','w'))
    json.dump(dict(keepouts=json.load(open(HERE+'/verdant2_discs.json'))),open(d+'keepout.json','w'))

# Verdant v1 "The Highland Edge" (Autumn Canopy, 2026-11-30): the highland story loop, installed as drawn (no roll: VerdantTuning.StartV[1]). As v2:
# the r1 tile, its prop overlays and its data go to Art/Worlds/Verdant/backdrop_v1_r1_old~ first; the shot line's knee; one overlay, the colony
# stream gauge's beacon on the Great Fall's lip, at BEACON1 (tile texels, measured on the painting); the alive pass (alive.py verdant1) adds the rest.
BEACON1=(530,1940)
def verdant1(src):
    d=R+'Verdant/Backdrop3/v1/'; old=A+'Art/Worlds/Verdant/backdrop_v1_r1_old~/'
    if not os.path.isdir(old):
        os.makedirs(old)
        for f in sorted(os.listdir(d)):
            if not f.endswith('.meta'): shutil.copyfile(d+f,old+f)
    for f in os.listdir(d):
        if f.startswith('ov_'): os.remove(d+f)            # the r1 props' strips (starship, rope bridge, terraces): retired with their props
    rgb=knee_rgb(np.asarray(Image.open(src).convert('RGB')))
    Image.fromarray(rgb).save(HERE+'/_v1_knee.png')
    rgb=tile(HERE+'/_v1_knee.png',d+'mid.png'); half(rgb,d+'sky.png')
    json.dump(dict(knee=[.12,.35]),open(d+'grade.json','w'))
    shutil.copyfile(HERE+'/verdant1_mask.txt',d+'mask.txt')
    shutil.copyfile(R+'Verdant/Backdrop3/v3/ov_0.png',d+'ov_0.png')
    json.dump(dict(overlays=[dict(i=0,kind='beacon',x=BEACON1[0],y=BEACON1[1],px=48.0,py=48.0,w=96,h=96)]),open(d+'overlays.json','w'))
    json.dump(dict(keepouts=json.load(open(HERE+'/verdant1_discs.json'))),open(d+'keepout.json','w'))
if __name__=='__main__': globals()[sys.argv[1]](sys.argv[2])
