using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE LOW PASS (docs/altitude-change.md): what happens down low between the dive and the climb -- the ground cannons, the
// dogfighting elites and their shadows, the score bonus and its HUD tag, the ship's barrel roll, safe roll and ground shadow,
// the dust vacuum and the achievements. (The pass's timing and the ground plane are AltitudeChangeTest; the two low bosses
// are LowBossTest.)
//
//   Cannons     18 types, 3 per planet world, each with its art; the shell's size and its hit window (only at full size);
//               FAIRNESS: on 1080x1920, 1080x2520 and 2400x1080, at loop factors 1 and 20, a ship that walks to the
//               telegraphed safe lane is never hit by any type from any start; a PAUSE holds every shell and nothing is
//               replayed; placed cannons stand on their ground class, on no keep-out, no prop, claimed on the planner, and
//               are drawn at root + k x their ground place at every zoom.
//   Score       x1.5 on what the pilot earns down low, not on the boss / world bonuses; off outside the pass; the HUD tag.
//   Shadows     every way in of a dogfight elite casts its ground shadow a beat before the elite is on the board.
//   Dogfight    only elites, at most 2 at once and 3 a pass; they break off and re-engage; cannons and elite attacks are
//               never committed at the same time (COMBINED FAIRNESS) and the lane walker survives the cannons with the
//               elites in play; at the wind-down they leave without a penalty.
//   Roll        the stand-in turns, the hull's root is never touched; it holds still under PAUSE; the ship cannot be hit
//               while it rolls (both rolls and the stalled one), under PAUSE too.
//   Rewards     the dust vacuum is not a magnet; the tally; the three achievements are in game only.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod AltitudeLowPassTest.Run
public static class AltitudeLowPassTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[LOWPASS] PASS  " : "[LOWPASS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    const float Speed = .6f;
    const float FollowSpeed = 3.5f;        // half of DodgeBot.Speed: the walker of BossRhythmTest
    static readonly string[] Planets = { "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };
    static readonly (int w, int h)[] Screens = { (1080, 1920), (1080, 2520), (2400, 1080) };

    static float clock, secondsLeft;
    static bool live, forceClimb, bossNear, bossRunning;
    static Transform pilot;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        bool savedEnabled = AltitudeTuning.Enabled;
        try
        {
            AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, forceClimb = forceClimb, bossNear = bossNear, bossRunning = bossRunning };
            AltitudeChange.BannerOverride = s => { };
            Catalogue();
            ShellMath();
            Aim();
            Fairness();
            Grounded();
            DescentRush();
            PauseHoldsShells();
            WarmAndPause();
            foreach (string w in Planets) Placement(w);
            ScoreBonus();
            Roll();
            ShipShadow();
            Vacuum();
            Dogfight("Ember");
            if (TestHarness.FullLane) { Dogfight("Frost"); Dogfight("Storm"); }
            Achievements3();
        }
        finally
        {
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            AltitudeChange.ScoreSource = null; AltitudeChange.DustSource = null; AltitudeChange.HitsSource = null;
            RunScore.LowBonusSource = null;
            GroundCannons.ShipOverride = null; GroundCannons.LaneOverride = null; GroundCannons.LoopOverride = null; GroundCannons.AllowOverride = null;
            EliteDogfight.EligibleOverride = null; EliteDogfight.CannonBusyOverride = null;
            EliteDirector.WorldOverride = -1;
            EliteSystem.PlayerOverride = null;
            AltitudeShipFx.ShipOverride = null;
            Achievements.ForceReal = null;
            AltitudeChange.Reset();
            EliteSystem.Clear();
            AltitudeTuning.Enabled = savedEnabled;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            foreach (string w in Planets) BackdropVariants.For(w).Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[LOWPASS] failures: " + fails);
        return fails;
    }

    // ------------------------------------------------------------------ the 18 --

    static void Catalogue()
    {
        Check("18 cannon types", GroundCannonTuning.All.Length == 18);
        var names = new HashSet<string>();
        foreach (string w in Planets)
        {
            Check(w + ": 3 cannon types", GroundCannonTuning.Count(w) == GroundCannonTuning.PerWorld);
            var patterns = new HashSet<CannonPattern>();
            int trackers = 0;
            for (int i = 1; i <= GroundCannonTuning.PerWorld; i++)
            {
                var d = GroundCannonTuning.For(w, i);
                if (d == null) { Check(w + " cannon " + i + " exists", false); continue; }
                names.Add(d.name);
                patterns.Add(d.pattern);
                var cannon = Resources.Load<Texture2D>(d.BaseArt);
                var turret = Resources.Load<Texture2D>(d.TurretArt);
                var pad = Resources.Load<Texture2D>(d.PadArt);
                var shell = Resources.Load<Texture2D>(d.ShellArt);
                var flash = Resources.Load<Texture2D>(d.FlashArt);
                if (d.Tracks) trackers++;
                Check(w + " " + d.name + (d.Tracks ? " (tracking turret)" : " (fixed)") + ": a base 128, a turret strip 4 x 192 (idle, aiming, locked, recoil: the long barrel overhangs the base) drawn apart from it, the world's pad 192, shell strip 4 x 64, flash strip 3 x 96",
                      cannon != null && cannon.width == 128 && cannon.height == 128 && turret != null && turret.width == 768 && turret.height == 192 &&
                      pad != null && pad.width == 192 && pad.height == 192 && shell != null && shell.width == 256 && shell.height == 64 &&
                      flash != null && flash.width == 288 && flash.height == 96);
                Check(w + " " + d.name + ": the old one-piece strip is gone", Resources.Load<Texture2D>(d.Art) == null);
                Check(w + " " + d.name + ": a radius, a flight of at least a second, a ground class", d.radius >= .3f && d.radius <= .7f && d.flight >= 1.3f && d.on != GroundClass.None);
            }
            Check(w + ": its three cannons fire three different patterns", patterns.Count == GroundCannonTuning.PerWorld);
            Check(w + ": " + trackers + " of them track the ship with a turning turret (1 or 2), the rest are fixed", trackers >= 1 && trackers <= 2);
            Check(w + ": the art is complete", GroundCannons.ArtComplete(w));
        }
        Check("18 different names", names.Count == 18);
        Check("Space has no cannons", GroundCannonTuning.Count("Space") == 0);
        var reticle = Resources.Load<Texture2D>("Altitude/reticle");
        Check("the reticle strip (ring, landing disc) is installed", reticle != null && reticle.width == 256 && reticle.height == 128);
        var afloat = Resources.Load<Texture2D>(GroundCannonTuning.For("Tide", 1).AfloatPadArt);
        Check("Tide's moored floating gun platform (the pad of a cannon that has to stand on water) is installed", afloat != null && afloat.width == 192 && afloat.height == 192);
        Check("a tracker's long barrel reaches past its base (muzzle " + GroundCannonTuning.MuzzleOffset + " of the base's width from the pivot)", GroundCannonTuning.MuzzleOffset > .5f);
        var dot = Resources.Load<Texture2D>("Altitude/laser_dot");
        Check("the laser dot strip (aiming dot, lock bracket) is installed", dot != null && dot.width == 128 && dot.height == 64);
        Check("the pilot's weapons never see a cannon or a shell: no ClearTarget, no IShipAttackTarget in the cannon code",
              !File.ReadAllText("Assets/Scripts/Worlds/Altitude/GroundCannons.cs").Contains("ClearTarget.Ensure") &&
              !TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/Altitude/GroundCannons.cs")).Contains("IShipAttackTarget"));
    }

    // ------------------------------------------------------------------ the shell --

    static void ShellMath()
    {
        float hitFrom = CannonVolley.HitFrom;
        Check("a shell starts tiny (" + CannonVolley.Scale(0f) + ") and arrives full size (" + CannonVolley.Scale(1f) + ")",
              Mathf.Approximately(CannonVolley.Scale(0f), GroundCannonTuning.StartScale) && Mathf.Approximately(CannonVolley.Scale(1f), 1f) && GroundCannonTuning.StartScale <= .15f);
        bool grows = true, late = true;
        for (float h = .01f; h <= 1f; h += .01f) if (CannonVolley.Scale(h) <= CannonVolley.Scale(h - .01f)) grows = false;
        // "slow, then a swell": half-way through the flight it is still under a third of its size
        late = CannonVolley.Scale(.5f) < .34f && CannonVolley.Scale(.8f) < .7f;
        Check("it grows all the way, slowly at first and then with a swell (half-way " + CannonVolley.Scale(.5f).ToString("0.00") + ")", grows && late);
        Check("the hit window opens at full size: h " + hitFrom.ToString("0.000") + " (size " + CannonVolley.Scale(hitFrom).ToString("0.000") + " = FullSize " + GroundCannonTuning.FullSize + ")",
              Mathf.Abs(CannonVolley.Scale(hitFrom) - GroundCannonTuning.FullSize) < 1e-3f && hitFrom > .9f && GroundCannonTuning.FullSize >= .9f);

        // every type, both loops: stepping a real volley, a shell is lethal ONLY at full size and never before
        int smallHits = 0, lethalFrames = 0, earlyLethal = 0, afterImpact = 0; float shortest = 99f, shortestWindow = 99f, longestWindow = 0f;
        foreach (float loop in new[] { 1f, 20f })
            foreach (var d in GroundCannonTuning.All)
            {
                var v = new CannonVolley();
                v.Begin(d, new Vector2(.3f, -3.2f), 2.25f, -3.9f, -.7f, new System.Random(5), loop);
                var window = new float[v.shells.Length];
                for (float t = 0f; t < 6f && v.Busy; t += Dt)
                {
                    v.Step(Dt, new Vector2(50f, 50f));   // (a ship far away: nothing is ever spent on it)
                    for (int i = 0; i < v.shells.Length; i++)
                    {
                        var s = v.shells[i];
                        if (!s.on) continue;
                        if (!s.harmless) shortest = Mathf.Min(shortest, s.delay + s.flight);
                        if (!CannonVolley.Lethal(s)) continue;
                        lethalFrames++; window[i] += Dt;
                        if (CannonVolley.Scale(s.H) < GroundCannonTuning.FullSize - 1e-4f) smallHits++;
                        if (s.H < hitFrom) earlyLethal++;
                        if (s.age > s.flight + GroundCannonTuning.LingerSeconds + 1e-4f) afterImpact++;
                        // and it hits a ship on its reticle, not one clear of its disc
                        if (v.Hits(s.target, GroundCannonTuning.ShipRadius) < 0) smallHits++;
                        if (v.Hits(s.target + new Vector2(0f, s.radius + GroundCannonTuning.ShipRadius + .9f), GroundCannonTuning.ShipRadius) == i) smallHits++;
                    }
                }
                for (int i = 0; i < window.Length; i++) if (window[i] > 0f) { shortestWindow = Mathf.Min(shortestWindow, window[i]); longestWindow = Mathf.Max(longestWindow, window[i]); }
            }
        Check("only the full-size, near end of a shell can hit: " + lethalFrames + " lethal frames, none below full size, none before h " + hitFrom.ToString("0.00") + ", none after the impact frame",
              lethalFrames > 0 && smallHits == 0 && earlyLethal == 0 && afterImpact == 0);
        Check("the hit window is short (" + shortestWindow.ToString("0.00") + ".." + longestWindow.ToString("0.00") + " s of a flight)", shortestWindow > .08f && longestWindow < .3f);
        Check("no shell arrives sooner than " + GroundCannonTuning.MinFlight + " s after its reticle shows, even at loop factor 20 (" + shortest.ToString("0.00") + " s)", shortest >= GroundCannonTuning.MinFlight - 1e-3f);
        // a Flak's carrier never hits; its fragments' reticles are up from the first instant
        var flak = new CannonVolley();
        flak.Begin(GroundCannonTuning.For("Frost", 2), new Vector2(0f, -3f), 2.25f, -3.9f, -.7f, new System.Random(2));
        int shown = 0; foreach (var s in flak.shells) if (CannonVolley.Shown(s)) shown++;
        Check("flak: the carrier is harmless, and every fragment's reticle shows from the launch (" + shown + " reticles at t = 0)",
              flak.shells[0].harmless && !CannonVolley.Shown(flak.shells[0]) && shown == flak.Fired - flak.Dropped - 1 && shown >= 3);
        // a Tracker's reticle follows (slower than a ship), then locks
        var tr = new CannonVolley();
        tr.Begin(GroundCannonTuning.For("Storm", 2), new Vector2(0f, -3f), 2.25f, -3.9f, -.7f, new System.Random(2));
        Vector2 at0 = tr.shells[0].target;
        for (float t = 0f; t < .5f; t += Dt) tr.Step(Dt, new Vector2(2f, -3f));
        float moved = tr.shells[0].target.x - at0.x;
        while (tr.shells[0].tracking && tr.Busy) tr.Step(Dt, new Vector2(2f, -3f));
        Vector2 locked = tr.shells[0].target; float lockH = tr.shells[0].H;
        for (float t = 0f; t < .3f; t += Dt) tr.Step(Dt, new Vector2(-2f, -3f));
        Check("tracker: the reticle follows at " + GroundCannonTuning.TrackSpeed + " u/s (" + moved.ToString("0.00") + " in .5 s), locks at " + lockH.ToString("0.00") + " of the flight, then stays put, well before it can hit",
              moved > .8f && moved < 1.1f && Mathf.Abs(lockH - GroundCannonTuning.TrackLockShare) < .03f && tr.shells[0].target == locked && GroundCannonTuning.TrackLockShare < hitFrom - .3f &&
              GroundCannonTuning.TrackSpeed < FollowSpeed);
    }

    // ------------------------------------------------------------------ the tracking turret's aim --

    static void Aim()
    {
        const float lane = 4.8f;      // (the wide 2400x1080 lane: room to keep moving for the whole aim)
        // a ship that keeps moving sideways always beats a tracker: the dot chases slower than the ship flies, then stops
        foreach (float dir in new[] { -1f, 1f })
        {
            var aim = new CannonAim { dot = new Vector2(-dir * 2f, -3.2f) };
            Vector2 ship = new Vector2(-dir * 2f, -3.2f);
            aim.Begin();
            float lockedAtX = float.NaN, shipAtLock = 0f; bool fired = false, movedAfterLock = false; float t = 0f;
            while (!fired && t < 5f)
            {
                ship.x = Mathf.Clamp(ship.x + dir * FollowSpeed * Dt, -lane, lane);
                bool wasLocked = aim.Locked; Vector2 before = aim.dot;
                fired = aim.Step(Dt, ship, lane);
                if (wasLocked && aim.dot != before) movedAfterLock = true;
                if (aim.Locked && float.IsNaN(lockedAtX)) { lockedAtX = aim.dot.x; shipAtLock = ship.x; }
                t += Dt;
            }
            float gap = Mathf.Abs(ship.x - aim.dot.x);
            Check("a tracker's aim: swing " + GroundCannonTuning.AimSeconds + " s, lock " + GroundCannonTuning.LockSeconds + " s (fires at " + t.ToString("0.00") + "); a ship moving " + (dir < 0 ? "left" : "right") +
                  " leaves the dot " + gap.ToString("0.00") + " behind -- clear of the widest shell (" + (.66f + PatternSim.ShipRadius).ToString("0.00") + ")",
                  fired && Mathf.Abs(t - GroundCannonTuning.AimSeconds - GroundCannonTuning.LockSeconds) < 2f * Dt && gap > .66f + PatternSim.ShipRadius + .1f);
            Check("... once locked the dot does not move (the shot goes where it locked, never a lead): locked at " + lockedAtX.ToString("0.00") + " with the ship at " + shipAtLock.ToString("0.00"),
                  !movedAfterLock && Mathf.Approximately(aim.dot.x, lockedAtX) && (shipAtLock - lockedAtX) * dir > .5f);
        }
        Check("the aim point is slower than the fairness walker, and slower still when idle (" + GroundCannonTuning.IdleTrackSpeed + " < " + GroundCannonTuning.TrackSpeed + " < " + FollowSpeed + ")",
              GroundCannonTuning.IdleTrackSpeed < GroundCannonTuning.TrackSpeed && GroundCannonTuning.TrackSpeed < FollowSpeed * .7f && GroundCannonTuning.TrackSpeed < GroundCannonTuning.BudgetSpeed);
        // PAUSE mid-aim: the dot and its clock hold
        var held = new CannonAim { dot = new Vector2(1f, -3f) };
        held.Begin();
        for (float t = 0f; t < .4f; t += Dt) held.Step(Dt, new Vector2(-2f, -3f), lane);
        Vector2 dot = held.dot; float clockAt = held.clock;
        for (int i = 0; i < 200; i++) held.Step(0f, new Vector2(2f, -1f), lane);
        Check("a PAUSE mid-aim holds the dot and the aim's clock", held.dot == dot && held.clock == clockAt && !held.Locked);
        // a volley fired at a locked point is laid out round the lock, and budgeted from where the ship really is
        var v = new CannonVolley();
        var heavy = GroundCannonTuning.For("Ember", 1);
        v.Begin(heavy, new Vector2(-1.2f, -3f), new Vector2(.9f, -3f), lane, -3.9f, -.7f, new System.Random(3));
        Check("a tracker fires at its locked point (" + v.shells[0].target + "), not at the ship; a ship already clear of it is not threatened",
              Vector2.Distance(v.shells[0].target, new Vector2(-1.2f, -3f)) < 1e-3f && v.Clear(.9f, -3f, PatternSim.ShipRadius) && v.Fired - v.Dropped == 1);
    }

    // ------------------------------------------------------------------ grounded: the grade --

    static float Luminance(string resource)
    {
        // (the PNG itself, decoded: the imported texture is not readable)
        string path = "Assets/Art/Resources/" + resource + ".png";
        if (!File.Exists(path)) return -1f;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        double sum = 0, a = 0;
        foreach (var c in tex.GetPixels()) { sum += (.2126 * c.r + .7152 * c.g + .0722 * c.b) * c.a; a += c.a; }
        Object.DestroyImmediate(tex);
        return a > 0 ? (float)(sum / a) : 0f;
    }

    static void Grounded()
    {
        // SCALE FROM THE WORLD: about one house, a small warehouse at most, on every world, at every zoom; never the ship's size
        foreach (string w in Planets)
        {
            float size = GroundCannonTuning.SizeFor(w), structure = GroundCannonTuning.StructureSize(w), k = AltitudeTuning.LowScale(w);
            float ratio = size / Mathf.Max(.01f, structure);
            // (cannon and structure are both on the ground plane, drawn k x their size: the ratio is the same at every zoom)
            bool everyZoom = true;
            for (float z = 1f; z <= k + 1e-3f; z += (k - 1f) / 8f)
                if (Mathf.Abs(size * z / (structure * z) - ratio) > 1e-4f || size * z > GroundCannonTuning.ShipWidth) everyZoom = false;
            Check(w + ": a cannon's base (" + GroundCannonTuning.BasePixels(w) + " tile px = " + size.ToString("0.00") + " ground units) is " + ratio.ToString("0.00") + " of the world's median house-sized painted structure (" +
                  GroundCannonTuning.StructurePixels(w) + " px) and no bigger than its largest (" + GroundCannonTuning.LargestPixels(w) + " px): within " + GroundCannonTuning.MinOfStructure + ".." + GroundCannonTuning.MaxOfStructure +
                  ", at cruise and at every zoom down to x" + k.ToString("0.00") + ", where it is " + (size * k).ToString("0.00") + " u on screen -- smaller than the ship (" + GroundCannonTuning.ShipWidth + ")",
                  ratio >= GroundCannonTuning.MinOfStructure && ratio <= GroundCannonTuning.MaxOfStructure && GroundCannonTuning.BasePixels(w) <= GroundCannonTuning.LargestPixels(w) && everyZoom &&
                  size <= GroundCannonTuning.MaxSize && size * k < GroundCannonTuning.ShipWidth);
        }
        Check("the per-world base sizes are the approved ones (tile px): Frost 27, Verdant 35, Ember 44, Tide 40, Storm 44, Desert 40",
              GroundCannonTuning.BasePixels("Frost") == 27f && GroundCannonTuning.BasePixels("Verdant") == 35f && GroundCannonTuning.BasePixels("Ember") == 44f &&
              GroundCannonTuning.BasePixels("Tide") == 40f && GroundCannonTuning.BasePixels("Storm") == 44f && GroundCannonTuning.BasePixels("Desert") == 40f);
        Check("the ship's width the cannons are held under is the game's (" + (shopingShips.ReferenceHullSize * ShipScale.Main).ToString("0.00") + ")",
              Mathf.Abs(GroundCannonTuning.ShipWidth - shopingShips.ReferenceHullSize * ShipScale.Main) < .02f);
        Check("the pad is x" + GroundCannonTuning.PadScale + " the base and its solid part is the claimed footprint", GroundCannonTuning.PadScale >= 1.4f && GroundCannonTuning.Core >= .6f);
        foreach (string w in Planets)
        {
            var spec = BackdropCatalog.For(w);
            float day = 1f, night = 1f; int nights = 0;
            for (int v = 1; v <= Mathf.Max(1, spec.variantSets); v++)
            {
                float vb = spec.VariantBrightness(v);
                float dim = Mathf.Clamp(GroundCannonTuning.Dim * Mathf.Min(1f, vb), GroundCannonTuning.MinDim, 1f);
                if (vb < .999f) { night = Mathf.Min(night, dim); nights++; } else day = dim;
            }
            Check(w + ": drawn at the ground's grade -- x" + day.ToString("0.00") + (nights > 0 ? ", darker (x" + night.ToString("0.00") + ") on its " + nights + " night variant(s)" : "") + ", never brighter than painted",
                  day <= 1f && day >= GroundCannonTuning.MinDim && (nights == 0 || night < day));
            float padLum = Luminance("Altitude/" + w.ToLowerInvariant() + "_pad") * day;
            float worst = 0f, least = 9f;
            for (int i = 1; i <= GroundCannonTuning.PerWorld; i++)
            {
                var d = GroundCannonTuning.For(w, i);
                float lum = Luminance(d.BaseArt) * day;
                worst = Mathf.Max(worst, lum); least = Mathf.Min(least, lum);
            }
            Check(w + ": as drawn, its cannon bases (luminance " + least.ToString("0.00") + ".." + worst.ToString("0.00") + ") stay under the backdrops' set-piece ceiling (" + GroundCannonTuning.MaxDrawnLuminance +
                  ") and above black; the pad (" + padLum.ToString("0.00") + ") is the ground's own material: no brighter than the ceiling's half, no dark plate",
                  worst <= GroundCannonTuning.MaxDrawnLuminance && least >= .05f && padLum >= .03f && padLum <= GroundCannonTuning.MaxDrawnLuminance * .75f);
        }
    }

    // ------------------------------------------------------------------ the developer's DESCENT RUSH --

    static void DescentRush()
    {
        int savedDev = PlayerPrefs.GetInt(DeveloperUnlocks.EnabledKey, 0), savedRush = PlayerPrefs.GetInt(DescentDev.RushKey, 0);
        float skippedTo = -1f; int bossAsked = 0;
        DescentDev.SkipOverride = c => skippedTo = c;
        DescentDev.BossOverride = () => { bossAsked++; return true; };
        try
        {
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
            DescentDev.SetRushMode(DescentDev.RushOn);
            Check("DESCENT RUSH needs developer mode, like BOSS RUSH (the switch alone does nothing)", !DescentDev.RushEnabled && !DescentDev.LoopEnabled && !BossDev.RushEnabled);
            string options = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Menu/DeveloperOptions.cs"));
            Check("its row is built beside BOSS RUSH's in the developer section and shown under the same condition (developer mode on)",
                  options.Contains("descentRow.SetActive(on)") && options.Contains("bossRow.SetActive(on)") && options.Contains("DescentDev.NextRushMode"));
            Check("the developer section itself exists only where developer mode is available (never a release build)",
                  File.ReadAllText("Assets/Scripts/Menu/DeveloperOptions.cs").Contains("DeveloperUnlocks.Available"));
            Check("the labels: " + DescentDev.RushLabel(0) + " / " + DescentDev.RushLabel(1) + " / " + DescentDev.RushLabel(2) + ", cycling OFF -> ON -> LOOP -> OFF",
                  DescentDev.RushLabel(0) == "DESCENT RUSH  OFF" && DescentDev.RushLabel(1) == "DESCENT RUSH  ON" && DescentDev.RushLabel(2) == "DESCENT RUSH  LOOP" &&
                  DescentDev.NextRushMode(0) == 1 && DescentDev.NextRushMode(1) == 2 && DescentDev.NextRushMode(2) == 0);
            // off (no developer mode): nothing jumps
            var pass = new AltitudePass();
            pass.Begin("Frost");
            DescentDev.Reset(); DescentDev.ResetCounters();
            for (float t = 0f; t < 6f; t += Dt) DescentDev.Tick(pass, "Frost", new AltitudeInput { live = true, levelClock = 5f + t, secondsLeft = 150f }, Dt);
            Check("without developer mode the level is never moved", DescentDev.Skips == 0 && skippedTo < 0f);

            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
            bool canDev = DeveloperUnlocks.Enabled;   // (false in a build without developer mode: then there is nothing more to see)
            if (canDev)
            {
                Check("in developer mode the switch is live", DescentDev.RushEnabled && !DescentDev.LoopEnabled);
                foreach (string w in Planets)
                {
                    // a few seconds into the level it jumps to just before the pass's warning, and the pass then runs in order
                    pass.Begin(w);
                    DescentDev.Reset(); DescentDev.ResetCounters(); skippedTo = -1f;
                    float level = 5f; var phases = new List<AltitudePhase>(); float jumpedAfter = -1f;
                    bool near = false, running = false;
                    for (float t = 0f; t < 80f; t += Dt)
                    {
                        float left = Mathf.Max(0f, 160f - level);
                        float lead = AltitudeTuning.LowBoss(w) && pass.Phase != AltitudePhase.Cruise && pass.Phase != AltitudePhase.Done ? AltitudeTuning.LowBossWarnSeconds : AltitudeTuning.BossWarnSeconds;
                        near = left <= lead; running = level >= 160f;
                        var input = new AltitudeInput { live = true, levelClock = level, secondsLeft = left, bossNear = near, bossRunning = running, forceClimb = near && !AltitudeTuning.LowBoss(w) };
                        DescentDev.Tick(pass, w, input, Dt);
                        if (skippedTo >= 0f) { level = skippedTo; skippedTo = -1f; jumpedAfter = t; continue; }
                        pass.Step(Dt, input);
                        if (phases.Count == 0 || phases[phases.Count - 1] != pass.Phase) phases.Add(pass.Phase);
                        level += Dt;
                    }
                    string seq = string.Join(">", phases);
                    string want = AltitudeTuning.LowBoss(w) ? "Cruise>Warn>Dive>Low>Stall>Low" : "Cruise>Warn>Dive>Low>Climb>Done";
                    Check(w + ": DESCENT RUSH starts the world at its low pass -- " + jumpedAfter.ToString("0.0") + " s in, the level jumps to " + DescentDev.TargetClock(w).ToString("0.0") +
                          " (a second before 'DESCENDING') -- and the sequence runs in order (" + seq + "), once", DescentDev.Skips == 1 && Mathf.Abs(jumpedAfter - BossConfig.DevRushAfterSeconds) < .1f &&
                          Mathf.Approximately(DescentDev.TargetClock(w), AltitudeTuning.For(w).diveAt - AltitudeTuning.WarnSeconds - DescentDev.LeadSeconds) && seq == want &&
                          (AltitudeTuning.LowBoss(w) ? pass.Locked && pass.PassOver && running : pass.PassOver));
                }
                // a world without a pass goes on to its boss, like BOSS RUSH
                pass.Begin("Space"); DescentDev.Reset(); DescentDev.ResetCounters(); bossAsked = 0;
                for (float t = 0f; t < 4f; t += Dt) DescentDev.Tick(pass, "Space", new AltitudeInput { live = true, levelClock = t, secondsLeft = 150f }, Dt);
                Check("Space (no pass): the rush brings its boss, as BOSS RUSH does (" + bossAsked + ")", bossAsked == 1 && DescentDev.Skips == 0);
                // LOOP: back at cruise the level is wound back and the pass plays again
                DescentDev.SetRushMode(DescentDev.RushLoop);
                var wb = Fresh("Ember", 1);
                DescentDev.Reset(); DescentDev.ResetCounters();
                DescentDev.SkipOverride = c => { clock = c; secondsLeft = 160f - c; };
                Level(5f);
                int divesSeen = 0; var lastPhase = AltitudePhase.Cruise;
                StepLive(wb, 75f, () =>
                {
                    if (AltitudeChange.Phase == AltitudePhase.Dive && lastPhase != AltitudePhase.Dive) divesSeen++;
                    lastPhase = AltitudeChange.Phase;
                });
                Check("LOOP: the descent segment replays (" + divesSeen + " dives in 75 s, " + DescentDev.Replays + " replays, " + DescentDev.Skips + " jumps), never reaching the boss warning",
                      DescentDev.LoopEnabled && divesSeen >= 2 && DescentDev.Replays >= 1 && DescentDev.Skips == DescentDev.Replays + 1 && clock < 130f);
            }
            Check("a developer-mode run never saves a best, posts to a board or unlocks an achievement -- the same rule BOSS RUSH runs under",
                  TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Achievements/Achievements.cs")).Contains("DeveloperUnlocks.Enabled"));
        }
        finally
        {
            DescentDev.SkipOverride = null; DescentDev.BossOverride = null;
            DescentDev.SetRushMode(savedRush);
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, savedDev);
            DescentDev.Reset();
            AltitudeChange.Reset();
        }
    }

    // ------------------------------------------------------------------ fairness --

    static void Fairness()
    {
        float pad = PatternSim.ShipRadius + .06f;
        foreach (var screen in Screens)
        {
            var sim = new PatternSim();
            sim.FitLane(screen.w, screen.h);
            float half = sim.shipHalf, bottom = sim.zoneBottom, top = sim.zoneTop;
            foreach (float loop in new[] { 1f, 20f })
            {
                int hits = 0, volleys = 0, empty = 0, fired = 0, dropped = 0; float worst = 99f; string firstHit = "";
                foreach (var d in GroundCannonTuning.All)
                {
                    int seeds = TestHarness.FullLane ? 24 : 8;
                    for (int seed = 0; seed < seeds; seed++)
                        foreach (float share in new[] { -1f, -.6f, 0f, .6f, 1f })
                        {
                            var v = new CannonVolley();
                            Vector2 ship = new Vector2(share * half, Mathf.Lerp(bottom, top, (seed % 5) / 4f));
                            // (the worst case for the ship: locked dead on it; every third volley the lock lags it instead, as after a sidestep)
                            Vector2 aimAt = d.Tracks && seed % 3 == 2 ? new Vector2(Mathf.Clamp(ship.x + (seed % 2 == 0 ? .7f : -.7f), -half, half), ship.y) : ship;
                            v.Begin(d, aimAt, ship, half, bottom, top, new System.Random(seed * 31 + 7), loop);
                            volleys++; fired += v.Fired; dropped += v.Dropped;
                            if (v.Fired - v.Dropped <= (d.pattern == CannonPattern.Flak ? 1 : 0)) empty++;
                            bool hit = false;
                            for (float t = 0f; v.Busy && t < 8f; t += Dt)
                            {
                                // the walker: after a fifth of a second it walks to the telegraphed safe lane, and nothing else
                                if (t >= .2f) ship.x = Mathf.MoveTowards(ship.x, v.SafeX(ship, pad), FollowSpeed * Dt);
                                v.Step(Dt, ship);
                                if (v.Hits(ship, PatternSim.ShipRadius) >= 0) hit = true;
                                for (int i = 0; i < v.shells.Length; i++)
                                    if (CannonVolley.Lethal(v.shells[i])) worst = Mathf.Min(worst, (v.shells[i].target - ship).magnitude - v.shells[i].radius - PatternSim.ShipRadius);
                            }
                            if (hit) { hits++; if (firstHit == "") firstHit = d.world + " " + d.name + " from " + share + " seed " + seed; }
                        }
                }
                string tag = screen.w + "x" + screen.h + " (lane +-" + half.ToString("0.00") + "), loop factor " + loop;
                Check(tag + ": a ship that walks to the telegraphed safe lane is never hit (" + volleys + " volleys of all 18 types, " + hits + " hits" +
                      (firstHit != "" ? ", first: " + firstHit : "") + "; closest " + worst.ToString("0.00") + " clear)", hits == 0 && worst > .02f && volleys > 0);
                Check(tag + ": the budget leaves every volley its shells (" + empty + " empty, " + dropped + " of " + fired + " shells dropped)", empty == 0 && dropped <= fired * .08f);
            }
        }
        Check("the budget's walker is slower than the test's and than DodgeBot's (" + GroundCannonTuning.BudgetSpeed + " < " + FollowSpeed + " < " + DodgeBot.Speed + "), with a wider berth",
              GroundCannonTuning.BudgetSpeed < FollowSpeed && FollowSpeed < DodgeBot.Speed && Mathf.Approximately(GroundCannonTuning.ShipRadius, PatternSim.ShipRadius) && GroundCannonTuning.BudgetMargin > .06f);
        Check("later loops shorten the flights, never under " + GroundCannonTuning.MinFlightScale + " (x" + GroundCannonTuning.FlightScale(20f).ToString("0.00") + " at factor 20), and the gap between volleys never under " +
              GroundCannonTuning.MinVolleyGapSeconds, GroundCannonTuning.FlightScale(1f) == 1f && GroundCannonTuning.FlightScale(20f) >= GroundCannonTuning.MinFlightScale && GroundCannonTuning.FlightScale(20f) < 1f &&
              GroundCannonTuning.VolleyGap(20f) >= GroundCannonTuning.MinVolleyGapSeconds && GroundCannonTuning.VolleyGap(1f) == GroundCannonTuning.VolleyGapSeconds);
    }

    // ------------------------------------------------------------------ PAUSE --

    static void PauseHoldsShells()
    {
        foreach (var d in new[] { GroundCannonTuning.For("Ember", 1), GroundCannonTuning.For("Desert", 2), GroundCannonTuning.For("Verdant", 1), GroundCannonTuning.For("Frost", 3) })
        {
            var v = new CannonVolley();
            Vector2 ship = new Vector2(.4f, -3f);
            v.Begin(d, ship, 2.25f, -3.9f, -.7f, new System.Random(11));
            int fired = v.Fired - v.Dropped;
            for (float t = 0f; t < d.flight * .6f; t += Dt) v.Step(Dt, ship);
            var before = (CannonShell[])v.shells.Clone();
            float clockBefore = v.Clock;
            // PAUSE: the world's dt is 0, the pilot blinks somewhere else
            for (int i = 0; i < 300; i++) v.Step(0f, new Vector2(-2f, -1f));
            bool held = v.Clock == clockBefore;
            for (int i = 0; i < before.Length; i++)
                if (before[i].on != v.shells[i].on || before[i].age != v.shells[i].age || before[i].target != v.shells[i].target || before[i].tracking != v.shells[i].tracking) held = false;
            Check(d.name + ": a PAUSE freeze holds every shell exactly (age, place, reticle), wherever the pilot blinks", held);
            // a pause-blink out of the reticle dodges it: the shell still lands where it was telegraphed
            int live = 0, hit = 0;
            Vector2 away = new Vector2(v.SafeX(ship, PatternSim.ShipRadius + .1f) + (ship.x > 0f ? -.3f : .3f) * 0f, ship.y);
            if (!v.Clear(away.x, away.y, PatternSim.ShipRadius + .05f)) away = new Vector2(ship.x > 0f ? -2.2f : 2.2f, -1f);
            int launchedBefore = 0; foreach (var s in before) if (s.on && s.Launched) launchedBefore++;
            for (float t = 0f; t < 6f && v.Busy; t += Dt)
            {
                v.Step(Dt, d.pattern == CannonPattern.Tracker ? ship : away);
                if (v.Hits(away, PatternSim.ShipRadius) >= 0 && d.pattern != CannonPattern.Tracker) hit++;
                foreach (var s in v.shells) if (s.on) live++;
            }
            int everOn = 0; foreach (var s in before) if (s.on) everOn++;
            Check(d.name + ": resumed, the same " + everOn + " shells carry on to their reticles -- none re-fired, none added (" + fired + " fired) -- and a blink out of the discs is a dodge",
                  everOn <= fired + 1 && live > 0 && hit == 0 && v.Fired - v.Dropped == fired && !v.Busy);
        }
    }

    // ------------------------------------------------------------------ on the ground, live --

    static WorldBackdrop Fresh(string world, int variant, int w = 1080, int h = 2400)
    {
        EliteSystem.Clear();
        AltitudeChange.Reset();
        live = false;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = Speed;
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
        pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -3.2f, 0f);
        EliteSystem.PlayerOverride = pilot;
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        return wb;
    }

    static void Level(float at) { clock = at; secondsLeft = Mathf.Max(0f, 160f - at); live = true; forceClimb = false; bossNear = bossRunning = false; }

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

    static void Placement(string world)
    {
        var spec = BackdropCatalog.For(world);
        int sets = Mathf.Max(1, spec.variantSets);
        for (int vnt = 1; vnt <= sets; vnt++)
        {
            if (spec.variantSets > 0 && !BackdropVariants.For(world).Installed(vnt)) continue;
            if (vnt > 1 && !TestHarness.FullLane) break;
            var wb = Fresh(world, vnt);
            var set = wb.Current;
            string tag = world + " v" + vnt;
            if (set == null || set.Director == null || set.Director.GroundPlan == null) { Check(tag + ": the world has a ground planner", false); continue; }
            var planner = set.Director.GroundPlan;
            GroundCannons.ResetCounters();
            GroundCannons.AllowOverride = () => true;
            var plan = AltitudeTuning.For(world);
            Level(plan.diveAt - 12f);
            StepLive(wb, 3f);
            Check(tag + ": no cannon before the dive", GroundCannons.ActiveCannons == 0);
            Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
            float closest = 99f;
            int insideKeepOut = 0;
            int onStory = 0, onFallback = 0, ungrounded = 0, tooBright = 0, turned = 0, loose = 0;
            var placedSeen = new HashSet<int>();
            int badClass = 0, onKeepOut = 0, onProp = 0, unclaimed = 0, overlap = 0, offPlace = 0, offSize = 0, notGround = 0, seen = 0, frames = 0, zooms = 0, peakAlive = 0;
            float lastK = 1f;
            System.Action each = () =>
            {
                frames++;
                float k = set.GroundScale;
                if (Mathf.Abs(k - lastK) > 1e-4f) zooms++;
                lastK = k;
                peakAlive = Mathf.Max(peakAlive, GroundCannons.ActiveCannons);
                for (int i = 0; i < GroundCannonTuning.Pool; i++)
                {
                    float x, rx, ry; double gy; Transform root; CannonDef d;
                    if (!GroundCannons.CannonAt(i, out x, out gy, out rx, out ry, out root, out d)) continue;
                    seen++;
                    var rule = GroundCannonTuning.Rule(d);
                    if (planner.Mask != null && planner.Match(x, gy, rx, ry, rule.on) < rule.need - 1e-3f)
                    {
                        // not its story ground: then its fallback ground, and only that
                        if (d.alt == GroundClass.None || planner.Match(x, gy, rx, ry, d.alt) < rule.need - 1e-3f) badClass++;
                        else onFallback++;
                        // Tide on water: never loose in the channel -- on its moored floating platform
                        if (world == "Tide" && !GroundCannons.Afloat(i)) loose++;
                    }
                    else if (GroundCannons.Afloat(i)) loose++;
                    else onStory++;
                    // an emplacement, not a sticker: pad, contact shadow, base, turret, in that order, all under the veil
                    var pad = root.Find("Pad"); var shadow = root.Find("Shadow"); var turret = root.Find("Turret");
                    var baseSr = root.GetComponent<SpriteRenderer>();
                    if (pad == null || shadow == null || turret == null || baseSr == null) ungrounded++;
                    else
                    {
                        var ps = pad.GetComponent<SpriteRenderer>(); var ss = shadow.GetComponent<SpriteRenderer>(); var ts = turret.GetComponent<SpriteRenderer>();
                        if (!(ps.sortingOrder < ss.sortingOrder && ss.sortingOrder < baseSr.sortingOrder && baseSr.sortingOrder < ts.sortingOrder && ts.sortingOrder < AltitudeVeil.Order - 2)) ungrounded++;
                        if (ss.color.r != 0f || shadow.localPosition.x <= 0f || shadow.localPosition.y >= 0f) ungrounded++;        // (down-right: the light is upper-left)
                        float dim = GroundCannonTuning.DimFor(set);
                        if (baseSr.color.r > dim + 1e-3f || ps.color.r > dim + 1e-3f) tooBright++;
                        if (!d.Tracks && turret.localRotation != Quaternion.identity) turned++;                                      // (a fixed type never turns)
                    }
                    // on a painted keep-out area only as the painted place itself: the whole footprint on its ground (a rooftop, a park)
                    if (planner.KeepOut != null && planner.KeepOut(x, gy, rx, ry))
                    {
                        insideKeepOut++;
                        bool whole = planner.Mask != null && (planner.Match(x, gy, rx, ry, d.on) >= .999f || (d.alt != GroundClass.None && (d.alt & GroundClass.Water) == 0 && planner.Match(x, gy, rx, ry, d.alt) >= .999f));
                        if (!whole) onKeepOut++;
                    }
                    // (looked at as it is placed: a wildfire's pall or a landmark's plume may drift over it later, as over anything)
                    bool inPainted = planner.KeepOut != null && planner.KeepOut(x, gy, rx, ry);
                    if (placedSeen.Add(root.GetInstanceID() * 100003 + Mathf.RoundToInt((float)(gy % 997.0) * 50f)) &&
                        (inPainted ? set.Director.GroundPropsTaken(x, gy, rx * .98f, ry * .98f) : set.Director.GroundTaken(x, gy, rx * .98f, ry * .98f))) onProp++;
                    if (planner.Free(x, gy, rx * .9f, ry * .9f)) unclaimed++;       // (its own claim must make the spot taken)
                    for (int j = i + 1; j < GroundCannonTuning.Pool; j++)
                    {
                        float x2, rx2, ry2; double gy2; Transform r2; CannonDef d2;
                        if (!GroundCannons.CannonAt(j, out x2, out gy2, out rx2, out ry2, out r2, out d2)) continue;
                        if (Mathf.Abs(x - x2) < rx + rx2 && System.Math.Abs(gy - gy2) < ry + ry2) overlap++;
                        float gap = Mathf.Sqrt((x - x2) * (x - x2) + (float)((gy - gy2) * (gy - gy2)));
                        closest = Mathf.Min(closest, gap);
                    }
                    // drawn on the scaled ground: root + k x (x, its ground row), k x its size -- pinned to its ground place at every zoom
                    Vector3 want = set.Root.position + new Vector3(k * x, k * planner.Y(gy), 0f);
                    if (Vector2.Distance(root.position, want) > .02f) offPlace++;
                    if (Mathf.Abs(root.lossyScale.x - k * GroundCannonTuning.SizeFor(world)) > .01f) offSize++;
                    bool ground = false;
                    foreach (var hld in set.GroundHolders) if (hld == root.parent) ground = true;
                    if (!ground) notGround++;
                }
            };
            StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 14f, each);
            if (AltitudeTuning.LowBoss(world)) forceClimb = true; else clock = plan.climbAt - AltitudeTuning.WindDownSeconds;
            StepLive(wb, AltitudeTuning.WindDownSeconds + AltitudeTuning.ClimbSeconds + 1f, each);
            Check(tag + ": cannons came in over the pass (" + GroundCannons.Placed + " placed, up to " + peakAlive + " alive, " + GroundCannons.Volleys + " volleys from " + GroundCannons.Charges + " charges)",
                  GroundCannons.Placed >= 2 && peakAlive <= GroundCannonTuning.Pool && seen > 0 && GroundCannons.Volleys >= 1 && GroundCannons.Charges >= GroundCannons.Volleys);
            Check(tag + ": every cannon stands on its story ground (" + onStory + " looks), else on its fallback ground (" + onFallback + "), never anywhere else (" + badClass + ")" + (world == "Tide" ? "; on water only on the moored floating platform (" + loose + " loose)" : ""), badClass == 0 && loose == 0 && onStory + onFallback == seen);
            Check(tag + ": grounded -- pad under contact shadow under base under turret, the shadow down-right, all drawn at the ground's grade (" + ungrounded + " / " + tooBright + "), fixed turrets never turn (" + turned + ")",
                  ungrounded == 0 && tooBright == 0 && turned == 0);
            Check(tag + ": clear of the painted keep-outs, or (" + insideKeepOut + " looks) standing as the painted place itself with its whole footprint on its ground (" + onKeepOut + " otherwise); never on a prop (" + onProp +
                  "), never on another cannon (" + overlap + ")", onKeepOut == 0 && onProp == 0 && overlap == 0);
            Check(tag + ": spread out, never clumped: the two closest are " + closest.ToString("0.00") + " ground units apart (>= " + GroundCannonTuning.MinSpacing + ")", closest >= GroundCannonTuning.MinSpacing - 1e-3f);
            Check(tag + ": each one's footprint is claimed on the planner, so props, sites, worms, wanderers and whales keep clear (" + unclaimed + " unclaimed looks)", unclaimed == 0);
            Check(tag + ": drawn at root + k x its ground place and k x its size at every zoom (" + zooms + " zoom steps; " + offPlace + " / " + offSize + " off), on the ground plane (" + notGround + ")",
                  zooms > 20 && offPlace == 0 && offSize == 0 && notGround == 0);
            Check(tag + ": after the pass they are gone with the ground (" + GroundCannons.ActiveCannons + " left, phase " + AltitudeChange.Phase + ")", AltitudeChange.Phase == AltitudePhase.Done);
        }
        GroundCannons.AllowOverride = null;
    }

    // ------------------------------------------------------------------ no hitch, nothing under PAUSE --

    static void WarmAndPause()
    {
        var wb = Fresh("Ember", 1);
        GroundCannons.ResetCounters();
        GroundCannons.AllowOverride = () => true;
        var plan = AltitudeTuning.For("Ember");
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, .15f);
        bool atWarning = AltitudeChange.Phase == AltitudePhase.Warn && !GroundCannons.Warmed;
        StepLive(wb, AltitudeTuning.WarnSeconds - .2f);
        Check("the cannons' set-up is spread over the two seconds of 'DESCENDING' (a step a frame: sprites, then " + GroundCannons.SlotsPerFrame +
              " shell slots a frame): not done on the warning's frame, done before the dive", atWarning && AltitudeChange.Phase == AltitudePhase.Warn && GroundCannons.Warmed);
        var paths = new List<string>();
        GroundCannons.WarmPaths("Ember", paths);
        bool real = paths.Count >= 11;
        foreach (string path in paths) if (Resources.Load<Texture2D>(path) == null) real = false;
        var space = new List<string>();
        GroundCannons.WarmPaths("Space", space);
        Check("its textures are on the world's background warm list (" + paths.Count + " real paths; none for Space)", real && space.Count == 0);
        // PAUSE through the dive's seeding moment and down low: nothing is placed, searched or burned while the world stands still
        StepLive(wb, .2f + AltitudeTuning.DiveSeconds * GroundCannons.SeedAt * .5f);
        int placedBefore = GroundCannons.Placed;
        Time.timeScale = 0f;
        StepLive(wb, 3f);
        bool nothingPlaced = GroundCannons.Placed == placedBefore && AltitudeChange.Phase == AltitudePhase.Dive;
        Time.timeScale = 1f;
        StepLive(wb, AltitudeTuning.DiveSeconds + 6f);
        bool flying = GroundCannons.Placed > placedBefore && GroundCannons.Volleys >= 1;
        // hold the world with a shell in the air
        for (int i = 0; i < 400 && !GroundCannons.Volley.Threat; i++) StepLive(wb, Dt);
        int charges = GroundCannons.Charges, volleys = GroundCannons.Volleys, placedLow = GroundCannons.Placed; float volleyClock = GroundCannons.Volley.Clock;
        Time.timeScale = 0f;
        StepLive(wb, 3f);
        Check("PAUSE: no cannon is placed while the world stands still (" + placedBefore + " before the dive's pause, " + placedLow + " down low), no charge starts, no volley fires, the shells hang (" +
              GroundCannons.Volley.Clock.ToString("0.00") + " s into the volley)", nothingPlaced && flying && GroundCannons.Placed == placedLow && GroundCannons.Charges == charges &&
              GroundCannons.Volleys == volleys && GroundCannons.Volley.Clock == volleyClock);
        Time.timeScale = 1f;
        Check("a shell's hitbox is pooled with its slot and only a shell's is spent by a hit (a stray object is not)", !GroundCannons.SpendHitbox(new GameObject("~NotAShell")) &&
              TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs")).Contains("GroundCannons.SpendHitbox("));
        Check("under PAUSE a landing shell burns no other enemy (hostile fire runs on the world's clock)",
              TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/Altitude/GroundCannons.cs")).Contains("if (lethal && dt > 0f) Burn(i, s);"));
        GroundCannons.AllowOverride = null;
    }

    // ------------------------------------------------------------------ score --

    static void ScoreBonus()
    {
        RunScore.EndRun(RunScore.RunId);
        float k = 1f;
        RunScore.LowBonusSource = () => k;
        RunScore.BeginRun(true, false, false);
        int dust = RunScore.OnDust(DustSize.Large), atom = RunScore.OnAtom(RunScore.Atom.Heal), elite = RunScore.OnElite(Vector3.zero, 100, false);
        int world = RunScore.OnWorldCleared(1);
        k = AltitudeTuning.LowScoreMultiplier;
        Check("the bonus is read from the pass (" + RunScore.LowBonus + ")", Mathf.Approximately(RunScore.LowBonus, 1.5f));
        int dustLow = RunScore.OnDust(DustSize.Large), atomLow = RunScore.OnAtom(RunScore.Atom.Heal), eliteLow = RunScore.OnElite(Vector3.zero, 100, false);
        int worldLow = RunScore.OnWorldCleared(1);
        Check("down low: star dust " + dust + " -> " + dustLow + ", an atom " + atom + " -> " + atomLow + ", an elite " + elite + " -> " + eliteLow + " (x1.5, rounded)",
              dustLow == Mathf.RoundToInt(dust * 1.5f) && atomLow == Mathf.RoundToInt(atom * 1.5f) && eliteLow == Mathf.RoundToInt(elite * 1.5f) && eliteLow == 150);
        Check("the world bonus is not scaled (" + world + " -> " + worldLow + ")", world > 0 && worldLow >= world && worldLow < world * 1.2f);
        long before = RunScore.Total;
        for (int i = 0; i < 60; i++) RunScore.Tick(1f, .6f);
        long lowMinute = RunScore.Total - before;
        k = 1f; before = RunScore.Total;
        for (int i = 0; i < 60; i++) RunScore.Tick(1f, .6f);
        long cruiseMinute = RunScore.Total - before;
        Check("distance: a minute down low pays ~x1.5 a minute at cruise (" + cruiseMinute + " -> " + lowMinute + ")", lowMinute >= cruiseMinute && lowMinute <= cruiseMinute * 1.5f + 2);
        Check("what the bonus added is kept apart (" + RunScore.LowBonusPoints + ") and is inside the total", RunScore.LowBonusPoints > 0 && RunScore.LowBonusPoints < RunScore.Total);
        var parts = RunScore.Parts;
        Check("the death panel's rows still add up to the total", parts.Total == RunScore.Total);
        RunScore.EndRun(RunScore.RunId);
        k = 1.5f;
        Check("no run, no bonus", RunScore.LowBonus == 1f);
        RunScore.LowBonusSource = null;
        Check("with no pass the game's own source reads 1", RunScore.LowBonus == 1f && AltitudeChange.ScoreBonus == 1f);
        Check("the HUD tag reads 'x1.5 LOW' (and nothing at x1)", ScoreHud.LowTagLabel(AltitudeTuning.LowScoreMultiplier) == "x1.5 LOW" && ScoreHud.LowTagLabel(1f) == "" && AltitudeTuning.LowScoreTag.EndsWith("1.5 LOW"));
        Check("the leaderboard's rules are untouched by the bonus (it is a factor inside RunScore, no new board field)",
              !File.ReadAllText("Assets/Scripts/Core/Leaderboards/Shared/SharedBoardLimits.cs").Contains("LowBonus"));
    }

    // ------------------------------------------------------------------ the roll --

    static GameObject FakeShip(out SpriteRenderer hull, out Sprite a, out Sprite b)
    {
        var tex = new Texture2D(16, 16);
        a = Sprite.Create(tex, new Rect(0, 0, 8, 16), new Vector2(.5f, .5f), 16f);
        b = Sprite.Create(tex, new Rect(8, 0, 8, 16), new Vector2(.5f, .5f), 16f);
        var go = new GameObject("~FakeShip");
        go.transform.position = new Vector3(.7f, -3.1f, 0f);
        go.transform.localScale = Vector3.one * 1.35f;
        hull = go.AddComponent<SpriteRenderer>();
        hull.sprite = a;
        hull.sortingOrder = 7;
        return go;
    }

    static void Roll()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AltitudeChange.Reset();
        SpriteRenderer hull; Sprite a, b;
        var ship = FakeShip(out hull, out a, out b);
        AltitudeShipFx.ShipOverride = ship;
        var pass = new AltitudePass();
        pass.Begin("Frost");
        Check("no roll, no shield, at rest", !AltitudeShipFx.RollShield && AltitudeShipFx.Rolling == AltitudeShipFx.Roll.None);
        AltitudeShipFx.BeginRoll(AltitudeShipFx.Roll.Full);
        Vector3 pos = ship.transform.position, scl = ship.transform.localScale; Quaternion rot = ship.transform.rotation;
        bool rootStill = true, shieldAll = true, standInAll = true, hullOffAll = true, followsSprite = true;
        float minAcross = 9f, maxDeg = 0f; bool sawMirror = false, sawEdge = false;
        float half = AltitudeTuning.RollSeconds * .5f;
        for (float t = 0f; t < AltitudeTuning.RollSeconds - Dt; t += Dt)
        {
            hull.sprite = t > half ? b : a;      // (the hull's own flipbook plays on under the roll)
            AltitudeShipFx.Step(pass, null, Dt);
            if (AltitudeShipFx.Rolling != AltitudeShipFx.Roll.Full) break;
            if (ship.transform.position != pos || ship.transform.localScale != scl || ship.transform.rotation != rot) rootStill = false;
            if (!AltitudeShipFx.RollShield) shieldAll = false;
            var s = AltitudeShipFx.StandIn;
            if (s == null || !s.enabled) { standInAll = false; continue; }
            if (hull.enabled) hullOffAll = false;
            if (s.sprite != hull.sprite || s.sortingOrder != hull.sortingOrder) followsSprite = false;
            float sx = s.transform.localScale.x;
            minAcross = Mathf.Min(minAcross, Mathf.Abs(sx));
            if (sx < -.5f) sawMirror = true;
            if (Mathf.Abs(sx) < .2f) sawEdge = true;
            maxDeg = Mathf.Max(maxDeg, AltitudeShipFx.RollDegrees);
        }
        Check("the barrel roll: one full turn (" + maxDeg.ToString("0") + " deg) drawn by a stand-in of the hull's own sprite -- edge-on, mirrored on its back, never thinner than a sliver (" + minAcross.ToString("0.00") + ")",
              standInAll && hullOffAll && followsSprite && sawEdge && sawMirror && maxDeg > 340f && minAcross >= .079f);
        Check("it works for any hull flipbook: the stand-in shows whatever frame the hull is on", followsSprite);
        Check("the roll is drawing only: the ship's root (place, scale, turn, so its colliders) is never touched", rootStill);
        Check("the ship cannot be hit while it rolls", shieldAll);
        for (int i = 0; i < 4; i++) AltitudeShipFx.Step(pass, null, Dt);
        Check("after the roll: the hull is back on, the stand-in gone, the shield off", hull.enabled && AltitudeShipFx.StandIn == null && !AltitudeShipFx.RollShield && AltitudeShipFx.Rolling == AltitudeShipFx.Roll.None);

        // PAUSE mid-roll: the world's dt is 0
        AltitudeShipFx.BeginRoll(AltitudeShipFx.Roll.Full);
        for (float t = 0f; t < AltitudeTuning.RollSeconds * .37f; t += Dt) AltitudeShipFx.Step(pass, null, Dt);
        float heldDeg = AltitudeShipFx.RollDegrees; Vector3 heldScale = AltitudeShipFx.StandIn.transform.localScale; Quaternion heldRot = AltitudeShipFx.StandIn.transform.localRotation;
        bool held = true, safe = true;
        for (int i = 0; i < 300; i++)
        {
            AltitudeShipFx.Step(pass, null, 0f);
            if (AltitudeShipFx.RollDegrees != heldDeg || AltitudeShipFx.StandIn == null || AltitudeShipFx.StandIn.transform.localScale != heldScale || AltitudeShipFx.StandIn.transform.localRotation != heldRot) held = false;
            if (!AltitudeShipFx.RollShield) safe = false;
        }
        Check("under PAUSE the roll holds still at " + heldDeg.ToString("0") + " deg, frame after frame", held && heldDeg > 30f && heldDeg < 330f);
        Check("... and the ship still cannot be hit (the safe roll holds under PAUSE)", safe);
        for (float t = 0f; t < AltitudeTuning.RollSeconds; t += Dt) AltitudeShipFx.Step(pass, null, Dt);
        Check("resumed, the roll finishes from where it was", AltitudeShipFx.Rolling == AltitudeShipFx.Roll.None && hull.enabled);

        // the stalled roll of a denied climb
        AltitudeShipFx.BeginRoll(AltitudeShipFx.Roll.Stalled);
        float top = 0f; bool stallSafe = true; float stallLen = AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds;
        for (float t = 0f; t < stallLen - Dt; t += Dt)
        {
            AltitudeShipFx.Step(pass, null, Dt);
            top = Mathf.Max(top, AltitudeShipFx.RollDegrees);
            if (AltitudeShipFx.Rolling == AltitudeShipFx.Roll.Stalled && !AltitudeShipFx.RollShield) stallSafe = false;
        }
        for (float t = 0f; t < AltitudeShipFx.StallTail + 4f * Dt; t += Dt) AltitudeShipFx.Step(pass, null, Dt);
        Check("the stalled roll gets to " + top.ToString("0") + " deg (never over the top), falls back, and is as safe as a full one",
              top > 80f && top < 125f && stallSafe && AltitudeShipFx.Rolling == AltitudeShipFx.Roll.None && hull.enabled);
        Check("collisionDetection reads the safe roll beside the boss entrance's guarantee",
              TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs")).Contains("AltitudeShipFx.RollShield"));

        // the pass rolls the ship on the dive and on the climb
        AltitudeShipFx.ResetCounters();
        var wb = Fresh("Verdant", 1);
        AltitudeShipFx.ShipOverride = FakeShip(out hull, out a, out b);
        var plan = AltitudeTuning.For("Verdant");
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds + .3f);
        bool divingRoll = AltitudeChange.Phase == AltitudePhase.Dive && AltitudeShipFx.Rolling == AltitudeShipFx.Roll.Full && AltitudeShipFx.Rolls == 1;
        Time.timeScale = 0f;
        float deg = AltitudeShipFx.RollDegrees;
        StepLive(wb, 2f);
        bool liveHeld = AltitudeShipFx.RollDegrees == deg && AltitudeShipFx.RollShield && AltitudeChange.Phase == AltitudePhase.Dive;
        Time.timeScale = 1f;
        StepLive(wb, AltitudeTuning.DiveSeconds + 1f);
        clock = plan.climbAt;
        StepLive(wb, .3f);
        bool climbRoll = AltitudeChange.Phase == AltitudePhase.Climb && AltitudeShipFx.Rolling == AltitudeShipFx.Roll.Full && AltitudeShipFx.Rolls == 2;
        StepLive(wb, AltitudeTuning.ClimbSeconds + .5f);
        Check("live: the ship rolls as the dive starts and again as the climb starts (" + AltitudeShipFx.Rolls + " rolls), safe both times", divingRoll && climbRoll && AltitudeShipFx.Rolls == 2);
        Check("live: a PAUSE in the dive holds the roll and the shield", liveHeld);
    }

    static void ShipShadow()
    {
        bool grows = true, sharpens = true, darkens = true, closes = true;
        for (float d = .05f; d <= 1f; d += .05f)
        {
            if (AltitudeShipFx.SizeAt(d) <= AltitudeShipFx.SizeAt(d - .05f)) grows = false;
            if (AltitudeShipFx.SpreadAt(d) >= AltitudeShipFx.SpreadAt(d - .05f)) sharpens = false;
            if (AltitudeShipFx.AlphaAt(d) <= AltitudeShipFx.AlphaAt(d - .05f)) darkens = false;
            if (AltitudeShipFx.OffsetAt(d) >= AltitudeShipFx.OffsetAt(d - .05f)) closes = false;
        }
        Check("the ship's ground shadow grows (" + AltitudeShipFx.SizeAt(0f) + " -> " + AltitudeShipFx.SizeAt(1f) + " of the hull), darkens, comes in under the ship and sharpens (blur " +
              AltitudeShipFx.SpreadAt(0f) + " -> " + AltitudeShipFx.SpreadAt(1f) + ") as it descends",
              grows && sharpens && darkens && closes && AltitudeShipFx.SpreadAt(1f) == 0f && AltitudeShipFx.AlphaAt(0f) == 0f && AltitudeShipFx.SizeAt(1f) < 1f);
        var wb = Fresh("Frost", 1);
        SpriteRenderer hull; Sprite a, b;
        var ship = FakeShip(out hull, out a, out b);
        AltitudeShipFx.ShipOverride = ship;
        var plan = AltitudeTuning.For("Frost");
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - 1f);
        StepLive(wb, .5f);
        bool noneAtCruise = AltitudeShipFx.ShadowRoot == null || !AltitudeShipFx.ShadowRoot.gameObject.activeSelf;
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 2f);
        var root = AltitudeShipFx.ShadowRoot;
        bool low = root != null && root.gameObject.activeSelf && AltitudeChange.Low;
        bool crisp = low;
        int copies = 0, top = int.MinValue;
        if (low)
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>())
            {
                copies++;
                if (sr.transform.localPosition.sqrMagnitude > 1e-8f || sr.sprite != hull.sprite || sr.color.r != 0f) crisp = false;
                top = Mathf.Max(top, sr.sortingOrder);
            }
        Check("live: no shadow at cruise; down low it is the hull's own silhouette, its " + copies + " copies converged into one crisp shape, under the cloud veil",
              noneAtCruise && low && crisp && copies == AltitudeShipFx.ShadowCopies && top < AltitudeVeil.Order);
        Check("live: it falls down-right of the ship by " + AltitudeShipFx.ShadowOffset.ToString("0.00") + " and is " + AltitudeShipFx.ShadowSize.ToString("0.00") + " of its size",
              low && root.position.x > ship.transform.position.x && root.position.y < ship.transform.position.y && Mathf.Approximately(AltitudeShipFx.ShadowSize, AltitudeTuning.ShadowLow));
    }

    // ------------------------------------------------------------------ the vacuum --

    static void Vacuum()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var ship = new GameObject("~Ship");
        int pulls = MagnetPull.Pulls;
        var v = MagnetPull.Vacuum(ship, 2.6f);
        Check("the dust vacuum pulls star dust only, for the climb, and is not a magnet (no magnet count, MagnetRunning false, so no combo and no fusion)",
              v != null && v.DustOnly && v.Running && Mathf.Approximately(v.Duration, 2.6f) && !MagnetPull.MagnetRunning && !MagnetPull.ComboOn && MagnetPull.Pulls == pulls);
        Check("MagnetRunning leaves a vacuum out by rule", TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Gameplay/Pickups/MagnetPull.cs")).Contains("p.Running && !p.DustOnly"));
        var real = MagnetPull.Begin(ship);
        Check("a real magnet atom takes over from it", real == v && !v.DustOnly && real.Running && MagnetPull.Pulls == pulls + 1);
        var again = MagnetPull.Vacuum(ship, 1f);
        Check("... and the vacuum never cuts a running magnet short", again == real && !real.DustOnly && real.Duration == MagnetPull.PullSeconds);
        Object.DestroyImmediate(ship);
    }

    // ------------------------------------------------------------------ the dogfight, with the cannons --

    static int WorldIndex(string world)
    {
        for (int i = 0; i < WorldManager.Worlds.Length; i++) if (WorldManager.Worlds[i].displayName == world) return i;
        return -1;
    }

    static void Dogfight(string world)
    {
        var wb = Fresh(world, 1);
        var set = wb.Current;
        int wi = WorldIndex(world);
        EliteDirector.WorldOverride = wi;
        EliteDogfight.EligibleOverride = w => w == wi;
        EliteDogfight.ResetCounters();
        GroundCannons.ResetCounters();
        RunScore.EndRun(RunScore.RunId);
        RunScore.BeginRun(true, false, false);
        Random.InitState(977);
        var director = new GameObject("~EliteDirector").AddComponent<EliteDirector>();
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        int escapes = EliteShip.Escapes, quiet = EliteShip.QuietExits;
        long scoreBefore = RunScore.Total;

        int peak = 0, nonDogfight = 0, attackInVolley = 0, chargeInAttack = 0, overlapFrames = 0, cannonHits = 0, attacks = 0, breaks = 0, shadowLate = 0, entriesSeen = 0, frames = 0;
        int lastCharges = 0; bool lastEliteThreat = false;
        var wasAttacking = new Dictionary<EliteShip, bool>();
        var castAt = new Dictionary<EliteShip, float>();     // when each ship's current way in was shadowed
        var offBoard = new Dictionary<EliteShip, bool>();
        int lastCasts = 0; float beat = EntryShadows.Lead;
        var volley = GroundCannons.Volley;
        System.Action each = () =>
        {
            frames++;
            director.Tick(Dt);
            EliteSystem.Step(Dt);
            // the walker: the pilot walks to the cannons' telegraphed safe lane (and does nothing about the elites)
            Vector3 p = pilot.position;
            if (volley.Threat) p.x = Mathf.MoveTowards(p.x, volley.SafeX(p, PatternSim.ShipRadius + .06f), FollowSpeed * Dt);
            pilot.position = p;
            if (volley.Hits(p, PatternSim.ShipRadius) >= 0) cannonHits++;

            var ships = EliteShip.Live;
            int alive = 0; bool anyAttack = false;
            for (int i = 0; i < ships.Count; i++)
            {
                var e = ships[i];
                if (e == null || e.State == EliteState.Dead) continue;
                alive++;
                if (!e.Dogfight) nonDogfight++;
                bool attacking = e.State == EliteState.Attack;
                bool was; wasAttacking.TryGetValue(e, out was);
                if (attacking && !was) { attacks++; if (GroundCannons.Busy) attackInVolley++; }
                wasAttacking[e] = attacking;
                anyAttack |= attacking;
                // a way in: off the board (Hide) -> on it; its shadow must have been cast a beat before
                bool off = e.State == EliteState.Hide;
                bool wasOff; offBoard.TryGetValue(e, out wasOff);
                if (wasOff && !off)
                {
                    entriesSeen++;
                    float at;
                    if (!castAt.TryGetValue(e, out at) || EntryShadows.Clock - at < beat - 2.5f * Dt) shadowLate++;
                    castAt.Remove(e);
                }
                offBoard[e] = off;
            }
            // each new shadow belongs to a ship that is waiting off the board without one
            while (lastCasts < EliteDogfight.Entries)
            {
                lastCasts++;
                for (int i = 0; i < ships.Count; i++)
                    if (ships[i] != null && ships[i].State == EliteState.Hide && !castAt.ContainsKey(ships[i])) { castAt[ships[i]] = EntryShadows.Clock; break; }
            }
            peak = Mathf.Max(peak, alive);
            if (GroundCannons.Charges > lastCharges && lastEliteThreat) chargeInAttack++;
            lastCharges = GroundCannons.Charges;
            lastEliteThreat = EliteDogfight.EliteThreat;
            if (volley.Threat && anyAttack) overlapFrames++;
        };
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + .3f, each);
        Check(world + ": the pass turns hostile on reaching low altitude", AltitudeChange.Hostile && AltitudeChange.SuspendsSpawning);
        float hostileFor = plan.climbAt - AltitudeTuning.WindDownSeconds - clock - .1f;
        StepLive(wb, hostileFor, each);
        var liveNow = EliteShip.Live;
        for (int i = 0; i < liveNow.Count; i++) if (liveNow[i] != null) breaks += liveNow[i].DogfightBreaks;
        int entered = EliteDogfight.Entered;
        Check(world + ": only the dogfight's elites are in the air (" + nonDogfight + " others), at most " + EliteDogfight.MaxOnScreen + " at once (" + peak + "), at most " + EliteDogfight.MaxPerPass + " a pass (" + entered + ")",
              nonDogfight == 0 && peak >= 1 && peak <= EliteDogfight.MaxOnScreen && entered >= 2 && entered <= EliteDogfight.MaxPerPass);
        Check(world + ": dogfight style -- they come in " + entriesSeen + " times over the pass (first entries and re-engagements: " + EliteDogfight.Entries + " shadows cast), attack " + attacks + " times",
              entriesSeen >= 3 && EliteDogfight.Entries >= entriesSeen && attacks >= 1);
        Check(world + ": SHADOWS AS WARNINGS -- every way in was shadowed on the ground a beat (" + beat.ToString("0.00") + " s) before the elite was on the board (" + shadowLate + " late or missing of " + entriesSeen + ")",
              shadowLate == 0 && Mathf.Approximately(beat, AltitudeTuning.ShadowLeadBeats * AltitudeTuning.FallbackBeatSeconds));
        Check(world + ": COMBINED FAIRNESS -- no elite attack ever started with a cannon charging or a shell in the air (" + attackInVolley + "), no cannon ever charged with an elite attacking or its fire live (" +
              chargeInAttack + "), and the two were never committed in the same frame (" + overlapFrames + " of " + frames + ")", attackInVolley == 0 && chargeInAttack == 0 && overlapFrames == 0 && EliteDogfight.Overlaps == 0);
        Check(world + ": ... while the cannons kept firing (" + GroundCannons.Volleys + " volleys) and the lane walker was never hit by one (" + cannonHits + ")", GroundCannons.Volleys >= 2 && cannonHits == 0);
        // the wind-down: they break off for good, quietly
        StepLive(wb, AltitudeTuning.WindDownSeconds + .2f, each);
        bool calm = !AltitudeChange.Hostile;
        int chargesAtCalm = GroundCannons.Charges;
        StepLive(wb, AltitudeTuning.ClimbSeconds + 1.5f, each);
        Check(world + ": at the wind-down the elites leave (" + EliteDogfight.Alive + " left) without a penalty (" + (EliteShip.QuietExits - quiet) + " quiet exits, " + (EliteShip.Escapes - escapes) +
              " escapes charged, score " + scoreBefore + " -> " + RunScore.Total + ")", calm && EliteDogfight.Alive == 0 && EliteShip.Escapes == escapes && EliteShip.QuietExits > quiet && RunScore.Total >= scoreBefore);
        Check(world + ": ... and the cannons hold their fire (no charge after 'ASCENDING'), their last shells done", GroundCannons.Charges == chargesAtCalm && !GroundCannons.Volley.Threat);
        Check(world + ": the director's own elites wait: nothing parked or lifted off during the pass", EliteShip.Live.Count == 0 || nonDogfight == 0);
        RunScore.EndRun(RunScore.RunId);
        EliteDirector.WorldOverride = -1;
        EliteDogfight.EligibleOverride = null;
        Object.DestroyImmediate(director.gameObject);
        EliteSystem.Clear();
    }

    // ------------------------------------------------------------------ achievements --

    static void Achievements3()
    {
        string[] ids = { "low_treetop_flyer", "low_dust_skimmer", "low_into_the_maw" };
        bool all = true, inGame = true;
        foreach (string id in ids)
        {
            var d = AchievementCatalog.Find(id);
            if (d == null) { all = false; continue; }
            if (AchievementCatalog.InStores(d) || !AchievementCatalog.InGameOnly.Contains(id) || AchievementIds.IsReportable(d, true) || AchievementIds.IsReportable(d, false)) inGame = false;
        }
        Check("the three low-pass achievements are in the catalog", all);
        Check("... in game only: no Play Games / Game Center row, never reported; the stores still have " + AchievementCatalog.StoreCount, inGame && AchievementCatalog.StoreDefs.Length == AchievementCatalog.StoreCount);
        Check("no 'Ground Control': nothing on the ground can be attacked", AchievementCatalog.Find("low_ground_control") == null);
        Achievements.ForceReal = true;
        var flyer = AchievementCatalog.Find("low_treetop_flyer"); var skim = AchievementCatalog.Find("low_dust_skimmer"); var maw = AchievementCatalog.Find("low_into_the_maw");
        AchievementTracker.OnLowPass("Frost", 85, false);
        Check("a pass with a heart lost: the dust counts (" + AchievementStore.Counter(AchievementCatalog.CLowDust) + "), Treetop Flyer stays locked",
              AchievementStore.Counter(AchievementCatalog.CLowDust) == 85 && !AchievementStore.IsUnlocked(flyer) && !AchievementStore.IsUnlocked(skim));
        AchievementTracker.OnLowPass("Frost", AchievementCatalog.LowDustTarget, true);
        Check("a clean pass unlocks Treetop Flyer; " + AchievementCatalog.LowDustTarget + " dust over low passes unlocks Dust Skimmer", AchievementStore.IsUnlocked(flyer) && AchievementStore.IsUnlocked(skim));
        Check("Into the Maw waits for a low boss", !AchievementStore.IsUnlocked(maw) && skim.IsCounter && skim.Target == AchievementCatalog.LowDustTarget);
        Achievements.ForceReal = null;
        // the tally line
        Check("the tally banner: '" + AltitudeChange.TallyLine(2340, 85) + "'", AltitudeChange.TallyLine(2340, 85) == "LOW PASS  +2,340   85 DUST");
        // live: the pass tallies what was earned down low and whether it was clean
        var wb = Fresh("Storm", 1);
        long score = 1000; int dust = 10, hits = 0;
        AltitudeChange.ScoreSource = () => score; AltitudeChange.DustSource = () => dust; AltitudeChange.HitsSource = () => hits;
        AltitudeChange.ResetCounters();
        var plan = AltitudeTuning.For("Storm");
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        score = 5000; dust = 40;     // (earned before low altitude: not the pass's)
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1f);
        score += 2340; dust += 85;
        clock = plan.climbAt;
        StepLive(wb, AltitudeTuning.ClimbSeconds + .5f);
        Check("live: the tally counts from low altitude to cruise (+" + AltitudeChange.TallyScore + ", " + AltitudeChange.TallyDust + " dust, clean " + AltitudeChange.TallyClean + "): '" + AltitudeChange.LastBanner + "'",
              AltitudeChange.Tallies == 1 && AltitudeChange.TallyScore == 2340 && AltitudeChange.TallyDust == 85 && AltitudeChange.TallyClean && AltitudeChange.LastBanner == AltitudeChange.TallyLine(2340, 85));
        wb = Fresh("Storm", 1);
        AltitudeChange.ResetCounters();
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1f);
        hits++;
        clock = plan.climbAt;
        StepLive(wb, AltitudeTuning.ClimbSeconds + .5f);
        Check("live: a heart lost down low and the pass is not clean", AltitudeChange.Tallies == 1 && !AltitudeChange.TallyClean);
        AltitudeChange.ScoreSource = null; AltitudeChange.DustSource = null; AltitudeChange.HitsSource = null;
    }
}
