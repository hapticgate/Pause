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
//   Clouds      the descent (playtest of #615: "make the descending animation last at least 2 seconds with clouds"): the dive
//               lasts 2.0-2.4 s; on Tide, Storm and Desert through a live pass the three cloud layers are built before the dive,
//               show under the ship, go past it, whiteout once at the punch (one whoosh, one kick), clear with wisps after, and
//               are gone low; the climb runs them back lighter and leaves them lingering at cruise; a PAUSE holds them; a frame allocates nothing; the ship cannot
//               be hit for the whole dive (DiveShield), and every world's palette is its own crisp pixel art.
//   Pull        the dive drags the ship down (playtest of #615: "gravity pulling ... enemies disappear in the clouds ...
//               shaking left and right barrel rolling"): the grab, then a sway and a camera shake building to the punch and
//               dying away (the envelope); two rolls a dive, each a random way, the second a full roll or a wobble; the board
//               sinks into the cloud as ghosts that end under the banks (no collider, nothing paid); no steering in the grab
//               and only a weak drift after; a PAUSE holds every part.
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
    static bool live, forceClimb, blocked, bossNear, bossRunning;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        bool savedEnabled = AltitudeTuning.Enabled;
        try
        {
            AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, blocked = blocked, forceClimb = forceClimb, bossNear = bossNear, bossRunning = bossRunning };
            AltitudeChange.BannerOverride = s => { };
            AltitudeSpeed.Enabled = false;   // (the geometry checks fly the ground at this suite's own speed; SlowPass turns it on)
            Tuning();
            Machine();
            Toggle();
            Hooks();
            foreach (string w in Planets) Ground(w);
            PauseLive("Verdant");
            Fit();
            Veil("Verdant");
            foreach (string w in new[] { "Tide", "Storm", "Desert" }) Clouds(w);
            CloudArt();
            CloudsAllocateNothing("Storm");
            PullShape();
            PullRolls();
            Swallow("Storm");
            PullSteering("Tide");
            PullPause("Desert");
            SpaceSkips();
            SlowPass();
        }
        finally
        {
            AltitudeSpeed.Enabled = true;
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

    static void Level(float at, float left = 100f) { clock = at; secondsLeft = left; live = true; forceClimb = false; blocked = false; bossNear = bossRunning = false; }

    // The pass's way back up, for a live check that needs the ship at cruise again: the plan's climb second -- or, on a low
    // boss world (which never climbs on its own), the way out after its boss.
    static void ClimbNow(string world, AltitudeTuning.Plan plan)
    {
        if (AltitudeTuning.LowBoss(world)) forceClimb = true; else clock = plan.climbAt;
    }

    // ------------------------------------------------------------------ tuning --

    static void Tuning()
    {
        const float level = WorldManager.BaselineWorldSeconds;
        Check("the boss warning's lead is the one the pass is timed on (" + BossWarningConfig.LeadSeconds + ")", Mathf.Approximately(AltitudeTuning.BossWarnSeconds, BossWarningConfig.LeadSeconds));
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
            Check(w + ": cruise is the approved .49", Mathf.Approximately(AltitudeTuning.CruiseOf(w), AltitudeTuning.CruiseZoom));
            // (a low-boss world's 40 s pass ends at its boss, so its warning comes later: up to .70 of the 190 s level, 2026-12-13)
            Check(w + ": the pass is the long last stretch before the boss (the warning at " + (p.diveAt - AltitudeTuning.WarnSeconds).ToString("0.0") + ": past a third of the level, the level opens at cruise)",
                  p.diveAt - AltitudeTuning.WarnSeconds >= .35f * level && p.diveAt - AltitudeTuning.WarnSeconds <= .70f * level);
            if (!AltitudeTuning.LowBoss(w))
            {
                float cruiseAt = p.climbAt + AltitudeTuning.ClimbSeconds;
                Check(w + ": the climb is over (" + cruiseAt.ToString("0.0") + ") before the boss warning (" + bossWarnAt + "), with room for the tally and no more than 3 s to spare",
                      cruiseAt <= bossWarnAt - AltitudeTuning.TallySeconds + 1e-3f && cruiseAt >= bossWarnAt - 3f);
                float hold = p.climbAt - p.diveAt - AltitudeTuning.DiveSeconds;
                Check(w + ": down low for " + hold.ToString("0.0") + " s (40 s of threat and the 2 s wind-down)", hold >= 41f && hold <= 43f);
                Check(w + ": the threat runs " + (hold - AltitudeTuning.WindDownSeconds).ToString("0.0") + " s of it (ThreatSeconds " + AltitudeTuning.ThreatSeconds + "; the wind-down is calm)",
                      Mathf.Abs(hold - AltitudeTuning.WindDownSeconds - AltitudeTuning.ThreatSeconds) < .05f && Mathf.Approximately(AltitudeTuning.ThreatSeconds, 40f));
            }
            else
            {
                // a low boss world: the same stretch of threat before the denied climb, then its 15 s warning down low
                float attemptAt = level - AltitudeTuning.LowBossAttemptLead;
                float hold = attemptAt - AltitudeTuning.WindDownSeconds - p.diveAt - AltitudeTuning.DiveSeconds;
                Check(w + " (low boss): " + hold.ToString("0.0") + " s of threat before the denied climb (40 s, like every world), then its " + AltitudeTuning.LowBossWarnSeconds + " s warning down low on top",
                      Mathf.Abs(hold - AltitudeTuning.ThreatSeconds) < .05f);
                Check(w + " (low boss): the denied climb (" + (AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds) + " s from " + attemptAt.ToString("0.0") +
                      ") is over before its " + AltitudeTuning.LowBossWarnSeconds + " s warning", attemptAt + AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds < level - AltitudeTuning.LowBossWarnSeconds);
            }
        }
        Check("the low boss worlds are Desert and Tide, nothing else", AltitudeTuning.LowBoss("Desert") && AltitudeTuning.LowBoss("Tide") &&
              !AltitudeTuning.LowBoss("Frost") && !AltitudeTuning.LowBoss("Verdant") && !AltitudeTuning.LowBoss("Ember") && !AltitudeTuning.LowBoss("Storm") && !AltitudeTuning.LowBoss("Space"));
        Check("Space: no altitude plan (no ground)", !AltitudeTuning.For("Space").Valid && Mathf.Approximately(AltitudeTuning.LowScale("Space"), 1f));
        // a planet's star dust: the level's seconds (190) at x1 and a boss fight (about 40 s) at the boss's x3; the pass adds (rate - 1) x its length
        float planetDust = WorldManager.BaselineWorldSeconds + 40f * PickupRules.BossStarDustMultiplier;
        float extra = (AltitudeTuning.LowDustRate - 1f) * AltitudeTuning.ThreatSeconds / planetDust;
        float extraLowBoss = (AltitudeTuning.LowDustRate - 1f) * (AltitudeTuning.ThreatSeconds + AltitudeTuning.LowBossWarnSeconds) / planetDust;
        Check("the star dust shower is a light one (x" + AltitudeTuning.LowDustRate + ", under the boss's x" + PickupRules.BossStarDustMultiplier + "): a 40 s pass adds +" + (extra * 100f).ToString("0.0") +
              "% of a planet's star dust (8..15%: the 190 s level of 2026-12-13 thins it from ~10%), +" + (extraLowBoss * 100f).ToString("0.0") + "% on a low boss world (under 15%)",
              AltitudeTuning.LowDustRate > 1f && AltitudeTuning.LowDustRate < PickupRules.BossStarDustMultiplier && extra >= .08f && extra <= .15f && extraLowBoss <= .15f);
        Check("the low score bonus is x1.5", Mathf.Approximately(AltitudeTuning.LowScoreMultiplier, 1.5f));
        Check("the dive lasts at least 2 s (user, playtest of #615) and no more than 2.4 (" + AltitudeTuning.DiveSeconds + " s)",
              AltitudeTuning.DiveSeconds >= 2f && AltitudeTuning.DiveSeconds <= 2.4f + 1e-4f);
        Check("the cannons are seeded as the cloud goes past the ship (" + GroundCannons.SeedAt + " of the dive, the punch at " + AltitudeClouds.PunchAt +
              ") and have faded in before the ship levels out", GroundCannons.SeedAt >= .35f && GroundCannons.SeedAt <= AltitudeClouds.PunchAt &&
              GroundCannons.SeedAt * AltitudeTuning.DiveSeconds + GroundCannons.FadeInSeconds <= AltitudeTuning.DiveSeconds);
        Check("the whoosh leads the punch and the whiteout stays see-through (" + AltitudeClouds.WhiteoutDive + ", the climb's " + AltitudeClouds.WhiteoutClimb + ")",
              AltitudeClouds.WhooshAt < AltitudeClouds.PunchAt && AltitudeClouds.WhiteoutDive <= .7f && AltitudeClouds.WhiteoutClimb < AltitudeClouds.WhiteoutDive &&
              AltitudeClouds.PunchKick <= CameraKick.MaxAmplitude);
    }

    // ------------------------------------------------------------------ machine --

    class Trace { public List<AltitudePhase> phases = new List<AltitudePhase>(); public bool monotonic = true; public float dive, climb; public int warnings; }

    static Trace Fly(AltitudePass pass, float from, float to, float total = WorldManager.BaselineWorldSeconds)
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
            if (AltitudeTuning.LowBoss(w)) { MachineLowBoss(w); continue; }
            var pass = new AltitudePass();
            pass.Begin(w);
            Level(0f);
            var tr = Fly(pass, 0f, WorldManager.BaselineWorldSeconds);
            Check(w + ": one dive, one wind-down, one climb, no stall (" + pass.Dives + " / " + pass.WindDowns + " / " + pass.Climbs + " / " + pass.Stalls + ")",
                  pass.Dives == 1 && pass.WindDowns == 1 && pass.Climbs == 1 && pass.Stalls == 0 && pass.Locks == 0 && pass.Restores == 0 && pass.PassOver);
            // the wind-down: the threats stand down WindDownSeconds before the climb, the rewards run on to cruise
            pass.Begin(w); Level(0f);
            Fly(pass, 0f, pass.Plan.climbAt - AltitudeTuning.WindDownSeconds - .5f);
            bool hot = pass.Hostile && pass.Rewarding && !pass.WindDown;
            Fly(pass, clock, pass.Plan.climbAt - .5f);
            bool calm = pass.Phase == AltitudePhase.Low && pass.WindDown && !pass.Hostile && pass.Rewarding;
            Fly(pass, clock, pass.Plan.climbAt + AltitudeTuning.ClimbSeconds * .5f);
            bool climbing = pass.Phase == AltitudePhase.Climb && !pass.Hostile && pass.Rewarding && !pass.PassOver;
            Fly(pass, clock, pass.Plan.climbAt + AltitudeTuning.ClimbSeconds + .2f);
            Check(w + ": hostile down low, calm through the wind-down, rewards on through the climb, over at cruise",
                  hot && calm && climbing && pass.Phase == AltitudePhase.Done && pass.PassOver && !pass.Rewarding && !pass.Hostile);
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
            var shortLevel = Fly(pass, 0f, WorldManager.BaselineWorldSeconds, pass.Plan.diveAt - AltitudeTuning.WarnSeconds + AltitudeTuning.MinSecondsLeftToDive - 1f);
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

    // A LOW BOSS world (the Dune-Eater, the Iron Kraken): the climb is tried, denied, the boss warning plays down low with
    // the pass still on, the boss comes out of the ground with the ship low, and the lock breaks only after it.
    static void MachineLowBoss(string w)
    {
        var pass = new AltitudePass();
        pass.Begin(w);
        var phases = new List<AltitudePhase>();
        float stallAt = -1f, lockAt = -1f, warnAt = -1f, cueAt = -1f, overAt = -1f;
        bool lowAtWarning = false, hostileInWarning = true, rewardInWarning = true, hotInBeat = true, lowAtBoss = false, scaleHeld = true, pausedHeld = true;
        float dipTop = 0f;
        for (clock = 0f; clock < WorldManager.BaselineWorldSeconds + 15f; clock += Dt)
        {
            float left = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
            bool near = left <= AltitudeTuning.LowBossWarnSeconds, running = clock >= WorldManager.BaselineWorldSeconds;
            var input = new AltitudeInput { live = true, levelClock = clock, secondsLeft = left, bossNear = near, bossRunning = running };
            // a PAUSE in the middle of the denied climb: everything holds
            if (pass.Phase == AltitudePhase.Stall && pass.PhaseTime > .3f && pass.PhaseTime < .3f + Dt * 1.5f)
            {
                float k = pass.Scale, t = pass.PhaseTime; int locks = pass.Locks;
                for (int i = 0; i < 120; i++) pass.Step(0f, input);
                pausedHeld = pass.Scale == k && pass.PhaseTime == t && pass.Locks == locks && pass.Phase == AltitudePhase.Stall;
            }
            pass.Step(Dt, input);
            if (phases.Count == 0 || phases[phases.Count - 1] != pass.Phase) phases.Add(pass.Phase);
            if (cueAt < 0f && pass.WindDowns > 0) cueAt = clock;
            if (stallAt < 0f && pass.Stalls > 0) stallAt = clock;
            if (lockAt < 0f && pass.Locks > 0) lockAt = clock;
            if (pass.Phase == AltitudePhase.Stall) { dipTop = Mathf.Max(dipTop, pass.LowScale - pass.Scale); if (!pass.Hostile) hotInBeat = false; }
            if (pass.Beat && !pass.Hostile) hotInBeat = false;
            if (near && !running)
            {
                if (warnAt < 0f) { warnAt = clock; lowAtWarning = pass.Phase == AltitudePhase.Low && pass.Locked && pass.Scale == pass.LowScale; }
                if (!pass.Hostile) hostileInWarning = false;
                if (!pass.Rewarding) rewardInWarning = false;
            }
            if (running && overAt < 0f) { overAt = clock; lowAtBoss = pass.Phase == AltitudePhase.Low && pass.Scale == pass.LowScale && pass.PassOver && !pass.Hostile && !pass.Rewarding; }
            if (running && pass.Scale != pass.LowScale) scaleHeld = false;
        }
        string seq = string.Join(">", phases);
        Check(w + " (low boss): Cruise>Warn>Dive>Low>Stall>Low, and it stays low through the boss (" + seq + ")", seq == "Cruise>Warn>Dive>Low>Stall>Low" && scaleHeld);
        Check(w + " (low boss): the order -- 'ASCENDING' " + cueAt.ToString("0.0") + ", the climb tried " + stallAt.ToString("0.0") + ", locked " + lockAt.ToString("0.0") +
              ", the warning " + warnAt.ToString("0.0") + " (ship low), the boss " + overAt.ToString("0.0") + " (ship low)",
              cueAt > 0f && cueAt < stallAt && stallAt < lockAt && lockAt < warnAt && warnAt < overAt && lowAtWarning && lowAtBoss);
        Check(w + " (low boss): the denied climb pulls up (" + dipTop.ToString("0.000") + " of scale) and drops back; one attempt, one lock",
              dipTop > .02f && pass.Stalls == 1 && pass.Locks == 1 && pass.Climbs == 0);
        Check(w + " (low boss): the cannons and the elites keep coming through the denied-climb beat (user: \"continue to get bombarded\")", hotInBeat);
        Check(w + " (low boss): a PAUSE mid-attempt holds it", pausedHeld);
        Check(w + " (low boss): the pass (threat, shower, x1.5) runs through the whole " + AltitudeTuning.LowBossWarnSeconds + " s warning and stops as the boss comes out",
              hostileInWarning && rewardInWarning && Mathf.Abs((overAt - warnAt) - AltitudeTuning.LowBossWarnSeconds) < .2f);
        // after the boss: the lock breaks
        float before = pass.Scale;
        for (float t = 0f; t < 4f; t += Dt) pass.Step(Dt, new AltitudeInput { live = true, levelClock = WorldManager.BaselineWorldSeconds, secondsLeft = 0f, forceClimb = true });
        Check(w + " (low boss): after the boss the lock breaks -- one climb, back at cruise (" + pass.Phase + ")",
              before == pass.LowScale && pass.Restores == 1 && pass.Climbs == 1 && pass.Phase == AltitudePhase.Done && pass.Scale == 1f);
        // the boss warning is short only on these two worlds, and only with the ship down for the boss
        Check(w + " (low boss): BossWarningConfig.LowBossWarn is 15 s against the usual 30", AltitudeTuning.LowBossWarnSeconds == 15f && BossWarningConfig.LeadSeconds == 30f);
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
        for (clock = 0f; clock < WorldManager.BaselineWorldSeconds; clock += .25f) { wb.Step(.25f); everScaled |= AltitudeChange.GroundScale != 1f || wb.Current.GroundScale != 1f; }
        Check("switch off: no warning, no dive over a whole level", AltitudeChange.BannersShown == banners && !everScaled && AltitudeChange.Phase == AltitudePhase.Cruise);
        Check("switch off: every hook at 1", AltitudeChange.DustRate == 1f && AltitudeChange.EliteGapRate == 1f && AltitudeChange.ScoreBonus == 1f && !AltitudeChange.SuspendsSpawning && !AltitudeChange.Hostile &&
              GroundCannons.ActiveCannons == 0 && AltitudeShipFx.Rolling == AltitudeShipFx.Roll.None && AltitudeChange.Veil == null);

        AltitudeTuning.Enabled = true;
        wb = Fresh("Desert", 1);
        var plan = AltitudeTuning.For("Desert");
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1.5f);
        bool low = AltitudeChange.Low && wb.Current.GroundScale > 1.05f;
        Check("switch on: the same level dives (" + AltitudeChange.Phase + ", scale " + wb.Current.GroundScale.ToString("0.00") + ")", low && AltitudeChange.BannersShown == banners + 1);
        AltitudeTuning.Enabled = false;
        StepLive(wb, AltitudeTuning.ForcedClimbSeconds + .5f);
        Check("switched off down low: straight back to cruise, every hook at 1, no threat", wb.Current.GroundScale == 1f && AltitudeChange.Phase == AltitudePhase.Done &&
              AltitudeChange.DustRate == 1f && AltitudeChange.ScoreBonus == 1f && !AltitudeChange.Hostile && !AltitudeChange.SuspendsSpawning);
        AltitudeTuning.Enabled = true;
    }

    // ------------------------------------------------------------------ the pass flies slow --

    // The speed is brought down to 20 over the dive, held, and brought back to exactly what it was on the climb; nothing leaks.
    static void SlowPass()
    {
        AltitudeSpeed.Enabled = true;
        try
        {
            Check("the low speed is the HUD's 20, a boss fight's 20, under the cap (" + SpeedRamp.CapHud + ")",
                  Mathf.Approximately(AltitudeTuning.LowSpeed, .20f) && Mathf.Approximately(AltitudeTuning.LowSpeed, BossConfig.FightSpeed) && AltitudeTuning.LowSpeed < SpeedRamp.Cap);
            foreach (float before in new[] { .3317f, SpeedRamp.Cap, .15f })
            {
                var wb = Fresh("Ember", 1);
                var plan = AltitudeTuning.For("Ember");
                moveBackGround.speed = before;
                AltitudeSpeed.ResetCounters();
                float want = AltitudeTuning.LowSpeed;   // (20 from ANY speed: a slower ship is brought UP to it -- "speed is at 2 vs 20?")
                bool down = before >= want;
                Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
                StepLive(wb, AltitudeTuning.WarnSeconds + .1f);
                Check("HUD " + (before * 100f).ToString("0.0") + ": untouched through the warning (" + moveBackGround.speed + ")", moveBackGround.speed == before && !AltitudeSpeed.Held);
                bool eases = true; float last = moveBackGround.speed;
                StepLive(wb, AltitudeTuning.DiveSeconds * .5f, () => { if (down ? moveBackGround.speed > last + 1e-6f : moveBackGround.speed < last - 1e-6f) eases = false; last = moveBackGround.speed; });
                float mid = moveBackGround.speed;
                StepLive(wb, AltitudeTuning.DiveSeconds * .5f + .5f);
                Check("HUD " + (before * 100f).ToString("0.0") + ": brought " + (down ? "down" : "up") + " smoothly over the dive (" + (mid * 100f).ToString("0.0") + " half-way) to " + (moveBackGround.speed * 100f).ToString("0.0") +
                      " down low, the speed it came down with stored (" + AltitudeSpeed.Stored + ")",
                      AltitudeSpeed.Held && AltitudeSpeed.Stored == before && eases && Mathf.Min(before, want) - 1e-5f <= mid && mid <= Mathf.Max(before, want) + 1e-5f &&
                      Mathf.Approximately(moveBackGround.speed, want) && Mathf.Abs(mid - before) > .01f && Mathf.Abs(mid - want) > .01f);
                // down low nothing raises it: no ramp, no blue atom boost; the level is still flown at the stored speed
                float boostTarget = SpeedRamp.BoostTarget;
                SpeedRamp.AddBoost();
                bool capped = true;
                StepLive(wb, 6f, () => { if (moveBackGround.speed > want + 1e-5f) capped = false; });
                Check("... held there: never over " + (want * 100f).ToString("0") + " in 6 s down low, a blue atom adds no boost, and the level goes on at the stored speed (" +
                      AltitudeSpeed.LevelSpeed(moveBackGround.speed) + ")",
                      capped && SpeedRamp.BoostTarget == boostTarget && AltitudeSpeed.LevelSpeed(moveBackGround.speed) == before && AltitudeSpeed.LevelNatural == before);
                // a PAUSE holds it
                Time.timeScale = 0f; float atPause = moveBackGround.speed; StepLive(wb, 1f); bool heldInPause = moveBackGround.speed == atPause && AltitudeSpeed.Held;
                Time.timeScale = 1f;
                // the climb: back to EXACTLY what it was
                Level(plan.climbAt - AltitudeTuning.WindDownSeconds - .2f);
                bool rises = true; last = moveBackGround.speed;
                StepLive(wb, AltitudeTuning.WindDownSeconds + AltitudeTuning.ClimbSeconds + 1f, () => { if (down ? moveBackGround.speed < last - 1e-6f : moveBackGround.speed > last + 1e-6f) rises = false; last = moveBackGround.speed; });
                Check("HUD " + (before * 100f).ToString("0.0") + ": a PAUSE holds it; the climb brings back exactly the stored speed (" + moveBackGround.speed + "), once, and the hold is over",
                      heldInPause && rises && moveBackGround.speed == before && !AltitudeSpeed.Held && AltitudeSpeed.Holds == 1 && AltitudeSpeed.Restores == 1 && AltitudeChange.Phase == AltitudePhase.Done);
            }
            // DESCENT RUSH LOOP replays the pass from the speed the ship came down with: nothing compounds
            {
                var wb = Fresh("Frost", 1);
                var plan = AltitudeTuning.For("Frost");
                moveBackGround.speed = .31f;
                Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
                StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 2f);
                float low = moveBackGround.speed;
                AltitudeChange.DevRestartPass();
                float restarted = moveBackGround.speed;
                Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
                StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 2f);
                Check("DESCENT RUSH LOOP: a replay starts from the stored speed (" + restarted + ") and stores the same one again (" + AltitudeSpeed.Stored + "), not the low " + low,
                      Mathf.Approximately(low, AltitudeTuning.LowSpeed) && restarted == .31f && AltitudeSpeed.Stored == .31f && Mathf.Approximately(moveBackGround.speed, AltitudeTuning.LowSpeed));
                // the visit ends mid-pass (another world, a new run): the hold is let go
                AltitudeChange.Reset();
                Check("the visit ends down low: the hold is let go (a test gets its speed back: " + moveBackGround.speed + ")", !AltitudeSpeed.Held && moveBackGround.speed == .31f);
            }
            // the wiring that keeps everything else out while it holds
            string wall = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Gameplay/moveBackGround.cs"));
            string ramp = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Gameplay/SpeedRamp.cs"));
            string world = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Worlds/WorldManager.cs"));
            string run = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Core/Scoring/RunScore.cs"));
            Check("while it holds: the ramp does not run, a blue atom adds no boost, the level is flown at the stored speed, and the max-speed x2 streak is paused as it is",
                  !wall.Contains("if (!BossEncounter.SpeedLocked && !WorldEntry.Active) speedUp();") && wall.Contains("!AltitudeSpeed.Held") &&
                  ramp.Contains("BossEncounter.SpeedLocked || AltitudeSpeed.Held") && world.Contains("AltitudeSpeed.LevelSpeed(moveBackGround.speed)") &&
                  !world.Contains("SpeedRamp.Natural") && run.Contains("if (!AltitudeSpeed.Held) ScoreMultiplier.Tick(dt, speed);"));
        }
        finally { AltitudeSpeed.Enabled = false; Time.timeScale = 1f; }
    }

    // ------------------------------------------------------------------ gameplay hooks --

    static void Hooks()
    {
        var wb = Fresh("Ember", 1);
        var plan = AltitudeTuning.For("Ember");
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        Check("before the dive: ordinary spawning, no bonus", !AltitudeChange.SuspendsSpawning && AltitudeChange.ScoreBonus == 1f && AltitudeChange.DustRate == 1f);
        StepLive(wb, AltitudeTuning.WarnSeconds + .1f + AltitudeTuning.DiveSeconds * .5f);
        Check("during the dive (" + AltitudeChange.Phase + ") the move is reported and the field is clearing (no new spawns)", AltitudeChange.Transitioning && AltitudeChange.SuspendsSpawning);
        WorldHazards.Disabled = false;
        var sit = new WorldHazards.Situation { world = 3, altitudeMove = AltitudeChange.Transitioning || AltitudeChange.SuspendsSpawning };
        Check("no weather event starts during a dive (" + WorldHazards.Blocked(sit, 60f, 99f) + ")", WorldHazards.Blocked(sit, 60f, 99f) == "altitude change");
        // (1.3.0: the gravity run's dust starts with the pull itself; the pass's own rewards -- score -- still wait for low altitude)
        Check("the score waits for low altitude, the gravity run's dust starts with the pull (dust x" + AltitudeChange.DustRate + ", score x" + AltitudeChange.ScoreBonus + ")",
              AltitudeChange.DustRate == GravityRunTuning.DustMultiplier && AltitudeChange.ScoreBonus == 1f && !AltitudeChange.Hostile);
        StepLive(wb, AltitudeTuning.DiveSeconds);
        Check("down low (the gravity run, 1.3.0): the star dust x" + GravityRunTuning.DustMultiplier + " (" + AltitudeChange.DustRate + ", PickupRules " + PickupRules.StarDustRate() + ")",
              Mathf.Approximately(AltitudeChange.DustRate, GravityRunTuning.DustMultiplier) && Mathf.Approximately(PickupRules.StarDustRate(), GravityRunTuning.DustMultiplier));
        Check("down low: score x" + AltitudeTuning.LowScoreMultiplier + ", the threat is live, ordinary spawns and the elite director's gap clock stand still",
              Mathf.Approximately(AltitudeChange.ScoreBonus, AltitudeTuning.LowScoreMultiplier) && AltitudeChange.Hostile && AltitudeChange.SuspendsSpawning && AltitudeChange.EliteGapRate == 0f);
        var sitLow = new WorldHazards.Situation { world = 3, altitudeMove = AltitudeChange.Transitioning || AltitudeChange.SuspendsSpawning };
        Check("no weather event starts anywhere in the pass", WorldHazards.Blocked(sitLow, 60f, 99f) == "altitude change");
        int banners = AltitudeChange.BannersShown;
        clock = plan.climbAt - AltitudeTuning.WindDownSeconds + .05f;
        StepLive(wb, .3f);
        Check("the wind-down: 'ASCENDING', the threat stands down, the rewards run on (" + AltitudeChange.LastBanner + ")",
              AltitudeChange.BannersShown == banners + 1 && AltitudeChange.LastBanner == AltitudeTuning.AscendBanner && !AltitudeChange.Hostile && AltitudeChange.Rewarding);
        clock = plan.climbAt;
        StepLive(wb, AltitudeTuning.ClimbSeconds * .5f);
        Check("climbing: the x1.5 still counts, the shower has stopped, the dust vacuum was asked for", Mathf.Approximately(AltitudeChange.ScoreBonus, AltitudeTuning.LowScoreMultiplier) &&
              AltitudeChange.DustRate == 1f && AltitudeChange.VacuumsAsked >= 1);
        int tallies = AltitudeChange.Tallies;
        StepLive(wb, AltitudeTuning.ClimbSeconds * .5f + .3f);
        Check("back at cruise (" + AltitudeChange.Phase + "): the bonus ends, the tally is shown (" + AltitudeChange.LastBanner + ")",
              AltitudeChange.Phase == AltitudePhase.Done && AltitudeChange.DustRate == 1f && AltitudeChange.ScoreBonus == 1f && PickupRules.StarDustRate() == 1f &&
              AltitudeChange.Tallies == tallies + 1 && AltitudeChange.LastBanner != null && AltitudeChange.LastBanner.StartsWith("LOW PASS"));
        Check("... and no ordinary wave comes in between: spawning stays held until the boss warning takes over", AltitudeChange.SuspendsSpawning);
        bossNear = true;
        StepLive(wb, .2f);
        Check("the boss warning is up: the hold is over", !AltitudeChange.SuspendsSpawning);
        bossNear = false;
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
            secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
            each?.Invoke();
        }
    }

    struct Vector3d { public double x, y; public Vector3d(double x, double y) { this.x = x; this.y = y; } }

    // is a pinned ground piece up (dealt, on its own, from its second frame: what the drift check below tracks)?
    static bool PinnedUp(BackdropSet set, BackdropCatalog.Spec spec)
    {
        foreach (var pool in set.Director.Pools)
        {
            if (string.IsNullOrEmpty(spec.Find(pool.name).pinTo) || (set.Director is DesertDirector dd && pool == dd.Worms)) continue;
            foreach (var p in pool.items) if (p.active && p.parent == null && p.age > 0f) return true;
        }
        return false;
    }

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
            // settle the ground pieces in at cruise first (well before the warning), then fly up to it; a story loop deals its pinned
            // pieces only on its open grounds (Ember v2 "Anvil": eruptions on the Breakout Flats, launch sites on its squares), so the
            // settle runs on, up to about a loop of cruise, until one is up
            for (int settle = 0; settle < 30; settle++) { Level(plan.diveAt - 30f); StepLive(wb, 4f); if (PinnedUp(set, spec)) break; }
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
                    // in the set's ground space (BackdropSet.LandformHolder, 2026-12-02): drawn at root + k x its ground place, at
                    // k x its size, as every ground piece above (its own local scale stays its cruise size; the holder carries k)
                    var bt = boulder.GetComponentOnBody().transform.parent;
                    if (bt.parent != set.LandformHolder ||
                        Mathf.Abs(bt.position.x - (root.x + k * boulder.Pos.x)) > 1e-3f || Mathf.Abs(bt.position.y - (root.y + k * boulder.Pos.y)) > 1e-3f ||
                        Mathf.Abs(bt.lossyScale.x - k * boulderScale0) > 1e-3f) boulderBad++;
                }
                // (from the first frame the ground is really drawn larger: LandingSites filters from GroundScale 1.001 up)
                if ((AltitudeChange.Low || AltitudeChange.Transitioning) && set.GroundScale > 1.001f)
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
            ClimbNow(world, plan);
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
        var cl = AltitudeChange.Clouds;
        int banks = cl != null ? cl.VisibleBanks : -1; float white = cl != null ? cl.Whiteout : -1f;
        var bank0 = cl != null ? FirstShown(cl) : null;
        Vector3 bankAt = bank0 != null ? bank0.transform.localPosition : Vector3.zero, bankScale = bank0 != null ? bank0.transform.localScale : Vector3.zero;
        Time.timeScale = 0f;   // PAUSE: the finger is lifted
        StepLive(wb, 3f);
        bool still = set.GroundScale == k && set.Director.Elapsed == elapsed && (mid == null || mid.travel == travel) && AltitudeChange.Phase == phase &&
                     (AltitudeChange.Veil == null || AltitudeChange.Veil.DeckAlpha == veilA);
        bool cloudsHeld = cl != null && banks > 0 && cl.VisibleBanks == banks && cl.Whiteout == white && bank0 != null && bank0.enabled &&
                          bank0.transform.localPosition == bankAt && bank0.transform.localScale == bankScale;
        Check(world + ": PAUSE mid-dive (" + phase + ", " + k.ToString("0.000") + ") is a still frame: zoom, scroll, director and veil held", phase == AltitudePhase.Dive && k > 1f && still);
        Check(world + ": ... and the cloud banks (" + banks + " on screen) hang where they were", cloudsHeld);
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
        Check(world + ": the painted planetfall decks stay out of the dive (" + peak.ToString("0.00") + "): its cloud is AltitudeClouds' banks", peak <= .002f);
        Check(world + ": the veil (speed lines; decks for a denied climb) is built from the world's planetfall art", veil != null && veil.Built && veil.DeckRenderer != null && veil.DeckRenderer.sprite != null);
        int topBackdrop = int.MinValue;
        foreach (var sr in set.Root.GetComponentsInChildren<SpriteRenderer>(true))
            if ((veil == null || veil.Root == null || !sr.transform.IsChildOf(veil.Root)) && sr.transform.parent.name != "AltitudeShells")   // (shells and reticles fly in the air, over the veil)
                topBackdrop = Mathf.Max(topBackdrop, sr.sortingOrder);
        Check(world + ": the veil sorts above every backdrop layer (" + topBackdrop + ") and under the play layer", AltitudeVeil.Order - 2 > topBackdrop && AltitudeVeil.Order < -7);
        Check(world + ": held low the decks are clear, faint speed lines stay", veil != null && veil.DeckAlpha <= .002f && veil.StreakAlpha >= AltitudeTuning.StreakLowAlpha - 1e-4f && veil.StreakAlpha <= GravityRunTuning.StreakAlpha + 1e-4f);   // (the gravity run holds them brighter, easing in)
        ClimbNow(world, plan);
        StepLive(wb, AltitudeTuning.ClimbSeconds + .5f);
        Check(world + ": the veil is released after the climb", AltitudeChange.Veil == null && (veil == null || veil.Root == null));
    }

    static SpriteRenderer FirstShown(AltitudeClouds cl)
    {
        for (int i = 0; i < AltitudeClouds.BankCount; i++) { var sr = cl.BankRenderer(i); if (sr != null && sr.enabled) return sr; }
        return null;
    }

    // ------------------------------------------------------------------ the descent's clouds --

    static void Clouds(string world)
    {
        var wb = Fresh(world, 1);
        var set = wb.Current;
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, .2f);
        bool warned = AltitudeChange.Phase == AltitudePhase.Warn && AltitudeChange.Clouds != null;
        StepLive(wb, AltitudeTuning.WarnSeconds - .3f);
        var cl = AltitudeChange.Clouds;
        bool builtBefore = cl != null && cl.Ready && AltitudeChange.Phase == AltitudePhase.Warn;
        float dive = 0f, whitePeak = 0f, whiteAt = 0f;
        int layers = 0, maxBanks = 0, earlyOver = 0, overSeen = 0, wispsAfter = 0, wispsBefore = 0;
        bool shieldAll = true, underFirst = true;
        StepLive(wb, .1f + AltitudeTuning.DiveSeconds + .2f, () =>
        {
            if (AltitudeChange.Phase != AltitudePhase.Dive || cl == null) return;
            float p = AltitudeChange.Pass.MoveProgress;
            dive += Dt;
            if (!AltitudeChange.DiveShield) shieldAll = false;
            layers |= cl.LayersSeen;
            maxBanks = Mathf.Max(maxBanks, cl.VisibleBanks);
            if (p < .15f) { earlyOver += cl.OverBanks; if (cl.VisibleBanks == 0) underFirst = false; }
            overSeen += cl.OverBanks;
            if (cl.Whiteout > whitePeak) { whitePeak = cl.Whiteout; whiteAt = p; }
            // (1.3.0: the warning's build-up wisps hold the dive's first CloudWispHold and thin out over CloudWispFade first)
            if (p > AltitudeClouds.PunchAt + .05f) wispsAfter += cl.VisibleWisps;
            else if (p < AltitudeClouds.PunchAt - .06f && p > GravityRunTuning.CloudWispHold + GravityRunTuning.CloudWispFade + .01f) wispsBefore += cl.VisibleWisps;
        });
        Check(world + ": the dive lasts " + dive.ToString("0.00") + " s (at least 2)", dive >= 2f - 1e-3f);
        Check(world + ": its clouds come with the warning and are ready before the dive", warned && builtBefore);
        Check(world + ": three cloud layers show over the dive (" + maxBanks + " banks at most), under the ship as it starts", layers == 7 && maxBanks >= 6 && underFirst && earlyOver == 0);
        Check(world + ": they rush up past the ship (drawn over it as they go by: " + overSeen + " bank-frames)", overSeen > 0);
        Check(world + ": one whiteout as the ship punches through (" + whitePeak.ToString("0.00") + " at " + whiteAt.ToString("0.00") + "), one whoosh, one kick",
              whitePeak > AltitudeClouds.WhiteoutDive * .9f && whitePeak <= AltitudeClouds.WhiteoutDive + 1e-3f && Mathf.Abs(whiteAt - AltitudeClouds.PunchAt) < .06f &&
              cl.Punches == 1 && cl.Whooshes == 1);
        Check(world + ": then the ground is clear and wisps stream off the edges (" + wispsAfter + " wisp-frames after the punch, " + wispsBefore + " before)", wispsAfter > 0 && wispsBefore == 0);
        Check(world + ": the ship cannot be hit for the whole dive (DiveShield), and can again down low", shieldAll && AltitudeChange.Low && !AltitudeChange.DiveShield);
        StepLive(wb, AltitudeClouds.TrailSeconds + .2f);
        Check(world + ": down low the clouds are gone: no bank, no wisp, no whiteout", AltitudeChange.Clouds != null && cl.VisibleBanks == 0 && cl.VisibleWisps == 0 && cl.Whiteout == 0f &&
              (cl.Root == null || !cl.Root.gameObject.activeSelf));
        int topBackdrop = int.MinValue;
        foreach (var sr in set.Root.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.transform.parent.name != "AltitudeShells") topBackdrop = Mathf.Max(topBackdrop, sr.sortingOrder);
        Check(world + ": banks below the ship sort over every backdrop layer (" + topBackdrop + ") and under the weather; going by they sort under every HUD sprite and floatie",
              AltitudeClouds.UnderOrder > topBackdrop && AltitudeClouds.UnderOrder + AltitudeClouds.LayerCount <= -8 && AltitudeClouds.OverOrder + 3 < FloatieFx.SortOrder);
        Check("collisionDetection reads the dive's shield", TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs")).Contains("AltitudeChange.DiveShield"));
        // the climb: the same banks backwards, lighter, and let go at cruise
        ClimbNow(world, plan);
        float climbWhite = 0f; int climbBanks = 0;
        StepLive(wb, AltitudeTuning.ClimbSeconds + .5f, () =>
        {
            var c = AltitudeChange.Clouds;
            if (c == null || AltitudeChange.Phase != AltitudePhase.Climb) return;
            climbBanks = Mathf.Max(climbBanks, c.VisibleBanks);
            climbWhite = Mathf.Max(climbWhite, c.Whiteout);
        });
        Check(world + ": the climb gets the cloud pass too, lighter (" + climbBanks + " banks, whiteout " + climbWhite.ToString("0.00") + ")",
              climbBanks >= 4 && climbWhite > .1f && climbWhite <= AltitudeClouds.WhiteoutClimb + 1e-3f);
        // (user, 2026-12-01: "have the clouds stay and drift away slowly vs just disappear": AltitudeAirCloudsTest has the rest)
        bool lingers = AltitudeChange.Clouds == cl && cl.Lingering && cl.LingerBanks > 0 && AltitudeChange.Phase == AltitudePhase.Done;
        StepLive(wb, AltitudeTuning.LingerSeconds + .5f);
        Check(world + ": at cruise the banks linger below the ship, then thin out and are gone (" + cl.LingerBanks + " left)",
              lingers && cl.LingerBanks == 0 && !cl.Lingering);
    }

    // ONE HAND (user, 1.3.0: "i like these clouds ... i dont like these clouds"): every world's altitude cloud is its OWN soft
    // painted cloud -- the ceiling's banks and its wisps, drawn with the world's ceiling material and tint, borrowed from the live
    // backdrop (never a texture made for it) -- and the only crisp pixels left are the dive's small streaks and the whiteout's
    // texel. The dive draws those banks (soft: partial alpha, the backdrop's weather art) and never a script-drawn blob.
    static void CloudArt()
    {
        var seen = new HashSet<Texture>();
        foreach (string w in Planets)
        {
            var wb = Fresh(w, 1);
            var d = wb.Current != null ? wb.Current.Director : null;
            var c = AltitudeClouds.For(w);
            if (c == null || d == null) { Check(w + ": has altitude clouds and a backdrop", false); continue; }
            c.Ensure();
            var mine = d.SoftClouds;
            var art = c.SoftArt;
            bool own = art.Ok && mine.Ok && art.banks == mine.banks && art.bankMaterial == mine.bankMaterial && art.bankTint == mine.bankTint && art.wisps == mine.wisps;
            var tex = art.Ok && art.banks[0] != null ? art.banks[0].texture : null;
            bool weather = tex != null && tex.name.Contains("weather") && tex.filterMode != FilterMode.Point;
            bool distinct = tex != null && seen.Add(tex);
            var crisp = c.Atlas;
            bool small = crisp != null && crisp.width * crisp.height <= AltitudeClouds.AtlasW * AltitudeClouds.AtlasH;
            Check(w + ": its altitude cloud is the world's own soft painted cloud -- the ceiling's banks (" + (tex != null ? tex.name : "none") + ", " + (art.banks != null ? art.banks.Length : 0) +
                  "), its material and tint, its own wisps -- its own texture (no other world's), and the only crisp art is the " + (crisp != null ? crisp.width + " x " + crisp.height : "?") + " streak atlas",
                  own && weather && distinct && small && art.bankMaterial != null);
            // the dive: the banks drawn are those sprites, in the ceiling's material
            var pass = new AltitudePass();
            pass.Begin(w);
            var input = new AltitudeInput { live = true, levelClock = pass.Plan.diveAt - AltitudeTuning.WarnSeconds, secondsLeft = 100f };
            int drawn = 0, foreign = 0;
            for (float t = 0f; t < AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds; t += Dt)
            {
                pass.Step(Dt, input);
                input.levelClock += Dt;
                c.Step(Dt, pass, Vector3.zero, 2.7f, 6f);
                for (int i = 0; i < AltitudeClouds.BankCount; i++)
                {
                    var sr = c.BankRenderer(i);
                    if (sr == null || !sr.enabled) continue;
                    drawn++;
                    if (System.Array.IndexOf(mine.banks, sr.sprite) < 0 || sr.sharedMaterial != mine.bankMaterial) foreign++;
                }
            }
            Check(w + ": the dive draws only those soft banks (" + drawn + " bank-frames, " + foreign + " of anything else)", drawn > 100 && foreign == 0);
            c.Release();
        }
        Check("Space has no altitude cloud", AltitudeClouds.For("Space") == null);
    }

    // A dive's frame moves, scales and re-sprites the pooled banks: no allocation (the second dive, after the first warmed every path).
    static void CloudsAllocateNothing(string world)
    {
        var wb = Fresh(world, 1);
        var c = AltitudeClouds.For(world);
        c.Ensure();
        long bytes = 0; int frames = 0;
        for (int run = 0; run < 2; run++)
        {
            var pass = new AltitudePass();
            pass.Begin(world);
            var input = new AltitudeInput { live = true, levelClock = pass.Plan.diveAt - AltitudeTuning.WarnSeconds, secondsLeft = 100f };
            for (float t = 0f; t < AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1.2f; t += Dt)
            {
                pass.Step(Dt, input);
                input.levelClock += Dt;
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                c.Step(Dt, pass, Vector3.zero, 2.7f, 6f);
                long used = System.GC.GetAllocatedBytesForCurrentThread() - before;
                if (run == 1) { bytes += used; frames++; }
            }
            input.levelClock = pass.Plan.climbAt;
            for (float t = 0f; t < AltitudeTuning.ClimbSeconds + .3f; t += Dt)
            {
                pass.Step(Dt, input);
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                c.Step(Dt, pass, Vector3.zero, 2.7f, 6f);
                long used = System.GC.GetAllocatedBytesForCurrentThread() - before;
                if (run == 1) { bytes += used; frames++; }
            }
        }
        Check(world + ": the clouds allocate nothing a frame (" + bytes + " bytes over " + frames + " frames of a dive and a climb)", bytes == 0 && frames > 60);
        c.Release();
        Object.DestroyImmediate(wb.gameObject);
    }

    // ------------------------------------------------------------------ the pull --

    static GameObject PullShip(out SpriteRenderer hull)
    {
        var tex = new Texture2D(16, 16);
        var sprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(.5f, .5f), 16f);
        var go = new GameObject("~PullShip");
        go.transform.position = new Vector3(.4f, -3f, 0f);
        hull = go.AddComponent<SpriteRenderer>();
        hull.sprite = sprite;
        hull.sortingOrder = 7;
        return go;
    }

    static void PullShape()
    {
        float dive = AltitudeTuning.DiveSeconds, punch = AltitudeClouds.PunchAt * dive;
        bool quietGrab = true, rises = true, falls = true;
        for (float t = 0f; t <= AltitudeShipFx.GrabSeconds; t += .01f) if (AltitudeShipFx.Envelope(t) != 0f) quietGrab = false;
        for (float t = AltitudeShipFx.GrabSeconds + .01f; t < punch; t += .01f) if (AltitudeShipFx.Envelope(t) < AltitudeShipFx.Envelope(t - .01f) - 1e-5f) rises = false;
        for (float t = punch + .01f; t <= dive; t += .01f) if (AltitudeShipFx.Envelope(t) > AltitudeShipFx.Envelope(t - .01f) + 1e-5f) falls = false;
        Check("the shake's envelope: nothing in the grab, building to 1 at the punch (" + punch.ToString("0.00") + " s), dying away to 0 at the bottom",
              quietGrab && rises && falls && Mathf.Abs(AltitudeShipFx.Envelope(punch) - 1f) < 1e-3f && AltitudeShipFx.Envelope(dive) == 0f && AltitudeShipFx.Envelope(punch * .5f) < .6f);
        Check("its peak shake (" + AltitudeShipFx.ShakePeak + ") stays under CameraKick's ceiling (" + CameraKick.MaxAmplitude + "): the board stays readable",
              AltitudeShipFx.ShakePeak <= CameraKick.MaxAmplitude && AltitudeShipFx.GrabKick <= CameraKick.MaxAmplitude);
        float low = 0f;
        for (float t = 0f; t < AltitudeShipFx.GrabSeconds; t += .005f) low = Mathf.Min(low, AltitudeShipFx.GrabY(t));
        Check("the grab yanks the hull down " + (-low).ToString("0.00") + " and gives it back by " + (AltitudeShipFx.GrabSeconds + .5f) + " s",
              Mathf.Abs(low + AltitudeShipFx.GrabDrop) < .01f && AltitudeShipFx.GrabY(AltitudeShipFx.GrabSeconds + .55f) == 0f);
        Check("the beats fit the 2.4 s dive: the grab, the first roll to the punch, the second roll done before the bottom",
              Mathf.Approximately(AltitudeTuning.DiveSeconds, 2.4f) && AltitudeShipFx.GrabSeconds + AltitudeTuning.RollSeconds <= AltitudeShipFx.SecondRollAt &&
              AltitudeShipFx.SecondRollAt + Mathf.Max(AltitudeTuning.RollSeconds, AltitudeShipFx.WobbleSeconds) < dive);
        // live: the sway swings both ways, the shake follows the envelope and peaks on the punch
        var wb = Fresh("Frost", 1);
        SpriteRenderer hull;
        AltitudeShipFx.ShipOverride = PullShip(out hull);
        var plan = AltitudeTuning.For("Frost");
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        int flips = 0; float lastX = 0f, peak = 0f, peakAt = 0f; bool follows = true, drawn = true, grabbed = false;
        StepLive(wb, AltitudeTuning.WarnSeconds + .2f + dive, () =>
        {
            if (AltitudeChange.Phase != AltitudePhase.Dive) return;
            float t = AltitudeChange.Pass.PhaseTime;
            if (AltitudeShipFx.Grabbing && t < AltitudeShipFx.GrabSeconds && AltitudeShipFx.PullOffset.y < -.1f) grabbed = true;
            float x = AltitudeShipFx.PullOffset.x;
            if (x * lastX < 0f) flips++;
            if (x != 0f) lastX = x;
            if (Mathf.Abs(AltitudeShipFx.Shake - AltitudeShipFx.ShakePeak * AltitudeShipFx.Envelope(t)) > 1e-5f) follows = false;
            if (AltitudeShipFx.Shake > peak) { peak = AltitudeShipFx.Shake; peakAt = t; }
            if (t > .05f && t < dive - .05f && (AltitudeShipFx.StandIn == null || !AltitudeShipFx.StandIn.enabled || hull.enabled)) drawn = false;
        });
        Check("live: the grab yanks the hull down first, then it sways left and right (" + flips + " swings) and the shake follows the envelope, peaking at " +
              peakAt.ToString("0.00") + " s (the punch " + punch.ToString("0.00") + ")",
              grabbed && flips >= 6 && follows && Mathf.Abs(peakAt - punch) < 2.5f * Dt && peak > AltitudeShipFx.ShakePeak * .95f);
        Check("live: all of it drawn (the stand-in through the dive); down low the hull is back, nothing offset, no shake",
              drawn && hull.enabled && AltitudeShipFx.StandIn == null && AltitudeShipFx.PullOffset == Vector2.zero && AltitudeShipFx.Shake == 0f);
        AltitudeShipFx.ShipOverride = null;
    }

    static void PullRolls()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AltitudeChange.Reset();
        SpriteRenderer hull;
        var ship = PullShip(out hull);
        AltitudeShipFx.ShipOverride = ship;
        int firstL = 0, firstR = 0, secondL = 0, secondR = 0, full = 0, wobble = 0, same = 0, dives = 0;
        bool twoEach = true, grabFirst = true, safe = true, rootStill = true;
        Vector3 pos = ship.transform.position;
        for (int seed = 1; seed <= 40; seed++)
        {
            AltitudeShipFx.SeedRolls(seed);
            var pass = new AltitudePass();
            pass.Begin("Frost");
            var input = new AltitudeInput { live = true, levelClock = pass.Plan.diveAt - AltitudeTuning.WarnSeconds, secondsLeft = 100f };
            int rollsBefore = AltitudeShipFx.Rolls;
            for (float t = 0f; t < AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + .3f; t += Dt)
            {
                pass.Step(Dt, input);
                input.levelClock += Dt;
                AltitudeShipFx.Step(pass, null, Dt);
                if (pass.Phase != AltitudePhase.Dive) continue;
                if (pass.PhaseTime < AltitudeShipFx.GrabSeconds - Dt && AltitudeShipFx.Rolling != AltitudeShipFx.Roll.None) grabFirst = false;
                if (AltitudeShipFx.Rolling != AltitudeShipFx.Roll.None && !AltitudeShipFx.RollShield) safe = false;
                if (ship.transform.position != pos) rootStill = false;
            }
            dives++;
            if (AltitudeShipFx.DiveRolls != 2 || AltitudeShipFx.Rolls - rollsBefore != 2) twoEach = false;
            if (AltitudeShipFx.FirstRollDirection > 0) firstL++; else firstR++;
            if (AltitudeShipFx.SecondRollDirection > 0) secondL++; else secondR++;
            if (AltitudeShipFx.SecondRollKind == AltitudeShipFx.Roll.Full) full++; else if (AltitudeShipFx.SecondRollKind == AltitudeShipFx.Roll.Wobble) wobble++;
            if (AltitudeShipFx.FirstRollDirection == AltitudeShipFx.SecondRollDirection) same++;
        }
        Check("every dive rolls twice after its grab (" + dives + " dives), safe while it rolls, the ship's root untouched", twoEach && grabFirst && safe && rootStill);
        Check("each roll goes its own random way: first " + firstL + " left / " + firstR + " right, second " + secondL + " / " + secondR + ", the same way " + same + " of " + dives,
              firstL >= 8 && firstR >= 8 && secondL >= 8 && secondR >= 8 && same > 5 && same < dives - 5);
        Check("the second is a full roll (" + full + ") or a half-roll wobble that falls back (" + wobble + ")",
              full >= 8 && wobble >= 8 && AltitudeShipFx.Degrees(AltitudeShipFx.Roll.Wobble, .5f) > 100f && AltitudeShipFx.Degrees(AltitudeShipFx.Roll.Wobble, 1f) < 1f);
        AltitudeShipFx.SeedRolls(System.Environment.TickCount);
        AltitudeShipFx.ShipOverride = null;
        AltitudeShipFx.Reset();
        Object.DestroyImmediate(ship);
    }

    // A hazard on the board (tagged as the game tags them, its ClearTarget registered as OnEnable would in play).
    static GameObject Hazard(Vector2 at, Sprite sprite)
    {
        var go = new GameObject("~Hazard");
        go.tag = "Enimey";
        go.transform.position = at;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingOrder = 5;
        r.color = new Color(1f, .2f, .2f, 1f);
        go.AddComponent<BoxCollider2D>();
        var ct = go.AddComponent<ClearTarget>();
        if (!ClearTarget.Live.Contains(ct)) ClearTarget.Live.Add(ct);
        return go;
    }

    static void Swallow(string world)
    {
        var wb = Fresh(world, 1);
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds - .2f);
        var cam = Camera.main;
        Vector2 c = cam.transform.position;
        var tex = new Texture2D(8, 8);
        var sprite = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(.5f, .5f), 16f);
        var on = new List<GameObject> { Hazard(c + new Vector2(-1.2f, 2f), sprite), Hazard(c + new Vector2(1.1f, .4f), sprite), Hazard(c + new Vector2(0f, 3.4f), sprite) };
        var off = Hazard(c + new Vector2(0f, cam.orthographicSize + 3f), sprite);
        bool warmed = AltitudeSwallow.Warmed;
        AltitudeSwallow.ResetCounters();
        long score = RunScore.Total;
        StepLive(wb, .45f);
        bool gone = AltitudeChange.Phase == AltitudePhase.Dive && off == null;
        foreach (var go in on) if (go != null) gone = false;
        Check(world + ": the dive takes the board (" + AltitudeSwallow.Swallowed + " hazards, the one above the view too) on its first frame; " + AltitudeSwallow.GhostsShown +
              " ghosts of what was on screen sink instead, the renderers warmed during the warning", gone && warmed && AltitudeSwallow.Swallowed >= 4 && AltitudeSwallow.GhostsShown == 3);
        AltitudeSwallow.Step(.001f);   // (every path warmed once)
        long bytes0 = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++) AltitudeSwallow.Step(.001f);
        long sinkBytes = System.GC.GetAllocatedBytesForCurrentThread() - bytes0;
        Check(world + ": a frame of the sink allocates nothing (" + sinkBytes + " bytes over 20 frames)", sinkBytes == 0 && AltitudeSwallow.GhostsOn == 3);
        var g = AltitudeSwallow.GhostRenderer(0);
        float s0 = g != null ? g.transform.lossyScale.x : 0f, y0 = g != null ? g.transform.position.y : 0f;
        var tones = new HashSet<Color>();
        bool shrinks = true, sinks = true, covered = false, coverBeforeEnd = false, noCollider = true;
        float lastS = s0, lastY = y0, lastU = 0f;
        StepLive(wb, AltitudeSwallow.SinkSeconds + .2f, () =>
        {
            if (g == null || !g.enabled) return;
            if (g.transform.lossyScale.x > lastS + 1e-5f) shrinks = false;
            if (g.transform.position.y > lastY + 1e-4f) sinks = false;
            lastS = g.transform.lossyScale.x; lastY = g.transform.position.y;
            tones.Add(g.color);
            if (g.sortingOrder < AltitudeClouds.UnderOrder) { covered = true; if (AltitudeSwallow.Progress < .9f) coverBeforeEnd = true; }
            if (g.GetComponent<Collider2D>() != null) noCollider = false;
            lastU = AltitudeSwallow.Progress;
        });
        Check(world + ": a ghost shrinks away from the camera (" + s0.ToString("0.00") + " -> " + lastS.ToString("0.00") + "), drifts down and steps through " + tones.Count + " cloud tones",
              g != null && shrinks && sinks && lastS < s0 * .6f && lastY < y0 && tones.Count >= AltitudeSwallow.SinkSteps - 1);
        Check(world + ": it drops under the cloud banks well before it is gone (the near bank covers it), and has no collider", covered && coverBeforeEnd && noCollider);
        Check(world + ": the sink is over in " + AltitudeSwallow.SinkSeconds + " s: no ghost left, nothing paid (score " + score + " -> " + RunScore.Total + ")",
              !AltitudeSwallow.Sinking && AltitudeSwallow.GhostsOn == 0 && RunScore.Total == score);
        Check("the swallow pops the hostile shots and clears the area hazards with the board (the planetfall's clear, without its blasts)",
              TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Worlds/Altitude/AltitudeSwallow.cs")).Contains("ShotPop(") &&
              TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Worlds/Altitude/AltitudeSwallow.cs")).Contains("AttackPools.ClearAll()") &&
              !TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Worlds/Altitude/AltitudeSwallow.cs")).Contains("TargetExplosion"));
    }

    static void PullSteering(string world)
    {
        var wb = Fresh(world, 1);
        var plan = AltitudeTuning.For(world);
        Vector3 from = new Vector3(0f, -3f, 0f), finger = new Vector3(2f, 1f, 0f);
        bool freeBefore = AltitudeChange.PullStep(from, finger, Dt) == finger;
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds + .1f + Dt);
        bool grab = AltitudeChange.PullsShip && AltitudeChange.Pass.PhaseTime < AltitudeShipFx.GrabSeconds;
        bool held = AltitudeChange.PullStep(from, finger, Dt) == from;
        StepLive(wb, AltitudeShipFx.GrabSeconds);
        Vector3 step = AltitudeChange.PullStep(from, finger, Dt);
        float moved = Vector3.Distance(step, from);
        bool weak = AltitudeChange.PullsShip && moved > 0f && moved <= AltitudeChange.PullSteerSpeed * Dt + 1e-5f;
        StepLive(wb, AltitudeTuning.DiveSeconds);
        bool freeAfter = !AltitudeChange.PullsShip && AltitudeChange.PullStep(from, finger, Dt) == finger;
        Check(world + ": no steering in the grab, then only a weak drift (" + (moved / Dt).ToString("0.0") + " u/s, the ship flies 7) through the pull; free before and after it",
              freeBefore && grab && held && weak && freeAfter && AltitudeChange.PullSteerSpeed < 2f);
        string mp = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/movePlayer.cs"));
        int pull = mp.IndexOf("AltitudeChange.PullStep(", System.StringComparison.Ordinal), blink = mp.IndexOf("CanTeleport()", System.StringComparison.Ordinal);
        Check("movePlayer steers by the pull before any glide, blink or follow (and returns: no pause-jump in the dive)",
              pull > 0 && blink > pull && mp.IndexOf("moveLeft_Right(fingerPos)", System.StringComparison.Ordinal) > pull && mp.Contains("if (AltitudeChange.PullsShip && TouchInput.IsPressed)"));
    }

    static void PullPause(string world)
    {
        var wb = Fresh(world, 1);
        SpriteRenderer hull;
        AltitudeShipFx.ShipOverride = PullShip(out hull);
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds - .2f);
        var tex = new Texture2D(8, 8);
        var sprite = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(.5f, .5f), 16f);
        Hazard((Vector2)Camera.main.transform.position + new Vector2(.8f, 1.5f), sprite);
        StepLive(wb, .3f + .55f);   // past the grab, in the first roll, the ghost sinking, the shake building
        var g = AltitudeSwallow.GhostRenderer(0);
        float t = AltitudeChange.Pass.PhaseTime, deg = AltitudeShipFx.RollDegrees, shake = AltitudeShipFx.Shake, sink = AltitudeSwallow.Progress, pull = AltitudeSfx.PullLevel;
        Vector2 off = AltitudeShipFx.PullOffset;
        Vector3 gp = g != null ? g.transform.position : Vector3.zero, sp = AltitudeShipFx.StandIn != null ? AltitudeShipFx.StandIn.transform.localPosition : Vector3.zero;
        Color gc = g != null ? g.color : Color.clear;
        bool mid = AltitudeChange.Phase == AltitudePhase.Dive && AltitudeShipFx.Rolling != AltitudeShipFx.Roll.None && shake > 0f && AltitudeSwallow.Sinking && pull > 0f;
        Time.timeScale = 0f;
        bool held = true;
        StepLive(wb, 2f, () =>
        {
            if (AltitudeChange.Pass.PhaseTime != t || AltitudeShipFx.RollDegrees != deg || AltitudeShipFx.Shake != shake || AltitudeShipFx.PullOffset != off ||
                AltitudeSwallow.Progress != sink || AltitudeSfx.PullLevel != pull || !AltitudeChange.DiveShield) held = false;
            if (g != null && (g.transform.position != gp || g.color != gc)) held = false;
            if (AltitudeShipFx.StandIn == null || AltitudeShipFx.StandIn.transform.localPosition != sp) held = false;
        });
        Time.timeScale = 1f;
        Check(world + ": PAUSE mid-pull (" + t.ToString("0.00") + " s in) holds all of it: the roll (" + deg.ToString("0") + " deg), the sway, the shake (" + shake.ToString("0.000") +
              "), the sinking ghosts, the rumble and the shield", mid && held);
        StepLive(wb, AltitudeTuning.DiveSeconds);
        Check(world + ": resumed, the pull runs out and lets go at the bottom", AltitudeChange.Low && AltitudeShipFx.Shake == 0f && AltitudeShipFx.PullOffset == Vector2.zero && !AltitudeSwallow.Sinking && AltitudeSfx.PullLevel == 0f);
        AltitudeShipFx.ShipOverride = null;
    }

    static void SpaceSkips()
    {
        var wb = Fresh("Space", 0);
        Level(0f);
        bool scaled = false;
        for (clock = 0f; clock < WorldManager.BaselineWorldSeconds; clock += .5f) { wb.Step(.5f); scaled |= wb.Current.GroundScale != 1f; }
        Check("Space never dives (no ground)", !scaled && AltitudeChange.Phase == AltitudePhase.Cruise && AltitudeChange.Veil == null);
    }
}
