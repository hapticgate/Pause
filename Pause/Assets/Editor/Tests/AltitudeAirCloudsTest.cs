using UnityEditor.SceneManagement;
using UnityEngine;

// CLOUDS AT THE SHIP'S OWN HEIGHT (AltitudeClouds' air banks; AltitudeTuning's linger and cruise knobs; docs/altitude-change.md,
// "Clouds at the ship's height"). User, 2026-12-01: "since we are so high have the ship pass clouds on the same plane sometimes,
// like when we rise up above the clouds from ascending, have the clouds stay and drift away slowly vs just disappear ... and
// sometimes just in general have the clouds be there". Separate from the cloud shadows (CloudShadowLayer), which stay as they are.
//
//   Soft        every bank at the ship's height is the world's own soft painted cloud (its ceiling's banks and wisps, in its
//               ceiling material; user, 1.3.0: "i like these clouds ... i dont like these clouds"), never a script-drawn blob.
//   Linger      after a climb (the scheduled one, and the forced way out of a low boss world) the banks stay: still drawn 2 s
//               on, drifting down and sideways with parallax, fading, gone by about 10 s; a PAUSE holds them.
//   Cruise      at cruise a bank group comes within the first-group window and then every CruiseEveryMin..Max s of calm, never
//               in the room before the dive's warning; none while the boss warning or fight is on or a danger card is up, and
//               a group under way thins out within CruiseOutSeconds when one comes; never in Space.
//   Rush        down low in the gravity run a lighter, faster group comes now and then: its low banks under the ground
//               cannons, at most a faint wisp at the ship's height; none in the pull, none after the wind-down.
//   Readable    nothing at the ship's height is drawn more opaque than ShipPlaneAlphaCap; no air bank sorts at or over the
//               weather (-8), so every hazard, enemy, shot, shell, pickup and HUD sprite stays over it.
//   Shadows     with the world's cloud shadows on: the two layers together stay within AirCoverCap (bar the fade's moment), and
//               a bank is never drawn on the ship while a cloud shadow is on it too.
//   Cost        a frame of the linger and of the cruise allocates nothing.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod AltitudeAirCloudsTest.Run
public static class AltitudeAirCloudsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[AIR] PASS  " : "[AIR] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 30f;
    static readonly string[] Planets = { "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };

    static float clock, secondsLeft;
    static bool live, forceClimb, blocked, bossNear, bossRunning, cardUp;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        var tier = CloudShadowLayer.DeviceTier;
        try
        {
            AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, blocked = blocked, forceClimb = forceClimb, bossNear = bossNear, bossRunning = bossRunning };
            AltitudeChange.BannerOverride = s => { };
            AltitudeChange.CardUpOverride = () => cardUp;
            AltitudeSpeed.Enabled = false;
            Tuning();
            Linger("Frost");
            Linger("Tide");      // (a low boss world: its way out is a forced climb)
            LingerPause("Verdant");
            foreach (string w in Planets) Cruise(w);
            Rush("Ember");
            Rush("Tide");      // (a low boss world: the run ends with the boss coming out, no wind-down climb)
            Quiet("Verdant");
            SpaceHasNone();
            WithShadows("Frost");
            AllocateNothing("Ember");
        }
        finally
        {
            AltitudeSpeed.Enabled = true;
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            AltitudeChange.CardUpOverride = null;
            AltitudeShipFx.ShipOverride = null;
            CloudShadowLayer.ForceInEditMode = false;
            CloudShadowLayer.TestSeed = 0;
            CloudShadowLayer.DeviceTier = tier;
            AltitudeChange.Reset();
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            foreach (string w in Planets) BackdropVariants.For(w).Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[AIR] failures: " + fails);
        return fails;
    }

    static void Level(float at) { clock = at; secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - at); live = true; forceClimb = blocked = bossNear = bossRunning = cardUp = false; }

    static WorldBackdrop Fresh(string world, int variant = 1)
    {
        EliteSystem.Clear();
        AltitudeChange.Reset();
        live = false;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .6f;
        if (variant > 0)
        {
            var vars = BackdropVariants.For(world);
            vars.Reset();
            vars.Seed(23);
            vars.Force = variant;
        }
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        return wb;
    }

    static void StepLive(WorldBackdrop wb, float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            wb.Step(Dt);
            clock += Dt;
            secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
            each?.Invoke();
        }
    }

    // ------------------------------------------------------------------ tuning --

    static void Tuning()
    {
        Check("the linger lasts 6-10 s (" + AltitudeTuning.LingerSeconds + "), its near layer first", AltitudeTuning.LingerSeconds >= 6f && AltitudeTuning.LingerSeconds <= 10f && AltitudeTuning.LingerNearShare < 1f);
        Check("a cruise group every " + AltitudeTuning.CruiseEveryMin + "-" + AltitudeTuning.CruiseEveryMax + " s", AltitudeTuning.CruiseEveryMin >= 25f && AltitudeTuning.CruiseEveryMax <= 45f);
        Check("at the ship's height nothing is drawn over " + AltitudeTuning.ShipPlaneAlphaCap + " (wisps " + AltitudeTuning.CruiseWispAlpha + ", the near bank " + AltitudeTuning.CruiseNearAlpha + ")",
              AltitudeTuning.ShipPlaneAlphaCap <= .35f && AltitudeTuning.CruiseWispAlpha <= AltitudeTuning.ShipPlaneAlphaCap && AltitudeTuning.CruiseNearAlpha <= AltitudeTuning.ShipPlaneAlphaCap);
        Check("the air banks sort over the backdrop and under the weather (-8) and everything in play (ship-plane order " + AltitudeClouds.ShipPlaneOrder + ")",
              AltitudeClouds.ShipPlaneOrder < WeatherLayer.SortingOrder && AltitudeClouds.ShipPlaneOrder > AltitudeClouds.UnderOrder + AltitudeClouds.LayerCount - 1);
        Check("the two cloud layers' joint cap (" + AltitudeTuning.AirCoverCap + ") is over the shadows' own ceiling (" + CloudShadowLayer.CrowdOn + ") and resumes below it",
              AltitudeTuning.AirCoverCap > CloudShadowLayer.CrowdOn && AltitudeTuning.AirCoverResume < AltitudeTuning.AirCoverCap && AltitudeTuning.AirCoverCap <= .7f);
        Check("the dive still lasts 2.4 s", Mathf.Approximately(AltitudeTuning.DiveSeconds, 2.4f));
    }

    // ------------------------------------------------------------------ the linger --

    // Flies the world's pass from the warning to the end of its climb; returns the clouds (null if the pass did not run).
    static AltitudeClouds ToClimbEnd(WorldBackdrop wb, string world)
    {
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds + .1f + AltitudeTuning.DiveSeconds + .5f);
        if (AltitudeTuning.LowBoss(world)) forceClimb = true; else clock = plan.climbAt;
        for (float t = 0f; t < 6f && AltitudeChange.Phase != AltitudePhase.Done; t += Dt) StepLive(wb, Dt);
        return AltitudeChange.Phase == AltitudePhase.Done ? AltitudeChange.Clouds : null;
    }

    // The lingering bank highest on the view (the one that stays on it longest).
    static Vector3 FirstLinger(AltitudeClouds cl, out int index)
    {
        index = -1;
        var best = Vector3.zero;
        for (int i = 0; i < AltitudeClouds.BankCount; i++)
        {
            var sr = cl.BankRenderer(i);
            if (cl.AirKindOf(i) == AltitudeClouds.AirKind.Linger && sr != null && sr.enabled && (index < 0 || sr.transform.localPosition.y > best.y)) { index = i; best = sr.transform.localPosition; }
        }
        return best;
    }

    static Vector3[] Places(AltitudeClouds cl)
    {
        var p = new Vector3[AltitudeClouds.BankCount];
        for (int i = 0; i < AltitudeClouds.BankCount; i++) p[i] = cl.BankRenderer(i).transform.localPosition;
        return p;
    }

    static void Linger(string world)
    {
        var wb = Fresh(world);
        var cl = ToClimbEnd(wb, world);
        if (cl == null) { Check(world + ": the pass climbs back to cruise with its clouds", false); return; }
        int at0 = cl.LingerBanks;
        int idx;
        var p0 = FirstLinger(cl, out idx);
        var all0 = Places(cl);
        int top = int.MinValue; float alphaMax = 0f;
        System.Action watch = () => { if (cl.LingerBanks > 0) top = Mathf.Max(top, cl.TopAirOrder); for (int i = 0; i < AltitudeClouds.BankCount; i++) { var sr = cl.BankRenderer(i); if (sr != null && sr.enabled) alphaMax = Mathf.Max(alphaMax, sr.color.a); } };
        StepLive(wb, 2f, watch);
        int at2 = cl.LingerBanks;
        var srIdx = idx >= 0 ? cl.BankRenderer(idx) : null;
        bool sameBank = idx >= 0 && cl.AirKindOf(idx) == AltitudeClouds.AirKind.Linger && srIdx != null && srIdx.enabled;
        var p2 = sameBank ? srIdx.transform.localPosition : p0;
        var all2 = Places(cl);
        float sideways = 0f;
        for (int i = 0; i < AltitudeClouds.BankCount; i++) if (cl.AirKindOf(i) == AltitudeClouds.AirKind.Linger) sideways = Mathf.Max(sideways, Mathf.Abs(all2[i].x - all0[i].x));
        StepLive(wb, 1f, watch);
        int at3 = cl.LingerBanks;
        StepLive(wb, 4f, watch);
        int at7 = cl.LingerBanks;
        StepLive(wb, 3f, watch);
        int at10 = cl.LingerBanks;
        Check(world + ": the climb's banks linger at cruise (" + at0 + " at the top, " + at2 + " at +2 s, " + at3 + " at +3 s, " + at7 + " at +7 s, " + at10 + " at +10 s): still there at +2 s, gone by +10 s",
              at0 >= 4 && at2 >= 3 && at10 == 0 && !cl.Lingering);
        // (slowly: a quarter of the view's height at most in 2 s, the near layer's pace)
        float viewH = AltitudeChange.Set != null ? 2f * AltitudeChange.Set.HalfHeight : 10f;
        Check(world + ": they drift slowly down the view (" + (p2 - p0).ToString("0.00") + " over 2 s, the view " + viewH.ToString("0.0") + " tall) and sideways (up to " + sideways.ToString("0.00") + ")",
              sameBank && p2.y < p0.y - .1f && p0.y - p2.y < .25f * viewH && sideways > .1f);
        Check(world + ": they stay below the ship (order " + top + " under the weather and play)", top < WeatherLayer.SortingOrder && top <= AltitudeClouds.UnderOrder + AltitudeClouds.LayerCount - 1);
        Check(world + ": and no cruise group comes after the pass (the boss warning is next): " + cl.Groups, cl.Groups == 0);
    }

    // A PAUSE (the world's dt 0) holds the linger as a still frame, and it carries on after.
    static void LingerPause(string world)
    {
        var wb = Fresh(world);
        var cl = ToClimbEnd(wb, world);
        if (cl == null) { Check(world + ": the pass climbs back to cruise with its clouds", false); return; }
        StepLive(wb, 1f);
        var pos = new Vector3[AltitudeClouds.BankCount];
        var spr = new Sprite[AltitudeClouds.BankCount];
        for (int i = 0; i < AltitudeClouds.BankCount; i++) { var sr = cl.BankRenderer(i); pos[i] = sr.transform.localPosition; spr[i] = sr.enabled ? sr.sprite : null; }
        int before = cl.LingerBanks;
        for (int f = 0; f < 120; f++) wb.Step(0f);
        bool held = cl.LingerBanks == before;
        for (int i = 0; i < AltitudeClouds.BankCount; i++) { var sr = cl.BankRenderer(i); held &= sr.transform.localPosition == pos[i] && (sr.enabled ? sr.sprite : null) == spr[i]; }
        StepLive(wb, 1f);
        bool moved = false;
        for (int i = 0; i < AltitudeClouds.BankCount; i++) { var sr = cl.BankRenderer(i); if (sr.enabled && spr[i] != null && sr.transform.localPosition != pos[i]) moved = true; }
        Check(world + ": PAUSE holds the lingering banks still (" + before + " banks over 4 s of pause), and they drift on after", held && before > 0 && moved);
    }

    // ------------------------------------------------------------------ the cruise banks --

    static void Cruise(string world)
    {
        var wb = Fresh(world);
        var plan = AltitudeTuning.For(world);
        float quietFrom = plan.diveAt - AltitudeTuning.WarnSeconds - AltitudeTuning.CruiseGroupSeconds, lastClock = -1f;
        Level(0f);
        int groups = 0, shown = 0, planeFrames = 0, top = int.MinValue, foreign = 0;
        var mine = wb.Current != null && wb.Current.Director != null ? wb.Current.Director.SoftClouds : default;
        float first = -1f, lastStart = -1f, gapMin = float.MaxValue, gapMax = 0f, planeAlpha = 0f, flown = 0f;
        bool clean = true;
        // 150 s of calm cruise in the level's opening (the level clock held at 10 s: the descent never comes), then the run
        // from there up to the descent's warning
        System.Action each = () =>
        {
            var cl = AltitudeChange.Clouds;
            if (cl == null) return;
            if (cl.Groups != groups)
            {
                groups = cl.Groups;
                if (first < 0f) first = flown;
                else { gapMin = Mathf.Min(gapMin, flown - lastStart); gapMax = Mathf.Max(gapMax, flown - lastStart); }
                lastStart = flown;
                lastClock = clock;
            }
            if (cl.CruiseBanks > 0) { shown++; top = Mathf.Max(top, cl.TopAirOrder); foreign += Foreign(cl, mine); }
            if (cl.ShipPlaneBanks > 0) planeFrames++;
            planeAlpha = Mathf.Max(planeAlpha, cl.ShipPlaneAlpha);
            if (cl.LingerBanks > 0 || AltitudeChange.Phase != AltitudePhase.Cruise) clean = false;
        };
        for (float t = 0f; t < 150f; t += Dt) { clock = 10f; secondsLeft = 150f; wb.Step(Dt); flown += Dt; each(); }
        int opening = groups;
        clock = quietFrom - 30f;
        StepLive(wb, plan.diveAt - AltitudeTuning.WarnSeconds - .2f - clock, () => { flown += Dt; each(); });
        // (a group's banks take up to ~20 s to cross; the wait only runs while the air is clear)
        Check(world + ": a cruise group comes within its first window (" + first.ToString("0.0") + " s; " + AltitudeTuning.CruiseFirstMin + "-" + AltitudeTuning.CruiseFirstMax + ")",
              first >= AltitudeTuning.CruiseFirstMin - .1f && first <= AltitudeTuning.CruiseFirstMax + .5f);
        Check(world + ": then one every " + (opening > 1 ? gapMin.ToString("0.0") + "-" + gapMax.ToString("0.0") : "-") + " s (" + opening + " in 150 s of cruise)",
              opening >= 3 && gapMin >= AltitudeTuning.CruiseEveryMin - .1f && gapMax <= AltitudeTuning.CruiseEveryMax + .5f);
        Check(world + ": none starts in the room before the descent's warning (the last on the level clock at " + lastClock.ToString("0.0") + ", quiet from " + quietFrom.ToString("0.0") + ")",
              lastClock < quietFrom + .05f && clean);
        Check(world + ": its banks are seen (" + shown + " frames), some at the ship's height (" + planeFrames + " frames), never more opaque there than " + AltitudeTuning.ShipPlaneAlphaCap + " (" + planeAlpha.ToString("0.00") + ")",
              shown > 60 && planeFrames > 30 && planeAlpha <= AltitudeTuning.ShipPlaneAlphaCap + 1e-4f && planeAlpha > .05f);
        Check(world + ": and every one sorts under the weather and play (top order " + top + ")", top < WeatherLayer.SortingOrder);
        Check(world + ": every one is the world's own soft painted cloud (its ceiling's banks and wisps: " + foreign + " drawn with anything else)", mine.Ok && foreign == 0);
        // the dive still runs to time and the cruise banks are out of its way
        int airInDive = 0; float dive = 0f;
        StepLive(wb, AltitudeTuning.WarnSeconds + .4f + AltitudeTuning.DiveSeconds + .3f, () =>
        {
            var cl = AltitudeChange.Clouds;
            if (AltitudeChange.Phase == AltitudePhase.Dive) { dive += Dt; if (cl != null) airInDive += cl.CruiseBanks + cl.LingerBanks; }
        });
        Check(world + ": the dive takes the pool back and still lasts " + dive.ToString("0.00") + " s (no cruise or lingering bank in it: " + airInDive + ")",
              airInDive == 0 && Mathf.Abs(dive - AltitudeTuning.DiveSeconds) < .1f && AltitudeChange.Low);
    }

    // No cruise group while the boss warning or fight is on or a danger card is up; one under way thins out when they come.
    static void Quiet(string world)
    {
        var wb = Fresh(world);
        Level(0f); bossNear = true;
        int groups = 0;
        StepLive(wb, 60f, () => { var cl = AltitudeChange.Clouds; if (cl != null) groups += cl.CruiseBanks; });
        Check(world + ": no cruise bank through 60 s of boss warning (" + groups + " bank-frames)", groups == 0);

        wb = Fresh(world);
        Level(0f); bossRunning = true;
        groups = 0;
        StepLive(wb, 60f, () => { var cl = AltitudeChange.Clouds; if (cl != null) groups += cl.CruiseBanks; });
        Check(world + ": none through 60 s of boss intro and fight (" + groups + ")", groups == 0);

        wb = Fresh(world);
        Level(0f); cardUp = true;
        groups = 0;
        StepLive(wb, 60f, () => { var cl = AltitudeChange.Clouds; if (cl != null) groups += cl.CruiseBanks; });
        Check(world + ": none through 60 s with a danger card up (" + groups + ")", groups == 0);

        // a group under way when the card comes
        wb = Fresh(world);
        Level(0f);
        AltitudeClouds c = null;
        for (float t = 0f; t < 40f; t += Dt) { StepLive(wb, Dt); c = AltitudeChange.Clouds; if (c != null && c.CruiseBanks >= 2) break; }
        bool had = c != null && c.CruiseBanks >= 2;
        cardUp = true;
        StepLive(wb, AltitudeTuning.CruiseOutSeconds + .1f);
        Check(world + ": a group under way thins out within " + AltitudeTuning.CruiseOutSeconds + " s of a danger card (" + (c != null ? c.CruiseBanks : -1) + " left)", had && c.CruiseBanks == 0);
        cardUp = false;
        int back = 0;
        StepLive(wb, 2f, () => back += c != null ? c.CruiseBanks : 0);
        Check(world + ": and it does not come back after the card (" + back + ")", back == 0);
    }

    // Air banks drawn this frame that are not the world's soft cloud (its ceiling's banks in the ceiling material, or its wisps).
    static int Foreign(AltitudeClouds cl, BackdropDirector.SoftCloudArt mine)
    {
        int n = 0;
        for (int i = 0; i < AltitudeClouds.BankCount; i++)
        {
            var sr = cl.BankRenderer(i);
            if (sr == null || !sr.enabled || cl.AirKindOf(i) == AltitudeClouds.AirKind.None) continue;
            bool bank = mine.banks != null && System.Array.IndexOf(mine.banks, sr.sprite) >= 0 && sr.sharedMaterial == mine.bankMaterial;
            bool wisp = mine.wisps != null && System.Array.IndexOf(mine.wisps, sr.sprite) >= 0;
            if (!bank && !wisp) n++;
        }
        return n;
    }

    // ------------------------------------------------------------------ the rush --

    // THE GRAVITY RUN DOWN LOW: the world's soft cloud comes by now and then, lighter and faster than at cruise -- the low banks
    // under the ground cannons, at most a faint wisp at the ship's height -- none in the pull, and none once the run is over.
    static void Rush(string world)
    {
        var wb = Fresh(world);
        var mine = wb.Current != null && wb.Current.Director != null ? wb.Current.Director.SoftClouds : default;
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        int inPull = 0;
        StepLive(wb, AltitudeTuning.WarnSeconds + .1f + AltitudeTuning.DiveSeconds + .2f, () =>
        {
            var cl = AltitudeChange.Clouds;
            if (cl != null && AltitudeChange.Phase == AltitudePhase.Dive) inPull += cl.RushBanks;
        });
        var c = AltitudeChange.Clouds;
        bool low = AltitudeChange.Low && c != null;
        int frames = 0, plane = 0, foreign = 0, overGuns = 0, cruise = 0, rushes0 = c != null ? c.Rushes : 0;
        float planeAlpha = 0f, firstAt = -1f, flown = 0f;
        // 30 s down low (well before the wind-down)
        StepLive(wb, 30f, () =>
        {
            flown += Dt;
            var cl = AltitudeChange.Clouds;
            if (cl == null) return;
            if (cl.RushBanks > 0) { frames++; if (firstAt < 0f) firstAt = flown; }
            cruise += cl.CruiseBanks + cl.LingerBanks;
            foreign += Foreign(cl, mine);
            if (cl.ShipPlaneBanks > 0) { plane++; planeAlpha = Mathf.Max(planeAlpha, cl.ShipPlaneAlpha); }
            for (int i = 0; i < AltitudeClouds.BankCount; i++)
            {
                var sr = cl.BankRenderer(i);
                if (sr != null && sr.enabled && cl.AirRush(i) && sr.sortingOrder < AltitudeClouds.ShipPlaneOrder && sr.sortingOrder >= GroundCannonTuning.Order) overGuns++;
            }
        });
        int rushes = c != null ? c.Rushes - rushes0 : 0;
        Check(world + ": down low in the run, rush groups come (" + rushes + " in 30 s, the first " + firstAt.ToString("0.0") + " s in; " + frames + " frames), none in the pull (" + inPull + ")",
              low && rushes >= 2 && rushes <= 5 && frames > 60 && firstAt >= AltitudeTuning.RushFirstMin - .3f && inPull == 0);
        Check(world + ": they are the world's own soft cloud (" + foreign + " frames of anything else), their low banks under the ground cannons (" + overGuns + " over them), at the ship's height never over " +
              AltitudeTuning.RushWispAlpha + " (" + planeAlpha.ToString("0.00") + ", " + plane + " frames), and they are not cruise groups (" + cruise + ")",
              foreign == 0 && overGuns == 0 && planeAlpha <= AltitudeTuning.RushWispAlpha + 1e-4f && cruise == 0 && c.Groups == 0);
        // the run ends: the wind-down (or the boss coming out of the ground): what is left goes, nothing new comes
        if (AltitudeTuning.LowBoss(world)) { bossNear = true; clock = WorldManager.BaselineWorldSeconds - AltitudeTuning.LowBossWarnSeconds; }
        else clock = plan.climbAt - AltitudeTuning.WindDownSeconds;
        StepLive(wb, AltitudeTuning.CruiseOutSeconds + .2f);
        int after = 0;
        StepLive(wb, 8f, () => { var cl = AltitudeChange.Clouds; if (cl != null && AltitudeChange.Phase == AltitudePhase.Low) after += cl.RushBanks; });
        Check(world + ": once the run is over no rush bank shows (" + after + " bank-frames in 8 s)", after == 0);
    }

    static void SpaceHasNone()
    {
        var wb = Fresh("Space", 0);
        Level(0f);
        bool none = true;
        for (clock = 0f; clock < WorldManager.BaselineWorldSeconds; clock += .25f) { secondsLeft = WorldManager.BaselineWorldSeconds - clock; wb.Step(.25f); none &= AltitudeChange.Clouds == null; }
        Check("Space has no clouds at the ship's height (no linger, no cruise bank)", none && AltitudeClouds.For("Space") == null);
    }

    // ------------------------------------------------------------------ with the cloud shadows --

    static void WithShadows(string world)
    {
        CloudShadowLayer.ForceInEditMode = true;
        CloudShadowLayer.TestSeed = 7;
        CloudShadowLayer.DeviceTier = CloudShadowLayer.Tier.Full;
        var wb = Fresh(world);
        var shadows = wb.Current != null ? wb.Current.CloudShadows : null;
        var ship = new GameObject("~AirShip", typeof(SpriteRenderer));
        ship.transform.position = new Vector3(0f, -3f, 0f);
        AltitudeShipFx.ShipOverride = ship;
        Level(0f);
        int both = 0, shadowFrames = 0, yieldFrames = 0, overLong = 0, run = 0, seen = 0;
        float worst = 0f;
        float end = AltitudeTuning.For(world).diveAt - AltitudeTuning.WarnSeconds - .2f;
        StepLive(wb, end, () =>
        {
            var cl = AltitudeChange.Clouds;
            if (cl == null || shadows == null) return;
            bool shadowOn = AltitudeClouds.ShadowOnShip(shadows, ship.transform.position);
            if (shadowOn) shadowFrames++;
            if (cl.CruiseBanks > 0) seen++;
            for (int i = 0; i < AltitudeClouds.BankCount; i++)
            {
                if (cl.AirKindOf(i) == AltitudeClouds.AirKind.None) continue;
                var sr = cl.BankRenderer(i);
                var b = sr.bounds;
                bool onShip = Mathf.Abs(ship.transform.position.x - sr.transform.position.x) < b.extents.x * .8f && Mathf.Abs(ship.transform.position.y - sr.transform.position.y) < b.extents.y * .8f;
                if (!onShip || !shadowOn) continue;
                yieldFrames++;
                if (sr.enabled && sr.color.a > .05f) both++;
            }
            // the ship flies under a shadow whenever one is out (from the next frame): the meeting is forced, not left to chance
            for (int i = 0; i < shadows.Count; i++)
                if (shadows.IsActive(i) && shadows.Renderer(i).color.a > .1f) { var c = shadows.Renderer(i).bounds.center; ship.transform.position = new Vector3(Mathf.Clamp(c.x, -2.2f, 2.2f), Mathf.Clamp(c.y, -4.5f, 4.5f), 0f); break; }
            float joint = cl.AirCover + cl.ShadowCover;
            worst = Mathf.Max(worst, joint);
            run = joint > AltitudeTuning.AirCoverCap + .02f ? run + 1 : 0;
            if (run * Dt > 1f / AltitudeTuning.AirYieldPerSecond + .3f) overLong++;
        });
        Check(world + ": the cloud shadows are out (" + (shadows != null ? shadows.ActiveCount : 0) + ") and the cruise banks too (" + seen + " frames)", shadows != null && seen > 30);
        Check(world + ": a bank is never drawn on the ship while a cloud shadow is on it (" + both + " frames of " + yieldFrames + " meetings; the shadow on the ship " + shadowFrames + " frames)",
              both == 0 && shadowFrames > 100);
        Check(world + ": the two layers together stay within " + AltitudeTuning.AirCoverCap + " of the view (worst " + worst.ToString("0.00") + ", over it only for the fade's moment: " + overLong + ")", overLong == 0);
        AltitudeShipFx.ShipOverride = null;
        Object.DestroyImmediate(ship);
        CloudShadowLayer.ForceInEditMode = false;
        CloudShadowLayer.TestSeed = 0;
    }

    // ------------------------------------------------------------------ cost --

    static void AllocateNothing(string world)
    {
        var wb = Fresh(world);
        var c = AltitudeClouds.For(world);
        c.Ensure();
        var air = new AltitudeClouds.AirInput { calm = true, canStart = true, hasShip = true, ship = new Vector3(0f, -3f, 0f) };
        long cruiseBytes = 0, lingerBytes = 0; int cruiseFrames = 0, lingerFrames = 0, groups0 = 0;
        // the cruise: a first group warms every path, then the next ones are measured
        var calm = new AltitudePass();
        calm.Begin(world);
        for (float t = 0f; t < WorldManager.BaselineWorldSeconds; t += Dt)
        {
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            c.Step(Dt, calm, Vector3.zero, 2.7f, 6f, air);
            long used = System.GC.GetAllocatedBytesForCurrentThread() - before;
            if (c.Groups >= 2) { cruiseBytes += used; cruiseFrames++; }
            if (t < 1f) groups0 = c.Groups;
        }
        // the linger: two passes, the second measured from the top of its climb
        for (int run = 0; run < 2; run++)
        {
            var pass = new AltitudePass();
            pass.Begin(world);
            var input = new AltitudeInput { live = true, levelClock = pass.Plan.diveAt - AltitudeTuning.WarnSeconds, secondsLeft = 100f };
            for (float t = 0f; t < AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1f; t += Dt) { pass.Step(Dt, input); input.levelClock += Dt; c.Step(Dt, pass, Vector3.zero, 2.7f, 6f); }
            input.levelClock = pass.Plan.climbAt;
            for (float t = 0f; t < AltitudeTuning.ClimbSeconds + AltitudeTuning.LingerSeconds + 1f; t += Dt)
            {
                pass.Step(Dt, input);
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                c.Step(Dt, pass, Vector3.zero, 2.7f, 6f);
                long used = System.GC.GetAllocatedBytesForCurrentThread() - before;
                if (run == 1 && pass.Phase == AltitudePhase.Done) { lingerBytes += used; lingerFrames++; }
            }
        }
        Check(world + ": a frame of the cruise banks allocates nothing (" + cruiseBytes + " bytes over " + cruiseFrames + " frames, " + c.Groups + " groups)", cruiseBytes == 0 && cruiseFrames > 300 && c.Groups >= 3 && groups0 == 0);
        Check(world + ": a frame of the linger allocates nothing (" + lingerBytes + " bytes over " + lingerFrames + " frames)", lingerBytes == 0 && lingerFrames > 150);
        c.Release();
        Object.DestroyImmediate(wb.gameObject);
    }
}
