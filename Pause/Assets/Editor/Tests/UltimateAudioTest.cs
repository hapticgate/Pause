using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The ultimates' own sounds (UltimateAudio through CombatAudio):
//
//   CLIPS     every cue of every ship has its three takes in Resources/Audio/Ultimate/<ShipKey>, 44.1 kHz mono; loops import
//             as Vorbis, one-shots as PCM, all decompressed on load
//   WIRED     every Event phase of the table is played from the attack code (UltimateAudio.Hit(.., "phase"))
//   HOOKS     each ship's firing plays its Start cues and its loop (and the loop's tail when it ends), and the moments of
//             its attack (an impact, a hop, a shatter, a deploy, a strike ...); the Ion Lancer's charge plays with the slide-out
//   TAKES     a random take a play, never the same one twice in a row, all three heard
//   VOLLEY    four mines landing together arm with ONE beep; a cue re-triggered inside its interval is dropped
//   FREEZE    a 2.5 s freeze (time scale 0) plays nothing and replays nothing afterwards
//   LEVEL     a quiet take's trim lifts it to its siblings without ever asking for more than full volume
//   EFFECTS   nothing plays while the Effects toggle is off; a ship without clips falls back to the old sting
public static class UltimateAudioTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[USFX] PASS  " : "[USFX] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static double clock;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool sim = CombatAudio.Simulate;
        var oldClock = CombatAudio.Clock;
        try
        {
            CombatAudio.Simulate = true;
            CombatAudio.Clock = () => clock;
            CombatAudio.SimulateMissing = null;
            clock = 100.0;
            SoundSettings.SetSfxOn(true);
            SoundSettings.SetSfxVolume(1f);

            ClipsAreInstalled();
            EveryEventIsWired();
            TakesNeverRepeat();
            TrimsLevelTheTakes();
            EveryShipPlaysItsCues();
            IonChargesWithTheSlideOut();
            MinesArmWithOneBeep();
            AFreezeReplaysNothing();
            EffectsOffAndFallback();
        }
        finally
        {
            CombatAudio.Simulate = sim;
            CombatAudio.Clock = oldClock;
            CombatAudio.SimulateMissing = null;
            CombatAudio.Reset();
            Time.timeScale = 1f;
            AttackPool.StopAll();
        }
        Debug.Log("[USFX] failures: " + fails);
        return fails;
    }

    // ---- fixtures (as ShipAttacksTest) ----------------------------------------------------------------

    static void FreshScene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.aspect = .5625f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        collisionDetection.cloakTimer = 0f;
        collisionDetection.atomCheck = false;
        collisionDetection.lifeCounter = 0;
        moveBackGround.speed = .2f;
        Time.timeScale = 1f;
    }

    static List<GameObject> Field()
    {
        var foes = new List<GameObject>();
        for (int x = 0; x < 5; x++)
            for (int y = 0; y < 4; y++)
            {
                var go = new GameObject("hazard");
                go.tag = "Enimey";
                go.transform.position = new Vector3(-1.6f + x * .8f, -1.4f + y * 1.4f, 0f);
                ClearTarget.Ensure(go).SetRadius(.3f);
                foes.Add(go);
            }
        return foes;
    }

    static ShipPowerController Ship(int id)
    {
        PlayerPrefs.SetInt("spawnShip", id);
        var go = new GameObject("ship" + id, typeof(SpriteRenderer));
        go.transform.position = new Vector3(0f, -3f, 0f);
        var c = go.AddComponent<ShipPowerController>();
        c.SendMessage("Awake");
        c.SendMessage("Start");
        var gun = go.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        return c;
    }

    static void Teardown(ShipPowerController c, List<GameObject> foes)
    {
        if (c != null)
        {
            c.SendMessage("OnDestroy");
            if (c.Runner != null) c.Runner.SendMessage("OnDestroy");
            if (c.Secret != null) c.Secret.SendMessage("OnDestroy");
            Object.DestroyImmediate(c.gameObject);
        }
        if (foes != null) foreach (var f in foes) if (f != null) Object.DestroyImmediate(f);
        AttackPool.StopAll();
        CombatAudio.TickLoops(1f);
        collisionDetection.cloakTimer = 0f;
        collisionDetection.lifeCounter = 0;
    }

    static void Steps(ShipAttackRunner r, float seconds, float dt = .02f)
    {
        for (float t = 0f; t < seconds; t += dt)
        {
            clock += dt;
            r.Step(dt);
            CombatAudio.TickLoops(dt);
        }
    }

    static string Path(int ship, string phase) => UltimateAudio.PathOf(ship, phase);

    // ---- cases ----------------------------------------------------------------------------------------

    static void ClipsAreInstalled()
    {
        int cues = 0, missing = 0, wrong = 0, imports = 0;
        var bad = new List<string>();
        foreach (int ship in ShipId.All)
            foreach (var p in UltimateAudio.PhasesOf(ship))
            {
                cues++;
                for (int v = 1; v <= CombatAudio.Takes; v++)
                {
                    string res = Path(ship, p.Key) + "_v" + v;
                    var clip = Resources.Load<AudioClip>(res);
                    if (clip == null) { missing++; bad.Add(res); continue; }
                    if (clip.channels != 1 || clip.frequency != 44100 || clip.length < .03f || clip.length > 3.5f) { wrong++; bad.Add(res + " " + clip.channels + "ch " + clip.frequency + " " + clip.length); }
                    var imp = AssetImporter.GetAtPath("Assets/Audio/Resources/" + res + ".wav") as AudioImporter;
                    bool loop = CombatAudioImporter.IsLoop(res + ".wav");
                    if (imp == null || imp.defaultSampleSettings.loadType != AudioClipLoadType.DecompressOnLoad ||
                        imp.defaultSampleSettings.compressionFormat != (loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM))
                    { imports++; bad.Add(res + " import"); }
                }
            }
        Check("every ship has its own cues (" + cues + ")", cues >= 35);
        Check("every cue has its three takes, 44.1 kHz mono (" + missing + " missing, " + wrong + " wrong: " + string.Join(", ", bad.Take(6)) + ")", missing == 0 && wrong == 0);
        Check("loops import as Vorbis, one-shots as PCM, decompressed on load (" + imports + " off)", imports == 0);
    }

    static void EveryEventIsWired()
    {
        string src = string.Concat(Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith("UltimateAudio.cs")).Select(File.ReadAllText));
        var unwired = new List<string>();
        foreach (int ship in ShipId.All)
            foreach (var p in UltimateAudio.PhasesOf(ship))
                if (p.Value == UltimateAudio.Role.Event && !src.Contains("UltimateAudio.Hit(ship, \"" + p.Key + "\")") && !src.Contains("UltimateAudio.Hit(sh, \"" + p.Key + "\")")
                    && !IsTail(ship, p.Key))
                    unwired.Add(ShipId.KeyOf(ship) + "/" + p.Key);
        Check("every event cue is played from the attack code (" + string.Join(", ", unwired) + ")", unwired.Count == 0);
    }

    static bool IsTail(int ship, string phase) => (ship == 5 && phase == "tail") || (ship == 9 && phase == "sputter_out");

    static void TakesNeverRepeat()
    {
        bool never = true, fresh = true;
        for (int last = -1; last < 3; last++)
            for (int i = 0; i < 1000; i++)
            {
                int k = CombatAudio.NextTake(3, last, i / 1000f);
                if (k < 0 || k > 2) never = false;
                if (last >= 0 && k == last) never = false;
            }
        Check("NextTake never picks the last take again and stays in range", never);
        for (int i = 0; i < 100; i++) fresh &= CombatAudio.NextTake(2, i & 1, i / 100f) != (i & 1);
        Check("with two takes it alternates", fresh && CombatAudio.NextTake(1, 0, .5f) == 0);

        CombatAudio.Reset();
        var cue = CombatAudio.Define("Audio/Test/takes", .5f, .05f, 2);
        int prev = -1, repeats = 0;
        var seen = new int[3];
        for (int i = 0; i < 300; i++)
        {
            clock += .2;
            if (CombatAudio.Play(cue) != CombatAudio.Result.Played) continue;
            if (CombatAudio.LastTake == prev) repeats++;
            prev = CombatAudio.LastTake;
            seen[prev]++;
        }
        Check("300 plays: never the same take twice in a row (" + repeats + "), all three heard (" + string.Join("/", seen) + ")",
              repeats == 0 && seen.All(n => n > 50));
        clock += 1;
        CombatAudio.Play(cue);
        var again = CombatAudio.Play(cue);
        Check("a cue re-triggered inside its interval is dropped", again == CombatAudio.Result.Throttled);
    }

    static void TrimsLevelTheTakes()
    {
        CombatAudio.Reset();
        var cue = CombatAudio.Define("Audio/Test/trim", .9f, 0f, 2, 0f, 6f, 0f);
        var vol = new float[3];
        for (int i = 0; i < 60; i++) { clock += .1; CombatAudio.Play(cue); vol[CombatAudio.LastTake] = CombatAudio.LastVolume; }
        float ratio = vol[1] / Mathf.Max(.0001f, vol[0]);
        Check("a take trimmed +6 dB plays about 2x its siblings (" + ratio.ToString("0.00") + ")", Mathf.Abs(ratio - 1.995f) < .05f);
        Check("and never past full volume (" + vol.Max().ToString("0.00") + ")", vol.Max() <= 1f + 1e-4f);
    }

    static readonly Dictionary<int, string[]> mustHear = new Dictionary<int, string[]>
    {
        { 2, new[] { "chain_hop" } },
        { 5, new[] { "tail" } },
        { 6, new[] { "shatter" } },
        { 7, new[] { "deploy", "fold" } },
        { 8, new[] { "strike" } },
        { 9, new[] { "sputter_out" } },
        { 10, new[] { "mark_pop" } },
        { 12, new[] { "arm" } },
        { 15, new[] { "bounce" } },
        { 16, new[] { "detonate" } },
    };

    static void EveryShipPlaysItsCues()
    {
        foreach (int ship in ShipId.All)
        {
            FreshScene();
            CombatAudio.Reset();
            var foes = Field();
            var c = Ship(ship);
            c.Runner.Fire();
            Steps(c.Runner, ShipLoadoutTable.For(ship).attack == ShipAttack.WardenSentries ? 9f : 7f);
            int loopsLeft = CombatAudio.ActiveLoops;
            Teardown(c, foes);
            var missed = new List<string>();
            var heard = new List<string>();
            foreach (var p in UltimateAudio.PhasesOf(ship))
            {
                int n = CombatAudio.CountOf(Path(ship, p.Key));
                if (n > 0) heard.Add(p.Key + "x" + n);
                bool required = p.Value == UltimateAudio.Role.Start || p.Value == UltimateAudio.Role.Loop
                             || (mustHear.ContainsKey(ship) && mustHear[ship].Contains(p.Key));
                if (required && n == 0) missed.Add(p.Key);
            }
            Check(ShipId.KeyOf(ship) + ": its firing plays its cues (heard " + string.Join(", ", heard) + (missed.Count > 0 ? "; MISSED " + string.Join(", ", missed) : "") + ")",
                  missed.Count == 0);
            Check(ShipId.KeyOf(ship) + ": no loop outlives the firing (" + loopsLeft + ")", loopsLeft == 0);
        }
    }

    static void IonChargesWithTheSlideOut()
    {
        FreshScene();
        CombatAudio.Reset();
        var c = Ship(5);
        c.Arm(2f);
        c.Step(.5f);
        int before = CombatAudio.CountOf(Path(5, "charge"));
        c.Step(.5f);   // 1.0 s left: inside the 1.2 s slide-out
        int after = CombatAudio.CountOf(Path(5, "charge"));
        c.Step(.3f);
        Check("the Ion Lancer's charge starts once, as the gun slides out (" + before + " -> " + after + " -> " + CombatAudio.CountOf(Path(5, "charge")) + ")",
              before == 0 && after == 1 && CombatAudio.CountOf(Path(5, "charge")) == 1);
        Teardown(c, null);
    }

    static void MinesArmWithOneBeep()
    {
        FreshScene();
        CombatAudio.Reset();
        var c = Ship(12);
        c.Runner.Fire();
        Steps(c.Runner, .6f);
        int arm = CombatAudio.CountOf(Path(12, "arm"));
        Check("four mines landing together arm with one beep (" + arm + ")", arm == 1);
        Check("and the launch was one sound for the four (" + CombatAudio.CountOf(Path(12, "launch")) + ")", CombatAudio.CountOf(Path(12, "launch")) == 1);
        Teardown(c, null);
    }

    static void AFreezeReplaysNothing()
    {
        FreshScene();
        CombatAudio.Reset();
        var foes = Field();
        var c = Ship(7);
        c.Runner.Fire();
        Steps(c.Runner, .2f);   // pods in flight, nothing deployed yet
        int before = CombatAudio.Played;
        Time.timeScale = 0f;
        for (int i = 0; i < 150; i++) { clock += 1 / 60.0; c.Runner.SendMessage("Update"); CombatAudio.TickLoops(1 / 60f); }
        int frozen = CombatAudio.Played - before;
        Time.timeScale = 1f;
        Steps(c.Runner, 1.2f);
        int deploys = CombatAudio.CountOf(Path(7, "deploy"));
        Check("a 2.5 s freeze plays nothing (" + frozen + ")", frozen == 0);
        Check("and replays nothing after it: each pod lands once (" + deploys + ")", deploys == 3);
        Teardown(c, foes);
    }

    static void EffectsOffAndFallback()
    {
        FreshScene();
        CombatAudio.Reset();
        SoundSettings.SetSfxOn(false);
        var c = Ship(1);
        c.Runner.Fire();
        Steps(c.Runner, .5f);
        Check("Effects off: nothing plays (" + CombatAudio.Played + ")", CombatAudio.Played == 0);
        SoundSettings.SetSfxOn(true);
        Teardown(c, null);
        CombatAudio.SimulateMissing = p => p.StartsWith(UltimateAudio.Folder + "NeonComet/");
        Check("a ship whose clips are missing is not covered (it falls back to the old sting)", !UltimateAudio.Covers(1) && UltimateAudio.Covers(2));
        CombatAudio.SimulateMissing = null;
    }
}
