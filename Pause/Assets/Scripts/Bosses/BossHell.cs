using System.Collections.Generic;
using UnityEngine;

// Builds each boss's bullet-hell rotation (BossDef.hell) from BossPatternTables: a pattern slot becomes a BossAttack of
// kind Pattern, a legacy slot copies the boss's existing attack of that name (a laser, a vine lash, a flame sweep...) with
// the slot's phase and the ladder's pace. All numbers live in BossPatternTables / BossLadder.
public static class BossHell
{
    public static BossAttack[] TableFor(BossDef boss, int world)
    {
        var slots = BossPatternTables.For(world);
        if (slots == null || slots.Length == 0) return null;   // no bullet-hell rotation yet: the boss keeps its other table
        var table = new BossAttack[slots.Length];
        float pace = BossLadder.CooldownFor(world);
        for (int i = 0; i < slots.Length; i++)
        {
            var sl = slots[i];
            if (sl.pattern != null)
            {
                var names = new List<string>();
                foreach (var st in sl.pattern.streams)
                    foreach (var n in st.emitters) if (!names.Contains(n)) names.Add(n);
                foreach (var st in sl.pattern.streams) st.parts = BossEmitters.Resolve(boss, st.emitters);
                table[i] = new BossAttack
                {
                    name = sl.name, kind = BossAttackKind.Pattern, tell = sl.pose, tellSeconds = sl.tell, fireFrame = sl.fireFrame,
                    emitters = names.ToArray(), pattern = sl.pattern, cooldown = sl.cooldown * pace, minPhase = sl.minPhase,
                    // its many-frame pose: the slot's own, else that of the boss's attack it is named after (the Bloom
                    // Queen's stinger thorns pattern wears the stinger-thorns pose)
                    anim = sl.anim >= 0 ? sl.anim : AnimOf(boss, sl.name),
                };
            }
            else
            {
                // (the Crown Warden borrows the Dune-Eater's rotation until its own: the lens beam is its crown sweep)
                var src = Find(boss, sl.legacy) ?? (boss.artKey == "Spire" ? Find(boss, sl.legacy == "lens beam" ? "crown sweep" : "counterweights") ?? boss.DefaultAttacks[0] : null);   // (the Crown Warden's own three attacks stand in for any borrowed legacy name)
                if (src == null) throw new System.InvalidOperationException("boss " + boss.artKey + ": no legacy attack named " + sl.legacy);
                var a = src.Copy();
                a.minPhase = sl.minPhase;
                a.tellSeconds = sl.tell;
                a.cooldown = a.cooldown * pace;
                table[i] = a;
            }
        }
        return table;
    }

    static int AnimOf(BossDef boss, string name)
    {
        var a = Find(boss, name);
        return a != null ? a.anim : -1;
    }

    static BossAttack Find(BossDef boss, string name)
    {
        if (boss.themed != null) foreach (var a in boss.themed) if (a.name == name) return a;
        foreach (var a in boss.DefaultAttacks) if (a.name == name) return a;
        return null;
    }

    // The boss's pause check (BossPauseCheck: its burst of sealed rows) as an attack, resolved like a signature pattern. BossSpecials
    // schedules it in a signature pattern's place; it is in no table of the BossDef.
    public static BossAttack PauseCheckFor(BossDef boss, int world)
    {
        var sl = BossPauseCheck.For(world);
        if (boss == null || sl == null) return null;
        var names = new List<string>();
        foreach (var st in sl.pattern.streams)
            foreach (var n in st.emitters) if (!names.Contains(n)) names.Add(n);
        foreach (var st in sl.pattern.streams) st.parts = BossEmitters.Resolve(boss, st.emitters);
        return new BossAttack
        {
            name = sl.name, kind = BossAttackKind.Pattern, tell = sl.pose, tellSeconds = sl.tell, fireFrame = sl.fireFrame,
            emitters = names.ToArray(), pattern = sl.pattern, cooldown = sl.cooldown, minPhase = 1,
            signature = true, telegraph = 1, anim = sl.anim,
        };
    }

    // The signature bullet patterns (BossSignatureTables) as attacks. Resolved like any pattern attack; kept out of the
    // rotation (BossDef.signatures), fired by BossSpecials.
    public static BossAttack[] SignaturesFor(BossDef boss, int world)
    {
        var slots = BossSignatureTables.For(world);
        if (slots == null || slots.Length == 0) return null;
        var table = new BossAttack[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            var sl = slots[i];
            var names = new List<string>();
            foreach (var st in sl.pattern.streams)
                foreach (var n in st.emitters) if (!names.Contains(n)) names.Add(n);
            foreach (var st in sl.pattern.streams) st.parts = BossEmitters.Resolve(boss, st.emitters);
            table[i] = new BossAttack
            {
                name = sl.name, kind = BossAttackKind.Pattern, tell = sl.pose, tellSeconds = sl.tell, fireFrame = sl.fireFrame,
                emitters = names.ToArray(), pattern = sl.pattern, cooldown = sl.cooldown, minPhase = sl.minPhase,
                signature = true, telegraph = 1, anim = sl.anim,
            };
        }
        return table;
    }
}
