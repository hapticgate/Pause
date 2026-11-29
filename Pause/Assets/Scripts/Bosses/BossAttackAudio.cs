using System.Collections.Generic;
using UnityEngine;

// What a boss's ATTACKS sound like: its own authored cues, three takes each, through CombatAudio (a random take a play, never
// the same twice in a row, a little pitch jitter). Clips at Resources/Audio/BossAttack/<World>/<phase>_v1 .. _v3, and the
// pause check's klaxon and its hole / crumble, shared by every boss, at Resources/Audio/BossAttack/Shared.
//
// The fight is locked to the boss song (~146-150 BPM: a beat .4 s, a sixteenth .1 s), so every cue is a short transient
// that lands on the beat and sits UNDER the music, and a cue is one per VOLLEY, never one per bullet: the pattern streams'
// and the waves' shots fire with no pew of their own (BossActor's IPatternHost.Fire), the volley plays its cue instead.
//   Wave        a director wave leaves (BossMusicDirector), and an accent's heavy wave / bomb / mine throw
//   Rhythm      a fast rhythm pattern's sixteenth (BossRhythmPatterns): a light tick, one voice that cuts itself off
//   Signature   a signature pattern's volley
//   WallForm    the pause check's wall leaves the boss; WallSlam  it starts to fall; WallHole  a shot of it goes down
//               (taking its neighbours) or its weak spot crumbles; Klaxon  its three-beat tell (on a beat)
//   beams       the tell's charge (BossBeam.Begin) and a burn loop from Ignite until it fades
//   hazards     the Bloom Queen's vine lash and trunk toss, the Cinder Drake's eruptions (AttackHazard.Ignite)
//   bursts      the Drake's magma bomb, the Dune-Eater's mines (BossProjectile.Detonate)
// A missing cue falls back to the old sound (the pew, the warning klaxon); nothing plays while Effects is off.
public enum BossCue { Wave, Rhythm, Signature, WallForm, WallSlam, WallHole, Klaxon }

public static class BossAttackAudio
{
    public const string Folder = "Audio/BossAttack/";
    public static readonly string[] Worlds = { "Space", "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };
    public const string Shared = "Shared";

    struct Row { public string world, phase; public float gain, interval; public int voices; public float[] trim; }

    static Row R(string world, string phase, float gain, float interval, int voices, params float[] trim)
        => new Row { world = world, phase = phase, gain = gain, interval = interval, voices = voices, trim = trim };

    // gains sit under the music; the trims (dB a take) bring the takes that came out quiet up to their siblings
    static readonly Row[] table = BuildTable();

    static Row[] BuildTable()
    {
        var rows = new List<Row>
        {
            R(Shared, "pause_klaxon", .9f, .5f, 1),
            R(Shared, "wall_hole", .6f, .08f, 2, 0f, .3f, 1f),
        };
        var slam = new Dictionary<string, float[]>
        {
            { "Space", new[] { 6.6f, 10.2f, 1.6f } }, { "Verdant", new[] { .5f, 0f, 0f } }, { "Ember", new[] { 1.3f, 1.1f, 0f } },
            { "Tide", new[] { .5f, .4f, .5f } }, { "Desert", new[] { 0f, 1.1f, .5f } },
        };
        foreach (var w in Worlds)
        {
            float[] t;
            rows.Add(R(w, "wave_volley", .6f, .08f, 2, w == "Ember" ? new[] { 0f, 0f, 1.5f } : null));
            rows.Add(R(w, "rhythm_tick", .45f, .05f, 1, w == "Ember" ? new[] { 1.3f, 0f, 1.5f } : w == "Tide" ? new[] { 0f, 0f, 1.8f } : null));
            rows.Add(R(w, "signature_volley", .55f, .08f, 2));
            rows.Add(R(w, "wall_form", .75f, .3f, 1, w == "Verdant" ? new[] { 1.1f, 0f, 0f } : w == "Ember" ? new[] { .4f, 0f, 0f } : null));
            rows.Add(R(w, "wall_slam", .8f, .3f, 1, slam.TryGetValue(w, out t) ? t : null));
            if (w != "Verdant")
            {
                rows.Add(R(w, "beam_charge", .6f, .3f, 1));
                rows.Add(R(w, "beam_loop", .55f, .07f, 1));
            }
        }
        rows.Add(R("Verdant", "vine_lash", .7f, .1f, 2));
        rows.Add(R("Verdant", "trunk_roll", .7f, .15f, 2));
        rows.Add(R("Ember", "bomb_burst", .7f, .08f, 2));
        rows.Add(R("Ember", "eruption", .7f, .06f, 3));    // three columns at once
        rows.Add(R("Desert", "mine_pop", .6f, .06f, 2));
        return rows.ToArray();
    }

    static readonly Dictionary<string, CombatAudio.Cue> cues = new Dictionary<string, CombatAudio.Cue>();

    public static string WorldKey(int world) => world >= 0 && world < Worlds.Length ? Worlds[world] : null;
    public static string PathOf(string world, string phase) => Folder + world + "/" + phase;

    static CombatAudio.Cue Cue(string world, string phase)
    {
        if (world == null) return null;
        string path = PathOf(world, phase);
        CombatAudio.Cue c;
        if (cues.TryGetValue(path, out c)) return c;
        for (int i = 0; i < table.Length; i++)
            if (table[i].world == world && table[i].phase == phase)
            {
                c = CombatAudio.Define(path, table[i].gain, table[i].interval, table[i].voices, table[i].trim);
                break;
            }
        cues[path] = c;   // null: this boss has no such cue
        return c;
    }

    // (tests) every (world, phase) of the table
    public static IEnumerable<KeyValuePair<string, string>> All()
    {
        for (int i = 0; i < table.Length; i++) yield return new KeyValuePair<string, string>(table[i].world, table[i].phase);
    }

    public static string PhaseOf(BossCue cue)
    {
        switch (cue)
        {
            case BossCue.Wave: return "wave_volley";
            case BossCue.Rhythm: return "rhythm_tick";
            case BossCue.Signature: return "signature_volley";
            case BossCue.WallForm: return "wall_form";
            case BossCue.WallSlam: return "wall_slam";
            case BossCue.WallHole: return "wall_hole";
            default: return "pause_klaxon";
        }
    }

    static bool IsShared(BossCue cue) => cue == BossCue.WallHole || cue == BossCue.Klaxon;

    // A volley / a moment of the pattern (IPatternHost.Cue from the runner and the director). A missing volley cue falls back to
    // the quiet pew (one for the volley), a missing klaxon to the warning's own.
    public static CombatAudio.Result Play(int world, BossCue cue)
    {
        var c = Cue(IsShared(cue) ? Shared : WorldKey(world), PhaseOf(cue));
        var r = c != null ? CombatAudio.Play(c) : CombatAudio.Result.Missing;
        if (r == CombatAudio.Result.Missing)
        {
            if (cue == BossCue.Klaxon) BossWarningAudio.Play(BossWarningBeat.Announce, 0);
            else if (cue == BossCue.Wave || cue == BossCue.Rhythm || cue == BossCue.Signature) PewSound.Play();
        }
        return r;
    }

    public static CombatAudio.Result Play(int world, string phase)
    {
        var c = Cue(WorldKey(world), phase);
        return c != null ? CombatAudio.Play(c) : CombatAudio.Result.Missing;
    }

    // ---- beams: the charge with the tell, the burn loop while it is live (one loop for a boss's twin beams)
    static BossBeam looping;
    static int loopingGen;

    public static void BeamTell(int world) { Play(world, "beam_charge"); }

    public static void BeamIgnite(int world, BossBeam beam, int gen)
    {
        if (beam == null) return;
        if (looping != null && looping.Live && looping.Generation == loopingGen) return;   // its twin is already burning
        var c = Cue(WorldKey(world), "beam_loop");
        if (c == null) return;
        if (CombatAudio.StartLoop(c, () => beam != null && beam.Live && beam.Generation == gen)) { looping = beam; loopingGen = gen; }
    }

    // ---- hazards: a boss's own (never an elite's or a rider's: they keep the world's attack audio)
    public static void HazardIgnited(GameObject shooter, int world, string label)
    {
        if (shooter == null || shooter.GetComponent<BossActor>() == null) return;
        string phase = HazardPhase(world, label);
        if (phase != null) Play(world, phase);
    }

    // The boss cue of a hazard (null: it keeps the world's attack audio only). Tide's surf wave already has its own.
    public static string HazardPhase(int world, string label)
    {
        switch (label)
        {
            case "vine lash": return WorldKey(world) == "Verdant" ? "vine_lash" : null;
            case "trunk": return WorldKey(world) == "Verdant" ? "trunk_roll" : null;
            case "strike": return WorldKey(world) == "Ember" ? "eruption" : null;
            default: return null;
        }
    }

    // ---- a bomb bursts / a mine ends (BossProjectile.Detonate)
    public static void Detonated(BossDef boss, bool bomb)
    {
        if (boss == null) return;
        Play(boss.WorldIndex, bomb ? "bomb_burst" : "mine_pop");
    }

    // ArtWarm.Begin: the boss's takes, decoded during the level before the fight -- two warm steps (its own, the shared ones),
    // each a few small decompressed clips.
    public static void QueueWarm(int world)
    {
        string w = WorldKey(world);
        if (w == null) return;
        FirstUseWarm.Add("bosssfx:" + w, () => WarmAll(w));
        FirstUseWarm.Add("bosssfx:" + Shared, () => WarmAll(Shared));
    }

    static void WarmAll(string world)
    {
        for (int i = 0; i < table.Length; i++) if (table[i].world == world) CombatAudio.Warm(Cue(world, table[i].phase));
    }

    public static void Reset() { looping = null; loopingGen = 0; }
}
