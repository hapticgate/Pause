# Record of the PixelLab keyframe run (2026-12-01), run from a scratch dir: old_cells.png was a contact sheet of the old Tide / Frost
# creature cells (the subject references). The key is read by plapi.py from Pause/.env inside the process; nothing here holds it.
import sys, json, concurrent.futures as cf
sys.path.insert(0,'.'); import plapi
from PIL import Image
W='/Users/sina/Developer/Pause/.claude/ws-whales/Pause/Assets/Art/Backgrounds/Resources/Worlds'
style=Image.open(W+'/Frost/Backdrop3/v2/mid.png').convert('RGB').crop((300,1900,556,2156))   # Port Halvard: harbour water, ice, pixel buildings
style.save('style_frost_v2.png')
old=Image.open('old_cells.png')
REF={'tide':old.crop((256,0,384,128)),'fwhale':old.crop((384,128,512,256)),'orca':old.crop((384,256,512,384)),'narwhal':old.crop((384,384,512,512))}
JOBS={
 'tide':(160,'top-down aerial view straight down from high altitude, a humpback whale mother and her small calf swimming side by side at the ocean surface, heads pointing up (north), long knobbly pectoral fins, dark slate-grey backs with pale mottling, thin white water foam hugging their backs, small ripples, centred, crisp gritty muted pixel art, transparent background'),
 'fwhale':(96,'top-down aerial view straight down from high altitude, a single pale white beluga whale swimming at the surface of icy arctic water, head pointing up (north), rounded melon head, small flippers, short fluke, faint ripples around it, centred, crisp muted pixel art, transparent background'),
 'orca':(96,'top-down aerial view straight down from high altitude, a pod of three orcas (killer whales) swimming together at the surface of icy arctic water, heads pointing up (north), black backs with tall black dorsal fins and grey saddle patches, small ripples around each, centred, crisp muted pixel art, transparent background'),
 'narwhal':(96,'top-down aerial view straight down from high altitude, a pod of three narwhals swimming together at the surface of icy arctic water, heads pointing up (north), mottled grey-brown backs, long thin spiral ivory tusks pointing forward, faint ripples, centred, crisp muted pixel art, transparent background'),
}
def run(k):
    sz,desc=JOBS[k]
    body={'description':desc,'image_size':{'width':sz,'height':sz},'no_background':True,'seed':7,
          'reference_images':[{'image':plapi.b64img(REF[k]),'size':{'width':128,'height':128},'usage_description':'the subject and its top-down pose (redraw it crisper)'}],
          'style_image':{'image':plapi.b64img(style),'size':{'width':256,'height':256},'usage_description':'pixel size, palette mood and crisp outline style of the game'}}
    r=plapi.call('POST','/generate-image-v2',body); job=r.get('background_job_id') or r.get('job_id')
    res=plapi.wait(job)
    if res.get('status')!='completed': return k, 'FAILED '+json.dumps(res)[:300]
    lr=res.get('last_response') or {}
    imgs=lr.get('images') or []
    for i,im in enumerate(imgs): plapi.decode(im).save(f'key_{k}_{i}.png')
    return k, len(imgs)
ks=sys.argv[1:] or list(JOBS)
with cf.ThreadPoolExecutor(4) as ex:
    for k,n in ex.map(run,ks): print(k,n)
print(plapi.call('GET','/balance')['subscription']['generations'])
