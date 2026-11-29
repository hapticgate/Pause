using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

// ALTITUDE CHANGE (docs/altitude-change.md; AltitudeTuning / AltitudePass / AltitudeChange / AltitudeVeil): the mid-level dive
// toward the ground and the climb back.
//
//   Tuning      every planet has a plan inside the level (after the opening, done well before the boss warning), its low
//               altitude within the art-quality cap (MaxScale; a ground texel stays under ~2 phone pixels); Space has none.
//   Machine     Cruise -> Warn -> Dive -> Low -> Climb -> Done once per visit, eased monotonically, exact end scales; no dive
//               without the room before the boss; a forced climb (the boss came early) is quicker and lands at cruise.
//   Pause       a frozen world (dt 0 / timeScale 0) mid-dive holds the zoom, the scroll and the director still; it resumes cleanly.
//   Toggle      AltitudeTuning.Enabled = false: no warning, no dive, every gameplay hook at 1; switched off down low: back up.
//   Ground      for every planet world (variant 1; every variant in the full lane) through a whole live pass: every ground-plane
//               holder carries the same scale, the near air none; every ground piece is drawn at root + k x its ground place
//               and k x its size (so every keep-out, which lives in ground units, holds at every zoom); pinned pieces keep their
//               ground coordinate; the elite sites offered down low are on the drawn view; the ground still covers the view.
//   Fit         at cruise, mid-dive and low, on phones, tall phones, a tablet and folded / unfolded foldables, the ground
//               covers the whole view and the veil spans it.
//   Hooks       star dust x LowDustRate, elite gaps x 1 / LowEliteGapScale and one called-up elite per pass, no weather event
//               starting during a move; the veil sorts above the backdrop and under the play layer and is let go at the end.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod AltitudeChangeTest.Run
public static class AltitudeChangeTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[ALT] PASS  " : "[ALT] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 30f;
    const float Speed = .6f;
    static readonly string[] Planets = { "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };

    // the fake level the override reports
    static float clock, secondsLeft;
    static bool live, forceClimb, blocked;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        bool savedEnabled = AltitudeTuning.Enabled;
        try
        {
            AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, blocked = blocked, forceClimb = forceClimb };
            AltitudeChange.BannerOverride = s => { };
            Tuning();
            Machine();
            Toggle();
            Hooks();
            foreach (string w in Planets) Ground(w);
            PauseLive("Tide");
            Fit();
            Veil("Verdant");
            SpaceSkips();
        }
        finally
        {
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            AltitudeChange.Reset();
            AltitudeTuning.Enabled = savedEnabled;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            foreach (string w in Planets) BackdropVariants.For(w).Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[ALT] failures: " + fails);
        return fails;
    }

    static void Level(float at, float left = 100f) { clock = at; secondsLeft = left; live = true; forceClimb = false; blocked = false; }

    // ------------------------------------------------------------------ tuning --

    static void Tuning()
    {
        const float level = WorldManager.BaselineWorldSeconds;
        float bossWarnAt = level - BossWarningConfig.LeadSeconds;
        foreach (string w in Planets)
        {
            var p = AltitudeTuning.For(w);
            Check(w + ": has an altitude plan", p.Valid);
            float k = AltitudeTuning.LowScale(w);
            Check(w + ": low scale " + k.ToString("0.00") + " in (1, MaxScale " + AltitudeTuning.MaxScale + "]", k > 1.05f && k <= AltitudeTuning.MaxScale + 1e-4f);
            Check(w + ": low zoom " + p.lowZoom + " within the art cap (cruise " + AltitudeTuning.CruiseZoom + " x " + AltitudeTuning.MaxScale + ")",
                  p.lowZoom <= AltitudeTuning.CruiseZoom * AltitudeTuning.MaxScale + 1e-4f);
            // a ground texel on a 1080 px phone: the 896 px tile holds two columns, each drawn GroundZoom of the view's width
            float texel = 1080f * AltitudeTuning.CruiseZoom * k / 448f;
            Check(w + ": a ground texel down low is " + texel.ToString("0.00") + " phone px (< 2.0; the 'chunky' full-width view was ~2.1)", texel < 2f);
            Check(w + ": the dive comes after the opening (warning at " + (p.diveAt - AltitudeTuning.WarnSeconds) + " >= 30% of the level)",
                  p.diveAt - AltitudeTuning.WarnSeconds >= .3f * level);
            Check(w + ": the climb is over (" + (p.climbAt + AltitudeTuning.ClimbSeconds) + ") at least 15 s before the boss warning (" + bossWarnAt + ")",
                  p.climbAt + AltitudeTuning.ClimbSeconds <= bossWarnAt - 15f);
            Check(w + ": a real stretch down low (" + (p.climbAt - p.diveAt - AltitudeTuning.DiveSeconds) + " s >= 20)", p.climbAt - p.diveAt - AltitudeTuning.DiveSeconds >= 20f);
            Check(w + ": cruise is the approved .49", Mathf.Approximately(AltitudeTuning.CruiseOf(w), AltitudeTuning.CruiseZoom));
        }
        Check("Space: no altitude plan (no ground)", !AltitudeTuning.For("Space").Valid && Mathf.Approximately(AltitudeTuning.LowScale("Space"), 1f));
        Check("the climb lead keeps cruise ahead of the boss warning", AltitudeTuning.ClimbLeadSeconds > BossWarningConfig.LeadSeconds + AltitudeTuning.ClimbSeconds);
    }

    // ------------------------------------------------------------------ machine --

    class Trace { public List<AltitudePhase> phases = new List<AltitudePhase>(); public bool monotonic = true; public float dive, climb; public int warnings; }

    static Trace Fly(AltitudePass pass, float from, float to, float total = 160f)
    {
        var tr = new Trace();
        float last = pass.Scale;
        for (clock = from; clock < to; clock += Dt)
        {
            secondsLeft = Mathf.Max(0f, total - clock);
            if (pass.Step(Dt, new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, blocked = blocked, forceClimb = forceClimb })) tr.warnings++;
            if (tr.phases.Count == 0 || tr.phases[tr.phases.Count - 1] != pass.Phase) tr.phases.Add(pass.Phase);
            if (pass.Phase == AltitudePhase.Dive) { tr.dive += Dt; if (pass.Scale < last - 1e-5f) tr.monotonic = false; }
            if (pass.Phase == AltitudePhase.Climb) { tr.climb += Dt; if (pass.Scale > last + 1e-5f) tr.monotonic = false; }
            last = pass.Scale;
        }
        return tr;
    }

    static void Machine()
    {
        foreach (string w in Planets)
        {
            var pass = new AltitudePass();
            pass.Begin(w);
            Level(0f);
            var tr = Fly(pass, 0f, 160f);
            string seq = string.Join(">", tr.phases);
            Check(w + ": one pass Cruise>Warn>Dive>Low>Climb>Done (" + seq + ")", seq == "Cruise>Warn>Dive>Low>Climb>Done");
            Check(w + ": warned once (" + tr.warnings + ")", tr.warnings == 1 && pass.Warnings == 1);
            Check(w + ": the zoom eases one way in and one way out", tr.monotonic);
            Check(w + ": the dive takes DiveSeconds (" + tr.dive.ToString("0.00") + ")", Mathf.Abs(tr.dive - AltitudeTuning.DiveSeconds) < 2.5f * Dt);
            Check(w + ": the climb takes ClimbSeconds (" + tr.climb.ToString("0.00") + ")", Mathf.Abs(tr.climb - AltitudeTuning.ClimbSeconds) < 2.5f * Dt);
            Check(w + ": back at cruise exactly", pass.Scale == 1f && pass.Depth == 0f);

            // down low, exactly at the low scale
            pass.Begin(w); Level(0f);
            Fly(pass, 0f, (pass.Plan.diveAt + pass.Plan.climbAt) * .5f);
            Check(w + ": held low at exactly " + pass.LowScale, pass.Phase == AltitudePhase.Low && pass.Scale == pass.LowScale && Mathf.Approximately(pass.Depth, 1f));

            // the boss comes early mid-dive: a quick forced climb
            pass.Begin(w); Level(0f);
            Fly(pass, 0f, pass.Plan.diveAt + AltitudeTuning.DiveSeconds * .5f);
            bool midDive = pass.Phase == AltitudePhase.Dive && pass.Scale > 1f && pass.Scale < pass.LowScale;
            forceClimb = true;
            float t0 = clock;
            var forced = Fly(pass, clock, clock + 3f);
            Check(w + ": mid-dive (" + pass.Phase + ") a forced climb is quick and ends at cruise (" + forced.climb.ToString("0.00") + " s)",
                  midDive && pass.Phase == AltitudePhase.Done && pass.Scale == 1f && forced.climb <= AltitudeTuning.ForcedClimbSeconds + 2f * Dt);
            forceClimb = false;
            // the warning up and the boss comes: no dive at all
            pass.Begin(w); Level(0f);
            Fly(pass, 0f, pass.Plan.diveAt - 1f);
            forceClimb = true; Fly(pass, clock, clock + 3f); forceClimb = false;
            Check(w + ": a warning cut short by the boss never dives", pass.Phase == AltitudePhase.Done && pass.Scale == 1f);

            // a fast ship with too little level left: no dive
            pass.Begin(w); Level(0f);
            var shortLevel = Fly(pass, 0f, 160f, pass.Plan.diveAt - AltitudeTuning.WarnSeconds + AltitudeTuning.MinSecondsLeftToDive - 1f);
            Check(w + ": no dive when the boss is too close (" + string.Join(">", shortLevel.phases) + ")", shortLevel.warnings == 0 && pass.Scale == 1f);
            // the seconds to the boss run out while low: the climb starts on ClimbLeadSeconds
            pass.Begin(w); Level(0f);
            Fly(pass, 0f, pass.Plan.diveAt + AltitudeTuning.DiveSeconds + 1f, 1000f);
            var p0 = pass.Phase;
            pass.Step(Dt, new AltitudeInput { live = true, levelClock = clock, secondsLeft = AltitudeTuning.ClimbLeadSeconds - .1f });
            Check(w + ": low (" + p0 + ") -> climbs when the boss is ClimbLeadSeconds away", p0 == AltitudePhase.Low && pass.Phase == AltitudePhase.Climb && !pass.Forced);
            // arriving past the window (a dev jump): nothing this visit
            pass.Begin(w); Level(pass.Plan.climbAt + 1f);
            pass.Step(Dt, new AltitudeInput { live = true, levelClock = clock, secondsLeft = 40f });
            Check(w + ": arriving past the window skips the pass", pass.Phase == AltitudePhase.Done && pass.Warnings == 0);
            // blocked (an entry, a death): nothing starts
            pass.Begin(w); Level(0f); blocked = true;
            var bl = Fly(pass, 0f, pass.Plan.climbAt - 1f);
            blocked = false;
            Check(w + ": nothing starts while blocked", bl.warnings == 0 && pass.Phase == AltitudePhase.Cruise);

            // PAUSE mid-dive: dt 0 holds everything; the dive then carries on and lands exactly
            pass.Begin(w); Level(0f);
            Fly(pass, 0f, pass.Plan.diveAt + AltitudeTuning.DiveSeconds * .4f);
            float held = pass.Scale, heldT = pass.PhaseTime; var heldPhase = pass.Phase;
            for (int i = 0; i < 300; i++) pass.Step(0f, new AltitudeInput { live = true, levelClock = clock, secondsLeft = 90f });
            Check(w + ": a pause mid-dive holds it (" + heldPhase + " " + held.ToString("0.000") + ")",
                  heldPhase == AltitudePhase.Dive && pass.Phase == heldPhase && pass.Scale == held && pass.PhaseTime == heldT);
            var resumed = Fly(pass, clock, clock + AltitudeTuning.DiveSeconds);
            Check(w + ": ... and resumes into Low at exactly the low scale", pass.Phase == AltitudePhase.Low && pass.Scale == pass.LowScale && resumed.monotonic);
        }
        Check("ease: smootherstep, 0 -> 1, flat ends", AltitudePass.Ease(0f) == 0f && AltitudePass.Ease(1f) == 1f &&
              Mathf.Abs(AltitudePass.Ease(.5f) - .5f) < 1e-5f && AltitudePass.Ease(.02f) < .001f);
    }

    // ------------------------------------------------------------------ toggle --

    static void Toggle()
    {
        AltitudeChange.Reset();
        var wb = Fresh("Desert", 1);
        AltitudeTuning.Enabled = false;
        int banners = AltitudeChange.BannersShown;
        Level(0f);
        bool everScaled = false;
        for (clock = 0f; clock < 160f; clock += .25f) { wb.Step(.25f); everScaled |= AltitudeChange.GroundScale != 1f || wb.Current.GroundScale != 1f; }
        Check("switch off: no warning, no dive over a whole level", AltitudeChange.BannersShown == banners && !everScaled && AltitudeChange.Phase == AltitudePhase.Cruise);
        Check("switch off: every hook at 1", AltitudeChange.DustRate == 1f && AltitudeChange.EliteGapRate == 1f && !AltitudeChange.ConsumeEliteCall() && AltitudeChange.Veil == null);

        AltitudeTuning.Enabled = true;
        wb = Fresh("Desert", 1);
        var plan = AltitudeTuning.For("Desert");
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1.5f);
        bool low = AltitudeChange.Low && wb.Current.GroundScale > 1.05f;
        Check("switch on: the same level dives (" + AltitudeChange.Phase + ", scale " + wb.Current.GroundScale.ToString("0.00") + ")", low && AltitudeChange.BannersShown == banners + 1);
        AltitudeTuning.Enabled = false;
        StepLive(wb, AltitudeTuning.ForcedClimbSeconds + .5f);
        Check("switched off down low: straight back to cruise", wb.Current.GroundScale == 1f && AltitudeChange.Phase == AltitudePhase.Done);
        AltitudeTuning.Enabled = true;
    }

    // ------------------------------------------------------------------ gameplay hooks --

    static void Hooks()
    {
        var wb = Fresh("Ember", 1);
        var plan = AltitudeTuning.For("Ember");
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds + .1f + AltitudeTuning.DiveSeconds * .5f);
        Check("during the dive (" + AltitudeChange.Phase + ") the move is reported", AltitudeChange.Transitioning);
        WorldHazards.Disabled = false;
        var sit = new WorldHazards.Situation { world = 3, altitudeMove = AltitudeChange.Transitioning };
        Check("no weather event starts during a dive (" + WorldHazards.Blocked(sit, 60f, 99f) + ")", WorldHazards.Blocked(sit, 60f, 99f) == "altitude change");
        float half = AltitudeChange.DustRate;
        Check("star dust eases in with the depth (" + half.ToString("0.00") + ")", half > 1f && half < AltitudeTuning.LowDustRate);
        StepLive(wb, AltitudeTuning.DiveSeconds);
        Check("down low: star dust x" + AltitudeTuning.LowDustRate + " (" + AltitudeChange.DustRate + ", PickupRules " + PickupRules.StarDustRate() + ")",
              Mathf.Approximately(AltitudeChange.DustRate, AltitudeTuning.LowDustRate) && Mathf.Approximately(PickupRules.StarDustRate(), AltitudeTuning.LowDustRate));
        Check("down low: elite gaps run x" + (1f / AltitudeTuning.LowEliteGapScale).ToString("0.00"), Mathf.Approximately(AltitudeChange.EliteGapRate, 1f / AltitudeTuning.LowEliteGapScale));
        Check("down low: one elite called up off the ground per pass", AltitudeChange.ConsumeEliteCall() && !AltitudeChange.ConsumeEliteCall());
        var sitLow = new WorldHazards.Situation { world = 3, altitudeMove = AltitudeChange.Transitioning };
        Check("held down low the weather may come again", WorldHazards.Blocked(sitLow, 60f, 99f) != "altitude change");
        clock = plan.climbAt;
        StepLive(wb, AltitudeTuning.ClimbSeconds + .3f);
        Check("back at cruise: hooks at 1 (" + AltitudeChange.Phase + ")", AltitudeChange.DustRate == 1f && AltitudeChange.EliteGapRate == 1f && PickupRules.StarDustRate() == 1f);
    }

    // ------------------------------------------------------------------ the live ground --

    static WorldBackdrop Fresh(string world, int variant, int w = 1080, int h = 2400)
    {
        EliteSystem.Clear();
        AltitudeChange.Reset();
        live = false;   // (the new set starts its visit at cruise; each check then sets up its own level)
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = Speed;
        if (variant > 0)
        {
            var vars = BackdropVariants.For(world);
            vars.Reset();
            vars.Seed(23);
            vars.Force = variant;
        }
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = w / (float)h;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, w, h);
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        return wb;
    }

    // Steps the live backdrop (and the fake level clock) for `seconds`.
    static void StepLive(WorldBackdrop wb, float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            wb.Step(Dt);
            clock += Dt * Time.timeScale;
            secondsLeft = Mathf.Max(0f, 160f - clock);
            each?.Invoke();
        }
    }

    struct Vector3d { public double x, y; public Vector3d(double x, double y) { this.x = x; this.y = y; } }

    static bool IsGround(BackdropSet set, Transform holder)
    {
        foreach (var h in set.GroundHolders) if (h == holder) return true;
        return false;
    }

    static void Ground(string world)
    {
        var spec = BackdropCatalog.For(world);
        int sets = Mathf.Max(1, spec.variantSets);
        for (int v = 1; v <= sets; v++)
        {
            if (spec.variantSets > 0 && !BackdropVariants.For(world).Installed(v)) continue;
            if (v > 1 && !TestHarness.FullLane) break;
            var wb = Fresh(world, v);
            var set = wb.Current;
            string tag = world + " v" + v;
            if (set == null || set.Director == null) { Check(tag + " set builds", false); continue; }
            // the declared plane: tiles, pinned and ground layers in; the near air out
            bool declared = true;
            foreach (var l in spec.layers)
            {
                bool should = l.kind != BackdropCatalog.Kind.Pieces || !string.IsNullOrEmpty(l.pinTo) || l.role == BackdropCatalog.Role.Landmark;
                if (should && !spec.OnGroundPlane(l.name)) declared = false;
                if (l.role == BackdropCatalog.Role.Cloud && spec.OnGroundPlane(l.name)) declared = false;
            }
            Check(tag + ": tiles, pinned and landmark layers are on the ground plane, cloud layers are not", declared);
            Check(tag + ": every tile is a ground holder", set.Tiles.TrueForAll(t => IsGround(set, t.Holder)));

            var host = set.Tiles.Find(t => t.layer.name == "mid");
            var plan = AltitudeTuning.For(world);
            float low = AltitudeTuning.LowScale(world);
            // settle the ground pieces in at cruise first (well before the warning), then fly up to it
            Level(plan.diveAt - 30f);
            StepLive(wb, 4f);
            Check(tag + ": still at cruise after settling", AltitudeChange.Phase == AltitudePhase.Cruise && set.GroundScale == 1f);
            Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
            // a decorative landform on the same ground (CoverBoulders): drawn on the scaled ground too
            int idx = -1;
            for (int i = 0; i < WorldManager.Worlds.Length; i++) if (WorldManager.Worlds[i].displayName == world) idx = i;
            CoverBoulders.Dispose();
            CoverBoulders.TestAnyWorld = true;
            Random.InitState(7 + v);
            var boulder = idx >= 0 ? CoverBoulders.Spawn(idx, 1) : null;
            float boulderScale0 = boulder != null ? boulder.GetComponentOnBody().transform.parent.localScale.x : 0f;
            int boulderBad = 0, boulderSeen = 0;

            int frames = 0, holderBad = 0, airBad = 0, placeBad = 0, sizeBad = 0, siteBad = 0, coverBad = 0, sitesSeen = 0;
            float maxGroundDrift = 0f, peak = 1f;
            var ground = new Dictionary<BackdropPiece, Vector3d>();
            int tracked = 0;
            System.Action each = () =>
            {
                frames++;
                float k = set.GroundScale;
                peak = Mathf.Max(peak, k);
                if (!Mathf.Approximately(k, AltitudeChange.GroundScale)) holderBad++;
                Vector3 root = set.Root.position;
                foreach (var h in set.GroundHolders) if (h != null && !Mathf.Approximately(h.lossyScale.x, k)) holderBad++;
                foreach (var pool in set.Director.Pools)
                {
                    bool g = IsGround(set, pool.Holder);
                    if (!g) { if (!Mathf.Approximately(pool.Holder.lossyScale.x, 1f)) airBad++; continue; }
                    bool pinned = !string.IsNullOrEmpty(spec.Find(pool.name).pinTo) && !(set.Director is DesertDirector dd && pool == dd.Worms);
                    foreach (var p in pool.items)
                    {
                        if (!p.active) continue;
                        Vector3 lp = p.root.localPosition, wp = p.root.position;
                        // drawn at root + k x its ground place, at k x its size: every ground-unit keep-out scales with it
                        if (Mathf.Abs(wp.x - (root.x + k * lp.x)) > 1e-3f || Mathf.Abs(wp.y - (root.y + k * lp.y)) > 1e-3f) placeBad++;
                        if (Mathf.Abs(Mathf.Abs(p.root.lossyScale.x) - k * Mathf.Abs(p.root.localScale.x)) > 1e-4f * Mathf.Max(1f, k * Mathf.Abs(p.root.localScale.x))) sizeBad++;
                    }
                    // a pinned piece keeps its ground coordinate (local y + the host's travel) and its x, whatever the zoom
                    // (tracked as BackdropAnchorTest does: from its second frame alive, forgotten when it is recycled)
                    if (!pinned || host == null) continue;
                    foreach (var p in pool.items)
                    {
                        Vector3 lp = p.root.localPosition;
                        if (!p.active || p.parent != null || p.age <= 0f) { ground.Remove(p); continue; }
                        double gy = lp.y + host.travel;
                        if (!ground.TryGetValue(p, out var f0) || p.age < Dt * 1.5f) { ground[p] = new Vector3d(lp.x, gy); continue; }
                        tracked++;
                        maxGroundDrift = Mathf.Max(maxGroundDrift, (float)System.Math.Max(System.Math.Abs(gy - f0.y), System.Math.Abs(lp.x - f0.x)));
                    }
                }
                if (boulder != null && boulder.Alive)
                {
                    boulderSeen++;
                    var bt = boulder.GetComponentOnBody().transform.parent;
                    Vector2 o = CoverBoulders.AnchorOrigin;
                    if (Mathf.Abs(bt.position.x - (o.x + k * boulder.Pos.x)) > 1e-3f || Mathf.Abs(bt.position.y - (o.y + k * boulder.Pos.y)) > 1e-3f ||
                        Mathf.Abs(bt.localScale.x - k * boulderScale0) > 1e-3f) boulderBad++;
                }
                if (AltitudeChange.Low || AltitudeChange.Transitioning)
                {
                    var list = new List<LandingSite>();
                    LandingSites.Collect(list);
                    foreach (var s in list)
                    {
                        sitesSeen++;
                        Vector3 d = s.Position - root;
                        if (d.y > set.HalfHeight * LandingSites.ZoomedTop + 1e-3f || Mathf.Abs(d.x) > set.HalfWidth) siteBad++;
                    }
                }
                if (frames % 10 == 0 && host != null && !Covers(host, root, set.HalfWidth, set.HalfHeight)) coverBad++;
            };
            float window = AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 3f;
            StepLive(wb, window, each);
            Check(tag + ": dived to the low scale (" + peak.ToString("0.000") + " / " + low.ToString("0.000") + ")", Mathf.Abs(peak - low) < 1e-3f && AltitudeChange.Low);
            clock = plan.climbAt;
            StepLive(wb, AltitudeTuning.ClimbSeconds + 1f, each);
            Check(tag + ": climbed back to cruise (" + AltitudeChange.Phase + ", " + set.GroundScale + ")", set.GroundScale == 1f && AltitudeChange.Phase == AltitudePhase.Done);
            Check(tag + ": every ground holder at the one scale, every frame (" + holderBad + " misses in " + frames + ")", holderBad == 0);
            Check(tag + ": the near air never scales (" + airBad + ")", airBad == 0);
            Check(tag + ": ground pieces drawn at root + k x their place (" + placeBad + ")", placeBad == 0);
            Check(tag + ": ground pieces drawn at k x their size (" + sizeBad + ")", sizeBad == 0);
            Check(tag + ": pinned pieces keep their ground coordinate through the pass (drift " + maxGroundDrift.ToString("0.0000") + ", " + tracked + " observations)",
                  maxGroundDrift < .01f && tracked > 0);
            Check(tag + ": the decorative landform rides the scaled ground (" + boulderBad + " misses in " + boulderSeen + ")", boulder == null || boulderBad == 0);
            CoverBoulders.Dispose();
            CoverBoulders.TestAnyWorld = false;
            Check(tag + ": the sites offered down low are on the drawn view (" + siteBad + " of " + sitesSeen + ")", siteBad == 0);
            Check(tag + ": the ground covers the view through the pass (" + coverBad + ")", coverBad == 0);
            Check(tag + ": the veil is let go at the end", AltitudeChange.Veil == null);
        }
    }

    // The enabled copies of a tile cover the view (a 7 x 11 grid of points inside it).
    static bool Covers(BackdropTile tile, Vector3 centre, float hw, float hh)
    {
        for (int i = 0; i <= 6; i++)
            for (int j = 0; j <= 10; j++)
            {
                var pt = new Vector3(centre.x + hw * (i / 3f - 1f) * .995f, centre.y + hh * (j / 5f - 1f) * .995f, 0f);
                bool hit = false;
                for (int c = 0; c < tile.RendererCount && !hit; c++)
                {
                    var sr = tile.Copy(c);
                    if (!sr.enabled) continue;
                    var b = sr.bounds;
                    hit = pt.x >= b.min.x && pt.x <= b.max.x && pt.y >= b.min.y && pt.y <= b.max.y;
                }
                if (!hit) return false;
            }
        return true;
    }

    // ------------------------------------------------------------------ pause, live --

    static void PauseLive(string world)
    {
        var wb = Fresh(world, 1);
        var set = wb.Current;
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds + .1f + AltitudeTuning.DiveSeconds * .45f);
        float k = set.GroundScale, elapsed = set.Director.Elapsed;
        var mid = set.Tiles.Find(t => t.layer.name == "mid");
        double travel = mid != null ? mid.travel : 0.0;
        var phase = AltitudeChange.Phase;
        float veilA = AltitudeChange.Veil != null ? AltitudeChange.Veil.DeckAlpha : -1f;
        Time.timeScale = 0f;   // PAUSE: the finger is lifted
        StepLive(wb, 3f);
        bool still = set.GroundScale == k && set.Director.Elapsed == elapsed && (mid == null || mid.travel == travel) && AltitudeChange.Phase == phase &&
                     (AltitudeChange.Veil == null || AltitudeChange.Veil.DeckAlpha == veilA);
        Check(world + ": PAUSE mid-dive (" + phase + ", " + k.ToString("0.000") + ") is a still frame: zoom, scroll, director and veil held", phase == AltitudePhase.Dive && k > 1f && still);
        Time.timeScale = 1f;
        float last = set.GroundScale; bool smooth = true;
        StepLive(wb, AltitudeTuning.DiveSeconds, () => { if (set.GroundScale < last - 1e-5f || set.GroundScale - last > .05f) smooth = false; last = set.GroundScale; });
        Check(world + ": resumed, the dive carries on smoothly from where it was and lands low", smooth && AltitudeChange.Low && set.GroundScale == AltitudeTuning.LowScale(world));
        // pause through the climb too
        clock = plan.climbAt;
        StepLive(wb, AltitudeTuning.ClimbSeconds * .5f);
        float kc = set.GroundScale;
        Time.timeScale = 0f; StepLive(wb, 2f);
        bool heldClimb = set.GroundScale == kc;
        Time.timeScale = 1f; StepLive(wb, AltitudeTuning.ClimbSeconds);
        Check(world + ": PAUSE mid-climb holds (" + kc.ToString("0.000") + ") and resumes to cruise", heldClimb && kc > 1f && set.GroundScale == 1f);
    }

    // ------------------------------------------------------------------ fit --

    static readonly (string name, int w, int h)[] Screens =
    {
        ("16:9 phone", 1080, 1920), ("19.5:9 phone", 1080, 2340), ("20:9 phone", 1080, 2400), ("21:9 tall", 1080, 2520),
        ("4:3 tablet", 1536, 2048), ("fold, folded 23:9", 904, 2316), ("fold, unfolded ~6:5", 1812, 2176), ("square-ish fold 1:1", 1768, 1768),
    };

    static void Fit()
    {
        foreach (var s in Screens)
            foreach (string world in new[] { "Frost", "Storm" })
            {
                var wb = Fresh(world, 1, s.w, s.h);
                var set = wb.Current;
                var mid = set.Tiles.Find(t => t.layer.name == "mid");
                float low = AltitudeTuning.LowScale(world);
                bool ok = mid != null;
                foreach (float k in new[] { 1f, AltitudePass.Blend(1f, low, .5f), low })
                {
                    set.SetGroundScale(k);
                    ok &= Covers(mid, set.Root.position, set.HalfWidth, set.HalfHeight);
                }
                set.SetGroundScale(1f);
                Check(world + " on " + s.name + ": the ground covers the view at cruise, mid-dive and low", ok);
            }
    }

    // ------------------------------------------------------------------ veil --

    static void Veil(string world)
    {
        var wb = Fresh(world, 1);
        var set = wb.Current;
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        float peak = 0f, peakAt = 0f;
        StepLive(wb, AltitudeTuning.WarnSeconds + .1f + AltitudeTuning.DiveSeconds + .3f, () =>
        {
            var v = AltitudeChange.Veil;
            if (v != null && AltitudeChange.Phase == AltitudePhase.Dive && v.DeckAlpha > peak) { peak = v.DeckAlpha; peakAt = AltitudeChange.Pass.MoveProgress; }
        });
        var veil = AltitudeChange.Veil;
        Check(world + ": the dive's cloud veil peaks mid-move (" + peak.ToString("0.00") + " at " + peakAt.ToString("0.00") + ")",
              peak > AltitudeTuning.VeilDivePeak * .9f && peak <= AltitudeTuning.VeilDivePeak + 1e-3f && peakAt > .35f && peakAt < .65f);
        Check(world + ": the veil is built from the world's planetfall decks", veil != null && veil.Built && veil.DeckRenderer != null && veil.DeckRenderer.sprite != null);
        int topBackdrop = int.MinValue;
        foreach (var sr in set.Root.GetComponentsInChildren<SpriteRenderer>(true))
            if (veil == null || veil.Root == null || !sr.transform.IsChildOf(veil.Root)) topBackdrop = Mathf.Max(topBackdrop, sr.sortingOrder);
        Check(world + ": the veil sorts above every backdrop layer (" + topBackdrop + ") and under the play layer", AltitudeVeil.Order - 2 > topBackdrop && AltitudeVeil.Order < -7);
        Check(world + ": held low the decks are clear, faint speed lines stay", veil != null && veil.DeckAlpha <= .002f && Mathf.Approximately(veil.StreakAlpha, AltitudeTuning.StreakLowAlpha));
        clock = plan.climbAt;
        StepLive(wb, AltitudeTuning.ClimbSeconds + .5f);
        Check(world + ": the veil is released after the climb", AltitudeChange.Veil == null && (veil == null || veil.Root == null));
    }

    static void SpaceSkips()
    {
        var wb = Fresh("Space", 0);
        Level(0f);
        bool scaled = false;
        for (clock = 0f; clock < 160f; clock += .5f) { wb.Step(.5f); scaled |= wb.Current.GroundScale != 1f; }
        Check("Space never dives (no ground)", !scaled && AltitudeChange.Phase == AltitudePhase.Cruise && AltitudeChange.Veil == null);
    }
}
