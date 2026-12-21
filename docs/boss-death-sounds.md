# Boss death and hurt sounds

Status 2026-10-11: authored for all five bosses (Space, Frost, Verdant, Ember, Tide). Since then the death cues were replaced by each boss's own scream (`own_boss_<world>.wav`, all seven bosses, `EnemyDeathAudio.OwnTable`); the hurt blows are still those five (Storm and Desert have none and stay silent).

`EnemyDeathAudio.PlayBossDeath(artKey)` runs from `BossActor.BeginOutro(explode: true)` (real boss kill)
and from the Atlas Log boss triple-tap (`AtlasLogPanel.PlayDetailDeath`). `EnemyDeathAudio.PlayBossHurt(artKey)` runs from
`BossActor.SetHearts` whenever a blow costs a heart (never the last one) and from `BossEncounter.Land`. Both play authored clips from
`Pause/Assets/Audio/Resources/Audio/EnemyDeath/`; a missing hurt clip stays silent (no warning, no beep), a boss without an own death clip falls back to the shared roar (`SharedTable`).

| Boss | Death cue | Scream layer | Hurt blow (0.55-0.7 s, A50 -17 dB) |
|---|---|---|---|
| Void Archon (Space) | `own_boss_space.wav` | none | `boss_space_hurt_0/1.wav` hull strike, torn plates |
| Hoarfrost Leviathan (Frost) | `own_boss_frost.wav` | none | `boss_frost_hurt_0/1.wav` ice-steel crack |
| Bloom Queen (Verdant) | `own_boss_verdant.wav` | none | `boss_verdant_hurt_0/1.wav` petal-armour rupture |
| Cinder Drake (Ember) | `own_boss_ember.wav` | none | `boss_ember_hurt_0/1.wav` scale fracture |
| Iron Kraken (Tide) | `own_boss_tide.wav` | none | `boss_tide_hurt_0/1.wav` pressure-hull dent |
| Tempest Engine (Storm) | `own_boss_storm.wav` | none | none |
| Dune-Eater (Desert) | `own_boss_desert.wav` | none | none |

Sources: `Audio/EnemyDeathSrc~/build_boss_gate_sounds.py` (the earlier synthesized deaths and screams `boss_<world>_0/1.wav` / `boss_<world>_scream_0/1.wav`, no longer in Resources, and the gates) and `build_boss_hurt_sounds.py` (hurts; notes
`sound_notes_boss_hurt.md`; the audition `audition_boss_hurt.wav` is written by the script and is not in the repo). The hurts are all noise / impact based, no tones. There is no separate scream layer
in the code any more (`BossScreams` and `EnemyDeathAudio.ScreamBorrow` are gone).
