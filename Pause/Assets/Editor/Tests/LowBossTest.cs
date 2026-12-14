using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE LOW BOSSES (docs/altitude-change.md): the Dune-Eater (Desert) and the Iron Kraken (Tide) come out of the ground, so on
// those two worlds the ship never climbs out of its low pass before the boss.
//
//   Sequence    live, on the real backdrop: "DESCENDING", the low pass, "ASCENDING", the climb tried (a stalled roll), DENIED
//               (the lock line, the jolt), the boss warning with the ship still low and the pass still on (cannons charge
//               through it, the rewards run), the boss out of the ground with the ship low (the threats stand down, no new
//               charge), and after the boss "ALTITUDE RESTORED": a roll and the climb. Every other world climbs before its boss.
//   Warning     15 s on these two worlds with the ship down for the boss, 30 s everywhere else and with the feature off.
//   Emergence   for EVERY Desert and Tide variant, over seeded stretches of the loop: the patch the boss comes out of is open
//               sand / open water under its whole footprint and rim (the variant's own mask), on no painted keep-out, on no
//               prop, free on the planner -- and then claimed. A patch in view, else one just above it; never none.
//               The emergence flipbooks (Bosses/<Key>_emerge) are installed, 10 frames of the body's own cell.
//   Play layer  the fight is the same fight down low: the camera, the rails, the lane, the ship's reach, the pause-check wall
//               and the pattern stage do not depend on the ground's zoom, on 1080x1920, 1080x2520 and 2400x1080.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod LowBossTest.Run
public static class LowBossTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[LOWBOSS] PASS  " : "[LOWBOSS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 30f;
    static readonly (int w, int h)[] Screens = { (1080, 1920), (1080, 2520), (2400, 1080) };
    static readonly string[] LowWorlds = { "Desert", "Tide" };

    static float clock, secondsLeft;
    static bool live, forceClimb, bossNear, bossRunning, autoBoss;
    static readonly List<string> banners = new List<string>();

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        bool savedEnabled = AltitudeTuning.Enabled;
        try
        {
            AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, forceClimb = forceClimb, bossNear = bossNear, bossRunning = bossRunning };
            AltitudeChange.BannerOverride = s => banners.Add(s);
            GroundCannons.AllowOverride = () => true;
            AltitudeSpeed.Enabled = false;   // (the geometry checks fly the ground at their own speeds; SlowBoss turns it on)
            foreach (string w in LowWorlds) Sequence(w);
            OthersClimb("Frost");
            Warning();
            foreach (string w in LowWorlds) Emergence(w);
            Art();
            PlayLayer();
            DeniedShape();
            foreach (string w in LowWorlds) SlowBoss(w);
        }
        finally
        {
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            GroundCannons.AllowOverride = null;
            AltitudeSpeed.Enabled = true;
            AltitudeShipFx.ShipOverride = null;
            EliteSystem.PlayerOverride = null;
            AltitudeChange.Reset();
            EliteSystem.Clear();
            AltitudeTuning.Enabled = savedEnabled;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            foreach (string w in new[] { "Frost", "Desert", "Tide" }) BackdropVariants.For(w).Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[LOWBOSS] failures: " + fails);
        return fails;
    }

    static WorldBackdrop Fresh(string world, int variant, int w = 1080, int h = 2400, float speed = .6f)
    {
        EliteSystem.Clear();
        AltitudeChange.Reset();
        live = false; autoBoss = false;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = speed;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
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
        var pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -3.2f, 0f);
        EliteSystem.PlayerOverride = pilot;
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        return wb;
    }

    static void Level(float at) { clock = at; secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - at); live = true; forceClimb = false; bossNear = bossRunning = false; }

    // Steps the live backdrop and the fake level; with autoBoss the warning and the boss come when the level says so.
    static void StepLive(WorldBackdrop wb, float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            if (autoBoss)
            {
                // (the warning's own lead: 15 s with the ship down for a low boss, else 30 -- read from the game)
                if (!bossNear && secondsLeft <= BossWarningConfig.Lead) bossNear = true;
                if (clock >= WorldManager.BaselineWorldSeconds) { bossRunning = true; bossNear = true; }
            }
            wb.Step(Dt);
            clock += Dt * Time.timeScale;
            secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
            each?.Invoke();
        }
    }

    static GameObject FakeShip()
    {
        var tex = new Texture2D(8, 8);
        var go = new GameObject("~FakeShip");
        go.transform.position = new Vector3(0f, -3.2f, 0f);
        go.AddComponent<SpriteRenderer>().sprite = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(.5f, .5f), 8f);
        return go;
    }

    // ------------------------------------------------------------------ the low boss world flies slow to the end --

    // Desert, Tide: 20 from the dive through the denied climb, the warning and the fight; the stored speed back on the climb after the win.
    static void SlowBoss(string world)
    {
        AltitudeSpeed.Enabled = true;
        try
        {
            var wb = Fresh(world, 1);
            AltitudeShipFx.ShipOverride = FakeShip();
            const float before = .3317f;
            moveBackGround.speed = before;
            AltitudeSpeed.ResetCounters();
            var plan = AltitudeTuning.For(world);
            Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
            autoBoss = true;
            bool slowLow = true; float most = 0f; bool sawStall = false, sawWarn = false, sawBoss = false;
            System.Action each = () =>
            {
                var pass = AltitudeChange.Pass;
                if (!pass.ReachedLow) return;
                most = Mathf.Max(most, moveBackGround.speed);
                if (moveBackGround.speed > AltitudeTuning.LowSpeed + 1e-5f) slowLow = false;
                sawStall |= pass.Phase == AltitudePhase.Stall; sawWarn |= bossNear && !bossRunning; sawBoss |= bossRunning;
            };
            StepLive(wb, WorldManager.BaselineWorldSeconds - clock + 4f, each);
            Check(world + ": 20 from the dive on -- through the denied climb, its warning and into the fight (never over " + (most * 100f).ToString("0.0") + "), the stored speed kept (" + AltitudeSpeed.Stored + ")",
                  slowLow && sawStall && sawWarn && sawBoss && AltitudeSpeed.Held && AltitudeSpeed.Stored == before && AltitudeSpeed.Restores == 0);
            // the win: the lock breaks, and the climb brings back exactly what the ship came down with
            bossRunning = false; bossNear = false; autoBoss = false; forceClimb = true;
            StepLive(wb, AltitudeTuning.ForcedClimbSeconds + 1f);
            Check(world + ": after the win, on the 'ALTITUDE RESTORED' climb, the speed is exactly the stored one again (" + moveBackGround.speed + ")",
                  moveBackGround.speed == before && !AltitudeSpeed.Held && AltitudeSpeed.Restores == 1 && AltitudeChange.Phase == AltitudePhase.Done);
        }
        finally { AltitudeSpeed.Enabled = false; }
    }

    // ------------------------------------------------------------------ the denied climb's curves --

    static void DeniedShape()
    {
        Check("the rumble: " + AltitudeDenied.RumbleAt(0f) + " at the hit, less at .5 s (" + AltitudeDenied.RumbleAt(.5f).ToString("0.000") + "), nothing from " + AltitudeTuning.DeniedRumbleSeconds +
              " s; about a second long and never over the camera's ceiling",
              AltitudeDenied.RumbleAt(0f) > AltitudeDenied.RumbleAt(.5f) && AltitudeDenied.RumbleAt(.5f) > 0f && AltitudeDenied.RumbleAt(AltitudeTuning.DeniedRumbleSeconds) == 0f &&
              AltitudeTuning.DeniedRumbleSeconds >= .8f && AltitudeTuning.DeniedRumbleSeconds <= 1.3f && AltitudeTuning.DeniedShakeCap <= CameraKick.MaxAmplitude + 1e-5f);
        Check("the alarm: " + AltitudeTuning.DeniedPulses + " red pulses " + AltitudeTuning.DeniedPulseEvery + " s apart (2 or 3; the first on the hit)",
              AltitudeTuning.DeniedPulses >= 2 && AltitudeTuning.DeniedPulses <= 3 && AltitudeDenied.PulsesBy(0f) == 1 && AltitudeDenied.PulsesBy(AltitudeTuning.DeniedPulseEvery + .01f) == 2 &&
              AltitudeDenied.PulsesBy(9f) == AltitudeTuning.DeniedPulses && AltitudeDenied.PulsesBy(-1f) == 0);
        Check("the haptic pattern: the impact firm, then a rumble easing off, then nothing",
              AltitudeDenied.HapticAt(0f) == Haptics.Pulse.Firm && AltitudeDenied.HapticAt(AltitudeTuning.DeniedHapticSeconds * .5f) == Haptics.Pulse.Medium &&
              AltitudeDenied.HapticAt(AltitudeTuning.DeniedHapticSeconds * .9f) == Haptics.Pulse.Light && AltitudeDenied.HapticAt(AltitudeTuning.DeniedHapticSeconds + .1f) == null);
        Check("the music is cut for " + AltitudeTuning.DeniedDuckSeconds + " s and is back within " + (AltitudeTuning.DeniedDuckSeconds + AltitudeTuning.DeniedSlamWait) + " s: before the " +
              AltitudeTuning.LowBossWarnSeconds + " s warning's own music cue has run a tenth of its length",
              AltitudeTuning.DeniedDuckSeconds >= .3f && AltitudeTuning.DeniedDuckSeconds + AltitudeTuning.DeniedSlamWait <= 1.2f && AltitudeTuning.DeniedSeconds <= 1.5f);
        // the thrusters sputter: out more of the time the nearer the lock
        int litEarly = 0, litLate = 0;
        for (int i = 0; i < 200; i++) { if (AltitudeShipFx.StallThrust(i * .005f, .05f)) litEarly++; if (AltitudeShipFx.StallThrust(i * .005f, .95f)) litLate++; }
        Check("the thrusters sputter through the struggle: lit " + litEarly / 2 + "% of the time at its start, " + litLate / 2 + "% at the lock", litEarly > litLate && litLate > 20 && litEarly < 190);
        var top = AltitudeShipFx.StallOffset(AltitudeTuning.StallRiseSeconds / (AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds + AltitudeShipFx.StallTail) - .001f);
        Check("the hull's struggle is drawn only, and small: up " + top.y.ToString("0.00") + ", down " + AltitudeTuning.DeniedDrag + ", both under half a ship (" + GroundCannonTuning.ShipWidth * .5f + ")",
              top.y > 0f && top.y <= GroundCannonTuning.ShipWidth * .5f && AltitudeTuning.DeniedDrag <= GroundCannonTuning.ShipWidth * .5f && AltitudeShipFx.StallOffset(1f) == Vector2.zero);
    }

    // ------------------------------------------------------------------ the sequence, live --

    static void Sequence(string world)
    {
        var wb = Fresh(world, 1);
        var set = wb.Current;
        AltitudeShipFx.ShipOverride = FakeShip();
        AltitudeChange.ResetCounters(); AltitudeShipFx.ResetCounters(); GroundCannons.ResetCounters();
        AltitudeDenied.ResetCounters(); AltitudeSfx.ResetCounters();
        int ducksBefore = AltitudeFeel.Ducks;
        float liftMost = 0f, dragMost = 0f, shakeMost = 0f, shakeLast = 0f; bool shakeFalls = true, duckedAtHit = false, hitBeforeWarning = true;
        banners.Clear();
        var plan = AltitudeTuning.For(world);
        float low = AltitudeTuning.LowScale(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
        autoBoss = true;
        var rolls = new List<AltitudeShipFx.Roll>();
        var last = AltitudeShipFx.Roll.None;
        float warnAt = -1f, lockAt = -1f, bossAt = -1f, stallAt = -1f;
        bool lowAtWarn = false, lowAtBoss = false, heldSpawns = true, rewardsInWarning = true, hostileInWarning = true, shieldInStall = true, lead15 = true;
        int chargesAtWarn = 0, chargesAtBoss = 0, chargesInBeat = 0, chargesAtBeat = -1, chargesAfterBeat = -1;
        System.Action each = () =>
        {
            var r = AltitudeShipFx.Rolling;
            if (r != last && r != AltitudeShipFx.Roll.None) rolls.Add(r);
            last = r;
            var pass = AltitudeChange.Pass;
            if (pass.Beat && chargesAtBeat < 0) chargesAtBeat = GroundCannons.Charges;
            if (pass.Beat) chargesInBeat = GroundCannons.Charges - chargesAtBeat;
            if (pass.Phase == AltitudePhase.Stall) { if (stallAt < 0f) stallAt = clock; if (!AltitudeShipFx.RollShield) shieldInStall = false; }
            if (lockAt < 0f && AltitudeChange.LockJolts > 0) { lockAt = clock; duckedAtHit = AltitudeFeel.Ducked && AltitudeDenied.Active; }
            // the denied climb as a hit: the hull's struggle, the rumble dying away
            if (AltitudeShipFx.Rolling == AltitudeShipFx.Roll.Stalled) { liftMost = Mathf.Max(liftMost, AltitudeShipFx.StandInOffset.y); dragMost = Mathf.Min(dragMost, AltitudeShipFx.StandInOffset.y); }
            if (AltitudeDenied.Active)
            {
                if (AltitudeDenied.Shake > shakeLast + 1e-5f && shakeLast > 0f) shakeFalls = false;
                shakeMost = Mathf.Max(shakeMost, AltitudeDenied.Shake); shakeLast = AltitudeDenied.Shake;
                if (bossNear && AltitudeDenied.Clock < AltitudeTuning.DeniedDuckSeconds) hitBeforeWarning = false;
            }
            if (pass.Locked && chargesAfterBeat < 0) chargesAfterBeat = GroundCannons.Charges;
            if (pass.ReachedLow && !bossRunning && !AltitudeChange.SuspendsSpawning) heldSpawns = false;
            if (pass.ReachedLow && !bossNear && pass.Phase == AltitudePhase.Low && !Mathf.Approximately(BossWarningConfig.Lead, AltitudeTuning.LowBossWarnSeconds)) lead15 = false;
            if (bossNear && !bossRunning)
            {
                if (warnAt < 0f) { warnAt = clock; lowAtWarn = AltitudeChange.Low && set.GroundScale == low && pass.Locked; chargesAtWarn = GroundCannons.Charges; }
                if (!AltitudeChange.Rewarding || AltitudeChange.ScoreBonus <= 1f) rewardsInWarning = false;
                if (!AltitudeChange.Hostile) hostileInWarning = false;
            }
            if (bossRunning && bossAt < 0f) { bossAt = clock; lowAtBoss = AltitudeChange.Low && set.GroundScale == low && AltitudeChange.LowBossFight; chargesAtBoss = GroundCannons.Charges; }
        };
        StepLive(wb, WorldManager.BaselineWorldSeconds - clock + 6f, each);
        int chargesAfterBoss = GroundCannons.Charges;
        string said = string.Join(" | ", banners);
        int iDesc = banners.IndexOf(AltitudeTuning.WarnBanner), iAsc = banners.IndexOf(AltitudeTuning.AscendBanner), iLock = banners.IndexOf(AltitudeTuning.LockBanner(world));
        int iTally = banners.FindIndex(b => b.StartsWith("LOW PASS"));
        Check(world + ": the cues in order -- " + said, iDesc == 0 && iAsc > iDesc && iLock > iAsc && iTally > iLock && banners.Count == 4);
        Check(world + ": the climb is TRIED at " + stallAt.ToString("0.0") + " (a stalled roll), DENIED at " + lockAt.ToString("0.0") + " (one jolt), then the warning at " + warnAt.ToString("0.0") +
              " with the ship low, then the boss at " + bossAt.ToString("0.0") + " with the ship low",
              stallAt > 0f && stallAt < lockAt && lockAt < warnAt && warnAt < bossAt && lowAtWarn && lowAtBoss && AltitudeChange.LockJolts == 1);
        Check(world + ": the denial is a HIT -- one impact + klaxon (" + AltitudeSfx.DeniedHits + "), " + AltitudeDenied.Flashes + " red alarm pulses (" + AltitudeTuning.DeniedPulses + "), a rumble from " +
              shakeMost.ToString("0.000") + " dying away under the cap " + AltitudeTuning.DeniedShakeCap + ", " + AltitudeDenied.Haptic + " haptic pulses, the music cut at the hit and slammed back once (" + AltitudeDenied.Slams + ")",
              AltitudeDenied.Hits == 1 && AltitudeSfx.DeniedHits == 1 && AltitudeDenied.Flashes == AltitudeTuning.DeniedPulses && shakeMost > .04f && shakeMost <= AltitudeTuning.DeniedShakeCap + 1e-4f && shakeFalls &&
              AltitudeDenied.Haptic >= 6 && duckedAtHit && AltitudeFeel.Ducks - ducksBefore == 1 && AltitudeDenied.Slams == 1 && !AltitudeFeel.Ducked && !AltitudeDenied.Active);
        Check(world + ": the ship fights it -- the hull noses up " + liftMost.ToString("0.00") + " (StallLift " + AltitudeTuning.StallLift + "), is dragged down to " + dragMost.ToString("0.00") + " (DeniedDrag " +
              AltitudeTuning.DeniedDrag + ") and settles back on its spot; the hit lands before the warning comes up",
              liftMost > AltitudeTuning.StallLift * .9f && dragMost < -AltitudeTuning.DeniedDrag * .7f && AltitudeShipFx.StandInOffset == Vector2.zero && hitBeforeWarning);
        Check(world + ": the lock's banner slams in in the alarm style, every other altitude banner in the classic one",
              AltitudeChange.BannerStyle(AltitudeTuning.LockBanner(world)) == WorldBanner.Style.Alarm && AltitudeChange.BannerStyle(AltitudeTuning.AscendBanner) == WorldBanner.Style.Classic &&
              AltitudeChange.BannerStyle(AltitudeTuning.WarnBanner) == WorldBanner.Style.Classic);
        Check(world + ": its boss warning is " + (bossAt - warnAt).ToString("0.0") + " s (15, not 30)", Mathf.Abs((bossAt - warnAt) - AltitudeTuning.LowBossWarnSeconds) < .3f && lead15);
        Check(world + ": the rolls -- " + string.Join(", ", rolls) + " (the dive's two -- a full roll, then a full roll or a wobble, AltitudeShipFx's pull -- then the stalled one; no climb before the boss), the ship safe through the stall",
              rolls.Count == 3 && rolls[0] == AltitudeShipFx.Roll.Full && (rolls[1] == AltitudeShipFx.Roll.Full || rolls[1] == AltitudeShipFx.Roll.Wobble) &&
              rolls[2] == AltitudeShipFx.Roll.Stalled && shieldInStall);
        // (user, 2026-11-30: "continue to get bombarded and elites showing up" -- the beat no longer holds the guns)
        Check(world + ": the bombardment carries on through the denied-climb beat (" + chargesInBeat + " charges from 'ASCENDING' to the drop back)", chargesAtBeat >= 0 && chargesInBeat >= 1);
        Check(world + ": the low pass keeps going through the warning: the cannons fire (" + (chargesAtBoss - chargesAtWarn) + " charges in it), the threat is live, the shower and the x1.5 are on",
              chargesAtBoss - chargesAtWarn >= 2 && hostileInWarning && rewardsInWarning);
        Check(world + ": when the boss comes out the cannons stop (" + (chargesAfterBoss - chargesAtBoss) + " charges after), shells in flight are done, the bonus ends, the ship stays low",
              chargesAfterBoss == chargesAtBoss && !GroundCannons.Volley.Threat && !AltitudeChange.Hostile && !AltitudeChange.Rewarding && AltitudeChange.ScoreBonus == 1f && AltitudeChange.Low && set.GroundScale == low);
        Check(world + ": no ordinary spawn ever comes in down low (spawning held from the dive to the boss, which then holds it itself)", heldSpawns && !AltitudeChange.SuspendsSpawning);
        Check(world + ": the tally was shown as the boss came out (" + AltitudeChange.Tallies + ")", AltitudeChange.Tallies == 1);
        // the fight is over: the lock breaks
        bossRunning = false; bossNear = false; autoBoss = false; forceClimb = true;
        StepLive(wb, AltitudeTuning.ForcedClimbSeconds + 1f, each);
        Check(world + ": after the boss the lock breaks: '" + banners[banners.Count - 1] + "', a barrel roll and the climb back to cruise (" + AltitudeChange.Phase + ", " + set.GroundScale + ")",
              banners[banners.Count - 1] == AltitudeTuning.RestoredBanner && rolls.Count == 4 && rolls[3] == AltitudeShipFx.Roll.Full && AltitudeChange.Phase == AltitudePhase.Done && set.GroundScale == 1f &&
              AltitudeChange.Pass.Restores == 1);
        Check(world + ": the lock line is short and names the boss's doing ('" + AltitudeTuning.LockBanner(world) + "')", AltitudeTuning.LockBanner(world).StartsWith("ASCENT DENIED") && AltitudeTuning.LockBanner(world).Length <= 32);
        AltitudeShipFx.ShipOverride = null;
    }

    // Every other boss keeps the climb: cruise is back before its (30 s) warning.
    static void OthersClimb(string world)
    {
        var wb = Fresh(world, 1);
        banners.Clear();
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
        autoBoss = true;
        float warnAt = -1f, cruiseAt = -1f; bool cruiseAtWarn = false, cruiseAtBoss = false, lead30 = true;
        StepLive(wb, WorldManager.BaselineWorldSeconds - clock + 2f, () =>
        {
            if (cruiseAt < 0f && AltitudeChange.Phase == AltitudePhase.Done) cruiseAt = clock;
            if (!Mathf.Approximately(BossWarningConfig.Lead, BossWarningConfig.LeadSeconds)) lead30 = false;
            if (bossNear && warnAt < 0f) { warnAt = clock; cruiseAtWarn = AltitudeChange.Phase == AltitudePhase.Done && wb.Current.GroundScale == 1f; }
            if (bossRunning) cruiseAtBoss = wb.Current.GroundScale == 1f && !AltitudeChange.LowBossFight;
        });
        Check(world + " (every other boss): the pass climbs -- cruise at " + cruiseAt.ToString("0.0") + ", its 30 s warning at " + warnAt.ToString("0.0") + " with the ship at cruise, the boss at cruise",
              cruiseAt > 0f && cruiseAt <= warnAt && warnAt - cruiseAt < 3f && cruiseAtWarn && cruiseAtBoss && lead30 && Mathf.Abs(warnAt - (WorldManager.BaselineWorldSeconds - 30f)) < .3f);
        Check(world + ": no stall, no lock line (" + string.Join(" | ", banners) + ")", AltitudeChange.Pass.Stalls == 0 && !banners.Exists(b => b.StartsWith("ASCENT")) && !banners.Contains(AltitudeTuning.RestoredBanner) &&
              banners.Contains(AltitudeTuning.AscendBanner));
    }

    // ------------------------------------------------------------------ the warning's lead --

    static void Warning()
    {
        AltitudeChange.Reset();
        Check("no pass: the warning's lead is " + BossWarningConfig.LeadSeconds, BossWarningConfig.Lead == BossWarningConfig.LeadSeconds && BossWarningConfig.LeadSeconds == 30f);
        foreach (string world in new[] { "Desert", "Tide", "Storm" })
        {
            var wb = Fresh(world, 1);
            var plan = AltitudeTuning.For(world);
            Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
            float atCruise = BossWarningConfig.Lead;
            StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1f);
            bool lowBoss = AltitudeTuning.LowBoss(world);
            Check(world + ": down low the lead is " + BossWarningConfig.Lead + " (" + (lowBoss ? "a low boss: 15" : "an ordinary boss: 30") + "); before the pass it was " + atCruise,
                  AltitudeChange.Low && atCruise == 30f && BossWarningConfig.Lead == (lowBoss ? AltitudeTuning.LowBossWarnSeconds : 30f));
            if (!lowBoss) continue;
            // the countdown itself: silent at 29 s, up at 15 with a full (not "shortened") bar
            var c = new BossCountdown();
            c.Step(BossWarningInput.Ahead, 29f, Dt);
            bool silent = !c.Active;
            c.Step(BossWarningInput.Ahead, 15f, Dt);
            Check(world + ": its countdown waits at 29 s and starts at 15 s as a full warning (total " + c.Total + ")", silent && c.Active && Mathf.Approximately(c.Total, 15f) && !c.Shortened && c.Triggers == 1);
            AltitudeTuning.Enabled = false;
            StepLive(wb, AltitudeTuning.ForcedClimbSeconds + .5f);
            Check(world + ": with the feature off the ship is up and the lead is the ordinary 30", AltitudeChange.Phase == AltitudePhase.Done && BossWarningConfig.Lead == 30f && !AltitudeChange.LowBossFight);
            AltitudeTuning.Enabled = true;
        }
    }

    // ------------------------------------------------------------------ where it comes out of the ground --

    static void Emergence(string world)
    {
        var spec = BackdropCatalog.For(world);
        var open = LowBossEmergence.OpenGround(world);
        Check(world + ": the boss comes out of " + open + " only", world == "Tide" ? open == GroundClass.Water : open == (GroundClass.Water | GroundClass.Open));
        int sets = Mathf.Max(1, spec.variantSets);
        for (int v = 1; v <= sets; v++)
        {
            if (spec.variantSets > 0 && !BackdropVariants.For(world).Installed(v)) continue;
            // every variant in both lanes (a built-up one is the whole point); the gate lane takes fewer stretches of the loop
            int seeds = TestHarness.FullLane ? 14 : 6;
            var wb = Fresh(world, v);
            var set = wb.Current;
            string tag = world + " v" + v;
            var planner = set != null && set.Director != null ? set.Director.GroundPlan : null;
            if (planner == null) { Check(tag + ": the variant has a planner", false); continue; }
            var plan = AltitudeTuning.For(world);
            Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
            StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1f);
            bool isLow = AltitudeChange.LowBossFight && set.GroundScale > 1.3f;
            int found = 0, inView = 0, badGround = 0, onKeepOut = 0, onProp = 0, notFree = 0, offView = 0, unclaimed = 0, tight = 0;
            var rng = new System.Random(100 + v);
            float k = set.GroundScale;
            for (int s = 0; s < seeds; s++)
            {
                // another stretch of the loop under the view: fly on fast (the ground crawls at play speed), props coming and going as they do
                moveBackGround.speed = 8f;
                clock = plan.diveAt + 6f;       // (hold the level where it is: the pass just stays low)
                StepLive(wb, 2f + (float)rng.NextDouble() * 4f, () => { clock = plan.diveAt + 6f; });
                moveBackGround.speed = .6f;
                StepLive(wb, .2f, () => { clock = plan.diveAt + 6f; });
                Vector3 rest = new Vector3(0f, BossConfig.BossY, 0f) - set.Root.position;
                var patch = LowBossEmergence.Find(set, rest.x, rest.y);
                if (!patch.found) continue;
                found++;
                if (patch.inView) inView++;
                if (patch.radius < LowBossEmergence.EmergeRadius - 1e-3f) tight++;
                // checked independently of Find: every cell of the mask under the footprint and its rim, the keep-outs, the props
                float r = patch.radius * LowBossEmergence.Rim;
                bool ground = true;
                for (float dy = -r; dy <= r; dy += .06f)
                    for (float dx = -r; dx <= r; dx += .06f)
                        if (dx * dx + dy * dy <= r * r && planner.Mask != null && (planner.ClassAt(patch.x + dx, patch.gy + dy) & open) == 0) ground = false;
                if (!ground) badGround++;
                if (planner.KeepOut != null && planner.KeepOut(patch.x, patch.gy, patch.radius, patch.radius)) onKeepOut++;
                if (set.Director.GroundTaken(patch.x, patch.gy, patch.radius, patch.radius)) onProp++;
                if (!planner.Free(patch.x, patch.gy, patch.radius, patch.radius)) notFree++;
                float y = planner.Y(patch.gy);
                if (patch.inView && (Mathf.Abs(patch.x) * k > set.HalfWidth || y * k > set.HalfHeight || y * k < -set.HalfHeight * .11f)) offView++;
                if (!patch.inView && (y * k < set.HalfHeight || y > set.HalfHeight / k + LowBossEmergence.LookAhead + 1f)) offView++;
                // held: claimed for the fight, pinned to the ground
                LowBossEmergence.Hold(set, patch);
                if (planner.Free(patch.x, patch.gy, patch.radius * .9f, patch.radius * .9f)) unclaimed++;
                Vector3 want = set.Root.position + new Vector3(k * patch.x, k * planner.Y(patch.gy), 0f);
                if (LowBossEmergence.Anchor == null || Vector2.Distance(LowBossEmergence.Anchor.position, want) > .02f) offView++;
                LowBossEmergence.Release();
                if (planner.Free(patch.x, patch.gy, patch.radius * .9f, patch.radius * .9f) == false && !set.Director.GroundTaken(patch.x, patch.gy, patch.radius, patch.radius) &&
                    (planner.KeepOut == null || !planner.KeepOut(patch.x, patch.gy, patch.radius, patch.radius))) unclaimed++;   // (released again)
            }
            Check(tag + ": down low for its boss (scale " + k.ToString("0.00") + ")", isLow);
            Check(tag + ": a patch for the boss on every one of " + seeds + " stretches of the loop (" + found + "; " + inView + " in view, " + (found - inView) + " just above it, " + tight + " tight)",
                  found == seeds && inView >= 1);
            Check(tag + ": the whole footprint and its rim are " + (world == "Tide" ? "open water" : "open sand") + " -- never a building, a rooftop, a dock, a road or a painted feature (" + badGround + " bad)", badGround == 0);
            Check(tag + ": never on a painted keep-out (" + onKeepOut + "), never through a prop (" + onProp + "), free on the planner (" + notFree + ")", onKeepOut == 0 && onProp == 0 && notFree == 0);
            Check(tag + ": in view when it says so, else just above the view; claimed while held and pinned to its ground place at the low zoom (" + offView + " / " + unclaimed + ")", offView == 0 && unclaimed == 0);
        }
        // the origin the boss's entrance gets, live
        var wb2 = Fresh(world, 1);
        var plan2 = AltitudeTuning.For(world);
        Level(plan2.diveAt - AltitudeTuning.WarnSeconds - .2f);
        StepLive(wb2, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1f);
        BossEmergence.Origin o;
        bool picked = LowBossEmergence.TryPick(out o);
        Check(world + ": the boss's entrance takes the patch (a site pinned to the ground, on the ground's order, no haze)" , picked && o.hasSite && o.site.Valid && o.emerge &&
              o.order < AltitudeVeil.Order && Vector2.Distance(o.position, LowBossEmergence.Anchor.position) < 1e-3f && (o.low == LowBossEmergence.Last.inView));
        Vector3 before = LowBossEmergence.Anchor.position;
        StepLive(wb2, 1.5f, () => LowBossEmergence.Ride(.2f));
        Check(world + ": the patch rides the ground while the boss comes out of it (" + (before.y - LowBossEmergence.Anchor.position.y).ToString("0.000") + " down in 1.5 s)", LowBossEmergence.Anchor.position.y < before.y - .05f);
        LowBossEmergence.Release();
        // at cruise (the feature off, or another world) the ordinary entrance is used
        var wb3 = Fresh(world, 1);
        Level(20f);
        StepLive(wb3, .5f);
        Check(world + ": at cruise the boss arrives the ordinary way", !LowBossEmergence.TryPick(out o));
    }

    static void Art()
    {
        foreach (string world in LowWorlds)
        {
            int wi = -1;
            for (int i = 0; i < WorldManager.Worlds.Length; i++) if (WorldManager.Worlds[i].displayName == world) wi = i;
            var boss = BossCatalog.ForWorld(wi);
            var frames = LowBossEmergence.FramesFor(boss);
            var body = Resources.Load<Texture2D>("Bosses/" + (boss != null ? boss.artKey : "?"));
            var sheet = Resources.Load<Texture2D>("Bosses/" + (boss != null ? boss.artKey : "?") + "_emerge");
            bool ok = frames != null && frames.Length == LowBossEmergence.Frames && body != null && sheet != null;
            // (square cells, 5 x 2, each one sprite unit like a body cell -- whatever size the platform imports the two sheets at)
            if (ok) foreach (var f in frames) if (f == null || Mathf.Abs(f.rect.width - f.rect.height) > .5f || Mathf.Abs(f.bounds.size.x - 1f) > .01f) ok = false;
            Check(world + " (" + (boss != null ? boss.name : "?") + "): the emergence flipbook is installed -- " + LowBossEmergence.Frames + " frames, " + LowBossEmergence.Columns + " x " + LowBossEmergence.Rows +
                  " square cells, drawn the size of a body cell", ok && Mathf.Abs(sheet.width / 5f - sheet.height / 2f) < 1f);
            Check(world + ": the frames play through the hold (frame 0 first, the idle pose last)", LowBossEmergence.FrameAt(0f) == 0 && LowBossEmergence.FrameAt(LowBossEmergence.HoldShare) == LowBossEmergence.Frames - 1 &&
                  LowBossEmergence.FrameAt(1f) == LowBossEmergence.Frames - 1);
        }
        int frost = -1;
        for (int i = 0; i < WorldManager.Worlds.Length; i++) if (WorldManager.Worlds[i].displayName == "Frost") frost = i;
        Check("no other boss has (or needs) one", LowBossEmergence.FramesFor(BossCatalog.ForWorld(frost)) == null);
    }

    // ------------------------------------------------------------------ the fight is the same fight --

    static void PlayLayer()
    {
        foreach (string world in LowWorlds)
        {
            int wi = -1;
            for (int i = 0; i < WorldManager.Worlds.Length; i++) if (WorldManager.Worlds[i].displayName == world) wi = i;
            Check(world + ": its pause-check wall is defined", BossPauseCheck.For(wi) != null);
            foreach (var screen in Screens)
            {
                var wb = Fresh(world, 1, screen.w, screen.h);
                var cam = Camera.main;
                float size0 = cam.orthographicSize; Vector3 camAt = cam.transform.position;
                var sim0 = new PatternSim(); sim0.FitLane(screen.w, screen.h);
                float rail0 = LaneMetrics.InnerEdgeFor(screen.w, screen.h), view0 = LaneMetrics.ViewHalfWidthFor(screen.w, screen.h), top0 = CameraFit.ViewTop, bottom0 = CameraFit.ViewBottom;
                float bossY0 = BossConfig.BossY;
                var plan = AltitudeTuning.For(world);
                Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
                StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1f);
                var sim1 = new PatternSim(); sim1.FitLane(screen.w, screen.h);
                bool same = cam.orthographicSize == size0 && cam.transform.position == camAt && sim1.railEdge == sim0.railEdge && sim1.shipHalf == sim0.shipHalf &&
                            sim1.zoneBottom == sim0.zoneBottom && sim1.zoneTop == sim0.zoneTop &&
                            LaneMetrics.InnerEdgeFor(screen.w, screen.h) == rail0 && LaneMetrics.ViewHalfWidthFor(screen.w, screen.h) == view0 &&
                            CameraFit.ViewTop == top0 && CameraFit.ViewBottom == bottom0 && BossConfig.BossY == bossY0;
                // nothing of the play layer is on the ground plane: only backdrop holders are scaled
                bool onlyBackdrop = true;
                foreach (var h in wb.Current.GroundHolders) if (h != null && !h.IsChildOf(wb.Current.Root)) onlyBackdrop = false;
                bool ground = AltitudeChange.LowBossFight && wb.Current.GroundScale > 1.3f;
                // the ground still covers the view down low on this screen
                float hw = wb.Current.HalfWidth, hh = wb.Current.HalfHeight;
                var mid = wb.Current.Tiles.Find(t => t.layer.name == "mid");
                bool covers = mid != null && mid.TileWidth * wb.Current.GroundScale * mid.Columns >= 2f * hw - .01f;
                Check(world + " " + screen.w + "x" + screen.h + ": down low (x" + wb.Current.GroundScale.ToString("0.00") + ") the camera, the rails (" + rail0.ToString("0.00") + "), the lane, the ship's reach, the boss's rest and the pattern stage are what they are at cruise",
                      ground && same && onlyBackdrop);
                Check(world + " " + screen.w + "x" + screen.h + ": the ground still covers the view (" + hw.ToString("0.0") + " x " + hh.ToString("0.0") + ")", covers);
            }
        }
        Check("the boss code never reads the ground's zoom: the patterns, the pause-check wall and the rails are zoom-blind",
              !Reads("Assets/Scripts/Bosses/Patterns/BossPauseCheck.cs") && !Reads("Assets/Scripts/Bosses/Patterns/BossRhythmPatterns.cs") && !Reads("Assets/Scripts/Bosses/Patterns/BossPatternSim.cs") &&
              !Reads("Assets/Scripts/Bosses/BossEmitters.cs"));
    }

    static bool Reads(string path)
    {
        string src = TestHarness.StripComments(File.ReadAllText(path));
        return src.Contains("GroundScale") || src.Contains("AltitudeChange");
    }
}
