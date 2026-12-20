#!/usr/bin/env python3
"""Generates Pause/Assets/Scripts/Gameplay/Roster/RosterV3Data.cs from the approved v3 roster plan.

Sources (kept next to this file): fusions_v2.json (the 100 approved legendary fusions), fusion_rows.json (the per-fusion
delivery / target / shape / cadence table from ATTACK_VET.md section 4). Run: python3 Tools/roster-v3/gen_roster_v3.py
"""
import json, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'Pause', 'Assets', 'Scripts', 'Gameplay', 'Roster', 'RosterV3Data.cs')

def pascal(n): return re.sub(r'[^A-Za-z0-9]', '', n.title().replace("'", ''))
def snake(n): return re.sub(r'[^a-z0-9]+', '_', n.lower()).strip('_')
def slug(n): return re.sub(r'[^a-z0-9]', '', n.lower())

# (display name, enum member, save key (old keys kept: saves), art key (PickDrones/<art>_L1..L7), rarity, signature ship or '')
DRONES = [
  ('PICKET', 'Gunner', 'gunner', 'picket', 'Common', 'NeonComet'),
  ('THUNDERHEAD', 'TeslaCoil', 'tesla_coil', 'thunderhead', 'Epic', 'VoltViper'),
  ('SOLAR MORTAR', 'Burn', 'burn', 'solarmortar', 'Rare', 'SolarFang'),
  ('CORONA', 'Corona', 'corona', 'corona', 'Epic', 'CrimsonHalo'),
  ('LANCER', 'Lance', 'lance', 'lancer', 'Rare', 'IonLancer'),
  ('CRYO CASTER', 'FrostRounds', 'frost_rounds', 'cryocaster', 'Rare', 'JadePhantom'),
  ('SENTRY', 'Sentry', 'sentry', 'sentry', 'Common', 'GoldWarden'),
  ('FALCON', 'Hunter', 'hunter', 'falcon', 'Common', 'Lightning'),
  ('BEACON', 'NovaPulse', 'nova_pulse', 'beacon', 'Epic', 'Ligher'),
  ('SINGULARITY', 'Gravity', 'gravity', 'singularity', 'Legendary', 'Paranoid'),
  ('SAW MOON', 'OrbitBlade', 'orbit_blade', 'sawmoon', 'Rare', 'Ninja'),
  ('MINELAYER', 'MineLayer', 'mine_layer', 'minelayer', 'Common', 'Saboteur'),
  ('SCAVENGER', 'Magnet', 'magnet', 'scavenger', 'Rare', 'UFO'),
  ('TAILGUNNER', 'Sweeper', 'sweeper', 'tailgunner', 'Common', 'Dove'),
  ('PINBALL', 'Pinball', 'pinball', 'pinball', 'Rare', 'Turtle'),
  ('MISSILE POD', 'MissilePod', 'missile_pod', 'missilepod', 'Epic', 'Paragon'),
  ('PRISM RING', 'PrismRing', 'prism_ring', 'prismring', 'Epic', ''),
  ('ARC WELDER', 'ArcWelder', 'arc_welder', 'arcwelder', 'Epic', ''),
]
# modules: display, enum, key (chip art PickChips/<key>), rarity, class (Shot/Perk), one-line effect
MODULES = [
  ('TWIN', 'Twin', 'twin', 'Common', 'Shot'), ('RAPID', 'Rapid', 'rapid', 'Common', 'Shot'), ('PIERCE', 'Pierce', 'pierce', 'Common', 'Shot'),
  ('BIG SHOT', 'BigShot', 'big_shot', 'Common', 'Shot'), ('SPLIT', 'Split', 'split', 'Rare', 'Shot'), ('RICOCHET', 'Ricochet', 'ricochet', 'Rare', 'Shot'),
  ('CRIT', 'Crit', 'crit', 'Rare', 'Shot'), ('ARC', 'Arc', 'arc', 'Epic', 'Shot'), ('ECHO', 'Echo', 'echo', 'Epic', 'Perk'),
  ('OVERCLOCK', 'Overclock', 'overclock', 'Epic', 'Perk'), ('TIME SHARD', 'TimeShard', 'time_shard', 'Epic', 'Perk'),
  ('AMPLIFIER', 'Amplifier', 'amplifier', 'Rare', 'Perk'), ('STARDUST SIPHON', 'Siphon', 'siphon', 'Rare', 'Perk'), ('LUCKY STAR', 'LuckyStar', 'lucky_star', 'Rare', 'Perk'),
  ('PLATING', 'Plating', 'plating', 'Rare', 'Perk'), ('AFTERBURNER', 'Afterburner', 'afterburner', 'Common', 'Perk'),
  ('PHASE COIL', 'PhaseCoil', 'phase_coil', 'Rare', 'Perk'), ('PAUSE CELL', 'PauseCell', 'pause_cell', 'Epic', 'Perk'), ('TRACTOR', 'Tractor', 'tractor', 'Common', 'Perk'),
]
# evolutions: display, drone display, module display, family (element). Existing enum members keep their save keys.
EVOS = [
  ('Buzzsaw Halo', 'SAW MOON', 'RICOCHET', 'blade', 'BuzzsawHalo', 'buzzsaw_halo'),
  ('Spectrum', 'PRISM RING', 'SPLIT', 'beam', 'Spectrum', 'spectrum'),
  ('Plasma Mantle', 'CORONA', 'ARC', 'fire', 'PlasmaMantle', 'plasma_mantle'),
  ('Storm Front', 'THUNDERHEAD', 'ARC', 'storm', 'StormFront', 'storm_front'),
  ('Hyperball', 'PINBALL', 'OVERCLOCK', 'kinetic', 'Hyperball', 'hyperball'),
  ('Plasma Scythe', 'ARC WELDER', 'BIG SHOT', 'blade', 'PlasmaScythe', 'plasma_scythe'),
  ('Gatling Wing', 'PICKET', 'RAPID', 'kinetic', 'GatlingWing', 'gatling_wing'),
  ('Deadeye', 'FALCON', 'CRIT', 'beam', 'Deadeye', 'deadeye'),
  ('Railgun', 'LANCER', 'PIERCE', 'beam', 'Railgun', 'railgun'),
  ('Cluster Swarm', 'MISSILE POD', 'SPLIT', 'blast', 'ClusterSwarm', 'cluster_swarm'),
  ('Solar Flare', 'SOLAR MORTAR', 'BIG SHOT', 'fire', 'SolarFlare', 'solar_flare'),
  ('Absolute Zero', 'CRYO CASTER', 'TIME SHARD', 'ice', 'AbsoluteZero', 'absolute_zero'),
  ('Event Horizon', 'SINGULARITY', 'LUCKY STAR', 'gravity', 'EventHorizon', 'event_horizon'),
  ('Demolition Field', 'MINELAYER', 'CRIT', 'blast', 'DemolitionField', 'demolition_field'),
  ('Flak Curtain', 'TAILGUNNER', 'TWIN', 'kinetic', 'FlakCurtain', 'flak_curtain'),
  ('Fortress', 'SENTRY', 'ECHO', 'guard', 'Fortress', 'fortress'),
  ('Salvage Fleet', 'SCAVENGER', 'STARDUST SIPHON', 'greed', 'SalvageFleet', 'salvage_fleet'),
  ('Vanguard', 'PICKET', 'AMPLIFIER', 'kinetic', 'Vanguard', 'vanguard'),
  ('Warhead', 'MISSILE POD', 'AMPLIFIER', 'blast', 'Warhead', 'warhead'),
  ('Pulsar', 'BEACON', 'OVERCLOCK', 'storm', 'Pulsar', 'pulsar'),
]
# evolutions whose behaviour already exists in DroneForms / the guns (they only gain E-levels): the rest run on RosterAttacks
EXISTING_EVO = {'BuzzsawHalo', 'Deadeye', 'Railgun', 'ClusterSwarm', 'StormFront'}

# attack specs: kind, aim, fx(list), pattern, every, count, dmg, radius, dur, speed
# kinds: Aura Volley Beam Blade Ball Trap Zone Chain Support Summon Turret Pulse
SPEC = {
  # the four new drones (L1..L7 scale in RosterAttacks.Scale)
  'Corona':      ('Aura',  'Ship',    ['Burn'],          0, .5, 1, .5, .85, 0, 0),
  'PrismRing':   ('Blade', 'Ship',    ['Shock'],         1, .25, 1, .5, 1.5, 0, 90),
  'Pinball':     ('Ball',  'Screen',  [],                0, .4, 1, 1.0, .22, 0, 5),
  'ArcWelder':   ('Blade', 'Ship',    ['Shock'],         2, 1.8, 1, 1.0, 1.3, 0, 0),
  # the 15 evolutions that are new behaviour
  'Spectrum':    ('Blade', 'Ship',    ['Shock'],         3, .2, 4, .5, 1.9, 0, 45),
  'PlasmaMantle':('Aura',  'Ship',    ['Burn', 'Shock'], 1, .3, 1, .75, 1.8, 0, 0),
  'Hyperball':   ('Ball',  'Screen',  ['Shock'],         1, .35, 3, 1.2, .24, 0, 8),
  'PlasmaScythe':('Blade', 'Ship',    ['Burn'],          4, .4, 1, 1.0, 2.8, 0, 120),
  'GatlingWing': ('Volley','Column',  [],                0, .22, 2, .4, 0, 0, 12),
  'SolarFlare':  ('Volley','Densest', ['Burn'],          3, 3.2, 1, 2.5, 1.6, 6, 6),
  'AbsoluteZero':('Pulse', 'Ship',    ['Freeze'],        0, 6, 1, .8, 2.6, 3.2, 0),
  'EventHorizon':('Zone',  'Densest', ['Pull', 'Dust'],  1, 5, 1, .6, 2.2, 4, 0),
  'DemolitionField':('Trap','Ahead',  [],                0, .7, 12, 3, 1.2, 8, 0),
  'FlakCurtain': ('Volley','Rear',    [],                5, 1.4, 2, .8, .9, 0, 7),
  'Fortress':    ('Turret','Pause',   [],                0, 1.0, 4, 1.0, 0, 0, 10),
  'SalvageFleet':('Summon','Ship',    ['Dust'],          1, 1.5, 3, .8, 0, 0, 7),
  'Vanguard':    ('Support','Ship',   ['Mark'],          0, 4, 1, .25, 0, 0, 0),
  'Warhead':     ('Volley','Toughest',['Burn'],          3, 4.5, 1, 6, 1.7, 0, 5),
  'Pulsar':      ('Pulse', 'Ship',    ['Shock'],         0, 3, 1, 1.0, 3.2, 0, 0),
}

def derive(name, delivery, aim, shape, cad, special, combo, attack):
  kind = {'trap': 'Trap', 'zone': 'Zone', 'projectile': 'Volley', 'beam': 'Beam', 'melee': 'Blade', 'body': 'Ball', 'chain': 'Chain',
          'deployable': 'Turret', 'support': 'Support', 'summon': 'Summon'}[delivery]
  t = (shape + ' ' + special + ' ' + attack + ' ' + combo).lower()
  fx = []
  c = combo.lower()
  if re.search(r'\bice\b|freez|frost|shatter|glaci|rime|blizzard', t): fx.append('Freeze')
  if re.search(r'\bfire\b|burn|ignite|flame|torch|lava|napalm|sun\b|scorch|melt|pyre|ember|heat', t): fx.append('Burn')
  if re.search(r'storm|lightning|shock|bolt|thunder|emp\b|tesla|zap|static|arc\b', t): fx.append('Shock')
  if re.search(r'gravity|pull|well|implosion|vortex|drag|singularity|suck|accretion|black hole', t): fx.append('Pull')
  if re.search(r'greed|loot|dust|pickup|scrap|slag|harvest|hoard|salvage', t): fx.append('Dust')
  if re.search(r'mark|reticle|spotted|crit', t): fx.append('Mark')
  fx = fx[:3]
  a = aim.lower()
  if re.search(r'toughest|heaviest|healthiest|high-value|priority|big enemy', a): ai = 'Toughest'
  elif re.search(r'densest|group|most enemies|thickest', a): ai = 'Densest'
  elif 'farthest' in a: ai = 'Farthest'
  elif re.search(r'pause point|anchor|post', a): ai = 'Pause'
  elif re.search(r'rear|behind|tail', a): ai = 'Rear'
  elif re.search(r'column|lane|forward|ahead|straight', a): ai = 'Column'
  elif re.search(r'screen|row|band|upper|grid|border|top', a): ai = 'Screen'
  elif re.search(r'around|aura|near the ship|all round|ship', a): ai = 'Ship'
  else: ai = 'Nearest'
  s = shape.lower()
  pattern = 0
  if kind == 'Volley':
    if re.search(r'homing|missile|swarm|seek', s + attack.lower()): pattern = 2
    if re.search(r'lob|arc|rain|high', s): pattern = 3
    if re.search(r'fan|wedge|cone|comb|v ', s): pattern = 1
    if re.search(r'ring|encircle|swivel|radial', s): pattern = 4
    if re.search(r'spiral|curve|sling', s): pattern = 5
  elif kind == 'Beam':
    pattern = 2 if re.search(r'grid|lattice|lines|converging|wheel|fan', s) else (1 if re.search(r'target|curve|bank|zig', s + ai.lower()) else 0)
  elif kind == 'Blade':
    pattern = 2 if re.search(r'line|patrol|rift|vertical', s) else (1 if re.search(r'rotat|hand|arm|flail|swing|wheel', s) else 0)
  elif kind == 'Ball':
    pattern = 1 if re.search(r'lap|border|rail|sling|rally', s) else (2 if 'dash' in s or 'ram' in attack.lower() else 0)
  m = re.search(r'(\d+) s\b', cad)
  cl = cad.lower()
  if m: every = float(m.group(1))
  elif 'charge' in cl: every = 6.0
  elif 'sustained' in cl: every = .5
  elif 'rhythm' in cl or 'beat' in cl or 'bar' in cl: every = 2.0
  elif re.search(r'on kill|on crit|conditional|reactive|stack|build|cycle|count|trigger', cl): every = 3.0
  elif 'burst' in cl: every = 4.5
  else: every = 3.5
  cnt_m = re.search(r'\b(\d|two|three|four|five|six)\b (beams|lines|slugs|discs|rows|blades|pods|bolts|missiles|balls|mines|arcs|streams|shots|wisps|suns|rings|prisms)', attack.lower())
  words = {'two': 2, 'three': 3, 'four': 4, 'five': 5, 'six': 6}
  count = 1
  if cnt_m:
    g = cnt_m.group(1); count = int(g) if g.isdigit() else words[g]
  base_count = {'Volley': 3, 'Blade': 2, 'Ball': 1, 'Trap': 4, 'Zone': 1, 'Chain': 4, 'Summon': 3, 'Turret': 1, 'Beam': 1, 'Support': 1}[kind]
  count = max(count, base_count) if not cnt_m else count
  if kind == 'Ball' and re.search(r'split|swarm|merge', t): count = max(count, 2)
  dmg = {'Volley': .9, 'Beam': 2.5, 'Blade': 1.2, 'Ball': 1.5, 'Trap': 4, 'Zone': .8, 'Chain': 1.8, 'Turret': 2, 'Summon': .8, 'Support': .25}[kind]
  radius = {'Volley': 1.0, 'Beam': .22, 'Blade': 1.9, 'Ball': .26, 'Trap': 1.3, 'Zone': 1.5, 'Chain': 2.2, 'Turret': 1.2, 'Summon': 1.0, 'Support': 0}[kind]
  dur = {'Zone': 4, 'Trap': 8, 'Beam': .18, 'Turret': 0, 'Chain': 0}.get(kind, 0)
  speed = {'Volley': 7, 'Ball': 6, 'Blade': 100, 'Summon': 6}.get(kind, 0)
  # numbers the fusion's own text gives: "every 4 s", "for 3 s", "up to 5", "(10 s)"
  tx = attack.lower() + ' ' + special.lower() + ' ' + cad.lower()
  m = re.search(r'every (\d+(?:\.\d+)?) ?s', tx)
  if m: every = float(m.group(1))
  m = re.search(r'for (\d+(?:\.\d+)?) ?s', tx)
  if m: dur = float(m.group(1))
  m = re.search(r'up to (\d+)', tx)
  if m and kind in ('Trap', 'Summon', 'Blade', 'Ball', 'Chain', 'Volley'): count = max(1, min(8, int(m.group(1))))
  # every fusion is its own row of numbers: a small, fixed spread from its name (not a random roll)
  h = sum((i + 1) * ord(ch) for i, ch in enumerate(name)) % 997
  dmg = round(dmg * (1 + ((h % 5) - 2) * .07), 2)
  radius = round(radius * (1 + (((h // 5) % 5) - 2) * .06), 2)
  every = round(max(.2, every * (1 + (((h // 25) % 5) - 2) * .06)), 2)
  speed = round(speed * (1 + (((h // 125) % 5) - 2) * .05), 2)
  return (kind, ai, fx, pattern, every, count, dmg, radius, dur, speed)

def cs(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'

def main():
  fus = json.load(open(os.path.join(HERE, 'fusions_v2.json')))
  rows = json.load(open(os.path.join(HERE, 'fusion_rows.json')))
  by_name = {r['name']: r for r in rows}
  evo_by_name = {e[0]: e for e in EVOS}
  drone_enum = {d[0]: d[1] for d in DRONES}
  mod_enum = {m[0]: m[1] for m in MODULES}
  # ---- enum ----
  members = []
  def add(n):
    if n in members: raise SystemExit('duplicate enum member ' + n)
    members.append(n)
  add('None')
  for d in DRONES: add(d[1])
  for m in MODULES: add(m[1])
  for e in EVOS: add(e[4])
  fus_members = {}
  for f in fus:
    n = pascal(f['name'])
    if n in members: n = 'Fu' + n
    fus_members[f['name']] = n
    add(n)
  out = []
  w = out.append
  w('// GENERATED by Tools/roster-v3/gen_roster_v3.py from the approved v3 roster plan. Do not edit by hand: change the generator.')
  w('using UnityEngine;\n')
  w('public enum DroneType\n{')
  w('    ' + ',\n    '.join(members) + ',')
  w('}\n')
  w('public enum AtKind { None = 0, Aura, Volley, Beam, Blade, Ball, Trap, Zone, Chain, Support, Summon, Turret, Pulse }')
  w('public enum AtAim { Ship = 0, Nearest, Toughest, Densest, Farthest, Column, Rear, Pause, Screen, Ahead }')
  w('[System.Flags] public enum AtFx { None = 0, Freeze = 1, Burn = 2, Shock = 4, Pull = 8, Mark = 16, Dust = 32 }')
  w('public enum Rarity3 { Common = 0, Rare = 1, Epic = 2, Legendary = 3 }\n')
  w('public struct AtSpec')
  w('{')
  w('    public AtKind kind; public AtAim aim; public AtFx fx; public int pattern;')
  w('    public float every, dmg, radius, dur, speed; public int count;')
  w('    public AtSpec(AtKind kind, AtAim aim, AtFx fx, int pattern, float every, int count, float dmg, float radius, float dur, float speed)')
  w('    { this.kind = kind; this.aim = aim; this.fx = fx; this.pattern = pattern; this.every = every; this.count = count; this.dmg = dmg; this.radius = radius; this.dur = dur; this.speed = speed; }')
  w('}\n')
  w('public struct RosterRow')
  w('{')
  w('    public DroneType type;')
  w('    public string name, key, artKey, story, effect;')
  w('    public DroneClass cls; public Rarity3 rarity;')
  w('    public DroneType a, b;     // evolution: a = the drone, b = its module; fusion: the two evolutions')
  w('    public string ship;        // a drone: the ship whose signature it is ("" = found only)')
  w('    public AtSpec spec;')
  w('    public int anchorX, anchorY;   // the weapon mouth in the 128 px idle sprite (from the top-left), 0 = none')
  w('    public bool bakedFire;         // a *_fire frame is installed')
  w('}\n')
  w('public static class RosterV3Data')
  w('{')
  w('    static AtSpec S(AtKind k, AtAim a, AtFx f, int p, float every, int count, float dmg, float radius, float dur, float speed) { return new AtSpec(k, a, f, p, every, count, dmg, radius, dur, speed); }')
  w('    static RosterRow R(DroneType t, string name, string key, string art, DroneClass cls, Rarity3 r, string story, string effect, DroneType a, DroneType b, string ship, AtSpec spec)')
  w('    { return new RosterRow { type = t, name = name, key = key, artKey = art, cls = cls, rarity = r, story = story, effect = effect, a = a, b = b, ship = ship, spec = spec }; }')
  w('    static readonly AtSpec None = default(AtSpec);')
  w('    public static readonly RosterRow[] Rows =')
  w('    {')
  w('        R(DroneType.None, "", "", "", DroneClass.Form, Rarity3.Common, "", "", DroneType.None, DroneType.None, "", None),')
  def spec_cs(sp):
    k, a, fx, p, ev, cnt, dmg, rad, dur, spd = sp
    fxs = ' | '.join('AtFx.' + x for x in fx) if fx else 'AtFx.None'
    return 'S(AtKind.%s, AtAim.%s, %s, %d, %sf, %d, %sf, %sf, %sf, %sf)' % (k, a, fxs, p, ev, cnt, dmg, rad, dur, spd)
  drone_story = {}
  for d in DRONES:
    sp = SPEC.get(d[1])
    w('        R(DroneType.%s, %s, %s, %s, DroneClass.Form, Rarity3.%s, "", "", DroneType.None, DroneType.None, %s, %s),' % (d[1], cs(d[0]), cs(d[2]), cs(d[3]), d[4], cs(d[5]), spec_cs(sp) if sp else 'None'))
  for m in MODULES:
    w('        R(DroneType.%s, %s, %s, %s, DroneClass.%s, Rarity3.%s, "", "", DroneType.None, DroneType.None, "", None),' % (m[1], cs(m[0]), cs(m[2]), cs(m[2]), m[4], m[3]))
  for e in EVOS:
    sp = SPEC.get(e[4])
    w('        R(DroneType.%s, %s, %s, %s, DroneClass.Evolution, Rarity3.Epic, "", "", DroneType.%s, DroneType.%s, "", %s),' % (e[4], cs(e[0].upper()), cs(e[5]), cs(slug(e[0])), drone_enum[e[1]], mod_enum[e[2]], spec_cs(sp) if sp else 'None'))
  fusion_rows = []
  for f in fus:
    r = by_name[f['name']]
    sp = derive(f['name'], r['delivery'], r['aim'], r['shape'], r['cadence'], r['special'], f['element_combo'], f['attack'])
    a = evo_by_name[f['a']][4]; b = evo_by_name[f['b']][4]
    w('        R(DroneType.%s, %s, %s, %s, DroneClass.Fusion, Rarity3.Legendary, %s, %s, DroneType.%s, DroneType.%s, "", %s),' % (fus_members[f['name']], cs(f['name'].upper()), cs(snake(f['name'])), cs(slug(f['name'])), cs(f['story']), cs(f['attack']), a, b, spec_cs(sp)))
  w('    };')
  # per-item one-line effect + story for drones/evolutions/modules are written by hand in RosterTexts.cs
  w('    public const int Count = %d;' % (1 + len(DRONES) + len(MODULES) + len(EVOS) + len(fus)))
  w('}')
  os.makedirs(os.path.dirname(OUT), exist_ok=True)
  open(OUT, 'w').write('\n'.join(out) + '\n')
  print('wrote', OUT, len(members), 'types')

main()
