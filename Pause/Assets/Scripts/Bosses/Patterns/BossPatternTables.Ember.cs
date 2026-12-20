using UnityEngine;

// Ember: its rotation (see BossPatternTables).
public static partial class BossPatternTables
{
    // ------------------------------------------------------------ 4. Cinder Drake: magma bombs, fire
    // (Tuned on the greedy bot, BossLadderBotTest: the bombs land close round the ship (rings burst just off it), the cinder spit
    //  flies under the slag storm's, the fastest, and BossLadder.Density sets the shots/s. No extra bullet per volley; the aim is
    //  ~8 hits a minute, between the Bloom Queen's and the Kraken's.)
    // (The magma bombs' burst rings fly as Ember's painted cinders, attackshots row 1 (burstArt = 1), not the shared shard.)
    static PatternSlot[] Ember()
    {
        return new[]
        {
            Slot("fire breath", 1, 0, 0.75f, 1.1f, fire: true, new PatternStream
            { kind = StreamKind.Fan, emitters = E("Jaw"), duration = 1.6f, interval = .5f, count = 7, spread = 110f, amp = 6f, speed = 3.6f, art = 3, style = BossShotStyle.Bolt, rail = BossRailMode.Bounce, bounces = 1 }),
            Slot("cinder spit", 1, 1, 1.0f, 1.2f, new PatternStream
            { kind = StreamKind.Aimed, emitters = E("Furnace"), duration = 1.1f, interval = .36f, count = 3, spread = 24f, speed = 5.2f, art = 1, style = BossShotStyle.Shard }),
            Slot("magma bombs", 2, 1, .9f, 1.3f, new PatternStream
            { kind = StreamKind.Bomb, emitters = E("Furnace"), duration = 4.6f, interval = 1.6f, count = 2, minSep = 1.3f, fuse = 1.9f, burst = 8, burstSpeed = 2.6f, burstArt = 1, rotStep = 22f, art = 2, style = BossShotStyle.Shard }),
            Legacy("jaw flamethrower", "beam", 3, 2.2f, 0.8f),
            Legacy("eruption columns", "strike", 3, 2.4f, 1.1f),
            Slot("slag storm", 3, 1, 1.0f, 1.3f,
                new PatternStream { kind = StreamKind.Bomb, emitters = E("Furnace"), duration = 4.8f, interval = 1.7f, count = 2, minSep = 1.3f, fuse = 1.8f, burst = 8, burstSpeed = 2.7f, burstArt = 1, rotStep = 18f, art = 2, style = BossShotStyle.Shard },
                new PatternStream { kind = StreamKind.Fan, emitters = E("Jaw"), start = .4f, duration = 3.8f, interval = .7f, count = 6, spread = 100f, amp = 6f, speed = 3.7f, art = 3, style = BossShotStyle.Bolt, rail = BossRailMode.Bounce, bounces = 1 },
                new PatternStream { kind = StreamKind.Aimed, emitters = E("Furnace"), start = 1.0f, duration = 3.0f, interval = 1.1f, count = 2, spread = 16f, speed = 5.4f, art = 1, style = BossShotStyle.Shard }),
        };
    }
}
