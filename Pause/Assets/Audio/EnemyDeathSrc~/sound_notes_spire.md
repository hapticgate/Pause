# Spire sounds

Rebuild: python3 build_spire_sounds.py (NumPy + build_verdant_ember_sounds). Mono 44.1 kHz 16-bit, deterministic.

Elite deaths are machines (no screams); attack cues blast/jet/wave/arc/strike under Attack/Spire. Backdrop/ambient/music are the user's and are not authored here.

Audition order (variant 0): spire_elite_carillon, spire_elite_steam_kettle, spire_elite_gale_vane, spire_elite_arc_rigger, spire_elite_rivet_press, blast, jet, wave, arc, strike (1 s silences) at reviews/spire-elites-wire/spire_audition.wav.

| clip | s | peak dBFS | A50 dB | centroid Hz | >4 kHz % | tonal ms (Unity autocorr) | max xcorr |
|---|---:|---:|---:|---:|---:|---:|---:|
| spire_elite_carillon_0 | 1.40 | -1.6 | -13.6 | 389 | 0.0 | 0 | 0.10 |
| spire_elite_carillon_1 | 1.40 | -1.7 | -13.6 | 375 | 0.1 | 0 | 0.10 |
| spire_elite_carillon_2 | 1.40 | -1.7 | -13.6 | 408 | 0.1 | 0 | 0.10 |
| spire_elite_steam_kettle_0 | 1.30 | -1.6 | -14.0 | 816 | 0.6 | 0 | 0.12 |
| spire_elite_steam_kettle_1 | 1.30 | -1.7 | -14.0 | 784 | 0.3 | 0 | 0.12 |
| spire_elite_steam_kettle_2 | 1.30 | -1.5 | -14.0 | 710 | 0.2 | 0 | 0.12 |
| spire_elite_gale_vane_0 | 1.20 | -2.5 | -14.2 | 704 | 0.0 | 0 | 0.10 |
| spire_elite_gale_vane_1 | 1.20 | -3.1 | -14.2 | 744 | 0.0 | 0 | 0.10 |
| spire_elite_gale_vane_2 | 1.20 | -3.2 | -14.2 | 713 | 0.0 | 0 | 0.10 |
| spire_elite_arc_rigger_0 | 1.10 | -1.8 | -14.0 | 724 | 0.1 | 20 | 0.15 |
| spire_elite_arc_rigger_1 | 1.10 | -2.3 | -14.0 | 762 | 0.1 | 20 | 0.15 |
| spire_elite_arc_rigger_2 | 1.10 | -1.6 | -14.0 | 761 | 0.1 | 40 | 0.15 |
| spire_elite_rivet_press_0 | 1.45 | -1.5 | -13.8 | 307 | 0.1 | 60 | 0.14 |
| spire_elite_rivet_press_1 | 1.45 | -1.7 | -13.8 | 332 | 0.1 | 60 | 0.14 |
| spire_elite_rivet_press_2 | 1.45 | -1.8 | -13.8 | 338 | 0.2 | 40 | 0.14 |
| blast_0 | 1.40 | -1.6 | -15.0 | 320 | 0.0 | 20 | 0.08 |
| blast_1 | 1.40 | -1.5 | -15.0 | 303 | 0.1 | 0 | 0.08 |
| blast_2 | 1.40 | -1.7 | -15.0 | 369 | 0.0 | 0 | 0.08 |
| jet_0 | 0.85 | -4.3 | -15.0 | 1271 | 0.1 | 0 | 0.08 |
| jet_1 | 0.80 | -4.9 | -15.0 | 1244 | 0.1 | 0 | 0.08 |
| jet_2 | 0.90 | -4.0 | -15.0 | 1275 | 0.1 | 0 | 0.08 |
| wave_0 | 1.05 | -2.9 | -15.0 | 677 | 0.0 | 0 | 0.13 |
| wave_1 | 1.05 | -1.7 | -15.0 | 649 | 0.0 | 0 | 0.13 |
| wave_2 | 1.05 | -1.8 | -15.0 | 649 | 0.0 | 0 | 0.13 |
| arc_0 | 1.15 | -1.6 | -15.0 | 778 | 0.1 | 0 | 0.12 |
| arc_1 | 1.15 | -2.1 | -15.0 | 831 | 0.1 | 0 | 0.12 |
| arc_2 | 1.15 | -1.8 | -15.0 | 831 | 0.3 | 0 | 0.12 |
| strike_0 | 0.80 | -1.7 | -15.0 | 325 | 0.1 | 20 | 0.21 |
| strike_1 | 0.75 | -2.1 | -15.0 | 392 | 0.0 | 40 | 0.21 |
| strike_2 | 0.84 | -1.9 | -15.0 | 390 | 0.2 | 0 | 0.21 |

Ear-tune first: carillon death + blast (is the bell a bell, or a muddy clang?), steam_kettle hiss (hiss vs rain), arc / arc_rigger sizzle (crackle vs static), wave (wind vs surf).
