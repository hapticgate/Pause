#!/usr/bin/env python3
"""Offline beat grid for the LEVEL tracks (Audio/Resources/WorldMusic/<World>_Main.mp3), for the altitude change's
music sweep (AltitudeFeel / LevelBeat). Writes Pause/Assets/Resources/LevelBeatMaps.json in BossBeatMaps.json's
shape (bpm + firstBeat grids only; no arrangement features). Reuses boss_beatmap.py's decoding, comb and clip lead.

    python3 scripts/tools/level_beatmap.py     (needs ffmpeg, librosa, numpy, scipy)
"""
import json, os, sys
import numpy as np
import librosa
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import boss_beatmap as bb

WORLDS = ["Frost", "Verdant", "Ember", "Tide", "Storm", "Desert"]
OUT = os.path.join(bb.ROOT, "Pause/Assets/Resources/LevelBeatMaps.json")


def analyse(name):
    path = os.path.join(bb.MUSIC, "%s_Main.mp3" % name)
    y = bb.load(path)
    dur = len(y) / bb.SR
    env = librosa.onset.onset_strength(y=y, sr=bb.SR, hop_length=bb.HOP)
    env = env / env.max()
    ft = librosa.frames_to_time(np.arange(len(env)), sr=bb.SR, hop_length=bb.HOP)
    t0 = float(np.atleast_1d(librosa.feature.tempo(onset_envelope=env, sr=bb.SR, hop_length=bb.HOP))[0])
    while t0 < 80: t0 *= 2
    while t0 > 180: t0 /= 2
    best = (-1, t0)
    for bpm in np.arange(t0 - 4, t0 + 4, 0.05):
        off, s = bb.best_offset(env, ft, bpm, 0, dur, 0.01)
        if s > best[0]: best = (s, bpm)
    bpm = best[1]
    for b2 in np.arange(bpm - 0.06, bpm + 0.06, 0.005):
        off, s = bb.best_offset(env, ft, b2, 0, dur, 0.004)
        if s > best[0]: best = (s, b2)
    bpm = best[1]
    period = 60.0 / bpm
    first, _ = bb.best_offset(env, ft, bpm, 0, dur, 0.004)
    offs = []
    for a in np.arange(0, dur - 10, 10):
        o, _ = bb.best_offset(env, ft, bpm, a, a + 10)
        half = period / 2
        offs.append(((o - first + half / 2) % half) - half / 2)
    drift = float(np.percentile(np.abs(np.array(offs)), 90) * 1000)
    return {"name": name, "clip": "WorldMusic/%s_Main" % name, "bpm": round(float(bpm), 3), "firstBeat": round(float(first % period), 4),
            "clipLead": bb.clip_lead(path), "beatsPerBar": 4, "downbeatBeat": 0, "bossStartBeat": 0, "duration": round(dur, 3),
            "steady": True, "windowDriftMs90": round(drift, 1), "beats": []}


if __name__ == "__main__":
    data = {"bosses": [analyse(w) for w in WORLDS]}
    for r in data["bosses"]: print(r)
    json.dump(data, open(OUT, "w"), indent=2)
