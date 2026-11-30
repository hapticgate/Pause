# Altitude Change cannon sounds

Clips in `Resources/Audio/Altitude/`, played by `AltitudeSfx`. The raw PixelLab takes are kept untouched in `pixellab/`
(stereo 44.1 kHz WAV, dual mono). Rebuild with `python3 build_altitude_sounds.py` and then `python3 process_pixellab_takes.py`.
The second script overwrites the PixelLab-derived files.

## PixelLab takes (POST /sound-effects)

| File | Take | Seconds | Prompt |
|---|---|---|---|
| boom_v1 | pixellab/boom_field.wav | 1.5 | a single heavy field gun cannon firing, deep low-end thump, sharp crack, short rolling tail, close up, no music |
| boom_v2 | pixellab/boom_tank.wav | 1.5 | a single tank cannon shot, powerful deep boom with a sharp metallic crack and a rolling tail, close up, no music |
| boom_v3 | pixellab/boom_howitzer.wav | 1.5 | a single howitzer artillery shot, massive deep thump, sharp crack, rolling low tail, no music |
| boom_v4 | pixellab/boom_distant.wav | 1.5 | a single distant heavy artillery cannon firing, deep low thump with a crack and a long rolling rumble tail, no music |
| whistle_v1 | pixellab/whistle2.wav | 1.0 | high pitched incoming mortar shell whistle, a clear tonal whistling screech getting louder and closer, no explosion, no rumble, no music |
| whistle_v2 | derived from whistle2.wav | | pitched up 6%, low-passed at 5 kHz, shortened to 94% |
| crump_v1 | pixellab/crump.wav | 1.2 | an artillery shell landing and exploding close by, deep crump, dirt and debris spray, no music |
| crump_v2 | derived from crump.wav | | pitched down 6%, low-passed at 3.2 kHz |
| crump_v3 | derived from crump.wav | | pitched up 6%, high-passed at 55 Hz, shortened to 85% |
| rumble_v1 | pixellab/rumble.wav | 6.0 | distant continuous artillery barrage rumble, many far away heavy guns, steady low rolling thunder, no music |

rumble_v1 is made loopable: the first 0.12 s is dropped and the last 0.8 s is crossfaded (equal power) into the head.
Its import settings are those of the project's looping ult clip (IonLancer beam_loop: Vorbis 0.7).

Both whistles: the first 0.17 s (roar only) dropped and high-passed at 450 Hz, leaving the tone (about 2.6 kHz easing to
2.2 kHz, swelling over its first 0.2 s), level -19 dB A50 like the old procedural whistles.

The booms: boom_v2 (the tank take) is the reference, approved by ear, and is left exactly as made. Its siblings had almost
no crack (about 1% of the first 30 ms above 1.5 kHz versus 12%), so each got one shaped from its own onset (its first 40 ms
high-passed at 1.5 kHz under an 8 ms decay): v1 and v3 to about 11%, v4 (the distant gun) to about 8%.

An earlier whistle take was also generated (1.0 s, "an incoming artillery shell whistle, rising in pitch, ending abruptly at the top
of its rise right before impact, no explosion"). It was rejected by the numbers: no rising tone (energy mostly below 200 Hz,
no tonal peak tracking upward) and one clipped sample. It is not kept.

## Procedural (build_altitude_sounds.py)

denied_v1, klaxon_v1. (It still builds procedural whistles; process_pixellab_takes.py then overwrites them.)

## Level

Loudest A-weighted 50 ms at -16 dB (rumble -21 dB, as it sits under the booms), peak at most -1 dBFS, mono 44.1 kHz 16-bit.
