"""Ember v3 Ash Ridges -- gun ground (the user's cannon ground on every world). Discs (kind, x, y, r) in tile texels where a low pass's
ground cannons stand: the wind-packed ash on the ridge backs (C) and the Wash's dried mud (O), the firmest ground on the plain; never on
the cone, its body or a kipuka (B), never on lava (W), every disc clear of every keep-out and overlay box. Every disc lies in the low pass's
reach (x 176..660; the outer ridges beyond it hold none), about one per ~140 rows; see story.md's gun ground row. Written into overlays.json's guns by
wild_overlays.py (Ember keeps its discs there) and checked with gun_ground.py check / replay Ember 3."""
GUNS = [
('west ash ridges', 348, 264, 60),
('west ash ridges', 180, 264, 60),
('west ash ridges', 234, 540, 60),
('east ash ridges', 654, 504, 60),
('west ash ridges', 330, 612, 60),
('east ash ridges', 498, 990, 60),
('west ash ridges', 342, 990, 60),
('west ash ridges', 222, 1260, 60),
('west ash ridges', 384, 1368, 60),
('west ash ridges', 216, 1548, 60),
('west ash ridges', 402, 1770, 60),
('west ash ridges', 300, 1824, 60),
('west ash ridges', 264, 2274, 60),
('west ash ridges', 492, 2280, 60),
('east ash ridges', 438, 2484, 44),
('Wash bend', 720, 2430, 60),
('east ash ridges', 720, 2670, 60),
('east ash ridges', 546, 2778, 45),
('east ash ridges', 696, 3192, 60),
('east ash ridges', 576, 3222, 46),
('west ash ridges', 336, 3522, 60),
('west ash ridges', 432, 3684, 60),
('west ash ridges', 246, 72, 60),
('west ash ridges', 210, 3882, 60),
]
