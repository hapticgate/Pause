# Ship-weapon art helper: PixelLab calls (logged to calls.tsv), never prints the key.
import io, os, sys, json, time, base64, urllib.request
sys.path.insert(0, '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/pl')
import plapi
from PIL import Image
SW = '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/sw'
RAW = SW + '/raw'
CAP = 900  # generations this job may spend

def gens():
    return plapi.call('GET', '/balance')['subscription']['generations']

def b64(im):
    b = io.BytesIO(); im.save(b, 'PNG'); return base64.b64encode(b.getvalue()).decode()

def ref(im, use=None):
    im = im.convert('RGBA'); d = {'image': {'base64': b64(im)}, 'size': {'width': im.width, 'height': im.height}}
    if use: d['usage_description'] = use
    return d

START = 3825.0  # balance when this job began (upper bound of what it spent: other agents share the balance)

def spent():
    return START - gens()

def spent_logged():
    p = SW + '/calls.tsv'
    if not os.path.exists(p): return 0
    n = 0
    for line in open(p).read().splitlines():
        q = line.split('\t')
        if len(q) > 6:
            try: n += max(0, float(q[4]) - float(q[5]))
            except ValueError: pass
    return n

def log(key, ep, prompt, g0, g1, out):
    with open(SW + '/calls.tsv', 'a') as f:
        f.write('\t'.join([time.strftime('%H:%M:%S'), key, ep, prompt.replace('\t', ' ').replace('\n', ' ')[:300], str(g0), str(g1), out]) + '\n')

def images_of(res):
    out = []
    for im in (res.get('last_response') or {}).get('images') or []:
        b = (im.get('base64') if isinstance(im, dict) else im).split(',', 1)[-1]
        out.append(Image.open(io.BytesIO(base64.b64decode(b))).convert('RGBA'))
    return out

def _run(ep, body, tries=4):
    res = {}
    for a in range(tries):
        try:
            r = plapi.call('POST', ep, body); res = plapi.wait(r.get('background_job_id') or r.get('id'))
            if res.get('status') == 'completed': return res
        except Exception as e:
            res = {'status': 'failed', 'e': str(e)[:300]}
            if '429' in str(e): time.sleep(25); continue
        time.sleep(5)
    return res

def gen(key, tag, prompt, size, style=None, refs=(), opts=None, nobg=True, seed=None, palette=None):
    if spent() >= CAP: raise RuntimeError('budget cap reached')
    d = f'{RAW}/{key}'; os.makedirs(d, exist_ok=True)
    body = {'description': prompt[:2000], 'image_size': {'width': size[0], 'height': size[1]}, 'no_background': nobg,
            'reference_images': [ref(r[0], r[1]) for r in refs]}
    if seed is not None: body['seed'] = seed
    if palette: body['target_palette'] = palette
    if style is not None:
        body['style_image'] = ref(style)
        body['style_options'] = opts or {'color_palette': False, 'outline': True, 'detail': True, 'shading': True}
    g0 = gens(); res = _run('/generate-image-v2', body)
    ims = images_of(res)
    for i, im in enumerate(ims): im.save(f'{d}/{tag}_{i}.png')
    g1 = gens()
    log(key, 'generate-image-v2', prompt, g0, g1, f'{tag} x{len(ims)}' if ims else res.get('status', '?') + ' ' + str(res.get('e', ''))[:120])
    return ims

def animate(key, tag, first, action, frames=8, last=None, seed=0):
    if spent() >= CAP: raise RuntimeError('budget cap reached')
    d = f'{RAW}/{key}'; os.makedirs(d, exist_ok=True)
    body = {'first_frame': {'type': 'base64', 'base64': b64(first)}, 'action': action, 'frame_count': frames, 'no_background': True, 'seed': seed}
    if last is not None: body['last_frame'] = {'type': 'base64', 'base64': b64(last)}
    g0 = gens(); res = _run('/animate-with-text-v3', body, 3)
    ims = images_of(res)
    for i, im in enumerate(ims): im.save(f'{d}/{tag}_f{i}.png')
    g1 = gens()
    log(key, 'animate-with-text-v3', action, g0, g1, f'{tag} x{len(ims)}' if ims else res.get('status', '?') + ' ' + str(res.get('e', ''))[:120])
    return ims

def vfx(key, tag, description, sprite=None, artist='lite'):
    if spent() >= CAP: raise RuntimeError('budget cap reached')
    d = f'{RAW}/{key}'; os.makedirs(d, exist_ok=True)
    body = {'description': description, 'artist': artist, 'name': f'{key}_{tag}'}
    if sprite is not None: body['sprite'] = 'data:image/png;base64,' + b64(sprite)
    g0 = gens(); res = _run('/vfx', body, 2)
    lr = res.get('last_response') or {}
    files = lr.get('files') or {}
    got = []
    items = files.items() if isinstance(files, dict) else [(f.get('name', str(i)), f.get('url')) for i, f in enumerate(files)]
    for name, url in items:
        if isinstance(url, dict): url = url.get('url')
        if not url or not (str(name).endswith('.png') or str(name).endswith('.json') or str(name).endswith('.gif')): continue
        p = f'{d}/{tag}_{os.path.basename(str(name))}'
        with urllib.request.urlopen(url, timeout=120) as r: open(p, 'wb').write(r.read())
        got.append(p)
    json.dump({k: v for k, v in lr.items() if k not in ('conversation',)}, open(f'{d}/{tag}_vfx.json', 'w'), indent=1, default=str)
    if lr.get('conversation') is not None: json.dump(lr['conversation'], open(f'{d}/{tag}_conv.json', 'w'), default=str)
    g1 = gens()
    log(key, 'vfx-' + artist, description, g0, g1, ';'.join(os.path.basename(p) for p in got) or res.get('status', '?') + ' ' + str(res.get('e', ''))[:120])
    return got, lr

def edit(key, tag, images, description, size=None, seed=None):
    if spent() >= CAP: raise RuntimeError('budget cap reached')
    d = f'{RAW}/{key}'; os.makedirs(d, exist_ok=True)
    size = size or (images[0].width, images[0].height)
    body = {'method': 'edit_with_text', 'description': description[:2000], 'no_background': True,
            'image_size': {'width': size[0], 'height': size[1]},
            'edit_images': [{'image': {'type': 'base64', 'base64': b64(im.convert('RGBA'))}, 'width': im.width, 'height': im.height} for im in images]}
    if seed is not None: body['seed'] = seed
    g0 = gens(); res = _run('/edit-images-v2', body, 3)
    ims = images_of(res)
    for i, im in enumerate(ims): im.save(f'{d}/{tag}_{i}.png')
    g1 = gens()
    log(key, 'edit-images-v2', description, g0, g1, f'{tag} x{len(ims)}' if ims else res.get('status', '?') + ' ' + str(res.get('e', ''))[:160])
    return ims
