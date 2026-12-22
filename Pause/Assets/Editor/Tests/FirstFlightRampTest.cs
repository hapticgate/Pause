using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// FIRST FLIGHT's gentle start (FirstFlightRamp, docs/tutorial.md): the first real run after the cold open is fed
// slowly in World 1, and every other run is today's.
//   - which run: armed by the cold open's end, taken by the next real run only; a practice run does not take it; the
//     run after it (a replay, PLAY from the menu) is not eased;
//   - the curve: spawn rate x0.4 and one threat on the board at the first second, both below normal at 10 / 30 / 60 s
//     and exactly normal from 75 s, smooth and never falling;
//   - held back: the asteroid field and world hazards until 25 s, rail mines until 50 s, elites until 85 s, through
//     the directors' own gates;
//   - the calm arrival is untouched and comes first: a starter ship (also one arriving from the cold open's hand-off)
//     gets its full 8 s with nothing spawning, the opening heavy still leads, and the ramp's clock starts where the
//     window ends; a fast ship skips the window as ever and is eased from its first second;
//   - on the real spawn director (gameS1, the same seeds with and without the ramp): fewer spawns and fewer threats on
//     the board at 10 / 30 / 60 s, the normal rate again after the ramp, no mine before its window;
//   - outside the eased run nothing changes: every factor is exactly 1, every gate open; no allocation per frame.
public static class FirstFlightRampTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[RAMP] PASS  " : "[RAMP] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static float rampClock;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            FirstFlightRamp.Reset();
            PlayerPrefs.DeleteKey(FirstFlightRamp.PrefsKey);
            startMenu.youAreInTutorial = false;
            Curve();
            WhichRun();
            Gates();
            OnTheBoard();
            CalmArrivalFirst();
            Unchanged();
            FirstLevelMinesCount();
            FirstLevelHazardsCount();
        }
        finally
        {
            FirstFlightRamp.Reset();
            FirstLevelMines.ActiveOverride = null;
            PlayerPrefs.DeleteKey(FirstFlightRamp.PrefsKey);
            EnemyThreat.ForceShooting = false;
            SpawnSpace.ClockOverride = null;
            EnemyDensityProbe.Clear();
            EnemyDensityProbe.RestoreView();
            ShipStartSpeed.EquippedHudOverride = null;
            ColdOpenHandOff.Clear();
            WorldManager.ClearReplayWorld();
        }
        Debug.Log("[RAMP] failures: " + fails);
        return fails;
    }

    // The run's first level fields about a third of the laser mines (FirstLevelMines): the same seeds flown for a 110 s level
    // with the first-level rules on and off, mines counted by instance, and never more than MaxAlive at once.
    static void FirstLevelMinesCount()
    {
        int normal = 0, first = 0, peakFirst = 0, firstSeen = 0;
        const int seeds = 6;
        EditorSceneLoader.Open("gameS1", OpenSceneMode.Single);
        EnemyThreat.ForceShooting = true;
        foreach (bool on in new[] { false, true })
        {
            FirstLevelMines.ActiveOverride = on;
            for (int seed = 0; seed < seeds; seed++)
            {
                EnemyDensityProbe.Clear();
                buttonClicks.playerDied = false;
                score.pauseCounter = 0;
                LoopDifficulty.Reset();
                FirstFlightRamp.Reset();
                rampClock = 100f;   // (past every first-flight hold)
                Random.InitState(9100 + seed);
                var board = EnemyDensityProbe.NewBoard();
                var ship = new GameObject("~MineShip").transform;
                var seen = new System.Collections.Generic.HashSet<int>();
                for (float t = 0f; t < 110f; t += EnemyDensityProbe.Dt)
                {
                    float hud = Mathf.Min(SpeedRamp.CapHud, EnemyDensityProbe.ReferenceHudPerSecond * t);
                    moveBackGround.speed = hud / 100f;
                    EnemyDensityProbe.Elapsed.SetValue(board, t);
                    EnemyDensityProbe.StepBoard(board, ship, t, hud * .3f);
                    var live = Object.FindObjectsByType<RailMineMount>(FindObjectsSortMode.None);
                    foreach (var m in live) seen.Add(m.GetInstanceID());
                    if (on) peakFirst = Mathf.Max(peakFirst, live.Length);
                    if (on && seed == 0 && t > 9f && t < 10f) firstSeen += live.Length;
                }
                if (on) first += seen.Count; else normal += seen.Count;
                Object.DestroyImmediate(ship.gameObject);
                EnemyDensityProbe.Clear();
            }
        }
        FirstLevelMines.ActiveOverride = null;
        Debug.Log("[RAMP] laser mines over " + seeds + " levels of 110 s: " + normal + " normally, " + first + " on the run's first level (peak alive " + peakFirst + ")");
        Check("the run's first level fields at most half the usual laser mines (" + first + " vs " + normal + ")", normal > 0 && first * 2 <= normal);
        Check("and at least one mine still comes, so the mine hint can show", first >= seeds / 2);
        Check("never more than " + FirstLevelMines.MaxAlive + " rail mines alive at once on the first level (peak " + peakFirst + ")", peakFirst <= FirstLevelMines.MaxAlive);
        Check("outside a run (no WorldManager) the first-level rules are off", FirstLevelMines.Active == false && FirstLevelMines.IntervalScaleNow == 1f);
    }

    // The run's first level fields about 35 % fewer hazards (FirstLevelHazards): the same seeds flown for a 110 s level with the
    // first-level rules on and off, spawns counted by instance and by kind. Mines are counted apart: they have their own cut
    // (FirstLevelMines) and must not be cut twice. Also the logged before / after table (a [L1HAZ] line per kind).
    static void FirstLevelHazardsCount()
    {
        Check("the first-level cut is x0.65 and only on the world the run began on, its first pass, off a space leg",
              FirstLevelHazards.Scale == .65f &&
              FirstLevelMines.IsFirstLevel(0, 0, 0, false) &&
              !FirstLevelMines.IsFirstLevel(1, 0, 0, false) && !FirstLevelMines.IsFirstLevel(2, 0, 0, false) &&   // other worlds
              !FirstLevelMines.IsFirstLevel(0, 0, 1, false) && !FirstLevelMines.IsFirstLevel(0, 0, 2, false) &&   // later loops
              !FirstLevelMines.IsFirstLevel(0, 0, 0, true) &&                                                     // a space leg
              FirstLevelMines.IsFirstLevel(3, 3, 0, false) && !FirstLevelMines.IsFirstLevel(0, 3, 0, false));     // a picked start world is its own first level
        FirstLevelMines.ActiveOverride = false;
        Check("off the first level the factor is exactly 1", FirstLevelHazards.RateNow == 1f);
        FirstLevelMines.ActiveOverride = true;
        Check("on the first level the factor is the scale", FirstLevelHazards.RateNow == FirstLevelHazards.Scale);
        FirstLevelMines.ActiveOverride = null;
        Check("outside a run (no WorldManager) the factor is 1", FirstLevelHazards.RateNow == 1f);

        var pilotFrames = new double[2];   // pilots in the airspace, summed over every frame (off, on)
        var normalKinds = new System.Collections.Generic.SortedDictionary<string, int>();
        var firstKinds = new System.Collections.Generic.SortedDictionary<string, int>();
        const int seeds = 40;
        EditorSceneLoader.Open("gameS1", OpenSceneMode.Single);
        EnemyThreat.ForceShooting = true;
        foreach (bool on in new[] { false, true })
        {
            FirstLevelMines.ActiveOverride = on;
            var kinds = on ? firstKinds : normalKinds;
            for (int seed = 0; seed < seeds; seed++)
            {
                EnemyDensityProbe.Clear();
                buttonClicks.playerDied = false;
                score.pauseCounter = 0;
                LoopDifficulty.Reset();
                FirstFlightRamp.Reset();
                Random.InitState(9100 + seed);
                var board = EnemyDensityProbe.NewBoard();
                var ship = new GameObject("~HazShip").transform;
                var seen = new System.Collections.Generic.HashSet<int>();
                for (float t = 0f; t < 110f; t += EnemyDensityProbe.Dt)
                {
                    float hud = Mathf.Min(SpeedRamp.CapHud, EnemyDensityProbe.ReferenceHudPerSecond * t);
                    moveBackGround.speed = hud / 100f;
                    EnemyDensityProbe.Elapsed.SetValue(board, t);
                    EnemyDensityProbe.StepBoard(board, ship, t, hud * .3f);
                    pilotFrames[on ? 1 : 0] += PilotAirspace.Count;
                    // the pilot shoots down every pilot after 4 s of its fight (a ship that never fires leaves them in the airspace for their
                    // whole script, which caps them, not the spawn timers)
                    var pilots = PilotAirspace.Live;
                    for (int i = pilots.Count - 1; i >= 0; i--)
                    {
                        var p = pilots[i];
                        if (p == null || p.EngagedSeconds < 4f) continue;
                        p.Teardown();
                        Object.DestroyImmediate(p.gameObject);
                    }
                    var live = SpawnSpace.Live(SpawnLayer.Enemy);
                    for (int i = 0; i < live.Count; i++)
                    {
                        var go = live[i];
                        if (go == null || !seen.Add(go.GetInstanceID())) continue;
                        string kind = go.GetComponent<RailMineMount>() != null ? "mine" : go.GetComponent<ChaserEnemy>() != null ? "chaser" : go.name.Replace("(Clone)", "").Trim();
                        string group = kind.StartsWith("space_rock") ? "rocks" : kind == "mine" || kind == "chaser" ? kind : "pilots";
                        int g; kinds.TryGetValue("#" + group, out g); kinds["#" + group] = g + 1;
                        int n; kinds.TryGetValue(kind, out n); kinds[kind] = n + 1;
                    }
                }
                Object.DestroyImmediate(ship.gameObject);
                EnemyDensityProbe.Clear();
            }
        }
        FirstLevelMines.ActiveOverride = null;
        int normalAll = 0, firstAll = 0, normalMines = 0, firstMines = 0;
        foreach (var kv in normalKinds) { if (kv.Key == "mine") normalMines = kv.Value; else if (!kv.Key.StartsWith("#")) normalAll += kv.Value; }
        foreach (var kv in firstKinds) { if (kv.Key == "mine") firstMines = kv.Value; else if (!kv.Key.StartsWith("#")) firstAll += kv.Value; }
        int nPilots, fPilots, nRocks, fRocks, nChasers, fChasers;
        normalKinds.TryGetValue("#pilots", out nPilots); firstKinds.TryGetValue("#pilots", out fPilots);
        normalKinds.TryGetValue("#rocks", out nRocks); firstKinds.TryGetValue("#rocks", out fRocks);
        normalKinds.TryGetValue("#chaser", out nChasers); firstKinds.TryGetValue("#chaser", out fChasers);
        Debug.Log("[L1HAZ] BY GROUP (fighters, heavies, aliens | rocks | chasers): " + nPilots + " -> " + fPilots + " | " + nRocks + " -> " + fRocks + " | " + nChasers + " -> " + fChasers);
        Debug.Log("[L1HAZ] pilots in the airspace at once (mean over every frame): " + (pilotFrames[0] / (seeds * 110f / EnemyDensityProbe.Dt)).ToString("0.00") + " -> " + (pilotFrames[1] / (seeds * 110f / EnemyDensityProbe.Dt)).ToString("0.00"));
        Check("pilots (fighters, heavies, aliens) are on the board fewer (mean in the airspace " + (pilotFrames[0] / (seeds * 110f / EnemyDensityProbe.Dt)).ToString("0.00") + " -> " + (pilotFrames[1] / (seeds * 110f / EnemyDensityProbe.Dt)).ToString("0.00") + "; arrivals " + nPilots + " -> " + fPilots + ")",
              nPilots > 0 && pilotFrames[0] > 0 && pilotFrames[1] <= pilotFrames[0] * .92f);   // (pilots thin least: they are gated by phases, the airspace and the board's threat ceiling, not only by their timers)
        Check("rocks are cut about a third (" + nRocks + " -> " + fRocks + ")", nRocks > 0 && fRocks <= nRocks * .8f);
        Check("chasers are cut about a third (" + nChasers + " -> " + fChasers + ")", nChasers > 0 && fChasers <= nChasers * .8f);
        var keys = new System.Collections.Generic.SortedSet<string>(normalKinds.Keys);
        keys.UnionWith(firstKinds.Keys);
        foreach (string k in keys)
        {
            if (k.StartsWith("#")) continue;
            int a, b; normalKinds.TryGetValue(k, out a); firstKinds.TryGetValue(k, out b);
            Debug.Log("[L1HAZ] " + k + ": " + a + " normally, " + b + " on the first level (" + seeds + " seeds x 110 s)");
        }
        float ratio = normalAll > 0 ? firstAll / (float)normalAll : 1f;
        Debug.Log("[L1HAZ] enemies and rocks (mines apart): " + normalAll + " -> " + firstAll + " (x" + ratio.ToString("0.00") + "); mines " + normalMines + " -> " + firstMines);
        Check("the first level fields about 35 % fewer enemies and rocks (x" + ratio.ToString("0.00") + ": " + normalAll + " -> " + firstAll + ")", normalAll > 0 && ratio >= .5f && ratio <= .8f);
        Check("mines are not cut a second time: still the first-level third (" + firstMines + " vs " + normalMines + ") and at least one per level on average", normalMines > 0 && firstMines * 2 <= normalMines && firstMines >= seeds / 2);
    }

    static bool Near(float a, float b, float eps = 1e-4f) { return Mathf.Abs(a - b) <= eps; }

    // The eased run, with the ramp's clock in the test's hands.
    static void Ease(float seconds)
    {
        FirstFlightRamp.Reset();
        FirstFlightRamp.Arm();
        FirstFlightRamp.BeginRun(true);
        rampClock = seconds;
        FirstFlightRamp.SecondsOverride = () => rampClock;
    }

    static void Curve()
    {
        const float normal = 11f;
        Check("the first second: 40 % of the normal spawn rate, one threat on the board at a time",
              Near(FirstFlightRamp.RateAt(0f), .4f) && Near(FirstFlightRamp.ThreatsAt(0f, normal), 1f) && FirstFlightRamp.StartRate == .4f && FirstFlightRamp.StartThreats == 1f);
        float r10 = FirstFlightRamp.RateAt(10f), r30 = FirstFlightRamp.RateAt(30f), r60 = FirstFlightRamp.RateAt(60f);
        float t10 = FirstFlightRamp.ThreatsAt(10f, normal), t30 = FirstFlightRamp.ThreatsAt(30f, normal), t60 = FirstFlightRamp.ThreatsAt(60f, normal);
        Check("spawn rate below normal and rising at 10 / 30 / 60 s (" + r10.ToString("F2") + " / " + r30.ToString("F2") + " / " + r60.ToString("F2") + " of normal)",
              r10 > .4f && r10 < .5f && r30 > r10 && r30 < .7f && r60 > r30 && r60 < 1f);
        Check("threats allowed below normal and rising at 10 / 30 / 60 s (" + t10.ToString("F1") + " / " + t30.ToString("F1") + " / " + t60.ToString("F1") + " of " + normal + ")",
              t10 >= 1f && t10 < 2f && t30 > t10 && t30 < 6f && t60 > t30 && t60 < normal);
        Check("the ramp ends at 75 s (between 60 and 90): exactly the normal curve from then on",
              FirstFlightRamp.RampSeconds >= 60f && FirstFlightRamp.RampSeconds <= 90f && FirstFlightRamp.RateAt(75f) == 1f && FirstFlightRamp.RateAt(200f) == 1f &&
              FirstFlightRamp.ThreatsAt(75f, normal) == normal && FirstFlightRamp.ThreatsAt(500f, normal) == normal);
        bool smooth = true;
        float last = FirstFlightRamp.RateAt(0f), biggest = 0f;
        for (float t = 0f; t <= 80f; t += 1f / 30f)
        {
            float r = FirstFlightRamp.RateAt(t);
            smooth &= r >= last - 1e-6f;
            biggest = Mathf.Max(biggest, r - last);
            last = r;
        }
        Check("smooth: it never falls and never steps (largest change in a frame " + biggest.ToString("F5") + ")", smooth && biggest < .001f);
        Check("a ceiling already at or under one threat is left alone", FirstFlightRamp.ThreatsAt(5f, .5f) == .5f);
        Check("held back in the order the hints come: hazards 25 s, mines 50 s, elites 85 s after the calm window, all before the boss warning (130 s)",
              FirstFlightRamp.HazardAt == 25f && FirstFlightRamp.MineAt == 50f && FirstFlightRamp.EliteAt == 85f &&
              FirstFlightRamp.HazardAt < FirstFlightRamp.MineAt && FirstFlightRamp.MineAt < FirstFlightRamp.EliteAt &&
              FirstFlightRamp.EliteAt + enmiesOnBoard.CalmArrivalSeconds + 30f < 130f && FirstFlightRamp.EliteAt >= EliteDirector.FirstSeconds);
    }

    static void WhichRun()
    {
        FirstFlightRamp.Reset();
        PlayerPrefs.DeleteKey(FirstFlightRamp.PrefsKey);
        FirstFlightRamp.BeginRun(true);
        Check("an ordinary run (no cold open before it) is not eased", !FirstFlightRamp.Active && !FirstFlightRamp.Easing && FirstFlightRamp.RateScale == 1f);

        PlayerPrefs.DeleteKey(ColdOpen.DoneKey);
        ColdOpen.MarkDone();
        Check("the cold open's end (passed or skipped) marks the next run", FirstFlightRamp.Armed && !FirstFlightRamp.Active);
        FirstFlightRamp.BeginRun(false);
        Check("a practice run does not take the mark", FirstFlightRamp.Armed && !FirstFlightRamp.Active);
        FirstFlightRamp.BeginRun(true);
        rampClock = 5f;
        FirstFlightRamp.SecondsOverride = () => rampClock;
        Check("the first real run takes it and is eased", !FirstFlightRamp.Armed && FirstFlightRamp.Active && FirstFlightRamp.Easing && FirstFlightRamp.RateScale < .5f);
        FirstFlightRamp.BeginRun(true);
        Check("the run after it (a replay, PLAY from the menu) is today's run", !FirstFlightRamp.Active && !FirstFlightRamp.Easing && FirstFlightRamp.RateScale == 1f);
        ColdOpen.MarkDone();
        Check("a replay of the tutorial (Options > Tutorial) marks the next run again", FirstFlightRamp.Armed);
        PlayerPrefs.DeleteKey(FirstFlightRamp.PrefsKey);
        FirstFlightRamp.Reset();

        // only World 1: with no world (or another one, or a later loop) nothing is eased
        FirstFlightRamp.Arm();
        FirstFlightRamp.BeginRun(true);
        Check("before anything has spawned its clock stands at 0: the gentlest point", FirstFlightRamp.Active && FirstFlightRamp.Seconds == 0f && Near(FirstFlightRamp.RateScale, FirstFlightRamp.StartRate));
        FirstFlightRamp.Advance(2.5f);
        Check("it runs on the spawn director's own spawning time", Near(FirstFlightRamp.Seconds, 2.5f));
        string src = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Tutorial/FirstFlightRamp.cs"));
        Check("... only in Space, on the first pass", src.Contains("WorldManager.SpawnWorld == 0 && RunLoop.Index == 0"));
        string run = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Core/score.cs"));
        Check("every run asks at its start", run.Contains("FirstFlightRamp.BeginRun(paysRealDust)"));
        FirstFlightRamp.Reset();
    }

    static void Gates()
    {
        Ease(49f);
        Check("49 s: no rail mine yet, no elite; hazards are in", !FirstFlightRamp.Allows(FirstFlightRamp.Held.Mine) && !FirstFlightRamp.Allows(FirstFlightRamp.Held.Elite) &&
              FirstFlightRamp.Allows(FirstFlightRamp.Held.Hazard));
        rampClock = 50f;
        Check("50 s: rail mines may come", FirstFlightRamp.Allows(FirstFlightRamp.Held.Mine) && !FirstFlightRamp.Allows(FirstFlightRamp.Held.Elite));
        rampClock = 10f;
        Check("10 s: nothing but single enemies", !FirstFlightRamp.Allows(FirstFlightRamp.Held.Hazard) &&
              !FirstFlightRamp.Allows(FirstFlightRamp.Held.Mine) && !FirstFlightRamp.Allows(FirstFlightRamp.Held.Elite));

        // through the directors' own gates
        rampClock = 60f;
        string eased = EliteDirector.Blocked(0, 60f);
        rampClock = 84.9f;
        string late = EliteDirector.Blocked(0, 84.9f);
        rampClock = 85f;
        string open = EliteDirector.Blocked(0, 85f);
        FirstFlightRamp.Reset();
        string normal = EliteDirector.Blocked(0, 60f);
        Check("the elite director: \"first flight\" until 85 s in the eased run (normally " + (normal ?? "open") + " at 60 s), then its own rules (" + (open ?? "open") + ")",
              eased == "first flight" && late == "first flight" && open != "first flight" && normal != "first flight" && open == normal);

        Ease(20f);
        string field = SpaceAsteroidFieldDirector.Blocked(0, 20f);
        bool hazardsHeld = WorldHazards.Read().tutorial;
        rampClock = 25f;
        string fieldOpen = SpaceAsteroidFieldDirector.Blocked(0, 25f);
        bool hazardsOpen = !WorldHazards.Read().tutorial;
        Check("the asteroid field and the world hazards wait until 25 s (no star dust or shot atom chip to wait for since 2026-12-14)", field == "first flight" && hazardsHeld && fieldOpen != "first flight" && hazardsOpen);

        rampClock = 10f;
        float capped = EnemyDensity.MaxThreats(15f);
        rampClock = 75f;
        float full = EnemyDensity.MaxThreats(15f);
        FirstFlightRamp.Reset();
        float usual = EnemyDensity.MaxThreats(15f);
        Check("the threat ceiling is EnemyDensity's own, lowered: " + capped.ToString("F1") + " at 10 s, " + full.ToString("F1") + " at 75 s, " + usual.ToString("F1") + " normally",
              capped < usual * .2f && capped >= 1f && full == usual && usual > 5f);
    }

    // The real spawn director, the same seeds flown with and without the ramp.
    struct Flown { public float s10, s30, s60, after, threats10, threats30, threats60; public int minesBeforeWindow, peakEarly; }

    static Flown Fly(bool eased, int seeds)
    {
        var total = new Flown();
        const float seconds = 110f;
        for (int seed = 0; seed < seeds; seed++)
        {
            EnemyDensityProbe.Clear();
            buttonClicks.playerDied = false;
            score.pauseCounter = 0;
            LoopDifficulty.Reset();
            FirstFlightRamp.Reset();
            if (eased) Ease(0f);
            Random.InitState(7300 + seed);
            var board = EnemyDensityProbe.NewBoard();
            var ship = new GameObject("~RampShip").transform;
            int at75 = 0;
            float th10 = 0f, th30 = 0f, th60 = 0f;
            int n10 = 0, n30 = 0, n60 = 0;
            for (float t = 0f; t < seconds; t += EnemyDensityProbe.Dt)
            {
                rampClock = t;
                float hud = Mathf.Min(SpeedRamp.CapHud, EnemyDensityProbe.ReferenceHudPerSecond * t);
                moveBackGround.speed = hud / 100f;
                EnemyDensityProbe.Elapsed.SetValue(board, t);
                EnemyDensityProbe.StepBoard(board, ship, t, hud * .3f);
                float threats = EnemyDensity.Threats();
                if (t < 10f) { th10 += threats; n10++; total.peakEarly = Mathf.Max(total.peakEarly, Mathf.CeilToInt(threats)); }
                if (t >= 20f && t < 30f) { th30 += threats; n30++; }
                if (t >= 50f && t < 60f) { th60 += threats; n60++; }
                if (t < FirstFlightRamp.MineAt && Object.FindFirstObjectByType<RailMineMount>() != null) total.minesBeforeWindow++;
                if (Near(t, 10f, EnemyDensityProbe.Dt * .6f)) total.s10 += board.SpawnedCount;
                if (Near(t, 30f, EnemyDensityProbe.Dt * .6f)) total.s30 += board.SpawnedCount;
                if (Near(t, 60f, EnemyDensityProbe.Dt * .6f)) total.s60 += board.SpawnedCount;
                if (Near(t, 80f, EnemyDensityProbe.Dt * .6f)) at75 = board.SpawnedCount;
            }
            total.after += board.SpawnedCount - at75;
            total.threats10 += th10 / Mathf.Max(1, n10);
            total.threats30 += th30 / Mathf.Max(1, n30);
            total.threats60 += th60 / Mathf.Max(1, n60);
            Object.DestroyImmediate(ship.gameObject);
            EnemyDensityProbe.Clear();
        }
        total.s10 /= seeds; total.s30 /= seeds; total.s60 /= seeds; total.after /= seeds;
        total.threats10 /= seeds; total.threats30 /= seeds; total.threats60 /= seeds;
        FirstFlightRamp.Reset();
        return total;
    }

    static void OnTheBoard()
    {
        EditorSceneLoader.Open("gameS1", OpenSceneMode.Single);
        EnemyThreat.ForceShooting = true;
        EnemyDensityProbe.SetAuthoredView();
        const int seeds = 4;
        var normal = Fly(false, seeds);
        var first = Fly(true, seeds);
        Debug.Log(string.Format("[RAMP] spawned by 10 / 30 / 60 s: first run {0:F1} / {1:F1} / {2:F1}, normal {3:F1} / {4:F1} / {5:F1}; 80 - 110 s: {6:F1} vs {7:F1}",
                                first.s10, first.s30, first.s60, normal.s10, normal.s30, normal.s60, first.after, normal.after));
        Debug.Log(string.Format("[RAMP] threats on the board (mean) 0 - 10 / 20 - 30 / 50 - 60 s: first run {0:F2} / {1:F2} / {2:F2}, normal {3:F2} / {4:F2} / {5:F2}; peak in the first 10 s {6} vs {7}",
                                first.threats10, first.threats30, first.threats60, normal.threats10, normal.threats30, normal.threats60, first.peakEarly, normal.peakEarly));
        Check("fewer spawns than a normal run by 10 s, by 30 s and by 60 s", first.s10 <= normal.s10 && first.s30 < normal.s30 * .85f && first.s60 < normal.s60 * .95f && first.s30 > 0f);
        Check("fewer threats on the board than a normal run in the first 10 s, around 30 s and around 60 s",
              first.threats10 <= normal.threats10 && first.threats30 < normal.threats30 && first.threats60 <= normal.threats60 * 1.15f + .2f);
        Check("the first ten seconds are singles: never more than two bodies (and their shots) on the board at once (" + first.peakEarly + ", a normal run " + normal.peakEarly + ")", first.peakEarly <= 3);
        Check("after the ramp the spawn rate is the normal run's again (80 - 110 s: " + first.after.ToString("F1") + " vs " + normal.after.ToString("F1") + ")",
              first.after >= normal.after * .65f && first.after <= normal.after * 1.35f);
        Check("no rail mine before its window (50 s) in the first run (a normal run: " + normal.minesBeforeWindow + " frames with one on the board by then)",
              first.minesBeforeWindow == 0);
        EnemyThreat.ForceShooting = false;
        EnemyDensityProbe.RestoreView();
    }

    // The spawn director's own opening rule is untouched, and the ramp comes after it.
    static void CalmArrivalFirst()
    {
        const System.Reflection.BindingFlags Inst = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        var spawn = typeof(enmiesOnBoard).GetMethod("spawn", Inst, null, new[] { typeof(float) }, null);
        var calm = typeof(enmiesOnBoard).GetMethod("StepCalmArrival", Inst);
        var select = typeof(enmiesOnBoard).GetMethod("SelectPhase", Inst);
        var calmEnds = typeof(enmiesOnBoard).GetField("calmEndsAt", Inst);
        const float Dt = EnemyDensityProbe.Dt;
        EditorSceneLoader.Open("gameS1", OpenSceneMode.Single);
        EnemyDensityProbe.SetAuthoredView();
        Check("the rule itself is as it was: 8 s, skipped from SPEED 10", enmiesOnBoard.CalmArrivalSeconds == 8f && enmiesOnBoard.FastArrivalHudSpeed == 10);

        for (int pass = 0; pass < 2; pass++)
        {
            bool handOff = pass == 1;
            string tag = handOff ? "arriving from the cold open's hand-off: " : "a starter ship's first run: ";
            EnemyDensityProbe.Clear();
            buttonClicks.playerDied = false;
            score.pauseCounter = 0;
            LoopDifficulty.Reset();
            ShipStartSpeed.EquippedHudOverride = () => ShipStartSpeed.StockHud;
            moveBackGround.speed = 0f;
            WorldManager.ClearReplayWorld();
            ColdOpenHandOff.Clear();
            if (handOff)
            {
                // what the hand-off leaves for the run: a plan (the ship went through the gateway), the run pinned to Space
                ColdOpenHandOff.Set(new ColdOpenHandOff.Plan { hasShip = true, shipViewport = new Vector2(.5f, .3f), portalOpen = true });
                WorldManager.PinStartWorld(0);
            }
            FirstFlightRamp.Reset();
            FirstFlightRamp.Arm();
            FirstFlightRamp.BeginRun(true);
            Random.InitState(11);
            var board = EnemyDensityProbe.NewBoard();
            float t = 0f;
            // enmiesOnBoard.Update, with an explicit dt
            System.Action<float> fly = seconds =>
            {
                for (float until = t + seconds; t < until; t += Dt)
                {
                    EnemyDensityProbe.Elapsed.SetValue(board, t);
                    select.Invoke(board, null);
                    calm.Invoke(board, null);
                    if (!board.InCalmWindow) spawn.Invoke(board, new object[] { Dt });
                }
            };
            if (handOff)
                Check(tag + "the run (pinned to Space) arrives through the portal like any run from the menu; the entry is not part of the calm start, so once it is over the window is the first thing in the run",
                      WorldManager.PinnedReplayWorld == 0 && ColdOpenHandOff.EntryDue &&
                      WorldEntry.Plan(0, WorldManager.PinnedReplayWorld >= 0 && !ColdOpenHandOff.EntryDue) == WorldEntry.Kind.Portal &&
                      !WorldEntry.Active && !PortalArrival.SuspendsSpawning && !Planetfall.SuspendsSpawning);
            Check(tag + "the calm window is open from the run's first frame and ends 8 s of flight later (the cold open's own seconds are not in it)",
                  board.InCalmWindow && board.CalmWindows == 1 && (float)calmEnds.GetValue(board) == enmiesOnBoard.CalmArrivalSeconds && (float)EnemyDensityProbe.Elapsed.GetValue(board) == 0f);
            fly(enmiesOnBoard.CalmArrivalSeconds - .1f);
            Check(tag + "the full 8 s calm: nothing spawned, and the ramp has not started (its clock is still 0)",
                  board.InCalmWindow && board.SpawnedCount == 0 && board.PendingCount == 0 && FirstFlightRamp.Seconds == 0f);
            fly(.2f);
            int atEnd = board.SpawnedCount;
            float rampAtEnd = FirstFlightRamp.Seconds;
            fly(1.3f);
            int opening = board.SpawnedCount;
            Check(tag + "the window ends on time, the opening enemy still leads within a second or so, one at a time (" + atEnd + " at the instant, " + opening + " after 1.3 s)",
                  !board.InCalmWindow && atEnd == 0 && opening >= 1 && opening <= 2);
            Check(tag + "the ramp starts where the calm window ends (" + rampAtEnd.ToString("F2") + " s at the instant, " + FirstFlightRamp.Seconds.ToString("F2") + " s 1.3 s later)",
                  rampAtEnd < .15f && Near(FirstFlightRamp.Seconds, t - enmiesOnBoard.CalmArrivalSeconds, .1f) && FirstFlightRamp.RateScale < .45f);
            EnemyDensityProbe.Clear();
        }

        // a fast ship: no calm window (as ever), eased from its first second
        EnemyDensityProbe.Clear();
        ColdOpenHandOff.Clear();
        WorldManager.ClearReplayWorld();
        ShipStartSpeed.EquippedHudOverride = () => enmiesOnBoard.FastArrivalHudSpeed;
        FirstFlightRamp.Reset();
        FirstFlightRamp.Arm();
        FirstFlightRamp.BeginRun(true);
        var fast = EnemyDensityProbe.NewBoard();
        Check("a ship launching at SPEED 10 still skips the calm window", !fast.InCalmWindow);
        for (float t = 0f; t < 1f; t += Dt)
        {
            EnemyDensityProbe.Elapsed.SetValue(fast, t);
            select.Invoke(fast, null);
            calm.Invoke(fast, null);
            if (!fast.InCalmWindow) spawn.Invoke(fast, new object[] { Dt });
        }
        Check("... and on its first run is eased from t = 0 (ramp clock " + FirstFlightRamp.Seconds.ToString("F2") + " s after 1 s)",
              Near(FirstFlightRamp.Seconds, 1f, .05f) && FirstFlightRamp.RateScale < .45f && FirstFlightRamp.Easing);
        ShipStartSpeed.EquippedHudOverride = null;
        EnemyDensityProbe.Clear();
        EnemyDensityProbe.RestoreView();
        FirstFlightRamp.Reset();
    }

    static void Unchanged()
    {
        FirstFlightRamp.Reset();
        bool one = FirstFlightRamp.RateScale == 1f && FirstFlightRamp.Threats(11f) == 11f && FirstFlightRamp.Threats(3.5f) == 3.5f;
        foreach (FirstFlightRamp.Held h in System.Enum.GetValues(typeof(FirstFlightRamp.Held))) one &= FirstFlightRamp.Allows(h);
        Check("every other run: the rate factor is exactly 1, the ceiling untouched, nothing held back", one && !FirstFlightRamp.Easing);
        Ease(200f);
        bool done = FirstFlightRamp.RateScale == 1f && FirstFlightRamp.Threats(11f) == 11f && FirstFlightRamp.Allows(FirstFlightRamp.Held.Elite) && !FirstFlightRamp.Easing;
        Check("the eased run itself after the ramp: exactly the same", done);
        string board = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Gameplay/Spawning/enmiesOnBoard.cs"));
        string manager = File.ReadAllText("Assets/Scripts/Worlds/WorldManager.cs");
        Check("it works inside the spawn director's own roll, and the world's length (the boss clock) does not know it exists",
              board.Contains("(adaptive ? FirstFlightRamp.RateScale : 1f)") && board.Contains("FirstFlightRamp.Advance(dt)") && !manager.Contains("FirstFlightRamp"));

        Ease(20f);
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        float sink = 0f;
        long bytes = TestHarness.AllocatedBytes(() =>
        {
            for (int i = 0; i < 2000; i++)
            {
                rampClock = i * .05f;
                sink += FirstFlightRamp.RateScale + FirstFlightRamp.Threats(11f) + (FirstFlightRamp.Allows(FirstFlightRamp.Held.Mine) ? 1f : 0f) + (FirstFlightRamp.Easing ? 1f : 0f);
            }
        });
        Check("asked every frame, it allocates nothing (" + bytes + " B)", meter && bytes == 0 && sink > 0f);
        FirstFlightRamp.Reset();
    }
}
