using System.Collections.Generic;
using UnityEngine;

// THE BOSS ATTACK TABLES, one place (docs/boss-attack-overhaul.md): every boss's rotation as data. Tune a boss here and in
// BossLadder.Targets; nothing else holds a boss's attack numbers.
//
// Each boss has 5-7 slots, sorted by minPhase (the unlocked ones are a prefix: phase 1 = 2 slots, phase 2 = 3 or 4, phase 3
// = all). A slot is a bullet-hell PATTERN (streams, BossPattern) or a LEGACY slot: an area hazard or laser the game
// already has (looked up by name in the boss's own attack table and kept as it is).
//
// Signatures: every boss owns the mechanics no other boss uses; only the plain basics (aimed volleys, a fan) are shared,
// and only in phase 1:
//
//   Void Archon          spiral (pulsar, mirrored sweeps), ion lance
//   Hoarfrost Leviathan  ring with a gap (cold snap), bouncing ice (ricochet)
//   Bloom Queen          homing seeds, vine lash, trunk toss
//   Cinder Drake         delayed-burst bombs, flame sweep, eruption columns
//   Iron Kraken          curtains with a drifting gap (tidal wall), surf wave
//   Tempest Engine       rain from the top, lattice grids
//   Dune-Eater           mine fields, closing pincer
public sealed class PatternSlot
{
    // Its own slot, pattern and streams (the arrays inside a stream are shared: they are never written after the table is built).
    public PatternSlot Copy()
    {
        var c = (PatternSlot)MemberwiseClone();
        if (pattern != null) c.pattern = pattern.Copy();
        return c;
    }

    public string name;
    public BossPattern pattern;        // a bullet-hell pattern, or
    public string legacy;              // the name of an existing attack (Beam / Jet / Strike / Lash / Roll / Wave) of the boss's own attack table
    public string legacyKind;          // "beam", "jet", ... for the signature check
    public float est;                  // legacy: seconds the attack lasts after its tell (live beam, sweeps)
    public float tell = .9f;           // seconds of telegraph (the boss holds its tell pose)
    public float cooldown = 1.3f;
    public int minPhase = 1;
    public int pose;                   // which drawn tell pose (0..2)
    public int anim = -1;              // its many-frame animation pose when not the tell's (BossAttack.anim, BossAnim.PoseFor)
    public bool fireFrame;
    public float Seconds => tell + (pattern != null ? pattern.Duration : est);

    // A bullet-hell slot and its pattern under ONE name (the slot's name is the pattern's): the rotation tables' Slot and
    // the signature tables' S both build through here. `anim` -1 = the tell's pose (the field's default).
    public static PatternSlot Named(string name, int minPhase, int pose, int anim, float tell, float cooldown, bool fire, params PatternStream[] streams)
        => new PatternSlot { name = name, pattern = new BossPattern { name = name, streams = streams }, minPhase = minPhase, pose = pose, anim = anim, tell = tell, cooldown = cooldown, fireFrame = fire };
}

public static partial class BossPatternTables
{
    // Bosses in the loop: seven, and the Crown Warden's rotation (Spire) once Spire is live. The table is built with all
    // eight; the lookups below clamp to the live count, so nothing changes while the switch is off.
    public static int Bosses { get { return WorldManager.SpireLive ? 8 : 7; } }
    const int BuiltBosses = 8;
    static PatternSlot[][] all;

    // Rotation of the boss of world `world` (index-aligned with WorldManager.Worlds).
    public static PatternSlot[] For(int world)
    {
        if (all == null) Build();
        // (every world has its OWN table object, Spire's included even while its switch is off: BossHell resolves the slots in place against
        // the boss's attacks, so a table shared with the Dune-Eater bound Desert's rotation to the Crown Warden's attacks)
        return all[Mathf.Clamp(world, 0, BuiltBosses - 1)];
    }

    static string[] E(params string[] names) => names;

    // A pattern slot: `name` names both the slot and its pattern (PatternSlot.Named). `fire: true` marks the fire frame.
    static PatternSlot Slot(string name, int minPhase, int pose, float tell, float cooldown, bool fire, params PatternStream[] streams)
        => PatternSlot.Named(name, minPhase, pose, -1, tell, cooldown, fire, streams);

    static PatternSlot Slot(string name, int minPhase, int pose, float tell, float cooldown, params PatternStream[] streams)
        => Slot(name, minPhase, pose, tell, cooldown, false, streams);

    static PatternSlot Legacy(string name, string kind, int minPhase, float est, float tell)
        => new PatternSlot { name = name, legacy = name, legacyKind = kind, est = est, minPhase = minPhase, tell = tell };

    static void Build()
    {
        all = new PatternSlot[BuiltBosses][];
        all[0] = Space();
        all[1] = Frost();
        all[2] = Verdant();
        all[3] = Ember();
        all[4] = Tide();
        all[5] = Storm();
        all[6] = Desert();
        all[7] = Spire();
    }
}
