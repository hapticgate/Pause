"""Wing-ammo PixelLab generation. usage: wa.py Ship [Ship...]   (key read by plapi, never printed)"""
import sys, os, io, base64, json, time
from concurrent.futures import ThreadPoolExecutor
from PIL import Image
import plapi
W=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','..','Resources'))
OUT=os.environ.get('WA_OUT',os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','raw'))
COMMON=(' Top-down view, seen from directly above, pointing straight UP. Crisp pixel art for a neon 2D space shooter, '
        'a 1 px dark ink outline, hard stepped shading, a few bright glowing pixels so it reads as LOADED and ARMED. '
        'Slim and vertical, centred, fills most of the image height. Transparent background. No text, no pink, no magenta.')
A={
 'NeonComet':('scarlet crimson red, gold and electric cyan-white','a slim armoured launch canister pointing up: crimson red casing with two gold bands and a glowing cyan-white comet core shining out of a window at its nose'),
 'VoltViper':('electric blue, cyan, white and a little gold','a slim blue capacitor cell pointing up with a gold cap, crackling cyan lightning coiled around its body, white-hot tip'),
 'SolarFang':('solar gold, blazing orange and white-hot yellow','a curved sunfire fang cartridge pointing up: a gold casing holding a white-hot curved flame blade, orange glow'),
 'CrimsonHalo':('scarlet crimson red, polished gold and a cyan glow','a slim crimson rail slug round pointing up with two glowing gold halo rings around it and a white-hot tip'),
 'IonLancer':('royal blue, ice white and electric cyan','a slim royal blue ion lance cell pointing up with three short prongs at its base and a white-cyan glowing tip'),
 'JadePhantom':('jade green, mint, pale ghostly white and a little gold','a small glass capsule pointing up with gold end caps, full of swirling glowing jade ghost-fire with a white core'),
 'GoldWarden':('gold, amber, dark navy and a cyan glow','a gold missile pointing up with a navy nose band, small swept fins and a lit amber light, cyan glint at the tip'),
 'Lightning':('electric yellow, white, cyan and a little red','a gold javelin rocket pointing up with two cyan coil rings and yellow electric sparks crackling at its tip'),
 'Ligher':('fire red, orange, yellow flame and dark steel','a small red steel fuel canister pointing up with a lit orange and yellow pilot flame at its nozzle on top'),
 'Paranoid':('toxic green, cyan, white and a scarlet iris','a green armoured pod pointing up with a single wide open glowing cyan eye in its middle and short spikes along its sides'),
 'Ninja':('steel indigo blue, ice blue and glowing cyan','two folded steel-indigo shuriken stacked in a slim clip pointing up, glowing cyan blade edges'),
 'Saboteur':('violet purple, gunmetal steel, electric cyan and a scarlet red light','a violet spiked limpet mine held in a gunmetal clamp, a blinking red light on top and a cyan glow core'),
 'UFO':('violet purple, glowing cyan crystal, warm gold lights','a tiny violet probe saucer docked upright in a slim gunmetal clamp, cyan crystal dome, three gold lights'),
 'Dove':('white and silver, teal, warm gold, a little cyan','a sleek glowing white-and-silver feather dart pointing up with a gold quill tip and teal light along its vane'),
 'Turtle':('bronze, brass gold and glowing cyan','a compact bronze shell disc of hexagon plates held upright in a brass clamp, its cyan core glowing'),
 'Paragon':('scarlet red, white, royal blue and glowing cyan','a small nuclear warhead pointing up with red and white hazard stripes, small swept fins and a glowing cyan core window'),
}
def b64(im):
    b=io.BytesIO(); im.save(b,'PNG'); return base64.b64encode(b.getvalue()).decode()
def ref(im,use=None):
    im=im.convert('RGBA'); d={'image':{'base64':b64(im)},'size':{'width':im.width,'height':im.height}}
    if use: d['usage_description']=use
    return d
def shotcell(ship):
    im=Image.open(f'{W}/Weapons/{ship}.png').convert('RGBA'); c=im.width//16
    return im.crop((4*c,c,5*c,2*c)).resize((64,64),Image.NEAREST)
def hull(ship):
    d=json.load(open(f'{W}/ShipArt/{ship}/{ship}_data.json'))['rect']; im=Image.open(f'{W}/ShipArt/{ship}/{ship}.png').convert('RGBA').crop((0,0,256,256))
    return im.crop((d['x'],256-d['y']-d['h'],d['x']+d['w'],256-d['y']))
def gen(ship):
    pal,desc=A[ship]; d=f'{OUT}/{ship}'; os.makedirs(d,exist_ok=True)
    if os.path.exists(f'{d}/ammo_0.png'): return ship+' cached'
    body={'description':('A loaded ultimate-weapon munition that hangs under a spaceship wing: '+desc+'. Colours: '+pal+'.'+COMMON)[:2000],
          'image_size':{'width':64,'height':64},'no_background':True,
          'reference_images':[ref(hull(ship),'colour palette and pixel style only: '+pal)],
          'style_image':ref(shotcell(ship)),'style_options':{'color_palette':False,'outline':True,'detail':True,'shading':True}}
    g0=plapi.call('GET','/balance')['subscription']['generations']
    for a in range(4):
        try:
            r=plapi.call('POST','/generate-image-v2',body); res=plapi.wait(r.get('background_job_id') or r.get('id'))
            if res.get('status')=='completed': break
        except Exception as e:
            res={'status':'failed','e':str(e)[:200]}
            if '429' in str(e): time.sleep(25); continue
        time.sleep(5)
    ims=[]
    for i,im in enumerate((res.get('last_response') or {}).get('images') or []):
        b=(im.get('base64') if isinstance(im,dict) else im).split(',',1)[-1]
        p=Image.open(io.BytesIO(base64.b64decode(b))).convert('RGBA'); p.save(f'{d}/ammo_{i}.png'); ims.append(p)
    g1=plapi.call('GET','/balance')['subscription']['generations']
    return f'{ship}: {len(ims)} images, cost {g0-g1} ({res.get("status")} {res.get("e","")})'
if __name__=='__main__':
    with ThreadPoolExecutor(4) as ex:
        for r in ex.map(gen, sys.argv[1:]): print(r, flush=True)
