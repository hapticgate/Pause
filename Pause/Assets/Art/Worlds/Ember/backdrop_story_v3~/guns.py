"""Ember v3 Ash Ridges -- gun ground (the user's cannon ground on every world). Discs (kind, x, y, r) in tile texels where a low pass's
ground cannons stand: the wind-packed ash on the ridge backs (C) and the Wash's dried mud (O), the firmest ground on the plain; never on
the cone, its body or a kipuka (B), never on lava (W), every disc clear of every keep-out and overlay box. Every disc lies in the low pass's
reach (x 176..660; the outer ridges beyond it hold none), about one per ~140 rows; see story.md's gun ground row. Written into overlays.json's guns by
wild_overlays.py (Ember keeps its discs there) and checked with gun_ground.py check / replay Ember 3."""
GUNS = [
    ('west ash ridges', 242, 120, 60),
    ('west ash ridges', 176, 164, 60),
    ('west ash ridges', 242, 280, 60),
    ('west ash ridges', 176, 494, 60),
    ('east ash ridges', 660, 494, 60),
    ('west ash ridges', 242, 640, 60),
    ('west ash ridges', 290, 800, 60),
    ('east ash ridges', 660, 1106, 60),
    ('west ash ridges', 176, 1154, 60),
    ('west ash ridges', 242, 1240, 60),
    ('west ash ridges', 242, 1400, 60),
    ('west ash ridges', 176, 1484, 60),
    ('west ash ridges', 242, 1560, 60),
    ('east ash ridges', 626, 1720, 60),
    ('west ash ridges', 176, 1814, 60),
    ('west ash ridges', 242, 1880, 60),
    ('west ash ridges', 242, 2040, 60),
    ('west ash ridges', 176, 2144, 60),
    ('west ash ridges', 418, 2200, 60),
    ('east ash ridges', 530, 2360, 60),
    ('Wash bend', 642, 2520, 60),
    ('east ash ridges', 610, 2680, 60),
    ('east ash ridges', 610, 2980, 60),
    ('east ash ridges', 594, 3120, 60),
    ('east ash ridges', 498, 3400, 60),
    ('west ash ridges', 338, 3560, 60),
    ('west ash ridges', 322, 3720, 60),
    ('west ash ridges', 242, 4056, 60),
    ('west ash ridges', 176, 4060, 60),
]
