using System.Collections.Generic;
using UnityEngine;

// What each ship's ULTIMATE sounds like: its own authored cues, three takes each, played through
// CombatAudio (a random take per play, never the same twice in a row, a little pitch jitter). Clips at
// Resources/Audio/Ultimate/<ShipKey>/<phase>_v1 .. _v3.
//
// Roles:
//   Start   plays the moment the attack fires (ShipAttackRunner.StartRun: the charged fire, a free shot, Capacitor Dump)
//   Loop    starts with the attack and runs while that firing is live; `tail` plays when it fades out
//   Charge  the ultimate gun's slide-out, ShipPowerController.extendLeadSeconds before the charged fire
//   Event   a moment inside the attack (an impact, a hop, a pop): Hit(ship, phase) from the attack's code
// A ship whose clips are missing falls back to the old procedural sting (UltimateShotSound) on fire.
public static class UltimateAudio
{
    public enum Role { Start, Loop, Charge, Event }

    public const string Folder = "Audio/Ultimate/";
    public const float StartGain = .8f, EventGain = .7f, LoopGain = .6f;
    public const float ShotGain = .75f, ShotVolumeJitter = .12f;   // a gun cue fired in quick succession: each a little softer or louder

    struct Row
    {
        public int ship; public string phase; public Role role; public float gain, interval; public int voices;
        public string tail; public float[] trim;
    }

    static Row R(int ship, string phase, Role role, float gain, float interval = .07f, int voices = 2, string tail = null, params float[] trim)
        => new Row { ship = ship, phase = phase, role = role, gain = gain, interval = interval, voices = voices, tail = tail, trim = trim };

    // One row per (ship, phase). The trims (dB, per take) bring the takes that came out quiet up to their siblings.
    static readonly Row[] table =
    {
        // a tight gun shot a streak (it fires every .16 s), not one 0.6 s whoosh for the volley; volume varies a little a shot
        R(1, "shot", Role.Event, ShotGain, .07f, 2, null, 1.7f, .6f, .2f),
        R(1, "impact", Role.Event, EventGain, .05f, 2, null, 3.1f, 0f, 1.5f),
        R(2, "fire", Role.Start, StartGain),
        R(2, "chain_hop", Role.Event, .6f, .05f, 3),                       // one hop every .06 s
        R(3, "ignite", Role.Start, StartGain, .07f, 2, null, .7f, .7f, 2.8f),
        R(3, "wave_roll", Role.Start, .7f),
        R(4, "fire", Role.Start, StartGain, .07f, 2, null, 0f, 1.6f, 1.1f),
        R(5, "charge", Role.Charge, .7f),
        R(5, "beam_loop", Role.Loop, LoopGain, .07f, 1, "tail"),
        R(5, "tail", Role.Event, .7f),
        R(6, "nova_swell", Role.Start, StartGain),
        R(6, "shatter", Role.Event, EventGain, .1f, 3),                     // a chain of shatters is a ripple, not a wall
        R(8, "launch", Role.Start, StartGain),
        R(8, "strike", Role.Event, EventGain, .06f, 3),                     // one javelin a lane
        R(9, "ignite", Role.Start, StartGain, .07f, 2, null, 4.3f, 0f, .6f),
        R(9, "flame_loop", Role.Loop, LoopGain, .07f, 1, "sputter_out"),
        R(9, "sputter_out", Role.Event, .7f, .07f, 2, null, 0f, 0f, .6f),
        R(10, "gaze", Role.Start, StartGain, .07f, 2, null, 0f, 4.5f, 0f),
        R(10, "mark_pop", Role.Event, EventGain, .08f, 3, null, 1.5f, 2.5f, 0f),
        R(11, "throw", Role.Start, StartGain),
        R(11, "hit", Role.Event, .6f, .06f, 2),
        R(12, "launch", Role.Start, StartGain, .07f, 2, null, 0f, 0f, .8f),
        R(12, "arm", Role.Event, .5f, .2f, 1),                              // the mines land together: one arming beep
        R(12, "detonate", Role.Event, EventGain, .08f, 3, null, 1.7f, 0f, 1f),
        R(13, "abduct", Role.Start, StartGain),
        R(13, "hurl_impact", Role.Event, StartGain, .1f, 2),
        R(14, "gust", Role.Start, StartGain),
        R(14, "deflect", Role.Event, .55f, .06f, 2),
        R(15, "spin_loop", Role.Loop, LoopGain, .07f, 1),
        R(15, "bounce", Role.Event, .6f, .06f, 2),
        R(16, "drop_fuse", Role.Start, StartGain),
        R(16, "detonate", Role.Event, .9f, .1f, 2, null, 0f, 3f, 0f),
    };

    static Dictionary<int, Dictionary<string, int>> byShip;

    static void Build()
    {
        if (byShip != null) return;
        byShip = new Dictionary<int, Dictionary<string, int>>();
        for (int i = 0; i < table.Length; i++)
        {
            Dictionary<string, int> d;
            if (!byShip.TryGetValue(table[i].ship, out d)) byShip[table[i].ship] = d = new Dictionary<string, int>();
            d[table[i].phase] = i;
        }
    }

    static readonly Dictionary<int, CombatAudio.Cue> cueOf = new Dictionary<int, CombatAudio.Cue>();

    static CombatAudio.Cue Cue(int row)
    {
        CombatAudio.Cue c;
        if (cueOf.TryGetValue(row, out c)) return c;
        var r = table[row];
        c = CombatAudio.Define(PathOf(r.ship, r.phase), r.gain, r.interval, r.voices, r.trim);
        cueOf[row] = c;
        return c;
    }

    public static string PathOf(int ship, string phase) => Folder + ShipId.KeyOf(ship) + "/" + phase;

    public static bool Has(int ship, string phase)
    {
        Build();
        Dictionary<string, int> d;
        return byShip.TryGetValue(ship, out d) && d.ContainsKey(phase);
    }

    // (tests, docs) every phase a ship has, with its role
    public static IEnumerable<KeyValuePair<string, Role>> PhasesOf(int ship)
    {
        for (int i = 0; i < table.Length; i++) if (table[i].ship == ship) yield return new KeyValuePair<string, Role>(table[i].phase, table[i].role);
    }

    // The ship has its own sounds (its clips are in the build; Simulate: always).
    public static bool Covers(int ship)
    {
        Build();
        Dictionary<string, int> d;
        if (!byShip.TryGetValue(ship, out d)) return false;
        foreach (var row in d.Values) return CombatAudio.TakesOf(Cue(row)) > 0;
        return false;
    }

    // An event inside the attack: the ship's cue for `phase`, if it has one.
    public static CombatAudio.Result Hit(int ship, string phase, float scale = 1f)
    {
        Build();
        Dictionary<string, int> d;
        int row;
        if (!byShip.TryGetValue(ship, out d) || !d.TryGetValue(phase, out row)) return CombatAudio.Result.Missing;
        return CombatAudio.Play(Cue(row), scale);
    }

    // A gun shot of a rapid volley: the cue at a random 1 - ShotVolumeJitter .. 1 of its level (with CombatAudio's take and pitch
    // variation), so shot after shot never sounds machine-gunned.
    public static CombatAudio.Result Shot(int ship, string phase)
    {
        shotRng ^= shotRng << 13; shotRng ^= shotRng >> 17; shotRng ^= shotRng << 5;
        return Hit(ship, phase, 1f - ShotVolumeJitter * ((shotRng & 0xffff) / 65536f));
    }
    static uint shotRng = 0x9e3779b9u;

    // The ultimate gun starts sliding out: the ship's charge cue (only the Ion Lancer has one).
    public static void Charge(int ship)
    {
        Build();
        Dictionary<string, int> d;
        if (!byShip.TryGetValue(ship, out d)) return;
        foreach (var row in d.Values) if (table[row].role == Role.Charge) CombatAudio.Play(Cue(row));
    }

    // The attack fires (ShipAttackRunner.StartRun): its Start cues, its loop for as long as this firing runs, or the
    // old sting when the ship has no clips.
    public static void Begin(AttackRun run)
    {
        if (run == null) return;
        int ship = run.ship;
        if (!Covers(ship)) { UltimateShotSound.Play(ship); return; }
        Build();
        var d = byShip[ship];
        foreach (var row in d.Values)
        {
            var r = table[row];
            if (r.role == Role.Start) CombatAudio.Play(Cue(row));
            else if (r.role == Role.Loop)
            {
                // this firing only: the run slot is reused by the next firing, which starts its own loop
                float started = run.startedAt;
                var owner = run;
                string tail = r.tail;
                CombatAudio.StartLoop(Cue(row), () => owner.active && owner.startedAt == started,
                    tail == null ? (System.Action)null : () => Hit(ship, tail));
            }
        }
    }

    // FirstUseWarm.QueueShip: the flown ship's takes, decoded before its first ultimate.
    public static void QueueWarm(int ship)
    {
        Build();
        Dictionary<string, int> d;
        if (!byShip.TryGetValue(ship, out d)) return;
        // Only the flown ship's clips stay resident: another ship's (flown earlier this session) are let go, and may be
        // warmed again when it is flown again.
        if (warmedShip != ship)
        {
            warmedShip = ship;
            FirstUseWarm.Release("ultsfx:");
            CombatAudio.KeepOnly(Folder + ShipId.KeyOf(ship) + "/");
        }
        // The voice pool (14 AudioSources) on a step of its own, then ONE step per take, each an asynchronous load
        // (FirstUseWarm's resource branch: the clip and its audio data arrive off the main thread), and last the cue's
        // own step, which now only finds its takes loaded. It was one callback per cue that loaded all three takes
        // synchronously in a single Update.
        FirstUseWarm.Add("ultsfx:voices", () => CombatAudio.WarmVoices());
        foreach (var row in d.Values)
        {
            int r = row;
            string path = Cue(r).path;
            for (int take = 1; take <= CombatAudio.Takes; take++)
                FirstUseWarm.Add("ultsfx:" + ship + ":" + table[r].phase + ":v" + take, path + "_v" + take, typeof(AudioClip), null);
            FirstUseWarm.Add("ultsfx:" + ship + ":" + table[r].phase, () => CombatAudio.Warm(Cue(r)));
        }
    }
    static int warmedShip = -1;

    // The Gold Warden's CROWN (ShipAttacksCrown.cs) borrows another ship's ultimate: its takes are decoded ahead of the firing
    // (picked one firing early), without letting go of the flown ship's own (QueueWarm's release is for the flown ship only).
    public static void QueueWarmGuest(int ship)
    {
        Build();
        Dictionary<string, int> d;
        if (!byShip.TryGetValue(ship, out d)) return;
        foreach (var row in d.Values)
        {
            int r = row;
            string path = Cue(r).path;
            for (int take = 1; take <= CombatAudio.Takes; take++)
                FirstUseWarm.Add("ultsfx:" + ship + ":" + table[r].phase + ":v" + take, path + "_v" + take, typeof(AudioClip), null);
            FirstUseWarm.Add("ultsfx:" + ship + ":" + table[r].phase, () => CombatAudio.Warm(Cue(r)));
        }
    }
}
