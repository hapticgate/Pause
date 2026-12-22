#!/usr/bin/env python3
"""Writes the five Spire elite defs (Pause/Assets/Art/Resources/Elites/Defs/spire_elite_*.json). Points are cell pixels (x right, y down)
from the art manifest (Art/Enemies/Elite/Spire/src~/manifest.md); re-run after any art change, then measure_frame_nozzles.py --write."""
import json, os, sys
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', 'Resources', 'Elites', 'Defs')

CELLS = {"flight": [0, 1, 2, 3], "tell": 4, "action": 5, "hit": 6, "bankLeft": 7, "bankRight": 8, "damaged": 9}

def step(wait, move="", attack=""):
    return {"wait": wait, "move": move, "attack": attack}

def phase(speed, gap, sets, loop):
    return {"speed": speed, "gap": gap, "set": [{"key": k, "value": v} for k, v in sets], "loop": loop}

BASE = dict(
    world="spire", cellPixels=192, noseDeg=90, turnsToFace=False, maxBank=3, heartColor="#FFFFFF",
    shotColor="#8FB0FF", shotCore="#EAF2FF", engineColor="#BFD8FF",
    heartSize=0.18, heartOrbit=0.53, heartStyle="Halo", exhaustShip=3, exhaustScale=0, glowScale=0.08,
    cells=CELLS, speed=2.0, accel=4.0, turnRate=120, aggression=0.5, avoidance=0.5, lookAhead=0.4, perception=2.2,
    followLag=0.25, hazardSeconds=0.4, hazardSize=0.6,
)

DEFS = {}

DEFS["spire_elite_carillon"] = dict(
    codexId="elite_spire_carillon", displayName="Carillon", role="belfry gunship", brain="belfry", attack="toll",
    launchFrom="hubcradle", armored=True, hearts=5, cellWorldSize=2.3, hullRadius=0.45, laneOffset=1.5, topMargin=2.4,
    speed=1.6, tellSeconds=1.0, attackGap=3.6, actionSeconds=0.6, hazardCount=1, shotCount=0, shotSpeed=2.4, shotSize=0.24, shotSpread=0,
    shotInterval=0.1, shotKind="bolt", engageSeconds=55,
    lore="The Tether Ring's belfry chapel got a lift-fan cornice and a grudge. Its bell tolls a ring of bronze through the lane with one crack in it, and the crack walks round the dial. Watch the lamps climb, then slide into the gap.",
    script=dict(tempo=1.35, exitTell=1.4, lastExit="", note="belfry: crawls L, C, R across the top and tolls; the crack walks S, SW, SE. Phase 2 rings twice (opposite cracks); the last heart adds the four corner bells' slow bolts.",
        entrance=dict(kind="slam", seconds=1.6, amp=1.4),
        phase1=phase(1.0, 1.0, [("hazardCount", 1)], [step(1.8, "C"), step(1.0, "L", "-"), step(1.8, "L"), step(1.0, "R", "-"), step(1.8, "R"), step(1.6, "C", "-")]),
        phase2=phase(1.0, 0.9, [("hazardCount", 2)], [step(2.2, "C"), step(1.0, "L", "-"), step(2.2, "L"), step(1.0, "R", "-"), step(2.2, "R")]),
        last=phase(1.1, 0.8, [("hazardCount", 1), ("shotCount", 4), ("shotSpeed", 2.4)], [step(1.8, "C"), step(1.4, "L"), step(1.4, "R")]),
        variants=[]),
)
DEFS["spire_elite_steam_kettle"] = dict(
    codexId="elite_spire_steam_kettle", displayName="Steam Kettle", role="boiler barge", brain="boiler", attack="steam_vent",
    launchFrom="tanklid", armored=True, hearts=5, cellWorldSize=2.35, hullRadius=0.46, laneOffset=1.5, topMargin=1.5,
    speed=1.8, tellSeconds=0.9, attackGap=3.4, actionSeconds=0.8, hazardCount=1, shotCount=0, dashSpeed=24, blinkDistance=0, engageSeconds=55,
    lore="The water works keep their pumps warm with a boiler barge that now patrols the tank ring on its own. At the end of each leg the dials leap and two steam cones blow out of its flanks. Stay in the lane between the jets.",
    script=dict(tempo=1.35, exitTell=1.4, lastExit="", note="boiler: patrols rail to rail along the top and vents at the end of each leg; phase 2 sweeps the cones inward; the last heart angles them wider.",
        entrance=dict(kind="arc", seconds=1.6, amp=1.3),
        phase1=phase(1.0, 1.0, [("dashSpeed", 24), ("blinkDistance", 0)], [step(2.2), step(2.6)]),
        phase2=phase(1.0, 0.9, [("dashSpeed", 29), ("blinkDistance", 5)], [step(2.0), step(2.4)]),
        last=phase(1.1, 0.8, [("dashSpeed", 31), ("blinkDistance", 7)], [step(1.8), step(2.0)]),
        variants=[]),
)
DEFS["spire_elite_gale_vane"] = dict(
    codexId="elite_spire_gale_vane", displayName="Gale Vane", role="weathervane sweeper", brain="windvane", attack="gust_band",
    launchFrom="deckhangar", armored=False, hearts=3, cellWorldSize=2.2, hullRadius=0.38, laneOffset=1.5, topMargin=1.5,
    speed=2.4, tellSeconds=0.9, attackGap=3.0, actionSeconds=0.5, hazardCount=1, hazardSize=2.0, shotCount=0, engageSeconds=42,
    lore="The tower makes its own wind, and the vane tenders flew small sail-craft to read it. This one carries the compass arrow and pushes the gale wherever the arrow points. Watch the dotted band and sit in its gap.",
    script=dict(tempo=0.8, exitTell=1.4, lastExit="", note="windvane: long passes rail to rail on an upper then a lower row; a band of wind falls across the lane, its gap one lane further each cast. Phase 2: two bands with lined-up gaps; last heart: the second band's gap one lane over.",
        entrance=dict(kind="swirl", seconds=1.5, amp=1.6),
        phase1=phase(1.0, 1.0, [("hazardCount", 1), ("shotCount", 0)], [step(1.6, "up"), step(1.5, "low")]),
        phase2=phase(1.1, 0.9, [("hazardCount", 2), ("shotCount", 0)], [step(1.8, "up"), step(1.7, "low")]),
        last=phase(1.2, 0.8, [("hazardCount", 2), ("shotCount", 1)], [step(1.6, "up"), step(1.6, "low")]),
        variants=[]),
)
DEFS["spire_elite_arc_rigger"] = dict(
    codexId="elite_spire_arc_rigger", displayName="Arc Rigger", role="rigging barge", brain="rigger", attack="arc_span",
    launchFrom="drumbay", armored=False, hearts=3, cellWorldSize=2.35, hullRadius=0.35, laneOffset=1.5, topMargin=1.7,
    speed=2.2, tellSeconds=0.9, attackGap=3.2, actionSeconds=1.0, hazardCount=1, hazardSize=1.7, shotCount=0, engageSeconds=48,
    lore="The Conductor Gallery strings its rods and capacitor drums together, and the riggers' barge never stopped stringing. It plants two pylon posts and runs a cobalt arc between them. Shoot a post and the arc dies.",
    script=dict(tempo=1.1, exitTell=1.4, lastExit="", note="rigger: hangs high and drifts L, C, R; one span off a rail per cast (alternating rails), two short spans from phase 2. Shooting a post cuts the arc.",
        entrance=dict(kind="overshoot", seconds=1.5, amp=1.5),
        phase1=phase(1.0, 1.0, [("hazardCount", 1), ("hazardSize", 1.7)], [step(1.8, "L"), step(1.0, "C", "-"), step(1.8, "R"), step(1.0, "C", "-")]),
        phase2=phase(1.1, 0.9, [("hazardCount", 2), ("hazardSize", 1.4)], [step(2.0, "L"), step(1.0, "C", "-"), step(2.0, "R"), step(1.0, "C", "-")]),
        last=phase(1.2, 0.8, [("hazardCount", 2), ("hazardSize", 1.4)], [step(1.6, "L"), step(1.4, "R"), step(1.4, "C")]),
        variants=[]),
)
DEFS["spire_elite_rivet_press"] = dict(
    codexId="elite_spire_rivet_press", displayName="Rivet Press", role="pile-press striker", brain="presser", attack="rivet_stamp",
    launchFrom="yardlift", armored=False, hearts=3, cellWorldSize=2.1, hullRadius=0.4, laneOffset=1.6, topMargin=1.5,
    speed=2.6, tellSeconds=0.9, attackGap=3.0, actionSeconds=0.6, hazardCount=3, shotInterval=0.55, shotSpread=0, shotCount=0, engageSeconds=42,
    lore="A freight-yard rivet press, bolted to lift fans because the buttress feet will not tighten themselves. It stamps the lanes one after another in a fixed order and always leaves one free. Count the cream glyphs and keep to the lane with none.",
    script=dict(tempo=0.8, exitTell=1.4, lastExit="", note="presser: snaps lane to lane high on the board and stamps three lane strikes in a fixed order (one lane never struck). Phase 2: four stamps; last heart: the stamps land in pairs.",
        entrance=dict(kind="dash", seconds=1.4, amp=1.4),
        phase1=phase(1.0, 1.0, [("hazardCount", 3), ("shotInterval", 0.55), ("shotSpread", 0)], [step(1.6, "L"), step(1.4, "R"), step(1.4, "C")]),
        phase2=phase(1.1, 0.9, [("hazardCount", 4), ("shotInterval", 0.5), ("shotSpread", 0)], [step(1.6, "R"), step(1.4, "L"), step(1.4, "C")]),
        last=phase(1.2, 0.8, [("hazardCount", 4), ("shotInterval", 0.6), ("shotSpread", 1)], [step(1.5, "L"), step(1.3, "R"), step(1.3, "C")]),
        variants=[]),
)

# muzzles / nozzles: [name, x, y] in cell pixels (x right, y down); overridden from points.json when the art lands
POINTS = {
  "spire_elite_carillon": dict(muzzles=[["bell", 96, 92], ["cornerUL", 50, 62], ["cornerUR", 142, 62], ["cornerLL", 50, 128], ["cornerLR", 142, 126]], nozzles=[["a", 84, 150], ["b", 108, 150]]),
  "spire_elite_steam_kettle": dict(muzzles=[["boiler", 96, 100], ["nozzleL", 40, 100], ["nozzleR", 152, 100]], nozzles=[["a", 78, 142], ["b", 114, 142]]),
  "spire_elite_gale_vane": dict(muzzles=[["vane", 96, 40], ["sailL", 47, 95], ["sailR", 145, 95]], nozzles=[["a", 90, 150], ["b", 102, 150]]),
  "spire_elite_arc_rigger": dict(muzzles=[["rig", 96, 90], ["launcherL", 48, 44], ["launcherR", 144, 44]], nozzles=[["a", 82, 152], ["b", 110, 152]]),
  "spire_elite_rivet_press": dict(muzzles=[["press", 96, 100], ["ramUL", 46, 50], ["ramUR", 146, 50], ["ramLL", 46, 148], ["ramLR", 146, 148]], nozzles=[["a", 62, 150], ["b", 130, 150]]),
}
pts_file = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'points.json')
if os.path.exists(pts_file):
    POINTS.update(json.load(open(pts_file)))
# --redo: Rivet Press wears the redo strip (the user has not approved it yet: it is one isolated commit, see docs/spire-elites.md)
if "--redo" in sys.argv:
    redo = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'points_redo.json')))
    POINTS["spire_elite_rivet_press"] = redo["spire_elite_rivet_press"] if "spire_elite_rivet_press" in redo else redo

def build(key):
    d = dict(BASE)
    d["key"] = key
    d.update(DEFS[key])
    p = POINTS[key]
    d["muzzles"] = [dict(name=n, x=x, y=y, dir=-1.0) for n, x, y in p["muzzles"]]
    d["nozzles"] = []
    cellsN = 10
    for n, x, y in p["nozzles"]:
        nz = dict(name=n, x=x, y=y, dir=-1.0)
        per = p.get("nozzleCells", {}).get(n)
        if per:
            offs = []
            for c in range(cellsN):
                px, py = per.get(str(c), [x, y])
                offs += [px - x, py - y]
            nz["offsets"] = offs
        d["nozzles"].append(nz)
    d["hearts"] = d.get("hearts", 3)
    order = ["key", "codexId", "world", "launchFrom", "cells"]
    out = {k: d[k] for k in order}
    out.update({k: v for k, v in d.items() if k not in order})
    return out

if __name__ == "__main__":
    out = os.path.normpath(OUT)
    for key in DEFS:
        path = os.path.join(out, key + ".json")
        d = build(key)
        if os.path.exists(path):
            try:
                old = json.load(open(path))
                pass   # (silhouetteShare is baked by Pause/Elites/Bake Silhouettes after a regen: run it, then it sits at line ~52)
            except Exception:
                pass
        json.dump(d, open(path, "w"), indent=2)
        open(path, "a").write("\n")
        print("wrote", path)
